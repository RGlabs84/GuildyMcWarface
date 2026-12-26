extern alias smoothbrain;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using GuildyMcWarface;
using GuildyMcWarface.Sides;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using GuildsList = smoothbrain::Guilds.GuildList;
using GuildsApi = smoothbrain::Guilds.API;
using Ref = smoothbrain::Guilds.PlayerReference;

namespace SidesSmoke
{
    // The parts that need Guilds, TerroritySmellatory and QuestyMcTreasureface beside it: first, restart, off.
    [BepInPlugin("wubarrk.sidessmoke", "SidesSmoke", "1.0.0")]
    [BepInDependency(GuildyMcWarface.Plugin.PluginGUID)]
    public partial class SidesSmoke : Smoke
    {
        protected override IEnumerator Chosen() => Phase == "first" ? First() : Phase == "restart" ? Restart() : Phase == "off" ? Off() : Phase == "season" ? Season() : null;

        // parts of the driver that stay on the studio's machine (*.local.cs, not in the repository)
        partial void LocalFirst(StandIn red, StandIn blue, ref IEnumerator run);
        partial void LocalOff(StandIn a, StandIn b, ref IEnumerator run);

        private static string Kept => Path.Combine(Paths.ConfigPath, "sides-smoke-kept.json");

        private static List<string> Members(string guild) => GuildsApi.GetGuild(guild)?.Members.Keys.Select(r => r.id + ":" + r.name).OrderBy(x => x, StringComparer.Ordinal).ToList() ?? new List<string>();
        private static bool AllMembers(string guild) => GuildsApi.GetGuild(guild).Members.Values.All(m => m.rank.ToString() == "Member");
        private static bool In(string guild, StandIn s) => Members(guild).Contains(s.Account + ":" + s.Name);
        private static string GuildFile(string guild) => Path.Combine(smoothbrain::Guilds.Guilds.GuildsPath, guild + ".yml");

        // ---- the first start -----------------------------------------------------------------------------------------------------------------------------

