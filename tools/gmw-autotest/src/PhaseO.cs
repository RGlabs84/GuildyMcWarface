// O: a piece standing in an outpost shows the outpost's colour, and follows it (DESIGN.md B16.1). Written 2026-12-06;
// First run 2026-12-06. A client autotest runs only on the owner's go.
//   O1 two war tents, one with a colour of its own, no standard: each shows its own (the control)
//   O2 a standard is built beside the near tent, its colour written on its ZDO: the near tent takes it, the far one does not
//   O3 the standard's OP_tint is rewritten (what the capture rule does): the near tent follows within 2.5 s
//   O4 nothing was written to the tents' own ZDOs
//   O5 OutpostRadius 0 turns the rule off, and back on
//   O6 the player goes away until both unload, and comes back: the tent loads showing the standard's colour
//   O7 the standard is removed: the near tent is back to its own colour
// The run has no Guilds: the colours are written on the ZDOs by hand, as the capture rule (TerroritySmellatory) will.
using System;
using System.Collections;
using GuildyMcWarface;
using UnityEngine;

namespace GMWAutoTest
{
    public partial class AutoTest
    {
        static string OutpostHex(GameObject go)
        {
            Material m = go != null ? Cloth(go) : null;
            if (m == null) return "none";
            Color32 c = m.color;
            return $"{c.r:X2}{c.g:X2}{c.b:X2}";
        }

        // Waits until the piece's cloth shows `want`; the seconds it took, or -1 if it never did within `timeout`.
        static float outpostTook;
        static IEnumerator OutpostWaitFor(Func<GameObject> piece, string want, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => OutpostHex(piece()) == want, timeout);
            outpostTook = waitOk ? Time.realtimeSinceStartup - t0 : -1f;
        }

