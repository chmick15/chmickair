using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// v26 « monde » : nouveaux sites de vol (décollable, relié aux sentiers, dans « Aller à… »), hameaux avec place et bancs,
// et missions / conseils / location des nouveaux personnages (Npcs).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class MondeV26Tests
    {
        static RegionData Region => TestData.Region;
        static readonly string[] NewTakeoffs = { "deco_crete_lac", "deco_cross", "deco_ecole", "deco_speedfly", "deco_acro" };
        static readonly string[] NewLandings = { "atterro_crete_lac", "atterro_cross", "atterro_ecole", "atterro_acro" };
        static readonly string[] NewHamlets = { "hameau_crete", "hameau_pres", "hameau_cross" };

        static WorldLayout _layout;
        static Hamlets _hamlets;
        static Npcs _npcs;
        static WorldLayout Layout
        {
            get
            {
                if (_layout != null) return _layout;
                var region = Region;
                var trails = WorldTestData.Trails;
                _npcs = new Npcs(region);
                _hamlets = new Hamlets(region, _npcs);
                var cable = new CableCar(region);
                var shuttle = new Shuttle(region, trails, _hamlets);
                _layout = new WorldLayout(region, trails, _npcs, _hamlets, cable, shuttle);
                return _layout;
            }
        }

        [Test]
        public void NewSitesArePresentWithTheirOwnLanding()
        {
            foreach (var id in NewTakeoffs)
                Assert.That(Region.Poi(id), Is.Not.Null, "décollage " + id);
            foreach (var id in NewLandings)
                Assert.That(Region.Poi(id), Is.Not.Null, "atterrissage " + id);
            Assert.That(Region.PoisOfType("takeoff").Count, Is.GreaterThanOrEqualTo(9), "les décollages sont dans la carte et dans « Aller à… »");
        }

        [Test]
        public void NewTakeoffsAreFlyableWithAHeadWind()
        {
            // Vent de face de 8 m/s : chaque décollage nouveau doit être accepté (ni eau, ni pente trop forte, ni vent de dos).
            foreach (var id in NewTakeoffs)
            {
                var p = Region.Poi(id);
                float h = p.HeadingDeg * SimMath.Deg2Rad;
                var fwd = new Vector2(MathF.Sin(h), -MathF.Cos(h));
                var wind = new Vector3(-fwd.X * 8f, 0f, -fwd.Y * 8f);   // vient de face
                var v = LaunchSite.Evaluate(Region.Hf, null, Region.LakeLevel, new Vector3(p.X, Region.Hf.HeightAt(p.X, p.Z) + 1f, p.Z),
                                            wind, out float heading);
                Assert.That(v, Is.EqualTo(LaunchVerdict.Ok), id + " : décollage accepté avec 8 m/s de face");
                Assert.That(Math.Abs(Math.Atan2(Math.Sin(heading - h), Math.Cos(heading - h))), Is.LessThan(0.6), id + " : cap proche du cap du lieu");
            }
        }

        [Test]
        public void EveryNewPlaceIsReachableByTrail()
        {
            var trails = WorldTestData.Trails;
            var from = Region.PoiPosition("saint_aile");
            foreach (var id in NewTakeoffs.Concat(NewLandings))
            {
                var p = Region.Poi(id);
                Assert.That(trails.HasRoute(id), Is.True, id + " : un nœud de sentier à moins de 30 m (« Aller à… »)");
                var route = trails.RouteToPoi(from, id);
                Assert.That(route.Count, Is.GreaterThan(1), id + " : itinéraire depuis Saint-Aile");
                float d = Vector3.Distance(route[route.Count - 1], new Vector3(p.X, p.Y, p.Z));
                Assert.That(d, Is.LessThan(30f), id + " : l'itinéraire arrive au lieu");
            }
        }

        [Test]
        public void NewHamletsHaveAFountainAShuttleStopAndAPlaceWithBenches()
        {
            var L = Layout;
            foreach (var id in NewHamlets)
            {
                Assert.That(_hamlets.List.Exists(h => h.Id == id), Is.True, id + " : hameau défini");
                Assert.That(L.Props.Exists(p => p.Kind == PropKind.Plaza && p.Ref == id), Is.True, id + " : une place");
                Assert.That(L.Props.FindAll(p => p.Kind == PropKind.Bench && p.Ref == id).Count, Is.EqualTo(2), id + " : deux bancs");
                Assert.That(L.Buildings.Exists(b => b.Id == "fountain:" + id), Is.True, id + " : une fontaine");
                Assert.That(L.Buildings.FindAll(b => b.Kind == BuildingKind.Chalet && b.Group == id).Count, Is.GreaterThanOrEqualTo(3), id + " : quelques chalets");
                Assert.That(Layout.Buildings.Exists(b => b.Group == id), Is.True);
            }
        }

        [Test]
        public void BenchesAndPlazasDoNotBlockTheWalker()
        {
            // Décor sans collision : aucune forme d'obstacle n'appartient aux bancs ni à la place.
            foreach (var p in Layout.Props)
                if (p.Kind == PropKind.Bench || p.Kind == PropKind.Plaza)
                    Assert.That(Layout.Obstacles.Overlap(new Vector3(p.Pos.X, p.Pos.Y + 0.8f, p.Pos.Z), 0.05f, out _), Is.False, p.Id + " : libre au passage");
        }

        // ---------------------------------------------------------------- personnages

        static Inventory Fresh(int coins = 0)
        {
            var inv = new Inventory { Coins = coins };
            return inv;
        }

        static bool Offers(Inventory inv, string npc, string action)
        {
            foreach (var o in _npcs.Options(npc, inv))
                if (o.Action == action) return true;
            return false;
        }

        [Test]
        public void ParcelDeliveryFromMathildeToRamon()
        {
            var npcs = _npcs ?? (Layout != null ? _npcs : null);
            var inv = Fresh();
            var discovered = new HashSet<string>();
            Assert.That(Offers(inv, "mathilde", "parcel_take"), Is.True, "Mathilde confie un colis");
            var r = npcs.Apply("parcel_take", inv, discovered);
            Assert.That(r.Ok, Is.True);
            Assert.That(inv.Count("parcel"), Is.EqualTo(1));
            Assert.That(npcs.Greeting("mathilde", inv), Is.EqualTo("NPC_MATHILDE_WAITING"));
            Assert.That(Offers(inv, "mathilde", "parcel_take"), Is.False, "un seul colis à la fois");
            Assert.That(Offers(inv, "ramon", "parcel_give"), Is.True, "Ramón reçoit le colis");
            r = npcs.Apply("parcel_give", inv, discovered);
            Assert.That(r.Ok, Is.True);
            Assert.That(inv.Count("parcel"), Is.EqualTo(0));
            Assert.That(inv.Coins, Is.EqualTo(6), "récompense : 6 pièces");
            Assert.That(npcs.Greeting("mathilde", inv), Is.EqualTo("NPC_MATHILDE_THANKS"));
            Assert.That(Offers(inv, "ramon", "parcel_give"), Is.False);
        }

        [Test]
        public void LostGloveIsReturnedToGaspard()
        {
            var npcs = _npcs ?? (_npcs = new Npcs(Region));
            var inv = Fresh();
            var discovered = new HashSet<string>();
            Assert.That(npcs.Apply("glove_accept", inv, discovered).Ok, Is.True);
            Assert.That(Offers(inv, "gaspard", "glove_done"), Is.False, "pas de gant : rien à rendre");
            Assert.That(inv.Add("lost_glove"), Is.True);
            Assert.That(Offers(inv, "gaspard", "glove_done"), Is.True);
            Assert.That(npcs.Apply("glove_done", inv, discovered).Ok, Is.True);
            Assert.That(inv.Count("lost_glove"), Is.EqualTo(0));
            Assert.That(inv.Items.ContainsKey("lost_glove"), Is.False, "le gant ne reste pas dans la vitrine");
            // v33 : la récompense est un équipement (gants en cuir, offerts), et non plus 5 pièces.
            Assert.That(inv.OwnsModel("gloves_cuir"), Is.True, "les gants en cuir de Gaspard");
            Assert.That(inv.Coins, Is.EqualTo(0));
            Assert.That(npcs.Greeting("gaspard", inv), Is.EqualTo("NPC_GASPARD_THANKS"));
        }

        [Test]
        public void GaspardGivesCoinsIfThePilotAlreadyHasLeatherGloves()
        {
            var npcs = _npcs ?? (_npcs = new Npcs(Region));
            var inv = Fresh();
            var discovered = new HashSet<string>();
            inv.GrantArticle(ShopCatalog.ArticleId("gloves_cuir", ClothingRange.Find("gloves_cuir").Colours[0].Key));
            npcs.Apply("glove_accept", inv, discovered);
            inv.Add("lost_glove");
            var r = npcs.Apply("glove_done", inv, discovered);
            Assert.That(r.Ok, Is.True);
            Assert.That(r.MessageKey, Is.EqualTo("V33P_GASPARD_REWARD_COINS"));
            Assert.That(inv.Coins, Is.EqualTo(10), "déjà équipé : 10 pièces à la place");
        }

        [Test]
        public void OverflightOfTheCumulusUnlocksElenasReward()
        {
            var npcs = _npcs ?? (_npcs = new Npcs(Region));
            var inv = Fresh();
            var discovered = new HashSet<string>();
            Assert.That(npcs.Apply("photo_accept", inv, discovered).Ok, Is.True);
            Assert.That(Offers(inv, "elena", "photo_done"), Is.False, "pas encore de survol");
            Assert.That(npcs.Apply("photo_done", inv, discovered).Ok, Is.False, "sans survol, pas de récompense");
            inv.Flags[Npcs.OverflyFlag] = true;   // posé par HikeFlyGame.FlightStep au survol
            Assert.That(Offers(inv, "elena", "photo_done"), Is.True);
            Assert.That(npcs.Apply("photo_done", inv, discovered).Ok, Is.True);
            Assert.That(inv.Coins, Is.EqualTo(8));
            Assert.That(npcs.Apply("photo_done", inv, discovered).Ok, Is.False, "une seule récompense");
        }

        [Test]
        public void LucieRentsPolesForTwoCoinsAndTakesOneBack()
        {
            var npcs = _npcs ?? (_npcs = new Npcs(Region));
            var inv = Fresh(coins: 5);
            var discovered = new HashSet<string>();
            Assert.That(Offers(inv, "lucie", "rent_poles"), Is.True, "la location est chez Lucie (v33)");
            Assert.That(Offers(inv, "bruno", "rent_poles"), Is.False, "Bruno ne loue plus (v33)");
            Assert.That(npcs.Apply("rent_poles", inv, discovered).Ok, Is.True);
            Assert.That(inv.HasGear("poles"), Is.True);
            Assert.That(inv.Coins, Is.EqualTo(3));
            Assert.That(Offers(inv, "lucie", "rent_poles"), Is.False, "déjà équipé");
            Assert.That(Offers(inv, "lucie", "return_poles"), Is.True);
            Assert.That(npcs.Apply("return_poles", inv, discovered).Ok, Is.True);
            Assert.That(inv.HasGear("poles"), Is.False);
            Assert.That(inv.Coins, Is.EqualTo(4), "2 pièces payées, 1 rendue : -1 net");
            Assert.That(npcs.Apply("return_poles", inv, discovered).Ok, Is.False, "rien à rendre une seconde fois");
        }

        [Test]
        public void LucieDoesNotRentToSomeoneWhoBoughtPoles()
        {
            var npcs = _npcs ?? (_npcs = new Npcs(Region));
            var inv = Fresh(coins: 20);
            inv.Add("poles");   // achetés chez Lucie
            Assert.That(Offers(inv, "lucie", "rent_poles"), Is.False);
            Assert.That(Offers(inv, "lucie", "return_poles"), Is.False, "on ne rend pas des bâtons achetés");
        }

        [Test]
        public void RamonAdvicesHaveNoSideEffects()
        {
            var npcs = _npcs ?? (_npcs = new Npcs(Region));
            var inv = Fresh(coins: 3);
            var discovered = new HashSet<string>();
            foreach (var a in new[] { "advice_traps", "advice_hour" })
            {
                var r = npcs.Apply(a, inv, discovered);
                Assert.That(r.Ok, Is.True, a);
            }
            Assert.That(inv.Coins, Is.EqualTo(3));
            Assert.That(Offers(inv, "ramon", "advice_wind"), Is.True);
        }

        [Test]
        public void NewItemsAreQuestItems()
        {
            Assert.That(ItemCatalog.Kind("parcel"), Is.EqualTo(ItemKind.Utility));
            Assert.That(ItemCatalog.Kind("lost_glove"), Is.EqualTo(ItemKind.Collection));
            Assert.That(ItemCatalog.Get("parcel").Sell, Is.EqualTo(0), "colis non rachetable");
            Assert.That(ItemCatalog.Get("lost_glove").Sell, Is.EqualTo(0), "gant non rachetable");
        }
    }
}
