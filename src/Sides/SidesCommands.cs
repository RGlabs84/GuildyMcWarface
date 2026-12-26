using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GuildyMcWarface.Sides
{
    // THE ADMIN'S COMMANDS. A command runs where it is typed, so an admin's game adds the place they stand at and sends the line to the server
    // (ZNet.RemoteCommand); the server checks its own admin list before it runs it (libs-Tools/CONSOLE-COMMAND-ROUTING-FACTS.md). The answer goes back into
    // that admin's console.
    [HarmonyPatch]
    public static class SidesCommands
    {
        private static ZRpc _askedBy;

        [HarmonyPatch(typeof(ZNet), "RPC_RemoteCommand")]
        [HarmonyPrefix]
        public static void Asked(ZRpc rpc) => _askedBy = rpc;

        [HarmonyPatch(typeof(ZNet), "RPC_RemoteCommand")]
        [HarmonyFinalizer]
        public static void Done() => _askedBy = null;

        [HarmonyPatch(typeof(Terminal), "InitTerminal")]
        [HarmonyPostfix]
        public static void InitTerminal_Postfix()
        {
            try
            {
                Add("gmw_sides", "two-sides mode: how it stands (who has how many, portals, homes)", false);
                Add("gmw_portal", "<red|blue> [x z | x y z [yaw] | clear]: put a side's portal where you stand, or at that place", true);
                Add("gmw_home", "<red|blue> [x z | x y z [yaw] | clear]: set a side's home where you stand, or at that place", true);
                Add("gmw_side", "<player or platform id> <red|blue|none>: move an account to a side", false);
                Add("gmw_season", "reset confirm: end the season; it is kept in the archive, and everybody chooses again", false);
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: the commands could not be added: {ex.Message}"); }
        }

        private static void Add(string name, string help, bool place)
        {
            if (Terminal.commands.ContainsKey(name)) return;
            new Terminal.ConsoleCommand(name, help, (Terminal.ConsoleEvent)(args =>
            {
                string[] a = args.Args.Skip(1).Where(x => x.Length > 0).ToArray();
                if (ZNet.instance == null) { args.Context?.AddString("Join a world first."); return; }
                if (place && a.Length == 1 && Player.m_localPlayer != null)
                {
                    Vector3 p = Player.m_localPlayer.transform.position;
                    a = new[] { a[0], Num(p.x), Num(p.y), Num(p.z), Num(Player.m_localPlayer.transform.eulerAngles.y) };
                }
                if (!ZNet.instance.IsServer())
                {
                    args.Context?.AddString($"{name}: sent to the server.");
                    ZNet.instance.RemoteCommand(name + (a.Length > 0 ? " " + string.Join(" ", a) : ""));
                    return;
                }
                string said;
                try { said = Run(name, a); }
                catch (Exception ex) { said = "failed: " + ex.Message; Plugin.Log.LogWarning($"GuildyMcWarface: {name} failed: {ex}"); }
                Plugin.Log.LogInfo($"GuildyMcWarface: {name}: {said}");
                if (_askedBy != null) ZNet.instance.RemotePrint(_askedBy, said); else args.Context?.AddString(said);
            }));
        }

        private static string Num(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>On the server. Every answer is a line for the admin.</summary>
        internal static string Run(string name, string[] a)
        {
            if (!SidesServer.Up) return "two-sides mode is off here (Two Sides / Enabled).";
            switch (name)
            {
                case "gmw_sides": return Status();
                case "gmw_portal":
                case "gmw_home": return Place(name == "gmw_portal", a);
                case "gmw_side":
                {
                    Side side = a.Length > 1 ? SideRules.Parse(a[a.Length - 1]) : Side.None;
                    if (a.Length < 2 || (side == Side.None && !string.Equals(a[a.Length - 1], "none", StringComparison.OrdinalIgnoreCase))) return "gmw_side <player or platform id> <red|blue|none>";
                    string account = SidesServer.AccountFor(string.Join(" ", a.Take(a.Length - 1)), out string why);
                    return account == null ? why : SidesServer.Move(account, side);
                }
                case "gmw_season":
                    if (a.Length != 2 || !string.Equals(a[0], "reset", StringComparison.OrdinalIgnoreCase) || !string.Equals(a[1], "confirm", StringComparison.OrdinalIgnoreCase))
                        return "gmw_season reset confirm: ends the season. It is kept in the archive, and everybody chooses again.";
                    SidesServer.NewSeason("an admin", null, out string said);
                    return said;
                default: return "?";
            }
        }

        private static string Status()
        {
            DateTime now = DateTime.UtcNow;
            var lines = new List<string>();
            if (!SidesServer.Ready) lines.Add("NOT READY: " + SidesServer.NotReadyWhy);
            else
                lines.Add($"season {SidesServer.Store.Season}, since {SidesServer.Store.Started:yyyy-MM-dd HH:mm} UTC; on in the last {Configuration.sidesCountDays.Value} day(s): " +
                          string.Join(", ", SideRules.Both.Select(s => $"{SidesServer.Setup.Of(s).GuildName} {SidesServer.Counted(s, now)} of {SidesServer.Store.Total(s)}, portal {(SidesServer.GateOpen(s, now) ? "open" : "shut")}")));
            foreach (Side s in SideRules.Both) lines.Add(SidesServer.Say(s));
            return string.Join("\n", lines) + PointsServer.Status();
        }

        private static string Place(bool gate, string[] a)
        {
            string help = (gate ? "gmw_portal" : "gmw_home") + " <red|blue> [x z | x y z [yaw] | clear]";
            Side side = a.Length > 0 ? SideRules.Parse(a[0]) : Side.None;
            if (side == Side.None) return help;
            Spot spot = null;
            if (a.Length != 2 || !string.Equals(a[1], "clear", StringComparison.OrdinalIgnoreCase))
            {
                var n = new List<float>();
                foreach (string t in a.Skip(1))
                    if (float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && Math.Abs(f) <= SideSetup.MaxCoordinate) n.Add(f); else return help;
                if (n.Count == 2) spot = new Spot { X = n[0], Z = n[1] };
                else if (n.Count == 3 || n.Count == 4) spot = new Spot { X = n[0], Y = n[1], Z = n[2], HasY = true, Yaw = n.Count == 4 ? n[3] : 0f };
                else return help;
            }
            SideDef d = SidesServer.Setup.Of(side);
            if (gate) d.Gate = spot; else d.Home = spot;
            SidesServer.WriteSetup();
            SidesServer.Keep();
            return $"{(gate ? "portal" : "home")} of {SideRules.Key(side)}: {(spot != null ? spot.ToString() : "taken away")}; written to {Path.GetFileName(SidesServer.SetupPath)}.";
        }
    }
}
