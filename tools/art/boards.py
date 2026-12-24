"""Makes the three hoverboards, model and picture, the same on every run: tools/art/run.sh boards

Lengths are in metres. A board points along -Y, which is forward in the game, and the top of its
deck is at height 0. Everything that glows is a part of its own called glow, so that the game can
give it the colour of whoever rides it.
"""
import math
import os
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import manifest  # noqa: E402

FOLDER = "game/Assets/GlideZero/Art/Boards"
AROUND = 104         # points of an outline
RIM = 0.02           # how far the glowing edge sticks out past the body
SHEET = 2.3          # metres across the picture: the deck is its left half, the underside its right
PIXELS = 1024
# In the menus a board stands at 0.8 of its size with a hand on it this high.
BESIDE, HAND = 0.8, 0.95

# One side of each outline from the nose to the tail: (half the width, along the board).
SHAPES = {
    "board-allround": [(0, -.90), (.17, -.90), (.33, -.76), (.35, -.45), (.33, 0), (.35, .45), (.33, .76), (.17, .90),
                       (0, .90)],
    "board-rocket": [(0, -1.125), (.03, -1.125), (.13, -.92), (.26, -.52), (.30, -.05), (.29, .45), (.25, .90),
                     (.21, 1.125), (.10, 1.125), (.05, 1.03), (0, 1.02)],
    "board-carver": [(0, -.80), (.24, -.80), (.42, -.64), (.475, -.30), (.41, .08), (.44, .45), (.45, .77), (.41, .80),
                     (0, .80)],
}


# --- Shapes

def rounded(points, times=3):
    """Cuts the corners off a closed outline, again and again."""
    for _ in range(times):
        after = np.roll(points, -1, axis=0)
        points = np.stack([points * .75 + after * .25, points * .25 + after * .75], axis=1).reshape(-1, 2)
    return points


def spaced(points, count):
    """The same closed outline with its points evenly apart."""
    closed = np.vstack([points, points[:1]])
    along = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(closed, axis=0).T))])
    at = np.linspace(0, along[-1], count, endpoint=False)
    return np.stack([np.interp(at, along, closed[:, i]) for i in (0, 1)], axis=1)


def outline(asset_id, length, width):
    side = np.array(SHAPES[asset_id], dtype=float)
    points = np.vstack([side, [(-x, y) for x, y in side[-2:0:-1]]])
    points = spaced(rounded(points), AROUND)
    low, high = points.min(0), points.max(0)
    return (points - (low + high) / 2) * np.array([width, length]) / (high - low)


def inset(points, by):
    """Moved inwards. An outline runs with its inside on the left."""
    ahead, behind = np.roll(points, -1, axis=0) - points, points - np.roll(points, 1, axis=0)
    normal = sum(np.stack([-d[:, 1], d[:, 0]], 1) / np.hypot(*d.T)[:, None] for d in (ahead, behind))
    return points + by * normal / np.hypot(*normal.T)[:, None]


def pad(x, y, width, length, corner=.35, count=20):
    """A rounded rectangle."""
    reach = min(width, length) * corner
    w, h = width / 2, length / 2
    points = np.array([(w - reach, -h), (w, -h), (w, -h + reach), (w, h - reach), (w, h), (w - reach, h),
                       (-w + reach, h), (-w, h), (-w, h - reach), (-w, -h + reach), (-w, -h), (-w + reach, -h)])
    return spaced(rounded(points, 2), count) + (x, y)


def bar(x, y, width, length):
    w, h = width / 2, length / 2
    return np.array([(x + w, y - h), (x + w, y + h), (x - w, y + h), (x - w, y - h)])


def chevron(y, half, thick, sweep):
    """The two arms of a V whose point is ahead of them."""
    arm = np.array([(0, y - sweep), (half, y), (half, y + thick), (0, y - sweep + thick * 1.2)])
    return [arm, arm[::-1] * (-1, 1)]


def slab(mesh, rings, hollow=False):
    """A closed solid through outlines at their heights, from the top down. A hollow one is a tube."""
    made = [[mesh.verts.new((x, y, z)) for x, y in points] for points, z in rings]
    pairs = list(zip(made, made[1:])) + ([(made[-1], made[0])] if hollow else [])
    for upper, lower in pairs:
        for i in range(len(upper)):
            j = (i + 1) % len(upper)
            mesh.faces.new((upper[i], lower[i], lower[j], upper[j]))
    if not hollow:
        mesh.faces.new(made[0])
        mesh.faces.new(made[-1][::-1])


def plate(mesh, points, top, bottom):
    slab(mesh, [(points, top), (points, bottom)])


