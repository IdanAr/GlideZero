"""Cuts a street rider into Head, Top, Legs and Shoes, so that any head goes with any clothes.

All riders hang on the same bones, so a piece only has to meet the others where it is cut. There
it goes on underneath: the neck into the collar, the trousers under the top and into the shoes.
Every piece has a cloth material, and heads and tops one for skin, which the game tints.
"""
from collections import Counter, deque

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree

import clean
import fit_outfit
import recolour
from fit_outfit import HEAD, LEGS, PIECES, SHOES, TOP

# Heights are shares of the rider's. Of the hem, which differs, the entry may name its own.
HEM = 0.50
CLOTH = ("jacket", "shirt")
COLLAR = 0.875
# Above this the colours of the jacket and the shirt are theirs, and not a print on the trousers.
CLOTH_FROM = 0.40
# A coat's tail hangs as low as this.
TAIL = 0.12
# Below the first height everything is a shoe, and over the second nothing but a boot's leather.
SOLE, ANKLE = 0.075, 0.13
# Parts of a piece with fewer faces than this aren't cloth, but paint gone astray.
ISLAND_FACES = 250
STRAIGHTEN = 10

# Under the top the trousers go on up to here, in metres, by way of the rows. They stay inside the
# tightest tops there are, a short jacket and a long coat: at each height, how far out they may be, every 30 degrees from +X round the
# spine. Below the first row they are as they were from FREE_BELOW down.
ROWS = (0.92, 0.97, 1.03, 1.065, 1.13)
FREE_BELOW = 0.72
ROOM = (
    (0.80, (.170, .160, .130, .200, .145, .150, .185, .195, .220, .220, .220, .190)),
    (0.90, (.165, .150, .125, .120, .135, .140, .170, .185, .200, .200, .200, .180)),
    (0.96, (.145, .115, .075, .065, .075, .115, .145, .140, .125, .115, .125, .140)),
    (1.03, (.140, .110, .075, .065, .075, .110, .140, .140, .125, .115, .125, .140)),
    (1.065, (.085, .052, .034, .030, .034, .052, .080, .102, .114, .108, .112, .112)),
    (1.13, (.075, .042, .026, .022, .024, .040, .070, .092, .105, .095, .105, .105)),
)
# The neck goes on into the collar, and each leg into the shoe: soon as narrow as an ankle, and down
# to where the shoe hides its end.
NECK_METRES, HIDDEN_SCALE = 0.08, 0.88
CUFF_STEPS = ((0.015, 0.036), (None, 0.024))
CUFF_END = 0.10
# Everybody's ankles are moved to the joints, measured between these heights. The knees stay.
ANKLE_SLICE = (0.16, 0.20)
# A cut is round a neck, a waist or an ankle, at these heights, and not at a stray hole.
CUTS = {HEAD: (0.76, 0.90), LEGS: (0.08, 0.34)}
WAIST_BAND = (0.42, 0.62)
LEAST_EDGES = 12
SMOOTHINGS = 8
# This close to where the neck and the waist are cut, the picture has the collar and the jacket on it.
NECK_CLEAN_METRES, WAIST_CLEAN_METRES = 0.01, 0.03
# How far a colour's tint may be from the trousers' own.
TINT = 0.06


def cut(body, made, rig, item, under):
    """The four pieces as objects of their own. Under is what plain_places found, before the picture was saved."""
    height = item["heightMetres"]
    stand_on_the_joints(body, rig)
    names = [group.name for group in body.vertex_groups]
    weights = [{names[g.group]: g.weight for g in v.groups if g.weight > 0} for v in body.data.vertices]
    of = materials_of(body, made)
    links = fit_outfit.face_links(body.data)
    parts = sort(body.data, links, of, weights, height, item)
    clean_picture(body, parts, of, made, height, under)
    skin_of(body, weights, of)

    pieces = []
    for part, name in enumerate(PIECES):
        pieces.append(piece(body, parts, part, name, rig, weights, height, under.get(part)))
    bpy.data.objects.remove(body)
    return pieces


