using System;
using System.Collections.Generic;
using System.Text;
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
    //
    // 0.2.0, the capture rule: with TerroritySmellatory 0.7.0 on the server, the SERVER authors a standard (a ZDO of its own,
    // no builder, no health key) at an outpost and after every capture, and writes the Kit.OutpostKey family on it. Nothing
    // here needs it to be built by a player: the registry counts a standard from its Awake, and what it shows is read from
    // its ZDO. The family is read here (OutpostFacts), never written.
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

        /// <summary>The standing standard whose look this piece wears: the piece itself when it is a standing standard, else the
        /// nearest standing standard within the radius, which is the one <see cref="ClothTint.Resolve"/> follows. Null when
        /// there is none (the rule is off, nothing stands near, or the piece is not tinted cloth or is a placement ghost).</summary>
        public static OutpostStandard StandardOf(Component piece)
        {
            try
            {
                if (!Kit.IsAlive(piece)) return null;
                OutpostStandard self = piece.GetComponent<OutpostStandard>();
                if (self != null) return self.IsStanding ? self : null;
                float radius = Radius;
                if (radius <= 0f || Standing.Count == 0) return null;
                ClothTint tint = piece.GetComponent<ClothTint>();
                if (tint == null || tint.View == null) return null;
                return Nearest(piece.transform.position, radius);
            }
            catch (Exception ex)
            {
                Warn(Kit.IsAlive(piece) ? piece.name : "a piece", ex);
                return null;
            }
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

    /// <summary>What the capture rule's server wrote on a standard's ZDO (Kit.OutpostKey and the four after it). Read only. A standard
    /// the capture rule knows nothing about reads as all zeroes, and <see cref="IsOutpost"/> is false: it then behaves as in 0.1.0.</summary>
    public readonly struct OutpostFacts
    {
        public readonly int Outpost;            // OP_outpost
        public readonly long HolderPlayer;      // OP_holderPlayer, 0 when a guild holds (or nobody)
        public readonly string HolderName;      // OP_holderName
        public readonly bool Shielded;          // OP_shield == 1
        public readonly int ShieldWhy;          // OP_shieldWhy

        public OutpostFacts(int outpost, long holderPlayer, string holderName, bool shielded, int shieldWhy)
        {
            Outpost = outpost; HolderPlayer = holderPlayer; HolderName = holderName ?? ""; Shielded = shielded; ShieldWhy = shieldWhy;
        }

        /// <summary>This standard is the capture point of an outpost the server manages. Everything else here means nothing without it.</summary>
        public bool IsOutpost => Outpost != 0;

        public static OutpostFacts Read(ZDO zdo)
        {
            if (zdo == null) return default(OutpostFacts);
            return new OutpostFacts(zdo.GetInt(Kit.OutpostKey, 0), zdo.GetLong(Kit.HolderPlayerKey, 0L), zdo.GetString(Kit.HolderNameKey, ""),
                zdo.GetInt(Kit.ShieldKey, 0) == 1, zdo.GetInt(Kit.ShieldWhyKey, 0));
        }
    }

    /// <summary>On every OP_Standard instance: puts it in <see cref="OutpostColours"/>' registry and tells the pieces round it when it appears, changes or goes.
    /// With the capture rule it also says whose the outpost is (hover) and puts its holder's own design up (AutoDesign).</summary>
    public class OutpostStandard : MonoBehaviour
    {
        private const int AutoDesignTries = 3;
        private const float AutoDesignEvery = 10f;

        private ZNetView _nview;
        private ClothTint _tint;
        private bool _seen;                         // counted as standing at least once (the placement ghost never is)
        private uint _revision = uint.MaxValue;
        private string _shown;
        private int _autoTries;
        private float _autoAt = -1000f;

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

        /// <summary>What the capture rule's server says about this standard right now; all zeroes when it says nothing.</summary>
        public OutpostFacts Facts => IsStanding ? OutpostFacts.Read(_nview.GetZDO()) : default(OutpostFacts);

        // ---- the hover lines (0.2.0) ----

        /// <summary>The lines this standard adds under its name, each led by a line break: who holds the outpost, and, while OP_shield
        /// is 1, why nothing can harm it. "" for a standard that is not an outpost's (hover exactly as in 0.1.0). <paramref name="say"/>
        /// turns a token and an optional word into text: the game's Localize in play, the English table in the self-test.</summary>
        public static string HoverLines(OutpostFacts facts, Func<string, string, string> say)
        {
            if (!facts.IsOutpost) return "";
            var text = new StringBuilder();
            string who = CleanName(facts.HolderName);
            if (who.Length > 0) text.Append('\n').Append(say("$gmw_outpost_held", who));
            if (facts.Shielded) text.Append('\n').Append(say(ShieldToken(facts.ShieldWhy), null));
            return text.ToString();
        }

        /// <summary>OP_shieldWhy as a token: 1 = taken recently, 2 = its holders are away, 3 = closed for now (0.4.0, a season's pass); anything else the server may add later says it generally.</summary>
        public static string ShieldToken(int why) =>
            why == 1 ? "$gmw_outpost_shield_taken" : why == 2 ? "$gmw_outpost_shield_away" : why == 3 ? "$gmw_outpost_shield_closed" : "$gmw_outpost_shield_generic";

        /// <summary>A holder's name as shown: the hover is rich text, so a name carrying angle brackets must not open a tag (or blow the line up).</summary>
        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var clean = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                if (c == '<' || c == '>' || char.IsControl(c)) continue;
                clean.Append(c);
                if (clean.Length >= 40) break;
            }
            return clean.ToString().Trim();
        }

        /// <summary>The hover lines for this standard in the player's language. The name is put in AFTER the words are translated
        /// (Localize(token, word)), so a name that looks like a token is never read as one.</summary>
        public string HoverLines()
        {
            Localization loc = Localization.instance;
            if (loc == null || !IsStanding) return "";
            return HoverLines(Facts, (token, word) => word == null ? loc.Localize(token) : loc.Localize(token, word));
        }

        // ---- a guildless holder's own design goes up by itself (0.2.0) ----

        // The painter's own path, run for the local player when they are the holder of a standard that wears no design: a
        // capture posts a fresh standard (the server's, no design), and the holder's own colours should fly from it without
        // their having to open the painter. It asks as any painter does (ClothPainter.Request): written directly when this
        // game owns the standard, else sent to its owner, which checks the holder rule again before writing. "Once": it stops
        // the moment the design is stored; if the owner has not taken it (a lost RPC, the owner not yet answering) it tries up
        // to AutoDesignTries times, AutoDesignEvery seconds apart, then leaves the standard alone for this load.
        private void AutoDesign()
        {
            try
            {
                if (_autoTries >= AutoDesignTries || Time.unscaledTime - _autoAt < AutoDesignEvery) return;
                Player me = Player.m_localPlayer;
                if (me == null || !IsStanding) return;
                ZDO zdo = _nview.GetZDO();
                OutpostFacts facts = OutpostFacts.Read(zdo);
                long mine = me.GetPlayerID();
                if (!facts.IsOutpost || facts.HolderPlayer == 0L || facts.HolderPlayer != mine) return;      // the cheap exits first: every standard polls every second
                string own = ClothPainter.OwnText();
                if (!ClothPainter.WantsAutoDesign(facts, mine, zdo.GetString(Kit.DesignKey, ""), own, ClothPainter.Enabled, ClothPainter.LocalInGuild())) return;
                if (_tint == null) _tint = GetComponent<ClothTint>();
                if (_tint == null || _tint.View == null) return;
                _autoTries++;
                _autoAt = Time.unscaledTime;
                Plugin.Log.LogInfo($"GuildyMcWarface: you hold the outpost this standard marks and it wears no design: putting your own design on it (try {_autoTries} of {AutoDesignTries}).");
                ClothPainter.Request(_tint, own);
            }
            catch (Exception ex) { OutpostColours.Warn(name, ex); }
        }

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
                AutoDesign();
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

    // 0.2.0: an outpost's standard gives nothing back when it falls. The capture rule's server posts a standard for free after
    // every capture, and vanilla drops a third of a piece's cost (at least one of each item, the trophy included) for a piece
    // no player placed (Piece.DropResources: `if (!IsPlacedByPlayer()) dropCount = Max(1, dropCount / 3)`): two sides trading an
    // outpost back and forth would print iron and trophies. A founder's own standard is spent the same way once the server
    // has made it an outpost's (OP_outpost set): the founding cost is the price of the ground, not loot for whoever breaks it.
    // A standard no capture rule manages (no OP_outpost, built by a player) drops exactly what it did in 0.1.0.
    // A prefix's bool means "run the original": true for everything that is not such a standard.
    [HarmonyPatch]
    public static class OutpostColoursPatches
    {
        [HarmonyPatch(typeof(Piece), nameof(Piece.DropResources))]
        [HarmonyPrefix]
        private static bool DropResourcesPrefix(Piece __instance)
        {
            try
            {
                if (__instance == null) return true;
                OutpostStandard standard = __instance.GetComponent<OutpostStandard>();
                if (standard == null) return true;
                return !SpendsItsCost(standard.Facts, __instance.GetCreator());
            }
            catch (Exception ex)
            {
                OutpostColours.Warn("a standard's drop", ex);
                return true;
            }
        }

        /// <summary>A standard that drops nothing when it falls: an outpost's (the server manages it), or one no player built.</summary>
        public static bool SpendsItsCost(OutpostFacts facts, long creator) => facts.IsOutpost || creator == 0L;
    }
}
