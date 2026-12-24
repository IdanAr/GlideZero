"""Turns art/source/<id>/raw.glb into a game model: tools/art/run.sh clean <id>

Joined, scaled, placed on its pivot and cut down to its budget in art/manifest.json,
it goes to the game's Art folder as <id>.fbx with one texture, <id>.png.
"""
import math
import os
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import manifest  # noqa: E402

FOLDERS = {"rider": "Riders", "outfit": "Riders", "board": "Boards", "prop": "Props"}
MERGE_METRES = 0.0001
HARD_EDGE_DEGREES = 40


def main(root, asset_id):
    item = manifest.entry(root, asset_id)
    if item["kind"] not in FOLDERS:
        raise SystemExit(f"{asset_id}: a {item['kind']} is not a model")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(root / "art/source" / asset_id / "raw.glb"))
    model = join(asset_id)
    before = triangles(model)

    place(model, item)
    tidy(model)
    reduce(model, item["triangles"])
    # Losing triangles can shave the outermost points, so it is measured again.
    place(model, item)
    smooth(model)

    folder = root / "game/Assets/GlideZero/Art" / FOLDERS[item["kind"]]
    folder.mkdir(parents=True, exist_ok=True)
    was, now = save_texture(model, asset_id, item["texturePixels"], folder / f"{asset_id}.png", item.get("lift", 1))
    export(model, folder / f"{asset_id}.fbx")

    size = " x ".join(f"{d:.2f}" for d in model.dimensions)
    print(f"{asset_id}: {before} -> {triangles(model)} triangles (budget {item['triangles']}), "
          f"texture {was} -> {now} px, {size} m")


def join(name):
    """One mesh object at the origin, with every part's transform applied."""
    parts = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not parts:
        raise SystemExit(f"{name}: the raw file has no mesh")
    for part in parts:
        world = part.matrix_world.copy()
        part.data = part.data.copy()
        part.parent = None
        part.matrix_world = Matrix()
        part.modifiers.clear()
        part.data.transform(world)
        if world.determinant() < 0:
            part.data.flip_normals()
    with bpy.context.temp_override(active_object=parts[0], object=parts[0], selected_editable_objects=parts):
        bpy.ops.object.join()
    model = parts[0]
    model.name = model.data.name = name
    for other in [o for o in bpy.data.objects if o != model]:
        bpy.data.objects.remove(other)
    return model


def triangles(model):
    model.data.calc_loop_triangles()
    return len(model.data.loop_triangles)


def bounds(model):
    points = [v.co for v in model.data.vertices]
    return (Vector(min(p[i] for p in points) for i in range(3)),
            Vector(max(p[i] for p in points) for i in range(3)))


def place(model, item):
    """Scales to the size asked for and moves the pivot to the origin."""
    low, high = bounds(model)
    size = high - low
    if item["kind"] == "board":
        # The nose points along Y, whichever way the board was made.
        if size.x > size.y:
            model.data.transform(Matrix.Rotation(math.radians(90), 4, "Z"))
            low, high = bounds(model)
            size = high - low
        scale = item["lengthMetres"] / size.y
        # A board drawn too narrow or too deep can be given its own width and thickness.
        model.data.transform(Matrix.Diagonal((
            item["widthMetres"] / size.x if "widthMetres" in item else scale,
            scale,
            item["thicknessMetres"] / size.z if "thicknessMetres" in item else scale,
            1)))
    else:
        model.data.transform(Matrix.Scale(item["heightMetres"] / size.z, 4))
    low, high = bounds(model)
    centre = (low + high) / 2
    base = deck_height(model, centre, high) if item["kind"] == "board" else low.z
    model.data.transform(Matrix.Translation((-centre.x, -centre.y, -base)))
    model.data.update()


def deck_height(model, centre, high):
    """The top surface at the middle of a board: its nose and fins may stand higher."""
    model.data.update()
    bpy.context.view_layer.update()
    hit, point, _, _ = model.ray_cast(Vector((centre.x, centre.y, high.z + 1)), Vector((0, 0, -1)))
    return point.z if hit else high.z


