using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using UnityEngine;

namespace GuildyMcWarface.Sides
{
    // THE SEASON'S POINTS, ON THE SERVER (DESIGN.md part D). TerroritySmellatory (0.7.4 or newer) owns the outposts, the capture and the camp; this says which
    // there are, when they may be taken, how fast, and when a pass goes back to nobody. It is reached by name through its public OutpostHooks, no reference.
    //
    // Runs only while two-sides mode does (SidesServer calls it). Without points.json there is nothing to do and nothing is asked of the other mod.
    internal static class PointsServer
    {
        private const float TryAgain = 30f;
        internal static string FilePath => Path.Combine(SidesServer.Root, "points.json");
        internal static string StorePath => Path.Combine(SidesServer.Root, "worlds", Files.SafeName(ZNet.World.m_name) + ".points.json");

        internal static PointsStore Store;
        internal static PointsFile Wanted;
        internal static readonly HashSet<string> Here = new HashSet<string>(StringComparer.Ordinal);
        internal static bool Working => Store != null && Wanted != null && _hooked;

        private static Type _hooks;
        private static MethodInfo _place, _placed, _read, _reset, _renew, _remove;
        private static PropertyInfo _ready;
        private static FieldInfo _mayCapture, _speed;
        private static bool _looked, _hooked, _seasonOwed;
        private static DateTime _fileTime;
        private static float _nextLine, _holdUntil;
        private static readonly System.Random Dice = new System.Random();

        // ---- the other mod -----------------------------------------------------------------------------------------------------------------------------

        private static bool Connect()
        {
            if (_looked) return _hooks != null;
            _looked = true;
            if (!Chainloader.PluginInfos.TryGetValue(War.TerritoryHooks.Guid, out BepInEx.PluginInfo info) || info.Instance == null)
            { Plugin.Log.LogWarning("GuildyMcWarface: points: points.json is there, but TerroritySmellatory is not installed: there is nothing to fight over."); return false; }
            Type t = info.Instance.GetType().Assembly.GetType("TerroritySmellatory.OutpostHooks");
            const BindingFlags f = BindingFlags.Public | BindingFlags.Static;
            _place = t?.GetMethod("Place", f); _placed = t?.GetMethod("Placed", f); _read = t?.GetMethod("Read", f); _reset = t?.GetMethod("Reset", f);
            _renew = t?.GetMethod("Renew", f); _remove = t?.GetMethod("Remove", f); _ready = t?.GetProperty("Ready", f);
            _mayCapture = t?.GetField("MayCapture", f); _speed = t?.GetField("CaptureSpeed", f);
            if (new object[] { _place, _placed, _read, _reset, _renew, _remove, _ready, _mayCapture, _speed }.Any(x => x == null))
            { Plugin.Log.LogWarning($"GuildyMcWarface: points: TerroritySmellatory {info.Metadata.Version} cannot take the season's points: it needs 0.7.4 or newer."); return false; }
            _hooks = t;
            return true;
        }

        private static bool OthersReady => (bool)_ready.GetValue(null, null);

        internal static bool Read(int territory, out string name, out float x, out float z, out int guild, out long player)
        {
            var a = new object[] { territory, null, 0f, 0f, 0, 0L };
            bool there = territory != 0 && (bool)_read.Invoke(null, a);
            name = (string)a[1] ?? ""; x = (float)a[2]; z = (float)a[3]; guild = (int)a[4]; player = (long)a[5];
            return there;
        }

        // ---- once a second and every 5 seconds (SidesServer) --------------------------------------------------------------------------------------------

        /// <summary>Every 5 seconds: the file, what stands in the world, and the hooks.</summary>
        internal static void Keep(bool ready)
        {
            if (!ready) { Unhook(); return; }
            ReadFile();
            if (Wanted == null || !Connect() || !OthersReady) return;
            if (Store == null && !LoadStore()) return;
            if (!_hooked)
            {
                _hooked = true;
                _mayCapture.SetValue(null, new Func<int, bool>(MayCapture));
                _speed.SetValue(null, new Func<int, int, float>(Speed));
                Plugin.Log.LogInfo($"GuildyMcWarface: points: {Wanted.Points.Count(p => p.Kind == PointKind.Pass)} pass(es) and {Wanted.Points.Count(p => p.Kind == PointKind.Outpost)} outpost(s) in the season's file.");
            }
            if (_seasonOwed) { NewSeason(); return; }
            if (Time.realtimeSinceStartup >= _holdUntil) Match();
            Clock(DateTime.UtcNow);
        }

        /// <summary>Two-sides mode stops, or is not ready: the other mod asks nobody any more, and every outpost is as it was without us.</summary>
        internal static void Unhook()
        {
            if (_hooked) { _mayCapture.SetValue(null, null); _speed.SetValue(null, null); _hooked = false; }
            Here.Clear();
        }

        internal static void Forget() { Unhook(); Store = null; Wanted = null; _fileTime = default(DateTime); _holdUntil = 0f; _seasonOwed = false; }

