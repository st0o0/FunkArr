---
paths:
  - "src/FunkArr.Search/**"
  - "src/FunkArr.Download/**"
  - "src/FunkArr.RuleSet/**"
  - "src/FunkArr.Scoring/**"
  - "src/FunkArr.History/**"
  - "src/FunkArr.Enrichment/**"
  - "src/FunkArr.Feed/**"
  - "src/FunkArr.Core/**"
  - "src/FunkArr.Messages/**"
  - "src/FunkArr.Persistence/**"
  - "src/FunkArr/Configuration/**"
  - "src/FunkArr.Tests.Shared/**"
---

# Akka.NET and Terp conventions

## Akka conventions (FunkArr-specific)

Base Akka.NET conventions (actor design, state pattern, messaging, persistence,
no ContinueWith/Status.Failure/EventStream) are in Anvil. Below are FunkArr extensions.

- **Passivation via ShardOptions only** (cluster sharding): Use
  `ShardOptions { PassivateIdleEntityAfter = ... }` in `AkkaSetupContainer`.
  Never use `Context.SetReceiveTimeout` + manual `Passivate` in sharded entity
  actors.
- **Passivation via Passivate message** (local entity regions): Entity actors
  signal completion with `Context.Parent.Tell(new Passivate(PoisonPill.Instance))`.
  `EntityRegionOptions.PassivationTimeout` acts as safety net for stuck entities.
  Same protocol as cluster sharding  - entities migrate without code changes.
- **Entity ID interfaces**  - three layers, bottom-up:
  - `Terp.IWithId`  - `Guid Id`. Use when the entity ID is a Guid.
  - `Terp.Akka.IWithEntityId`  - `string EntityId`. Routing key for both
    `EntityIdExtractor` (local) and `ShardMessageExtractor` (cluster).
  - `IWith*Id` (FunkArr)  - domain-specific typed property (`Guid DownloadId`,
    `string RuleSetId`). The primary access point in code. Each `IWith*Id`
    inherits `IWithEntityId` (and `IWithId` when the ID is a Guid) with
    default interface implementations:
    ```csharp
    public interface IWithDownloadId : IWithId, IWithEntityId
    {
        Guid DownloadId { get; }
        Guid IWithId.Id => DownloadId;
        string IWithEntityId.EntityId => DownloadId.ToString();
    }
    public interface IWithRuleSetId : IWithEntityId
    {
        string RuleSetId { get; }
        string IWithEntityId.EntityId => RuleSetId;
    }
    ```
  - `Id` and `EntityId` are explicit interface implementations  - invisible on
    the message, only accessible via cast (which only extractors do).
  - Message records are unchanged: `record InitDownload(Guid DownloadId, ...) : IWithDownloadId;`
- **One `IWith*Id` per region**  - each interface is a routing address, not a
  data type. Two regions with different purposes always get separate interfaces,
  even when the ID value is the same (e.g. `IWithRuleSetId` for RuleSetWorker,
  `IWithHistoryId` for HistoryWorker  - both carry a ruleset ID string, but are
  separate routing contracts).
  **Exception: domain-internal correlation.** Within a single domain, one
  `IWith*Id` may span multiple regions when the ID is a correlation ID for a
  multi-actor flow (e.g. `IWithSearchId` correlates TvSearchWorker,
  MovieSearchWorker, TvEvaluationWorker, MovieEvaluationWorker  - all Search
  domain). The caller (e.g. SearchManager) knows which region to address; the
  shared interface expresses that these actors participate in the same operation.
  Cross-domain sharing is never allowed.
- **Local entity regions** (`WithEntityRegion<TKey>` from Terp.Akka): Use for
  request-scoped or short-lived entities that don't need cluster distribution.
  Same entity pattern as shard regions (ID-based routing, passivation, message
  extractor) but local to the node. Use `EntityIdExtractor` (works with
  `IWithEntityId`). Entity actors self-passivate after completing their work.
- **Actor DI**: `resolver.Props<T>()` for actors needing DI deps.
  `Context.GetActor<T>()` for resolving other actors at runtime. Never pass
  `IActorRef` as constructor params.
- **PersistenceId convention**: Singletons use a literal
  (`public override string PersistenceId => "feed-crawl";`). Entity actors
  (sharded or local region) use the C# 14 `field` keyword  - the getter
  includes the prefix, the constructor assigns the raw entity ID:
  ```csharp
  public override string PersistenceId => $"download-{field}";
  // constructor: PersistenceId = entityId;
  ```
