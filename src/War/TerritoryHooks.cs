using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GuildyMcWarface.War
{
    // TERRORITYSMELLATORY 0.7.3 (guid wubarrk.terroritysmellatory), READ BY NAME. Territory has no public event surface (a public one is on its
    // own to-do list, TerroritySmellatory\STATUS.md "To do"), so this plugin patches three of its internal methods with Harmony and reads its
    // internal tables by reflection, ON THE SERVER ONLY. Nothing is compiled against Territory, and nothing of Territory's is changed: every patch
    // only reads, after Territory has decided.
    //
    // FAIL-SOFT. Each hook is looked up by name at start. A method or field that is missing (a newer Territory renamed it) is logged ONCE and
    // switches its quest group off; the other groups and the rest of the server carry on.
    //
    // The three events (TerroritySmellatory source, read 2026-12-14 at commit 75ab6ec):
    //   Capture.OnCaptured(Territory t, OutpostState s, CaptureSide taker, long nowTicks, in CaptureSettings cfg)   Rules\Capture.cs:410-435
    //       private; writes the new holder through TerritoryServer.ServerEdit and RETURNS EARLY when the edit fails (nothing changed hands). So the
    //       postfix reads the store again and believes a capture only when the stored holder is now the taker.
    //   CaptureStandards.FoundOne(ZDO z, Capture.Person builder)                                                    Rules\CaptureStandards.cs:732-776
    //       private; refuses (and returns) or makes a new capturable, founded territory held by the builder's side. The postfix believes a
    //       founding only when a territory appeared that was not there before, founded and held by that side.
    //   ScatteredCamps.Raise(CampSite s) -> bool                                                                       Rules\ScatteredCamps.cs:481-555
    //       internal; true when the camp stands. RaisePass calls it when a player is within RaiseMetres (250) and nobody within 65.
    // Who is online and on which side: Capture.People (Rules\Capture.cs:79), refreshed each second from the server's own peers, character ZDOs
    // and Smoothbrain's Guilds (Integration\GuildsBridge.cs: a guild side, or a guildless player as a side of one). Reusing it means a "member of
    // the taking guild" is exactly whom Territory's own capture rule counted as that side.
    internal static class TerritoryHooks
    {
        internal const string Guid = "wubarrk.terroritysmellatory";
        private const string Ns = "TerroritySmellatory.";

        internal static bool CaptureOn, FoundOn, CampsOn, ReadOn;
        internal static string Version = "";

        // what the server half is told
        internal static Action<CaptureEvent> Captured;
        internal static Action<FoundEvent> Founded;
        internal static Action<RaiseEvent> Raised;

        // reflection, filled by Install
        private static FieldInfo _people, _pPeer, _pId, _pName, _pSide, _pHas, _pPos;
        private static PropertyInfo _territories, _sites, _tHolder, _tGround, _tDisplay;
        private static FieldInfo _tId, _tFounded, _tFlags, _sX, _sZ, _sTerr;
        private static MethodInfo _tCapturable, _tHeld, _groundContains, _standardPoint;
        private static FieldInfo _sideGuild, _sidePlayer, _sideName;

        internal sealed class Person
        {
            internal ZNetPeer Peer;
            internal long Id;
            internal string Name;
            internal object Side;
            internal bool HasCharacter;
            internal Vector3 Pos;
        }

        internal sealed class TerritoryInfo
        {
            internal int Id;
            internal string Name;
            internal object Holder;
            internal bool Held, Capturable, Founded;
            internal float StandardX, StandardZ;
            internal object Ground;
        }

        internal sealed class CaptureEvent
        {
            internal TerritoryInfo Territory;
            internal object OldHolder, Taker;
        }

        internal sealed class FoundEvent
        {
            internal TerritoryInfo Territory;
            internal object Side;
            internal long BuilderId;
        }

        internal sealed class RaiseEvent
        {
            internal int SiteId, TerritoryId;
            internal float X, Z;
        }

        internal static void Install(Harmony harmony, Action<string> info, Action<string> warn)
        {
            CaptureOn = FoundOn = CampsOn = ReadOn = false;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out BepInEx.PluginInfo pi) || pi.Instance == null)
            {
                warn("TerroritySmellatory is not installed: no capture, founding, camp or zone quest is offered.");
                return;
            }
            Version = pi.Metadata.Version.ToString();
            Assembly asm = pi.Instance.GetType().Assembly;
            Type T(string n) => asm.GetType(Ns + n, false);

            // the tables every group reads
            try
            {
                Type capture = T("Capture"), person = T("Capture+Person"), store = T("TerritoryStore"), terr = T("Territory"), side = T("CaptureSide"), ground = T("TerritoryGround");
                _people = capture == null ? null : AccessTools.Field(capture, "People");
                if (person != null)
                {
                    _pPeer = AccessTools.Field(person, "Peer"); _pId = AccessTools.Field(person, "Id"); _pName = AccessTools.Field(person, "Name");
                    _pSide = AccessTools.Field(person, "Side"); _pHas = AccessTools.Field(person, "HasCharacter"); _pPos = AccessTools.Field(person, "Pos");
                }
                _territories = store == null ? null : AccessTools.Property(store, "Territories");
                if (terr != null)
                {
                    _tId = AccessTools.Field(terr, "Id"); _tFounded = AccessTools.Field(terr, "Founded"); _tFlags = AccessTools.Field(terr, "Flags");
                    _tHolder = AccessTools.Property(terr, "Holder"); _tGround = AccessTools.Property(terr, "Ground"); _tDisplay = AccessTools.Property(terr, "DisplayName");
                    _tCapturable = AccessTools.PropertyGetter(terr, "IsCapturable"); _tHeld = AccessTools.PropertyGetter(terr, "IsHeld");
                    _standardPoint = AccessTools.Method(terr, "GetStandardPoint");
                }
                if (side != null) { _sideGuild = AccessTools.Field(side, "GuildId"); _sidePlayer = AccessTools.Field(side, "PlayerId"); _sideName = AccessTools.Field(side, "Name"); }
                _groundContains = ground == null ? null : AccessTools.Method(ground, "Contains", new[] { typeof(Vector3) });
                ReadOn = _people != null && _pPeer != null && _pId != null && _pSide != null && _pHas != null && _pPos != null && _territories != null && _tId != null
                         && _tHolder != null && _tGround != null && _tCapturable != null && _tHeld != null && _tFounded != null && _standardPoint != null
                         && _groundContains != null && _sideGuild != null && _sidePlayer != null;
            }
            catch (Exception ex)
            {
                warn("TerroritySmellatory: reading its tables failed: " + ex.Message);
                ReadOn = false;
            }
            if (!ReadOn)
            {
                warn($"TerroritySmellatory {Version}: its player or territory tables are not where 0.7.3 keeps them: every quest group is switched off.");
                return;
            }

            CaptureOn = Patch(harmony, T("Capture"), "OnCaptured", nameof(CapturePrefix), nameof(CapturePostfix), "capture quests and the ladder", warn);
            FoundOn = Patch(harmony, T("CaptureStandards"), "FoundOne", nameof(FoundPrefix), nameof(FoundPostfix), "founding quests", warn);

            Type camps = T("ScatteredCamps"), site = T("CampSite");
            _sites = camps == null ? null : AccessTools.Property(camps, "Sites");
            if (site != null) { _sX = AccessTools.Field(site, "X"); _sZ = AccessTools.Field(site, "Z"); _sTerr = AccessTools.Field(site, "TerritoryId"); }
            if (_sites == null || _sX == null || _sZ == null || _sTerr == null)
                warn($"TerroritySmellatory {Version}: ScatteredCamps.Sites or CampSite is missing: the camp hunts are switched off.");
            else
                CampsOn = Patch(harmony, camps, "Raise", null, nameof(RaisePostfix), "camp hunts", warn);

            info($"TerroritySmellatory {Version} found: capture {(CaptureOn ? "on" : "OFF")}, founding {(FoundOn ? "on" : "OFF")}, camp hunts {(CampsOn ? "on" : "OFF")}, territory reads on.");
        }

        private static bool Patch(Harmony h, Type type, string method, string prefix, string postfix, string group, Action<string> warn)
        {
            MethodInfo m = type == null ? null : AccessTools.Method(type, method);
            if (m == null)
            {
                warn($"TerroritySmellatory {Version}: {type?.Name ?? "(class missing)"}.{method} was not found: the {group} are switched off.");
                return false;
            }
            try
            {
                h.Patch(m,
                    prefix: prefix == null ? null : new HarmonyMethod(typeof(TerritoryHooks).GetMethod(prefix, BindingFlags.NonPublic | BindingFlags.Static)) { priority = Priority.Last },
                    postfix: new HarmonyMethod(typeof(TerritoryHooks).GetMethod(postfix, BindingFlags.NonPublic | BindingFlags.Static)) { priority = Priority.Last });
                return true;
            }
            catch (Exception ex)
            {
                warn($"TerroritySmellatory {Version}: patching {type.Name}.{method} failed ({ex.Message}): the {group} are switched off.");
                return false;
            }
        }

        // ---- the patches: read only, never change Territory's decision, never throw into it ----------------------------------------------------

        private static bool _faultSaid;

        private static void Fault(string where, Exception ex)
        {
            if (_faultSaid) return;
            _faultSaid = true;
            Plugin.Log?.LogWarning($"{where} failed (non-fatal; logged once): {ex}");
        }

        private static bool IsServer() => ZNet.instance != null && ZNet.instance.IsServer();

        private static void CapturePrefix(object[] __args, out object[] __state)
        {
            __state = null;
            try
            {
                if (!IsServer()) return;
                TerritoryInfo t = Info(__args[0]);
                __state = new object[] { t, t?.Holder };
            }
            catch (Exception ex) { Fault("capture prefix", ex); }
        }

        private static void CapturePostfix(object[] __args, object[] __state)
        {
            try
            {
                if (__state == null || !(__state[0] is TerritoryInfo before)) return;
                object taker = __args[2];
                TerritoryInfo now = FindTerritory(before.Id);
                if (now == null || now.Holder == null || !now.Holder.Equals(taker)) return;   // the edit failed: nothing changed hands
                Captured?.Invoke(new CaptureEvent { Territory = now, OldHolder = __state[1], Taker = taker });
            }
            catch (Exception ex) { Fault("capture postfix", ex); }
        }

        private static void FoundPrefix(out HashSet<int> __state)
        {
            __state = null;
            try
            {
                if (!IsServer()) return;
                __state = new HashSet<int>();
                foreach (TerritoryInfo t in Territories()) __state.Add(t.Id);
            }
            catch (Exception ex) { Fault("founding prefix", ex); }
        }

        private static void FoundPostfix(object[] __args, HashSet<int> __state)
        {
            try
            {
                if (__state == null) return;
                object builder = __args[1];
                if (builder == null) return;
                object side = _pSide.GetValue(builder);
                foreach (TerritoryInfo t in Territories())
                {
                    if (__state.Contains(t.Id) || !t.Capturable || !t.Founded || t.Holder == null || !t.Holder.Equals(side)) continue;
                    Founded?.Invoke(new FoundEvent { Territory = t, Side = side, BuilderId = (long)_pId.GetValue(builder) });
                    return;
                }
            }
            catch (Exception ex) { Fault("founding postfix", ex); }
        }

        private static void RaisePostfix(bool __result, object[] __args)
        {
            try
            {
                if (!__result || !IsServer() || __args[0] == null) return;
                object s = __args[0];
                Raised?.Invoke(new RaiseEvent
                {
                    SiteId = (int)AccessTools.Field(s.GetType(), "Id").GetValue(s),
                    X = (float)_sX.GetValue(s),
                    Z = (float)_sZ.GetValue(s),
                    TerritoryId = (int)_sTerr.GetValue(s)
                });
            }
            catch (Exception ex) { Fault("camp postfix", ex); }
        }

        // ---- reads --------------------------------------------------------------------------------------------------------------------------

        internal static List<Person> People()
        {
            var list = new List<Person>();
            if (!ReadOn || !(_people.GetValue(null) is IList people)) return list;
            foreach (object p in people)
            {
                if (p == null) continue;
                list.Add(new Person
                {
                    Peer = _pPeer.GetValue(p) as ZNetPeer,
                    Id = (long)_pId.GetValue(p),
                    Name = _pName?.GetValue(p) as string ?? "",
                    Side = _pSide.GetValue(p),
                    HasCharacter = (bool)_pHas.GetValue(p),
                    Pos = (Vector3)_pPos.GetValue(p)
                });
            }
            return list;
        }

        internal static List<TerritoryInfo> Territories()
        {
            var list = new List<TerritoryInfo>();
            if (!ReadOn || !(_territories.GetValue(null) is IEnumerable all)) return list;
            foreach (object t in all)
            {
                TerritoryInfo i = Info(t);
                if (i != null) list.Add(i);
            }
            return list;
        }

        internal static TerritoryInfo FindTerritory(int id)
        {
            foreach (TerritoryInfo t in Territories())
                if (t.Id == id) return t;
            return null;
        }

        private static TerritoryInfo Info(object t)
        {
            if (t == null) return null;
            var args = new object[] { 0f, 0f };
            _standardPoint.Invoke(t, args);
            return new TerritoryInfo
            {
                Id = (int)_tId.GetValue(t),
                Name = _tDisplay?.GetValue(t, null) as string ?? "",
                Holder = _tHolder.GetValue(t, null),
                Held = (bool)_tHeld.Invoke(t, null),
                Capturable = (bool)_tCapturable.Invoke(t, null),
                Founded = (bool)_tFounded.GetValue(t),
                StandardX = (float)args[0],
                StandardZ = (float)args[1],
                Ground = _tGround.GetValue(t, null)
            };
        }

        internal static bool Contains(TerritoryInfo t, Vector3 p) => t?.Ground != null && (bool)_groundContains.Invoke(t.Ground, new object[] { p });

        internal static bool IsNone(object side) => side == null || ((int)_sideGuild.GetValue(side) == 0 && (long)_sidePlayer.GetValue(side) == 0L);

        internal static string SideText(object side) => side == null ? "(nobody)" : side.ToString();

        /// <summary>Camp sites: (still hidden, x, z, territory id or 0).</summary>
        internal static List<(bool hidden, float x, float z, int territory)> Sites()
        {
            var list = new List<(bool, float, float, int)>();
            if (!CampsOn || !(_sites.GetValue(null, null) is IEnumerable all)) return list;
            foreach (object s in all)
            {
                if (s == null) continue;
                int terr = (int)_sTerr.GetValue(s);
                list.Add((terr == 0, (float)_sX.GetValue(s), (float)_sZ.GetValue(s), terr));
            }
            return list;
        }
    }
}
