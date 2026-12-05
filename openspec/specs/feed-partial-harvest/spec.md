# feed-partial-harvest Specification

## Purpose

Defines partial failure handling with the stream architecture of the feed harvest.

## Requirements

### Requirement: Page failure fails the stream

With sequential page fetch via UnfoldAsync, a page failure SHALL fail the stream entirely. There is no partial collection because pages are processed one at a time; a failed page stops the loop.

#### Scenario: Page failure stops the loop
- **WHEN** fetching a page fails during the UnfoldAsync loop
- **THEN** the stream fails and no further pages are fetched

### Requirement: Consequences of stream-level page failure

Partial harvest (CompletedWithGap from page failures) SHALL NOT be possible in the fetch phase. CompletedWithGap SHALL still be used for truncated windows (cursor too far behind, maxCatchUp applied). The Manager's consecutive failure tracking (MaxConsecutiveFailures=3 before cursor force-advance) SHALL remain unchanged and handle repeated failures.

#### Scenario: Gap only from truncated window
- **WHEN** a harvest completes with CompletedWithGap
- **THEN** the cause is a truncated window (maxCatchUp applied), not a failed page

#### Scenario: Repeated failures
- **WHEN** harvests fail repeatedly
- **THEN** the Manager's consecutive failure tracking force-advances the cursor after MaxConsecutiveFailures (3)

### Requirement: Evaluation failures

Individual evaluation group failures within a successfully fetched set of pages SHALL be handled in one of the following ways:

- EvaluateAsync can use `.Recover()` on the Ask Task to return a ScoredGroup with empty results instead of failing the stream
- Or: let eval failures fail the stream (simpler, consistent with page failure behavior)

#### Scenario: Evaluation group fails
- **WHEN** an evaluation group fails after its pages were fetched successfully
- **THEN** the failure is either recovered into a ScoredGroup with empty results or fails the stream, consistent with page failure behavior
