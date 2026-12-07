using BepInEx.Configuration;

namespace GuildyMcWarface
{
    // The outpost colour's one setting (DESIGN.md B16.1; OutpostColours.cs). Bound through Sync(), like every setting of this
    // mod: synced and locked to the server's value.
    public static partial class Configuration
    {
        // 30 m by default (the owner, 2026-12-06: "radius 30m(configable)"; the first build had 25).
        // The top of the range is one zone (64 m). A client knows only the instances loaded round its player: at the
        // game's default simulation distance that is at least 64 m in every direction, at the smallest 32 m, so with
        // 30 m a piece beside the player always has its standard loaded whatever the simulation distance.
        public const float DefaultOutpostRadius = 30f;
        public const float MaxOutpostRadius = 64f;

        public static ConfigEntry<float> outpostRadius;

        static partial void BindOutpost(ConfigFile config)
        {
            outpostRadius = Sync(config.Bind("2 - Outpost Standard", "OutpostRadius", DefaultOutpostRadius,
                new ConfigDescription("A tent, bedroll, supply cache or pennant line standing within this many metres of a standing Outpost Standard (measured flat, height ignored) shows the standard's colour instead of its own, and follows it when the standard is recoloured or replaced (an outpost changing hands). The nearest standard wins; a standard always shows its own colour. Nothing is saved on the pieces: once the standard is gone each shows its own colour again. 0 turns this off.",
                    new AcceptableValueRange<float>(0f, MaxOutpostRadius))));
        }
    }
}