        private IEnumerator First()
        {
            yield return WaitFor(() => WorldUp && SidesServer.Up, 240f);
            yield return new WaitForSeconds(7f);
            Check(SidesServer.Ready, "F1 two-sides mode is on and ready", SidesServer.NotReadyWhy);
            if (!SidesServer.Ready) yield break;
            SideSetup setup = SidesServer.Setup;
            var red = GuildsApi.GetGuild("Red"); var blue = GuildsApi.GetGuild("Blue");
            Check(red != null && blue != null && red.General.id == 1 && blue.General.id == 2 && red.General.color == "#FF4A3D" && blue.General.color == "#6AA0FF" && red.Members.Count == 0 && blue.Members.Count == 0,
                "F2 the two guilds exist: Red and Blue, numbers 1 and 2, their colours, nobody in them", red == null || blue == null ? "missing" : $"{red.General.id} {red.General.color} / {blue.General.id} {blue.General.color}");
            Check(File.Exists(GuildFile("Red")) && File.Exists(GuildFile("Blue")), "F2b and Guilds has written their files", GuildFile("Red"));
            Portals("F3", setup);

            Vector3 far = new Vector3(400f, 40f, 400f);
            StandIn a = StandIn.Join(1, "Astrid", far);
            var r = a.Ask(Side.Red);
            Check(r.verdict == Verdict.TooFar && SidesServer.Store.SideOf(a.Account) == Side.None, "F4 a player whom the server sees 400 m away gets nothing at a portal", r.verdict.ToString());
            a.Go(AtGate(Side.Red));
            Said("the next error line (the side file cannot be written) is made on purpose");
            Directory.CreateDirectory(SidesServer.StorePath + ".tmp");
            r = a.Ask(Side.Red);
            Check(r.verdict == Verdict.NotReady && SidesServer.Store.SideOf(a.Account) == Side.None && Members("Red").Count == 0, "F4b when the side cannot be written down, nobody is let in", r.verdict.ToString());
            Directory.Delete(SidesServer.StorePath + ".tmp");
            r = a.Ask(Side.Red);
            Vector3 home = SidesServer.At(setup.Red.Home, 1f);
            Check(r.verdict == Verdict.Joined && r.side == Side.Red && Vector3.Distance(r.home, home) < 0.01f && Mathf.Abs(r.yaw - setup.Red.Home.Yaw) < 0.01f, "F5 at the red portal without a side: joined, and sent to Red's home", $"{r.verdict} {r.home}");
            Check(In("Red", a) && AllMembers("Red") && !In("Blue", a), "F5b in the guild Red, as an ordinary member", string.Join(",", Members("Red")));
            Check(SideStore.FromJson(File.ReadAllText(SidesServer.StorePath)).SideOf(a.Account) == Side.Red && File.ReadAllText(GuildFile("Red")).Contains("Astrid"), "F5c on disk before the player leaves: the side file and Guilds' own file");
            Check(SideNews.Read(Configuration.sidesNews.Value).SideOf(a.Account) == Side.Red, "F5d and every game is told");
            r = a.Ask(Side.Red);
            Check(r.verdict == Verdict.Home && Vector3.Distance(r.home, home) < 0.01f, "F6 the own portal again: home", r.verdict.ToString());
            a.Go(AtGate(Side.Blue));
            r = a.Ask(Side.Blue);
            Check(r.verdict == Verdict.OtherSide && r.home == Vector3.zero && !In("Blue", a), "F7 the other portal: refused, and not told where that home is", r.verdict.ToString());
            int answers = a.Got(SidesServer.AnswerRpc).Count;
            for (int i = 0; i < 50; i++) a.Send(SidesServer.AskRpc, (int)Side.Blue);
            Check(a.Got(SidesServer.AnswerRpc).Count - answers <= 1, "F7b fifty requests at once get one answer at most", $"{a.Got(SidesServer.AnswerRpc).Count - answers}");
            Check(a.Ask((Side)5).verdict == Verdict.NotReady && a.Ask(Side.None).verdict == Verdict.NotReady, "F7c a portal that does not exist");

            // the account, not the character
            a.Leave();
            StandIn a2 = StandIn.Join(1, "Alfhild", AtGate(Side.Blue), 1);
            yield return new WaitForSeconds(2.5f);
            Check(In("Red", a2) && Members("Red").Count == 2, "F8 another character of the same account is in Red by itself, seconds after joining", string.Join(",", Members("Red")));
            r = a2.Ask(Side.Blue);
            Check(r.verdict == Verdict.OtherSide, "F8b and is refused at the blue portal", r.verdict.ToString());

            // the balance: red has 1 account
            var more = new List<StandIn>();
            var got = new List<Verdict>();
            for (int i = 2; i <= 5; i++) { StandIn s = StandIn.Join(i, "Viking" + i, AtGate(Side.Red)); more.Add(s); got.Add(s.Ask(Side.Red).verdict); }
            Check(got.SequenceEqual(new[] { Verdict.Joined, Verdict.Joined, Verdict.Joined, Verdict.Closed }), "F9 with MaxLead 3: red takes players to a lead of 4, then it is shut", string.Join(",", got));
            Check(!SideNews.Read(Configuration.sidesNews.Value).Red.Open && SideNews.Read(Configuration.sidesNews.Value).Blue.Open, "F9b every game is told that red is shut and blue open");
            r = more[0].Ask(Side.Red);
            Check(r.verdict == Verdict.Home, "F9c whoever belongs to red still gets through", r.verdict.ToString());
            StandIn b = more[3];
            b.Go(AtGate(Side.Blue));
            r = b.Ask(Side.Blue);
            Check(r.verdict == Verdict.Joined && In("Blue", b) && SidesServer.GateOpen(Side.Red, DateTime.UtcNow), "F10 the refused one joins blue, and red is open again", r.verdict.ToString());
            SidesServer.Store.Accounts[more[0].Account].Seen = DateTime.UtcNow.AddDays(-8);
            SidesServer.Store.Accounts[more[1].Account].Seen = DateTime.UtcNow.AddDays(-8);
            Check(SidesServer.Counted(Side.Red, DateTime.UtcNow) == 2 && SidesServer.Store.Total(Side.Red) == 4, "F11 accounts that were away for 8 days are not counted, and keep their side", $"{SidesServer.Counted(Side.Red, DateTime.UtcNow)} of {SidesServer.Store.Total(Side.Red)}");

            IEnumerator local = null;
            LocalFirst(a2, b, ref local);
            if (local != null) yield return local; else NotAssessed("G who may change the guilds", "the local part of this driver is not here (*.local.cs)");
            yield return Keeper(a2, b);
            yield return Commands(a2, b);
            yield return War(a2, b, more);
            yield return Passes(a2, b, more);

            // what the next start must find again
            var kept = new JObject
            {
                ["store"] = SidesServer.Store.ToJson(), ["red"] = new JArray(Members("Red").ToArray()), ["blue"] = new JArray(Members("Blue").ToArray()),
                ["portals"] = new JArray(SideGates.AllInWorld().Select(z => z.GetInt(SideGates.SideKey) + "@" + z.GetPosition().ToString("F2")).OrderBy(x => x).ToArray())
            };
            KeepPoints(kept);
            File.WriteAllText(Kept, kept.ToString());
        }

