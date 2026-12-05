# feed-actor-topology Specification

## Purpose

Defines the feed actor topology: it replaces the former 3-actor / pool topology with 3 actors in a parent-child hierarchy (FeedCrawlManager, its FeedHarvestActor child, and FeedStoreManager).

## Requirements

### Requirement: FeedCrawlManager is a persistent singleton without pipeline knowledge

The FeedCrawlManager (persistent singleton) SHALL be responsible for:

- Timer scheduling (IWithTimers, periodic Tick)
- Cursor persistence (FeedCursorAdvanced, FeedRunFailed events)
- Status queries (QueryFeedCrawlStatus)
- Options monitoring (IOptionsMonitor<FeedOptions>)
- Creating FeedHarvestActor as long-lived child at RecoveryCompleted

It SHALL have no Become states, no pipeline knowledge and no pool management.

#### Scenario: Harvest child is created once after recovery
- **WHEN** the FeedCrawlManager reaches RecoveryCompleted
- **THEN** it creates the FeedHarvestActor as a long-lived child

### Requirement: FeedHarvestActor is a long-lived stream-running child

The FeedHarvestActor (long-lived child of the Manager) SHALL be a non-persistent ReceiveActor, created once at the Manager's RecoveryCompleted and living as long as the Manager. It SHALL resolve dependencies via `Context.GetActor<T>()` (not constructor params). A single `Receive<StartHarvest>` handler SHALL build and run a materialized Akka.Streams pipeline and deliver the result via `PipeTo(Sender)` to the Manager. It SHALL have no Become states and no mutable state.

#### Scenario: Harvest request runs the stream
- **WHEN** the FeedHarvestActor receives StartHarvest
- **THEN** it builds and runs the Akka.Streams pipeline and pipes the result to the Sender (the Manager)

### Requirement: FeedStoreManager is unchanged

The FeedStoreManager (persistent singleton) SHALL remain unchanged by this topology.

#### Scenario: Store manager stays a sibling singleton
- **WHEN** the actor system is configured by the AkkaSetupContainer
- **THEN** the FeedStoreManager is registered as a singleton next to the FeedCrawlManager

### Requirement: Pool-based crawl actors are removed

The following SHALL NOT exist in the topology:

- FeedCrawlPageActor (pool routees)
- SmallestMailboxPool router
- FeedCrawlPageActorState
- FeedCrawlPageMessages (ProcessPage, ProcessPageResponse)
- FeedCrawlRunState

#### Scenario: No pool routees
- **WHEN** a feed crawl runs
- **THEN** pages are not processed by pool routee actors

### Requirement: Feed actor hierarchy

The actor hierarchy SHALL be:

```
AkkaSetupContainer
├── FeedCrawlManager (singleton)
│   └── FeedHarvestActor (child, created once)
└── FeedStoreManager (singleton)
```

#### Scenario: Hierarchy after startup
- **WHEN** the actor system has started
- **THEN** FeedHarvestActor is a child of FeedCrawlManager, and FeedCrawlManager and FeedStoreManager are singletons under the AkkaSetupContainer