- **Actor state persistence mapping** (extends Anvil's Pathfinder pattern):
  For persistent actors: `GetPersistenceState()` ->
  `Persisted*State` record in `FunkArr.Persistence/Events/`,
  `FromPersistence()` -> reconstruct.
  `SaveSnapshot(_state.GetPersistenceState())`, not `SaveSnapshot(_state)`.
  No Event/Dto suffix on record names, no custom serializer.
- **Persist / DeferAsync / SaveSnapshot**: Three distinct tools, each with one job:
  - `Persist(evt, callback)` - writes event to journal, stashes incoming commands
    until callback runs. State update goes in the callback:
    `Persist(evt, e => { _state.Apply(e); })`.
  - `DeferAsync(evt, callback)` - runs callback **after all preceding Persist
    handlers complete**. Does NOT persist anything. The `evt` parameter is not
    persisted and not replayed on recovery - it is only passed to the callback
    as argument. `Sender` is preserved automatically (no `var sender = Sender`
    capture needed when using `Persist`, not `PersistAsync`).
  - `SaveSnapshot(_state.GetPersistenceState())` - for unbounded-growth actors
    (singletons, long-lived entities). **Interval-based**, never after every
    event. Use `LastSequenceNr % SnapshotInterval == 0`. Bounded-lifecycle
    entities (e.g. DownloadWorker with ~4 events) are fine without snapshots.
  - **When to use DeferAsync** - use when side-effects are non-trivial
    AND the handler does NOT call PersistAll/Persist internally:
    - Starting external processes (FFmpeg, HTTP calls)
    - Fan-out to 2+ actors (Tell to multiple recipients)
    - Response after nested Persist (DeferAsync runs after all Persists complete)
  - **Never use DeferAsync when** the handler calls DispatchNext or any method
    that calls Persist/PersistAll. Persisting inside DeferAsync still writes the
    events, but commands are no longer stashed and the actor stops processing
    commands afterwards. Keep
    everything inline in the Persist callback instead.
  - **Inline in Persist callback is fine** when:
    - Handler uses DispatchNext or triggers further persistence
    - Only a single `Sender.Tell(response)` after state update
    - Logging
    - Metrics/Telemetry counters
  - Correct pattern (with DeferAsync):
    ```csharp
    private const int SnapshotInterval = 10;

    private void HandleCreate(CreateCmd cmd)
    {
        var evt = new PersistedCreated(cmd.Id, ...);
        Persist(evt, e =>
        {
            _state.Apply(e);
            if (LastSequenceNr % SnapshotInterval == 0)
                SaveSnapshot(_state.GetPersistenceState());
        });
        DeferAsync("notify", _ =>
        {
            _manager.Tell(_state.GetRegistryUpdate());
            Sender.Tell(new CreateCompleted(_state.Id));
        });
    }
    ```
  - Correct pattern (simple response, inline):
    ```csharp
    private void HandlePause(PauseCmd cmd)
    {
        var evt = new PersistedPaused(...);
        Persist(evt, e =>
        {
            _state.Apply(e);
            Sender.Tell(new PauseCompleted());
        });
    }
    ```
  - **Never**: unconditional `SaveSnapshot` inside every `Persist` callback
    (doubles I/O per command).
- **Persistence mapping in domain projects**: `PersistenceMapping.cs` for
  Messages<->Persistence conversion lives in the domain project, not in Core.
  Core references Messages + Persistence but doesn't contain mapping logic.

## Terp & Terp.Akka usage

Use:
- **Packages** - Terp (ISetup<T> in namespace Terp.Hosting, Resilience,
  Diagnostics), Terp.Akka (depends on Terp).
- **Setup startup** - per-domain setup containers implementing
  ISetup<IServiceCollection> (and ISetup<WebApplication> for endpoints);
  applied in Program.cs with builder.Setups().Add<T>() before Build and
  app.Setups().Add<T>() after Build. Order matters: Logging and Telemetry
  first, ApplicationSetupContainer last in app.Setups().
- **Actor system** - AkkaSetupContainer derives from ActorSystemSetup
  (ActorSystemName, BuildSystem); one actor system per host.
- **Actor resolution** - `context.GetActor<T>()`, `context.GetActorAsync<T>()`,
  `context.ResolveChildActor<T>()` (Terp.Akka).
- **Backoff** - `props.BackoffOnFailure(...)` (Terp.Akka) for non-persistent actors; a wrapped persistent actor uses `BackoffOnStop`. Also
  `Terp.Resilience.Backoff.Create(...).DelayWithJitter(...)`.

Do NOT use:
- `HandlerRegistry` - use `Receive<T>()` directly.
- `ActorRef<T>` - use `IActorRef` + `IActorRegistry`.
- Concurrency utils (`NamedSemaphoreSlimStore`, etc.).