        private void Portals(string n, SideSetup setup)
        {
            List<ZDO> all = SideGates.AllInWorld();
            string say = string.Join("; ", all.Select(z => $"{(Side)z.GetInt(SideGates.SideKey)} {z.GetPosition().ToString("F1")}"));
            Check(all.Count == 2 && SideRules.Both.All(s => all.Count(z => z.GetInt(SideGates.SideKey) == (int)s && SideRules.Within(z.GetPosition().x, z.GetPosition().z, setup.Of(s).Gate.X, setup.Of(s).Gate.Z, 0.1f)) == 1),
                n + " one portal for each side, where the file says", say);
            Check(all.All(z => z.Persistent && ZNetScene.instance.GetPrefab(z.GetPrefab()) == SideGates.Clone), n + "b saved with the world, and the server knows their prefab");
            ZDO low = all.FirstOrDefault(z => z.GetInt(SideGates.SideKey) == (int)Side.Red);
            float ground = WorldGenerator.instance.GetHeight(setup.Red.Gate.X, setup.Red.Gate.Z);
            Check(low != null && Mathf.Abs(low.GetPosition().y - Mathf.Max(ground, ZoneSystem.instance.m_waterLevel)) < 0.01f && low.GetInt(SideGates.GroundKey) == 1, n + "c a place without a height stands on the world's own ground", low == null ? "" : $"{low.GetPosition().y:0.00}, ground {ground:0.00}");
            GameObject p = SideGates.Clone;
            Check(p.GetComponent<Piece>() == null && p.GetComponent<WearNTear>() == null && p.GetComponentInChildren<TeleportWorld>(true) == null && p.GetComponentInChildren<TeleportWorldTrigger>(true) == null &&
                  p.GetComponentsInChildren<SideGateTrigger>(true).Count(t => t.GetComponent<Collider>() != null && t.GetComponent<Collider>().isTrigger) == 1 && p.GetComponent<SideGate>() != null && p.GetComponent<ZNetView>() != null,
                n + "d vanilla's portal without its works: nothing to build, break or name, one doorway that asks us");
            Sign(n, p);
            Check(!Game.instance.PortalPrefabHash.Contains(SideGates.Hash) && !ZDOMan.instance.GetPortalList().Any(z => z.GetPrefab() == SideGates.Hash), n + "e the game does not count them as portals");
        }

