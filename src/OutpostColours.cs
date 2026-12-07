using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GuildyMcWarface
{
    // DESIGN.md B16.1: a piece standing in a held outpost shows the holder's colour, and changes with it, as the standard does.
    //
    // The capture rule that decides who holds an outpost is TerroritySmellatory's (part A) and is not linked to this mod (B4).
    // In the kit's own terms an outpost is the ground within OutpostRadius metres (flat, height ignored) of a standing
    // OP_Standard, and its colour is what that standard itself shows: its own stored design or tint, else the server's
    // default. The capture rule recolours an outpost by rewriting OP_tint on the standard's ZDO, or by replacing the
    // standard; either way every cloth piece in the outpost follows within about a second, on every game.
    //
    // Derived, never stored: nothing is written to the pieces' own ZDOs (so no ownership problems), and a piece keeps its
    // own colour for when the standard is gone.
    //
    // How it keeps up, without a world scan and without anything per frame:
    //   - every standard instance on this game is in a registry from its Awake (so it counts in the very frame Instantiate
    //     returns, which is all a server's self-test has) until its OnDestroy; a ZDO reset (ZNetScene.Destroy, RemoveObjects,
    //     Shutdown) takes it out of the count at once;
    //   - a piece asks for its outpost each time it resolves (ClothTint.Resolve: at its Start, when its own ZDO changes, and
    //     on ClothTint.RefreshAll, which every setting change triggers);
    //   - a standard re-resolves the pieces round it when it appears (Start), when it goes (OnDestroy), and when what it
    //     shows changes (it polls its own ZDO's DataRevision once a second, as ClothTint does).
    //   A piece that loads after its standard finds it in the registry; a standard that loads after its pieces repaints them.
    public static class OutpostColours
    {
        private static readonly List<OutpostStandard> Standing = new List<OutpostStandard>();
        private static bool _warned;

        /// <summary>The server's OutpostRadius in metres; 0 means the rule is off.</summary>
        public static float Radius => Configuration.outpostRadius != null ? Configuration.outpostRadius.Value : Configuration.DefaultOutpostRadius;

        /// <summary>Every standard instance on this game (the placement ghost included: <see cref="OutpostStandard.IsStanding"/> says which count).</summary>
        public static IReadOnlyList<OutpostStandard> Standards => Standing;

        /// <summary>Called once per tinted prefab while the kit registers it (the clone is inside the inactive holder).</summary>
        public static void OnPrefab(PieceDef def, GameObject clone)
        {
            if (def == null || !def.IsStandard || !Kit.IsAlive(clone)) return;
            if (clone.GetComponent<OutpostStandard>() == null) clone.AddComponent<OutpostStandard>();     // no Awake: the holder is inactive
        }

        /// <summary>The design this piece must show because of where it stands, if any. Checked before the piece's own.</summary>
        public static bool TryFor(ClothTint piece, out ClothDesign design) => TryFor(piece, Radius, out design);

        /// <summary>As <see cref="TryFor(ClothTint, out ClothDesign)"/> with a given radius (the self-test checks 0 with it).</summary>
        public static bool TryFor(ClothTint piece, float radius, out ClothDesign design)
        {
            design = null;
            try
            {
                if (radius <= 0f || Standing.Count == 0 || !Kit.IsAlive(piece)) return false;
                if (piece.GetComponent<OutpostStandard>() != null) return false;     // a standard never follows another: it shows its own
                if (piece.View == null) return false;                                // the placement ghost stands nowhere yet: it shows what it would have of its own
                OutpostStandard standard = Nearest(piece.transform.position, radius);
                if (standard == null) return false;
                design = standard.Shows();
                return design != null;
            }
            catch (Exception ex)
            {
                Warn(Kit.IsAlive(piece) ? piece.name : "a piece", ex);
                design = null;
                return false;
            }
        }

        /// <summary>The standing standard nearest to <paramref name="at"/> on the flat, within <paramref name="radius"/>; null if none.
        /// Two at exactly the same distance: the lower ZDO id wins, so every game picks the same one.</summary>
        public static OutpostStandard Nearest(Vector3 at, float radius)
        {
            OutpostStandard best = null;
            float bestSq = radius * radius;
            ZDOID bestId = default(ZDOID);
            for (int i = Standing.Count - 1; i >= 0; i--)
            {
                OutpostStandard s = Standing[i];
                if (!Kit.IsAlive(s)) { Standing.RemoveAt(i); continue; }      // destroyed without OnDestroy (should not happen)
                if (!s.IsStanding) continue;
                Vector3 p = s.transform.position;
                float dx = p.x - at.x, dz = p.z - at.z, sq = dx * dx + dz * dz;
                if (sq > bestSq) continue;
                ZDOID id = s.Id;
                if (best != null && sq == bestSq && id.CompareTo(bestId) >= 0) continue;
                best = s; bestSq = sq; bestId = id;
            }
            return best;
        }

        internal static void Add(OutpostStandard s)
        {
            if (!Standing.Contains(s)) Standing.Add(s);
        }

        internal static bool Remove(OutpostStandard s) => Standing.Remove(s);

        /// <summary>Re-resolves every tinted piece within <paramref name="radius"/> of <paramref name="centre"/> (flat). Each repaints only if what it must show changed.</summary>
        internal static void Refresh(Vector3 centre, float radius)
        {
            if (Kit.Headless || radius <= 0f) return;            // a dedicated server draws nothing; ClothTint.Resolve still answers there
            float sq = radius * radius;
            foreach (ClothTint t in new List<ClothTint>(ClothTint.Instances))
            {
                if (!Kit.IsAlive(t) || t.GetComponent<OutpostStandard>() != null) continue;
                Vector3 p = t.transform.position;
                float dx = p.x - centre.x, dz = p.z - centre.z;
                if (dx * dx + dz * dz <= sq) t.Apply();
            }
        }

        internal static void Warn(string what, Exception ex)
        {
            if (_warned) return;
            _warned = true;
            Plugin.Log.LogWarning($"GuildyMcWarface: could not work out the outpost colour round {what} (pieces show their own colour; further such warnings are not logged): {ex.Message}");
        }
    }

    /// <summary>On every OP_Standard instance: puts it in <see cref="OutpostColours"/>' registry and tells the pieces round it when it appears, changes or goes.</summary>
    public class OutpostStandard : MonoBehaviour
    {
        private ZNetView _nview;
        private ClothTint _tint;
        private bool _seen;                         // counted as standing at least once (the placement ghost never is)
        private uint _revision = uint.MaxValue;
        private string _shown;

        /// <summary>A real, placed standard with a live ZDO. False for the placement ghost, and from the moment its ZDO is reset.</summary>
        public bool IsStanding
        {
            get
            {
                if (_nview == null) _nview = GetComponent<ZNetView>();
                return _nview != null && _nview.IsValid();
            }
        }

        public ZDOID Id => IsStanding ? _nview.GetZDO().m_uid : default(ZDOID);

        /// <summary>What this standard shows, so what its outpost shows: its own stored design or colour, else the server's default.</summary>
        public ClothDesign Shows()
        {
            if (_tint == null) _tint = GetComponent<ClothTint>();
            ClothDesign own = _tint != null ? _tint.Own() : null;
            return own ?? ClothDesign.Default();
        }

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _tint = GetComponent<ClothTint>();
            OutpostColours.Add(this);
        }

        private void Start()
        {
            try
            {
                if (!IsStanding || Kit.Headless) return;     // the ghost, or a server: nothing to repaint
                _seen = true;
                _revision = _nview.GetZDO().DataRevision;
                _shown = Shows().CacheKey;
                OutpostColours.Refresh(transform.position, OutpostColours.Radius);
                InvokeRepeating(nameof(Poll), 1f, 1f);
            }
            catch (Exception ex) { OutpostColours.Warn(name, ex); }
        }

        private void Poll()
        {
            try
            {
                if (!IsStanding) return;
                uint revision = _nview.GetZDO().DataRevision;
                if (revision == _revision) return;
                _revision = revision;
                string key = Shows().CacheKey;
                if (key == _shown) return;
                _shown = key;
                OutpostColours.Refresh(transform.position, OutpostColours.Radius);
            }
            catch (Exception ex) { OutpostColours.Warn(name, ex); }
        }

        private void OnDestroy()
        {
            try
            {
                OutpostColours.Remove(this);
                // Not while the scene shuts down (ZNetScene.Shutdown disables it, then destroys every instance).
                if (!_seen || Kit.Headless || ZNetScene.instance == null || !ZNetScene.instance.enabled) return;
                OutpostColours.Refresh(transform.position, OutpostColours.Radius);
            }
            catch (Exception ex) { OutpostColours.Warn(name, ex); }
        }
    }

    // Nothing to patch: the standard's own component and ClothTint's existing hooks carry the rule. Kept in the plugin's
    // patch list so a later hook has its place.
    [HarmonyPatch]
    public static class OutpostColoursPatches { }
}
