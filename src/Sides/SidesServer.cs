using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Splatform;
using UnityEngine;

namespace GuildyMcWarface.Sides
{
    // THE SERVER'S HALF OF TWO-SIDES MODE (DESIGN.md part C). It decides everything: who belongs where, whether a gate is open, where a home is. It runs
    // only where the world runs (ZNet.IsServer) and only while "Two Sides / Enabled" is on; with it off nothing here does anything.
    //
    //   once a second   who is here (their account counts as "on lately"; a new character of an account joins its side's guild)
    //   every 5 s       the setup file and the season switch, the two guilds, the two gates, what every game is told
    //   on a request    a player at a gate (Ask)
    //
    // FAIL CLOSED. Without Guilds, without its hooks, with a side store that cannot be read: the gates stay shut and nothing is changed or overwritten.
    internal static class SidesServer
    {
        internal const string AskRpc = "GMW_Gate", AnswerRpc = "GMW_GateAnswer";
        internal const float GateReach = 10f;                 // how far from its gate the server may still see a character that walks through it
        private const float LookEvery = 1f, KeepEvery = 5f, SaveEvery = 60f;

        internal static string Root => Path.Combine(Paths.ConfigPath, Plugin.PluginName);
        internal static string SetupPath => Path.Combine(Root, "two-sides.json");
        internal static string SwitchPath => Path.Combine(Root, "season-reset");
        internal static string ArchiveRoot => Path.Combine(Root, "archive");
        internal static string StorePath => Path.Combine(Root, "worlds", Files.SafeName(ZNet.World.m_name) + ".sides.json");

        /// <summary>The game that is being shut down: nothing starts again on its last frames.</summary>
        internal static ZNet Closing;

        internal static bool Up { get; private set; }
        /// <summary>Guilds, its hooks and the side store are all there: the gates may work.</summary>
        internal static bool Ready { get; private set; }
        internal static string NotReadyWhy { get; private set; } = "";
        internal static SideStore Store;
        internal static SideSetup Setup;

        private static readonly Dictionary<long, float> LastAsk = new Dictionary<long, float>();
        private static Harmony _harmony;
        private static DateTime _setupTime, _switchFailed;
        private static float _nextLook, _nextKeep, _nextSave;
        private static string _told = "";
        private static bool _faultSaid;

        internal static void Tick()
        {
            try
            {
                ZNet net = ZNet.instance;
                bool on = Configuration.twoSides != null && Configuration.twoSides.Value && net != null && net != Closing && net.IsServer() && ZNet.World != null && ZDOMan.instance != null
                          && ZNetScene.instance != null && Game.instance != null && ZoneSystem.instance != null && ZoneSystem.instance.LocationsGenerated;
                if (!on)
                {
                    if (Up) Stop();
                    // switched off, not shutting down: the two portals do not stay behind in the world. They are put up again when it is switched on.
                    if (net != null && net != Closing && net.IsServer() && !Configuration.twoSides.Value && ZDOMan.instance != null && ZoneSystem.instance != null && ZoneSystem.instance.LocationsGenerated) SideGates.Clear();
                    return;
                }
                float now = Time.realtimeSinceStartup;
                if (!Up) Start();
                if (now >= _nextLook) { _nextLook = now + LookEvery; Look(); }
                if (now >= _nextKeep) { _nextKeep = now + KeepEvery; Keep(); }
                if (now >= _nextSave) { _nextSave = now + SaveEvery; Save(); }
            }
            catch (Exception ex)
            {
                if (!_faultSaid) Plugin.Log.LogError($"GuildyMcWarface: two sides: a step failed (said once; it carries on): {ex}");
                _faultSaid = true;
            }
        }

        // ---- start and stop ----------------------------------------------------------------------------------------------------------------------------

