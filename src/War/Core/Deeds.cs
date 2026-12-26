using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace GuildyMcWarface.War
{
    // WHAT EACH CHARACTER HAS DONE IN THIS SEASON'S WAR: outposts taken, founded, hidden camps found. Kept by the server in a file per world, cleared and
    // archived with the season. Nothing shows it yet: it is there for a hall of names (DESIGN.md C9).
    //
    // Keyed by the character's player id (the ZDO value "playerID", ZDOVars.s_playerID), the id TerroritySmellatory's capture rule keys a player by
    // (Rules/Capture.cs, Person.Id), with the name last seen. Server data only: nothing here is ever read from a client.
    public sealed class Deeds
    {
        public sealed class Row
        {
            public string Name = "";
            public int Captures, Founded, Finds;
        }

        private readonly Dictionary<long, Row> _rows = new Dictionary<long, Row>();
        public bool Dirty { get; private set; }

        public Row Get(long playerId) => _rows.TryGetValue(playerId, out Row r) ? r : null;

        public int Count => _rows.Count;

        private Row Touch(long playerId, string name)
        {
            if (!_rows.TryGetValue(playerId, out Row r)) _rows[playerId] = r = new Row();
            if (!string.IsNullOrEmpty(name)) r.Name = name;
            Dirty = true;
            return r;
        }

        public void AddCapture(long playerId, string name) { if (playerId != 0L) Touch(playerId, name).Captures++; }
        public void AddFounded(long playerId, string name) { if (playerId != 0L) Touch(playerId, name).Founded++; }
        public void AddFind(long playerId, string name) { if (playerId != 0L) Touch(playerId, name).Finds++; }

        public string ToJson()
        {
            var rows = new JObject();
            var keys = new List<long>(_rows.Keys);
            keys.Sort();
            foreach (long k in keys)
            {
                Row r = _rows[k];
                rows[k.ToString(CultureInfo.InvariantCulture)] = new JObject { ["name"] = r.Name, ["captures"] = r.Captures, ["founded"] = r.Founded, ["finds"] = r.Finds };
            }
            return new JObject { ["format"] = 1, ["players"] = rows }.ToString();
        }

        /// <summary>Null when the text is not a deeds file this build can read (the caller keeps the file and stays read-only).</summary>
        public static Deeds FromJson(string text)
        {
            JObject root = JObject.Parse(text);
            if ((int?)root["format"] != 1 || !(root["players"] is JObject players)) return null;
            var l = new Deeds();
            foreach (var kv in players)
            {
                if (!long.TryParse(kv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) || id == 0L || !(kv.Value is JObject o)) continue;
                l._rows[id] = new Row
                {
                    Name = (string)o["name"] ?? "",
                    Captures = Math.Max(0, (int?)o["captures"] ?? 0),
                    Founded = Math.Max(0, (int?)o["founded"] ?? 0),
                    Finds = Math.Max(0, (int?)o["finds"] ?? 0)
                };
            }
            return l;
        }

        /// <summary>Written whole to a temporary file and moved over the old one, so a crash mid-write never leaves half a file.</summary>
        public void Save(string path)
        {
            Sides.Files.WriteWhole(path, ToJson());
            Dirty = false;
        }
    }

    // THE ZONE-KILL RULE (hunts, part 2), modelled on QuestyMcTreasureface's own kill credit (QuestieMcTreasure\DESIGN.md section 10), with no
    // client report.
    //   1. A kill is the SERVER seeing a creature's object destroyed (ZDOMan.m_onZDODestroyed, raised by the routed "DestroyZDO",
    //      ZDOMan.cs:1004-1029; a zone unloading does not raise it: Questy KillGame.cs:20-26), where the creature carried at least one player's
    //      hit (the count ZDOVars.s_attackers the owner writes on a player's first hit, Character.cs:2288-2296). Not a player, not tamed.
    //   2. Where it died is the server's copy of its position; it counts for the zone hunt of the territory whose ground holds that spot.
    //   3. Every connected player the server places within KillCreditMetres of that spot is credited (Questy rule 5, "radius from death").
    //   4. A creature counts once for a player, however often it is seen (Questy rule 6).
    //   5. A character is credited at most 40 kills in 10 seconds (Questy rule 8).
    // Known limits, said in the README: a creature killed by a single blow whose hit never reached the server (Questy's KillGame notes the same) is
    // not counted; a creature hit by a player that then despawns (rare) is counted.
    public sealed class KillRules
    {
        public const int MaxPerWindow = 40;
        public const float WindowSeconds = 10f;
        private const int KeepCreatures = 2048;

        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> _seenOrder = new Queue<string>();
        private readonly Dictionary<long, Queue<float>> _recent = new Dictionary<long, Queue<float>>();

        /// <summary>Whether this player may be credited for this creature now; records it when the answer is yes.</summary>
        public bool TryCredit(long player, string creatureKey, float now)
        {
            string key = player.ToString(CultureInfo.InvariantCulture) + "/" + creatureKey;
            if (_seen.Contains(key)) return false;
            if (!_recent.TryGetValue(player, out Queue<float> q)) _recent[player] = q = new Queue<float>();
            while (q.Count > 0 && now - q.Peek() > WindowSeconds) q.Dequeue();
            if (q.Count >= MaxPerWindow) return false;
            q.Enqueue(now);
            _seen.Add(key);
            _seenOrder.Enqueue(key);
            while (_seenOrder.Count > KeepCreatures) _seen.Remove(_seenOrder.Dequeue());
            return true;
        }

        public static bool Within(float ax, float az, float bx, float bz, float metres)
        {
            float dx = ax - bx, dz = az - bz;
            return dx * dx + dz * dz <= metres * metres;
        }
    }
}
