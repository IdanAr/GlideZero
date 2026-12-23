"""Run inside Blender by the tests: makes a test model, or measures a finished one.

blender -b --factory-startup -P blender_probe.py -- make <out.glb>
blender -b --factory-startup -P blender_probe.py -- make_board <out.glb>
blender -b --factory-startup -P blender_probe.py -- measure <model.fbx> <out.json>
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


arguments = sys.argv[sys.argv.index("--") + 1:]
{"make": make, "make_board": make_board, "measure": measure}[arguments[0]](*arguments[1:])
