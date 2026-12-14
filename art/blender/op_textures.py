"""Outposts war-camp kit: the shared textures, written in numpy (art-pipeline step 3). No Blender needed:

    <blender>/5.3/python/bin/python.exe -I op_textures.py <ABSOLUTE out dir>

Per material: <name>_d.png (albedo, sRGB), <name>_n.png (normal, linear, +Y up as Unity and Blender read it) and
<name>_m.png (metallic in R, smoothness in A, linear). Seamless and deterministic (fixed seeds); every tiling texture is
proofed 3 x 3 in proof_tiling.png and its seam is MEASURED (seam ratio in textures.json: the step across the wrap edge
over the largest step between any two neighbouring lines inside; at or under 1 means the edge is no worse than inside).

Row 0 of every array is v = 0 (the bottom); save_png flips it for the file.
"""
import json
import os
import struct
import sys
import zlib

import numpy as np

RAVEN = [(0.07, 0.0), (0.09, 0.14), (0.14, 0.20), (0.36, 0.205), (0.21, 0.30), (0.13, 0.36), (0.02, 0.42), (-0.10, 0.38),
         (-0.15, 0.27), (-0.21, 0.20), (-0.12, 0.17), (-0.17, 0.08), (-0.09, 0.07), (-0.07, 0.0)]


def save_png(path, arr):
    arr = np.ascontiguousarray(arr[::-1])
    h, w, c = arr.shape
    raw = np.hstack([np.zeros((h, 1), np.uint8), arr.reshape(h, w * c)]).tobytes()

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2 if c == 3 else 6, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))


def grid(n, m=None):
    m = m or n
    return np.meshgrid((np.arange(n) + 0.5) / n, (np.arange(m) + 0.5) / m)


def pnoise(n, scale, seed, aniso=(1.0, 1.0), m=None):
    """Tileable smooth noise in 0..1. scale = cut-off in cycles per tile; aniso > 1 stretches features along that axis."""
    m = m or n
    r = np.random.default_rng(seed).standard_normal((m, n))
    fx, fy = np.meshgrid(np.fft.fftfreq(n) * n, np.fft.fftfreq(m) * m)
    out = np.real(np.fft.ifft2(np.fft.fft2(r) * np.exp(-((fx * aniso[0]) ** 2 + (fy * aniso[1]) ** 2) / scale ** 2)))
    return (out - out.min()) / np.ptp(out)


def voronoi(n, cells, seed):
    pts = np.random.default_rng(seed).random((cells, 2))
    u, v = grid(n)
    d1, d2 = np.full((n, n), 9.0), np.full((n, n), 9.0)
    for px, py in pts:
        dx, dy = np.abs(u - px), np.abs(v - py)
        d = np.hypot(np.minimum(dx, 1 - dx), np.minimum(dy, 1 - dy))
        d2 = np.where(d < d1, d1, np.minimum(d2, d))
        d1 = np.minimum(d1, d)
    return d1, d2


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def ramp(t, stops):
    """t in 0..1 -> sRGB colour (0..255 floats) along evenly spaced stops."""
    t = np.clip(t, 0, 1) * (len(stops) - 1)
    i = np.minimum(t.astype(int), len(stops) - 2)
    f = (t - i)[..., None]
    s = np.array(stops, float)
    return s[i] * (1 - f) + s[i + 1] * f


def mix(col, other, w):
    return col * (1 - w[..., None]) + np.array(other, float) * w[..., None]


def normal_map(h, strength, h2=None, strength2=0.0):
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    if h2 is not None:                                                       # a second, broad height: cloth folds
        gx += (np.roll(h2, -1, 1) - np.roll(h2, 1, 1)) * 0.5 * strength2
        gy += (np.roll(h2, -1, 0) - np.roll(h2, 1, 0)) * 0.5 * strength2
    length = np.sqrt(gx * gx + gy * gy + 1)
    return np.stack([-gx / length, -gy / length, 1 / length], -1) * 0.5 + 0.5


