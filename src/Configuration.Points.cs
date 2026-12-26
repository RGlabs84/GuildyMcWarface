using BepInEx.Configuration;

namespace GuildyMcWarface
{
    // The season's points (DESIGN.md part D): passes and outposts from points.json, in two-sides mode only. Without that file nothing of this exists.
    public static partial class Configuration
    {
        public static ConfigEntry<int> pointsPassPlayers;
        public static ConfigEntry<float> pointsGraceMinutes, pointsResetMin, pointsResetMax, pointsBehindPercent, pointsBehindMost;
        public static ConfigEntry<bool> pointsOutpostsNeedBoth, pointsOutpostsBehind;

        static partial void BindPoints(ConfigFile config)
        {
            const string s = "6 - Season Points";
            pointsPassPlayers = Sync(config.Bind(s, "PassPlayersPerSide", 2,
                new ConfigDescription("A pass can only be taken while at least this many accounts of BOTH sides are on. A capture that already runs is not stopped. 0: no such rule.", new AcceptableValueRange<int>(0, 50))));
            pointsGraceMinutes = Sync(config.Bind(s, "StillCountsMinutes", 10f,
                new ConfigDescription("Whoever left less than this many minutes ago still counts for that, so that logging off does not close a pass at once. 0: only who is on now.", new AcceptableValueRange<float>(0f, 120f))));
            pointsResetMin = Sync(config.Bind(s, "PassResetHoursMin", 4f,
                new ConfigDescription("Every pass goes back to nobody after a time drawn anew each time between these two, in real hours, also with nobody on and while the server is off. Each pass has its own clock.", new AcceptableValueRange<float>(0.05f, 336f))));
            pointsResetMax = Sync(config.Bind(s, "PassResetHoursMax", 6f,
                new ConfigDescription("The longest it can take. 0: passes never go back by themselves.", new AcceptableValueRange<float>(0f, 336f))));
            pointsBehindPercent = Sync(config.Bind(s, "BehindFasterPercent", 15f,
                new ConfigDescription("The side that holds fewer points takes a pass this many percent faster for each point it is behind. 0: no such rule.", new AcceptableValueRange<float>(0f, 200f))));
            pointsBehindMost = Sync(config.Bind(s, "BehindFastestTimes", 2f,
                new ConfigDescription("...but never more than this many times as fast.", new AcceptableValueRange<float>(1f, 10f))));
            pointsOutpostsNeedBoth = Sync(config.Bind(s, "OutpostsNeedBothSides", false, "The rule of PassPlayersPerSide for the season's ordinary outposts too."));
            pointsOutpostsBehind = Sync(config.Bind(s, "OutpostsBehindFaster", true, "The rule of BehindFasterPercent for the season's ordinary outposts too."));
        }
    }
}
