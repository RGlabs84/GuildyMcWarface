using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GuildyMcWarface
{
    // Self-test for tools\server-smoke.ps1, switched on by the environment variable GMW_SELFTEST=1 and never in normal play
    // (libs-Tools\BLENDER-UNITY-PIPELINE-KIT\VALHEIM-ASSET-INTEGRATION.md section 8). One line per check, so the smoke
    // script can count them:
    //   "selftest prefab <name> OK|FAIL ..."   the registered prefab, as the server holds it
    //   "selftest spawn <name> OK|FAIL ..."    a real instance made the way ZNetScene makes one: its components woke
    // A dedicated server has no graphics: nothing about the look is tested here, and nothing here says OK about it.
    public static class SelfTest
    {
        public static bool On => Environment.GetEnvironmentVariable("GMW_SELFTEST") == "1";

        private static bool _started;

        public static void OnRegistered()
        {
            if (!On || _started) return;
            _started = true;
            try
            {
                Plugin.Log.LogInfo($"GuildyMcWarface: selftest begin (headless {Kit.Headless}, Guilds installed {GuildColours.Installed}, own hammer entry wanted {HammerTab.Wanted}, in the menu {HammerTab.Ready})");
                int ok = 0;
                foreach (PieceDef def in Kit.Defs)
                    if (Prefab(def)) ok++;
                Plugin.Log.LogInfo($"GuildyMcWarface: selftest prefabs: {ok} of {Kit.Defs.Length} resolve on this {(Kit.Headless ? "server" : "client")}");
                PieceTable table = Kit.HammerTable();
                int inHammer = table != null ? Kit.Defs.Count(d => Kit.IsAlive(d.Clone) && table.m_pieces.Contains(d.Clone)) : 0;
                Plugin.Log.LogInfo($"GuildyMcWarface: selftest hammer: {inHammer} of {Kit.Defs.Length} pieces in the hammer's table ({(table != null ? table.m_pieces.Count : 0)} pieces in all)");
                Plugin.Instance.StartCoroutine(Spawn());
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"GuildyMcWarface: selftest FAIL: {ex}");
            }
        }

        private static bool Prefab(PieceDef def)
        {
            var bad = new List<string>();
            GameObject byName = ZNetScene.instance.GetPrefab(def.Prefab), byHash = ZNetScene.instance.GetPrefab(def.Hash);
            if (!Kit.IsAlive(byName) || byName != def.Clone) bad.Add("does not resolve by name");
            if (!Kit.IsAlive(byHash) || byHash != def.Clone) bad.Add("does not resolve by hash");
            GameObject go = def.Clone;
            if (!Kit.IsAlive(go)) { Plugin.Log.LogError($"GuildyMcWarface: selftest prefab {def.Prefab} FAIL: never built"); return false; }

            Piece piece = go.GetComponent<Piece>();
            WearNTear wear = go.GetComponent<WearNTear>();
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            // the kit's own colliders (under "OP"); a donor part that was kept (the brazier's fire) brings vanilla's own.
            // A piece that keeps vanilla's look (0.3.0) has only vanilla's colliders, and vanilla's own shapes and tags.
            Transform artRoot = go.transform.Find(Kit.ArtChild);
            Collider[] solid = def.KeepVanillaLook
                ? cols.Where(c => !c.isTrigger && c.gameObject.name != Kit.SpitFuelSwitch).ToArray()
                : cols.Where(c => !c.isTrigger && artRoot != null && c.transform.IsChildOf(artRoot)).ToArray();
            int boxes = solid.Count(c => c is BoxCollider), convex = solid.Count(c => c is MeshCollider m && m.convex && m.sharedMesh != null);
            int vanillaShapes = def.KeepVanillaLook ? solid.Length - boxes - convex : 0;
            MeshFilter[] filters = go.GetComponentsInChildren<MeshFilter>(true);
            int nullMesh = filters.Count(f => f.sharedMesh == null);
            int snaps = go.GetComponentsInChildren<Transform>(true).Count(t => t.gameObject.CompareTag("snappoint"));
            int leaky = solid.Count(c => c.gameObject.CompareTag("leaky"));

            if (piece == null) bad.Add("no Piece");
            if (wear == null) bad.Add("no WearNTear");
            if (go.GetComponent<ZNetView>() == null) bad.Add("no ZNetView");
            if (solid.Length == 0) bad.Add("no collider");
            if (!def.KeepVanillaLook && boxes + convex != solid.Length) bad.Add($"{solid.Length - boxes - convex} collider(s) neither box nor convex");
            if (filters.Length == 0 || nullMesh > 0) bad.Add($"{nullMesh} of {filters.Length} meshes missing");
            if (piece != null && (piece.m_resources == null || piece.m_resources.Length == 0)) bad.Add("no cost");
            if (piece != null && piece.m_craftingStation == null) bad.Add("no crafting station");
            if (wear != null && (wear.m_new == null || wear.m_health <= 0f)) bad.Add("WearNTear has no model or no health");
            if (!def.KeepVanillaLook && (def.Roof ? leaky != 0 : leaky != solid.Length)) bad.Add(def.Roof ? "a roof collider is tagged leaky" : "a collider is not tagged leaky");
            if (def.KeepVanillaLook && artRoot != null) bad.Add("bundle art was hung under a piece that keeps vanilla's look");
            if (piece != null && piece.m_name != $"$gmw_{def.Key}_name") bad.Add($"its name is {piece.m_name}");

            string extra = "";
            switch (def.Prefab)
            {
                case "OP_PalisadeGate":
                    Door door = go.GetComponent<Door>();
                    if (door == null) bad.Add("no Door");
                    if (go.GetComponentInChildren<Animator>(true) == null) bad.Add("no Animator for Door");
                    if (go.GetComponent<GateSwing>() == null || go.transform.Find("OP/model/LeafL") == null || go.transform.Find("OP/model/LeafR") == null) bad.Add("leaves not wired");
                    extra = "; Door + Animator + 2 leaves";
                    break;
                case "OP_Bedroll":
                    Bed bed = go.GetComponent<Bed>();
                    if (bed == null || bed.m_spawnPoint == null) bad.Add("no Bed or no sleep point");
                    else extra = $"; Bed, sleep point {bed.m_spawnPoint.localPosition.y:0.00} m up";
                    break;
                case "OP_SupplyCache":
                    Container box = go.GetComponent<Container>();
                    if (box == null) bad.Add("no Container");
                    else extra = $"; Container {box.m_width} x {box.m_height}";
                    break;
                case "OP_SignalBrazier":
                    Fireplace fire = go.GetComponent<Fireplace>();
                    if (fire == null || fire.m_enabledObject == null) bad.Add("no Fireplace or no fire objects");
                    else extra = $"; Fireplace, fuel {(fire.m_fuelItem != null ? fire.m_fuelItem.name : "none")} x {fire.m_maxFuel:0}, fire at {fire.m_enabledObject.transform.localPosition.y:0.00} m";
                    break;
                case "OP_WatchPlatform":
                    AutoJumpLedge ledge = go.GetComponentInChildren<AutoJumpLedge>(true);
                    if (ledge == null) bad.Add("no ladder lift");
                    else extra = $"; ladder lift up {ledge.m_upVel:0.0} forward {ledge.m_forwardVel:0.0} m/s";
                    break;
                case "OP_Standard":
                    extra = $"; in the hammer {piece != null && piece.m_enabled}";
                    break;
                case "OP_WeaponRack":
                    List<string> kinds = WeaponRack.SlotKinds(go);
                    if (go.GetComponent<WeaponRack>() == null || kinds.Count == 0) bad.Add("no WeaponRack or no slots");
                    else extra = $"; WeaponRack with {kinds.Count} slots ({kinds.Count(k => k == "weapon")} weapon, {kinds.Count(k => k == "shield")} shield)";
                    break;
                case "OP_CampSpit":
                    CookingStation spit = go.GetComponent<CookingStation>();
                    Transform fuel = go.transform.Find(Kit.SpitFuelSwitch);
                    if (spit == null) bad.Add("no CookingStation");
                    else if (spit.m_requireFire || !spit.m_useFuel || spit.m_fuelItem == null || spit.m_fuelItem.name != "Wood") bad.Add($"not self-fuelled on Wood (requireFire {spit.m_requireFire}, useFuel {spit.m_useFuel}, fuel {(spit.m_fuelItem != null ? spit.m_fuelItem.name : "none")})");
                    else if (spit.m_addFuelSwitch == null || fuel == null || fuel.GetComponent<Collider>() == null) bad.Add("no fuel switch to put wood in");
                    else
                    {
                        // its own small fire (B22, the owner's q02): warms (a Heat area), no smoke, no burn, lit by the CookingStation
                        Transform fireT = go.transform.Find(Kit.SpitFire);
                        EffectArea[] areas = fireT != null ? fireT.GetComponentsInChildren<EffectArea>(true) : new EffectArea[0];
                        bool warms = areas.Any(a => (a.m_type & EffectArea.Type.Heat) != 0);
                        Aoe[] burn = fireT != null ? fireT.GetComponentsInChildren<Aoe>(true) : new Aoe[0];
                        bool burnsPlayers = burn.Any(b => b.m_hitCharacters) && burn.All(b => !b.m_hitProps);    // like a campfire: a player who steps in, never a piece
                        bool burnsPieces = burn.Any(b => b.m_hitProps);
                        bool smokes = fireT != null && (fireT.GetComponentsInChildren<SmokeSpawner>(true).Length > 0
                                      || fireT.GetComponentsInChildren<Transform>(true).Any(t => t.name.ToLowerInvariant().Contains("smoke")));
                        if (fireT == null || spit.m_haveFireObject != fireT.gameObject) bad.Add("no fire of its own, or the CookingStation does not light it");
                        else if (!warms || !burnsPlayers || burnsPieces || smokes) bad.Add($"its fire: warms {warms}, burns a player who steps in {burnsPlayers}, burns pieces {burnsPieces}, smokes {smokes} (want true, true, false, false)");
                        else extra = $"; CookingStation on its own Wood x {spit.m_maxFuel}, {spit.m_secPerFuel} s each, burns while it has wood {spit.m_useFueldWhileEmpty}, {spit.m_slots.Length} spit slots, fuel switch on {LayerMask.LayerToName(fuel.gameObject.layer)}; its own fire: warms, burns a player who steps in (not a piece), no smoke, {fireT.GetComponentsInChildren<Renderer>(true).Length} renderer(s)";
                    }
                    break;
            }
            if (def.Tinted && go.GetComponent<ClothTint>() == null) bad.Add("no ClothTint");
            if (snaps > 0) extra += $"; {snaps} snap points";

            string line = $"selftest prefab {def.Prefab} {(bad.Count == 0 ? "OK" : "FAIL")}: donor {def.Donor}, health {(wear != null ? wear.m_health : 0f):0.#}, cost {(piece != null ? Kit.DescribeCost(piece.m_resources) : "?")}, {boxes} boxes + {convex} convex colliders, {filters.Length} meshes{extra}"
                          + (bad.Count > 0 ? " -- " + string.Join("; ", bad.ToArray()) : "");
            if (bad.Count == 0) Plugin.Log.LogInfo("GuildyMcWarface: " + line); else Plugin.Log.LogError("GuildyMcWarface: " + line);
            return bad.Count == 0;
        }

        // A real instance of each piece, made as ZNetScene makes one. Everything is checked in the same frame: a dedicated
        // server with nobody on it removes every instance outside a player's area on its next update (ZNetScene.RemoveObjects;
        // seen 2026-12-06: all twelve "gone within a second"), so there is no later frame to look at. By the time
        // Instantiate returns, Awake has run on every component with a real ZDO, which is what this is after.
        private static IEnumerator Spawn()
        {
            float until = Time.realtimeSinceStartup + 120f;
            while ((ZNet.instance == null || ZDOMan.instance == null || ZNetScene.instance == null || ZoneSystem.instance == null) && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSeconds(5f);
            if (ZNet.instance == null || ZDOMan.instance == null)
            {
                Plugin.Log.LogInfo("GuildyMcWarface: selftest spawn NOT ASSESSED: no world came up within 120 s");
                Plugin.Log.LogInfo("GuildyMcWarface: selftest outpost NOT ASSESSED: no world came up within 120 s");
                Plugin.Log.LogInfo("GuildyMcWarface: selftest capture NOT ASSESSED: no world came up within 120 s");
                yield break;
            }
            Plugin.Log.LogInfo("GuildyMcWarface: selftest spawn begin");
            int ok = 0, i = 0;
            foreach (PieceDef def in Kit.Defs)
            {
                GameObject go = null;
                string fail = null, extra = "";
                try
                {
                    if (!Kit.IsAlive(def.Clone)) fail = "never built";
                    else
                    {
                        go = UnityEngine.Object.Instantiate(def.Clone, new Vector3(20f * i++, 500f, 0f), Quaternion.identity);
                        ZNetView nview = go.GetComponent<ZNetView>();
                        WearNTear wear = go.GetComponent<WearNTear>();
                        if (nview == null || !nview.IsValid()) fail = "no valid ZNetView";
                        else if (nview.GetZDO().GetPrefab() != def.Hash) fail = "its ZDO carries another prefab hash";
                        else if (ZNetScene.instance.GetPrefab(nview.GetZDO().GetPrefab()) != def.Clone) fail = "its hash does not lead back to the prefab";
                        else if (!go.name.StartsWith(def.Prefab, StringComparison.Ordinal)) fail = "wrong name " + go.name;
                        else if (go.GetComponent<Piece>() == null || wear == null || wear.m_nview == null) fail = "Piece or WearNTear did not wake";
                        else if (wear.GetHealthPercentage() < 0.999f) fail = $"it starts at {wear.GetHealthPercentage():0.00} of its health";
                        else
                        {
                            switch (def.Prefab)
                            {
                                case "OP_PalisadeGate":
                                    // the vanilla Door's state, set by hand as its own RPC would; the leaves must follow it both ways
                                    Door door = go.GetComponent<Door>();
                                    GateSwing swing = go.GetComponent<GateSwing>();
                                    Transform leaf = go.transform.Find("OP/model/LeafL"), leafR = go.transform.Find("OP/model/LeafR");
                                    if (door == null || door.m_animator == null) { fail = "the Door did not find its Animator"; break; }
                                    if (swing == null || leaf == null || leafR == null) { fail = "the leaves are not wired"; break; }
                                    swing.Step(0f);
                                    float closed = Quaternion.Angle(leaf.localRotation, Quaternion.identity);
                                    nview.GetZDO().Set(ZDOVars.s_state, 1);
                                    swing.Step(1f);
                                    float open = Quaternion.Angle(leaf.localRotation, Quaternion.identity), openR = Quaternion.Angle(leafR.localRotation, Quaternion.identity);
                                    nview.GetZDO().Set(ZDOVars.s_state, -1);
                                    swing.Step(1f);
                                    float back = Quaternion.Angle(leaf.localRotation, Quaternion.identity);
                                    bool opposite = Mathf.Abs(Mathf.DeltaAngle(leaf.localEulerAngles.y, -leafR.localEulerAngles.y)) < 1f;
                                    if (closed > 1f || open < 90f || openR < 90f || back < 90f || !opposite) fail = $"leaves at {closed:0} closed, {open:0}/{openR:0} open, {back:0} open the other way (want 0, 100/100, 100, turning opposite ways: {opposite})";
                                    else extra = $"; its leaves swung open with the Door's state ({open:0} degrees each way)";
                                    break;
                                case "OP_Bedroll":
                                    Bed bed = go.GetComponent<Bed>();
                                    if (bed == null || bed.m_spawnPoint == null) fail = "the Bed has no sleep point";
                                    else extra = $"; Bed's sleep point {bed.GetSpawnPoint().y - go.transform.position.y:0.00} m above its origin";
                                    break;
                                case "OP_SupplyCache":
                                    Container box = go.GetComponent<Container>();
                                    if (box == null || box.GetInventory() == null) fail = "the Container has no inventory";
                                    else extra = $"; Container with {box.GetInventory().GetWidth()} x {box.GetInventory().GetHeight()} slots";
                                    break;
                                case "OP_SignalBrazier":
                                    Fireplace fire = go.GetComponent<Fireplace>();
                                    if (fire == null || fire.m_nview == null || !fire.m_nview.IsValid()) fail = "the Fireplace did not wake";
                                    else extra = $"; Fireplace awake, burning {fire.IsBurning()}";
                                    break;
                                case "OP_WeaponRack":
                                    WeaponRack rack = go.GetComponent<WeaponRack>();
                                    if (rack == null || rack.View == null || rack.SlotCount == 0) fail = "the WeaponRack did not wake with its slots";
                                    else extra = $"; WeaponRack awake with {rack.SlotCount} slots";
                                    break;
                                case "OP_CampSpit":
                                    CookingStation spit = go.GetComponent<CookingStation>();
                                    if (spit == null || spit.m_addFuelSwitch == null || spit.m_addFuelSwitch.m_onUse == null) fail = "the CookingStation did not wire its fuel switch";
                                    else extra = $"; CookingStation awake, its fuel switch answers Use";
                                    break;
                            }
                        }
                    }
                }
                catch (Exception ex) { fail = "threw " + ex.GetType().Name + ": " + ex.Message; }
                if (fail == null) { ok++; Plugin.Log.LogInfo($"GuildyMcWarface: selftest spawn {def.Prefab} OK: a live instance with a valid ZDO whose hash resolves{extra}"); }
                else Plugin.Log.LogError($"GuildyMcWarface: selftest spawn {def.Prefab} FAIL: {fail}");
                try { if (Kit.IsAlive(go)) ZNetScene.instance.Destroy(go); }      // takes its ZDO with it: nothing is left in the test world
                catch (Exception ex) { Plugin.Log.LogError($"GuildyMcWarface: selftest spawn {def.Prefab}: removing it threw {ex.Message}"); }
            }
            Plugin.Log.LogInfo($"GuildyMcWarface: selftest spawn end: {ok} of {Kit.Defs.Length} pieces spawned and woke");
            Rack();
            Outpost();
            Capture();      // last: tools\server-smoke.ps1 stops the server once this group's end line is in the log
        }

        // 0.3.0 (A), the weapon rack's server half: RackServer.Put / Take on a rack ZDO the server authors, asked by made-up players
        // (what RackNet.OnAsk does once the connection has said who asks and where they stand). The wire itself, a player's bag
        // and the drawn items need a game: the client autotest. One line per check, then "selftest rack end: N of M checks OK".
        public static readonly string[] RackChecks =
            { "slots", "put", "revision", "occupied", "kind", "not-hangable", "bogus", "reach", "nobody", "take", "take-empty", "ward", "ward-builder", "ward-permitted", "ward-off" };

        private static void Rack()
        {
            Plugin.Log.LogInfo("GuildyMcWarface: selftest rack begin");
            var authored = new List<ZDO>();
            int ok = 0, n = 0;
            string end = null;
            void Report(string check, bool pass, string detail)
            {
                n++;
                if (pass) ok++;
                string line = $"GuildyMcWarface: selftest rack {check} {(pass ? "OK" : "FAIL")}: {detail}";
                if (pass) Plugin.Log.LogInfo(line); else Plugin.Log.LogError(line);
            }
            try
            {
                PieceDef rackDef = Kit.Defs.FirstOrDefault(d => d.Prefab == "OP_WeaponRack");
                GameObject sword = ObjectDB.instance.GetItemPrefab("SwordIron"), shieldItem = ObjectDB.instance.GetItemPrefab("ShieldWood"), wood = ObjectDB.instance.GetItemPrefab("Wood");
                GameObject ward = ZNetScene.instance.GetPrefab("guard_stone");
                if (rackDef == null || !Kit.IsAlive(rackDef.Clone)) { end = "GuildyMcWarface: selftest rack NOT ASSESSED: the weapon rack was never built"; return; }
                if (sword == null || shieldItem == null || wood == null || ward == null) { end = "GuildyMcWarface: selftest rack NOT ASSESSED: SwordIron, ShieldWood, Wood or guard_stone is missing from this game"; return; }

                Vector3 c = new Vector3(-1200f, 500f, 1200f);           // away from every other group
                const long A = 8001L, B = 8002L;
                ZDO Author(Vector3 at, int hash)
                {
                    ZDO z = ZDOMan.instance.CreateNewZDO(at, hash);
                    authored.Add(z);
                    z.SetPrefab(hash);
                    z.SetPosition(at);
                    z.Persistent = true;
                    return z;
                }
                byte[] Bytes(GameObject prefab, int quality)
                {
                    ItemDrop.ItemData d = prefab.GetComponent<ItemDrop>().m_itemData.Clone();
                    d.m_dropPrefab = prefab;
                    d.m_quality = quality;
                    d.m_stack = 1;
                    return RackItems.Write(d);
                }
                ZDO rack = Author(c, rackDef.Hash);
                Vector3 near = c + new Vector3(0f, 0f, -2f), far = c + new Vector3(0f, 0f, -20f);
                List<string> kinds = WeaponRack.SlotKinds(rackDef.Clone);
                int weapon = kinds.IndexOf("weapon"), shield = kinds.IndexOf("shield"), weapon2 = kinds.IndexOf("weapon", weapon + 1), weapon3 = weapon2 >= 0 ? kinds.IndexOf("weapon", weapon2 + 1) : -1;
                Report("slots", weapon >= 0 && shield >= 0 && weapon3 >= 0, $"the registered rack has {kinds.Count} slots: {string.Join(",", kinds.ToArray())} (want at least 3 weapon and 1 shield)");
                if (weapon3 < 0 || shield < 0) { end = null; return; }

                uint rev0 = rack.DataRevision;
                string put = RackServer.Put(rack, weapon, A, near, Bytes(sword, 2), 4242L);
                bool stored = rack.GetInt(RackKeys.Item[weapon]) == "SwordIron".GetStableHashCode() && rack.GetInt(RackKeys.Quality[weapon]) == 2 && rack.GetLong(RackKeys.Request[weapon]) == 4242L;
                Report("put", put == RackServer.Ok && stored, $"player {A} 2 m away hangs an iron sword (quality 2) in slot {weapon}: answer '{put}' (want ''), the ZDO holds it with its quality and request: {stored}");
                Report("revision", rack.DataRevision >= rev0 + 16, $"the write jumped the rack's DataRevision {rev0} -> {rack.DataRevision} (want at least +16, so a player's game that owns the rack cannot write over it)");

                string again = RackServer.Put(rack, weapon, B, near, Bytes(sword, 1), 1L);
                Report("occupied", again == "$gmw_rack_msg_taken" && rack.GetLong(RackKeys.Request[weapon]) == 4242L, $"a second sword into the same slot: '{again}' (want $gmw_rack_msg_taken), the first one still there");

                string shieldInWeapon = RackServer.Put(rack, weapon2, A, near, Bytes(shieldItem, 1), 2L);
                string swordInShield = RackServer.Put(rack, shield, A, near, Bytes(sword, 1), 3L);
                string shieldInShield = RackServer.Put(rack, shield, A, near, Bytes(shieldItem, 1), 4L);
                Report("kind", shieldInWeapon == "$gmw_rack_msg_cant_hang" && swordInShield == "$gmw_rack_msg_cant_hang" && shieldInShield == RackServer.Ok,
                    $"a shield in a weapon slot '{shieldInWeapon}', a sword in a shield slot '{swordInShield}' (want $gmw_rack_msg_cant_hang for both); a shield in a shield slot '{shieldInShield}' (want '')");

                string woodPut = RackServer.Put(rack, weapon2, A, near, Bytes(wood, 1), 5L);
                Report("not-hangable", woodPut == "$gmw_rack_msg_cant_hang" && rack.GetInt(RackKeys.Item[weapon2]) == 0, $"wood (no attach point, not a weapon) into a weapon slot: '{woodPut}' (want $gmw_rack_msg_cant_hang), the slot still empty");

                string junk = RackServer.Put(rack, weapon2, A, near, new byte[] { 110, 1, 2, 3, 4, 5, 6, 7 }, 6L);
                Report("bogus", junk == "$gmw_rack_msg_cant_hang" && rack.GetInt(RackKeys.Item[weapon2]) == 0, $"bytes that are no item: '{junk}' (want $gmw_rack_msg_cant_hang), nothing written");

                string tooFar = RackServer.Put(rack, weapon2, A, far, Bytes(sword, 1), 7L);
                string takeFar = RackServer.Take(rack, weapon, A, far, out _);
                Report("reach", tooFar == "$gmw_rack_msg_too_far" && takeFar == "$gmw_rack_msg_too_far" && rack.GetInt(RackKeys.Item[weapon]) != 0,
                    $"20 m away (reach {WeaponRack.Reach:0} m): put '{tooFar}', take '{takeFar}' (want $gmw_rack_msg_too_far for both), the sword still there");

                string nobody = RackServer.Take(rack, weapon, 0L, near, out _);
                Report("nobody", nobody == "$gmw_rack_msg_refused" && rack.GetInt(RackKeys.Item[weapon]) != 0, $"a request from a connection with no character (player id 0): '{nobody}' (want $gmw_rack_msg_refused)");

                string take = RackServer.Take(rack, weapon, B, near, out byte[] back);
                ItemDrop.ItemData got = RackItems.Read(back, out int gotHash);
                bool cleared = rack.GetInt(RackKeys.Item[weapon]) == 0 && rack.GetByteArray(RackKeys.Data[weapon]) is byte[] bb && bb.Length == 0;
                Report("take", take == RackServer.Ok && got != null && gotHash == "SwordIron".GetStableHashCode() && got.m_quality == 2 && got.m_stack == 1 && cleared,
                    $"player {B} takes slot {weapon}: '{take}' (want ''); it comes back as {(got != null ? got.m_dropPrefab.name + " quality " + got.m_quality + " x" + got.m_stack : "nothing")} (want SwordIron quality 2 x1); the slot is emptied {cleared}");
                string empty = RackServer.Take(rack, weapon, B, near, out _);
                Report("take-empty", empty == "$gmw_rack_msg_empty", $"the same slot taken again: '{empty}' (want $gmw_rack_msg_empty: nothing comes out twice)");

                // A ward the server authors beside the rack: player B built it, player A is a stranger to it.
                ZDO stone = Author(c + new Vector3(3f, 0f, 0f), ward.name.GetStableHashCode());
                stone.Set(ZDOVars.s_enabled, true);
                stone.Set(ZDOVars.s_creator, B);
                ZDOMan.instance.SetDirtySector(stone);
                float r = RackAccess.Wards().TryGetValue(stone.GetPrefab(), out float rr) ? rr : 0f;
                string stranger = RackServer.Put(rack, weapon, A, near, Bytes(sword, 1), 8L);
                Report("ward", stranger == "$piece_noaccess" && rack.GetInt(RackKeys.Item[weapon]) == 0, $"an enabled guard_stone (radius {r:0} m, read from its prefab) 3 m away built by {B}: stranger {A}'s put '{stranger}' (want $piece_noaccess)");
                string builder = RackServer.Put(rack, weapon, B, near, Bytes(sword, 1), 9L);
                Report("ward-builder", builder == RackServer.Ok, $"the ward's builder {B}: '{builder}' (want '')");
                stone.Set(ZDOVars.s_permitted, 1);
                stone.Set("pu_id0", A);
                string permitted = RackServer.Put(rack, weapon2, A, near, Bytes(sword, 1), 10L);
                Report("ward-permitted", permitted == RackServer.Ok, $"{A} put on the ward's permitted list: '{permitted}' (want '')");
                stone.Set(ZDOVars.s_permitted, 0);
                stone.Set(ZDOVars.s_enabled, false);
                string off = RackServer.Put(rack, weapon3, A, near, Bytes(sword, 1), 11L);
                Report("ward-off", off == RackServer.Ok, $"the ward switched off: {A}'s put '{off}' (want '')");
            }
            catch (Exception ex)
            {
                n++;
                Plugin.Log.LogError($"GuildyMcWarface: selftest rack FAIL: threw {ex}");
            }
            finally
            {
                foreach (ZDO z in authored)
                {
                    try { if (ZDOMan.instance.GetZDO(z.m_uid) != null) ZDOMan.instance.DestroyZDO(z); }
                    catch (Exception ex) { Plugin.Log.LogError($"GuildyMcWarface: selftest rack: removing an authored ZDO threw {ex.Message}"); }
                }
                if (end != null) Plugin.Log.LogInfo(end);
                else Plugin.Log.LogInfo($"GuildyMcWarface: selftest rack end: {ok} of {n} checks OK ({RackChecks.Length} expected)");
            }
        }

        // B16.1, the outpost colour, as the server works it out (ClothTint.Resolve; nothing is drawn here). Every check runs
        // in ONE frame, for the reason above Spawn: the instances never reach Start, so the registry must count a standard
        // from its Awake, and ZNetScene.Destroy (which resets the ZDO at once) must take it out in the same frame.
        // One line per check, "selftest outpost <check> OK|FAIL: ...", then "selftest outpost end: N of M checks OK".
        public static readonly string[] OutpostChecks =
            { "registry", "near", "height", "far", "own", "follow", "nearest", "second-gone", "uncoloured", "off", "removed", "nothing-written" };

        private static void Outpost()
        {
            Plugin.Log.LogInfo("GuildyMcWarface: selftest outpost begin");
            var spawned = new List<GameObject>();
            int ok = 0, n = 0;
            string end = null;
            void Report(string check, bool pass, string detail)
            {
                n++;
                if (pass) ok++;
                string line = $"GuildyMcWarface: selftest outpost {check} {(pass ? "OK" : "FAIL")}: {detail}";
                if (pass) Plugin.Log.LogInfo(line); else Plugin.Log.LogError(line);
            }
            try
            {
                PieceDef standardDef = Kit.Defs.FirstOrDefault(d => d.IsStandard), tentDef = Kit.Defs.FirstOrDefault(d => d.Prefab == "OP_WarTent");
                float r = OutpostColours.Radius;
                if (standardDef == null || !Kit.IsAlive(standardDef.Clone) || tentDef == null || !Kit.IsAlive(tentDef.Clone))
                { end = "GuildyMcWarface: selftest outpost NOT ASSESSED: the standard or the war tent was never built"; return; }
                if (r <= 0f) { end = "GuildyMcWarface: selftest outpost NOT ASSESSED: OutpostRadius is 0 on this server (the rule is off)"; return; }

                Vector3 c = new Vector3(-400f, 500f, 400f);          // well away from the spawn checks' row at z 0
                GameObject Make(PieceDef def, Vector3 at)
                {
                    GameObject go = UnityEngine.Object.Instantiate(def.Clone, at, Quaternion.identity);
                    spawned.Add(go);
                    return go;
                }
                ZDO Zdo(GameObject go) => go.GetComponent<ZNetView>().GetZDO();
                ClothTint Tint(GameObject go) => go.GetComponent<ClothTint>();
                string Shows(GameObject go) => Tint(go).Resolve().CacheKey;
                string Stored(GameObject go) => Zdo(go).GetString(Kit.TintKey, "") + "/" + Zdo(go).GetString(Kit.DesignKey, "");

                string dflt = ClothDesign.Default().CacheKey;
                const string A = "2060C0", B = "30A050", D = "802080", Own = "C0A020";
                float inside = r * 0.4f;

                GameObject s1 = Make(standardDef, c);
                Zdo(s1).Set(Kit.TintKey, A);
                GameObject near = Make(tentDef, c + new Vector3(inside, 0f, 0f));
                Zdo(near).Set(Kit.TintKey, Own);
                GameObject high = Make(tentDef, c + new Vector3(-inside, r * 3f, 0f));
                GameObject far = Make(tentDef, c + new Vector3(r + 8f, 0f, 0f));
                uint nearRev = Zdo(near).DataRevision, highRev = Zdo(high).DataRevision, farRev = Zdo(far).DataRevision;
                string nearStored = Stored(near), highStored = Stored(high), farStored = Stored(far);

                OutpostStandard reg = s1.GetComponent<OutpostStandard>();
                Report("registry", reg != null && OutpostColours.Standards.Contains(reg) && reg.IsStanding,
                    $"the standard is counted the moment Instantiate returns, before Start: component {reg != null}, in the registry {reg != null && OutpostColours.Standards.Contains(reg)}, standing {reg != null && reg.IsStanding}");
                Report("near", Shows(near) == A, $"a tent {inside:0.#} m from the standard (radius {r:0.#} m), its own colour {Own}, shows {Shows(near)} (want the standard's {A})");
                Report("height", Shows(high) == A, $"a tent {inside:0.#} m away on the flat but {r * 3f:0.#} m above shows {Shows(high)} (want {A}: height is ignored)");
                Report("far", Shows(far) == dflt, $"a tent {r + 8f:0.#} m away (outside) shows {Shows(far)} (want the default {dflt})");
                bool standardFollows = OutpostColours.TryFor(Tint(s1), out _);
                Report("own", Shows(s1) == A && !standardFollows, $"the standard shows its own {Shows(s1)} (want {A}), takes an outpost colour itself: {standardFollows} (want False)");

                Zdo(s1).Set(Kit.TintKey, B);                      // what the capture rule does on the server
                Report("follow", Shows(near) == B && Shows(high) == B, $"after OP_tint on the standard is rewritten {A} -> {B}: near tent {Shows(near)}, high tent {Shows(high)} (want {B})");

                GameObject s2 = Make(standardDef, c + new Vector3(inside + 2f, 0f, 0f));
                Zdo(s2).Set(Kit.TintKey, D);
                Report("nearest", Shows(near) == D && Shows(s2) == D && Shows(s1) == B,
                    $"a second standard 2 m from the near tent ({inside:0.#} m from the first): near tent {Shows(near)} (want the nearer {D}); the second standard shows {Shows(s2)} (want its own {D}, inside the first's radius); the first {Shows(s1)} (want {B})");

                ZNetScene.instance.Destroy(s2);
                Report("second-gone", Shows(near) == B, $"the second standard removed (ZNetScene.Destroy, same frame): near tent {Shows(near)} (want the first standard's {B})");

                Zdo(s1).Set(Kit.TintKey, "");
                Report("uncoloured", Shows(near) == dflt && Shows(s1) == dflt, $"a standard with no colour of its own: it shows {Shows(s1)}, the near tent {Shows(near)} (want the default {dflt} for both, not the tent's own {Own})");
                Zdo(s1).Set(Kit.TintKey, B);

                bool atZero = OutpostColours.TryFor(Tint(near), 0f, out _), atR = OutpostColours.TryFor(Tint(near), r, out _);
                Report("off", !atZero && atR, $"radius 0: outpost colour {atZero} (want False); radius {r:0.#}: {atR} (want True)");

                ZNetScene.instance.Destroy(s1);
                Report("removed", Shows(near) == Own && Shows(high) == dflt && Shows(far) == dflt,
                    $"the standard removed: near tent {Shows(near)} (want its own {Own}), high tent {Shows(high)}, far tent {Shows(far)} (want the default {dflt})");

                bool untouched = Zdo(near).DataRevision == nearRev && Zdo(high).DataRevision == highRev && Zdo(far).DataRevision == farRev
                                 && Stored(near) == nearStored && Stored(high) == highStored && Stored(far) == farStored;
                Report("nothing-written", untouched, $"the tents' own ZDOs through all of it: revisions {nearRev}->{Zdo(near).DataRevision}, {highRev}->{Zdo(high).DataRevision}, {farRev}->{Zdo(far).DataRevision}; OP_tint/OP_design '{Stored(near)}', '{Stored(high)}', '{Stored(far)}' (want unchanged)");
            }
            catch (Exception ex)
            {
                n++;
                Plugin.Log.LogError($"GuildyMcWarface: selftest outpost FAIL: threw {ex}");
            }
            finally
            {
                foreach (GameObject go in spawned)
                {
                    try { if (Kit.IsAlive(go)) ZNetScene.instance.Destroy(go); }
                    catch (Exception ex) { Plugin.Log.LogError($"GuildyMcWarface: selftest outpost: removing {go.name} threw {ex.Message}"); }
                }
                if (end != null) Plugin.Log.LogInfo(end);
                else Plugin.Log.LogInfo($"GuildyMcWarface: selftest outpost end: {ok} of {n} checks OK (radius {OutpostColours.Radius:0.#} m, {OutpostChecks.Length} expected)");
            }
        }

        // 0.2.0, the capture rule's side of the standard. TerroritySmellatory's server authors an OP_Standard ZDO itself (the way its
        // Guards.Author does: ZDOMan.CreateNewZDO, prefab hash, position, rotation, persistent, then the keys; no builder, no health
        // key, no client ever "placed" it) and the game wakes an object on it when a player's area reaches it. This does the same,
        // and wakes it the way ZNetScene.CreateObjects does (ZNetScene.CreateObject), then asks what the kit makes of it. The
        // peer-to-peer parts (the RPC, who the requester is) need a second game and are not assessed here: the owner's half is
        // driven directly with a made-up requester (ClothPainter.WriteDesign). Same-frame, for the reason above Spawn.
        // One line per check, "selftest capture <check> OK|FAIL: ...", then "selftest capture end: N of M checks OK".
        public static readonly string[] CaptureChecks =
            { "authored", "creator-zero", "health", "tint", "registry", "follow", "facts", "no-outpost", "hover", "holder-paints", "owner-checks", "builder-rule", "auto-design" };

        private static void Capture()
        {
            Plugin.Log.LogInfo("GuildyMcWarface: selftest capture begin");
            var spawned = new List<GameObject>();
            var authored = new List<ZDO>();
            int ok = 0, n = 0;
            string end = null;
            void Report(string check, bool pass, string detail)
            {
                n++;
                if (pass) ok++;
                string line = $"GuildyMcWarface: selftest capture {check} {(pass ? "OK" : "FAIL")}: {detail}";
                if (pass) Plugin.Log.LogInfo(line); else Plugin.Log.LogError(line);
            }
            try
            {
                PieceDef standardDef = Kit.Defs.FirstOrDefault(d => d.IsStandard), tentDef = Kit.Defs.FirstOrDefault(d => d.Prefab == "OP_WarTent");
                float r = OutpostColours.Radius;
                if (standardDef == null || !Kit.IsAlive(standardDef.Clone) || tentDef == null || !Kit.IsAlive(tentDef.Clone))
                { end = "GuildyMcWarface: selftest capture NOT ASSESSED: the standard or the war tent was never built"; return; }
                if (r <= 0f) { end = "GuildyMcWarface: selftest capture NOT ASSESSED: OutpostRadius is 0 on this server (the rule is off)"; return; }

                Vector3 c = new Vector3(-800f, 500f, 800f);          // away from the spawn row (z 0) and the outpost group (-400, 400)
                const string A = "2060C0", B = "30A050";
                const long Holder = 7001L, Stranger = 7002L, Builder = 555L;
                const string HolderName = "Bjorn <b>the</b> Holder";
                float inside = r * 0.4f;

                // The server's way of making one (TerroritySmellatory Guards.Author), then the game's way of waking it.
                GameObject Author(Vector3 at, Action<ZDO> keys)
                {
                    ZDO z = ZDOMan.instance.CreateNewZDO(at, standardDef.Hash);
                    authored.Add(z);
                    z.SetPrefab(standardDef.Hash);                   // CreateNewZDO does not store it
                    z.SetPosition(at);
                    z.SetRotation(Quaternion.Euler(0f, 90f, 0f));
                    z.Persistent = true;
                    z.Distant = false;
                    z.Type = ZDO.ObjectType.Default;
                    keys(z);
                    ZDOMan.instance.SetDirtySector(z);
                    GameObject go = ZNetScene.instance.CreateObject(z);
                    if (go != null) spawned.Add(go);
                    return go;
                }
                GameObject MakeTent(Vector3 at)
                {
                    GameObject go = UnityEngine.Object.Instantiate(tentDef.Clone, at, Quaternion.identity);
                    spawned.Add(go);
                    return go;
                }
                ZDO Zdo(GameObject go) => go.GetComponent<ZNetView>().GetZDO();
                string Shows(GameObject go) => go.GetComponent<ClothTint>().Resolve().CacheKey;
                bool May(GameObject go, long id, bool admin) => ClothPainter.MayPaint(go.GetComponent<ClothPaintMark>(), id, admin);
                Func<string, string, string> say = (token, word) => GmwText.English[token.Substring(1)].Replace("$1", word ?? "");
                string dflt = ClothDesign.Default().CacheKey;
                string design = new ClothDesign { Pattern = "quartered", Main = new Color32(0xC0, 0x40, 0x20, 255) }.Seal().Text;

                // keys as the server writes them: the holder's id is a LONG (a different table from an int)
                GameObject s = Author(c, z =>
                {
                    z.Set(Kit.TintKey, A);
                    z.Set(Kit.GuildIdKey, 12);
                    z.Set(Kit.GuildNameKey, "Ravens");
                    z.Set(Kit.OutpostKey, 7);
                    z.Set(Kit.HolderPlayerKey, Holder);
                    z.Set(Kit.HolderNameKey, HolderName);
                    z.Set(Kit.ShieldKey, 1);
                    z.Set(Kit.ShieldWhyKey, 1);
                });
                // a standard that carries the holder keys but is not an outpost's (no OP_outpost): 0.1.0's, whatever else is on it
                GameObject plain = Author(c + new Vector3(0f, 0f, r * 5f), z =>
                {
                    z.Set(Kit.TintKey, B);
                    z.Set(Kit.HolderPlayerKey, Holder);
                    z.Set(Kit.HolderNameKey, "Nobody Special");
                    z.Set(Kit.ShieldKey, 1);
                    z.Set(Kit.ShieldWhyKey, 2);
                });
                GameObject near = MakeTent(c + new Vector3(inside, 0f, 0f));
                GameObject far = MakeTent(c + new Vector3(r + 8f, 0f, 0f));

                if (s == null || plain == null)
                {
                    Report("authored", false, $"ZNetScene.CreateObject returned no object for the server-authored standard (outpost one {s != null}, plain one {plain != null}): the prefab hash does not lead to a prefab");
                    return;
                }
                ZNetView view = s.GetComponent<ZNetView>();
                Piece piece = s.GetComponent<Piece>();
                WearNTear wear = s.GetComponent<WearNTear>();
                OutpostStandard reg = s.GetComponent<OutpostStandard>();
                bool sameZdo = view != null && view.IsValid() && ReferenceEquals(view.GetZDO(), authored[0]);
                bool woke = piece != null && wear != null && wear.m_nview != null && Piece.s_allPieces.Contains(piece)
                            && s.GetComponent<ClothTint>() != null && s.GetComponent<ClothPaintable>() != null && reg != null;
                Report("authored", sameZdo && woke && s.name.StartsWith(standardDef.Prefab, StringComparison.Ordinal) && view.IsOwner(),
                    $"made as the server makes one (no builder, no health key) and woken by ZNetScene.CreateObject: it lives on the ZDO the server authored {sameZdo}, Piece, WearNTear, ClothTint, OutpostStandard and the painter's mark all woke {woke}, this game owns it {view != null && view.IsOwner()}");

                // Creator 0: Piece.Awake read no s_creator, so GetCreator() is 0 and IsPlacedByPlayer() is false.
                ClothPaintMark mark = s.GetComponent<ClothPaintMark>();
                bool zeroCreator = piece.GetCreator() == 0L && !piece.IsPlacedByPlayer() && ClothPainter.Creator(mark) == 0L;
                bool none = !ClothPainter.MayPaint(mark, 0L, false), stranger = !ClothPainter.MayPaint(mark, Stranger, false), admin = ClothPainter.MayPaint(mark, 0L, true);
                Report("creator-zero", zeroCreator && none && stranger && admin,
                    $"creator {piece.GetCreator()} (want 0), placed by a player {piece.IsPlacedByPlayer()} (want False); player id 0 may paint it {!none} (want False), a stranger {!stranger} (want False), an admin {admin} (want True); nothing threw");

                // Health: WearNTear.Awake took m_health from the prefab (the server's Health setting) and, with no s_health on the ZDO, reads it as full.
                float want = Mathf.Max(1f, Configuration.standardHealth != null ? Configuration.standardHealth.Value : Configuration.DefaultStandardHealth);
                if (Game.m_worldLevel > 0 && Game.instance != null) want += Game.m_worldLevel * Game.instance.m_worldLevelPieceHPMultiplier * want;      // WearNTear.Awake's own scaling
                bool noHealthKey = Zdo(s).GetFloat(ZDOVars.s_health, -1f) == -1f;
                Report("health", Mathf.Abs(wear.m_health - want) < 0.5f && wear.GetHealthPercentage() >= 0.999f && noHealthKey,
                    $"it wakes with {wear.m_health:0.#} health (the Health setting, world level {Game.m_worldLevel}: want {want:0.#}), {wear.GetHealthPercentage() * 100f:0}% of it, and the server's ZDO still carries no health key {noHealthKey} (want True)");

                Report("tint", Shows(s) == A && s.GetComponent<ClothTint>().Own() != null,
                    $"the ZDO's OP_tint {A} is what it shows: {Shows(s)} (its own colour stored: {s.GetComponent<ClothTint>().Own() != null})");

                bool counted = OutpostColours.Standards.Contains(reg) && reg.IsStanding;
                bool followsItself = OutpostColours.TryFor(s.GetComponent<ClothTint>(), out _);
                Report("registry", counted && !followsItself,
                    $"counted by the outpost colours the moment CreateObject returns, before Start: in the registry {OutpostColours.Standards.Contains(reg)}, standing {reg.IsStanding}; follows another standard itself {followsItself} (want False)");

                bool nearA = Shows(near) == A, farD = Shows(far) == dflt;
                Zdo(s).Set(Kit.TintKey, B);                      // what the capture rule does on a capture: rewrites the colour on the server
                bool nearB = Shows(near) == B && Shows(s) == B;
                Zdo(s).Set(Kit.TintKey, A);
                Report("follow", nearA && farD && nearB,
                    $"a tent {inside:0.#} m from it shows {A}: {nearA}; a tent {r + 8f:0.#} m away shows the default {dflt}: {farD}; after the server rewrites OP_tint to {B} the tent and the standard show it: {nearB}");

                OutpostFacts f = reg.Facts;
                OutpostFacts fPlain = plain.GetComponent<OutpostStandard>().Facts;
                Report("facts", f.IsOutpost && f.Outpost == 7 && f.HolderPlayer == Holder && f.HolderName == HolderName && f.Shielded && f.ShieldWhy == 1 && !fPlain.IsOutpost && fPlain.HolderPlayer == Holder,
                    $"read back from the ZDO: outpost {f.Outpost} (want 7), holder {f.HolderPlayer} (want {Holder}), name '{f.HolderName}', shielded {f.Shielded} why {f.ShieldWhy} (want True, 1); the standard with no OP_outpost reads as no outpost: {!fPlain.IsOutpost}");

                // A standard with no OP_outpost is 0.1.0's, whatever the holder keys on it say: no hover lines, nobody a holder, no design put up.
                string plainHover = OutpostStandard.HoverLines(fPlain, say);
                bool plainMay = ClothPainter.MayPaint(plain.GetComponent<ClothPaintMark>(), Holder, false);
                bool plainAuto = ClothPainter.WantsAutoDesign(fPlain, Holder, "", design, true, false);
                Report("no-outpost", plainHover.Length == 0 && !plainMay && !plainAuto,
                    $"holder keys but no OP_outpost: hover lines '{plainHover}' (want none), its listed holder may paint {plainMay} (want False), its design goes up by itself {plainAuto} (want False)");

                // The hover lines: the holder under the name; why it is shielded only while OP_shield is 1; nothing for a non-outpost.
                string held = "\n" + say("$gmw_outpost_held", "Bjorn bthe/b Holder");
                string cases = "";
                bool hoverOk = true;
                void Hover(string label, OutpostFacts facts, string wantText)
                {
                    string got = OutpostStandard.HoverLines(facts, say);
                    bool pass = got == wantText;
                    hoverOk &= pass;
                    if (!pass) cases += $" [{label}: got '{got.Replace("\n", "|")}' want '{wantText.Replace("\n", "|")}']";
                }
                Hover("taken", f, held + "\n" + say("$gmw_outpost_shield_taken", null));
                Hover("away", new OutpostFacts(7, Holder, "Mira", true, 2), "\n" + say("$gmw_outpost_held", "Mira") + "\n" + say("$gmw_outpost_shield_away", null));
                Hover("generic0", new OutpostFacts(7, 0L, "Ravens", true, 0), "\n" + say("$gmw_outpost_held", "Ravens") + "\n" + say("$gmw_outpost_shield_generic", null));
                Hover("generic9", new OutpostFacts(7, 0L, "Ravens", true, 9), "\n" + say("$gmw_outpost_held", "Ravens") + "\n" + say("$gmw_outpost_shield_generic", null));
                Hover("open", new OutpostFacts(7, Holder, "Mira", false, 2), "\n" + say("$gmw_outpost_held", "Mira"));
                Hover("nameless", new OutpostFacts(7, 0L, "", true, 1), "\n" + say("$gmw_outpost_shield_taken", null));
                Hover("not-outpost", new OutpostFacts(0, Holder, "Mira", true, 1), "");
                Hover("long-name", new OutpostFacts(7, 0L, new string('x', 100), false, 0), "\n" + say("$gmw_outpost_held", new string('x', 40)));
                bool tokens = new[] { "gmw_outpost_held", "gmw_outpost_shield_taken", "gmw_outpost_shield_away", "gmw_outpost_shield_generic", "gmw_paint_msg_not_holder" }.All(GmwText.English.ContainsKey);
                Report("hover", hoverOk && tokens && !OutpostStandard.CleanName(HolderName).Contains("<"),
                    $"8 situations of the lines under the standard's name{(hoverOk ? " all as wanted" : cases)}; the name's angle brackets are cut ('{OutpostStandard.CleanName(HolderName)}'); every token has English: {tokens}");

                // The holder may paint the standard and the cloth that follows it, no one else, and only the server's word counts.
                bool a1 = May(s, Holder, false), a2 = !May(s, Stranger, false), a3 = May(near, Holder, false), a4 = !May(near, Stranger, false), a5 = !May(far, Holder, false), a6 = !May(s, 0L, false);
                Zdo(s).Set(Kit.HolderPlayerKey, 0L);             // the outpost went to a guild, or to nobody
                bool a7 = !May(s, Holder, false) && !May(near, Holder, false);
                Zdo(s).Set(Kit.HolderPlayerKey, Holder);
                Zdo(s).Set(Kit.OutpostKey, 0);                   // no longer an outpost's standard: back to 0.1.0's rule
                bool a8 = !May(s, Holder, false) && !May(near, Holder, false);
                Zdo(s).Set(Kit.OutpostKey, 7);
                Report("holder-paints", a1 && a2 && a3 && a4 && a5 && a6 && a7 && a8,
                    $"holder paints the standard {a1}, a stranger not {a2}; holder paints the tent {inside:0.#} m away {a3}, a stranger not {a4}; holder not the tent {r + 8f:0.#} m away {a5}; id 0 not {a6}; holder id cleared: neither {a7}; OP_outpost cleared: neither {a8} (all want True)");

                // The owner's half (what OnRequest does once it knows the requester), driven with made-up requesters.
                uint rev = Zdo(far).DataRevision;
                bool o1 = !ClothPainter.WriteDesign(mark, view, Stranger, false, design) && Zdo(s).GetString(Kit.DesignKey, "") == "";
                bool o2 = ClothPainter.WriteDesign(mark, view, Holder, false, design) && Zdo(s).GetString(Kit.DesignKey, "") == design;
                ZNetView nearView = near.GetComponent<ZNetView>();
                bool o3 = ClothPainter.WriteDesign(near.GetComponent<ClothPaintMark>(), nearView, Holder, false, design) && Zdo(near).GetString(Kit.DesignKey, "") == design;
                bool o4 = !ClothPainter.WriteDesign(far.GetComponent<ClothPaintMark>(), far.GetComponent<ZNetView>(), Holder, false, design) && Zdo(far).DataRevision == rev;
                bool o5 = ClothPainter.WriteDesign(far.GetComponent<ClothPaintMark>(), far.GetComponent<ZNetView>(), 0L, true, design) && Zdo(far).GetString(Kit.DesignKey, "") == design;
                bool o6 = ClothPainter.WriteDesign(mark, view, Holder, false, "") && Zdo(s).GetString(Kit.DesignKey, "") == "";      // Reset
                Report("owner-checks", view.IsOwner() && o1 && o2 && o3 && o4 && o5 && o6,
                    $"this game owns it {view.IsOwner()}; a stranger's request refused {o1}; the holder's written on the standard {o2} and on the near tent {o3}; the holder's on the far tent refused {o4}; an admin's written {o5}; the holder's reset taken off {o6} (all want True)");

                // 0.1.0's own rule is untouched: a builder paints what they built. (The creator is set on the live component only; nothing is saved.)
                Piece plainPiece = plain.GetComponent<Piece>();
                plainPiece.m_creator = Builder;
                ClothPaintMark plainMark = plain.GetComponent<ClothPaintMark>();
                bool b1 = ClothPainter.MayPaint(plainMark, Builder, false), b2 = !ClothPainter.MayPaint(plainMark, Stranger, false), b3 = ClothPainter.MayPaint(plainMark, Stranger, true);
                plainPiece.m_creator = 0L;
                Report("builder-rule", b1 && b2 && b3, $"a builder paints their own standard {b1}, a stranger not {b2}, an admin does {b3} (all want True)");

                // A holder's own design goes up by itself: every condition is needed, none alone is enough.
                bool w0 = ClothPainter.WantsAutoDesign(f, Holder, "", design, true, false);
                bool wRest = !ClothPainter.WantsAutoDesign(f, Stranger, "", design, true, false)           // somebody else's game
                             && !ClothPainter.WantsAutoDesign(f, Holder, design, design, true, false)      // it already wears a design
                             && !ClothPainter.WantsAutoDesign(f, Holder, "", "", true, false)              // no design of their own saved
                             && !ClothPainter.WantsAutoDesign(f, Holder, "", design, false, false)         // the painter is switched off
                             && !ClothPainter.WantsAutoDesign(f, Holder, "", design, true, true)           // a guild member's cloth takes the guild's colour
                             && !ClothPainter.WantsAutoDesign(new OutpostFacts(0, Holder, "x", false, 0), Holder, "", design, true, false)     // not an outpost's
                             && !ClothPainter.WantsAutoDesign(new OutpostFacts(7, 0L, "Ravens", false, 0), 0L, "", design, true, false);       // a guild holds it, and this game has no player
                Report("auto-design", w0 && wRest, $"put up when the local player holds it, it wears none, they have their own, no guild, painter on: {w0} (want True); each missing condition on its own stops it: {wRest} (want True)");
            }
            catch (Exception ex)
            {
                n++;
                Plugin.Log.LogError($"GuildyMcWarface: selftest capture FAIL: threw {ex}");
            }
            finally
            {
                foreach (GameObject go in spawned)
                {
                    try { if (Kit.IsAlive(go)) ZNetScene.instance.Destroy(go); }
                    catch (Exception ex) { Plugin.Log.LogError($"GuildyMcWarface: selftest capture: removing {go.name} threw {ex.Message}"); }
                }
                foreach (ZDO z in authored)       // one that never woke: nothing may stay in the test world
                {
                    try { if (ZDOMan.instance.GetZDO(z.m_uid) != null) ZDOMan.instance.DestroyZDO(z); }
                    catch (Exception ex) { Plugin.Log.LogError($"GuildyMcWarface: selftest capture: removing an authored ZDO threw {ex.Message}"); }
                }
                if (end != null) Plugin.Log.LogInfo(end);
                else Plugin.Log.LogInfo($"GuildyMcWarface: selftest capture end: {ok} of {n} checks OK ({CaptureChecks.Length} expected)");
            }
        }
    }
}