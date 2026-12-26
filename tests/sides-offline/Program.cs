using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GuildyMcWarface.Sides;
using GuildyMcWarface.War;
using Newtonsoft.Json.Linq;

// The pure parts of two-sides mode and the war quests, checked with no game. Each check prints PASS or FAIL; the last line has the count.
internal static partial class Program
{
    /// <summary>In Messages.local.cs, which stays on the studio's machine (not in the repository).</summary>
    static partial void Messages();

    private static int _pass, _fail;
    private static string _tmp;

    private static void Check(bool ok, string what, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {what}{(ok || detail.Length == 0 ? "" : "  [" + detail + "]")}");
    }

    private static bool Throws(Action a) { try { a(); return false; } catch (Exception) { return true; } }

    private static int Main()
    {
        _tmp = Directory.CreateTempSubdirectory("gmw-sides-").FullName;
        Rules(); Accounts(); Setup(); News(); Archive(); Quests(); Clock(); Points();
        int before = _pass + _fail;
        Messages();
        bool local = _pass + _fail > before;
        if (!local) Console.WriteLine("NOT ASSESSED  which guild messages pass (GuildMessages.cs): Messages.local.cs is not here");
        // the folder was made above by this run, under the system's own temp folder
        Directory.Delete(_tmp, true);
        Console.WriteLine($"offline: {_fail} failed of {_pass + _fail} checks -> {(_fail > 0 ? "FAIL" : local ? "PASS" : "NOT ASSESSED in part")}");
        return _fail > 0 ? 1 : local ? 0 : 4;
    }

    // ---- the decision at a portal and the balance -------------------------------------------------------------------------------------------------------

    private static void Rules()
    {
        // the whole table: account's side x portal x who leads by how much
        int rows = 0, bad = 0;
        foreach (Side account in new[] { Side.None, Side.Red, Side.Blue })
            foreach (Side gate in SideRules.Both)
                for (int red = 0; red <= 12; red++)
                    for (int blue = 0; blue <= 12; blue++)
                        for (int max = 0; max <= 5; max++)
                        {
                            rows++;
                            int lead = gate == Side.Red ? red - blue : blue - red;
                            Verdict want = account == gate ? Verdict.Home : account != Side.None ? Verdict.OtherSide : lead > max ? Verdict.Closed : Verdict.Joined;
                            if (SideRules.Decide(account, gate, red, blue, max) != want) bad++;
                        }
        Check(bad == 0 && rows == 6084, $"R1 the portal's decision table, {rows} rows", $"{bad} wrong");
        Check(SideRules.Decide(Side.Red, Side.Red, 90, 0, 3) == Verdict.Home, "R2 whoever has a side always gets through their own portal, however far it leads");
        Check(SideRules.Decide(Side.None, Side.Red, 6, 3, 3) == Verdict.Joined && SideRules.Decide(Side.None, Side.Red, 7, 3, 3) == Verdict.Closed, "R3 with 3: open at a lead of 3, shut at a lead of 4");
        Check(SideRules.Decide(Side.None, Side.None, 0, 0, 3) == Verdict.NotReady && SideRules.Decide(Side.None, (Side)7, 0, 0, 3) == Verdict.NotReady, "R4 a portal of no side lets nobody in");

        // 1000 players who all want red: red never leads by more than 4, and every one of them finds an open portal
        int r = 0, b = 0, most = 0, stuck = 0;
        for (int i = 0; i < 1000; i++)
        {
            if (SideRules.GateOpen(Side.Red, r, b, 3)) r++;
            else if (SideRules.GateOpen(Side.Blue, r, b, 3)) b++;
            else stuck++;
            most = Math.Max(most, Math.Abs(r - b));
        }
        Check(most == 4 && stuck == 0, "R5 1000 players who all want the same side: the lead never passes 4 and nobody stands before two shut portals", $"most {most}, stuck {stuck}");
        Check(SideRules.Within(0, 0, 6, 8, 10) && !SideRules.Within(0, 0, 6, 8.1f, 10), "R6 the reach of a portal is flat and has an edge");
        Check(SideRules.Parse(" RED ") == Side.Red && SideRules.Parse("blue") == Side.Blue && SideRules.Parse("green") == Side.None && SideRules.Parse(null) == Side.None, "R7 names of sides");
        Check(SideRules.Hex("ff4a3d") == "#FF4A3D" && SideRules.Hex("#6aa0ff") == "#6AA0FF" && SideRules.Hex("red") == null && SideRules.Hex("#12345") == null && SideRules.Hex("<size=9>") == null, "R8 only #RRGGBB is a colour");
    }

