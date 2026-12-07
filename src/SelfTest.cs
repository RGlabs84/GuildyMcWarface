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
            // the kit's own colliders (under "OP"); a donor part that was kept (the brazier's fire) brings vanilla's own
            Collider[] solid = cols.Where(c => !c.isTrigger && c.transform.IsChildOf(go.transform.Find(Kit.ArtChild))).ToArray();
            int boxes = solid.Count(c => c is BoxCollider), convex = solid.Count(c => c is MeshCollider m && m.convex && m.sharedMesh != null);
            MeshFilter[] filters = go.GetComponentsInChildren<MeshFilter>(true);
            int nullMesh = filters.Count(f => f.sharedMesh == null);
            int snaps = go.GetComponentsInChildren<Transform>(true).Count(t => t.gameObject.CompareTag("snappoint"));
            int leaky = solid.Count(c => c.gameObject.CompareTag("leaky"));

            if (piece == null) bad.Add("no Piece");
            if (wear == null) bad.Add("no WearNTear");
            if (go.GetComponent<ZNetView>() == null) bad.Add("no ZNetView");
            if (solid.Length == 0) bad.Add("no collider");
            if (boxes + convex != solid.Length) bad.Add($"{solid.Length - boxes - convex} collider(s) neither box nor convex");
            if (filters.Length == 0 || nullMesh > 0) bad.Add($"{nullMesh} of {filters.Length} meshes missing");
            if (piece != null && (piece.m_resources == null || piece.m_resources.Length == 0)) bad.Add("no cost");
            if (piece != null && piece.m_craftingStation == null) bad.Add("no crafting station");
            if (wear != null && (wear.m_new == null || wear.m_health <= 0f)) bad.Add("WearNTear has no model or no health");
            if (def.Roof ? leaky != 0 : leaky != solid.Length) bad.Add(def.Roof ? "a roof collider is tagged leaky" : "a collider is not tagged leaky");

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
            Outpost();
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
    }
}