"""Draws the flat, repeating pictures of the road and the ground, the same on every run.

Usage: python3 tools/art/textures.py [name ...]

Sizes are in metres, so that paint is as wide on the track as it says here. The bottom of a
picture is where it starts along the road. Colours follow art/style-guide.md.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

FOLDER = Path(__file__).resolve().parents[2] / "game/Assets/Hoverboard/Art/Textures"
SMOOTH = 3  # Samples each way per pixel, which softens the edges of shapes.


def rgb(colour):
    return np.array([int(colour[i:i + 2], 16) for i in (1, 3, 5)], dtype=np.float32)


class Sheet:
    """A picture that wraps round at its edges, painted shape by shape."""

    def __init__(self, base, metres, pixels):
        self.metres, self.pixels = metres, pixels
        across, along = (np.arange(n * SMOOTH, dtype=np.float32) + 0.5 for n in pixels)
        self.x = (across * metres[0] / (pixels[0] * SMOOTH))[None, :]
        self.y = (metres[1] - along * metres[1] / (pixels[1] * SMOOTH))[:, None]
        self.paint = np.empty((pixels[1] * SMOOTH, pixels[0] * SMOOTH, 3), dtype=np.float32)
        self.paint[:] = rgb(base)

    def fill(self, mask, colour):
        self.paint[np.broadcast_to(mask, self.paint.shape[:2])] = rgb(colour)

    def from_point(self, x, y):
        """Metres from a point, the short way round the edges."""
        width, length = self.metres
        return ((self.x - x + width / 2) % width - width / 2,
                (self.y - y + length / 2) % length - length / 2)

    def chips(self, seed, count, colour, size, margin=0.0):
        """Slanted angular flecks."""
        random = np.random.RandomState(seed)
        for _ in range(count):
            dx, dy = self.from_point(margin + random.rand() * (self.metres[0] - 2 * margin),
                                     random.rand() * self.metres[1])
            reach = size * (0.6 + 0.8 * random.rand())
            lean = random.choice((-0.6, 0.6))
            self.fill(np.abs(dx + lean * dy) + 1.6 * np.abs(dy) < reach, colour)

    def picture(self):
        width, height = self.pixels
        cells = self.paint.reshape(height, SMOOTH, width, SMOOTH, 3)
        return np.round(cells.mean(axis=(1, 3))).astype(np.uint8)


def road(width, base, shoulder, chip, seam, line, lane):
    sheet = Sheet(base, (width, 8.0), (1024, 512))
    x, y = sheet.x, sheet.y
    edge = np.minimum(x, width - x)
    sheet.chips(3, 26, chip, 0.32, margin=1.6)
    # A slab joint across the road, where the picture repeats.
    sheet.fill((np.abs(y - 4.0) < 0.04) & (edge > 1.0), seam)
    sheet.fill(edge < 0.95, shoulder)
    sheet.fill((edge > 0.6) & (edge < 0.85), line)
    for part in (1 / 3, 2 / 3):
        # Slanted ends, so that the dashes lean forward.
        along = y - 0.6 * np.abs(x - width * part)
        sheet.fill((np.abs(x - width * part) < 0.11) & (along > 0.8) & (along < 3.4), lane)
    return sheet


def planks(boards, gap, nail):
    sheet = Sheet(boards[0], (8.0, 4.0), (512, 256))
    x, y = sheet.x, sheet.y
    board = np.floor(y / 0.5).astype(int) % 8
    for index in range(8):
        # Neighbours always differ, the first and the last too.
        colour = boards[(0, 1, 2, 1, 0, 2, 0, 1)[index]]
        sheet.fill(board == index, colour)
    within = y % 0.5
    sheet.fill((within < 0.035) | (within > 0.465), gap)
    for at in (0.7, 7.3):
        sheet.fill((x - at) ** 2 + (within - 0.25) ** 2 < 0.06 ** 2, nail)
    return sheet


def grass(base, patch, blade):
    sheet = Sheet(base, (8.0, 8.0), (512, 512))
    sheet.chips(11, 7, patch, 0.9)
    random = np.random.RandomState(12)
    for _ in range(26):
        dx, dy = sheet.from_point(*(random.rand(2) * 8.0))
        for lean in (-0.6, 0.0, 0.6):
            # Three blades from one root, each narrowing to its tip.
            half = 0.05 * (1 - dy / 0.34)
            sheet.fill((dy > 0) & (dy < 0.34) & (np.abs(dx - lean * dy) < half), blade)
    return sheet


def paving(base, zigzag, joint):
    sheet = Sheet(base, (4.0, 4.0), (512, 512))
    wave = np.abs(sheet.x % 2.0 - 1.0)
    along = (sheet.y + wave) % 2.0
    sheet.fill(along < 1.0, zigzag)
    for line in (0.0, 1.0):
        sheet.fill(np.abs((along - line + 1.0) % 2.0 - 1.0) < 0.03, joint)
    return sheet


def barrier(blocks, foot, seam, shine):
    """Across: up the inner face, over the cap and down the outer face."""
    sheet = Sheet(blocks[0], (1.0, 4.0), (128, 512))
    x, y = sheet.x, sheet.y
    sheet.fill(y >= 2.0, blocks[1])
    sheet.fill((x > 0.36) & (x < 0.42), shine)
    sheet.fill(np.abs((y + 1.0) % 2.0 - 1.0) < 0.05, seam)
    sheet.fill((x < 0.07) | (x > 0.93), foot)
    return sheet


def chevrons(metres, pixels, base, arrow, border, columns, thickness, rim):
    sheet = Sheet(base, metres, pixels)
    width, length = metres
    column = width / columns
    sideways = np.abs(sheet.x % column - column / 2)
    along = (sheet.y + 0.7 * sideways) % length
    sheet.fill((along < thickness) & (sideways < column * 0.36), arrow)
    sheet.fill(np.minimum(sheet.x, width - sheet.x) < rim, border)
    return sheet


def checker():
    sheet = Sheet("#FFFFFF", (2.0, 2.0), (128, 128))
    sheet.fill((sheet.x < 1.0) != (sheet.y < 1.0), "#2B2750")
    return sheet


PICTURES = {
    "road-day": lambda: road(18.0, "#67748F", "#58637D", "#6F7C97", "#5D6983", "#FFF3DF", "#A9B4C8"),
    "road-night": lambda: road(15.0, "#2F2B58", "#242046", "#383366", "#25214A", "#9C92E0", "#6A61AE"),
    "planks-day": lambda: planks(("#D39A5F", "#C68B50", "#DDA86D"), "#8A5A33", "#7A4C2A"),
    "planks-night": lambda: planks(("#4A3458", "#412D50", "#533B62"), "#231733", "#1C122B"),
    "grass-day": lambda: grass("#6CBF3C", "#76C945", "#58A831"),
    "grass-night": lambda: grass("#12343A", "#163D42", "#0E2A31"),
    "paving-day": lambda: paving("#FFE9CC", "#F7B98A", "#E3A070"),
    "paving-night": lambda: paving("#3A2650", "#55306A", "#6E3F86"),
    "barrier-day": lambda: barrier(("#FF6FB0", "#FFF3DF"), "#7A4A86", "#7A4A86", "#FFFFFF"),
    "barrier-night": lambda: barrier(("#2A2350", "#221C42"), "#141028", "#141028", "#3B326B"),
    "ramp-day": lambda: chevrons((9.0, 4.0), (512, 256), "#FFB81C", "#FFF3DF", "#D9861A", 3, 1.3, 0.45),
    "ramp-night": lambda: chevrons((9.0, 4.0), (512, 256), "#34246E", "#A98CFF", "#6A48D8", 3, 1.3, 0.45),
    "pad": lambda: chevrons((6.0, 2.0), (384, 128), "#06625F", "#6CFFE8", "#19E0C0", 3, 0.8, 0.3),
    "checker": checker,
}
NAMES = tuple(PICTURES)


def draw(name):
    return PICTURES[name]().picture()


if __name__ == "__main__":
    FOLDER.mkdir(parents=True, exist_ok=True)
    for name in sys.argv[1:] or NAMES:
        Image.fromarray(draw(name)).save(FOLDER / f"{name}.png", optimize=True)
        print(name)
