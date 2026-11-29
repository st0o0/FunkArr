# Soak Test Plan -- FunkArr

48-hour stability test with Docker bind-mounts, automated data collection,
container restart at T+20h, and post-hoc evaluation.

## Purpose

Validate FunkArr stability over time: Akka actor system memory, persistence
journal growth, download pipeline lifecycle (enqueue → download → mux → complete),
feed crawling, search reliability, temp-file cleanup, and recovery after container
restart. Complements the E2E snapshot test which validates functionality at a
single point in time.

## Prerequisites

- Docker Desktop running
- `D:\docker-dev\funkarr-longtest\` directory (created automatically)
- Git Bash (ships with Git for Windows) for the collector script
- `curl` and `jq` on PATH (Git Bash provides curl; install jq separately)
- Sonarr configured with 2-3 TV series (German public broadcaster content)
- Radarr configured with 2-3 movies
- FunkArr registered in Prowlarr as indexer + download client

## Configuration

### Compose Override

`docker-compose.longtest.yml` maps all volumes to `D:\docker-dev\funkarr-longtest\`
to avoid WSL2 vhdx growth.

Start with:
```bash
docker compose -f docker-compose.dev.yml -f docker-compose.longtest.yml up -d --build
# With Postgres:
docker compose -f docker-compose.dev.yml -f docker-compose.postgres.yml -f docker-compose.longtest.yml up -d --build
```

### Default Parameters

| Parameter | Default | Description |
|-----------|---------|-------------|
| `--duration` | `48h` | Total test duration |
| `--interval` | `5m` | Data collection interval |
| `--restart-at` | `20h` | Container restart time |
| `--funkarr-url` | `http://localhost:6969` | FunkArr HTTP endpoint |
| `--api-key` | `funkarr-dev-api-key-01` | API key for authenticated endpoints |
| `--container` | `funkarr` | Docker container name |

### Expected Activity (48h)

- Feed crawl cycles: depends on configured interval (default 6h → ~8 cycles)
- Search requests: triggered by Sonarr/Radarr RSS sync (~every 15min)
- Downloads: depends on matches (expect 5-20 over 48h with 2-3 series)
- Scoring runs: 1 per search result candidate

## Phases

| Phase | Timeframe | Trigger | What happens |
|-------|-----------|---------|-------------|
| `warmup` | T+0 to ~T+5m | Start | Stack booting, waiting for health |
| `active` | ~T+5m to T+20h | `/healthz` returns 200 | Normal operation, all actors running |
| `pre_restart` | T+20h | `elapsed >= restart_at` | Snapshot state, trigger restart |
| `restarting` | T+20h to T+20h+~30s | `docker restart` issued | Container down |
| `recovery` | T+20h+~30s to T+20h+~90s | `/healthz` responds | Waiting for actor recovery |
| `post_restart` | T+20h+~90s to T+48h | Post-restart validation | Same as active, verifying recovery |
| `complete` | T+48h | Final tick | Test done |

## Data Sources (per tick)

| Source | Endpoint / Command | Data collected |
|--------|-------------------|---------------|
| Health | `GET /healthz` | HTTP status code, response body |
| Metrics | `GET /metrics` | Prometheus counters + gauges (process, GC, domain meters) |
| Storage | `GET /api/system/storage` | Disk free/total for complete + incomplete dirs |
| Downloads | `GET /api/downloads/queue` | Queue size, active/paused count |
| Download History | `GET /api/downloads/history/stats` | Completed/failed totals |
| Docker Stats | `docker stats --no-stream` | CPU%, memory, network I/O, PIDs |
| Disk Usage | Directory size | Total bind-mount directory size |

## JSONL Schema

Each line in `soak-results.jsonl`:

```json
{
  "tick": 1,
  "ts": "2026-11-28T10:05:00Z",
  "elapsed_min": 5,
  "phase": "active",
  "in_restart_window": false,
  "health": {
    "status": "Healthy",
    "http_code": 200
  },
  "docker": {
    "cpu_pct": 2.3,
    "mem_mb": 245.6,
    "mem_limit_mb": 8192,
    "mem_pct": 3.0,
    "net_in_mb": 12.4,
    "net_out_mb": 1.2,
    "pids": 42
  },
  "process": {
    "resident_memory_bytes": 257425408,
    "virtual_memory_bytes": 1073741824,
    "cpu_seconds_total": 45.2
  },
  "gc": {
    "heap_total_bytes": 52428800,
    "collections_gen0": 120,
    "collections_gen1": 15,
    "collections_gen2": 2,
    "pause_seconds_total": 0.045
  },
  "threadpool": {
    "threads": 12,
    "queue_length": 0
  },
  "search": {
    "requests_total": 42,
    "matches_total": 18,
    "no_match_total": 24,
    "failed_total": 0,
    "timeouts_total": 0
  },
  "download": {
    "completed_total": 3,
    "failed_total": 0,
    "enqueued_total": 5,
    "queue_size": 2,
    "active": 1
  },
  "feed": {
    "crawls_total": 4,
    "items_seen_total": 1200,
    "published_total": 50,
    "entries": 800
  },
  "scoring": {
    "runs_total": 200,
    "accepted_total": 18,
    "rejected_total": 182
  },
  "enrichment": {
    "requests_total": 10,
    "failed_total": 0
  },
  "ruleset": {
    "active": 3,
    "loaded_total": 3
  },
  "storage": {
    "complete_free_bytes": 500000000000,
    "complete_total_bytes": 1000000000000,
    "incomplete_free_bytes": 500000000000,
    "incomplete_total_bytes": 1000000000000
  },
  "disk_usage_mb": 125.4,
  "errors": []
}
```