def inlays(asset_id):
    """The glowing lines on the deck, clear of where the feet stand."""
    if asset_id == "board-rocket":
        return [bar(side * .07, 0, .016, .40) for side in (-1, 1)] + chevron(-.72, .10, .032, .12) + chevron(-.64, .10, .018, .12)
    if asset_id == "board-carver":
        return chevron(-.58, .24, .036, .10) + chevron(-.50, .17, .022, .07) + [bar(0, .62, .44, .028)]
    return [bar(0, side * at, wide, thick)
            for side in (-1, 1) for at, wide, thick in ((.60, .30, .026), (.65, .18, .016))]


def pods(length, width):
    """The two pads it floats on: where they are, how wide and how long. Far enough in for a narrow nose."""
    return [(0, side * (.12 * length + .22), .56 * width, .36) for side in (-1, 1)]


def build(asset_id, length, width):
    edge = outline(asset_id, length, width)
    body, glow = bmesh.new(), bmesh.new()
    slab(body, [(inset(edge, RIM + by), z)
                for by, z in ((.034, 0), (.014, -.005), (0, -.017), (.002, -.056), (.05, -.075))])
    slab(glow, [(inset(edge, by), z) for by, z in ((.035, -.021), (0, -.026), (0, -.044), (.035, -.049))], hollow=True)
    for x, y, wide, long in pods(length, width):
        slab(body, [(pad(x, y, wide, long), -.068), (pad(x, y, wide, long), -.108),
                    (pad(x, y, wide - .04, long - .04), -.124)])
        slab(glow, [(pad(x, y, wide - .07, long - .07), -.118), (pad(x, y, wide - .09, long - .09), -.134)])
    # The jet at the tail.
    plate(body, pad(0, length / 2 - .13, .40 * width, .13, .2, 12), -.066, -.116)
    plate(glow, pad(0, length / 2 - .068, .30 * width, .022, .2, 12), -.080, -.106)
    for points in inlays(asset_id):
        plate(glow, points, .004, -.012)
    return edge, finished(body, asset_id), finished(glow, "glow")


def finished(mesh, name):
    bmesh.ops.triangulate(mesh, faces=mesh.faces)
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
    mesh.normal_update()
    layer = mesh.loops.layers.uv.new("UVMap")
    for face in mesh.faces:
        for loop in face.loops:
            x, y, _ = loop.vert.co
            # What glows is all one white spot of the picture, in a corner no board reaches.
            loop[layer].uv = (.012, .012) if name == "glow" else (
                x / SHEET + (.25 if face.normal.z > -.3 else .75), y / SHEET + .5)
    data = bpy.data.meshes.new(name)
    mesh.to_mesh(data)
    mesh.free()
    data.materials.append(bpy.data.materials.new(name))
    made = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(made)
    with bpy.context.temp_override(active_object=made, object=made, selected_objects=[made],
                                   selected_editable_objects=[made]):
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(32))
    return made


# --- The picture

def rgb(colour):
    return np.array([int(colour[i:i + 2], 16) / 255 for i in (1, 3, 5)], dtype=np.float32)


