// The in-world phases of GMWAutoTest (DESIGN.md part B). Written and first run 2026-12-06. A client autotest takes over the
// screen and runs only on the owner's go. Each check names the design claim it is evidence for.
//   P every piece: in the hammer, built with Player.PlacePiece, standing after 8 s, drawn (screenshot each)
//   G the gate: vanilla Door, used twice, leaves follow
//   B beds: a bedroll at op_fit's places in each tent, at two headings, judged by the GAME's Bed.CheckExposure; one outside as the control
//   C the supply cache: vanilla Container, 6 x 4, opens
//   F the brazier: vanilla Fireplace, burns, its fire in the basket
//   T cloth: the default colour, a colour written on the ZDO, one material per colour
//   J the ladder: the player runs at it and must come down on the deck
//   H the hammer tab
//   L 9L: every word in ten languages
// The run has no Guilds and no Jotunn: the guild colour (B16.2) is not assessed by it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GuildyMcWarface;
using UnityEngine;

namespace GMWAutoTest
{
    public partial class AutoTest
    {
        static readonly Dictionary<string, GameObject> built = new Dictionary<string, GameObject>();
        static Vector3 origin, east, north;

        static readonly Dictionary<string, ZDOID> builtIds = new Dictionary<string, ZDOID>();
        static Vector3 Site(float e, float n) => OnGround(origin + east * e + north * n);

        static void Remember(string prefab, GameObject go)
        {
            built[prefab] = go;
            ZNetView nv = go != null ? go.GetComponent<ZNetView>() : null;
            if (nv != null && nv.IsValid()) builtIds[prefab] = nv.GetZDO().m_uid;
        }

        // After the player has been away, every piece is a NEW object made from its ZDO: find them again by id.
        static void RefreshBuilt()
        {
            foreach (var kv in builtIds.ToList())
                if (built[kv.Key] == null) built[kv.Key] = ZNetScene.instance.FindInstance(kv.Value);
        }

        // Puts the player somewhere at once. The character is a rigidbody: moving only its transform is undone on the next
        // physics step (first run, 2026-12-06: the "cache will not open" failure was the player still 16 m away).
        static void Stand(Vector3 p)
        {
            Player me = Player.m_localPlayer;
            me.transform.position = p;
            Rigidbody body = me.GetComponent<Rigidbody>();
            if (body != null) { body.position = p; body.linearVelocity = Vector3.zero; }
            Physics.SyncTransforms();
        }

        // A real teleport, waited for. Player.TeleportTo refuses while one is under way and for 2 s after the last one
        // (first run: the trip back was refused, and the rest of the run stood 600 m from everything it had built).
        static bool travelOk;
        static IEnumerator Travel(Vector3 to)
        {
            Player me = Player.m_localPlayer;
            travelOk = false;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 30f)
            {
                if (me.TeleportTo(to, me.transform.rotation, true)) { travelOk = true; break; }
                yield return Sec(0.5f);
            }
            if (!travelOk) { Log("Travel: TeleportTo was refused for 30 s"); yield break; }
            yield return Sec(2f);
            yield return WaitFor(() => !me.IsTeleporting() && ZoneSystem.instance.IsActiveAreaLoaded(), 180f);
            yield return Sec(2.5f);
        }

        static GameObject Build(string prefab, Vector3 at, Quaternion rot)
        {
            GameObject pf = ZNetScene.instance.GetPrefab(prefab);
            Piece piece = pf != null ? pf.GetComponent<Piece>() : null;
            if (piece == null) return null;
            var before = new HashSet<Piece>(Piece.s_allPieces);
            Player.m_localPlayer.PlacePiece(piece, at, rot, false);
            return Piece.s_allPieces.Where(p => p != null && !before.Contains(p) && Utils.GetPrefabName(p.gameObject) == prefab).Select(p => p.gameObject).FirstOrDefault();
        }

        static IEnumerator LookAt(GameObject go, float back, float up = 1.2f)
        {
            Player me = Player.m_localPlayer;
            Bounds b = new Bounds(go.transform.position, Vector3.one);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            Vector3 from = b.center - go.transform.forward * (b.extents.magnitude + back) + go.transform.right * (b.extents.magnitude * 0.5f);
            Stand(OnGround(from) + Vector3.up * 0.2f);
            yield return Sec(0.6f);
            Face(b.center - me.transform.position);
            me.m_lookPitch = -8f;
            yield return Sec(0.6f);
        }