        private void Sign(string n, GameObject gate)
        {
            SideSignBoard board = gate.GetComponentInChildren<SideSignBoard>(true);
            var texts = board == null ? new TMPro.TMP_Text[0] : board.GetComponentsInChildren<TMPro.TMP_Text>(true);
            Check(board != null && texts.Length == 2 && texts.Select(t => t.name).OrderBy(x => x).SequenceEqual(new[] { SideSignBoard.LineText, SideSignBoard.NameText }) && texts.All(t => t.font != null) &&
                  board.GetComponentsInChildren<MeshRenderer>(true).Length == 3 && board.GetComponentsInChildren<MeshFilter>(true).All(m => m.sharedMesh != null), n + "f the sign is part of the portal: a board, two posts, two lines of text", $"{texts.Length} texts, {board?.GetComponentsInChildren<MeshRenderer>(true).Length} meshes");
            Check(board != null && board.GetComponentsInChildren<Collider>(true).Length == 0 && board.GetComponentsInChildren<global::Sign>(true).Length == 0 && gate.GetComponentsInChildren<ZNetView>(true).Length == 1 &&
                  gate.GetComponentsInChildren<Piece>(true).Length == 0 && gate.GetComponentsInChildren<WearNTear>(true).Length == 0, n + "g nothing on it to write on, break, take or run into, and no object of its own");
            Bounds door = new Bounds(new Vector3(0f, 1.6f, 0f), new Vector3(4.3f, 3.3f, 1.3f));
            Vector3 at = board == null ? Vector3.zero : board.transform.localPosition;
            Check(at.x - 1.55f > door.max.x && at.z > 0f, n + "h it stands beside the doorway, towards the front", at.ToString("F2"));
            // the colours, read back from a painted copy: every part that burns or glows has the side's own colour as its strongest
            foreach (var x in new[] { (hex: "#6AA0FF", blue: true), (hex: "#FF4A3D", blue: false) })
            {
                GameObject copy = UnityEngine.Object.Instantiate(gate, Kit.Shelf, false);
                SideGate.Paint(copy, x.hex);
                var seen = new List<Color>();
                int flames = 0;
                foreach (ParticleSystem p in copy.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (p.name == "Black_suck") continue;
                    if (p.customData.enabled)
                    {
                        flames++;
                        foreach (var d in new[] { ParticleSystemCustomData.Custom1, ParticleSystemCustomData.Custom2 }) seen.AddRange(p.customData.GetColor(d).gradient.colorKeys.Select(k => k.color));
                    }
                    else { seen.Add(p.main.startColor.colorMin); seen.Add(p.main.startColor.colorMax); }
                    if (p.trails.enabled) seen.AddRange(p.trails.colorOverTrail.gradient.colorKeys.Select(k => k.color));
                }
                seen.AddRange(copy.GetComponentsInChildren<Light>(true).Select(l => l.color));
                Check(flames == 1 && seen.Count >= 11 && seen.All(c => x.blue ? c.b > c.r * 1.3f && c.b >= c.g : c.r > c.b * 1.3f && c.r > c.g * 1.3f), n + "i painted " + (x.blue ? "blue: no part of it burns orange" : "red: no part of it burns orange"), string.Join(" ", seen.Select(c => $"({c.r:0.0} {c.g:0.0} {c.b:0.0})").Distinct()));
                UnityEngine.Object.DestroyImmediate(copy);
            }
            string de = GmwLocalization.Words["German"]["gmw_side_sign_join"], en = Localization.instance.Localize("$gmw_side_sign_join", "Blue");
            Check(en == "Join the Blue side" && de == "Schließ dich $1 an" && GmwLocalization.Words.Count(w => new[] { "join", "closed", "home", "other", "shut" }.All(k => w.Value.ContainsKey("gmw_side_sign_" + k))) == 10, n + "j the sign's words are there in ten languages", en + " / " + de);
        }

        // ---- the keeper ----------------------------------------------------------------------------------------------------------------------------------

        private IEnumerator Keeper(StandIn red, StandIn blue)
        {
            List<string> r0 = Members("Red"), b0 = Members("Blue");
            // on the server itself something else changes them: another mod, a hand in the file
            GuildsApi.RemovePlayerFromGuild(new Ref { id = red.Account, name = red.Name });
            GuildsApi.UpdatePlayerRank(new Ref { id = blue.Account, name = blue.Name }, smoothbrain::Guilds.Ranks.Leader);
            GuildsApi.AddPlayerToGuild(new Ref { id = "Steam_76561190000000099", name = "Stranger" }, GuildsApi.GetGuild("Blue"));
            Check(!In("Red", red) && !AllMembers("Blue") && Members("Blue").Count == b0.Count + 1, "H1 (the change was really made)");
            yield return new WaitForSeconds(6.5f);
            Check(Members("Red").SequenceEqual(r0) && Members("Blue").SequenceEqual(b0), "H2 seconds later: who was missing is back, who does not belong is out", string.Join(",", Members("Blue")));
            Check(AllMembers("Blue") && AllMembers("Red"), "H3 and everybody is an ordinary member again");
            var third = new smoothbrain::Guilds.Guild { Name = "Old Friends" }; third.General.id = 40;
            third.Members[new Ref { id = red.Account, name = red.Name }] = new smoothbrain::Guilds.GuildMember();
            third.Members[new Ref { id = "Steam_76561190000000098", name = "Without a side" }] = new smoothbrain::Guilds.GuildMember();
            GuildsList.guildList["Old Friends"] = third;
            GuildsList.updateGuild("Old Friends");
            Check(Members("Old Friends").Count == 2, "H4 (a third guild with two members is there)");
            yield return new WaitForSeconds(6.5f);
            Check(Members("Old Friends").Count == 1 && !In("Old Friends", red) && In("Red", red), "H5 a player of a side is in no third guild; the others in it are left alone", string.Join(",", Members("Old Friends")));
            GuildsApi.DeleteGuild(GuildsApi.GetGuild("Old Friends"));

            // the world's own portals
            int wood = "portal_wood".GetStableHashCode();
            ZDO P(float x) { ZDO z = ZDOMan.instance.CreateNewZDO(new Vector3(x, 40f, 300f), wood); z.SetPrefab(wood); z.Persistent = true; z.Set(ZDOVars.s_tag, "smoke"); return z; }
            ZDO p1 = P(300f), p2 = P(320f);
            bool Paired() => !p1.GetConnectionZDOID(ZDOExtraData.ConnectionType.Portal).IsNone() || !p2.GetConnectionZDOID(ZDOExtraData.ConnectionType.Portal).IsNone();
            Game.instance.ConnectPortals();
            Check(!Paired(), "H6 two portals of players with one name do not connect");
            Configuration.sidesOnlyGates.Value = false;
            Game.instance.ConnectPortals();
            Check(Paired(), "H6b with OnlySidePortals off they do (so the check above can fail)");
            Configuration.sidesOnlyGates.Value = true;
            Game.instance.ConnectPortals();
            Check(!Paired() && p1.IsValid() && p2.IsValid(), "H6c switched on again they come apart, and none is destroyed");
            foreach (ZDO z in new[] { p1, p2 }) { z.SetOwner(ZDOMan.GetSessionID()); ZDOMan.instance.DestroyZDO(z); }

            // a portal that is gone or doubled
            ZDO gone = SideGates.AllInWorld().First(z => z.GetInt(SideGates.SideKey) == (int)Side.Blue);
            gone.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(gone);
            yield return new WaitForSeconds(6.5f);
            Portals("H7 (one was destroyed)", SidesServer.Setup);
        }

