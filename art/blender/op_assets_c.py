"""Outposts war-camp kit, shape pass: the standard and the camp dressing (cards ASSET-001, 010, 011, 012).

Front is -y.
"""
import math

from mathutils import Matrix, Vector

from op_common import V, place, rot_to, sag_points, tube_bm
from op_assets_b import horn, lin

RAVEN = [(0.07, 0.0), (0.09, 0.14), (0.14, 0.20), (0.36, 0.205), (0.21, 0.30), (0.13, 0.36), (0.02, 0.42), (-0.10, 0.38),
         (-0.15, 0.27), (-0.21, 0.20), (-0.12, 0.17), (-0.17, 0.08), (-0.09, 0.07), (-0.07, 0.0)]


def standard(k):
    """ASSET-001. A leaning tarred trunk braced by three logs, a crossbar with a swallow-tailed banner, a raven finial."""
    rng = k.rng
    top = V((0.21, 0.07, 5.30))

    def trunk(z):
        return top * (z / 5.30)
    k.log((0, 0, 0), top, 0.17, 0.115, seg=10, sections=4, bend=0.004, end0='dark', end1='dark')
    for a in (30, 150, 270):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        k.log((c * 0.88, s * 0.88, 0), trunk(1.22) + V((c * 0.17, s * 0.17, 0)), 0.078, 0.066, seg=8, sections=2, end0='dark')
    for z, r in ((1.08, 0.25), (1.27, 0.235)):
        k.wrap(trunk(z), (0.017, 0.006, 1), r, 0.11, 'OP_Rope', thick=0.03, seg=10)
    for a in (90, 210, 330):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        k.log((c * 0.42, s * 0.42, 0), (c * 0.21, s * 0.21, 0.46), 0.05, 0.046, seg=6, sections=1, end0='dark')
    bar_z = 4.85
    cx, cy = trunk(bar_z).x, trunk(bar_z).y - 0.17
    k.log((cx - 0.76, cy, bar_z), (cx + 0.76, cy, bar_z + 0.01), 0.05, 0.047, seg=8, sections=2, bend=0.003)
    k.wrap((cx, cy, bar_z), (1, 0, 0), 0.052, 0.17, 'OP_Rope', thick=0.02)
    k.wrap(trunk(bar_z), (0, 0, 1), 0.125, 0.12, 'OP_Rope', thick=0.045, seg=10)
    for sx in (-1, 1):
        k.rope([V((cx + sx * 0.70, cy, bar_z + 0.03)), top + V((0, -0.10, -0.06))], 0.012)

    def ripple(x, z):
        depth = (4.9 - z) / 2.6
        swing = -0.15 * depth - 0.10 * depth * (x - cx)                          # blown clear of the trunk, one side leading
        return cy - 0.062 + swing + 0.10 * math.sin(x * 4.6 + z * 2.1) * depth + 0.04 * math.sin(x * 11.0 + z * 5.0) * depth * depth
    xs = lin(cx - 0.60, cx + 0.60, 9)
    body_z = lin(4.86, 3.40, 8)
    body = [[V((x, cy, bar_z + 0.056)) for x in xs]] + [[V((x, ripple(x, z), z)) for x in xs] for z in body_z]

    def banner_uv(p):
        return ((p.x - (cx - 0.60)) / 1.20, min(0.999, max(0.004, (p.z - 2.22) / (bar_z + 0.056 - 2.22))))
    k.sheet(body, 'OP_Banner', thick=0.010, uvfn=banner_uv)
    for half, tip in ((xs[:5], V((cx - 0.51, 0, 2.22))), (xs[4:], V((cx + 0.49, 0, 2.58)))):    # the two tails, torn
        grid = []
        for i in range(6):
            s, row = i / 5 * 0.94, []
            for x in half:
                p = V((x, 0, 3.40)).lerp(tip, s)
                if i >= 3:
                    p += V((rng.uniform(-0.025, 0.025), 0, rng.uniform(-0.035, 0.035)))
                p.y = ripple(p.x, p.z)
                row.append(p)
            grid.append(row)
        k.sheet(grid, 'OP_Banner', thick=0.010, uvfn=banner_uv)
        k.blob('OP_Bone', place((tip.x, ripple(tip.x, tip.z) - 0.005, tip.z + 0.03), scale=(0.028, 0.028, 0.05)), subdiv=1)
    for sx in (-1, 1):                                                        # tassels at the crossbar ends
        for j in range(3):
            k.rope([V((cx + sx * (0.71 + 0.012 * j), cy + 0.01 * j, bar_z - 0.04)),
                    V((cx + sx * (0.73 + 0.02 * j), cy + 0.02 * j - 0.02, bar_z - 0.24 - 0.05 * j)),
                    V((cx + sx * (0.72 + 0.03 * j), cy, bar_z - 0.44 - 0.07 * j))], 0.009)
    k.lathe([(0, -0.02), (0.13, -0.02), (0.135, 0.10), (0.11, 0.22), (0.05, 0.31), (0, 0.32)], 'OP_Iron', seg=10, xf=place(top), uv='cyl')
    crest = top + V((0, 0, 0.29))
    k.plate(RAVEN, 0.022, 'OP_Iron', xf=place(crest, rx=math.radians(90)))
    for sy in (-1, 1):
        k.lathe([(0, 0), (0.024, 0), (0.017, 0.009), (0, 0.011)], 'OP_Bone', seg=8,
                xf=place(crest + V((0.115, sy * 0.011, 0.305))) @ rot_to((0, sy, 0)))
    k.shield(place(trunk(1.85) + V((0, -0.172, 0))) @ rot_to((0, -1, 0.10)), r=0.40, rim='OP_Iron')
    k.shield(place(trunk(1.72) + V((0.87 * 0.172, 0.5 * 0.172, 0))) @ rot_to((0.87, 0.5, 0.10)), r=0.36, rim='OP_Iron')
    peg0 = trunk(1.62) + V((-0.13, 0.05, 0))
    peg1 = peg0 + V((-0.17, 0.03, 0.03))
    k.log(peg0, peg1, 0.02, 0.018, seg=5, sections=1, end0='none')
    hm = place(peg1 + V((-0.02, 0.0, -0.40)), rx=math.radians(90))
    horn(k, hm, radius=0.20, a0=math.radians(20), a1=math.radians(150), mouth=0.045)
    k.rope([peg1 + V((0.0, 0, 0.0)), hm @ V((math.cos(0.5) * 0.20, math.sin(0.5) * 0.20, 0)) + V((0, 0, 0.04))], 0.008)
    k.rope([peg1 + V((0.0, 0, 0.0)), hm @ V((math.cos(2.2) * 0.20, math.sin(2.2) * 0.20, 0)) + V((0, 0, 0.02))], 0.008)


