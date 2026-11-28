#!/usr/bin/env bash
set -euo pipefail

# ── Defaults ──────────────────────────────────────────────────────
DURATION="48h"
INTERVAL="5m"
RESTART_AT="20h"
FUNKARR_URL="http://localhost:6969"
API_KEY="funkarr-dev-api-key-01"
OUTPUT_DIR="scripts/soak"
CONTAINER_NAME="funkarr"

# ── Argument parsing ─────────────────────────────────────────────
usage() {
  cat <<'EOF'
Usage: soak-collector.sh [OPTIONS]

Options:
  --duration DURATION     Total run time (default: 48h)
  --interval INTERVAL     Tick interval (default: 5m)
  --restart-at TIME       Container restart time (default: 20h)
  --funkarr-url URL       FunkArr HTTP base URL (default: http://localhost:6969)
  --api-key KEY           API key (default: funkarr-dev-api-key-01)
  --output-dir DIR        Output directory (default: scripts/soak)
  --container NAME        Docker container name (default: funkarr)
  --help                  Show this help
EOF
  exit 1
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --duration)     DURATION="$2"; shift 2 ;;
    --interval)     INTERVAL="$2"; shift 2 ;;
    --restart-at)   RESTART_AT="$2"; shift 2 ;;
    --funkarr-url)  FUNKARR_URL="$2"; shift 2 ;;
    --api-key)      API_KEY="$2"; shift 2 ;;
    --output-dir)   OUTPUT_DIR="$2"; shift 2 ;;
    --container)    CONTAINER_NAME="$2"; shift 2 ;;
    --help)         usage ;;
    *)              echo "Unknown option: $1"; usage ;;
  esac
done

# ── Duration parsing ─────────────────────────────────────────────
parse_duration() {
  local input="$1"
  if [[ "$input" =~ ^([0-9]+)h$ ]]; then
    echo $(( ${BASH_REMATCH[1]} * 3600 ))
  elif [[ "$input" =~ ^([0-9]+)m$ ]]; then
    echo $(( ${BASH_REMATCH[1]} * 60 ))
  elif [[ "$input" =~ ^([0-9]+)s$ ]]; then
    echo ${BASH_REMATCH[1]}
  elif [[ "$input" =~ ^([0-9]+)h([0-9]+)m$ ]]; then
    echo $(( ${BASH_REMATCH[1]} * 3600 + ${BASH_REMATCH[2]} * 60 ))
  else
    echo "ERROR: Cannot parse duration '$input'" >&2
    exit 1
  fi
}

DURATION_SEC=$(parse_duration "$DURATION")
INTERVAL_SEC=$(parse_duration "$INTERVAL")
RESTART_AT_SEC=$(parse_duration "$RESTART_AT")

# ── Output files ─────────────────────────────────────────────────
mkdir -p "$OUTPUT_DIR"
RESULTS_FILE="$OUTPUT_DIR/soak-results.jsonl"
EVENTS_FILE="$OUTPUT_DIR/soak-events.log"

> "$RESULTS_FILE"
> "$EVENTS_FILE"

# ── Logging ──────────────────────────────────────────────────────
log_event() {
  local level="$1" msg="$2"
  local ts
  ts=$(date -u +%Y-%m-%dT%H:%M:%SZ)
  echo "$ts [$level] $msg" >> "$EVENTS_FILE"
  echo "$ts [$level] $msg"
}

# ── Helpers ──────────────────────────────────────────────────────
json_escape() {
  local s="$1"
  s="${s//\\/\\\\}"
  s="${s//\"/\\\"}"
  s="${s//$'\n'/\\n}"
  printf '%s' "$s"
}

convert_to_mb() {
  local val="$1"
  if [[ "$val" =~ ([0-9.]+)GiB ]]; then
    awk "BEGIN {printf \"%.2f\", ${BASH_REMATCH[1]} * 1024}"
  elif [[ "$val" =~ ([0-9.]+)MiB ]]; then
    awk "BEGIN {printf \"%.2f\", ${BASH_REMATCH[1]}}"
  elif [[ "$val" =~ ([0-9.]+)KiB ]]; then
    awk "BEGIN {printf \"%.4f\", ${BASH_REMATCH[1]} / 1024}"
  elif [[ "$val" =~ ([0-9.]+)GB ]]; then
    awk "BEGIN {printf \"%.2f\", ${BASH_REMATCH[1]} * 1000}"
  elif [[ "$val" =~ ([0-9.]+)MB ]]; then
    awk "BEGIN {printf \"%.2f\", ${BASH_REMATCH[1]}}"
  elif [[ "$val" =~ ([0-9.]+)kB ]]; then
    awk "BEGIN {printf \"%.4f\", ${BASH_REMATCH[1]} / 1000}"
  else
    echo "0"
  fi
}

