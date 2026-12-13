using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using NUnit.Framework;

// v33 (lot PNJ) : fusions (Sylvain → Elena, Bruno → Lucie, Ramón et Flavie), Odile à l'atterrissage des Prés, cloche de
// Marcel sur un sentier d'accès, repère « quête à faire » (Npcs.HasOpenQuest), récompense de Gaspard en équipement, et
// sauvegardes d'avant v33 (drapeaux conservés). Détail : docs/fr/audit-pnj-commandes-v33.md.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V33NpcTests
    {
        static RegionData Region => TestData.Region;
        static TrailNetwork Trails => WorldTestData.Trails;

        static Npcs _npcs;
        static Npcs N => _npcs ??= new Npcs(Region);

        static Inventory Fresh(int coins = 0) => new Inventory { Coins = coins };

        static bool Offers(Inventory inv, string npc, string action)
        {
            foreach (var o in N.Options(npc, inv))
                if (o.Action == action) return true;
            return false;
        }

        static NpcResult Do(string action, Inventory inv, HashSet<string> discovered = null)
            => N.Apply(action, inv, discovered ?? new HashSet<string>());

        static List<string> WithOpenQuest(Inventory inv) => N.Ids.Where(id => N.HasOpenQuest(id, inv)).OrderBy(id => id).ToList();

        // ------------------------------------------------------------------ fusions et placements

        [Test]
        public void SylvainIsMergedIntoElena()
        {
            Assert.That(N.Ids, Does.Not.Contain("sylvain"), "Sylvain n'est plus placé dans la vallée");
            Assert.That(N.Options("sylvain", Fresh()), Is.Empty, "un identifiant retiré ne propose rien et ne plante pas");
            Assert.That(Offers(Fresh(), "elena", "venturi_accept"), Is.True, "Elena propose le survol du Venturi");
        }

        [Test]
        public void OdileWaitsAtTheLandingOfThePres()
        {
            var landing = Region.Poi("atterro_ecole");
            float d = Vector2.Distance(new Vector2(N.Positions["odile"].X, N.Positions["odile"].Z), new Vector2(landing.X, landing.Z));
            TestContext.WriteLine($"Odile : {d:F0} m de l'atterrissage des Prés");
            Assert.That(d, Is.LessThanOrEqualTo(100f));
        }

        [Test]
        public void NievesOdileNievesChainTakesLessThanAnHourAndAHalf()
        {
            var path = Trails.GetPointPath(Trails.NearestNode(N.Positions["nieves"]), Trails.NearestNode(N.Positions["odile"]));
            Assert.That(path.Count, Is.GreaterThan(1), "Nieves et Odile sont reliés par les sentiers");
            float leg = Trails.RouteHours(path);
            TestContext.WriteLine($"Nieves → Odile : {leg * 60f:F0} min ; chaîne aller-retour : {2f * leg * 60f:F0} min");
            Assert.That(2f * leg, Is.LessThan(1.5f), "panier et lettre : moins d'1 h 30 au total");
        }

        [Test]
        public void WalkEstimateBetweenPointsMatchesThePoiVersion()
        {
            var a = Region.Poi("deco_alpages");
            var b = Region.Poi("secret_balcon");
            double byName = WalkPace.EstimateS(Region, "deco_alpages", "secret_balcon");
            double byPoint = WalkPace.EstimateS(Region, new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
            Assert.That(byPoint, Is.EqualTo(byName).Within(1e-6));
        }

        // ------------------------------------------------------------------ la cloche de Marcel

        [Test]
        public void MarcelsBellIsWithinAnHourAndAHalfOfAnAccessPoint()
        {
            var bell = new WorldItems(Region).Spawns.First(s => s.Id == "bell");
            var at = new Vector2(bell.Pos.X, bell.Pos.Z);
            var hamlets = new Hamlets(Region, N);
            var shuttle = new Shuttle(Region, Trails, hamlets);
            var access = new List<(string Name, Vector2 At)>();
            foreach (var p in Region.Pois)
                if (p.Type == "takeoff" && !p.Secret) access.Add((p.Id, new Vector2(p.X, p.Z)));   // un décollage secret n'est pas connu d'avance
            foreach (var s in shuttle.StopList) access.Add(("arrêt " + s.Id, new Vector2(s.Pos.X, s.Pos.Z)));
            var cable = new CableCar(Region);
            access.Add(("gare basse", new Vector2(cable.Bottom.X, cable.Bottom.Z)));

            var best = access.Select(x => (x.Name, Min: WalkPace.EstimateS(Region, x.At, at) / 60.0)).OrderBy(x => x.Min).First();
            TestContext.WriteLine($"cloche à ({at.X:F0}, {at.Y:F0}) : {best.Min:F0} min de marche depuis « {best.Name} »");
            Assert.That(best.Min * 60.0, Is.LessThanOrEqualTo(WalkPace.MaxWalkS), "moins d'1 h 30 de marche depuis un point d'accès");
            Assert.That(best.Min * 60.0, Is.LessThanOrEqualTo(WalkPace.MaxWalkS * 0.85), "avec une marge (le joueur marche plus vite que Naismith)");
        }

        [Test]
        public void BellRewardStillRevealsTheHiddenBalcony()
        {
            var inv = Fresh();
            var discovered = new HashSet<string>();
            Assert.That(Do("bell_accept", inv).Ok, Is.True);
            Assert.That(Offers(inv, "marcel", "bell_done"), Is.False, "pas de cloche : rien à montrer");
            inv.Add("bell");
            Assert.That(Offers(inv, "marcel", "bell_done"), Is.True);
            Assert.That(Do("bell_done", inv, discovered).Ok, Is.True);
            Assert.That(discovered, Does.Contain("secret_balcon"));
            Assert.That(inv.Coins, Is.EqualTo(10));
        }

        // ------------------------------------------------------------------ repère « quête à faire »

        [Test]
        public void OnlyNpcsWithAMissionOrAChallengeToDoAreMarked()
        {
            var inv = Fresh();
            var expected = new[] { "aubin", "chus", "chusin", "elena", "elias", "adan", "gaspard", "marcel", "mathilde", "nieves", "odile" };   // v33 : Aubin (énigme à poser)
            CollectionAssert.AreEquivalent(expected, WithOpenQuest(inv), "au départ : les quêtes à prendre");
            foreach (var quiet in new[] { "lucie", "bruno", "flavie", "ramon", "julia", "lima", "anna", "vendeur", "organisateur" })
                Assert.That(N.HasOpenQuest(quiet, inv), Is.False, quiet + " : rien à faire, pas de repère");
        }

        [Test]
        public void TheMarkerFollowsEachStepOfAQuest()
        {
            var inv = Fresh();
            var discovered = new HashSet<string>();
            Do("parcel_take", inv);                  // Ramón reçoit le colis : il y a quelque chose à remettre
            Assert.That(N.HasOpenQuest("ramon", inv), Is.True, "remettre le colis");
            Assert.That(N.HasOpenQuest("mathilde", inv), Is.False, "le colis est pris : plus rien à prendre chez Matylde");

            Do("basket_take", inv);                  // Odile reçoit le panier : il y a quelque chose à remettre
            Assert.That(N.HasOpenQuest("odile", inv), Is.True);
            Assert.That(N.HasOpenQuest("nieves", inv), Is.False, "le panier est pris : Nieves attend la lettre");

            Do("venturi_accept", inv);
            Do("photo_accept", inv);
            Assert.That(N.HasOpenQuest("elena", inv), Is.False, "deux survols demandés, pas encore faits");
            inv.Flags[Npcs.OverflyFlag] = true;      // survol du Cumulus
            Assert.That(N.HasOpenQuest("elena", inv), Is.True, "le Cumulus est fait : à montrer");
            Do("photo_done", inv);
            Assert.That(N.HasOpenQuest("elena", inv), Is.False, "le Venturi reste à faire, mais rien à montrer encore");

            Do("glove_accept", inv);
            inv.Add("lost_glove");
            Assert.That(N.HasOpenQuest("gaspard", inv), Is.True, "le gant est retrouvé : à rendre");
            Do("glove_done", inv);
            Assert.That(N.HasOpenQuest("gaspard", inv), Is.False, "gant rendu : fini");
        }

        [Test]
        public void QuestActionsAreTheOnlyOnesThatMark()
        {
            foreach (var a in new[] { "parcel_give", "bell_done", "photo_accept", "venturi_done", "basket_give", "letter_give", "ring_done",
                                      "challenge_accept:elias", "challenge_done:adan", "chus_done" })
                Assert.That(Npcs.IsQuestAction(a), Is.True, a);
            foreach (var a in new[] { "buy:poles", "buy_water", "buy_bar", "rent_poles", "return_poles", "advice_wind", "advice_lake",
                                      "tech_cobra", "rescue_tips", "lore_valley", "trade_postcard", "comp_list", "shop", null })
                Assert.That(Npcs.IsQuestAction(a), Is.False, a ?? "null");
        }

        // ------------------------------------------------------------------ fusions : rôles et services

        [Test]
        public void LucieRentsPolesAndBrunoTeachesTheCobra()
        {
            var inv = Fresh(coins: 5);
            Assert.That(Offers(inv, "lucie", "rent_poles"), Is.True);
            Assert.That(Offers(inv, "bruno", "tech_cobra"), Is.True, "Bruno garde un rôle propre");
            Assert.That(Offers(inv, "bruno", "rent_poles"), Is.False);
            var r = Do("tech_cobra", inv);
            Assert.That(r.Ok, Is.True);
            Assert.That(r.MessageKey, Is.EqualTo("V33P_BRUNO_TECH_TEXT"));
            Assert.That(inv.Coins, Is.EqualTo(5), "un conseil ne coûte rien");
        }

        [Test]
        public void RamonGivesTheLakeAndTheWindAdviceFlavieGivesRescueTips()
        {
            var inv = Fresh();
            Assert.That(Offers(inv, "ramon", "advice_lake"), Is.True, "conseils du lac (ex-Flavie)");
            Assert.That(Offers(inv, "ramon", "advice_vents"), Is.True, "vents du col (ex-Flavie)");
            Assert.That(Offers(inv, "flavie", "advice_lake"), Is.False, "Flavie ne répète plus les conseils de site");
            var r = Do("rescue_tips", inv);
            Assert.That(r.Ok && r.MessageKey == "V33P_FLAVIE_RESCUE_TEXT", Is.True, "Flavie explique le secours");
            Assert.That(N.Greeting("flavie", inv), Is.EqualTo("V33P_FLAVIE_HELLO"));
        }

        [Test]
        public void ElenaGreetingFollowsHerTwoSummits()
        {
            var inv = Fresh();
            Assert.That(N.Greeting("elena", inv), Is.EqualTo("V33P_ELENA_HELLO"));
            inv.Flags["photo_quest"] = "done";
            Assert.That(N.Greeting("elena", inv), Is.EqualTo("V33P_ELENA_HELLO_VENTURI"));
            inv.Flags["venturi_quest"] = "done";
            Assert.That(N.Greeting("elena", inv), Is.EqualTo("NPC_ELENA_THANKS"));
            var both = Fresh();
            both.Flags["photo_quest"] = "active";
            both.Flags["venturi_quest"] = "active";
            Assert.That(N.Greeting("elena", both), Is.EqualTo("V33P_ELENA_WAITING_BOTH"));
            var venturi = Fresh();
            venturi.Flags["venturi_quest"] = "active";
            Assert.That(N.Greeting("elena", venturi), Is.EqualTo("V33P_ELENA_VENTURI_WAITING"));
        }

        [Test]
        public void GaspardOffersLeatherGlovesAsTheReward()
        {
            var inv = Fresh();
            var discovered = new HashSet<string>();
            Do("glove_accept", inv, discovered);
            inv.Add("lost_glove");
            var r = Do("glove_done", inv, discovered);
            Assert.That(r.MessageKey, Is.EqualTo("V33P_GASPARD_REWARD_GLOVES"));
            Assert.That(inv.OwnsModel(Npcs.GaspardGloveModel), Is.True);
            Assert.That(inv.Count("lost_glove"), Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ sauvegardes d'avant v33

        [Test]
        public void SavesFromBeforeV33KeepTheirFlagsAndStillWork()
        {
            var old = Fresh(coins: 3);
            old.Flags["venturi_quest"] = "active";        // ancienne quête de Sylvain : désormais chez Elena
            old.Flags[Npcs.VenturiOverflyFlag] = true;     // survol fait avant la fusion
            old.Flags["poles_rent"] = "rented";            // bâtons loués à Bruno : rendus chez Lucie
            old.Flags["glove_quest"] = "active";
            old.Flags["bell_quest"] = "active";
            old.Flags["ring_quest"] = "active";
            old.Items["lost_glove"] = 1;
            old.Gear.Add("poles");
            Assert.That(SaveFile.TryParse(old.ToJson(), out var back), Is.True, "la sauvegarde se relit");

            Assert.That(Npcs.VenturiQuest(back), Is.EqualTo("active"));
            Assert.That(Offers(back, "elena", "venturi_done"), Is.True, "le survol fait avant la fusion vaut toujours");
            Assert.That(Do("venturi_done", back).Ok, Is.True);
            Assert.That(back.Coins, Is.EqualTo(3 + 8));
            Assert.That(Offers(back, "lucie", "return_poles"), Is.True, "les bâtons loués se rendent chez Lucie");
            Assert.That(Offers(back, "gaspard", "glove_done"), Is.True);
            Assert.That(Offers(back, "odile", "ring_done"), Is.False, "pas encore de bague");

            foreach (var id in N.Ids)
            {
                Assert.That(() => N.Options(id, back), Throws.Nothing, id);
                Assert.That(() => N.Greeting(id, back), Throws.Nothing, id);
            }
        }

        // ------------------------------------------------------------------ textes

        [Test]
        public void EveryV33TextExistsInThreeLanguages()
        {
            var rows = ReadCsv();
            string[] keys =
            {
                "V33P_LUCIE_HELLO", "V33P_MARCEL_HELLO", "V33P_MARCEL_QUEST", "V33P_GASPARD_HELLO", "V33P_GASPARD_REWARD_GLOVES",
                "V33P_GASPARD_REWARD_COINS", "V33P_BRUNO_HELLO", "V33P_BRUNO_TECH", "V33P_BRUNO_TECH_TEXT", "V33P_ELENA_HELLO",
                "V33P_ELENA_HELLO_VENTURI", "V33P_ELENA_HELLO_CUMULUS", "V33P_ELENA_WAITING_BOTH", "V33P_ELENA_VENTURI_ACCEPT",
                "V33P_ELENA_VENTURI_QUEST", "V33P_ELENA_VENTURI_WAITING", "V33P_ELENA_VENTURI_SHOW", "V33P_ELENA_VENTURI_REWARD",
                "V33P_FLAVIE_HELLO", "V33P_FLAVIE_RESCUE", "V33P_FLAVIE_RESCUE_TEXT", "V33P_ORG_HELLO", "V33P_ROLE_BRUNO",
                "V33P_ROLE_FLAVIE", "V33P_ROLE_ELENA", "V33P_LEGEND_PERSON",
            };
            foreach (var k in keys)
            {
                Assert.That(rows.ContainsKey(k), Is.True, k + " : clé absente de strings.csv");
                var f = rows[k];
                Assert.That(f.Length, Is.GreaterThanOrEqualTo(4), k + " : fr, en, es");
                for (int i = 1; i <= 3; i++) Assert.That(string.IsNullOrWhiteSpace(f[i]), Is.False, k + " : langue " + i + " vide");
            }
        }

        static Dictionary<string, string[]> ReadCsv()
        {
            var path = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));
            var dict = new Dictionary<string, string[]>();
            foreach (var line in File.ReadAllLines(path))
            {
                if (!Regex.IsMatch(line, "^[A-Z0-9_]+,")) continue;
                dict[line.Substring(0, line.IndexOf(','))] = SplitCsv(line).ToArray();
            }
            return dict;
        }

        static List<string> SplitCsv(string line)
        {
            var list = new List<string>();
            var sb = new System.Text.StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else sb.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { list.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            list.Add(sb.ToString());
            return list;
        }
    }
}
