"""Outposts war-camp kit, shape pass: the camp pieces (cards ASSET-006 to ASSET-009).

Front is -y. Canvas is always a closed solid sheet, so it is seen from inside a tent as well as outside.
"""
import math

from mathutils import Matrix, Vector

from op_common import V, place, rot_to, tube_bm


def lin(a, b, n):
    return [a + (b - a) * i / (n - 1) for i in range(n)]


def antlers(k, at):
    m = place(at)
    for sx in (-1, 1):
        beam = [V((sx * 0.03, 0, 0.0)), V((sx * 0.17, -0.02, 0.11)), V((sx * 0.33, -0.03, 0.29)), V((sx * 0.41, 0.0, 0.52)),
                V((sx * 0.37, 0.04, 0.72))]
        k.emit(tube_bm(beam, [0.034, 0.030, 0.025, 0.018, 0.011], 6, cap0=True, cap1=False, tip1=V((sx * 0.33, 0.06, 0.84))),
               'OP_Bone', xf=m, sharp=70.0)
        for i, d in ((1, (sx * 0.02, -0.11, 0.17)), (2, (sx * 0.11, -0.07, 0.20)), (3, (-sx * 0.07, -0.06, 0.20))):
            b = beam[i]
            k.emit(tube_bm([b, b + V(d) * 0.6], [0.017, 0.011], 5, cap0=False, cap1=False, tip1=b + V(d) * 1.3),
                   'OP_Bone', xf=m, sharp=70.0)


def horn(k, m, radius=0.17, a0=0.3, a1=2.2, mouth=0.034):
    """A drinking or sounding horn: an arc in the local XY plane, mouth at a0."""
    pts = [V((math.cos(a0 + (a1 - a0) * i / 5) * radius, math.sin(a0 + (a1 - a0) * i / 5) * radius, 0)) for i in range(6)]
    rad = [mouth * (1 - 0.78 * i / 5) for i in range(6)]
    tip = V((math.cos(a1 + 0.25) * radius * 0.97, math.sin(a1 + 0.25) * radius * 0.97, 0))
    k.emit(tube_bm(pts, rad, 7, cap0=True, cap1=False, tip1=tip), 'OP_Bone', xf=m, sharp=70.0)
    k.emit(tube_bm([pts[0] + (pts[0] - pts[1]) * 0.05, pts[0], pts[0].lerp(pts[1], 0.25)],
                   [mouth + 0.004, mouth + 0.006, mouth + 0.003], 7, cap0=False, cap1=False), 'OP_Iron', xf=m, sharp=70.0)


# ---- ASSET-006 ------------------------------------------------------------------------------------------------------
# A WALL tent since the fit test (op_fit.py, 2026-12-06): upright canvas walls 1.15 m high under the roof, because the
# game's bed rule casts rays that START 0.5 to 0.87 m from the sleep point. Under a slope that reaches the ground those
# starts fall outside the tent and the bed is "exposed" (measured: 11 of 17 rays blocked, 14 needed).
APEX, HALF, WALL, HEM = 3.05, 1.75, 1.15, 0.04
FOOT, CROSS = 1.55, 2.87
LH = 2.38          # half the tent's length: room for a bedroll and a chest in a row between the gable poles


def roofline(x):
    return APEX - abs(x) * (APEX - WALL) / HALF