        // ------------------------------------------------------------------------------------------ P
        IEnumerator PhaseP()
        {
            Player me = Player.m_localPlayer;
            if (EnvMan.instance != null)
            {
                EnvMan.instance.m_debugEnv = "Clear";
                EnvMan.instance.m_debugTimeOfDay = true;       // noon for the whole run: the first run's screenshots were taken at night
                EnvMan.instance.m_debugTime = 0.5f;
            }
            origin = me.transform.position;
            east = me.transform.right; east.y = 0f; east.Normalize();
            north = me.transform.forward; north.y = 0f; north.Normalize();
            PieceTable table = Kit.HammerTable();
            Check(table != null && Kit.Defs.All(d => d.Clone != null && table.m_pieces.Contains(d.Clone)), "P1 every kit piece is in the hammer's table (B5, B6)",
                table == null ? "no hammer table" : $"{Kit.Defs.Count(d => d.Clone != null && table.m_pieces.Contains(d.Clone))} of {Kit.Defs.Length}");

            int i = 0;
            foreach (PieceDef def in Kit.Defs)
            {
                Vector3 at = Site(-44f + 8f * i, 14f + (i % 2) * 10f);
                i++;
                if (def.Prefab == "OP_PennantLine")
                {
                    // strung between two things, as it is meant to be: two palisade walls set end-on, 4 m apart, its rope ends on them
                    Quaternion side = Quaternion.LookRotation(east);
                    Build("OP_PalisadeWall", OnGround(at - east * 2f), side);
                    Build("OP_PalisadeWall", OnGround(at + east * 2f), side);
                    at = new Vector3(at.x, Mathf.Max(Ground(at - east * 2f), Ground(at + east * 2f)) + 2.0f, at.z);
                }
                GameObject go = null;
                try { go = Build(def.Prefab, at, Quaternion.LookRotation(north)); } catch (Exception e) { Log($"build {def.Prefab} threw {e}"); }
                if (go == null) { Result("FAIL", $"P2 {def.Prefab} built", "Player.PlacePiece made no instance"); continue; }
                Remember(def.Prefab, go);
                yield return null;
                Piece piece = go.GetComponent<Piece>();
                WearNTear wear = go.GetComponent<WearNTear>();
                ZNetView nv = go.GetComponent<ZNetView>();
                var rends = go.GetComponentsInChildren<MeshRenderer>();
                int badMesh = go.GetComponentsInChildren<MeshFilter>().Count(f => f.sharedMesh == null);
                var mats = rends.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
                int badMat = rends.Sum(r => r.sharedMaterials.Count(m => m == null)) + mats.Count(m => m.shader == null || !m.shader.isSupported || m.shader.name.Contains("Error") || m.GetTexture("_MainTex") == null);
                bool mine = piece != null && piece.GetCreator() == me.GetPlayerID();
                string name = Localization.instance.Localize(piece != null ? piece.m_name : "");
                Check(nv != null && nv.IsValid() && mine && wear != null && badMesh == 0 && badMat == 0 && rends.Length > 0 && piece.m_icon != null && !MissingToken(name),
                    $"P2 {def.Prefab} built by the player and drawn (B1, B9, B11)",
                    $"'{name}', creator is the player {mine}, {rends.Length} renderers, {badMesh} missing meshes, {badMat} bad materials or shaders ({string.Join(", ", mats.Select(m => m.shader != null ? m.shader.name : "?").Distinct())}), icon {(piece != null && piece.m_icon != null)}, health {(wear != null ? wear.m_health : 0):0}");
            }
            yield return Sec(8f);
            foreach (PieceDef def in Kit.Defs)
            {
                if (!built.TryGetValue(def.Prefab, out GameObject go)) continue;
                bool alive = go != null;
                float hp = alive ? go.GetComponent<WearNTear>().GetHealthPercentage() : 0f;
                Check(alive && hp > 0.99f, $"P3 {def.Prefab} still stands 8 s after it was built (its colliders give it support)", alive ? $"health {hp:0.00}" : "gone");
                if (alive) { yield return LookAt(go, 4f); yield return Shot("P_" + def.Prefab, false); }
            }
            // B8: a second wall on the first wall's snap point lands exactly one module along
            if (built.TryGetValue("OP_PalisadeWall", out GameObject wall) && wall != null)
            {
                var snaps = new List<Transform>();
                wall.GetComponent<Piece>().GetSnapPoints(snaps);
                Check(snaps.Count == 4 && snaps.Any(s => Vector3.Distance(s.localPosition, new Vector3(1f, 0f, 0f)) < 0.001f) && snaps.Any(s => Vector3.Distance(s.localPosition, new Vector3(-1f, 2f, 0f)) < 0.001f),
                    "P4 the palisade wall has the stake wall's four snap points (B8)", string.Join(" ", snaps.Select(s => s.localPosition.ToString("0.##"))));
            }
        }

