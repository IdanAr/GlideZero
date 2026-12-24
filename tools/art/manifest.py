"""Reads and checks art/manifest.json, the record of how every asset was made.

Run directly, it prints every problem and exits 1 if there are any.
"""
import json
import os
import re
import sys
from datetime import date
from pathlib import Path

KINDS = {"rider", "outfit", "board", "prop", "texture", "picture", "clip", "sound", "font", "concept"}

# (triangles, texture pixels), from the plan's Global Constraints.
BUDGETS = {
    "rider": (15000, 2048),
    "outfit": (15000, 2048),
    "street_rig": (30000, 2048),
    "board": (3000, 1024),
    "small": (2000, 512),
    "medium": (6000, 1024),
    "landmark": (20000, 2048),
}
SIZES = {"small", "medium", "landmark"}
# The skeletons an outfit can be on. The first is meant when an entry names none.
RIGS = ("hb_rig", "street_rig")

# Only these may ship. Meshy's free plan gives CC BY 4.0, which may not be used.
LICENCES = {"Made for this project", "Meshy paid plan", "SIL OFL 1.1"}

REQUIRED = ("tool", "model", "prompt", "taskId", "date", "credits", "licence", "files")


def load(root):
    with open(Path(root) / "art/manifest.json", encoding="utf-8") as f:
        return json.load(f)


def entry(root, asset_id):
    for item in load(root)["assets"]:
        if item.get("id") == asset_id:
            return item
    raise SystemExit(f"{asset_id}: not in art/manifest.json")


def problems(data, root):
    found, seen = [], set()
    for item in data["assets"]:
        asset_id = item.get("id", "(no id)")
        found += [f"{asset_id}: {problem}" for problem in _entry_problems(item, Path(root))]
        if asset_id in seen:
            found.append(f"{asset_id}: listed twice")
        seen.add(asset_id)
    return found


def _entry_problems(item, root):
    if not re.fullmatch(r"[a-z0-9]+(-[a-z0-9]+)*", item.get("id", "")):
        yield "the id must be lowercase-with-dashes"
    for key in REQUIRED:
        if key not in item:
            yield f"{key} is missing"

    if "licence" in item and item["licence"] not in LICENCES:
        yield f"licence '{item['licence']}' may not ship; allowed: {', '.join(sorted(LICENCES))}"
    try:
        date.fromisoformat(item.get("date", "2000-01-01"))
    except ValueError:
        yield f"date '{item['date']}' is not YYYY-MM-DD"
    for file in item.get("files", []):
        if not (root / file).is_file():
            yield f"file {file} doesn't exist"

    kind = item.get("kind")
    if kind not in KINDS:
        yield f"kind '{kind}' is not one of {', '.join(sorted(KINDS))}"
    if kind == "prop" and item.get("size") not in SIZES:
        yield f"size must be one of {', '.join(sorted(SIZES))}"
    if kind == "outfit":
        for key in ("displayName", "mainColor"):
            if not item.get(key):
                yield f"{key} is missing"
        yield from _colourway_problems(item)
    rig = item.get("rig", RIGS[0])
    if rig not in RIGS:
        yield f"rig '{rig}' is not one of {', '.join(RIGS)}"

    budget = BUDGETS.get(item.get("size") if kind == "prop" else rig if kind == "outfit" and rig in BUDGETS else kind)
    if budget is None:
        return
    # A board is flat, so its length is what sets its scale.
    measure = "lengthMetres" if kind == "board" else "heightMetres"
    if not _positive(item.get(measure)):
        yield f"{measure} is missing or not above 0"
    for key, limit in zip(("triangles", "texturePixels"), budget):
        if not _positive(item.get(key)):
            yield f"{key} is missing or not above 0"
        elif item[key] > limit:
            yield f"{key} {item[key]} is over the limit of {limit}"


def _colourway_problems(item):
    """The other colours a street rider can be had in, each with a picture of its own."""
    ways = item.get("colourways", [])
    if ways and not item.get("colourName"):
        yield "colourName is missing: the first colours need a name too"
    for number, way in enumerate(ways, 2):
        if not way.get("displayName"):
            yield f"colourway {number}: displayName is missing"
        if not re.fullmatch(r"#[0-9A-Fa-f]{6}", way.get("mainColor") or ""):
            yield f"colourway {number}: mainColor must be like #E0263C"
        if not way.get("changes"):
            yield f"colourway {number}: changes is missing"
        for material in way.get("changes") or {}:
            if material not in item.get("colours", {}):
                yield f"colourway {number}: the outfit has no {material} to change"


def _positive(value):
    return isinstance(value, (int, float)) and value > 0


if __name__ == "__main__":
    data = load(os.environ["ART_ROOT"])
    bad = problems(data, os.environ["ART_ROOT"])
    for problem in bad:
        print(problem, file=sys.stderr)
    print(f"manifest: {len(data['assets'])} assets, {len(bad)} problems")
    sys.exit(1 if bad else 0)
