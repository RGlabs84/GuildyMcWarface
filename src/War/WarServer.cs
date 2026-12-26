using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace GuildyMcWarface.War
{
    // THE WAR QUESTS, ON THE SERVER ONLY. Runs from
    // the plugin's Update while "War Quests / Enabled" is on and this game runs a world:
    //   - once a world: finds the quest mod, reads the server's words, loads this season's deeds, registers the quest document, hooks zone kills;
    //   - every few seconds: works out what the document should hold now (WorldView) and, when that changed, tells the quest mod (QuestsChanged), which
    //     asks for the document again;
    //   - on Territory's events: credits the players the rules name, through ReportProgress. The quest mod decides the rest (who holds which quest,
    //     whether a step is still open, the pay).
    // Every fact it acts on is the server's own. A partner that is missing is said once, and its part is off.
    internal static class WarServer
    {
        private const float ViewEverySeconds = 5f, SaveEverySeconds = 30f;
        internal const float FindMetres = 250f;   // TerroritySmellatory's RaiseMetres (Rules/ScatteredCamps.cs:34)

        internal static string TextsPath => Path.Combine(Sides.SidesServer.Root, "war-quests.json");
        internal static string DeedsPath => Path.Combine(Sides.SidesServer.Root, "worlds", Sides.Files.SafeName(ZNet.World.m_name) + ".deeds.json");

        private static QuestyApi _api;
        private static bool _up, _registered, _hooked, _deedsReadOnly;
        private static WarTexts _w;
        private static string _registeredAs = "";
        private static Ids _ids;
        private static Deeds _deeds;
        private static Pay _pay;
        private static CatalogSettings _settings;
        private static WorldView _view;
        private static string _viewKey = "";
        private static float _nextView, _nextSave;
        private static ZoneKills _kills;
        private static bool _tickFault;
        private static readonly HashSet<int> CampTerritories = new HashSet<int>();

        /// <summary>For the smoke driver: what happened, newest last.</summary>
        internal static readonly List<string> Journal = new List<string>();
        internal static string LastDocument = "";
        internal static int Registrations;
        internal static bool Working => _up && _api != null && _w != null;
        internal static Deeds CurrentDeeds => _deeds;
        internal static List<ZoneEntry> Zones => _view?.Zones ?? new List<ZoneEntry>();

        internal static void Tick()
        {
            try
            {
                ZNet net = ZNet.instance;
                bool on = Configuration.warQuests != null && Configuration.warQuests.Value && net != null && net != Sides.SidesServer.Closing && net.IsServer() && ZDOMan.instance != null && ZNetScene.instance != null
                          && ZNet.World != null && ZoneSystem.instance != null && ZoneSystem.instance.LocationsGenerated;
                if (!on) { if (_up) Stop(); return; }
                float now = Time.realtimeSinceStartup;
                if (!_up) Start(now);
                if (!Working) return;
                if (now >= _nextView) { _nextView = now + ViewEverySeconds; RefreshView(); }
                _kills?.Tick(now);
                if (now >= _nextSave) { _nextSave = now + SaveEverySeconds; SaveDeeds(); }
            }
            catch (Exception ex)
            {
                if (!_tickFault) Plugin.Log.LogError($"GuildyMcWarface: war quests: a step failed (said once; it carries on): {ex}");
                _tickFault = true;
            }
        }

        private static void Start(float now)
        {
            _up = true;
            _tickFault = false;
            _w = null;
            _viewKey = "";
            if (!_hooked)
            {
                _hooked = true;
                TerritoryHooks.Install(new Harmony(Plugin.PluginGUID + ".war"), s => Plugin.Log.LogInfo("GuildyMcWarface: war quests: " + s), s => Plugin.Log.LogWarning("GuildyMcWarface: war quests: " + s));
                TerritoryHooks.Captured = e => Guard("capture", () => OnCapture(e));
                TerritoryHooks.Founded = e => Guard("founding", () => OnFound(e));
                TerritoryHooks.Raised = e => Guard("camp", () => OnRaise(e));
            }
            if (!TerritoryHooks.ReadOn) { Off("without TerroritySmellatory there is no war to give quests for"); return; }
            if (_api == null)
            {
                _api = QuestyApi.Find(out string why);
                if (_api == null) { Off(why); return; }
                Plugin.Log.LogInfo($"GuildyMcWarface: war quests: QuestyMcTreasureface {_api.Version} found.");
            }
            if (!ReadTexts()) return;
            _ids = new Ids(_w.Prefix);
            _pay = Configuration.ReadPay();
            _settings = Configuration.ReadWarSettings();
            LoadDeeds();
            _kills = new ZoneKills();
            _kills.Attach();
            RefreshView();
            if (!_registered)
            {
                // A registration lasts for the process (QUESTINGQUEST-API.md section 10): once is enough; each later world asks for the document again.
                _registered = _api.Register(_w.Owner, _w.Prefix, Document);
                _registeredAs = _w.Owner;
                Registrations++;
                if (_registered) Plugin.Log.LogInfo($"GuildyMcWarface: war quests: registered with the quest mod as '{_w.Owner}', ids '{_w.Prefix}...', {_w.Count} of {WarTexts.Kinds.Length} kinds of quest in the file.");
                else Plugin.Log.LogError($"GuildyMcWarface: war quests: the quest mod refused them (owner '{_w.Owner}', prefix '{_w.Prefix}'): is the prefix taken by another mod?");
            }
            else _api.Changed(_registeredAs);
            _nextSave = now + SaveEverySeconds;
        }

        private static void Off(string why) => Plugin.Log.LogWarning($"GuildyMcWarface: war quests: none offered: {why}.");

        private static bool ReadTexts()
        {
            try
            {
                string form = TextsPath.Replace(".json", ".TEMPLATE.json"), template = WarTexts.Template() + "\n";
                if (!File.Exists(form) || File.ReadAllText(form) != template) Sides.Files.WriteWhole(form, template);
            }
            catch (Exception ex) { Plugin.Log.LogDebug($"GuildyMcWarface: war quests: the empty form was not written: {ex.Message}"); }
            if (!File.Exists(TextsPath)) { Off($"{TextsPath} is not there (the empty form beside it says what goes in)"); return false; }
            try
            {
                var notes = new List<string>();
                _w = WarTexts.FromJson(File.ReadAllText(TextsPath), notes);
                foreach (string n in notes) Plugin.Log.LogWarning($"GuildyMcWarface: war quests: war-quests.json: {n}.");
                return true;
            }
            catch (Exception ex) { Off($"war-quests.json cannot be used: {ex.Message}"); return false; }
        }

        internal static void Stop()
        {
            if (!_up) return;
            _up = false;
            _kills?.Detach();
            _kills = null;
            SaveDeeds();
            _deeds = null;
            _view = null;
            _viewKey = "";
            if (_registered) try { _api.Changed(_registeredAs); } catch (Exception) { }       // switched off while the server runs: the quests go
        }

        /// <summary>The document, asked by the quest mod when its quests load and after QuestsChanged. Built from the view as it stands.</summary>
        private static string Document()
        {
            if (_view == null || _w == null) return "";
            LastDocument = QuestCatalog.Build(_view, _pay, _settings, _w);
            return LastDocument;
        }

        // ---- the view ----------------------------------------------------------------------------------------------------------------------------------

        internal static void RefreshView()
        {
            var v = new WorldView { CaptureOn = TerritoryHooks.CaptureOn, FoundOn = TerritoryHooks.FoundOn, CampsOn = TerritoryHooks.CampsOn, ZoneKillsOn = _kills != null && _kills.On };
            CampTerritories.Clear();
            foreach (var s in TerritoryHooks.Sites())
            {
                if (s.hidden)
                {
                    v.AnyHidden = true;
                    string b = BiomeSlug(s.x, s.z);
                    if (b != null) v.HiddenBiomes.Add(b);
                }
                else CampTerritories.Add(s.territory);
            }
            if (v.ZoneKillsOn) v.Zones.AddRange(ZoneList());
            _view = v;
            string key = v.Key();
            if (key == _viewKey) return;
            bool first = _viewKey.Length == 0;
            _viewKey = key;
            Note($"view: hidden camps {(v.AnyHidden ? "yes" : "none")} [{string.Join(",", v.HiddenBiomes)}], zone hunts {v.Zones.Count}, capture {v.CaptureOn}, founding {v.FoundOn}, camps {v.CampsOn}, kills {v.ZoneKillsOn}");
            if (!first && _registered) _api.Changed(_registeredAs);
        }

        /// <summary>The territories with a zone hunt: the capturable outposts with the lowest numbers, then the ones an admin names.</summary>
        private static List<ZoneEntry> ZoneList()
        {
            var all = TerritoryHooks.Territories();
            var list = new List<ZoneEntry>();
            var taken = new HashSet<int>();
            foreach (var t in all.Where(t => t.Capturable).OrderBy(t => t.Id).Take(Math.Max(0, Configuration.warZoneOutposts.Value)))
                if (taken.Add(t.Id)) list.Add(new ZoneEntry { Id = t.Id, Name = t.Name });
            foreach (string part in (Configuration.warZoneTerritories.Value ?? "").Split(','))
            {
                string w = part.Trim();
                if (w.Length == 0) continue;
                var t = all.FirstOrDefault(x => string.Equals(x.Name, w, StringComparison.OrdinalIgnoreCase)
                                                || (int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out int id) && x.Id == id));
                if (t != null && taken.Add(t.Id)) list.Add(new ZoneEntry { Id = t.Id, Name = t.Name });
            }
            return list;
        }

        internal static string BiomeSlug(float x, float z)
        {
            if (WorldGenerator.instance == null) return null;
            switch (WorldGenerator.instance.GetBiome(x, z))
            {
                case Heightmap.Biome.Meadows: return "meadows";
                case Heightmap.Biome.BlackForest: return "blackforest";
                case Heightmap.Biome.Swamp: return "swamp";
                case Heightmap.Biome.Mountain: return "mountains";
                case Heightmap.Biome.Plains: return "plains";
                case Heightmap.Biome.Mistlands: return "mistlands";
                default: return null;
            }
        }

        // ---- the events --------------------------------------------------------------------------------------------------------------------------------

        private static void OnCapture(TerritoryHooks.CaptureEvent e)
        {
            if (!Working) return;
            bool oldHeld = !TerritoryHooks.IsNone(e.OldHolder);
            bool camp = CampTerritories.Contains(e.Territory.Id);
            string biome = BiomeSlug(e.Territory.StandardX, e.Territory.StandardZ);
            var credited = TerritoryHooks.People().Where(p => p.Peer != null && p.Side != null && p.Side.Equals(e.Taker)).ToList();
            int moved = 0;
            foreach (var p in credited)
            {
                long uid = p.Peer.m_uid;
                moved += R(uid, _ids.CapAny, Ids.Take) + R(uid, _ids.CapWeek, Ids.Take);
                if (oldHeld) moved += R(uid, _ids.CapHeld, Ids.Take);
                if (camp && !oldHeld) moved += R(uid, _ids.HuntTake, Ids.Take);
                if (camp && oldHeld) moved += R(uid, _ids.ConquestCamp, Ids.Take);
                if (oldHeld && biome != null) moved += R(uid, _ids.ConquestBiome(biome), Ids.Take);
                _deeds?.AddCapture(p.Id, p.Name);
            }
            Note($"capture: {TerritoryHooks.SideText(e.Taker)} took #{e.Territory.Id} '{e.Territory.Name}' from {(oldHeld ? TerritoryHooks.SideText(e.OldHolder) : "nobody")}" +
                 $"{(camp ? " (a found camp)" : "")}{(biome != null ? ", " + biome : "")}: {credited.Count} online member(s) credited, {moved} quest step(s) moved");
        }

        private static void OnFound(TerritoryHooks.FoundEvent e)
        {
            if (!Working) return;
            // Every online member of the founder's side: the same rule as a capture.
            var credited = TerritoryHooks.People().Where(p => p.Peer != null && p.Side != null && p.Side.Equals(e.Side)).ToList();
            int moved = 0;
            foreach (var p in credited)
            {
                moved += R(p.Peer.m_uid, _ids.Found, Ids.Founding);
                _deeds?.AddFounded(p.Id, p.Name);
            }
            Note($"founding: {TerritoryHooks.SideText(e.Side)} founded #{e.Territory.Id} '{e.Territory.Name}': {credited.Count} online member(s) credited, {moved} quest step(s) moved");
            RefreshView();   // a new outpost may bring a zone hunt
        }

        private static void OnRaise(TerritoryHooks.RaiseEvent e)
        {
            if (!Working) return;
            string biome = BiomeSlug(e.X, e.Z);
            // Everyone the server places within 250 m when the camp rises: Territory's own moment of discovery.
            var credited = TerritoryHooks.People().Where(p => p.Peer != null && p.HasCharacter && KillRules.Within(p.Pos.x, p.Pos.z, e.X, e.Z, FindMetres)).ToList();
            int moved = 0;
            foreach (var p in credited)
            {
                long uid = p.Peer.m_uid;
                moved += R(uid, _ids.HuntFind, Ids.Find) + R(uid, _ids.HuntTake, Ids.Find);
                if (biome != null) moved += R(uid, _ids.HuntBiome(biome), Ids.Find);
                _deeds?.AddFind(p.Id, p.Name);
            }
            CampTerritories.Add(e.TerritoryId);
            Note($"camp: hidden camp #{e.SiteId} rose as outpost #{e.TerritoryId} at ({e.X:0}, {e.Z:0}){(biome != null ? ", " + biome : "")}: {credited.Count} player(s) within {FindMetres:0} m credited, {moved} quest step(s) moved");
            RefreshView();   // the hidden count changed: a find quest may give way to a conquest mission, and a new outpost may bring a zone hunt
        }

        internal static void OnZoneKill(ZoneEntry zone, string creature, List<TerritoryHooks.Person> credited)
        {
            int moved = 0;
            foreach (var p in credited) moved += R(p.Peer.m_uid, _ids.Zone(zone.Id), Ids.Kill);
            Note($"zone kill: {creature} died inside #{zone.Id} '{zone.Name}': {credited.Count} player(s) credited, {moved} quest step(s) moved");
        }

        private static int R(long peerUid, string quest, string task) => _api.Report(_registeredAs, peerUid, quest, task, 1) ? 1 : 0;

        // ---- the deeds of the season -------------------------------------------------------------------------------------------------------------------

        private static void LoadDeeds()
        {
            _deedsReadOnly = false;
            _deeds = new Deeds();
            if (!File.Exists(DeedsPath)) return;
            try
            {
                _deeds = Deeds.FromJson(File.ReadAllText(DeedsPath)) ?? throw new InvalidDataException("not a format-1 deeds file");
                Plugin.Log.LogInfo($"GuildyMcWarface: war quests: the deeds of {_deeds.Count} character(s) read.");
            }
            catch (Exception ex)
            {
                _deedsReadOnly = true;
                Plugin.Log.LogError($"GuildyMcWarface: war quests: {DeedsPath} cannot be read ({ex.Message}); it is left as it is and nothing is counted this time.");
            }
        }

        internal static void SaveDeeds()
        {
            if (_deeds == null || !_deeds.Dirty || _deedsReadOnly) return;
            try { _deeds.Save(DeedsPath); }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: war quests: the deeds could not be saved: {ex.Message}"); }
        }

        /// <summary>A new season: the counts start at nothing. The caller has put the old file in the archive.</summary>
        internal static void ClearDeeds()
        {
            if (File.Exists(DeedsPath)) new Deeds().Save(DeedsPath);
            if (_deeds != null) { _deeds = new Deeds(); _deedsReadOnly = false; }
        }

        // ---- plumbing ----------------------------------------------------------------------------------------------------------------------------------

        internal static void Note(string line)
        {
            Plugin.Log.LogInfo("GuildyMcWarface: war quests: " + line);
            Journal.Add(line);
            if (Journal.Count > 500) Journal.RemoveAt(0);
        }

        private static readonly HashSet<string> Faults = new HashSet<string>();

        private static void Guard(string what, Action a)
        {
            try { a(); }
            catch (Exception ex)
            {
                if (Faults.Add(what)) Plugin.Log.LogWarning($"GuildyMcWarface: war quests: {what}: handling it failed (said once): {ex}");
            }
        }
    }
}
