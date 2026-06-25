import json
import os
import traceback

import bpy


SOURCE_GLB = r"C:\Users\baral\Unity Game\Cycle_With_ADX_proper.glb"
EXPORT_GLB = r"C:\Users\baral\Unity Game\Cycle_With_ADX_proper_clean.glb"
RESULT_JSON = r"C:\Users\baral\Unity Game\cycle_glb_proper_clean_result.json"


result = {"ok": False}

try:
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    bpy.ops.import_scene.gltf(filepath=SOURCE_GLB)

    obj = bpy.data.objects.get("TopTube_With_ADX")
    if obj is None or obj.type != "MESH":
        raise RuntimeError("TopTube_With_ADX mesh not found")

    before = {
        "vertices": len(obj.data.vertices),
        "edges": len(obj.data.edges),
        "polygons": len(obj.data.polygons),
    }

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="DESELECT")
    bpy.ops.mesh.select_mode(type="VERT")
    bpy.ops.mesh.select_loose()
    bpy.ops.mesh.delete(type="VERT")
    bpy.ops.object.mode_set(mode="OBJECT")
    obj.data.update()

    after = {
        "vertices": len(obj.data.vertices),
        "edges": len(obj.data.edges),
        "polygons": len(obj.data.polygons),
    }

    bpy.ops.export_scene.gltf(filepath=EXPORT_GLB, export_format="GLB")

    result = {
        "ok": True,
        "source": SOURCE_GLB,
        "export_path": EXPORT_GLB,
        "exists": os.path.exists(EXPORT_GLB),
        "size_bytes": os.path.getsize(EXPORT_GLB) if os.path.exists(EXPORT_GLB) else 0,
        "object": obj.name,
        "before": before,
        "after": after,
        "removed_vertices": before["vertices"] - after["vertices"],
        "removed_edges": before["edges"] - after["edges"],
        "removed_polygons": before["polygons"] - after["polygons"],
    }
except Exception as exc:
    result = {"ok": False, "error": str(exc), "traceback": traceback.format_exc()}

with open(RESULT_JSON, "w", encoding="utf-8") as handle:
    json.dump(result, handle, indent=2, ensure_ascii=True)

