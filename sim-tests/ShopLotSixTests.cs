using System;
using NUnit.Framework;

// Lot 6 de l'audit v16 (boutique et matériel) : prix par modèle (une 2ᵉ taille, un coloris de plus), revente qui ne rapporte
// jamais plus que le prix payé, masse réelle en vol (FlightMass, SimPilotMass), alerte PTV, vario de poignet branché,
// conseil de voile qui n'équipe que ce qui convient au vent, collection sans poids, limite du sac.
namespace ChMickair.Sim.Tests
{
    [Category("BoutiqueLot6")]
    public class ShopLotSixTests
    {
        const string CrossOrigin = "wing_piej_cross_m_origine";
        const string CrossL = "wing_piej_cross_l_origine";
        const string CrossSNeon = "wing_piej_cross_s_neon";
        const string CrossMNeon = "wing_piej_cross_m_neon";
        const string MiniM = "wing_nanard_mini_m_origine";
        const string TranquilaL = "wing_niko_tranquila_l_origine";

        // --- Prix par modèle --------------------------------------------------------------

        [Test]
        public void Model_FirstArticleCostsTheModelPrice_WithAllSizesAndColours()
        {
            var inv = new Inventory { Coins = 1000 };
            Assert.AreEqual(ShopCatalog.Get(CrossOrigin).Price, inv.PriceOf(CrossOrigin), "premier exemplaire : prix du modèle");
            Assert.AreEqual(65, inv.PriceOf(CrossOrigin));
            Assert.AreEqual(65, inv.PriceOf(CrossL), "une autre taille du modèle coûte aussi le prix du modèle tant qu'il n'est pas possédé");
        }

        [Test]
        public void Model_SecondSizeCostsTwentyPercent_ColourCostsTenPercentAtLeastFloor()
        {
            var inv = new Inventory { Coins = 1000 };
            inv.Buy(CrossOrigin);
            Assert.AreEqual(13, inv.PriceOf(CrossL), "2ᵉ taille : 20 % de 65");
            Assert.AreEqual(7, inv.PriceOf(CrossMNeon), "coloris de plus à taille possédée : 10 % de 65 (6,5 arrondi à 7)");
            Assert.AreEqual(0, inv.PriceOf(CrossOrigin), "déjà possédé : 0");
            Assert.AreEqual(ShopCatalog.SizeExchangeShare, 0.20f, 1e-6f);
        }

        [Test]
        public void Model_ColourOfFreeStarterModelCostsTheFloor()
        {
            var inv = new Inventory { Coins = 1000 };
            Assert.AreEqual(ShopCatalog.ColourFloorPrice, inv.PriceOf("harness_std_bleu"), "sellette de départ gratuite : un coloris de plus coûte le minimum");
            Assert.AreEqual(ShopCatalog.ColourFloorPrice, inv.PriceOf("wing_niko_bio_s_vert_sapin"), "voile de départ : une autre couleur, au minimum");
            Assert.AreEqual(ShopCatalog.ColourFloorPrice, inv.PriceOf("wing_niko_bio_s_braise"),
                "le modèle est possédé (taille S), donc un coloris de plus : 10 % de 20, au minimum 6");
        }

        [Test]
        public void Model_ClothingColourOfOwnedModelIsCheap()
        {
            var inv = new Inventory { Coins = 1000 };
            inv.Buy("jacket_alpin_bleu");   // premier exemplaire : prix du modèle (14)
            Assert.AreEqual(14, ShopCatalog.Get("jacket_alpin_bleu").Price);
            Assert.AreEqual(ShopCatalog.ColourFloorPrice, inv.PriceOf("jacket_alpin_vert"), "veste alpine possédée : coloris de plus au minimum");
        }

        [Test]
        public void Model_AccessoriesKeepTheirPrice()
        {
            var inv = new Inventory { Coins = 1000 };
            Assert.AreEqual(30, inv.PriceOf("acc_vario"));
            inv.Buy("acc_vario");
            Assert.AreEqual(0, inv.PriceOf("acc_vario"));
        }