def weapon_rack(k):
    """ASSET-010. Two A-frames and two rails; three spears, an axe and a round shield leaning in it."""
    rng = k.rng
    for sx in (-1, 1):
        x = sx * 0.8
        k.log((x + 0.045, -0.28, 0), (x + 0.045, 0.035, 1.90), 0.04, 0.033, seg=6, sections=2, end0='dark')
        k.log((x - 0.045, 0.28, 0), (x - 0.045, -0.035, 1.90), 0.04, 0.033, seg=6, sections=2, end0='dark')
        k.wrap((x, 0, 1.70), (1, 0, 0), 0.085, 0.10, 'OP_Hide', thick=0.02)
        k.wrap((x + 0.045, -0.236, 0.45), (0, 0.165, 1), 0.05, 0.07, 'OP_Hide', thick=0.018)
    k.log((-0.98, 0, 1.775), (0.98, 0, 1.78), 0.04, 0.036, seg=6, sections=2)
    k.log((-0.95, -0.262, 0.45), (0.95, -0.262, 0.45), 0.035, 0.032, seg=6, sections=2)
    for x in (-0.36, -0.07, 0.22):
        butt = V((x + rng.uniform(-0.03, 0.03), -0.47 + rng.uniform(-0.03, 0.03), 0.0))
        d = (V((x + rng.uniform(-0.03, 0.03), -0.085, 1.78)) - butt).normalized()
        k.spear(butt, butt + d * rng.uniform(1.98, 2.12))
        k.wrap(butt + d * 1.795, (1, 0, 0), 0.046, 0.045, 'OP_Hide', thick=0.012, seg=6)
    butt, top = V((-0.66, -0.44, 0.0)), V((-0.66, -0.19, 0.86))
    d = (top - butt).normalized()
    k.log(butt, top, 0.02, 0.023, seg=6, sections=1, end0='dark', end1='dark')
    blade = [(-0.03, -0.06), (0.03, -0.05), (0.10, -0.10), (0.19, -0.14), (0.215, 0.0), (0.19, 0.09), (0.10, 0.04), (0.03, 0.05),
             (-0.03, 0.06)]
    ex = V((1, 0, 0))
    n = ex.cross(d).normalized()
    p = top - d * 0.09
    k.plate(blade, 0.024, 'OP_Iron',
            xf=Matrix.Translation(p) @ Matrix(((ex.x, d.x, n.x, 0), (ex.y, d.y, n.y, 0), (ex.z, d.z, n.z, 0), (0, 0, 0, 1))))
    k.shield(place((0.56, -0.47, 0.40)) @ rot_to((0, -0.86, 0.50)), r=0.40)


