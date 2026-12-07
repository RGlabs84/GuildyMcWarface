using System;
using HarmonyLib;
using UnityEngine;

namespace GuildyMcWarface
{
    // DESIGN.md B19 (answer 13, "use the designer from ShipWright"): a guildless builder or holder designs their cloth in a
    // painter like Sailwright's, and the design is saved on the piece (Kit.DesignKey) like the colour of B16.
    //
    // How it opens (no key binding: every setting of the kit is the server's, B13):
    //   - the standard, both tents and the pennant line answer nothing else, so they answer Use ("[E] Paint cloth");
    //   - the bedroll and the supply cache answer Use with vanilla's Bed and Container, untouched, so the painter is on
    //     Shift + Use there (the game's own alt-use, as a tame animal's rename): Bed and Container ignore alt-use.
    // Who may paint: the piece's builder (Piece.GetCreator), an admin, or (0.2.0, the capture rule) the HOLDER of the outpost the
    // piece belongs to; and only a player with no guild (with Guilds installed, a guild member's cloth takes the guild's colour).
    // The holder is the player whose id the capture rule's server wrote on the standard (Kit.HolderPlayerKey): the standard
    // itself, and the cloth pieces that follow it (OutpostColours.StandardOf). Checked twice, as Sailwright does: the painter
    // does not open for others, and the ZDO's owner checks the requester again before writing (an RPC to the owner; ownership
    // is never taken), with the same rule. Griefing protection, not anti-cheat: a modified client can write any ZDO it owns. The
    // guild check runs on the requester's game only (whether Guilds answers for another player on a server is not verified,
    // DESIGN A-7).
    //
    // A standard the SERVER authored has no builder (Piece.GetCreator is 0, its ZDO has no creator key). Id 0 must therefore
    // never count as anybody: MayPaint refuses it before it compares, so a requester whose id could not be worked out is not
    // taken for the "builder" of such a piece, nor for the holder of an outpost nobody holds.
    //
    // The player's last applied design is their own, kept in the character (Player.m_customData, so it travels with them):
    // the next cloth piece they build is stamped with it (StampOnBuilt) and the placement ghost shows it (TryOwnDesign).
    public static class ClothPainter
    {
        public const string RpcName = "GuildyMcWarface_PaintCloth";
        public const string OwnDesignKey = "GuildyMcWarface_ClothDesign";

        private static GameObject _host;
        private static float _guildAt = -1f;
        private static bool _inGuild;

        public static bool Enabled => Configuration.painterEnabled == null || Configuration.painterEnabled.Value;

        /// <summary>Called from the plugin's Awake, after the settings and the words are loaded.</summary>
        public static void Init()
        {
            try
            {
                if (Kit.Headless)
                {
                    Plugin.Log.LogInfo("GuildyMcWarface: cloth painter: no graphics device, so no window here; paint requests for pieces this game owns are still checked.");
                    return;
                }
                if (_host != null) return;
                _host = new GameObject("GuildyMcWarface_Painter");
                UnityEngine.Object.DontDestroyOnLoad(_host);
                _host.AddComponent<PainterHost>();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: the cloth painter could not start (pieces keep their colours; nobody can paint this session): {ex.Message}");
            }
        }

        /// <summary>Called once per tinted prefab while the kit registers it (the clone is inside the inactive holder).</summary>
        public static void OnPrefab(PieceDef def, GameObject clone)
        {
            try
            {
                bool answersUse = clone.GetComponent<Interactable>() != null || clone.GetComponent<Hoverable>() != null;
                if (!answersUse) { clone.AddComponent<ClothPaintable>(); return; }
                clone.AddComponent<ClothPaintMark>();
                if (clone.GetComponent<Bed>() == null && clone.GetComponent<Container>() == null)
                    Plugin.Log.LogWarning($"GuildyMcWarface: {def.Prefab} already answers Use with a component the painter does not know: its cloth can be painted by nobody.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: {def.Prefab} gets no cloth painter (it keeps its colour): {ex.Message}");
            }
        }

        // ── the player's own design ─────────────────────────────────────────

