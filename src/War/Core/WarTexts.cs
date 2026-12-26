using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace GuildyMcWarface.War
{
    // THE SERVER'S OWN QUEST FILE, BepInEx/config/GuildyMcWarface/war-quests.json: every word a player reads, who the quests are from, and which quests
    // there are at all. The mod ships the engine and no quest of its own: a realm writes its story in its own words (and in its own language: the quest
    // mod shows a registered quest as it was sent, the same to everyone). Without the file no war quest is offered. Format in DESIGN.md part C.
    public sealed class WarTexts
    {
        public const int Format = 1;

        /// <summary>The quests the engine knows. One that is not in the file, or lacks one of its texts, is not offered.</summary>
        public static readonly string[] Kinds = { "cap_any", "cap_held", "cap_week", "found", "hunt_find", "hunt_take", "hunt_biome", "conquest_camp", "conquest_biome", "zone" };
        public static readonly string[] Parts = { "title", "offer", "progress", "complete", "label" };

        public string Owner = "", Prefix = "", Set = "", NothingText = "";
        public readonly Dictionary<string, string> BiomeNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, Dictionary<string, string>> _quests = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        public bool Has(string kind) => _quests.ContainsKey(kind);
        public int Count => _quests.Count;

        /// <summary>A text with $1, $2, $3 filled in.</summary>
        public string T(string kind, string part, params string[] words)
        {
            string s = _quests.TryGetValue(kind, out var q) && q.TryGetValue(part, out string t) ? t : "";
            for (int i = words.Length; i >= 1; i--) s = s.Replace("$" + i, words[i - 1] ?? "");
            return s;
        }

        public string Biome(string slug) => BiomeNames.TryGetValue(slug, out string n) ? n : slug;

        /// <summary>Throws on a file it cannot use at all (no JSON, another format, no usable owner or prefix); says everything smaller in notes.</summary>
        public static WarTexts FromJson(string text, List<string> notes)
        {
            JObject root = Sides.Json.Object(text);
            if ((int?)root["format"] != Format) throw new InvalidDataException("not a format-" + Format + " war-quests file");
            var w = new WarTexts { Owner = ((string)root["owner"] ?? "").Trim(), Prefix = ((string)root["prefix"] ?? "").Trim(), Set = ((string)root["set"] ?? "").Trim(), NothingText = (string)root["giver_nothing"] ?? "" };
            if (w.Owner.Length == 0) throw new InvalidDataException("'owner' is missing (the name the quests are from)");
            if (!GoodId(w.Prefix) || !w.Prefix.EndsWith(".", StringComparison.Ordinal) || w.Prefix.Length < 2) throw new InvalidDataException("'prefix' must be small letters, digits, _ or - and end in a dot (every quest id starts with it; players' records keep it)");
            if (w.Set.Length == 0) w.Set = w.Prefix.TrimEnd('.');
            if (!GoodId(w.Set)) throw new InvalidDataException("'set' must be small letters, digits, _ or -");
            if (root["biomes"] is JObject b)
                foreach (var kv in b) if (Array.IndexOf(Biomes.Slugs, kv.Key) >= 0 && kv.Value.Type == JTokenType.String) w.BiomeNames[kv.Key] = (string)kv.Value; else notes.Add($"biomes.{kv.Key} is not a land this mod knows");
            if (root["quests"] is JObject q)
                foreach (var kv in q)
                {
                    if (Array.IndexOf(Kinds, kv.Key) < 0) { notes.Add($"quests.{kv.Key} is not a quest this mod knows"); continue; }
                    var parts = new Dictionary<string, string>(StringComparer.Ordinal);
                    var missing = new List<string>();
                    foreach (string p in Parts)
                    {
                        string t = kv.Value is JObject o && o[p]?.Type == JTokenType.String ? (string)o[p] : null;
                        if (string.IsNullOrEmpty(t)) missing.Add(p); else parts[p] = t;
                    }
                    if (missing.Count > 0) notes.Add($"quests.{kv.Key} has no {string.Join(", ", missing)}: it is not offered");
                    else w._quests[kv.Key] = parts;
                }
            return w;
        }

        private static bool GoodId(string s)
        {
            foreach (char c in s) if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-')) return false;
            return s.Length > 0 && s.Length <= 40;
        }

        /// <summary>The empty form, written beside the file for whoever writes one: every quest and part there is, and what $1, $2, $3 stand for.</summary>
        public static string Template()
        {
            var quests = new JObject();
            foreach (string k in Kinds)
            {
                var o = new JObject();
                string words = k == "hunt_biome" || k == "conquest_biome" ? "$1 = the land" : k == "zone" ? "$1 = the territory, $2 = how many, $3 = metres" : null;
                if (words != null) o["_words"] = words;
                foreach (string p in Parts) o[p] = "";
                quests[k] = o;
            }
            var biomes = new JObject();
            foreach (string s in Biomes.Slugs) biomes[s] = "";
            return new JObject { ["format"] = Format, ["owner"] = "", ["prefix"] = "myrealm.", ["set"] = "myrealm", ["giver_nothing"] = "", ["biomes"] = biomes, ["quests"] = quests }.ToString();
        }
    }
}