        [Test]
        public void Model_BuyingAllSizesOfAModelChargesModelPricePlusExchanges()
        {
            var inv = new Inventory { Coins = 1000 };
            inv.Buy(CrossOrigin);                 // 65
            inv.Buy(CrossL);                      // 13
            inv.Buy(CrossSNeon);                  // taille S : une taille que le modèle n'a pas encore en main, donc 20 % (13)
            Assert.AreEqual(1000 - 65 - 13 - 13, inv.Coins);
        }

        // --- Revente : jamais plus que le prix payé -------------------------------------

        [Test]
        public void Resale_SoleArticleSellsForHalfItsPrice()
        {
            var inv = new Inventory { Coins = 1000 };
            inv.Buy(CrossOrigin);
            Assert.AreEqual(32, inv.SellPriceOf(CrossOrigin), "65 / 2");
            Assert.AreEqual(32, inv.SellValue(CrossOrigin));
        }

        [Test]
        public void Resale_BuyThenSellImmediatelyLosesMoney()
        {
            foreach (var pre in new[] { "", CrossOrigin, "wing_niko_ecole_m_origine" })
            {
                var inv = new Inventory { Coins = 1000 };
                if (pre != "") inv.Buy(pre);
                foreach (var article in new[] { CrossL, CrossMNeon, CrossSNeon, "harness_airbag_gris" })
                {
                    if (inv.Owns(article)) continue;
                    int before = inv.Coins;
                    int price = inv.PriceOf(article);
                    inv.Buy(article);
                    int gain = inv.SellValue(article);
                    Assert.That(gain, Is.LessThanOrEqualTo(price / 2), $"{article} après {pre} : revente ≤ moitié du prix payé");
                    inv.Sell(article);
                    Assert.That(inv.Coins - before, Is.LessThan(0), $"{article} : acheter puis vendre fait perdre");
                }
            }
        }

        [Test]
        public void Resale_NeverExceedsWhatWasPaid_ForASequence()
        {
            var inv = new Inventory { Coins = 1000 };
            int paid = 0, got = 0;
            string[] buys = { CrossOrigin, CrossL, CrossMNeon, CrossSNeon };
            foreach (var a in buys) { int p = inv.PriceOf(a); if (inv.Buy(a) == Inventory.BuyResult.Ok) paid += p; }
            foreach (var a in new[] { CrossOrigin, CrossL, CrossMNeon, CrossSNeon })
            {
                int before = inv.Coins;
                if (inv.Sell(a) == Inventory.SellResult.Ok) got += inv.Coins - before;
            }
            Assert.That(got, Is.LessThanOrEqualTo(paid), "on ne gagne rien à tout acheter puis tout revendre");
        }

        [Test]
        public void Resale_StarterAndWornArticlesAreNotSold()
        {
            var inv = new Inventory { Coins = 1000 };
            Assert.AreEqual(0, inv.SellValue(ShopCatalog.DefaultWing));
            inv.Buy(CrossOrigin);
            inv.Equip(CrossOrigin);
            Assert.AreEqual(0, inv.SellValue(CrossOrigin), "porté : pas vendable");
            Assert.AreEqual(Inventory.SellResult.Worn, inv.Sell(CrossOrigin));
        }

        // --- Masse réelle en vol -----------------------------------------------------------

        [Test]
        public void Mass_StarterFlightMassIsThePilotPlusTheWornKit()
        {
            var inv = new Inventory();
            // Pilote 75 + sellette 3,5 + veste 0,4 + casque 0,6 + gants 0,1 + pantalon 0,7 + chaussures 1,0 + voile 4,2.
            Assert.AreEqual(85.5f, GearLoadout.FlightMass(inv), 1e-3f);
            Assert.AreEqual(GearLoadout.DefaultPilotKg, 75f);
        }

