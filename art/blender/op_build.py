"""Outposts war-camp kit, shape pass: build, preview and measure.

    blender -b --factory-startup --python-exit-code 1 -P op_build.py -- <ABSOLUTE out dir> [ids or names | all] [lineup] [camp] [blend]

Per asset: one sheet of four views (flat slot colours from the front-left, straight front and back-right, then clay
with a wire cage), each with a 1.8 m figure, and its measured numbers in audit.json and README.md.
`lineup` renders all twelve together, `camp` an assembled outpost (the kit's "hut": misaligned edges show there),
`blend` saves the lineup scene. Deterministic: every asset has a fixed seed.

Back-face culling is ON in every preview material, so an inside-out face shows as a hole.
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import op_common as oc  # noqa: E402
import op_assets_a as A  # noqa: E402
import op_assets_b as B  # noqa: E402
import op_assets_c as C  # noqa: E402

NL = chr(10)

ASSETS = [
    ("001", "Standard", C.standard, 1001, 5000),
    ("002", "PalisadeWall", A.palisade_wall, 1002, 2500),
    ("003", "PalisadeGate", A.palisade_gate, 1003, 5000),
    ("004", "WatchPlatform", A.watch_platform, 1004, 6000),
    ("005", "SpikeBarricade", A.spike_barricade, 1005, 1800),
    ("006", "WarTent", B.war_tent, 1006, 5000),
    ("007", "CommandTent", B.command_tent, 1007, 8000),
    ("008", "Bedroll", B.bedroll, 1008, 1200),
    ("009", "SupplyCache", B.supply_cache, 1009, 3000),
    ("010", "WeaponRack", C.weapon_rack, 1010, 2500),
    ("011", "SignalBrazier", C.signal_brazier, 1011, 2500),
    ("012", "PennantLine", C.pennant_line, 1012, 800),
]
BY_ID = {a[0]: a for a in ASSETS}
KIT_BUDGET = 45000


def build(aid):
    _, name, fn, seed, _ = BY_ID[aid]
    kit = oc.Kit("OP_" + name, seed)
    fn(kit)
    return kit.finish()


def instance(aid, loc, rz=0.0):
    objs, st = build(aid)
    e = bpy.data.objects.new("inst_" + aid, None)
    e.location, e.rotation_euler = loc, (0, 0, rz)
    bpy.context.scene.collection.objects.link(e)
    for ob in objs:
        ob.parent = e
    return st


def views(aid, out):
    _, name, _, _, budget = BY_ID[aid]
    oc.new_scene()
    objs, st = build(aid)
    lo, hi = Vector(st["min"]), Vector(st["max"])
    hanging = lo.z < -0.05
    floor = lo.z - 2.2 if hanging else 0.0
    oc.add_ground(z=floor)
    fig = oc.Kit("Figure", 1)
    oc.figure(fig, at=(hi.x + 0.55, lo.y + 0.2, floor))
    fig.finish()
    flo = Vector((lo.x, lo.y, min(lo.z, floor)))
    fhi = Vector((hi.x + 0.9, hi.y, max(hi.z, floor + 1.8)))
    label = f"ASSET-{aid} {name}   {st['size'][0]:.2f} x {st['size'][1]:.2f} x {st['size'][2]:.2f} m (x, depth, height)   {st['tris']} tris"
    paths = []
    for tag, az, el, note in (("a", -32, 16, ""), ("d", 0, 9, "   (front)"), ("b", 148, 20, "   (back)")):
        oc.aim_camera(flo, fhi, az, el)
        oc.set_label(label + note)
        p = os.path.join(out, f"_{aid}_{tag}.png")
        oc.render(p, 640, 640)
        paths.append(p)
    if oc.MODE["textured"]:                                                   # a closer look at the surfaces
        c, half = (lo + hi) * 0.5, (hi - lo) * 0.24
        oc.aim_camera(c - half, c + half, -32, 14)
        oc.set_label(label + "   (close)")
    else:
        oc.clay_and_wire(objs, (hi - lo).length * 0.5)
        oc.aim_camera(flo, fhi, -32, 16)
        oc.set_label(label + "   (clay + wire)")
    p = os.path.join(out, f"_{aid}_c.png")
    oc.render(p, 640, 640)
    paths.append(p)
    oc.compose(paths, os.path.join(out, f"preview_{aid}_{name}.png"), 2)
    st.update({"id": aid, "name": name, "budget": budget})
    return st


def lineup(out, save_blend):
    oc.new_scene()
    oc.add_ground()
    rows = (("007", "006", "003", "004", "001"), ("002", "005", "009", "010", "011", "008", "012"))
    top = 1.8
    width = 0.0
    for r, ids in enumerate(rows):
        x = 0.0
        y = 9.0 if r == 0 else 0.0
        for aid in ids:
            objs, st = build(aid)
            lift = 2.6 if st["min"][2] < -0.05 else 0.0
            shift = Vector((x - st["min"][0], y - (st["min"][1] + st["max"][1]) * 0.5, lift))
            for ob in objs:
                ob.location += shift
            x += st["size"][0] + 1.0
            top = max(top, st["max"][2] + lift)
        width = max(width, x - 1.0)
    fig = oc.Kit("Figure", 1)
    oc.figure(fig, at=(width * 0.5, -2.6, 0))
    fig.finish()
    if save_blend:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "outposts_shapes.blend"))
    oc.aim_camera((0, -2.6, 0), (width, 12.0, top), -14, 20, aspect=16 / 9, margin=0.80)
    oc.set_label("Outposts kit, textured. Figure: 1.8 m." if oc.MODE["textured"] else
                 "Outposts kit, shape pass: one flat colour per material slot. Figure: 1.8 m.", aspect=16 / 9)
    oc.render(os.path.join(out, "lineup.png"), 1920, 1080)


def camp(out):
    """An outpost put together from the kit, to see how the pieces sit against each other."""
    oc.new_scene()
    oc.add_ground()
    for x in (-7, -5, -3, 3, 5, 7):
        instance("002", (x, 0, 0))
    instance("003", (0, 0, 0))
    instance("004", (5.4, 1.75, 0))
    instance("005", (-4.2, -3.4, 0), 0.12)
    instance("005", (4.6, -3.1, 0), -0.10)
    instance("001", (0, 7.0, 0))
    instance("007", (0, 12.5, 0))
    instance("006", (-6.8, 6.2, 0), math.radians(90))
    instance("006", (6.8, 7.0, 0), math.radians(-90))
    instance("008", (-7.4, 6.2, 0), math.radians(90))
    instance("009", (4.0, 3.6, 0), 0.5)
    instance("010", (-3.4, 3.3, 0), 0.25)
    instance("011", (-2.0, 2.4, 0))
    instance("011", (2.0, 2.4, 0))
    instance("012", (0, 2.4, 2.72))
    fig = oc.Kit("Figure", 1)
    oc.figure(fig, at=(0.9, 4.6, 0))
    oc.figure(fig, at=(-1.4, -2.2, 0))
    fig.finish()
    oc.aim_camera((-8, -4.5, 0), (8, 15, 6.2), -30, 24, aspect=16 / 9, margin=0.72)
    oc.set_label("An outpost assembled from the twelve pieces (" + ("textured" if oc.MODE["textured"] else "shape pass") + "). Figures: 1.8 m.",
                 aspect=16 / 9)
    oc.render(os.path.join(out, "camp.png"), 1920, 1080)
    oc.aim_camera((-8, -1.5, 0), (-1.5, 1.5, 3.7), -8, 8, aspect=16 / 9, margin=0.62)
    oc.set_label("Edge contract: three wall modules and the gate post, from outside.", aspect=16 / 9)
    oc.render(os.path.join(out, "camp_wall_join.png"), 1280, 720)


def fit_section(fit, audit):
    """The tents' fit test (op_fit.py), as a README section. Says so when it was run on an older build of a tent."""
    lines = ["", "## The two tents: beds, storage and players (measured by `op_fit.py`)", "",
             "The game lets a player sleep in a bed only with a roof straight above its sleep point and at least 14 of 17 fixed",
             "rays blocked (`Bed.CheckExposure`, `Cover.GetCoverForPoint`, 1.0.32). The rays keep to the world's axes, so each",
             "bed was tested with the tent turned through 24 headings; the number below is the worst heading.", ""]
    for r in fit:
        st = audit.get(r["asset"], {})
        stale = "" if list(st.get("size", [])) == list(r["size"]) else "  **STALE: run on a different build of this tent; run run-fit.ps1 again.**"
        ok = r["failed"] == 0
        lines.append(f"**ASSET-{r['asset']} {r['name']}: {'PASS' if ok else 'FAIL'}**, {r['checks'] - r['failed']} pass of {r['checks']} checks.{stale}")
        for e in r["items"]:
            s = f"- {e['what']}, {e['size'][0]:.2f} x {e['size'][1]:.2f} x {e['size'][2]:.2f} m: {'fits' if e['free'] and e['roofed'] else 'DOES NOT FIT'}"
            if "sleep_ok" in e:
                s += f"; sleep rule {'met' if e['sleep_ok'] else 'NOT met'}, {e['worst_rays_blocked']} of 17 rays blocked at the worst heading"
            lines.append(s)
        free = sum(1 for p in r["players"] if p["free"] and p["roofed"])
        lines.append(f"- standing players (stand-in 0.7 m wide, 1.9 m tall): {free} of {len(r['players'])} placed stand clear")
        lines.append(f"- walking in through the door: {'clear' if r['walk_in']['ok'] else 'BLOCKED'} over {r['walk_in']['steps']} steps")
        lines.append(f"- nothing placed overlaps anything else: {'yes' if not r['clashes'] else 'NO: ' + str(r['clashes'])}")
        b = r["bed_floor"]
        lines.append(f"- floor where a bed's sleep point meets the rule: {b['bed_area_m2']} of {b['roofed_area_m2']} m2 under the roof")
        lines.append("")
    lines += ["**NOT ASSESSED by this test:** the rays were cast against the model; in the game they hit colliders, which do not",
              "exist yet and must be built to match the canvas. Flat ground with nothing around. The bedroll and supply cache are",
              "the kit's own, by measured size; the large chest (0.8 x 1.5 x 0.8 m) and the player are generous stand-ins, because",
              "vanilla piece and player sizes were not read from game data. A bed also needs a fire in range, no enemies near and",
              "a dry player, which a tent does not decide.", ""]
    return chr(10).join(lines)


