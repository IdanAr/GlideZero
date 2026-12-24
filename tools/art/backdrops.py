"""Blurs and darkens each track's picture, to stand behind the rider in the menus.

Usage: python3 tools/art/backdrops.py
"""
from pathlib import Path

from PIL import Image, ImageEnhance, ImageFilter

FOLDER = Path(__file__).resolve().parents[2] / "game/Assets/GlideZero/Art/Pictures"
SIZE = (640, 360)  # Blurred, so a third of the screen's own size is plenty.
BLUR = 7
NIGHT = (11, 14, 21)  # The colour of the menus' panels.
SHARE_OF_NIGHT = 0.62


def tracks():
    return sorted(path.stem.removeprefix("backdrop-") for path in FOLDER.glob("backdrop-*.png"))


def blurred(track):
    with Image.open(FOLDER / f"backdrop-{track}.png") as sharp:
        small = sharp.convert("RGB").resize(SIZE, Image.LANCZOS)
    soft = ImageEnhance.Color(small.filter(ImageFilter.GaussianBlur(BLUR))).enhance(0.8)
    return Image.blend(soft, Image.new("RGB", SIZE, NIGHT), SHARE_OF_NIGHT)


if __name__ == "__main__":
    for name in tracks():
        blurred(name).save(FOLDER / f"blur-{name}.png", optimize=True)
        print(name)
