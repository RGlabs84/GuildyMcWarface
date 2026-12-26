using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using ServerSync;

namespace GuildyMcWarface
{
    // Every setting is synced and locked to the server's value (the owner, 2026-12-06: "all options should be server
    // sync'ed and server authoritive"; DESIGN.md B13). There is no client-only setting. Names and descriptions stay
    // English: they are file keys (9L trap 6).
    public static partial class Configuration
    {
        public static ConfigSync configSync = new ConfigSync(Plugin.PluginGUID)
        {
            DisplayName = Plugin.PluginName,
            CurrentVersion = Plugin.PluginVersion,
            MinimumRequiredVersion = Plugin.PluginVersion,
            // B2: the server and every player. A server that cannot resolve a piece's prefab destroys it for good.
            ModRequired = true,
        };

        public const string DefaultClothColour = "6E1F1C";       // oxblood (art/preview/final-v2/colour_proof.png)
        public const float DefaultStandardHealth = 20000f;      // the owner, 2026-12-06 ("20k hp"); the first build had 30000

        public static ConfigEntry<bool> lockConfiguration;
        public static ConfigEntry<bool> ownHammerTab;
        public static ConfigEntry<bool> guildColours;
        public static ConfigEntry<string> defaultClothColour;
        public static ConfigEntry<bool> playersMayBuildStandard;
        public static ConfigEntry<float> standardHealth;
        public static ConfigEntry<float> ladderBoost;
        public static ConfigEntry<int> spitMaxWood;
        public static ConfigEntry<int> spitSecondsPerWood;

        public static readonly Dictionary<string, ConfigEntry<string>> Cost = new Dictionary<string, ConfigEntry<string>>();
        public static readonly Dictionary<string, ConfigEntry<float>> HealthMultiplier = new Dictionary<string, ConfigEntry<float>>();

        /// <summary>Raised when any synced value changes: here, from the server at login, or live from an admin.</summary>
        public static event Action Changed;

        public static void Init(ConfigFile config)
        {
            lockConfiguration = config.Bind("0 - Server Sync", "LockConfiguration", true,
                "If true (default), every setting below is the server's value for everyone. This mod has no client-only setting. Turn off only for local testing.");
            configSync.AddLockingConfigEntry(lockConfiguration);

            ownHammerTab = Sync(config.Bind("1 - General", "OwnHammerTab", true,
                "Puts the kit's pieces in their own hammer tab (War Camp). If false, or if the tab cannot be made, they sit in the hammer's usual tabs."));
            guildColours = Sync(config.Bind("1 - General", "GuildColours", true,
                "A tent, bedroll, supply cache, pennant line or standard takes the colour of its builder's guild (the Guilds mod) at the moment it is built. If false, or the builder has no guild or the guild has no colour, DefaultClothColour is used."));
            defaultClothColour = Sync(config.Bind("1 - General", "DefaultClothColour", DefaultClothColour,
                "The cloth colour when no guild colour applies, as RRGGBB hex. Default 6E1F1C (oxblood). A value that is not a colour falls back to the default."));
            ladderBoost = Sync(config.Bind("1 - General", "WatchPlatformLadderBoost", 1f,
                new ConfigDescription("Scales the jump that carries a player up the watch platform's ladder (vanilla's own ladder mechanism). 1 is worked out from the game's gravity to land on the deck; raise it if players fall short, lower it if they overshoot. 0 turns the lift off.", new AcceptableValueRange<float>(0f, 3f))));

            playersMayBuildStandard = Sync(config.Bind("2 - Outpost Standard", "PlayersMayBuildIt", true,
                "If true, the standard is in the hammer and a player can found an outpost by building it. If false, only the server posts standards."));
            standardHealth = Sync(config.Bind("2 - Outpost Standard", "Health", DefaultStandardHealth,
                new ConfigDescription("The standard's health. The default, 20000, is about 7 minutes for one attacker with an iron sword or mace: 55 damage a swing and double on the third of a combo (read from the game's data), taken as about 50 damage a second kept up over time. Not yet timed in the game.", new AcceptableValueRange<float>(100f, 500000f))));

            foreach (PieceDef def in Kit.Defs)
            {
                string section = $"{(def.IsStandard ? 2 : 3)} - {def.DisplayName}";
                if (!def.IsStandard)
                {
                    section = "3 - " + def.DisplayName;
                    HealthMultiplier[def.Prefab] = Sync(config.Bind(section, "HealthMultiplier", def.HealthMultiplier,
                        new ConfigDescription($"This piece's health as a multiple of vanilla's {def.Donor}, whose health is read from the game at start. Default {def.HealthMultiplier:0.###}.", new AcceptableValueRange<float>(0.1f, 50f))));
                }
                Cost[def.Prefab] = Sync(config.Bind(section, "Cost", def.DefaultCost,
                    $"What it costs to build, as ItemPrefab:amount pairs separated by commas (at most 4). Default {def.DefaultCost}. A value with nothing usable in it falls back to the default, never to a free piece."));
            }

            // 0.3.0: the camp spit burns its own wood (vanilla's oven: 10 wood, 2000 s each, read from the game by tools/probe).
            spitMaxWood = Sync(config.Bind("3 - Camp Spit", "MaxWood", 10,
                new ConfigDescription("How much wood the camp spit holds. Vanilla's oven holds 10.", new AcceptableValueRange<int>(1, 50))));
            spitSecondsPerWood = Sync(config.Bind("3 - Camp Spit", "SecondsPerWood", 2000,
                new ConfigDescription("How many seconds one piece of wood lasts. The spit's small fire burns its wood whenever it has some, like a campfire. Vanilla's oven: 2000.", new AcceptableValueRange<int>(10, 20000))));

            // Settings of the outpost colour (Configuration.Outpost.cs) and of the painter (Configuration.Painter.cs), if those
            // files exist. Each binds through Sync(), like everything above: synced and locked to the server.
            BindOutpost(config);
            BindPainter(config);
            BindSides(config);       // 0.4.0, two-sides mode (Configuration.Sides.cs)
            BindWar(config);         // 0.4.0, war quests (Configuration.War.cs)
            BindPoints(config);      // 0.4.0, the season's points (Configuration.Points.cs)
        }

        static partial void BindOutpost(ConfigFile config);
        static partial void BindPainter(ConfigFile config);
        static partial void BindSides(ConfigFile config);
        static partial void BindWar(ConfigFile config);
        static partial void BindPoints(ConfigFile config);

        private static ConfigEntry<T> Sync<T>(ConfigEntry<T> entry)
        {
            configSync.AddConfigEntry(entry);
            entry.SettingChanged += (_, __) =>
            {
                try { Changed?.Invoke(); }
                catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: applying a changed setting failed (the old value stays in use): {ex.Message}"); }
            };
            return entry;
        }
    }
}
