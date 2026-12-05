# feed-crawl-lifecycle Specification

## Purpose

Defines the lifecycle and messages of the FeedCrawlManager and FeedHarvestActor, which use a thin tell-and-receive pattern with no Become states.

## Requirements

### Requirement: FeedCrawlManager has a single state

The FeedCrawlManager SHALL have no Become states and SHALL always be in one state, handling messages as follows:

```
Receive<Tick>              → if enabled && !_harvesting: tell harvester
Receive<StartFeedCrawl>    → if !_harvesting: tell harvester
Receive<OptionsChanged>    → update state, reschedule if interval changed
Receive<QueryFeedCrawlStatus> → reply with status
Receive<HarvestCompleted>  → persist cursor, record telemetry
Receive<HarvestUnchanged>  → record unchanged telemetry
Receive<HarvestFailed>     → persist failure, track consecutive failures
Receive<Snapshot/Delete*>  → standard persistence cleanup
```

#### Scenario: Tick while idle
- **WHEN** the Manager receives Tick, the feed is enabled and no harvest is running
- **THEN** it tells the harvester to start

#### Scenario: Harvest completed
- **WHEN** the Manager receives HarvestCompleted
- **THEN** it persists the cursor and records telemetry

### Requirement: Harvest guard prevents overlapping runs

The `_harvesting` flag SHALL be set to true when StartHarvest is sent and set to false when any harvest response arrives. This prevents overlapping runs.

#### Scenario: Start requested while harvesting
- **WHEN** the Manager receives Tick or StartFeedCrawl while `_harvesting` is true
- **THEN** no further StartHarvest is sent

#### Scenario: Response clears the guard
- **WHEN** any harvest response arrives
- **THEN** `_harvesting` is set to false

### Requirement: Cursor persistence

The Manager SHALL persist FeedCursorAdvanced on Completed/CompletedWithGap and FeedRunFailed on failure (with consecutive failure counter). It SHALL force-advance the cursor after MaxConsecutiveFailures (3) and SHALL snapshot every 20 events.

#### Scenario: Consecutive failures reach the limit
- **WHEN** harvests fail MaxConsecutiveFailures (3) times in a row
- **THEN** the cursor is force-advanced

### Requirement: Timer scheduling

The Manager SHALL use StartSingleTimer on startup (30s delay) and after each run (interval). The interval SHALL come from FeedOptions and SHALL be updated on OptionsChanged.

#### Scenario: Interval changed
- **WHEN** OptionsChanged carries a different interval
- **THEN** the Manager reschedules with the new interval

### Requirement: FeedHarvestActor has a single handler

The FeedHarvestActor SHALL have no Become states and a single handler:

```
Receive<StartHarvest>  → build stream → PipeTo(Sender)
```

The stream pipeline SHALL handle all phases internally. On completion, the materialized result SHALL be sent to the Manager via PipeTo.

#### Scenario: Harvest result piped to Manager
- **WHEN** the stream completes
- **THEN** the materialized result is sent to the Manager via PipeTo

### Requirement: Internal feed messages

The Feed domain SHALL use the following internal messages:

```
StartHarvest(long Cursor, FeedOptions Options)

abstract record HarvestResponse
├── HarvestCompleted(IngestSummary Summary)
├── HarvestUnchanged
└── HarvestFailed(string Reason)
```

#### Scenario: Harvest responses
- **WHEN** a harvest ends
- **THEN** the harvester answers with HarvestCompleted, HarvestUnchanged or HarvestFailed

### Requirement: IngestSummary replaces CrawlResult

`IngestSummary` SHALL replace CrawlResult and SHALL be defined as:

```
IngestSummary(
    CrawlOutcome Status, long ListTimestamp,
    int ItemsFound, int Accepted, int Unmatched,
    bool Truncated, TimeSpan Duration, string? Error)
```

#### Scenario: Completed harvest summary
- **WHEN** HarvestCompleted is sent
- **THEN** it carries an IngestSummary

### Requirement: CrawlOutcome enum is unchanged

The CrawlOutcome enum SHALL remain unchanged from the Messages layer: Unknown = 0, Completed = 1, CompletedWithGap = 2, Unchanged = 3, Failed = 4.

#### Scenario: Enum values
- **WHEN** CrawlOutcome is used
- **THEN** its values are Unknown = 0, Completed = 1, CompletedWithGap = 2, Unchanged = 3, Failed = 4
