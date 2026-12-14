"""ASSET-010 Weapon Rack v2, art step 3: the rack's own battle-worn textures, three treatments (seeds 11, 23, 37).

    <blender>/5.3/python/bin/python.exe -I op_rack_textures.py <ABSOLUTE art\\textures dir>

The owner picked round 3's heavy-wear shape (2026-12-13) and his words are the brief: "add more realism, thicken the wood,
make it look more like war town wood pieces then rounded rounds" (war-torn timber) and "i like it but the wood needs wear n
tear like its battle worn". The shape's wear is subtle from a few metres, so the textures carry the battle-worn look.

Built on the kit's own recipes (op_textures.py: timber, timber_end, rope, iron), so the rack sits beside the tents and the
cache, then worn: weathered and split grain, grime in the low places, scorch, stains on the cut faces, frayed rope, pitted and
rusted iron. One set per treatment in <dir>/rack_t<seed>/: op_racktimber, op_rackend, op_rackrope, op_rackiron (each _d _n _m,
the kit's layout: albedo sRGB, normal linear, metallic in R and smoothness in A). Seamless; seams measured as op_textures does.
"""
import json
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import op_textures as OT  # noqa: E402

TREATMENTS = {
    11: {"title": "weathered", "bleach": 0.38, "grime": 0.18, "scorch": 0.00, "splits": 0.62, "stain": 0.12, "rust": 0.30, "fray": 0.25,
         "stain_col": (58, 40, 30)},
    23: {"title": "grimed and stained", "bleach": 0.10, "grime": 0.65, "scorch": 0.22, "splits": 0.54, "stain": 0.58, "rust": 0.55, "fray": 0.45,
         "stain_col": (44, 30, 24)},
    37: {"title": "scorched and bloodied", "bleach": 0.08, "grime": 0.50, "scorch": 0.72, "splits": 0.50, "stain": 0.78, "rust": 0.75, "fray": 0.60,
         "stain_col": (62, 20, 16)},
}


def char_pattern(n, seed):
    """Alligator char: dark cells split by deep cracks (Voronoi edges), for the scorched parts."""
    d1, d2 = OT.voronoi(n, 160, seed)
    edge = np.clip(1 - (d2 - d1) / 0.012, 0, 1)
    return edge


def timber(tr, seed, n=1024):
    col, nrm, metal, smooth = OT.timber(n)                                     # the kit's timber, as approved
    s_grain = OT.pnoise(n, 90, seed + 1, (1, 16))
    # deeper splits along the grain
    split = np.clip(1 - np.abs(s_grain - 0.5) / 0.010, 0, 1) * OT.smoothstep(tr["splits"], tr["splits"] + 0.08, OT.pnoise(n, 6, seed + 2, (1, 3)))
    # sun-bleach: grey-silver on the raised grain
    bleach = tr["bleach"] * (0.6 + 0.4 * OT.pnoise(n, 3, seed + 3))
    grey = col.mean(-1, keepdims=True) * 0.55 * np.array([1.04, 1.02, 1.0]) + 74          # silver-grey, sun-bleached
    col = col * (1 - bleach[..., None]) + grey * bleach[..., None]
    # grime: dark, settled in broad low places and streaked along the grain
    g = OT.smoothstep(0.45, 0.90, 0.6 * OT.pnoise(n, 4, seed + 4) + 0.4 * OT.pnoise(n, 30, seed + 5, (1, 10)))
    col = OT.mix(col, (22, 18, 15), tr["grime"] * g)
    # scorch: charred zones, near black with an ember-brown rim, and the char's cracked cells
    # char follows the grain (fire runs up a beam), in long tongues, not spots
    sc = OT.smoothstep(1 - tr["scorch"] * 0.8, 1.04 - tr["scorch"] * 0.55, 0.75 * OT.pnoise(n, 1.6, seed + 6, (1, 4)) + 0.25 * OT.pnoise(n, 12, seed + 9, (1, 8))) if tr["scorch"] > 0 else np.zeros((n, n))
    rim = np.clip(sc * (1 - sc) * 4, 0, 1)
    ch = char_pattern(n, seed + 7)
    col = OT.mix(col, (70, 38, 20), 0.55 * rim)
    col = OT.mix(col, (14, 12, 11), 0.92 * sc) * (1 - 0.35 * (ch * sc))[..., None]
    # stains: dark blotches (wet, old blood on the bloodied treatment)
    st = OT.smoothstep(0.72, 0.90, OT.pnoise(n, 7, seed + 8, (1, 6))) * tr["stain"]       # streaks run down the grain
    col = OT.mix(col, tr["stain_col"], st)
    col *= (1 - 0.65 * split)[..., None]
    h = (nrm[..., 0] * 0 + OT.pnoise(n, 90, 11, (1, 16)) * 0.45 + OT.pnoise(n, 30, 13, (1, 6)) * 0.30) - 0.7 * split + 0.25 * ch * sc
    smooth = smooth * (1 - 0.5 * g) * (1 - 0.6 * sc) + 0.10 * sc
    return col, OT.normal_map(h, 5.0), np.zeros((n, n)), np.clip(smooth, 0.04, 0.45)


