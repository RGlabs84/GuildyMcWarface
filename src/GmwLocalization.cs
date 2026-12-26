using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using HarmonyLib;

namespace GuildyMcWarface
{
    // "9L" (libs-Tools/IMPLEMENTATIONS/9L-LOCALIZATION.md), the no-Jotunn form AwayFromHome and Njord use: every string a
    // player sees is a "$gmw_" token translated by Valheim's own Localization. A postfix on Localization.SetupLanguage
    // writes the English words first (for every key not already there) and the player's language on top; SetupLanguage
    // runs at start and on every language switch.
    //
    // Where a translation comes from (later wins, key by key):
    //   1. English, compiled in below: always there, so a token can never show as "[gmw_...]".
    //   2. Translations/<Language>/guildymcwarface.json, embedded in the DLL (English is the source file for translators).
    //   3. BepInEx/config/GuildyMcWarface/Translations/<Language>/*.json: fix a word or add a language without a rebuild.
    //      A broken file is a warning and is skipped.
    // Config names and descriptions and log lines stay English (9L trap 6). The mod sends no text to other players.
    public static class GmwText
    {
        // The English source. Translations/English/guildymcwarface.json must say exactly the same (tools/check_translations.py).
        public static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            { "gmw_tab", "War Camp" },
            { "gmw_standard_name", "Outpost Standard" },
            { "gmw_standard_desc", "The mark of an outpost. While it stands the ground is held; break it and the ground is anyone's to take." },
            { "gmw_wall_name", "Palisade Wall" },
            { "gmw_wall_desc", "Tarred logs, sharpened and lashed together. Two metres wide, and it snaps to the building grid." },
            { "gmw_gate_name", "Palisade Gate" },
            { "gmw_gate_desc", "A double gate of logs and iron bands, as wide as two palisade walls." },
            { "gmw_platform_name", "Watch Platform" },
            { "gmw_platform_desc", "A lookout on four legs with a ladder at the back. Stand it behind the wall." },
            { "gmw_barricade_name", "Spike Barricade" },
            { "gmw_barricade_desc", "Sharpened stakes lashed through a log. It blocks the way, and arrows pass over it." },
            { "gmw_wartent_name", "War Tent" },
            { "gmw_wartent_desc", "A wall tent of heavy canvas. Room for two bedrolls and a chest, and it shelters a sleeper." },
            { "gmw_commandtent_name", "Command Tent" },
            { "gmw_commandtent_desc", "The leader's pavilion, with a map table inside. Room for bedrolls, a supply cache and a war council." },
            { "gmw_bedroll_name", "Bedroll" },
            { "gmw_bedroll_desc", "A fur on a groundsheet. A bed for one: claim it, sleep in it, wake beside it." },
            { "gmw_cache_name", "Supply Cache" },
            { "gmw_cache_desc", "Crates and a barrel on a sledge, under a tarp. It holds as much as a reinforced chest." },
            { "gmw_rack_name", "Weapon Rack" },
            { "gmw_rack_desc", "Weapons and shields hang here, ready to hand, and stay while you are away." },
            { "gmw_brazier_name", "Signal Brazier" },
            { "gmw_brazier_desc", "An iron basket on a tripod. It burns coal, lights the camp and is seen from far off." },
            { "gmw_pennants_name", "Pennant Line" },
            { "gmw_pennants_desc", "Seven ragged pennants on a rope, strung between two posts." },
            // 0.3.0: the weapon rack's slots (src/WeaponRack.cs) and the camp spit
            { "gmw_rack_hover_aim", "Look at a slot" },
            { "gmw_rack_hover_take", "Take down" },
            { "gmw_rack_hover_hang", "Hang what you hold" },
            { "gmw_rack_hover_hotbar", "Hang an item from the hotbar" },
            { "gmw_rack_slot_weapon", "Empty weapon slot" },
            { "gmw_rack_slot_shield", "Empty shield slot" },
            { "gmw_rack_msg_no_weapon", "Hold the weapon you want to hang." },
            { "gmw_rack_msg_no_shield", "Hold the shield you want to hang." },
            { "gmw_rack_msg_cant_hang", "That cannot hang in this slot." },
            { "gmw_rack_msg_taken", "Something already hangs there." },
            { "gmw_rack_msg_empty", "That slot is already empty." },
            { "gmw_rack_msg_too_far", "Stand closer to the rack." },
            { "gmw_rack_msg_refused", "The rack did not take it." },
            { "gmw_rack_msg_gone", "The rack is not there any more." },
            { "gmw_rack_msg_no_answer", "The server did not answer: the item is back in your bag." },
            { "gmw_campspit_name", "Camp Spit" },
            { "gmw_campspit_desc", "A spit over a pan of embers that burns its own wood. It cooks under a tent's roof, where an open fire would choke." },