def tint_proof(out):
    """The standard three times, its cloth tinted by code: what a holder's colour does to the banner."""
    oc.new_scene()
    oc.add_ground()
    for i, tint in enumerate(((0.80, 0.14, 0.10), (0.16, 0.30, 0.62), (0.92, 0.88, 0.78))):
        oc.MODE["tint"] = tint
        instance("001", (i * 2.6, 0, 0))
        instance("012", (i * 2.6, -1.2, 1.9), 0.0)
    oc.MODE["tint"] = (0.85, 0.62, 0.18)
    oc.aim_camera((-1.2, -1.4, 0), (6.4, 0.8, 6.1), -18, 10, aspect=1.0, margin=0.86)
    oc.set_label("The banner and pennants take the holder's colour (red, blue, undyed).")
    oc.render(os.path.join(out, "tint_proof.png"), 1100, 1100)


def colour_proof(out):
    """Tent canvas tinted by code: the default, two guild colours and undyed, each with a standard in the same colour."""
    oc.new_scene()
    oc.add_ground()
    colours = (("default oxblood", oc.OXBLOOD, (0.85, 0.62, 0.18)), ("a blue guild", (0.045, 0.11, 0.30), (0.16, 0.30, 0.62)),
               ("a green guild", (0.035, 0.14, 0.05), (0.14, 0.42, 0.16)), ("undyed", (0.62, 0.58, 0.50), (0.92, 0.88, 0.78)))
    for i, (_, canvas, cloth) in enumerate(colours):
        oc.MODE["canvas"], oc.MODE["tint"] = canvas, cloth
        instance("006", (i * 6.4, 0, 0))
        instance("001", (i * 6.4 + 2.9, -2.9, 0))
    oc.MODE["canvas"], oc.MODE["tint"] = oc.OXBLOOD, (0.85, 0.62, 0.18)
    oc.aim_camera((-2.6, -3.6, 0), (22.0, 2.8, 6.1), -10, 14, aspect=16 / 9, margin=0.60)
    oc.set_label("Tent canvas takes a colour from code: " + ", ".join(c[0] for c in colours) + ".", aspect=16 / 9)
    oc.render(os.path.join(out, "colour_proof.png"), 1920, 1080)


