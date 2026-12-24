"""Run inside Blender by the tests: makes a test model, or measures a finished one.

blender -b --factory-startup -P blender_probe.py -- make <out.glb>
blender -b --factory-startup -P blender_probe.py -- make_board <out.glb>
blender -b --factory-startup -P blender_probe.py -- measure <model.fbx> <out.json>
blender -b --factory-startup -P blender_probe.py -- parts <model.fbx> <out.json>
blender -b --factory-startup -P blender_probe.py -- skins <rider.fbx> <out.json>
blender -b --factory-startup -P blender_probe.py -- clothes <out.json> <rider.fbx>...
"""
import json
import math
import sys
from collections import Counter

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def make(path):
    """A bumpy sphere of 40,000 triangles, off centre, in two parts, with a nose towards the front."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # rings * 2 - 2 triangles for each segment: 200 * 200 = 40,000.
    bpy.ops.mesh.primitive_uv_sphere_add(segments=200, ring_count=101, radius=3, location=(5, 2, 7))
    ball = bpy.context.object
    for vertex in ball.data.vertices:
        vertex.co *= 1 + 0.03 * math.sin(vertex.co.x * 9) * math.sin(vertex.co.z * 9)
    # The front of a glTF model is -Y in Blender.
    bpy.ops.mesh.primitive_cube_add(size=1, location=(5, -1.5, 7))
    nose = bpy.context.object
    # A stray vertex, as generated models have.
    ball.data.vertices.add(1)
    ball.data.vertices[-1].co = (0, 0, 9)

    image = bpy.data.images.new("Paint", 1024, 1024)
    image.pixels = [0.9, 0.4, 0.1, 1.0] * (1024 * 1024)
    image.pack()
    material = bpy.data.materials.new("Paint")
    material.use_nodes = True
    texture = material.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = image
    shader = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    for part in (ball, nose):
        part.data.materials.append(material)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB")


def make_board(path):
    """A flat board lying along X, 3 long and 0.2 thick, with a raised nose at one end."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for size, place in (((3, 1, 0.2), (4, 0, 2)), ((0.2, 1, 0.5), (5.4, 0, 2.35))):
        bpy.ops.mesh.primitive_cube_add(size=1, location=place)
        bpy.context.object.scale = size
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB")


