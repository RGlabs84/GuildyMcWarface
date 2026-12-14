"""ASSET-010 Weapon Rack v2: export the approved rack (round-3 heavy-wear shape, final-look texture B) to FBX, checked by a round trip.

    blender -b --factory-startup --python-exit-code 1 -P op_export_rack.py -- <ABSOLUTE out dir>

Only after the owner approved the final look (art step 4, 2026-12-13: texture B, "grimed and stained"). Same settings as
op_export.py (metres, -Z forward, Y up, transform baked, materials by NAME, no embedded textures). The rack has its OWN
materials, so the tents and the cache keep the kit's: OP_Timber -> OP_RackTimber, OP_TimberEnd -> OP_RackEnd, OP_Rope ->
OP_RackRope, OP_Iron -> OP_RackIron, on art/textures/rack_t23/op_rack*_d/_n/_m.png. Writes OP_WeaponRack.fbx, the four
texture sets copied beside it under textures/, slots.json (the slot markers, Unity frame, from the approved take), export.json.
"""
import json
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import op_common as oc  # noqa: E402
import op_assets_rack_v2 as R2  # noqa: E402
import op_assets_rack as R  # noqa: E402

ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TREATMENT = 23                                                # the owner's pick on the final-look page
SHAPE = [t for t in R2.TAKES3 if t[3] == 37][0]              # the owner's pick on round 3
RENAME = {"OP_Timber": "OP_RackTimber", "OP_TimberEnd": "OP_RackEnd", "OP_Rope": "OP_RackRope", "OP_Iron": "OP_RackIron"}
TEXSTEM = {"OP_RackTimber": "op_racktimber", "OP_RackEnd": "op_rackend", "OP_RackRope": "op_rackrope", "OP_RackIron": "op_rackiron"}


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
    os.makedirs(os.path.join(out, "textures"), exist_ok=True)
    oc.new_scene()
    kit = oc.Kit("OP_WeaponRack", SHAPE[3])
    slots = SHAPE[2](kit)
    objs, st = kit.finish()
    for o in objs:
        slot = o.data.materials[0].name if o.data.materials else ""
        new = RENAME.get(slot.split(".")[0])
        assert new, f"{o.name}: unexpected material {slot}"
        o.data.materials[0].name = new
        o.name = o.data.name = o.name.replace(slot.split(".")[0], new)
    # Triangles, not n-gons: a chipped end cap is a slightly non-flat 8-gon, and Unity triangulated some of those into fewer
    # triangles than Blender (the first bake, 2026-12-13: 2,226 of 2,238). Exporting Blender's own triangles makes the two agree.
    import bmesh
    for o in objs:
        bm = bmesh.new(); bm.from_mesh(o.data)
        bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY', ngon_method='BEAUTY')
        bm.to_mesh(o.data); bm.free(); o.data.update()
    tris0, lo0, hi0 = measure(objs)
    names0 = sorted(o.name for o in objs)
    for o in bpy.context.scene.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]
    path = os.path.join(out, "OP_WeaponRack.fbx")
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
    drift = max(max(abs(a - b) for a, b in zip(lo0, lo1)), max(abs(a - b) for a, b in zip(hi0, hi1)))
    uv_ok = all(len(o.data.uv_layers) == 1 for o in back)
    ok = tris1 == tris0 and names1 == names0 and drift <= 0.002 and uv_ok and sorted(mats) == sorted(RENAME.values())
    src = os.path.join(ART, "textures", f"rack_t{TREATMENT}")
    tex = []
    for stem in TEXSTEM.values():
        for tag in ("d", "n", "m"):
            f = f"{stem}_{tag}.png"
            shutil.copyfile(os.path.join(src, f), os.path.join(out, "textures", f))
            tex.append({"file": f, "bytes": os.path.getsize(os.path.join(out, "textures", f))})
    slot_rows = [{"name": f"slot:{kind}:{i}", "kind": kind, "pos_unity": R.unity(pos), "axis_unity": R.unity(Vector(axis)), "out_unity": R.unity(Vector(o))}
                 for i, (n, kind, pos, axis, o) in enumerate(slots)]
    json.dump(slot_rows, open(os.path.join(out, "slots.json"), "w"), indent=1)
    size = [round(hi1[i] - lo1[i], 3) for i in range(3)]
    rep = {"file": os.path.basename(path), "bytes": os.path.getsize(path), "tris": tris1, "tris_built": tris0, "objects": len(back),
           "materials": mats, "size_blender_xyz": size, "bounds_drift_m": round(drift, 5), "one_uv": uv_ok, "names_match": names1 == names0,
           "treatment": TREATMENT, "textures": tex, "slots": len(slot_rows), "ok": ok}
    json.dump(rep, open(os.path.join(out, "export.json"), "w"), indent=1)
    print(f"OP_FBX OP_WeaponRack ok={ok} tris={tris1}/{tris0} objects={len(back)} materials={mats} size={size} drift={drift:.5f} slots={len(slot_rows)} textures={len(tex)}")
    print("OP_DONE" if ok else "OP_FAILED")
    if not ok:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
