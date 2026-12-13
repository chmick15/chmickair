using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using ChMickair.Sim;
using NUnit.Framework;

// v30 « plus de PNJ » : Chusín (Décollage de la Brise), Elias (Alpages) et Adan (Cumulus) donnent un défi (distance libre,
// durée de vol, aller-retour) ; Julia (Venturi) raconte la vallée ; Flavie (Port-Thermique) conseille le site ; Lima
// (atterrissage du Lac) échange un objet de collection. Placement sur sol plat hors sentier, accès à pied, abri, textes.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V30NpcTests
    {
        static RegionData Region => TestData.Region;
        static TrailNetwork Trails => WorldTestData.Trails;
        static readonly string[] NewIds = { "chusin", "elias", "adan", "julia", "flavie", "lima" };
        static readonly string[] ChallengeIds = { "chusin", "elias", "adan" };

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
                Assert.That(Trails.RouteToPoi(p, "saint_aile").Count, Is.GreaterThan(1), id + " : itinéraire à pied jusqu'à Saint-Aile");
            }
        }

        [Test]
        public void NewNpcsHaveAHutInTheLayoutAndTheIdsAreUnique()
        {
            Assert.AreEqual(N.Ids.Count, N.Ids.Distinct().Count(), "identifiants uniques");
            foreach (var id in NewIds) Assert.That(N.Ids, Does.Contain(id));
            var hamlets = new Hamlets(Region, N);
            var layout = new WorldLayout(Region, Trails, N, hamlets, new CableCar(Region), new Shuttle(Region, Trails, hamlets));
            foreach (var id in NewIds)
                Assert.That(layout.Buildings.Exists(b => b.Kind == BuildingKind.Hut && b.Group == id), Is.True, id + " : un abri");
        }

        // ------------------------------------------------------------------ défis (mécanique commune)

        [Test]
        public void ChallengesAreMissionsOfTheCatalogWithTheirRewards()
        {
            Assert.AreEqual(3, Npcs.Challenges.Length);
            foreach (var c in Npcs.Challenges)
            {
                var m = MissionCatalog.Find(c.Mission);
                Assert.That(m, Is.Not.Null, c.Mission + " existe au catalogue");
                Assert.That(ChallengeIds, Does.Contain(c.Npc));
                Assert.That(c.Coins, Is.GreaterThan(0));
            }
        }

        [Test]
        public void EachChallengeIsOfferedOnceThenPaidOnlyAfterTheFlight()
        {
            foreach (var c in Npcs.Challenges)
            {
                var inv = Fresh();
                Assert.That(Offers(inv, c.Npc, "challenge_accept:" + c.Npc), Is.True, c.Npc + " propose son défi");
                Assert.That(Do("challenge_accept:" + c.Npc, inv).Ok, Is.True);
                Assert.That(Offers(inv, c.Npc, "challenge_accept:" + c.Npc), Is.False, "un seul défi à la fois");
                Assert.That(Offers(inv, c.Npc, "challenge_done:" + c.Npc), Is.False, c.Npc + " : le vol n'est pas encore fait");
                Assert.That(Do("challenge_done:" + c.Npc, inv).Ok, Is.False);

                new MissionProgress(inv.Flags).Record(MissionCatalog.Find(c.Mission), true, 0, out _);
                Assert.That(Offers(inv, c.Npc, "challenge_done:" + c.Npc), Is.True, c.Npc + " : la récompense est proposée");
                Assert.That(Do("challenge_done:" + c.Npc, inv).Ok, Is.True);
                Assert.That(inv.Coins, Is.EqualTo(c.Coins), c.Npc + " : récompense");
                Assert.That(N.Greeting(c.Npc, inv), Is.EqualTo("NPC_" + c.Npc.ToUpperInvariant() + "_THANKS"));
                Assert.That(Do("challenge_done:" + c.Npc, inv).Ok, Is.False, "une seule récompense");
            }
        }

        [Test]
        public void GreetingsFollowTheChallengeState()
        {
            var inv = Fresh();
            Assert.That(N.Greeting("adan", inv), Is.EqualTo("NPC_ADAN_HELLO"));
            Do("challenge_accept:adan", inv);
            Assert.That(N.Greeting("adan", inv), Is.EqualTo("NPC_ADAN_WAITING"));
        }

        [Test]
        public void ChallengesDoNotLeakIntoOtherNpcs()
        {
            var inv = Fresh();
            Do("challenge_accept:elias", inv);
            Assert.That(ChallengeQuest(inv, "chusin"), Is.EqualTo(""));
            Assert.That(ChallengeQuest(inv, "elias"), Is.EqualTo("active"));
            Assert.That(Do("challenge_accept:inconnu", inv).Ok, Is.False);
        }

        static string ChallengeQuest(Inventory inv, string npc) => Npcs.ChallengeQuest(inv, npc);

        // ------------------------------------------------------------------ récits, conseils, échanges

        [Test]
        public void JuliaTellsTheValleyAndRamonGivesSiteAdviceWithoutReward()
        {
            var inv = Fresh();
            // v33 : les conseils du lac et des vents sont passés à Ramón (Flavie devient secouriste).
            foreach (var a in new[] { "lore_valley", "lore_secret", "advice_lake", "advice_vents" })
            {
                var npc = a.StartsWith("lore") ? "julia" : "ramon";
                Assert.That(N.Options(npc, inv).Any(o => o.Action == a), Is.True, a + " est proposé");
                var r = Do(a, inv);
                Assert.That(r.Ok, Is.True, a);
                Assert.That(r.MessageKey, Does.EndWith("_TEXT"), a + " : un texte");
            }
            Assert.AreEqual(0, inv.Coins, "pas de récompense pour un récit ou un conseil");
            Assert.That(N.Greeting("julia", inv), Is.EqualTo("NPC_JULIA_HELLO"));
            Assert.That(N.Greeting("flavie", inv), Is.EqualTo("V33P_FLAVIE_HELLO"));
        }

        [Test]
        public void LimaSwapsACollectionItemForFoodOrDrink()
        {
            var inv = Fresh();
            Assert.That(Offers(inv, "lima", "trade_postcard"), Is.False, "rien à échanger sans carte postale");
            Assert.That(Do("trade_postcard", inv).Ok, Is.False);

            inv.Add("postcard");
            inv.Add("quartz");
            Assert.That(Offers(inv, "lima", "trade_postcard"), Is.True);
            Assert.That(Do("trade_postcard", inv).Ok, Is.True);
            Assert.AreEqual(0, inv.Count("postcard"), "la carte est remise");
            Assert.AreEqual(1, inv.Count("bar"), "une barre reçue");

            Assert.That(Do("trade_quartz", inv).Ok, Is.True);
            Assert.AreEqual(0, inv.Count("quartz"));
            Assert.AreEqual(1, inv.Count("water"));
            Assert.That(Do("trade_quartz", inv).Ok, Is.False, "plus de quartz : rien à échanger");
        }

        // ------------------------------------------------------------------ textes

        [Test]
        public void EveryNewNpcTextIsInThreeLanguages()
        {
            var rows = ReadCsv();
            var keys = new List<string>();
            foreach (var id in NewIds)
            {
                string up = "NPC_" + id.ToUpperInvariant();
                keys.Add("NPC_ROLE_" + id.ToUpperInvariant());
                keys.Add(up + "_HELLO");
            }
            foreach (var c in ChallengeIds)
            {
                string up = "NPC_" + c.ToUpperInvariant();
                keys.AddRange(new[] { up + "_ACCEPT", up + "_QUEST", up + "_WAITING", up + "_SHOW", up + "_REWARD", up + "_THANKS" });
            }
            keys.AddRange(new[] { "NPC_JULIA_LORE_VALLEY", "NPC_JULIA_LORE_VALLEY_TEXT", "NPC_JULIA_LORE_SECRET", "NPC_JULIA_LORE_SECRET_TEXT",
                                  "NPC_FLAVIE_ADVICE_LAKE", "NPC_FLAVIE_ADVICE_LAKE_TEXT", "NPC_FLAVIE_ADVICE_VENTS", "NPC_FLAVIE_ADVICE_VENTS_TEXT",
                                  "NPC_LIMA_TRADE_POSTCARD", "NPC_LIMA_TRADE_QUARTZ", "NPC_LIMA_TRADED",
                                  "V33P_ROLE_FLAVIE", "V33P_FLAVIE_HELLO", "V33P_FLAVIE_RESCUE", "V33P_FLAVIE_RESCUE_TEXT" });
            foreach (var k in keys)
            {
                Assert.That(rows.ContainsKey(k), Is.True, k + " : clé absente de strings.csv");
                var f = rows[k];
                Assert.That(f.Length, Is.GreaterThanOrEqualTo(4), k + " : fr, en, es");
                for (int i = 1; i <= 3; i++) Assert.That(string.IsNullOrWhiteSpace(f[i]), Is.False, k + " : langue " + i + " vide");
            }
        }

        /// <summary>Lignes de strings.csv : clé → champs (clé, fr, en, es) ; guillemets retirés.</summary>
        static Dictionary<string, string[]> ReadCsv()
        {
            var path = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));
            var dict = new Dictionary<string, string[]>();
            foreach (var line in File.ReadAllLines(path))
            {
                if (!Regex.IsMatch(line, "^[A-Z0-9_]+,")) continue;
                dict[line.Substring(0, line.IndexOf(','))] = SplitCsv(line);
            }
            return dict;
        }

        static string[] SplitCsv(string line)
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
            return list.ToArray();
        }
    }
}