def measure(path, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    corners, triangles, loose, materials = [], 0, 0, set()
    for item in meshes:
        item.data.calc_loop_triangles()
        triangles += len(item.data.loop_triangles)
        used = {v for polygon in item.data.polygons for v in polygon.vertices}
        loose += len(item.data.vertices) - len(used)
        materials |= {slot.name for slot in item.material_slots}
        corners += [item.matrix_world @ v.co for v in item.data.vertices]
    low = [min(c[i] for c in corners) for i in range(3)]
    high = [max(c[i] for c in corners) for i in range(3)]
    with open(out, "w") as f:
        json.dump(dict(objects=len(meshes), triangles=triangles, loose=loose,
                       materials=len(materials), low=low, high=high), f)


def parts(path, out):
    """Every mesh of a model: its points, its triangles, and the edges that don't have two faces."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    found = {}
    for item in bpy.context.scene.objects:
        if item.type != "MESH":
            continue
        item.data.calc_loop_triangles()
        faces = {}
        for polygon in item.data.polygons:
            for edge in polygon.edge_keys:
                faces[edge] = faces.get(edge, 0) + 1
        found[item.name] = dict(
            points=[[round(x, 5) for x in item.matrix_world @ v.co] for v in item.data.vertices],
            triangles=[list(t.vertices) for t in item.data.loop_triangles],
            up=[round((item.matrix_world.to_3x3() @ t.normal).z, 3) for t in item.data.loop_triangles],
            open=sum(1 for count in faces.values() if count != 2))
    with open(out, "w") as f:
        json.dump(found, f)


def skins(path, out):
    """The skeleton of a rider or outfit, and how each of its meshes hangs on it."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    rig = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    bones = {b.name: [round(x, 4) for x in rig.matrix_world @ b.head_local] for b in rig.data.bones}
    meshes = {}
    for item in bpy.context.scene.objects:
        if item.type != "MESH":
            continue
        names = [group.name for group in item.vertex_groups]
        weights = [{names[g.group]: g.weight for g in v.groups if g.weight > 0} for v in item.data.vertices]
        points = [item.matrix_world @ v.co for v in item.data.vertices]
        meshes[item.name] = dict(
            most=max(map(len, weights)), least_sum=min(sum(w.values()) for w in weights),
            most_sum=max(sum(w.values()) for w in weights), bones=sorted({b for w in weights for b in w}),
            low=[min(p[i] for p in points) for i in range(3)], high=[max(p[i] for p in points) for i in range(3)],
            rig=next((m.object.name for m in item.modifiers if m.type == "ARMATURE"), None),
            triangles=sum(len(p.vertices) - 2 for p in item.data.polygons), islands=islands(item.data),
            materials=[m.name.split(".")[0] for m in item.data.materials], places=places(item.data),
            first=item.data.polygons[0].material_index,
            hair=hair(item, weights))
    with open(out, "w") as f:
        json.dump(dict(rig=rig.name, bones=bones, meshes=meshes, chin=chin(), crown=max(m["high"][2] for m in meshes.values())), f)


def islands(mesh):
    """How many faces hang together in each part of a mesh. Points in the same place are one."""
    root = {}

    def top(key):
        while root.setdefault(key, key) != key:
            root[key] = root[root[key]]
            key = root[key]
        return key

    at = [tuple(round(x, 5) for x in v.co) for v in mesh.vertices]
    for polygon in mesh.polygons:
        first, *others = [top(at[v]) for v in polygon.vertices]
        for other in others:
            root[top(other)] = top(first)
    return sorted(Counter(top(at[p.vertices[0]]) for p in mesh.polygons).values())


def places(mesh):
    """Each triangle's corners in the picture, by material."""
    found = {}
    for polygon in mesh.polygons:
        name = mesh.materials[polygon.material_index].name.split(".")[0]
        found.setdefault(name, []).extend(round(x, 5) for i in polygon.loop_indices for x in mesh.uv_layers.active.data[i].uv)
    return found


SECTORS = 24


def clothes(out, *paths):
    """How every pair of neighbouring pieces fits, standing: how far they overlap all round, and what pokes out."""
    worn = {}
    for path in paths:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=path)
        name = path.rsplit("/", 1)[-1].removesuffix(".fbx")
        rig = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
        joints = {b.name.removeprefix("mixamorig:"): rig.matrix_world @ b.head_local for b in rig.data.bones}
        worn[name] = {o.name: Piece(o) for o in bpy.context.scene.objects if o.type == "MESH"}
    result = {}
    for one, upper in worn.items():
        for other, lower in worn.items():
            around = joints["Spine"]
            waist = upper["Top"], lower["Legs"]
            result[f"{one} {other}"] = dict(
                neck=overlap(upper["Head"], lower["Top"], joints["Neck"], 0.075, (1.30, 1.62)),
                waist=overlap(*waist, around, 0.24, (0.75, 1.15)),
                ankles=[overlap(upper["Legs"], lower["Shoes"], joints[side + "Foot"], 0.13, (0.05, 0.45))
                        for side in ("Left", "Right")],
                feet=[apart(upper["Shoes"], lower["Shoes"], joints[side + "Foot"]) for side in ("Left", "Right")],
                spare=spare(lower["Legs"], upper["Top"], around),
                poking=poking(lower["Legs"], upper["Top"], around))
    with open(out, "w") as f:
        json.dump(result, f)