        [Test]
        public void Mass_SimulatorGetsPilotMassWithoutTheWing()
        {
            var inv = new Inventory();
            float wing = ShopCatalog.WingSpecOf(ShopCatalog.DefaultWing).CanopyMass;
            Assert.AreEqual(GearLoadout.FlightMass(inv) - wing, GearLoadout.SimPilotMass(inv), 1e-3f,
                "Paraglider ajoute la voile lui-même : PilotMass est la masse hors voile");
            Assert.AreEqual(GearLoadout.FlightMass(inv), GearLoadout.SimPilotMass(inv) + wing, 1e-3f);
        }

        [Test]
        public void Mass_PilotWeightIsAdjustable()
        {
            var inv = new Inventory();
            Assert.AreEqual(GearLoadout.FlightMass(inv) + 5f, GearLoadout.FlightMass(inv, 80f), 1e-3f);
        }

        [Test]
        public void Mass_AccessoriesAddTheirWeight_CollectionDoesNot()
        {
            var inv = new Inventory { Coins = 1000 };
            float before = GearLoadout.FlightMass(inv);
            inv.Buy("acc_radio");
            Assert.AreEqual(before + ShopCatalog.WeightOf("acc_radio"), GearLoadout.FlightMass(inv), 1e-3f, "radio emportée");
            float packBefore = inv.PackKg();
            inv.Add("edelweiss");
            inv.Add("bell");
            Assert.AreEqual(packBefore, inv.PackKg(), 1e-4f, "collection : rangée à la maison, sans poids dans le sac");
            Assert.AreEqual(before + ShopCatalog.WeightOf("acc_radio"), GearLoadout.FlightMass(inv), 1e-3f);
        }

        [Test]
        public void Mass_WingOverrideCountsTheCandidateWing()
        {
            var inv = new Inventory();
            float tranquila = ShopCatalog.WingSpecOf(TranquilaL).CanopyMass;
            float wingNow = ShopCatalog.WingSpecOf(ShopCatalog.DefaultWing).CanopyMass;
            Assert.AreEqual(GearLoadout.FlightMass(inv) - wingNow + tranquila, GearLoadout.FlightMass(inv, wingArticle: TranquilaL), 1e-3f);
        }

        // --- PTV ----------------------------------------------------------------------------

        [Test]
        public void Ptv_StarterIsInRangeForTheStarterWing()
        {
            var inv = new Inventory();
            Assert.AreEqual(PtvState.InRange, GearLoadout.PtvCheck(GearLoadout.FlightMass(inv), ShopCatalog.EquippedWing(inv)));
        }

        [Test]
        public void Ptv_UnderAndOverAreFlagged()
        {
            var inv = new Inventory();
            var bios = ShopCatalog.WingSpecOf(ShopCatalog.DefaultWing);
            Assert.AreEqual(PtvState.Under, GearLoadout.PtvCheck(GearLoadout.FlightMass(inv, 50f), bios), "pilote léger : sous-chargée");
            Assert.AreEqual(PtvState.Over, GearLoadout.PtvCheck(GearLoadout.FlightMass(inv, 95f), bios), "pilote lourd : surchargée");
            var cross = ShopCatalog.WingSpecOf(CrossOrigin);
            Assert.AreEqual(PtvState.Over, GearLoadout.PtvCheck(GearLoadout.FlightMass(inv, 95f, CrossOrigin), cross),
                "même pilote, Piej Cross (PTV 75-100 kg) : 105,9 kg, surchargée");
        }

        [Test]
        public void Ptv_EachWingUsesItsOwnRange()
        {
            var spec = ShopCatalog.WingSpecOf(CrossOrigin);
            Assert.AreEqual(PtvState.InRange, GearLoadout.PtvCheck(90f, spec));
            Assert.AreEqual(PtvState.Under, GearLoadout.PtvCheck(70f, spec));
            Assert.AreEqual(PtvState.Over, GearLoadout.PtvCheck(101f, spec));
        }

        // --- Vario de poignet ---------------------------------------------------------------