    // ---- a side belongs to an account ------------------------------------------------------------------------------------------------------------------

    private static void Accounts()
    {
        var t0 = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        SideStore s = SideStore.Fresh("Realm", 77, 1, t0);
        s.Assign("Steam_1", Side.Red, "Astrid", "portal", t0);
        Check(s.See("Steam_1", "Bjorn", t0) && s.SideOf("Steam_1") == Side.Red && s.Accounts["Steam_1"].Characters.SetEquals(new[] { "Astrid", "Bjorn" }), "A1 a second character of the account lands on the same side");
        Check(!s.See("Steam_1", "Bjorn", t0.AddSeconds(5)), "A2 a character already known is nothing new");
        Check(SideRules.Decide(s.SideOf("Steam_1"), Side.Blue, 1, 0, 3) == Verdict.OtherSide, "A3 and that second character is refused at the other portal");
        Check(!s.See("Steam_9", "Nobody", t0) && s.SideOf("Steam_9") == Side.None && s.Accounts.Count == 1, "A4 an account without a side is not kept");
        s.Assign("Steam_2", Side.Blue, "Cecil", "portal", t0.AddDays(-8));
        s.Assign("Steam_3", Side.Blue, "Dag", "portal", t0.AddDays(-7));
        Check(s.Count(Side.Blue, 7, t0) == 1 && s.Total(Side.Blue) == 2, "A5 only who was on in the last 7 days counts, the seventh day included", $"{s.Count(Side.Blue, 7, t0)}");
        s.See("Steam_2", "Cecil", t0);
        Check(s.Count(Side.Blue, 7, t0) == 2, "A6 somebody who comes back counts again");
        string text = s.ToJson();
        SideStore back = SideStore.FromJson(text);
        Check(back.ToJson() == text && back.WorldUid == 77 && back.Accounts["Steam_1"].Characters.Count == 2 && back.Accounts["Steam_3"].Seen == t0.AddDays(-7), "A7 the file reads back the same");
        Check(Throws(() => SideStore.FromJson("{\"format\":2}")) && Throws(() => SideStore.FromJson("nonsense")) && Throws(() => SideStore.FromJson(text.Replace("\"red\"", "\"rad\""))) &&
              Throws(() => SideStore.FromJson(text.Substring(0, text.Length / 2))), "A8 a file that is broken, cut off or of another format is refused, never half read");
        s.Assign("Steam_1", Side.Blue, null, "admin", t0);
        Check(s.SideOf("Steam_1") == Side.Blue && s.Accounts["Steam_1"].Characters.Count == 2 && s.Accounts["Steam_1"].How == "admin", "A9 an admin's move takes the account with all its characters");
        s.Assign("Steam_1", Side.None, null, "admin", t0);
        Check(s.SideOf("Steam_1") == Side.None && !s.Accounts.ContainsKey("Steam_1"), "A10 an admin can take an account's side away");
        string p = Path.Combine(_tmp, "worlds", "w.sides.json");
        s.Save(p);
        s.Assign("Steam_5", Side.Red, "Eir", "portal", t0);
        s.Save(p);
        Check(!s.Dirty && SideStore.FromJson(File.ReadAllText(p)).SideOf("Steam_5") == Side.Red && !File.Exists(p + ".tmp") && File.ReadAllBytes(p)[0] == (byte)'{', "A11 saved whole over the old file: nothing left over, no byte-order mark");
        var old = SideStore.FromJson(File.ReadAllText(p));
        Check(old.WorldUid != 78 && SideStore.Fresh("Realm", 78, old.Season + 1, t0).Season == 2 && SideStore.Fresh("Realm", 78, 2, t0).Accounts.Count == 0, "A12 a new season starts with nobody on a side and the next number");
    }

    // ---- the season's setup file -----------------------------------------------------------------------------------------------------------------------