def stand_on_the_joints(body, rig):
    """Meshy put some riders' feet a hand's breadth behind the bones: no shoe would fit another's leg."""
    for side, way in (("Left", 1), ("Right", -1)):
        ankle, knee = (rig.data.bones[f"mixamorig:{side}{bone}"].head_local for bone in ("Foot", "Leg"))
        points = [v.co for v in body.data.vertices if v.co.x * way > 0]
        ring = [co for co in points if ANKLE_SLICE[0] < co.z < ANKLE_SLICE[1]]
        # Not the outermost ones: a strap may hang there.
        middle = [np.percentile([co[axis] for co in ring], (10, 90)).mean() for axis in (0, 1)]
        move = Vector((ankle.x - middle[0], ankle.y - middle[1], 0))
        for co in points:
            co += move * min(max((knee.z - co.z) / (knee.z - ankle.z), 0), 1)
    body.data.update()


def materials_of(body, made):
    return [Counter(made[v] for v in p.vertices).most_common(1)[0][0] for p in body.data.polygons]


def sort(mesh, links, of, weights, height, item):
    """Which piece each face belongs to."""
    at = [p.center.z / height for p in mesh.polygons]
    strongest = [max(w, key=w.get) for w in weights]
    arm = [any("Arm" in strongest[v] or "Hand" in strongest[v] for v in p.vertices) for p in mesh.polygons]
    count = range(len(at))
    hem = item.get("cut", {}).get("hem", HEM)
    coat = item.get("coat", ())

    head = fit_outfit.one_side(links, [i for i in count if at[i] > 0.90], [i for i in count if at[i] < 0.73])
    top = fit_outfit.one_side(links, [i for i in count if at[i] > 0.66 or arm[i]],
                              [i for i in count if at[i] < hem and not arm[i] and not (of[i] in coat and at[i] > TAIL)])
    shoes = fit_outfit.one_side(links, [i for i in count if at[i] < SOLE or of[i] == "leather" and at[i] < 0.30],
                                [i for i in count if at[i] > 0.32 or of[i] == "trousers" and at[i] > ANKLE])
    parts = []
    for i in count:
        if i in head:
            parts.append(TOP if of[i] in CLOTH and at[i] < COLLAR else HEAD)
        elif i in top or of[i] in coat and at[i] > TAIL or of[i] in CLOTH and at[i] > CLOTH_FROM:
            parts.append(TOP)
        else:
            parts.append(SHOES if i in shoes else LEGS)
    return without_islands(links, straightened(links, parts))


def straightened(links, parts):
    """A face with most of its edge along another piece goes to that one: a cut has no teeth."""
    for _ in range(STRAIGHTEN):
        new = list(parts)
        for face, near in enumerate(links):
            along = Counter()
            for other, length in near.items():
                along[parts[other]] += length
            if along and along[parts[face]] <= 0.4 * sum(along.values()):
                new[face] = along.most_common(1)[0][0]
        parts = new
    return parts


def without_islands(links, parts):
    parts, seen = list(parts), set()
    for start in range(len(parts)):
        if start in seen:
            continue
        island, near, waiting = [start], Counter(), deque([start])
        seen.add(start)
        while waiting:
            for other, length in links[waiting.popleft()].items():
                if parts[other] != parts[start]:
                    near[parts[other]] += length
                elif other not in seen:
                    seen.add(other)
                    island.append(other)
                    waiting.append(other)
        if len(island) < ISLAND_FACES and near:
            goal = near.most_common(1)[0][0]
            for face in island:
                parts[face] = goal
    return parts


def plain_places(body, made, item):
    """A place in the picture with plain skin on it and one with plain trousers, for what is underneath."""
    image = clean.colour_image(body.data.materials[0])
    width, height = image.size
    pixels = np.empty(width * height * 4, dtype=np.float32)
    image.pixels.foreach_get(pixels)
    pixels = pixels.reshape(height, width, 4)[:, :, :3]
    of = materials_of(body, made)
    corners = fit_outfit.corners(body) % 1
    middles = corners.mean(axis=1)

    def paint_at(places):
        return pixels[(places[..., 1] * height).astype(int) % height, (places[..., 0] * width).astype(int) % width]

    found = {}
    for part, material in ((HEAD, "skin"), (LEGS, "trousers")):
        faces = [i for i, m in enumerate(of) if m == material]
        shade = recolour.rgb(item["colours"][material][0])
        found[part] = middles[faces[int(np.linalg.norm(paint_at(middles[faces]) - shade, axis=1).argmin())]]
    # The jacket's colour on the trousers' edge, where it is too faint to count as the jacket.
    paint = paint_at(np.concatenate((corners, middles[:, None]), axis=1))
    tint = paint - paint.mean(axis=2, keepdims=True)
    found["tinted"] = np.linalg.norm(tint - (shade - shade.mean()), axis=2).max(axis=1) > TINT
    return found


