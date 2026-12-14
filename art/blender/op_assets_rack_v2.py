"""ASSET-010 Weapon Rack, v2 shape pass round 2 (redo of the picked take C, 2026-12-13).

The owner picked take C (double-sided: ridge rail on three A-frames, 8 weapon slots, 2 shield slots) and asked, in chat:
"add more realism, thicken the wood, make it look more like war town wood pieces then rounded rounds" (read by the lead as
war-TORN: heavier, rougher, hewn timber, not clean round poles of one thin gauge).

So every member here is a HEWN beam (bmesh, see beam()): a squared or split section with chamfered, uneven faces, a slight
taper, ends cut off-square with a chip knocked out, and on the roughest take axe notches. Three takes on the studio's seeds:
  11  "squared":    adze-squared timber, about 1.5 x v1's gauge, light wear
  23  "split":      split half-logs, flat faces and a rounded back, heavier, chipped ends, more lashing
  37  "war-torn":   the heaviest, uneven faces, notched and gouged, iron straps and pegs
Layout as take C. The slots move outward a little because the thicker ridge rail pushes the leaning weapons out
(slot lean tops at y = +-0.115 instead of +-0.07): the new numbers are in audit.json.

Shape only: what grain, dirt, rope and weathering look like comes with texturing (art step 3), after a pick.
Front is -y. Blender x/y/z = Unity x/z/y.
"""
import math

import bmesh
from mathutils import Vector

from op_common import V, place, rot_to, perp
import op_assets_rack as R


STYLES = {
    11: {"title": "squared", "leg": 0.105, "ridge": 0.13, "tie": 0.075, "rough": 0.10, "split": False, "notch": 0, "iron": False, "sides": 8, "lash": 1},
    23: {"title": "split", "leg": 0.13, "ridge": 0.15, "tie": 0.09, "rough": 0.16, "split": True, "notch": 1, "iron": False, "sides": 8, "lash": 2},
    37: {"title": "war-torn", "leg": 0.15, "ridge": 0.17, "tie": 0.10, "rough": 0.24, "split": False, "notch": 2, "iron": True, "sides": 8, "lash": 2},
}


