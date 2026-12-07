# Outposts: asset cards

**Bundled and wired 2026-12-06** (after step 4): all twelve are in `HexiumDist/plugins/guildymcwarface_kit`, with colliders
measured in `Unity/Reports/prefabs.txt` (63: 45 boxes, 18 convex prisms) and the tents' fit test re-run against them
(`Unity/Reports/fit.txt`, 42 of 42). The standard is now breakable and buildable (the owner's answers, DESIGN.md B6). Not yet
seen in the game.

Written 2026-12-06. Twelve assets. **The owner approved the shapes on 2026-12-06** (step 2 of 4). They were textured the
same day (step 3). The owner found the first textured look rigid and **approved the loosened redo on 2026-12-06** (step 4):
[preview/final-v2/](preview/final-v2/README.md). All four art steps are done; bundling and wiring may start.
Textures are in `textures/`, written by `blender/op_textures.py`. Nothing is exported, bundled or wired.
Previews and the measured audit are in [preview/shapes-v1/](preview/shapes-v1/README.md); the models are built by
`blender/op_build.py` (run `blender/run-shapes.ps1`). The design is [../DESIGN.md](../DESIGN.md).

Steps for every card (`art-pipeline`): model in flat colours → the owner approves the shapes → texture → the owner
approves the final look. No bundle and no game wiring before the second approval.

## The owner's words (for the whole kit, verbatim)

- "how fast, using your blender and unity skill, can we design campsite build pieces like tents and such? just an idea"
- "im thinking more like custom outpost pieces for blood hury"
- "Capturable outposts"
- "make sure the tents are both able to hold storage beds and player(s)" (2026-12-06, after the first shapes)
- "Approve shapes" (2026-12-06, to "Do the twelve shapes pass for texturing?", after the tents' second build)
- "looks kinda rigid" (2026-12-06, on the first textured look, `preview/final-v1/`)
- "make the tent color take on build colors or a guild standard?" (2026-12-06, on the loosened look)
- "Guild colour" (2026-12-06, to where a tent's colour should come from)
- "Approve final look" (2026-12-06, on `preview/final-v2/`, the loosened and tintable look)

## After review (2026-12-06): "looks kinda rigid"

My reading: the cloth stood like board and everything stood too evenly. Redone as `preview/final-v2/` (final-v1 is kept):
- **Tents (006, 007):** roofs sag in bays between their posts, eaves droop, walls bulge and carry folds, hems are uneven,
  flaps hang heavier. The command tent's awning stays taut so the door stays clear.
- **Cloth textures:** hanging folds in the normal map of canvas, tinted cloth and the banner, with a little shade in the valleys.
- **Standard (001):** the trunk leans 0.21 m at the top (was 0.09 m) and the banner swings clear of it, one side leading.
- **Pennants (012):** more flutter and twist. **Palisade wall (002):** log heights from 2.40 to 2.84 m and each inner log leans.
- Both tents were re-tested after the change: fit test PASS, 16 of 16 and 20 of 20. Kit total 30,553 of 45,000 triangles.
- The war tent's budget on its card rises from 4k to 5k triangles (measured 4,324): the folds need a denser sheet.
- Not changed: the timber frames (platform, gate, rack, brazier), which were not what read as stiff to me. If they are, say so.

## After review (2026-12-06): tent colour

`OP_Canvas` is now undyed in its texture and tinted by code (default oxblood), like `OP_ClothTint` and `OP_Banner`. It is on
the war tent, the command tent, the supply cache's tarp and the bedroll's groundsheet. Proof in four colours:
`preview/final-v2/colour_proof.png`. Which colour a piece takes in the game is DESIGN.md B16: the owner chose the guild's
colour ("Guild colour", 2026-12-06).

## The shared look

A war camp thrown up by raiders who mean to stay: fast, heavy, a little brutal. It should read as its own set beside the
pack's other build mods (Corewood, HD Additional Pieces, Exteriors, Interiors), not as more of them.

- **Timber:** dark, tarred, near-black brown; axe-cut ends left pale; logs uneven in length and thickness, never a
  clean row.
- **Canvas:** heavy cloth dyed oxblood red, faded on the sun side, soot-dark along hems and smoke holes, patched.
- **Hide and rope:** rawhide lashings at every joint, never a bare join; rope coils and hanging ends.
- **Iron:** black hammered iron, used sparingly: nail heads, bands, the brazier basket, the standard's finial.
- **Shape language:** chunky, low-poly, bevelled edges, matching Valheim's own pieces at 2 to 10 m viewing distance.

**Shared material slots** (assigned by name, one object per material): `OP_Timber`, `OP_TimberEnd`, `OP_Canvas`, `OP_Hide`,
`OP_Rope`, `OP_Iron`, `OP_Bone` (skull, antlers, horns; added in the shape pass), and `OP_ClothTint` (the standard and
pennants only: a pale cloth the code tints; ochre in the previews so it shows).
**Shared textures:** one seamless 1024 px set per material (albedo, normal, metallic in R and smoothness in A), written
in numpy and proofed 3x3 tiled. No per-asset baked maps except where a card says so.
**Kit budget:** 45k triangles for all twelve together; 8 materials. Measured at each audit, not estimated.
Textured, 2026-12-06: NINE materials. The standard's banner has its own, `OP_Banner`, because its raven emblem cannot tile
(512 x 1024, u across the cloth, v up it; the code tints it like `OP_ClothTint`). Sizes as built: 1024 px for timber, canvas
and hide; 512 px for timber ends, rope, iron, bone and tinted cloth. Canvas repeats every 2 m (Unity tiling 0.5), the rest
every 1 m. UVs were refined for texturing without moving a vertex: box grain runs along each box's longest side, barrels and
rings are unwrapped round, and each log starts at its own place in the bark.
Shape pass, measured 2026-12-06 after the tents' second build: 29,105 triangles, 8 materials (stale once any model is rebuilt).
**Scale:** metres; every lineup render includes a 1.8 m figure.
**Reference images:** none yet. If the owner has one, it goes on the card it belongs to.

---

## ASSET-001 Outpost Standard          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: the capture point of an outpost. Posted by the server, not buildable. Seen from 2 m
  (fighting round it) to 60 m (finding the outpost), so its silhouette matters most of the twelve.
- Reference: none yet
- Size: 6.0 m tall; base footprint ≤ 1.6 × 1.6 m; cloth 1.2 × 2.6 m hanging from a crossbar
- Budget: ≤ 5k tris; slots OP_Timber, OP_TimberEnd, OP_Rope, OP_Iron, OP_ClothTint; shared textures, plus one 512 px
  mask for the cloth's emblem and frayed edge
- Attach / origin: ground centre, lowest point, +Y up; collider: one convex hull on the pole and base only (the cloth
  has none)
- Look: one thick tarred trunk, slightly leaning, braced by three short logs lashed round its foot and wedged with
  stones. A crossbar near the top carries a long swallow-tailed war banner, torn along its lower edge. Above the
  crossbar an iron finial: a raven's head in profile. Two shields and a horn hang from pegs at shoulder height. The
  cloth is the only tinted part, so the holder's colour reads at distance.
- Built (shape pass, measured 2026-12-06): 2,405 tris; 1.70 x 1.46 x 6.05 m. Differs from the card: the braces are roped and wedged with three short stakes, not stones (the kit has no stone slot); the finial is a flat forged raven silhouette; tassels hang from the crossbar ends; the horn and tail weights use OP_Bone. Would still change: the banner is a plain sheet until its emblem is textured.
- Owner's words: "Capturable outposts"

## ASSET-002 Palisade Wall          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: the outpost's wall section, built in rows. Seen at 2 to 30 m.
- Reference: none yet
- Size: 2.0 m wide × 3.2 m tall × 0.45 m deep, to sit on vanilla's 2 m grid (confirm against vanilla snap points)
- Budget: ≤ 2.5k tris; slots OP_Timber, OP_TimberEnd, OP_Hide; shared textures
- Attach / origin: ground centre of the footprint, lowest point; snap points at both bottom ends and both top ends;
  collider: one box
- Look: six upright logs of uneven thickness and height, tops axe-sharpened and pale. Two horizontal rails on the inner
  face, lashed at every crossing. One log split and patched with a plank. Edge contract: each side ends on a half-log
  so two sections meet as one whole log with no seam or gap.
- Built (shape pass, measured 2026-12-06): 1,302 tris; 1.98 x 0.59 x 3.11 m. Differs from the card: the edge contract is edge logs tangent to the module border, not half-logs, so two modules meet log against log (see camp_wall_join.png); two branch stubs added. Would still change: the plank patch repeats on every module in a row. Offer a second wall without it, or drop it.
- Owner's words: "custom outpost pieces"

## ASSET-003 Palisade Gate          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: the way in. A working double door. Seen at 2 to 30 m.
- Reference: none yet
- Size: 4.0 m wide × 3.6 m tall × 0.5 m deep; opening 3.0 m wide × 3.0 m tall
- Budget: ≤ 5k tris; slots OP_Timber, OP_TimberEnd, OP_Hide, OP_Iron; shared textures
- Attach / origin: ground centre, lowest point; snap points matching the wall's; frame and two leaves as separate
  objects, each leaf pivoted on its hinge post; collider: boxes on the posts and lintel, one box per leaf
- Look: two heavy gateposts taller than the wall with a lintel log lashed across. Each leaf is five vertical logs
  held by two iron bands and a diagonal brace. A drop-bar rests in brackets on the inner face. A horned skull is
  nailed to the lintel's outer face.
- Built (shape pass, measured 2026-12-06): 3,244 tris; 4.03 x 1.07 x 3.67 m. Three parts: frame, LeafL, LeafR, each leaf's origin on its hinge line (x = -1.5 and +1.5). Differs from the card: the lintel is lashed across the front of the posts, so the depth is 1.07 m with the skull and brackets (card 0.5); the drop-bar is stowed on the left leaf so the leaves can swing; the skull uses OP_Bone.
- Owner's words: "custom outpost pieces"

## ASSET-004 Watch Platform          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: a raised lookout that stands behind the wall. Players climb and stand on it.
- Reference: none yet
- Size: 2.0 × 2.0 m footprint; deck at 4.0 m; rail to 5.0 m; ladder on one side
- Budget: ≤ 6k tris; slots OP_Timber, OP_TimberEnd, OP_Hide, OP_Rope; shared textures
- Attach / origin: ground centre, lowest point; snap points at the four feet and the four deck corners; collider:
  boxes for the four legs, the deck, three rail sides and each ladder rung (walkable, climbable)
- Look: four splayed log legs cross-braced in an X on each side, lashed. A plank deck with gaps. A waist-high rail on
  three sides made of woven sticks, with one hide shield hung on the outward face. A rough ladder of two poles and
  lashed rungs. A rope coil and a quiver on the deck.
- Built (shape pass, measured 2026-12-06): 4,636 tris; 2.15 x 2.90 x 5.02 m. The ladder adds 0.9 m of depth behind the 2 x 2 m tower.
- Wired (2026-12-06), differs from the card: the ladder stands at 80 degrees, which nobody walks up, and a box per rung would be a wall of 6 cm ledges. Its collider is one solid slab, and a jump trigger at its foot (vanilla's own ladder mechanism, `AutoJumpLedge`) lifts the player onto the deck. Tried by the client autotest on flat ground (2026-12-06, run `20261206-222543`, 2 of 2): a player running at the foot tops out 4.46 m up and lands on the deck, whether they keep running or let go. The lift is worked out for a foot level with the tower: on a slope where the foot is lower it falls short (seen once, the foot 1.6 m down over water). Not yet tried by the owner's own hands. The owner, 2026-12-06, asked jump lift or stair: "Keep jump lift". If it later plays badly the fix is a stair-angle ladder, which is a model change and goes back through the owner's approval.
- Owner's words: "custom outpost pieces"

## ASSET-005 Spike Barricade          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: a low obstacle set in front of walls and across paths. Blocks movement; deals no
  damage in the first version.
- Reference: none yet
- Size: 2.0 m long × 1.3 m tall × 1.4 m deep
- Budget: ≤ 1.8k tris; slots OP_Timber, OP_TimberEnd, OP_Hide; shared textures
- Attach / origin: ground centre, lowest point; collider: one box (lower than the spike tips, so arrows pass over)
- Look: a centre log on two crossed-pole trestles, with seven sharpened stakes lashed through it at alternating
  angles, pointing outward and up. Stakes differ in length. One stake broken off short.
- Built (shape pass, measured 2026-12-06): 1,156 tris; 2.00 x 1.55 x 1.44 m. 0.14 m taller and 0.15 m deeper than the card.
- Owner's words: "custom outpost pieces"

## ASSET-006 War Tent          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: the rank-and-file tent. A bedroll fits inside and counts as sheltered. Seen at 2 to 20 m,
  and from inside.
- Reference: none yet
- Size: 3.0 m wide × 4.0 m long × 2.4 m at the ridge; doorway 1.2 m wide × 1.9 m tall
- Budget: ≤ 4k tris; slots OP_Canvas, OP_Timber, OP_TimberEnd, OP_Rope, OP_Hide; shared textures
- Attach / origin: ground centre, lowest point; collider: one box per canvas slope, one for the back, and thin boxes
  for the two door flaps, built so a bed inside passes the game's roof and cover check
- Look: an A-frame: two crossed-pole ends carrying a ridge pole that overhangs both gables. Canvas hangs over the
  ridge with a visible sag between poles, pegged out by six guy ropes. The front is split into two flaps, one tied
  back. The back is closed with a laced seam. A patch on one slope, soot round a small smoke hole.
- Built (shape pass, measured 2026-12-06, second build): 3,236 tris; 4.55 x 5.29 x 3.43 m. Now a WALL tent: upright canvas walls 1.15 m high under the roof, canvas ridge at 3.05 m, body 3.5 x 4.76 m, six guy ropes from the eaves, both front flaps drawn aside (one tied). The first build (an A-frame to the ground, 3.87 x 4.69 x 3.15 m) failed the fit test: a bed along the slope had 11 of 17 rays blocked (14 needed) and the crossed poles blocked a player at the door.
- Fit test (`blender/op_fit.py`, measured 2026-12-06): PASS, 16 of 16 checks. Holds two bedrolls, a large chest (0.8 x 1.5 x 0.8 m stand-in) and three standing players, with a clear walk in. The game's sleep rule is met at both bedrolls at the worst of 24 headings: 15 and 14 of 17 rays blocked (14 needed). 7.8 of 17.8 m2 of floor takes a bed. Cast against the model; colliders must be built to match.
- Owner's words: "campsite build pieces like tents and such"
- After review (2026-12-06), the owner: "make sure the tents are both able to hold storage beds and player(s)". Done by the second build and the fit test above.

## ASSET-007 Command Tent          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: the leader's pavilion, the camp's largest piece. Open-fronted, used as a room.
- Reference: none yet
- Size: 6.0 m wide × 5.0 m deep × 3.6 m at the peak; front opening 3.0 m wide × 2.2 m tall
- Budget: ≤ 8k tris; slots OP_Canvas, OP_Timber, OP_TimberEnd, OP_Rope, OP_Hide, OP_Iron; shared textures
- Attach / origin: ground centre, lowest point; collider: boxes for the two centre poles, the three walls and each
  roof plane (walk-in, roofed)
- Look: two tall centre poles and a ring of shorter wall poles carry a hipped canvas roof with scalloped hems. The
  front is held open by two spear-poles as an awning. Side walls are canvas laced to the poles, with a hide hung as a
  door panel at the back. Antlers are lashed to the front pole tops. Inside, fixed to the piece: a trestle map table
  and one hanging iron lamp (unlit, decorative).
- Built (shape pass, measured 2026-12-06, second build): 6,330 tris; 6.45 x 5.31 x 4.71 m. Differs from the card: the awning is the front of the roof lifted over the door on the two spear-poles, not a separate sheet; the antlers are on the two centre poles above the roof, not on the front poles (roof peak 3.58 m, antler tips 4.71 m). Second build: two door drapes tied back to the door posts, which narrow the opening from 3.0 m to about 2.0 m.
- Fit test (`blender/op_fit.py`, measured 2026-12-06): PASS, 20 of 20 checks. Holds two bedrolls, the kit's supply cache, a large chest (stand-in) and four standing players beside the fixed map table, with a clear walk in. Sleep rule met at both bedrolls at the worst heading: 14 and 14 of 17 rays blocked (14 needed, so no margin). 13.5 of 24.0 m2 of floor takes a bed. Cast against the model; colliders must be built to match.
- Owner's words: "campsite build pieces like tents and such"
- After review (2026-12-06), the owner: "make sure the tents are both able to hold storage beds and player(s)". Done by the door drapes and the fit test above.

## ASSET-008 Bedroll          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: a working bed for one, placed in tents or under the sky. Seen at 1 to 5 m.
- Reference: none yet
- Size: 0.9 m wide × 2.0 m long × 0.25 m tall
- Budget: ≤ 1.2k tris; slots OP_Hide, OP_Canvas, OP_Rope; shared textures
- Attach / origin: ground centre, lowest point; the bed's sleep point at the head end; collider: one low box
- Look: a fur laid over a canvas groundsheet, one corner folded back, a rolled-hide pillow tied with cord at the head.
  A pair of boots and a drinking horn beside it.
- Built (shape pass, measured 2026-12-06): 1,022 tris; 1.01 x 2.20 x 0.29 m. The groundsheet is 1.0 x 2.1 m so the boots sit on it.
- Owner's words: "campsite build pieces like tents and such"

## ASSET-009 Supply Cache          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: the outpost's chest. What attackers come for. Seen at 1 to 10 m.
- Reference: none yet
- Size: 1.8 m wide × 1.2 m deep × 1.3 m tall
- Budget: ≤ 3k tris; slots OP_Timber, OP_TimberEnd, OP_Canvas, OP_Rope, OP_Iron; shared textures
- Attach / origin: ground centre, lowest point; collider: one convex hull
- Look: two crates and a barrel stacked on a low sledge, half covered by a roped-down canvas tarp. One crate's lid is
  ajar with an iron hasp. A sack leans against the barrel.
- Built (shape pass, measured 2026-12-06): 2,482 tris; 1.96 x 1.44 x 1.37 m. The sack is hide and stands in front of the sledge, which adds 0.24 m of depth.
- Textured (2026-12-06): the tarp now drapes 4 cm wider over the crate, because a batten end poked through it. No other vertex in the kit moved after the shapes were approved.
- Owner's words: "custom outpost pieces"

## ASSET-010 Weapon Rack          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: camp dressing, decorative in the first version. Seen at 1 to 10 m.
- Reference: none yet
- Size: 1.8 m wide × 0.6 m deep × 1.9 m tall
- Budget: ≤ 2.5k tris; slots OP_Timber, OP_TimberEnd, OP_Hide, OP_Iron; shared textures
- Attach / origin: ground centre, lowest point; collider: one box
- Look: two A-shaped end frames joined by two rails. Leaning in it, fixed to the piece: three spears, an axe and a
  round shield, all our own meshes and plainly crude camp gear, not copies of the game's weapons.
- Built (shape pass, measured 2026-12-06): 1,098 tris; 1.97 x 1.03 x 2.06 m. The leaning shield and the spear butts make it 1.03 m deep (card 0.6).
- Owner's words: "custom outpost pieces"

## ASSET-011 Signal Brazier          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: a working fire on a pole: light at night, and a beacon seen from far off.
- Reference: none yet
- Size: 0.9 × 0.9 m footprint; 2.6 m to the basket rim
- Budget: ≤ 2.5k tris; slots OP_Timber, OP_TimberEnd, OP_Iron, OP_Rope; shared textures; flame and smoke from a
  vanilla effect donor
- Attach / origin: ground centre, lowest point; fire point at the basket's centre; collider: one box on the pole and
  tripod
- Look: a tripod of three lashed poles holding a black iron basket of riveted straps, scorched timber below it. A
  chain hangs from the rim. Charred log ends show above the basket.
- Built (shape pass, measured 2026-12-06): 1,544 tris; 0.84 x 0.85 x 2.84 m. Basket rim at 2.62 m; the charred logs reach 2.84 m.
- Owner's words: "custom outpost pieces"

## ASSET-012 Pennant Line          status: final approved (the owner, 2026-12-06, on preview/final-v2)
- What it is / where it is seen: camp dressing strung between walls, tents and poles. Decorative.
- Reference: none yet
- Size: 4.0 m span; pennants 0.25 × 0.45 m; sag 0.4 m at the middle
- Budget: ≤ 0.8k tris; slots OP_Rope, OP_ClothTint; shared textures
- Attach / origin: the midpoint between the two rope ends, at rope-end height; snap points at both ends; collider:
  none that blocks (a trigger box for placement only)
- Look: a sagging rope carrying seven ragged triangular pennants of uneven length, two of them torn. Knots at both
  ends with a short hanging tail.
- Built (shape pass, measured 2026-12-06): 650 tris; 4.01 x 0.09 x 0.85 m.
- Owner's words: "custom outpost pieces"
