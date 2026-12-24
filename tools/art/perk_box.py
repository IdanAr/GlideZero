"""Makes the perk box of the street tracks, model and picture, the same on every run: tools/art/run.sh perk-box

Lengths are in metres. It stands on the ground round the middle: a dark metal case, the lights in
it, called glow, and a ring round it in three pieces, called ring, that the game turns by itself.
"""
import math
import os
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix

sys.path.insert(0, str(Path(__file__).resolve().parent))
import boards  # noqa: E402
import manifest  # noqa: E402

BOX = "prop-perk-box"
FOLDER = "game/Assets/GlideZero/Art/Props"
HALF, CUT = .50, .16         # half of its width, and how much of each corner is cut off
RING = (.70, .82)            # its inside and its outside
PIXELS = 512
PER_METRE = 370              # of the picture
WHITE = (.94, .94)           # where on the picture everything that glows is

GLOW = "glow"


def octagon(inset=0.0):
    w, c = HALF - inset, CUT - inset * .4
    return np.array([(w, -w + c), (w, w - c), (w - c, w), (-w + c, w), (-w, w - c), (-w, -w + c), (-w + c, -w), (w - c, -w)])


def turned(mesh, before, matrix):
    """Moves what was added to the mesh since it had so many corners."""
    mesh.verts.ensure_lookup_table()
    for vertex in mesh.verts[before:]:
        vertex.co = matrix @ vertex.co


def on_side(mesh, points, depth, height, side, hollow=None):
    """A raised shape on one of the four sides: its points are across and up from the middle of it."""
    before = len(mesh.verts)
    rings = [(points, depth), (points, -.03)]
    if hollow is not None:
        rings = [(points, depth), (points, -.03), (hollow, -.03), (hollow, depth)]
    boards.slab(mesh, rings, hollow=hollow is not None)
    # Its own up becomes the way the side looks.
    look = Matrix(((0, 0, 1), (1, 0, 0), (0, 1, 0))).to_4x4()
    turned(mesh, before, Matrix.Rotation(side * math.pi / 2, 4, "Z") @ Matrix.Translation((HALF, 0, height)) @ look)


def diamond(size):
    return np.array([(size, 0), (0, size), (-size, 0), (0, -size)], dtype=float)


def build():
    case, glow, ring = bmesh.new(), bmesh.new(), bmesh.new()
    # Two halves with a waist between them, from the top down.
    boards.slab(case, [(octagon(by), z) for by, z in (
        (.10, 1.285), (.03, 1.255), (0, 1.20), (0, .78), (.035, .745), (.10, .735), (.10, .565), (.035, .555), (0, .52),
        (0, .10), (.03, .045), (.10, 0))])
    # The light in the waist, and the one let into the lid.
    boards.slab(glow, [(octagon(.055), .69), (octagon(.055), .61), (octagon(.12), .61), (octagon(.12), .69)], hollow=True)
    boards.slab(glow, [(octagon(.17), 1.30), (octagon(.17), 1.27), (octagon(.225), 1.27), (octagon(.225), 1.30)], hollow=True)
    for side in range(4):
        # Along the cut corners.
        for low, high in ((.13, .49), (.81, 1.17)):
            before = len(glow.verts)
            boards.plate(glow, boards.bar(0, 0, .05, .09), high, low)
            turned(glow, before, Matrix.Rotation(math.radians(45 + 90 * side), 4, "Z")
                   @ Matrix.Translation(((HALF - CUT / 2) * math.sqrt(2) - .008, 0, 0)))
        # A mark on each side, and a plate with bolts under it.
        on_side(glow, diamond(.125), .012, .99, side, hollow=diamond(.085))
        on_side(glow, diamond(.04), .012, .99, side)
        on_side(case, boards.pad(0, 0, .42, .24, .2, 12), .018, .30, side)
    for piece in range(3):
        arc(ring, math.radians(120 * piece), math.radians(94))
    return [finished(case, BOX), finished(glow, GLOW), finished(ring, "ring")]


def arc(mesh, start, sweep, steps=16):
    """A piece of the ring, six-sided and thinner at its ends."""
    inside, outside = RING
    middle, wide = (inside + outside) / 2, (outside - inside) / 2
    rows = []
    for i in range(steps + 1):
        turn = start + sweep * i / steps
        full = min(1, .35 + 5 * min(i, steps - i) / steps)
        rows.append([mesh.verts.new((math.cos(turn) * (middle + a * wide * full), math.sin(turn) * (middle + a * wide * full),
                                     .65 + b * .028 * full))
                     for a, b in ((1, 0), (.5, 1), (-.5, 1), (-1, 0), (-.5, -1), (.5, -1))])
    for one, two in zip(rows, rows[1:]):
        for i in range(6):
            j = (i + 1) % 6
            mesh.faces.new((one[i], two[i], two[j], one[j]))
    mesh.faces.new(rows[0])
    mesh.faces.new(rows[-1][::-1])


