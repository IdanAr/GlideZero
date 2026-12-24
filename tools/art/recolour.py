"""Swaps a flat colour for another in one piece's part of a picture the pieces share.

An outfit's entry in art/manifest.json asks for it: "recolour": {"Legs": {"#FAE8D2": "#FF7A1A"}}
"""
import numpy as np

# How far a paint may be from the colour named, ignoring how bright it is: all of it changes
# up to the first, none of it past the second.
SAME, OTHER = 0.10, 0.20
# White and grey have no hue to tell them apart. Paint darker than the first share of a white is
# another grey, and from the second on it is that white in shadow.
GREY, SHADOW = 0.55, 0.75
# Fair skin is a near white too, so less may be changed along with one.
NEAR_WHITE = 0.13
# Pixels painted past a piece's edge, so that no old colour shows along its seams.
MARGIN = 6


def rgb(colour):
    return np.array([int(colour[i:i + 2], 16) / 255 for i in (1, 3, 5)], dtype=np.float32)


def apply(pixels, triangles, changes, outside=False):
    """
    Pixels is height x width x 4, bottom row first. Triangles are each piece's, as corners
    from 0 to 1 across the picture. With outside, the paint that no triangle covers changes
    with every piece, however far from it.
    """
    unknown = set(changes) - set(triangles)
    if unknown:
        raise SystemExit(f"no piece called {', '.join(sorted(unknown))} to recolour")
    covered = {piece: cover(corners, pixels.shape[:2]) for piece, corners in triangles.items()}
    bare = ~np.logical_or.reduce(list(covered.values())) if outside else False
    for piece, colours in changes.items():
        others = np.zeros(pixels.shape[:2], dtype=bool)
        for other, area in covered.items():
            if other != piece:
                others |= area
        area = grown(covered[piece], MARGIN) & ~(others & ~covered[piece]) | bare
        paint = pixels[area][:, :3]
        result = paint.copy()
        for old, new in colours.items():
            old, new = rgb(old), rgb(new)
            brightness = paint.max(axis=1, keepdims=True)
            away = np.linalg.norm(paint / np.maximum(brightness, 1e-3) - old / old.max(), axis=1, keepdims=True)
            # Near black every hue looks alike, so ink is left alone.
            white = old.max() - old.min() < 0.05
            other = NEAR_WHITE if white else OTHER
            share = np.clip((other - away) / (other - SAME), 0, 1) * np.clip((brightness - 0.2) / 0.1, 0, 1)
            if white:
                share *= np.clip((brightness / old.max() - GREY) / (SHADOW - GREY), 0, 1)
            shade = np.minimum(brightness / old.max(), 1.1)
            result += share * (np.clip(new * shade, 0, 1) - paint)
        pixels[area, :3] = np.clip(result, 0, 1)


def cover(triangles, size):
    """Which pixels the triangles touch."""
    height, width = size
    area = np.zeros(size, dtype=bool)
    scale = np.array([width, height], dtype=np.float64)
    for corners in np.asarray(triangles, dtype=np.float64).reshape(-1, 3, 2) * scale - 0.5:
        low = np.maximum(np.floor(corners.min(axis=0)).astype(int), 0)
        high = np.minimum(np.ceil(corners.max(axis=0)).astype(int) + 1, (width, height))
        if (high <= low).any():
            continue
        x, y = np.meshgrid(np.arange(low[0], high[0]), np.arange(low[1], high[1]))
        a, b, c = corners
        sides = [(q[0] - p[0]) * (y - p[1]) - (q[1] - p[1]) * (x - p[0]) for p, q in ((a, b), (b, c), (c, a))]
        inside = np.logical_and.reduce([s >= -1e-6 for s in sides]) | np.logical_and.reduce([s <= 1e-6 for s in sides])
        area[low[1]:high[1], low[0]:high[0]] |= inside
    return area


def grown(area, by):
    for _ in range(by):
        wider = area.copy()
        wider[1:] |= area[:-1]
        wider[:-1] |= area[1:]
        wider[:, 1:] |= area[:, :-1]
        wider[:, :-1] |= area[:, 1:]
        area = wider
    return area