        // ------------------------------------------------------------------------------------------ G
        IEnumerator PhaseG()
        {
            RefreshBuilt();
            Player me = Player.m_localPlayer;
            if (!built.TryGetValue("OP_PalisadeGate", out GameObject gate) || gate == null) { Result("FAIL", "G gate", "not built in phase P"); yield break; }
            Door door = gate.GetComponent<Door>();
            Transform leaf = gate.transform.Find("OP/model/LeafL");
            ZDO zdo = gate.GetComponent<ZNetView>().GetZDO();
            Stand(OnGround(gate.transform.position - gate.transform.forward * 2.5f) + Vector3.up * 0.2f);
            yield return Sec(1.5f);
            string hover = Localization.instance.Localize(door.GetHoverText());
            Check(door != null && !MissingToken(hover) && hover.Contains(Localization.instance.Localize("$gmw_gate_name")), "G1 hovering the gate shows its name and the door prompt (B9)", hover.Replace("\n", " | "));
            door.Interact(me, false, false);
            yield return Sec(1.5f);
            float open = Quaternion.Angle(leaf.localRotation, Quaternion.identity);
            Check(zdo.GetInt(ZDOVars.s_state) != 0 && open > 90f, "G2 using the gate opens it: the vanilla Door's state changes and both leaves swing (B9)", $"state {zdo.GetInt(ZDOVars.s_state)}, left leaf at {open:0} degrees");
            yield return Shot("G_gate_open", false);
            door.Interact(me, false, false);
            yield return Sec(1.5f);
            float shut = Quaternion.Angle(leaf.localRotation, Quaternion.identity);
            Check(zdo.GetInt(ZDOVars.s_state) == 0 && shut < 2f, "G3 using it again closes it (B9)", $"state {zdo.GetInt(ZDOVars.s_state)}, left leaf at {shut:0} degrees");
        }

        // ------------------------------------------------------------------------------------------ B
        IEnumerator PhaseB()
        {
            Player me = Player.m_localPlayer;
            // op_fit.py's bed places, tent-local, Unity frame (x, z); turned = the bedroll lies across the tent
            var layouts = new (string tent, (float x, float z, bool turned)[] beds)[]
            {
                ("OP_WarTent", new[] { (-1.10f, 0.90f, false), (1.10f, 0.90f, false) }),
                ("OP_CommandTent", new[] { (2.36f, 1.27f, false), (-1.75f, -0.85f, true) }),
            };
            int row = 0;
            foreach (var lay in layouts)
            {
                foreach (float heading in new[] { 0f, 45f })
                {
                    Vector3 at = Site(-30f + 22f * row++, 48f);
                    Quaternion rot = Quaternion.LookRotation(north) * Quaternion.Euler(0f, heading, 0f);
                    GameObject tent = Build(lay.tent, at, rot);
                    if (tent == null) { Result("FAIL", $"B {lay.tent} at {heading:0} degrees", "not built"); continue; }
                    yield return Sec(1f);
                    int n = 0;
                    foreach (var b in lay.beds)
                    {
                        n++;
                        Vector3 p = tent.transform.TransformPoint(new Vector3(b.x, 0f, b.z));
                        p.y = Mathf.Max(p.y, Ground(p));
                        GameObject roll = Build("OP_Bedroll", p, rot * Quaternion.Euler(0f, b.turned ? 90f : 0f, 0f));
                        if (roll == null) { Result("FAIL", $"B {lay.tent} bedroll {n}", "not built"); continue; }
                        yield return Sec(0.5f);
                        Bed bed = roll.GetComponent<Bed>();
                        Cover.GetCoverForPoint(bed.GetSpawnPoint(), out float cover, out bool roof);
                        bool ok = bed.CheckExposure(me);
                        Check(ok && roof && cover >= 0.8f, $"B1 {lay.tent} at {heading:0} degrees: bedroll {n} passes the game's own bed rule (B10, B14)",
                            $"Bed.CheckExposure {ok}; under a roof {roof}; cover {cover * 17f:0} of 17 rays ({cover:0.00}, 0.80 needed)");
                    }
                    if (heading == 0f) { yield return LookAt(tent, 5f); yield return Shot("B_" + lay.tent, false); }
                }
            }
            GameObject open = Build("OP_Bedroll", Site(-40f, 70f), Quaternion.LookRotation(north));
            yield return Sec(0.5f);
            if (open != null)
            {
                Bed bed = open.GetComponent<Bed>();
                Cover.GetCoverForPoint(bed.GetSpawnPoint(), out float cover, out bool roof);
                Check(!bed.CheckExposure(me) && !roof, "B2 control: a bedroll under the open sky is refused (so B1 is the tent's doing)", $"under a roof {roof}, cover {cover:0.00}");
                bed.Interact(me, false, false);
                yield return Sec(1f);
                Check(open.GetComponent<ZNetView>().GetZDO().GetLong(ZDOVars.s_owner, 0L) == 0L, "B3 and it cannot be claimed there", "the Bed has no owner after Interact");
            }
        }