        // ---- the admin's commands ------------------------------------------------------------------------------------------------------------------------

        private IEnumerator Commands(StandIn red, StandIn blue)
        {
            string Last(StandIn s) => s.Got("RemotePrint").LastOrDefault()?.ReadString() ?? "(nothing)";
            string file = File.ReadAllText(SidesServer.SetupPath);
            blue.Send("RPC_RemoteCommand", "gmw_home blue 1 2");
            blue.Send("RPC_RemoteCommand", $"gmw_side {blue.Name} red");
            blue.Send("RPC_RemoteCommand", "gmw_season reset confirm");
            Check(File.ReadAllText(SidesServer.SetupPath) == file && SidesServer.Store.SideOf(blue.Account) == Side.Blue && SidesServer.Store.Season == 1 && (Last(blue).Contains("not admin") || Last(blue).Contains("Unauthorized")), "C1 the commands of somebody who is no admin do nothing", Last(blue));
            ZNet.instance.m_adminList.Add(red.Account);
            red.Send("RPC_RemoteCommand", "gmw_sides");
            Check(Last(red).Contains("season 1") && Last(red).Contains("Red") && Last(red).Contains("Blue"), "C2 an admin asks how it stands and is answered in their own console", Last(red).Replace("\n", " / "));
            red.Send("RPC_RemoteCommand", "gmw_home blue 700.5 44.25 -60 180");
            SideSetup now = SideSetup.FromJson(File.ReadAllText(SidesServer.SetupPath), new List<string>());
            Check(now.Blue.Home.X == 700.5f && now.Blue.Home.HasY && now.Blue.Home.Y == 44.25f && now.Blue.Home.Yaw == 180f && SideNews.Read(Configuration.sidesNews.Value).Blue.X == 700.5f, "C3 a home set by command: in the file, and told to every game", Last(red));
            Vector3 was = SideGates.AllInWorld().First(z => z.GetInt(SideGates.SideKey) == (int)Side.Red).GetPosition();
            red.Send("RPC_RemoteCommand", "gmw_portal red -9 14");
            yield return new WaitForSeconds(1f);
            Vector3 there = SideGates.AllInWorld().First(z => z.GetInt(SideGates.SideKey) == (int)Side.Red).GetPosition();
            Check(there.x == -9f && there.z == 14f && SideGates.AllInWorld().Count == 2, "C4 a portal moved by command stands there, and nowhere else", $"{was} -> {there}");
            foreach (string wrong in new[] { "gmw_portal", "gmw_portal green 1 2", "gmw_home red 1", "gmw_home red a b", "gmw_home red 1e9 0", "gmw_side", "gmw_side nobody-here red", "gmw_season reset" }) red.Send("RPC_RemoteCommand", wrong);
            Check(SidesServer.Store.Season == 1 && SidesServer.Store.SideOf(red.Account) == Side.Red && SideSetup.FromJson(File.ReadAllText(SidesServer.SetupPath), new List<string>()).Red.Gate.X == -9f, "C5 eight half or wrong commands change nothing");
            red.Send("RPC_RemoteCommand", $"gmw_side {blue.Name} red");
            Check(SidesServer.Store.SideOf(blue.Account) == Side.Red && In("Red", blue) && !In("Blue", blue), "C6 an admin moves a player by name", Last(red));
            red.Send("RPC_RemoteCommand", $"gmw_side {blue.Account.Substring(6)} blue");
            Check(SidesServer.Store.SideOf(blue.Account) == Side.Blue && In("Blue", blue) && !In("Red", blue), "C6b and back by number", Last(red));
            red.Send("RPC_RemoteCommand", "gmw_side Steam_76561190000000077 blue");
            Check(SidesServer.Store.SideOf("Steam_76561190000000077") == Side.Blue, "C6c and somebody who was never here, by platform id", Last(red));
            red.Send("RPC_RemoteCommand", "gmw_side Steam_76561190000000077 none");
            Check(SidesServer.Store.SideOf("Steam_76561190000000077") == Side.None, "C6d and takes a side away", Last(red));
            ZNet.instance.m_adminList.Remove(red.Account);

            // a script writes the file while the server runs
            SideSetup s = SidesServer.Setup;
            s.Red.Gate.X = -6f; s.Red.Gate.Z = 10f;
            File.WriteAllText(SidesServer.SetupPath, s.ToJson());
            File.SetLastWriteTimeUtc(SidesServer.SetupPath, DateTime.UtcNow.AddSeconds(3));
            yield return new WaitForSeconds(6.5f);
            Portals("C7 (the file changed on disk)", SidesServer.Setup);
            File.WriteAllText(SidesServer.SetupPath, "{ broken");
            File.SetLastWriteTimeUtc(SidesServer.SetupPath, DateTime.UtcNow.AddSeconds(9));
            yield return new WaitForSeconds(6.5f);
            Check(SidesServer.Ready && SidesServer.Setup.Red.Gate != null && SideGates.AllInWorld().Count == 2, "C8 a broken file changes nothing: the last good one stays in use");
            SidesServer.WriteSetup();
        }