        private static void ReadFile()
        {
            if (!File.Exists(FilePath)) return;                    // gone while the server runs: the points stay as they are
            DateTime t = File.GetLastWriteTimeUtc(FilePath);
            if (t == _fileTime) return;
            _fileTime = t;
            try
            {
                var problems = new List<string>();
                PointsFile f = PointsFile.FromJson(File.ReadAllText(FilePath), problems);
                foreach (string p in problems) Plugin.Log.LogWarning($"GuildyMcWarface: points: points.json: {p}: left out.");
                if (!f.Clean) Plugin.Log.LogWarning("GuildyMcWarface: points: while points.json has such a slip, no point is taken away or moved, only new ones are placed.");
                Wanted = f;
                _holdUntil = 0f;
            }
            catch (Exception ex) { Plugin.Log.LogError($"GuildyMcWarface: points: points.json cannot be read ({ex.Message}); {(Wanted != null ? "the last good one stays in use" : "there are no points")}."); }
        }

        private static bool LoadStore()
        {
            if (!File.Exists(StorePath)) { Store = new PointsStore { WorldUid = ZNet.World.m_uid }; return true; }
            try
            {
                PointsStore s = PointsStore.FromJson(File.ReadAllText(StorePath));
                if (s.WorldUid != ZNet.World.m_uid)
                {
                    // a new world with the old name (SidesServer has put the old file in the archive): the other mod keeps its list by name, so the old points go first
                    Store = new PointsStore { WorldUid = ZNet.World.m_uid };
                    foreach (int id in (int[])_placed.Invoke(null, null)) _remove.Invoke(null, new object[] { id, "a new world" });
                    Save();
                    return true;
                }
                Store = s;
                return true;
            }
            catch (Exception ex)
            {
                if (Time.realtimeSinceStartup >= _nextLine) { _nextLine = Time.realtimeSinceStartup + 600f; Plugin.Log.LogError($"GuildyMcWarface: points: {StorePath} cannot be read ({ex.Message}); it is left as it is, and the season's points are not looked after."); }
                return false;
            }
        }

        private static bool Save()
        {
            try { Files.WriteWhole(StorePath, Store.ToJson()); return true; }
            catch (Exception ex) { Plugin.Log.LogError($"GuildyMcWarface: points: {StorePath} could not be written: {ex.Message}"); return false; }
        }

        /// <summary>What the file says stands in the world, once: placed when it is not there, moved by taking it away and placing it anew.</summary>
        internal static void Match()
        {
            bool changed = false, failed = false;
            foreach (PointDef d in Wanted.Points)
            {
                PointsStore.Point p = Store.Find(d.Name);
                bool there = p != null && Read(p.Territory, out _, out _, out _, out _, out _);
                if (there && p.Def.SamePlace(d)) { if (p.Def.Kind != d.Kind) { p.Def = d; p.Due = null; changed = true; } continue; }
                if (there)
                {
                    if (!Wanted.Clean) continue;
                    if (!(bool)_remove.Invoke(null, new object[] { p.Territory, "it moves" })) { failed = true; continue; }
                }
                if (p == null) { p = new PointsStore.Point(); Store.Points.Add(p); }
                p.Def = d; p.Due = null;
                p.Territory = Adopt(d);
                if (p.Territory == 0)
                {
                    var a = new object[] { d.Name, d.X, d.Z, d.Yaw, null };
                    p.Territory = (int)_place.Invoke(null, a);
                    if (p.Territory == 0)
                    {
                        failed = true;
                        Store.Points.Remove(p);
                        Plugin.Log.LogError($"GuildyMcWarface: points: '{d.Name}' at ({d.X:0}, {d.Z:0}) could not be placed: {a[4]}. Tried again in {TryAgain:0} s.");
                        continue;
                    }
                    Plugin.Log.LogInfo($"GuildyMcWarface: points: {PointDef.Key(d.Kind)} '{d.Name}' placed at ({d.X:0}, {d.Z:0}), outpost #{p.Territory}, nobody's.");
                }
                changed = true;
            }
            if (Wanted.Clean)
                foreach (PointsStore.Point p in Store.Points.Where(p => !Wanted.Points.Any(d => string.Equals(d.Name, p.Def.Name, StringComparison.OrdinalIgnoreCase))).ToList())
                {
                    if (Read(p.Territory, out _, out _, out _, out _, out _) && !(bool)_remove.Invoke(null, new object[] { p.Territory, "no longer in the season's file" })) { failed = true; continue; }
                    Store.Points.Remove(p);
                    changed = true;
                    Plugin.Log.LogInfo($"GuildyMcWarface: points: '{p.Def.Name}' is no longer in the season's file and is taken away.");
                }
            if (changed && !Save()) failed = true;
            if (failed) _holdUntil = Time.realtimeSinceStartup + TryAgain;
        }

        /// <summary>One that stands there already though our own list does not know it (the list was lost): it is that one, not a second.</summary>
        private static int Adopt(PointDef d)
        {
            foreach (int id in (int[])_placed.Invoke(null, null))
                if (Store.Of(id) == null && Read(id, out string name, out float x, out float z, out _, out _) && string.Equals(name, d.Name, StringComparison.OrdinalIgnoreCase) && SideRules.Within(x, z, d.X, d.Z, 0.5f)) return id;
            return 0;
        }