        IEnumerator PhaseO()
        {
            Player me = Player.m_localPlayer;
            float r = OutpostColours.Radius;
            if (r <= 0f) { Result("SKIP", "O the outpost's colour (B16.1)", "OutpostRadius is 0 in this world: the rule is off"); yield break; }
            string dflt = ClothDesign.Default().CacheKey;
            const string A = "2060C0", B = "30A050", Own = "C0A020";
            float inside = Mathf.Min(8f, r * 0.5f);
            Quaternion rot = Quaternion.LookRotation(north);

            // O1: the control, before any standard
            GameObject near = Build("OP_WarTent", Site(20f + inside, 100f), rot);
            GameObject far = Build("OP_WarTent", Site(20f + r + 12f, 100f), rot);
            if (near == null || far == null) { Result("FAIL", "O the two tents", "Player.PlacePiece made no instance"); yield break; }
            ZDO nearZdo = near.GetComponent<ZNetView>().GetZDO(), farZdo = far.GetComponent<ZNetView>().GetZDO();
            ZDOID nearId = nearZdo.m_uid, farId = farZdo.m_uid;
            nearZdo.Set(Kit.DesignKey, "");
            nearZdo.Set(Kit.TintKey, Own);
            farZdo.Set(Kit.DesignKey, "");
            farZdo.Set(Kit.TintKey, "");
            yield return OutpostWaitFor(() => near, Own, 3f);
            Check(OutpostHex(near) == Own && OutpostHex(far) == dflt, "O1 with no standard each tent shows its own colour (the control)",
                $"near tent {OutpostHex(near)} (want its own {Own}), far tent {OutpostHex(far)} (want the default {dflt})");

            // O2: a standard goes up beside the near tent
            GameObject standard = Build("OP_Standard", Site(20f, 100f), rot);
            if (standard == null) { Result("FAIL", "O the standard", "Player.PlacePiece made no instance"); yield break; }
            ZDO sZdo = standard.GetComponent<ZNetView>().GetZDO();
            ZDOID sId = sZdo.m_uid;
            sZdo.Set(Kit.DesignKey, "");
            sZdo.Set(Kit.TintKey, A);
            yield return OutpostWaitFor(() => near, A, 3f);
            float took = outpostTook;
            Check(took >= 0f && took <= 2.5f && OutpostHex(far) == dflt && OutpostHex(standard) == A,
                "O2 a tent within OutpostRadius of a standard shows the standard's colour; one outside keeps its own (B16.1)",
                $"radius {r:0.#} m; near tent ({inside:0.#} m) {OutpostHex(near)} after {(took >= 0f ? took.ToString("0.0") + " s" : "never")} (want {A}), far tent ({r + 12f:0.#} m) {OutpostHex(far)} (want {dflt}), the standard {OutpostHex(standard)} (want {A})");
            yield return LookAt(standard, 6f);
            yield return Shot("O_outpost_" + A, false);

            // O3: the outpost changes hands (the capture rule rewrites the standard's tint)
            sZdo.Set(Kit.TintKey, B);
            yield return OutpostWaitFor(() => near, B, 5f);
            took = outpostTook;
            Check(took >= 0f && took <= 2.5f && OutpostHex(standard) == B,
                "O3 the standard recoloured on its ZDO: the tent follows within 2.5 s (B16.1: changes when the outpost changes hands)",
                $"near tent {OutpostHex(near)} after {(took >= 0f ? took.ToString("0.0") + " s" : "never within 5 s")} (want {B}), the standard {OutpostHex(standard)}");
            yield return Shot("O_outpost_" + B, false);

            // O4: derived, never stored
            Check(nearZdo.GetString(Kit.TintKey, "") == Own && nearZdo.GetString(Kit.DesignKey, "") == "" && farZdo.GetString(Kit.TintKey, "") == "",
                "O4 nothing was written to the tents' own ZDOs", $"near OP_tint '{nearZdo.GetString(Kit.TintKey, "")}' (want {Own}), OP_design '{nearZdo.GetString(Kit.DesignKey, "")}'; far OP_tint '{farZdo.GetString(Kit.TintKey, "")}'");

            // O5: the server setting
            ConfigEntryRadius(0f, out bool set);
            if (!set) Result("INFO", "O5 OutpostRadius 0 turns the rule off", $"the setting could not be changed in this world (it stays {OutpostColours.Radius:0.#}): not assessed");
            else
            {
                yield return OutpostWaitFor(() => near, Own, 3f);
                float off = outpostTook;
                ConfigEntryRadius(r, out _);
                yield return OutpostWaitFor(() => near, B, 3f);
                float on = outpostTook;
                Check(off >= 0f && on >= 0f, "O5 OutpostRadius 0 turns the rule off, and setting it back turns it on (a synced server setting)",
                    $"at 0 the near tent showed its own {Own} after {(off >= 0f ? off.ToString("0.0") + " s" : "never")}; at {r:0.#} m it showed {B} again after {(on >= 0f ? on.ToString("0.0") + " s" : "never")}");
            }
            ConfigEntryRadius(r, out _);

            // O6: both unload and load again (a client knows only what is loaded round its player)
            Vector3 home = me.transform.position;
            yield return Travel(home + east * 600f);
            yield return WaitFor(() => !me.IsTeleporting() && ZoneSystem.instance.IsActiveAreaLoaded() && ZNetScene.instance.FindInstance(nearId) == null && ZNetScene.instance.FindInstance(sId) == null, 120f);
            bool unloaded = waitOk;
            yield return Travel(home);
            bool wentBack = travelOk && Vector3.Distance(me.transform.position, home) < 30f;
            yield return WaitFor(() => !me.IsTeleporting() && ZoneSystem.instance.IsActiveAreaLoaded() && ZNetScene.instance.FindInstance(nearId) != null && ZNetScene.instance.FindInstance(sId) != null, 120f);
            near = ZNetScene.instance.FindInstance(nearId);
            far = ZNetScene.instance.FindInstance(farId);
            standard = ZNetScene.instance.FindInstance(sId);
            yield return OutpostWaitFor(() => near, B, 3f);
            RefreshBuilt();          // every instance phase P built is a new object now
            Check(unloaded && wentBack && near != null && standard != null && OutpostHex(near) == B && OutpostHex(far) == dflt,
                "O6 after the player went away and came back, the tent loads showing its standard's colour",
                $"unloaded while away {unloaded}; the player is back {wentBack}; near tent {OutpostHex(near)} (want {B}), far tent {OutpostHex(far)} (want {dflt})");
            if (near == null || standard == null) yield break;
            nearZdo = near.GetComponent<ZNetView>().GetZDO();

            // O7: the standard goes (broken, or replaced by the capture rule)
            ZNetScene.instance.Destroy(standard);
            yield return OutpostWaitFor(() => near, Own, 3f);
            took = outpostTook;
            Check(took >= 0f && took <= 2.5f && nearZdo.GetString(Kit.TintKey, "") == Own,
                "O7 the standard removed: the tent is back to its own colour, kept all along on its ZDO",
                $"near tent {OutpostHex(near)} after {(took >= 0f ? took.ToString("0.0") + " s" : "never")} (want {Own})");
            yield return LookAt(near, 5f);
            yield return Shot("O_standard_gone", false);
        }

        // Sets the synced OutpostRadius on this game (the local world is its own server); `set` says whether it took.
        static void ConfigEntryRadius(float value, out bool set)
        {
            set = false;
            try
            {
                if (Configuration.outpostRadius == null) return;
                Configuration.outpostRadius.Value = value;
                set = Mathf.Approximately(Configuration.outpostRadius.Value, value);
            }
            catch (Exception e) { Log("setting OutpostRadius threw: " + e.Message); }
        }
    }
}
