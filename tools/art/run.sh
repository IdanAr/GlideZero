#!/usr/bin/env bash
# Usage: tools/art/run.sh clean <id>   raw model -> FBX and PNG in the game's Art folder
#        tools/art/run.sh check        checks art/manifest.json
# ART_ROOT works on another folder laid out like the repo, for tests.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
export ART_ROOT="${ART_ROOT:-$(cd "$here/../.." && pwd)}"

case "${1:-}" in
  clean)
    [[ $# == 2 ]] || { echo "Usage: tools/art/run.sh clean <id>" >&2; exit 2; }
    exec "$here/blender.sh" --python "$here/clean.py" -- "$2"
    ;;
  check) exec python3 "$here/manifest.py" ;;
  *)
    echo "Usage: tools/art/run.sh clean <id> | check" >&2
    exit 2
    ;;
esac
