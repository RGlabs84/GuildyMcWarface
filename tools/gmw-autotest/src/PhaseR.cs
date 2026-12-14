// Phase R of GMWAutoTest, 0.3.0 (DESIGN.md B20, B22): the weapon rack that stores, the camp spit in both tents. (B21, the armor rack,
// left 0.3.0 on the owner's word, 2026-12-13: its checks and picture went with it.)
// Written 2026-12-13, NOT RUN YET: a client autotest takes over the screen and runs only on the owner's go.
//   R1 the rack's slots, and the hover on an empty slot          R2 the held sword is hung (Use), drawn, gone from the bag
//   R3 the held shield is hung in a shield slot                  R4 an axe from the bag is hung (the hotbar's UseItem path)
//   R5 wood is refused, and stays in the bag                      R6 the sword is taken back, quality kept, the slot empty
//   R7 the rack keeps its items when its zone unloads and loads   R8 a ward this player is not on: the put is refused by the
//      again (a stand-in for a relog: a real one is the join test)   server's rule and the item comes back to the bag
//   R10 every slot filled (and the feature page's shots: empty, part filled, full, at night, in camp)   R9 the rack breaks and drops what it held
//   S1 to S3 the camp spit in the war tent and in the command tent: fuelled with wood, raw meat cooks under the roof
// In single player this game is also the server, so RackNet answers in the same frame: the wire to a dedicated server is the
// join test's (run-join.ps1, phase N's world). Every check names the design claim it is evidence for.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GuildyMcWarface;
using UnityEngine;

namespace GMWAutoTest
{
    public partial class AutoTest
    {
        static ItemDrop.ItemData Give(string prefab, int quality = 1)
        {
            Inventory inv = Player.m_localPlayer.GetInventory();
            GameObject pf = ObjectDB.instance.GetItemPrefab(prefab);
            if (pf == null) return null;
            var before = new HashSet<ItemDrop.ItemData>(inv.GetAllItems());
            inv.AddItem(pf, 1);
            ItemDrop.ItemData item = inv.GetAllItems().FirstOrDefault(i => !before.Contains(i) && i.m_dropPrefab != null && i.m_dropPrefab.name == prefab);
            if (item != null) item.m_quality = quality;
            return item;
        }

        // pieces, not stacks: wood given to a player who already holds wood stacks onto it (the 14:32 run's S1 read "wood 1 -> 1" for that)
        static int Count(string prefab) => Player.m_localPlayer.GetInventory().GetAllItems().Where(i => i.m_dropPrefab != null && i.m_dropPrefab.name == prefab).Sum(i => i.m_stack);

        // Turns the player until the game camera's line of sight passes through the slot (what WeaponRack.Aimed reads).
        static bool aimedOk;
        static IEnumerator AimAt(WeaponRack rack, int slot)
        {
            Player me = Player.m_localPlayer;
            aimedOk = false;
            Transform t = rack.SlotTransform(slot);
            if (t == null || GameCamera.instance == null) yield break;
            for (int i = 0; i < 40 && !aimedOk; i++)
            {
                Vector3 dir = t.position - GameCamera.instance.transform.position;
                Face(dir);
                me.m_lookPitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                yield return Sec(0.1f);
                aimedOk = rack.Aimed() == slot;
            }
        }


        // ---- the feature page's pictures need the piece in view (the 14:32 run's shots showed trees, water and the player's back) ----
        // An open, dry, level site for phase R's pictures, after AwayFromHome's PhaseS.SFindOpen (commit d08ad4c, 2026-12-13, the same
        // miss: frames full of trunks). Candidates 40-400 m out, Meadows, ranked by WorldGenerator.GetForestFactor (high = open field),
        // dry and level by the world generator's own heights (nothing needs loading); the player is taken to the best in turn and the
        // first with nothing solid within 14 m is used. ClearAround stays as a backup for what still stands.
        static readonly int RSolidMask = LayerMask.GetMask("Default", "static_solid", "piece");
        static int RSolidNear(Vector3 at, float r) =>
            Physics.OverlapSphere(at + Vector3.up, r, RSolidMask).Count(col => col.GetComponentInParent<Player>() == null && col.GetComponentInParent<Character>() == null);
        static Vector3 rSite; static string rSiteWhy = "";
        IEnumerator FindOpenSite(Vector3 from)
        {
            rSite = from; rSiteWhy = "no candidate: the start spot";
            WorldGenerator wg = WorldGenerator.instance;
            float water = ZoneSystem.instance.m_waterLevel;
            var cands = new List<KeyValuePair<float, Vector3>>();
            for (float dist = 40f; dist <= 400f; dist += 20f)
                for (int k = 0; k < 24; k++)
                {
                    Vector3 c = from + Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward * dist;
                    if (wg.GetBiome(c) != Heightmap.Biome.Meadows) continue;
                    float h = wg.GetHeight(c.x, c.z);
                    if (h < water + 2f) continue;
                    float lo = h, hi = h;
                    for (int j = 0; j < 8; j++) { Vector3 q = c + Quaternion.Euler(0f, j * 45f, 0f) * Vector3.forward * 14f; float y = wg.GetHeight(q.x, q.z); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                    if (hi - lo > 2.0f || lo < water + 1.5f) continue;
                    cands.Add(new KeyValuePair<float, Vector3>(WorldGenerator.GetForestFactor(c), c));
                }
            int best = int.MaxValue, tried = 0;
            foreach (var kv in cands.OrderByDescending(c => c.Key).Take(8))
            {
                tried++;
                yield return Travel(kv.Value + Vector3.up * 2f);
                Vector3 g = OnGround(kv.Value);
                int n = RSolidNear(g, 14f);
                string why = $"{Vector3.Distance(from, g):0} m out, forest factor {kv.Key:0.00}, {n} solid collider(s) within 14 m ({tried} tried of {cands.Count} candidates)";
                Log("R site candidate: " + why);
                if (n < best) { best = n; rSite = g; rSiteWhy = why; }
                if (n == 0) break;
            }
            // back to the chosen site: the search leaves the player at the LAST candidate tried, and a piece built far from the
            // player is unloaded at once (the 14:46 run built the rack 300+ m away and lost it within a second)
            if (Vector3.Distance(Player.m_localPlayer.transform.position, rSite) > 20f) yield return Travel(rSite + Vector3.up * 2f);
            rSiteWhy += $"; the player stands {Vector3.Distance(Player.m_localPlayer.transform.position, rSite):0} m from it";
        }

        // Trees, logs, rocks, bushes and pickables in a circle removed (the test world only), so a camera can see the piece.
        static int ClearAround(Vector3 c, float radius)
        {
            var gone = new HashSet<GameObject>();
            foreach (Collider col in Physics.OverlapSphere(c, radius))
            {
                Component k = (Component)col.GetComponentInParent<TreeBase>() ?? (Component)col.GetComponentInParent<TreeLog>() ?? (Component)col.GetComponentInParent<Destructible>()
                              ?? (Component)col.GetComponentInParent<MineRock>() ?? (Component)col.GetComponentInParent<MineRock5>() ?? (Component)col.GetComponentInParent<Pickable>();
                if (k == null || k.GetComponent<Piece>() != null) continue;
                ZNetView nv = k.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid() || gone.Contains(k.gameObject)) continue;
                gone.Add(k.gameObject);
                nv.ClaimOwnership();
                ZNetScene.instance.Destroy(k.gameObject);
            }
            return gone.Count;
        }

        // Each picture checks itself before it is taken (the lead, 2026-12-13): the subject's bounds project into the frame at 15% of its
        // height or more, and a line from the camera to the subject's centre and to two of its top corners meets the subject first (or
        // nothing), not a tree, a tent wall or the ground. PASS or FAIL per shot, with the figures; a failed check still takes the shot.
        // The player's own model is off for the shot, so the third-person camera sees past it.
        // The run of 2026-12-13 15:40: white sparks fell at the bottom centre of the rack and camp frames, where the hidden player stood
        // (the lead's reading). So before each shot: creatures within 40 m are removed (the test world only), the player's gear is taken
        // off and status effects cleared (Humanoid.UnequipAllItems, Humanoid.cs:1381; SEMan.RemoveAllStatusEffects, SEMan.cs:243), and every
        // particle system or light still on the player, or emitting within 2.5 m of where they stand, is switched off for the shot and
        // named in one INFO line (the first shot that finds any), so the source is on record.
        static bool emittersLogged;
        static int ClearCreatures(Vector3 at, float r)
        {
            int n = 0;
            foreach (Character c in Character.GetAllCharacters().ToList())
            {
                if (c == null || c is Player || Vector3.Distance(c.transform.position, at) > r) continue;
                ZNetView nv = c.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid()) continue;
                nv.ClaimOwnership();
                ZNetScene.instance.Destroy(c.gameObject);
                n++;
            }
            return n;
        }

