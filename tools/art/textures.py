"""Draws the flat, repeating pictures of the road and the ground, the same on every run.

Usage: python3 tools/art/textures.py [name ...]

Sizes are in metres, so that paint is as wide on the track as it says here. The bottom of a
picture is where it starts along the road. Colours follow art/style-guide.md.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
FOLDER = ROOT / "game/Assets/GlideZero/Art/Textures"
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

    def crack(self, seed, x, y, steps, colour, width=0.05, step=0.5):
        """A line that wanders off from a point, thinner as it goes."""
        random = np.random.RandomState(seed)
        heading = random.rand() * 2 * np.pi
        for number in range(steps):
            heading += (random.rand() - 0.5) * 1.9
            ahead = np.array((np.cos(heading), np.sin(heading))) * step * (0.6 + 0.8 * random.rand())
            dx, dy = self.from_point(x + ahead[0] / 2, y + ahead[1] / 2)
            length = np.hypot(*ahead)
            along = (dx * ahead[0] + dy * ahead[1]) / length
            aside = np.abs(dx * ahead[1] - dy * ahead[0]) / length
            self.fill((np.abs(along) < length / 2 + width / 2) & (aside < width / 2 * (1 - 0.7 * number / steps)), colour)
            x, y = x + ahead[0], y + ahead[1]

    def blot(self, seed, x, y, size, colour, stretch=1.0):
        """A patch with a wavy edge."""
        random = np.random.RandomState(seed)
        dx, dy = self.from_point(x, y)
        angle = np.arctan2(dy * stretch, dx)
        edge = size * (1 + sum(random.rand() * 0.22 / wave * np.sin(wave * angle + random.rand() * 6.3) * 1.6
                               for wave in (2, 3, 5, 8)))
        self.fill(np.hypot(dx, dy * stretch) < edge, colour)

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


def worn_road(width, base, patch, dark, crack, shoulder, line, lane):
    """Old asphalt: mended patches, cracks, tyre marks and chipped paint. All of it close in tone."""
    sheet = Sheet(base, (width, 16.0), (1024, 1024))
    x, y = sheet.x, sheet.y
    edge = np.minimum(x, width - x)
    for seed, (at_x, at_y, size) in enumerate(((3.4, 3.0, 1.5), (12.6, 7.4, 1.9), (6.8, 12.2, 1.6), (14.6, 14.2, 1.2))):
        sheet.blot(seed + 30, at_x, at_y, size, patch, stretch=0.7)
    for seed, (at_x, at_y) in enumerate(((9.6, 4.6), (5.0, 8.8), (13.6, 11.4), (2.6, 14.4))):
        sheet.blot(seed + 40, at_x, at_y, 0.7, dark, stretch=0.8)
    # Boards have slid here before.
    for at, bend in ((6.2, 0.7), (11.7, -0.9)):
        sheet.fill(np.abs(x - at - bend * np.sin(y * np.pi / 8.0)) < 0.13, dark)
    for seed, (at_x, at_y) in enumerate(((4.4, 5.6), (13.0, 2.4), (9.0, 9.6), (15.2, 9.0))):
        sheet.crack(seed + 50, at_x, at_y, 7, crack)
    sheet.fill(edge < 0.95, shoulder)
    chipped = np.sin(y * 7.1) + np.sin(y * 12.96 + 1.3) > 1.35
    sheet.fill((edge > 0.6) & (edge < 0.85) & ~chipped, line)
    along = y % 8.0
    sheet.fill((np.abs(x - width / 2) < 0.1) & (along > 0.9) & (along < 3.6) & ~chipped, lane)
    return sheet


def yard(base, slab, joint, stain, crack):
    sheet = Sheet(base, (16.0, 16.0), (1024, 1024))
    x, y = sheet.x, sheet.y
    across, up = np.floor(x / 4.0).astype(int), np.floor(y / 4.0).astype(int)
    sheet.fill((across * 3 + up * 5) % 7 < 3, slab)
    for seed, (at_x, at_y, size) in enumerate(((2.8, 6.3, 1.4), (10.4, 2.6, 1.8), (13.2, 11.8, 1.3), (6.0, 13.6, 1.1))):
        sheet.blot(seed + 60, at_x, at_y, size, stain)
    sheet.fill((np.abs((x + 2) % 4.0 - 2) < 0.05) | (np.abs((y + 2) % 4.0 - 2) < 0.05), joint)
    for seed, (at_x, at_y) in enumerate(((1.6, 2.2), (7.2, 9.4), (12.4, 6.6), (9.2, 14.2), (14.8, 1.4))):
        sheet.crack(seed + 70, at_x, at_y, 9, crack, width=0.07)
    return sheet


def gravel(base, light, dark, weed):
    sheet = Sheet(base, (8.0, 8.0), (512, 512))
    sheet.chips(81, 60, dark, 0.14)
    sheet.chips(82, 60, light, 0.12)
    random = np.random.RandomState(83)
    for _ in range(9):
        dx, dy = sheet.from_point(*(random.rand(2) * 8.0))
        for lean in (-0.8, -0.3, 0.3, 0.8):
            half = 0.07 * (1 - dy / 0.5)
            sheet.fill((dy > 0) & (dy < 0.5) & (np.abs(dx - lean * dy) < half), weed)
    return sheet


def wet_road(width, base, seam, shoulder, line, lane, lights):
    """Smooth dark paving in the rain. The lights of the city lie in it as long faint streaks."""
    sheet = Sheet(base, (width, 16.0), (1024, 1024))
    x, y = sheet.x, sheet.y
    edge = np.minimum(x, width - x)
    sheet.fill((np.abs((y + 2.0) % 4.0 - 2.0) < 0.03) | (np.abs(x - width / 2) < 0.03), seam)
    random = np.random.RandomState(141)
    for number in range(16):
        dx, dy = sheet.from_point(1.5 + random.rand() * (width - 3.0), random.rand() * 16.0)
        wide, long = 0.18 + 0.4 * random.rand(), 1.6 + 2.0 * random.rand()
        # In three steps, like everything else that is painted here.
        near = np.maximum(0.0, 1.0 - np.hypot(dx / wide, dy / long))
        sheet.paint += (np.ceil(near * 3) / 3)[:, :, None] * np.array(lights[number % len(lights)], dtype=np.float32)
    sheet.fill(edge < 0.95, shoulder)
    sheet.fill((edge > 0.6) & (edge < 0.82), line)
    along = y % 8.0
    sheet.fill((np.abs(x - width / 2) < 0.09) & (along > 0.9) & (along < 3.2), lane)
    return sheet


def light_strip(colours, dark):
    """Four lights in a row along the top of a wall, with a gap after each."""
    sheet = Sheet(dark, (1.0, 16.0), (64, 512))
    for index, colour in enumerate(colours):
        sheet.fill((sheet.y > index * 4.0 + 0.35) & (sheet.y < index * 4.0 + 3.65), colour)
    return sheet


def facade(seed, wall, pier, ledge, glass, lit, bright):
    """Four storeys of a street front, three metres each. Up the picture is up the wall."""
    sheet = Sheet(wall, (12.0, 12.0), (1024, 1024))
    x, y = sheet.x, sheet.y
    random = np.random.RandomState(seed)
    sheet.fill(np.abs((x + 1.0) % 4.0 - 1.0) < 0.22, pier)
    for storey in range(4):
        for bay in range(3):
            # Two windows to a bay, or one wide one.
            wide = random.rand() < 0.35
            for left, right in (((0.55, 3.45),) if wide else ((0.55, 1.75), (2.25, 3.45))):
                chance = random.rand()
                colour = bright[random.randint(len(bright))] if chance < 0.22 else lit if chance < 0.42 else glass
                up, across = y - storey * 3.0, x - bay * 4.0
                inside = (across > left) & (across < right) & (up > 0.9) & (up < 2.4)
                sheet.fill(inside, colour)
                sheet.fill(inside & (np.abs(across - (left + right) / 2) < 0.04), wall)
    sheet.fill(np.abs((y + 1.5) % 3.0 - 1.5) < 0.12, ledge)
    return sheet


def round_sheet(base, metres, pixels):
    """A picture for an oval, and how far out each point is: 1 at the oval's edge."""
    sheet = Sheet(base, metres, pixels)
    out = np.hypot(sheet.x / metres[0] * 2 - 1, sheet.y / metres[1] * 2 - 1)
    return sheet, out


