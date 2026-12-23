#!/usr/bin/env bash
# Usage: tools/build.sh mac|win|all
# Builds the players in batch mode into builds/. Exits 0 only when every target
# asked for was built.
set -uo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"

# Unity names the program inside the app after the product, "Hoverboard (codename)".
# It is run from the command line, so it is plain "Hoverboard". The app must be
# signed again after the change, which is done outside the repo: where iCloud
# Drive syncs the folder, it adds attributes that codesign refuses, and "name 2"
# copies of rebuilt files.
finish_mac_app() {
  local app="$1" stage copy
  stage="$(mktemp -d)" || return 1
  copy="$stage/Hoverboard.app"
  if ! mv "$app" "$copy"; then
    rmdir "$stage"
    return 1
  fi
  # On any failure the app goes back where the build put it, or its place is said.
  if ! sign_staged_app "$copy"; then
    if mv "$copy" "$app" && rmdir "$stage"; then
      echo "mac: the app is back at $app, unsigned" >&2
    else
      echo "mac: the app is left at $copy" >&2
    fi
    return 1
  fi
  if ! mv "$copy" "$app"; then
    echo "mac: the signed app is left at $copy" >&2
    return 1
  fi
  rmdir "$stage"
}

# Renames the program and signs the app, in the staging folder.
sign_staged_app() {
  local copy="$1" program
  program="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$copy/Contents/Info.plist")" || return 1
  if [[ "$program" != "Hoverboard" ]]; then
    mv "$copy/Contents/MacOS/$program" "$copy/Contents/MacOS/Hoverboard" || return 1
    /usr/libexec/PlistBuddy -c 'Set :CFBundleExecutable Hoverboard' "$copy/Contents/Info.plist" || return 1
  fi
  xattr -cr "$copy" && codesign --force --sign - "$copy" && codesign --verify --deep --strict "$copy"
}

build() {
  local method="$1" name="$2" output="$3"
  local log="$root/artifacts/build-$name.log"

  # The same test for an open editor as in tools/test.sh.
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

  # .../<version>/Unity.app/Contents/MacOS/Unity
  if [[ "$name" == "win" && ! -d "${unity%/Unity.app/*}/PlaybackEngines/WindowsStandaloneSupport" ]]; then
    echo "BLOCKED: Windows Build Support (Mono) is not installed — add it in Unity Hub" >&2
    return 1
  fi

  mkdir -p "$root/artifacts"
  # A stale build must never pass for this run.
  rm -rf "$root/builds/$name"

  "$unity" -batchmode -quit -projectPath "$root/game" \
    -executeMethod "Hoverboard.Editor.BuildScript.$method" -logFile "$log"
  local rc=$?

  if [[ "$rc" != "0" || ! -e "$root/$output" ]]; then
    echo "$name: FAILED (Unity exit $rc). See $log" >&2
    grep -E "error CS[0-9]+|^BUILD " "$log" | sort -u >&2
    return 1
  fi

  if [[ "$name" == "mac" ]] && ! finish_mac_app "$root/$output"; then
    echo "mac: FAILED, could not rename and sign $output" >&2
    return 1
  fi

  # The Windows player is its whole folder, not only the .exe.
  local sized="$root/$output"
  [[ "$name" == "win" ]] && sized="$root/builds/win"
  echo "$name: $root/$output ($(du -sh "$sized" | cut -f1 | tr -d ' '))"
}

mac() { build BuildMac mac builds/mac/Hoverboard.app; }
win() { build BuildWindows win builds/win/Hoverboard.exe; }

if ! copies="$("$root/tools/check-duplicates.sh")"; then
  echo "iCloud made duplicate files; remove them first" >&2
  echo "$copies" >&2
  exit 1
fi

case "${1:-}" in
  mac) mac ;;
  win) win ;;
  all)
    status=0
    mac || status=1
    win || status=1
    exit "$status"
    ;;
  *)
    echo "Usage: tools/build.sh mac|win|all" >&2
    exit 2
    ;;
esac
