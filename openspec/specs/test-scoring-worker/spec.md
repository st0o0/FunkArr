## Purpose

TestScoringWorker per-request entity actor for test scoring with optional enrichment. TBD: refine.

## Requirements

### Requirement: TestScoringWorker is a per-request entity actor

`TestScoringWorker` SHALL be registered as the entity region `ITestScoringRegion` and SHALL handle a single `TestScoreWithEnrichment` request. After sending its response it SHALL passivate itself by telling its parent `Passivate(PoisonPill.Instance)`.

#### Scenario: Worker passivates after replying
- **WHEN** the worker has sent a `TestScoreWithEnrichmentResponse` to the requester
- **THEN** it tells its parent `Passivate(PoisonPill.Instance)`

### Requirement: TestScoringWorker scores first and enriches only when configured

The worker SHALL ask the ScoringManager to score the candidates with `TestScoreItems` and SHALL reply with `TestScoreWithEnrichmentCompleted` carrying the item traces. It SHALL request episode enrichment only for a show with TVDB configuration and movie enrichment only for a movie with an external ID, and only for matched candidates.

#### Scenario: No enrichment config
- **WHEN** scoring completes and the request carries no enrichment config
- **THEN** the worker replies with `TestScoreWithEnrichmentCompleted` containing the unmodified item traces

#### Scenario: Enrichment is merged into the traces
- **WHEN** scoring completes for a show with TVDB configuration and the EnrichmentManager returns `EnrichEpisodesCompleted`
- **THEN** the worker merges the enrichment into the item traces and replies with `TestScoreWithEnrichmentCompleted`

#### Scenario: Enrichment failure falls back to scoring result
- **WHEN** the enrichment request fails or does not return a completed response
- **THEN** the worker replies with `TestScoreWithEnrichmentCompleted` containing the item traces from scoring

#### Scenario: Scoring failure
- **WHEN** the scoring request fails
- **THEN** the worker logs a warning and replies with `TestScoreWithEnrichmentFailed`
