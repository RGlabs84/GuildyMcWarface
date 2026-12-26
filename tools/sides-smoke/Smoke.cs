using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using GuildyMcWarface;
using GuildyMcWarface.Sides;
using UnityEngine;

namespace SidesSmoke
{
    // What every part of the driver shares. Which part runs is in the environment variable SIDES_PHASE (the launcher starts one server for each).
    public abstract class Smoke : BaseUnityPlugin
    {
        private int _pass, _fail, _na;
        protected static string Phase => Environment.GetEnvironmentVariable("SIDES_PHASE") ?? "";
        protected abstract IEnumerator Chosen();

        protected static bool WorldUp => ZNet.instance != null && ZNet.instance.IsServer() && ZoneSystem.instance != null && ZoneSystem.instance.LocationsGenerated && ZNet.World != null;
        protected static Vector3 AtGate(Side s) => new Vector3(SidesServer.Setup.Of(s).Gate.X + 2f, 35f, SidesServer.Setup.Of(s).Gate.Z);

        protected void Check(bool ok, string what, string detail = "")
        {
            if (ok) _pass++; else _fail++;
            Logger.LogInfo($"SS {(ok ? "PASS" : "FAIL")}  {what}{(detail.Length > 0 ? "  [" + detail + "]" : "")}");
        }

        protected void NotAssessed(string what, string why) { _na++; Logger.LogInfo($"SS NOT-ASSESSED  {what}  [{why}]"); }
        protected void Said(string what) => Logger.LogInfo("SS INFO  " + what);

        private void Start() { if (Phase.Length > 0) StartCoroutine(Guard()); }

        // the stand-ins answer no ping, so their clocks are wound by hand
        private void Update() { foreach (StandIn s in StandIn.All) s.Peer.m_rpc.m_timeSinceLastPing = 0f; }

        private IEnumerator Guard()
        {
            IEnumerator run = Chosen();
            if (run == null) yield break;
            var stack = new Stack<IEnumerator>();
            stack.Push(run);
            while (stack.Count > 0)
            {
                bool more;
                try { more = stack.Peek().MoveNext(); }
                catch (Exception ex) { Check(false, "the driver itself threw", ex.ToString()); break; }
                if (!more) { stack.Pop(); continue; }
                if (stack.Peek().Current is IEnumerator inner) stack.Push(inner);
                else yield return stack.Peek().Current;
            }
            Check(StandIn.All.All(s => s.There), "Z1 the stand-ins' characters were there to the end", $"{StandIn.All.Count(s => s.There)} of {StandIn.All.Count}");
            foreach (StandIn s in StandIn.All.ToArray()) s.Leave();
            Logger.LogInfo($"SS DONE  {_fail} failed of {_pass + _fail} checks; {_na} not assessed; phase {Phase}");
        }

        protected static IEnumerator WaitFor(Func<bool> cond, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < until) yield return new WaitForSeconds(0.25f);
        }
    }

    // A plugin of its own: the other one names types of the three mods that are not here.
    [BepInPlugin("wubarrk.sidessmoke.alone", "SidesSmokeAlone", "1.0.0")]
    [BepInDependency(GuildyMcWarface.Plugin.PluginGUID)]
    public class AloneSmoke : Smoke
    {
        protected override IEnumerator Chosen() => Phase == "alone" ? Alone() : Phase == "mix" ? Mix() : null;

        // ---- without its partners ------------------------------------------------------------------------------------------------------------------------

        private IEnumerator Alone()
        {
            yield return WaitFor(() => WorldUp && SidesServer.Up, 240f);
            yield return new WaitForSeconds(8f);
            Check(!SidesServer.Ready && SidesServer.NotReadyWhy.Contains("Guilds"), "L1 two-sides mode without Guilds: loaded, says so, the portals stay shut", SidesServer.NotReadyWhy);
            Check(SideGates.AllInWorld().Count == 2 && !SideNews.Read(Configuration.sidesNews.Value).Red.Open, "L2 the portals stand and every game is told they are shut");
            StandIn a = StandIn.Join(1, "Astrid", AtGate(Side.Red));
            Check(a.Ask(Side.Red).verdict == Verdict.NotReady, "L3 a player there is told 'not yet'");
            Check(!GuildyMcWarface.War.WarServer.Working && !GuildyMcWarface.War.TerritoryHooks.ReadOn, "L4 the war quests without TerroritySmellatory and QuestyMcTreasureface: off, and said");
            Check(!PointsServer.Working && PointsServer.Wanted == null, "L4b the season's points: nothing is done without the two sides");
            Check(Kit.Defs.All(d => ZNetScene.instance.GetPrefab(d.Hash) == d.Clone), "L5 and the war camp is all there", $"{Kit.Defs.Length} pieces");
        }

        // ---- beside a TerroritySmellatory that is too old for the points ---------------------------------------------------------------------------------

        private IEnumerator Mix()
        {
            yield return WaitFor(() => WorldUp && SidesServer.Up, 240f);
            yield return new WaitForSeconds(12f);
            Check(SidesServer.Ready, "X1 two-sides mode works beside TerroritySmellatory 0.7.3", SidesServer.NotReadyWhy);
            Check(PointsServer.Wanted != null && !PointsServer.Working, "X2 the season's points are left alone, and said (the log's warning)");
            Check(GuildyMcWarface.War.WarServer.Working, "X3 the war quests work with it");
        }
    }
}
