---
paths:
  - "src/FunkArr.Search/**"
  - "src/FunkArr.Download/**"
  - "src/FunkArr.RuleSet/**"
  - "src/FunkArr.Scoring/**"
  - "src/FunkArr.History/**"
  - "src/FunkArr.Enrichment/**"
  - "src/FunkArr.Feed/**"
  - "src/FunkArr/Configuration/**"
  - "docs/architecture/**"
---

# Actor topology

## Actor topology

```
SINGLETONS (Cluster Singleton)
├─ MediathekViewWebManager (non-persistent)                       [Search]
│  └─ Manages MediathekViewWeb API connection state
├─ SearchManager (non-persistent, IWithTimers)                    [Search]
│  └─ Orchestrates search across shard regions
├─ RuleSetResolver (non-persistent)                               [RuleSet]
├─ RuleSetManager (non-persistent, IWithTimers)                   [RuleSet]
├─ RuleSetUpdater (non-persistent, IWithTimers)                   [RuleSet]
├─ DownloadManager (persistent)                                   [Download]
├─ DownloadScheduler (non-persistent, IWithTimers)                [Download]
├─ DownloadHistoryManager (persistent)                            [Download]
├─ ScoringManager (non-persistent)                                [Scoring]
│  └─ ScoringActor pool (child, via Context.ActorOf router)
├─ EnrichmentManager (non-persistent)                             [Enrichment]
│  ├─ TvdbEnrichmentActor pool (child, via ResolveChildActor)
│  └─ TmdbEnrichmentActor pool (child, via ResolveChildActor)
├─ StatsCollector (non-persistent)                                [History]
├─ FeedCrawlManager (persistent, IWithTimers)                     [Feed]
│  └─ FeedHarvestActor (child, long-lived, Akka.Streams pipeline)
└─ FeedStoreManager (persistent, IWithTimers)                     [Feed]

SHARD REGIONS (Sharded Entity)
├─ TvSearchWorker (non-persistent, per search request)            [Search]
├─ MovieSearchWorker (non-persistent, per search request)         [Search]
├─ TvEvaluationWorker (non-persistent, per evaluation)            [Search]
├─ MovieEvaluationWorker (non-persistent, per evaluation)         [Search]
├─ DownloadWorker (persistent, per download entity)               [Download]
├─ RuleSetWorker (non-persistent, per ruleset)                    [RuleSet]
└─ HistoryWorker (persistent, per scoring history entity)         [History]

LOCAL ENTITY REGIONS (Terp.Akka WithEntityRegion)
└─ TestScoringWorker (non-persistent, per ruleset test run)       [Scoring]
```

Adding, removing or renaming an actor or domain requires updating, in the same change:
this topology, the LikeC4 model (`docs/architecture/model.c4`, check with
`pnpm --dir docs exec likec4 validate architecture`), and the Actors page in both locales
(`docs/en/develop/actors.md`, `docs/develop/actors.md`).
