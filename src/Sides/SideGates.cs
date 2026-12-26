using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GuildyMcWarface.Sides
{
    // THE TWO GATES: vanilla's own portal (portal_wood), its glow turned to the side's colour, with the portal's works taken out and ours put in. No new
    // art. It is no portal to the game (Game.PortalPrefabHash does not hold it), so nothing pairs it, renames it or lists it; and it has no Piece and no
    // WearNTear, so nobody can build, break or take it down. The SERVER puts it up, where two-sides.json says.
    //
    // The parts of portal_wood used here are in tools/probe/gmw-probe.txt ("PREFAB portal_wood"): TELEPORT (the trigger), _target_found_red (light,
    // particles, sound: switched on by TeleportWorld's EffectFade), New/small_portal (the frame, glowing through _EmissionColor), GuidePoint (the raven).
    internal static class SideGates
    {
        internal const string PrefabName = "GMW_SideGate";
        internal const string Donor = "portal_wood";
        internal const string SideKey = "GMW_side";              // int, the Side
        internal const string GroundKey = "GMW_ground";          // int, 1: the height was not in the file, stand on the ground as the player's game sees it

        internal static GameObject Clone { get; private set; }
        internal static int Hash { get; private set; }

        private static readonly Dictionary<Side, ZDO> Standing = new Dictionary<Side, ZDO>();
        private static ZDOMan _countedFor, _clearedFor;

        internal static void TryRegister()
        {
            try
            {
                ZNetScene zs = ZNetScene.instance;
                if (zs == null || zs.m_namedPrefabs == null) return;
                if (!Kit.IsAlive(Clone) && !Build(zs)) return;
                if (zs.m_namedPrefabs.TryGetValue(Hash, out GameObject there) && Kit.IsAlive(there))
                {
                    if (there != Clone) Plugin.Log.LogError($"GuildyMcWarface: two sides: something else is already called '{PrefabName}' here: no portals.");
                    return;
                }
                zs.m_namedPrefabs[Hash] = Clone;
                if (!zs.m_prefabs.Contains(Clone)) zs.m_prefabs.Add(Clone);
            }
            catch (Exception ex) { Plugin.Log.LogError($"GuildyMcWarface: two sides: the portal could not be made: {ex}"); }
        }

        private static bool Build(ZNetScene zs)
        {
            GameObject donor = zs.GetPrefab(Donor);
            if (!Kit.IsAlive(donor)) { Plugin.Log.LogError($"GuildyMcWarface: two sides: vanilla's '{Donor}' was not found: no portals."); return false; }
            GameObject go = UnityEngine.Object.Instantiate(donor, Kit.Shelf, false);       // straight into the inactive holder: nothing wakes (Kit.cs, trap 2)
            go.name = PrefabName;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (TeleportWorldTrigger t in go.GetComponentsInChildren<TeleportWorldTrigger>(true))
            {
                t.gameObject.AddComponent<SideGateTrigger>();
                UnityEngine.Object.DestroyImmediate(t);
            }
            foreach (GuidePoint g in go.GetComponentsInChildren<GuidePoint>(true)) UnityEngine.Object.DestroyImmediate(g.gameObject);
            Transform wreck = go.transform.Find("portal_destruction");
            if (wreck != null) UnityEngine.Object.DestroyImmediate(wreck.gameObject);
            foreach (EffectFade f in go.GetComponentsInChildren<EffectFade>(true)) UnityEngine.Object.DestroyImmediate(f);
            foreach (Type t in new[] { typeof(TeleportWorld), typeof(WearNTear), typeof(Piece) })
            {
                Component c = go.GetComponent(t);
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            }
            SideSignBoard.Build(zs, go);
            go.AddComponent<SideGate>();
            Clone = go;
            Hash = PrefabName.GetStableHashCode();
            return true;
        }

        // ---- the server puts them where the file says --------------------------------------------------------------------------------------------------

        /// <summary>One gate for each side that has a place in the setup, none for the other: a missing one is made, a wrong or double one goes.</summary>
        internal static void Keep(SideSetup setup)
        {
            if (Hash == 0 || setup == null) return;
            _clearedFor = null;
            if (_countedFor != ZDOMan.instance) { Standing.Clear(); Count(setup); _countedFor = ZDOMan.instance; }
            foreach (Side s in SideRules.Both)
            {
                Spot want = setup.Of(s).Gate;
                Standing.TryGetValue(s, out ZDO z);
                if (z != null && z.IsValid() && want != null && Fits(z, s, want)) continue;
                if (z != null && z.IsValid()) { Remove(z); Plugin.Log.LogInfo($"GuildyMcWarface: two sides: the portal of {SideRules.Key(s)} is taken away from {z.GetPosition()}."); }
                Standing.Remove(s);
                if (want == null) continue;
                Standing[s] = Make(s, want);
                Plugin.Log.LogInfo($"GuildyMcWarface: two sides: the portal of {SideRules.Key(s)} stands at {Standing[s].GetPosition()}.");
            }
        }

        /// <summary>Two-sides mode is off: whatever it put up before goes, once a world.</summary>
        internal static void Clear()
        {
            if (Hash == 0 || _clearedFor == ZDOMan.instance) return;
            _clearedFor = ZDOMan.instance;
            Forget();
            List<ZDO> left = AllInWorld();
            foreach (ZDO z in left) Remove(z);
            if (left.Count > 0) Plugin.Log.LogInfo($"GuildyMcWarface: two sides: the mode is off: {left.Count} portal(s) of it taken out of the world.");
        }

        internal static void Forget() { _countedFor = null; Standing.Clear(); }

        internal static List<ZDO> AllInWorld()
        {
            var all = new List<ZDO>();
            int i = 0;
            while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(PrefabName, all, ref i)) { }
            return all.Where(z => z != null && z.IsValid()).Distinct().ToList();
        }

        private static void Count(SideSetup setup)
        {
            foreach (ZDO z in AllInWorld())
            {
                int n = z.GetInt(SideKey);
                Side s = SideRules.IsSide(n) ? (Side)n : Side.None;
                if (s != Side.None && !Standing.ContainsKey(s) && setup.Of(s).Gate != null && Fits(z, s, setup.Of(s).Gate)) Standing[s] = z;
                else Remove(z);
            }
        }

        private static bool Fits(ZDO z, Side s, Spot want)
        {
            Vector3 p = z.GetPosition();
            return z.GetInt(SideKey) == (int)s && SideRules.Within(p.x, p.z, want.X, want.Z, 0.1f) && (z.GetInt(GroundKey) == 0) == want.HasY
                   && (!want.HasY || Mathf.Abs(p.y - want.Y) < 0.1f) && Quaternion.Angle(z.GetRotation(), Quaternion.Euler(0f, want.Yaw, 0f)) < 1f;
        }

        // The game writes these on the object's own ZDO when it makes one (ZNetView.Awake); a server that makes only the ZDO does it itself
        // (libs-Tools/PORTAL-ZDO-AND-DEATH-FACTS.md section 2).
        private static ZDO Make(Side s, Spot want)
        {
            ZDO z = ZDOMan.instance.CreateNewZDO(SidesServer.At(want, 0f), Hash);
            ZNetView v = Clone.GetComponent<ZNetView>();
            z.Persistent = true;
            z.Type = v.m_type;
            z.Distant = v.m_distant;
            z.SetPrefab(Hash);
            z.SetRotation(Quaternion.Euler(0f, want.Yaw, 0f));
            z.Set(SideKey, (int)s);
            z.Set(GroundKey, want.HasY ? 0 : 1);
            return z;
        }

        private static void Remove(ZDO z)
        {
            z.SetOwner(ZDOMan.GetSessionID());        // DestroyZDO does nothing to somebody else's (the same sheet)
            ZDOMan.instance.DestroyZDO(z);
        }
    }

    /// <summary>What a player's game shows of a gate, and the words under it.</summary>
    public class SideGate : MonoBehaviour, Hoverable
    {
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private ZNetView _nview;
        private string _shown;
        private float _next;
        private bool _grounded;
        private SideSignBoard _board;

        public Side Side
        {
            get
            {
                int n = _nview != null && _nview.IsValid() ? _nview.GetZDO().GetInt(SideGates.SideKey) : 0;
                return SideRules.IsSide(n) ? (Side)n : Side.None;
            }
        }

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            if (_nview == null || _nview.GetZDO() == null) enabled = false;
        }

        private void Update()
        {
            if (Kit.Headless || Time.time < _next) return;
            _next = Time.time + 0.5f;
            if (!_grounded) Ground();
            SideNews.One mine = SidesClient.News.Of(Side);
            string hex = mine != null && mine.Colour.Length > 0 ? mine.Colour : Side == Side.Red ? SideSetup.RedColour : SideSetup.BlueColour;
            if (hex != _shown) { Paint(gameObject, hex); _shown = hex; }
            if (_board == null) _board = GetComponentInChildren<SideSignBoard>(true);
            if (_board != null) _board.Show(Side, hex);
        }

        // The file gave no height: the ground here is what this game has loaded (a place in the world can be levelled after the map was worked out).
        // Only what is drawn moves; the server goes by the place in its file.
        private void Ground()
        {
            if (!_nview.IsValid() || _nview.GetZDO().GetInt(SideGates.GroundKey) == 0) { _grounded = true; return; }
            if (ZoneSystem.instance == null || !ZoneSystem.instance.GetGroundHeight(transform.position, out float y)) return;
            transform.position = new Vector3(transform.position.x, y, transform.position.z);
            _grounded = true;
        }

        /// <summary>
        /// The whole portal in one colour. Read out of the game's own prefab (bundle c4210710, 2026-12-26), because each part keeps its orange somewhere else:
        ///   the ring's flames  "blue flames", material portal_flame, shader "Custom/Gradient Mapped Particle (Unlit)": a grey flame painted between the two
        ///                      colour gradients of the particle system's CUSTOM DATA (red, and red to orange). The start colour only multiplies that, so
        ///                      it stays white. The blue ground torch is the same flame with blue gradients: no other material is needed.
        ///   the swirl's trails "Particle System": start colour, and the trail's own "colour over trail" (cream to orange).
        ///   the sparks         "suck particles": start colour. The dark of the doorway ("Black_suck") stays dark.
        ///   the frame          _EmissionColor.  the light: its colour.
        /// </summary>
        internal static void Paint(GameObject go, string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out Color c)) return;
            Color.RGBToHSV(c, out float hue, out float sat, out _);
            Color pure = Color.HSVToRGB(hue, sat < 0.15f ? sat : 1f, 1f), deep = Color.HSVToRGB(hue, sat < 0.15f ? sat : Mathf.Max(sat, 0.85f), 1f);     // a grey side stays grey
            var core = new Color(pure.r * pure.r, pure.g * pure.g, pure.b * pure.b) * 1.5f;            // squared: the side's own hue without its paler neighbours
            foreach (ParticleSystem p in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (p.name == "Black_suck") continue;
                ParticleSystem.MainModule main = p.main;
                ParticleSystem.CustomDataModule data = p.customData;
                if (data.enabled && data.GetMode(ParticleSystemCustomData.Custom1) == ParticleSystemCustomDataMode.Color)
                {
                    main.startColor = Color.white;
                    data.SetColor(ParticleSystemCustomData.Custom1, new ParticleSystem.MinMaxGradient(Two(Color.Lerp(pure, Color.white, 0.25f), pure, null)));
                    data.SetColor(ParticleSystemCustomData.Custom2, new ParticleSystem.MinMaxGradient(Two(core, pure, null)));
                }
                else main.startColor = new ParticleSystem.MinMaxGradient(pure, Color.Lerp(pure, Color.white, 0.35f));
                ParticleSystem.TrailModule trail = p.trails;
                if (trail.enabled) trail.colorOverTrail = new ParticleSystem.MinMaxGradient(Two(Color.Lerp(pure, Color.white, 0.45f), pure, trail.colorOverTrail.gradient?.alphaKeys));
            }
            foreach (Light l in go.GetComponentsInChildren<Light>(true)) l.color = l.name == SideSignBoard.LightName ? Color.Lerp(pure, Color.white, 0.6f) : deep;      // the sign's lamp is paler, to read by
            if (Kit.Headless) return;
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponentInParent<SideSignBoard>() != null) continue;
                foreach (Material m in r.materials) if (m != null && m.HasProperty(Emission)) m.SetColor(Emission, deep * 3f);       // vanilla's own glow reaches 5
            }
        }

        private static Gradient Two(Color from, Color to, GradientAlphaKey[] alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) }, alpha != null && alpha.Length > 0 ? alpha : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        public string GetHoverName()
        {
            SideNews.One mine = SidesClient.News.Of(Side);
            return Localization.instance.Localize("$gmw_side_name", mine != null ? mine.Name : "?");
        }

        public string GetHoverText() => SidesClient.GateText(Side);

        public float GetHoverOffset() => 0f;
    }

    /// <summary>In the place of vanilla's TeleportWorldTrigger: this game's own player walked in, so the server is asked.</summary>
    public class SideGateTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            Player p = other != null ? other.GetComponent<Player>() : null;
            SideGate gate = GetComponentInParent<SideGate>();
            if (p != null && p == Player.m_localPlayer && gate != null) SidesClient.AskAt(gate.Side);
        }
    }

    [HarmonyPatch]
    public static class SideGatesPatches
    {
        [HarmonyPatch(typeof(ZNetScene), "Awake")]
        [HarmonyPostfix]
        public static void ZNetScene_Awake_Postfix() { SideGates.Forget(); SideGates.TryRegister(); }
    }
}