def signal_brazier(k):
    """ASSET-011. A lashed tripod carrying an iron strap basket of charred logs; a chain hangs from the rim."""
    rng = k.rng
    for a in (90, 210, 330):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        k.log((c * 0.43, s * 0.43, 0), (-c * 0.06, -s * 0.06, 2.05), 0.05, 0.04, seg=8, sections=2, bend=0.003, end0='dark')
    k.wrap((0, 0, 1.80), (0, 0, 1), 0.088, 0.12, 'OP_Rope', thick=0.018, seg=10)

    def radius(z):
        return 0.165 + 0.19 * ((z - 2.08) / 0.54) ** 0.8
    k.lathe([(0, 2.065), (0.172, 2.065), (0.172, 2.092), (0, 2.092)], 'OP_Iron', seg=12)
    for i in range(8):
        a = 2 * math.pi * i / 8
        tan = V((-math.sin(a), math.cos(a), 0))
        k.sheet([[V((math.cos(a) * radius(z), math.sin(a) * radius(z), z)) + tan * w for w in (-0.02, 0.02)]
                 for z in lin(2.082, 2.62, 6)], 'OP_Iron', thick=0.008, sharp=40.0)
    for z in (2.10, 2.34, 2.60):
        r = radius(z) + 0.004
        k.lathe([(r, z - 0.016), (r + 0.014, z - 0.016), (r + 0.014, z + 0.016), (r, z + 0.016)], 'OP_Iron', seg=16, closed=True, uv='cyl')
    for a in (20, 95, 170, 250, 320):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        k.log((c * 0.05, s * 0.05, 2.11), (c * rng.uniform(0.15, 0.22), s * rng.uniform(0.15, 0.22), rng.uniform(2.70, 2.84)),
              0.052, 0.045, seg=6, sections=1, end0='none', end1='dark')
    hx, hy = math.cos(0.8) * (radius(2.60) + 0.03), math.sin(0.8) * (radius(2.60) + 0.03)
    for i in range(8):
        k.box((hx, hy, 2.56 - 0.055 * i), (0.022, 0.007, 0.06), 'OP_Iron', bevel=0.002,
              rot=Matrix.Rotation(0.8 + math.radians(90 * (i % 2)), 4, 'Z'))


def pennant_line(k):
    """ASSET-012. A sagging 4 m rope with seven ragged pennants. Origin: midway between the rope ends, at their height."""
    rng = k.rng
    k.rope(sag_points((-2, 0, 0), (2, 0, 0), 0.40, n=16), 0.014)
    for sx in (-1, 1):
        k.blob('OP_Rope', place((sx * 1.97, 0, 0.0), scale=(0.04, 0.035, 0.035)), subdiv=1)
        k.rope([V((sx * 1.95, 0, -0.01)), V((sx * 1.93, 0.01, -0.12)), V((sx * 1.94, 0.0, -0.22))], 0.011)

    def at(f):
        return V((-2 + 4 * f, 0, -0.40 * 4 * f * (1 - f)))
    for i in range(7):
        f = (i + 1) / 8 + rng.uniform(-0.012, 0.012)
        p, t = at(f), (at(f + 0.01) - at(f - 0.01)).normalized()
        torn = i in (2, 5)
        length = rng.uniform(0.34, 0.47) * (0.62 if torn else 1.0)
        grid = []
        for a in range(5):
            s, row = a / 4, []
            for b in range(3):
                w = 0.25 * (1 - (0.55 if torn else 0.93) * s)
                q = p + t * ((b / 2 - 0.5) * w) + V((0, (0.11 * math.sin(s * 2.6 + i * 1.3) + 0.07 * (b / 2 - 0.5) * math.sin(i * 2.1)) * s,
                                                    0.018 - length * s))
                if torn and a == 4:
                    q.z += 0.07 if b == 1 else rng.uniform(-0.03, 0.02)
                row.append(q)
            grid.append(row)
        k.sheet(grid, 'OP_ClothTint', thick=0.006, sharp=60.0)
