#!/usr/bin/env bash
# Runs Blender without a window or the user's own settings, passing on all arguments.
# Set BLENDER to use another copy.
set -euo pipefail

blender="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
if [[ ! -x "$blender" ]]; then
  echo "Blender not found at $blender. Install it with: brew install --cask blender" >&2
  exit 1
fi
# A script that fails must fail the run.
exec "$blender" --background --factory-startup --python-exit-code 1 "$@"