            // the cloth painter (B19): hover, messages, the window (src/PainterPanel.cs, src/Painter.cs)
            { "gmw_paint_hover", "Paint cloth" },
            { "gmw_paint_msg_painted", "Cloth painted." },
            { "gmw_paint_msg_reset", "Design taken off." },
            { "gmw_paint_msg_not_taken", "The piece did not take the paint. Stand closer and try again." },
            { "gmw_paint_msg_not_allowed", "Only the builder of this piece, or an admin, may paint it." },
            { "gmw_paint_msg_guild", "You are in a guild: your cloth takes your guild's colour. The painter is for players without a guild." },
            { "gmw_paint_msg_off", "The cloth painter is switched off on this server." },
            { "gmw_paint_msg_no_longer", "You may no longer paint this piece." },
            { "gmw_paint_title", "Cloth painter" },
            { "gmw_paint_hint", "Every pick shows on this piece at once, for you alone. Apply shows it to everyone." },
            { "gmw_paint_where", "Tents, bedrolls, supply caches and pennants take the main colour. The standard's banner shows the whole design." },
            { "gmw_paint_outpost", "This piece stands in an outpost: it shows the holder's colour, whatever is painted on it." },
            { "gmw_paint_footer", "Esc closes · drag by any empty part to move" },
            { "gmw_paint_sec_pattern", "Pattern" },
            { "gmw_paint_sec_main", "Main colour" },
            { "gmw_paint_sec_second", "Second colour" },
            { "gmw_paint_sec_emblem", "Emblem" },
            { "gmw_paint_sec_emblem_colour", "Emblem colour" },
            { "gmw_paint_sec_emblem_size", "Emblem size" },
            { "gmw_paint_size_small", "Small" },
            { "gmw_paint_size_medium", "Medium" },
            { "gmw_paint_size_large", "Large" },
            { "gmw_paint_hex_tip", "Or type any colour as #RRGGBB." },
            { "gmw_paint_apply", "Apply" },
            { "gmw_paint_apply_tip", "Paint this piece for everyone and close. The cloth pieces you build next take this design too." },
            { "gmw_paint_reset", "Reset" },
            { "gmw_paint_reset_tip", "Take the design off this piece: it goes back to its own colour or the default. The pieces you build next take the default again." },
            { "gmw_paint_cancel", "Cancel" },
            { "gmw_paint_cancel_tip", "Close without painting. The piece goes back to what everyone sees. Esc does the same." },
            { "gmw_paint_msg_not_holder", "Only the builder of this piece, the holder of this outpost, or an admin may paint it." },

            // an outpost's standard, with the capture rule on the server (src/OutpostColours.cs: the hover lines under its name)
            { "gmw_outpost_held", "Held by $1" },
            { "gmw_outpost_shield_taken", "Shielded: taken recently" },
            { "gmw_outpost_shield_away", "Shielded: its holders are away" },
            { "gmw_outpost_shield_generic", "Shielded: it cannot be harmed now" },