def texture_section(tex):
    lines = ["", "## Textures (written by `op_textures.py`, measured from the files)", "",
             "| Texture | Size | Tiles | Seam ratio | Mean albedo (sRGB) | Smoothness | Metallic | Unity tiling |",
             "|---|---|---|---|---|---|---|---|"]
    tiling = {v[0]: v[1] for v in oc.TEX.values()}
    n_tile = n_ok = 0
    for x in tex:
        if x["tiles"]:
            n_tile += 1
            n_ok += 1 if x["seam_ratio"] <= 1.0 else 0
        lines.append(f"| `{x['name']}_d/_n/_m.png` | {x['width']} x {x['height']} | {'yes' if x['tiles'] else 'no'} | "
                     f"{x['seam_ratio'] if x['tiles'] else 'n/a'} | {tuple(x['mean_albedo'])} | {x['smoothness'][0]} to {x['smoothness'][1]} | "
                     f"{x['metallic'][0]} to {x['metallic'][1]} | {tiling.get(x['name'], 1.0)} |")
    lines += ["", f"Seams: {n_ok} of {n_tile} tiling textures have a seam ratio at or under 1 (the step across the wrap edge is no bigger than",
              "the biggest step between neighbouring lines inside). `_m` holds metallic in R and smoothness in A; `_n` is linear.",
              "Unity tiling is what each material must repeat: the meshes carry 1 UV unit per metre.", ""]
    return NL.join(lines)