def war_tent(k):
    """ASSET-006. Crossed gable poles and a ridge pole; canvas roof on upright walls; two front flaps drawn aside."""
    rng = k.rng
    yg = LH - 0.15
    for sy in (-1, 1):
        for sx, off in ((-1, 0.07), (1, -0.07)):
            y = sy * yg + off
            foot, cross = V((sx * FOOT, y, 0)), V((0, y, CROSS))
            d = (cross - foot).normalized()
            k.log(foot, cross + d * 0.46, 0.072, 0.05, seg=8, sections=3, bend=0.003, end0='dark', end1='point', tip=2.6)
        k.wrap((0, sy * yg, CROSS), (0, 1, 0), 0.10, 0.24, 'OP_Rope', thick=0.03, seg=8)
    k.log((0, -LH - 0.26, CROSS + 0.10), (0, LH + 0.26, CROSS + 0.11), 0.06, 0.056, seg=8, sections=3, bend=0.002)
    for sx in (-1, 1):                                                        # wall posts under the eaves
        for y in (-LH + 0.08, 0.0, LH - 0.08):
            k.log((sx * (HALF - 0.06), y, 0), (sx * (HALF - 0.06), y, WALL + 0.02), 0.042, 0.038, seg=6, sections=1,
                  end0='dark', end1='dark')

    slope = math.hypot(APEX - WALL, HALF)

    def roof(sgn, f, v):                                                      # f: 0 at the ridge, 1 at the eave
        bay = math.sin(2 * math.pi * v) ** 2                                 # 0 at the three posts, 1 mid-bay
        sag = (0.05 + 0.11 * bay) * math.sin(math.pi * f) + 0.012 * math.sin(2 * math.pi * 7 * v + 3 * f) * f
        z = APEX - (APEX - WALL) * f - (0.11 * bay if f > 0.999 else 0.0)
        return V((sgn * HALF * f - sgn * (APEX - WALL) / slope * sag, -LH + 2 * LH * v, z - HALF / slope * sag))

    def wall(sgn, h, v):                                                      # h: 1 at the eave, 0 at the hem
        bay = math.sin(2 * math.pi * v) ** 2
        bulge = (0.07 * bay + 0.018 * math.sin(2 * math.pi * 8 * v + 1.3)) * math.sin(math.pi * h)
        hem = 0.03 * math.sin(2 * math.pi * 5 * v + 0.7) * (1 - h)
        z = HEM + (WALL - HEM) * h - (0.11 * bay if h > 0.999 else 0.0)
        z += 0.03 * (0.5 + 0.5 * math.sin(2 * math.pi * 6 * v)) if h < 0.001 else 0.0
        return V((sgn * (HALF + 0.02 * (1 - h) + bulge + hem), -LH + 2 * LH * v, z))
    vs = lin(0, 1, 25)
    rows = [[wall(-1, h, v) for v in vs] for h in (0.0, 0.33, 0.66)]
    rows += [[roof(-1, f, v) for v in vs] for f in (1.0, 0.8, 0.6, 0.4, 0.2)]
    rows += [[roof(1, 0.0, v) for v in vs]]
    rows += [[roof(1, f, v) for v in vs] for f in (0.2, 0.4, 0.6, 0.8, 1.0)]
    rows += [[wall(1, h, v) for v in vs] for h in (0.66, 0.33, 0.0)]
    k.sheet(rows, 'OP_Canvas')
    for sx in (-1, 1):                                                        # six guy ropes from the eaves
        for y in (-LH + 0.08, 0.0, LH - 0.08):
            k.log((sx * (HALF + 0.38), y, 0.0), (sx * (HALF + 0.50), y + rng.uniform(-0.02, 0.02), 0.27), 0.03, 0.027, seg=5,
                  sections=1, end0='dark')
            k.rope([V((sx * (HALF + 0.01), y, WALL - 0.02)), V((sx * (HALF + 0.46), y, 0.19))], 0.011)
    out = V(((APEX - WALL) / slope, 0, HALF / slope))
    for sgn in (-1, 1):                                                       # sewn seams down each slope
        o = V((sgn * (APEX - WALL) / slope, 0, HALF / slope))
        for v in (1 / 6, 0.5, 5 / 6):
            k.sheet([[roof(sgn, f, v + dv) + o * 0.027 for dv in (-0.006, 0.006)] for f in lin(0.03, 0.97, 9)], 'OP_Canvas',
                    thick=0.010)
    # a patch on the right slope, standing proud of the canvas
    k.sheet([[roof(1, f, v) + out * 0.032 for v in lin(0.26, 0.36, 3)] for f in lin(0.40, 0.62, 3)], 'OP_Canvas', thick=0.008)

    yf = -LH - 0.02

    def flap(side, tied):
        grid = []
        for i in range(8):
            s, row = i / 7, []
            for j in range(6):
                c = j / 5
                xt = side * (HALF - 0.03) * (1 - c)
                top = V((xt, yf, roofline(xt) - 0.012))
                if tied:
                    bot = V((side * (HALF - 0.03 - 0.30 * c), yf - 0.10 * c, 0.05 + 0.95 * c ** 1.4))
                    p = top.lerp(bot, s)
                    p.z -= 0.22 * c * math.sin(math.pi * s)
                    p.y -= 0.10 * c * math.sin(math.pi * s)
                    p.x += side * 0.04 * math.sin(s * 9.0) * c
                else:
                    bot = V((side * (HALF - 0.03 - 0.55 * c), yf - 0.05 * c, 0.05))
                    p = top.lerp(bot, s)
                    p.y -= 0.09 * math.sin(math.pi * s) * math.sin(math.pi * c) + 0.03 * math.sin(c * 9.0) * s
                row.append(p)
            grid.append(row)
        k.sheet(grid, 'OP_Canvas')
    flap(-1, False)
    flap(1, True)
    tie = V((HALF - 0.33, yf - 0.10, 1.03))
    k.wrap(tie, (-0.35, 0, 1), 0.065, 0.06, 'OP_Rope', thick=0.016, seg=6)
    k.rope([tie, V((FOOT * (1 - 1.08 / CROSS), -yg - 0.07, 1.08))], 0.010)

    yb = LH + 0.02

    def back(x, s):
        fold = 0.06 * math.cos(x * 1.4) + 0.025 * math.sin(x * 9.0)
        return V((x, yb + fold * math.sin(math.pi * s), (roofline(x) - 0.012) * (1 - s) + 0.05 * s))
    k.sheet([[back(x, s) for x in lin(-(HALF - 0.03), HALF - 0.03, 17)] for s in lin(0, 1, 7)], 'OP_Canvas')
    for z in lin(0.35, 2.50, 8):                                             # the laced seam
        s = (APEX - z) / (APEX - 0.05)
        y = yb + 0.06 * math.sin(math.pi * s) + 0.03
        for sx in (-1, 1):
            k.tube([V((-sx * 0.07, y, z)), V((sx * 0.07, y + 0.004 * sx, z + 0.20))], 0.008, 'OP_Rope', seg=4)


