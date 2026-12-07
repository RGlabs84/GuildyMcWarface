"""Outposts war-camp kit, shape pass: the fortification pieces (cards ASSET-002 to ASSET-005).

Front (the enemy's side) is -y; the inner face is +y. See op_common.py for the frame and the edge contract.
"""
import math

from mathutils import Matrix, Vector

from op_common import V, perp, place, rot_to, sag_points, tube_bm


def skull(k, at, face=(0, -1, 0), size=1.0):
    """A horned beast skull, about 0.5 m across the horns, nailed up facing `face`."""
    m = place(at) @ rot_to(face, up=V((0, -1, 0))) @ place(scale=(size, size, size))

    def cranium(co):
        x, y, z = co
        taper = 1.0 - 0.45 * max(0.0, -z)            # narrower towards the muzzle
        return (x * 0.115 * taper, y * 0.085 - 0.03 * max(0.0, -z), z * 0.20 - 0.04)
    k.blob('OP_Bone', m, subdiv=2, shape=cranium, sharp=75.0)
    for sx in (-1, 1):
        pts = [V((sx * 0.08, 0.0, 0.07)), V((sx * 0.20, -0.02, 0.10)), V((sx * 0.30, -0.05, 0.19)), V((sx * 0.31, -0.07, 0.33))]
        k.emit(tube_bm(pts, [0.040, 0.034, 0.024, 0.010], 6, cap0=True, cap1=False, tip1=V((sx * 0.29, -0.08, 0.42))),
               'OP_Bone', xf=m, sharp=70.0)
        k.box((sx * 0.045, -0.078, 0.035), (0.045, 0.02, 0.05), 'OP_Iron', xf=m, bevel=0.006)   # eye socket, dark
    k.box((0, -0.092, 0.115), (0.03, 0.03, 0.03), 'OP_Iron', xf=m, bevel=0.008)                 # the nail


def palisade_wall(k):
    """ASSET-002. 2.0 m module: six upright logs, two inner rails lashed through the gaps, one patched log."""
    rng = k.rng
    xs = [-5 / 6, -0.5, -1 / 6, 1 / 6, 0.5, 5 / 6]
    radii = []
    for i, x in enumerate(xs):
        edge = i in (0, 5)
        r = 1 / 6 if edge else rng.uniform(0.150, 0.172)
        y = 0.0 if edge else rng.uniform(-0.02, 0.02)
        h = rng.uniform(2.40, 2.84)
        radii.append(r)
        k.log((x, y, 0), (x + (0 if edge else rng.uniform(-0.03, 0.03)), y + (0 if edge else rng.uniform(-0.045, 0.045)), h),
              r, r * 0.92, seg=10, sections=3, bend=0.008, end0='dark', end1='point', tip=2.1, vary=not edge)
    for i, z in ((1, 1.95), (4, 1.20)):                                       # branch stubs left on two logs
        k.log((xs[i], -radii[i] * 0.85, z), (xs[i] + 0.03, -radii[i] - 0.10, z + 0.07), 0.036, 0.03, seg=5, sections=1,
              end0='none')
    rail_y = 0.228
    for z in (0.85, 2.12):
        k.log((-0.965, rail_y, z + rng.uniform(-0.02, 0.02)), (0.965, rail_y, z + rng.uniform(-0.02, 0.02)), 0.056, 0.05,
              seg=6, sections=2, bend=0.004)
        for gx in (-2 / 3, -1 / 3, 0.0, 1 / 3, 2 / 3):
            k.wrap((gx, rail_y, z), (1, 0, 0), 0.056, 0.085, 'OP_Hide', thick=0.022, seg=6)
            if rng.random() < 0.5:
                k.box((gx + 0.02, rail_y + 0.05, z - 0.11), (0.022, 0.012, 0.13), 'OP_Hide',
                      rot=Matrix.Rotation(rng.uniform(-0.3, 0.3), 4, 'Y'))
    # the patched log: a plank bound on over a split, outer face of the fourth log
    px = xs[3]
    k.box((px, -radii[3] - 0.012, 1.52), (0.19, 0.036, 0.78), 'OP_Timber', bevel=0.008,
          rot=Matrix.Rotation(0.05, 4, 'Y'))
    for z in (1.27, 1.78):
        k.wrap((px, 0.0, z), (0, 0, 1), radii[3] + 0.028, 0.07, 'OP_Hide', thick=0.02, seg=10)


