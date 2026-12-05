# feed-page-fetch Specification

## Purpose

Defines the sequential page fetch via a Source.UnfoldAsync loop, page filtering and topic grouping of the feed harvest.

## Requirements

### Requirement: Sequential page fetch

Page fetch SHALL be sequential via `Source.UnfoldAsync`:

- One page at a time, offset-based pagination
- Default PageSize=1000, MaxPages=20 (from FeedOptions)
- Pages sorted by filmlisteTimestamp desc (newest first, walk backward)

The MediathekViewWebManager has an internal `Source.Queue` with `maxConcurrent=3`. Regardless of how many concurrent Asks are sent, only 3 HTTP requests execute in parallel. The previous pool (4 actors) and stream dispatch added overhead without additional throughput.

Sequential fetch also enables correct early termination: items are sorted by timestamp, so as soon as an item's timestamp <= lower bound, all remaining items are older and `ReachedEnd = true`.

Normal operation (15-min interval): 1-3 pages, <1s total. Catch-up after downtime: up to 20 pages.

#### Scenario: Early termination
- **WHEN** a fetched page contains an item with timestamp <= lower bound
- **THEN** ReachedEnd is true and no further page is fetched

#### Scenario: Page limit
- **WHEN** MaxPages pages have been fetched
- **THEN** the fetch loop stops

### Requirement: Page filtering

`FilterPage(response, ctx)` SHALL be a private static method on FeedHarvestActor that:

1. Extracts items from QueryMediathekCompleted response
2. Filters to window: `LowerBound < filmlisteTimestamp <= UpperBound`
3. Skips items without any video URL (UrlVideoHd/UrlVideo/UrlVideoLow)
4. Skips items with timestamp > lead limit (90 days ahead)
5. Deduplicates by StableId (SHA256 of channel + URL)
6. Sets `ReachedEnd = true` if any item has timestamp <= LowerBound or if returned items < PageSize

It SHALL return `(MediathekItem[] items, bool reachedEnd)`.

#### Scenario: Item without video URL
- **WHEN** an item has none of UrlVideoHd, UrlVideo or UrlVideoLow
- **THEN** it is skipped

#### Scenario: Short page
- **WHEN** fewer items than PageSize are returned
- **THEN** ReachedEnd is true

### Requirement: Topic grouping

`GroupByTopic(items, targets)` SHALL be a private static method on FeedHarvestActor that:

1. Looks up `item.Topic` in the target map for each item
2. Groups matched items by RuleSetId
3. Counts items without a matching topic as unmatched
4. Returns `IReadOnlyList<ItemGroup>`

#### Scenario: Unmatched topic
- **WHEN** an item's topic is not in the target map
- **THEN** the item is counted as unmatched and is not part of any group

### Requirement: Removed pool-based fetch

The following SHALL NOT be used any more:

- SmallestMailboxPool dispatch
- FeedCrawlPageActor fetch logic
- MaxConcurrency / PagePrefetch options (no longer used)
- Pool resize via AdjustPoolSize

#### Scenario: No pool dispatch
- **WHEN** pages are fetched
- **THEN** no pool router or pool resizing is involved
