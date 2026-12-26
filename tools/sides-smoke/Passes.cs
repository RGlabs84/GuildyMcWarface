extern alias smoothbrain;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GuildyMcWarface;
using GuildyMcWarface.Sides;
using GuildyMcWarface.War;
using Newtonsoft.Json.Linq;
using TerroritySmellatory;
using UnityEngine;

namespace SidesSmoke
{
    // The season's points with the real TerroritySmellatory: the stand-ins stand in a circle, and Territory's own once-a-second step does the rest.
    public partial class SidesSmoke
    {
        private static PointsStore.Point Point(string name) => PointsServer.Store?.Find(name);
        private static Territory Ground(string name) => Point(name) == null ? null : TerritoryStore.Get(Point(name).Territory);
        private static Vector3 In(string name, float off = 3f) { Ground(name).GetStandardPoint(out float x, out float z); return new Vector3(x + off, 40f, z); }
        private static CaptureProgress Bar(string name) => Capture._states.TryGetValue(Point(name).Territory, out var s) ? s.Progress : new CaptureProgress();
        private static CapturePhase PhaseAt(string name) => Capture.PhaseOf(Point(name).Territory);
        private static CaptureSide GuildSide(Side s) => CaptureSide.Guild(s == Side.Red ? 1 : 2, s == Side.Red ? "Red" : "Blue");
        private static ZDO StandardOf(string name) => ScatteredCamps.Near(In(name, 0f), 5f).FirstOrDefault(z => z.GetPrefab() == CaptureStandards.StandardHash);
        private static List<CaptureNoticeKind> Notices(StandIn s, int from) => s.Got(Protocol.RpcCapture).Skip(from).Select(p => { Protocol.ReadCapture(p.ReadPackage(), out _, out _, out _, out CaptureNotice n); return n; }).Where(n => n != null).Select(n => n.Kind).ToList();
        private static bool FourToSix(DateTime? due) => due.HasValue && (due.Value - DateTime.UtcNow).TotalHours > 3.99 && (due.Value - DateTime.UtcNow).TotalHours <= 6.0;

        private static void Take(string name, Side side) => Capture.OnCaptured(Ground(name), new Capture.OutpostState(), GuildSide(side), DateTime.UtcNow.Ticks, TSConfig.CaptureSettingsNow());

        private const string North = "North Pass", Middle = "Middle Pass", South = "South Pass", West = "West Mill", East = "East Mill";
        private static readonly string[] AllPoints = { North, Middle, South, West, East };