def beam(k, p0, p1, w, h=None, rough=0.12, split=False, sections=3, sides=8, end0=True, end1=True, notches=0, slot='OP_Timber', endslot='OP_TimberEnd', chip=1.0):
    """A hewn beam from p0 to p1, w x h in section. A chamfered square (or, split, a flat face and a rounded back) whose corners
    wander by `rough` x the section, slightly tapered, its ends cut off-square with one corner chipped. `notches` axe notches."""
    rng = k.rng
    p0, p1 = V(p0), V(p1)
    h = w if h is None else h
    axis = p1 - p0
    length = axis.length
    t = axis / length
    n, b = perp(t)

    # a hewn square: four broad flat faces, each corner cut by a narrow chamfer (8 points, two per corner)
    ch = 0.16
    square = [(0.5, -0.5 + ch), (0.5, 0.5 - ch), (0.5 - ch, 0.5), (-0.5 + ch, 0.5), (-0.5, 0.5 - ch), (-0.5, -0.5 + ch), (-0.5 + ch, -0.5), (0.5 - ch, -0.5)]

    def section(f):
        pts = []
        for i in range(sides):
            a = 2 * math.pi * (i + 0.5) / sides
            if split:
                # a split half-log: a broad flat riven face towards -b, a rounded back
                c, s = math.cos(a), math.sin(a)
                x, y = c * 0.5, (s * 0.5 if s > 0 else max(s * 0.5, -0.12))
            else:
                x, y = square[i % 8]
            jitter = rough * 0.5
            x += rng.uniform(-jitter, jitter) * 0.5
            y += rng.uniform(-jitter, jitter) * 0.5
            taper = 1.0 - 0.06 * f
            pts.append((x * w * taper, y * h * taper))
        return pts

    bm = bmesh.new()
    rings = []
    for si in range(sections + 1):
        f = si / sections
        centre = p0 + axis * f
        if 0 < si < sections:
            centre += (n * rng.uniform(-1, 1) + b * rng.uniform(-1, 1)) * 0.006 * length
        ring = [bm.verts.new(centre + n * x + b * y) for x, y in section(f)]
        rings.append(ring)
    for a, c in zip(rings, rings[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((a[i], a[j], c[j], c[i]))
    # ends: off-square and chipped (one corner pushed in along the axis)
    for ring, sign, cap in ((rings[0], -1, end0), (rings[-1], 1, end1)):
        tilt = rng.uniform(-0.25, 0.25) * w
        for idx, v in enumerate(ring):
            d = (v.co - (p0 if sign < 0 else p1))
            v.co += t * sign * (d.dot(n) / max(w, 1e-6)) * tilt
        chip_at = rng.randrange(sides)
        ring[chip_at].co -= t * sign * w * rng.uniform(0.15, 0.35) * chip
        f = bm.faces.new(ring if sign > 0 else ring[::-1])
    k.emit(bm, slot, uv='box', recalc=True, sharp=38.0)
    # axe notches: a pale cut face set into one side (local z = the face's outward normal), half sunk into the timber
    for i in range(notches):
        f = rng.uniform(0.2, 0.8)
        c = p0 + axis * f + n * (w * 0.5 - 0.013)       # sunk: only a pale cut face shows, 2 mm proud at most
        k.box(c, (w * 0.6, w * 0.35, 0.03), endslot, rot=rot_to(n))


_beam = beam


def _peg(k, p, d, length, r):
    p, d = V(p), V(d).normalized()
    k.log(p, p + d * length, r, r * 0.8, seg=5, sections=1, end0='none', end1='flat')


def _lash(k, c, axis, r, width=0.10):
    k.wrap(c, axis, r, width, 'OP_Rope', thick=0.022, seg=8)


def _strap(k, c, axis, r):
    k.wrap(c, axis, r, 0.05, 'OP_Iron', thick=0.010, seg=8)


def rack_c2(k, seed, style=None, wear=None):
    """Take C again, in hewn timber of the style chosen by `seed` (or `style`); `wear` adds round 3's battle wear."""
    st = style or STYLES[seed]

    def beam(k_, p0, p1, w, h=None, **kw):
        if wear:
            kw['chip'] = wear['chip']
            kw['rough'] = wear['rough']
        _beam(k_, p0, p1, w, h, **kw)
        if wear:
            add_wear(k_, p0, p1, w if h is None else min(w, h), wear)

    leg, ridge, tie, rough = st["leg"], st["ridge"], st["tie"], st["rough"]
    top = 1.57
    foot = 0.44
    frames = (-0.86, 0.0, 0.86)
    for x in frames:
        for sy in (-1, 1):
            beam(k, (x + sy * 0.02, sy * foot, 0.0), (x + sy * 0.02, sy * 0.025, top + 0.07), leg, rough=rough, split=st["split"],
                 notches=st["notch"])
        beam(k, (x, -foot * 0.62, 0.40), (x, foot * 0.62, 0.40), tie, rough=rough, sections=2, split=st["split"])
        for sy in (-1, 1):
            if st["lash"] >= 1:
                _lash(k, (x, sy * foot * 0.62, 0.40), (0, 0.3 * sy, 1), tie * 0.55)
        if st["lash"] >= 2:
            _lash(k, (x, 0, top), (1, 0, 0), ridge * 0.60, 0.12)
        if st["iron"]:
            _strap(k, (x, 0, top - 0.07), (0, 0, 1), leg * 0.75)
    # the ridge rail sits in the crotch of the A-frames
    beam(k, (-1.02, 0, top), (1.02, 0, top + 0.01), ridge, ridge * 0.9, rough=rough, sections=4, split=False, notches=st["notch"])
    # butt rails, one each side, on short stakes
    for sy in (-1, 1):
        y = sy * 0.53
        beam(k, (-0.82, y, 0.12), (0.82, y, 0.125), tie, rough=rough, sections=3, split=st["split"])
        for x in (-0.66, 0.66):
            beam(k, (x, y, 0.0), (x, y, 0.20), tie * 0.75, rough=rough, sections=1, end1=True)
            if st["lash"] >= 1:
                _lash(k, (x, y, 0.12), (0, 0, 1), tie * 0.5, 0.07)
    slots = []
    n = 0
    zr = top + 0.01
    for sy in (-1, 1):
        for xx in (-0.60, -0.27, 0.27, 0.60):
            for dx in (-0.085, 0.085):
                _peg(k, (xx + dx, sy * ridge * 0.42, zr + 0.01), (0, sy, 0.35), 0.11, 0.016 if not st["iron"] else 0.013)
            slots.append(R._lean_slot(f"slot:{n}", xx, sy * 0.53, sy * 0.115, zr))
            n += 1
    for sx in (-1, 1):
        x = sx * 0.86
        p = V((x + sx * leg * 0.5, 0.0, 1.20))
        _peg(k, p, (sx, 0, 0.25), 0.16, 0.024)
        if st["iron"]:
            _strap(k, p + V((sx * 0.02, 0, 0)), (1, 0, 0), 0.03)
        slots.append((f"slot:{n}", 'shield', V((x + sx * (leg * 0.5 + 0.075), 0.0, 0.98)), V((0, 0, 1)), V((sx, 0, 0))))
        n += 1
    return slots


TAKES = [
    ("A2", STYLES[11]["title"], lambda k: rack_c2(k, 11), 11),
    ("B2", STYLES[23]["title"], lambda k: rack_c2(k, 23), 23),
    ("C2", STYLES[37]["title"], lambda k: rack_c2(k, 37), 37),
]


# ---- round 3 (2026-12-13): take A's squared build, worn by battle -------------------------------------------------------
# The owner on round 2's take 1A (squared): Change, "i like it but the wood needs wear n tear like its battle worn".
# So A's dimensions are kept and wear is added IN THE SHAPE: chipped ends, axe and sword cuts across the faces, gouged
# corners, and on the heavier takes cracked members bound with rope or an iron strap. Three amounts on the studio's seeds.
# Scorch, weathered grain, dirt, blood and rust come with texturing, not here.
WEAR = {
    11: {"title": "light wear", "rough": 0.12, "chip": 1.4, "cuts": (1, 1), "gouges": (0, 1), "cracks": 0, "bind": None},
    23: {"title": "medium wear", "rough": 0.15, "chip": 1.7, "cuts": (1, 2), "gouges": (0, 1), "cracks": 1, "bind": "rope"},
    37: {"title": "heavy wear", "rough": 0.19, "chip": 2.2, "cuts": (2, 3), "gouges": (1, 2), "cracks": 2, "bind": "iron"},
}


def _frame(x, y, z):
    """4x4 whose local x, y, z are the given world vectors."""
    from mathutils import Matrix
    return Matrix((x, y, z)).transposed().to_4x4()


def add_wear(k, p0, p1, w, wear):
    """Battle wear on one beam already emitted from p0 to p1 (section about w)."""
    rng = k.rng
    p0, p1 = V(p0), V(p1)
    axis = p1 - p0
    length = axis.length
    if length < 0.3:
        return
    t = axis / length
    n, b = perp(t)
    faces = [n, -n, b, -b]
    # cuts: thin pale slashes across a face, at an angle, sunk so only the cut shows
    for _ in range(rng.randint(*wear["cuts"])):
        f = rng.choice(faces)
        across = (b if abs(f.dot(n)) > 0.5 else n)
        ang = math.radians(rng.uniform(-35, 35))
        a = (across * math.cos(ang) + t * math.sin(ang)).normalized()
        along = f.cross(a).normalized()
        g = rng.uniform(0.12, 0.88)
        face = w * 0.5 * (1.0 - 0.06 * g) - w * wear['rough'] * 0.25      # the face's lowest point here: taper and roughness
        c = p0 + axis * g + f * (face - 0.010)
        k.box(c, (w * rng.uniform(0.45, 0.65), 0.014, 0.024), 'OP_TimberEnd', rot=_frame(a, along, f))
    # gouges: a corner chopped away (a pale chunk set into the corner)
    for _ in range(rng.randint(*wear["gouges"])):
        sa, sb = rng.choice((1, -1)), rng.choice((1, -1))
        corner = (n * sa + b * sb).normalized()
        side = t.cross(corner).normalized()
        c = p0 + axis * rng.uniform(0.15, 0.85) + corner * (w * 0.5 * 1.18 - 0.030)
        k.box(c, (w * 0.36, rng.uniform(0.10, 0.20), 0.05), 'OP_TimberEnd', rot=_frame(side, t, corner))
    # a crack along a long member, bound across with rope or an iron strap
    if wear["cracks"] > wear.setdefault("_cracked", 0) and length > 1.0 and rng.random() < 0.6:
        wear["_cracked"] += 1
        f = rng.choice(faces)
        mid = rng.uniform(0.3, 0.7)
        span = length * 0.32
        c = p0 + axis * mid + f * (w * 0.5 - 0.022)
        k.box(c, (0.012, span, 0.05), 'OP_TimberEnd', rot=_frame(f.cross(t).normalized(), t, f))
        for e in (-0.5, 0.5):
            at = p0 + axis * mid + t * (span * e * 0.8)
            if wear["bind"] == "iron":
                k.wrap(at, t, w * 0.60, 0.05, 'OP_Iron', thick=0.010, seg=8)
            else:
                k.wrap(at, t, w * 0.60, 0.08, 'OP_Rope', thick=0.020, seg=8)


TAKES3 = [
    (tag, WEAR[seed]["title"], (lambda s: (lambda k: rack_c2(k, 11, style=STYLES[11], wear=dict(WEAR[s]))))(seed), seed)
    for tag, seed in (("A3", 11), ("B3", 23), ("C3", 37))
]
