using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;

namespace GuildyMcWarface.Sides
{
    /// <summary>A place in the world. No Y in the file: the ground there is looked up (HasY false).</summary>
    public sealed class Spot
    {
        public float X, Y, Z, Yaw;
        public bool HasY;

        public bool Same(Spot o) => o != null && Near(X, o.X) && Near(Z, o.Z) && Near(Yaw, o.Yaw) && HasY == o.HasY && (!HasY || Near(Y, o.Y));
        private static bool Near(float a, float b) => Math.Abs(a - b) < 0.05f;
        public static bool Same(Spot a, Spot b) => a == null ? b == null : a.Same(b);
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:0.#}, {1}, {2:0.#})", X, HasY ? Y.ToString("0.#", CultureInfo.InvariantCulture) : "ground", Z);
    }

    public sealed class SideDef
    {
        public string GuildName = "", Colour = "", Description = "";
        public int Icon = 1;
        /// <summary>The guild's number when this mod makes the guild; 0: the next free one. TerroritySmellatory keeps an outpost's holder by it.</summary>
        public int GuildId;
        public Spot Gate, Home;
    }

    // THE SEASON'S SETUP: BepInEx/config/GuildyMcWarface/two-sides.json, written by a script or by the admin commands, read by the server only (and
    // read again within a few seconds of a change). Format in DESIGN.md part C.
    public sealed class SideSetup
    {
        public const int Format = 1;
        public const string RedColour = "#FF4A3D", BlueColour = "#6AA0FF";      // Lords & Ladies' plate colours (Reputation/Rules/ReputationTitles.cs:122-124)
        public const float MaxCoordinate = 30000f;

        public readonly SideDef Red = new SideDef { GuildName = "Red", Colour = RedColour, GuildId = 1 };
        public readonly SideDef Blue = new SideDef { GuildName = "Blue", Colour = BlueColour, GuildId = 2 };

        public SideDef Of(Side s) => s == Side.Red ? Red : s == Side.Blue ? Blue : null;

        /// <summary>Reads the file's text. A broken value is said in problems and its default used; a file that is no JSON at all throws.</summary>
        public static SideSetup FromJson(string text, List<string> problems)
        {
            JObject root = Json.Object(text);
            if ((int?)root["format"] != Format) throw new InvalidDataException("not a format-" + Format + " two-sides file");
            var s = new SideSetup();
            foreach (Side side in SideRules.Both)
            {
                string key = SideRules.Key(side);
                if (!(root[key] is JObject o)) { problems.Add("'" + key + "' is missing"); continue; }
                SideDef d = s.Of(side);
                if (o["guild"] is JObject g)
                {
                    string name = ((string)g["name"] ?? "").Trim();
                    if (GoodName(name)) d.GuildName = name; else problems.Add($"{key}.guild.name '{name}' cannot be used (1 to 32 letters, digits, spaces, - _ or ')");
                    string hex = SideRules.Hex((string)g["color"]);
                    if (hex != null) d.Colour = hex; else if (g["color"] != null) problems.Add($"{key}.guild.color is not a colour (#RRGGBB)");
                    d.Icon = Whole(g["icon"], d.Icon, 1, 999, key + ".guild.icon", problems);
                    d.GuildId = Whole(g["id"], d.GuildId, 0, int.MaxValue, key + ".guild.id", problems);
                    d.Description = (string)g["description"] ?? "";
                }
                d.Gate = ReadSpot(o["portal"], key + ".portal", problems);
                d.Home = ReadSpot(o["home"], key + ".home", problems);
            }
            if (string.Equals(s.Red.GuildName, s.Blue.GuildName, StringComparison.OrdinalIgnoreCase))
            {
                problems.Add("both guilds have the same name: 'Red' and 'Blue' are used");
                s.Red.GuildName = "Red"; s.Blue.GuildName = "Blue";
            }
            if (s.Red.GuildId != 0 && s.Red.GuildId == s.Blue.GuildId) { problems.Add("both guilds have the same id: the blue one takes the next free number"); s.Blue.GuildId = 0; }
            return s;
        }

        private static int Whole(JToken t, int fallback, int min, int max, string what, List<string> problems)
        {
            if (t == null || t.Type == JTokenType.Null) return fallback;
            if (t.Type == JTokenType.Integer && (long)t >= min && (long)t <= max) return (int)t;
            problems.Add(what + " is not a whole number from " + min.ToString(CultureInfo.InvariantCulture) + " up");
            return fallback;
        }

        /// <summary>Guilds takes the name as a file name and checks its letters (Guilds 1.1.14, Tools.ValidateChar); this is a little stricter.</summary>
        public static bool GoodName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 32 || name != name.Trim()) return false;
            foreach (char c in name) if (!char.IsLetterOrDigit(c) && c != ' ' && c != '-' && c != '_' && c != '\'') return false;
            return true;
        }

        private static Spot ReadSpot(JToken t, string what, List<string> problems)
        {
            if (t == null || t.Type == JTokenType.Null) return null;
            bool ok = t is JObject;
            float N(string k, bool needed)
            {
                JToken v = ok ? t[k] : null;
                if (v == null || v.Type == JTokenType.Null) { if (needed) ok = false; return 0f; }
                if (v.Type != JTokenType.Float && v.Type != JTokenType.Integer) { ok = false; return 0f; }
                double d = (double)v;
                if (double.IsNaN(d) || Math.Abs(d) > MaxCoordinate) { ok = false; return 0f; }
                return (float)d;
            }
            var s = new Spot { X = N("x", true), Z = N("z", true), Y = N("y", false), Yaw = N("yaw", false) };
            if (!ok) { problems.Add(what + " needs numbers for x and z (y and yaw may be left out); it is not used"); return null; }
            JToken y = t["y"];
            s.HasY = y != null && y.Type != JTokenType.Null;
            return s;
        }

        private static JToken Write(Spot s)
        {
            if (s == null) return JValue.CreateNull();
            JToken R(float f) => new JValue(Math.Round((double)f, 2));
            return new JObject { ["x"] = R(s.X), ["y"] = s.HasY ? R(s.Y) : JValue.CreateNull(), ["z"] = R(s.Z), ["yaw"] = R(s.Yaw) };
        }

        public string ToJson()
        {
            var root = new JObject { ["format"] = Format };
            foreach (Side side in SideRules.Both)
            {
                SideDef d = Of(side);
                root[SideRules.Key(side)] = new JObject
                {
                    ["guild"] = new JObject { ["name"] = d.GuildName, ["color"] = d.Colour, ["icon"] = d.Icon, ["id"] = d.GuildId, ["description"] = d.Description },
                    ["portal"] = Write(d.Gate),
                    ["home"] = Write(d.Home)
                };
            }
            return root.ToString();
        }
    }
}
