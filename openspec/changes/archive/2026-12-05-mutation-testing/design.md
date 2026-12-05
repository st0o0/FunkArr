## Context

FunkArr has around 2,500 unit tests on xUnit v3 with the Microsoft Testing Platform runner. njord, the reference project named in the OpenSpec config, already runs Stryker.NET with a shared configuration, a target list, a run script and a weekly workflow. This change brings the same setup to FunkArr and closes the test gaps the first baseline exposed.

## Anvil pages that apply

- `/testing/mutation-testing/`: tool, what to target and what to avoid, thresholds, equivalent mutants, weekly CI. Followed, with the one deviation listed below.
- `/testing/philosophy/` and `/testing/assertions/`: new tests assert exact values, use no sleeps or delays and pass `TestContext.Current.CancellationToken`.
- `/testing/actor-testing/`: actors are not mutation targets and are never mocked; new tests that need an actor use real actors with `TestProbe`s.
- `/akka/persistence/`: persistent actors under test run on in-memory journal and snapshot store.

## Goals / Non-Goals

**Goals:**

- One command to mutate a single project or all targets, identical locally and in CI
- Every target above the break threshold, so the scheduled run is green from the first week
- Surviving mutants either killed by a test or explained as equivalent

**Non-Goals:**

- Mutating actors, the host, `FunkArr.Api`, `FunkArr.Messages` or `FunkArr.Persistence`
- Running mutation testing on pull requests
- Changing production code to kill a mutant

## Decisions

### One shared configuration and a target list

`src/stryker-config.json` holds the runner (`mtp`), reporters, thresholds and the `mutate` exclusions. `src/mutation-targets.txt` lists the projects; the test project is always `<Project>.Tests`. `scripts/run-mutation.sh [Project] [--local]` runs one target or all of them.

Deviation from Anvil: the page describes one `stryker-config.json` per test project. FunkArr uses one shared file plus a target list, as njord does. Reason: eight targets share every setting, and a single file keeps thresholds and exclusions from drifting apart. The project and test project are passed on the command line by the script.

### Targets

Scoring, RuleSet, Search, Feed, Enrichment, Download, History and ArrApi. Not targeted: `FunkArr.Api` (thin endpoint lambdas), `FunkArr.Messages` and `FunkArr.Persistence` (data-only records), `FunkArr.Core` (no test project), the host.

### Exclusions

- Actor classes, listed by file name. They are timing-sensitive under mutation and Anvil excludes them; their domain logic lives in the `*State` classes, which are mutated.
- `*Options.cs`, `*OptionsValidator.cs`, `ServiceCollectionExtensions.cs`, `*Setup.cs`, `Telemetry.cs`, `AssemblyMarker.cs`.
- The `string` mutator: log and wire text mutations are noise.

### Thresholds

`high: 80`, `low: 65`, `break: 65`, the Anvil starting values. The break threshold is raised later, once the scores have been stable for a while.

### Running

Default is the .NET SDK container, which works on every platform with Docker and matches CI. `--local` runs the tool on the installed SDK. On Windows, Stryker's project analysis picks Visual Studio's MSBuild, which cannot resolve an SDK installed outside `Program Files`; the script therefore points `MSBUILD_EXE_PATH` and `MSBuildSDKsPath` at the SDK that `global.json` selects.

### CI

`.github/workflows/mutation.yml` runs weekly and on manual dispatch, never on pull requests. A discover job turns the target list into a matrix; each matrix job runs the script with `--local`, adds the Markdown report to the job summary and uploads the reports. The project name reaches the shell through an environment variable, not through direct expression interpolation.

### Killing mutants

Tests only. Where a mutant is equivalent (for example a guard whose removal falls through to an identical result), it is left alone and recorded with the change; no `// Stryker disable` comments were needed. Logger assertions use a capturing logger where the rendered message matters, because NSubstitute cannot read the generic `ILogger.Log<TState>` state; `HttpMessageHandler` doubles stay hand-rolled because `SendAsync` is protected.

### Persistent actors use in-memory persistence

A bare `TestKit` uses Akka's local snapshot store, which writes to `snapshots/` in the test output directory. Under mutation a changed snapshot condition wrote files there, and every later run of `FunkArr.Feed.Tests` replayed them and failed. `FeedCrawlManagerTests`, `FeedStoreManagerTests` and `HistoryWorkerTests` now pass `InMemoryPersistence.Config` to the `TestKit` base constructor, like the Download actor tests already did. The rule is written down in `AGENTS.md` and the `funkarr-test` skill.

## Risks / Trade-offs

- **Run time**: a full run takes about 25 minutes sequentially. Mitigated by the weekly schedule and the per-project matrix.
- **`FfmpegProcess.ExecuteAsync`** has no seam for a fake session, so its success and cancellation branches stay uncovered. Tests that start a real ffmpeg were tried and removed: their result depends on whether ffmpeg is installed.
- **One static mutant** (`RuleSetValidator.LoadSchema`) is never activated by the MTP runner and is reported as surviving.
- **Preview runner**: Stryker's Microsoft Testing Platform runner is marked as preview; a regression there shows up as a failed scheduled run, not as a wrong merge gate.
