# Art picks (the owner's verdicts, read back from each review page's own database)

## ASSET-010 Weapon Rack v2, round 1: shapes (2026-12-13)

Page: https://claude.ai/artifact/2G9FXEiRptMdEVBef7pCza (collection `picks`). Read back 2026-12-13: **1 picked, 0 to change,
0 rejected, 2 still open, of 3.**

| Subject | Take | File | Verdict | Note on the page |
|---|---|---|---|---|
| Weapon rack shapes | 1C, seed 37, "double-sided": ridge rail on three A-frames, 8 weapon + 2 shield slots, 1,682 tris | `art/preview/rack-shapes-v2/preview_010_takeC.png`; source `art/blender/op_assets_rack.py` `rack_c` | **pick** (saved 2026-12-13 08:36:50) | none |
| Weapon rack shapes | 1A, seed 11, "lean rack" | `preview_010_takeA.png` | no verdict: not picked | |
| Weapon rack shapes | 1B, seed 23, "peg wall" | `preview_010_takeB.png` | no verdict: not picked | |

**Change asked with the pick, in chat (not on the page), relayed by the lead session the same day, the owner's words:**
"add more realism, thicken the wood, make it look more like war town wood pieces then rounded rounds". The lead read "war
town" as "war-torn" and told the owner so. So texturing (art step 3) does NOT start on 1C: its shapes are redrawn first, in
hewn timber, as round 2 (`art/blender/op_assets_rack_v2.py`, `op_rack_redo.py`), and put on a redo page.

The images are not committed (`art/preview/` stays local); the source of the picked take is.

## ASSET-010 Weapon Rack v2, round 2: take C in war-torn timber (2026-12-13)

Page: https://claude.ai/artifact/AityZA1n28ajnzauZo8p25 (collection `picks`), published 2026-12-13, 0 verdicts of 3 when
published. The owner confirmed the reading "war-torn timber" in the lead's pop-up the same day. Takes (seeds 11, 23, 37), same
layout as 1C, every member hewn: A2 squared (1,534 tris), B2 split half-logs (1,714), C2 war-torn (1,958). The slots moved
4.5 cm outward (the thicker ridge rail): `art/preview/rack-shapes-v2-redo/audit.json`. Source: `art/blender/op_assets_rack_v2.py`,
`op_rack_redo.py`. Texturing starts only after a pick here.
Round 2 read back 2026-12-13 (from the page's `picks`): **0 picked, 1 to change, 0 rejected, 2 still open, of 3.**

| Subject | Take | File | Verdict | Note on the page |
|---|---|---|---|---|
| Weapon rack, war-torn timber | 1A, seed 11, "squared" | `art/preview/rack-shapes-v2-redo/preview_010_takeA2.png` | **change** (saved 2026-12-13 09:50:36) | "i like it but the wood needs wear n tear like its battle worn" |
| Weapon rack, war-torn timber | 1B, seed 23, "split" | `preview_010_takeB2.png` | no verdict: not picked | |
| Weapon rack, war-torn timber | 1C, seed 37, "war-torn" | `preview_010_takeC2.png` | no verdict: not picked | |

So round 3 keeps 1A's squared build and adds battle wear in the shape, three amounts (`WEAR` and `add_wear` in
`art/blender/op_assets_rack_v2.py`, `op_rack_redo3.py`). Texturing still waits for a Pick.

## ASSET-010 Weapon Rack v2, round 3: squared take A, battle-worn (2026-12-13)

Page: https://claude.ai/artifact/7YeiZQtNsvuGwZa87HzAvk (collection `picks`), 0 verdicts of 3 when published. Takes on seeds 11, 23, 37:
A3 light wear (1,726 tris), B3 medium (1,850), C3 heavy (2,238). Slots unchanged from round 2's A2: `art/preview/rack-shapes-v2-redo3/audit.json`.

Round 3 read back 2026-12-13 (from the page's `picks`): **1 picked, 0 to change, 0 rejected, 2 still open, of 3.**

| Subject | Take | File | Verdict | Note on the page |
|---|---|---|---|---|
| Weapon rack, battle-worn | 1C, seed 37, heavy wear (2,238 tris) | `art/preview/rack-shapes-v2-redo3/preview_010_takeC3.png`; source `art/blender/op_assets_rack_v2.py` (`TAKES3`, seed 37) | **pick** (saved 2026-12-13 10:05:31) | none |
| Weapon rack, battle-worn | 1A, seed 11, light wear | `preview_010_takeA3.png` | no verdict: not picked | |
| Weapon rack, battle-worn | 1B, seed 23, medium wear | `preview_010_takeB3.png` | no verdict: not picked | |

**Art step 2 (shapes) is approved** for this take only: squared beams, double-sided, 10 slots at round 2's positions, cuts on
most beams, gouged corners, two cracked beams under iron straps. The Y-shaped mark on the ridge rail was in the picked take
and stays. Step 3 (texture) starts on it: `art/blender/op_rack_textures.py`, `op_rack_final.py`. Nothing is baked until the
final look (step 4) is approved on its own page.

## ASSET-010 Weapon Rack v2, final look (art step 4), 2026-12-13

Page: https://claude.ai/artifact/NmaCQWNT3Hf9HQvNNB39on (collection `picks`), 0 verdicts of 3 when published. The approved round-3 shape with
the rack's own textures (`art/blender/op_rack_textures.py`; sets in `art/textures/rack_t<seed>/`): A weathered (11), B grimed and stained
(23), C scorched and bloodied (37). Studio and game-like daylight renders by `op_rack_final.py`. Nothing is baked until a pick here.

Final look read back 2026-12-13 (from the page's `picks`): **1 picked, 0 to change, 0 rejected, 2 still open, of 3.**

| Subject | Take | File | Verdict | Note on the page |
|---|---|---|---|---|
| Weapon rack, final look | 1B, treatment 23, "grimed and stained" | `art/preview/rack-final-v2/final_010_t23.png`; textures `art/textures/rack_t23/` (op_rack*), `art/blender/op_rack_textures.py` | **pick** (saved 2026-12-13 10:45:37) | none |
| Weapon rack, final look | 1A, treatment 11, "weathered" | `final_010_t11.png` | no verdict: not picked | |
| Weapon rack, final look | 1C, treatment 37, "scorched and bloodied" | `final_010_t37.png` | no verdict: not picked | |

**Art step 4 is approved:** the round-3 heavy-wear shape with treatment B is the rack that is baked and wired. The look in Unity
and in the game is NOT ASSESSED until seen there (the final-look page's game-like light was Blender's).
