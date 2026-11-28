#!/usr/bin/env bash
set -euo pipefail

# ── Soak Test Evaluator ─────────────────────────────────────────
# Reads soak-results.jsonl and evaluates against the pass/fail matrix.
# Usage: bash scripts/soak/soak-evaluator.sh [--input FILE]

INPUT="scripts/soak/soak-results.jsonl"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --input) INPUT="$2"; shift 2 ;;
    --help)
      echo "Usage: soak-evaluator.sh [--input soak-results.jsonl]"
      exit 0 ;;
    *) echo "Unknown option: $1"; exit 1 ;;
  esac
done

if [[ ! -f "$INPUT" ]]; then
  echo "ERROR: Results file not found: $INPUT"
  exit 1
fi

TOTAL_TICKS=$(wc -l < "$INPUT")
if [[ "$TOTAL_TICKS" -eq 0 ]]; then
  echo "ERROR: Results file is empty"
  exit 1
fi

echo ""
echo "╔══════════════════════════════════════════════════════════╗"
echo "║  FunkArr Soak Test Evaluator                            ║"
echo "╚══════════════════════════════════════════════════════════╝"
echo ""
echo "Input:  $INPUT"
echo "Ticks:  $TOTAL_TICKS"

# Duration info from first/last tick
first_ts=$(head -1 "$INPUT" | jq -r '.ts')
last_ts=$(tail -1 "$INPUT" | jq -r '.ts')
last_elapsed=$(tail -1 "$INPUT" | jq -r '.elapsed_min')
echo "Start:  $first_ts"
echo "End:    $last_ts"
echo "Elapsed: ${last_elapsed}min ($(( last_elapsed / 60 ))h$(( last_elapsed % 60 ))m)"
echo ""

# ── Result tracking ──────────────────────────────────────────────
declare -A RESULTS   # ID -> PASS|WARN|FAIL
declare -A EVIDENCE  # ID -> evidence string

record() {
  local id="$1" severity="$2" evidence="$3"
  RESULTS["$id"]="$severity"
  EVIDENCE["$id"]="$evidence"
}

pass() { record "$1" "PASS" "${2:-}"; }
warn() { record "$1" "WARN" "$2"; }
fail() { record "$1" "FAIL" "$2"; }

# ── Helper: extract array of values for a jq path, optionally excluding restart ticks ──
values() {
  local path="$1" excl_restart="${2:-false}"
  if [[ "$excl_restart" == "true" ]]; then
    jq -r "select(.in_restart_window == false) | $path // empty" "$INPUT"
  else
    jq -r "$path // empty" "$INPUT"
  fi
}

values_numeric() {
  local path="$1" excl_restart="${2:-false}"
  if [[ "$excl_restart" == "true" ]]; then
    jq -r "select(.in_restart_window == false) | $path // 0" "$INPUT"
  else
    jq -r "$path // 0" "$INPUT"
  fi
}

# ══════════════════════════════════════════════════════════════════
# H1: Never unhealthy
# ══════════════════════════════════════════════════════════════════
echo "── Health & Stability ──────────────────────────────────────"

h1_bad=$(jq -r 'select(.in_restart_window == false) | select(.health.http_code != 200) | "\(.tick): HTTP \(.health.http_code)"' "$INPUT")
if [[ -z "$h1_bad" ]]; then
  pass "H1"
  echo "  H1 PASS  Never unhealthy: all non-restart ticks returned HTTP 200"
else
  h1_count=$(echo "$h1_bad" | wc -l)
  fail "H1" "$h1_count ticks with non-200 health"
  echo "  H1 FAIL  Unhealthy in $h1_count ticks"
  echo "$h1_bad" | head -5 | sed 's/^/         /'
  [[ "$h1_count" -gt 5 ]] && echo "         ... and $(( h1_count - 5 )) more"
fi

# ══════════════════════════════════════════════════════════════════
# H2: No OOM kill (docker.pids drops to 0 unexpectedly)
# ══════════════════════════════════════════════════════════════════
h2_zero_pids=$(jq -r 'select(.in_restart_window == false) | select(.docker.pids == 0) | .tick' "$INPUT")
if [[ -z "$h2_zero_pids" ]]; then
  pass "H2"
  echo "  H2 PASS  No OOM kill detected (container PIDs never dropped to 0)"
