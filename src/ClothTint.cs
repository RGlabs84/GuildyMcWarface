using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace GuildyMcWarface
{
    // Cloth colour (DESIGN.md B15, B16). OP_Canvas, OP_ClothTint and OP_Banner are undyed in their textures; each placed
    // piece shows ONE colour, saved on its ZDO (Kit.TintKey, RRGGBB), so every player sees the same.
    //
    // Not a material per piece: one tinted material per (kit material, colour), shared by every piece of that colour. And not
    // a MaterialPropertyBlock: the game's own MaterialMan (WearNTear.Highlight, 1.0.32) writes one block over every renderer
    // of a piece when the hammer hovers it and clears it afterwards, which would wipe a block-based tint.
    //
    // Where the colour comes from, today:
    //   - built by a player: the builder's guild colour at that moment (B16.2), written once by the builder's own game;
    //   - no guild, no colour, or GuildColours off: nothing is written and the server's DefaultClothColour shows (B16.3);
    //   - anything that later rewrites the key on the ZDO (TerroritySmellatory's capture rule, B16.1): repainted within a second.
    public class ClothTint : MonoBehaviour
    {
        private static readonly HashSet<string> TintedMaterials = new HashSet<string> { "OP_Canvas", "OP_ClothTint", "OP_Banner" };
        private static readonly List<ClothTint> All = new List<ClothTint>();

        private ZNetView _nview;
        private Renderer[] _renderers;
        private Material[] _originals;
        private uint _revision = uint.MaxValue;
        private ClothDesign _shown;

        /// <summary>Every tinted piece alive on this game, placement ghosts included.</summary>
        public static IReadOnlyList<ClothTint> Instances => All;

        /// <summary>This piece's ZNetView, or null for the placement ghost.</summary>
        public ZNetView View => NView != null && NView.IsValid() ? NView : null;

        // Found on first use, not only in Start: Resolve and Own then work from the moment Instantiate returns (ZNetView.Awake
        // has run by then). The server keeps instances that never reach Start (an empty server removes them on its next
        // update), and OutpostColours and the server self-test read pieces in that same frame.
        private ZNetView NView => _nview != null ? _nview : (_nview = GetComponent<ZNetView>());

        private void Start()        // Start, not Awake: by now ZNetView.Awake has run and says whether this is a real piece or the placement ghost
        {
            All.Add(this);
            _nview = GetComponent<ZNetView>();
            Apply();
            if (_nview != null && _nview.IsValid()) InvokeRepeating(nameof(Poll), 1f, 1f);
        }

        private void OnDestroy() => All.Remove(this);

        private void Poll()
        {
            if (_nview == null || !_nview.IsValid()) return;
            uint revision = _nview.GetZDO().DataRevision;
            if (revision == _revision) return;
            _revision = revision;
            Apply();
        }

        private void Collect()
        {
            if (_renderers != null) return;
            var rs = new List<Renderer>();
            var ms = new List<Material>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material m = r.sharedMaterial;
                if (m == null || !TintedMaterials.Contains(m.name)) continue;
                rs.Add(r);
                ms.Add(m);
            }
            _renderers = rs.ToArray();
            _originals = ms.ToArray();
        }

        /// <summary>Repaints the cloth if what it must show has changed. Safe to call at any time, from anywhere.</summary>
        public void Apply()
        {
            try
            {
                if (Kit.Headless) return;                 // a dedicated server draws nothing
                Collect();
                ClothDesign d = Resolve();
                if (d.Same(_shown)) return;
                for (int i = 0; i < _renderers.Length; i++)
                    if (_renderers[i] != null) _renderers[i].sharedMaterial = ClothMaterials.For(_originals[i], d);
                _shown = d;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: could not colour the cloth of {name} (it keeps the colour it had): {ex.Message}");
            }
        }

        /// <summary>What this piece shows now, in order: the outpost it stands in (B16.1), its own design, its own colour, the default.</summary>
        public ClothDesign Resolve()
        {
            if (_preview != null) return _preview;
            if (OutpostColours.TryFor(this, out ClothDesign d)) return d;
            if (NView != null && NView.IsValid())
            {
                ZDO zdo = NView.GetZDO();
                if (ClothDesign.TryParse(zdo.GetString(Kit.DesignKey, ""), out d)) return d;
                if (ClothDesign.TryParse(zdo.GetString(Kit.TintKey, ""), out d)) return d;
            }
            else
            {
                // the placement ghost: what the piece will be once built
                if (GuildColours.Enabled && GuildColours.TryOwn(out _, out _, out string own) && ClothDesign.TryParse(own, out d)) return d;
                if (ClothPainter.TryOwnDesign(out d)) return d;
            }
            return ClothDesign.Default();
        }

        private ClothDesign _preview;

        /// <summary>Shows a design on this piece on this game only, saving nothing (the painter's live preview). Null ends it.</summary>
        public void SetPreview(ClothDesign design)
        {
            _preview = design;
            _shown = null;
            Apply();
        }

        /// <summary>This piece's own stored design or colour, whatever stands around it; null when it has neither.</summary>
        public ClothDesign Own()
        {
            if (NView == null || !NView.IsValid()) return null;
            ZDO zdo = NView.GetZDO();
            if (ClothDesign.TryParse(zdo.GetString(Kit.DesignKey, ""), out ClothDesign d)) return d;
            return ClothDesign.TryParse(zdo.GetString(Kit.TintKey, ""), out d) ? d : null;
        }

        /// <summary>The local player has just built this piece: save their guild and its colour on it (B16.2), or their own design (B19).</summary>
        public void OnBuilt()
        {
            try
            {
                ZNetView nview = GetComponent<ZNetView>();
                if (nview == null || !nview.IsValid() || !nview.IsOwner()) return;
                ZDO zdo = nview.GetZDO();
                bool written = false;
                if (GuildColours.Enabled && GuildColours.TryOwn(out int id, out string guild, out string hex))
                {
                    zdo.Set(Kit.GuildIdKey, id);
                    zdo.Set(Kit.GuildNameKey, guild ?? "");
                    if (ClothDesign.TryParseColour(hex, out _)) { zdo.Set(Kit.TintKey, hex); written = true; }
                }
                if (!written) ClothPainter.StampOnBuilt(zdo);
                _nview = nview;
                Apply();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: could not save the builder's colour on {name} (it shows the default colour): {ex.Message}");
            }
        }

        public static void RefreshAll()
        {
            foreach (ClothTint t in All.ToArray())
                if (t != null) { t._shown = null; t.Apply(); }
        }

        public static bool TryParse(string hex, out Color32 colour) => ClothDesign.TryParseColour(hex, out colour);
    }
    [HarmonyPatch]
    public static class ClothTintPatches
    {
        // Player.PlacePiece calls SetCreator on the piece it has just instantiated, on the builder's own game.
        [HarmonyPatch(typeof(Piece), nameof(Piece.SetCreator))]
        [HarmonyPostfix]
        public static void Piece_SetCreator_Postfix(Piece __instance)
        {
            ClothTint tint = __instance != null ? __instance.GetComponent<ClothTint>() : null;
            if (tint != null) tint.OnBuilt();
        }
    }

    // Smoothbrain's Guilds, by reflection, the way TortalPortal\PortalAccess.cs reaches it: Guilds.API.GetOwnGuild(),
    // Guild.Name, Guild.General.id, and GuildGeneral.color (an HTML hex string written with ToHtmlStringRGBA, empty for a
    // guild that never set one; read from Guilds 1.1.14's DLL, see STATUS.md). No hard reference: without Guilds nobody
    // has a guild colour.
    public static class GuildColours
    {
        public const string GuildsGuid = "org.bepinex.plugins.guilds";

        private static bool _resolved;
        private static MethodInfo _getOwnGuild;
        private static FieldInfo _guildName, _guildGeneral, _generalId, _generalColor;

        public static bool Enabled => Configuration.guildColours == null || Configuration.guildColours.Value;
        public static bool Installed => Chainloader.PluginInfos.ContainsKey(GuildsGuid);

        /// <summary>The local player's guild and its colour as RRGGBB ("" when the guild has none).</summary>
        public static bool TryOwn(out int id, out string name, out string hex)
        {
            id = 0; name = null; hex = "";
            try
            {
                if (!Resolve()) return false;
                object guild = _getOwnGuild.Invoke(null, null);
                if (guild == null) return false;
                name = _guildName?.GetValue(guild) as string;
                object general = _guildGeneral.GetValue(guild);
                if (general == null) return false;
                id = (int)_generalId.GetValue(general);
                string raw = _generalColor?.GetValue(general) as string;
                if (ClothTint.TryParse(raw, out Color32 c)) hex = $"{c.r:X2}{c.g:X2}{c.b:X2}";
                return id != 0;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: could not read the player's guild from Guilds (non-fatal, the default cloth colour is used): {ex.Message}");
                return false;
            }
        }

        private static bool Resolve()
        {
            if (_resolved) return _getOwnGuild != null;
            if (!Chainloader.PluginInfos.TryGetValue(GuildsGuid, out var info) || info.Instance == null) return false;
            _resolved = true;

            Assembly asm = info.Instance.GetType().Assembly;
            Type api = asm.GetType("Guilds.API"), guild = asm.GetType("Guilds.Guild"), general = asm.GetType("Guilds.GuildGeneral");
            _getOwnGuild = api?.GetMethod("GetOwnGuild", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            _guildName = guild?.GetField("Name");
            _guildGeneral = guild?.GetField("General");
            _generalId = general?.GetField("id");
            _generalColor = general?.GetField("color");
            if (_getOwnGuild == null || _guildGeneral == null || _generalId == null)
            {
                Plugin.Log.LogWarning("GuildyMcWarface: Guilds is installed but its API is not the one this mod knows (Guilds.API.GetOwnGuild, Guild.General.id): cloth takes the default colour.");
                _getOwnGuild = null;
                return false;
            }
            if (_generalColor == null)
                Plugin.Log.LogWarning("GuildyMcWarface: this Guilds has no GuildGeneral.color: the builder's guild is saved on a piece, but cloth takes the default colour.");
            Plugin.Log.LogInfo($"GuildyMcWarface: Guilds {info.Metadata.Version} found: cloth takes the builder's guild colour.");
            return true;
        }
    }

    /// <summary>The palisade gate's two leaves. Vanilla's Door keeps the state on the ZDO (0 closed, 1 or -1 open away from the user); this turns the leaves to it.</summary>
    public class GateSwing : MonoBehaviour
    {
        private const float OpenAngle = 100f, Seconds = 0.5f;      // vanilla's door clips take 0.5 s (door_animator, read by tools/probe)

        private ZNetView _nview;
        private Transform _left, _right;
        private float _angle;
        private bool _ready;

        private void Ready()
        {
            if (_ready) return;
            _ready = true;
            _nview = GetComponent<ZNetView>();
            _left = transform.Find(Kit.ArtChild + "/model/LeafL");
            _right = transform.Find(Kit.ArtChild + "/model/LeafR");
            _angle = Target();          // a gate that is already open when it loads stands open, it does not swing
            Pose();
        }

        private float Target()
        {
            int state = _nview != null && _nview.IsValid() ? _nview.GetZDO().GetInt(ZDOVars.s_state) : 0;
            return state == 0 ? 0f : state > 0 ? OpenAngle : -OpenAngle;
        }

        private void Start() => Ready();

        private void Update() => Step(Time.deltaTime);

        /// <summary>Turns the leaves towards the Door's state for <paramref name="seconds"/>. Public so the self-test can step it without waiting for frames.</summary>
        public void Step(float seconds)
        {
            Ready();
            if (_left == null || _right == null) return;
            float target = Target();
            if (Mathf.Approximately(_angle, target)) return;
            _angle = Mathf.MoveTowards(_angle, target, OpenAngle / Seconds * seconds);
            Pose();
        }

        // The left leaf runs from its hinge towards +x, the right one towards -x: opposite turns swing both the same way.
        private void Pose()
        {
            if (_left != null) _left.localRotation = Quaternion.Euler(0f, -_angle, 0f);
            if (_right != null) _right.localRotation = Quaternion.Euler(0f, _angle, 0f);
        }
    }
}