        private void PointsStand(string n)
        {
            int[] placed = OutpostHooks.Placed();
            bool each = PointsServer.Working && PointsServer.Wanted.Points.All(d =>
            {
                PointsStore.Point p = Point(d.Name);
                Territory t = Ground(d.Name);
                if (p == null || t == null || !t.IsCapturable || t.Founded || t.Name != d.Name || !p.Def.SamePlace(d)) return false;
                t.GetStandardPoint(out float x, out float z);
                return Mathf.Abs(x - d.X) < 0.1f && Mathf.Abs(z - d.Z) < 0.1f;
            });
            Check(each && placed.Length == PointsServer.Wanted.Points.Count && placed.Distinct().Count() == placed.Length, n + " every point of the file stands once, where the file says, as an outpost of that name", $"{placed.Length} of {PointsServer.Wanted?.Points.Count}: {string.Join(", ", AllPoints.Select(a => Ground(a) == null ? "-" : "#" + Ground(a).Id))}");
        }

        private IEnumerator Passes(StandIn red, StandIn blue, List<StandIn> more)
        {
            StandIn red2 = more[1];
            Vector3 away = new Vector3(0f, 40f, 2000f);
            foreach (StandIn s in StandIn.All) s.Go(away);
            yield return new WaitForSeconds(6f);
            PointsStand("P1");
            if (!PointsServer.Working) yield break;
            Check(AllPoints.All(a => !Ground(a).IsHeld), "P1b nobody's, all of them");
            Check(new[] { North, Middle, South }.All(a => FourToSix(Point(a).Due)) && Point(West).Due == null && Point(East).Due == null, "P2 each pass has its own moment, 4 to 6 hours from now; an outpost has none", string.Join(", ", new[] { North, Middle, South }.Select(a => $"{(Point(a).Due - DateTime.UtcNow)?.TotalHours:0.00} h")));
            Check(new[] { North, Middle, South }.Select(a => Point(a).Due).Distinct().Count() == 3 && PointsStore.FromJson(File.ReadAllText(PointsServer.StorePath)).Points.Count == 5, "P2b and it is on disk");
            Check(ScatteredCamps.Sites.All(s => AllPoints.All(a => s.TerritoryId != Ground(a).Id)), "P3 none of them is a hidden outpost, so no hunt is paid for one");

            // ---- 1: enough of both sides
            float seconds = TSConfig.CaptureSeconds.Value, lockMinutes = TSConfig.CaptureLockMinutes.Value;
            TSConfig.CaptureSeconds.Value = 600f; TSConfig.CaptureLockMinutes.Value = 0f;
            Configuration.pointsGraceMinutes.Value = 0f;
            yield return new WaitForSeconds(1.5f);
            Said($"on now: Red {PointsServer.On(Side.Red)}, Blue {PointsServer.On(Side.Blue)}");
            Check(PointsServer.On(Side.Red) >= 2 && PointsServer.On(Side.Blue) == 1, "P4 (Red has enough players on, Blue has one)");
            red.Go(In(North)); red2.Go(In(West));
            yield return new WaitForSeconds(5f);
            Check(Bar(North).Seconds == 0f && PhaseAt(North) == CapturePhase.Shielded && Capture.ShieldOf(Point(North).Territory) == ShieldReason.Closed, "P4b Red alone in the circle of a pass: nothing moves, and the player is told that it is closed", $"{Bar(North).Seconds:0.0} s, {PhaseAt(North)}");
            Check(Bar(West).Seconds > 2f && PhaseAt(West) == CapturePhase.Rising, "P4c an ordinary outpost has no such rule (its default): the bar rises", $"{Bar(West).Seconds:0.0} s");
            Configuration.pointsOutpostsNeedBoth.Value = true;
            Check(!PointsServer.MayCapture(Point(West).Territory), "P4d with OutpostsNeedBothSides on it has");
            Configuration.pointsOutpostsNeedBoth.Value = false;
            StandIn blue2 = StandIn.Join(8, "Blenda", away);
            SidesServer.Store.Assign(blue2.Account, Side.Blue, blue2.Name, "smoke", DateTime.UtcNow);
            yield return new WaitForSeconds(5f);
            Check(PointsServer.On(Side.Blue) == 2 && Bar(North).Seconds > 1f && PhaseAt(North) == CapturePhase.Rising, "P5 a second player of Blue comes on: the pass is open, the bar rises", $"{Bar(North).Seconds:0.0} s, {PhaseAt(North)}");
            blue2.Leave();
            yield return new WaitForSeconds(2.5f);
            float was = Bar(North).Seconds;
            yield return new WaitForSeconds(4f);
            Check(PointsServer.On(Side.Blue) == 1 && Bar(North).Seconds > was + 2f, "P6 they log off again: a capture that runs is not stopped by it", $"{was:0.0} -> {Bar(North).Seconds:0.0} s");
            Configuration.pointsGraceMinutes.Value = 10f;
            Check(PointsServer.On(Side.Blue) == 2, "P6b with StillCountsMinutes 10 they count for a while yet");

            // ---- 3: the side that is behind (measured on the real bar against the real clock)
            red.Go(away); red2.Go(away);
            Take(South, Side.Blue); Take(East, Side.Blue);
            yield return new WaitForSeconds(1.5f);
            Check(PointsServer.Held(2) == 2 && PointsServer.Held(1) == 0, "P7 (Blue holds two points, Red none)");
            Bar(Middle).Seconds = 0f;
            red.Go(In(Middle)); blue.Go(In(North));
            yield return new WaitForSeconds(3f);
            Bar(North).Seconds = 0f; Bar(North).Owner = CaptureSide.None;
            yield return new WaitForSeconds(2f);
            float t0 = Time.realtimeSinceStartup, r0 = Bar(Middle).Seconds, b0 = Bar(North).Seconds;
            yield return new WaitForSeconds(20f);
            float dt = Time.realtimeSinceStartup - t0, r1 = (Bar(Middle).Seconds - r0) / dt, b1 = (Bar(North).Seconds - b0) / dt;
            Check(Mathf.Abs(r1 - 1.3f) < 0.09f && Mathf.Abs(b1 - 1f) < 0.07f, "P7b Red, two points behind, takes a pass 1.3 times as fast; Blue as usual (measured over 20 s)", $"Red {r1:0.00}, Blue {b1:0.00}");
            Configuration.pointsOutpostsBehind.Value = false;
            Check(PointsServer.Speed(Point(West).Territory, 1) == 1f && PointsServer.Speed(Point(Middle).Territory, 1) > 1.2f, "P7c the outposts' own switch");
            Configuration.pointsOutpostsBehind.Value = true;
            Check(Mathf.Abs(PointsServer.Speed(Point(West).Territory, 1) - 1.3f) < 0.001f && PointsServer.Speed(Point(West).Territory, 77) == 1f && PointsServer.Speed(Point(West).Territory, 0) == 1f, "P7d on by default for them; nobody but the two sides gets it");

            // ---- a pass really taken by standing there, its shield, and 2: back to nobody
            blue.Go(away);
            Deeds deeds = WarServer.CurrentDeeds;
            int before = deeds.Get(red.PlayerId)?.Captures ?? 0;
            TSConfig.CaptureSeconds.Value = 5f;
            yield return WaitFor(() => Ground(Middle).IsHeld, 20f);
            yield return new WaitForSeconds(3f);
            Check(Ground(Middle).Holder == GuildSide(Side.Red) && StandardOf(Middle) != null && (deeds.Get(red.PlayerId)?.Captures ?? 0) == before + 1, "P8 Red takes the pass by standing there; its standard goes up; the war quests count it", Ground(Middle).Holder.ToString());
            Configuration.pointsGraceMinutes.Value = 0f;
            yield return new WaitForSeconds(3f);
            ZDO st = StandardOf(Middle);
            Check(st != null && st.GetInt("OP_shield", 0) == 1 && st.GetInt("OP_shieldWhy", 0) == 3, "P9 too few of Blue on: the pass's standard is shielded, and says why", st == null ? "no standard" : $"{st.GetInt("OP_shield", 0)} {st.GetInt("OP_shieldWhy", 0)}");
            blue2 = StandIn.Join(8, "Blenda", away);
            yield return new WaitForSeconds(3f);
            st = StandardOf(Middle);
            Check(st != null && st.GetInt("OP_shield", 0) == 0, "P9b both are on: it can be attacked");
            DateTime? northWas = Point(North).Due;
            int captures = WarServer.Journal.Count(l => l.StartsWith("capture:")), heard = blue.Got(Protocol.RpcCapture).Count;
            red.Go(away);
            Point(Middle).Due = DateTime.UtcNow.AddSeconds(-1);
            yield return new WaitForSeconds(9f);
            Check(!Ground(Middle).IsHeld && StandardOf(Middle) == null, "P10 its time is up: nobody's again, the standard is down", Ground(Middle).Holder.ToString());
            Check(Notices(blue, heard).Count(k => k == CaptureNoticeKind.Reset) == 1, "P10b every player is told, once");
            Check(WarServer.Journal.Count(l => l.StartsWith("capture:")) == captures && (deeds.Get(red.PlayerId)?.Captures ?? 0) == before + 1, "P10c it is no capture: no quest moves, nobody is paid");
            Check(FourToSix(Point(Middle).Due) && Point(North).Due == northWas && Ground(South).IsHeld, "P10d a new moment is drawn for it alone; the others keep their clocks and their holders");
            heard = blue.Got(Protocol.RpcCapture).Count;
            Point(Middle).Due = DateTime.UtcNow.AddSeconds(-1);
            yield return new WaitForSeconds(7f);
            Check(FourToSix(Point(Middle).Due) && !Notices(blue, heard).Contains(CaptureNoticeKind.Reset), "P11 a pass that is nobody's already: only a new moment, no message");
            Point(Middle).Due = DateTime.UtcNow.AddDays(2);
            yield return new WaitForSeconds(6f);
            Check(FourToSix(Point(Middle).Due), "P11b a moment two days off (the clock was set back): drawn anew");

            // ---- the camp goes up when somebody comes near
            int camps = WarServer.Journal.Count(l => l.StartsWith("camp:"));
            PlacedCamp camp = PlacedCamps.Of(Point(North).Territory);
            Check(!camp.Built && PlacedCamps.PiecesOf(camp).Count == 0, "P12 (no camp yet: nobody has been near, only stood there from afar)", $"built {camp.Built}");
            red.Go(In(North, 150f));
            yield return WaitFor(() => camp.Built, 90f);
            List<ZDO> pieces = PlacedCamps.PiecesOf(camp);
            Check(camp.Built && pieces.Count == CampLayout.Pieces.Length && pieces.All(z => CampLayout.Pieces.Any(c => c.Prefab.GetStableHashCode() == z.GetPrefab())), "P12b a player comes within 250 m: the ready-made camp stands, piece for piece the same", $"{pieces.Count} of {CampLayout.Pieces.Length}");
            Check(camp.Levelled && WarServer.Journal.Count(l => l.StartsWith("camp:")) == camps, "P12c on levelled ground; no hidden camp was found by it");
            // a gate shut by its holders, a wall broken: nobody's again means the gates stand open; the wall is the players' business until a new season
            Take(North, Side.Red);
            ZDO gate = pieces.First(z => z.GetPrefab() == CampLayout.Gate.GetStableHashCode()), wall = pieces.First(z => z.GetPrefab() == "OP_PalisadeWall".GetStableHashCode());
            CaptureStandards.WriteOwned(gate, () => gate.Set(ZDOVars.s_state, 0));
            ScatteredCamps.Destroy(wall);
            yield return new WaitForSeconds(2f);
            Point(North).Due = DateTime.UtcNow.AddSeconds(-1);
            yield return new WaitForSeconds(7f);
            Check(!Ground(North).IsHeld && gate.GetInt(ZDOVars.s_state, 0) == 1 && PlacedCamps.PiecesOf(camp).Count == CampLayout.Pieces.Length - 1, "P13 nobody's again: the gate its holders shut stands open, a broken wall stays broken", $"{PlacedCamps.PiecesOf(camp).Count}");

            // ---- the file changes under the running server
            string file = File.ReadAllText(PointsServer.FilePath);
            JObject o = JObject.Parse(file);
            int west = Ground(West).Id, north = Ground(North).Id;
            void Write(JObject j, int ahead) { File.WriteAllText(PointsServer.FilePath, j.ToString()); File.SetLastWriteTimeUtc(PointsServer.FilePath, DateTime.UtcNow.AddSeconds(ahead)); }
            ((JArray)o["points"])[0]["x"] = "oops";
            ((JArray)o["points"])[3]["x"] = -1100;
            Write(o, 5);
            yield return new WaitForSeconds(7f);
            Check(Ground(North)?.Id == north && Ground(West)?.Id == west && OutpostHooks.Placed().Length == 5, "P14 a slip in the file: nothing is taken away or moved");
            o = JObject.Parse(file);
            ((JArray)o["points"])[3]["x"] = -1100;
            Write(o, 15);
            yield return new WaitForSeconds(7f);
            PointsStand("P14b (one point moved)");
            Check(Ground(West).Id != west && TerritoryStore.Get(west) == null && Ground(North).Id == north, "P14c only that one is new", $"#{west} -> #{Ground(West).Id}");
            ((JArray)o["points"]).RemoveAt(4);
            Write(o, 25);
            yield return new WaitForSeconds(7f);
            Check(PointsServer.Store.Points.Count == 4 && OutpostHooks.Placed().Length == 4 && Point(East) == null, "P14d one taken out of the file goes");
            Write(JObject.Parse(file), 35);
            yield return new WaitForSeconds(7f);
            PointsStand("P14e (the first file again)");
            string status = SidesCommands.Run("gmw_sides", new string[0]);
            Check(AllPoints.All(a => status.Contains($"'{a}'")) && status.Contains("nobody's at"), "P15 gmw_sides shows an admin the points, who has them and when a pass goes back", status.Split('\n').Last());

            // left for the next start: a pass whose time comes while the server is off, and one that is held through it
            Take(Middle, Side.Blue); Take(South, Side.Red); Take(West, Side.Red);
            yield return new WaitForSeconds(3f);
            Point(Middle).Due = DateTime.UtcNow.AddSeconds(8);
            PointsServer.Save();
            TSConfig.CaptureSeconds.Value = seconds; TSConfig.CaptureLockMinutes.Value = lockMinutes; Configuration.pointsGraceMinutes.Value = 10f;
        }

        private void KeepPoints(JObject kept)
        {
            kept["points"] = new JObject(AllPoints.Select(a => new JProperty(a, new JObject { ["id"] = Ground(a).Id, ["held"] = Ground(a).Holder.GuildId, ["due"] = "at " + Point(a).Due?.ToString("s") })));
        }

        private void PointsAfterRestart(JObject kept)
        {
            JToken K(string a, string k) => kept["points"][a][k];
            PointsStand("R20");
            Check(AllPoints.All(a => Ground(a)?.Id == (int)K(a, "id")), "R20b the same outposts as before, not new ones");
            Check(!Ground(Middle).IsHeld && (int)K(Middle, "held") == 2 && FourToSix(Point(Middle).Due), "R21 the pass whose time came while the server was off is nobody's from the start, with a new moment", $"held before by {K(Middle, "held")}");
            Check(Ground(South).Holder.GuildId == 1 && Ground(West).Holder.GuildId == 1 && "at " + Point(South).Due?.ToString("s") == (string)K(South, "due"), "R21b the others keep their holders, and a pass its moment to the second");
            Check(PlacedCamps.Of(Ground(North).Id).Built && PlacedCamps.PiecesOf(PlacedCamps.Of(Ground(North).Id)).Count == CampLayout.Pieces.Length - 1, "R22 the camp that stood still stands");
        }

        private void PointsAfterSeason(string dir, string world)
        {
            PointsStand("R23 (a new season)");
            Check(AllPoints.All(a => !Ground(a).IsHeld) && new[] { North, Middle, South }.All(a => FourToSix(Point(a).Due)), "R23b all of them are nobody's, every clock starts anew");
            Check(!PlacedCamps.Of(Ground(North).Id).Built, "R23c what is missing of a camp goes up again when somebody next comes near");
            Check(File.Exists(Path.Combine(dir, "points.json")) && PointsStore.FromJson(File.ReadAllText(Path.Combine(dir, world + ".points.json"))).Points.Count == 5, "R23d the old season's points are in the archive");
        }

        /// <summary>The files of a real season on the world they were made for: everything stands, and every camp goes up when somebody comes by.</summary>
        private IEnumerator Season()
        {
            yield return WaitFor(() => WorldUp && SidesServer.Up, 240f);
            yield return new WaitForSeconds(12f);
            Check(SidesServer.Ready && PointsServer.Working && PointsServer.Wanted.Clean, "E1 the season's files are read, without a slip", SidesServer.NotReadyWhy);
            if (!PointsServer.Working) yield break;
            List<PointDef> want = PointsServer.Wanted.Points;
            Check(OutpostHooks.Placed().Length == want.Count && want.All(d => Ground(d.Name) != null && !Ground(d.Name).IsHeld), "E2 every point stands, nobody's", $"{want.Count(d => d.Kind == PointKind.Pass)} passes, {want.Count(d => d.Kind == PointKind.Outpost)} outposts");
            float nearest = float.MaxValue; string pair = "";
            foreach (PointDef a in want) foreach (PointDef b in want) { float d = Mathf.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)); if (a != b && d < nearest) { nearest = d; pair = a.Name + " and " + b.Name; } }
            Check(nearest >= 130f, "E3 no two are nearer than 130 m", $"{pair}: {nearest:0} m");
            StandIn s = StandIn.Join(1, "Astrid", new Vector3(0f, 40f, 0f));
            int up = 0;
            foreach (PointDef d in want)
            {
                PlacedCamp camp = PlacedCamps.Of(Point(d.Name).Territory);
                var land = new GroundProbe();
                float low = float.MaxValue, high = float.MinValue;
                for (float dx = -CampLayout.Radius; dx <= CampLayout.Radius; dx += 4f) for (float dz = -CampLayout.Radius; dz <= CampLayout.Radius; dz += 4f) if (dx * dx + dz * dz <= CampLayout.Radius * CampLayout.Radius) { float h = land.HeightAt(d.X + dx, d.Z + dz); low = Mathf.Min(low, h); high = Mathf.Max(high, h); }
                s.Go(new Vector3(d.X + 100f, 40f, d.Z));
                yield return WaitFor(() => camp.Built, 60f);
                yield return new WaitForSeconds(0.5f);
                List<ZDO> pieces = PlacedCamps.PiecesOf(camp);
                var probe = new GroundProbe();
                float worst = pieces.Count == 0 ? 99f : pieces.Max(z => Mathf.Abs(z.GetPosition().y - probe.HeightAt(z.GetPosition().x, z.GetPosition().z)));
                float span = pieces.Count == 0 ? 99f : pieces.Max(z => z.GetPosition().y) - pieces.Min(z => z.GetPosition().y);
                if (camp.Built && pieces.Count == CampLayout.Pieces.Length && worst < 0.2f) up++;
                Check(camp.Built && pieces.Count == CampLayout.Pieces.Length && worst < 0.2f && span < 1.5f, $"E4 {d.Name}: its camp stands whole, on the ground and level", $"{pieces.Count} pieces, {worst:0.00} m off the ground, {span:0.0} m between the highest and the lowest; the land rose {high - low:0.0} m, lowest {low - GroundProbe.WaterLevel:0.0} m above the water, {WorldGenerator.instance.GetBiome(d.X, d.Z)}");
            }
            Said($"camps up: {up} of {want.Count}");
        }

        private IEnumerator PointsAfterNewWorld(StandIn a)
        {
            PointsStand("R24 (a new world with the old name)");
            Check(PlacedCamps.All.Count == 5 && PlacedCamps.All.All(c => !c.Built), "R24b placed anew: none twice, no camp taken to be standing");
            PlacedCamp camp = PlacedCamps.Of(Ground(North).Id);
            a.Go(In(North, 150f));
            yield return WaitFor(() => camp.Built, 60f);
            List<ZDO> pieces = PlacedCamps.PiecesOf(camp);
            Check(camp.Built && pieces.Count == CampLayout.Pieces.Length, "R24c and its camp goes up whole", $"{pieces.Count}");
        }
    }
}
