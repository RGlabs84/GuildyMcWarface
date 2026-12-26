using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace GuildyMcWarface.Sides
{
    // THE TWO GUILDS, ON THE SERVER. Smoothbrain's Guilds (1.1.14) by reflection, as everywhere in this mod: no assembly reference. Everything here goes
    // through Guilds' own API and its own way of saving, so its files, its chat, its map and its friendly fire work as they always do.
    //
    // Names used (github.com/blaxxun-boop/Guilds, 1.1.14): API.cs (GetGuild, GetGuilds, SaveGuild, InvokeGuildJoined, InvokeGuildLeft), API.Structures.cs
    // (Guild, GuildGeneral, GuildMember, PlayerReference), GuildList.cs (guildList, guildsById, updateGuild, GuildListManipulationListener), Guilds.cs
    // (configSync, GuildsPath).
    //
    // In two-sides mode the server alone manages the two guilds: messages about them from a player's game go past GuildMessages.Judge first. The patches
    // are put on the first time the mode is on, and without the mode they let everything through.
    internal static class SidesGuilds
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        private static bool _connected, _patched;
        private static MethodInfo _getGuild, _getGuilds, _saveGuild, _joined, _left, _updateGuild;
        private static FieldInfo _guildList, _guildsById, _guildsPath, _configSync;
        private static FieldInfo _name, _general, _members, _applications, _achievements, _gId, _gColor, _gIcon, _gLevel, _gDescription, _rank, _refId, _refName;
        private static Type _tGuild, _tGeneral, _tMember, _tRef, _tListener;
        private static object _rankMember;

        /// <summary>Set by the server half: the side guild's number and the sender's name behind a connection.</summary>
        internal static Func<ZRpc, (string account, string character, int guildId)> WhoIs;

        /// <summary>True while the server keeps the two guilds (two-sides mode on, this game runs the world).</summary>
        internal static bool Keeping;

        internal static readonly List<string> Refused = new List<string>();

        internal static bool Connect(Harmony harmony, out string why)
        {
            why = null;
            try
            {
                if (!_connected)
                {
                    if (!Chainloader.PluginInfos.TryGetValue(GuildColours.GuildsGuid, out BepInEx.PluginInfo info) || info.Instance == null) { why = "Guilds is not installed"; return false; }
                    Assembly asm = info.Instance.GetType().Assembly;
                    Type api = asm.GetType("Guilds.API"), list = asm.GetType("Guilds.GuildList");
                    _tGuild = asm.GetType("Guilds.Guild"); _tGeneral = asm.GetType("Guilds.GuildGeneral"); _tMember = asm.GetType("Guilds.GuildMember"); _tRef = asm.GetType("Guilds.PlayerReference");
                    _tListener = list?.GetNestedType("GuildListManipulationListener", Any);
                    Type ranks = asm.GetType("Guilds.Ranks");
                    if (api == null || list == null || _tGuild == null || _tGeneral == null || _tMember == null || _tRef == null || _tListener == null || ranks == null)
                    { why = $"Guilds {info.Metadata.Version} is not built the way this mod knows (1.1.14)"; return false; }
                    _getGuild = api.GetMethod("GetGuild", Any, null, new[] { typeof(string) }, null);
                    _getGuilds = api.GetMethod("GetGuilds", Any, null, Type.EmptyTypes, null);
                    _saveGuild = api.GetMethod("SaveGuild", Any, null, new[] { _tGuild }, null);
                    _joined = api.GetMethod("InvokeGuildJoined", Any); _left = api.GetMethod("InvokeGuildLeft", Any);
                    _updateGuild = list.GetMethod("updateGuild", Any, null, new[] { typeof(string) }, null);
                    _guildList = list.GetField("guildList", Any); _guildsById = list.GetField("guildsById", Any);
                    _guildsPath = info.Instance.GetType().GetField("GuildsPath", Any); _configSync = info.Instance.GetType().GetField("configSync", Any);
                    _name = _tGuild.GetField("Name"); _general = _tGuild.GetField("General"); _members = _tGuild.GetField("Members");
                    _applications = _tGuild.GetField("Applications"); _achievements = _tGuild.GetField("Achievements");
                    _gId = _tGeneral.GetField("id"); _gColor = _tGeneral.GetField("color"); _gIcon = _tGeneral.GetField("icon"); _gLevel = _tGeneral.GetField("level"); _gDescription = _tGeneral.GetField("description");
                    _rank = _tMember.GetField("rank"); _refId = _tRef.GetField("id"); _refName = _tRef.GetField("name");
                    _rankMember = Enum.Parse(ranks, "Member");
                    foreach (object o in new object[] { _getGuild, _getGuilds, _saveGuild, _joined, _left, _updateGuild, _guildList, _guildsById, _guildsPath, _configSync, _name, _general, _members, _applications,
                                 _achievements, _gId, _gColor, _gIcon, _gLevel, _gDescription, _rank, _refId, _refName })
                        if (o == null) { why = $"Guilds {info.Metadata.Version} lacks a member this mod uses (known: 1.1.14)"; return false; }
                    _connected = true;
                }
                if (!_patched)
                {
                    // all five or none: with one missing the portals stay shut
                    var pairs = new (string method, string guard)[] { ("AddGuild", nameof(OnCreate)), ("UpdateGuild", nameof(OnUpdate)), ("RemoveGuild", nameof(OnRemove)), ("RenameGuild", nameof(OnRename)), ("IncreaseAchievement", nameof(OnAchievement)) };
                    var targets = new MethodInfo[pairs.Length];
                    for (int i = 0; i < pairs.Length; i++)
                    {
                        targets[i] = _tListener.GetMethod(pairs[i].method, Any);
                        ParameterInfo[] p = targets[i]?.GetParameters();
                        if (p == null || p.Length != 2 || p[0].ParameterType != typeof(ZRpc) || p[1].ParameterType != typeof(ZPackage)) { why = $"Guilds' {pairs[i].method} is not where 1.1.14 keeps it"; return false; }
                    }
                    for (int i = 0; i < pairs.Length; i++)
                        harmony.Patch(targets[i], prefix: new HarmonyMethod(typeof(SidesGuilds).GetMethod(pairs[i].guard, Any)) { priority = Priority.First });
                    _patched = true;
                    Plugin.Log.LogInfo($"GuildyMcWarface: two sides: Guilds' guild list is kept by the server while the mode is on ({pairs.Length} of {pairs.Length} hooks).");
                }
                return true;
            }
            catch (Exception ex)
            {
                why = "reaching Guilds failed: " + ex.Message;
                return false;
            }
        }

        /// <summary>While the mode is on, Guilds' settings are the server's for everybody. Nothing is written to its settings file, and with the mode off
        /// its own choice counts as before.</summary>
        internal static void HoldSettings(bool on)
        {
            try
            {
                object sync = _configSync?.GetValue(null);
                if (sync == null) return;
                if (on) sync.GetType().GetProperty("IsLocked", Any).SetValue(sync, true, null);
                else sync.GetType().GetField("forceConfigLocking", Any)?.SetValue(sync, null);
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: Guilds' settings could not be held: {ex.Message}"); }
        }

        internal static bool SettingsHeld()
        {
            object sync = _configSync?.GetValue(null);
            return sync != null && (bool?)sync.GetType().GetField("forceConfigLocking", Any)?.GetValue(sync) == true;
        }

        // ---- the messages ------------------------------------------------------------------------------------------------------------------------------

        private static bool OnCreate(ZRpc __0, ZPackage __1) => Passes(GuildMessage.Create, __0, __1);
        private static bool OnUpdate(ZRpc __0, ZPackage __1) => Passes(GuildMessage.Update, __0, __1);
        private static bool OnRemove(ZRpc __0, ZPackage __1) => Passes(GuildMessage.Remove, __0, __1);
        private static bool OnRename(ZRpc __0, ZPackage __1) => Passes(GuildMessage.Rename, __0, __1);
        private static bool OnAchievement(ZRpc __0, ZPackage __1) => Passes(GuildMessage.Achievement, __0, __1);

        private static float _nextLine;

        private static bool Passes(GuildMessage kind, ZRpc from, ZPackage pkg)
        {
            if (!Keeping || from == null) return true;                 // mode off, or the server's own call
            try
            {
                var who = WhoIs != null ? WhoIs(from) : (null, null, 0);
                GuildMessages.Answer a = GuildMessages.Judge(kind, pkg.GetArray(), pkg.GetPos(), who.account, who.character, who.guildId, DateTime.UtcNow);
                if (a.Pass) return true;
                Refused.Add($"{kind}: {a.Why}");
                if (Refused.Count > 100) Refused.RemoveAt(0);
                // the receipt, so the player's game drops the change it is still showing itself
                if (kind == GuildMessage.Update) from.Invoke("Guild Update Ack", a.ChangeId);
                if (UnityEngine.Time.realtimeSinceStartup >= _nextLine)
                {
                    _nextLine = UnityEngine.Time.realtimeSinceStartup + 10f;
                    Plugin.Log.LogInfo($"GuildyMcWarface: two sides: a guild change ({kind}) from {who.account ?? "a player"} was not taken: {a.Why}.");
                }
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: a guild change could not be read and was not taken: {ex.Message}"); }
            return false;
        }

        // ---- the two guilds ----------------------------------------------------------------------------------------------------------------------------

        internal static string FileOf(string guild) => System.IO.Path.Combine((string)_guildsPath.GetValue(null) ?? "", guild + ".yml");
        internal static object Find(string name) => _getGuild.Invoke(null, new object[] { name });
        internal static int IdOf(object guild) => guild == null ? 0 : (int)_gId.GetValue(_general.GetValue(guild));
        internal static string NameOf(object guild) => (string)_name.GetValue(guild);
        internal static string ColourOf(object guild) => (string)_gColor.GetValue(_general.GetValue(guild));
        internal static IList All() => (IList)_getGuilds.Invoke(null, null);

        internal static List<KeyValuePair<string, string>> MembersOf(object guild)
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (object r in ((IDictionary)_members.GetValue(guild)).Keys) list.Add(new KeyValuePair<string, string>((string)_refId.GetValue(r), (string)_refName.GetValue(r)));
            return list;
        }

        internal static List<string> RanksOf(object guild)
        {
            var list = new List<string>();
            foreach (object m in ((IDictionary)_members.GetValue(guild)).Values) list.Add(_rank.GetValue(m).ToString());
            return list;
        }

        /// <summary>The name as Guilds stores it: "id:name" is cut at the second ':' (PlayerReference.fromString).</summary>
        internal static string StoredName(string character)
        {
            int cut = (character ?? "").IndexOf(':');
            return cut < 0 ? character ?? "" : character.Substring(0, cut);
        }

        private static object Ref(string account, string character)
        {
            object r = Activator.CreateInstance(_tRef);
            _refId.SetValue(r, account);
            _refName.SetValue(r, StoredName(character));
            return r;
        }

        /// <summary>Makes the side's guild when it is not there. True when it was made.</summary>
        internal static bool Ensure(SideDef def)
        {
            if (Find(def.GuildName) != null) return false;
            var byId = (IDictionary)_guildsById.GetValue(null);
            int id = def.GuildId;
            if (id == 0 || byId.Contains(id)) { id = 0; foreach (object k in byId.Keys) id = Math.Max(id, (int)k); id++; }
            object general = Activator.CreateInstance(_tGeneral), guild = Activator.CreateInstance(_tGuild);
            _gId.SetValue(general, id);
            _general.SetValue(guild, general);
            _name.SetValue(guild, def.GuildName);
            Dress(guild, def);
            ((IDictionary)_guildList.GetValue(null))[def.GuildName] = guild;
            _updateGuild.Invoke(null, new object[] { def.GuildName });
            return true;
        }

        private static bool Dress(object guild, SideDef def)
        {
            object g = _general.GetValue(guild);
            bool changed = false;
            void Put(FieldInfo f, object v) { if (!Equals(f.GetValue(g), v)) { f.SetValue(g, v); changed = true; } }
            Put(_gColor, def.Colour); Put(_gIcon, def.Icon); Put(_gDescription, def.Description ?? "");
            return changed;
        }

        internal struct Change { public int Added, Removed, Ranks; public bool Any; }

        /// <summary>Members of this guild the side store does not know (left over from before the mode, or from another world).</summary>
        internal static int Strangers(SideDef def, HashSet<string> want)
        {
            object guild = Find(def.GuildName);
            int n = 0;
            if (guild != null) foreach (var m in MembersOf(guild)) if (!want.Contains(m.Key + ":" + m.Value)) n++;
            return n;
        }

        internal static HashSet<string> Wanted(SideStore store, Side side)
        {
            var want = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in store.Accounts)
                if (kv.Value.Side == side) foreach (string c in kv.Value.Characters) want.Add(kv.Key + ":" + StoredName(c));
            return want;
        }

        /// <summary>
        /// The guild holds exactly the characters of the side's accounts, all of them ordinary members (the owner: who leads is the players' own business).
        /// Written once, however many changed; whoever left or was put out is back with the next look.
        /// </summary>
        internal static Change Keep(SideDef def, HashSet<string> want, bool fresh)
        {
            var c = new Change();
            object guild = Find(def.GuildName);
            if (guild == null) return c;
            var members = (IDictionary)_members.GetValue(guild);
            var joined = new List<object>();
            var left = new List<object>();
            var have = new HashSet<string>(StringComparer.Ordinal);
            foreach (object r in members.Keys)
            {
                string key = (string)_refId.GetValue(r) + ":" + (string)_refName.GetValue(r);
                if (want.Contains(key)) have.Add(key); else left.Add(r);
            }
            foreach (object r in left) members.Remove(r);
            foreach (object m in members.Values)
                if (!Equals(_rank.GetValue(m), _rankMember)) { _rank.SetValue(m, _rankMember); c.Ranks++; }
            foreach (string key in want)
            {
                if (have.Contains(key)) continue;
                int cut = key.IndexOf(':');
                object r = Ref(key.Substring(0, cut), key.Substring(cut + 1)), m = Activator.CreateInstance(_tMember);
                _rank.SetValue(m, _rankMember);
                members[r] = m;
                joined.Add(r);
            }
            c.Added = joined.Count; c.Removed = left.Count;
            bool dressed = Dress(guild, def);
            if (((IDictionary)_applications.GetValue(guild)).Count > 0) { ((IDictionary)_applications.GetValue(guild)).Clear(); dressed = true; }
            if (fresh)
            {
                ((IDictionary)_achievements.GetValue(guild)).Clear();
                _gLevel.SetValue(_general.GetValue(guild), 0);
                dressed = true;
            }
            c.Any = c.Added + c.Removed + c.Ranks > 0 || dressed;
            if (!c.Any) return c;
            _saveGuild.Invoke(null, new[] { guild });
            guild = Find(def.GuildName) ?? guild;
            foreach (object r in left) Tell(_left, guild, r);
            foreach (object r in joined) Tell(_joined, guild, r);
            return c;
        }

        private static void Tell(MethodInfo m, object guild, object reference)
        {
            try { m.Invoke(null, new[] { guild, reference }); }
            catch (Exception ex) { Plugin.Log.LogDebug($"GuildyMcWarface: two sides: somebody listening to Guilds failed: {(ex.InnerException ?? ex).Message}"); }
        }

        /// <summary>Takes the accounts' characters out of every other guild (a player of a side is in no third guild).</summary>
        internal static int LeaveOthers(SideSetup setup, SideStore store)
        {
            int n = 0;
            foreach (object guild in All())
            {
                string name = NameOf(guild);
                if (name == setup.Red.GuildName || name == setup.Blue.GuildName) continue;
                var members = (IDictionary)_members.GetValue(guild);
                var gone = new List<object>();
                foreach (object r in members.Keys) if (store.Accounts.ContainsKey((string)_refId.GetValue(r) ?? "")) gone.Add(r);
                if (gone.Count == 0) continue;
                foreach (object r in gone) members.Remove(r);
                _saveGuild.Invoke(null, new[] { guild });
                foreach (object r in gone) Tell(_left, guild, r);
                n += gone.Count;
            }
            return n;
        }
    }
}