# ---- ASSET-007 ------------------------------------------------------------------------------------------------------
def command_tent(k):
    """ASSET-007. A hipped pavilion on two centre poles and a ring of wall poles, its front lifted as an awning."""
    rng = k.rng
    x0, x1, y0, y1 = -3.0, 3.0, -1.5, 2.5
    eave, ry, rx, apex = 2.10, 0.5, 1.2, 3.58
    for sx in (-1, 1):
        k.log((sx * rx, ry, 0), (sx * rx, ry, 3.98), 0.09, 0.07, seg=8, sections=3, bend=0.002, end0='dark', end1='flat')
        antlers(k, (sx * rx, ry, 3.86))
        k.wrap((sx * rx, ry, 3.83), (0, 0, 1), 0.074, 0.11, 'OP_Hide', thick=0.022)
    k.log((-rx - 0.18, ry, 3.50), (rx + 0.18, ry, 3.50), 0.055, 0.05, seg=6, sections=2, bend=0.002)
    posts = [(x0, y0), (x1, y0), (x0, y1), (x1, y1), (-1.5, y0), (1.5, y0), (-1.0, y1), (1.0, y1), (x0, ry), (x1, ry)]
    for x, y in posts:
        k.log((x, y, 0), (x, y, eave + 0.02), 0.06, 0.052, seg=8, sections=2, bend=0.003, end0='dark', end1='flat')
        for z in (0.45, 1.05, 1.65):
            k.wrap((x, y, z + rng.uniform(-0.04, 0.04)), (0, 0, 1), 0.060, 0.05, 'OP_Rope', thick=0.012, seg=6)

    def perim(u):
        if u < 6:
            return x0 + u, y0
        if u < 10:
            return x1, y0 + (u - 6)
        if u < 16:
            return x1 - (u - 10), y1
        return x0, y1 - (u - 16)

    def column(j):
        x, y = perim(20.0 * (j % 60) / 60)
        ox = -1 if abs(x - x0) < 1e-6 else 1 if abs(x - x1) < 1e-6 else 0
        oy = -1 if abs(y - y0) < 1e-6 else 1 if abs(y - y1) < 1e-6 else 0
        front = oy == -1 and ox == 0
        lift = max(0.0, min(1.0, (1.80 - abs(x)) / 0.5)) if front else 0.0      # the awning: front lifted over the door
        ridge = V((max(-rx, min(rx, x * rx / 3.0)), ry + (y - ry) * 0.03, apex))
        uu = 20.0 * (j % 60) / 60
        near = min(abs((uu - pu + 10) % 20 - 10) for pu in (0, 1.5, 4.5, 6, 8, 10, 12, 14, 16, 18))
        slack = (1 - math.exp(-(near / 0.6) ** 2)) * (1 - lift)                # 0 at a post, 1 well between two; the awning is held taut
        edge = V((x + ox * 0.18, y + oy * (0.18 + 0.86 * lift), eave - 0.04 + 0.20 * lift - 0.12 * slack))
        col = []
        for s in (0.0, 0.2, 0.4, 0.6, 0.8, 1.0):
            p = ridge.lerp(edge, s)
            p.z -= (0.10 + 0.10 * slack) * math.sin(math.pi * s) + 0.015 * math.sin(j * 1.9) * math.sin(math.pi * s)
            col.append(p)
        col.append(edge + V((ox * 0.015, oy * 0.015, -0.03)))
        col.append(edge + V((ox * 0.03, oy * 0.03, -0.26 if j % 2 == 0 else -0.13)))
        return col
    cols = [column(j) for j in range(61)]
    k.sheet([[cols[j][i] for j in range(61)] for i in range(8)], 'OP_Canvas')

    def panel(a, b, out, slot='OP_Canvas', bottom=0.05, ragged=0.0):
        a, b, o = V((a[0], a[1], 0)), V((b[0], b[1], 0)), V((out[0], out[1], 0))
        grid = []
        for s in lin(0, 1, 5):
            row = []
            for c in lin(0, 1, 7):
                fold = 0.10 * math.sin(math.pi * c) + 0.022 * math.sin(2 * math.pi * 2.5 * c + a.x + a.y)
                p = a.lerp(b, c) + o * (fold * math.sin(math.pi * s) - 0.03)
                p.z = (eave - 0.05 - 0.12 * (1 - math.exp(-(min(c, 1 - c) * (b - a).length / 0.6) ** 2))) * (1 - s)
                p.z += (bottom + 0.03 * (0.5 + 0.5 * math.sin(7.0 * c + a.x)) + (rng.uniform(0, ragged) if s == 1 else 0)) * s
                row.append(p)
            grid.append(row)
        k.sheet(grid, slot)
    panel((x0, y0), (x0, ry), (-1, 0))
    panel((x0, ry), (x0, y1), (-1, 0))
    panel((x1, ry), (x1, y0), (1, 0))
    panel((x1, y1), (x1, ry), (1, 0))
    panel((-1.0, y1), (x0, y1), (0, 1))
    panel((x1, y1), (1.0, y1), (0, 1))
    panel((1.0, y1), (-1.0, y1), (0, 1), 'OP_Hide', bottom=0.10, ragged=0.14)   # the hide hung as a door
    k.log((-1.0, y1 - 0.01, 2.0), (1.0, y1 - 0.01, 2.0), 0.035, 0.032, seg=6, sections=1)
    panel((x0, y0), (-1.5, y0), (0, -1))
    panel((1.5, y0), (x1, y0), (0, -1))
    for sx in (-1, 1):                                                        # door drapes, tied back to the door posts
        grid = []
        for s in lin(0, 1, 7):
            row = []
            for c in lin(0, 1, 4):
                top = V((sx * (1.5 - 0.55 * c), y0 - 0.04, eave - 0.05))
                bot = V((sx * (1.5 - 0.20 * c), y0 - 0.04 - 0.04 * c, 0.06))
                p = top.lerp(bot, s)
                p.x += sx * 0.28 * c * math.sin(math.pi * s) ** 2 * (1 - 0.35 * s)
                row.append(p)
            grid.append(row)
        k.sheet(grid, 'OP_Canvas')
        k.wrap((sx * 1.44, y0 - 0.05, 1.02), (0, 0, 1), 0.085, 0.05, 'OP_Rope', thick=0.014, seg=6)
    for sx in (-1, 1):                                                        # the spear-poles holding the awning
        k.spear((sx * 1.36, y0 - 1.0, 0.0), (sx * 1.36, y0 - 1.02, 2.72), r=0.034)
    # inside: a trestle map table and a hanging lamp
    ty = 1.35
    k.box((0, ty, 0.86), (1.70, 0.80, 0.05), 'OP_Timber', bevel=0.010)
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.log((sx * 0.62, ty + sy * 0.36, 0), (sx * 0.62, ty + sy * 0.09, 0.835), 0.034, 0.03, seg=6, sections=1, end0='dark',
                  end1='none')
        k.log((sx * 0.62, ty - 0.24, 0.36), (sx * 0.62, ty + 0.24, 0.36), 0.024, 0.022, seg=5, sections=1)
    k.box((-0.10, ty - 0.02, 0.889), (0.95, 0.60, 0.008), 'OP_Hide', rot=Matrix.Rotation(0.14, 4, 'Z'))
    k.box((0.32, ty + 0.12, 0.905), (0.05, 0.05, 0.03), 'OP_Timber', bevel=0.006)
    k.box((-0.38, ty - 0.14, 0.905), (0.05, 0.05, 0.03), 'OP_Bone', bevel=0.006)
    horn(k, place((0.62, ty - 0.18, 0.92), rz=0.6), radius=0.15)
    for i in range(8):
        k.box((0, ry, 3.42 - 0.055 * i), (0.020, 0.007, 0.06), 'OP_Iron', bevel=0.002,
              rot=Matrix.Rotation(math.radians(90 * (i % 2)), 4, 'Z'))
    k.lathe([(0, 0.0), (0.07, 0.0), (0.09, 0.03), (0.09, 0.20), (0.05, 0.27), (0.012, 0.31), (0, 0.31)], 'OP_Iron', seg=8,
            xf=place((0, ry, 2.70)))