class Side:
    """Half of the picture: one side of the board seen flat, painted in metres."""

    def __init__(self, base):
        rows, columns = np.mgrid[0:PIXELS, 0:PIXELS // 2].astype(np.float32) + .5
        self.x = (columns / PIXELS - .25) * SHEET
        self.y = (rows / PIXELS - .5) * SHEET
        self.paint = np.empty((PIXELS, PIXELS // 2, 3), dtype=np.float32)
        self.paint[:] = rgb(base)

    def distance(self, points):
        """Metres to an outline, less than 0 inside it."""
        nearest = np.full(self.x.shape, 9, dtype=np.float32)
        inside = np.zeros(self.x.shape, dtype=bool)
        for (ax, ay), (bx, by) in zip(points, np.roll(points, -1, axis=0)):
            dx, dy = bx - ax, by - ay
            t = np.clip(((self.x - ax) * dx + (self.y - ay) * dy) / (dx * dx + dy * dy + 1e-12), 0, 1)
            nearest = np.minimum(nearest, np.hypot(self.x - ax - t * dx, self.y - ay - t * dy))
            if ay != by:
                inside ^= ((ay > self.y) != (by > self.y)) & (self.x < dx * (self.y - ay) / dy + ax)
        return np.where(inside, -nearest, nearest)

    def fill(self, distance, colour, within=None):
        """Paints where the distance is below 0, with a soft edge one pixel wide."""
        share = np.clip(.5 - distance * PIXELS / SHEET, 0, 1)
        if within is not None:
            share = share * np.clip(.5 - within * PIXELS / SHEET, 0, 1)
        self.paint += (rgb(colour) - self.paint) * share[..., None]

    def line(self, distance, thick, colour, within=None):
        self.fill(np.abs(distance) - thick / 2, colour, within)

    def bolts(self, places, within):
        for x, y in places:
            self.fill(np.hypot(self.x - x, self.y - y) - .011, "#0D0E12", within)
            self.fill(np.hypot(self.x - x + .002, self.y - y + .002) - .0065, "#8A91A1", within)


def top(edge, length, width):
    side = Side("#2C2F39")
    away = side.distance(edge)
    # Two-tone sheen, as drawn metal has.
    slant = side.y + .55 * side.x
    for at, thick in ((-.52, .15), (-.33, .03), (.40, .19), (.56, .03)):
        side.fill(np.abs(slant - at * length) - thick / 2, "#3A3E4B")
    side.line(away + RIM + .024, .012, "#6F7687")
    reach = np.maximum(away + .085, np.abs(side.y) - .30 * length)
    side.fill(reach, "#15171C")
    # The grip: small lozenges in rows.
    across, along = side.x / .026, side.y / .026
    cell = np.abs((across + along) % 1 - .5) + np.abs((across - along) % 1 - .5)
    side.fill((cell - .42) * .014, "#23262F", reach + .012)
    side.line(reach, .007, "#4A4F5E")
    # Where each foot goes, with a ribbed plate.
    for y in (-.34, .34):
        foot = side.distance(pad(0, y, .52 * width, .20))
        side.fill(foot, "#20232B", reach + .01)
        side.fill(np.abs((side.x * .8 + side.y) % .034 - .017) - .0055, "#393D49", np.maximum(foot, reach) + .014)
        side.line(foot, .006, "#5B6171", reach + .01)
    # Joints of the nose and tail plates, their bolts, and a few marks.
    for end in (-1, 1):
        joint = side.y - end * (.36 * length + .12 * np.abs(side.x))
        side.line(joint, .007, "#0D0E12", away + RIM + .012)
        side.line(joint - end * .008, .003, "#596072", away + RIM + .012)
        side.bolts([(x * .36 * width, end * (.36 * length + .05 + .043 * width)) for x in (-1, 1)], away + .05)
    for i in range(4):
        side.fill(np.maximum(np.abs(side.x + .30 * width - i * .018) - .005, np.abs(side.y - .325 * length) - .014),
                  "#B9BFCC", away + .05)
    for arm in chevron(-.435 * length, .05, .016, .035):
        side.fill(side.distance(arm), "#B9BFCC", away + .04)
    return side.paint


def bottom(edge, length, width):
    side = Side("#22252D")
    away = side.distance(edge)
    side.line(away + RIM + .05, .010, "#4A4F5E")
    for x in (-.30 * width, .30 * width):
        side.line(side.x - x, .006, "#0D0E12", away + .07)
    for y in np.arange(-.40, .41, .1) * length:
        side.line(side.y - y, .004, "#0D0E12", away + .07)
    for x, y, wide, long in pods(length, width):
        near = side.distance(pad(x, y, wide, long))
        side.fill(near - .02, "#14161B")
        side.fill(near, "#343844")
        side.line(near + .012, .008, "#7B8293")
        side.bolts([(x + a * (wide / 2 - .03), y + b * (long / 2 + .035)) for a in (-1, 1) for b in (-1, 1)], away + .04)
    # Slots that let the air through, between the pads.
    for i in range(5):
        side.fill(np.maximum(np.abs(side.x) - .16 * width, np.abs(side.y - (i - 2) * .032) - .008), "#0D0E12")
    return side.paint


def picture(asset_id, edge, length, width, path):
    paint = np.concatenate([top(edge, length, width), bottom(edge, length, width)], axis=1)
    paint[:28, :28] = 1
    image = bpy.data.images.new(asset_id, PIXELS, PIXELS)
    image.pixels = np.concatenate([paint, np.ones_like(paint[..., :1])], axis=2).ravel()
    image.filepath_raw = str(path)
    image.file_format = "PNG"
    image.save()


# --- Files

def hold(edge, length):
    """Where a hand holds it when it stands on its tail: right, up and forward, as the game has it."""
    forward = HAND / BESIDE - length / 2
    side = max(x for (x, y) in edge if abs(y + forward) < .04)
    return [round(float(side), 3), -.035, round(forward, 3)]


def export(parts, path):
    for item in bpy.context.scene.objects:
        item.select_set(item in parts)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="OFF", add_leaf_bones=False,
                             bake_anim=False, path_mode="STRIP")


def main(root):
    folder = root / FOLDER
    folder.mkdir(parents=True, exist_ok=True)
    for asset_id in SHAPES:
        item = manifest.entry(root, asset_id)
        length, width = item["lengthMetres"], item["widthMetres"]
        bpy.ops.wm.read_factory_settings(use_empty=True)
        edge, *parts = build(asset_id, length, width)
        picture(asset_id, edge, length, width, folder / f"{asset_id}.png")
        export(parts, folder / f"{asset_id}.fbx")
        count = sum(len(part.data.polygons) for part in parts)
        print(f"{asset_id}: {count} triangles (budget {item['triangles']}), hold {hold(edge, length)}")


if __name__ == "__main__":
    main(Path(os.environ["ART_ROOT"]))
