import json
import math
import os
import time
import traceback

import bmesh
import bpy
from mathutils import Matrix, Vector


START = time.time()
SOURCE_GLB = r"C:\Users\baral\Downloads\bicycle.glb"
EXPORT_PATH = r"C:\Users\baral\Unity Game\Cycle_With_ADX_proper.glb"
RESULT_PATH = r"C:\Users\baral\Unity Game\cycle_glb_proper_export_result.json"
FONT_PATH = r"C:\Windows\Fonts\Caladea-Italic.ttf"


def world_bbox(obj):
    pts = [obj.matrix_world @ Vector(corner) for corner in obj.bound_box]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx, (mn + mx) * 0.5, mx - mn


def set_bsdf_input(bsdf, names, value):
    for name in names:
        if name in bsdf.inputs:
            bsdf.inputs[name].default_value = value
            return


result = {"ok": False}

try:
    if not os.path.exists(SOURCE_GLB):
        raise RuntimeError("Source bicycle.glb not found: " + SOURCE_GLB)

    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    bpy.ops.import_scene.gltf(filepath=SOURCE_GLB)

    top_name = "pasted__pCylinder1_wheel_0"
    top = bpy.data.objects.get(top_name)
    if top is None or top.type != "MESH":
        target_center = Vector((0.018519770354032516, 0.0, 0.053119074553251266))
        candidates = []
        for obj in bpy.context.scene.objects:
            if obj.type != "MESH":
                continue
            _, _, center, dims = world_bbox(obj)
            if dims.x > 0.02 and dims.y < 0.006 and dims.z < 0.006:
                score = (
                    (center - target_center).length
                    + abs(dims.x - 0.04134603589773178) * 2
                    + abs(dims.y - 0.0023060597013682127) * 5
                    + abs(dims.z - 0.0023060664534568787) * 5
                )
                candidates.append((score, obj.name, obj))
        if not candidates:
            raise RuntimeError("Could not locate top tube mesh")
        candidates.sort(key=lambda item: item[0])
        top = candidates[0][2]
        top_name = top.name

    target_x_min = 0.02340608462691307
    target_x_max = 0.03140793740749359
    target_arc_span = 0.0011654995614662766
    center_angle = -0.13546154857877013
    tube_center = Vector((0.018519770354032516, 2.3283064365386963e-10, 0.053119074553251266))
    radius = 0.0011530315387062728
    surface_offset = 4.0356103854719554e-05
    surface_r = radius + surface_offset

    bpy.ops.object.text_add(location=(0, 0, 0))
    text = bpy.context.object
    text.name = "ADX_Font_Source_Temp"
    text.data.body = "ADX"
    text.data.align_x = "LEFT"
    text.data.align_y = "TOP_BASELINE"
    text.data.size = 1.0
    if os.path.exists(FONT_PATH):
        text.data.font = bpy.data.fonts.load(FONT_PATH)

    bpy.ops.object.convert(target="MESH")
    adx = bpy.context.object
    adx.name = "ADX_Attached_Text"

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.quads_convert_to_tris(quad_method="BEAUTY", ngon_method="BEAUTY")
    for _ in range(4):
        bpy.ops.mesh.subdivide(number_cuts=1, smoothness=0.0)
    bpy.ops.object.mode_set(mode="OBJECT")

    world_vertices = [adx.matrix_world @ vert.co for vert in adx.data.vertices]
    sminx = min(v.x for v in world_vertices)
    smaxx = max(v.x for v in world_vertices)
    sminy = min(v.y for v in world_vertices)
    smaxy = max(v.y for v in world_vertices)
    sx = max(smaxx - sminx, 1e-9)
    sy = max(smaxy - sminy, 1e-9)
    syc = (sminy + smaxy) * 0.5

    adx.matrix_world = Matrix.Identity(4)
    for vert, wp in zip(adx.data.vertices, world_vertices):
        nx = (wp.x - sminx) / sx
        ny = (wp.y - syc) / sy
        x = target_x_min + nx * (target_x_max - target_x_min)
        arc = ny * target_arc_span
        angle = center_angle + arc / radius
        vert.co = (
            x,
            tube_center.y + surface_r * math.sin(angle),
            tube_center.z + surface_r * math.cos(angle),
        )
    adx.data.update()

    adx_mat = bpy.data.materials.new("ADX_Clean_Chrome")
    adx_mat.use_nodes = True
    bsdf = adx_mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        set_bsdf_input(bsdf, ["Base Color"], (0.92, 0.86, 0.72, 1.0))
        set_bsdf_input(bsdf, ["Metallic"], 0.25)
        set_bsdf_input(bsdf, ["Roughness"], 0.28)
        set_bsdf_input(bsdf, ["Emission Color"], (0.25, 0.45, 0.9, 1.0))
        set_bsdf_input(bsdf, ["Emission Strength"], 0.08)
    adx.data.materials.append(adx_mat)

    bpy.context.view_layer.objects.active = adx
    bpy.ops.object.select_all(action="DESELECT")
    adx.select_set(True)
    bevel = adx.modifiers.new("ADX_tiny_highlight_bevel", "BEVEL")
    bevel.width = 0.000018
    bevel.segments = 1
    bevel.profile = 0.35
    normals = adx.modifiers.new("ADX_weighted_normals", "WEIGHTED_NORMAL")
    normals.keep_sharp = True
    for mod in list(adx.modifiers):
        try:
            bpy.ops.object.modifier_apply(modifier=mod.name)
        except Exception:
            pass

    depsgraph = bpy.context.evaluated_depsgraph_get()

    top_eval = top.evaluated_get(depsgraph)
    top_mesh = bpy.data.meshes.new_from_object(top_eval, depsgraph=depsgraph)
    top_mesh.transform(top.matrix_world)
    for material in top.data.materials:
        if material:
            top_mesh.materials.append(material)

    adx_eval = adx.evaluated_get(depsgraph)
    adx_mesh = bpy.data.meshes.new_from_object(adx_eval, depsgraph=depsgraph)
    adx_mesh.transform(adx.matrix_world)
    material_offset = len(top_mesh.materials)
    for material in adx.data.materials:
        if material:
            top_mesh.materials.append(material)

    bm = bmesh.new()
    bm.from_mesh(top_mesh)
    bm_adx = bmesh.new()
    bm_adx.from_mesh(adx_mesh)
    vert_map = {}
    for old_vert in bm_adx.verts:
        vert_map[old_vert] = bm.verts.new(old_vert.co)
    bm.verts.ensure_lookup_table()
    for old_face in bm_adx.faces:
        new_face = bm.faces.new([vert_map[v] for v in old_face.verts])
        new_face.material_index = old_face.material_index + material_offset
    bm.to_mesh(top_mesh)
    bm.free()
    bm_adx.free()
    top_mesh.update()
    bpy.data.meshes.remove(adx_mesh)

    joined_top = bpy.data.objects.new("TopTube_With_ADX", top_mesh)
    bpy.context.scene.collection.objects.link(joined_top)

    bpy.data.objects.remove(top, do_unlink=True)
    bpy.data.objects.remove(adx, do_unlink=True)

    mesh_objects = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    bpy.ops.export_scene.gltf(filepath=EXPORT_PATH, export_format="GLB")

    _, _, _, top_dims = world_bbox(joined_top)
    result = {
        "ok": True,
        "source_glb": SOURCE_GLB,
        "export_path": EXPORT_PATH,
        "exists": os.path.exists(EXPORT_PATH),
        "size_bytes": os.path.getsize(EXPORT_PATH) if os.path.exists(EXPORT_PATH) else 0,
        "top_tube_original_name": top_name,
        "joined_object": joined_top.name,
        "scene_mesh_count": len(mesh_objects),
        "scene_empty_count": sum(1 for obj in bpy.context.scene.objects if obj.type == "EMPTY"),
        "joined_top_vertices": len(joined_top.data.vertices),
        "joined_top_polygons": len(joined_top.data.polygons),
        "joined_top_bbox_dims": list(top_dims),
        "elapsed_seconds": round(time.time() - START, 3),
    }
except Exception as exc:
    result = {
        "ok": False,
        "error": str(exc),
        "traceback": traceback.format_exc(),
        "elapsed_seconds": round(time.time() - START, 3),
    }

with open(RESULT_PATH, "w", encoding="utf-8") as handle:
    json.dump(result, handle, indent=2, ensure_ascii=True)