        [Test]
        public void Vario_BaseIsFreeWristVarioIsCarriedOnlyWhenBought()   // v19 : le vario de base est fourni, le poignet se paie
        {
            var inv = new Inventory { Coins = 100 };
            Assert.That(GearLoadout.HasVario(inv), Is.True, "vario de base : fourni dès le départ");
            Assert.That(GearLoadout.HasWristVario(inv), Is.False, "sans vario de poignet : pas de moyenne 20 s ni de réglage des sons");
            inv.Buy("acc_vario");
            Assert.That(GearLoadout.HasWristVario(inv), Is.True);
            Assert.That(GearLoadout.HasWristVario(null), Is.False);
        }

        // --- Conseil de voile ---------------------------------------------------------------

        [Test]
        public void Advice_WingThatDoesNotFitIsNeverEquipped()
        {
            var inv = new Inventory { Coins = 1000 };
            inv.Buy(MiniM);                                  // plage 14–46 km/h
            var adv = GearAdvice.For(inv, 50f, 1500f);       // 50 km/h : aucune voile ne convient
            Assert.That(adv.WingFits, Is.False, "aucune voile possédée ne convient à 50 km/h");
            adv.Apply(inv, true);
            Assert.AreEqual(ShopCatalog.DefaultWing, inv.Worn(ShopSlot.Wing), "la voile hors plage n'est pas équipée");
        }

        [Test]
        public void Advice_WingThatFitsIsEquipped()
        {
            var inv = new Inventory { Coins = 1000 };
            inv.Buy(MiniM);
            var adv = GearAdvice.For(inv, 40f, 1500f);       // Mini : 14–46 km/h ; la Bios de départ : 6–30 km/h
            Assert.That(adv.WingFits, Is.True);
            adv.Apply(inv, true);
            Assert.AreEqual(MiniM, inv.Worn(ShopSlot.Wing));
        }

        // --- Sac limité ---------------------------------------------------------------------

        [Test]
        public void Bag_StarterKitMatchesTheBasePack()
        {
            var inv = new Inventory();
            Assert.AreEqual(ItemCatalog.BasePackKg, inv.PackKg(), 1e-3f, "le sac part du matériel de départ porté");
        }

        [Test]
        public void Bag_LimitLeavesThreeKilogramsForTheRest()
        {
            // Tenue de marche de départ + matériel de vol le plus lourd : sous la limite − 3 kg.
            float kit = ShopCatalog.StarterWalkKg + ShopCatalog.HeaviestFlightKitKg();
            Assert.That(kit, Is.LessThan(Inventory.MaxPackKg - 3f), $"tenue + matériel le plus lourd = {kit:0.00} kg");
            Assert.That(Inventory.MaxPackKg, Is.EqualTo(18f));
        }

        [Test]
        public void Bag_WarnsBeforeAnArticleOverfillsIt()
        {
            var inv = new Inventory { Mode = InventoryMode.Backpack, Coins = 100 };
            for (int i = 0; i < 9; i++) inv.Add("water");
            Assert.That(inv.PackKgIfEquipped("acc_radio"), Is.GreaterThan(Inventory.MaxPackKg), "la radio ferait dépasser la limite");
            Assert.That(inv.PackKgIfEquipped("acc_flask"), Is.GreaterThan(Inventory.MaxPackKg - 1f));
            Assert.That(inv.PackKgIfEquipped("harness_std_bleu"), Is.LessThan(Inventory.MaxPackKg), "même poids : sellette remplacée, pas ajoutée");
        }

        [Test]
        public void Bag_CollectionIsCarriedEvenWhenTheBagIsFull()
        {
            var inv = new Inventory { Mode = InventoryMode.Backpack, Coins = 100 };
            for (int i = 0; i < 9; i++) inv.Add("water");
            Assert.That(inv.CanCarry("water"), Is.False, "sac plein : plus d'eau");
            Assert.That(inv.CanCarry("edelweiss"), Is.True, "une pièce de collection ne pèse rien");
            Assert.That(inv.Add("edelweiss"), Is.True);
        }
    }
}
