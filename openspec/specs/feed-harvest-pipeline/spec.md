# feed-harvest-pipeline Specification

## Purpose

Defines the Akka.Streams pipeline inside FeedHarvestActor.

## Requirements

### Requirement: Stream graph

The pipeline inside FeedHarvestActor SHALL be the following stream graph:

```
Source.Single(cursor)
  │
  ├─ SelectAsync(1)         Probe: Ask Mediathek for listTimestamp
  ├─ Select                  Extract timestamp or -1 (unchanged)
  ├─ Where(ts > 0)           Short-circuit if unchanged → empty stream
  │
  ├─ SelectAsync(1, async)   Resolve: Ask RuleSetResolver, build Resolved
  │
  ├─ ConcatMany(ctx =>       Harvest scope: ctx (Resolved) available
  │   │
  │   ├─ UnfoldAsync          Page loop (sequential)
  │   │   Ask Mediathek per page, FilterPage, stop on ReachedEnd/MaxPages
  │   │
  │   ├─ SelectMany           GroupByTopic → ItemGroup[]
  │   │
  │   ├─ SelectAsyncUnordered(4)  Evaluate per group
  │   │   group.EvaluateAsync → ScoredGroup
  │   │
  │   ├─ Select               scored.Gate(minConfidence) → GatedResult
  │   │
  │   ├─ Aggregate            Collect into HarvestAccumulator
  │   │
  │   └─ SelectAsync(1, async)  Publish to FeedStore
  │  )
  │
  ├─ Sink.FirstOrDefault     One result or null
  └─ PipeTo(Sender)          HarvestCompleted | HarvestUnchanged | HarvestFailed
```

#### Scenario: Full harvest run
- **WHEN** the probe reports a newer listTimestamp
- **THEN** the pipeline resolves, fetches, groups, evaluates, gates, aggregates and publishes, and the result is piped to the Sender

### Requirement: Ask patterns per stage

Each stage SHALL use the following Ask pattern:

| Stage | Pattern | Rationale |
|-------|---------|-----------|
| Probe | `.SelectAsync(1, _ => actor.Ask(...))` then `.Select(transform)` then `.Where(filter)` | Pure Ask, transformation and filtering are separate stages |
| Resolve | `.SelectAsync(1, async ts => { var r = await Ask; return new Resolved(ts, r); })` | Need to combine input (timestamp) with Ask result |
| Page fetch | `UnfoldAsync(async offset => { var r = await Ask; ... })` | Async required by UnfoldAsync signature; sequential loop |
| Evaluate | `.SelectAsyncUnordered(4, group => group.EvaluateAsync(eval, timeout))` | Genuine parallelism across independent groups |
| Publish | `.SelectAsync(1, async acc => { if (acc.HasEntries) await Ask; return acc; })` | Conditional publish, passthrough accumulator |

#### Scenario: Publish without entries
- **WHEN** the accumulator has no entries
- **THEN** the publish stage passes the accumulator through without an Ask

### Requirement: Sequential page fetch

The page loop SHALL use `Source.UnfoldAsync` with offset state:

- Start at offset 0
- Each iteration: Ask Mediathek, filter page, decide next
- Stop when: ReachedEnd (item timestamp <= lower bound), or MaxPages reached
- Offset set to -1 signals termination (next iteration returns None)
- Sequential by design: MVW Manager's internal queue (maxConcurrent=3) handles HTTP parallelism

#### Scenario: Termination signal
- **WHEN** the offset is set to -1
- **THEN** the next iteration returns None and the page loop ends

### Requirement: ConcatMany scope

The `ConcatMany` lambda SHALL receive `Resolved` (the probe + resolve result) and build the inner source. All stages inside ConcatMany SHALL have access to `ctx` for:

- Window bounds (lower, upper) used in FilterPage
- Target map used in GroupByTopic
- MinConfidence used in Gate
- PageSize, MaxPages used in UnfoldAsync

The inner source's Aggregate + Publish SHALL produce one HarvestAccumulator per run. ConcatMany emits it, Sink.FirstOrDefault captures it.

#### Scenario: One accumulator per run
- **WHEN** a harvest run finishes the inner source
- **THEN** exactly one HarvestAccumulator is emitted and captured by Sink.FirstOrDefault

### Requirement: Unchanged handling

When the probe returns unchanged (timestamp <= cursor), the `Where(ts > 0)` filter SHALL drop the element, ConcatMany SHALL receive nothing, and the stream SHALL complete empty. `Sink.FirstOrDefault` returns null and PipeTo maps null to HarvestUnchanged.

#### Scenario: Unchanged list
- **WHEN** the probe returns a timestamp <= cursor
- **THEN** the stream completes empty and HarvestUnchanged is sent

### Requirement: Error handling

Errors SHALL be handled as follows:

- Ask timeout → stream failure → PipeTo failure → HarvestFailed
- MVW query error (QueryMediathekError/Queued) → mapped to -1 in probe Select → treated as unchanged, or fails the UnfoldAsync
- Individual eval failures: EvaluateAsync can use `.Recover()` on the Ask Task to return a failed-group marker instead of failing the stream (to be decided during implementation)

#### Scenario: Ask timeout
- **WHEN** an Ask times out
- **THEN** the stream fails and HarvestFailed is sent