def puddle():
    """Still water with the sky in it."""
    sheet, out = round_sheet("#4E93CF", (6.0, 10.0), (384, 640))
    x, y = sheet.x, sheet.y
    lean = x * 0.55 + y
    for at, half, colour in ((3.4, 0.75, "#7DBBE8"), (4.6, 0.16, "#B9E2F7"), (7.7, 1.0, "#7DBBE8"), (9.2, 0.2, "#B9E2F7")):
        sheet.fill(np.abs(lean - at) < half, colour)
    sheet.blot(91, 1.9, 7.2, 0.55, "#EAF8FF", stretch=2.4)
    sheet.blot(92, 4.0, 3.1, 0.4, "#EAF8FF", stretch=2.4)
    sheet.fill(out > 0.88, "#2F5F94")
    sheet.fill(out > 0.95, "#2B3243")
    return sheet


def ice():
    sheet, out = round_sheet("#CDEFFA", (6.0, 14.0), (384, 896))
    for seed, (at_x, at_y, size) in enumerate(((1.8, 3.4, 1.0), (4.3, 6.4, 1.2), (2.0, 10.0, 1.1), (4.2, 11.8, 0.7))):
        sheet.blot(seed + 95, at_x, at_y, size, "#EEFBFF")
    for seed, (at_x, at_y) in enumerate(((3.0, 7.0), (3.0, 7.0), (3.0, 7.0), (1.8, 3.4), (4.4, 10.6), (4.2, 3.0), (1.7, 11.0))):
        sheet.crack(seed + 105, at_x, at_y, 8, "#7CC6E4", width=0.11, step=0.7)
    sheet.fill(out > 0.86, "#FFFFFF")
    sheet.fill(out > 0.965, "#8FD3EC")
    return sheet