def weave(n, m, threads_u, threads_v, seed):
    """Plain weave: height 0..1 and a per-thread shade 0..1."""
    rng = np.random.default_rng(seed)
    u, v = grid(n, m)
    a, b = u * threads_u, v * threads_v
    ia, ib = np.floor(a).astype(int) % threads_u, np.floor(b).astype(int) % threads_v
    over = ((ia + ib) % 2) == 1
    ru, rv = rng.random(threads_u), rng.random(threads_v)
    h = np.where(over, np.abs(np.sin(np.pi * a)) * (0.7 + 0.3 * ru[ia]), np.abs(np.sin(np.pi * b)) * (0.7 + 0.3 * rv[ib]))
    return h, np.where(over, ru[ia], rv[ib])


def timber(n=1024):
    s1, s2 = pnoise(n, 90, 11, (1, 16)), pnoise(n, 220, 12, (1, 12))
    s3, blot = pnoise(n, 30, 13, (1, 6)), pnoise(n, 9, 14, (1, 5))
    h = 0.45 * s1 + 0.25 * s2 + 0.30 * s3
    h = (h - h.min()) / np.ptp(h)
    crack = np.clip(1 - np.abs(s1 - 0.5) / 0.012, 0, 1) * smoothstep(0.50, 0.60, pnoise(n, 8, 15, (1, 3)))
    tar = smoothstep(0.45, 0.95, blot)
    col = ramp(h, [(34, 24, 18), (62, 43, 31), (90, 64, 46)])
    col = mix(col, (26, 22, 19), 0.45 * tar) * (1 - 0.6 * crack[..., None])
    return col, normal_map(h - 0.5 * crack, 4.0), np.zeros((n, n)), 0.16 + 0.26 * tar


def timber_end(n=512):
    u, v = grid(n)
    r = np.hypot(u - 0.5, v - 0.5) + (pnoise(n, 4, 21) - 0.5) * 0.04
    w = np.clip(1 - r / 0.46, 0, 1) ** 0.7
    rings = 0.5 + 0.5 * np.sin(2 * np.pi * r / 0.012 + 6 * pnoise(n, 3, 22))
    grain = pnoise(n, 60, 23, (1, 8))
    t = 0.5 + (rings - 0.5) * 0.95 * w + (grain - 0.5) * 0.30
    ang = np.arctan2(v - 0.5, u - 0.5)
    crack = np.zeros((n, n))
    for a0, length in ((0.6, 0.20), (2.9, 0.16), (4.4, 0.22)):
        crack += np.exp(-((np.sin(ang - a0) * r) / 0.004) ** 2) * (np.cos(ang - a0) > 0) * np.clip(1 - r / length, 0, 1)
    crack = np.clip(crack, 0, 1) * w
    col = ramp(t, [(126, 88, 52), (190, 150, 100), (222, 190, 140)]) * (1 - 0.5 * crack[..., None])
    return col, normal_map(t - 0.6 * crack, 2.5), np.zeros((n, n)), np.full((n, n), 0.10)


def canvas(n=1024):
    h, shade = weave(n, n, 256, 256, 31)
    t = 0.78 * h + 0.22 * shade
    # UNDYED since 2026-12-06: the code tints tent canvas (default oxblood), so the texture carries light and dark only.
    col = ramp(t, [(150, 146, 138), (196, 192, 182), (224, 220, 210)])
    col = mix(col, (240, 236, 228), 0.24 * smoothstep(0.25, 0.95, pnoise(n, 1.6, 32)))        # sun-faded
    col = mix(col, (92, 88, 84), 0.20 * smoothstep(0.25, 0.95, pnoise(n, 1.8, 33)))           # soot and damp
    col *= (0.93 + 0.07 * pnoise(n, 60, 34))[..., None]
    folds = 0.65 * pnoise(n, 7, 35, (1, 3)) + 0.35 * pnoise(n, 16, 36, (1, 2.5))      # hanging folds, long up the cloth
    col *= (0.84 + 0.16 * folds)[..., None]
    return col, normal_map(h, 1.6, folds, 70.0), np.zeros((n, n)), np.full((n, n), 0.07)


def cloth_tint(n=512):
    h, shade = weave(n, n, 128, 128, 81)
    col = ramp(0.7 * h + 0.3 * shade, [(174, 168, 152), (206, 200, 184), (226, 222, 208)])
    col = mix(col, (176, 166, 144), 0.16 * smoothstep(0.30, 0.95, pnoise(n, 2.5, 82)))
    folds = pnoise(n, 6, 83, (1, 3))
    col *= (0.88 + 0.12 * folds)[..., None]
    return col, normal_map(h, 1.6, folds, 30.0), np.zeros((n, n)), np.full((n, n), 0.07)


