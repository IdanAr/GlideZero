"""Puts a street rider on street_rig, the skeleton all of them share.

It is the first rider's own, as Meshy made it, with a Board bone and the loose ones. Any other
rider keeps the skin weights Meshy gave them, and their body is moved to the shared joints.
"""
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import clean
import fit_outfit
import loose_parts
import manifest
import recolour

RIG = "street_rig"
FIRST = "outfit-street-orange"
PREFIX = "mixamorig:"
HEIGHT = 1.8
# What street_cut adds underneath, at most.
SPARE_TRIANGLES = 1000


def fit(root, item):
    rig, body = fit_outfit.load_rigged(root, item)
    if item["id"] != FIRST:
        own = rig
        rig, other = fit_outfit.load_rigged(root, manifest.entry(root, FIRST))
        bpy.data.objects.remove(other)
        move_joints(body, own, rig)
        bpy.data.objects.remove(own)
    scale_head(body, rig, item.get("headScale", 1))
    clean.reduce(body, item["triangles"] - SPARE_TRIANGLES)
    clean.smooth(body)
    made = materials(body, item["colours"])
    hem = hem_of(body, made)
    if item.get("blackHair"):
        blacken(body, rig, made, item)
        made = materials(body, item["colours"])
    finish(rig, hem_of_first(root))
    loosen(body, made, rig, hem, item)
    fit_outfit.hang(body, rig)
    return rig, body, made


def skeleton(root):
    """The skeleton alone, for the clips."""
    rig, body = fit_outfit.load_rigged(root, manifest.entry(root, FIRST))
    bpy.data.objects.remove(body)
    finish(rig, hem_of_first(root))
    return rig


_hems = {}


def hem_of_first(root):
    """The loose bones are the same for everyone, so they hang from the first rider's jacket."""
    if root not in _hems:
        item = manifest.entry(root, FIRST)
        rig, body = fit_outfit.load_rigged(root, item)
        _hems[root] = hem_of(body, materials(body, item["colours"]))
        for used in (rig, body):
            bpy.data.objects.remove(used)
    return _hems[root]


def finish(rig, hem):
    rig.name = rig.data.name = RIG
    fit_outfit.add_board(rig)
    bones = loose_parts.bones(joints(rig), hem)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, head, tail) in bones.items():
        bone = rig.data.edit_bones.new(name)
        bone.head, bone.tail = Vector(head), Vector(tail)
        bone.parent = rig.data.edit_bones[PREFIX + parent]
    bpy.ops.object.mode_set(mode="OBJECT")


def joints(rig):
    return {bone.name.removeprefix(PREFIX): np.array(bone.head_local) for bone in rig.data.bones}


def move_joints(body, own, shared):
    """Carries each point along with its bones, from where they were to where the shared ones are."""
    moves = {}
    for bone in own.data.bones:
        moves[bone.name] = shared.data.bones[bone.name].matrix_local @ bone.matrix_local.inverted()
    names = [group.name for group in body.vertex_groups]
    for vertex in body.data.vertices:
        total = sum(g.weight for g in vertex.groups)
        place = Vector((0, 0, 0))
        for g in vertex.groups:
            place += (moves[names[g.group]] @ vertex.co) * (g.weight / total)
        vertex.co = place
    low = min(v.co.z for v in body.data.vertices)
    body.data.transform(Matrix.Translation((0, 0, -low)))
    body.data.update()


def scale_head(body, rig, scale):
    """Makes the head with its hair smaller or larger, about the joint it turns on."""
    if scale == 1:
        return
    pivot = rig.data.bones[PREFIX + "Head"].head_local
    for vertex, own in zip(body.data.vertices, weights_of(body)):
        vertex.co = pivot + (vertex.co - pivot) * (1 + (scale - 1) * own.get("Head", 0))
    body.data.update()


def weights_of(body):
    names = [group.name.removeprefix(PREFIX) for group in body.vertex_groups]
    return [{names[g.group]: g.weight for g in v.groups if g.weight > 0} for v in body.data.vertices]


def materials(body, palette):
    return loose_parts.materials(colours(body), weights_of(body), palette)


# A patch with fewer points than this is paint gone astray on a strand, or an ear.
PATCH_POINTS = 20
# Hair darker than this may keep its shine.
SHINE = 0.2
# How many points further a strand with a stray patch is followed over the face.
STRAND_POINTS = 2
# The bare face, from the middle of the skull: its own middle, half its width, and how far to the front.
FACE_MIDDLE, FACE_HALF, FACE_FRONT = -0.011, 0.056, -0.03
# Pixels past a strand's or a patch's edge, so that no pale line shows along it.
HAIR_MARGIN = 3


