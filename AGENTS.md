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
`TestProbe`/real actors. `Substitute.For<T>()` +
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

## Dev environment

Run via `docker compose -f docker-compose.dev.yml up -d --build`, never `dotnet run`.
Ports: FunkArr 6969, Sonarr 8989, Radarr 7878, Prowlarr 9696. Frontend uses pnpm.
Manual E2E test plan: `src/FunkArr.UI/e2e/E2E-TEST-PLAN.md` (run via the `e2e-verify` skill).

## Area guides

Area-specific rules and architecture live in `.claude/rules/`. Claude Code loads a file
automatically when it reads or edits a matching path; every other agent reads the matching
file before working in that area.

| Working on | Read |
|------------|------|
| Actors in any domain project, actor system setup | `akka.md` (FunkArr Akka extensions, Terp usage) and `actor-topology.md` (topology, what to update when it changes) |
| Internal REST API (`FunkArr.Api`), Newznab/SABnzbd adapter (`FunkArr.ArrApi`) | `api.md` |
| Any C# under `src/` | `csharp-extensions.md` (editorconfig, xUnit1051, enum rules) |
| Meters and telemetry | `metrics.md` |

## References

- MediathekViewWeb API: https://mediathekviewweb.de/
- Newznab API spec: https://newznab.readthedocs.io/
- SABnzbd API spec: https://sabnzbd.org/wiki/advanced/api
