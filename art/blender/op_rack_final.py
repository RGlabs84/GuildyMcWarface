"""ASSET-010 Weapon Rack v2, art step 3 -> step 4: the approved round-3 heavy-wear shape, textured three ways (seeds 11, 23, 37).

    blender -b --factory-startup --python-exit-code 1 -P op_rack_final.py -- <ABSOLUTE out dir>

Textures from op_rack_textures.py (art/textures/rack_t<seed>/). Each sheet: three views in the neutral studio the kit's final
look was approved in, then three in an APPROXIMATION of the game's daylight (a warm low sun, a cool sky, a dark ground, AgX):
Blender, not Valheim's shaders; how it looks in the game is NOT ASSESSED until it is baked and run. Then a lineup in that
light: the approved shape in flat colours beside the three treatments.
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import op_common as oc  # noqa: E402
import op_assets_rack_v2 as R2  # noqa: E402
import op_rack_takes as T  # noqa: E402
import op_rack_textures as RT  # noqa: E402

ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SHAPE = [t for t in R2.TAKES3 if t[3] == 37][0]           # the picked shape: round 3, heavy wear
RACK_TEX = {"OP_Timber": ("op_racktimber", 1.0), "OP_TimberEnd": ("op_rackend", 1.0), "OP_Rope": ("op_rackrope", 1.0), "OP_Iron": ("op_rackiron", 1.0)}
KIT_TEX = dict(oc.TEX)


def textured(seed):
    oc._mats.clear()
    if seed is None:
        oc.MODE["textured"] = False
        oc.TEX.clear(); oc.TEX.update(KIT_TEX)
        return
    oc.MODE["textured"] = True
    oc.MODE["tex_dir"] = os.path.join(ART, "textures", f"rack_t{seed}")
    oc.TEX.clear(); oc.TEX.update(KIT_TEX); oc.TEX.update(RACK_TEX)


def build(seed):
    textured(seed)
    objs, st, slots, gobjs, gst = T.build_take(SHAPE[2], SHAPE[3])
    for ob in gobjs:
        ob.hide_render = True
    return objs, st


def game_light(ground):
    """Not the game: a warm sun low in the sky, a cool blue-grey sky, a dark earth ground, AgX."""
    sc = bpy.context.scene
    try:
        sc.view_settings.view_transform = 'AgX'
        sc.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        pass
    bg = sc.world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.42, 0.52, 0.66, 1)
    bg.inputs["Strength"].default_value = 0.55
    for ob in sc.objects:
        if ob.type == 'LIGHT' and ob.name == "key":
            ob.data.color = (1.0, 0.86, 0.68)
            ob.data.energy = 4.2
            ob.rotation_euler = (math.radians(62), math.radians(6), math.radians(40))
        elif ob.type == 'LIGHT' and ob.name == "fill":
            ob.data.color = (0.62, 0.72, 0.92)
            ob.data.energy = 0.6
    mat = ground.data.materials[0]
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.09, 0.08, 0.05, 1)
    mat.diffuse_color = (0.09, 0.08, 0.05, 1)


def views(seed, out):
    title = RT.TREATMENTS[seed]["title"]
    paths = []
    for light in ("studio", "game"):
        oc.new_scene()
        objs, st = build(seed)
        ground = oc.add_ground(z=0.0)
        if light == "game":
            game_light(ground)
        lo, hi = Vector(st["min"]), Vector(st["max"])
        flo, fhi = Vector((lo.x, lo.y, 0.0)), Vector((hi.x, hi.y, max(hi.z, 1.8)))
        where = "studio" if light == "studio" else "game-like daylight (approximation)"
        for tag, az, el, box in (("a", -32, 16, None), ("b", 148, 20, None), ("c", -35, 18, (Vector((-1.05, -0.6, 0.9)), Vector((-0.2, 0.3, 1.75))))):
            if box:
                oc.aim_camera(box[0], box[1], az, el)
            else:
                oc.aim_camera(flo, fhi, az, el)
            oc.set_label(f"Texture {'ABC'[[11, 23, 37].index(seed)]}: {title}   {where}{'   (close)' if box else ''}")
            p = os.path.join(out, f"_{seed}_{light}_{tag}.png")
            oc.render(p, 640, 640)
            paths.append(p)
    sheet = os.path.join(out, f"final_010_t{seed}.png")
    oc.compose(paths, sheet, 3)
    return {"treatment": seed, "title": title, "sheet": os.path.basename(sheet), "tris": st["tris"], "size": st["size"],
            "slots_materials": st["slots"], "textures": f"art/textures/rack_t{seed}/"}


def lineup(out):
    oc.new_scene()
    ground = oc.add_ground()
    game_light(ground)
    x = -4.2
    for seed in (None, 11, 23, 37):
        objs, _ = build(seed)
        for ob in objs:
            ob.location.x += x
        x += 2.8
    textured(None)
    fig = oc.Kit("Figure", 1)
    oc.figure(fig, at=(x - 1.2, -0.3, 0))
    fig.finish()
    oc.aim_camera(Vector((-5.3, -0.8, 0)), Vector((x - 0.6, 0.8, 2.1)), -14, 10, aspect=1920 / 1080, margin=0.62)
    oc.set_label("Approved shape (flat); textures A weathered, B grimed, C scorched. Game-like light", aspect=1920 / 1080)
    oc.render(os.path.join(out, "lineup_010_final.png"), 1920, 1080)


def main():
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    audit = [views(seed, out) for seed in (11, 23, 37)]
    lineup(out)
    json.dump(audit, open(os.path.join(out, "audit.json"), "w"), indent=1)
    for a in audit:
        print(f"OP_STAT texture {a['treatment']} {a['title']}: {a['tris']} tris, slots {a['slots_materials']}")
    print("OP_DONE")


if __name__ == "__main__":
    main()