            // 0.4.0: two-sides mode, the two portals (src/Sides/SidesClient.cs)
            { "gmw_side_name", "Portal of $1" },
            { "gmw_side_join", "Walk through to join $1." },
            { "gmw_side_home", "Walk through to go home." },
            { "gmw_side_other", "You belong to $1. This portal is not yours." },
            { "gmw_side_closed", "$1 has too many players just now. Take the other portal, or come back later." },
            { "gmw_side_noguild", "This realm has two sides. Walk through one of the two portals to join one." },
            { "gmw_side_msg_not_ready", "The portal does not answer yet. Tell an admin." },
            { "gmw_side_msg_joined", "You belong to $1 now." },
            { "gmw_side_msg_season", "A new season has begun. Choose your side." },
            { "gmw_outpost_shield_closed", "Shielded: too few players of one side are on" },
            { "gmw_side_sign_join", "Join the $1 side" },
            { "gmw_side_sign_closed", "Closed until $1 catches up" },
            { "gmw_side_sign_home", "Way home" },
            { "gmw_side_sign_other", "Not your side" },
            { "gmw_side_sign_shut", "Not open yet" },

            // patterns (ClothPatterns.Ids: "gmw_pattern_" + id)
            { "gmw_pattern_solid", "Solid" },
            { "gmw_pattern_stripes", "Stripes" },
            { "gmw_pattern_bands", "Bands" },
            { "gmw_pattern_chevron", "Chevron" },
            { "gmw_pattern_quartered", "Quartered" },
            { "gmw_pattern_border", "Border" },
            { "gmw_pattern_cross", "Cross" },
            { "gmw_pattern_saltire", "Saltire" },
            { "gmw_pattern_diagonal", "Diagonal" },
            { "gmw_pattern_checker", "Checker" },

            // emblems (ClothEmblems.Ids: "gmw_emblem_" + id)
            { "gmw_emblem_raven", "Raven" },
            { "gmw_emblem_none", "None" },
            { "gmw_emblem_wolf", "Wolf" },
            { "gmw_emblem_serpent", "Serpent" },
            { "gmw_emblem_sunwheel", "Sun wheel" },
            { "gmw_emblem_valknut", "Valknut" },
            { "gmw_emblem_hammer", "Hammer" },
        };

        private static Dictionary<string, string> _current = English;

        /// <summary>The language the mod's own words are in now (the last Localization.SetupLanguage).</summary>
        public static string Language { get; private set; } = "English";

        internal static void SetCurrent(string language, Dictionary<string, string> words)
        {
            Language = string.IsNullOrEmpty(language) ? "English" : language;
            _current = words ?? English;
        }