def write_readme(out, audit):
    rows, total, fails = [], 0, 0
    for aid in sorted(audit):
        st = audit[aid]
        ok = st["tris"] <= st["budget"] and st.get("degenerate", 0) == 0 and all(o["uv"] == 1 for o in st["objects"])
        fails += 0 if ok else 1
        total += st["tris"]
        rows.append(f"| ASSET-{aid} {st['name']} | {st['tris']:,} / {st['budget']:,} | "
                    f"{st['size'][0]:.2f} x {st['size'][1]:.2f} x {st['size'][2]:.2f} | {len(st['objects'])} | "
                    f"{', '.join(s.replace('OP_', '') for s in st['slots'])} | {st.get('degenerate', 0)} | {'PASS' if ok else 'FAIL'} |")
    n = len(audit)
    kit_ok = total <= KIT_BUDGET
    title = "final look (textured)" if oc.MODE["textured"] else "shape pass"
    final_note = (NL + "- How it looks in Valheim: these are Blender renders (EEVEE, Standard view transform, one sun and a fill). The game's"
                  + NL + "  shaders and light differ, and pale albedo with gloss glares white there. Not seen in Unity or in the game."
                  ) if oc.MODE["textured"] else ""
    text = f"""# Outposts {title}: measured audit

Written by `art/blender/op_build.py` from the meshes it built (Blender {bpy.app.version_string}). Nothing here is estimated.

**Verdict: {'PASS' if fails == 0 and kit_ok and n == len(ASSETS) else 'FAIL'}** for what was measured: {n - fails} pass of {n} assets built (of {len(ASSETS)} in the kit);
kit total {total:,} of {KIT_BUDGET:,} triangles.

| Asset | Triangles / budget | Size x, depth, height (m) | Objects | Material slots | Zero-area faces | |
|---|---|---|---|---|---|---|
{chr(10).join(rows)}

Checked per asset: triangle count against its card's budget, no zero-area faces, exactly one UV channel on every object.
Every object is named `OP_<Asset>[_<Part>]_<Slot>` and carries one material, one of the kit's nine shared slots.

**NOT ASSESSED:**
- Colliders: none exist yet. They are built in Unity when the pieces are wired, after the final look is approved.
- Texel density and UV overlap: UVs are box-projected at 1 UV unit per metre (tubes: round and along) and kept for
  texturing, but not measured.
- Inside-out faces: checked by eye only, in the previews (back-face culling is on, so one would show as a hole).
- Snap points and vanilla grid fit: not built; the wall and gate are modelled to the 2 m module.
- Anything in the game: nothing is exported, bundled or wired.{final_note}
"""
    tex_path = os.path.join(oc.MODE["tex_dir"], "textures.json") if oc.MODE["textured"] else ""
    if tex_path and os.path.exists(tex_path):
        text += texture_section(json.load(open(tex_path)))
    fit_path = os.path.join(out, "fit.json")
    if os.path.exists(fit_path):
        text += fit_section(json.load(open(fit_path)), audit)
    with open(os.path.join(out, "README.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    out = os.path.abspath(argv[0])
    os.makedirs(out, exist_ok=True)
    want = [a.lower() for a in argv[1:]] or ["all"]
    if "textured" in want:
        oc.MODE["textured"] = True
        oc.MODE["tex_dir"] = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "textures")
    audit_path = os.path.join(out, "audit.json")
    audit = json.load(open(audit_path)) if os.path.exists(audit_path) else {}
    for aid, name, _, _, budget in ASSETS:
        if not ("all" in want or aid in want or name.lower() in want):
            continue
        st = views(aid, out)
        audit[aid] = st
        print(f"OP_STAT {aid} {name} tris={st['tris']}/{budget} size={st['size']} degenerate={st.get('degenerate', 0)}")
    json.dump(audit, open(audit_path, "w"), indent=1, sort_keys=True)
    write_readme(out, audit)
    if "lineup" in want:
        lineup(out, "blend" in want)
    if "camp" in want:
        camp(out)
    if "tints" in want:
        tint_proof(out)
        colour_proof(out)
    print("OP_DONE")


if not os.environ.get("OP_NO_MAIN"):
    main()