def hide(n=1024):
    mott, hair, fine = pnoise(n, 6, 41), pnoise(n, 140, 42, (1, 10)), pnoise(n, 300, 43, (1, 4))
    d1, d2 = voronoi(n, 26, 44)
    crease = np.clip(1 - (d2 - d1) / 0.010, 0, 1) * smoothstep(0.45, 0.75, pnoise(n, 5, 45))
    t = 0.45 * mott + 0.35 * hair + 0.20 * fine
    t = (t - t.min()) / np.ptp(t)
    col = ramp(t, [(92, 58, 32), (140, 94, 54), (176, 128, 80)]) * (1 - 0.16 * crease[..., None])
    return col, normal_map(0.6 * hair + 0.4 * fine - 0.25 * crease, 2.5), np.zeros((n, n)), 0.16 + 0.10 * mott


def rope(n=512):
    u, v = grid(n)
    strand = np.abs(np.sin(np.pi * (8 * u + 16 * v))) ** 0.7
    t = 0.75 * strand + 0.25 * pnoise(n, 120, 51)
    col = ramp(t, [(88, 70, 42), (158, 136, 88), (196, 176, 124)])
    return col, normal_map(strand, 3.0), np.zeros((n, n)), np.full((n, n), 0.08)


def iron(n=512):
    d1, _ = voronoi(n, 110, 61)
    hh = 1 - 0.6 * np.exp(-(d1 / 0.04) ** 2)
    rust = smoothstep(0.62, 0.80, pnoise(n, 7, 62) * 0.7 + pnoise(n, 40, 63) * 0.3)
    t = 0.6 * hh + 0.4 * pnoise(n, 25, 64)
    col = mix(ramp(t, [(24, 24, 27), (42, 42, 46), (60, 60, 64)]), (98, 52, 30), 0.8 * rust)
    return col, normal_map(hh + 0.15 * pnoise(n, 80, 65), 3.0), 0.9 * (1 - rust) + 0.1, 0.42 * (1 - rust) + 0.12 * rust


def bone(n=512):
    streak, mott = pnoise(n, 100, 71, (1, 14)), pnoise(n, 5, 72)
    pores = smoothstep(0.76, 0.82, pnoise(n, 180, 73))
    crack = np.clip(1 - np.abs(pnoise(n, 40, 74, (1, 8)) - 0.5) / 0.010, 0, 1) * smoothstep(0.58, 0.66, pnoise(n, 6, 75))
    col = ramp(0.6 * streak + 0.4 * mott, [(170, 148, 106), (206, 192, 156), (232, 224, 198)])
    col *= (1 - 0.35 * pores - 0.5 * crack)[..., None]
    return col, normal_map(streak - 0.5 * pores - 0.6 * crack, 2.0), np.zeros((n, n)), np.full((n, n), 0.28)


def inside_polygon(x, y, pts):
    inside = np.zeros(x.shape, bool)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1]):
        cross = ((y0 > y) != (y1 > y)) & (x < (x1 - x0) * (y - y0) / (y1 - y0 + 1e-12) + x0)
        inside ^= cross
    return inside


def banner(w=512, h=1024):
    """The standard's cloth, NOT tiling: u across its 1.2 m, v up its 2.69 m. Pale linen with a raven in dark ink; the code tints it."""
    hh, shade = weave(w, h, 96, 216, 91)
    col = ramp(0.5 * hh + 0.5 * shade, [(176, 170, 154), (208, 202, 186), (228, 224, 210)])
    u, v = grid(w, h)
    scale = 1.55
    px, py = (u - 0.5) * 1.2 / scale + 0.075, (v - 0.66) * 2.69 / scale + 0.21
    ink = inside_polygon(px, py, RAVEN).astype(float)
    eye = np.hypot(px - 0.115, py - 0.305) < 0.022
    ink[eye] = 0.0
    for _ in range(2):
        ink = (ink + np.roll(ink, 1, 0) + np.roll(ink, -1, 0) + np.roll(ink, 1, 1) + np.roll(ink, -1, 1)) / 5
    side = np.abs(u - 0.5)
    ink = np.maximum(ink, 0.8 * ((side > 0.40) & (side < 0.435)))
    ink = np.maximum(ink, 0.8 * ((v > 0.925) & (v < 0.950)))
    for cx in (0.30, 0.50, 0.70):                                            # three lozenges under the raven
        ink = np.maximum(ink, 0.8 * ((np.abs(u - cx) * 1.2 + np.abs(v - 0.475) * 2.69) < 0.055))
    ink *= 0.80 + 0.20 * pnoise(w, 40, 92, m=h)
    col = mix(col, (36, 30, 28), ink)
    grime = np.clip((0.55 - v) / 0.55, 0, 1) ** 1.5
    col *= (1 - 0.35 * grime - 0.12 * smoothstep(0.5, 0.9, pnoise(w, 4, 93, m=h)))[..., None]
    folds = pnoise(w, 5, 94, (1, 4), m=h)
    col *= (0.88 + 0.12 * folds)[..., None]
    return col, normal_map(hh, 1.6, folds, 36.0), np.zeros((h, w)), np.full((h, w), 0.07)