        private static void Start()
        {
            Up = true;
            Ready = false;
            _faultSaid = false;
            LastAsk.Clear();
            Store = null;
            PointsServer.Forget();
            ReadSetup(true);
            _harmony = _harmony ?? new Harmony(Plugin.PluginGUID + ".sides");
            if (!SidesGuilds.Connect(_harmony, out string why)) { Shut(why); return; }
            if (!LoadStore()) return;
            SidesGuilds.WhoIs = WhoIs;
            SidesGuilds.HoldSettings(true);
            SidesGuilds.Keeping = true;
            Ready = true;

            int strangers = SideRules.Both.Sum(s => SidesGuilds.Strangers(Setup.Of(s), SidesGuilds.Wanted(Store, s)));
            if (strangers > 0)
            {
                string dir = ArchiveNow("guilds-before", $"{strangers} member(s) of the two guilds are not in this season's side file; the guild files as they were.");
                Plugin.Log.LogInfo($"GuildyMcWarface: two sides: {strangers} member(s) of the two guilds are from before this season; the files as they were: {dir}");
            }
            CheckSwitch();
            KeepGuilds();
            Plugin.Log.LogInfo($"GuildyMcWarface: two sides: on, season {Store.Season}, {Setup.Red.GuildName} {Store.Total(Side.Red)} and {Setup.Blue.GuildName} {Store.Total(Side.Blue)} account(s).");
        }

        private static void Shut(string why)
        {
            Ready = false;
            NotReadyWhy = why;
            Plugin.Log.LogError($"GuildyMcWarface: two sides: the portals stay shut: {why}.");
        }

        internal static void Stop()
        {
            if (!Up) return;
            Up = Ready = false;
            Save();
            SidesGuilds.Keeping = false;
            SidesGuilds.HoldSettings(false);
            Store = null;
            PointsServer.Forget();
            _told = "";
            if (Configuration.sidesNews != null && Configuration.configSync.IsSourceOfTruth && Configuration.sidesNews.Value != "") Configuration.sidesNews.Value = "";
        }

        private static bool LoadStore()
        {
            DateTime now = DateTime.UtcNow;
            string path = StorePath;
            if (!File.Exists(path)) { Store = SideStore.Fresh(ZNet.World.m_name, ZNet.World.m_uid, 1, now); return true; }
            SideStore old;
            try { old = SideStore.FromJson(File.ReadAllText(path)); }
            catch (Exception ex) { Shut($"{path} cannot be read ({ex.Message}); it is left as it is"); return false; }
            if (old.WorldUid == ZNet.World.m_uid) { Store = old; return true; }
            // another world with the same name: a new season
            try
            {
                string dir = ArchiveNow("new-world", $"A new world with the name '{ZNet.World.m_name}': season {old.Season} ends, season {old.Season + 1} begins.");
                Store = SideStore.Fresh(ZNet.World.m_name, ZNet.World.m_uid, old.Season + 1, now);
                Store.Save(path);
                War.WarServer.ClearDeeds();
                Plugin.Log.LogInfo($"GuildyMcWarface: two sides: this is a new world with the old name, so season {Store.Season} begins; the last one is kept in {dir}");
                return true;
            }
            catch (Exception ex) { Store = null; Shut($"the last season could not be put in the archive ({ex.Message}); nothing was changed"); return false; }
        }

        private static void Save()
        {
            if (Store == null || !Store.Dirty) return;
            try { Store.Save(StorePath); }
            catch (Exception ex) { Plugin.Log.LogError($"GuildyMcWarface: two sides: {StorePath} could not be written: {ex.Message}"); }
        }

        // ---- the setup file ----------------------------------------------------------------------------------------------------------------------------