def palisade_gate(k):
    """ASSET-003. 4.0 m frame (two posts, a lintel lashed across their front) and two leaves hinged at x = -+1.5."""
    rng = k.rng
    for sx in (-1, 1):
        k.log((sx * 1.78, 0, 0), (sx * 1.78, 0, 3.24), 0.22, 0.20, seg=10, sections=3, bend=0.003, end0='dark',
              end1='point', tip=1.6, vary=False)
        for z in (2.85, 3.22):
            k.wrap((sx * 1.78, 0, z), (0, 0, 1), 0.212, 0.09, 'OP_Hide', thick=0.022, seg=10)
        for dx in (-0.27, 0.15):
            k.wrap((sx * (1.78 + dx), -0.345, 3.04), (1, 0, 0), 0.13, 0.08, 'OP_Hide', thick=0.022)
    k.log((-2.0, -0.345, 3.06), (2.0, -0.345, 3.02), 0.13, 0.125, seg=8, sections=3, bend=0.004)
    skull(k, (0.0, -0.55, 3.02), size=1.5)
    for part, s in (("LeafL", -1), ("LeafR", 1)):
        hinge = s * 1.5
        k.set_part(part, (hinge, 0, 0))
        r = 0.146
        for i in range(5):
            x = hinge - s * (0.15 + 0.3 * i)
            k.log((x, 0, 0.06), (x, 0, rng.uniform(2.80, 2.93)), r, r * 0.95, seg=8, sections=2, bend=0.003, end0='dark')
        mid = hinge - s * 0.75
        for z in (0.62, 2.30):
            k.box((mid + s * 0.02, -r - 0.012, z), (1.50, 0.026, 0.095), 'OP_Iron', bevel=0.006)
            for i in range(5):
                k.box((hinge - s * (0.15 + 0.3 * i), -r - 0.03, z), (0.04, 0.02, 0.04), 'OP_Iron', bevel=0.007)
        k.log((hinge - s * 0.10, r + 0.058, 0.50), (hinge - s * 1.40, r + 0.058, 2.42), 0.058, 0.052, seg=6, sections=2,
              bend=0.004)                                                    # diagonal brace, inner face
        for bx in (0.36, 1.14):                                              # drop-bar brackets
            x = hinge - s * bx
            k.box((x, r + 0.20, 1.30), (0.07, 0.03, 0.20), 'OP_Iron', bevel=0.006)
            k.box((x, r + 0.13, 1.215), (0.07, 0.17, 0.03), 'OP_Iron', bevel=0.006)
        if part == "LeafL":                                                  # the bar, stowed on the left leaf
            k.log((hinge + 0.10, r + 0.13, 1.285), (hinge + 1.42, r + 0.13, 1.285), 0.052, 0.05, seg=6, sections=1)
    k.set_part("")


