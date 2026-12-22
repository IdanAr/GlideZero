#!/usr/bin/env bash
# Prints the path of the editor binary for the project's Unity version.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
ver="$(awk '/^m_EditorVersion:/ {print $2}' "$root/game/ProjectSettings/ProjectVersion.txt" | tr -d '\r')"
bin="/Applications/Unity/Hub/Editor/$ver/Unity.app/Contents/MacOS/Unity"

if [[ ! -x "$bin" ]]; then
  echo "Unity $ver not installed" >&2
  exit 1
fi
echo "$bin"
