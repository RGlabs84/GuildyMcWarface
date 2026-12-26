using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GuildyMcWarface.Sides
{
    // WHO BELONGS TO WHICH SIDE: one file per world, BepInEx/config/GuildyMcWarface/worlds/<world>.sides.json. The server alone writes and reads it.
    //
    // A side belongs to an ACCOUNT (the platform id the server reads off the connection, "Steam_7656..."), never to a character: every character of an
    // account lands on the same side. The characters are kept because Guilds keeps its members by account AND character name.
    //
    // The world's own id is in the file: a new world with the same name is a new season, and the old file goes to the archive.
    public sealed class SideStore
    {
        public const int Format = 1;

        public sealed class Account
        {
            public Side Side;
            public DateTime Since, Seen;
            public string How = "portal";
            public readonly SortedSet<string> Characters = new SortedSet<string>(StringComparer.Ordinal);
        }

        public string World = "";
        public long WorldUid;
        public int Season = 1;
        public DateTime Started;
        public readonly SortedDictionary<string, Account> Accounts = new SortedDictionary<string, Account>(StringComparer.Ordinal);
        public bool Dirty { get; private set; }

        public static SideStore Fresh(string world, long worldUid, int season, DateTime now) =>
            new SideStore { World = world ?? "", WorldUid = worldUid, Season = Math.Max(1, season), Started = now, Dirty = true };

        public Side SideOf(string account) => account != null && Accounts.TryGetValue(account, out Account a) ? a.Side : Side.None;

        public void Assign(string account, Side side, string character, string how, DateTime now)
        {
            if (string.IsNullOrEmpty(account)) return;
            if (side == Side.None) { if (Accounts.Remove(account)) Dirty = true; return; }
            if (!Accounts.TryGetValue(account, out Account a)) Accounts[account] = a = new Account { Seen = now };
            if (a.Side != side) { a.Side = side; a.Since = now; a.How = how ?? "portal"; }
            Dirty = true;
            if (character != null) See(account, character, now);
        }

        /// <summary>An account is on the server now, with this character. True when the character is new to the account (its guild needs it).
        /// An account with no side is not kept.</summary>
        public bool See(string account, string character, DateTime now)
        {
            if (account == null || !Accounts.TryGetValue(account, out Account a)) return false;
            if (now - a.Seen >= TimeSpan.FromMinutes(1) || now < a.Seen) { a.Seen = now; Dirty = true; }
            if (string.IsNullOrEmpty(character) || !a.Characters.Add(character)) return false;
            Dirty = true;
            return true;
        }

        /// <summary>The accounts of a side that were on in the last days (that is what "even" is measured by).</summary>
        public int Count(Side side, double days, DateTime now)
        {
            int n = 0;
            foreach (Account a in Accounts.Values)
                if (a.Side == side && (now - a.Seen).TotalDays <= days) n++;
            return n;
        }

        public int Total(Side side)
        {
            int n = 0;
            foreach (Account a in Accounts.Values) if (a.Side == side) n++;
            return n;
        }

        private static string Iso(DateTime t) => t.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        private static DateTime Time(JToken t)
        {
            if (t == null || t.Type != JTokenType.String ||
                !DateTime.TryParse((string)t, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime d))
                throw new InvalidDataException("a time is missing or cannot be read");
            return d;
        }

        public string ToJson()
        {
            var accounts = new JObject();
            foreach (var kv in Accounts)
                accounts[kv.Key] = new JObject
                {
                    ["side"] = SideRules.Key(kv.Value.Side), ["since"] = Iso(kv.Value.Since), ["seen"] = Iso(kv.Value.Seen), ["how"] = kv.Value.How,
                    ["characters"] = new JArray(new List<string>(kv.Value.Characters).ToArray())
                };
            return new JObject
            {
                ["format"] = Format, ["world"] = World, ["world_uid"] = WorldUid.ToString(CultureInfo.InvariantCulture), ["season"] = Season,
                ["started"] = Iso(Started), ["accounts"] = accounts
            }.ToString();
        }

        /// <summary>Throws on anything it does not understand: the caller then leaves the file alone and keeps the gates shut. A side store that is
        /// half read would throw players out of their side.</summary>
        public static SideStore FromJson(string text)
        {
            JObject root = Json.Object(text);
            if ((int?)root["format"] != Format) throw new InvalidDataException("not a format-" + Format + " side file");
            var s = new SideStore
            {
                World = (string)root["world"] ?? "", Season = Math.Max(1, (int?)root["season"] ?? 1), Started = Time(root["started"]),
                WorldUid = long.Parse((string)root["world_uid"] ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture)
            };
            if (!(root["accounts"] is JObject accounts)) throw new InvalidDataException("no 'accounts'");
            foreach (var kv in accounts)
            {
                Side side = kv.Value is JObject ? SideRules.Parse((string)kv.Value["side"]) : Side.None;
                if (side == Side.None) throw new InvalidDataException("account '" + kv.Key + "' has no side");
                var a = new Account { Side = side, Since = Time(kv.Value["since"]), Seen = Time(kv.Value["seen"]), How = (string)kv.Value["how"] ?? "portal" };
                if (kv.Value["characters"] is JArray names)
                    foreach (JToken n in names) if (n.Type == JTokenType.String && ((string)n).Length > 0) a.Characters.Add((string)n);
                s.Accounts[kv.Key] = a;
            }
            return s;
        }

        public void Save(string path)
        {
            Files.WriteWhole(path, ToJson());
            Dirty = false;
        }
    }

    internal static class Json
    {
        /// <summary>A JSON object with its dates left as text (Newtonsoft otherwise turns them into its own).</summary>
        public static JObject Object(string text)
        {
            using (var r = new JsonTextReader(new StringReader(text ?? "")) { DateParseHandling = DateParseHandling.None })
            {
                JObject o = JObject.Load(r);
                while (r.Read()) if (r.TokenType != JsonToken.Comment) throw new InvalidDataException("text after the JSON object");
                return o;
            }
        }
    }

    public static class Files
    {
        /// <summary>Written whole beside the file and then put in its place, so a crash never leaves half a file. UTF-8, no byte-order mark.</summary>
        public static void WriteWhole(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        public static string SafeName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = (name ?? "").Replace(c, '_');
            return string.IsNullOrEmpty(name) ? "world" : name;
        }

        /// <summary>
        /// Copies the files that exist into a new folder &lt;root&gt;/&lt;stamp&gt; and checks every copy byte for byte. Throws when anything is not
        /// there as it should be; the caller then changes nothing. Never deletes and never overwrites.
        /// </summary>
        public static string Archive(string root, string stamp, IEnumerable<KeyValuePair<string, string>> filesAndNames, string note)
        {
            string dir = Path.Combine(root, SafeName(stamp));
            for (int i = 2; Directory.Exists(dir); i++) dir = Path.Combine(root, SafeName(stamp) + "-" + i.ToString(CultureInfo.InvariantCulture));
            Directory.CreateDirectory(dir);
            var said = new StringBuilder(note ?? "").Append('\n');
            foreach (var kv in filesAndNames)
            {
                if (!File.Exists(kv.Key)) { said.Append("not there: ").Append(kv.Value).Append('\n'); continue; }
                string to = Path.Combine(dir, kv.Value);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                byte[] bytes = File.ReadAllBytes(kv.Key);
                File.WriteAllBytes(to, bytes);
                byte[] back = File.ReadAllBytes(to);
                bool same = back.Length == bytes.Length;
                for (int i = 0; same && i < bytes.Length; i++) same = back[i] == bytes[i];
                if (!same) throw new IOException("the copy of " + kv.Value + " is not the same as the file");
                said.Append("kept: ").Append(kv.Value).Append(" (").Append(bytes.Length.ToString(CultureInfo.InvariantCulture)).Append(" bytes)\n");
            }
            File.WriteAllText(Path.Combine(dir, "why.txt"), said.ToString(), new UTF8Encoding(false));
            return dir;
        }
    }
}
