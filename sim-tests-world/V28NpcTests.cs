using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using ChMickair.Sim;
using NUnit.Framework;

// v28 « plus de PNJ et de missions » : Chus (Speedfly), Nieves (hameau des Tuiles), Odile (pente-école des Prés) et
// Sylvain (Grand Décollage du Cross). Placement sur sol plat hors sentier, accès à pied, chaîne Nieves → Odile → Nieves,
// bague perdue sur le sentier des Prés, survol du Mont Venturi, défi de précision de Chus, sauvegarde des drapeaux.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V28NpcTests
    {
        static RegionData Region => TestData.Region;
        static TrailNetwork Trails => WorldTestData.Trails;
        static readonly string[] NewIds = { "chus", "nieves", "odile" };   // v33 : Sylvain fusionné dans Elena

        static Npcs _npcs;
        static Npcs N => _npcs ??= new Npcs(Region);

        static Inventory Fresh(int coins = 0) => new Inventory { Coins = coins };

        static bool Offers(Inventory inv, string npc, string action)
        {
            foreach (var o in N.Options(npc, inv))
                if (o.Action == action) return true;
            return false;
        }

        static NpcResult Do(string action, Inventory inv) => N.Apply(action, inv, new HashSet<string>());

        // ------------------------------------------------------------------ placement

        [Test]
        public void NewNpcsStandOnFlatGroundOffTheTrails()
        {
            foreach (var id in NewIds)
            {
                var p = N.Positions[id];
                Assert.That(p.Y, Is.GreaterThan(Region.LakeLevel + 2f), id + " : hors de l'eau");
                Assert.That(Trails.DistanceToTrail(p.X, p.Z), Is.GreaterThanOrEqualTo(Npcs.TrailClearM - 0.5f), id + " : hors sentier");
                float spread = 0f;
                foreach (var o in new[] { new Vector2(8, 0), new Vector2(-8, 0), new Vector2(0, 8), new Vector2(0, -8) })
                    spread = Math.Max(spread, Math.Abs(Region.Hf.HeightAt(p.X + o.X, p.Z + o.Y) - p.Y));
                Assert.That(spread, Is.LessThanOrEqualTo(3f), id + " : sol plat (écart de hauteur à 8 m)");
            }
        }

        [Test]
        public void NewNpcsAreReachableOnFootFromTheNetwork()
        {
            foreach (var id in NewIds)
            {
                var p = N.Positions[id];
                int node = Trails.NearestNode(p);
                Assert.That(Vector3.Distance(Trails.NodePosition(node), p), Is.LessThanOrEqualTo(150f), id + " : un sentier à moins de 150 m");
                var route = Trails.RouteToPoi(p, "saint_aile");
                Assert.That(route.Count, Is.GreaterThan(1), id + " : itinéraire à pied jusqu'à Saint-Aile");
            }
        }

        [Test]
        public void NewNpcsHaveAHutInTheLayoutAndNievesLivesInTheTuiles()
        {
            var hamlets = new Hamlets(Region, N);
            var h = hamlets.Get("hameau_cross");
            Assert.That(Vector3.Distance(N.Positions["nieves"], h.Pos), Is.LessThanOrEqualTo(200f), "Nieves est dans le hameau des Tuiles");
            var layout = new WorldLayout(Region, Trails, N, hamlets, new CableCar(Region), new Shuttle(Region, Trails, hamlets));
            foreach (var id in NewIds)
                Assert.That(layout.Buildings.Exists(b => b.Kind == BuildingKind.Hut && b.Group == id), Is.True, id + " : un abri");
        }

        [Test]
        public void TheLetterRunFromNievesToOdileIsAWalkOfAnHourAndAHalfAtMost()
        {
            var path = Trails.GetPointPath(Trails.NearestNode(N.Positions["nieves"]), Trails.NearestNode(N.Positions["odile"]));
            Assert.That(path.Count, Is.GreaterThan(1), "Nieves et Odile sont reliés par les sentiers");
            Assert.That(Trails.RouteHours(path), Is.LessThanOrEqualTo(1.5f), "le panier se porte en moins d'1 h 30");
        }

        // ------------------------------------------------------------------ chaîne Nieves → Odile → Nieves

        [Test]
        public void BasketAndLetterChainBetweenNievesAndOdile()
        {
            var inv = Fresh();
            Assert.That(Offers(inv, "nieves", "basket_take"), Is.True, "Nieves confie le panier");
            Assert.That(Do("basket_take", inv).Ok, Is.True);
            Assert.That(inv.Count("basket"), Is.EqualTo(1));
            Assert.That(Offers(inv, "nieves", "basket_take"), Is.False, "un seul panier à la fois");
            Assert.That(Offers(inv, "odile", "basket_give"), Is.True);

            Assert.That(Do("basket_give", inv).Ok, Is.True);
            Assert.That(inv.Count("basket"), Is.EqualTo(0));
            Assert.That(inv.Count("letter"), Is.EqualTo(1), "Odile remet une lettre pour Nieves");
            Assert.That(inv.Coins, Is.EqualTo(6));
            Assert.That(N.Greeting("nieves", inv), Is.EqualTo("NPC_NIEVES_LETTER_WAIT"));
            Assert.That(Offers(inv, "nieves", "letter_give"), Is.True, "la lettre se rapporte à Nieves");

            Assert.That(Do("letter_give", inv).Ok, Is.True);
            Assert.That(inv.Count("letter"), Is.EqualTo(0));
            Assert.That(inv.Coins, Is.EqualTo(14));
            Assert.That(N.Greeting("nieves", inv), Is.EqualTo("NPC_NIEVES_THANKS"));
            Assert.That(Do("letter_give", inv).Ok, Is.False, "une seule récompense");
            Assert.That(Do("basket_take", inv).Ok, Is.False, "pas de second panier après la chaîne");
        }

        [Test]
        public void TheBasketCannotBeDeliveredWithoutBeingCarried()
        {
            var inv = Fresh();
            Assert.That(Offers(inv, "odile", "basket_give"), Is.False);
            Assert.That(Do("basket_give", inv).Ok, Is.False);
            Assert.That(inv.Coins, Is.EqualTo(0));
        }

        [Test]
        public void NievesSellsACerealBarForTwoCoins()
        {
            var inv = Fresh(coins: 2);
            Assert.That(Offers(inv, "nieves", "buy_bar"), Is.True);
            Assert.That(Do("buy_bar", inv).Ok, Is.True);
            Assert.That(inv.Count("bar"), Is.EqualTo(1));
            Assert.That(inv.Coins, Is.EqualTo(0));
            var poor = Fresh(coins: 1);
            var r = Do("buy_bar", poor);
            Assert.That(r.Ok, Is.False);
            Assert.That(r.MessageKey, Is.EqualTo("NPC_NO_MONEY"));
        }

        // ------------------------------------------------------------------ bague perdue sur le sentier des Prés

        [Test]
        public void LostRingLiesOnThePresTrailNotOffTheMap()
        {
            var wi = new WorldItems(Region);
            var ring = wi.Spawns.Find(s => s.Id == "lost_ring");
            Assert.That(ring, Is.Not.Null, "la bague est posée");
            Assert.That(Trails.DistanceToTrail(ring.Pos.X, ring.Pos.Z), Is.LessThanOrEqualTo(6f), "la bague est sur le sentier");
            float d = Vector2.Distance(new Vector2(ring.Pos.X, ring.Pos.Z), SimMath.XZ(Region.PoiPosition("atterro_ecole")));
            Assert.That(d, Is.InRange(500f, 900f), "à quelques centaines de mètres de l'atterrissage des Prés");
        }

        [Test]
        public void RingIsFoundAndReturnedToOdile()
        {
            var inv = Fresh();
            Assert.That(Do("ring_accept", inv).Ok, Is.True);
            Assert.That(Offers(inv, "odile", "ring_done"), Is.False, "pas encore de bague");
            Assert.That(Do("ring_done", inv).Ok, Is.False);
            inv.Add("lost_ring");
            Assert.That(Offers(inv, "odile", "ring_done"), Is.True);
            Assert.That(Do("ring_done", inv).Ok, Is.True);
            Assert.That(inv.Items.ContainsKey("lost_ring"), Is.False, "la bague ne reste pas dans la vitrine");
            Assert.That(inv.Coins, Is.EqualTo(7));
            Assert.That(N.Greeting("odile", inv), Is.EqualTo("NPC_ODILE_THANKS"));
        }

        // ------------------------------------------------------------------ survol du Venturi (ex-Sylvain, v33 : chez Elena)

        [Test]
        public void OverflightOfTheVenturiPaysElenaOnce()
        {
            Assert.That(Npcs.Overflights, Does.Contain(("mont_venturi", Npcs.VenturiOverflyFlag)));
            Assert.That(Npcs.Overflights, Does.Contain(("pic_cumulus", Npcs.OverflyFlag)), "le Cumulus garde son drapeau");
            var inv = Fresh();
            Assert.That(Offers(inv, "elena", "venturi_accept"), Is.True);
            Assert.That(Do("venturi_accept", inv).Ok, Is.True);
            Assert.That(Offers(inv, "elena", "venturi_done"), Is.False, "pas encore de survol");
            inv.Flags[Npcs.VenturiOverflyFlag] = true;   // posé par HikeFlyGame.FlightStep
            Assert.That(Offers(inv, "elena", "venturi_done"), Is.True);
            Assert.That(Do("venturi_done", inv).Ok, Is.True);
            Assert.That(inv.Coins, Is.EqualTo(8));
            Assert.That(Do("venturi_done", inv).Ok, Is.False, "une seule photo");
            Assert.That(N.Greeting("elena", inv), Is.EqualTo("V33P_ELENA_HELLO_CUMULUS"), "le Cumulus reste à faire");
        }

        // ------------------------------------------------------------------ défi de Chus (vol de précision)

        [Test]
        public void ChusPaysAChallengeOnlyAfterThePrecisionFlightIsDone()
        {
            var inv = Fresh();
            Assert.That(Offers(inv, "chus", "chus_accept"), Is.True);
            Assert.That(Do("chus_accept", inv).Ok, Is.True);
            Assert.That(Offers(inv, "chus", "chus_done"), Is.False, "le vol n'est pas encore fait");
            Assert.That(Do("chus_done", inv).Ok, Is.False);

            var m = MissionCatalog.Find(Npcs.ChusMission);
            Assert.That(m, Is.Not.Null, "la mission de Chus existe au catalogue");
            new MissionProgress(inv.Flags).Record(m, true, 0, out _);
            Assert.That(Offers(inv, "chus", "chus_done"), Is.True);
            Assert.That(Do("chus_done", inv).Ok, Is.True);
            Assert.That(inv.Coins, Is.EqualTo(4));
            Assert.That(N.Greeting("chus", inv), Is.EqualTo("NPC_CHUS_THANKS"));
        }

        // ------------------------------------------------------------------ sauvegarde

        [Test]
        public void QuestFlagsSurviveASaveAndOldSavesStillLoad()
        {
            var inv = Fresh(coins: 3);
            Do("basket_take", inv);
            Do("ring_accept", inv);
            Do("venturi_accept", inv);
            string json = inv.ToJson();
            Assert.That(SaveFile.TryParse(json, out var back), Is.True, "la sauvegarde se relit");
            Assert.That(Npcs.BasketQuest(back), Is.EqualTo("carry"));
            Assert.That(back.Count("basket"), Is.EqualTo(1));
            Assert.That(Npcs.RingQuest(back), Is.EqualTo("active"));
            Assert.That(Npcs.VenturiQuest(back), Is.EqualTo("active"));
            Assert.That(Npcs.ChusQuest(back), Is.EqualTo(""), "une ancienne sauvegarde sans ces drapeaux : quête vide");
            Assert.That(Npcs.LetterQuest(back), Is.EqualTo(""));

            // Sauvegarde d'avant v28 : aucun des nouveaux drapeaux, ni les nouveaux objets.
            var old = Fresh(coins: 5);
            Assert.That(SaveFile.TryParse(old.ToJson(), out var legacy), Is.True);
            Assert.That(Npcs.BasketQuest(legacy), Is.EqualTo(""));
            Assert.That(Offers(legacy, "nieves", "basket_take"), Is.True, "Nieves propose le panier à tout le monde");
            Assert.That(Offers(legacy, "chus", "chus_done"), Is.False);
        }

        // ------------------------------------------------------------------ textes

        [Test]
        public void EveryKeyUsedByTheNewNpcsExistsInThreeLanguages()
        {
            var rows = ReadCsv();
            string[] keys =
            {
                "NPC_CHUS_HELLO", "NPC_CHUS_ACCEPT", "NPC_CHUS_QUEST", "NPC_CHUS_WAITING", "NPC_CHUS_SHOW", "NPC_CHUS_REWARD", "NPC_CHUS_THANKS",
                "NPC_NIEVES_HELLO", "NPC_NIEVES_BASKET", "NPC_NIEVES_BASKET_GIVEN", "NPC_NIEVES_WAITING", "NPC_NIEVES_LETTER_WAIT",
                "NPC_NIEVES_LETTER_GIVE", "NPC_NIEVES_LETTER_THANKS", "NPC_NIEVES_THANKS", "NPC_NIEVES_BAR",
                "NPC_ODILE_HELLO", "NPC_ODILE_RING_ACCEPT", "NPC_ODILE_RING_QUEST", "NPC_ODILE_RING_WAIT", "NPC_ODILE_RING_SHOW",
                "NPC_ODILE_RING_REWARD", "NPC_ODILE_THANKS", "NPC_ODILE_BASKET_GIVE", "NPC_ODILE_BASKET_THANKS",
                "V33P_ELENA_VENTURI_ACCEPT", "V33P_ELENA_VENTURI_QUEST", "V33P_ELENA_VENTURI_WAITING", "V33P_ELENA_VENTURI_SHOW",
                "V33P_ELENA_VENTURI_REWARD", "TOAST_OVERFLY_VENTURI", "MS_PRECISION_ECOLE_NAME", "MS_PRECISION_ECOLE_BRIEF",
                "ITEM_BASKET", "ITEM_BASKET_DESC", "ITEM_LETTER", "ITEM_LETTER_DESC", "ITEM_LOST_RING", "ITEM_LOST_RING_DESC",
            };
            foreach (var k in keys)
            {
                Assert.That(rows.ContainsKey(k), Is.True, k + " : clé absente de strings.csv");
                var f = rows[k];
                Assert.That(f.Length, Is.GreaterThanOrEqualTo(4), k + " : fr, en, es");
                for (int i = 1; i <= 3; i++) Assert.That(string.IsNullOrWhiteSpace(f[i]), Is.False, k + " : langue " + i + " vide");
            }
        }

        /// <summary>Lignes de strings.csv : clé → champs (fr, en, es) ; guillemets retirés.</summary>
        static Dictionary<string, string[]> ReadCsv()
        {
            var path = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));
            var dict = new Dictionary<string, string[]>();
            foreach (var line in File.ReadAllLines(path))
            {
                if (!Regex.IsMatch(line, "^[A-Z0-9_]+,")) continue;
                dict[line.Substring(0, line.IndexOf(','))] = SplitCsv(line).ToArray();   // [0] = clé, [1] fr, [2] en, [3] es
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
                    if (c != '"') sb.Append(c);
                    else if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else quoted = false;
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