# ---- ASSET-008 ------------------------------------------------------------------------------------------------------
def bedroll(k):
    """ASSET-008. A fur over a canvas groundsheet, one corner folded back, a rolled-hide pillow, boots and a horn."""
    rng = k.rng
    k.sheet([[V((-0.5 + 1.0 * j / 4 + rng.uniform(-0.012, 0.012), -1.05 + 2.1 * i / 8 + rng.uniform(-0.012, 0.012),
                 0.016 + rng.uniform(0, 0.004))) for j in range(5)] for i in range(9)], 'OP_Canvas', thick=0.012)
    a = V((0.07, -0.80, 0))
    d = (V((0.37, -0.40, 0)) - a).normalized()
    fur = []
    for i in range(13):
        v, row = i / 12, []
        y = -0.80 + 1.50 * v
        for j in range(7):
            c = j / 6
            x = (2 * c - 1) * 0.37 * (1 + 0.05 * math.sin(y * 7.0) + rng.uniform(-0.02, 0.02))
            puff = (1 - abs(2 * c - 1) ** 3) * (1 - abs(2 * v - 1) ** 6)
            p = V((x, y + rng.uniform(-0.012, 0.012), 0.06 + 0.05 * puff + rng.uniform(0, 0.010)))
            q = V((p.x, p.y, 0)) - a
            if d.x * q.y - d.y * q.x < 0:                                    # the corner folded back over the fur
                q = d * (2 * q.dot(d)) - q
                p = V((a.x + q.x, a.y + q.y, p.z + 0.075))
            row.append(p)
        fur.append(row)
    k.sheet(fur, 'OP_Hide', thick=0.03, sharp=65.0)
    k.tube([V((x, 0.87, 0.135)) for x in (-0.30, -0.20, 0.0, 0.20, 0.30)], [0.085, 0.11, 0.118, 0.11, 0.085], 'OP_Hide', seg=8)
    for sx in (-1, 1):
        k.wrap((sx * 0.17, 0.87, 0.135), (1, 0, 0), 0.108, 0.03, 'OP_Rope', thick=0.012)
    for bx, by, rz, fallen in ((-0.31, -0.93, 0.3, False), (-0.10, -0.95, -0.5, True)):
        m = place((bx, by, 0.025), rz=rz)
        if fallen:
            m = m @ place((0, 0, 0.045), ry=math.radians(84))
        k.emit(tube_bm([V((0, 0, 0.03)), V((0, 0, 0.14)), V((0, 0.005, 0.27))], [0.045, 0.042, 0.052], 7), 'OP_Hide', xf=m)
        k.blob('OP_Hide', m @ place((0, -0.07, 0.04), scale=(0.05, 0.125, 0.042)), subdiv=2, sharp=70.0)
    horn(k, place((0.29, 0.42, 0.155), rz=1.2), radius=0.15)