        // ------------------------------------------------------------------------------------------ C
        IEnumerator PhaseC()
        {
            RefreshBuilt();
            Player me = Player.m_localPlayer;
            if (!built.TryGetValue("OP_SupplyCache", out GameObject cache) || cache == null) { Result("FAIL", "C cache", "not built in phase P"); yield break; }
            Container box = cache.GetComponent<Container>();
            Stand(OnGround(cache.transform.position - cache.transform.forward * 2f) + Vector3.up * 0.2f);
            yield return Sec(1.5f);
            Inventory inv = box.GetInventory();
            bool added = inv.AddItem(ObjectDB.instance.GetItemPrefab("Wood"), 5);
            box.Interact(me, false, false);
            yield return Sec(1.5f);
            Check(InventoryGui.instance.IsContainerOpen() && inv.GetWidth() == 6 && inv.GetHeight() == 4 && added && inv.CountItems("$item_wood") == 5,
                "C1 the supply cache opens as a chest with a reinforced chest's 6 x 4 slots and holds items (B9, B12)",
                $"open {InventoryGui.instance.IsContainerOpen()}, {inv.GetWidth()} x {inv.GetHeight()}, 5 wood put in: {inv.CountItems("$item_wood")}");
            yield return Shot("C_cache_open");
            InventoryGui.instance.Hide();
            yield return Sec(0.5f);
        }

        // ------------------------------------------------------------------------------------------ F
        IEnumerator PhaseF()
        {
            RefreshBuilt();
            if (!built.TryGetValue("OP_SignalBrazier", out GameObject brazier) || brazier == null) { Result("FAIL", "F brazier", "not built in phase P"); yield break; }
            Fireplace fire = brazier.GetComponent<Fireplace>();
            brazier.GetComponent<ZNetView>().GetZDO().Set(ZDOVars.s_fuel, 3f);
            yield return Sec(4f);
            float h = fire.m_enabledObject != null ? fire.m_enabledObject.transform.position.y - brazier.transform.position.y : -1f;
            Light light = brazier.GetComponentsInChildren<Light>().FirstOrDefault(l => l.isActiveAndEnabled);
            Check(fire.IsBurning() && fire.m_enabledObject != null && fire.m_enabledObject.activeInHierarchy && h > 2.0f && h < 2.7f && light != null,
                "F1 the signal brazier burns as a vanilla fire, its flames in the basket (B9)",
                $"burning {fire.IsBurning()}, fire objects on {(fire.m_enabledObject != null && fire.m_enabledObject.activeInHierarchy)}, {h:0.00} m up (basket 2.08 to 2.62 m), a light {(light != null ? (light.transform.position.y - brazier.transform.position.y).ToString("0.00") + " m up" : "missing")}, fuel {(fire.m_fuelItem != null ? fire.m_fuelItem.name : "none")}");
            yield return LookAt(brazier, 4f);
            yield return Shot("F_brazier_lit", false);
        }