def watch_platform(k):
    """ASSET-004. Four splayed legs to 5.0 m, X-braced; plank deck at 4.0 m; wattle rail on three sides; a ladder."""
    rng = k.rng

    def leg(sx, sy, z):
        return V((sx * (0.95 - 0.03 * z), sy * (0.95 - 0.03 * z), z))
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.log(leg(sx, sy, 0), leg(sx, sy, 5.0), 0.088, 0.062, seg=8, sections=3, bend=0.004, end0='dark')
            for z in (0.5, 3.5, 3.88):
                k.wrap(leg(sx, sy, z), (0, 0, 1), 0.09 - 0.005 * z, 0.10, 'OP_Hide', thick=0.02)
    sides = (((-1, -1), (1, -1), (0, -1)), ((1, -1), (1, 1), (1, 0)), ((1, 1), (-1, 1), (0, 1)), ((-1, 1), (-1, -1), (-1, 0)))
    for a, b, out in sides:
        o = V((out[0], out[1], 0))
        k.log(leg(*a, 0.5), leg(*b, 3.5), 0.046, 0.04, seg=6, sections=2, bend=0.004)
        k.log(leg(*b, 0.5) + o * 0.095, leg(*a, 3.5) + o * 0.095, 0.046, 0.04, seg=6, sections=2, bend=0.004)
        k.wrap((leg(*a, 2.0) + leg(*b, 2.0)) * 0.5 + o * 0.047, o, 0.085, 0.07, 'OP_Hide', thick=0.02)
    for sy in (-1, 1):                                                        # joists
        k.log((-0.90, sy * 0.70, 3.90), (0.90, sy * 0.70, 3.90), 0.06, 0.055, seg=6, sections=1)
    for i in range(7):                                                        # deck planks, gapped
        x = -0.78 + 0.26 * i
        k.box((x, rng.uniform(-0.03, 0.03), 3.98), (0.235, 1.84 + rng.uniform(-0.08, 0.06), 0.04), 'OP_Timber', bevel=0.006,
              rot=Matrix.Rotation(rng.uniform(-0.012, 0.012), 4, 'Z'))
    for a, b, out in sides[:2] + sides[3:]:                                   # rail: front, right, left (back is open)
        pa, pb = leg(*a, 4.92), leg(*b, 4.92)
        k.log(pa, pb, 0.042, 0.038, seg=6, sections=2, bend=0.004)
        ups = [leg(*a, 4.0).lerp(leg(*b, 4.0), f) for f in (1 / 3, 2 / 3)]
        for u in ups:
            k.log(u + V((0, 0, 0.02)), u + V((0, 0, 0.90)), 0.026, 0.022, seg=5, sections=1)
        o = V((out[0], out[1], 0))
        for j, z in enumerate((4.20, 4.38, 4.56, 4.74)):
            ctrl = [leg(*a, z)] + [u + V((0, 0, z - 4.0)) for u in ups] + [leg(*b, z)]
            pts = []
            for i, p in enumerate(ctrl):
                sign = 1 if (i + j) % 2 == 0 else -1
                pts.append(p + o * 0.045 * sign)
                if i < len(ctrl) - 1:
                    pts.append((p + ctrl[i + 1]) * 0.5)
            k.tube(pts, 0.016, 'OP_Timber', seg=5, sharp=80.0)
    k.shield(place((0.12, -0.93, 4.52)) @ rot_to((0, -1, 0.10)), r=0.36)      # hung on the front rail, facing out
    for sx in (-1, 1):                                                        # ladder at the back
        k.log((sx * 0.27, 1.78, 0.0), (sx * 0.24, 0.93, 4.72), 0.045, 0.038, seg=6, sections=2, bend=0.003, end0='dark')
    for i in range(11):
        f = 0.085 + 0.076 * i
        c = V((0, 1.78, 0.0)).lerp(V((0, 0.93, 4.72)), f)
        k.log(c + V((-0.33, 0, 0)), c + V((0.33, 0, 0)), 0.027, 0.025, seg=5, sections=1)
        for sx in (-1, 1):
            k.wrap(c + V((sx * 0.262, 0, 0)), (0, -0.85, 4.72), 0.048, 0.06, 'OP_Hide', thick=0.014, seg=6)
    for i in range(3):                                                        # rope coil on the deck
        pts = [V((0.42 + math.cos(a) * 0.17, 0.42 + math.sin(a) * 0.17, 4.03 + 0.042 * i)) for a in
               [2 * math.pi * j / 10 + i * 0.4 for j in range(11)]]
        k.tube(pts, 0.022, 'OP_Rope', seg=5, sharp=80.0)
    q = place((-0.62, 0.55, 4.0), ry=0.20)                                    # quiver, leaning
    k.lathe([(0, 0.0), (0.055, 0.0), (0.07, 0.48), (0.058, 0.48), (0.05, 0.44), (0, 0.44)], 'OP_Hide', seg=8, xf=q, uv='cyl')
    for j in range(4):
        a = j * 1.7
        k.tube([q @ V((math.cos(a) * 0.025, math.sin(a) * 0.025, 0.40)), q @ V((math.cos(a) * 0.04, math.sin(a) * 0.04, 0.74))],
               0.007, 'OP_TimberEnd', seg=4)


def spike_barricade(k):
    """ASSET-005. A centre log on two crossed-pole trestles with seven lashed stakes pointing out and up."""
    rng = k.rng
    k.log((-1.0, 0, 0.63), (0.98, 0, 0.66), 0.112, 0.10, seg=8, sections=3, bend=0.006)
    for x in (-0.68, 0.68):
        k.log((x + 0.065, -0.55, 0), (x + 0.065, 0.50, 1.02), 0.055, 0.048, seg=6, sections=2, end0='dark')
        k.log((x - 0.065, 0.55, 0), (x - 0.065, -0.50, 1.02), 0.055, 0.048, seg=6, sections=2, end0='dark')
        k.wrap((x, 0, 0.52), (1, 0, 0), 0.125, 0.10, 'OP_Hide', thick=0.022)
        k.wrap((x, 0, 0.64), (0, 0.3, 1), 0.15, 0.08, 'OP_Hide', thick=0.02)
    for i in range(7):
        x = -0.84 + 0.28 * i
        el = math.radians((30 if i % 2 == 0 else 52) + rng.uniform(-4, 4))
        d = V((rng.uniform(-0.10, 0.10), -math.cos(el), math.sin(el))).normalized()
        c = V((x, 0, 0.645))
        broken = i == 4
        length = 0.36 if broken else (1.0 if i % 2 == 0 else 0.80) * rng.uniform(0.92, 1.05)
        k.log(c - d * 0.30, c + d * length, 0.047, 0.040, seg=6, sections=1, end0='flat',
              end1='flat' if broken else 'point', tip=3.2)
        k.wrap(c + d * 0.12, d, 0.047, 0.07, 'OP_Hide', thick=0.014, seg=6)
        k.wrap(c + V((0.062, 0, 0)), (1, 0, 0), 0.108, 0.05, 'OP_Hide', thick=0.016)