def blacken(body, rig, made, item):
    """
    Paints black hair black to its tips, where the picture has skin on it. The entry says how high
    over the middle of the skull the bare face goes, and where the ears are: middle and radius.
    """
    look = item["blackHair"]
    out = np.array([v.co for v in body.data.vertices]) - loose_parts.middle_of_skull(joints(rig))
    on_head = np.array([own.get("Head", 0) > 0.5 for own in weights_of(body)])
    skin = on_head & (np.array(made) == "skin")
    # A collar follows the head too, but hangs together with the rest of the jacket.
    cloth, _ = patches(body, ~np.isin(made, ("hair", "skin")))
    ear = np.zeros(len(out), dtype=bool)
    for x, y, z, radius in look["ears"]:
        ear |= np.linalg.norm(out - (x, y, z), axis=1) < radius
    face, stray = patches(body, skin)
    face |= skin & ear
    stray &= ~ear
    front = (np.abs(out[:, 0] - FACE_MIDDLE) < FACE_HALF) & (out[:, 1] < FACE_FRONT) & (out[:, 2] < look["face"])
    # Whatever hangs in front of the nose is a strand.
    front &= out[:, 1] > out[face, 1].min()
    corners = np.array([p.vertices[:] for p in body.data.polygons])
    hair = on_head[corners].all(axis=1) & ~(face | ear | cloth)[corners].any(axis=1)
    for _ in range(STRAND_POINTS):
        stray[corners[hair & stray[corners].any(axis=1)]] = True
    hair &= ~front[corners].any(axis=1) | stray[corners].any(axis=1)

    image = clean.colour_image(body.data.materials[0])
    width, height = image.size
    pixels = np.empty(width * height * 4, dtype=np.float32)
    image.pixels.foreach_get(pixels)
    pixels = pixels.reshape(height, width, 4)
    places = fit_outfit.corners(body) % 1
    strands = recolour.cover(places[hair], (height, width))
    others = recolour.cover(places[~hair], (height, width))
    area = strands | recolour.grown(strands, HAIR_MARGIN) & ~others
    # With the blurred edge around each pale patch, or a thin outline of it would stay.
    pale = area & recolour.grown(area & (pixels[:, :, :3].max(axis=2) > SHINE), HAIR_MARGIN)
    pixels[pale, :3] = recolour.rgb(item["colours"]["hair"][0])
    image.pixels.foreach_set(pixels.ravel())
    print(f"{body.name}: {pale.sum()} pale pixels on black hair painted over")


def patches(body, chosen):
    """Which of these points hang together in a large patch, and which are strays."""
    root = list(range(len(chosen)))

    def top(point):
        while root[point] != point:
            root[point] = root[root[point]]
            point = root[point]
        return point

    for edge in body.data.edges:
        a, b = edge.vertices
        if chosen[a] and chosen[b]:
            root[top(a)] = top(b)
    of = np.array([top(point) for point in range(len(chosen))])
    size = np.bincount(of[chosen], minlength=len(chosen))[of]
    return chosen & (size >= PATCH_POINTS), chosen & (size < PATCH_POINTS)


def colours(body):
    """The paint at each point, from the corners that meet there."""
    mesh = body.data
    image = clean.colour_image(mesh.materials[0])
    width, height = image.size
    pixels = np.empty(width * height * 4, dtype=np.float32)
    image.pixels.foreach_get(pixels)
    pixels = pixels.reshape(height, width, 4)
    corners = np.empty(len(mesh.loops) * 2, dtype=np.float32)
    mesh.uv_layers.active.data.foreach_get("uv", corners)
    corners = corners.reshape(-1, 2) % 1
    points = np.empty(len(mesh.loops), dtype=np.int32)
    mesh.loops.foreach_get("vertex_index", points)
    paint = pixels[(corners[:, 1] * height).astype(int) % height, (corners[:, 0] * width).astype(int) % width, :3]
    total = np.zeros((len(mesh.vertices), 3))
    np.add.at(total, points, paint)
    return total / np.maximum(np.bincount(points, minlength=len(mesh.vertices)), 1)[:, None]


def hem_of(body, made):
    """The height of the jacket's lower edge. Stray points of its colour don't count."""
    heights = [v.co.z for v, material, own in zip(body.data.vertices, made, weights_of(body))
               if material == "jacket" and v.co.z > 0.45 * HEIGHT
               and sum(w for bone, w in own.items() if bone.startswith(("Spine", "Hips")) or "UpLeg" in bone) > 0.6]
    return float(np.percentile(heights, 4))


def loosen(body, made, rig, hem, item):
    points = [np.array(v.co) for v in body.data.vertices]
    weights = loose_parts.loosen(points, made, weights_of(body), joints(rig), hem,
                                 item.get("swing", 1), item.get("coat", ()))
    weights = evened(body, weights)
    body.vertex_groups.clear()
    names = {bone.name.removeprefix(PREFIX): bone.name for bone in rig.data.bones}
    groups = {}
    for vertex, own in enumerate(weights):
        for bone, weight in own.items():
            if bone not in groups:
                groups[bone] = body.vertex_groups.new(name=names[bone])
            groups[bone].add([vertex], weight, "REPLACE")
    swing = sum(any(b.startswith("Loose_") for b in own) for own in weights)
    print(f"{body.name}: hem at {hem:.2f} m, {swing} of {len(points)} points swing")


def evened(body, weights, times=2):
    """Evens the loose share out over the mesh, so that a stray colour doesn't leave a spike."""
    mesh = bmesh.new()
    mesh.from_mesh(body.data)
    mesh.verts.ensure_lookup_table()
    around = [[e.other_vert(v).index for e in v.link_edges] for v in mesh.verts]
    mesh.free()
    for _ in range(times):
        result = []
        for vertex, own in enumerate(weights):
            near = around[vertex]
            loose = {}
            for other in [vertex] * max(len(near), 1) + near:
                for bone, weight in weights[other].items():
                    if bone.startswith("Loose_"):
                        loose[bone] = loose.get(bone, 0) + weight / (2 * max(len(near), 1))
            loose = dict(sorted(((b, w) for b, w in loose.items() if w > 0.01), key=lambda pair: -pair[1])[:2])
            firm = {bone: weight for bone, weight in own.items() if not bone.startswith("Loose_")}
            total = sum(firm.values())
            result.append(loose_parts.shared({b: w / total for b, w in firm.items()}, loose) if total > 0 else own)
        weights = result
    return weights
