using BepInEx.Configuration;

namespace GuildyMcWarface
{
    // The cloth painter's server setting (B19). Synced and locked to the server's value like every setting of the kit (B13):
    // the painter has no client-only option, no key binding and no saved window position (the owner, 2026-12-06: "all
    // options should be server sync'ed and server authoritive"). It opens with the game's own keys on the piece.
    public static partial class Configuration
    {
        public static ConfigEntry<bool> painterEnabled;

        static partial void BindPainter(ConfigFile config)
        {
            painterEnabled = Sync(config.Bind("5 - Painter", "Enabled", true,
                "If true, a builder with no guild (or an admin) can paint the cloth of a standard, tent, bedroll, supply cache or pennant line: Use on the standard, tents and pennants, Shift + Use on the bedroll and supply cache. With the capture rule of TerroritySmellatory on the server, the guildless holder of an outpost can paint its standard and the cloth that follows it too, and their own saved design goes up on a standard they have just taken. The design is saved on the piece and remembered as the player's own for the next cloth piece they build. If false, nobody can open the painter or apply a design, and new pieces are not stamped; designs already painted stay as they are."));
        }
    }
}
