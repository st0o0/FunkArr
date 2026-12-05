## Why

Line coverage says which code the tests execute, not whether they would notice a wrong result. A first Stryker.NET baseline showed the gap: with actors left out, `FunkArr.RuleSet` scored 51%, `FunkArr.Search` 60%, `FunkArr.Enrichment` 62.5%, `FunkArr.Scoring` 64% and `FunkArr.Download` 67%, with most survivors in pure logic (rule set merging, disk model mapping, evaluation state, the scoring engine, subtitle formats). Anvil already names Stryker.NET as the mutation testing tool; FunkArr, its reference implementation, had no setup for it.

## What Changes

- Add Stryker.NET as a local tool with one shared configuration, a target list, a run script (Docker by default, `--local` on the installed SDK) and a weekly GitHub Actions workflow
- Exclude actor classes, options classes, setup classes and string mutations from mutation, following Anvil; actor logic stays covered through the `*State` classes
- Add unit tests for the surviving mutants in Scoring, RuleSet, Search, Enrichment, Download and ArrApi until every target clears the 65% break threshold with margin (all targets end between 84% and 97%)
- Run persistent actors in `FeedCrawlManagerTests`, `FeedStoreManagerTests` and `HistoryWorkerTests` on the shared in-memory persistence config: mutants made them write snapshot files into the test output directory, and those files broke every later test run
- Document the workflow in `AGENTS.md`, the `funkarr-test` skill and the local development page (both locales)

## Capabilities

### New Capabilities

- `mutation-testing`: Stryker.NET setup (tool, configuration, targets, run script, scheduled workflow), the exclusion rules, the score thresholds, and the rule that tests of persistent actors use in-memory persistence

### Modified Capabilities

_(none - test and tooling change only, no production behavior changes)_

## Impact

- **Tooling**: `dotnet-tools.json` gains `dotnet-stryker`; new `src/stryker-config.json`, `src/mutation-targets.txt`, `scripts/run-mutation.sh`; `.gitignore` ignores `StrykerOutput/`
- **CI**: new `.github/workflows/mutation.yml` (weekly schedule and manual dispatch, never on pull requests)
- **Tests**: new and extended test files in `FunkArr.Scoring.Tests`, `FunkArr.RuleSet.Tests`, `FunkArr.Search.Tests`, `FunkArr.Enrichment.Tests`, `FunkArr.Download.Tests`, `FunkArr.ArrApi.Tests`; `FunkArr.Feed.Tests` references `FunkArr.Tests.Shared`; `FunkArr.Search.Tests` references NSubstitute
- **Docs**: `AGENTS.md`, `.claude/skills/funkarr-test/SKILL.md`, `docs/develop/local-development.md`, `docs/en/develop/local-development.md`
- **No production code changes**