class Piece:
    def __init__(self, item):
        self.points = [item.matrix_world @ v.co for v in item.data.vertices]
        self.tree = BVHTree.FromPolygons(self.points, [tuple(p.vertices) for p in item.data.polygons])


def overlap(upper, lower, middle, reach, heights):
    """The least the upper piece goes down past the lower one's top edge, in metres, over all directions."""
    least = []
    for sector in range(SECTORS):
        turn = 2 * math.pi * sector / SECTORS
        way = Vector((math.cos(turn), math.sin(turn), 0))
        hits = []
        for piece in (upper, lower):
            steps = [heights[0] + 0.005 * i for i in range(int((heights[1] - heights[0]) / 0.005))]
            hits.append([z for z in steps if piece.tree.ray_cast(Vector((middle.x, middle.y, z)), way, reach)[0]])
        least.append((max(hits[1]) - min(hits[0])) if all(hits) else -1)
    return min(least)


def apart(one, other, joint):
    """How far the middles of two ankles are from each other."""
    middles = []
    for piece in (one, other):
        turns = [2 * math.pi * i / SECTORS for i in range(SECTORS)]
        hits = [piece.tree.ray_cast(Vector((joint.x, joint.y, 0.165)), Vector((math.cos(t), math.sin(t), 0)), 0.12)[0]
                for t in turns]
        hits = [h for h in hits if h]
        middles.append(sum(hits, Vector()) / max(len(hits), 1))
    return (middles[0] - middles[1]).length


def spare(legs, top, middle):
    """The least room between the hidden waist of the trousers and the top, all round. A few big faces have few points."""
    least = 1.0
    for height in (1.07, 1.085, 1.10, 1.115, 1.125):
        for turn in range(0, 360, 5):
            way = Vector((math.cos(math.radians(turn)), math.sin(math.radians(turn)), 0))
            under, over = (piece.tree.ray_cast(Vector((middle.x, middle.y, height)), way, 0.5)[3] for piece in (legs, top))
            if under is not None and over is not None:
                least = min(least, over - under)
    return least


def poking(legs, top, middle):
    """The share of the trousers' points under the top that are outside it."""
    inside = outside = 0
    for point in legs.points:
        if point.z < 0.75:
            continue
        way = Vector((point.x - middle.x, point.y - middle.y, 0))
        far = way.length
        if far < 0.01:
            continue
        way /= far
        if top.tree.ray_cast(Vector((middle.x, middle.y, point.z)), way, far - 0.001)[0]:
            outside += 1
        elif top.tree.ray_cast(point, way, 0.15)[0]:
            inside += 1
    return outside / max(inside + outside, 1)


def hair(item, weights):
    """The places in the picture of each triangle that swings with the hair."""
    places = item.data.uv_layers.active.data
    swing = [sum(w for bone, w in own.items() if bone.startswith("Loose_Hair")) for own in weights]
    return [[round(x, 5) for corner in p.loop_indices for x in places[corner].uv]
            for p in item.data.polygons if min(swing[v] for v in p.vertices) > 0.2]


def chin():
    """Where the face, seen from the side, falls back to the neck. A finished rider faces +Y."""
    points = [o.matrix_world @ v.co for o in bpy.context.scene.objects if o.type == "MESH" for v in o.data.vertices]
    top = max(p.z for p in points)
    front = {}
    for p in points:
        if abs(p.x) < 0.02 and p.z > 0.8 * top:
            step = round(p.z / 0.01)
            front[step] = max(front.get(step, -9), p.y)
    face = max(y for step, y in front.items() if step * 0.01 < 0.95 * top)
    # A strong neck comes to within 6 cm of the face, so less than that is still the chin.
    return min(step for step, y in front.items() if y > face - 0.05) * 0.01


arguments = sys.argv[sys.argv.index("--") + 1:]
{"make": make, "make_board": make_board, "measure": measure, "parts": parts, "skins": skins, "clothes": clothes}[arguments[0]](*arguments[1:])
