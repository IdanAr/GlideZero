"""Cuts the small pictures of heads, clothes and boards out of what `GlideZero -showcase DIR -parts` drew.

Usage: python3 tools/art/parts.py DIR
"""
import json
import sys
from datetime import date
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
FOLDER = ROOT / "game/Assets/GlideZero/Art/Pictures"
MANIFEST = ROOT / "art/manifest.json"
SIZE = 160
EDGE = 0.06  # Of the longer side, left free all round.
CHANGED = 0.02  # Of a piece, for its second colours to be worth offering.


def cut(picture):
    """What is drawn, in the middle of a see-through square."""
    seen = picture.convert("RGBA")
    box = seen.getchannel("A").point(lambda a: 255 if a > 8 else 0).getbbox()
    if box is None:
        raise ValueError("nothing is drawn")
    part = seen.crop(box)
    side = round(max(part.size) * (1 + 2 * EDGE))
    square = Image.new("RGBA", (side, side))
    square.paste(part, ((side - part.width) // 2, (side - part.height) // 2))
    # By how much each pixel covers, or the black behind would darken the edges.
    return square.convert("RGBa").resize((SIZE, SIZE), Image.LANCZOS).convert("RGBA")


def same(first, second):
    """Nobody could tell the two apart: the piece comes in one colour."""
    a, b = (np.asarray(picture).astype(int) for picture in (first, second))
    seen = (a[..., 3] > 128) & (b[..., 3] > 128)
    return (np.abs(a - b)[..., :3].max(-1)[seen] > 40).mean() < CHANGED


def entry(name):
    return {
        "id": name, "kind": "picture", "tool": "The game itself", "model": "Showcase.Parts, then tools/art/parts.py",
        "prompt": "", "taskId": "", "date": date.today().isoformat(), "credits": 0, "licence": "Made for this project",
        "files": [f"game/Assets/GlideZero/Art/Pictures/{name}.png"],
    }


if __name__ == "__main__":
    drawn = sorted(Path(sys.argv[1]).glob("part-*.png"))
    if not drawn:
        sys.exit(f"no part-*.png in {sys.argv[1]}")
    parts = {}
    for path in drawn:
        with Image.open(path) as picture:
            parts[path.stem] = cut(picture)
    # The menu offers as many colours as there are pictures.
    parts = {name: part for name, part in parts.items()
             if not name.endswith("-1") or not same(parts[name[:-1] + "0"], part)}
    for old in FOLDER.glob("part-*.png"):
        if old.stem not in parts:
            old.unlink()
    for name, part in parts.items():
        part.save(FOLDER / f"{name}.png", optimize=True)

    manifest = json.loads(MANIFEST.read_text())
    assets = [asset for asset in manifest["assets"] if not asset["id"].startswith("part-") or asset["id"] in parts]
    known = {asset["id"] for asset in assets}
    manifest["assets"] = assets + [entry(name) for name in parts if name not in known]
    MANIFEST.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n")
    print(len(parts), "pictures")