TEXTURES = [("op_timber", timber, True), ("op_timberend", timber_end, True), ("op_canvas", canvas, True),
            ("op_hide", hide, True), ("op_rope", rope, True), ("op_iron", iron, True), ("op_bone", bone, True),
            ("op_clothtint", cloth_tint, True), ("op_banner", banner, False)]


def seam_ratio(a):
    """Step across the wrap edge over the largest step between any two neighbouring lines. At or under 1: no worse than inside."""
    rows = np.abs(a[0] - a[-1]).mean() / max(1e-9, np.abs(a[1:] - a[:-1]).mean((1, 2)).max())
    cols = np.abs(a[:, 0] - a[:, -1]).mean() / max(1e-9, np.abs(a[:, 1:] - a[:, :-1]).mean((0, 2)).max())
    return round(float(max(rows, cols)), 2)


def main():
    out = os.path.abspath(sys.argv[1])
    os.makedirs(out, exist_ok=True)
    report, cells = [], []
    for name, fn, tiles in TEXTURES:
        col, nrm, metal, smooth = fn()
        d = np.clip(col, 0, 255).astype(np.uint8)
        n8 = np.clip(nrm * 255, 0, 255).astype(np.uint8)
        m8 = np.zeros(d.shape[:2] + (4,), np.uint8)
        m8[..., 0], m8[..., 3] = np.clip(metal * 255, 0, 255), np.clip(smooth * 255, 0, 255)
        sizes = {}
        for tag, arr in (("d", d), ("n", n8), ("m", m8)):
            p = os.path.join(out, f"{name}_{tag}.png")
            save_png(p, arr)
            sizes[tag] = os.path.getsize(p)
        h, w = d.shape[:2]
        ratio = seam_ratio(d.astype(float)) if tiles else None
        report.append({"name": name, "width": w, "height": h, "tiles": tiles, "seam_ratio": ratio, "bytes": sizes,
                       "mean_albedo": [int(x) for x in d.reshape(-1, 3).mean(0)], "smoothness": [round(float(smooth.min()), 2), round(float(smooth.max()), 2)],
                       "metallic": [round(float(np.min(metal)), 2), round(float(np.max(metal)), 2)]})
        print(f"OP_TEX {name} {w}x{h} tiles={tiles} seam_ratio={ratio} mean_albedo={report[-1]['mean_albedo']}")
        cell = np.full((384, 384, 3), 255, np.uint8)
        if tiles:
            t3 = np.tile(d, (3, 3, 1)).astype(float)
            k = t3.shape[0] // 384
            cell = t3.reshape(384, k, 384, k, 3).mean((1, 3)).astype(np.uint8)
        else:
            small = d[::3, ::3]                                             # the banner, whole, at a third
            cell[:small.shape[0], 100:100 + small.shape[1]] = small
        cells.append(cell)
    while len(cells) % 3:
        cells.append(np.full((384, 384, 3), 255, np.uint8))
    rows = [np.hstack(cells[i:i + 3]) for i in range(0, len(cells), 3)]
    save_png(os.path.join(out, "proof_tiling.png"), np.vstack(rows[::-1]))
    json.dump(report, open(os.path.join(out, "textures.json"), "w"), indent=1)
    print("OP_DONE")


if __name__ == "__main__":       # imported by op_rack_textures.py (0.3.0) for its helpers
    main()
