"""Run inside Blender by the tests: makes a test model, or measures a finished one.

blender -b --factory-startup -P blender_probe.py -- make <out.glb>
blender -b --factory-startup -P blender_probe.py -- make_board <out.glb>
blender -b --factory-startup -P blender_probe.py -- measure <model.fbx> <out.json>
blender -b --factory-startup -P blender_probe.py -- parts <model.fbx> <out.json>
blender -b --factory-startup -P blender_probe.py -- skins <rider.fbx> <out.json>
"""
import json
import math
import sys

import bpy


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
            hair=hair(item, weights))
    with open(out, "w") as f:
        json.dump(dict(rig=rig.name, bones=bones, meshes=meshes, chin=chin(), crown=max(m["high"][2] for m in meshes.values())), f)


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
{"make": make, "make_board": make_board, "measure": measure, "parts": parts, "skins": skins}[arguments[0]](*arguments[1:])
