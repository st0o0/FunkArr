# funkarr

## Project

FunkArr - German-language public broadcaster media library integration for the *arr
ecosystem. A .NET service (Docker container) on Akka.NET: searches ARD/ZDF/ORF/SRF/etc.
Mediatheken via MediathekViewWeb API, downloads video + subtitles, remuxes to
MKV via FFmpeg, and exposes Newznab-compatible indexer API (for Sonarr/Radarr/
Prowlarr) and SABnzbd-compatible download client API.

## Where to look

- **Code conventions (C#, Akka, testing, API, metrics, CI):** Anvil
  (https://anvil.st0o0.net) is binding for all C# in this repository. It is a
  requirement, not background reading. FunkArr is its reference implementation.
  - Index of pages: https://anvil.st0o0.net/llms.txt (full text: https://anvil.st0o0.net/llms-full.txt)
  - Look conventions and library docs up with the `snotra` MCP tools (`search_docs`, `read_page`, `list_pages`) before fetching URLs; the sources are listed in `.snotra.json`.
  - Read the matching Anvil page before writing or changing code in an area. If the `anvil` Claude Code plugin is installed it hands the page over on the first edit per topic; otherwise read it yourself.
  - When delegating C# work to a subagent, state in the prompt that Anvil is binding.
  - Terp / Terp.Akka are the foundation library: use them before hand-rolling hosting,
    actor registration, actor lookup, backoff or entity regions. Rules:
    https://anvil.st0o0.net/terp/usage, API index: https://terp.noneedconcept.org/llms.txt
- **How FunkArr is built** (architecture, actors, flows, APIs, local dev, releasing):
  `docs/en/develop/` (German: `docs/develop/`), published at https://funkarr.st0o0.net/en/develop/.

## Hard rules

These rules are binding and repeat the most-violated parts of Anvil. They are not the whole of Anvil: read the matching page (snotra `read_page`) before working in an area.

### Always

- Every new enum starts with `Unknown = 0`; every member of a persistence enum has an explicit `int` value that is never changed, reused or reordered.
- Convert between enum types only with an exhaustive `switch` expression whose `_ => throw new ArgumentOutOfRangeException(...)` arm covers `Unknown`; never `(Target)(int)source`.
- Never use `string` for a value from a known finite set and never call `.ToString()` on an enum in a response.
- Never modify `.editorconfig` (no custom style or naming rules, no severity changes), add `<NoWarn>` or `#pragma warning disable`; fix the code. The build stays at 0 warnings; run `dotnet format` after editing `.cs` files.
- Add and remove packages only with `dotnet add package` / `dotnet remove package`, never by editing `.csproj` or `Directory.Packages.props` by hand.
- No `async void`, `.Result` or `.Wait()`; pass a `CancellationToken` through wherever the signature allows one; inject `TimeProvider`, never read `DateTime.Now` / `DateTime.UtcNow`.
- Tests assert the exact value (never only "not null" or "did not throw"), never use `Thread.Sleep` / `Task.Delay`, and pass `TestContext.Current.CancellationToken`.

Details: `/csharp/coding-standards/`, `/csharp/async-patterns/`, `/csharp/type-design/`, `/csharp/enum-conventions/`, `/testing/philosophy/`, `/testing/assertions/`, `/getting-started/project-scaffolding/`.

### Akka.NET

- Domain state lives in its own `sealed class <Actor>State` (never as fields on the actor), mutated only through `Apply(...)` overloads; reply with `GetSnapshot()`, never the state object.
- Never pass `IActorRef` as a constructor parameter; resolve actors with `Context.GetActor<TMarker>()` or `IActorRegistry`, and create actors with DI dependencies via `resolver.Props<T>()` (children: `Context.ResolveChildActor<T>(name)`).
- Use `PipeTo(Self, success:, failure:)` with a project-owned `XxxFailed(Exception Cause)` record; never `ContinueWith`.
- Akka.Streams: check the built-in stages first (for asking an actor the `.Ask<T>(actor, timeout)` stage); write a custom `GraphStage` or `SelectAsync` + `actor.Ask` only when no built-in stage does the job.
- Akka.Streams: stage lambdas use only their parameters and injected services; never close over actor fields, `Context`, `Sender` or other mutable state. A stream continues after a failing element only via Terp's `.ResumeOnError(log)`; never a silent resume strategy.
- Persistence: snapshot only `_state.GetPersistenceState()` at an interval (`LastSequenceNr % SnapshotInterval == 0`), never unconditionally; persistence DTOs are extend-only records. Never call `Persist`/`PersistAll` inside a `DeferAsync` callback: the events are written, but commands are no longer stashed and the actor stops processing commands afterwards.
- A backoff supervisor is optional; if a persistent actor is wrapped, use `BackoffOnStop`, never `BackoffOnFailure`; shard and region entities are never wrapped.
- Actors log with `ILoggingAdapter` (`Context.GetLogger()`), never `ILogger`; test actors with `TestProbe`s and never mock actors.

Details: `/akka/actor-design/`, `/akka/state-management/`, `/akka/messaging/`, `/akka/persistence/`, `/akka/streams/`, `/akka/supervision/`, `/akka/cluster/`, `/testing/actor-testing/`, `/observability/logging/`.

### API

- One static `{Feature}ApiEndpoints` class per feature with one `Map{Feature}Api(this WebApplication app)` method; the group root route is `"/"`, never `""`.
- Endpoint handlers are inline lambdas; `private static` handler methods and method group references (`MapGet("/", HandleList)`) are prohibited.
- A handler resolves the actor from `IActorRegistry`, asks it, and switches on the response to an `IResult`; no business logic in the lambda.
- API request/response records are separate from domain messages and mapped only through `ToApi()` / `ToMessage()` / `ToCommand()` extensions.
- API enums serialize as integers: no global `JsonStringEnumConverter`; handlers reject `Unknown` before mapping.
- Options: `AddOptions<T>().Bind(section).ValidateOnStart()` with a dedicated `IValidateOptions<T>` class, not an inline `.Validate(...)` lambda; never register `new MyOptions(...)` as a singleton.

Details: `/api/minimal-api/`, `/api/models-and-mapping/`, `/config/options-pattern/`, `/config/dependency-injection/`.

### Terp

- Use Terp before hand-rolling hosting, actor registration, actor lookup or backoff; check `https://terp.noneedconcept.org/llms.txt` before adding a helper.
- Configure the host with one `XxxSetup : ISetup<TTarget>` per concern, listed explicitly via `builder.Setups().Add<T>()` / `app.Setups().Add<T>()`; no registrations dumped in `Program.cs`.
- One actor system per host: a single class deriving from `ActorSystemSetup`; libraries declare actors with `IActorRegistration` (`services.AddActorRegistration<T>()`), applied with `builder.ApplyRegistrations(serviceProvider)` in `BuildSystem`.
- Find actors with `Context.GetActor<TMarker>()`, create them with `ResolveActor<T>()` / `Context.ResolveChildActor<T>(name)`; for per-entity actors use `WithEntityRegion<TKey>` with `IWithEntityId`, not a custom child-per-entity parent.
- Servus and Servus.Akka are retired: never add them to a project.

Details: `/terp/usage/`.

## Language

All code, specs, docs, and communication in English. No German.

## Solution structure

Multi-project solution with domain isolation:

```
src/
  FunkArr.slnx
  FunkArr/                        # Host: Program.cs, Startup, DI, Config
  FunkArr.Core/                   # Common types, Akka/Terp refs
  FunkArr.Api/                    # Internal REST API (Minimal APIs, OpenAPI-first)
  FunkArr.ArrApi/                 # Newznab + SABnzbd adapter (controller-based API)
  FunkArr.Search/                 # MediathekViewWeb query + release evaluation
  FunkArr.Download/               # Download pipeline, FFmpeg, subtitles, muxing
  FunkArr.RuleSet/                # Ruleset registry, models, GitHub sync, generator
  FunkArr.Scoring/                # Match scoring, stats, diagnostics
  FunkArr.History/                # Scoring history recording + stats aggregation
  FunkArr.Enrichment/             # TMDB + TVDB metadata enrichment
  FunkArr.Feed/                   # RSS feed ingest + feed store
  FunkArr.Messages/               # Commands, queries, responses (all domains)
  FunkArr.Persistence/            # DTOs (extend-only, versioned)
  FunkArr.UI/                     # Vue.js frontend (Vite + Tailwind)
  FunkArr.Search.Tests/
  FunkArr.Download.Tests/
  FunkArr.RuleSet.Tests/
  FunkArr.Scoring.Tests/
  FunkArr.History.Tests/
  FunkArr.Enrichment.Tests/
  FunkArr.Feed.Tests/
  FunkArr.Persistence.Tests/
  FunkArr.Api.Tests/
  FunkArr.ArrApi.Tests/
  FunkArr.IntegrationTests/
  FunkArr.Architecture.Tests/     # ArchUnit conventions
  FunkArr.Tests.Shared/           # Shared test infrastructure
```

## Architecture guardrails

- **Domain isolation.** Domain projects (Search, Download, RuleSet, Scoring, History,
  Enrichment, Feed) must not reference each other. Communication only through Messages.
- **Reference direction:** Host -> Api/ArrApi -> Domains -> Core -> Messages/Persistence.
  Never upward, never cross-domain.
- **Core bundles framework refs.** FunkArr.Core references Messages + Persistence and
  declares Akka/Terp NuGet packages. Domain projects reference only Core.
- **ArrApi is a thin adapter.** Translates Newznab/SABnzbd protocols to domain
  commands/queries. No business logic.
- **ArchUnitNET** tests enforce reference direction, naming conventions, and domain
  boundaries.

## Actor topology

```
SINGLETONS (Cluster Singleton)
├─ MediathekViewWebManager (non-persistent)                       [Search]
│  └─ Manages MediathekViewWeb API connection state
├─ SearchManager (non-persistent, IWithTimers)                    [Search]
│  └─ Orchestrates search across shard regions
├─ RuleSetResolver (non-persistent)                               [RuleSet]
├─ RuleSetManager (non-persistent)                                [RuleSet]
├─ RuleSetUpdater (non-persistent, IWithTimers)                   [RuleSet]
├─ DownloadManager (persistent)                                   [Download]
├─ DownloadScheduler (non-persistent, IWithTimers)                [Download]
├─ DownloadHistoryManager (persistent)                            [Download]
├─ ScoringManager (non-persistent)                                [Scoring]
│  └─ ScoringActor pool (child, via Context.ActorOf router)
├─ EnrichmentManager (non-persistent)                             [Enrichment]
│  ├─ TvdbEnrichmentActor pool (child, via ResolveChildActor)
│  └─ TmdbEnrichmentActor pool (child, via ResolveChildActor)
├─ StatsCollector (non-persistent)                                [History]
├─ FeedCrawlManager (persistent, IWithTimers)                     [Feed]
│  └─ FeedHarvestActor (child, long-lived, Akka.Streams pipeline)
└─ FeedStoreManager (persistent, IWithTimers)                     [Feed]

SHARD REGIONS (Sharded Entity)
├─ TvSearchWorker (non-persistent, per search request)            [Search]
├─ MovieSearchWorker (non-persistent, per search request)         [Search]
├─ TvEvaluationWorker (non-persistent, per evaluation)            [Search]
├─ MovieEvaluationWorker (non-persistent, per evaluation)         [Search]
├─ DownloadWorker (persistent, per download entity)               [Download]
├─ RuleSetWorker (non-persistent, per ruleset)                    [RuleSet]
└─ HistoryWorker (persistent, per scoring history entity)         [History]

LOCAL ENTITY REGIONS (Terp.Akka WithEntityRegion)
└─ TestScoringWorker (non-persistent, per ruleset test run)       [Scoring]
```

Adding, removing or renaming an actor or domain requires updating, in the same change:
this topology, the LikeC4 model (`docs/architecture/model.c4`, check with
`pnpm --dir docs exec likec4 validate architecture`), and the Actors page in both locales
(`docs/en/develop/actors.md`, `docs/develop/actors.md`).

## Build & test

All commands run from repo root (never cd into src/):

```powershell
dotnet build src/FunkArr.slnx
dotnet format src/FunkArr.slnx --verify-no-changes
```

Tests are xUnit v3 on Microsoft.Testing.Platform. Run the whole solution with
`dotnet test --solution FunkArr.slnx` from `src/`; run a single test project with `dotnet run --project <path>`:

```powershell
dotnet run --project src/FunkArr.Search.Tests/FunkArr.Search.Tests.csproj
dotnet run --project src/FunkArr.Download.Tests/FunkArr.Download.Tests.csproj
```

**NSubstitute** for mocking plain interfaces (e.g. `IDataFiles`, `IHttpClientFactory`)
instead of hand-rolled stub classes. Akka actors are never mocked this way - use
`TestProbe`/real actors (see `funkarr-test` skill). `Substitute.For<T>()` +
`sub.Member(Arg.Any<...>()).Returns(...)`; verify with `sub.Received(1).Method(...)`.

**Persistent actors in tests** always run on `InMemoryPersistence.Config` (`FunkArr.Tests.Shared`): `public XTests() : base(InMemoryPersistence.Config)`. A bare `TestKit` uses Akka's default local snapshot store, which writes `snapshots/` files into the test output directory; they survive the run and are replayed by the next one (found via mutation testing: mutants wrote snapshots that broke later runs).

Mutation testing (Stryker.NET, runs in Docker or with `--local` on the installed SDK, never part of the PR checks): `bash scripts/run-mutation.sh [Project] [--local]` (no argument: all targets in `src/mutation-targets.txt`). Config: `src/stryker-config.json`. Weekly in CI via `.github/workflows/mutation.yml`.

## Versioning

Version 0.x - breaking changes are fine without migration code or compatibility shims.
Revisit once version hits 1.0+.

## API path layout

- `/api` - Internal REST API for UI (FunkArr.Api, Minimal APIs, OpenAPI-first)
- `/index/api` - Newznab indexer API for Prowlarr/Sonarr/Radarr (FunkArr.ArrApi, controller-based API)
- `/download/api` - SABnzbd-compatible download client API (FunkArr.ArrApi, controller-based API)

## API conventions (FunkArr.Api)

### Endpoint files
- One static class per feature area: `{Feature}ApiEndpoints.cs`.
- One extension method `Map{Feature}Api(this WebApplication app)` per class.
- All handlers are inline lambdas. No `private static` handler methods
  (method group references prohibited). If a lambda grows too large, the
  logic belongs in the domain layer, not in a helper method.
- Constants (timeouts, JsonSerializerOptions) are `private static readonly`
  fields on the class  - that is the only non-lambda content.
- Exception: `SystemApiEndpoints` setup checks are co-located with the
  endpoint (self-contained health probes, no domain actor).

### Endpoint lambda shape
Every handler follows: (1) resolve actor(s) from `IActorRegistry`,
(2) Ask with a message (`request.ToMessage()`/`request.ToCommand()` if
mapping needed), (3) switch on response -> `IResult`. No business logic,
no multi-actor orchestration in the lambda body.

### Route paths
- Groups: `/api/{feature}` (plural for collections: `downloads`,
  `rulesets`; singular where natural: `mediathek`, `feed`, `system`,
  `setup`).
- Sub-resources use consistent nesting: queue operations under `/queue/`,
  history under `/history/`.
- Actions on a resource: `POST /resource/{id}/action`.
- Collection-level actions: `POST /resource/action`.
- Root of a group uses `"/"`, not `""`.

### Request and response models
- Organized in `Models/{Feature}/` subfolders: Downloads, RuleSets,
  Scoring, Feed, Mediathek, System, Setup, Shared. Namespace stays
  `FunkArr.Api.Models` (subfolders are for physical organization only).
- Shared types (`MediaType`, `OperationResult`, `ErrorResponse`) live
  in `Models/Shared/`.
- Enums live with the feature that owns them, not in a central `Enums.cs`.
- A file contains either request records or response records, not both
  (unless matched pair for a single endpoint).

### Enums over strings
- Request/response records use enum types for all known finite values.
  Never `string` for a value from a known set.
- API enums serialize as integers (no global `JsonStringEnumConverter`).
  Per-type string converters remain on SABnzbd enums and disk-model enums.
- Query parameters that represent enums bind directly as the enum type.
- Only exception: values passed through 1:1 to an external API (e.g.
  MediathekViewWeb `SortBy`/`SortOrder`).
- Response records never use `.ToString()` on enum values.
- `DateTimeOffset` stays `DateTimeOffset`, never `.ToString("o")`.
  `TimeOnly` stays `TimeOnly`, never `.ToString("HH:mm")`.

### Mapping extensions
- Live in `Extensions/{Feature}MappingExtensions.cs`.
- `ToApi()` for domain -> API model, `ToMessage()`/`ToCommand()` for
  API -> domain.
- Enum mapping via exhaustive switch (per enum-conventions rules).
- These are the only non-inline code the endpoint layer calls besides
  `IActorRegistry.GetAsync` and `actor.Ask`.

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
- **Backoff** - `props.BackoffOnFailure(...)` (Terp.Akka) and
  `Terp.Resilience.Backoff.Create(...).DelayWithJitter(...)`.

Do NOT use:
- `HandlerRegistry` - use `Receive<T>()` directly.
- `ActorRef<T>` - use `IActorRef` + `IActorRegistry`.
- Concurrency utils (`NamedSemaphoreSlimStore`, etc.).

## FunkArr-specific C# extensions

- **Never modify `.editorconfig`** to silence naming or style warnings. Fix the
  code to match, not the other way around.
- Tests pass `TestContext.Current.CancellationToken` to every call that accepts a
  `CancellationToken` (xUnit1051). The analyzer's code fix can apply it:
  `dotnet format analyzers src/FunkArr.slnx --diagnostics xUnit1051 --severity info`.

## FunkArr-specific enum extensions

- **Persistence enums have explicit `int` values.** Every member of every enum in
  `FunkArr.Persistence` is assigned a value (`Show = 0, Movie = 1`), starting at 0.
  Values are a stored contract: never change, reuse, or reorder them. New members get
  a new, unused value (gaps are fine, e.g. `PersistedSearchSource.Feed = 4`).
- **Every new enum starts with an explicit `Unknown = 0` member**, in every project
  (Api, ArrApi, Messages, Persistence). Existing Persistence enums keep
  their stored values (`Show = 0`) and are not renumbered.
- **No `[JsonStringEnumMemberName]` on API enums.** API enums serialize as integers.
  Never put serialization attributes on `FunkArr.Messages` or `FunkArr.Persistence` enums.

## Meters by domain

| Domain     | Meter               | Instruments |
|------------|---------------------|-------------|
| Download   | `FunkArr.Download`  | completed, failed, duration, bytes, enqueued, cancelled, retries, move_failed, queue_size, active, paused, schedule_enabled |
| Search     | `FunkArr.Search`    | requests, matches, no_match, duration, evaluations, evaluation_duration, timeouts, failed, mediathek_errors, results_per_request |
| Scoring    | `FunkArr.Scoring`   | accepted, rejected, duration, runs, regex_timeouts, no_config |
| Enrichment | `FunkArr.Enrichment`| requests, failed, duration, items_enriched, cache_entries |
| History    | `FunkArr.History`   | recordings, trimmed, queries |
| Feed       | `FunkArr.Feed`      | crawls, probes_unchanged, items_seen, unmatched, published, rejected, gaps, crawl_duration, entries |
| RuleSet    | `FunkArr.RuleSet`   | loaded, removed, active, update_checks, updates_applied, update_errors, validation_errors, scans, file_events |

## Dev environment

Run via `docker compose -f docker-compose.dev.yml up -d --build`, never `dotnet run`.
Ports: FunkArr 6969, Sonarr 8989, Radarr 7878, Prowlarr 9696. Frontend uses pnpm.
Manual E2E test plan: `src/FunkArr.UI/e2e/E2E-TEST-PLAN.md` (run via the `e2e-verify` skill).

## References

- MediathekViewWeb API: https://mediathekviewweb.de/
- Newznab API spec: https://newznab.readthedocs.io/
- SABnzbd API spec: https://sabnzbd.org/wiki/advanced/api
