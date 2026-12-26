using System.Collections.Generic;
using BepInEx.Configuration;

namespace GuildyMcWarface
{
    // War quests (DESIGN.md part C). Off by default; they run on the server only, and need TerroritySmellatory,
    // QuestyMcTreasureface and the server's own war-quests.json. The settings are synced like every other, though only the server uses them.
    public static partial class Configuration
    {
        public static ConfigEntry<bool> warQuests;
        public static ConfigEntry<string> warGiverJobs, warZoneTerritories;
        public static ConfigEntry<int> warZoneKills, warKillRange, warZoneOutposts;
        private static ConfigEntry<int> _payCapAny, _payCapHeld, _payCapWeek, _payFound, _payHuntFind, _payHuntTake, _payHuntBiome, _payConquestCamp, _payConquestBiome, _payZone;

        static partial void BindWar(ConfigFile config)
        {
            const string s = "5 - War Quests";
            warQuests = Sync(config.Bind(s, "Enabled", false,
                "Quests for the war: take outposts, found them, find hidden camps, clear a territory. Needs TerroritySmellatory (the war) and QuestyMcTreasureface (the quests) on the server, and the server's own words in config/GuildyMcWarface/war-quests.json (an empty form is written beside it). Off, or with one of them missing: no quest is offered and everything else works."));
            warGiverJobs = Sync(config.Bind(s, "GiverJobs", "Board, Hireling, Weaponsmith, Armorer, Bowyer",
                "Who offers the quests: 'Board' is the quest mod's notice board (placed by an admin); the rest are Peons and Peasants jobs. Comma separated."));
            warZoneKills = Sync(config.Bind(s, "ZoneKills", 10, new ConfigDescription("Zone hunts: creatures to kill inside the territory.", new AcceptableValueRange<int>(1, 500))));
            warKillRange = Sync(config.Bind(s, "KillCreditRange", 100, new ConfigDescription("Zone hunts: metres from where a creature died; every connected player within it is counted.", new AcceptableValueRange<int>(5, 400))));
            warZoneOutposts = Sync(config.Bind(s, "ZoneOutposts", 8, new ConfigDescription("Zone hunts: how many capturable outposts get one (lowest numbers first). 0: none.", new AcceptableValueRange<int>(0, 50))));
            warZoneTerritories = Sync(config.Bind(s, "ZoneTerritories", "", "Zone hunts: other territories that get one as well, by name or number, comma separated (as TerroritySmellatory lists them)."));

            ConfigEntry<int> Coins(string key, int coins) => Sync(config.Bind(s, "Coins" + key, coins,
                new ConfigDescription("Coins paid once the quest is done. At most the quest mod's Outside Quest Coin Ceiling (default 1000), or that quest is switched off.", new AcceptableValueRange<int>(0, 1000))));
            _payCapAny = Coins("TakeAny", 100); _payCapHeld = Coins("TakeHeld", 250); _payCapWeek = Coins("ThreeInAWeek", 500); _payFound = Coins("Found", 100);
            _payHuntFind = Coins("FindCamp", 100); _payHuntTake = Coins("FindAndTake", 250); _payHuntBiome = Coins("FindInBiome", 100);
            _payConquestCamp = Coins("ConquerCamp", 250); _payConquestBiome = Coins("ConquerInBiome", 250); _payZone = Coins("ZoneHunt", 100);
        }

        internal static War.Pay ReadPay() => new War.Pay
        {
            CapAny = _payCapAny.Value, CapHeld = _payCapHeld.Value, CapWeek = _payCapWeek.Value, Found = _payFound.Value, HuntFind = _payHuntFind.Value, HuntTake = _payHuntTake.Value,
            HuntBiome = _payHuntBiome.Value, ConquestCamp = _payConquestCamp.Value, ConquestBiome = _payConquestBiome.Value, Zone = _payZone.Value
        };

        internal static War.CatalogSettings ReadWarSettings()
        {
            var s = new War.CatalogSettings { ZoneKills = warZoneKills.Value, KillCreditMetres = warKillRange.Value, GiverJobs = new List<string>() };
            foreach (string part in (warGiverJobs.Value ?? "").Split(','))
            {
                string j = part.Trim();
                if (j.Length > 0 && j.IndexOf('@') < 0 && j.IndexOf(' ') < 0) s.GiverJobs.Add(j);
            }
            if (s.GiverJobs.Count == 0) s.GiverJobs.Add("Board");
            return s;
        }
    }
}
