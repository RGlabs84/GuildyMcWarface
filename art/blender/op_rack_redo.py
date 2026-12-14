"""ASSET-010 Weapon Rack v2, shape pass round 2: the picked take C redrawn in hewn timber, three takes (seeds 11, 23, 37).

    blender -b --factory-startup --python-exit-code 1 -P op_rack_redo.py -- <ABSOLUTE out dir>

Same sheets as op_rack_takes.py (six views, a 1.8 m figure, ghosts: teal = weapon slot, magenta = shield slot), then a lineup of
the picked 1C beside the three new takes, and a close-up of each new take's timber. Numbers to audit.json and README.md.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from mathutils import Vector  # noqa: E402

import op_common as oc  # noqa: E402
import op_assets_rack as R  # noqa: E402
import op_assets_rack_v2 as R2  # noqa: E402
import op_rack_takes as T  # noqa: E402


def close(tag, fn, seed, out):
    oc.new_scene()
    objs, st, slots, gobjs, gst = T.build_take(fn, seed)
    oc.add_ground(z=0.0)
    for ob in gobjs:
        ob.hide_render = True                     # the timber alone
    oc.aim_camera(Vector((-1.05, -0.6, 0.9)), Vector((-0.2, 0.3, 1.75)), -35, 18)
    oc.set_label(f"Rack take {tag}  close: the frame's top, ridge rail and pegs (shape only, flat colours)")
    p = os.path.join(out, f"close_010_take{tag}.png")
    oc.render(p, 960, 960)
    return os.path.basename(p)


def lineup(out):
    oc.new_scene()
    oc.add_ground()
    x = -4.2
    for tag, fn, seed in [("1C", R.rack_c, 37)] + [(t, f, s) for t, _, f, s in R2.TAKES]:
        objs, _, _, gobjs, _ = T.build_take(fn, seed)
        for ob in objs + gobjs:
            ob.location.x += x
        x += 2.8
    fig = oc.Kit("Figure", 1)
    oc.figure(fig, at=(x - 1.2, -0.3, 0))
    fig.finish()
    oc.aim_camera(Vector((-5.3, -0.8, 0)), Vector((x - 0.6, 0.8, 2.1)), -14, 10, aspect=1920 / 1080, margin=0.62)
    oc.set_label("1C as picked; redo A2 squared, B2 split, C2 war-torn. Teal weapon, magenta shield", aspect=1920 / 1080)
    oc.render(os.path.join(out, "lineup_010_redo.png"), 1920, 1080)


def main():
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    audit = []
    for tag, title, fn, seed in R2.TAKES:
        a = T.sheet(tag, title, fn, seed, out)
        a["close"] = close(tag, fn, seed, out)
        audit.append(a)
    lineup(out)
    with open(os.path.join(out, "audit.json"), "w", encoding="utf-8") as f:
        json.dump(audit, f, indent=1)
    lines = ["# ASSET-010 Weapon Rack v2, round 2: take C in hewn timber", "",
             "Measured by `art/blender/op_rack_redo.py` (Blender 5.3, EEVEE). Triangles exclude the ghost items.", "",
             "| Take | Style | Tris (budget) | Size x/depth/height m | Slots | Degenerate faces |", "|---|---|---|---|---|---|"]
    for a in audit:
        nw = sum(1 for s in a["item_slots"] if s["kind"] == "weapon")
        lines.append(f"| {a['take']} | {a['title']} | {a['tris']} ({a['budget']}) | {a['size'][0]:.2f} / {a['size'][1]:.2f} / {a['size'][2]:.2f} | "
                     f"{len(a['item_slots'])} ({nw} weapon, {len(a['item_slots']) - nw} shield) | {a['degenerate']} |")
    with open(os.path.join(out, "README.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    for a in audit:
        print(f"OP_STAT take {a['take']}: {a['tris']} tris, size {a['size']}, {len(a['item_slots'])} slots, degenerate {a['degenerate']}")
    print("OP_DONE")


if __name__ == "__main__":
    main()