def tidy(model):
    """Merges doubled points and removes what no face uses."""
    mesh = bmesh.new()
    mesh.from_mesh(model.data)
    bmesh.ops.remove_doubles(mesh, verts=mesh.verts, dist=MERGE_METRES)
    bmesh.ops.dissolve_degenerate(mesh, edges=mesh.edges, dist=MERGE_METRES / 10)
    drop_loose(mesh)
    bmesh.ops.triangulate(mesh, faces=mesh.faces)
    mesh.to_mesh(model.data)
    mesh.free()


def drop_loose(mesh):
    bmesh.ops.delete(mesh, geom=[v for v in mesh.verts if not v.link_faces], context="VERTS")
    bmesh.ops.delete(mesh, geom=[e for e in mesh.edges if not e.link_faces], context="EDGES")


def reduce(model, budget):
    """Cuts triangles only when over budget. The modifier can stop a little short, so it may repeat."""
    for _ in range(5):
        count = triangles(model)
        if count <= budget:
            return
        modifier = model.modifiers.new("Reduce", "DECIMATE")
        modifier.ratio = budget / count * 0.995
        modifier.use_collapse_triangulate = True
        reduced = bpy.data.meshes.new_from_object(model.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        model.modifiers.clear()
        model.data = reduced
        reduced.name = model.name
        tidy(model)
    if triangles(model) > budget:
        raise SystemExit(f"{model.name}: can't get from {triangles(model)} triangles to {budget}")


def smooth(model):
    """Soft shading with hard edges only where the shape has them."""
    with bpy.context.temp_override(active_object=model, object=model, selected_objects=[model],
                                   selected_editable_objects=[model]):
        if model.data.has_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(HARD_EDGE_DEGREES))


def save_texture(model, name, limit, path, lift=1):
    """Leaves the model one material with one colour texture, no larger than the limit.

    A lift below 1 brightens a picture that came out too dark, its darkest parts the most.
    """
    used = {p.material_index for p in model.data.polygons}
    materials = [s.material for i, s in enumerate(model.material_slots) if i in used and s.material]
    images = list({image.name: image for image in map(colour_image, materials) if image}.values())
    if len(images) > 1 or (len(materials) > 1 and len({m.name for m in materials}) > 1):
        raise SystemExit(f"{name}: has {len(materials)} materials and {len(images)} textures; "
                         "it needs one of each")

    if images:
        image = images[0]
    else:
        image = bpy.data.images.new(name, 8, 8)
        image.generated_color = flat_colour(materials[0]) if materials else (1, 1, 1, 1)
    was = max(image.size)
    if was > limit:
        image.scale(*(max(1, round(side * limit / was)) for side in image.size))
    if lift != 1:
        pixels = np.array(image.pixels[:], dtype=np.float32).reshape(-1, 4)
        pixels[:, :3] **= lift
        image.pixels = pixels.ravel()
    image.filepath_raw = str(path)
    image.file_format = "PNG"
    image.save()

    model.data.materials.clear()
    model.data.materials.append(bpy.data.materials.new(name))
    for polygon in model.data.polygons:
        polygon.material_index = 0
    return was, max(image.size)


def shader_of(material):
    nodes = material.node_tree.nodes if material.node_tree else []
    return next((n for n in nodes if n.type == "BSDF_PRINCIPLED"), None)


def colour_image(material):
    """The image that feeds the base colour, through any nodes in between."""
    shader = shader_of(material)
    waiting = [shader.inputs["Base Color"]] if shader else []
    while waiting:
        for link in waiting.pop().links:
            if link.from_node.type == "TEX_IMAGE" and link.from_node.image:
                return link.from_node.image
            waiting += list(link.from_node.inputs)
    return None


def flat_colour(material):
    shader = shader_of(material)
    return tuple(shader.inputs["Base Color"].default_value) if shader else (1, 1, 1, 1)


def export(model, path):
    """Writes one mesh without a skeleton."""
    for item in bpy.context.scene.objects:
        item.select_set(item == model)
    bpy.context.view_layer.objects.active = model
    # Unity's axes and metres are baked in, so the model arrives without a rotation or a scale.
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="OFF", add_leaf_bones=False,
                             bake_anim=False, path_mode="STRIP")


if __name__ == "__main__":
    main(Path(os.environ["ART_ROOT"]), sys.argv[sys.argv.index("--") + 1])
