using System;

namespace GuildyMcWarface.Sides
{
    /// <summary>The two sides of two-sides mode. The numbers are saved on a gate's ZDO and sent over the wire: never renumber.</summary>
    public enum Side
    {
        None = 0,
        Red = 1,
        Blue = 2
    }

    /// <summary>What the server answers to a player at a gate. Sent over the wire: never renumber.</summary>
    public enum Verdict
    {
        /// <summary>Two-sides mode is off, or something it needs is missing (Guilds, a home): nothing happens to the player.</summary>
        NotReady = 0,
        /// <summary>The player already belongs to this gate's side: sent home.</summary>
        Home = 1,
        /// <summary>The player had no side: the account now belongs to this one, and is sent home.</summary>
        Joined = 2,
        /// <summary>The account belongs to the other side.</summary>
        OtherSide = 3,
        /// <summary>This side leads by too many accounts just now.</summary>
        Closed = 4,
        /// <summary>The server does not see the player's character at this gate.</summary>
        TooFar = 5
    }

    // THE RULES OF TWO-SIDES MODE, with no game in them (tests/sides-offline checks every line of this file).
    public static class SideRules
    {
        public const string RedKey = "red", BlueKey = "blue";
        public static readonly Side[] Both = { Side.Red, Side.Blue };

        public static Side Other(Side s) => s == Side.Red ? Side.Blue : s == Side.Blue ? Side.Red : Side.None;

        public static string Key(Side s) => s == Side.Red ? RedKey : s == Side.Blue ? BlueKey : "none";

        public static Side Parse(string text)
        {
            string t = (text ?? "").Trim();
            if (string.Equals(t, RedKey, StringComparison.OrdinalIgnoreCase)) return Side.Red;
            if (string.Equals(t, BlueKey, StringComparison.OrdinalIgnoreCase)) return Side.Blue;
            return Side.None;
        }

        public static bool IsSide(int n) => n == (int)Side.Red || n == (int)Side.Blue;

        /// <summary>
        /// Whether a side takes new accounts: it is shut as soon as it leads by MORE than maxLead accounts (the owner, 2026-12-26: "no more that 3-4 on
        /// 1 side or the other"). So with 3 the last one let in makes the lead 4, and then the gate is shut until the other side catches up.
        /// </summary>
        public static bool GateOpen(Side gate, int red, int blue, int maxLead)
        {
            int lead = gate == Side.Red ? red - blue : gate == Side.Blue ? blue - red : int.MaxValue;
            return lead <= Math.Max(0, maxLead);
        }

        /// <summary>The whole decision at a gate, for an account whose side is known (None: it has none yet).</summary>
        public static Verdict Decide(Side account, Side gate, int red, int blue, int maxLead)
        {
            if (gate != Side.Red && gate != Side.Blue) return Verdict.NotReady;
            if (account == gate) return Verdict.Home;                 // always, however many the side has
            if (account != Side.None) return Verdict.OtherSide;
            return GateOpen(gate, red, blue, maxLead) ? Verdict.Joined : Verdict.Closed;
        }

        /// <summary>Flat distance (height ignored).</summary>
        public static bool Within(float ax, float az, float bx, float bz, float metres)
        {
            float dx = ax - bx, dz = az - bz;
            return dx * dx + dz * dz <= metres * metres;
        }

        /// <summary>"RRGGBB" or "#RRGGBB" (any case) as "#RRGGBB"; null when it is not a colour.</summary>
        public static string Hex(string text)
        {
            string t = (text ?? "").Trim().TrimStart('#');
            if (t.Length != 6) return null;
            foreach (char c in t)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return null;
            return "#" + t.ToUpperInvariant();
        }
    }
}