        // ---- the second start ----------------------------------------------------------------------------------------------------------------------------

        private IEnumerator Restart()
        {
            yield return WaitFor(() => WorldUp && SidesServer.Up, 240f);
            yield return new WaitForSeconds(7f);
            JObject kept = JObject.Parse(File.ReadAllText(Kept));
            string[] L(string k) => kept[k].Select(x => (string)x).ToArray();
            SideStore was = SideStore.FromJson((string)kept["store"]);
            Check(SidesServer.Ready && SidesServer.Store.Season == was.Season && SidesServer.Store.Accounts.Count == was.Accounts.Count &&
                  was.Accounts.All(a => SidesServer.Store.SideOf(a.Key) == a.Value.Side && SidesServer.Store.Accounts[a.Key].Characters.SetEquals(a.Value.Characters)), "R1 after a restart every account has its side and its characters", $"{SidesServer.Store?.Accounts.Count} of {was.Accounts.Count}");
            Check(L("red").Length > 0 && Members("Red").SequenceEqual(L("red")) && Members("Blue").SequenceEqual(L("blue")), "R2 the two guilds have the same members", $"{Members("Red").Count} and {Members("Blue").Count}");
            string[] portals = SideGates.AllInWorld().Select(z => z.GetInt(SideGates.SideKey) + "@" + z.GetPosition().ToString("F2")).OrderBy(x => x).ToArray();
            Check(portals.Length == 2 && portals.SequenceEqual(L("portals")), "R3 the two portals stand where they stood, and there are still two", string.Join("; ", portals));
            Portals("R3 ", SidesServer.Setup);
            PointsAfterRestart(kept);
            string deeds = GuildyMcWarface.War.WarServer.DeedsPath;
            string deedsWere = File.Exists(deeds) ? File.ReadAllText(deeds) : null;

            // an archive that cannot be written: nothing is cleared
            if (Directory.Exists(SidesServer.ArchiveRoot)) NotAssessed("R3f a season that cannot be archived", "there is an archive already");
            else
            {
                File.WriteAllText(SidesServer.ArchiveRoot, "in the way");
                bool ended = SidesServer.NewSeason("the smoke", null, out string said);
                Check(!ended && SidesServer.Store.Season == was.Season && SidesServer.Store.Accounts.Count == was.Accounts.Count && Members("Red").SequenceEqual(L("red")), "R3f a season that cannot be put in the archive does not end, and nothing is cleared", said);
                File.Delete(SidesServer.ArchiveRoot);
            }

            // a new season, asked for by a file
            string red0 = File.ReadAllText(GuildFile("Red"));
            StandIn a = StandIn.Join(1, "Alfhild", AtGate(Side.Blue), 1);
            File.WriteAllText(SidesServer.SwitchPath, "");
            yield return new WaitForSeconds(7f);
            string[] dirs = Directory.GetDirectories(SidesServer.ArchiveRoot, "*season-1*");
            string world = Files.SafeName(ZNet.World.m_name);
            Check(SidesServer.Store.Season == was.Season + 1 && SidesServer.Store.Accounts.Count == 0 && Members("Red").Count == 0 && Members("Blue").Count == 0, "R4 the file 'season-reset' ends the season: nobody has a side, both guilds are empty", $"season {SidesServer.Store.Season}, {SidesServer.Store.Accounts.Count} accounts");
            Check(dirs.Length == 1 && SideStore.FromJson(File.ReadAllText(Path.Combine(dirs[0], world + ".sides.json"))).Accounts.Count == was.Accounts.Count && File.ReadAllText(Path.Combine(dirs[0], "Guilds", "Red.yml")) == red0 &&
                  File.Exists(Path.Combine(dirs[0], "two-sides.json")) && (deedsWere == null || File.ReadAllText(Path.Combine(dirs[0], world + ".deeds.json")) == deedsWere), "R5 everything of the old season is in the archive, unchanged", dirs.Length == 1 ? string.Join(", ", Directory.GetFiles(dirs[0], "*", SearchOption.AllDirectories).Select(Path.GetFileName)) : $"{dirs.Length} folders");
            Check(!File.Exists(SidesServer.SwitchPath) && GuildsApi.GetGuild("Red").General.id == 1 && GuildsApi.GetGuild("Blue").General.id == 2 && SideGates.AllInWorld().Count == 2 && GuildsApi.GetGuild("Red").Achievements.Count == 0, "R6 the switch is gone, the guilds keep their numbers, the portals stand");
            if (dirs.Length == 1) PointsAfterSeason(dirs[0], world);
            Check(a.Got(SidesServer.AnswerRpc).Count == 1 && a.Got(SidesServer.AnswerRpc)[0].ReadPackage().ReadInt() == SidesClient.SeasonNote, "R7 who is on is told");
            Check(deedsWere == null || GuildyMcWarface.War.Deeds.FromJson(File.ReadAllText(deeds)).Count == 0, "R7b the deeds start at nothing", deedsWere == null ? "there were none" : "");
            var r = a.Ask(Side.Blue);
            Check(r.verdict == Verdict.Joined && In("Blue", a), "R8 and may now choose the other side", r.verdict.ToString());
            yield return new WaitForSeconds(6f);
            Check(SidesServer.Store.Season == was.Season + 1 && SidesServer.Store.Accounts.Count == 1, "R9 the season does not end a second time");

            // a new world with the old name
            Configuration.twoSides.Value = false;
            yield return new WaitForSeconds(1f);
            Check(!SidesServer.Up && Configuration.sidesNews.Value == "" && !SidesGuilds.Keeping && !SidesGuilds.SettingsHeld(), "R10 switched off while the server runs: nothing is told, held or kept any more");
            r = a.Ask(Side.Blue);
            Check(r.verdict == Verdict.NotReady, "R10b and nobody gets through", r.verdict.ToString());
            Check(SideGates.AllInWorld().Count == 0, "R10c the two portals do not stay behind");
            string path = SidesServer.StorePath, good = File.ReadAllText(path);
            File.WriteAllText(path, good.Replace($"\"world_uid\": \"{ZNet.World.m_uid}\"", "\"world_uid\": \"12345\""));
            File.WriteAllText(PointsServer.StorePath, File.ReadAllText(PointsServer.StorePath).Replace($"\"world_uid\": \"{ZNet.World.m_uid}\"", "\"world_uid\": \"12345\""));
            Configuration.twoSides.Value = true;
            yield return new WaitForSeconds(6f);
            Check(SidesServer.Ready && SidesServer.Store.Season == was.Season + 2 && SidesServer.Store.Accounts.Count == 0 && Members("Blue").Count == 0 && Directory.GetDirectories(SidesServer.ArchiveRoot, "*new-world").Length == 1,
                "R11 a new world with the old name is a new season by itself, and the old one is in the archive", $"season {SidesServer.Store?.Season}");

            yield return PointsAfterNewWorld(a);

            // a side file that cannot be read
            Configuration.twoSides.Value = false;
            yield return new WaitForSeconds(1f);
            File.WriteAllText(path, good.Substring(0, good.Length / 2));
            Said("the next error line (the portals stay shut) is made on purpose");
            Configuration.twoSides.Value = true;
            yield return new WaitForSeconds(6f);
            r = a.Ask(Side.Blue);
            Check(TerroritySmellatory.OutpostHooks.MayCapture == null && TerroritySmellatory.OutpostHooks.CaptureSpeed == null, "R12b and TerroritySmellatory asks nobody any more");
            Check(!SidesServer.Ready && r.verdict == Verdict.NotReady && File.ReadAllText(path) == good.Substring(0, good.Length / 2) && !SidesGuilds.Keeping, "R12 a side file that cannot be read: the portals are shut, the file is left as it is", SidesServer.NotReadyWhy);
            Configuration.twoSides.Value = false;
            yield return new WaitForSeconds(1f);
            File.WriteAllText(path, good);
            Configuration.twoSides.Value = true;
            yield return new WaitForSeconds(6f);
            Check(SidesServer.Ready && SidesServer.Store.SideOf(a.Account) == Side.Blue && In("Blue", a), "R13 put right, it goes on from there");
            Portals("R14 (switched on again)", SidesServer.Setup);
        }