## Pass/Fail Evaluation Matrix

16 checks across 5 categories. Ticks within the restart tolerance window
(`in_restart_window: true`) are excluded from checks marked "excl. restart".

### Health & Stability

| ID | Check | Condition | Severity | Restart |
|----|-------|-----------|----------|---------|
| H1 | Never unhealthy | `health.http_code == 200` in all ticks | FAIL | excl. restart |
| H2 | No OOM kill | Container stays running (not restarted by Docker) | FAIL | excl. restart |

### Memory & GC

| ID | Check | Condition | Severity | Restart |
|----|-------|-----------|----------|---------|
| M1 | No memory leak | `docker.mem_mb` does not trend upward >50% from baseline | FAIL | excl. restart |
| M2 | GC heap bounded | `gc.heap_total_bytes` stays below 500MB | WARN | excl. restart |
| M3 | Thread pool stable | `threadpool.threads` stays below 50 | WARN | excl. restart |

### Download Pipeline

| ID | Check | Condition | Severity | Restart |
|----|-------|-----------|----------|---------|
| D1 | No download failures | `download.failed_total` does not increase (excl. network errors) | WARN | all ticks |
| D2 | Queue drains | `download.queue_size` returns to 0 periodically | WARN | excl. restart |
| D3 | Disk cleanup | `disk_usage_mb` does not grow unbounded (temp files cleaned) | WARN | all ticks |

### Domain Activity

| ID | Check | Condition | Severity | Restart |
|----|-------|-----------|----------|---------|
| A1 | Search active | `search.requests_total` increases over time | WARN | excl. restart |
| A2 | No search failures | `search.failed_total` / `search.requests_total` < 5% | WARN | excl. restart |
| A3 | Feed crawling | `feed.crawls_total` increases (at least 1 per 8h) | WARN | excl. restart |
| A4 | Scoring runs | `scoring.runs_total` increases when searches happen | WARN | excl. restart |
| A5 | Metrics monotonic | Counter metrics never decrease (excl. restart) | FAIL | excl. restart |

### Recovery

| ID | Check | Condition | Severity | Restart |
|----|-------|-----------|----------|---------|
| R1 | Recovery time | `/healthz` returns 200 within 60s of restart | FAIL | restart only |
| R2 | Persistence recovery | Download queue state matches pre-restart | WARN | restart only |
| R3 | Actors resume | Search/feed/download metrics resume growing post-restart | WARN | restart only |

### Overall Result

- **PASS**: 0 FAILs, 0 WARNs
- **WARN**: 0 FAILs, 1+ WARNs
- **FAIL**: 1+ FAILs

## Container Restart Protocol

At `--restart-at` (default T+20h):

1. **Snapshot** pre-restart state: download queue, metric counters, memory
2. **Restart**: `docker restart funkarr`
3. **Poll** `/healthz` every 2s (60s timeout)
4. **Log** recovery time in seconds
5. **Wait** 30s for persistence recovery
6. **Validate** post-restart state: queue preserved, counters don't reset
7. **Resume** normal tick collection with phase `post_restart`

## Running the Test

```bash
# 1. Start stack with longtest bind-mounts
docker compose -f docker-compose.dev.yml -f docker-compose.longtest.yml up -d --build

# 2. Configure Sonarr/Radarr/Prowlarr with FunkArr as indexer + download client
#    (see dev environment docs)

# 3. Start collector
bash scripts/soak/soak-collector.sh

# 4. Wait 48 hours...

# 5. Review results
cat scripts/soak/soak-results.jsonl | jq .
cat scripts/soak/soak-events.log

# 6. Cleanup
docker compose -f docker-compose.dev.yml -f docker-compose.longtest.yml down
# Delete bind-mount data:
# rm -rf /d/docker-dev/funkarr-longtest/
```

### Shorter Test Run

```bash
bash scripts/soak/soak-collector.sh --duration 4h --restart-at 2h --interval 2m
```

## Known Issues

### Download permission mismatch

FunkArr writes completed downloads with PUID/PGID 1654:1654, but the
home-operations Sonarr/Radarr images run as `nobody:nogroup` (65534:65533).
Sonarr cannot import completed downloads due to permission denied errors,
which blocks the queue and prevents further searches.

**Workaround** (during a running test):
```bash
docker exec funkarr sh -c "chmod -R 777 /shared/downloads/complete/"
```

**Proper fix**: set matching PUID/PGID across all containers in
`docker-compose.dev.yml`, or configure FunkArr to write with 0777 umask.

## Post-Test Cleanup

```powershell
docker compose -f docker-compose.dev.yml -f docker-compose.longtest.yml down
Remove-Item -Recurse -Force D:\docker-dev\funkarr-longtest\
```
