# feed-eval-gate Specification

## Purpose

Defines how the evaluation and gating logic of the feed harvest lives as instance methods on pipeline records.

## Requirements

### Requirement: Item groups are evaluated via EvaluateAsync

`ItemGroup.EvaluateAsync(IActorRef eval, TimeSpan timeout)` SHALL route to TvEval or MovieEval based on MediaType, build an EvaluateSeries or EvaluateMovies message from group data, and return `Task<ScoredGroup>` (the Ask result mapped). Evaluation parallelism SHALL be provided via `SelectAsyncUnordered(4)` in the stream; groups are independent, so order does not matter.

#### Scenario: Group routed by media type
- **WHEN** an ItemGroup is evaluated
- **THEN** it is sent to TvEval or MovieEval according to its MediaType and a ScoredGroup is returned

### Requirement: Scored groups are gated

`ScoredGroup.Gate(double minConfidence)` SHALL match scored results back to source MediathekItems via URL, reject items with the reasons LowConfidence, MissingEpisode, MissingId, UnknownSource or MissingTimestamp, build FeedEntry records for accepted items (StableId via SHA256), and return `GatedResult(accepted[], seenCount, unmatchedCount, rejectedByReason)`.

#### Scenario: Low confidence item rejected
- **WHEN** a scored result has a confidence below minConfidence
- **THEN** the item is rejected with LowConfidence and counted in rejectedByReason

#### Scenario: Accepted item becomes a feed entry
- **WHEN** a scored result passes all gate checks
- **THEN** a FeedEntry with a SHA256-based StableId is included in Accepted

### Requirement: RejectionReason enum is unchanged

The RejectionReason enum SHALL remain unchanged.

#### Scenario: Existing reasons retained
- **WHEN** the gate rejects an item
- **THEN** it uses the existing RejectionReason values

### Requirement: Pipeline record types

The pipeline types SHALL be:

```
ItemGroup(string RuleSetId, MediaType MediaType, ExternalIds Ids,
          MediathekItem[] Items)
  method: EvaluateAsync(eval, timeout) → Task<ScoredGroup>

ScoredGroup(ItemGroup Source, SearchResultItem[] Results)
  method: Gate(minConfidence) → GatedResult

GatedResult(FeedEntry[] Accepted, int SeenCount, int UnmatchedCount,
            IReadOnlyDictionary<RejectionReason, int> RejectedByReason)
```

#### Scenario: Evaluate then gate
- **WHEN** an ItemGroup is evaluated and the resulting ScoredGroup is gated
- **THEN** the result is a GatedResult carrying Accepted, SeenCount, UnmatchedCount and RejectedByReason
