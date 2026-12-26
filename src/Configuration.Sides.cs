using BepInEx.Configuration;
using ServerSync;

namespace GuildyMcWarface
{
    // Two-sides mode (DESIGN.md part C). Off by default. Synced and locked to the server's value, like every setting of this mod.
    // The guilds' names and colours, the gates and the homes are in two-sides.json beside the server's own files: a script writes them for a season.
    public static partial class Configuration
    {
        private const string SidesSection = "4 - Two Sides";

        public static ConfigEntry<bool> twoSides, sidesOnlyGates, sidesHomeSpawn, sidesColourNames;
        public static ConfigEntry<int> sidesMaxLead, sidesCountDays;

        /// <summary>What the server tells every game (Sides/Core/SideNews.cs). Written by the server only, read by it never.</summary>
        internal static CustomSyncedValue<string> sidesNews;

        static partial void BindSides(ConfigFile config)
        {
            twoSides = Sync(config.Bind(SidesSection, "Enabled", false,
                "Two fixed guilds instead of players' own: a player chooses a side by walking through one of two portals, and the side belongs to the account. Needs the Guilds mod. The guilds, portals and homes are set in config/GuildyMcWarface/two-sides.json or with the commands gmw_portal and gmw_home. Off: nothing of this exists."));
            sidesMaxLead = Sync(config.Bind(SidesSection, "MaxLead", 3,
                new ConfigDescription("A side takes nobody new while it leads by MORE than this many accounts. With 3, its portal shuts once it leads by 4. Whoever already belongs to a side always gets through their own portal.", new AcceptableValueRange<int>(0, 100))));
            sidesCountDays = Sync(config.Bind(SidesSection, "CountedDays", 7,
                new ConfigDescription("Counted for that are the accounts that were on in the last so many days, not everybody who ever chose and not who is on right now.", new AcceptableValueRange<int>(1, 365))));
            sidesOnlyGates = Sync(config.Bind(SidesSection, "OnlySidePortals", true,
                "While two-sides mode is on, the two portals of the sides are the only ones: players' own portals do not connect and are not in the hammer. Nothing is destroyed."));
            sidesHomeSpawn = Sync(config.Bind(SidesSection, "HomeSpawn", true,
                "While two-sides mode is on, a player with a side and no bed wakes at the home of their side instead of the start stones."));
            sidesColourNames = Sync(config.Bind(SidesSection, "ColourNames", true,
                "While two-sides mode is on, the name over a player's head has the colour of their side."));
            sidesNews = new CustomSyncedValue<string>(configSync, "gmw_sides", "");
        }
    }
}