def clean_picture(body, parts, of, made, height, under):
    """Takes what the jacket, the boots and the collar left on the trousers and the neck off them."""
    mesh = body.data
    uv = mesh.uv_layers.active.data
    sides = sides_of(mesh, parts)
    neck, waist = (tree_of(mesh, [v for v, own in enumerate(sides) if both <= own]) for both in ({HEAD, TOP}, {TOP, LEGS}))
    for polygon, part, material, tinted in zip(mesh.polygons, parts, of, under["tinted"]):
        stuff = {made[v] for v in polygon.vertices}
        if part == LEGS:
            # The jacket's shadow is on the seat. In front there may be a drawstring.
            shadow = polygon.center.y > 0 and waist.find(polygon.center)[2] < WAIST_CLEAN_METRES
            dirty = ("leather" in stuff or shadow
                     or polygon.center.z > CLOTH_FROM * height and (stuff != {"trousers"} or tinted))
        else:
            dirty = part == HEAD and material == "skin" and neck.find(polygon.center)[2] < NECK_CLEAN_METRES
        if dirty:
            for corner in polygon.loop_indices:
                uv[corner].uv = under[part]


def tree_of(mesh, vertices):
    tree = KDTree(len(vertices))
    for vertex in vertices:
        tree.insert(mesh.vertices[vertex].co, vertex)
    tree.balance()
    return tree


def sides_of(mesh, parts):
    sides = [set() for _ in mesh.vertices]
    for polygon, part in zip(mesh.polygons, parts):
        for vertex in polygon.vertices:
            sides[vertex].add(part)
    return sides


def skin_of(body, weights, of):
    cloth = body.data.materials[0]
    cloth.name = "cloth"
    skin = cloth.copy()
    skin.name = "skin"
    body.data.materials.append(skin)
    for polygon, material in zip(body.data.polygons, of):
        polygon.material_index = int(material == "skin")


def piece(body, parts, part, name, rig, weights, height, under):
    mesh = body.data.copy()
    mesh.name = name
    # Shading is kept from the whole rider, so a cut doesn't show as a crease.
    normals = mesh.attributes.new("whole", "FLOAT_VECTOR", "CORNER")
    normals.data.foreach_set("vector", [x for n in body.data.corner_normals for x in n.vector])
    result = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(result)

    made = bmesh.new()
    made.from_mesh(mesh)
    # A point added underneath has no number yet.
    number = made.verts.layers.int.new("number")
    for vertex in made.verts:
        vertex[number] = vertex.index + 1
    made.faces.ensure_lookup_table()
    bmesh.ops.delete(made, geom=[f for f in made.faces if parts[f.index] != part], context="FACES")
    if part in (LEGS, SHOES):
        for face in made.faces:
            face.material_index = 0
    go_on_underneath(made, part, rig, height, under, number)
    bmesh.ops.triangulate(made, faces=made.faces)
    # Unity numbers the materials in the order their faces come.
    made.faces.sort(key=lambda face: face.material_index)
    made.verts.index_update()
    numbers = [vertex[number] for vertex in made.verts]
    made.verts.layers.int.remove(number)
    made.to_mesh(mesh)
    made.free()

    hang(result, numbers, body, weights, rig)
    mesh.normals_split_custom_set([tuple(item.vector) for item in mesh.attributes["whole"].data])
    mesh.attributes.remove(mesh.attributes["whole"])
    if part in (LEGS, SHOES):
        mesh.materials.pop(index=1)
    return result


def go_on_underneath(made, part, rig, height, under, number):
    edges = [e for e in made.edges if len(e.link_faces) == 1]
    for low, high in (*CUTS.values(), WAIST_BAND):
        for loop in rings(edges, low * height, high * height):
            smooth(loop)
    if part in CUTS:
        low, high = CUTS[part]
        for loop in rings(edges, low * height, high * height):
            middle = middle_of(loop)
            if part == HEAD:
                down = middle - Vector((0, 0, NECK_METRES))
                grow(made, loop, lambda co: down + (co - middle) * HIDDEN_SCALE, under, number)
            else:
                into_the_shoe(made, loop, middle, rig, under, number)
    if part == LEGS:
        low, high = WAIST_BAND
        for loop in rings(edges, low * height, high * height):
            top = max(v.co.z for e in loop for v in e.verts)
            for row in (row for row in ROWS if row > top + 0.005):
                loop = grow(made, loop, lambda co: Vector((co.x, co.y, row)), under, number)
        middle = rig.data.bones["mixamorig:Spine"].head_local
        for vertex in made.verts:
            fit_under_tops(vertex.co, middle)