        private static void ReadSetup(bool first)
        {
            try
            {
                if (!File.Exists(SetupPath))
                {
                    if (!first) return;
                    Setup = new SideSetup();
                    WriteSetup();
                    Plugin.Log.LogInfo($"GuildyMcWarface: two sides: {SetupPath} was written with the default guilds; the portals and homes are still to be set.");
                    return;
                }
                DateTime t = File.GetLastWriteTimeUtc(SetupPath);
                if (!first && t == _setupTime) return;
                _setupTime = t;
                var problems = new List<string>();
                SideSetup s = SideSetup.FromJson(File.ReadAllText(SetupPath), problems);
                foreach (string p in problems) Plugin.Log.LogWarning($"GuildyMcWarface: two sides: two-sides.json: {p}.");
                Setup = s;
                Plugin.Log.LogInfo($"GuildyMcWarface: two sides: setup read: {Say(Side.Red)}; {Say(Side.Blue)}.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"GuildyMcWarface: two sides: two-sides.json cannot be read ({ex.Message}); {(Setup != null && !first ? "the last good one stays in use" : "the gates have no place")}.");
                if (Setup == null || first) Setup = new SideSetup();
            }
        }

        internal static string Say(Side s)
        {
            SideDef d = Setup.Of(s);
            return $"{SideRules.Key(s)} = guild '{d.GuildName}' {d.Colour}, portal {(d.Gate != null ? d.Gate.ToString() : "not set")}, home {(d.Home != null ? d.Home.ToString() : "not set")}";
        }

        internal static void WriteSetup()
        {
            Files.WriteWhole(SetupPath, Setup.ToJson() + "\n");
            _setupTime = File.GetLastWriteTimeUtc(SetupPath);
        }

        /// <summary>A place with its height: the file's, or the world's own ground there (never under the water line).</summary>
        internal static Vector3 At(Spot s, float lift)
        {
            float y = s.HasY ? s.Y : Mathf.Max(WorldGenerator.instance.GetHeight(s.X, s.Z), ZoneSystem.instance.m_waterLevel) + lift;
            return new Vector3(s.X, y, s.Z);
        }

        // ---- who is here -------------------------------------------------------------------------------------------------------------------------------

        /// <summary>The account behind a connection, as the game itself works it out for its player list (ZNet.UpdatePlayerList, ZNet.cs:2496-2507):
        /// from the socket, never from what the player's game says. "" when there is none.</summary>
        internal static string AccountOf(ZNetPeer peer)
        {
            string host = peer?.m_socket?.GetHostName();
            if (string.IsNullOrEmpty(host)) return "";
            switch (ZNet.m_onlineBackend)
            {
                case OnlineBackendType.Steamworks: return new PlatformUserID(ZNet.instance.m_steamPlatform, host).ToString();
                case OnlineBackendType.PlayFab: return new PlatformUserID(host).ToString();
                default: return "";
            }
        }

        private static ZNetPeer PeerOf(ZRpc rpc) => ZNet.instance != null ? ZNet.instance.GetPeers().FirstOrDefault(p => p.m_rpc == rpc) : null;

        private static (string, string, int) WhoIs(ZRpc rpc)
        {
            ZNetPeer peer = PeerOf(rpc);
            string account = AccountOf(peer);
            Side side = Store != null ? Store.SideOf(account) : Side.None;
            return (account, SidesGuilds.StoredName(peer?.m_playerName), side == Side.None ? 0 : SidesGuilds.IdOf(SidesGuilds.Find(Setup.Of(side).GuildName)));
        }

        internal static void Look()
        {
            if (!Ready) return;
            DateTime now = DateTime.UtcNow;
            bool grew = false;
            PointsServer.Here.Clear();
            foreach (ZNetPeer p in ZNet.instance.GetPeers())
                if (p.IsReady() && !p.m_characterID.IsNone()) { string account = AccountOf(p); PointsServer.Here.Add(account); grew |= Store.See(account, p.m_playerName, now); }
            if (LocalPlayer(out string me, out string name)) { PointsServer.Here.Add(me); grew |= Store.See(me, name, now); }
            if (grew) { Save(); KeepGuilds(); }
        }

        /// <summary>The player of this very game when it also runs the world (single player, a listen host).</summary>
        private static bool LocalPlayer(out string account, out string character)
        {
            account = character = "";
            if (Kit.Headless || Player.m_localPlayer == null) return false;
            account = SidesClient.OwnAccount;
            character = Player.m_localPlayer.GetPlayerName();
            return account.Length > 0;
        }

        // ---- the keeper --------------------------------------------------------------------------------------------------------------------------------

        internal static void Keep()
        {
            ReadSetup(false);
            if (Ready)
            {
                CheckSwitch();
                KeepGuilds();
            }
            SideGates.Keep(Setup);
            PointsServer.Keep(Ready);
            TellEveryone();
        }

        internal static void KeepGuilds(bool fresh = false)
        {
            if (!Ready) return;
            foreach (Side s in SideRules.Both)
                if (SidesGuilds.Ensure(Setup.Of(s))) Plugin.Log.LogInfo($"GuildyMcWarface: two sides: guild '{Setup.Of(s).GuildName}' made.");
            int others = SidesGuilds.LeaveOthers(Setup, Store);
            if (others > 0) Plugin.Log.LogInfo($"GuildyMcWarface: two sides: {others} character(s) of the two sides taken out of other guilds.");
            foreach (Side s in SideRules.Both)
            {
                SidesGuilds.Change c = SidesGuilds.Keep(Setup.Of(s), SidesGuilds.Wanted(Store, s), fresh);
                if (c.Added + c.Removed + c.Ranks > 0)
                    Plugin.Log.LogInfo($"GuildyMcWarface: two sides: guild '{Setup.Of(s).GuildName}' set right: {c.Added} in, {c.Removed} out, {c.Ranks} back to an ordinary member.");
            }
        }

        internal static bool GateOpen(Side s, DateTime now) =>
            Ready && Setup.Of(s).Home != null && SideRules.GateOpen(s, Counted(Side.Red, now), Counted(Side.Blue, now), Configuration.sidesMaxLead.Value);

        internal static int Counted(Side s, DateTime now) => Store.Count(s, Configuration.sidesCountDays.Value, now);

        internal static SideNews News()
        {
            DateTime now = DateTime.UtcNow;
            var n = new SideNews
            {
                On = true, Season = Store != null ? Store.Season : 0, OnlyGates = Configuration.sidesOnlyGates.Value, ColourNames = Configuration.sidesColourNames.Value,
                HomeSpawn = Configuration.sidesHomeSpawn.Value
            };
            foreach (Side s in SideRules.Both)
            {
                SideDef d = Setup.Of(s);
                SideNews.One o = n.Of(s);
                o.Name = d.GuildName; o.Colour = d.Colour; o.Open = GateOpen(s, now); o.HasHome = d.Home != null;
                if (d.Home != null) { Vector3 h = At(d.Home, 1f); o.X = h.x; o.Y = h.y; o.Z = h.z; o.Yaw = d.Home.Yaw; }
            }
            if (Ready) foreach (var kv in Store.Accounts) n.Accounts[kv.Key] = kv.Value.Side;
            return n;
        }

        /// <summary>Tells every game when something changed, and puts the server's own word back should the synced value ever say something else.</summary>
        internal static void TellEveryone()
        {
            string text = News().Write();
            if (text == _told && Configuration.sidesNews.Value == text) return;
            _told = text;
            Configuration.sidesNews.Value = text;
        }

        // ---- a player at a gate ------------------------------------------------------------------------------------------------------------------------

        internal static void Register(ZNetPeer peer)
        {
            if (ZNet.instance == null || peer?.m_rpc == null) return;
            if (ZNet.instance.IsServer()) peer.m_rpc.Register<int>(AskRpc, Ask);
            else peer.m_rpc.Register<ZPackage>(AnswerRpc, SidesClient.OnAnswer);
        }

        private static void Ask(ZRpc rpc, int gate)
        {
            try
            {
                ZNetPeer peer = PeerOf(rpc);
                if (peer == null || !peer.IsReady()) return;
                float now = Time.realtimeSinceStartup;
                if (LastAsk.TryGetValue(peer.m_uid, out float last) && now - last < 1f) return;
                LastAsk[peer.m_uid] = now;
                ZDO character = peer.m_characterID.IsNone() ? null : ZDOMan.instance.GetZDO(peer.m_characterID);
                rpc.Invoke(AnswerRpc, Answer(AccountOf(peer), peer.m_playerName, character != null && !character.GetBool(ZDOVars.s_dead) ? character.GetPosition() : (Vector3?)null, gate));
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: a request at a portal could not be handled (nothing was changed): {ex.Message}"); }
        }

        /// <summary>The player of this very game (single player, a listen host) at a gate.</summary>
        internal static ZPackage AskLocal(int gate) =>
            LocalPlayer(out string account, out string name) ? Answer(account, name, Player.m_localPlayer.transform.position, gate) : Pack(Verdict.NotReady, Side.None);

        internal static ZPackage Answer(string account, string character, Vector3? at, int gate)
        {
            Verdict v = Judge(account, character, at, gate, out Side side);
            Plugin.Log.LogInfo($"GuildyMcWarface: two sides: {character} ({account}) at the portal of {SideRules.Key(side)}: {v}{(v == Verdict.NotReady && NotReadyWhy.Length > 0 && !Ready ? " (" + NotReadyWhy + ")" : "")}.");
            ZPackage p = Pack(v, side);
            p.SetPos(0);
            return p;
        }

        internal static Verdict Judge(string account, string character, Vector3? at, int gate, out Side side)
        {
            side = SideRules.IsSide(gate) ? (Side)gate : Side.None;
            if (!Up || !Ready || side == Side.None || string.IsNullOrEmpty(account) || string.IsNullOrEmpty(character)) return Verdict.NotReady;
            SideDef d = Setup.Of(side);
            if (d.Gate == null || d.Home == null) return Verdict.NotReady;
            if (at == null || !SideRules.Within(at.Value.x, at.Value.z, d.Gate.X, d.Gate.Z, GateReach)) return Verdict.TooFar;
            DateTime now = DateTime.UtcNow;
            Verdict v = SideRules.Decide(Store.SideOf(account), side, Counted(Side.Red, now), Counted(Side.Blue, now), Configuration.sidesMaxLead.Value);
            if (v == Verdict.Joined)
            {
                Store.Assign(account, side, character, "portal", now);
                try { Store.Save(StorePath); }       // on disk before anybody is told
                catch (Exception ex)
                {
                    Store.Assign(account, Side.None, null, null, now);
                    Plugin.Log.LogError($"GuildyMcWarface: two sides: {StorePath} could not be written, so {character} was not let in: {ex.Message}");
                    return Verdict.NotReady;
                }
                KeepGuilds();
                TellEveryone();
            }
            return v;
        }

        private static ZPackage Pack(Verdict v, Side side)
        {
            var p = new ZPackage();
            p.Write((int)v);
            p.Write((int)side);
            Spot home = (v == Verdict.Home || v == Verdict.Joined) ? Setup.Of(side).Home : null;
            p.Write(home != null ? At(home, 1f) : Vector3.zero);
            p.Write(home != null ? home.Yaw : 0f);
            return p;
        }

        // ---- the admin's word and the season -----------------------------------------------------------------------------------------------------------

        /// <summary>Puts an account on a side, or on none. The balance does not count here: an admin knows what they do.</summary>
        internal static string Move(string account, Side side)
        {
            if (!Ready) return "two-sides mode is not ready: " + NotReadyWhy;
            string character = ZNet.instance.GetPeers().FirstOrDefault(p => p.IsReady() && AccountOf(p) == account)?.m_playerName;
            Side was = Store.SideOf(account);
            if (was == side) return $"{account} is already on {SideRules.Key(side)}.";
            Store.Assign(account, side, character, "admin", DateTime.UtcNow);
            Save();
            KeepGuilds();
            TellEveryone();
            Plugin.Log.LogInfo($"GuildyMcWarface: two sides: {account} moved from {SideRules.Key(was)} to {SideRules.Key(side)} by an admin.");
            return $"{account} moved from {SideRules.Key(was)} to {SideRules.Key(side)}.";
        }

        /// <summary>The account an admin means: a platform id, the bare number of one, or the name of somebody who is or was here. Null when none or several fit.</summary>
        internal static string AccountFor(string text, out string why)
        {
            why = null;
            string t = (text ?? "").Trim();
            var hits = new SortedSet<string>(StringComparer.Ordinal);
            foreach (ZNetPeer p in ZNet.instance.GetPeers())
                if (p.IsReady() && (AccountOf(p) == t || p.m_socket.GetHostName() == t || string.Equals(p.m_playerName, t, StringComparison.OrdinalIgnoreCase))) hits.Add(AccountOf(p));
            if (Store != null)
                foreach (var kv in Store.Accounts)
                    if (kv.Key == t || kv.Key.EndsWith("_" + t, StringComparison.Ordinal) || kv.Value.Characters.Contains(t, StringComparer.OrdinalIgnoreCase)) hits.Add(kv.Key);
            if (hits.Count == 0 && PlatformUserID.TryParse(t, out PlatformUserID id)) hits.Add(id.ToString());
            if (hits.Count == 1) return hits.First();
            why = hits.Count == 0 ? $"nobody called '{t}' is known here (a platform id such as Steam_7656... always works)" : $"'{t}' fits several accounts: {string.Join(", ", hits)}";
            return null;
        }

        private static string ArchiveNow(string what, string note)
        {
            string world = Files.SafeName(ZNet.World.m_name);
            var files = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>(StorePath, world + ".sides.json"),
                new KeyValuePair<string, string>(War.WarServer.DeedsPath, world + ".deeds.json"),
                new KeyValuePair<string, string>(PointsServer.StorePath, world + ".points.json"),
                new KeyValuePair<string, string>(PointsServer.FilePath, "points.json"),
                new KeyValuePair<string, string>(SetupPath, "two-sides.json")
            };
            foreach (Side s in SideRules.Both) files.Add(new KeyValuePair<string, string>(SidesGuilds.FileOf(Setup.Of(s).GuildName), Path.Combine("Guilds", Setup.Of(s).GuildName + ".yml")));
            return Files.Archive(ArchiveRoot, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + world + "-" + what, files, note);
        }

        /// <summary>A file called "season-reset" beside two-sides.json asks for a new season: that is how a script does it with nobody in the game.</summary>
        internal static void CheckSwitch()
        {
            if (!File.Exists(SwitchPath)) return;
            DateTime t = File.GetLastWriteTimeUtc(SwitchPath);
            if (t == _switchFailed) return;
            if (NewSeason("the file season-reset", SwitchPath, out string said)) Plugin.Log.LogInfo("GuildyMcWarface: two sides: " + said);
            else { _switchFailed = t; Plugin.Log.LogError("GuildyMcWarface: two sides: " + said); }
        }

        /// <summary>Ends the season: everything it knew goes to the archive first (copies, checked), then nobody has a side any more. The gates, the homes and
        /// the guilds themselves stay.</summary>
        internal static bool NewSeason(string by, string switchFile, out string said)
        {
            if (!Ready) { said = "no new season: " + NotReadyWhy; return false; }
            try
            {
                Store.Save(StorePath);
                War.WarServer.SaveDeeds();
                string dir = ArchiveNow("season-" + Store.Season.ToString(CultureInfo.InvariantCulture),
                    $"Season {Store.Season} ended by {by}: {Setup.Red.GuildName} {Store.Total(Side.Red)}, {Setup.Blue.GuildName} {Store.Total(Side.Blue)} account(s).");
                if (switchFile != null) File.Move(switchFile, Path.Combine(dir, "season-reset"));      // gone before anything is cleared, or it would ask again
                SideStore next = SideStore.Fresh(ZNet.World.m_name, ZNet.World.m_uid, Store.Season + 1, DateTime.UtcNow);
                next.Save(StorePath);
                Store = next;
                War.WarServer.ClearDeeds();
                KeepGuilds(true);
                PointsServer.NewSeason();
                TellEveryone();
                foreach (ZNetPeer p in ZNet.instance.GetPeers())
                    if (p.IsReady()) p.m_rpc.Invoke(AnswerRpc, SeasonNote());
                said = $"season {Store.Season} begins: nobody has a side now. The last season is kept in {dir}";
                return true;
            }
            catch (Exception ex) { said = $"no new season, nothing was cleared: {ex.Message}"; return false; }
        }

        private static ZPackage SeasonNote()
        {
            var p = new ZPackage();
            p.Write(SidesClient.SeasonNote);
            p.Write(0); p.Write(Vector3.zero); p.Write(0f);
            return p;
        }
    }

