"""Cuts a sheet with two views into front.png and back.png: split_views.py <sheet.png> <folder> [background]

White clothes need a darker background than white, or their edges get lost.
"""
import sys
from pathlib import Path

from PIL import Image

background = sys.argv[3] if len(sys.argv) > 3 else "white"
sheet = Image.open(sys.argv[1]).convert("RGBA")
half = sheet.width // 2
for name, left in (("front", 0), ("back", half)):
    view = sheet.crop((left, 0, left + half, sheet.height))
    square = Image.new("RGBA", (sheet.height, sheet.height), background)
    square.alpha_composite(view, ((sheet.height - half) // 2, 0))
    square.convert("RGB").save(Path(sys.argv[2]) / f"{name}.png")
