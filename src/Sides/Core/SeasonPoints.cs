using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;

namespace GuildyMcWarface.Sides
{
    public enum PointKind { Pass = 1, Outpost = 2 }

    /// <summary>One point of the season to fight over, as the season's file names it.</summary>
    public sealed class PointDef
    {
        public string Name = "";
        public PointKind Kind;
        public float X, Z, Yaw;

        public bool SamePlace(PointDef o) => o != null && Math.Abs(X - o.X) < 0.1f && Math.Abs(Z - o.Z) < 0.1f && Math.Abs(Yaw - o.Yaw) < 0.1f;
        public static string Key(PointKind k) => k == PointKind.Pass ? "pass" : "outpost";
    }

    // THE SEASON'S POINTS: BepInEx/config/GuildyMcWarface/points.json, written by a script, read by the server only (and again within a few seconds of a
    // change). Format in DESIGN.md part D.
    public sealed class PointsFile
    {
        public const int Format = 1, MaxPoints = 100;
        public readonly List<PointDef> Points = new List<PointDef>();

        /// <summary>Every entry could be read. Only then does a point that is no longer in the file go: a slip of the pen must not take one away.</summary>
        public bool Clean = true;

        /// <summary>Throws on a file that is no points file at all; says every broken entry in problems and leaves it out.</summary>
        public static PointsFile FromJson(string text, List<string> problems)
        {
            JObject root = Json.Object(text);
            if ((int?)root["format"] != Format) throw new InvalidDataException("not a format-" + Format + " points file");
            if (!(root["points"] is JArray list)) throw new InvalidDataException("'points' is not a list");
            var f = new PointsFile();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Bad(string what) { problems.Add(what); f.Clean = false; }
            for (int i = 0; i < list.Count; i++)
            {
                string at = "point " + (i + 1).ToString(CultureInfo.InvariantCulture);
                if (!(list[i] is JObject o)) { Bad(at + " is not { }"); continue; }
                var p = new PointDef { Name = (o["name"]?.Type == JTokenType.String ? (string)o["name"] : "").Trim() };
                if (!SideSetup.GoodName(p.Name)) { Bad($"{at}: the name '{p.Name}' cannot be used (1 to 32 letters, digits, spaces, - _ or ')"); continue; }
                at += " (" + p.Name + ")";
                if (names.Contains(p.Name)) { Bad(at + ": a point before it has the same name"); continue; }
                string kind = o["kind"]?.Type == JTokenType.String ? (string)o["kind"] : "";
                if (string.Equals(kind, "pass", StringComparison.OrdinalIgnoreCase)) p.Kind = PointKind.Pass;
                else if (string.Equals(kind, "outpost", StringComparison.OrdinalIgnoreCase)) p.Kind = PointKind.Outpost;
                else { Bad(at + ": 'kind' is \"pass\" or \"outpost\""); continue; }
                if (!Number(o["x"], true, out p.X) || !Number(o["z"], true, out p.Z) || !Number(o["yaw"], false, out p.Yaw)) { Bad(at + " needs numbers for x and z (yaw may be left out)"); continue; }
                if (f.Points.Count >= MaxPoints) { Bad("more than " + MaxPoints + " points"); break; }
                names.Add(p.Name);
                f.Points.Add(p);
            }
            return f;
        }

        private static bool Number(JToken t, bool needed, out float f)
        {
            f = 0f;
            if (t == null || t.Type == JTokenType.Null) return !needed;
            if (t.Type != JTokenType.Float && t.Type != JTokenType.Integer) return false;
            double d = (double)t;
            if (double.IsNaN(d) || Math.Abs(d) > SideSetup.MaxCoordinate) return false;
            f = (float)d;
            return true;
        }
    }

    /// <summary>What the server knows of the points of this world: which territory each is, and when a pass goes back to nobody.
    /// worlds/&lt;world&gt;.points.json; the server alone writes it.</summary>
    public sealed class PointsStore
    {
        public const int Format = 1;

        public sealed class Point
        {
            public PointDef Def;
            public int Territory;
            /// <summary>When it goes back to nobody (UTC); null: no clock runs.</summary>
            public DateTime? Due;
        }

        public long WorldUid;
        public readonly List<Point> Points = new List<Point>();

        public Point Find(string name) => Points.Find(p => string.Equals(p.Def.Name, name, StringComparison.OrdinalIgnoreCase));
        public Point Of(int territory) => territory == 0 ? null : Points.Find(p => p.Territory == territory);