def finished(mesh, name):
    bmesh.ops.triangulate(mesh, faces=mesh.faces)
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
    mesh.normal_update()
    layer = mesh.loops.layers.uv.new("UVMap")
    scale = PER_METRE / PIXELS
    for face in mesh.faces:
        x, y, z = (abs(part) for part in face.normal)
        for loop in face.loops:
            at = loop.vert.co
            # Each side has the same picture; the lid and the floor have the middle of it.
            across = at.x if y > x or z > .7 else at.y
            up = at.y + .65 if z > .7 else at.z
            loop[layer].uv = WHITE if name != BOX else (.02 + (across + HALF) * scale, .03 + up * scale)
    data = bpy.data.meshes.new(name)
    mesh.to_mesh(data)
    mesh.free()
    data.materials.append(bpy.data.materials.new(BOX if name == BOX else GLOW))
    made = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(made)
    with bpy.context.temp_override(active_object=made, object=made, selected_objects=[made], selected_editable_objects=[made]):
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(30))
    return made


# --- The picture

def paint():
    rows, columns = np.mgrid[0:PIXELS, 0:PIXELS].astype(np.float32) + .5
    x, y = (columns - .02 * PIXELS) / PER_METRE - HALF, (rows - .03 * PIXELS) / PER_METRE
    sheet = np.empty((PIXELS, PIXELS, 3), dtype=np.float32)
    sheet[:] = boards.rgb("#2B2E38")

    def fill(distance, colour):
        share = np.clip(.5 - distance * PER_METRE, 0, 1)
        sheet[:] = sheet + (boards.rgb(colour) - sheet) * share[..., None]

    def box(at, size, corner=.02):
        a, b = np.abs(x - at[0]) - size[0] / 2 + corner, np.abs(y - at[1]) - size[1] / 2 + corner
        return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - corner

    # The sheen of drawn metal, in two tones.
    slant = y + .6 * x
    for at, thick in ((.22, .09), (.36, .02), (.93, .13), (1.09, .03), (1.36, .05)):
        fill(np.abs(slant - at) - thick / 2, "#383C49")
    for middle in (.30, .99):
        panel = box((0, middle), (.62, .40), .05)
        fill(np.abs(panel) - .006, "#0D0E12")
        fill(np.abs(panel + .011) - .002, "#5B6171")
        for a in (-1, 1):
            for b in (-1, 1):
                bolt = np.hypot(x - a * .26, y - middle - b * .15)
                fill(bolt - .017, "#0D0E12")
                fill(np.hypot(x - a * .26 + .003, y - middle - b * .15 - .003) - .010, "#8A91A1")
    # The plate on the lower half: slots that let the warmth out.
    fill(box((0, .30), (.42, .24)), "#20232B")
    for i in range(5):
        fill(box((0, .30 + (i - 2) * .038), (.30, .014), .006), "#0B0C10")
    # Worn edges, and the dark waist.
    for at in (.10, .52, .78, 1.20):
        fill(np.abs(y - at) - .004, "#6F7687")
    fill(np.abs(y - .65) - .10, "#101218")
    # A few marks, as on any crate that is moved about.
    for i in range(4):
        fill(box((.20 + i * .022, 1.145), (.010, .035), .002), "#B9BFCC")
    sheet[int(.88 * PIXELS):, int(.88 * PIXELS):] = 1
    return sheet


def picture(path):
    image = bpy.data.images.new(BOX, PIXELS, PIXELS)
    sheet = paint()
    image.pixels = np.concatenate([sheet, np.ones_like(sheet[..., :1])], axis=2).ravel()
    image.filepath_raw = str(path)
    image.file_format = "PNG"
    image.save()


def main(root):
    folder = root / FOLDER
    folder.mkdir(parents=True, exist_ok=True)
    item = manifest.entry(root, BOX)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = build()
    picture(folder / f"{BOX}.png")
    boards.export(parts, folder / f"{BOX}.fbx")
    print(f"{BOX}: {sum(len(part.data.polygons) for part in parts)} triangles (budget {item['triangles']})")


if __name__ == "__main__":
    main(Path(os.environ["ART_ROOT"]))