def sheet_metal(colours, ridge, rust, dark):
    """Corrugated sheets side by side, each in another old paint. Up the picture is up the wall."""
    sheet = Sheet(colours[0], (8.0, 4.0), (1024, 512))
    x, y = sheet.x, sheet.y
    piece = np.floor(x / 2.0).astype(int)
    for index in range(4):
        sheet.fill(piece == index, colours[index])
    wave = x % 0.25
    for index in range(4):
        sheet.fill((piece == index) & (wave < 0.09), ridge[index])
    random = np.random.RandomState(121)
    for _ in range(22):
        at, top, long = random.rand() * 8.0, random.rand() * 4.0, 0.3 + random.rand() * 0.9
        dx, dy = sheet.from_point(at, top)
        sheet.fill((np.abs(dx) < 0.09 * (1 + dy / long)) & (dy < 0) & (dy > -long), rust)
    sheet.fill(x % 2.0 < 0.05, dark)
    return sheet


def graffiti(swapped):
    """The paint of art/source/wall-graffiti on bare concrete. Its bare parts were left see-through."""
    source = Image.open(ROOT / "art/source/wall-graffiti/picture.png").convert("RGBA").crop((40, 26, 1334, 740))
    paint = np.asarray(source.resize((1024, 512), Image.LANCZOS)).astype(np.float32)
    colour, solid = paint[:, :, :3], paint[:, :, 3:] / 255
    if swapped:
        # The same shapes another way round in other colours make a second wall.
        colour, solid = colour[:, ::-1, (2, 0, 1)], solid[:, ::-1]
    wall = Sheet("#C9C1B4", (6.8, 3.4), (1024, 512))
    for seed, (x, y, size) in enumerate(((1.1, 2.7, 0.7), (3.6, 0.7, 0.9), (5.6, 2.2, 0.8))):
        wall.blot(seed + 130, x, y, size, "#BDB4A6")
    wall.fill(wall.y < 0.28, "#9C9488")
    bare = wall.picture().astype(np.float32)
    return np.round(colour * solid + bare * (1 - solid)).astype(np.uint8)