        public string ToJson()
        {
            var list = new JArray();
            foreach (Point p in Points)
                list.Add(new JObject
                {
                    ["name"] = p.Def.Name, ["kind"] = PointDef.Key(p.Def.Kind), ["x"] = Math.Round((double)p.Def.X, 2), ["z"] = Math.Round((double)p.Def.Z, 2), ["yaw"] = Math.Round((double)p.Def.Yaw, 2),
                    ["territory"] = p.Territory, ["nobodys_at"] = p.Due.HasValue ? p.Due.Value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) : null
                });
            return new JObject { ["format"] = Format, ["world_uid"] = WorldUid.ToString(CultureInfo.InvariantCulture), ["points"] = list }.ToString();
        }

        /// <summary>Throws on anything it does not understand: the caller then leaves the file alone.</summary>
        public static PointsStore FromJson(string text)
        {
            JObject root = Json.Object(text);
            var s = new PointsStore { WorldUid = long.Parse((string)root["world_uid"] ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture) };
            var problems = new List<string>();
            PointsFile f = PointsFile.FromJson(text, problems);
            if (problems.Count > 0) throw new InvalidDataException(string.Join("; ", problems.ToArray()));
            foreach (JToken o in (JArray)root["points"])
            {
                var p = new Point { Def = f.Points[s.Points.Count], Territory = (int?)o["territory"] ?? 0 };
                if (o["nobodys_at"] != null && o["nobodys_at"].Type == JTokenType.String)
                {
                    if (!DateTime.TryParse((string)o["nobodys_at"], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime d)) throw new InvalidDataException("a time cannot be read");
                    p.Due = d;
                }
                s.Points.Add(p);
            }
            return s;
        }
    }

    // THE CLOCK OF A PASS (the owner, 2026-12-26: "passes reset every 4-6 hours even with no one on"). Real time, written down as a moment in UTC, so it
    // runs on an empty server and while the server is off.
    public static class PassClock
    {
        /// <summary>A moment between now + min and now + max hours. <paramref name="random"/> is 0 to 1.</summary>
        public static DateTime Draw(DateTime now, double minHours, double maxHours, double random)
        {
            double a = Math.Max(0.01, Math.Min(minHours, maxHours)), b = Math.Max(a, Math.Max(minHours, maxHours));
            return now.AddHours(a + (b - a) * Math.Min(1.0, Math.Max(0.0, random)));
        }

        /// <summary>What a look at the clock says.</summary>
        public enum Say { Wait, Reset, DrawAgain }

        /// <summary>
        /// Reset once the moment has come, however long ago (the server was off): once, not once for every time it missed. No moment, or one further off than the
        /// longest wait there is (the computer's clock was set back, or the setting made shorter): a new one is drawn, and nobody loses anything.
        /// </summary>
        public static Say Look(DateTime? due, DateTime now, double minHours, double maxHours)
        {
            if (!due.HasValue || due.Value > now.AddHours(Math.Max(minHours, maxHours)).AddMinutes(1)) return Say.DrawAgain;
            return now >= due.Value ? Say.Reset : Say.Wait;
        }
    }

    public static class PointRules
    {
        /// <summary>Enough of both sides are on. 0 or less: the rule is off.</summary>
        public static bool EnoughOn(int red, int blue, int perSide) => perSide <= 0 || (red >= perSide && blue >= perSide);

        /// <summary>How many times as fast a side takes a point: so many percent for each point it holds fewer than the other side, never more than the limit;
        /// 1 for the side that is level or ahead.</summary>
        public static float Speed(int mine, int theirs, float percentPerPoint, float most)
        {
            int behind = theirs - mine;
            if (behind <= 0 || !(percentPerPoint > 0f)) return 1f;
            return Math.Min(Math.Max(1f, most), 1f + behind * percentPerPoint / 100f);
        }

        /// <summary>How many accounts of a side count as on: those here now, and those that left less than the grace ago.</summary>
        public static int On(SideStore store, Side side, HashSet<string> here, double graceMinutes, DateTime now)
        {
            int n = 0;
            foreach (var kv in store.Accounts)
                if (kv.Value.Side == side && (here.Contains(kv.Key) || (graceMinutes > 0 && now >= kv.Value.Seen && (now - kv.Value.Seen).TotalMinutes < graceMinutes))) n++;
            return n;
        }
    }
}
