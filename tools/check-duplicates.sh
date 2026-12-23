#!/usr/bin/env bash
# Usage: tools/check-duplicates.sh
# Prints every "name 2" or "name 2.ext" copy in the source folders and exits 1 if
# there are any, else 0. iCloud makes such copies in a synced folder, and a copied
# .cs file defines its classes twice, so nothing compiles.
set -uo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root" || exit 1

folders=()
for folder in game/Assets game/Packages game/ProjectSettings tools art; do
  [[ -d "$folder" ]] && folders+=("$folder")
done

found="$(find "${folders[@]}" \( -name '* 2' -o -name '* 2.*' \) -print)" || exit 1
if [[ -n "$found" ]]; then
  echo "$found"
  exit 1
fi
