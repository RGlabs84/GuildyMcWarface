using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GuildyMcWarface.Sides
{
    // WHAT EVERY GAME IS TOLD, as one text in one synced value (ServerSync): is the mode on, the two sides with name, colour, gate and home, and which
    // account is on which side (the colour of a name; Guilds' own member list says the same). Only for showing things and for the home spawn: the server
    // never reads it back. A text of lines and tabs, so a player's game needs no JSON library for it.
    public sealed class SideNews
    {
        public const string Head = "gmw-sides-1";

        public sealed class One
        {
            public string Name = "", Colour = "";
            public bool Open, HasHome;
            public float X, Y, Z, Yaw;
        }

        public bool On, OnlyGates, ColourNames, HomeSpawn;
        public int Season;
        public readonly One Red = new One(), Blue = new One();
        public readonly Dictionary<string, Side> Accounts = new Dictionary<string, Side>(StringComparer.Ordinal);

        public One Of(Side s) => s == Side.Red ? Red : s == Side.Blue ? Blue : null;
        public Side SideOf(string account) => account != null && Accounts.TryGetValue(account, out Side s) ? s : Side.None;

        private static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
        private static string N(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);
        private static string B(bool b) => b ? "1" : "0";

        public string Write()
        {
            if (!On) return "";
            var sb = new StringBuilder(Head).Append('\n');
            sb.Append("mode\t").Append(Season.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(B(OnlyGates)).Append('\t').Append(B(ColourNames)).Append('\t').Append(B(HomeSpawn)).Append('\n');
            foreach (Side side in SideRules.Both)
            {
                One o = Of(side);
                sb.Append(SideRules.Key(side)).Append('\t').Append(Clean(o.Name)).Append('\t').Append(Clean(o.Colour)).Append('\t').Append(B(o.Open)).Append('\t').Append(B(o.HasHome))
                  .Append('\t').Append(N(o.X)).Append('\t').Append(N(o.Y)).Append('\t').Append(N(o.Z)).Append('\t').Append(N(o.Yaw)).Append('\n');
            }
            var ids = new List<string>(Accounts.Keys);
            ids.Sort(StringComparer.Ordinal);
            foreach (string id in ids) sb.Append("a\t").Append((int)Accounts[id]).Append('\t').Append(Clean(id)).Append('\n');
            return sb.ToString();
        }

        /// <summary>Never throws: a text it cannot read is "the mode is off".</summary>
        public static SideNews Read(string text)
        {
            var off = new SideNews();
            if (string.IsNullOrEmpty(text)) return off;
            try
            {
                string[] lines = text.Split('\n');
                if (lines[0] != Head) return off;
                var n = new SideNews();
                float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
                for (int i = 1; i < lines.Length; i++)
                {
                    string[] p = lines[i].Split('\t');
                    if (p[0] == "mode") { n.On = true; n.Season = int.Parse(p[1], CultureInfo.InvariantCulture); n.OnlyGates = p[2] == "1"; n.ColourNames = p[3] == "1"; n.HomeSpawn = p[4] == "1"; }
                    else if (p[0] == "a") { int s = int.Parse(p[1], CultureInfo.InvariantCulture); if (SideRules.IsSide(s)) n.Accounts[p[2]] = (Side)s; }
                    else
                    {
                        One o = n.Of(SideRules.Parse(p[0]));
                        if (o == null) continue;
                        o.Name = p[1]; o.Colour = SideRules.Hex(p[2]) ?? ""; o.Open = p[3] == "1"; o.HasHome = p[4] == "1";
                        o.X = F(p[5]); o.Y = F(p[6]); o.Z = F(p[7]); o.Yaw = F(p[8]);
                    }
                }
                return n.On ? n : off;
            }
            catch (Exception) { return off; }
        }
    }

    /// <summary>What the sign beside a side's portal says to one player: a key of this mod's words, and the name that goes into it.</summary>
    public static class SideSign
    {
        public static string Name(SideNews n, Side portal) => n.On ? n.Of(portal)?.Name ?? "" : "";

        public static string Line(SideNews n, Side own, Side portal, out string word)
        {
            word = "";
            SideNews.One one = n.Of(portal);
            if (!n.On || one == null || !one.HasHome) return "gmw_side_sign_shut";        // the server lets nobody through a portal without a home
            if (own == portal) return "gmw_side_sign_home";
            if (own != Side.None) return "gmw_side_sign_other";
            if (one.Open) { word = one.Name; return "gmw_side_sign_join"; }
            word = n.Of(SideRules.Other(portal)).Name;
            return "gmw_side_sign_closed";
        }
    }
}
