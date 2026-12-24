#!/usr/bin/env bash
# Usage: tools/art/run.sh clean <id>   raw model -> FBX and PNG in the game's Art folder
#        tools/art/run.sh fit-outfit <id>   the same for the base rider and outfits, on their skeleton
#        tools/art/run.sh clips [rig] [move]   the riders' moves, on hb_rig, street_rig or both
#        tools/art/run.sh boards       the three hoverboards
#        tools/art/run.sh perk-box     the perk box of the street tracks
#        tools/art/run.sh sounds       the placeholder effects and music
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
  fit-outfit)
    [[ $# == 2 ]] || { echo "Usage: tools/art/run.sh fit-outfit <id>" >&2; exit 2; }
    exec "$here/blender.sh" --python "$here/fit_outfit.py" -- "$2"
    ;;
  clips)
    [[ $# -ge 2 ]] && exec "$here/blender.sh" --python "$here/clips.py" -- "${@:2}"
    "$0" clips hb_rig &
    "$0" clips street_rig
    wait $!
    ;;
  boards) exec "$here/blender.sh" --python "$here/boards.py" ;;
  perk-box) exec "$here/blender.sh" --python "$here/perk_box.py" ;;
  sounds) exec python3 "$here/sounds.py" ;;
  check) exec python3 "$here/manifest.py" ;;
  *)
    echo "Usage: tools/art/run.sh clean <id> | fit-outfit <id> | clips [rig] [move] | boards | perk-box | sounds | check" >&2
    exit 2
    ;;
esac