def timber_end(tr, seed, n=512):
    col, nrm, metal, smooth = OT.timber_end(n)
    st = OT.smoothstep(0.62, 0.90, 0.7 * OT.pnoise(n, 4, seed + 21, (1, 4)) + 0.3 * OT.pnoise(n, 30, seed + 24)) * (0.3 + tr["stain"])
    col = OT.mix(col, tr["stain_col"], np.clip(st, 0, 0.75))                  # the fresh cut faces take the stains first
    g = OT.smoothstep(0.40, 0.95, OT.pnoise(n, 3, seed + 22))
    col = OT.mix(col, (70, 52, 36), 0.35 * g + 0.25 * tr["bleach"])          # old cuts darken and grey, never stay fresh-white
    if tr["scorch"] > 0:
        sc = OT.smoothstep(0.85 - tr["scorch"] * 0.5, 0.95, OT.pnoise(n, 3, seed + 23))
        col = OT.mix(col, (16, 13, 11), 0.9 * sc)
    return col, nrm, metal, smooth


def rope(tr, seed, n=512):
    col, nrm, metal, smooth = OT.rope(n)
    fray = OT.smoothstep(0.55, 0.80, OT.pnoise(n, 160, seed + 31)) * tr["fray"]
    dirt = OT.smoothstep(0.35, 0.90, OT.pnoise(n, 4, seed + 32))
    col = OT.mix(col, (54, 44, 30), 0.55 * dirt * (0.5 + tr["grime"]))
    col = OT.mix(col, (210, 196, 160), 0.35 * fray)                          # broken fibres catch the light
    return col, nrm, metal, smooth


def iron(tr, seed, n=512):
    d1, _ = OT.voronoi(n, 220, seed + 41)
    pits = np.exp(-(d1 / 0.012) ** 2) * OT.smoothstep(0.4, 0.8, OT.pnoise(n, 20, seed + 42))
    col, nrm, metal, smooth = OT.iron(n)
    rust = OT.smoothstep(1 - tr["rust"] * 0.85, 1.0 - tr["rust"] * 0.35, 0.6 * OT.pnoise(n, 6, seed + 43) + 0.4 * OT.pnoise(n, 40, seed + 44))
    col = OT.mix(col, (110, 54, 28), 0.85 * rust)
    col = OT.mix(col, (60, 28, 16), 0.6 * pits * (0.4 + tr["rust"]))
    h = 0.6 * OT.pnoise(n, 25, 64) - 0.8 * pits
    metal = np.clip(metal * (1 - rust) * (1 - 0.5 * pits), 0, 1)
    smooth = np.clip(smooth * (1 - 0.7 * rust), 0.05, 0.5)
    return col, OT.normal_map(h, 3.5), metal, smooth


SETS = [("op_racktimber", timber), ("op_rackend", timber_end), ("op_rackrope", rope), ("op_rackiron", iron)]


def main():
    root = os.path.abspath(sys.argv[1])
    report = []
    for seed, tr in TREATMENTS.items():
        out = os.path.join(root, f"rack_t{seed}")
        os.makedirs(out, exist_ok=True)
        cells = []
        for name, fn in SETS:
            col, nrm, metal, smooth = fn(tr, seed)
            d = np.clip(col, 0, 255).astype(np.uint8)
            n8 = np.clip(nrm * 255, 0, 255).astype(np.uint8)
            m8 = np.zeros(d.shape[:2] + (4,), np.uint8)
            m8[..., 0], m8[..., 3] = np.clip(metal * 255, 0, 255), np.clip(smooth * 255, 0, 255)
            for tag, arr in (("d", d), ("n", n8), ("m", m8)):
                OT.save_png(os.path.join(out, f"{name}_{tag}.png"), arr)
            ratio = OT.seam_ratio(d.astype(float))
            report.append({"treatment": seed, "title": tr["title"], "name": name, "size": d.shape[1], "seam_ratio": ratio,
                           "mean_albedo": [int(x) for x in d.reshape(-1, 3).mean(0)],
                           "smoothness": [round(float(np.min(smooth)), 2), round(float(np.max(smooth)), 2)]})
            print(f"OP_TEX t{seed} {name} {d.shape[1]} seam_ratio={ratio} mean_albedo={report[-1]['mean_albedo']}")
            t3 = np.tile(d, (3, 3, 1)).astype(float)
            k = t3.shape[0] // 384
            cells.append(t3.reshape(384, k, 384, k, 3).mean((1, 3)).astype(np.uint8))
        OT.save_png(os.path.join(out, "proof_tiling.png"), np.hstack(cells))
    json.dump(report, open(os.path.join(root, "rack_textures.json"), "w"), indent=1)
    print("OP_DONE")


if __name__ == "__main__":
    main()
