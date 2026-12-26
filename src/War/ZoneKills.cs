using System;
using System.Collections.Generic;
using UnityEngine;

namespace GuildyMcWarface.War
{
    // HUNTS, PART 2: kills inside a named territory, counted on the server (Core/Deeds.cs, KillRules, says the rule and its limits).
    //
    // The facts (libs-Tools first: QuestyMcTreasureface's KillGame.cs notes, which cite the 1.0.32 decompile; confirmed in
    // libs-Tools\Decompiled_1.0.32\assembly_valheim):
    //   - ZDOMan.m_onZDODestroyed (ZDOMan.cs:82) is raised on the server by the routed "DestroyZDO" (RPC_DestroyZDO -> HandleDestroyedZDO,
    //     ZDOMan.cs:1004-1029) with the ZDO still holding its values; ZNetScene subscribes with Delegate.Combine (ZNetScene.cs:45), so adding a
    //     handler beside it is the game's own pattern. A zone unloading does not raise it.
    //   - A player's first hit on a creature sets the int ZDOVars.s_attackers ("Attackers", ZDOVars.cs:45) on the creature's ZDO (Character.cs:2288-2296).
    //   - A tamed creature has the bool ZDOVars.s_tamed (ZDOVars.cs:297).
    internal sealed class ZoneKills
    {
        private readonly KillRules _rules = new KillRules();
        private readonly Dictionary<int, string> _creature = new Dictionary<int, string>();   // prefab hash -> name, "" when not a creature
        private ZDOMan _hooked;
        private Action<ZDO> _hook;
        private List<TerritoryHooks.TerritoryInfo> _territories = new List<TerritoryHooks.TerritoryInfo>();
        private float _nextTerritories;

        internal bool On => _hooked != null;

        internal void Attach()
        {
            Detach();
            ZDOMan zm = ZDOMan.instance;
            if (zm == null) return;
            _hook = OnDestroyed;
            zm.m_onZDODestroyed += _hook;
            _hooked = zm;
        }

        internal void Detach()
        {
            if (_hooked != null && _hook != null) _hooked.m_onZDODestroyed -= _hook;
            _hooked = null;
            _hook = null;
        }

        internal void Tick(float now)
        {
            if (now < _nextTerritories) return;
            _nextTerritories = now + 5f;
            _territories = TerritoryHooks.Territories();
        }

        private bool _faultSaid;

        private void OnDestroyed(ZDO zdo)
        {
            try
            {
                Judge(zdo, Time.realtimeSinceStartup);
            }
            catch (Exception ex)
            {
                if (!_faultSaid) Plugin.Log.LogWarning($"zone kills: judging a destroyed object failed (non-fatal; logged once): {ex}");
                _faultSaid = true;
            }
        }

        private void Judge(ZDO zdo, float now)
        {
            if (zdo == null) return;
            List<ZoneEntry> zones = WarServer.Zones;
            if (zones.Count == 0) return;
            string name = CreatureName(zdo.GetPrefab());
            if (string.IsNullOrEmpty(name)) return;
            if (zdo.GetBool(ZDOVars.s_tamed, false) || zdo.GetInt(ZDOVars.s_attackers, 0) <= 0) return;

            Vector3 at = zdo.GetPosition();
            ZoneEntry? zone = null;
            foreach (ZoneEntry z in zones)
            {
                TerritoryHooks.TerritoryInfo t = _territories.Find(x => x.Id == z.Id);
                if (t != null && TerritoryHooks.Contains(t, at)) { zone = z; break; }
            }
            if (zone == null) return;

            float metres = Configuration.warKillRange.Value;
            string key = zdo.m_uid.ToString();
            var credited = new List<TerritoryHooks.Person>();
            foreach (var p in TerritoryHooks.People())
            {
                if (p.Peer == null || !p.HasCharacter || !KillRules.Within(p.Pos.x, p.Pos.z, at.x, at.z, metres)) continue;
                if (_rules.TryCredit(p.Id, key, now)) credited.Add(p);
            }
            WarServer.OnZoneKill(zone.Value, name, credited);
        }

        /// <summary>The prefab's name when it is a creature (a Character that is not a Player), else "".</summary>
        private string CreatureName(int hash)
        {
            if (_creature.TryGetValue(hash, out string n)) return n;
            n = "";
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(hash) : null;
            if (prefab != null)
            {
                Character c = prefab.GetComponent<Character>();
                if (c != null && !(c is Player)) n = prefab.name;
            }
            _creature[hash] = n;
            return n;
        }
    }
}