        IEnumerator Clean(string name, GameObject subject, float minShare = 0.35f, Vector3[] extra = null)
        {
            Player me = Player.m_localPlayer;
            int gone = ClearCreatures(me.transform.position, 40f);
            if (gone > 0) Log($"{name}: {gone} creature(s) removed within 40 m before the shot");
            me.UnequipAllItems();
            me.GetSEMan().RemoveAllStatusEffects(true);
            if (me != null && me.m_visual != null) me.m_visual.SetActive(false);
            var offPs = new List<ParticleSystem>(); var offLights = new List<Light>(); var names = new List<string>();
            foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (ps == null || !ps.gameObject.activeInHierarchy) continue;
                bool onMe = ps.transform.IsChildOf(me.transform);
                bool nearMe = Vector3.Distance(ps.transform.position, me.transform.position) < 2.5f && (subject == null || !ps.transform.IsChildOf(subject.transform));
                if (!onMe && !nearMe) continue;
                if (!ps.isPlaying && ps.particleCount == 0) continue;
                names.Add($"{(onMe ? "on the player" : "near the player")}: {PathOf(ps.transform)} ({ps.particleCount} live)");
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                offPs.Add(ps);
            }
            foreach (Light l in me.GetComponentsInChildren<Light>())
                if (l.enabled) { names.Add("light on the player: " + PathOf(l.transform)); l.enabled = false; offLights.Add(l); }
            if (names.Count > 0 && !emittersLogged) { emittersLogged = true; Result("INFO", "R emitters at the player, switched off for the shots", $"{name}: " + string.Join("; ", names.Take(12).ToArray())); }
            else if (names.Count > 0) Log($"{name}: emitters off: " + string.Join("; ", names.Take(12).ToArray()));
            yield return Sec(0.4f);
            Camera cam = Camera.main;
            if (subject == null || cam == null) Result("FAIL", $"F {name} frames its subject", subject == null ? "no subject (not built)" : "no camera");
            else
            {
                Bounds b = new Bounds(subject.transform.position, Vector3.zero);
                foreach (Renderer r in subject.GetComponentsInChildren<Renderer>()) if (r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)) b.Encapsulate(r.bounds);      // the model, not its particles
                float minX = 9f, maxX = -9f, minY = 9f, maxY = -9f; bool front = true;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 v = cam.WorldToViewportPoint(c);
                    front &= v.z > 0f;
                    minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
                }
                Vector3 cv = cam.WorldToViewportPoint(b.center);
                bool inFrame = front && cv.x > 0f && cv.x < 1f && cv.y > 0f && cv.y < 1f;
                float share = Mathf.Clamp01(maxY) - Mathf.Clamp01(minY);
                var targets = new[] { b.center, new Vector3(b.min.x, b.max.y, b.center.z), new Vector3(b.max.x, b.max.y, b.center.z) }.Concat(extra ?? new Vector3[0]).ToArray();
                int seen = 0; var blockers = new List<string>();
                foreach (Vector3 target in targets)
                {
                    Vector3 o = cam.transform.position, d = target - o;
                    RaycastHit[] hits = Physics.RaycastAll(o, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
                    RaycastHit first = hits.Where(h => h.collider.GetComponentInParent<Player>() == null).OrderBy(h => h.distance).FirstOrDefault();
                    string thin = first.collider == null || first.collider.transform.IsChildOf(subject.transform) ? ThinBlocker(o, target, subject) : null;
                    if ((first.collider == null || first.collider.transform.IsChildOf(subject.transform)) && thin == null) seen++;
                    else if (thin != null) { blockers.Add("(no collider) " + thin); continue; }
                    else blockers.Add(Utils.GetPrefabName(first.collider.transform.root.gameObject) + "/" + first.collider.name);
                }
                Check(inFrame && share >= minShare && seen == targets.Length, $"F {name} frames its subject: in the picture, {minShare * 100f:0}% of its height or more, nothing in front",
                    $"{Utils.GetPrefabName(subject)}: centre in frame {inFrame} ({cv.x:0.00}, {cv.y:0.00}), {share * 100f:0}% of the frame's height, {seen} of {targets.Length} lines from the camera reach it first{(blockers.Count > 0 ? "; blocked by " + string.Join(", ", blockers.ToArray()) : "")}");
            }
            yield return Shot(name, false);
            if (me != null && me.m_visual != null) me.m_visual.SetActive(true);
            foreach (ParticleSystem ps in offPs) if (ps != null) ps.Play(true);
            foreach (Light l in offLights) if (l != null) l.enabled = true;
            SetCamDistance(4f);                                                  // the game's own default (GameCamera.cs:77)
            RestoreCamOffset();
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (Transform p = t; p != null && parts.Count < 5; p = p.parent) parts.Insert(0, p.name);
            return string.Join("/", parts.ToArray());
        }

        // A level view (the lead, after the 15:40 run's four rack shots looked down at about 45 degrees): the third-person camera starts at
        // the player's eye plus m_3rdOffset, taken in the eye's axes (GameCamera.cs:726-775); for a shot its height is lowered so the camera
        // stands about 0.3 m above the piece's centre, then put back.
        static Vector3? camOffset0;
        static void LevelCamera(Vector3 aim)
        {
            Player me = Player.m_localPlayer;
            if (GameCamera.instance == null || me == null || me.m_eye == null) return;
            if (camOffset0 == null) camOffset0 = GameCamera.instance.m_3rdOffset;
            Vector3 o = camOffset0.Value;
            float drop = (me.m_eye.position.y + o.y) - (aim.y + 0.3f);
            GameCamera.instance.m_3rdOffset = new Vector3(o.x, o.y - Mathf.Max(0f, drop), o.z);
        }
        static void RestoreCamOffset() { if (camOffset0 != null && GameCamera.instance != null) GameCamera.instance.m_3rdOffset = camOffset0.Value; }

        // ---- fixed camera spots (the lead, 2026-12-13, after run 20261213-151535): worked out ONCE from the empty piece's bounds and reused
        // for the empty, part-filled, full and night shots, so a full rack's wider bounds no longer push the camera 9 m out into the trees.
        // The distance comes from the share of the frame's height the shot must fill: the game camera sees m_fov = 65 degrees vertically
        // (libs-Tools Decompiled_1.0.32 GameCamera.cs:51) and stands m_distance = 4 m behind the player (GameCamera.cs:77, private, clamped
        // each frame to [m_minDistance, m_maxDistance] at :272-273). For a close shot the player stands nearer and the camera's distance
        // is shortened for that shot only (Clean puts it back to 4 m).
        struct Spot { public Vector3 from, aim; public float cam, playerOff; public string why; }
        static readonly System.Reflection.FieldInfo CamDistField = typeof(GameCamera).GetField("m_distance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        static void SetCamDistance(float d) { if (GameCamera.instance != null && CamDistField != null) CamDistField.SetValue(GameCamera.instance, d); }

        static Bounds ModelBounds(GameObject go)
        {
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) if (r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)) b.Encapsulate(r.bounds);
            return b;
        }

        // aimShare: the share of the frame's height the piece should fill (the bar is lower: 35% for the close shots, 15% for the camp shot).
        static Spot FixSpot(GameObject go, float aimShare, float camDist, float sideBias) => FixSpotB(ModelBounds(go), go.transform, aimShare, camDist, sideBias);

        // The rack's own frame, without what hangs on it (the camp shot: the atgeir made the bounds 2.99 m tall and the camera 10.7 m out).
        static Bounds FrameBounds(GameObject go)
        {
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                if (r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer) && !r.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith(WeaponRack.SlotPrefix, StringComparison.Ordinal))) b.Encapsulate(r.bounds);
            return b;
        }

        static Spot FixSpotB(Bounds b, Transform facing, float aimShare, float camDist, float sideBias)
        {
            var go = facing;
            float tanV = Mathf.Tan(65f * 0.5f * Mathf.Deg2Rad), tanH = tanV * 16f / 9f;                     // the rig is 1920 x 1080
            float byHeight = b.size.y / (aimShare * 2f * tanV);
            float byWidth = Mathf.Max(b.size.x, b.size.z) / (0.85f * 2f * tanH);                            // never wider than 85% of the frame
            float camFrom = Mathf.Max(byHeight, byWidth);                                                   // camera to the bounds' centre
            Vector3 dir = -go.transform.forward + go.transform.right * sideBias; dir.y = 0f; dir.Normalize();
            float reach = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(dir.x), 0f, Mathf.Abs(dir.z)))) + 0.5f;   // past the piece's own side
            float off = Mathf.Max(camFrom - camDist, reach);
            return new Spot { from = OnGround(b.center + dir * off), aim = b.center, cam = camDist, playerOff = off,
                              why = $"bounds {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m; camera {off + camDist:0.0} m from the centre for {aimShare * 100f:0}% of the frame's height (player {off:0.0} m out, camera {camDist:0.0} m behind)" };
        }

        // Stands the player on the fixed spot and turns the camera onto the spot's aim, the way AimAt turns it onto a slot.
        static IEnumerator LookFixed(Spot s, bool level = true)
        {
            Player me = Player.m_localPlayer;
            Stand(s.from + Vector3.up * 0.2f);
            yield return Sec(0.6f);
            SetCamDistance(s.cam);
            if (level) LevelCamera(s.aim);
            for (int i = 0; i < 12; i++)
            {
                Vector3 dir = s.aim - (GameCamera.instance != null ? GameCamera.instance.transform.position : me.transform.position + Vector3.up * 1.8f);
                Face(dir);
                me.m_lookPitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                yield return Sec(0.1f);
            }
            yield return Sec(0.4f);
        }

        // ---- the stage (the lead, 2026-12-13: "take PeonsPeasants Staging.cs ... the hoe's DIRT path op, not paved_road"). After
        // PeonsPeasants tools\peons-autotest\src\Staging.cs (written the same day): in this run's own private world, (1) the plants and rocks
        // in a corridor round the racks are removed (networked objects with TreeBase, TreeLog, Destructible, Pickable, Plant, MineRock,
        // MineRock5 or StaticPhysics; never a creature, a piece or a TerrainComp), then (2) a patch is painted with the hoe's "Pathen"
        // op, path_v2 (libs-Tools TERRAIN-EDIT-DEFENCE-FACTS.md section 4, the table at line 203: no height change, Dirt paint radius 2;
        // the ops are ObjectDB.m_terrainOps, not ZNetScene prefabs; Decompiled_1.0.32 TerrainOp.cs:118-136, an instantiated op hands
        // itself to each heightmap's compiler and destroys itself). Dirt grows no grass; the clutter is rebuilt (ClutterSystem.ClearAll).
        // The camp shot is taken elsewhere, on untouched grass.
        static bool InCorridor(Vector3 at, Vector3 site, Vector3 view, Vector3 side, float back, float front, float half)
        {
            Vector3 d = at - site;
            float along = Vector3.Dot(d, view), across = Vector3.Dot(d, side);
            return along >= -back && along <= front && Mathf.Abs(across) <= half;
        }

        IEnumerator Stage(Vector3 site, Vector3 view, Vector3 side, float clearBack, float clearFront, float clearHalf, float paveBack, float paveFront, float paveHalf)
        {
            var kinds = new Dictionary<string, int>(StringComparer.Ordinal);
            int removed = 0;
            foreach (ZNetView nv in UnityEngine.Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                if (nv == null || !nv.IsValid() || ZNetScene.instance == null) continue;
                GameObject go = nv.gameObject;
                if (go.GetComponent<Character>() != null || go.GetComponent<Piece>() != null || go.GetComponent<TerrainComp>() != null) continue;
                bool plantOrRock = go.GetComponent<TreeBase>() != null || go.GetComponent<TreeLog>() != null || go.GetComponent<Destructible>() != null || go.GetComponent<Pickable>() != null
                                   || go.GetComponent<Plant>() != null || go.GetComponent<MineRock>() != null || go.GetComponent<MineRock5>() != null || go.GetComponent<StaticPhysics>() != null;
                if (!plantOrRock || !InCorridor(go.transform.position, site, view, side, clearBack, clearFront, clearHalf)) continue;
                string kind = Utils.GetPrefabName(go);
                kinds[kind] = (kinds.TryGetValue(kind, out int k) ? k : 0) + 1;
                nv.ClaimOwnership();
                ZNetScene.instance.Destroy(go);
                removed++;
            }
            yield return Sec(0.2f);
            TerrainOp op = ObjectDB.instance != null ? ObjectDB.instance.m_terrainOps.FirstOrDefault(o => o != null && o.name == "path_v2") : null;
            int ops = 0;
            if (op != null)
            {
                const float step = 1.4f;
                for (float along = -paveBack; along <= paveFront + 0.01f; along += step)
                {
                    for (float across = -paveHalf; across <= paveHalf + 0.01f; across += step)
                    {
                        UnityEngine.Object.Instantiate(op.gameObject, OnGround(site + view * along + side * across), Quaternion.identity);
                        ops++;
                    }
                    yield return null;                                      // a row a frame: each op regenerates the heightmap it paints
                }
                yield return Sec(1.5f);
                if (ClutterSystem.instance != null) ClutterSystem.instance.ClearAll();
                yield return Sec(2.5f);
            }
            string what = $"{removed} plants and rocks removed from {clearBack:0} m on the camera's side of the racks to {clearFront:0} m behind them, {clearHalf:0} m to each side" +
                          (kinds.Count > 0 ? " (" + string.Join(", ", kinds.OrderByDescending(x => x.Value).Take(10).Select(x => $"{x.Value} {x.Key}").ToArray()) + ")" : "") +
                          (op != null ? $"; {ops} path_v2 (the hoe's dirt path) operations laid 1.4 m apart over {paveBack + paveFront:0.#} x {2f * paveHalf:0.#} m"
                                      : "; NO dirt patch: ObjectDB holds no terrain op named path_v2");
            if (op == null) Result("SKIP", "R00 the test's own stage: a cleared corridor and a dirt patch under the racks, in the run's private world", "NOT ASSESSED: the dirt patch. " + what + ". The pictures are on raw ground: grass may hide the racks' feet");
            else Check(ops > 0, "R00 the test's own stage: a cleared corridor and a dirt patch under the racks, in the run's private world", what);
        }

        // Every empty slot filled by Use from the bag, the player's way (each put goes through the server's rule). What a war camp's rack
        // would hold (the lead, 2026-12-13), no item that carries its own light: the weapon slots take the next of these not yet on the
        // rack, the left shield slot a round wood shield, the right a banded shield. An item the slot will not take is logged and the next
        // one tried. fillNames: slot -> item, for the record.
        static readonly string[] CampWeapons = { "SwordIron", "SpearBronze", "AtgeirBronze", "AxeBronze", "MaceBronze", "Bow", "SwordBronze", "SpearFlint", "AxeIron", "Club" };
        static readonly string[][] CampShields = { new[] { "ShieldWood", "ShieldBronzeBuckler" }, new[] { "ShieldBanded", "ShieldBronzeBuckler" } };
        static int fillHung; static Dictionary<int, string> fillNames = new Dictionary<int, string>();
        static IEnumerator FillRack(WeaponRack rack, GameObject rackGo)
        {
            fillHung = 0; fillNames.Clear();
            ZDO z = rackGo.GetComponent<ZNetView>().GetZDO();
            var onRack = new HashSet<int>(Enumerable.Range(0, rack.SlotCount).Select(i => z.GetInt(RackKeys.Item[i])).Where(h => h != 0));
            int shieldN = 0;
            for (int i = 0; i < rack.SlotCount; i++)
            {
                bool shield = rack.KindOf(i) == "shield";
                string[] tries = shield ? CampShields[Mathf.Min(shieldN++, CampShields.Length - 1)] : CampWeapons.Where(w => !onRack.Contains(w.GetStableHashCode())).ToArray();
                if (z.GetInt(RackKeys.Item[i]) != 0) { GameObject had = ObjectDB.instance.GetItemPrefab(z.GetInt(RackKeys.Item[i])); fillNames[i] = had != null ? had.name : "?"; continue; }
                foreach (string want in tries)
                {
                    ItemDrop.ItemData it = Give(want);
                    if (it == null) { Log($"fill slot {i}: no item {want} in ObjectDB"); continue; }
                    yield return Stand2(rackGo);
                    yield return AimAt(rack, i);
                    if (rack.UseItem(Player.m_localPlayer, it)) yield return Sec(1.2f);
                    if (z.GetInt(RackKeys.Item[i]) != 0) { fillHung++; fillNames[i] = want; onRack.Add(want.GetStableHashCode()); break; }
                    Log($"fill slot {i} ({rack.KindOf(i)}): {want} was not taken; trying the next");
                }
            }
        }

        static string FillList(WeaponRack rack) => string.Join(", ", Enumerable.Range(0, rack.SlotCount).Select(i => $"{i} {rack.KindOf(i)}: {(fillNames.TryGetValue(i, out string n) ? n : "empty")}").ToArray());

        // Lays the hoe's dirt path (path_v2) over a patch and rebuilds the grass: used for the racks' stage and the tents' floors.
        static int PaintPath(Vector3 site, Vector3 view, Vector3 side, float back, float front, float half)
        {
            TerrainOp op = ObjectDB.instance != null ? ObjectDB.instance.m_terrainOps.FirstOrDefault(o => o != null && o.name == "path_v2") : null;
            if (op == null) return -1;
            int ops = 0;
            for (float along = -back; along <= front + 0.01f; along += 1.4f)
                for (float across = -half; across <= half + 0.01f; across += 1.4f)
                {
                    UnityEngine.Object.Instantiate(op.gameObject, OnGround(site + view * along + side * across), Quaternion.identity);
                    ops++;
                }
            return ops;
        }

        // The spit's camera spot from the tent's open side (the lead: the war tent's shot from the open end). Candidates round the spit,
        // 1.4 to 2.6 m out on the ground, every 20 degrees; the first whose camera point (0.8 m further back, at eye height) sees the spit's
        // centre with nothing in between, and that is dry and clear at chest height, is used. None: the old inside spot, and a line saying so.
        static Vector3[] MeatLine(GameObject spit)
        {
            CookingStation cs = spit != null ? spit.GetComponent<CookingStation>() : null;
            return cs != null && cs.m_slots != null && cs.m_slots.Length > 0 && cs.m_slots[0] != null ? new[] { cs.m_slots[0].position } : new Vector3[0];
        }

        static bool OpenView(GameObject subject, float camBack, out Vector3 spot, out string why)
        {
            // Two passes: first only spots whose camera point is outside, under no roof (Cover.GetCoverForPoint, the game's own roof test,
            // which the tent's canvas answers: S1 reads cover 0.71 and 1.00 under it), i.e. looking in through the open end; then any.
            Bounds b = ModelBounds(subject);
            for (int pass = 0; pass < 2; pass++)
                foreach (float r in new[] { 2.6f, 2.0f, 1.4f, 3.4f, 4.2f })
                    for (int k = 0; k < 18; k++)
                    {
                        Vector3 dir = Quaternion.Euler(0f, k * 20f, 0f) * subject.transform.forward;
                        Vector3 at = OnGround(b.center + dir * r);
                        Vector3 camAt = at + dir * camBack; camAt.y = b.center.y + 0.3f;      // where the levelled camera will stand (LevelCamera)
                        Cover.GetCoverForPoint(camAt, out float cover, out bool roof);
                        if (pass == 0 && !roof) continue;                 // inside the tent first (the owner's verdicts, 2026-12-13: both spits from inside)
                        // the same three lines the framing check (Clean) tests: the centre and two top corners
                        bool clear = new[] { b.center, new Vector3(b.min.x, b.max.y, b.center.z), new Vector3(b.max.x, b.max.y, b.center.z) }.Concat(MeatLine(subject)).All(tgt =>   // and a fourth line, to the meat (the lead)
                        {
                            Vector3 d = tgt - camAt;
                            return !Physics.RaycastAll(camAt, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore)
                                          .Any(h => h.collider.GetComponentInParent<Player>() == null && !h.collider.transform.IsChildOf(subject.transform))
                                   && ThinBlocker(camAt, tgt, subject) == null;           // and no collider-less pole
                        });
                        if (!clear || !SpotOk(at, out string ok)) continue;
                        spot = at; why = $"{r:0.0} m out at {k * 20} degrees from the spit's front, camera {(roof ? "under the roof" : "outside, under no roof")}; {ok}";
                        return true;
                    }
            spot = Vector3.zero; why = "no spot round the spit sees it clear";
            return false;
        }

        // ---- occluders a physics ray cannot see (the lead, after run 20261213-170446: a tent pole crossed the war-tent spit while all four
        // ray lines passed: the pole has no collider). Every small or pole-like mesh near the line (its own mesh box at most 0.5 m3, or its
        // longest side 4 times its next), tested in its own frame against its mesh's bounds; the subject, the player and the terrain skipped.
        // The big meshes (canvas, walls) have colliders and are the physics test's.
        static string ThinBlocker(Vector3 from, Vector3 to, GameObject subject)
        {
            Vector3 mid = (from + to) * 0.5f; float half = (to - from).magnitude * 0.5f;
            foreach (MeshFilter mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled || !mf.gameObject.activeInHierarchy) continue;
                if ((mr.bounds.center - mid).magnitude > half + mr.bounds.extents.magnitude) continue;
                if ((subject != null && mf.transform.IsChildOf(subject.transform)) || mf.GetComponentInParent<Player>() != null || mf.GetComponentInParent<Heightmap>() != null) continue;
                Vector3 ls = mf.transform.lossyScale, ms = mf.sharedMesh.bounds.size;
                float[] dims = { Mathf.Abs(ms.x * ls.x), Mathf.Abs(ms.y * ls.y), Mathf.Abs(ms.z * ls.z) };
                Array.Sort(dims);
                if (!(dims[0] * dims[1] * dims[2] <= 0.5f || dims[2] >= 4f * Mathf.Max(dims[1], 0.001f))) continue;
                Vector3 lf = mf.transform.InverseTransformPoint(from), lt = mf.transform.InverseTransformPoint(to);
                if (mf.sharedMesh.bounds.IntersectRay(new Ray(lf, lt - lf), out float dist) && dist <= (lt - lf).magnitude)
                    return Utils.GetPrefabName(mf.transform.root.gameObject) + "/" + mf.name;
            }
            return null;
        }

        static Vector3 ToSun => EnvMan.instance != null ? -EnvMan.instance.GetSunDirection() : Vector3.up;

        // What stands between a point and the sun: a physics hit (the terrain, a trunk, a piece), or a tree, bush or rock whose drawn
        // bounds the line passes through (crowns have no colliders). Trees and the like are listed so they can be cleared.
        static List<GameObject> SunCasters(Vector3 at, GameObject subject, out string hard)
        {
            hard = null;
            var list = new List<GameObject>();
            Ray ray = new Ray(at, ToSun);
            foreach (RaycastHit h in Physics.RaycastAll(ray, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<Player>() != null || (subject != null && h.collider.transform.IsChildOf(subject.transform))) continue;
                Component k = (Component)h.collider.GetComponentInParent<TreeBase>() ?? (Component)h.collider.GetComponentInParent<TreeLog>() ?? (Component)h.collider.GetComponentInParent<Destructible>() ?? (Component)h.collider.GetComponentInParent<MineRock>() ?? (Component)h.collider.GetComponentInParent<MineRock5>();
                if (k != null && k.GetComponent<Piece>() == null) { if (!list.Contains(k.gameObject)) list.Add(k.gameObject); }
                else hard = hard ?? (Utils.GetPrefabName(h.collider.transform.root.gameObject) + "/" + h.collider.name + $" at {h.distance:0} m");
            }
            foreach (ZNetView nv in UnityEngine.Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                if (nv == null || !nv.IsValid()) continue;
                GameObject g = nv.gameObject;
                if (g.GetComponent<Piece>() != null || list.Contains(g) || (g.transform.position - at).magnitude > 90f) continue;
                if (g.GetComponent<TreeBase>() == null && g.GetComponent<TreeLog>() == null && g.GetComponent<Destructible>() == null && g.GetComponent<MineRock>() == null && g.GetComponent<MineRock5>() == null) continue;
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
                    if (r.enabled && r.bounds.IntersectRay(ray, out float dd) && dd < 120f) { list.Add(g); break; }
            }
            return list;
        }

        // Clears what shades the piece at this hour, three passes, then says whether the sun reaches its top.
        IEnumerator SunOn(string what, GameObject piece)
        {
            int cleared = 0; string hard = null; var kinds = new List<string>();
            Bounds b = ModelBounds(piece);
            Vector3 top = b.center + Vector3.up * (b.extents.y + 0.05f);
            for (int pass = 0; pass < 3; pass++)
            {
                var casters = SunCasters(top, piece, out hard);
                if (casters.Count == 0) break;
                foreach (GameObject g in casters)
                {
                    ZNetView nv = g.GetComponent<ZNetView>();
                    if (nv == null || !nv.IsValid()) continue;
                    kinds.Add(Utils.GetPrefabName(g));
                    nv.ClaimOwnership(); ZNetScene.instance.Destroy(g); cleared++;
                }
                yield return Sec(0.5f);
            }
            var left = SunCasters(top, piece, out hard);
            Check(left.Count == 0 && hard == null, $"R00 the sun reaches the {what}: a line from its top toward the sun meets nothing (noon)",
                $"sun from {Vector3.Angle(ToSun, Vector3.up):0} degrees off the zenith; {cleared} tree(s), bush(es) or rock(s) in the way cleared{(kinds.Count > 0 ? " (" + string.Join(", ", kinds.GroupBy(x => x).Select(gp => $"{gp.Count()} {gp.Key}").ToArray()) + ")" : "")}; " +
                (hard != null ? "still in the way: " + hard : left.Count > 0 ? $"{left.Count} still in the way" : "nothing in the way"));
        }

        // ---- measured on the drawn items, not taken from the mod's own figures ----
        static IEnumerable<Vector3> MeshCorners(GameObject go, Func<Transform, bool> skip = null)
        {
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || (skip != null && skip(mf.transform))) continue;
                Bounds b = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++) yield return mf.transform.TransformPoint(new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z));
            }
            foreach (SkinnedMeshRenderer sr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skip != null && skip(sr.transform)) continue;
                Bounds b = sr.localBounds;
                for (int k = 0; k < 8; k++) yield return sr.transform.TransformPoint(new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z));
            }
        }

        // The gap between a hung shield and the rack's own model, along the slot's outward line (negative: the shield is inside the rack's
        // outline there), and how high its lowest point stands above the ground.
        static bool ShieldGap(WeaponRack rack, int slot, out float gap, out float aboveGround)
        {
            gap = aboveGround = 0f;
            Transform s = rack.SlotTransform(slot); GameObject shown = rack.Shown(slot);
            if (s == null || shown == null) return false;
            Transform root = rack.transform;
            Vector3 outward = root.InverseTransformDirection(s.forward);
            float rackFace = MeshCorners(rack.gameObject, t => t.GetComponentsInParent<Transform>().Any(p => p.name.StartsWith(WeaponRack.SlotPrefix, StringComparison.Ordinal)))
                             .Select(c => Vector3.Dot(root.InverseTransformPoint(c), outward)).DefaultIfEmpty(0f).Max();
            var corners = MeshCorners(shown).ToList();
            if (corners.Count == 0) return false;
            gap = corners.Min(c => Vector3.Dot(root.InverseTransformPoint(c), outward)) - rackFace;
            Vector3 lowest = corners.OrderBy(c => c.y).First();
            aboveGround = lowest.y - Ground(lowest);
            return true;
        }

        // How a drawn item hangs, from its own meshes in its slot's frame (the lead's R16 after run 20261213-162123, where items lay flat):
        // a weapon hangs from the top rail or stands in its bay as the owner's q01 says for its type; a shield's thinnest side along the
        // slot's outward line (its face out). The sizes are reported, so a wrong turn shows in the record and not only in a picture.
        static bool Hangs(WeaponRack rack, int slot, out string how)
        {
            how = "not drawn";
            Transform s = rack.SlotTransform(slot); GameObject shown = rack.Shown(slot);
            if (s == null || shown == null) return false;
            var pts = MeshCorners(shown).Select(c => s.InverseTransformPoint(c)).ToList();
            if (pts.Count == 0) return false;
            Vector3 size = new Vector3(pts.Max(p => p.x) - pts.Min(p => p.x), pts.Max(p => p.y) - pts.Min(p => p.y), pts.Max(p => p.z) - pts.Min(p => p.z));
            Vector3 lowPt = MeshCorners(shown).OrderBy(c => c.y).First();
            float low = lowPt.y - Ground(lowPt);                                       // the ground under the item's own lowest point (a slope)
            if (rack.KindOf(slot) == "shield")
            {
                how = $"shield: {size.x:0.00} across x {size.y:0.00} up x {size.z:0.00} out, lowest {low:0.00} m above the ground";
                return size.z <= size.x && size.z <= size.y && low >= -0.02f;
            }
            // Which way it should hang, by the owner's answer q01 (2026-12-13), judged here from the item's own type, not the mod's code:
            // one-handed weapons, tools, torches and left-hand weapons hang head down from the top rail; spears and everything else stand.
            ZDO rz = rack.GetComponent<ZNetView>().GetZDO();
            GameObject pf = ObjectDB.instance.GetItemPrefab(rz.GetInt(RackKeys.Item[slot]));
            var sh = pf != null ? pf.GetComponent<ItemDrop>().m_itemData.m_shared : null;
            bool shouldHang = sh != null && sh.m_skillType != Skills.SkillType.Spears && (sh.m_skillType == Skills.SkillType.Pickaxes ||
                              (sh.m_itemType == ItemDrop.ItemData.ItemType.OneHandedWeapon || sh.m_itemType == ItemDrop.ItemData.ItemType.Tool
                                  || sh.m_itemType == ItemDrop.ItemData.ItemType.Torch || sh.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft));
            Transform rt = rack.transform;
            var rp = MeshCorners(shown).Select(c => rt.InverseTransformPoint(c)).ToList();
            Vector3 rs = new Vector3(rp.Max(q => q.x) - rp.Min(q => q.x), rp.Max(q => q.y) - rp.Min(q => q.y), rp.Max(q => q.z) - rp.Min(q => q.z));
            float top = rp.Max(q => q.y);                                              // above the rack's foot
            bool hung = top >= 1.35f && low >= 0.20f && rs.y >= rs.x && rs.y >= rs.z;   // straight down from the rail, clear of the ground and the lower rails (0.18 m)
            bool stands = size.y >= size.x && size.y >= size.z && low >= -0.02f && low <= 0.25f;   // along the slot's lean, on the ground
            bool tooLong = shouldHang && rs.y > 1.5f;                                 // the mod stands an item too long to hang clear: allowed
            how = $"{(shouldHang ? "should hang" : "should stand")}, {(shouldHang ? (hung ? "hangs from the rail" : stands ? "stands" : "neither") : (stands ? "stands" : hung ? "hangs from the rail" : "neither"))}: {size.x:0.00} across x {size.y:0.00} along x {size.z:0.00} out, top {top:0.00} m up, lowest {low:0.00} m above the ground";
            return shouldHang ? (hung || (tooLong && stands)) : stands;
        }

        // The quality glow on a drawn item: each ParticleIntensityScaler's intensity (0 = off, as for quality 1 to 4).
        static string Scalers(GameObject shown, out float maxIntensity)
        {
            maxIntensity = 0f;
            if (shown == null) return "not drawn";
            var sc = shown.GetComponentsInChildren<ParticleIntensityScaler>(true);
            if (sc.Length == 0) return "no quality glow";
            maxIntensity = sc.Max(x => x.intensity);
            return $"{sc.Length} quality-glow scaler(s), intensity {string.Join("/", sc.Select(x => x.intensity.ToString("0.##")).ToArray())}";
        }

        // A spot the player (and so the camera behind them) may stand on: dry ground, and no solid collider at chest height.
        static bool SpotOk(Vector3 at, out string why)
        {
            float sea = ZoneSystem.instance.m_waterLevel;
            Collider[] inside = Physics.OverlapSphere(at + Vector3.up * 1.1f, 0.4f, RSolidMask).Where(c => c.GetComponentInParent<Player>() == null).ToArray();
            why = $"ground {at.y:0.0} m (sea {sea:0.0}), {inside.Length} solid collider(s) at chest height{(inside.Length > 0 ? ": " + string.Join(", ", inside.Take(3).Select(c => Utils.GetPrefabName(c.transform.root.gameObject)).ToArray()) : "")}";
            return at.y > sea + 0.3f && inside.Length == 0;
        }

        IEnumerator PhaseR()
        {
            RefreshBuilt();
            Player me = Player.m_localPlayer;
            Localization loc = Localization.instance;
            // R runs alone too (-Only R, the shots run): then phase P built nothing, so R sets up the site and builds its own rack and
            // armor rack the way P does (Player.PlacePiece). The first shots run, 2026-12-13, failed here for want of this.
            if (origin == Vector3.zero)
            {
                if (EnvMan.instance != null) { EnvMan.instance.m_debugEnv = "Clear"; EnvMan.instance.m_debugTimeOfDay = true; EnvMan.instance.m_debugTime = 0.5f; }
                yield return FindOpenSite(me.transform.position);
                origin = rSite;
                Result("INFO", "R0 site", rSiteWhy);
                east = me.transform.right; east.y = 0f; east.Normalize();
                north = me.transform.forward; north.y = 0f; north.Normalize();
            }
            foreach (string pf in new[] { "OP_WeaponRack" })
            {
                if (built.TryGetValue(pf, out GameObject had) && had != null) continue;
                Vector3 spot = Site(pf == "OP_WeaponRack" ? 0f : -6f, 10f);
                int cleared = ClearAround(spot, 14f);      // 14 m: the camera stands up to about 9 m off once the rack is full (the 15:15 run)
                yield return Sec(0.5f);
                GameObject made = Build(pf, Site(pf == "OP_WeaponRack" ? 0f : -6f, 10f), Quaternion.LookRotation(north));
                Result("INFO", "R0 site for " + pf, $"dry level ground {Ground(spot):0.0} m (sea {ZoneSystem.instance.m_waterLevel:0.0}); {cleared} tree(s), rock(s) or bush(es) cleared within 14 m");
                Result("INFO", "R0 " + pf + " built by phase R", made != null ? "phase P did not run: built here with Player.PlacePiece" : "Player.PlacePiece made no instance");
                if (made != null) Remember(pf, made);
            }
            // R00: phase R's own preconditions, as result lines, before any check or shot (the lead, 2026-12-13: three runs died on three
            // rig faults after the site was set up). Any one failing stops the phase here, with its cause in the record.
            // the stage: the rack at Site(0,10) and the armor rack at Site(-6,10) both face north, so their cameras stand to the south
            // the dirt patch and the cleared corridor follow the rack wherever it stands: in a full run phase P built it, not R, and the
            // patch laid at R's own site missed it (run 20261213-181420: the full rack's pictures in tall grass)
            GameObject stageRack = built.TryGetValue("OP_WeaponRack", out GameObject sr) && sr != null ? sr : null;
            Vector3 stageFwd = stageRack != null ? Vector3.ProjectOnPlane(stageRack.transform.forward, Vector3.up).normalized : north;
            Vector3 stageRight = stageRack != null ? Vector3.ProjectOnPlane(stageRack.transform.right, Vector3.up).normalized : east;
            yield return Stage(stageRack != null ? stageRack.transform.position : Site(0f, 10f), stageFwd, stageRight, 12f, 8f, 10f, 5f, 2f, 4f);
            // creatures near the site (the 15:40 run's camp frame had one in it; one near the site can also break a check)
            int beasts = ClearCreatures(origin, 60f);
            Result("INFO", "R00 creatures within 60 m of the site removed (the test world only)", $"{beasts} removed; each shot also removes any within 40 m first");
            // the racks in open sun at noon (the lead, after run 20261213-170446: in the trees' shade the rack read near-black and its stain
            // could not be judged): what shades each one's top is cleared, then a line from its top toward the sun must meet nothing
            foreach (string pf in new[] { "OP_WeaponRack" })
                if (built.TryGetValue(pf, out GameObject sunPiece) && sunPiece != null) yield return SunOn("weapon rack", sunPiece);
            yield return Sec(2f);
            float fromSite = Vector3.Distance(me.transform.position, origin);
            bool nearOk = fromSite <= 20f;
            Check(nearOk, "R00 the player stands within 20 m of the chosen site", $"{fromSite:0.0} m from it");
            bool piecesOk = true;
            foreach (string pf in new[] { "OP_WeaponRack" })
            {
                bool has = built.TryGetValue(pf, out GameObject g) && g != null;
                ZNetView nv = has ? g.GetComponent<ZNetView>() : null;
                bool alive = has && nv != null && nv.IsValid() && nv.GetZDO() != null;
                piecesOk &= alive;
                Check(alive, $"R00 {pf} still exists 2 s after it was built (alive, ZDO valid)", has ? $"at {g.transform.position:F1}, ZDO valid {nv != null && nv.IsValid()}" : "gone");
            }
            bool spotsOk = true;
            Spot rackSpot = default;
            if (piecesOk)
            {
                rackSpot = FixSpot(built["OP_WeaponRack"], 0.45f, 1.5f, 0.35f);       // aimed at 45%, so the 35% bar holds with room
                foreach (var shot in new[] { ("rack shots (empty, part filled, full, night)", rackSpot) })
                {
                    bool ok = SpotOk(shot.Item2.from, out string why);
                    spotsOk &= ok;
                    Check(ok, $"R00 the fixed camera spot for the {shot.Item1} is on dry ground and not inside a collider", why + "; " + shot.Item2.why);
                }
            }
            if (!nearOk || !piecesOk || !spotsOk) { Result("FAIL", "R00 preconditions", "phase R stops here: see the R00 line(s) above"); yield break; }
            if (!built.TryGetValue("OP_WeaponRack", out GameObject rackGo) || rackGo == null) { Result("FAIL", "R rack", "not built, by phase P or here"); yield break; }
            WeaponRack rack = rackGo.GetComponent<WeaponRack>();
            ZDO zdo = rackGo.GetComponent<ZNetView>().GetZDO();
            int w0 = Enumerable.Range(0, rack.SlotCount).FirstOrDefault(i => rack.KindOf(i) == "weapon");
            int w1 = Enumerable.Range(0, rack.SlotCount).Where(i => rack.KindOf(i) == "weapon").Skip(1).DefaultIfEmpty(-1).First();
            int s0 = Enumerable.Range(0, rack.SlotCount).Where(i => rack.KindOf(i) == "shield").DefaultIfEmpty(-1).First();
            Stand(OnGround(rackGo.transform.position - rackGo.transform.forward * 2.2f) + Vector3.up * 0.2f);
            yield return Sec(1.5f);

            yield return AimAt(rack, w0);
            string hover = rack.GetHoverText();
            Check(rack.SlotCount > 0 && w1 >= 0 && s0 >= 0 && aimedOk && hover.Contains(loc.Localize("$gmw_rack_slot_weapon")) && !MissingToken(hover),
                "R1 the weapon rack has weapon and shield slots, and looking at an empty one says so (B20)",
                $"{rack.SlotCount} slots, aimed at slot {w0}: {aimedOk}; hover '{hover.Replace("\n", " | ")}'");
            yield return LookFixed(rackSpot);
            yield return Clean("R_rack_empty", rackGo);                       // the feature page: empty

            // R2: the held sword, by Use
            ItemDrop.ItemData sword = Give("SwordIron", 2);
            me.EquipItem(sword);
            yield return Sec(0.5f);
            yield return AimAt(rack, w0);
            rack.Interact(me, false, false);
            yield return Sec(2f);
            int swordHash = "SwordIron".GetStableHashCode();
            Check(zdo.GetInt(RackKeys.Item[w0]) == swordHash && Count("SwordIron") == 0 && rack.Shown(w0) != null && rack.Shown(w0).GetComponentInChildren<Renderer>() != null,
                "R2 the sword in the player's hand is hung on the rack by Use: the server wrote it, it is drawn in its slot, and it left the bag (B20)",
                $"slot {w0} holds {zdo.GetInt(RackKeys.Item[w0])} (want {swordHash}), swords in the bag {Count("SwordIron")}, drawn {rack.Shown(w0) != null}");

            // R3: the held shield
            ItemDrop.ItemData shield = Give("ShieldWood");
            me.EquipItem(shield);
            yield return Sec(0.5f);
            yield return AimAt(rack, s0);
            rack.Interact(me, false, false);
            yield return Sec(2f);
            Check(zdo.GetInt(RackKeys.Item[s0]) == "ShieldWood".GetStableHashCode() && Count("ShieldWood") == 0 && rack.Shown(s0) != null,
                "R3 the shield in the player's hand is hung in a shield slot (B20)", $"slot {s0} holds a shield {zdo.GetInt(RackKeys.Item[s0]) != 0}, drawn {rack.Shown(s0) != null}, shields in the bag {Count("ShieldWood")}");
            bool g0 = ShieldGap(rack, s0, out float gap0, out float up0) && Hangs(rack, s0, out _);
            Check(g0 && gap0 >= 0f && up0 >= 0f, "R12 the round wood shield hangs face out, clear of the rack's post, and above the ground (B20; the 15:40 run's frames had it half inside the post)",
                $"slot {s0}: {(g0 ? $"{gap0 * 100f:0.#} cm outside the rack's outline, lowest point {up0:0.00} m above the ground" : "not measured (not drawn)")}; the mod moved it out {WeaponRack.LastShieldClear.moved * 100f:0.#} cm");

            // R4: an axe from the bag, the hotbar's path (Player.UseHotbarItem calls the hovered Interactable's UseItem)
            ItemDrop.ItemData axe = Give("AxeBronze");
            yield return AimAt(rack, w1);
            bool used = rack.UseItem(me, axe);
            yield return Sec(2f);
            Check(used && zdo.GetInt(RackKeys.Item[w1]) == "AxeBronze".GetStableHashCode() && Count("AxeBronze") == 0,
                "R4 an axe chosen from the bag (the hotbar's way) is hung too (B20)", $"UseItem {used}, slot {w1} holds an axe {zdo.GetInt(RackKeys.Item[w1]) != 0}, axes in the bag {Count("AxeBronze")}");
            yield return LookFixed(rackSpot);
            yield return Clean("R_rack_part_filled", rackGo);                 // the feature page: part filled

            // R5: wood is not a weapon
            int slotFree = Enumerable.Range(0, rack.SlotCount).Where(i => rack.KindOf(i) == "weapon" && zdo.GetInt(RackKeys.Item[i]) == 0).DefaultIfEmpty(-1).First();
            ItemDrop.ItemData wood = Give("Wood");
            int woodBefore = Count("Wood");
            bool tookWood = false;
            if (slotFree >= 0) { yield return AimAt(rack, slotFree); rack.UseItem(me, wood); yield return Sec(1f); tookWood = zdo.GetInt(RackKeys.Item[slotFree]) != 0; }
            Check(slotFree >= 0 && !tookWood && Count("Wood") == woodBefore, "R5 wood is refused: it cannot hang on a weapon rack, and it stays in the bag (B20)", $"slot {slotFree} still empty {!tookWood}, wood in the bag {Count("Wood")} (was {woodBefore})");

            // R6: take the sword back
            yield return Stand2(rackGo);
            yield return AimAt(rack, w0);
            rack.Interact(me, false, false);
            yield return Sec(2f);
            ItemDrop.ItemData back = me.GetInventory().GetAllItems().FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "SwordIron");
            Check(back != null && back.m_quality == 2 && zdo.GetInt(RackKeys.Item[w0]) == 0 && rack.Shown(w0) == null,
                "R6 Use on a hung sword takes it back down: it is in the bag with its quality, the slot is empty (B20)", $"in the bag {back != null}, quality {(back != null ? back.m_quality : 0)} (want 2), slot {w0} empty {zdo.GetInt(RackKeys.Item[w0]) == 0}");

            // R7: away and back: the rack is made again from its ZDO
            ZDOID rackId = zdo.m_uid;
            Vector3 home = me.transform.position;
            yield return Travel(home + new Vector3(600f, 0f, 600f));
            yield return Travel(home);
            RefreshBuilt();
            GameObject again = ZNetScene.instance.FindInstance(rackId);
            WeaponRack rack2 = again != null ? again.GetComponent<WeaponRack>() : null;
            if (rack2 != null) yield return Sec(1f);
            Check(travelOk && rack2 != null && rack2 != rack && rack2.Shown(s0) != null && rack2.Shown(w1) != null,
                "R7 after the rack's zone unloads and loads again it still holds and draws the shield and the axe (B20; a stand-in for a relog: a real one is the join test)",
                $"made again {again != null && again != rackGo}, shield drawn {rack2 != null && rack2.Shown(s0) != null}, axe drawn {rack2 != null && rack2.Shown(w1) != null}");
            if (rack2 != null) { rack = rack2; rackGo = again; zdo = again.GetComponent<ZNetView>().GetZDO(); built["OP_WeaponRack"] = again; }

            // R8: a ward built here, then its builder changed on its ZDO to somebody else. This game's live ward still thinks the
            // player built it (Piece.m_creator is read once, at Awake), so the player's own check lets the put through, and the
            // SERVER's rule, which reads the ZDO, is what refuses it.
            GameObject ward = Build("guard_stone", OnGround(rackGo.transform.position + rackGo.transform.right * 4f), Quaternion.identity);
            yield return Sec(1f);
            int freeW = Enumerable.Range(0, rack.SlotCount).Where(i => rack.KindOf(i) == "weapon" && zdo.GetInt(RackKeys.Item[i]) == 0).DefaultIfEmpty(-1).First();
            bool refused = false; int swordsAfter = -1;
            if (ward != null && freeW >= 0)
            {
                ZDO wz = ward.GetComponent<ZNetView>().GetZDO();
                wz.Set(ZDOVars.s_enabled, true);
                wz.Set(ZDOVars.s_creator, 424242L);
                wz.Set(ZDOVars.s_permitted, 0);
                ItemDrop.ItemData sword2 = me.GetInventory().GetAllItems().FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "SwordIron");
                yield return Stand2(rackGo);
                yield return AimAt(rack, freeW);
                if (sword2 != null) rack.UseItem(me, sword2);
                yield return Sec(2f);
                refused = zdo.GetInt(RackKeys.Item[freeW]) == 0;
                swordsAfter = Count("SwordIron");
                wz.Set(ZDOVars.s_enabled, false);
            }
            Check(ward != null && freeW >= 0 && refused && swordsAfter == 1, "R8 inside a ward this player is not on, the SERVER refuses the put and the sword comes back to the bag (B20, hard rule 3)",
                $"ward built {ward != null}, slot {freeW} still empty {refused}, swords in the bag {swordsAfter} (want 1)");

            // The feature page's pictures (the lead, 2026-12-13): every slot filled, the same at night, and the rack beside a war tent and the
            // supply cache. Filled by Use from the bag, the player's way, so these slots also go through the server's rule.
            if (ward != null && ward.GetComponent<ZNetView>() != null && ward.GetComponent<ZNetView>().IsValid()) ZNetScene.instance.Destroy(ward);   // out of the full shots' frame

            // R17 (the lead, 2026-12-13): one item of every kind the slot filter may take, hung, measured by R16's rule (Hangs, from the
            // item's own meshes) and taken back, on an empty weapon slot and an empty shield slot of this rack. An item the slot refuses is
            // listed with the hover line; one that hangs wrong is a FAIL line by name.
            var kinds = new (string kind, string prefab)[] {
                ("sword", "SwordBronze"), ("axe", "AxeIron"), ("mace", "MaceBronze"), ("club", "Club"), ("knife", "KnifeFlint"), ("spear", "SpearFlint"),
                ("atgeir", "AtgeirBronze"), ("bow", "Bow"), ("crossbow", "CrossbowArbalest"), ("staff", "StaffFireball"), ("pickaxe", "PickaxeBronze"),
                ("torch", "Torch"), ("round shield", "ShieldWood"), ("buckler", "ShieldBronzeBuckler"), ("tower shield", "ShieldWoodTower") };
            int sweepW = Enumerable.Range(0, rack.SlotCount).Where(i => rack.KindOf(i) == "weapon" && zdo.GetInt(RackKeys.Item[i]) == 0).DefaultIfEmpty(-1).First();
            int sweepS = Enumerable.Range(0, rack.SlotCount).Where(i => rack.KindOf(i) == "shield" && zdo.GetInt(RackKeys.Item[i]) == 0).DefaultIfEmpty(-1).First();
            var sweepLines = new List<string>(); var wrong = new List<string>(); int hungN = 0, refusedN = 0, missingN = 0;
            foreach (var kd in kinds)
            {
                bool shieldKind = kd.kind.Contains("shield") || kd.kind == "buckler";
                int slot = shieldKind ? sweepS : sweepW;
                if (slot < 0) { sweepLines.Add($"{kd.kind} {kd.prefab}: no empty slot"); wrong.Add(kd.kind); continue; }
                ItemDrop.ItemData it = Give(kd.prefab);
                if (it == null) { sweepLines.Add($"{kd.kind} {kd.prefab}: not in ObjectDB"); missingN++; continue; }
                yield return Stand2(rackGo);
                yield return AimAt(rack, slot);
                rack.UseItem(me, it);
                yield return Sec(1.2f);
                if (zdo.GetInt(RackKeys.Item[slot]) == kd.prefab.GetStableHashCode())
                {
                    hungN++;
                    bool ok = Hangs(rack, slot, out string how);
                    if (!ok) wrong.Add($"{kd.kind} ({kd.prefab})");
                    sweepLines.Add($"{kd.kind} {kd.prefab}: {(ok ? "ok" : "WRONG")} {how}");
                    yield return AimAt(rack, slot);
                    rack.Interact(me, false, false);
                    yield return Sec(1.2f);
                    if (zdo.GetInt(RackKeys.Item[slot]) != 0) { sweepLines.Add($"  ({kd.prefab} could not be taken back: the sweep stops)"); wrong.Add("take-back"); break; }
                }
                else
                {
                    refusedN++;
                    sweepLines.Add($"{kd.kind} {kd.prefab}: refused; hover '{rack.GetHoverText().Replace("\n", " | ")}'");
                }
            }
            Check(wrong.Count == 0 && hungN > 0, "R17 one item of every kind the rack may take hangs the right way (R16's rule: hung from the rail or standing, by its type), and is taken back (B20)",
                $"{hungN} hung, {refusedN} refused, {missingN} not in the game, {wrong.Count} wrong{(wrong.Count > 0 ? ": " + string.Join(", ", wrong.ToArray()) : "")}; " + string.Join("; ", sweepLines.ToArray()));

            yield return FillRack(rack, rackGo);
            int filled = fillHung;
            int full = Enumerable.Range(0, rack.SlotCount).Count(i => zdo.GetInt(RackKeys.Item[i]) != 0);
            Check(full == rack.SlotCount, "R10 every slot of the rack can be filled (B20)", $"{full} of {rack.SlotCount} slots hold an item ({filled} hung just now)");
            Result("INFO", "R10 what hangs on the rack, by slot", FillList(rack));
            var hangLines = new List<string>(); int hangOk = 0;
            for (int i = 0; i < rack.SlotCount; i++)
            {
                bool h = Hangs(rack, i, out string how);
                if (h) hangOk++;
                hangLines.Add($"{i} {(fillNames.TryGetValue(i, out string hn) ? hn : "?")} {(h ? "ok" : "WRONG")}: {how}");
            }
            Check(hangOk == rack.SlotCount, "R16 every item hangs the right way: one-handed weapons and tools head down from the top rail, spears and long weapons standing in their bays, shields face out (B20)",
                $"{hangOk} of {rack.SlotCount}; " + string.Join("; ", hangLines.ToArray()));

            // R13: the quality glow on every drawn item is what the game shows for its quality: off for quality 1 to 4
            // (ParticleIntensityScaler.SetQuality, ParticleIntensityScaler.cs:148-162). The 15:40 run drew it at full strength.
            var glow = new List<string>(); int withScaler = 0; float worst = 0f;
            for (int i = 0; i < rack.SlotCount; i++)
            {
                string sc = Scalers(rack.Shown(i), out float mx);
                if (rack.Shown(i) != null && rack.Shown(i).GetComponentsInChildren<ParticleIntensityScaler>(true).Length > 0) withScaler++;
                worst = Mathf.Max(worst, mx);
                glow.Add($"{i} {(fillNames.TryGetValue(i, out string nm) ? nm : "?")}: {sc}");
            }
            if (withScaler == 0) Result("SKIP", "R13 the hung items' quality glow is off, as on the game's own item stand", "NOT ASSESSED: none of the hung items carries a quality-glow scaler. " + string.Join("; ", glow.ToArray()));
            else Check(worst == 0f, "R13 the hung items' quality glow is off, as on the game's own item stand (quality 1 to 4)", $"{withScaler} of {rack.SlotCount} carry one, highest intensity {worst:0.##}; " + string.Join("; ", glow.ToArray()));

            yield return LookFixed(rackSpot);
            yield return Clean("R_rack_full", rackGo);                        // the feature page: full, in sun (R00 cleared what shaded it)

            // (The shade frame is gone: the owner dismissed its plate, 2026-12-13, and its check R18 passed while the board's shade fell
            // beside the rack, run 20261213-171946: a check that could not see its own claim.)

            // Night, with the game's own standing torch beside the rack (the lead): piece_groundtorch_wood, front right, fuel as the game gives it.
            GameObject torch = Build("piece_groundtorch_wood", OnGround(rackGo.transform.position + rackGo.transform.right * 1.5f + rackGo.transform.forward * 0.4f), Quaternion.LookRotation(north));
            yield return Sec(1f);
            float tFuel = torch != null && torch.GetComponent<ZNetView>().IsValid() ? torch.GetComponent<ZNetView>().GetZDO().GetFloat(ZDOVars.s_fuel) : -1f;
            Result("INFO", "R night torch", torch != null ? $"the game's own standing torch (piece_groundtorch_wood) beside the rack, fuel {tFuel:0.#}" : "not built: the night shot has no torch");
            if (EnvMan.instance != null) { EnvMan.instance.m_debugTime = 0.97f; yield return Sec(2f); }
            yield return LookFixed(rackSpot);
            yield return Clean("R_rack_full_night", rackGo);                  // the feature page: at night, by the torch
            if (EnvMan.instance != null) { EnvMan.instance.m_debugTime = 0.5f; yield return Sec(2f); }
            if (torch != null && torch.GetComponent<ZNetView>().IsValid()) ZNetScene.instance.Destroy(torch);

            // R14, the control (the lead, 2026-12-13): the same item at the same quality on the game's own item stand beside the rack.
            // The same glow strength on both: the glow is the item's; a stronger one on the rack only: a defect. One frame, not for the page.
            int ctlSlot = Enumerable.Range(0, rack.SlotCount).Where(i => rack.Shown(i) != null && rack.Shown(i).GetComponentsInChildren<ParticleIntensityScaler>(true).Length > 0).DefaultIfEmpty(-1).First();
            string ctlItem = ctlSlot >= 0 && fillNames.TryGetValue(ctlSlot, out string cn) ? cn : "SwordIron";
            GameObject standCtl = Build("itemstandh", OnGround(rackGo.transform.position + rackGo.transform.right * 1.7f - rackGo.transform.forward * 0.4f), Quaternion.LookRotation(north));
            yield return Sec(1f);
            ItemStand vStand = standCtl != null ? standCtl.GetComponent<ItemStand>() : null;
            ItemDrop.ItemData ctl = Give(ctlItem, ctlSlot >= 0 && rack.Shown(ctlSlot) != null ? Mathf.Max(1, RackItems.Read(zdo.GetByteArray(RackKeys.Data[ctlSlot]), out _)?.m_quality ?? 1) : 1);
            bool ctlOn = vStand != null && ctl != null && vStand.UseItem(me, ctl);
            yield return Sec(2.5f);
            float stI = 0f, rkI2 = 0f;
            string onStand = vStand != null ? Scalers(vStand.gameObject, out stI) : "no stand";
            string onRack = ctlSlot >= 0 ? Scalers(rack.Shown(ctlSlot), out rkI2) : "no item with a scaler on the rack";
            if (ctlSlot < 0 || vStand == null || !ctlOn) Result("SKIP", "R14 control: the same item on the game's own item stand glows as it does on the rack", $"NOT ASSESSED: item with a scaler on the rack {ctlSlot >= 0}, stand built {vStand != null}, item put on it {ctlOn} ({ctlItem})");
            else Check(Mathf.Abs(stI - rkI2) < 0.01f, "R14 control: the same item on the game's own item stand glows as it does on the rack", $"{ctlItem}: rack slot {ctlSlot} {onRack}; itemstandh {onStand}");
            yield return LookFixed(rackSpot);
            yield return Clean("X_control_itemstand", rackGo, 0f);           // a control frame, not for the page
            if (standCtl != null && standCtl.GetComponent<ZNetView>().IsValid()) ZNetScene.instance.Destroy(standCtl);

            // R14b (the lead): the orange on the bronze spear's tip in the 16:37 run's full frame. The same spear at the same quality on the
            // game's own WALL item stand beside the rack, in the same light: one control frame. The wall stand needs a wall: a woodwall
            // (2 x 2 m, 0.3 m thick, its pivot at its centre: tools\probe\gmw-probe.txt), the stand 2 cm into its south face.
            Vector3 wallAt = OnGround(rackGo.transform.position + rackGo.transform.right * 2.8f) + Vector3.up * 1f;
            GameObject wallGo = Build("woodwall", wallAt, Quaternion.LookRotation(north));
            yield return Sec(1f);
            GameObject wallStand = Build("itemstand", wallAt - north * 0.13f + Vector3.up * 0.3f, Quaternion.LookRotation(-north));
            yield return Sec(1.5f);
            ItemStand wStand = wallStand != null ? wallStand.GetComponent<ItemStand>() : null;
            int spearSlot = fillNames.Where(kv => kv.Value == "SpearBronze").Select(kv => kv.Key).DefaultIfEmpty(-1).First();
            ItemDrop.ItemData spear = Give("SpearBronze", 1);
            bool spearOn = wStand != null && spear != null && wStand.UseItem(me, spear);
            yield return Sec(2.5f);
            float wI = 0f, rI = 0f;
            string onWall = wStand != null ? Scalers(wStand.gameObject, out wI) : "no wall stand";
            string onRk = spearSlot >= 0 ? Scalers(rack.Shown(spearSlot), out rI) : "no bronze spear on the rack";
            if (wStand == null || !spearOn || spearSlot < 0) Result("SKIP", "R14b control: the bronze spear on the game's own wall stand beside the rack", $"NOT ASSESSED: wall built {wallGo != null}, stand built {wStand != null}, spear put on it {spearOn}, spear on the rack {spearSlot >= 0}");
            else Check(Mathf.Abs(wI - rI) < 0.01f, "R14b control: the bronze spear on the game's own wall stand beside the rack glows as it does on the rack (frame X_control_spear)", $"rack slot {spearSlot} {onRk}; wall stand {onWall}");
            Bounds both = ModelBounds(rackGo);
            if (wallStand != null) both.Encapsulate(ModelBounds(wallStand));
            Spot ctlSpot = FixSpotB(both, rackGo.transform, 0.4f, 1.5f, 0.2f);       // the rack AND the wall stand in frame (the lead)
            yield return LookFixed(ctlSpot);
            yield return Clean("X_control_spear", rackGo, 0f);              // a control frame, not for the page: the spear on the rack and on the wall stand
            if (wallStand != null && wallStand.GetComponent<ZNetView>().IsValid()) ZNetScene.instance.Destroy(wallStand);
            if (wallGo != null && wallGo.GetComponent<ZNetView>().IsValid()) ZNetScene.instance.Destroy(wallGo);

            // R11, the camp shot, on untouched grass (the lead: one shot stays in the grass): a second rack 24 m north of the first, past
            // the dirt patch, filled the same way, beside a war tent and the supply cache. Trees and rocks are cleared; the grass is not.
            Quaternion face = Quaternion.LookRotation(north);
            // The camp's place: the flattest of a ring of candidates 26-38 m from the site, at least 16 m from the dirt patch and 14 m
            // from the tents' sites, measured on the loaded ground (Ground) over the camp's 7 m and its camera spot 6.5 m south. Run
            // 20261213-163737 put the camp at a fixed 34 m north, on a hillside nothing had checked.
            Vector3 campAt = Site(0f, 34f); float campRange = float.MaxValue; string campWhy2 = "";
            Vector3 patch = Site(-3f, 10f);
            foreach (float r in new[] { 26f, 32f, 38f })
                for (int k = 0; k < 12; k++)
                {
                    Vector3 c = OnGround(origin + Quaternion.AngleAxis(k * 30f, Vector3.up) * north * r);
                    if (Vector3.Distance(c, patch) < 16f || Vector3.Distance(c, Site(10f, 10f)) < 14f || Vector3.Distance(c, Site(24f, 10f)) < 14f) continue;
                    if (c.y < ZoneSystem.instance.m_waterLevel + 1f) continue;
                    float lo = c.y, hi = c.y;
                    var probes = Enumerable.Range(0, 8).Select(j => c + Quaternion.AngleAxis(j * 45f, Vector3.up) * Vector3.forward * 7f).Concat(new[] { c - north * 6.5f });
                    foreach (Vector3 q in probes) { float y = Ground(q); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                    if (hi - lo < campRange) { campRange = hi - lo; campAt = c; campWhy2 = $"{r:0} m out at {k * 30} degrees, the ground rises {hi - lo:0.00} m over the camp and its camera spot"; }
                }
            Result("INFO", "R11 the camp's place", campWhy2.Length > 0 ? campWhy2 : "no candidate: the fixed spot 34 m north");
            int campCleared = ClearAround(campAt, 14f);
            yield return Sec(0.5f);
            // the camp on cleared dirt (the owner, 2026-12-13: "clear the ground to dirt for grass isnt in the way"): the hoe's dirt path
            // under the camp and its camera line, the grass rebuilt
            int campOps = PaintPath(campAt + north * 0.5f, north, east, 9f, 4f, 7f);
            yield return Sec(1.5f);
            if (ClutterSystem.instance != null) ClutterSystem.instance.ClearAll();
            yield return Sec(2f);
            Result("INFO", "R11 the camp's ground", campOps >= 0 ? $"{campOps} path_v2 operations: dirt from 9 m in front of the camp to 4 m behind, 7 m to each side" : "NOT laid: no path_v2 op");
            GameObject campRackGo = Build("OP_WeaponRack", campAt, face);
            GameObject campTent = Build("OP_WarTent", OnGround(campAt + east * 4.2f + north * 1.5f), face);
            GameObject campCache = Build("OP_SupplyCache", OnGround(campAt - east * 2.6f), face);
            yield return Sec(1.5f);
            WeaponRack campRack = campRackGo != null ? campRackGo.GetComponent<WeaponRack>() : null;
            int campFull = 0;
            if (campRack != null)
            {
                yield return FillRack(campRack, campRackGo);
                ZDO cz = campRackGo.GetComponent<ZNetView>().GetZDO();
                campFull = Enumerable.Range(0, campRack.SlotCount).Count(i => cz.GetInt(RackKeys.Item[i]) != 0);
                Spot campSpot = FixSpotB(FrameBounds(campRackGo), campRackGo.transform, 0.30f, 2.0f, 0.15f);   // by the rack's own frame, not the atgeir (the lead); the bar stays 15%
                campSpot.aim += east * 1.0f;                                    // between the rack and the tent
                bool campOk = SpotOk(campSpot.from, out string campWhy);
                Check(campOk, "R11 the camp shot's camera spot is on dry ground and not inside a collider", campWhy + "; " + campSpot.why);
                yield return LookFixed(campSpot, false);                       // not levelled: from eye height
                yield return Clean("R_rack_in_camp", campRackGo, 0.15f);       // the feature page: beside a war tent and the supply cache

                // R15 (the lead): a tower shield in each shield slot either fits (clear of the post and above the ground) or is refused with
                // a hover line saying why. On the camp rack, after its picture: its two shields are taken down and a wood tower shield hung in each.
                var towerLines = new List<string>(); bool towersOk = true;
                for (int i = 0; i < campRack.SlotCount; i++)
                {
                    if (campRack.KindOf(i) != "shield") continue;
                    yield return Stand2(campRackGo);
                    yield return AimAt(campRack, i);
                    if (cz.GetInt(RackKeys.Item[i]) != 0) { campRack.Interact(me, false, false); yield return Sec(1.5f); }
                    ItemDrop.ItemData tower = Give("ShieldWoodTower");
                    yield return AimAt(campRack, i);
                    bool tookTower = tower != null && campRack.UseItem(me, tower);
                    yield return Sec(1.5f);
                    bool hung = cz.GetInt(RackKeys.Item[i]) == "ShieldWoodTower".GetStableHashCode();
                    if (hung)
                    {
                        bool m = ShieldGap(campRack, i, out float tg, out float tu);
                        bool faceOut = Hangs(campRack, i, out string thow);
                        bool ok = m && tg >= 0f && tu >= 0f && faceOut;
                        towersOk &= ok;
                        towerLines.Add($"slot {i}: hung, face out {faceOut} ({thow}), {(m ? $"{tg * 100f:0.#} cm outside the rack's outline, lowest point {tu:0.00} m above the ground" : "not measured")}");
                    }
                    else
                    {
                        string hv = campRack.GetHoverText().Replace("\n", " | ");
                        bool says = !MissingToken(hv) && hv.Length > 0;
                        towersOk &= says;
                        towerLines.Add($"slot {i}: refused (UseItem {tookTower}); hover '{hv}'");
                    }
                }
                Check(towerLines.Count > 0 && towersOk, "R15 a tower shield in each shield slot fits clear of the post and above the ground, or is refused with a hover line (B20)", string.Join("; ", towerLines.ToArray()));
                // (no picture of the tower shields: the owner, 2026-12-13, "tower shields not for photos"; R15 stays a check)
            }
            else Result("FAIL", "F R_rack_in_camp frames its subject", "the camp's second rack was not built");
            Result("INFO", "R11 the rack in camp", $"a second rack on cleared dirt at {Vector3.Distance(campAt, rackGo.transform.position):0} m from the first ({campCleared} tree(s), rock(s) or bush(es) cleared within 14 m, then dirt laid), {campFull} of {(campRack != null ? campRack.SlotCount : 0)} slots filled; war tent built {campTent != null}, supply cache built {campCache != null}; screenshot R_rack_in_camp");

            // R9: broken, it drops what it holds
            Vector3 at = rackGo.transform.position;
            rackGo.GetComponent<WearNTear>().Remove(false);
            yield return Sec(2f);
            var drops = UnityEngine.Object.FindObjectsByType<ItemDrop>(FindObjectsSortMode.None).Where(d => Vector3.Distance(d.transform.position, at) < 5f).Select(d => Utils.GetPrefabName(d.gameObject)).ToList();
            Check(drops.Contains("ShieldWood") && drops.Contains("AxeBronze"), "R9 a weapon rack that is broken drops the shield and the axe it held (B20)", $"items on the ground within 5 m: {string.Join(", ", drops.Distinct())}");
            built.Remove("OP_WeaponRack");

            // S: the camp spit, under each tent's roof, on its own wood
            var tents = new (string tent, float x, float z, float turn)[] { ("OP_WarTent", 1.10f, -1.15f, 90f), ("OP_CommandTent", 1.34f, 1.50f, 90f) };   // the fit test's places (GmwFit.cs)
            int row = 0;
            foreach (var t in tents)
            {
                Vector3 site = Site(10f + 14f * row++, 10f);
                ClearAround(site, 10f);
                // the tent's floor: the 15:40 run showed grass and a sapling (clutter) growing through it; the hoe's dirt path under the
                // whole footprint before the tent goes up, and the grass rebuilt (both tents, the same way)
                int floorOps = PaintPath(site, north, east, 3.5f, 3.5f, 3.5f);
                yield return Sec(1.5f);
                if (ClutterSystem.instance != null) ClutterSystem.instance.ClearAll();
                yield return Sec(1.5f);
                Result("INFO", $"S {t.tent} floor", floorOps >= 0 ? $"{floorOps} path_v2 operations under a 7 x 7 m footprint, the grass rebuilt" : "NOT laid: no path_v2 op");
                Quaternion rot = Quaternion.LookRotation(north);
                GameObject tent = Build(t.tent, site, rot);
                yield return Sec(1f);
                if (tent == null) { Result("FAIL", $"S {t.tent}", "not built"); continue; }
                Vector3 p = tent.transform.TransformPoint(new Vector3(t.x, 0f, t.z));
                p.y = Mathf.Max(p.y, Ground(p));
                GameObject spitGo = Build("OP_CampSpit", p, rot * Quaternion.Euler(0f, t.turn, 0f));
                yield return Sec(1f);
                CookingStation spit = spitGo != null ? spitGo.GetComponent<CookingStation>() : null;
                if (spit == null) { Result("FAIL", $"S1 {t.tent} camp spit", "not built"); continue; }
                Cover.GetCoverForPoint(spitGo.transform.position + Vector3.up * 0.8f, out float cover, out bool roof);
                Stand(OnGround(spitGo.transform.position - spitGo.transform.forward * 1.6f) + Vector3.up * 0.2f);
                yield return Sec(1f);
                // S3a (the lead): with no wood, the spit's fire is out and gives neither warmth nor rest. The tent's health is read here,
                // before the fire is ever lit, and again after a minute and more of burning (S3).
                WearNTear tentWear = tent.GetComponent<WearNTear>();
                float tentHp0 = tentWear != null && tentWear.m_nview != null && tentWear.m_nview.IsValid() ? tentWear.m_nview.GetZDO().GetFloat(ZDOVars.s_health, tentWear.m_health) : -1f;
                float litAt = 0f;
                Vector3 nearSpit = OnGround(spitGo.transform.position - spitGo.transform.forward * 1.0f);
                Stand(nearSpit + Vector3.up * 0.2f);
                yield return Sec(4f);
                bool litCold = spit.m_haveFireObject != null && spit.m_haveFireObject.activeInHierarchy;
                bool warmCold = me.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectCampFire);
                bool restCold = me.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectResting);
                Check(!litCold && !warmCold && !restCold, $"S3a {t.tent}: with no wood the spit's fire is out: no warmth and no rest by it (B22)",
                    $"fire lit {litCold}, campfire warmth {warmCold}, resting {restCold}");
                Stand(OnGround(spitGo.transform.position - spitGo.transform.forward * 1.6f) + Vector3.up * 0.2f);
                yield return Sec(0.5f);
                for (int i = 0; i < 2; i++) Give("Wood");
                int woodHad = Count("Wood");
                spit.m_addFuelSwitch.Interact(me, false, false);
                litAt = Time.time;
                yield return Sec(1f);
                float fuel = spitGo.GetComponent<ZNetView>().GetZDO().GetFloat(ZDOVars.s_fuel);
                Check(roof && fuel >= 0.99f && Count("Wood") == woodHad - 1, $"S1 {t.tent}: the camp spit stands under the roof and takes wood as fuel (B22)",
                    $"under a roof {roof} (cover {cover:0.00}), fuel {fuel:0.##}, wood {woodHad} -> {Count("Wood")}");
                Give("RawMeat");
                spit.Interact(me, false, false);
                yield return Sec(1f);
                ZDO sz = spitGo.GetComponent<ZNetView>().GetZDO();
                bool on = sz.GetString("slot0") == "RawMeat" || sz.GetString("slot1") == "RawMeat";
                // The shot from the tent's open side (the lead, after the 15:40 run's war-tent frame was 70% black canvas): OpenView finds a
                // spot round the spit whose camera point is outside, under no roof, and sees the spit clear; else any clear spot.
                // S3 (B22, the owner's q02): the spit's own fire burns while it has wood, warms the player standing by it and counts for
                // resting under the tent's roof, makes no smoke, and leaves the tent unharmed.
                Cover.GetCoverForPoint(nearSpit + Vector3.up, out float c2, out bool roof2);
                // Resting needs, besides a fire near and a roof (or sitting): not sensed by a creature, not cold, not wet, not burning
                // (Player.cs:2224-2264). In a full run creatures can be back near the tents by now (run 20261213-181420: resting False in
                // the command tent, warmth True): they are cleared first, the state is read for up to 10 s, and each condition is recorded.
                ClearCreatures(spitGo.transform.position, 50f);
                // a spot the game counts as shelter: cover 0.8 or more and a roof at the player's centre (Player.InShelter, Player.cs:4416-4420,
                // fed by UpdateCover at GetCenterPoint, 4391-4397). Run 20261213-185316: the spot 1 m in front of the command tent's spit
                // was not (in shelter False), so Resting could not come. Candidates round the spit, 0.9 to 1.5 m out.
                Vector3 restAt = nearSpit; string restWhy = "the spot 1 m in front (no sheltered spot found)";
                foreach (float rr in new[] { 1.0f, 1.3f, 0.9f, 1.5f })
                {
                    bool found = false;
                    for (int k = 0; k < 12 && !found; k++)
                    {
                        Vector3 c = OnGround(spitGo.transform.position + Quaternion.Euler(0f, k * 30f, 0f) * spitGo.transform.forward * rr);
                        Cover.GetCoverForPoint(c + Vector3.up * 0.9f, out float cv, out bool rf);
                        if (cv >= 0.85f && rf && SpotOk(c, out _)) { restAt = c; restWhy = $"{rr:0.0} m out at {k * 30} degrees, cover {cv:0.00} with a roof"; found = true; }
                    }
                    if (found) break;
                }
                Stand(restAt + Vector3.up * 0.2f);
                yield return Sec(4f);
                GameObject fireObj = spit.m_haveFireObject;
                bool lit = fireObj != null && fireObj.activeInHierarchy;
                bool warm = me.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectCampFire);
                bool resting = me.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectResting);
                for (int w = 0; w < 10 && !resting; w++) { yield return Sec(1f); resting = me.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectResting); }
                string why = $"sensed {me.IsSensed()}, in shelter {me.InShelter()}, wet {me.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectWet)}, cold {me.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectCold)}, freezing {me.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectFreezing)}, burning {me.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectBurning)}";
                int smoke = UnityEngine.Object.FindObjectsByType<Smoke>(FindObjectsSortMode.None).Count(sm => sm != null && Vector3.Distance(sm.transform.position, spitGo.transform.position) < 8f);
                yield return Sec(6f);
                smoke = Mathf.Max(smoke, UnityEngine.Object.FindObjectsByType<Smoke>(FindObjectsSortMode.None).Count(sm => sm != null && Vector3.Distance(sm.transform.position, spitGo.transform.position) < 8f));
                Check(lit && warm && (resting || !roof2) && smoke == 0, $"S3 {t.tent}: with wood, the spit's own fire burns, warms the player by it, counts for resting under the roof, and makes no smoke (B22)",
                    $"fire lit {lit}; campfire warmth on the player {warm}; resting {resting} (under the roof {roof2}; {why}; stood {restWhy}); smoke balls within 8 m {smoke}");
                // S4 (the lead, from the owner's "very low burning"): the flame's drawn top stays below the meat. The flame renderers under
                // the spit's fire (their particles' bounds, after more than 3 s of burning) against the middle of the meat on the spit.
                Transform fireT = spitGo.transform.Find(Kit.SpitFire);
                // the live flame particles, not the renderer's box: a ParticleSystemRenderer's bounds are its precomputed outer extent
                // (run 20261213-183607: 1.73 m in both tents while the frames show the flame below the meat). Each particle's top is its
                // world position plus half its current size.
                var flames = fireT != null ? fireT.GetComponentsInChildren<ParticleSystem>().Where(ps => ps.name.ToLowerInvariant().Contains("flame")).ToList() : new List<ParticleSystem>();
                float flameTop = FlameTop(flames, out int live);
                Renderer meatR = spit.m_slots != null && spit.m_slots.Length > 0 ? spit.m_slots.SelectMany(sl => sl.GetComponentsInChildren<Renderer>()).FirstOrDefault(r => r.enabled && !(r is ParticleSystemRenderer)) : null;
                float meatMid = meatR != null ? meatR.bounds.center.y : float.NaN;
                float baseY = spitGo.transform.position.y;
                // S4 is INFO, not a pass condition, for 0.3.0 (the lead's ruling, 2026-12-13): the owner approved this flame by eye on frames
                // from this build, and two readings disagreed with what the frames show. Its control S4c stays a check. A later look change
                // that moves the flame brings it back as a check.
                Result("INFO", $"S4 {t.tent}: the spit's flame height against the meat (B22, \"very low burning\"; approved by eye, round 3)",
                    $"{flames.Count} flame system(s), {live} visible particle(s), their top {(flameTop - baseY):0.00} m above the spit's foot; the meat's middle {(meatMid - baseY):0.00} m; below it {flameTop < meatMid}");
                // S4c, the control (the lead: S4's PASS must mean something): on this spit only, the flame systems get back the fire pit's
                // size, speed, lifetime and emitter (Kit.LowerFlames undone: x 1/0.3, lifetime x 1/0.7); after 3 s the same reading must come
                // out ABOVE the meat's middle. Then the low flame is put back.
                if (flames.Count > 0 && meatR != null)
                {
                    foreach (ParticleSystem ps in flames) ScaleFlame(ps, 1f / 0.3f, 1f / 0.7f);
                    yield return Sec(3f);
                    float tallTop = FlameTop(flames, out int tallLive);
                    foreach (ParticleSystem ps in flames) ScaleFlame(ps, 0.3f, 0.7f);
                    Check(tallLive > 0 && tallTop > meatMid, $"S4c {t.tent} control: with the flame put back to the fire pit's size, S4's reading comes out above the meat (so S4 can fail)",
                        $"{tallLive} live particle(s), their top {(tallTop - baseY):0.00} m above the spit's foot against the meat's middle {(meatMid - baseY):0.00} m (the low flame read {(flameTop - baseY):0.00} m)");
                    yield return Sec(2f);
                }
                bool viewOk = OpenView(spitGo, 0.8f, out Vector3 view, out string viewWhy);
                Check(viewOk, $"S0 {t.tent}: a camera spot sees the spit, inside the tent if it can, on dry ground and not inside a collider", viewWhy);
                if (!viewOk) view = OnGround(tent.transform.TransformPoint(new Vector3(-0.4f, 0f, 0.1f)));
                Stand(view + Vector3.up * 0.2f);
                yield return Sec(0.6f);
                SetCamDistance(0.8f);
                LevelCamera(ModelBounds(spitGo).center);
                for (int a = 0; a < 12; a++)
                {
                    Vector3 d = ModelBounds(spitGo).center - (GameCamera.instance != null ? GameCamera.instance.transform.position : me.transform.position + Vector3.up * 1.6f);
                    Face(d);
                    me.m_lookPitch = -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                    yield return Sec(0.1f);
                }
                yield return Sec(0.4f);
                yield return Clean("S_" + t.tent + "_spit", spitGo, 0.15f, MeatLine(spitGo));       // the lead raised the bar for the racks only: the spits keep 15%
                yield return WaitFor(() => sz.GetString("slot0") == "CookedMeat" || sz.GetString("slot1") == "CookedMeat", 45f);
                bool cookedOk = waitOk;
                while (Time.time - litAt < 62f) yield return Sec(1f);                 // a minute and more of burning under the roof
                float tentHp1 = tentWear != null && tentWear.m_nview != null && tentWear.m_nview.IsValid() ? tentWear.m_nview.GetZDO().GetFloat(ZDOVars.s_health, tentWear.m_health) : -1f;
                int smokeLate = UnityEngine.Object.FindObjectsByType<Smoke>(FindObjectsSortMode.None).Count(sm => sm != null && Vector3.Distance(sm.transform.position, spitGo.transform.position) < 8f);
                Check(tentHp0 > 0f && tentHp1 >= tentHp0 && smokeLate == 0, $"S3b {t.tent}: after a minute of the spit's fire under the roof the tent has taken no damage and there is no smoke (B22)",
                    $"tent health {tentHp0:0} -> {tentHp1:0} over {Time.time - litAt:0} s of burning; smoke balls within 8 m {smokeLate}");
                waitOk = cookedOk;
                Check(on && waitOk, $"S2 {t.tent}: raw meat on the spit cooks on its own small fire, inside the tent (B22)",
                    $"meat on the spit {on}; cooked within 45 s {waitOk} (cook time 25 s); slot0 '{sz.GetString("slot0")}', slot1 '{sz.GetString("slot1")}'");
            }
            yield return PhaseR19();

        }

        // R19 (the lead): a hung item must not swing through its neighbour. The widest hanging kinds side by side on a fresh rack, in two
        // neighbouring weapon slots on the same side of the rail (0.33 m apart): their drawn boxes must not meet.
        IEnumerator PhaseR19()
        {
            Player me = Player.m_localPlayer;
            Vector3 at = Site(0f, -8f);
            ClearAround(at, 6f);
            yield return Sec(0.5f);
            GameObject go = Build("OP_WeaponRack", at, Quaternion.LookRotation(north));
            yield return Sec(1.5f);
            WeaponRack rk = go != null ? go.GetComponent<WeaponRack>() : null;
            if (rk == null) { Result("FAIL", "R19 neighbours", "the rack for it was not built"); yield break; }
            ZDO z = go.GetComponent<ZNetView>().GetZDO();
            var lines = new List<string>(); bool allClear = true;
            foreach (string wide in new[] { "PickaxeBronze", "AxeIron" })
            {
                int a = Enumerable.Range(0, rk.SlotCount).Where(i => rk.KindOf(i) == "weapon" && z.GetInt(RackKeys.Item[i]) == 0).DefaultIfEmpty(-1).First();
                int b = a + 1;
                if (a < 0 || b >= rk.SlotCount || rk.KindOf(b) != "weapon") { lines.Add($"{wide}: no two free neighbouring slots"); allClear = false; continue; }
                foreach (int sl in new[] { a, b })
                {
                    ItemDrop.ItemData it = Give(wide);
                    yield return Stand2(go);
                    yield return AimAt(rk, sl);
                    if (it != null) rk.UseItem(me, it);
                    yield return Sec(1.2f);
                }
                GameObject A = rk.Shown(a), B = rk.Shown(b);
                if (A == null || B == null) { lines.Add($"{wide}: not both hung (slots {a}, {b})"); allClear = false; continue; }
                Bounds ba = BoundsOf(go.transform, A), bb = BoundsOf(go.transform, B);
                bool meet = ba.Intersects(bb);
                float gap = Mathf.Max(bb.min.x - ba.max.x, ba.min.x - bb.max.x);
                allClear &= !meet;
                lines.Add($"{wide} in slots {a} and {b}: {(meet ? "MEET" : "clear")}, {gap * 100f:0} cm apart along the rail (widths {ba.size.x:0.00} and {bb.size.x:0.00} m, out from the rail {ba.size.z:0.00} m)");
            }
            Check(allClear, "R19 the widest hanging items side by side do not meet: a pickaxe pair and an iron axe pair in neighbouring slots (B20)", string.Join("; ", lines.ToArray()));
            yield return LookFixed(FixSpot(go, 0.45f, 1.5f, 0.35f));
            yield return Clean("X_neighbours", go, 0f);                       // a control frame, not for the page
            if (go.GetComponent<ZNetView>().IsValid()) ZNetScene.instance.Destroy(go);
        }

        static Bounds BoundsOf(Transform space, GameObject g)
        {
            var pts = MeshCorners(g).Select(c => space.InverseTransformPoint(c)).ToList();
            Bounds b = new Bounds(pts[0], Vector3.zero);
            foreach (Vector3 q in pts) b.Encapsulate(q);
            return b;
        }

        // The live flame particles' top: each VISIBLE one's world position plus half its current size (not the renderer's precomputed box);
        // particles faded to under a quarter opacity are left out: the 18:53 run read the low flame at 0.81 m from its faded tips while the
        // approved frames show its top at the meat.
        static float FlameTop(List<ParticleSystem> flames, out int live)
        {
            float top = float.NaN; live = 0;
            foreach (ParticleSystem ps in flames)
            {
                var buf = new ParticleSystem.Particle[ps.main.maxParticles];
                int n = ps.GetParticles(buf);
                bool world = ps.main.simulationSpace == ParticleSystemSimulationSpace.World;
                for (int q = 0; q < n; q++)
                {
                    Vector3 pAt = world ? buf[q].position : ps.transform.TransformPoint(buf[q].position);
                    if (buf[q].GetCurrentColor(ps).a < 64) continue;           // faded to under a quarter: not drawn to the eye (run 20261213-185316)
                    float y = pAt.y + buf[q].GetCurrentSize(ps) * 0.5f;
                    top = float.IsNaN(top) ? y : Mathf.Max(top, y);
                    live++;
                }
            }
            return top;
        }

        // The same scaling Kit.LowerFlames applies (size, speed, gravity, emitter, velocity and force by k; lifetime by life), for the control.
        static void ScaleFlame(ParticleSystem ps, float k, float life)
        {
            var main = ps.main;
            main.startSizeMultiplier *= k; main.startSpeedMultiplier *= k; main.gravityModifierMultiplier *= k; main.startLifetimeMultiplier *= life;
            var shape = ps.shape; if (shape.enabled) { shape.radius *= k; shape.scale *= k; }
            var vel = ps.velocityOverLifetime; if (vel.enabled) { vel.xMultiplier *= k; vel.yMultiplier *= k; vel.zMultiplier *= k; }
            var force = ps.forceOverLifetime; if (force.enabled) { force.xMultiplier *= k; force.yMultiplier *= k; force.zMultiplier *= k; }
        }

        static IEnumerator Stand2(GameObject rackGo)
        {
            Stand(OnGround(rackGo.transform.position - rackGo.transform.forward * 2.2f) + Vector3.up * 0.2f);
            yield return Sec(1f);
        }
    }
}
