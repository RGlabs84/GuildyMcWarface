"""Outposts war-camp kit: do the two tents hold beds, storage and players? A measured fit test.

    blender -b --factory-startup --python-exit-code 1 -P op_fit.py -- <ABSOLUTE out dir>

For each tent it builds the model, then:
  1. FIT: puts stand-ins inside (the kit's bedroll and supply cache by their measured sizes, a large-chest box, standing
     players) and checks that no tent geometry touches or sits inside any of them, and that each is under the roof.
  2. WALK IN: moves a player stand-in along a path from outside the door to the middle; every step must be free.
  3. SHELTER, the game's own rule for a bed (Bed.CheckExposure -> Cover.GetCoverForPoint, assembly_utils 1.0.32): from the
     bed's sleep point, 17 fixed WORLD-axis rays, each starting 0.5 x its own (un-normalised) vector away; a bed needs a
     roof straight above and at least 80 % of the rays blocked, i.e. 14 of 17. The rays do not turn with the piece, so
     the test turns the tent through 24 headings and reports the WORST.
  4. BED FLOOR: the same rule on a 0.25 m grid, to say how much of the floor takes a bed.

LIMITS, stated in the output: the rays are cast against the MODEL here; in the game they hit COLLIDERS, which do not
exist yet and must be built to match. Flat ground, nothing else around. Vanilla piece sizes were not read from game
data: the chest box and the player stand-in are deliberately generous.
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
os.environ["OP_NO_MAIN"] = "1"

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

import op_assets_b as B  # noqa: E402
import op_build as ob  # noqa: E402
import op_common as oc  # noqa: E402

V = Vector
# Cover.CreateCoverRays, Unity (x, y up, z) -> Blender (x, z, y up). Left un-normalised, as the game leaves them.
RAYS = [V((x, z, y)) for x, y, z in ((0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (-1, 0, -1), (1, 0, -1), (-1, 0, 1),
                                      (1, 0, 1), (-1, 1, 0), (1, 1, 0), (0, 1, 1), (0, 1, -1), (-1, 1, -1), (1, 1, -1), (-1, 1, 1),
                                      (1, 1, 1))]
NEED = 14
PLAYER_R, PLAYER_H = 0.35, 1.90          # stand-in: 0.7 m wide, 1.9 m tall
BEDROLL = (1.02, 2.20, 0.30)             # ASSET-008, measured
CACHE = (1.96, 1.44, 1.37)               # ASSET-009, measured
CHEST = (0.80, 1.50, 0.80)               # a large-chest box (x, y, z), generous
SLEEP_Z = 0.5


def mesh_data(objs):
    verts, polys = [], []
    for o in objs:
        base = len(verts)
        verts += [o.location + v.co for v in o.data.vertices]
        polys += [[base + i for i in p.vertices] for p in o.data.polygons]
    return verts, polys


class Tent:
    def __init__(self, aid):
        self.objs, self.stats = ob.build(aid)
        self.verts, polys = mesh_data(self.objs)
        self.bvh = BVHTree.FromPolygons(self.verts, polys)

    def box_free(self, lo, hi):
        lo, hi = V(lo), V(hi)
        c = [V((x, y, z)) for x in (lo.x, hi.x) for y in (lo.y, hi.y) for z in (lo.z, hi.z)]
        faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        if self.bvh.overlap(BVHTree.FromPolygons(c, faces)):
            return False
        return not any(lo.x < v.x < hi.x and lo.y < v.y < hi.y and lo.z < v.z < hi.z for v in self.verts)

    def roofed(self, p):
        return self.bvh.ray_cast(V(p), V((0, 0, 1)), 100.0)[0] is not None

    def player_free(self, x, y):
        return self.box_free((x - PLAYER_R, y - PLAYER_R, 0.06), (x + PLAYER_R, y + PLAYER_R, PLAYER_H))

    def cover(self, p, yaw):
        m = Matrix.Rotation(yaw, 3, 'Z')
        hits = 0
        for r in RAYS:
            d = m @ r
            if self.bvh.ray_cast(V(p) + d * 0.5, d.normalized(), 30.0)[0] is not None:
                hits += 1
        return hits

    def worst_cover(self, p):
        return min(self.cover(p, math.radians(15 * i)) for i in range(24))

    def bed_ok(self, p):
        return self.roofed(p) and self.worst_cover(p) >= NEED


def centred(cx, cy, size, z0=0.06):
    return (cx - size[0] / 2, cy - size[1] / 2, z0), (cx + size[0] / 2, cy + size[1] / 2, z0 + size[2])


def run(aid, name, items, players, path, floor):
    """items: (label, centre x, centre y, size, is_bed). floor: (x0, x1, y0, y1) to scan for bed positions."""
    t = Tent(aid)
    res = {"asset": aid, "name": name, "size": t.stats["size"], "items": [], "players": [], "checks": 0, "failed": 0}

    def check(ok):
        res["checks"] += 1
        res["failed"] += 0 if ok else 1
        return bool(ok)
    for label, cx, cy, size, is_bed in items:
        lo, hi = centred(cx, cy, size)
        e = {"what": label, "at": (cx, cy), "size": size, "free": check(t.box_free(lo, hi)),
             "roofed": check(t.roofed((cx, cy, size[2] + 0.1)))}
        if is_bed:
            p = (cx, cy, SLEEP_Z)
            e["worst_rays_blocked"] = t.worst_cover(p)
            e["sleep_ok"] = check(t.roofed(p) and e["worst_rays_blocked"] >= NEED)
        res["items"].append(e)
    for x, y in players:
        res["players"].append({"at": (x, y), "free": check(t.player_free(x, y)), "roofed": check(t.roofed((x, y, 1.0)))})
    rects = [(e["what"], cx - s[0] / 2, cy - s[1] / 2, cx + s[0] / 2, cy + s[1] / 2) for e, (_, cx, cy, s, _) in zip(res["items"], items)]
    rects += [(f"player {i + 1}", x - PLAYER_R, y - PLAYER_R, x + PLAYER_R, y + PLAYER_R) for i, (x, y) in enumerate(players)]
    clashes = [(a[0], b[0]) for i, a in enumerate(rects) for b in rects[i + 1:]
               if a[1] < b[3] and b[1] < a[3] and a[2] < b[4] and b[2] < a[4]]
    res["clashes"] = clashes
    check(not clashes)
    steps, blocked = 0, []
    for a, b in zip(path, path[1:]):
        n = max(1, int((V(b) - V(a)).length / 0.2))
        for i in range(n + 1):
            q = V(a).lerp(V(b), i / n)
            steps += 1
            if not t.player_free(q.x, q.y):
                blocked.append((round(q.x, 2), round(q.y, 2)))
    res["walk_in"] = {"steps": steps, "blocked": blocked, "ok": check(not blocked)}
    cells = ok_cells = 0
    x = floor[0]
    while x <= floor[1] + 1e-6:
        y = floor[2]
        while y <= floor[3] + 1e-6:
            if t.roofed((x, y, SLEEP_Z)):
                cells += 1
                ok_cells += 1 if t.worst_cover((x, y, SLEEP_Z)) >= NEED else 0
            y += 0.25
        x += 0.25
    res["bed_floor"] = {"roofed_cells": cells, "bed_cells": ok_cells, "cell_m": 0.25,
                        "bed_area_m2": round(ok_cells * 0.0625, 1), "roofed_area_m2": round(cells * 0.0625, 1)}
    return res, t


def furnished(aid, name, items, players, out):
    """A see-through picture: canvas as a wire cage, everything else solid, with the stand-ins inside."""
    oc.new_scene()
    oc.add_ground()
    objs, st = ob.build(aid)
    wire = oc._principled("ZZ_CanvasWire", (0.30, 0.05, 0.05), emission=True)
    for o in objs:
        if o.name.endswith("OP_Canvas"):
            o.data.materials.clear()
            o.data.materials.append(wire)
            mod = o.modifiers.new("wire", 'WIREFRAME')
            mod.thickness, mod.use_replace = 0.012, True
            o.visible_shadow = False
    props = oc.Kit("Fit", 7)
    for label, cx, cy, size, is_bed in items:
        if label.startswith("bedroll"):
            B.bedroll(_Moved(props, oc.place((cx, cy, 0.0), rz=math.radians(90) if size[0] > size[1] else 0.0)))
        elif label.startswith("supply cache"):
            B.supply_cache(_Moved(props, oc.place((cx + 0.1, cy, 0.0), rz=math.radians(90))))
        else:
            props.box((cx, cy, 0.06 + size[2] / 2), size, 'OP_Timber', bevel=0.02)
            props.box((cx, cy, 0.06 + size[2] * 0.62), (size[0] + 0.02, size[1] * 0.2, 0.06), 'OP_Iron', bevel=0.01)
    for x, y in players:
        oc.figure(props, at=(x, y, 0), rz=0.0)
    props.finish()
    lo, hi = V(st["min"]), V(st["max"])
    for tag, az, el in (("a", -28, 42), ("b", 152, 42)):
        oc.aim_camera(lo, hi, az, el, aspect=1.0, margin=1.0)
        oc.set_label(f"ASSET-{aid} {name}: beds, storage and 1.8 m players inside (canvas shown as wire)")
        oc.render(os.path.join(out, f"_fit_{aid}_{tag}.png"), 800, 800)
    oc.compose([os.path.join(out, f"_fit_{aid}_{t}.png") for t in ("a", "b")], os.path.join(out, f"fit_{aid}_{name}.png"), 2)


class _Moved:
    """Lets a kit builder draw into another kit at an offset (for dressing the furnished picture)."""

    def __init__(self, kit, xf):
        self._k, self._xf, self.rng = kit, xf, kit.rng

    def emit(self, bm, slot, xf=None, **kw):
        self._k.emit(bm, slot, xf=(self._xf @ xf) if xf is not None else self._xf, **kw)

    def __getattr__(self, name):
        fn = getattr(type(self._k), name)
        return lambda *a, **kw: fn(self, *a, **kw)


def layouts():
    wall_in = B.HALF - 0.14                     # inside face of the war tent's wall, clear of its posts
    bx = wall_in - BEDROLL[0] / 2
    war = dict(aid="006", name="WarTent",
               items=[("bedroll A", -bx, 0.90, BEDROLL, True), ("bedroll B", bx, 0.90, BEDROLL, True),
                      ("large chest (stand-in)", -(wall_in - CHEST[0] / 2), -1.15, CHEST, False)],
               players=[(0.0, -1.2), (0.0, -0.35), (0.0, 0.5)],
               path=[(0.0, -B.LH - 1.3), (0.0, -B.LH), (0.0, -1.2)],
               floor=(-B.HALF, B.HALF, -B.LH + 0.08, B.LH - 0.08))
    com = dict(aid="007", name="CommandTent",
               items=[("bedroll A", 2.36, 1.27, BEDROLL, True),
                      ("bedroll B", -1.75, -0.85, (BEDROLL[1], BEDROLL[0], BEDROLL[2]), True),
                      ("supply cache", -2.10, 1.40, (CACHE[1], CACHE[0], CACHE[2]), False),
                      ("large chest (stand-in)", 2.40, -0.65, CHEST, False)],
               players=[(0.0, -0.75), (1.0, -0.45), (-0.65, 0.05), (0.25, 0.35)],
               path=[(0.0, -4.2), (0.0, -1.5), (0.0, -0.75)],
               floor=(-2.9, 2.9, -1.4, 2.4))
    return war, com


def main():
    out = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    os.makedirs(out, exist_ok=True)
    results = []
    for lay in layouts():
        oc.new_scene()
        res, _ = run(lay["aid"], lay["name"], lay["items"], lay["players"], lay["path"], lay["floor"])
        results.append(res)
        for e in res["items"]:
            extra = f" worst={e['worst_rays_blocked']}/17 sleep_ok={e['sleep_ok']}" if "sleep_ok" in e else ""
            print(f"OP_FIT {res['asset']} item '{e['what']}' at {e['at']} free={e['free']} roofed={e['roofed']}{extra}")
        for p in res["players"]:
            print(f"OP_FIT {res['asset']} player at {p['at']} free={p['free']} roofed={p['roofed']}")
        w, f = res["walk_in"], res["bed_floor"]
        print(f"OP_FIT {res['asset']} things_overlap_each_other={res['clashes']}")
        print(f"OP_FIT {res['asset']} walk_in ok={w['ok']} steps={w['steps']} blocked={w['blocked'][:6]}")
        print(f"OP_FIT {res['asset']} bed_floor {f['bed_area_m2']} of {f['roofed_area_m2']} m2 roofed floor takes a bed")
        print(f"OP_FIT {res['asset']} VERDICT {'PASS' if res['failed'] == 0 else 'FAIL'}: {res['checks'] - res['failed']} pass of {res['checks']} checks")
        furnished(lay["aid"], lay["name"], lay["items"], lay["players"], out)
    json.dump(results, open(os.path.join(out, "fit.json"), "w"), indent=1)
    print("OP_DONE")


main()
