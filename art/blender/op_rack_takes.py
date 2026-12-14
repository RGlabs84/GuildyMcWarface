"""ASSET-010 Weapon Rack v2, shape pass: three takes (A, B, C) of an EMPTY rack with its storage slots shown as ghosts.

    blender -b --factory-startup --python-exit-code 1 -P op_rack_takes.py -- <ABSOLUTE out dir>

Per take: one sheet of six views (flat slot colours from the front-left, front, side, back, top, then clay with a wire
cage; ghosts in teal = weapon slots, magenta = shield slots), each with a 1.8 m figure. Then one lineup of the three
takes beside v1. Measured numbers (triangles WITHOUT the ghosts, size, slots in the Unity frame) go to audit.json and
README.md. Deterministic: each take has a fixed seed (11, 23, 37, the studio's three).
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import op_common as oc  # noqa: E402
import op_assets_c as C  # noqa: E402
import op_assets_rack as R  # noqa: E402

BUDGET = 2500


def build_take(fn, seed):
    kit = oc.Kit("OP_WeaponRack", seed)
    slots = fn(kit)
    objs, st = kit.finish()
    g = oc.Kit("ZZ_Ghosts", 1)
    R.ghosts(g, slots)
    gobjs, gst = g.finish()
    return objs, st, slots, gobjs, gst


def bounds(*stats):
    lo = Vector((min(s["min"][i] for s in stats) for i in range(3)))
    hi = Vector((max(s["max"][i] for s in stats) for i in range(3)))
    return lo, hi


def sheet(tag, title, fn, seed, out):
    oc.new_scene()
    objs, st, slots, gobjs, gst = build_take(fn, seed)
    lo, hi = bounds(st, gst)
    oc.add_ground(z=0.0)
    fig = oc.Kit("Figure", 1)
    oc.figure(fig, at=(hi.x + 0.55, lo.y + 0.2, 0.0))
    fig.finish()
    flo = Vector((lo.x, lo.y, 0.0))
    fhi = Vector((hi.x + 0.9, hi.y, max(hi.z, 1.8)))
    nw = sum(1 for s in slots if s[1] == 'weapon')
    label = (f"Rack take {tag}  {st['size'][0]:.2f}x{st['size'][1]:.2f}x{st['size'][2]:.2f} m  "
             f"{st['tris']} tris  {nw}W+{len(slots) - nw}S")
    paths = []
    for v, az, el, note in (("a", -32, 16, ""), ("d", 0, 9, "  (front)"), ("s", -90, 10, "  (side)"),
                            ("b", 148, 20, "  (back)"), ("t", 0, 88, "  (top)")):
        oc.aim_camera(flo, fhi, az, el)
        oc.set_label(label + note)
        p = os.path.join(out, f"_{tag}_{v}.png")
        oc.render(p, 640, 640)
        paths.append(p)
    oc.clay_and_wire(objs, (hi - lo).length * 0.5)    # the rack only: ghosts keep their colours, no cage
    oc.aim_camera(flo, fhi, -32, 16)
    oc.set_label(label + "  (clay+wire)")
    p = os.path.join(out, f"_{tag}_c.png")
    oc.render(p, 640, 640)
    paths.append(p)
    sheet_path = os.path.join(out, f"preview_010_take{tag}.png")
    oc.compose(paths, sheet_path, 3)                  # compose deletes the single views itself
    return {
        "take": tag, "title": title, "seed": seed, "tris": st["tris"], "budget": BUDGET, "verts": st["verts"],
        "size": st["size"], "min": st["min"], "max": st["max"], "degenerate": st.get("degenerate", 0),
        "slots_materials": st["slots"], "objects": st["objects"],
        "item_slots": [{"name": n, "kind": kind, "pos_unity": R.unity(pos), "axis_unity": R.unity(Vector(axis)),
                        "out_unity": R.unity(Vector(o))} for n, kind, pos, axis, o in slots],
        "sheet": os.path.basename(sheet_path),
    }


def lineup(out):
    oc.new_scene()
    oc.add_ground()
    x = -4.2
    names = []
    for tag, title, fn, seed in [("v1", "v1 (approved 2026-12-06, weapons modelled in)", C.weapon_rack, 1010)] + R.TAKES:
        if tag == "v1":
            kit = oc.Kit("OP_WeaponRack_v1", seed)
            fn(kit)
            objs, _ = kit.finish()
            allobjs = objs
        else:
            objs, _, _, gobjs, _ = build_take(fn, seed)
            allobjs = objs + gobjs
        for ob in allobjs:
            ob.location.x += x
        names.append(tag)
        x += 2.8
    fig = oc.Kit("Figure", 1)
    oc.figure(fig, at=(x - 1.2, -0.3, 0))
    fig.finish()
    oc.aim_camera(Vector((-5.3, -0.8, 0)), Vector((x - 0.6, 0.8, 2.1)), -14, 10, aspect=1920 / 1080, margin=0.62)
    oc.set_label("v1 (approved 12-06), take A, take B, take C.  Teal = weapon slot, magenta = shield slot", aspect=1920 / 1080)
    oc.render(os.path.join(out, "lineup_010_takes.png"), 1920, 1080)


def main():
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    audit = [sheet(tag, title, fn, seed, out) for tag, title, fn, seed in R.TAKES]
    lineup(out)
    with open(os.path.join(out, "audit.json"), "w", encoding="utf-8") as f:
        json.dump(audit, f, indent=1)
    lines = ["# ASSET-010 Weapon Rack v2: shape pass, three takes", "",
             "Measured by `art/blender/op_rack_takes.py` (Blender 5.3, EEVEE). Triangles exclude the ghost items.", "",
             "| Take | Title | Tris (budget) | Size x/depth/height m | Slots | Degenerate faces |", "|---|---|---|---|---|---|"]
    for a in audit:
        nw = sum(1 for s in a["item_slots"] if s["kind"] == "weapon")
        lines.append(f"| {a['take']} | {a['title']} | {a['tris']} ({a['budget']}) | {a['size'][0]:.2f} / {a['size'][1]:.2f} / {a['size'][2]:.2f} | "
                     f"{len(a['item_slots'])} ({nw} weapon, {len(a['item_slots']) - nw} shield) | {a['degenerate']} |")
    lines += ["", "Material slots (all takes): " + ", ".join(sorted({m for a in audit for m in a["slots_materials"]})),
              "", "Slots in the Unity frame (x, y up, z; front is -z) are in audit.json."]
    with open(os.path.join(out, "README.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    for a in audit:
        print(f"OP_STAT take {a['take']}: {a['tris']} tris, size {a['size']}, {len(a['item_slots'])} slots, degenerate {a['degenerate']}")
    print("OP_DONE")


if __name__ == "__main__":
    main()
