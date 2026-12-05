# mutation-testing Specification

## Purpose
Mutation testing with Stryker.NET: the pinned tool, the shared configuration and its exclusions, the target list, the run script, the scheduled workflow, and the rules for handling surviving mutants and for persistence in actor tests.

## Requirements
### Requirement: Stryker.NET as a pinned local tool

The repository SHALL provide Stryker.NET as a local .NET tool with a pinned version in the tool manifest, so developers and CI use the same version.

#### Scenario: Tool restore
- **WHEN** `dotnet tool restore` runs against the repository's tool manifest
- **THEN** `dotnet-stryker` SHALL be installed in the pinned version

### Requirement: Shared mutation configuration

Mutation settings SHALL live in `src/stryker-config.json` and apply to every target: the Microsoft Testing Platform runner, the thresholds `high` 80, `low` 65 and `break` 65, and the exclusions.

#### Scenario: Score below the break threshold
- **WHEN** a target's mutation score is below 65%
- **THEN** the run for that target SHALL fail

#### Scenario: Excluded code is not mutated
- **WHEN** a target is mutated
- **THEN** actor classes, `*Options.cs`, `*OptionsValidator.cs`, `ServiceCollectionExtensions.cs`, `*Setup.cs`, `Telemetry.cs` and `AssemblyMarker.cs` SHALL NOT be mutated
- **AND** string literal mutations SHALL NOT be generated

#### Scenario: State classes are mutated
- **WHEN** a target contains an actor with a `*State` class
- **THEN** the `*State` class SHALL be mutated

### Requirement: Target list

The mutated projects SHALL be listed in `src/mutation-targets.txt`, one project per line, with `#` comment lines allowed. The test project of a target SHALL be `<Project>.Tests`.

#### Scenario: Listed targets
- **WHEN** the target list is read
- **THEN** it SHALL contain `FunkArr.Scoring`, `FunkArr.RuleSet`, `FunkArr.Search`, `FunkArr.Feed`, `FunkArr.Enrichment`, `FunkArr.Download`, `FunkArr.History` and `FunkArr.ArrApi`

### Requirement: Run script

`scripts/run-mutation.sh [Project] [--local]` SHALL run mutation testing for one project or, without a project argument, for every target in the list, and SHALL exit non-zero when any target fails.

#### Scenario: Single target in Docker
- **WHEN** the script runs with a project name and without `--local`
- **THEN** it SHALL mutate that project inside the .NET SDK container
- **AND** write the reports to `src/<Project>.Tests/StrykerOutput/`

#### Scenario: All targets
- **WHEN** the script runs without a project name
- **THEN** it SHALL mutate every project in `src/mutation-targets.txt` and print a summary with the failed projects

#### Scenario: Local mode
- **WHEN** the script runs with `--local`
- **THEN** it SHALL run the tool on the installed SDK without Docker
- **AND** on Windows it SHALL point MSBuild at the SDK selected by `global.json`

#### Scenario: Reports are not tracked
- **WHEN** a mutation run has written its reports
- **THEN** `StrykerOutput/` SHALL be ignored by git

### Requirement: Scheduled mutation workflow

A GitHub Actions workflow SHALL run mutation testing weekly and on manual dispatch, and SHALL NOT run on pull requests.

#### Scenario: Weekly run
- **WHEN** the schedule fires
- **THEN** one job per target in `src/mutation-targets.txt` SHALL run, independent of the other targets' results

#### Scenario: Manual run for one project
- **WHEN** the workflow is dispatched with a project name
- **THEN** only that project SHALL be mutated

#### Scenario: Results are visible
- **WHEN** a target's job finishes, whether it passed or failed
- **THEN** the mutation report SHALL be added to the job summary and uploaded as an artifact

### Requirement: Mutants are handled by tests, not by production changes

A surviving mutant SHALL be handled by adding or strengthening a test, or by explaining why it is equivalent. Production code SHALL NOT be restructured to kill a mutant.

#### Scenario: Killable mutant
- **WHEN** a mutant in a targeted pure-logic file survives and changes observable behavior
- **THEN** a test asserting the exact value SHALL be added

#### Scenario: Equivalent mutant
- **WHEN** a surviving mutant cannot change observable behavior
- **THEN** it SHALL be left alone and the reason recorded

### Requirement: Persistent actor tests use in-memory persistence

A test class that creates a persistent actor SHALL pass `InMemoryPersistence.Config` to the `TestKit` base constructor, so no journal or snapshot data reaches the file system.

#### Scenario: No snapshot files after a run
- **WHEN** the unit tests or a mutation run have finished
- **THEN** the test output directories SHALL contain no snapshot files

#### Scenario: Runs are independent
- **WHEN** the same test project runs twice in a row
- **THEN** the second run SHALL NOT recover state written by the first

