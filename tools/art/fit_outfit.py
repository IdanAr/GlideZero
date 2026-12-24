"""Puts a rider or an outfit on the shared skeleton: tools/art/run.sh fit-outfit <id>

The base rider keeps the skeleton Meshy gave it, as hb_rig, plus a Board bone. An outfit is
laid over the base, takes its skin weights from the nearest skin, and is cut into Head, Top,
Legs and Shoes. Each cut is the shortest loop around the neck, the waist or an ankle. A street
rider has a skeleton and a cutter of their own.
"""
import math
import os
import sys
from collections import Counter, defaultdict, deque
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

sys.path.insert(0, str(Path(__file__).resolve().parent))
import clean  # noqa: E402
import manifest  # noqa: E402
import recolour  # noqa: E402
import street  # noqa: E402

BASE = "rider-base"
RIG = "hb_rig"
PIECES = ("Head", "Top", "Legs", "Shoes")
HEAD, TOP, LEGS, SHOES = range(4)

# The bones a piece may follow, by a part of their names. The first is for a point with no other.
FOLLOWS = (
    ("Head", "Neck", "Spine2"),
    ("Spine2", "Spine", "Hips", "Shoulder", "Arm", "Hand", "Neck", "Head"),
    ("Hips", "Spine", "Leg", "Foot", "Toe"),
    ("Foot", "Leg", "Toe"),
)
MOST_BONES = 4
SMOOTHING = 6

# How far a piece reaches into the one below, so that outfits can be mixed, and how much
# narrower it gets on the way.
REACH_METRES = {HEAD: 0.07, TOP: 0.10, LEGS: 0.07}
REACH_SCALE = 0.88
SPARE_TRIANGLES = 600


def main(root, asset_id):
    item = manifest.entry(root, asset_id)
    if item["kind"] not in ("rider", "outfit"):
        raise SystemExit(f"{asset_id}: a {item['kind']} is not worn")
    folder = root / "game/Assets/GlideZero/Art/Riders"
    folder.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)

    if item["kind"] == "rider":
        rig, body = load_base(root, item)
        clean.smooth(body)
        meshes = [body]
    elif item.get("rig") == street.RIG:
        rig, body, made = street.fit(root, item)
        painted = by_material(body, made)
        import street_cut  # which needs all of this file first

        under = street_cut.plain_places(body, made, item)
        meshes = [body]
    else:
        meshes, rig = fit(root, item)

    # The pieces share their picture, so the first one's stands for all.
    was, now = clean.save_texture(meshes[0], asset_id, item["texturePixels"], folder / f"{asset_id}.png")
    for mesh in meshes[1:]:
        mesh.data.materials.clear()
        mesh.data.materials.append(meshes[0].data.materials[0])
        for polygon in mesh.data.polygons:
            polygon.material_index = 0
    if item.get("recolour"):
        picture = folder / f"{asset_id}.png"
        repaint(picture, picture, {mesh.name: corners(mesh) for mesh in meshes}, item["recolour"])
    for number, way in enumerate(item.get("colourways", []), 2):
        repaint(folder / f"{asset_id}.png", folder / f"{asset_id}-{number}.png", painted, way["changes"],
                outside=True)
    if item.get("rig") == street.RIG:
        meshes = street_cut.cut(body, made, rig, item, under)
    export(rig, meshes, folder / f"{asset_id}.fbx")

    total = sum(map(clean.triangles, meshes))
    if total > item["triangles"]:
        raise SystemExit(f"{asset_id}: {total} triangles is over the budget of {item['triangles']}")
    print(f"{asset_id}: {total} triangles (budget {item['triangles']}), texture {was} -> {now} px, "
          + ", ".join(f"{m.name} {clean.triangles(m)}" for m in meshes))


def corners(mesh):
    """Each triangle's three places in the picture."""
    places = np.empty(len(mesh.data.loops) * 2, dtype=np.float32)
    mesh.data.uv_layers.active.data.foreach_get("uv", places)
    return places.reshape(-1, 3, 2)


