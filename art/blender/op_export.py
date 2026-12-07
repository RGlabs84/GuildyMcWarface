"""Outposts war-camp kit: export the approved models to FBX for Unity, and check each file by reading it back.

    blender -b --factory-startup --python-exit-code 1 -P op_export.py -- <ABSOLUTE out dir>

Only after the owner approved the final look (art-pipeline step 4; approved 2026-12-06). One FBX per asset, one mesh object
per material slot (and per part: the gate's leaves keep their hinge origins), materials by NAME, metres, Unity's axes
(kit settings: -Z forward, Y up, transform baked). Textures are not embedded: they are the PNGs in art/textures.

ROUND TRIP: every FBX is imported into an empty scene and measured again. Triangles, object count, object and material
names, and the bounding box must match the build (2 mm). This checks the FILE. How Unity reads it is a separate check.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
os.environ["OP_NO_MAIN"] = "1"

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import op_build as ob  # noqa: E402
import op_common as oc  # noqa: E402


def measure(objs):
    bpy.context.view_layer.update()
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            for i in range(3):
                lo[i], hi[i] = min(lo[i], w[i]), max(hi[i], w[i])
    return tris, lo, hi


def main():
    out = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    os.makedirs(out, exist_ok=True)
    oc.MODE["textured"] = True
    oc.MODE["tex_dir"] = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "textures")
    rows, failed = [], 0
    for aid, name, _, _, _ in ob.ASSETS:
        oc.new_scene()
        objs, st = ob.build(aid)
        tris0, lo0, hi0 = measure(objs)
        names0 = sorted(o.name for o in objs)
        origins0 = {o.name: tuple(round(c, 4) for c in o.location) for o in objs}
        for o in bpy.context.scene.objects:
            o.select_set(o in objs)
        bpy.context.view_layer.objects.active = objs[0]
        path = os.path.join(out, f"OP_{name}.fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, global_scale=1.0, apply_unit_scale=True,
                                 apply_scale_options='FBX_SCALE_NONE', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                                 object_types={'MESH'}, mesh_smooth_type='OFF', add_leaf_bones=False, use_mesh_modifiers=True,
                                 path_mode='STRIP', embed_textures=False)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=path)
        back = [o for o in bpy.context.scene.objects if o.type == 'MESH']
        tris1, lo1, hi1 = measure(back)
        names1 = sorted(o.name for o in back)
        mats = sorted({m.name for o in back for m in o.data.materials if m})
        origins1 = {o.name: tuple(round(c, 4) for c in o.matrix_world.translation) for o in back}
        drift = max(max(abs(a - b) for a, b in zip(lo0, lo1)), max(abs(a - b) for a, b in zip(hi0, hi1)))
        origin_drift = max((max(abs(a - b) for a, b in zip(origins0[n], origins1.get(n, (9, 9, 9)))) for n in names0), default=0.0)
        uv_ok = all(len(o.data.uv_layers) == 1 for o in back)
        ok = (tris1 == tris0 and names1 == names0 and drift <= 0.002 and origin_drift <= 0.002 and uv_ok
              and all(m in oc.SLOTS for m in mats))
        failed += 0 if ok else 1
        rows.append({"id": aid, "name": name, "file": os.path.basename(path), "bytes": os.path.getsize(path), "tris": tris1,
                     "tris_built": tris0, "objects": len(back), "materials": mats, "bounds_drift_m": round(drift, 5),
                     "origin_drift_m": round(origin_drift, 5), "one_uv": uv_ok, "names_match": names1 == names0, "ok": ok})
        print(f"OP_FBX {aid} {name} ok={ok} tris={tris1}/{tris0} objects={len(back)} drift={drift:.5f} origins={origin_drift:.5f} "
              f"names={names1 == names0} bytes={os.path.getsize(path)}")
    json.dump(rows, open(os.path.join(out, "export.json"), "w"), indent=1)
    n = len(rows)
    lines = ["# Outposts: FBX export, checked by reading each file back", "",
             f"Written by `art/blender/op_export.py` (Blender {bpy.app.version_string}) after the owner approved the final look (2026-12-06).", "",
             f"**Verdict: {'PASS' if failed == 0 else 'FAIL'}**, {n - failed} pass of {n} files: triangles, object and material names, one UV channel, bounding box",
             "and part origins all match the build after export and re-import (2 mm).", "",
             "| File | Size | Triangles | Objects | Materials | Bounds drift | Origin drift | |", "|---|---|---|---|---|---|---|---|"]
    for r in rows:
        lines.append(f"| `{r['file']}` | {r['bytes'] / 1024:.0f} KB | {r['tris']:,} | {r['objects']} | {', '.join(m.replace('OP_', '') for m in r['materials'])} | "
                     f"{r['bounds_drift_m'] * 1000:.2f} mm | {r['origin_drift_m'] * 1000:.2f} mm | {'PASS' if r['ok'] else 'FAIL'} |")
    lines += ["", "Settings: metres, -Z forward, Y up, transform baked into the vertices, normals from the file, no embedded textures.",
              "Each mesh object is named `OP_<Asset>[_<Part>]_<Slot>` and carries one material named after its slot. Assign Unity",
              "materials by NAME: Unity reorders slots. The textures are `art/textures/op_*_d/_n/_m.png` (see the final look's README",
              "for sizes and each material's tiling). `OP_Canvas`, `OP_ClothTint` and `OP_Banner` are tinted by code.", "",
              "**NOT ASSESSED:** the import into Unity (axis, scale, normals, material binding), colliders, snap points, the bundle,",
              "and anything in the game. Check the axis there with a render: the kit's own models needed a 180 degree turn about Y once.", ""]
    with open(os.path.join(out, "README.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines))
    print("OP_DONE" if failed == 0 else "OP_FAILED")
    if failed:
        raise SystemExit(1)


main()