    private static void Setup()
    {
        var no = new List<string>();
        SideSetup d = SideSetup.FromJson(new SideSetup().ToJson(), no);
        Check(no.Count == 0 && d.Red.GuildName == "Red" && d.Blue.GuildName == "Blue" && d.Red.Colour == "#FF4A3D" && d.Blue.Colour == "#6AA0FF" && d.Red.Gate == null && d.Blue.Home == null, "S1 the file the mod writes reads back: Red and Blue, no places yet");
        const string script = @"{ ""format"": 1,
          ""red"":  { ""guild"": { ""name"": ""The Red"", ""color"": ""aa0000"", ""icon"": 3, ""id"": 11, ""description"": ""d"" }, ""portal"": { ""x"": -5, ""z"": 12.5, ""yaw"": 90 }, ""home"": { ""x"": -800, ""y"": 41.5, ""z"": 100 } },
          ""blue"": { ""guild"": { ""name"": ""The Blue"" }, ""portal"": { ""x"": 5, ""y"": null, ""z"": 12 }, ""home"": { ""x"": 800, ""z"": -100 } } }";
        SideSetup s = SideSetup.FromJson(script, no);
        Check(no.Count == 0 && s.Red.GuildName == "The Red" && s.Red.Colour == "#AA0000" && s.Red.Icon == 3 && s.Red.GuildId == 11 && s.Blue.GuildId == 2, "S2 what a season script writes", string.Join(" | ", no));
        Check(!s.Red.Gate.HasY && s.Red.Gate.Yaw == 90 && s.Red.Home.HasY && Math.Abs(s.Red.Home.Y - 41.5f) < 0.01f && !s.Blue.Gate.HasY && !s.Blue.Home.HasY, "S3 the height may be left out or null");
        SideSetup again = SideSetup.FromJson(s.ToJson(), no);
        Check(no.Count == 0 && SideRules.Both.All(x => Spot.Same(s.Of(x).Gate, again.Of(x).Gate) && Spot.Same(s.Of(x).Home, again.Of(x).Home) && s.Of(x).GuildName == again.Of(x).GuildName && s.Of(x).GuildId == again.Of(x).GuildId), "S4 written and read again it is the same");
        var bad = new List<string>();
        SideSetup b = SideSetup.FromJson(@"{ ""format"": 1, ""red"": { ""guild"": { ""name"": ""../x"", ""color"": ""rot"", ""icon"": -4 }, ""portal"": { ""x"": ""1"", ""z"": 2 }, ""home"": { ""x"": 1e9, ""z"": 2 } } }", bad);
        Check(b.Red.GuildName == "Red" && b.Red.Colour == "#FF4A3D" && b.Red.Icon == 1 && b.Red.Gate == null && b.Red.Home == null && b.Blue.GuildName == "Blue" && bad.Count == 6, "S5 every broken value is said and its default used", $"{bad.Count}: {string.Join(" | ", bad)}");
        bad.Clear();
        b = SideSetup.FromJson(@"{ ""format"": 1, ""red"": { ""guild"": { ""name"": ""Same"", ""id"": 5 } }, ""blue"": { ""guild"": { ""name"": ""same"", ""id"": 5 } } }", bad);
        Check(b.Red.GuildName == "Red" && b.Blue.GuildName == "Blue" && b.Blue.GuildId == 0 && bad.Count == 2, "S6 two guilds of one name or one number are not taken");
        Check(Throws(() => SideSetup.FromJson("{", bad)) && Throws(() => SideSetup.FromJson("{\"format\":9}", bad)), "S7 a file that is no setup at all is refused");
        Check(new[] { "Red", "The Blue-1", "O'Neil", "Rød" }.All(SideSetup.GoodName) && new[] { "", " Red", "a/b", "a\\b", "..", "a:b", "a\nb", new string('x', 33) }.All(n => !SideSetup.GoodName(n)), "S8 guild names: no path, no colon, no line break");
    }

    // ---- what every game is told -----------------------------------------------------------------------------------------------------------------------

    private static void News()
    {
        var n = new SideNews { On = true, OnlyGates = true, ColourNames = true, HomeSpawn = false, Season = 4 };
        n.Red.Name = "Tab\there"; n.Red.Colour = "#FF4A3D"; n.Red.Open = true; n.Red.HasHome = true; n.Red.X = -800.25f; n.Red.Y = 41; n.Red.Z = 3; n.Red.Yaw = 270;
        n.Blue.Name = "Blue"; n.Blue.Colour = "#6AA0FF";
        n.Accounts["Steam_1"] = Side.Red; n.Accounts["Steam_2"] = Side.Blue;
        SideNews b = SideNews.Read(n.Write());
        Check(b.On && b.Season == 4 && b.OnlyGates && b.ColourNames && !b.HomeSpawn && b.Red.Name == "Tab here" && b.Red.Open && !b.Blue.Open && b.Red.HasHome && b.Red.X == -800.25f && b.Red.Yaw == 270 &&
              b.SideOf("Steam_1") == Side.Red && b.SideOf("Steam_2") == Side.Blue && b.SideOf("Steam_3") == Side.None, "N1 what the server tells reads back in a player's game");
        // the sign beside a portal, for every player who may stand before it
        string Sign(SideNews x, Side own, Side portal) { string k = SideSign.Line(x, own, portal, out string w); return k.Substring("gmw_side_sign_".Length) + (w.Length > 0 ? " " + w : ""); }
        var g = new SideNews { On = true };
        foreach (Side s in SideRules.Both) { g.Of(s).Name = s.ToString(); g.Of(s).HasHome = true; g.Of(s).Open = true; }
        Check(Sign(g, Side.None, Side.Blue) == "join Blue" && Sign(g, Side.None, Side.Red) == "join Red", "N5 the sign, to somebody without a side: join this one");
        g.Blue.Open = false;
        Check(Sign(g, Side.None, Side.Blue) == "closed Red" && Sign(g, Side.None, Side.Red) == "join Red", "N5b closed because the sides are uneven: until the OTHER one catches up");
        Check(Sign(g, Side.Blue, Side.Blue) == "home" && Sign(g, Side.Red, Side.Red) == "home", "N5c to a player of that side: the way home, also while it is closed to others");
        Check(Sign(g, Side.Red, Side.Blue) == "other" && Sign(g, Side.Blue, Side.Red) == "other", "N5d to a player of the other side");
        g.Red.HasHome = false;
        Check(Sign(g, Side.None, Side.Red) == "shut" && Sign(new SideNews(), Side.None, Side.Red) == "shut" && SideSign.Name(new SideNews(), Side.Red) == "" && SideSign.Name(g, Side.Blue) == "Blue", "N5e no home set yet, or the mode off: not open yet");
        Check(new SideNews().Write() == "" && !SideNews.Read("").On && !SideNews.Read(null).On, "N2 with the mode off nothing is told, and nothing means off");
        Check(new[] { "x", SideNews.Head, SideNews.Head + "\nmode\tx", SideNews.Head + "\nmode\t1", n.Write().Substring(0, 40) }.All(t => !SideNews.Read(t).On), "N3 a text that cannot be read is 'off', never an error");
        var c = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        Check(SideNews.Read(n.Write()).Red.X == -800.25f, "N4 a game with a comma for its decimals reads the same place");
        System.Globalization.CultureInfo.CurrentCulture = c;
    }

    // ---- the archive -----------------------------------------------------------------------------------------------------------------------------------

    private static void Archive()
    {
        string src = Path.Combine(_tmp, "src"), root = Path.Combine(_tmp, "archive");
        Directory.CreateDirectory(src);
        File.WriteAllText(Path.Combine(src, "a.json"), "one"); File.WriteAllText(Path.Combine(src, "b.yml"), "two");
        var files = new[] { new KeyValuePair<string, string>(Path.Combine(src, "a.json"), "a.json"), new KeyValuePair<string, string>(Path.Combine(src, "b.yml"), Path.Combine("Guilds", "b.yml")), new KeyValuePair<string, string>(Path.Combine(src, "c"), "c") };
        string d1 = Files.Archive(root, "s1", files, "why"), d2 = Files.Archive(root, "s1", files, "why");
        Check(File.ReadAllText(Path.Combine(d1, "a.json")) == "one" && File.ReadAllText(Path.Combine(d1, "Guilds", "b.yml")) == "two" && File.ReadAllText(Path.Combine(d1, "why.txt")).Contains("not there: c"), "K1 the archive has every file that was there, and says which was not");
        Check(d1 != d2 && Directory.GetDirectories(root).Length == 2 && File.Exists(Path.Combine(src, "a.json")), "K2 a second one never writes over the first, and the files themselves stay");
        File.WriteAllText(Path.Combine(_tmp, "blocked"), "x");
        Check(Throws(() => Files.Archive(Path.Combine(_tmp, "blocked"), "s", files, "")), "K3 an archive that cannot be written is an error, so the caller clears nothing");
        Check(Files.SafeName("a/b") == "a_b" && Files.SafeName("") == "world", "K4 a world's name as a file name");
    }

    // ---- the clock of a pass ---------------------------------------------------------------------------------------------------------------------------

    private static void Clock()
    {
        var t0 = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        var rnd = new Random(11);
        double low = 99, high = 0;
        for (int i = 0; i < 20000; i++) { double h = (PassClock.Draw(t0, 4, 6, rnd.NextDouble()) - t0).TotalHours; low = Math.Min(low, h); high = Math.Max(high, h); }
        Check(low >= 4 && low < 4.01 && high <= 6 && high > 5.99, "T1 20,000 draws: every one from 4 to 6 hours, and both ends are reached", $"{low:0.000} to {high:0.000}");
        Check((PassClock.Draw(t0, 6, 4, 0) - t0).TotalHours == 4 && (PassClock.Draw(t0, 5, 5, 0.7) - t0).TotalHours == 5 && (PassClock.Draw(t0, 4, 6, 7) - t0).TotalHours == 6, "T2 the two settings the wrong way round, both the same, a die that is no die");
        DateTime due = t0.AddHours(5);
        Check(PassClock.Look(due, t0, 4, 6) == PassClock.Say.Wait && PassClock.Look(due, due.AddSeconds(-1), 4, 6) == PassClock.Say.Wait && PassClock.Look(due, due, 4, 6) == PassClock.Say.Reset, "T3 it waits to the second");
        Check(PassClock.Look(null, t0, 4, 6) == PassClock.Say.DrawAgain, "T4 no moment yet: one is drawn, nothing is reset");

        // a server that was off for three days: one reset at the start, then a new wait
        int resets = 0;
        DateTime? d = due;
        DateTime now = due.AddDays(3);
        for (int s = 0; s < 3600; s++, now = now.AddSeconds(1))
        {
            PassClock.Say say = PassClock.Look(d, now, 4, 6);
            if (say == PassClock.Say.Reset) resets++;
            if (say != PassClock.Say.Wait) d = PassClock.Draw(now, 4, 6, 0.5);
        }
        Check(resets == 1, "T5 the moment passed while the server was off: one reset at the start, not one for every time missed", $"{resets}");

        // 30 days on an empty server, a look every 5 seconds
        resets = 0; d = null; now = t0;
        var waits = new List<double>();
        DateTime last = t0;
        for (int s = 0; s < 30 * 24 * 720; s++, now = now.AddSeconds(5))
        {
            PassClock.Say say = PassClock.Look(d, now, 4, 6);
            if (say == PassClock.Say.Wait) continue;
            if (say == PassClock.Say.Reset) { resets++; waits.Add((now - last).TotalHours); }
            last = now;
            d = PassClock.Draw(now, 4, 6, rnd.NextDouble());
        }
        Check(waits.All(h => h >= 4 && h <= 6.002) && resets >= 120 && resets <= 180, "T6 30 days: every wait from 4 to 6 hours", $"{resets} resets, {waits.Min():0.00} to {waits.Max():0.00} h");
        Check(waits.Select(h => Math.Round(h, 2)).Distinct().Count() > 50, "T6b and never the same rhythm");

        // the computer's clock
        Check(PassClock.Look(due, t0.AddDays(-1), 4, 6) == PassClock.Say.DrawAgain, "T7 the clock was set back a day: a new wait of 4 to 6 hours, not one of 29");
        Check(PassClock.Look(due, t0.AddHours(-0.5), 4, 6) == PassClock.Say.Wait, "T7b set back half an hour: nothing to mend");
        Check(PassClock.Look(due, t0.AddYears(1), 4, 6) == PassClock.Say.Reset, "T8 set forward: one early reset, then the new clock counts");
        Check(PassClock.Look(due, t0, 1, 2) == PassClock.Say.DrawAgain, "T9 the setting is made shorter: the running wait does not outlast it");
    }

    // ---- the season's points ---------------------------------------------------------------------------------------------------------------------------

    private static void Points()
    {
        // enough of both sides
        int bad = 0, rows = 0;
        for (int need = 0; need <= 4; need++) for (int r = 0; r <= 5; r++) for (int b = 0; b <= 5; b++) { rows++; if (PointRules.EnoughOn(r, b, need) != (need == 0 || (r >= need && b >= need))) bad++; }
        Check(bad == 0, $"P1 enough of both sides are on, {rows} rows", $"{bad} wrong");
        var t0 = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        SideStore s = SideStore.Fresh("w", 1, 1, t0);
        foreach (var x in new[] { ("a", Side.Red, 0.0), ("b", Side.Red, 9.9), ("c", Side.Red, 10.0), ("d", Side.Red, 5000.0), ("e", Side.Blue, 0.0) }) { s.Assign(x.Item1, x.Item2, "n", "portal", t0); s.Accounts[x.Item1].Seen = t0.AddMinutes(-x.Item3); }
        s.Accounts["a"].Characters.Add("second");
        var here = new HashSet<string> { "d", "zz" };
        Check(PointRules.On(s, Side.Red, here, 10, t0) == 3 && PointRules.On(s, Side.Blue, here, 10, t0) == 1, "P2 counted are accounts, not characters: those here, and those gone less than 10 minutes", $"{PointRules.On(s, Side.Red, here, 10, t0)}");
        Check(PointRules.On(s, Side.Red, here, 0, t0) == 1, "P2b with no grace only who is here");
        Check(PointRules.On(s, Side.Red, new HashSet<string>(), 10, t0.AddDays(-1)) == 0, "P2c a 'last seen' in the future (the clock was set back) counts for nobody");

        // the speed
        Check(PointRules.Speed(1, 1, 15, 2) == 1f && PointRules.Speed(3, 1, 15, 2) == 1f, "P3 level or ahead: as usual");
        Check(Math.Abs(PointRules.Speed(1, 2, 15, 2) - 1.15f) < 1e-6 && Math.Abs(PointRules.Speed(0, 3, 15, 2) - 1.45f) < 1e-6 && PointRules.Speed(0, 7, 15, 2) == 2f && PointRules.Speed(0, 60, 15, 2) == 2f, "P4 15 % a point behind, never more than twice as fast");
        Check(PointRules.Speed(0, 5, 0, 2) == 1f && PointRules.Speed(0, 5, float.NaN, 2) == 1f && PointRules.Speed(0, 5, 15, 0.2f) == 1f, "P5 switched off, no number, a limit below 1: as usual");

        // the file
        var no = new List<string>();
        const string script = @"{ ""format"": 1, ""points"": [
          { ""name"": ""North Pass"", ""kind"": ""pass"", ""x"": 60, ""z"": 1390, ""yaw"": 90 }, { ""name"": ""Middle Pass"", ""kind"": ""Pass"", ""x"": 40.5, ""z"": 60 },
          { ""name"": ""Old Mill"", ""kind"": ""outpost"", ""x"": -900, ""z"": 300, ""yaw"": null } ] }";
        PointsFile f = PointsFile.FromJson(script, no);
        Check(no.Count == 0 && f.Clean && f.Points.Count == 3 && f.Points[0].Kind == PointKind.Pass && f.Points[1].Kind == PointKind.Pass && f.Points[2].Kind == PointKind.Outpost && f.Points[1].X == 40.5f && f.Points[0].Yaw == 90, "P6 what a season script writes", string.Join(" | ", no));
        PointsFile g = PointsFile.FromJson(@"{ ""format"": 1, ""points"": [ { ""name"": ""A"", ""kind"": ""pass"", ""x"": 1, ""z"": 2 }, { ""name"": ""a"", ""kind"": ""pass"", ""x"": 1, ""z"": 2 }, { ""name"": ""B"", ""kind"": ""castle"", ""x"": 1, ""z"": 2 },
          { ""name"": ""C"", ""kind"": ""pass"", ""x"": ""1"", ""z"": 2 }, { ""name"": ""<b>"", ""kind"": ""pass"", ""x"": 1, ""z"": 2 }, 7, { ""name"": ""D"", ""kind"": ""outpost"", ""x"": 5, ""z"": 6 } ] }", no);
        Check(g.Points.Select(p => p.Name).SequenceEqual(new[] { "A", "D" }) && no.Count == 5 && !g.Clean, "P7 broken entries are said and left out, the good ones used, and the file is known not to be clean", $"{no.Count}");
        Check(Throws(() => PointsFile.FromJson("{", no)) && Throws(() => PointsFile.FromJson("{\"format\":2,\"points\":[]}", no)) && Throws(() => PointsFile.FromJson("{\"format\":1}", no)), "P8 a file that is no points file is refused");

        // what the server keeps
        var st = new PointsStore { WorldUid = -77 };
        st.Points.Add(new PointsStore.Point { Def = f.Points[0], Territory = 12, Due = t0.AddHours(5).AddMilliseconds(400) });
        st.Points.Add(new PointsStore.Point { Def = f.Points[2], Territory = 13 });
        PointsStore back = PointsStore.FromJson(st.ToJson());
        Check(back.WorldUid == -77 && back.Points.Count == 2 && back.Of(12).Def.SamePlace(f.Points[0]) && back.Of(12).Due == t0.AddHours(5) && back.Of(13).Due == null && back.Of(0) == null && back.Find("NORTH pass").Territory == 12, "P9 the server's own list reads back: which outpost each is, and its moment in UTC");
        Check(Throws(() => PointsStore.FromJson(st.ToJson().Substring(0, 80))) && Throws(() => PointsStore.FromJson(st.ToJson().Replace("2026-12-26T17", "2026-99-26T17"))), "P10 a broken list is refused, never half read");
    }

    // ---- the war quests --------------------------------------------------------------------------------------------------------------------------------

    private static WarTexts Texts(params string[] without)
    {
        JObject o = JObject.Parse(WarTexts.Template());
        o["owner"] = "Test Realm"; o["prefix"] = "test."; o["set"] = "test"; o["giver_nothing"] = "no work";
        foreach (string b in Biomes.Slugs) o["biomes"][b] = "Land " + b;
        foreach (string k in WarTexts.Kinds)
        {
            if (without.Contains(k)) { ((JObject)o["quests"]).Remove(k); continue; }
            foreach (string p in WarTexts.Parts) o["quests"][k][p] = $"{k} {p} $1 $2 $3";
        }
        var notes = new List<string>();
        WarTexts w = WarTexts.FromJson(o.ToString(), notes);
        if (notes.Count > 0) throw new Exception(string.Join(" | ", notes));
        return w;
    }

    private static JArray Built(WorldView v, WarTexts w = null, Pay p = null, CatalogSettings s = null) => (JArray)JObject.Parse(QuestCatalog.Build(v, p ?? new Pay(), s ?? new CatalogSettings(), w ?? Texts()))["quests"];
    private static List<string> IdsOf(JArray q) => q.Select(x => (string)x["id"]).ToList();

    private static WorldView All(params string[] hidden)
    {
        var v = new WorldView { CaptureOn = true, FoundOn = true, CampsOn = true, ZoneKillsOn = true, AnyHidden = hidden.Length > 0 };
        foreach (string b in hidden) v.HiddenBiomes.Add(b);
        v.Zones.Add(new ZoneEntry { Id = 5, Name = "Outpost 1" });
        v.Zones.Add(new ZoneEntry { Id = 11, Name = "Seaside Outpost" });
        return v;
    }

    private static void Quests()
    {
        var id = new Ids("test.");
        JArray q = Built(All(Biomes.Slugs));
        List<string> ids = IdsOf(q);
        JObject Q(JArray a, string i) => (JObject)a.First(x => (string)x["id"] == i);
        int Coins(JArray a, string i) => (int)Q(a, i)["rewards"][0]["coins"];

        Check(ids.Count == 3 + 1 + 2 + 6 + 2 && ids.Distinct().Count() == ids.Count, "Q1 the whole document: 3 captures, founding, 2 hunts, 6 lands, 2 zones, no id twice", $"{ids.Count}: {string.Join(",", ids)}");
        Check(ids.All(i => i.StartsWith("test.", StringComparison.Ordinal) && i.All(c => char.IsLower(c) || char.IsDigit(c) || c == '.' || c == '_' || c == '-')) && !ids.Any(i => i.Contains("ladder")), "Q2 every id carries the realm's prefix; no ranks");
        Check(q.All(x => (string)x["giver"] == id.Giver && (bool)x["auto_complete"] && x["objectives"].All(o => o["outside"] != null) && x["rewards"].Count() == 1 && (int)x["rewards"][0]["coins"] <= 1000), "Q3 one giver, paid when done, only outside steps, only coins within the ceiling");
        Check(Coins(q, id.CapAny) == 100 && Coins(q, id.CapHeld) == 250 && Coins(q, id.CapWeek) == 500 && Coins(Built(All(), null, new Pay { CapAny = 7 }), id.CapAny) == 7, "Q4 the pay is the server's");
        Check((string)Q(q, id.CapWeek)["time_limit"] == "7d" && (int)Q(q, id.CapWeek)["objectives"][0]["outside"]["count"] == 3 && (string)Q(q, id.CapAny)["repeat"]["after"] == "24h", "Q5 three in a week, and what repeats after a day");
        List<string> some = IdsOf(Built(All("plains"))), none = IdsOf(Built(All()));
        Check(some.Contains(id.HuntBiome("plains")) && some.Contains(id.ConquestBiome("swamp")) && !some.Contains(id.ConquestCamp) && none.Contains(id.ConquestCamp) && !none.Contains(id.HuntFind) && Biomes.Slugs.All(b => none.Contains(id.ConquestBiome(b))), "Q6 where no camp is hidden any more, its find quest becomes a conquest mission");
        var v = All("plains"); v.CampsOn = false;
        var w = All(); w.CaptureOn = false;
        Check(!IdsOf(Built(v)).Any(i => i.Contains("hunt") || i.Contains("conquest")) && !IdsOf(Built(w)).Any(i => i.Contains("cap.") || i.Contains("conquest")) && Built(new WorldView()).Count == 0, "Q7 a hook that is missing takes its quests out, and nothing else");
        Check(!IdsOf(Built(All("plains"), Texts("found", "zone"))).Any(i => i.Contains("found") || i.Contains("zone")) && IdsOf(Built(All("plains"), Texts("hunt_find"))).All(i => i != id.HuntTake), "Q8 a quest the realm's file does not have is not offered");
        JObject z = Q(q, id.Zone(11));
        Check((string)z["title"] == "zone title Seaside Outpost 10 100" && (string)Q(q, id.HuntBiome("swamp"))["title"] == "hunt_biome title Land swamp $2 $3", "Q9 names and numbers are filled into the realm's words", (string)z["title"]);
        Check(All("plains").Key() == All("plains").Key() && All("plains").Key() != All("swamp").Key() && All("plains").Key() != All().Key(), "Q10 the view's key changes exactly when the document would");
        var notes = new List<string>();
        Check(WarTexts.FromJson(WarTexts.Template().Replace("\"owner\": \"\"", "\"owner\": \"X\""), notes).Count == 0 && notes.Count == WarTexts.Kinds.Length, "Q11 the empty form offers nothing and says of every quest what it lacks", $"{notes.Count}");
        Check(Throws(() => WarTexts.FromJson("{\"format\":1,\"owner\":\"x\",\"prefix\":\"Bad.\"}", notes)) && Throws(() => WarTexts.FromJson("{\"format\":1,\"owner\":\"x\",\"prefix\":\"noend\"}", notes)) && Throws(() => WarTexts.FromJson("{\"format\":1,\"prefix\":\"a.\"}", notes)) && Throws(() => WarTexts.FromJson("[]", notes)), "Q12 a file with no owner or no usable prefix is refused");

        var l = new Deeds();
        l.AddCapture(7, "Astrid"); l.AddCapture(7, ""); l.AddFounded(7, "Astrid"); l.AddFind(8, "Bjorn"); l.AddCapture(0, "x");
        Deeds back = Deeds.FromJson(l.ToJson());
        Check(back.Get(7).Captures == 2 && back.Get(7).Founded == 1 && back.Get(7).Name == "Astrid" && back.Get(8).Finds == 1 && back.Count == 2 && Deeds.FromJson("{\"format\":2,\"players\":{}}") == null, "Q13 the season's deeds read back, with names; player 0 is never kept");
        var k = new KillRules();
        Check(k.TryCredit(1, "c1", 0f) && !k.TryCredit(1, "c1", 1f) && k.TryCredit(2, "c1", 1f), "Q14 a creature counts once for a player");
        var r = new KillRules();
        int got = 0;
        for (int i = 0; i < 50; i++) if (r.TryCredit(5, "c" + i, 1f)) got++;
        Check(got == KillRules.MaxPerWindow && r.TryCredit(5, "late", 12f), "Q15 at most 40 kills in 10 s for a character", $"{got}");
    }
}
