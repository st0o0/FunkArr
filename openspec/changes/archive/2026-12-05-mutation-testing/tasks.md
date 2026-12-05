## 1. Setup

- [x] 1.1 Read the Anvil pages `/testing/mutation-testing/`, `/testing/philosophy/`, `/testing/assertions/`, `/testing/actor-testing/`
- [x] 1.2 Add `dotnet-stryker` 5.2.0 to the tool manifest with `dotnet tool install`
- [x] 1.3 Add `src/stryker-config.json` (MTP runner, thresholds 80/65/65, exclusions) and `src/mutation-targets.txt`
- [x] 1.4 Add `scripts/run-mutation.sh` (Docker by default, `--local` on the installed SDK, MSBuild path fix for Windows)
- [x] 1.5 Add `.github/workflows/mutation.yml` (weekly and manual dispatch, matrix from the target list, job summary, report artifact)
- [x] 1.6 Ignore `StrykerOutput/` in `.gitignore`

## 2. Baseline and exclusions

- [x] 2.1 Run a baseline for all eight targets
- [x] 2.2 Exclude the 25 actor classes from mutation and note the reason in the target list

## 3. Tests for surviving mutants

- [x] 3.1 Scoring: filter, identification, telemetry and `TestScoringWorkerState` tests
- [x] 3.2 RuleSet: merger, disk model mapping, validator, enum mapping, store, resolver/manager/worker state tests
- [x] 3.3 Search: evaluation state, scene release, release display, search worker state, source info, Mediathek client, query builder and variant detector tests
- [x] 3.4 Enrichment: episode and movie enricher matching, TVDB and TMDB client behavior tests
- [x] 3.5 Download: subtitle formats, subtitle downloader, history and manager state, worker state, route filter, remuxer routing tests
- [x] 3.6 ArrApi: Newznab search, controllers, feed cache, SABnzbd services and response mapper tests
- [x] 3.7 Review the new tests against the AGENTS.md test rules; argue every remaining mutant as equivalent or unreachable

## 4. Persistent actor tests

- [x] 4.1 Read the Anvil page `/akka/persistence/`
- [x] 4.2 Run `FeedCrawlManagerTests`, `FeedStoreManagerTests` and `HistoryWorkerTests` on `InMemoryPersistence.Config`; reference `FunkArr.Tests.Shared` from `FunkArr.Feed.Tests`

## 5. Documentation

- [x] 5.1 Document mutation testing and the in-memory persistence rule in `AGENTS.md`
- [x] 5.2 Add the persistent actor section to the `funkarr-test` skill
- [x] 5.3 Add a mutation testing section to `docs/develop/local-development.md` and `docs/en/develop/local-development.md`

## 6. Validation

- [x] 6.1 `dotnet build src/FunkArr.slnx` with 0 warnings
- [x] 6.2 `dotnet format src/FunkArr.slnx --verify-no-changes`
- [x] 6.3 `dotnet test --solution FunkArr.slnx` from `src/`: all tests pass
- [x] 6.4 Every target scores above the break threshold; no snapshot files remain in the test output directories after a run
- [x] 6.5 Workflow checked with actionlint and its run and summary steps simulated in the SDK container
