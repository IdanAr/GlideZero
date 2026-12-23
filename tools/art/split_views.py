"""Cuts a sheet with two views into front.png and back.png: split_views.py <sheet.png> <folder>"""
import sys
from pathlib import Path

from PIL import Image

sheet = Image.open(sys.argv[1]).convert("RGBA")
half = sheet.width // 2
for name, left in (("front", 0), ("back", half)):
    view = sheet.crop((left, 0, left + half, sheet.height))
    square = Image.new("RGBA", (sheet.height, sheet.height), "white")
    square.alpha_composite(view, ((sheet.height - half) // 2, 0))
    square.convert("RGB").save(Path(sys.argv[2]) / f"{name}.png")