        // ---- everything off: as 0.3.0 --------------------------------------------------------------------------------------------------------------------

        private IEnumerator Off()
        {
            yield return WaitFor(() => WorldUp, 240f);
            yield return new WaitForSeconds(12f);
            string root = SidesServer.Root;
            Check(!Configuration.twoSides.Value && !Configuration.warQuests.Value, "N1 both new parts are off by default");
            Check(!SidesServer.Up && !SidesServer.Ready && Configuration.sidesNews.Value == "", "N2 two-sides mode never started");
            Check(!File.Exists(Path.Combine(root, "two-sides.json")) && !Directory.Exists(Path.Combine(root, "worlds")) && !Directory.Exists(Path.Combine(root, "archive")) && !File.Exists(Path.Combine(root, "war-quests.TEMPLATE.json")), "N3 no new file is written", string.Join(", ", Directory.GetFileSystemEntries(root).Select(Path.GetFileName)));
            Check(SideGates.AllInWorld().Count == 0 && GuildsApi.GetGuilds().Count == 0, "N4 no portals and no guilds, though this world was played with the two sides before", $"{SideGates.AllInWorld().Count}");
            var listener = typeof(GuildsList).GetNestedType("GuildListManipulationListener", BindingFlags.NonPublic | BindingFlags.Public);
            Check(new[] { "AddGuild", "UpdateGuild", "RemoveGuild", "RenameGuild", "IncreaseAchievement" }.All(m => !(Harmony.GetPatchInfo(AccessTools.Method(listener, m))?.Owners.Any(o => o.StartsWith(GuildyMcWarface.Plugin.PluginGUID)) ?? false)), "N5 Guilds' own code is not touched");
            Check(!SidesGuilds.SettingsHeld(), "N5b nor its settings");
            Check(!GuildyMcWarface.War.WarServer.Working && GuildyMcWarface.War.WarServer.Registrations == 0, "N6 no war quest");
            Check(TerroritySmellatory.OutpostHooks.MayCapture == null && TerroritySmellatory.OutpostHooks.CaptureSpeed == null && TerroritySmellatory.OutpostHooks.Placed().Length == 0 && TerroritySmellatory.OutpostHooks.Ready, "N6b TerroritySmellatory is asked for nothing and asks nothing");

            StandIn a = StandIn.Join(1, "Astrid", new Vector3(0f, 40f, 0f)), b = StandIn.Join(2, "Bjorn", new Vector3(0f, 40f, 0f));
            IEnumerator local = null;
            LocalOff(a, b, ref local);
            if (local != null) yield return local; else NotAssessed("N7 Guilds goes on as ever", "the local part of this driver is not here (*.local.cs)");
            Check(a.Ask(Side.Red).verdict == Verdict.NotReady, "N8 a request at a portal gets 'not ready'");

            int wood = "portal_wood".GetStableHashCode();
            ZDO P(float x) { ZDO z = ZDOMan.instance.CreateNewZDO(new Vector3(x, 40f, 300f), wood); z.SetPrefab(wood); z.Persistent = true; z.Set(ZDOVars.s_tag, "smoke"); return z; }
            ZDO p1 = P(300f), p2 = P(320f);
            Game.instance.ConnectPortals();
            Check(!p1.GetConnectionZDOID(ZDOExtraData.ConnectionType.Portal).IsNone(), "N9 players' portals connect");
            string said = SidesCommands.Run("gmw_season", new[] { "reset", "confirm" });
            Check(said.Contains("off"), "N10 the commands say that the mode is off", said);
        }

    }
}
