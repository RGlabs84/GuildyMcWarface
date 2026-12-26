using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GuildyMcWarface;
using GuildyMcWarface.Sides;
using GuildyMcWarface.War;
using Newtonsoft.Json.Linq;
using QuestMod.Quests.Engine;
using QuestMod.Quests.Server;
using TerroritySmellatory;
using UnityEngine;

namespace SidesSmoke
{
    // The war quests beside the real TerroritySmellatory and QuestyMcTreasureface, with the two sides as the guilds that fight. Territory finds the
    // sides itself: the stand-ins are real peers and Guilds says who belongs where. The events are Territory's REAL methods; what each moved is read back from the quest mod's own store.
    // Not shown here: a real client (the quest window, the pay in a pack) and Territory's own timing of a capture (it is called, not stood for).
    public partial class SidesSmoke
    {
        private static readonly Dictionary<StandIn, string> Keys = new Dictionary<StandIn, string>();
        private static EngineQuestBook Book => QuestServer.Session?.Book;

        private static NpcInfo Giver(string job) => new NpcInfo { Id = "smoke." + job.ToLowerInvariant(), Role = job, Town = "", Name = job, HasPosition = false, OpenSets = Book.Npcs.OpenSets?.Invoke() };

        private static string Take(StandIn w, string questId, string job = "Board")
        {
            CharacterRecord c = Book.Rec(Keys[w]);
            var o = Book._engine.Accept(c, questId, Giver(job), Book.Facts);
            bool ok = Book.Settle(Keys[w], o);
            return ok && Book.Rec(Keys[w]).IsActive(questId) ? null : (o?.Denied ?? "refused");
        }

        private static int Step(StandIn w, string questId, string objective)
        {
            CharacterRecord c = Book.Store.Find(Keys[w]);
            return c != null && c.Active.TryGetValue(questId, out var a) ? a.Counter(objective) : -1;
        }

        private static bool Done(StandIn w, string questId) => Book.Store.Find(Keys[w])?.HasCompleted(questId) ?? false;
        private static string Last(string head) => WarServer.Journal.LastOrDefault(l => l.StartsWith(head, StringComparison.Ordinal)) ?? "(none)";

