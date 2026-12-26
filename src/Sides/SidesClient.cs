using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using Splatform;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuildyMcWarface.Sides
{
    // THE PLAYER'S HALF OF TWO-SIDES MODE: it shows things, asks at a gate and goes where the server says. It decides nothing.
    internal static class SidesClient
    {
        internal const int SeasonNote = 100;           // beside the verdicts: a new season has begun

        private static string _text;
        private static SideNews _news = new SideNews();

        /// <summary>What the server last told every game (Configuration.sidesNews). Never null; "off" on a server without the mode.</summary>
        internal static SideNews News
        {
            get
            {
                string now = Configuration.sidesNews != null ? Configuration.sidesNews.Value ?? "" : "";
                if (!ReferenceEquals(now, _text)) { _text = now; _news = SideNews.Read(now); }
                return _news;
            }
        }

        /// <summary>This player's account, worded as the server words it (Guilds' PlayerReference.forOwnPlayer reads the same).</summary>
        internal static string OwnAccount => PlatformManager.DistributionPlatform?.LocalUser != null ? PlatformManager.DistributionPlatform.LocalUser.PlatformUserID.ToString() : "";

        internal static Side OwnSide => News.On ? News.SideOf(OwnAccount) : Side.None;

        // ---- at a gate ---------------------------------------------------------------------------------------------------------------------------------

        private static float _asked = -100f, _goUntil;
        private static Vector3 _goTo;
        private static Quaternion _goFacing;

        internal static void AskAt(Side gate)
        {
            if (gate == Side.None || Time.time - _asked < 2f || Player.m_localPlayer == null || Player.m_localPlayer.IsTeleporting()) return;
            _asked = Time.time;
            if (!News.On) { Say("$gmw_side_msg_not_ready"); return; }
            if (ZNet.instance.IsServer()) { OnAnswer(null, SidesServer.AskLocal((int)gate)); return; }
            ZNet.instance.GetServerRPC()?.Invoke(SidesServer.AskRpc, (int)gate);
        }

        internal static void OnAnswer(ZRpc rpc, ZPackage pkg)
        {
            try
            {
                int what = pkg.ReadInt();
                Side side = (Side)pkg.ReadInt();
                Vector3 home = pkg.ReadVector3();
                float yaw = pkg.ReadSingle();
                if (what == SeasonNote) { Say("$gmw_side_msg_season"); return; }
                string name = News.Of(side)?.Name ?? "";
                switch ((Verdict)what)
                {
                    case Verdict.Home:
                    case Verdict.Joined:
                        if (what == (int)Verdict.Joined) Say("$gmw_side_msg_joined", name);
                        _goTo = home;
                        _goFacing = Quaternion.Euler(0f, yaw, 0f);
                        _goUntil = Time.time + 15f;
                        break;
                    case Verdict.OtherSide: Say("$gmw_side_other", News.Of(SideRules.Other(side))?.Name ?? ""); break;
                    case Verdict.Closed: Say("$gmw_side_closed", name); break;
                    case Verdict.TooFar: break;                                  // walked through and on: nothing to say
                    default: Say("$gmw_side_msg_not_ready"); break;
                }
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: the portal's answer could not be read: {ex.Message}"); }
        }

        /// <summary>Every frame. Player.TeleportTo says no during a teleport and for 2 s after the last one, so it is asked until it takes.</summary>
        internal static void Tick()
        {
            if (_goUntil <= 0f) return;
            Player p = Player.m_localPlayer;
            if (Time.time > _goUntil || p == null || p.IsDead()) { _goUntil = 0f; return; }
            if (p.TeleportTo(_goTo, _goFacing, true)) _goUntil = 0f;
        }

        private static void Say(string token, string word = null)
        {
            if (Player.m_localPlayer == null || Localization.instance == null) return;
            Player.m_localPlayer.Message(MessageHud.MessageType.Center, word == null ? Localization.instance.Localize(token) : Localization.instance.Localize(token, word));
        }

        internal static string GateText(Side gate)
        {
            Localization loc = Localization.instance;
            SideNews.One one = News.Of(gate);
            if (one == null || !News.On) return loc.Localize("$gmw_side_msg_not_ready");
            Side own = OwnSide;
            string line = own == gate ? loc.Localize("$gmw_side_home")
                : own != Side.None ? loc.Localize("$gmw_side_other", News.Of(own).Name)
                : one.Open ? loc.Localize("$gmw_side_join", one.Name) : loc.Localize("$gmw_side_closed", one.Name);
            return Coloured(loc.Localize("$gmw_side_name", one.Name), one.Colour) + "\n" + line;
        }

        internal static string SignLine(Side portal)
        {
            string key = SideSign.Line(News, OwnSide, portal, out string word);
            return Localization.instance.Localize("$" + key, word);
        }

        internal static string Coloured(string text, string hex) => string.IsNullOrEmpty(hex) ? text : $"<color={hex}>{text}</color>";

        // ---- the home, for whoever has no bed ----------------------------------------------------------------------------------------------------------

        internal static bool TryHome(out Vector3 home)
        {
            home = Vector3.zero;
            SideNews n = News;
            SideNews.One mine = n.On && n.HomeSpawn ? n.Of(OwnSide) : null;
            if (mine == null || !mine.HasHome) return false;
            home = new Vector3(mine.X, mine.Y, mine.Z);
            if (ZNetScene.instance != null && ZoneSystem.instance != null && ZNetScene.instance.IsAreaReady(home) && ZoneSystem.instance.GetGroundHeight(home, out float ground) && ground > home.y)
                home.y = ground;
            return true;
        }

        // ---- the colour of a name ----------------------------------------------------------------------------------------------------------------------

        private static readonly Dictionary<ZDOID, KeyValuePair<float, string>> Colours = new Dictionary<ZDOID, KeyValuePair<float, string>>();

        internal static string ColourFor(Player p)
        {
            SideNews n = News;
            if (!n.On || !n.ColourNames || p == null) return null;
            ZDOID id = p.GetZDOID();
            if (id.IsNone()) return null;
            if (Colours.TryGetValue(id, out var known) && Time.time < known.Key) return known.Value;
            string hex = null;
            foreach (ZNet.PlayerInfo i in ZNet.instance.m_players)
                if (i.m_characterID == id) { hex = n.Of(n.SideOf(i.m_userInfo.m_id.ToString()))?.Colour; break; }
            if (Colours.Count > 500) Colours.Clear();
            Colours[id] = new KeyValuePair<float, string>(Time.time + 2f, hex);
            return hex;
        }

        // ---- no vanilla portal in the hammer while the two gates are the only ones ---------------------------------------------------------------------

        private static readonly List<Piece> Hidden = new List<Piece>();

        internal static void HidePortals()
        {
            bool hide = News.On && News.OnlyGates;
            if (hide == Hidden.Count > 0) return;
            if (!hide) { foreach (Piece p in Hidden) if (p != null) p.m_enabled = true; Hidden.Clear(); return; }
            if (Game.instance == null) return;
            foreach (GameObject g in Game.instance.m_portalPrefabs)
            {
                Piece p = g != null ? g.GetComponent<Piece>() : null;
                if (p != null && p.m_enabled) { p.m_enabled = false; Hidden.Add(p); }
            }
        }

        // ---- Guilds' own windows -----------------------------------------------------------------------------------------------------------------------

        // The buttons that make, leave, edit or search a guild are gone while the mode is on (Guilds 1.1.14, assets/GuildManagementUI.cs,
        // GuildManagementUIRow.cs, NoGuildUI.cs). Only what is shown: the server keeps the two guilds whatever is pressed.
        internal static int PatchWindows(Harmony harmony)
        {
            if (Kit.Headless || !Chainloader.PluginInfos.TryGetValue(GuildColours.GuildsGuid, out BepInEx.PluginInfo info) || info.Instance == null) return 0;
            Assembly asm = info.Instance.GetType().Assembly;
            int n = 0;
            void P(string type, string method, string mine, bool before)
            {
                try
                {
                    MethodInfo m = AccessTools.Method(asm.GetType("Guilds." + type), method);
                    if (m == null) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: Guilds' {type}.{method} was not found: a button may stay in its window."); return; }
                    var h = new HarmonyMethod(AccessTools.Method(typeof(SidesClient), mine));
                    harmony.Patch(m, before ? h : null, before ? null : h);
                    n++;
                }
                catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: Guilds' {type}.{method} could not be changed: {ex.Message}"); }
            }
            P("GuildManagementUI", "UpdateRows", nameof(ManagementShown), false);
            P("GuildManagementUI", "ButtonLeaveGuildClicked", nameof(NotNow), true);
            P("GuildManagementUI", "ButtonEditGuildClicked", nameof(NotNow), true);
            P("GuildManagementUIRow", "Setup", nameof(RowShown), false);
            P("NoGuildUI", "OnEnable", nameof(NoGuildShown), false);
            return n;
        }

        private static bool NotNow() => !News.On;

        private static readonly HashSet<int> TakenAway = new HashSet<int>();

        private static void Show(object window, string field, bool wantHidden)
        {
            if (!(AccessTools.Field(window.GetType(), field)?.GetValue(window) is Component c) || c == null) return;
            if (wantHidden) { c.gameObject.SetActive(false); TakenAway.Add(c.GetInstanceID()); }
            else if (TakenAway.Remove(c.GetInstanceID())) c.gameObject.SetActive(true);      // only what this mod hid comes back
        }

        private static void ManagementShown(object __instance)
        {
            foreach (string b in new[] { "leaveGuildButton", "editGuildButton", "applicationsButton" }) Show(__instance, b, News.On);
        }

        private static void RowShown(object __instance)
        {
            Show(__instance, "removeMemberButton", News.On);
            if (News.On && AccessTools.Field(__instance.GetType(), "rankDropdown")?.GetValue(__instance) is Selectable s) s.interactable = false;
        }

        private static void NoGuildShown(object __instance)
        {
            foreach (string b in new[] { "panelButtonCreate", "panelButtonConnect" }) Show(__instance, b, News.On);
            if (News.On && AccessTools.Field(__instance.GetType(), "contentText")?.GetValue(__instance) is TMP_Text t) t.text = Localization.instance.Localize("$gmw_side_noguild");
        }
    }

    // "The name is coloured only on the plate over the head", Lords & Ladies' way (LordsLadies/Reputation/Game/ReputationPatches.cs): EnemyHud asks a player
    // for the name in ShowHud and UpdateHuds only, so the colour is added only inside those two. Other mods ask the same method for a player's plain name.
    [HarmonyPatch]
    internal static class SidePlateScope
    {
        internal static int Depth;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(EnemyHud), "ShowHud");
            yield return AccessTools.Method(typeof(EnemyHud), "UpdateHuds");
        }

        private static void Prefix() => Depth++;
        private static void Finalizer() => Depth = Depth > 0 ? Depth - 1 : 0;        // runs even when the method throws
    }

    [HarmonyPatch(typeof(Player), nameof(Player.GetHoverName))]
    internal static class SidePlate
    {
        private static void Postfix(Player __instance, ref string __result)
        {
            if (SidePlateScope.Depth == 0 || string.IsNullOrEmpty(__result)) return;
            try
            {
                string hex = SidesClient.ColourFor(__instance);
                if (string.IsNullOrEmpty(hex)) return;
                int line = __result.IndexOf('\n');                                   // a title another mod put under the name keeps its own colour
                __result = line < 0 ? SidesClient.Coloured(__result, hex) : SidesClient.Coloured(__result.Substring(0, line), hex) + __result.Substring(line);
            }
            catch (Exception) { }
        }
    }

    // Without a bed the game wakes a player at the start stones: Game.FindSpawnPoint asks ZoneSystem.GetLocationIcon for them last of all, after the
    // logout place and the bed (Game.cs:534-598). In two-sides mode that one question is answered with the home of the player's side.
    [HarmonyPatch]
    internal static class SideHome
    {
        private static bool _asking;

        [HarmonyPatch(typeof(Game), "FindSpawnPoint")]
        [HarmonyPrefix]
        private static void Before() => _asking = true;

        [HarmonyPatch(typeof(Game), "FindSpawnPoint")]
        [HarmonyFinalizer]
        private static void After() => _asking = false;

        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.GetLocationIcon))]
        [HarmonyPostfix]
        private static void Icon(string name, ref Vector3 pos, ref bool __result)
        {
            if (!_asking || Game.instance == null || name != Game.instance.m_StartLocation) return;
            try { if (SidesClient.TryHome(out Vector3 home)) { pos = home; __result = true; } }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: the home could not be found, the start stones are used: {ex.Message}"); }
        }
    }
}
