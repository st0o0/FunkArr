---
paths:
  - "src/FunkArr.*/Telemetry.cs"
  - "src/FunkArr/Configuration/TelemetrySetupContainer.cs"
---

# Meters

## Meters by domain

| Domain     | Meter               | Instruments |
|------------|---------------------|-------------|
| Download   | `FunkArr.Download`  | completed, failed, duration, bytes, enqueued, cancelled, retries, move_failed, subtitle_total, subtitle_duration, queue_size, active, paused, schedule_enabled |
| Search     | `FunkArr.Search`    | requests, matches, no_match, duration, evaluations, evaluation_duration, timeouts, failed, mediathek_errors, results_per_request, mediathek_cache_hits, mediathek_cache_misses |
| Scoring    | `FunkArr.Scoring`   | accepted, rejected, duration, runs, regex_timeouts, no_config |
| Enrichment | `FunkArr.Enrichment`| requests, failed, duration, items_enriched, cache_entries, cache_hits, cache_misses |
| History    | `FunkArr.History`   | recordings, trimmed, queries |
| Feed       | `FunkArr.Feed`      | crawls, probes_unchanged, items_seen, unmatched, published, rejected, gaps, crawl_duration, entries |
| RuleSet    | `FunkArr.RuleSet`   | loaded, removed, active, update_checks, updates_applied, update_errors, validation_errors, scans, file_events |