def into_the_shoe(made, loop, middle, rig, under, number):
    shin = rig.data.bones[f"mixamorig:{'Left' if middle.x > 0 else 'Right'}Leg"]
    knee, ankle = shin.head_local, shin.tail_local
    low = min(v.co.z for e in loop for v in e.verts)
    for down, most in CUFF_STEPS:
        z = CUFF_END if down is None else low - down
        centre = ankle + (knee - ankle) * ((z - ankle.z) / (knee.z - ankle.z))

        def place(co):
            out = Vector((co.x - centre.x, co.y - centre.y, 0))
            return centre + out * min(1, most / max(out.length, 1e-6))

        loop = grow(made, loop, place, under, number)


def fit_under_tops(co, middle):
    if co.z <= FREE_BELOW:
        return
    out = Vector((co.x - middle.x, co.y - middle.y, 0))
    room = np.interp(co.z, [z for z, _ in ROOM], [at_angle(row, out) for _, row in ROOM])
    share = min((co.z - FREE_BELOW) / (ROOM[0][0] - FREE_BELOW), 1)
    if out.length > room:
        co -= out * ((1 - room / out.length) * share)


def at_angle(row, out):
    return np.interp(np.degrees(np.arctan2(out.y, out.x)), range(0, 360, 30), row, period=360)


def rings(edges, low, high):
    edges = [e for e in edges if e.is_valid]
    for loop in fit_outfit.connected(edges):
        if len(loop) >= LEAST_EDGES and low < middle_of(loop).z < high:
            yield loop


def smooth(loop):
    """Evens out a ragged edge. Both pieces at a cut have the same one, and get the same result."""
    near = {}
    for edge in loop:
        one, other = edge.verts
        near.setdefault(one, []).append(other)
        near.setdefault(other, []).append(one)
    for _ in range(SMOOTHINGS):
        moved = {v: (v.co + sum((n.co for n in others), Vector()) / len(others)) / 2 for v, others in near.items()}
        for vertex, place in moved.items():
            vertex.co = place


def middle_of(loop):
    points = {v for e in loop for v in e.verts}
    return sum((v.co for v in points), Vector()) / len(points)


def grow(made, loop, place, under, number):
    """Goes on from an open edge with a strip of faces. Returns the new edge."""
    grown = bmesh.ops.extrude_edge_only(made, edges=loop)["geom"]
    uv = made.loops.layers.uv.active
    for thing in grown:
        if isinstance(thing, bmesh.types.BMVert):
            thing.co = place(thing.co)
            thing[number] = 0
        elif isinstance(thing, bmesh.types.BMFace) and under is not None:
            for corner in thing.loops:
                corner[uv].uv = under
    return [e for e in grown if isinstance(e, bmesh.types.BMEdge) and all(v[number] == 0 for v in e.verts)]


def hang(result, numbers, body, weights, rig):
    """Each point keeps its weights. What is underneath takes those of the nearest cloth, but doesn't swing."""
    tree = tree_of(body.data, range(len(body.data.vertices)))
    result.vertex_groups.clear()
    groups = {bone.name: result.vertex_groups.new(name=bone.name) for bone in rig.data.bones}
    for vertex, before in zip(result.data.vertices, numbers):
        own = weights[before - 1] if before else firm(weights[tree.find(vertex.co)[1]])
        strongest = sorted(own.items(), key=lambda pair: -pair[1])[:fit_outfit.MOST_BONES]
        for bone, weight in fit_outfit.normalised(dict(strongest)).items():
            groups[bone].add([vertex.index], weight, "REPLACE")
    fit_outfit.hang(result, rig)


def firm(own):
    kept = {bone: weight for bone, weight in own.items() if not bone.startswith("Loose_")}
    return fit_outfit.normalised(kept or own)
