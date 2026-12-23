#!/usr/bin/env bash
# Usage: tools/test.sh editmode|playmode|all [extra Unity args, e.g. -testFilter Name]
#        tools/test.sh art
# art runs the Python tests of tools/art and checks art/manifest.json, without Unity.
# The others run Unity tests in batch mode. Exits 0 only when Unity exits 0, at least one
# test ran and none failed.
set -uo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"

# Only our own test assemblies count. The Input System stays testable in
# Packages/manifest.json because InputTestFixture needs that, but its own tests
# must neither count towards the total nor fail the run.
assemblies_for() {
  case "$1" in
    EditMode) echo "Hoverboard.Simulation.Tests;Hoverboard.Game.Tests" ;;
    PlayMode) echo "Hoverboard.Game.PlayTests" ;;
  esac
}

run() {
  local platform="$1"
  shift
  local results="$root/artifacts/$platform.xml"
  local log="$root/artifacts/$platform.log"

  # Unity leaves the lockfile behind after an aborted batch run (a compile error,
  # for one), so only a lockfile that some process holds open means "in use".
  # Without lsof there's no telling, so any lockfile counts.
  local lock="$root/game/Temp/UnityLockfile" held=0
  if command -v lsof >/dev/null 2>&1; then
    lsof "$lock" >/dev/null 2>&1 && held=1
  elif [[ -e "$lock" ]]; then
    held=1
  fi
  if (( held )); then
    echo "Close the Unity editor first" >&2
    return 1
  fi

  local unity
  unity="$("$root/tools/unity.sh")" || return 1

  mkdir -p "$root/artifacts"
  # A stale results file must never pass for this run.
  rm -f "$results"

  "$unity" -batchmode -nographics -projectPath "$root/game" \
    -runTests -testPlatform "$platform" -assemblyNames "$(assemblies_for "$platform")" \
    -testResults "$results" -logFile "$log" "$@"
  local rc=$?

  if [[ ! -f "$results" ]]; then
    echo "$platform: FAILED, no results file (Unity exit $rc). See $log" >&2
    grep -E "error CS[0-9]+" "$log" | sort -u >&2
    return 1
  fi

  local summary total passed failed
  summary="$(grep -m1 '<test-run ' "$results")"
  total="$(sed -E 's/.* total="([0-9]+)".*/\1/' <<<"$summary")"
  passed="$(sed -E 's/.* passed="([0-9]+)".*/\1/' <<<"$summary")"
  failed="$(sed -E 's/.* failed="([0-9]+)".*/\1/' <<<"$summary")"
  echo "$platform: total=$total passed=$passed failed=$failed"

  if [[ "$rc" != "0" || "$failed" != "0" || ! "$total" =~ ^[1-9][0-9]*$ ]]; then
    echo "$platform: FAILED (Unity exit $rc, total=$total, failed=$failed). See $log" >&2
    return 1
  fi
}

if ! copies="$("$root/tools/check-duplicates.sh")"; then
  echo "iCloud made duplicate files; remove them first" >&2
  echo "$copies" >&2
  exit 1
fi

case "${1:-}" in
  editmode) shift; run EditMode "$@" ;;
  playmode) shift; run PlayMode "$@" ;;
  art)
    status=0
    python3 -m unittest discover -s "$root/tools/art/tests" || status=1
    "$root/tools/art/run.sh" check || status=1
    exit "$status"
    ;;
  all)
    shift
    status=0
    run EditMode "$@" || status=1
    run PlayMode "$@" || status=1
    exit "$status"
    ;;
  *)
    echo "Usage: tools/test.sh editmode|playmode|all|art" >&2
    exit 2
    ;;
esac