        /// <summary>The local player has just built this piece and no guild colour was written on it: write their own design, if they have one.</summary>
        public static bool StampOnBuilt(ZDO zdo)
        {
            try
            {
                if (zdo == null || !Enabled || LocalInGuild()) return false;
                string own = OwnText();
                if (own.Length == 0) return false;
                zdo.Set(Kit.DesignKey, own);
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: could not stamp the builder's own design on a new piece (it shows the default): {ex.Message}");
                return false;
            }
        }

        /// <summary>The local player's own design, for the placement ghost.</summary>
        public static bool TryOwnDesign(out ClothDesign design)
        {
            design = null;
            try { return Enabled && !LocalInGuild() && ClothDesign.TryParseDesign(OwnText(), out design); }
            catch { design = null; return false; }
        }

        /// <summary>The local player's own design string, "" for none.</summary>
        public static string OwnText()
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.m_customData == null) return "";
            return p.m_customData.TryGetValue(OwnDesignKey, out string s) ? ClothDesign.Normalise(s) : "";
        }

        /// <summary>Remembers a design as the local player's own ("" forgets it). Saved with the character.</summary>
        public static void SetOwn(string design)
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.m_customData == null) return;
            string clean = ClothDesign.Normalise(design);
            if (clean.Length == 0) p.m_customData.Remove(OwnDesignKey);
            else p.m_customData[OwnDesignKey] = clean;
        }

        // ── who may paint ───────────────────────────────────────────────────

        /// <summary>The local player is in a guild (Guilds installed). Asked at most every two seconds: hover text asks every frame.</summary>
        public static bool LocalInGuild()
        {
            if (!GuildColours.Installed) return false;
            if (_guildAt >= 0f && Time.unscaledTime - _guildAt < 2f) return _inGuild;
            _guildAt = Time.unscaledTime;
            _inGuild = GuildColours.TryOwn(out int id, out _, out _) && id != 0;
            return _inGuild;
        }

        public static long Creator(Component piece)
        {
            Piece p = piece != null ? piece.GetComponent<Piece>() : null;
            return p != null ? p.GetCreator() : 0L;
        }

        public static bool MayPaint(Component piece, long playerId, bool admin)
        {
            if (piece == null) return false;
            if (admin) return true;
            if (playerId == 0L) return false;                 // 0 is "nobody": a server-authored piece has creator 0, an unheld outpost has holder 0
            // An outpost's own STANDARD is its holder's alone: a founder whose standard became an outpost's keeps no right to
            // repaint it once the holder is somebody else (an admin's terr_holder changes the holder without replacing the
            // standard). The cloth round it keeps the builder rule: those pieces are still the builder's own.
            OutpostStandard self = piece.GetComponent<OutpostStandard>();
            if (self != null && self.Facts.IsOutpost) return self.Facts.HolderPlayer == playerId;
            return Creator(piece) == playerId || HoldsOutpostOf(piece, playerId);
        }

        /// <summary>The piece is part of an outpost the capture rule's server manages (it is that outpost's standard, or follows one),
        /// and <paramref name="playerId"/> is that standard's holder as the SERVER wrote it. False everywhere the capture rule is
        /// not in play: a standard with no outpost id behaves as it did in 0.1.0.</summary>
        public static bool HoldsOutpostOf(Component piece, long playerId)
        {
            if (playerId == 0L) return false;
            OutpostStandard standard = OutpostColours.StandardOf(piece);
            if (standard == null) return false;
            OutpostFacts facts = standard.Facts;
            return facts.IsOutpost && facts.HolderPlayer == playerId;
        }

        /// <summary>Why the local player may not paint this piece (a message token), or null when they may.</summary>
        public static string LocalRefusal(Component piece)
        {
            Player p = Player.m_localPlayer;
            if (p == null || ZNet.instance == null || piece == null) return "$gmw_paint_msg_not_allowed";
            if (!Enabled) return "$gmw_paint_msg_off";
            if (LocalInGuild()) return "$gmw_paint_msg_guild";
            if (!MayPaint(piece, p.GetPlayerID(), ZNet.instance.LocalPlayerIsAdminOrHost()))
            {
                // an outpost's piece names the holder too; every other piece says what it said in 0.1.0
                OutpostStandard standard = OutpostColours.StandardOf(piece);
                return standard != null && standard.Facts.IsOutpost ? "$gmw_paint_msg_not_holder" : "$gmw_paint_msg_not_allowed";
            }
            return null;
        }

        // ── a holder's own design goes up by itself (called by OutpostStandard) ──

        /// <summary>Whether the local player's own design should be put on this standard now: they hold its outpost (the server's word),
        /// it wears no design yet, they have an own design saved, they are not in a guild and the painter is on. Pure, so the
        /// server's self-test can run it.</summary>
        public static bool WantsAutoDesign(OutpostFacts facts, long localPlayerId, string storedDesign, string ownDesign, bool painterOn, bool inGuild) =>
            painterOn && !inGuild && localPlayerId != 0L && facts.IsOutpost && facts.HolderPlayer == localPlayerId
            && string.IsNullOrEmpty(storedDesign) && !string.IsNullOrEmpty(ownDesign);

        public static bool LocalMayPaint(Component piece) => LocalRefusal(piece) == null;

        /// <summary>The Use (or Shift + Use) on a piece: opens the painter, or says why not.</summary>
        public static void TryOpen(Component piece, Humanoid user)
        {
            try
            {
                Player p = Player.m_localPlayer;
                if (p == null || user != p || Kit.Headless || PainterPanel.IsOpen) return;
                string refusal = LocalRefusal(piece);
                if (refusal != null) { p.Message(MessageHud.MessageType.Center, refusal); return; }
                ClothTint tint = piece.GetComponent<ClothTint>();
                if (tint == null || tint.View == null) return;
                PainterPanel.Open(tint);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: the cloth painter did not open: {ex.Message}");
            }
        }

        // ── the wire: the requester asks, the ZDO's owner checks and writes ──

        /// <summary>Called by the painter. Writes directly when this game owns the piece, otherwise asks the owner.</summary>
        public static void Request(ClothTint tint, string design)
        {
            ZNetView nview = tint != null ? tint.View : null;
            if (nview == null) return;
            string clean = ClothDesign.Normalise(design);
            if (nview.IsOwner()) OnRequest(tint, nview, ZDOMan.GetSessionID(), clean);
            else nview.InvokeRPC(RpcName, clean);
        }

        internal static void OnRequest(Component piece, ZNetView nview, long sender, string design)
        {
            try
            {
                if (nview == null || !nview.IsValid() || !nview.IsOwner()) return;
                if (!Enabled) { Plugin.Log.LogInfo($"GuildyMcWarface: a paint request for {piece.name} was refused: the painter is switched off."); return; }
                if (!Identify(sender, out long playerId, out bool admin))
                {
                    Plugin.Log.LogInfo($"GuildyMcWarface: a paint request for {piece.name} from an unknown peer ({sender}) was ignored.");
                    return;
                }
                WriteDesign(piece, nview, playerId, admin, design);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: a paint request could not be handled (the piece keeps its cloth): {ex.Message}");
            }
        }

        /// <summary>The owner's half once the requester is known: the rule (builder, holder of the outpost, or admin), then the write.
        /// Split from <see cref="OnRequest"/> so the server's self-test can drive it with a made-up requester. True when the
        /// piece now carries the design asked for.</summary>
        internal static bool WriteDesign(Component piece, ZNetView nview, long playerId, bool admin, string design)
        {
            if (!MayPaint(piece, playerId, admin))
            {
                Plugin.Log.LogInfo($"GuildyMcWarface: a paint request for {piece.name} from player {playerId} was refused: not its builder, not the holder of its outpost, not an admin.");
                return false;
            }
            string clean = ClothDesign.Normalise(design);
            ZDO zdo = nview.GetZDO();
            if (zdo.GetString(Kit.DesignKey, "") == clean) return true;
            zdo.Set(Kit.DesignKey, clean);
            Plugin.Log.LogInfo($"GuildyMcWarface: {Utils.GetPrefabName(piece.gameObject)} painted by player {playerId}{(admin ? " (admin)" : "")}: {(clean.Length > 0 ? clean : "design taken off")}.");
            return true;
        }

        /// <summary>Who sent a request: their character's player id, and whether the admin list holds them (Sailwright's SailNet.Identify).</summary>
        private static bool Identify(long sender, out long playerId, out bool admin)
        {
            playerId = 0L; admin = false;
            if (ZNet.instance == null) return false;

            if (sender == ZDOMan.GetSessionID() && Player.m_localPlayer != null)
            {
                playerId = Player.m_localPlayer.GetPlayerID();
                admin = ZNet.instance.LocalPlayerIsAdminOrHost();
                return true;
            }

            foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList())
            {
                if (info.m_characterID.UserID != sender) continue;
                ZDO character = ZDOMan.instance.GetZDO(info.m_characterID);
                if (character != null) playerId = character.GetLong(ZDOVars.s_playerID, 0L);
                if (playerId == 0L)
                {
                    // the live instance: the requester stands at this piece, so it is loaded here
                    foreach (Player p in Player.GetAllPlayers())
                    {
                        ZNetView pv = p.GetComponent<ZNetView>();
                        if (pv != null && pv.IsValid() && pv.GetZDO().GetOwner() == sender) { playerId = p.GetPlayerID(); break; }
                    }
                }
                admin = ZNet.instance.PlayerIsAdmin(info.m_userInfo.m_id);
                return playerId != 0L || admin;
            }
            return false;
        }

        internal static string AltUseKeys() =>
            ZInput.IsNonClassicFunctionality() && ZInput.IsGamepadActive() ? "$KEY_AltKeys + $KEY_Use" : "$KEY_AltPlace + $KEY_Use";
    }

    /// <summary>On every paintable piece: the paint RPC, answered by whoever owns the piece's ZDO. Alone on the bedroll and
    /// the supply cache, where Bed and Container answer Use and the painter is on Shift + Use (PainterPatches).</summary>
    public class ClothPaintMark : MonoBehaviour
    {
        protected ZNetView _nview;

        // Start, not Awake, as Sailwright does: by Start the ZNetView says whether this is a real piece or the placement
        // ghost, and any peer may become the owner later and must already be able to answer.
        protected virtual void Start()
        {
            _nview = GetComponent<ZNetView>();
            if (_nview == null || !_nview.IsValid()) return;
            try { _nview.Register<string>(ClothPainter.RpcName, (sender, design) => ClothPainter.OnRequest(this, _nview, sender, design)); }
            catch (ArgumentException) { /* already registered on this view */ }
        }
    }

    /// <summary>The standard, the tents and the pennant line answer nothing else, so Use opens the painter on them.</summary>
    public class ClothPaintable : ClothPaintMark, Hoverable, Interactable
    {
        public string GetHoverText()
        {
            try
            {
                Piece piece = GetComponent<Piece>();
                string text = piece != null ? piece.m_name : "";
                const string hint = "\n[<color=yellow><b>$KEY_Use</b></color>] $gmw_paint_hover";
                bool mayPaint = _nview != null && _nview.IsValid() && ClothPainter.LocalMayPaint(this);
                Localization loc = Localization.instance;

                // The capture rule's standard says whose it is (0.2.0): lines under the name, before the key hint, localized on
                // their own so a holder's name is never scanned for tokens. Every other piece, and a standard that is not an
                // outpost's, takes the one-piece path below: the same text as in 0.1.0.
                OutpostStandard standard = GetComponent<OutpostStandard>();
                string lines = standard != null ? standard.HoverLines() : "";
                if (lines.Length > 0 && loc != null)
                    return loc.Localize(text) + lines + (mayPaint ? loc.Localize(hint) : "");

                if (mayPaint) text += hint;
                return loc != null ? loc.Localize(text) : text;
            }
            catch { return ""; }
        }

        public string GetHoverName()
        {
            Piece piece = GetComponent<Piece>();
            return piece != null ? piece.m_name : "";
        }

        public float GetHoverOffset() => 0f;      // vanilla's own default: the usual interact distance

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || _nview == null || !_nview.IsValid()) return false;
            ClothPainter.TryOpen(this, user);
            return false;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }

    /// <summary>Calls the painter's per-frame work and its window. Only on a game with a graphics device.</summary>
    public class PainterHost : MonoBehaviour
    {
        private void Update()
        {
            try { PainterPanel.Tick(); }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: painter: {ex.Message}"); PainterPanel.Close(); }
        }

        private void OnGUI() => PainterPanel.OnGUI();
    }

    [HarmonyPatch]
    public static class PainterPatches
    {
        // ── Shift + Use on the bedroll and the supply cache (their Use is vanilla's, untouched) ──

        [HarmonyPatch(typeof(Bed), nameof(Bed.Interact))]
        [HarmonyPrefix]
        public static bool Bed_Interact_Prefix(Bed __instance, Humanoid human, bool repeat, bool alt, ref bool __result)
        {
            if (!alt || repeat || __instance == null) return true;
            ClothPaintMark mark = __instance.GetComponent<ClothPaintMark>();
            if (mark == null) return true;
            if (!ClothPainter.LocalMayPaint(mark)) return true;      // not theirs to paint: Shift + Use stays what vanilla makes of it
            ClothPainter.TryOpen(mark, human);
            __result = false;
            return false;
        }

        [HarmonyPatch(typeof(Container), nameof(Container.Interact))]
        [HarmonyPrefix]
        public static bool Container_Interact_Prefix(Container __instance, Humanoid character, bool hold, bool alt, ref bool __result)
        {
            if (!alt || hold || __instance == null) return true;
            ClothPaintMark mark = __instance.GetComponent<ClothPaintMark>();
            if (mark == null) return true;
            if (!ClothPainter.LocalMayPaint(mark)) return true;      // not theirs to paint: Shift + Use stays what vanilla makes of it
            ClothPainter.TryOpen(mark, character);
            __result = false;
            return false;
        }

        [HarmonyPatch(typeof(Bed), nameof(Bed.GetHoverText))]
        [HarmonyPostfix]
        public static void Bed_GetHoverText_Postfix(Bed __instance, ref string __result) => AddAltHint(__instance, ref __result);

        [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
        [HarmonyPostfix]
        public static void Container_GetHoverText_Postfix(Container __instance, ref string __result) => AddAltHint(__instance, ref __result);

        private static void AddAltHint(Component c, ref string text)
        {
            try
            {
                if (c == null || c.GetComponent<ClothPaintMark>() == null || Localization.instance == null) return;
                if (!ClothPainter.LocalMayPaint(c)) return;
                text += Localization.instance.Localize($"\n[<color=yellow><b>{ClothPainter.AltUseKeys()}</b></color>] $gmw_paint_hover");
            }
            catch { }
        }

        // ── while the painter is open the game takes no input (Sailwright's InputGate, menus schema v2 rule 8a) ──

        // Player.TakeInput gates attacks, hotbar, interaction and camera look; PlayerController's gates movement.
        [HarmonyPatch(typeof(Player), "TakeInput")]
        [HarmonyPostfix]
        public static void Player_TakeInput_Postfix(ref bool __result) => __result &= !PainterPanel.IsOpen;

        [HarmonyPatch(typeof(PlayerController), "TakeInput")]
        [HarmonyPostfix]
        public static void PlayerController_TakeInput_Postfix(ref bool __result) => __result &= !PainterPanel.IsOpen;

        // Vanilla relocks the cursor every frame unless one of its own windows is up: skipped while the painter is open.
        [HarmonyPatch(typeof(GameCamera), nameof(GameCamera.UpdateMouseCapture))]
        [HarmonyPrefix]
        public static bool GameCamera_UpdateMouseCapture_Prefix()
        {
            if (!PainterPanel.IsOpen) return true;
            PainterPanel.FreeCursor();
            return false;
        }

        [HarmonyPatch(typeof(GameCamera), nameof(GameCamera.UpdateMouseCapture))]
        [HarmonyPostfix]
        public static void GameCamera_UpdateMouseCapture_Postfix() => PainterPanel.FreeCursor();

        // GameCamera reads the wheel for zoom without asking TakeInput. IMGUI scroll views read Event.ScrollWheel, so the
        // painter still scrolls. The private Internal_ method, not the public wrapper the JIT may inline past a patch.
        [HarmonyPatch(typeof(ZInput), "Internal_GetMouseScrollWheel")]
        [HarmonyPostfix]
        public static void ZInput_MouseScrollWheel_Postfix(ref float __result)
        {
            if (PainterPanel.IsOpen) __result = 0f;
        }

        // Esc closes the painter; the pause menu must not open on the same press.
        [HarmonyPatch(typeof(Menu), nameof(Menu.Show))]
        [HarmonyPrefix]
        public static bool Menu_Show_Prefix() => !PainterPanel.IsOpen && Time.frameCount != PainterPanel.ClosedByEscFrame;
    }
}