PICTURES = {
    "road-day": lambda: road(18.0, "#67748F", "#58637D", "#6F7C97", "#5D6983", "#FFF3DF", "#A9B4C8"),
    "road-night": lambda: road(15.0, "#2F2B58", "#242046", "#383366", "#25214A", "#9C92E0", "#6A61AE"),
    "planks-day": lambda: planks(("#D39A5F", "#C68B50", "#DDA86D"), "#8A5A33", "#7A4C2A"),
    "planks-night": lambda: planks(("#4A3458", "#412D50", "#533B62"), "#231733", "#1C122B"),
    "grass-day": lambda: grass("#6CBF3C", "#71C440", "#5CAF33"),
    "grass-night": lambda: grass("#1B4A50", "#1E5056", "#163F46"),
    "paving-day": lambda: paving("#FFE9CC", "#F7B98A", "#E3A070"),
    "paving-night": lambda: paving("#3A2650", "#55306A", "#6E3F86"),
    "barrier-day": lambda: barrier(("#FF6FB0", "#FFF3DF"), "#7A4A86", "#7A4A86", "#FFFFFF"),
    "barrier-night": lambda: barrier(("#2A2350", "#221C42"), "#141028", "#141028", "#3B326B"),
    "ramp-day": lambda: chevrons((9.0, 4.0), (512, 256), "#FFB81C", "#FFF3DF", "#D9861A", 3, 1.3, 0.45),
    "ramp-night": lambda: chevrons((9.0, 4.0), (512, 256), "#34246E", "#A98CFF", "#6A48D8", 3, 1.3, 0.45),
    "pad": lambda: chevrons((6.0, 2.0), (384, 128), "#06625F", "#6CFFE8", "#19E0C0", 3, 0.8, 0.3),
    "checker": checker,
    "road-alley": lambda: worn_road(18.0, "#5A5F6C", "#626775", "#525663", "#484C59", "#4E525E", "#F1E6D0", "#A9A79F"),
    "barrier-alley": lambda: barrier(("#D9372E", "#F4EEE0"), "#8D877D", "#7B2A2A", "#FFFFFF"),
    "ramp-alley": lambda: chevrons((9.0, 4.0), (512, 256), "#8E8A84", "#FFC224", "#35333B", 3, 1.3, 0.45),
    "yard-alley": lambda: yard("#9D9C98", "#A8A6A0", "#72726F", "#8B8A88", "#6C6B6A"),
    "gravel-alley": lambda: gravel("#7F796E", "#979084", "#68635B", "#6F9442"),
    "road-city": lambda: wet_road(16.0, "#252936", "#1E222E", "#1D202C", "#6F86A8", "#434B62",
                                  ((0, 22, 30), (24, 5, 24), (14, 18, 27), (2, 18, 29))),
    "barrier-city": lambda: barrier(("#39415C", "#2F364E"), "#1B1F2E", "#1B1F2E", "#6E7FA6"),
    "ramp-city": lambda: chevrons((9.0, 4.0), (512, 256), "#343A50", "#FFB82E", "#C7861C", 3, 1.3, 0.45),
    "strip-city-right": lambda: light_strip(("#2FD0FF",) * 4, "#1B2540"),
    "strip-city-left": lambda: light_strip(("#2FD0FF", "#FF3FD2") * 2, "#1B2540"),
    "yard-city": lambda: yard("#2C3145", "#30364B", "#1F2333", "#272C3E", "#1F2333"),
    "facade-city-a": lambda: facade(151, "#2B3350", "#232A43", "#3A4467", "#1A2036", "#4F7690", ("#58E4FF", "#58E4FF", "#FF6FE3")),
    "facade-city-b": lambda: facade(158, "#332E54", "#292546", "#474070", "#1D1A33", "#7A5E92", ("#FF6FE3", "#58E4FF", "#FF6FE3")),
    "puddle": puddle,
    "ice": ice,
    "sheet-metal": lambda: sheet_metal(("#4E8FA8", "#B9B6AE", "#C9683C", "#6E9B78"),
                                       ("#3B7388", "#96938C", "#A24F2C", "#567D60"), "#8A4B2C", "#3A3640"),
    "graffiti-a": lambda: graffiti(False),
    "graffiti-b": lambda: graffiti(True),
}
NAMES = tuple(PICTURES)


def draw(name):
    made = PICTURES[name]()
    return made.picture() if isinstance(made, Sheet) else made


if __name__ == "__main__":
    FOLDER.mkdir(parents=True, exist_ok=True)
    for name in sys.argv[1:] or NAMES:
        Image.fromarray(draw(name)).save(FOLDER / f"{name}.png", optimize=True)
        print(name)