        private IEnumerator War(StandIn a, StandIn c, List<StandIn> more)
        {
            StandIn b = more[1];
            yield return WaitFor(() => TerritoryStore.IsLoaded && Book != null && WarServer.Registrations > 0, 60f);
            Check(WarServer.Working && WarServer.Registrations == 1, "W1 the war quests found both partners and registered once", $"{WarServer.Registrations}");
            if (!WarServer.Working || Book == null) yield break;
            var id = new Ids("smoke.");
            foreach (StandIn w in new[] { a, b, c }) { Keys[w] = "p:smoke-" + w.Name + ":" + w.PlayerId; QuestServer.KeyOfPeer[w.Peer.m_uid] = Keys[w]; }
            a.Go(new Vector3(0f, 40f, 0f)); b.Go(new Vector3(5f, 40f, 0f)); c.Go(new Vector3(0f, 40f, 5f));
            yield return new WaitForSeconds(7f);           // Territory keeps a player's side for 5 s
            CaptureSide red = CaptureSide.Guild(1, "Red"), blue = CaptureSide.Guild(2, "Blue");
            Capture.Person P(StandIn w) => Capture.People.FirstOrDefault(p => p.Id == w.PlayerId);
            Check(P(a)?.Side == red && P(b)?.Side == red && P(c)?.Side == blue, "W2 Territory sees the players as the two guilds", $"{P(a)?.Side}, {P(b)?.Side}, {P(c)?.Side}");

            // camps to hunt
            string scatter = null;
            ScatteredCamps.Scatter(8, 0, "smoke", (ok, said) => scatter = (ok ? "ok: " : "no: ") + said);
            yield return WaitFor(() => scatter != null, 120f);
            // the engine looks every 5 s, and the quest mod reads the new list on its own next pass
            yield return WaitFor(() => Book._engine.Catalog.Find(id.HuntFind) != null, 30f);
            yield return new WaitForSeconds(1f);
            Said("camps: " + (scatter ?? "no answer").Split('\n')[0]);
            var ours = Book._engine.Catalog.Quests.Where(q => q.Id.StartsWith("smoke.", StringComparison.Ordinal)).ToList();
            int inDoc = ((JArray)JObject.Parse(WarServer.LastDocument)["quests"]).Count;
            var errors = QuestServer.Session.Last.Diagnostics.Items.Where(d => d.Severity == Severity.Error && ((d.QuestId ?? "").StartsWith("smoke.") || (d.File ?? "").Contains("Smoke Realm"))).ToList();
            Check(inDoc >= 10 && ours.Count == inDoc && ours.All(q => q.Enabled) && errors.Count == 0, "W3 the quest mod took every quest of the document, with no error", $"document {inDoc}, held {ours.Count}, errors {string.Join(" | ", errors.Take(3).Select(e => e.ToString()))}");
            Check(!ours.Any(q => q.Id.Contains("ladder")) && ours.First(q => q.Id == id.CapAny).Title == "cap_any title", "W3b in the words of the server's own file, and no ranks", ours.First(q => q.Id == id.CapAny).Title);

            CampSite site = ScatteredCamps.Sites.FirstOrDefault(s => !s.Raised && WarServer.BiomeSlug(s.X, s.Z) != null);
            string biome = site != null ? WarServer.BiomeSlug(site.X, site.Z) : null;
            foreach (string q in new[] { id.CapAny, id.CapHeld, id.CapWeek, id.Found }) { string why = Take(a, q); Check(why == null, "W4 Red takes " + q, why ?? ""); }
            foreach (string q in new[] { id.CapAny, id.CapHeld }) { string why = Take(c, q); Check(why == null, "W4 Blue takes " + q, why ?? ""); }

            // a founding
            Vector3 spot = Vector3.zero;
            bool found = false;
            for (int i = 0; i < 625 && !found; i++)
            {
                var at = new Vector3(-2400f + (i % 25) * 200f, 0f, -2400f + (i / 25) * 200f);
                at.y = WorldGenerator.instance.GetHeight(at.x, at.z) + 0.5f;
                if (at.y > ZoneSystem.instance.m_waterLevel + 1f && CaptureStandards.RefusalFor(at, P(a), red) == null) { spot = at; found = true; }
            }
            if (!found) { NotAssessed("W5 founding and captures", "no spot in this world where a standard may found an outpost"); yield break; }
            int before = TerritoryStore.Territories.Count;
            ZDO standard = CaptureStandards.Author("OP_Standard".GetStableHashCode(), spot, 0f, z => z.Set(ZDOVars.s_creator, a.PlayerId));
            CaptureStandards.FoundOne(standard, P(a));
            yield return new WaitForSeconds(0.5f);
            Territory made = TerritoryStore.Territories.LastOrDefault();
            Check(TerritoryStore.Territories.Count == before + 1 && made != null && made.Holder == red, "W5 Red founds an outpost", made?.Holder.ToString() ?? "");
            Check(Done(a, id.Found) && Last("founding:").Contains("4 online member(s) credited"), "W5b its quest is done, and every member of Red who is on is credited", Last("founding:"));
            if (made == null) yield break;

            Capture.OnCaptured(made, new Capture.OutpostState(), blue, DateTime.UtcNow.Ticks, TSConfig.CaptureSettingsNow());
            yield return new WaitForSeconds(0.5f);
            Check(TerritoryStore.Territories.First(t => t.Id == made.Id).Holder == blue && Done(c, id.CapHeld) && Done(c, id.CapAny), "W6 Blue takes it from Red: both of Blue's quests are done", Last("capture:"));
            Check(Step(a, id.CapWeek, Ids.Take) == 0, "W6b and Red moved nothing by it", $"{Step(a, id.CapWeek, Ids.Take)}");
            Capture.OnCaptured(TerritoryStore.Territories.First(t => t.Id == made.Id), new Capture.OutpostState(), red, DateTime.UtcNow.Ticks, TSConfig.CaptureSettingsNow());
            yield return new WaitForSeconds(0.5f);
            Check(Done(a, id.CapHeld) && Step(a, id.CapWeek, Ids.Take) == 1, "W6c Red takes it back: done, and one of three in the week", Last("capture:"));

            if (site == null) NotAssessed("W7 camps", "no hidden camp in one of the six lands: " + scatter);
            else
            {
                foreach (string q in new[] { id.HuntFind, id.HuntTake, id.HuntBiome(biome) }) { string why = Take(a, q); Check(why == null, "W7 Red takes " + q, why ?? ""); }
                { string why = Take(c, id.HuntFind); Check(why == null, "W7 Blue takes " + id.HuntFind, why ?? ""); }
                a.Go(new Vector3(site.X + 120f, 30f, site.Z)); c.Go(new Vector3(site.X + 1000f, 30f, site.Z));
                yield return new WaitForSeconds(1.5f);
                bool raised = site.Raised || ScatteredCamps.Raise(site);
                yield return new WaitForSeconds(0.5f);
                Check(raised && site.Raised && Done(a, id.HuntFind) && Done(a, id.HuntBiome(biome)) && Step(a, id.HuntTake, Ids.Find) == 1, $"W7b a hidden camp ({biome}) rises with Red 120 m away: found", Last("camp:"));
                Check(Step(c, id.HuntFind, Ids.Find) == 0, "W7c and not for Blue, 1 km away", $"{Step(c, id.HuntFind, Ids.Find)}");
                Territory camp = TerritoryStore.Territories.FirstOrDefault(t => t.Id == site.TerritoryId);
                Capture.OnCaptured(camp, new Capture.OutpostState(), red, DateTime.UtcNow.Ticks, TSConfig.CaptureSettingsNow());
                yield return new WaitForSeconds(0.5f);
                Check(Done(a, id.HuntTake), "W7d Red takes the camp nobody held: 'find it, take it' is done", Last("capture:"));
            }

            WarServer.RefreshView();
            yield return new WaitForSeconds(6f);
            ZoneEntry zone = WarServer.Zones.FirstOrDefault();
            if (zone.Id == 0) NotAssessed("W8 zone kills", "no zone hunt was offered");
            else
            {
                string why = Take(a, id.Zone(zone.Id));
                Check(why == null, "W8 Red takes the hunt in " + zone.Name, why ?? "");
                TerritoryStore.Territories.First(t => t.Id == zone.Id).GetStandardPoint(out float zx, out float zz);
                var at = new Vector3(zx, WorldGenerator.instance.GetHeight(zx, zz) + 0.5f, zz);
                a.Go(at + new Vector3(10f, 0f, 0f));
                yield return new WaitForSeconds(6f);
                int boar = "Boar".GetStableHashCode();
                void Kill(Vector3 where, bool hit, bool tamed)
                {
                    ZDO z = ZDOMan.instance.CreateNewZDO(where, boar);
                    z.SetPrefab(boar);
                    if (hit) z.Set(ZDOVars.s_attackers, 1);
                    if (tamed) z.Set(ZDOVars.s_tamed, true);
                    ZDOMan.instance.DestroyZDO(z);
                }
                Kill(at, true, false);
                yield return new WaitForSeconds(1f);
                Check(Step(a, id.Zone(zone.Id), Ids.Kill) == 1, "W8b a boar a player had hit dies there: one", Last("zone kill:"));
                Kill(at, false, false); Kill(at, true, true); Kill(at + new Vector3(5000f, 0f, 5000f), true, false);
                yield return new WaitForSeconds(1f);
                Check(Step(a, id.Zone(zone.Id), Ids.Kill) == 1, "W8c one nobody hit, a tame one and one far outside do not count", $"{Step(a, id.Zone(zone.Id), Ids.Kill)}");
            }
            WarServer.SaveDeeds();
            Deeds d = Deeds.FromJson(File.ReadAllText(WarServer.DeedsPath));
            Check(d.Get(a.PlayerId)?.Captures >= 1 && d.Get(a.PlayerId).Founded == 1 && d.Get(a.PlayerId).Name == a.Name && d.Get(c.PlayerId)?.Captures == 1, "W9 the season's deeds are on disk, with names", $"{a.Name}: {d.Get(a.PlayerId)?.Captures} taken, {d.Get(a.PlayerId)?.Founded} founded, {d.Get(a.PlayerId)?.Finds} found");
            foreach (StandIn w in new[] { a, b, c }) QuestServer.KeyOfPeer.Remove(w.Peer.m_uid);
        }
    }
}