    [HarmonyPatch]
    public static class SidesServerPatches
    {
        [HarmonyPatch(typeof(ZNet), "OnNewConnection")]
        [HarmonyPostfix]
        public static void ZNet_OnNewConnection(ZNetPeer peer) => SidesServer.Register(peer);

        // the world is being put away: the last word on disk
        [HarmonyPatch(typeof(ZNet), nameof(ZNet.Shutdown))]
        [HarmonyPrefix]
        public static void ZNet_Shutdown()
        {
            SidesServer.Closing = ZNet.instance;
            try { SidesServer.Stop(); War.WarServer.Stop(); }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: stopping failed: {ex.Message}"); }
        }

        // "These two are the only portals of the realm" (the owner, 2026-12-26). The game's own server pairs portals by their tag every 5 seconds
        // (Game.ConnectPortals, Game.cs:815-860); in two-sides mode it takes them apart instead. Nothing is destroyed: with the setting off they pair again.
        [HarmonyPatch(typeof(Game), nameof(Game.ConnectPortals))]
        [HarmonyPrefix]
        public static bool Game_ConnectPortals(Game __instance)
        {
            if (!SidesServer.Up || !Configuration.sidesOnlyGates.Value) return true;
            foreach (ZDO z in ZDOMan.instance.GetPortalList())
                if (!z.GetConnectionZDOID(ZDOExtraData.ConnectionType.Portal).IsNone()) __instance.SetConnection(z, ZDOID.None, true);
            return false;
        }
    }
}