        // ------------------------------------------------------------------------------------------ T
        static Material Cloth(GameObject go) => go.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial).FirstOrDefault(m => m != null && (m.name.StartsWith("OP_Canvas") || m.name.StartsWith("OP_ClothTint") || m.name.StartsWith("OP_Banner")));

        IEnumerator PhaseT()
        {
            RefreshBuilt();
            if (!built.TryGetValue("OP_WarTent", out GameObject tent) || tent == null || !built.TryGetValue("OP_CommandTent", out GameObject big) || big == null) { Result("FAIL", "T cloth", "the tents were not built in phase P"); yield break; }
            yield return Sec(1.5f);
            ClothTint.TryParse(Configuration.DefaultClothColour, out Color32 ox);
            Material a = Cloth(tent), b = Cloth(big);
            Color32 ca = a != null ? (Color32)a.color : new Color32();
            Check(a != null && ca.r == ox.r && ca.g == ox.g && ca.b == ox.b, "T1 with no guild colour the canvas is the default oxblood (B15, B16.3)", a != null ? $"{a.name}: {ca.r:X2}{ca.g:X2}{ca.b:X2} (want {Configuration.DefaultClothColour})" : "no cloth material");
            Check(a != null && ReferenceEquals(a, b), "T2 two pieces of one colour share one material: no material per piece (B15)", a != null && b != null ? $"{a.GetInstanceID()} and {b.GetInstanceID()}" : "missing");
            tent.GetComponent<ZNetView>().GetZDO().Set(Kit.TintKey, "2060C0");
            yield return Sec(2.5f);
            Material c = Cloth(tent);
            Color32 cc = c != null ? (Color32)c.color : new Color32();
            Check(c != null && cc.r == 0x20 && cc.g == 0x60 && cc.b == 0xC0 && Cloth(big) == b, "T3 a colour written on a piece's ZDO repaints that piece only, within 2.5 s (B15, the hook for B16.1)", c != null ? $"{c.name}: {cc.r:X2}{cc.g:X2}{cc.b:X2}; the other tent kept {b.name}" : "no cloth material");
            yield return LookAt(tent, 5f);
            yield return Shot("T_tent_blue", false);
            Result("INFO", "T4 the builder's guild colour (B16.2)", $"not assessed by this run: Guilds installed = {GuildColours.Installed}");
        }

        // ------------------------------------------------------------------------------------------ J
        // The ladder is one AutoJumpLedge whose speeds were worked out for a foot level with the tower's own. So the test
        // builds its OWN tower on ground it has measured flat and dry (third run, 2026-12-06: phase P's tower stood on a
        // shore, its ladder's foot over water 1.6 m below, and the player swam). Two tries, as two players would do it:
        // one who keeps running for the whole flight, one who lets go once lifted.
        static bool LadderSite(Vector3 around, out Vector3 at, out Quaternion rot, out float spread)
        {
            at = around; rot = Quaternion.identity; spread = float.MaxValue;
            GameObject pf = ZNetScene.instance.GetPrefab("OP_WatchPlatform");
            Transform trig = pf != null ? pf.transform.Find("jump_trigger") : null;
            if (trig == null) return false;
            Vector3 foot = trig.localPosition; foot.y = 0f;
            Vector3 back = foot.normalized;
            var samples = new List<Vector3> { new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), foot, foot + back * 1.2f, foot + back * 2.4f };
            float water = ZoneSystem.instance.m_waterLevel + 0.5f;
            for (float r = 6f; r <= 48f; r += 3f)
                for (int a = 0; a < 360; a += 20)
                {
                    Vector3 p = OnGround(around + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r);
                    if (p.y < water) continue;
                    for (int h = 0; h < 8; h++)
                    {
                        Quaternion q = Quaternion.Euler(0f, h * 45f, 0f);
                        float worst = 0f;
                        foreach (Vector3 s in samples) { worst = Mathf.Max(worst, Mathf.Abs(Ground(p + q * s) - p.y)); if (worst >= spread) break; }
                        if (worst >= spread) continue;
                        // nothing standing there: no rock, tree or piece in the tower's box or on the run-up
                        bool clear = true;
                        foreach (Collider c in Physics.OverlapBox(p + q * (foot * 0.5f) + Vector3.up * 3.2f, new Vector3(2.2f, 2.9f, 3.6f), q))
                        {
                            if (c == null || c.isTrigger || c.GetComponentInParent<Heightmap>() != null || c.GetComponentInParent<Character>() != null) continue;
                            clear = false; break;
                        }
                        if (!clear) continue;
                        spread = worst; at = p; rot = q;
                    }
                }
            return spread <= 0.2f;
        }

        static bool ladderOk; static string ladderDetail;
        static IEnumerator LadderTry(GameObject tower, Transform trigger, bool hold)
        {
            Player me = Player.m_localPlayer;
            Vector3 dir = trigger.forward; dir.y = 0f; dir.Normalize();
            Vector3 start = OnGround(trigger.position - dir * 1.8f);
            Stand(start + Vector3.up * 0.15f);
            Face(dir);
            yield return WaitFor(() => me.IsOnGround(), 3f);
            yield return Sec(0.7f);
            float baseY = tower.transform.position.y, top = me.transform.position.y, startY = me.transform.position.y - baseY;
            float t0 = Time.realtimeSinceStartup;
            bool lifted = false, done = false;
            // Auto-run alone leaves the move direction at zero (second run): the direction is given too, every frame, as a held key would.
            while (Time.realtimeSinceStartup - t0 < 6f && !done)
            {
                float y = me.transform.position.y - baseY;
                if (y > 1.0f) lifted = true;
                bool run = hold ? !(lifted && y > 3.7f && me.IsOnGround()) : !lifted;
                if (run) { Face(dir); me.m_autoRun = true; me.m_moveDir = dir; }
                else { me.m_autoRun = false; me.m_moveDir = Vector3.zero; if (hold) done = true; }
                top = Mathf.Max(top, me.transform.position.y);
                yield return null;
            }
            me.m_autoRun = false; me.m_moveDir = Vector3.zero;
            yield return Sec(1.2f);
            Vector3 local = tower.transform.InverseTransformPoint(me.transform.position);
            ladderOk = Mathf.Abs(local.x) < 0.95f && Mathf.Abs(local.z) < 0.95f && local.y > 3.7f && local.y < 4.6f;
            ladderDetail = $"started {startY:0.00} m from the tower's own level; highest point {top - baseY:0.00} m; ended at ({local.x:0.00}, {local.y:0.00}, {local.z:0.00}) from the platform's origin (deck 4.0 m up, 1.9 m square)";
        }

        IEnumerator PhaseJ()
        {
            Player me = Player.m_localPlayer;
            if (!LadderSite(me.transform.position, out Vector3 at, out Quaternion rot, out float spread))
            {
                Result("SKIP", "J ladder", $"NOT ASSESSED: no flat dry ground for a tower within 48 m (the flattest had {spread:0.00} m of slope under it; 0.20 allowed)");
                yield break;
            }
            me.SetGhostMode(false);
            Stand(at + rot * Vector3.right * 5f + Vector3.up * 0.3f);
            yield return Sec(1f);
            GameObject tower = Build("OP_WatchPlatform", at, rot);
            if (tower == null) { Result("FAIL", "J ladder", "Player.PlacePiece made no platform"); yield break; }
            yield return Sec(1f);
            Transform trigger = tower.transform.Find("jump_trigger");
            if (trigger == null) { Result("FAIL", "J ladder", "no jump_trigger on the platform"); yield break; }
            Result("INFO", "J0 the test's own tower stands on flat dry ground", $"{spread:0.00} m of slope under the tower, the ladder's foot and the run-up; {at.y - ZoneSystem.instance.m_waterLevel:0.0} m above the water");

            yield return LadderTry(tower, trigger, true);
            Check(ladderOk, "J1 a player who keeps running at the ladder is carried up and comes down on the deck (ASSET-004: players climb and stand on it)", ladderDetail);
            yield return Shot("J_on_the_deck");
            yield return LadderTry(tower, trigger, false);
            Check(ladderOk, "J2 a player who lets go once lifted comes down on the deck too (ASSET-004)", ladderDetail);
            yield return Shot("J_on_the_deck_let_go");
            me.SetGhostMode(true);
        }
        // ------------------------------------------------------------------------------------------ H
        // The 1.0.32 hammer menu (BuildUi) lists pieces under usage tags; the kit's "tab" is one more entry in that list.
        static int KitTagId(out ByUsagePieceList list)
        {
            list = null;
            BuildUi ui = Hud.instance != null ? Hud.instance.m_buildUi : null;
            if (ui == null || ui.m_pieceLists.Count == 0) return -1;
            list = ui.m_pieceLists[0] as ByUsagePieceList;
            return list != null ? Array.IndexOf(list.m_usageTags, HammerTab.Tag) : -1;
        }

        // Opens the hammer's menu on its Categories list with the kit's entry selected. Leaves it open.
        static IEnumerator OpenKitEntry(int id)
        {
            if (Hud.IsPieceSelectionVisible()) { Hud.HidePieceSelection(); yield return Sec(0.4f); }
            Hud.instance.TogglePieceSelection();
            yield return Sec(1.0f);
            BuildUi ui = Hud.instance.m_buildUi;
            ui.SelectPieceList(0);
            yield return null;
            ui.OnSelectTag(id);
            yield return Sec(0.8f);
        }

        IEnumerator PhaseH()
        {
            Player me = Player.m_localPlayer;
            int id = KitTagId(out ByUsagePieceList list);
            Check(HammerTab.Ready && id >= 0 && list.m_usageTagDisplayNames[id] == HammerTab.Label && Kit.Defs.All(d => d.Clone.GetComponent<Piece>().m_usage.HasFlag(HammerTab.Tag)),
                "H1 the hammer's Categories list has the War Camp entry and every kit piece carries its tag (B17)",
                $"ready {HammerTab.Ready}, entry number {id + 1} of {(list != null ? list.m_usageTags.Length : 0)}, label '{(id >= 0 ? list.m_usageTagDisplayNames[id] : "")}', pieces tagged {Kit.Defs.Count(d => d.Clone.GetComponent<Piece>().m_usage.HasFlag(HammerTab.Tag))} of {Kit.Defs.Length}");
            if (id < 0) yield break;
            if (!me.GetInventory().GetAllItems().Any(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "Hammer")) me.GetInventory().AddItem(ObjectDB.instance.GetItemPrefab("Hammer"), 1);
            ItemDrop.ItemData hammer = me.GetInventory().GetAllItems().FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "Hammer");
            if (hammer == null) { Result("FAIL", "H2 hammer in hand", "no hammer in the inventory"); yield break; }
            me.EquipItem(hammer);
            yield return WaitFor(() => me.InPlaceMode(), 8f);
            if (!waitOk) { Result("FAIL", "H2 hammer in hand", "the player is not in build mode 8 s after equipping the hammer"); yield break; }
            if (!me.m_noPlacementCost) me.ToggleNoPlacementCost();
            yield return Sec(0.5f);
            yield return OpenKitEntry(id);
            BuildUi ui = Hud.instance.m_buildUi;
            var shown = new List<Piece>();
            list.GetAvailablePiecesWithTag(id, me.m_buildPieces, shown);
            shown = shown.Where(p => !p.m_repairPiece && !p.m_removePiece).ToList();
            bool drawn = ui.TryGetTagButtonById(id, out BuildUiTagButton button) && button != null && button.gameObject.activeInHierarchy;
            string label = drawn ? button.CurrentText : "";
            Check(shown.Count == Kit.Defs.Length && shown.All(p => Utils.GetPrefabName(p.gameObject).StartsWith("OP_")) && drawn && ui.m_currentTagId == id && label.Contains(Localization.instance.Localize(HammerTab.Label)) && !MissingToken(label),
                "H2 with the hammer out, the War Camp entry is drawn in the list and selecting it shows exactly the kit's pieces (B17)",
                $"{shown.Count} pieces under the entry ({shown.Count(p => Utils.GetPrefabName(p.gameObject).StartsWith("OP_"))} of them the kit's); entry drawn {drawn}, selected {ui.m_currentTagId == id}, label '{label}'");
            yield return Shot("H_hammer_tab");
            Hud.HidePieceSelection();
            yield return Sec(0.5f);
        }
        // ------------------------------------------------------------------------------------------ L
        static readonly string[] Langs9L = { "English", "German", "French", "Spanish", "Portuguese_Brazilian", "Russian", "Polish", "Chinese", "Korean", "Japanese" };
        static readonly HashSet<string> ShotLangs = new HashSet<string> { "German", "Russian", "Chinese", "Japanese", "Korean" };
        static bool MissingToken(string s) => System.Text.RegularExpressions.Regex.IsMatch(s ?? "", @"\[[A-Za-z0-9_]+\]");

        IEnumerator PhaseL()
        {
            Player me = Player.m_localPlayer;
            Localization loc = Localization.instance;
            string original = loc.GetSelectedLanguage();
            string dir = Environment.GetEnvironmentVariable("GMW_AUTOTEST_TRANSLATIONS");
            var expect = new Dictionary<string, Dictionary<string, string>>();
            foreach (string lang in Langs9L)
            {
                string f = dir != null ? Path.Combine(Path.Combine(dir, lang), "guildymcwarface.json") : null;
                if (f != null && File.Exists(f)) expect[lang] = FlatJson.Parse(File.ReadAllText(f));
            }
            Check(expect.Count == Langs9L.Length, "L0 expected words read", $"{expect.Count} of {Langs9L.Length} language files from {dir ?? "(GMW_AUTOTEST_TRANSLATIONS not set)"}");
            if (expect.Count == 0) yield break;

            var loaded = GmwLocalization.Loaded;
            int all = GmwText.English.Count;
            Check(Langs9L.All(l => loaded.TryGetValue(l, out int n) && n == all), "L1 all ten languages loaded, every key", string.Join(", ", loaded.Select(kv => $"{kv.Key} {kv.Value}")) + $" (of {all})");
            Check(loaded.TryGetValue("Swedish", out int sw) && sw == 1, "L2 a player's override folder adds a language", $"Swedish: {(loaded.ContainsKey("Swedish") ? sw.ToString() : "not loaded")} key(s), want 1");
            string bep = "";
            try
            {
                using (var fs = new FileStream(Path.Combine(BepInEx.Paths.BepInExRootPath, "LogOutput.log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var r = new StreamReader(fs)) bep = r.ReadToEnd();
            }
            catch (Exception e) { Log("LogOutput.log not read: " + e.Message); }
            Check(bep.Contains("broken.json skipped") && !bep.Split('\n').Any(l => l.Contains("broken.json") && (l.Contains("[Error") || l.Contains("[Fatal"))),
                "L3 a broken translation file is skipped with a warning, never an error", bep.Contains("broken.json skipped") ? "warning logged" : "no 'broken.json skipped' line in LogOutput.log");

            try
            {
                foreach (string lang in Langs9L)
                {
                    loc.SetLanguage(lang);
                    yield return null;
                    yield return Sec(0.3f);
                    Dictionary<string, string> want = expect.TryGetValue(lang, out var w) ? w : new Dictionary<string, string>();
                    string W(string key) => want.TryGetValue(key, out string t) && !string.IsNullOrEmpty(t) ? t : GmwText.English[key];
                    var bad = new List<string>();
                    int n = 0;
                    foreach (string key in GmwText.English.Keys)
                    {
                        n++;
                        string got = loc.Localize("$" + key);
                        if (got != W(key)) bad.Add($"{key}='{got}' want '{W(key)}'");
                    }
                    foreach (PieceDef def in Kit.Defs)
                    {
                        Piece piece = def.Clone.GetComponent<Piece>();
                        n++; string pn = loc.Localize(piece.m_name);
                        if (pn != W($"gmw_{def.Key}_name") || MissingToken(pn)) bad.Add($"{def.Prefab} name '{pn}'");
                        n++; string pd = loc.Localize(piece.m_description);
                        if (pd != W($"gmw_{def.Key}_desc") || MissingToken(pd)) bad.Add($"{def.Prefab} description '{pd}'");
                    }
                    Check(bad.Count == 0, $"L4.{lang} every word as its file says, on every registered kit piece", bad.Count == 0 ? $"{n} of {n}" : $"{bad.Count} wrong of {n}: " + string.Join(" || ", bad.Take(4)));
                    if (ShotLangs.Contains(lang) && HammerTab.Ready && me.InPlaceMode())
                    {
                        int id = KitTagId(out _);
                        if (id >= 0)
                        {
                            yield return OpenKitEntry(id);
                            yield return Shot("L_" + lang + "_hammer");
                            Hud.HidePieceSelection();
                        }
                    }
                }
            }
            finally { loc.SetLanguage(original); }
            yield return Sec(0.3f);
            Check(loc.GetSelectedLanguage() == original, "L5 the language is put back", $"{loc.GetSelectedLanguage()} (was {original})");
        }
    }
}