# ---- ASSET-009 ------------------------------------------------------------------------------------------------------
def supply_cache(k):
    """ASSET-009. Two crates and a barrel on a sledge, half under a roped-down tarp; a sack beside it."""
    rng = k.rng
    deck = 0.13
    runner = [(0.86, 0.0), (0.86, 0.10), (-0.68, 0.10), (-0.86, 0.25), (-0.94, 0.215), (-0.77, 0.03), (-0.70, 0.0)]
    for sy in (-1, 1):
        k.plate(runner, 0.07, 'OP_Timber', xf=place((0, sy * 0.42, 0), rx=math.radians(90)))
    for i in range(5):
        k.box((-0.55 + 0.33 * i, 0, deck - 0.015), (0.11, 0.98 + rng.uniform(-0.04, 0.04), 0.03), 'OP_Timber', bevel=0.005)
    ax = -0.28                                                                # crate A
    k.box((ax, 0, deck + 0.30), (0.80, 0.70, 0.60), 'OP_Timber', bevel=0.012)
    for sy in (-1, 1):
        for z in (0.10, 0.50):
            k.box((ax, sy * 0.358, deck + z), (0.82, 0.018, 0.09), 'OP_Timber', bevel=0.004)
        for sx in (-1, 1):
            k.box((ax + sx * 0.365, sy * 0.360, deck + 0.30), (0.09, 0.022, 0.60), 'OP_Timber', bevel=0.004)
    m = place((-0.36, 0.02, deck + 0.60), rz=0.25)                            # crate B, lid ajar
    k.box((0, 0, 0.20), (0.55, 0.50, 0.40), 'OP_Timber', xf=m, bevel=0.010)
    k.box((0, -0.25, 0.02), (0.57, 0.52, 0.04), 'OP_Timber', xf=m @ place((0, 0.25, 0.40), rx=math.radians(-24)), bevel=0.008)
    k.box((0, -0.257, 0.29), (0.05, 0.012, 0.11), 'OP_Iron', xf=m, bevel=0.003)
    k.box((0, -0.262, 0.36), (0.075, 0.022, 0.03), 'OP_Iron', xf=m, bevel=0.004)
    bx = 0.50                                                                 # the barrel
    prof = [(0, 0), (0.255, 0), (0.295, 0.20), (0.31, 0.42), (0.295, 0.64), (0.255, 0.84), (0.235, 0.84), (0.235, 0.805), (0, 0.805)]
    bm_ = place((bx, 0, deck))
    k.lathe(prof, 'OP_Timber', seg=12, xf=bm_, uv='cyl')
    for z, r in ((0.09, 0.275), (0.30, 0.304), (0.54, 0.304), (0.75, 0.275)):
        k.lathe([(r + 0.001, z - 0.022), (r + 0.014, z - 0.022), (r + 0.014, z + 0.022), (r + 0.001, z + 0.022)], 'OP_Iron',
                seg=12, xf=bm_, closed=True, uv='cyl')

    def height(x, y):
        d = max(0.0, math.hypot(x - bx, y) - 0.33)
        best = deck + 0.875 - 1.9 * d
        dx, dy = max(-0.72 - x, 0.0, x - 0.16), max(-0.39 - y, 0.0, y - 0.39)      # clear of the crate's battens
        best = max(best, deck + 0.625 - 1.9 * math.hypot(dx, dy))
        return max(best, deck + 0.02 if abs(y) < 0.50 and x < 0.86 else 0.05)
    k.sheet([[V((x, y, height(x, y) + rng.uniform(0, 0.006))) for x in lin(-0.10, 1.02, 13)] for y in lin(-0.66, 0.66, 13)],
            'OP_Canvas', thick=0.012, sharp=60.0)
    for x in (0.26, 0.74):
        pts = [V((x, sy_, 0.06)) for sy_ in (-0.56,)] + [V((x, y, height(x, y) + 0.024)) for y in lin(-0.66, 0.66, 12)] + [V((x, 0.56, 0.06))]
        k.rope(pts, 0.012)

    def sack(co):
        x, y, z = co
        h = (z * 0.5 + 0.5)
        return (x * 0.19 * (0.75 + 0.5 * h * (1 - h) * 2), y * 0.15 * (0.75 + 0.5 * h * (1 - h) * 2), h ** 0.85 * 0.42)
    sm = place((0.16, -0.63, 0.0), ry=0.12, rz=0.4)
    k.blob('OP_Hide', sm, subdiv=2, shape=sack, jitter=0.006, sharp=70.0)
    k.lathe([(0, 0.40), (0.05, 0.40), (0.035, 0.44), (0.07, 0.50), (0, 0.49)], 'OP_Hide', seg=7, xf=sm)
    k.wrap(sm @ V((0, 0, 0.44)), (0.12, 0, 1), 0.036, 0.03, 'OP_Rope', thick=0.012, seg=6)