else
  h2_count=$(echo "$h2_zero_pids" | wc -l)
  fail "H2" "Container had 0 PIDs in $h2_count ticks outside restart window"
  echo "  H2 FAIL  Container had 0 PIDs in $h2_count non-restart ticks (possible OOM)"
fi

# ══════════════════════════════════════════════════════════════════
# M1: No memory leak (mem_mb doesn't trend >50% above baseline)
# ══════════════════════════════════════════════════════════════════
echo ""
echo "── Memory & GC ──────────────────────────────────────────────"

m1_result=$(jq -sr '
  [.[] | select(.in_restart_window == false) | select(.docker.mem_mb > 0)] |
  if length == 0 then "no_data"
  else
    # Baseline: average of first 10 non-restart ticks
    (.[0:10] | map(.docker.mem_mb) | add / length) as $baseline |
    # Max observed
    (map(.docker.mem_mb) | max) as $peak |
    # Last 10 ticks average
    (.[-10:] | map(.docker.mem_mb) | add / length) as $final_avg |
    # Trend: compare final avg to baseline
    (if $baseline > 0 then (($final_avg - $baseline) / $baseline * 100) else 0 end) as $trend_pct |
    "\($baseline | round);\($peak | round);\($final_avg | round);\($trend_pct | . * 10 | round / 10)"
  end
' "$INPUT")

if [[ "$m1_result" == "no_data" ]]; then
  warn "M1" "No memory data collected"
  echo "  M1 WARN  No memory data available"
else
  IFS=';' read -r m1_base m1_peak m1_final m1_trend <<< "$m1_result"
  m1_over_50=$(awk "BEGIN {print ($m1_trend > 50) ? 1 : 0}")
  if [[ "$m1_over_50" -eq 1 ]]; then
    fail "M1" "Memory trend +${m1_trend}% (baseline=${m1_base}MB, final=${m1_final}MB, peak=${m1_peak}MB)"
    echo "  M1 FAIL  Memory leak: +${m1_trend}% trend (base=${m1_base}MB → final=${m1_final}MB, peak=${m1_peak}MB)"
  else
    pass "M1" "baseline=${m1_base}MB, final=${m1_final}MB, peak=${m1_peak}MB, trend=${m1_trend}%"
    echo "  M1 PASS  Memory stable: base=${m1_base}MB, final=${m1_final}MB, peak=${m1_peak}MB (${m1_trend}%)"
  fi
fi

# ══════════════════════════════════════════════════════════════════
# M2: GC heap bounded (<500MB)
# ══════════════════════════════════════════════════════════════════
m2_max=$(jq -sr '[.[] | select(.in_restart_window == false) | .gc.heap_total_bytes // 0] | max // 0' "$INPUT")
m2_max_mb=$(awk "BEGIN {printf \"%.1f\", $m2_max / 1048576}")
m2_over=$(awk "BEGIN {print ($m2_max > 524288000) ? 1 : 0}")
if [[ "$m2_over" -eq 1 ]]; then
  warn "M2" "GC heap peaked at ${m2_max_mb}MB (limit: 500MB)"
  echo "  M2 WARN  GC heap peaked at ${m2_max_mb}MB (> 500MB)"
else
  pass "M2" "peak=${m2_max_mb}MB"
  echo "  M2 PASS  GC heap bounded: peak ${m2_max_mb}MB"
fi

# ══════════════════════════════════════════════════════════════════
# M3: Thread pool stable (<50 threads)
# ══════════════════════════════════════════════════════════════════
m3_max=$(jq -sr '[.[] | select(.in_restart_window == false) | .threadpool.threads // 0] | max // 0' "$INPUT")
if [[ "$m3_max" -gt 50 ]]; then
  warn "M3" "Thread pool peaked at $m3_max threads"
  echo "  M3 WARN  Thread pool peaked at $m3_max threads (> 50)"
else
  pass "M3" "peak=$m3_max"
  echo "  M3 PASS  Thread pool stable: peak $m3_max threads"
fi

# ══════════════════════════════════════════════════════════════════
# D1: No download failures
# ══════════════════════════════════════════════════════════════════
echo ""
echo "── Download Pipeline ────────────────────────────────────────"

d1_result=$(jq -sr '
  [.[] | .download.failed_total // 0] |
  { "first": .[0], "last": .[-1], "max": max }
' "$INPUT")
d1_first=$(echo "$d1_result" | jq '.first')
d1_last=$(echo "$d1_result" | jq '.last')
d1_increase=$(( d1_last - d1_first ))
if [[ "$d1_increase" -gt 0 ]]; then
  warn "D1" "$d1_increase new download failures during test"
  echo "  D1 WARN  $d1_increase download failures during test ($d1_first → $d1_last)"
else
  pass "D1"
  echo "  D1 PASS  No download failures"
fi

# ══════════════════════════════════════════════════════════════════
# D2: Queue drains periodically
# ══════════════════════════════════════════════════════════════════
d2_zero_count=$(jq -r 'select(.in_restart_window == false) | select(.download.queue_size == 0) | .tick' "$INPUT" | wc -l)
d2_total=$(jq -r 'select(.in_restart_window == false) | .tick' "$INPUT" | wc -l)
d2_enqueued=$(jq -sr '[.[] | .download.enqueued_total // 0] | last // 0' "$INPUT")
if [[ "$d2_enqueued" -eq 0 ]]; then
  pass "D2" "No downloads enqueued — queue drain check not applicable"
  echo "  D2 PASS  No downloads enqueued (check N/A)"
elif [[ "$d2_zero_count" -gt 0 ]]; then
  pass "D2" "Queue was empty in $d2_zero_count of $d2_total non-restart ticks"
  echo "  D2 PASS  Queue drained: empty in $d2_zero_count/$d2_total ticks"
else
  warn "D2" "Queue never reached 0 across $d2_total non-restart ticks"
  echo "  D2 WARN  Queue never drained to 0"
fi

# ══════════════════════════════════════════════════════════════════
# D3: Disk cleanup (no unbounded growth)
# ══════════════════════════════════════════════════════════════════
d3_result=$(jq -sr '
  [.[] | select(.disk_usage_mb > 0)] |
  if length < 2 then "no_data"
  else
    (.[0].disk_usage_mb) as $first |
    (.[-1].disk_usage_mb) as $last |
    (map(.disk_usage_mb) | max) as $peak |
    "\($first);\($last);\($peak)"
  end
' "$INPUT")

if [[ "$d3_result" == "no_data" ]]; then
  pass "D3" "Not enough disk usage data points"
  echo "  D3 PASS  Disk usage: insufficient data (check skipped)"
else
  IFS=';' read -r d3_first d3_last d3_peak <<< "$d3_result"
  d3_growth=$(awk "BEGIN {printf \"%.1f\", $d3_last - $d3_first}")
  # Unbounded = final > 2x initial AND > 1GB absolute growth
  d3_ratio=$(awk "BEGIN {print ($d3_first > 0 && $d3_last / $d3_first > 2 && ($d3_last - $d3_first) > 1024) ? 1 : 0}")
  if [[ "$d3_ratio" -eq 1 ]]; then
    warn "D3" "Disk grew ${d3_growth}MB (${d3_first}MB → ${d3_last}MB, peak=${d3_peak}MB)"
    echo "  D3 WARN  Disk growing unbounded: ${d3_first}MB → ${d3_last}MB (+${d3_growth}MB)"
  else
    pass "D3" "first=${d3_first}MB, last=${d3_last}MB, peak=${d3_peak}MB"
    echo "  D3 PASS  Disk usage bounded: ${d3_first}MB → ${d3_last}MB (peak=${d3_peak}MB)"
  fi
fi

# ══════════════════════════════════════════════════════════════════
# A1: Search active
# ══════════════════════════════════════════════════════════════════
echo ""
echo "── Domain Activity ──────────────────────────────────────────"

a1_result=$(jq -sr '
  [.[] | select(.in_restart_window == false) | .search.requests_total // 0] |
  { "first": .[0], "last": .[-1] }
' "$INPUT")
a1_first=$(echo "$a1_result" | jq '.first')
a1_last=$(echo "$a1_result" | jq '.last')
a1_growth=$(( a1_last - a1_first ))
if [[ "$a1_growth" -gt 0 ]]; then
  pass "A1" "$a1_growth search requests over test period"
  echo "  A1 PASS  Search active: $a1_growth requests ($a1_first → $a1_last)"
else
  warn "A1" "No search activity detected"
  echo "  A1 WARN  No search activity (is Sonarr/Radarr configured?)"
fi

# ══════════════════════════════════════════════════════════════════
# A2: No search failures (<5%)
# ══════════════════════════════════════════════════════════════════
a2_result=$(jq -sr '
  .[-1] |
  { "total": (.search.requests_total // 0), "failed": (.search.failed_total // 0) }
' "$INPUT")
a2_total=$(echo "$a2_result" | jq '.total')
a2_failed=$(echo "$a2_result" | jq '.failed')
if [[ "$a2_total" -eq 0 ]]; then
  pass "A2" "No searches to evaluate"
  echo "  A2 PASS  No searches to evaluate"
else
  a2_pct=$(awk "BEGIN {printf \"%.1f\", ($a2_failed / $a2_total) * 100}")
  a2_over=$(awk "BEGIN {print ($a2_failed / $a2_total > 0.05) ? 1 : 0}")
  if [[ "$a2_over" -eq 1 ]]; then
    warn "A2" "Search failure rate ${a2_pct}% ($a2_failed/$a2_total)"
    echo "  A2 WARN  Search failure rate ${a2_pct}% ($a2_failed/$a2_total > 5%)"
  else
    pass "A2" "${a2_pct}% failure rate ($a2_failed/$a2_total)"
    echo "  A2 PASS  Search failure rate ${a2_pct}% ($a2_failed/$a2_total)"
  fi
fi

# ══════════════════════════════════════════════════════════════════
# A3: Feed crawling (at least 1 per 8h)
# ══════════════════════════════════════════════════════════════════
a3_result=$(jq -sr '
  [.[] | select(.in_restart_window == false) | .feed.crawls_total // 0] |
  { "first": .[0], "last": .[-1] }
' "$INPUT")
a3_first=$(echo "$a3_result" | jq '.first')
a3_last=$(echo "$a3_result" | jq '.last')
a3_crawls=$(( a3_last - a3_first ))
a3_expected=$(( last_elapsed / 480 ))  # 1 per 8h
[[ "$a3_expected" -lt 1 ]] && a3_expected=1
if [[ "$a3_crawls" -ge "$a3_expected" ]]; then
  pass "A3" "$a3_crawls crawls (expected >= $a3_expected)"
  echo "  A3 PASS  Feed crawling: $a3_crawls crawls (expected >= $a3_expected)"
elif [[ "$a3_crawls" -gt 0 ]]; then
  warn "A3" "Only $a3_crawls crawls (expected >= $a3_expected)"
  echo "  A3 WARN  Feed crawling slow: $a3_crawls crawls (expected >= $a3_expected)"
else
  warn "A3" "No feed crawls detected"
  echo "  A3 WARN  No feed crawl activity"
fi

# ══════════════════════════════════════════════════════════════════
# A4: Scoring runs when searches happen
# ══════════════════════════════════════════════════════════════════
a4_score=$(jq -sr '[.[] | select(.in_restart_window == false) | .scoring.runs_total // 0] | (last - first) // 0' "$INPUT")
if [[ "$a1_growth" -eq 0 ]]; then
  pass "A4" "No searches, scoring check not applicable"
  echo "  A4 PASS  No searches — scoring check N/A"
elif [[ "$a4_score" -gt 0 ]]; then
  pass "A4" "$a4_score scoring runs alongside $a1_growth searches"
  echo "  A4 PASS  Scoring active: $a4_score runs"
else
  warn "A4" "Searches happened but no scoring runs"
  echo "  A4 WARN  No scoring runs despite $a1_growth searches"
fi

# ══════════════════════════════════════════════════════════════════
# A5: Metrics monotonic (counters never decrease excl. restart)
# ══════════════════════════════════════════════════════════════════
a5_counters=("search.requests_total" "search.failed_total" "download.completed_total"
             "download.failed_total" "download.enqueued_total" "feed.crawls_total"
             "feed.items_seen_total" "scoring.runs_total" "enrichment.requests_total")
a5_violations=""

for counter in "${a5_counters[@]}"; do
  decrease=$(jq -sr "
    [.[] | select(.in_restart_window == false) | .${counter} // 0] |
    . as \$arr |
    [range(1; length) | select(\$arr[.] < \$arr[. - 1])] |
    length
  " "$INPUT")
  if [[ "$decrease" -gt 0 ]]; then
    a5_violations="${a5_violations:+$a5_violations, }$counter ($decrease decreases)"
  fi
done

if [[ -z "$a5_violations" ]]; then
  pass "A5"
  echo "  A5 PASS  All counters monotonic"
else
  fail "A5" "Non-monotonic counters: $a5_violations"
  echo "  A5 FAIL  Counter decreases: $a5_violations"
fi

# ══════════════════════════════════════════════════════════════════
# R1: Recovery time (<60s)
# ══════════════════════════════════════════════════════════════════
echo ""
echo "── Recovery ──────────────────────────────────────────────────"

has_restart=$(jq -sr '[.[] | select(.phase == "post_restart")] | length > 0' "$INPUT")
if [[ "$has_restart" == "false" ]]; then
  echo "  (No restart occurred — recovery checks skipped)"
  pass "R1" "No restart"
  pass "R2" "No restart"
  pass "R3" "No restart"
else
  # R1: Find recovery time from events log
  events_file="${INPUT%results.jsonl}events.log"
  if [[ -f "$events_file" ]]; then
    r1_time=$(grep -oP 'Healthy after \K[0-9]+' "$events_file" | head -1) || r1_time=""
    if [[ -n "$r1_time" ]]; then
      if [[ "$r1_time" -le 60 ]]; then
        pass "R1" "Recovered in ${r1_time}s"
        echo "  R1 PASS  Recovery in ${r1_time}s"
      else
        fail "R1" "Recovery took ${r1_time}s (> 60s)"
        echo "  R1 FAIL  Recovery took ${r1_time}s (limit: 60s)"
      fi
    else
      r1_timeout=$(grep "Recovery exceeded" "$events_file" || true)
      if [[ -n "$r1_timeout" ]]; then
        fail "R1" "Recovery timed out"
        echo "  R1 FAIL  Recovery timed out (> 60s)"
      else
        warn "R1" "Could not determine recovery time"
        echo "  R1 WARN  Recovery time unknown"
      fi
    fi
  else
    warn "R1" "Events log not found"
    echo "  R1 WARN  Events log not found at $events_file"
  fi

  # R2: Persistence recovery — download queue state preserved
  r2_result=$(jq -sr '
    # Last pre-restart tick and first post-restart tick
    ([.[] | select(.phase == "active" or .phase == "pre_restart")] | last) as $pre |
    ([.[] | select(.phase == "post_restart")] | first) as $post |
    if $pre == null or $post == null then "no_data"
    else
      "\($pre.download.queue_size // 0);\($post.download.queue_size // 0);\($pre.download.completed_total // 0);\($post.download.completed_total // 0)"
    end
  ' "$INPUT")

  if [[ "$r2_result" == "no_data" ]]; then
    warn "R2" "Insufficient data for persistence check"
    echo "  R2 WARN  Insufficient data for persistence check"
  else
    IFS=';' read -r r2_pre_q r2_post_q r2_pre_dl r2_post_dl <<< "$r2_result"
    r2_issues=""
    # Completed count should not decrease
    if [[ "$r2_post_dl" -lt "$r2_pre_dl" ]]; then
      r2_issues="completed_total decreased ($r2_pre_dl → $r2_post_dl)"
    fi
    if [[ -z "$r2_issues" ]]; then
      pass "R2" "queue: $r2_pre_q→$r2_post_q, completed: $r2_pre_dl→$r2_post_dl"
      echo "  R2 PASS  State preserved: queue=$r2_pre_q→$r2_post_q, completed=$r2_pre_dl→$r2_post_dl"
    else
      warn "R2" "$r2_issues"
      echo "  R2 WARN  Persistence issue: $r2_issues"
    fi
  fi

  # R3: Actors resume — metrics grow post-restart
  r3_result=$(jq -sr '
    ([.[] | select(.phase == "post_restart") | select(.in_restart_window == false)] | first) as $first_post |
    ([.[] | select(.phase == "post_restart") | select(.in_restart_window == false)] | last) as $last_post |
    if $first_post == null or $last_post == null then "no_data"
    else
      (($last_post.search.requests_total // 0) > ($first_post.search.requests_total // 0)) as $search_grew |
      (($last_post.feed.crawls_total // 0) > ($first_post.feed.crawls_total // 0)) as $feed_grew |
      (($last_post.download.completed_total // 0) >= ($first_post.download.completed_total // 0)) as $dl_ok |
      "\($search_grew);\($feed_grew);\($dl_ok)"
    end
  ' "$INPUT")

  if [[ "$r3_result" == "no_data" ]]; then
    warn "R3" "Insufficient post-restart data"
    echo "  R3 WARN  Insufficient post-restart data"
  else
    IFS=';' read -r r3_search r3_feed r3_dl <<< "$r3_result"
    r3_issues=""
    [[ "$r3_search" == "false" ]] && r3_issues="${r3_issues:+$r3_issues, }search stalled"
    [[ "$r3_feed" == "false" ]] && r3_issues="${r3_issues:+$r3_issues, }feed stalled"
    if [[ -z "$r3_issues" ]]; then
      pass "R3"
      echo "  R3 PASS  Actors resumed post-restart"
    else
      warn "R3" "Post-restart: $r3_issues"
      echo "  R3 WARN  Post-restart stalls: $r3_issues"
    fi
  fi
fi

# ══════════════════════════════════════════════════════════════════
# Summary
# ══════════════════════════════════════════════════════════════════
echo ""
echo "══════════════════════════════════════════════════════════════"
echo "  SUMMARY"
echo "══════════════════════════════════════════════════════════════"

fail_count=0
warn_count=0
pass_count=0

for id in H1 H2 M1 M2 M3 D1 D2 D3 A1 A2 A3 A4 A5 R1 R2 R3; do
  result="${RESULTS[$id]:-SKIP}"
  evidence="${EVIDENCE[$id]:-}"
  case "$result" in
    FAIL) (( fail_count++ )) ;;
    WARN) (( warn_count++ )) ;;
    PASS) (( pass_count++ )) ;;
  esac
done

echo ""
printf "  %-6s %-30s %s\n" "ID" "Check" "Result"
printf "  %-6s %-30s %s\n" "──" "─────" "──────"

print_check() {
  local id="$1" name="$2"
  local result="${RESULTS[$id]:-SKIP}"
  local color=""
  local reset=""
  if [[ -t 1 ]]; then
    case "$result" in
      PASS) color="\033[32m"; reset="\033[0m" ;;
      WARN) color="\033[33m"; reset="\033[0m" ;;
      FAIL) color="\033[31m"; reset="\033[0m" ;;
    esac
  fi
  printf "  %-6s %-30s ${color}%s${reset}\n" "$id" "$name" "$result"
}

print_check "H1" "Never unhealthy"
print_check "H2" "No OOM kill"
print_check "M1" "No memory leak"
print_check "M2" "GC heap bounded"
print_check "M3" "Thread pool stable"
print_check "D1" "No download failures"
print_check "D2" "Queue drains"
print_check "D3" "Disk cleanup"
print_check "A1" "Search active"
print_check "A2" "No search failures"
print_check "A3" "Feed crawling"
print_check "A4" "Scoring active"
print_check "A5" "Metrics monotonic"
print_check "R1" "Recovery time"
print_check "R2" "Persistence recovery"
print_check "R3" "Actors resume"

echo ""

# Overall verdict
if [[ "$fail_count" -gt 0 ]]; then
  verdict="FAIL"
  verdict_color="\033[31m"
elif [[ "$warn_count" -gt 0 ]]; then
  verdict="WARN"
  verdict_color="\033[33m"
else
  verdict="PASS"
  verdict_color="\033[32m"
fi

reset=""
[[ -t 1 ]] && reset="\033[0m"

printf "\n  Overall: ${verdict_color}%s${reset}  (%d pass, %d warn, %d fail)\n\n" \
  "$verdict" "$pass_count" "$warn_count" "$fail_count"

# Exit code: 0=PASS, 1=FAIL, 2=WARN
case "$verdict" in
  PASS) exit 0 ;;
  WARN) exit 2 ;;
  FAIL) exit 1 ;;
esac