# ── Collection functions ─────────────────────────────────────────

collect_health() {
  local http_code body
  http_code=$(curl -so /dev/null --max-time 5 -w "%{http_code}" "$FUNKARR_URL/healthz" 2>/dev/null) || http_code="0"
  body=$(curl -sf --max-time 5 "$FUNKARR_URL/healthz" 2>/dev/null) || body="unreachable"
  printf '{"status":"%s","http_code":%s}' "$(json_escape "$body")" "$http_code"
}

collect_docker_stats() {
  local raw
  raw=$(docker stats "$CONTAINER_NAME" --no-stream --format "{{.CPUPerc}},{{.MemUsage}},{{.MemPerc}},{{.NetIO}},{{.PIDs}}" 2>/dev/null) || {
    printf '{"cpu_pct":0,"mem_mb":0,"mem_limit_mb":0,"mem_pct":0,"net_in_mb":0,"net_out_mb":0,"pids":0}'
    return
  }

  local cpu mem_parts mem_usage mem_limit mem_pct net_parts net_in net_out pids
  IFS=',' read -r cpu mem_usage_raw mem_pct net_io_raw pids <<< "$raw"

  cpu="${cpu//%/}"
  mem_pct="${mem_pct//%/}"

  mem_parts=(${mem_usage_raw// \/ / })
  mem_usage=$(convert_to_mb "${mem_parts[0]}")
  mem_limit=$(convert_to_mb "${mem_parts[1]}")

  net_parts=(${net_io_raw// \/ / })
  net_in=$(convert_to_mb "${net_parts[0]}")
  net_out=$(convert_to_mb "${net_parts[1]}")

  printf '{"cpu_pct":%s,"mem_mb":%s,"mem_limit_mb":%s,"mem_pct":%s,"net_in_mb":%s,"net_out_mb":%s,"pids":%s}' \
    "$cpu" "$mem_usage" "$mem_limit" "$mem_pct" "$net_in" "$net_out" "$pids"
}

collect_metrics() {
  local raw
  raw=$(curl -sf --max-time 10 "$FUNKARR_URL/metrics" 2>/dev/null) || {
    printf '{}'
    return
  }

  extract() {
    local name="$1"
    echo "$raw" | grep "^${name}" | grep -v '^#' | awk '{s+=$2} END {printf "%.6g", s+0}'
  }

  extract_labeled() {
    local name="$1" label_match="$2"
    echo "$raw" | grep "^${name}" | grep "$label_match" | grep -v '^#' | awk '{s+=$2} END {printf "%.6g", s+0}'
  }

  # Process metrics
  local res_mem virt_mem cpu_sec
  res_mem=$(extract "process_resident_memory_bytes")
  virt_mem=$(extract "process_virtual_memory_bytes")
  cpu_sec=$(extract "process_cpu_seconds_total")

  # GC metrics
  local heap_bytes gc_gen0 gc_gen1 gc_gen2 gc_pause
  heap_bytes=$(extract "dotnet_gc_heap_total_bytes")
  gc_gen0=$(extract_labeled "dotnet_gc_collections_total" 'generation="gen0"')
  gc_gen1=$(extract_labeled "dotnet_gc_collections_total" 'generation="gen1"')
  gc_gen2=$(extract_labeled "dotnet_gc_collections_total" 'generation="gen2"')
  gc_pause=$(extract "dotnet_gc_pause_total_seconds")

  # Thread pool
  local tp_threads tp_queue
  tp_threads=$(extract "dotnet_thread_pool_threads_count")
  tp_queue=$(extract "dotnet_thread_pool_queue_length")

  # Domain metrics
  local search_req search_match search_nomatch search_fail search_timeout
  search_req=$(extract "funkarr_search_requests_total")
  search_match=$(extract "funkarr_search_matches_total")
  search_nomatch=$(extract "funkarr_search_no_match_total")
  search_fail=$(extract "funkarr_search_failed_total")
  search_timeout=$(extract "funkarr_search_timeouts_total")

  local dl_complete dl_fail dl_enqueue dl_queue dl_active
  dl_complete=$(extract "funkarr_download_completed_total")
  dl_fail=$(extract "funkarr_download_failed_total")
  dl_enqueue=$(extract "funkarr_download_enqueued_total")
  dl_queue=$(extract "funkarr_download_queue_size")
  dl_active=$(extract "funkarr_download_active")

  local feed_crawls feed_seen feed_published feed_entries
  feed_crawls=$(extract "funkarr_feed_crawls_total")
  feed_seen=$(extract "funkarr_feed_items_seen_total")
  feed_published=$(extract "funkarr_feed_published_total")
  feed_entries=$(extract "funkarr_feed_entries")

  local score_runs score_accept score_reject
  score_runs=$(extract "funkarr_scoring_runs_total")
  score_accept=$(extract "funkarr_scoring_accepted_total")
  score_reject=$(extract "funkarr_scoring_rejected_total")

  local enrich_req enrich_fail
  enrich_req=$(extract "funkarr_enrichment_requests_total")
  enrich_fail=$(extract "funkarr_enrichment_failed_total")

  local rs_active rs_loaded
  rs_active=$(extract "funkarr_ruleset_active")
  rs_loaded=$(extract "funkarr_ruleset_loaded_total")

  cat <<METRICS
{"process":{"resident_memory_bytes":${res_mem:-0},"virtual_memory_bytes":${virt_mem:-0},"cpu_seconds_total":${cpu_sec:-0}},"gc":{"heap_total_bytes":${heap_bytes:-0},"collections_gen0":${gc_gen0:-0},"collections_gen1":${gc_gen1:-0},"collections_gen2":${gc_gen2:-0},"pause_seconds_total":${gc_pause:-0}},"threadpool":{"threads":${tp_threads:-0},"queue_length":${tp_queue:-0}},"search":{"requests_total":${search_req:-0},"matches_total":${search_match:-0},"no_match_total":${search_nomatch:-0},"failed_total":${search_fail:-0},"timeouts_total":${search_timeout:-0}},"download":{"completed_total":${dl_complete:-0},"failed_total":${dl_fail:-0},"enqueued_total":${dl_enqueue:-0},"queue_size":${dl_queue:-0},"active":${dl_active:-0}},"feed":{"crawls_total":${feed_crawls:-0},"items_seen_total":${feed_seen:-0},"published_total":${feed_published:-0},"entries":${feed_entries:-0}},"scoring":{"runs_total":${score_runs:-0},"accepted_total":${score_accept:-0},"rejected_total":${score_reject:-0}},"enrichment":{"requests_total":${enrich_req:-0},"failed_total":${enrich_fail:-0}},"ruleset":{"active":${rs_active:-0},"loaded_total":${rs_loaded:-0}}}
METRICS
}

collect_storage() {
  local raw
  raw=$(curl -sf --max-time 5 "$FUNKARR_URL/api/system/storage" 2>/dev/null) || {
    printf '{"complete_free_bytes":0,"complete_total_bytes":0,"incomplete_free_bytes":0,"incomplete_total_bytes":0}'
    return
  }

  local c_free c_total i_free i_total
  c_free=$(echo "$raw" | jq '.complete.freeSpace // 0')
  c_total=$(echo "$raw" | jq '.complete.totalSize // 0')
  i_free=$(echo "$raw" | jq '.incomplete.freeSpace // 0')
  i_total=$(echo "$raw" | jq '.incomplete.totalSize // 0')

  printf '{"complete_free_bytes":%s,"complete_total_bytes":%s,"incomplete_free_bytes":%s,"incomplete_total_bytes":%s}' \
    "$c_free" "$c_total" "$i_free" "$i_total"
}

collect_disk_usage() {
  local path="/d/docker-dev/funkarr-longtest"
  if [[ -d "$path" ]]; then
    local size_kb
    size_kb=$(du -sk "$path" 2>/dev/null | awk '{print $1}') || size_kb=0
    awk "BEGIN {printf \"%.2f\", $size_kb / 1024}"
  else
    echo "0"
  fi
}

# ── Phase detection ──────────────────────────────────────────────
PHASE="warmup"

update_phase() {
  local elapsed_sec="$1" health_code="$2"

  if [[ "$PHASE" == "warmup" ]] && [[ "$health_code" == "200" ]]; then
    PHASE="active"
    log_event "MILE" "FunkArr healthy, entering active phase"
  fi

  if [[ "$PHASE" == "active" ]] && [[ "$elapsed_sec" -ge "$RESTART_AT_SEC" ]]; then
    PHASE="pre_restart"
  fi
}

# ── Container restart ────────────────────────────────────────────
RESTART_DONE=false
RESTART_RECOVERY_SEC=0
RESTART_TOLERANCE_END=0
PRE_RESTART_SNAPSHOT=""

do_container_restart() {
  local metrics_json="$1"

  PRE_RESTART_SNAPSHOT="$metrics_json"
  log_event "RESTART" "Pre-restart snapshot captured"

  PHASE="restarting"
  local restart_start
  restart_start=$(date -u +%s)

  docker restart "$CONTAINER_NAME" >/dev/null 2>&1 || {
    log_event "FAIL" "docker restart failed"
    PHASE="post_restart"
    RESTART_DONE=true
    return
  }

  log_event "RESTART" "Container restart issued, waiting for /healthz..."

  while true; do
    if curl -sf --max-time 3 "$FUNKARR_URL/healthz" >/dev/null 2>&1; then
      RESTART_RECOVERY_SEC=$(( $(date -u +%s) - restart_start ))
      log_event "RESTART" "Healthy after ${RESTART_RECOVERY_SEC}s"
      break
    fi
    local elapsed=$(( $(date -u +%s) - restart_start ))
    if [[ "$elapsed" -gt 60 ]]; then
      RESTART_RECOVERY_SEC=60
      log_event "FAIL" "Recovery exceeded 60s timeout"
      break
    fi
    sleep 2
  done

  PHASE="recovery"
  log_event "RESTART" "Waiting 30s for persistence recovery..."
  sleep 30

  PHASE="post_restart"
  RESTART_DONE=true
  RESTART_TOLERANCE_END=$(( $(date -u +%s) + 120 ))

  log_event "RESTART" "Recovery complete, resuming collection"
}

# ── Main loop ────────────────────────────────────────────────────
START_EPOCH=$(date -u +%s)
TICK=0
TOTAL_TICKS=$(( DURATION_SEC / INTERVAL_SEC ))

log_event "START" "Soak test started: duration=${DURATION} interval=${INTERVAL} restart_at=${RESTART_AT} ticks=${TOTAL_TICKS}"
log_event "START" "Config: funkarr=${FUNKARR_URL} container=${CONTAINER_NAME}"

echo ""
echo "╔══════════════════════════════════════════════════════════╗"
echo "║  FunkArr Soak Test                                      ║"
echo "║  Duration: $(printf '%-10s' "$DURATION") Interval: $(printf '%-10s' "$INTERVAL")       ║"
echo "║  Restart at: $(printf '%-10s' "$RESTART_AT") Ticks: $(printf '%-10s' "$TOTAL_TICKS")         ║"
echo "║  Output: $OUTPUT_DIR"
echo "╚══════════════════════════════════════════════════════════╝"
echo ""

while true; do
  TICK=$(( TICK + 1 ))
  local_ts=$(date -u +%Y-%m-%dT%H:%M:%SZ)
  now_epoch=$(date -u +%s)
  elapsed_sec=$(( now_epoch - START_EPOCH ))
  elapsed_min=$(( elapsed_sec / 60 ))
  elapsed_h=$(( elapsed_min / 60 ))
  elapsed_hm=$(printf '%dh%02dm' "$elapsed_h" "$(( elapsed_min % 60 ))")

  # Container restart
  if [[ "$PHASE" == "pre_restart" ]] && [[ "$RESTART_DONE" == "false" ]]; then
    current_metrics=$(collect_metrics 2>/dev/null) || current_metrics='{}'
    do_container_restart "$current_metrics"
  fi

  # Restart tolerance window
  in_restart_window="false"
  if [[ "$RESTART_TOLERANCE_END" -gt 0 ]] && [[ "$now_epoch" -lt "$RESTART_TOLERANCE_END" ]]; then
    in_restart_window="true"
  fi

  # Collect all data
  health_json=$(collect_health 2>/dev/null) || health_json='{"status":"unreachable","http_code":0}'
  docker_json=$(collect_docker_stats 2>/dev/null) || docker_json='{"cpu_pct":0,"mem_mb":0,"mem_limit_mb":0,"mem_pct":0,"net_in_mb":0,"net_out_mb":0,"pids":0}'
  metrics_json=$(collect_metrics 2>/dev/null) || metrics_json='{}'
  storage_json=$(collect_storage 2>/dev/null) || storage_json='{"complete_free_bytes":0,"complete_total_bytes":0,"incomplete_free_bytes":0,"incomplete_total_bytes":0}'

  # Disk usage every 10 ticks (can be slow on large dirs)
  disk_usage="0"
  if [[ $(( TICK % 10 )) -eq 0 ]] || [[ "$TICK" -eq 1 ]]; then
    disk_usage=$(collect_disk_usage 2>/dev/null) || disk_usage="0"
  fi

  # Extract health code for phase detection
  health_code=$(echo "$health_json" | jq -r '.http_code // 0' 2>/dev/null) || health_code="0"

  # Update phase
  if [[ "$PHASE" != "restarting" ]] && [[ "$PHASE" != "recovery" ]] && [[ "$PHASE" != "post_restart" ]] && [[ "$PHASE" != "pre_restart" ]]; then
    update_phase "$elapsed_sec" "$health_code"
  fi

  # Mark complete
  if [[ "$TICK" -ge "$TOTAL_TICKS" ]]; then
    PHASE="complete"
  fi

  # Build errors array
  errors="[]"
  error_items=""
  if [[ "$health_code" == "0" ]] && [[ "$in_restart_window" == "false" ]]; then
    error_items="${error_items:+$error_items,}\"healthz unreachable\""
  fi
  if [[ -n "$error_items" ]]; then
    errors="[$error_items]"
  fi

  # Extract sub-objects from metrics blob
  process_json=$(echo "$metrics_json" | jq -c '.process // {}' 2>/dev/null) || process_json='{}'
  gc_json=$(echo "$metrics_json" | jq -c '.gc // {}' 2>/dev/null) || gc_json='{}'
  tp_json=$(echo "$metrics_json" | jq -c '.threadpool // {}' 2>/dev/null) || tp_json='{}'
  search_json=$(echo "$metrics_json" | jq -c '.search // {}' 2>/dev/null) || search_json='{}'
  dl_json=$(echo "$metrics_json" | jq -c '.download // {}' 2>/dev/null) || dl_json='{}'
  feed_json=$(echo "$metrics_json" | jq -c '.feed // {}' 2>/dev/null) || feed_json='{}'
  scoring_json=$(echo "$metrics_json" | jq -c '.scoring // {}' 2>/dev/null) || scoring_json='{}'
  enrich_json=$(echo "$metrics_json" | jq -c '.enrichment // {}' 2>/dev/null) || enrich_json='{}'
  rs_json=$(echo "$metrics_json" | jq -c '.ruleset // {}' 2>/dev/null) || rs_json='{}'

  # Write JSONL
  printf '{"tick":%d,"ts":"%s","elapsed_min":%d,"phase":"%s","in_restart_window":%s,"health":%s,"docker":%s,"process":%s,"gc":%s,"threadpool":%s,"search":%s,"download":%s,"feed":%s,"scoring":%s,"enrichment":%s,"ruleset":%s,"storage":%s,"disk_usage_mb":%s,"errors":%s}\n' \
    "$TICK" "$local_ts" "$elapsed_min" "$PHASE" "$in_restart_window" \
    "$health_json" "$docker_json" "$process_json" "$gc_json" "$tp_json" \
    "$search_json" "$dl_json" "$feed_json" "$scoring_json" "$enrich_json" "$rs_json" \
    "$storage_json" "$disk_usage" "$errors" \
    >> "$RESULTS_FILE"

  # Console output
  mem_mb=$(echo "$docker_json" | jq -r '.mem_mb // 0' 2>/dev/null) || mem_mb="?"
  cpu=$(echo "$docker_json" | jq -r '.cpu_pct // 0' 2>/dev/null) || cpu="?"
  search_req=$(echo "$search_json" | jq -r '.requests_total // 0' 2>/dev/null) || search_req="0"
  dl_complete=$(echo "$dl_json" | jq -r '.completed_total // 0' 2>/dev/null) || dl_complete="0"
  dl_queue=$(echo "$dl_json" | jq -r '.queue_size // 0' 2>/dev/null) || dl_queue="0"
  feed_crawls=$(echo "$feed_json" | jq -r '.crawls_total // 0' 2>/dev/null) || feed_crawls="0"

  printf "[%s] #%-4d %s  %-12s  mem=%sMB  cpu=%s%%  search=%s  dl=%s/%s  feed=%s\n" \
    "$(date +%H:%M:%S)" "$TICK" "$elapsed_hm" "$PHASE" "$mem_mb" "$cpu" \
    "$search_req" "$dl_complete" "$dl_queue" "$feed_crawls"

  # Done?
  if [[ "$PHASE" == "complete" ]]; then
    log_event "END" "Soak test complete: ${TICK} ticks, ${elapsed_min} minutes"
    break
  fi

  sleep "$INTERVAL_SEC"
done

echo ""
echo "════════════════════════════════════════════"
echo "  Soak test complete"
echo "  Results: $RESULTS_FILE ($TICK entries)"
echo "  Events:  $EVENTS_FILE"
echo "════════════════════════════════════════════"