        // ---- the clocks of the passes ------------------------------------------------------------------------------------------------------------------

        internal static void Clock(DateTime now)
        {
            double min = Configuration.pointsResetMin.Value, max = Configuration.pointsResetMax.Value;
            bool changed = false;
            foreach (PointsStore.Point p in Store.Points)
            {
                if (p.Def.Kind != PointKind.Pass || max <= 0) { if (p.Due.HasValue) { p.Due = null; changed = true; } continue; }
                PassClock.Say say = PassClock.Look(p.Due, now, min, max);
                if (say == PassClock.Say.Wait) continue;
                if (say == PassClock.Say.Reset)
                {
                    bool held = Read(p.Territory, out _, out _, out _, out int guild, out long player) && (guild != 0 || player != 0L);
                    if (!(bool)_reset.Invoke(null, new object[] { p.Territory, "its time is up" })) continue;      // could not be written down: the next look tries again
                    Plugin.Log.LogInfo($"GuildyMcWarface: points: the time of '{p.Def.Name}' was up: {(held ? "nobody's again" : "it was nobody's already")}.");
                }
                p.Due = PassClock.Draw(now, min, max, Dice.NextDouble());
                changed = true;
            }
            if (changed) Save();
        }

        // ---- what the capture rule asks ----------------------------------------------------------------------------------------------------------------

        internal static int On(Side s) => SidesServer.Store == null ? 0 : PointRules.On(SidesServer.Store, s, Here, Configuration.pointsGraceMinutes.Value, DateTime.UtcNow);

        internal static bool MayCapture(int territory)
        {
            PointsStore.Point p = Store?.Of(territory);
            if (p == null || (p.Def.Kind == PointKind.Outpost && !Configuration.pointsOutpostsNeedBoth.Value)) return true;     // not one of ours, or a rule that is off
            return PointRules.EnoughOn(On(Side.Red), On(Side.Blue), Configuration.pointsPassPlayers.Value);
        }

        internal static float Speed(int territory, int guild)
        {
            PointsStore.Point p = Store?.Of(territory);
            if (p == null || guild == 0 || (p.Def.Kind == PointKind.Outpost && !Configuration.pointsOutpostsBehind.Value)) return 1f;
            int red = GuildOf(Side.Red), blue = GuildOf(Side.Blue);
            if (guild != red && guild != blue) return 1f;
            return PointRules.Speed(Held(guild), Held(guild == red ? blue : red), Configuration.pointsBehindPercent.Value, Configuration.pointsBehindMost.Value);
        }

        private static int GuildOf(Side s) => SidesGuilds.IdOf(SidesGuilds.Find(SidesServer.Setup.Of(s).GuildName));

        internal static int Held(int guild)
        {
            int n = 0;
            if (guild != 0) foreach (PointsStore.Point p in Store.Points) if (Read(p.Territory, out _, out _, out _, out int g, out _) && g == guild) n++;
            return n;
        }

        // ---- the season --------------------------------------------------------------------------------------------------------------------------------

        /// <summary>A new season in the same world: every point is nobody's, what is missing of its camp goes up again, and every clock starts anew.</summary>
        internal static void NewSeason()
        {
            // asked for before the other mod was ready (a season-reset file that lay there at the start): done with the first look
            if (!Working || !OthersReady) { _seasonOwed = true; return; }
            _seasonOwed = false;
            foreach (PointsStore.Point p in Store.Points)
            {
                _reset.Invoke(null, new object[] { p.Territory, "a new season" });
                _renew.Invoke(null, new object[] { p.Territory });
                p.Due = null;
            }
            _holdUntil = 0f;
            Match();
            Clock(DateTime.UtcNow);
            Save();
        }

        internal static string Status()
        {
            if (Wanted == null) return "";
            if (!Working) return "\nseason points: not looked after (see the log)";
            var lines = new List<string> { $"\non now, as the passes count them: {SidesServer.Setup.Red.GuildName} {On(Side.Red)}, {SidesServer.Setup.Blue.GuildName} {On(Side.Blue)}" };
            foreach (PointsStore.Point p in Store.Points)
            {
                bool there = Read(p.Territory, out _, out _, out _, out int guild, out long player);
                string who = !there ? "NOT THERE" : guild == GuildOf(Side.Red) ? SidesServer.Setup.Red.GuildName : guild == GuildOf(Side.Blue) ? SidesServer.Setup.Blue.GuildName : guild != 0 || player != 0L ? "somebody else" : "nobody";
                lines.Add($"{PointDef.Key(p.Def.Kind)} '{p.Def.Name}' ({p.Def.X:0}, {p.Def.Z:0}) #{p.Territory}: {who}{(there && !MayCapture(p.Territory) ? ", closed now" : "")}{(p.Due.HasValue ? $", nobody's at {p.Due.Value:HH:mm} UTC" : "")}");
            }
            return string.Join("\n", lines);
        }
    }
}
