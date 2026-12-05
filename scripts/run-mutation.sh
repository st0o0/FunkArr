#!/usr/bin/env bash
# Usage: scripts/run-mutation.sh [Project] [--local]
# No project: runs every target in src/mutation-targets.txt. With a project (e.g. FunkArr.Scoring): just that one.
# Default: inside the .NET SDK container (needs Docker, works on Windows too); --local runs the tool directly
# with the installed SDK (CI, Linux/macOS, Windows via Git Bash). Reports land in src/<Project>.Tests/StrykerOutput.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
targets_file="$root/src/mutation-targets.txt"
local_mode=false
project=""

for arg in "$@"; do
  case "$arg" in
    --local) local_mode=true ;;
    *) project="$arg" ;;
  esac
done

targets=()
if [ -n "$project" ]; then
  targets=("$project")
else
  while IFS= read -r line; do
    line="$(echo "$line" | tr -d '[:space:]')"
    [ -z "$line" ] && continue
    [[ "$line" == \#* ]] && continue
    targets+=("$line")
  done < "$targets_file"
fi

run_stryker() {
  local target="$1"
  local tests="${target}.Tests"
  local args="--config-file ../stryker-config.json --project ${target}.csproj"
  echo "=== Mutating: $target (tests: $tests) ==="
  if $local_mode; then
    (
      cd "$root/src/$tests"
      dotnet tool restore --tool-manifest "$root/dotnet-tools.json" >/dev/null
      if [ "${OS:-}" = "Windows_NT" ]; then
        # Stryker's project analysis prefers Visual Studio's MSBuild, which cannot resolve an SDK installed
        # outside Program Files. Point it at the SDK that global.json selects.
        sdk_version="$(dotnet --version | tr -d '\r')"
        sdk_root="$(dotnet --list-sdks | tr -d '\r' | sed -n "s/^${sdk_version} \[\(.*\)\]$/\1/p" | head -n 1)"
        export MSBUILD_EXE_PATH="${sdk_root}\\${sdk_version}\\MSBuild.dll"
        export MSBuildSDKsPath="${sdk_root}\\${sdk_version}\\Sdks"
      fi
      dotnet stryker $args
    )
  else
    MSYS_NO_PATHCONV=1 docker run --rm -v "$(cd "$root" && (pwd -W 2>/dev/null || pwd)):/repo" -w "/repo/src/$tests" \
      mcr.microsoft.com/dotnet/sdk:10.0 bash -c \
      "dotnet tool restore --tool-manifest /repo/dotnet-tools.json >/dev/null && dotnet dotnet-stryker $args"
  fi
}

failed=()
for target in "${targets[@]}"; do
  if ! run_stryker "$target"; then
    failed+=("$target")
  fi
done

echo
echo "=== Mutation testing summary ==="
echo "Targets: ${#targets[@]}"
echo "Failed:  ${#failed[@]}"
if [ ${#failed[@]} -gt 0 ]; then
  echo "Failed projects: ${failed[*]}"
  exit 1
fi
