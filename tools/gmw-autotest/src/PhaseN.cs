// N: the player is a CLIENT of a dedicated server that runs the mod (tools\gmw-autotest\run-join.ps1). Written 2026-12-07.
// The rig gives the server three settings that differ from the defaults and tells this phase what they are; the client's own
// config file is fresh, so a matching value here can only have come from the server (DESIGN.md B2, B13).
//   N1 the game is a client of that server, not its own host
//   N2 the server's three values are the ones in use here, and this game is not the settings' source of truth
//   N3 a standard and a wall the player builds now take the SERVER's health
//   N4 everything phase P built on the server still stands, each with a valid ZDO
// Not shown by one client: a second player's screen, and a player WITHOUT the mod being refused.
using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using GuildyMcWarface;
using UnityEngine;

namespace GMWAutoTest
{
    public partial class AutoTest
    {
        static bool ExpectNumber(string name, out float value) =>
            float.TryParse(Environment.GetEnvironmentVariable(name) ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        IEnumerator PhaseN()
        {
            string join = Environment.GetEnvironmentVariable("GMW_AUTOTEST_JOIN");
            if (string.IsNullOrEmpty(join)) { Result("SKIP", "on a dedicated server", "not selected (a single-player run; tools\\gmw-autotest\\run-join.ps1 runs this)"); yield break; }
            Player me = Player.m_localPlayer;

            bool client = ZNet.instance != null && !ZNet.instance.IsServer() && ZNet.instance.GetServerPeer() != null;
            Check(client, "N1 the game is a client of the dedicated server, not its own host (B2)",
                $"server {ZNet.instance != null && ZNet.instance.IsServer()}, a server peer {ZNet.instance != null && ZNet.instance.GetServerPeer() != null}, joined {join}, world '{(ZNet.instance != null ? ZNet.instance.GetWorldName() : "?")}'");

            if (!ExpectNumber("GMW_EXPECT_RADIUS", out float wantRadius) || !ExpectNumber("GMW_EXPECT_STANDARD_HEALTH", out float wantStandard) || !ExpectNumber("GMW_EXPECT_WALL_MULTIPLIER", out float wantWall))
            { Result("SKIP", "N2 to N3 the server's settings", "NOT ASSESSED: the rig did not say which values the server holds"); yield break; }

            // the synced values arrive with the login; give them a moment more than the spawn took
            yield return WaitFor(() => Mathf.Approximately(Configuration.outpostRadius.Value, wantRadius), 20f);
            float radius = Configuration.outpostRadius.Value, standard = Configuration.standardHealth.Value;
            float wall = Configuration.HealthMultiplier.TryGetValue("OP_PalisadeWall", out var wm) ? wm.Value : -1f;
            bool truth = Configuration.configSync.IsSourceOfTruth;
            Check(Mathf.Approximately(radius, wantRadius) && Mathf.Approximately(standard, wantStandard) && Mathf.Approximately(wall, wantWall) && !truth,
                "N2 the server's settings are the ones in use on the player's game, which is not their source of truth (B13)",
                $"OutpostRadius {radius:0.##} (server {wantRadius:0.##}, default {Configuration.DefaultOutpostRadius:0.##}); standard Health {standard:0.##} (server {wantStandard:0.##}, default {Configuration.DefaultStandardHealth:0.##}); wall HealthMultiplier {wall:0.###} (server {wantWall:0.###}); source of truth here {truth}; locked {Configuration.configSync.IsLocked}");

            // pieces built NOW, after the sync
            Vector3 at = me.transform.position + me.transform.forward * 6f;
            GameObject s = Build("OP_Standard", OnGround(at), Quaternion.identity);
            GameObject w = Build("OP_PalisadeWall", OnGround(at + me.transform.right * 5f), Quaternion.identity);
            yield return Sec(1.5f);
            float sh = s != null && s.GetComponent<WearNTear>() != null ? s.GetComponent<WearNTear>().m_health : -1f;
            float wh = w != null && w.GetComponent<WearNTear>() != null ? w.GetComponent<WearNTear>().m_health : -1f;
            float wallDonor = Kit.Defs.First(d => d.Prefab == "OP_PalisadeWall").DonorHealth;
            Check(Mathf.Approximately(sh, wantStandard) && Mathf.Approximately(wh, wallDonor * wantWall),
                "N3 a standard and a wall the player builds take the server's health, not the player's own defaults (B12, B13)",
                $"standard {sh:0.#} (server {wantStandard:0.#}); wall {wh:0.#} (the stake wall's {wallDonor:0.#} x the server's {wantWall:0.###} = {wallDonor * wantWall:0.#})");

            RefreshBuilt();
            int stand = built.Count(kv => kv.Value != null && kv.Value.GetComponent<ZNetView>() != null && kv.Value.GetComponent<ZNetView>().IsValid());
            if (built.Count == 0) Result("SKIP", "N4 the pieces built on the server", "NOT ASSESSED: phase P did not run before this one");
            else Check(stand == built.Count, "N4 every piece the player built on the server still stands with a valid ZDO at the end of the run (B2)",
                $"{stand} of {built.Count}: {string.Join(", ", built.Where(kv => kv.Value == null).Select(kv => kv.Key + " gone"))}");
            yield return Shot("N_on_the_server");
        }
    }
}