def by_material(body, made):
    """The same, sorted by what most of a triangle's points are made of."""
    if len(made) != len(body.data.vertices):
        raise SystemExit(f"{len(made)} materials for {len(body.data.vertices)} points")
    of = np.array([Counter(made[v] for v in p.vertices).most_common(1)[0][0] for p in body.data.polygons])
    places = corners(body)
    return {material: places[of == material] for material in sorted(set(of))}


def repaint(path, result, triangles, changes, outside=False):
    image = bpy.data.images.load(str(path))
    width, height = image.size
    pixels = np.empty(width * height * 4, dtype=np.float32)
    image.pixels.foreach_get(pixels)
    recolour.apply(pixels.reshape(height, width, 4), triangles, changes, outside)
    image.pixels.foreach_set(pixels)
    image.filepath_raw = str(result)
    image.save()
    bpy.data.images.remove(image)


def load_base(root, item):
    """The skeleton and the base body, standing on the ground at the height asked for."""
    rig, body = load_rigged(root, item)
    rig.name = rig.data.name = RIG
    add_board(rig)
    hang(body, rig)
    return rig, body


def load_rigged(root, item):
    """A model with the skeleton Meshy gave it, on the ground at its height."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(root / "art/source" / item["id"] / "rigged.glb"))
    new = [o for o in bpy.data.objects if o not in before]
    rig = next(o for o in new if o.type == "ARMATURE")
    body = next(o for o in new if o.type == "MESH" and o.vertex_groups)
    for other in new:
        if other not in (rig, body):  # the shape Blender draws bones with
            bpy.data.objects.remove(other)

    points = [body.matrix_world @ v.co for v in body.data.vertices]
    low, high = min(p.z for p in points), max(p.z for p in points)
    place = Matrix.Scale(item["heightMetres"] / (high - low), 4) @ Matrix.Translation((0, 0, -low))
    for thing in (body, rig):
        world = thing.matrix_world.copy()
        thing.data.transform(place @ world)
    body.parent = None
    for thing in (body, rig):
        thing.matrix_world = Matrix()

    clean.tidy(body)
    body.name = body.data.name = "Body"
    return rig, body


def add_board(rig):
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    board = rig.data.edit_bones.new("Board")
    # On the ground between the feet, on its own: tricks move it apart from the hips.
    board.head, board.tail = (0, 0, 0), (0, -0.2, 0)
    bpy.ops.object.mode_set(mode="OBJECT")


def fit(root, item):
    bpy.ops.import_scene.gltf(filepath=str(root / "art/source" / item["id"] / "raw.glb"))
    model = clean.join(item["id"])
    clean.place(model, item)
    clean.tidy(model)
    clean.reduce(model, item["triangles"] - SPARE_TRIANGLES)
    clean.place(model, item)
    clean.smooth(model)

    rig, body = load_base(root, manifest.entry(root, BASE))
    skin = Skin(body)
    line_up(model, skin)
    weights = smoothed(model, [skin.weights_at(v.co) for v in model.data.vertices])
    parts = split(model, weights, item["heightMetres"])
    pieces = cut(model, parts, weights, rig)
    for used in (model, body):
        bpy.data.objects.remove(used)
    return pieces, rig


class Skin:
    """The base body's surface and what each point of it is weighted to."""

    def __init__(self, body):
        names = [group.name for group in body.vertex_groups]
        self.points = [v.co.copy() for v in body.data.vertices]
        self.weights = [{names[g.group]: g.weight for g in v.groups if g.weight > 0} for v in body.data.vertices]
        self.faces = [tuple(p.vertices) for p in body.data.polygons]
        self.tree = BVHTree.FromPolygons(self.points, self.faces)

    def nearest(self, point):
        return self.tree.find_nearest(point)

    def weights_at(self, point):
        place, _, face, _ = self.nearest(point)
        a, b, c = self.faces[face]
        share = barycentric_transform(place, self.points[a], self.points[b], self.points[c],
                                      Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
        mixed = defaultdict(float)
        for vertex, part in zip((a, b, c), share):
            for bone, weight in self.weights[vertex].items():
                mixed[bone] += weight * max(part, 0)
        return normalised(mixed)


def line_up(model, skin):
    """Slides the outfit over the body, forwards and sideways. Hair and soles are left out."""
    height = max(v.co.z for v in model.data.vertices)
    points = [v.co.copy() for v in model.data.vertices if 0.2 * height < v.co.z < 0.78 * height]
    moved = Vector((0, 0, 0))
    for _ in range(15):
        step = Vector((0, 0, 0))
        for point in points:
            step += skin.nearest(point + moved)[0] - (point + moved)
        step /= len(points)
        step.z = 0
        moved += step
    model.data.transform(Matrix.Translation(moved))
    print(f"{model.name}: moved {moved.x:.3f}, {moved.y:.3f} m onto the body")


def normalised(weights):
    total = sum(weights.values())
    return {bone: weight / total for bone, weight in weights.items()}


def smoothed(model, weights):
    """Evens out the weights, so loose cloth bends softly where the nearest skin changes."""
    around = [[] for _ in weights]
    for edge in model.data.edges:
        a, b = edge.vertices
        around[a].append(b)
        around[b].append(a)
    for _ in range(SMOOTHING):
        result = []
        for vertex, own in enumerate(weights):
            mixed = defaultdict(float, own)
            for other in around[vertex]:
                for bone, weight in weights[other].items():
                    mixed[bone] += weight / len(around[vertex])
            result.append(normalised(mixed))
        weights = result
    return weights


def split(model, weights, height):
    """Which piece each face belongs to."""
    mesh = model.data
    at = [p.center.z / height for p in mesh.polygons]
    strongest = [max(w, key=w.get) for w in weights]
    arm = [any("Arm" in strongest[v] or "Hand" in strongest[v] for v in p.vertices) for p in mesh.polygons]
    links = face_links(mesh)
    count = len(at)

    head = one_side(links, [i for i in range(count) if at[i] > 0.90],
                    [i for i in range(count) if at[i] < 0.73])
    top = one_side(links, [i for i in range(count) if at[i] > 0.66 or arm[i]],
                   [i for i in range(count) if at[i] < 0.50 and not arm[i]])
    shoes = one_side(links, [i for i in range(count) if at[i] < 0.17],
                     [i for i in range(count) if at[i] > 0.32])
    return [HEAD if i in head else SHOES if i in shoes else TOP if i in top else LEGS for i in range(count)]


def face_links(mesh):
    """For each face, its neighbours and the length of the edge between them."""
    sharing = defaultdict(list)
    for polygon in mesh.polygons:
        for key in polygon.edge_keys:
            sharing[key].append(polygon.index)
    links = [defaultdict(float) for _ in mesh.polygons]
    for (a, b), faces in sharing.items():
        length = (mesh.vertices[a].co - mesh.vertices[b].co).length
        for one in faces:
            for other in faces:
                if one != other:
                    links[one][other] += length
    return links


def one_side(links, sources, sinks):
    """
    The faces on the sources' side of the shortest cut that parts them from the sinks: a
    maximum flow through the edges, each as wide as it is long.
    """
    if not sources or not sinks:
        raise SystemExit("nothing to cut between")
    left = [dict(link) for link in links]
    goal = set(sinks)
    while True:
        came = dict.fromkeys(sources)
        queue, end = deque(sources), None
        while queue and end is None:
            face = queue.popleft()
            for other, room in left[face].items():
                if room > 1e-9 and other not in came:
                    came[other] = face
                    if other in goal:
                        end = other
                        break
                    queue.append(other)
        if end is None:
            return set(came)
        path = []
        while came[end] is not None:
            path.append((came[end], end))
            end = came[end]
        flow = min(left[a][b] for a, b in path)
        for a, b in path:
            left[a][b] -= flow
            left[b][a] += flow


def cut(model, parts, weights, rig):
    """The four pieces as objects of their own, each reaching into the one below."""
    mesh = model.data
    # Shading is kept from the whole model, so a cut doesn't show as a crease.
    normals = mesh.attributes.new("whole", "FLOAT_VECTOR", "CORNER")
    normals.data.foreach_set("vector", [x for n in mesh.corner_normals for x in n.vector])

    touching = [set() for _ in mesh.vertices]
    for polygon, part in zip(mesh.polygons, parts):
        for vertex in polygon.vertices:
            touching[vertex].add(part)
    names = [bone.name for bone in rig.data.bones]
    for name in names:
        model.vertex_groups.new(name=name)
    for vertex, own in enumerate(weights):
        # A point on a cut is in two pieces and must move the same in both.
        for bone, weight in allowed(own, touching[vertex]).items():
            model.vertex_groups[bone].add([vertex], weight, "REPLACE")

    pieces = []
    for part, name in enumerate(PIECES):
        piece = bpy.data.objects.new(name, mesh.copy())
        bpy.context.scene.collection.objects.link(piece)
        piece.data.name = name
        for bone in names:
            if bone not in piece.vertex_groups:
                piece.vertex_groups.new(name=bone)
        body = bmesh.new()
        body.from_mesh(piece.data)
        body.faces.ensure_lookup_table()
        lower = [e for e in body.edges if len(e.link_faces) == 2
                 and {parts[f.index] for f in e.link_faces} == {part, part + 1}]
        bmesh.ops.delete(body, geom=[f for f in body.faces if parts[f.index] != part], context="FACES")
        reach_down(body, [e for e in lower if e.is_valid], part, rig)
        bmesh.ops.triangulate(body, faces=body.faces)
        body.to_mesh(piece.data)
        body.free()
        kept = piece.data.attributes["whole"]
        piece.data.normals_split_custom_set([tuple(item.vector) for item in kept.data])
        piece.data.attributes.remove(piece.data.attributes["whole"])
        hang(piece, rig)
        pieces.append(piece)
    return pieces


def allowed(weights, parts):
    kept = {bone: weight for bone, weight in weights.items()
            if all(any(word in bone for word in FOLLOWS[part]) for part in parts)}
    if not kept:
        kept = {f"mixamorig:{FOLLOWS[max(parts)][0]}": 1}
        if SHOES in parts:
            raise SystemExit("a point of the shoes follows no part of a leg")
    strongest = sorted(kept.items(), key=lambda pair: -pair[1])[:MOST_BONES]
    return normalised(dict(strongest))


def reach_down(body, edges, part, rig):
    for loop in connected(edges):
        points = {v for e in loop for v in e.verts}
        middle = sum((v.co for v in points), Vector()) / len(points)
        way = Vector((0, 0, -1))
        if part == LEGS:
            shin = rig.data.bones[f"mixamorig:{'Left' if middle.x > 0 else 'Right'}Leg"]
            way = (shin.tail_local - shin.head_local).normalized()
        made = bmesh.ops.extrude_edge_only(body, edges=loop)
        for vertex in (g for g in made["geom"] if isinstance(g, bmesh.types.BMVert)):
            vertex.co = middle + (vertex.co - middle) * REACH_SCALE + way * REACH_METRES[part]


def connected(edges):
    waiting = set(edges)
    while waiting:
        loop, near = [], [waiting.pop()]
        while near:
            edge = near.pop()
            loop.append(edge)
            for other in {e for v in edge.verts for e in v.link_edges} & waiting:
                waiting.remove(other)
                near.append(other)
        yield loop


def hang(mesh, rig):
    mesh.parent = rig
    for modifier in [m for m in mesh.modifiers]:
        mesh.modifiers.remove(modifier)
    mesh.modifiers.new("Armature", "ARMATURE").object = rig


def export(rig, meshes, path):
    # Blender can't bake its axes into a skeleton, so Unity does it on import. That turns the
    # model round, so it is turned here first.
    for thing in (rig, *meshes):
        thing.data.transform(Matrix.Rotation(math.pi, 4, "Z"))
    for item in bpy.context.scene.objects:
        item.select_set(item == rig or item in meshes)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="OFF", add_leaf_bones=False, use_armature_deform_only=False,
                             bake_anim=False, path_mode="STRIP")


if __name__ == "__main__":
    main(Path(os.environ["ART_ROOT"]), sys.argv[sys.argv.index("--") + 1])
