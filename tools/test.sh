#!/usr/bin/env bash
# Usage: tools/test.sh editmode|playmode|all
# Runs Unity tests in batch mode. Exits 0 only when every test passes.
set -uo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"

run() {
  local platform="$1"
  local results="$root/artifacts/$platform.xml"
  local log="$root/artifacts/$platform.log"

  # Unity leaves the lockfile behind after an aborted batch run (a compile error,
  # for one), so only a lockfile that some process holds open means "in use".
  if lsof "$root/game/Temp/UnityLockfile" >/dev/null 2>&1; then
    echo "Close the Unity editor first" >&2
    return 1
  fi

  local unity
  unity="$("$root/tools/unity.sh")" || return 1

  mkdir -p "$root/artifacts"
  # A stale results file must never pass for this run.
  rm -f "$results"

  "$unity" -batchmode -nographics -projectPath "$root/game" \
    -runTests -testPlatform "$platform" \
    -testResults "$results" -logFile "$log"

  if [[ ! -f "$results" ]]; then
    echo "$platform: FAILED, no results file. See $log" >&2
    grep -E "error CS[0-9]+" "$log" | sort -u >&2
    return 1
  fi

  local summary total passed failed
  summary="$(grep -m1 '<test-run ' "$results")"
  total="$(sed -E 's/.* total="([0-9]+)".*/\1/' <<<"$summary")"
  passed="$(sed -E 's/.* passed="([0-9]+)".*/\1/' <<<"$summary")"
  failed="$(sed -E 's/.* failed="([0-9]+)".*/\1/' <<<"$summary")"
  echo "$platform: total=$total passed=$passed failed=$failed"

  [[ "$failed" == "0" ]]
}

case "${1:-}" in
  editmode) run EditMode ;;
  playmode) run PlayMode ;;
  all)
    status=0
    run EditMode || status=1
    run PlayMode || status=1
    exit "$status"
    ;;
  *)
    echo "Usage: tools/test.sh editmode|playmode|all" >&2
    exit 2
    ;;
esac
