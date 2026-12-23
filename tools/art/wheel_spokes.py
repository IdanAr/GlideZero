"""Adds the spokes Meshy left out of the lit wheel, in the colour of its own tubes.

tools/art/blender.sh -P tools/art/wheel_spokes.py -- <Meshy's model> art/source/prop-lit-wheel/raw.glb
"""
import math
import sys

import bpy
import numpy as np

SPOKES = 8
WIDTH = 0.022  # of the model's height


def main(source, target):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=source)
    model = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    mesh = model.data
    image = next(n.image for n in mesh.materials[0].node_tree.nodes if n.type == "TEX_IMAGE" and n.image)
    pixels = np.array(image.pixels[:]).reshape(image.size[1], image.size[0], 4)

    uv = np.array([loop.uv[:] for loop in mesh.uv_layers.active.data])
    column = np.clip((uv[:, 0] % 1 * image.size[0]).astype(int), 0, image.size[0] - 1)
    row = np.clip((uv[:, 1] % 1 * image.size[1]).astype(int), 0, image.size[1] - 1)
    paint = pixels[row, column, :3]
    at = np.array([(model.matrix_world @ mesh.vertices[loop.vertex_index].co)[:] for loop in mesh.loops])

    pink = (paint[:, 0] > 0.8) & (paint[:, 1] < 0.35) & (paint[:, 2] > 0.5)
    rim = at[pink]
    low, high = rim.min(axis=0), rim.max(axis=0)
    centre = (low + high) / 2
    radius = (high[0] - low[0] + high[2] - low[2]) / 4
    cyan = np.flatnonzero((paint[:, 0] < 0.25) & (paint[:, 1] > 0.8) & (paint[:, 2] > 0.85))
    print("WHEEL centre", centre, "radius", radius, "pink", pink.sum(), "cyan", len(cyan))

    size = WIDTH * (at[:, 2].max() - at[:, 2].min())
    made = [model]
    for i in range(SPOKES):
        angle = math.tau * i / SPOKES
        reach = radius * 0.97
        bpy.ops.mesh.primitive_cube_add(size=1)
        spoke = bpy.context.object
        spoke.scale = (reach, size, size)
        spoke.rotation_euler = (0, angle, 0)
        spoke.location = (centre[0] + math.cos(angle) * reach / 2, centre[1], centre[2] - math.sin(angle) * reach / 2)
        spoke.data.materials.append(mesh.materials[0])
        spoke.data.uv_layers.active.name = mesh.uv_layers.active.name
        for loop in spoke.data.uv_layers.active.data:
            loop.uv = uv[cyan[len(cyan) // 2]]
        made.append(spoke)
    bpy.ops.object.select_all(action="DESELECT")
    for item in made:
        item.select_set(True)
    bpy.context.view_layer.objects.active = model
    bpy.ops.object.join()
    bpy.ops.export_scene.gltf(filepath=target, export_format="GLB")


main(*sys.argv[sys.argv.index("--") + 1:])