        /// <summary>A word of this mod in the player's language. The painter's IMGUI window uses this, not Localize: no
        /// cache churn every frame, and a piece's name is never read as a token. Never throws; an unknown key comes back
        /// as itself.</summary>
        public static string L(string key)
        {
            if (key == null) return string.Empty;
            if (_current.TryGetValue(key, out string text) || English.TryGetValue(key, out text)) return text;
            return key;
        }
    }

    public static class GmwLocalization
    {
        public const string ResourcePrefix = "GuildyMcWarface.Translations.";
        public static string OverrideDir => Path.Combine(Paths.ConfigPath, "GuildyMcWarface", "Translations");
        public const string TemplateFile = "TEMPLATE-English.json";

        /// <summary>Every language's words, English included, after the built-in files and the overrides were merged.</summary>
        public static readonly Dictionary<string, Dictionary<string, string>> Words = new Dictionary<string, Dictionary<string, string>>();

        /// <summary>Languages and token counts loaded, for the log and the test driver.</summary>
        public static readonly Dictionary<string, int> Loaded = new Dictionary<string, int>();

        // Called from the plugin's Awake, before the patch below can run.
        public static void Setup()
        {
            Words.Clear();
            Loaded.Clear();
            Words["English"] = new Dictionary<string, string>(GmwText.English);

            try { LoadEmbedded(); }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: built-in translations not loaded (English stays): {ex.Message}"); }

            try { LoadOverrides(); }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: translation overrides not loaded: {ex.Message}"); }

            foreach (var kv in Words) Loaded[kv.Key] = kv.Value.Count;
            var parts = new List<string>();
            foreach (var kv in Loaded) parts.Add($"{kv.Key} {kv.Value}");
            Plugin.Log.LogInfo($"GuildyMcWarface: Localization: {Loaded.Count} languages ({string.Join(", ", parts)}) of {GmwText.English.Count} tokens.");

            WriteTemplate();

            // If something built the Localization before this mod loaded, give it the words now as well.
            try { if (Localization.m_instance != null) Apply(Localization.m_instance, Localization.m_instance.GetSelectedLanguage()); }
            catch (Exception ex) { Plugin.Log.LogDebug($"GuildyMcWarface: late localization pass skipped: {ex.Message}"); }
        }

        /// <summary>English for every key the table lacks, then the language's own words on top.</summary>
        public static void Apply(Localization loc, string language)
        {
            Dictionary<string, string> map = loc.m_translations;
            if (map == null) return;
            foreach (var kv in GmwText.English)
                if (!map.ContainsKey(kv.Key)) map[kv.Key] = kv.Value;
            Dictionary<string, string> words = null;
            if (!string.IsNullOrEmpty(language) && language != "English" && Words.TryGetValue(language, out words))
                foreach (var kv in words) map[kv.Key] = kv.Value;
            GmwText.SetCurrent(language, words);
        }

        private static void LoadEmbedded()
        {
            Assembly asm = typeof(GmwLocalization).Assembly;
            foreach (string name in asm.GetManifestResourceNames())
            {
                if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal) || !name.EndsWith(".json", StringComparison.Ordinal)) continue;
                string lang = name.Substring(ResourcePrefix.Length, name.Length - ResourcePrefix.Length - ".json".Length);
                try
                {
                    using (Stream s = asm.GetManifestResourceStream(name))
                    using (var r = new StreamReader(s, Encoding.UTF8))
                        Merge(lang, r.ReadToEnd(), "built-in " + lang);
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning($"GuildyMcWarface: built-in {lang} translation skipped: {ex.Message}");
                }
            }
        }

        private static void LoadOverrides()
        {
            string root = OverrideDir;
            if (!Directory.Exists(root)) return;
            foreach (string dir in Directory.GetDirectories(root))
            {
                string lang = Path.GetFileName(dir);
                foreach (string file in Directory.GetFiles(dir, "*.json"))
                {
                    try
                    {
                        Merge(lang, File.ReadAllText(file, Encoding.UTF8), file);
                        Plugin.Log.LogInfo($"GuildyMcWarface: translation override loaded: {lang}/{Path.GetFileName(file)}");
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log.LogWarning($"GuildyMcWarface: translation override {Path.GetFileName(dir)}/{Path.GetFileName(file)} skipped: {ex.Message}");
                    }
                }
            }
        }

        private static void Merge(string lang, string json, string source)
        {
            if (string.IsNullOrEmpty(lang) || !char.IsUpper(lang[0]))
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: {source}: '{lang}' is not a Valheim language name (e.g. German, Portuguese_Brazilian); skipped.");
                return;
            }
            Dictionary<string, string> parsed = FlatJson.Parse(json);   // throws on a broken file: the caller skips it
            if (!Words.TryGetValue(lang, out var words)) Words[lang] = words = new Dictionary<string, string>();
            int unknown = 0;
            foreach (var kv in parsed)
            {
                string key = kv.Key.TrimStart('$');
                if (kv.Value == null || kv.Value.Length == 0) continue;      // empty = "not translated yet": English shows
                if (!GmwText.English.ContainsKey(key)) { unknown++; continue; }
                words[key] = kv.Value;
            }
            if (unknown > 0) Plugin.Log.LogWarning($"GuildyMcWarface: {source}: {unknown} unknown key(s) ignored.");
        }

        // The current English source next to the overrides, for anyone writing a translation. It sits at the folder's top
        // level, where nothing is loaded from, and is rewritten only when the English changed.
        private static void WriteTemplate()
        {
            try
            {
                var sb = new StringBuilder("{\n");
                int i = 0;
                foreach (var kv in GmwText.English)
                    sb.Append("  \"").Append(kv.Key).Append("\": \"").Append(FlatJson.Escape(kv.Value))
                      .Append(++i < GmwText.English.Count ? "\",\n" : "\"\n");
                sb.Append("}\n");
                string path = Path.Combine(OverrideDir, TemplateFile);
                if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == sb.ToString()) return;
                Directory.CreateDirectory(OverrideDir);
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Plugin.Log.LogDebug($"GuildyMcWarface: translation template not written (non-fatal): {ex.Message}");
            }
        }
    }

    [HarmonyPatch]
    public static class GmwLocalizationPatches
    {
        // Last, so that another mod's words for the same language are in before this mod writes its own.
        [HarmonyPatch(typeof(Localization), nameof(Localization.SetupLanguage))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        public static void SetupLanguage_Postfix(Localization __instance, string language)
        {
            try { GmwLocalization.Apply(__instance, language); }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: words not added for '{language}' (English tokens may show): {ex.Message}"); }
        }
    }

    /// <summary>A flat JSON object of strings ({"key": "text", ...}), which is all a translation file is. Values that are not
    /// strings are read and ignored. Throws FormatException on anything broken, so the caller can skip the file.
    /// (AwayFromHome's parser, unchanged.)</summary>
    public static class FlatJson
    {
        public static Dictionary<string, string> Parse(string s)
        {
            var result = new Dictionary<string, string>();
            int i = 0;
            Ws(s, ref i);
            if (i < s.Length && s[i] == '\uFEFF') { i++; Ws(s, ref i); }
            Expect(s, ref i, '{');
            Ws(s, ref i);
            if (Peek(s, i) == '}') { i++; Tail(s, i); return result; }
            while (true)
            {
                Ws(s, ref i);
                string key = Str(s, ref i);
                Ws(s, ref i);
                Expect(s, ref i, ':');
                Ws(s, ref i);
                if (Peek(s, i) == '"') result[key] = Str(s, ref i);
                else Skip(s, ref i);
                Ws(s, ref i);
                char c = Peek(s, i);
                if (c == ',') { i++; continue; }
                if (c == '}') { i++; break; }
                throw new FormatException($"expected ',' or '}}' at {i}");
            }
            Tail(s, i);
            return result;
        }

        public static string Escape(string v) => v.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\t", "\\t");

        private static void Tail(string s, int i) { Ws(s, ref i); if (i != s.Length) throw new FormatException($"text after the object at {i}"); }
        private static char Peek(string s, int i) => i < s.Length ? s[i] : '\0';
        private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        private static void Expect(string s, ref int i, char c)
        {
            if (Peek(s, i) != c) throw new FormatException($"expected '{c}' at {i}");
            i++;
        }

        private static string Str(string s, ref int i)
        {
            Expect(s, ref i, '"');
            var sb = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new FormatException("unterminated string");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw new FormatException("unterminated escape");
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("short \\u escape");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw new FormatException($"bad escape \\{e} at {i}");
                }
            }
        }

        // A value that is not a string: number, true/false/null, object or array. Read past it.
        private static void Skip(string s, ref int i)
        {
            char c = Peek(s, i);
            if (c == '"') { Str(s, ref i); return; }
            if (c == '{' || c == '[')
            {
                char close = c == '{' ? '}' : ']';
                i++;
                Ws(s, ref i);
                if (Peek(s, i) == close) { i++; return; }
                while (true)
                {
                    Ws(s, ref i);
                    if (c == '{') { Str(s, ref i); Ws(s, ref i); Expect(s, ref i, ':'); Ws(s, ref i); }
                    Skip(s, ref i);
                    Ws(s, ref i);
                    char n = Peek(s, i);
                    if (n == ',') { i++; continue; }
                    if (n == close) { i++; return; }
                    throw new FormatException($"expected ',' or '{close}' at {i}");
                }
            }
            int start = i;
            while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.')) i++;
            string word = s.Substring(start, i - start);
            if (word.Length == 0) throw new FormatException($"unexpected '{c}' at {start}");
            if (word != "true" && word != "false" && word != "null" && !double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                throw new FormatException($"bad value '{word}' at {start}");
        }
    }
}
