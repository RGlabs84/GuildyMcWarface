using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GuildyMcWarface.War
{
    // THE QUEST DOCUMENT HANDED TO QUESTYMCTREASUREFACE (QuestingQuestAPI.RegisterQuests), built from what the server sees now and the words of the
    // server's own file (WarTexts). Pure: the offline rig builds every shape and checks it.
    //
    // The document is in the quest mod's own file format: it goes through the same reader and validator as an admin's file, plus its rules for outside
    // quests: ids carry our prefix, it pays coins only and at most `Outside Quest Coin Ceiling` (default 1000) a quest, and only it may hold "outside"
    // objectives, which only we move (ReportProgress).
    //
    // A QUEST THAT LEAVES THE DOCUMENT IS RETIRED for whoever holds it (the quest mod keeps its title and drops its steps). So a quest leaves only when it
    // can no longer be done: a biome's find quest when that biome has no hidden camp left (it becomes a conquest mission), a zone hunt when its territory
    // is gone. Everything else is always in.
    //
    // No ranks (the owner, 2026-12-26: who leads and who is what is the guilds' own business).
    public sealed class Ids
    {
        public readonly string Prefix;
        public Ids(string prefix) { Prefix = prefix; }

        public string Giver => Prefix + "warboard";
        public string CapAny => Prefix + "cap.any";
        public string CapHeld => Prefix + "cap.held";
        public string CapWeek => Prefix + "cap.week";
        public string Found => Prefix + "found";
        public string HuntFind => Prefix + "hunt.find";
        public string HuntTake => Prefix + "hunt.take";
        public string ConquestCamp => Prefix + "conquest.camp";
        public string HuntBiome(string slug) => Prefix + "hunt." + slug;
        public string ConquestBiome(string slug) => Prefix + "conquest." + slug;
        public string Zone(int territoryId) => Prefix + "zone.t" + territoryId.ToString(CultureInfo.InvariantCulture);

        // objective ids
        public const string Take = "take", Find = "find", Kill = "kill", Founding = "found";
    }

    /// <summary>The biomes a hidden camp can stand in. TerroritySmellatory 0.7.3 never hides one in the Ashlands, the Deep North or the ocean
    /// (Rules/ScatteredCamps.cs:87-88, Buildable), so those get no find quest.</summary>
    public static class Biomes
    {
        public static readonly string[] Slugs = { "meadows", "blackforest", "swamp", "mountains", "plains", "mistlands" };
    }

    /// <summary>One territory a zone hunt is about.</summary>
    public struct ZoneEntry
    {
        public int Id;
        public string Name;
    }

    /// <summary>What the server sees now, as far as the quest list depends on it. Two views with the same Key() make the same document.</summary>
    public sealed class WorldView
    {
        /// <summary>Each group is on only when its TerroritySmellatory hook was found (fail-soft: a missing method switches its group off).</summary>
        public bool CaptureOn, FoundOn, CampsOn, ZoneKillsOn;

        /// <summary>Biome slugs that still have at least one hidden (unfound) camp.</summary>
        public readonly SortedSet<string> HiddenBiomes = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>Whether ANY camp is still hidden anywhere (a camp may stand in a biome outside <see cref="Biomes.Slugs"/>).</summary>
        public bool AnyHidden;

        public readonly List<ZoneEntry> Zones = new List<ZoneEntry>();

        public string Key()
        {
            var sb = new StringBuilder();
            sb.Append(CaptureOn ? 'C' : 'c').Append(FoundOn ? 'F' : 'f').Append(CampsOn ? 'H' : 'h').Append(ZoneKillsOn ? 'Z' : 'z').Append(AnyHidden ? '1' : '0');
            foreach (string b in HiddenBiomes) sb.Append('|').Append(b);
            sb.Append('#');
            foreach (ZoneEntry z in Zones) sb.Append(z.Id.ToString(CultureInfo.InvariantCulture)).Append('=').Append(z.Name).Append(';');
            return sb.ToString();
        }
    }

    /// <summary>The coins each quest pays (server settings).</summary>
    public sealed class Pay
    {
        public int CapAny = 100, CapHeld = 250, CapWeek = 500, Found = 100;
        public int HuntFind = 100, HuntTake = 250, HuntBiome = 100;
        public int ConquestCamp = 250, ConquestBiome = 250;
        public int Zone = 100;
    }

    public sealed class CatalogSettings
    {
        /// <summary>Peons and Peasants jobs (and "Board", the quest mod's notice board) that give the quests.</summary>
        public List<string> GiverJobs = new List<string> { "Board", "Hireling", "Weaponsmith", "Armorer", "Bowyer" };
        public int ZoneKills = 10;
        public int KillCreditMetres = 100;
        public string Repeat = "24h", WeekRepeat = "7d", WeekLimit = "7d";
    }

    public static class QuestCatalog
    {
        public static string Build(WorldView v, Pay pay, CatalogSettings s, WarTexts w)
        {
            var id = new Ids(w.Prefix);
            var quests = new JArray();

            // words: what $1, $2, $3 stand for in this quest's texts
            void Add(string questId, string kind, int coins, string repeat, string timeLimit, string[] words, params JObject[] steps)
            {
                if (!w.Has(kind)) return;
                string[] f = words ?? new string[0];
                var q = new JObject
                {
                    ["id"] = questId,
                    ["title"] = w.T(kind, "title", f),
                    ["giver"] = id.Giver,
                    ["text"] = new JObject { ["offer"] = w.T(kind, "offer", f), ["progress"] = w.T(kind, "progress", f), ["complete"] = w.T(kind, "complete", f) },
                    ["objectives"] = new JArray(steps.Cast<object>().ToArray()),
                    ["rewards"] = new JArray(new JObject { ["coins"] = coins }),
                    ["tags"] = new JArray(w.Set, kind),
                    // Paid the moment the last step moves, wherever the player stands. A quest can then never be retired between being done and being
                    // handed in: the last hidden camp of a biome found takes that biome's find quest out of the document.
                    ["auto_complete"] = true,
                    ["repeat"] = new JObject { ["after"] = repeat }
                };
                if (timeLimit != null) q["time_limit"] = timeLimit;
                quests.Add(q);
            }
            JObject Step(string step, int count, string kind, params string[] words) =>
                new JObject { ["id"] = step, ["label"] = w.T(kind, "label", words), ["outside"] = new JObject { ["count"] = count } };

            if (v.CaptureOn)
            {
                Add(id.CapAny, "cap_any", pay.CapAny, s.Repeat, null, null, Step(Ids.Take, 1, "cap_any"));
                Add(id.CapHeld, "cap_held", pay.CapHeld, s.Repeat, null, null, Step(Ids.Take, 1, "cap_held"));
                Add(id.CapWeek, "cap_week", pay.CapWeek, s.WeekRepeat, s.WeekLimit, null, Step(Ids.Take, 3, "cap_week"));
            }
            if (v.FoundOn) Add(id.Found, "found", pay.Found, s.Repeat, null, null, Step(Ids.Founding, 1, "found"));

            // Hunts, part 1, and the conquest missions that take their place where no camp is hidden any more.
            if (v.CampsOn)
            {
                if (v.AnyHidden)
                {
                    Add(id.HuntFind, "hunt_find", pay.HuntFind, s.Repeat, null, null, Step(Ids.Find, 1, "hunt_find"));
                    if (w.Has("hunt_find")) Add(id.HuntTake, "hunt_take", pay.HuntTake, s.Repeat, null, null, Step(Ids.Find, 1, "hunt_find"), Step(Ids.Take, 1, "hunt_take"));
                }
                else if (v.CaptureOn) Add(id.ConquestCamp, "conquest_camp", pay.ConquestCamp, s.Repeat, null, null, Step(Ids.Take, 1, "conquest_camp"));
                foreach (string b in Biomes.Slugs)
                {
                    string land = w.Biome(b);
                    if (v.HiddenBiomes.Contains(b)) Add(id.HuntBiome(b), "hunt_biome", pay.HuntBiome, s.Repeat, null, new[] { land }, Step(Ids.Find, 1, "hunt_biome", land));
                    else if (v.CaptureOn) Add(id.ConquestBiome(b), "conquest_biome", pay.ConquestBiome, s.Repeat, null, new[] { land }, Step(Ids.Take, 1, "conquest_biome", land));
                }
            }

            // Hunts, part 2: kill N creatures inside one named territory, counted on the server.
            if (v.ZoneKillsOn)
                foreach (ZoneEntry z in v.Zones)
                {
                    string[] f = { z.Name ?? "", s.ZoneKills.ToString(CultureInfo.InvariantCulture), s.KillCreditMetres.ToString(CultureInfo.InvariantCulture) };
                    Add(id.Zone(z.Id), "zone", pay.Zone, s.Repeat, null, f, Step(Ids.Kill, s.ZoneKills, "zone", f));
                }

            var roles = new JArray();
            foreach (string job in s.GiverJobs)
            {
                string j = (job ?? "").Trim();
                if (j.Length > 0) roles.Add(j + "@" + w.Set);
            }
            var giver = new JObject { ["roles"] = roles, ["offer"] = "list" };
            if (w.NothingText.Length > 0) giver["nothing_text"] = w.NothingText;
            return new JObject
            {
                ["format"] = 1,
                ["defaults"] = new JObject { ["town"] = w.Set, ["visibility"] = "hidden" },
                ["givers"] = new JObject { [id.Giver] = giver },
                ["quests"] = quests
            }.ToString(Formatting.None);
        }
    }
}
