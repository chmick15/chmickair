using System.Numerics;
using NUnit.Framework;

// v19 (tests utilisateurs v18, recommandations 13, 15, 16) : effets réels des accessoires, secours dans la sellette,
// compteur de collection, estimation « ≈ N vols », vario de base gratuit et vario de poignet.
namespace ChMickair.Sim.Tests
{
    [Category("V19")]
    public class V19ShopTests
    {
        static Inventory Owning(params string[] articles)
        {
            var inv = new Inventory { Coins = 500 };
            foreach (var a in articles) inv.Articles.Add(a);
            return inv;
        }

        [Test]
        public void EveryUsefulAccessoryNamesItsRealEffect()   // lunettes, radio, GPS, vario : plus « aucun » à tort
        {
            Assert.AreEqual(ArticleEffect.Sunglasses, ShopCatalog.Get("acc_glasses").Effect);
            Assert.AreEqual(ArticleEffect.Radio, ShopCatalog.Get("acc_radio").Effect);
            Assert.AreEqual(ArticleEffect.Gps, ShopCatalog.Get("acc_gps").Effect);
            Assert.AreEqual(ArticleEffect.Vario, ShopCatalog.Get("acc_vario").Effect);
        }

        [Test]
        public void HelmetAndGlovesPromiseNoEffect()   // casque intégral et gants : sans effet, le texte le dit
        {
            Assert.AreEqual(ArticleEffect.None, ShopCatalog.Get("helmet_pro_bleu").Effect);
            Assert.AreEqual(ArticleEffect.None, ShopCatalog.Get("gloves_cuir_marron").Effect);
            Assert.AreEqual(ArticleEffect.None, ShopCatalog.Get("gloves_thermo_noir").Effect);
        }

        [Test]
        public void RescueSlotStartsEmptyAndWeighsNothing()
        {
            var inv = new Inventory();
            Assert.AreEqual(ShopCatalog.DefaultRescue, inv.Worn(ShopSlot.Rescue));
            Assert.IsFalse(GearLoadout.HasRescue(inv), "sans secours porté : rien ne s'ouvre");
            Assert.AreEqual(0f, ShopCatalog.WeightOf(ShopCatalog.DefaultRescue));
            Assert.Contains(ShopSlot.Rescue, ShopCatalog.WornSlots);
        }

        [Test]
        public void RescueIsAnEquippedArticleOf1Point6KgAt90Coins()
        {
            var a = ShopCatalog.Get("rescue_std_rouge");
            Assert.AreEqual(ShopSlot.Rescue, a.Slot);
            Assert.AreEqual(1.6f, a.WeightKg, 1e-4f);
            Assert.AreEqual(90, a.Price);
            Assert.AreEqual(ArticleEffect.Rescue, a.Effect);

            var inv = Owning("rescue_std_rouge");
            Assert.IsFalse(GearLoadout.HasRescue(inv), "possédé mais pas porté");
            Assert.IsTrue(inv.Equip("rescue_std_rouge"));
            Assert.IsTrue(GearLoadout.HasRescue(inv));
            Assert.AreEqual(1.6f, inv.PackKg() - new Inventory().PackKg(), 1e-3f, "le secours porté pèse dans le sac et en vol");
        }

        [Test]
        public void RescueWeighsInTheFlightMass()
        {
            var inv = Owning("rescue_std_rouge");
            float before = GearLoadout.FlightMass(inv);
            inv.Equip("rescue_std_rouge");
            Assert.AreEqual(before + 1.6f, GearLoadout.FlightMass(inv), 1e-3f);
        }

        [Test]
        public void CollectionTotalsCountTheCatalogue()
        {
            Assert.AreEqual(720, ShopCatalog.WingTotal, "24 modèles × 3 tailles × 10 coloris (concordance v33 : 16 locaux + 8 de la soufflerie)");
            // Vêtements : 80 (les « aucun » exclus) + 3 coloris du secours ; v29 : + 1 coloris du casque intégral (menthe).
            // Tenues du corps FBX (2026-12-14) : 88 → 136 (+48) = vestes : pull et tee-shirt (2 modèles) + lilas (6 coloris sur 5 modèles : 15 → 30, +15) ;
            // pantalons : pantacourt et short, + sable et noir (5 modèles × 5 coloris : 9 → 25, +16) ; chaussures : bottines, + gris et sable (4 × 5 : 9 → 20, +11) ;
            // vestes de marche : + bordeaux et olive (3 × 5 : 9 → 15, +6).
            // Couvre-chefs et tours de cou (agent 3/3, 2026-12-15) : 136 → 166 (+30) = casquette, bonnet, bonnet à pompon (3 modèles × 6 coloris = 18) + tour de cou
            // fin et polaire (2 × 6 = 12) ; les deux « aucun » (rien sur la tête, rien au cou) sont exclus du compte, comme les autres « aucun ».
            Assert.AreEqual(166, ShopCatalog.ClothingTotal);   // v30 : sellette compétition (4 coloris)
            Assert.IsFalse(ShopCatalog.IsClothing(ShopCatalog.Get("softshell_none_aucun")));
            Assert.IsFalse(ShopCatalog.IsClothing(ShopCatalog.Get("wing_niko_bio_s_origine")));
        }

        [Test]
        public void FlightsOnAverageUsesATypicalFlight()   // ≈ N vols en moyenne : 5 pièces par vol typique (v21)
        {
            Assert.AreEqual(0, FlightRewardMeter.FlightsOnAverage(0));
            Assert.AreEqual(1, FlightRewardMeter.FlightsOnAverage(1));
            Assert.AreEqual(1, FlightRewardMeter.FlightsOnAverage(5));
            Assert.AreEqual(2, FlightRewardMeter.FlightsOnAverage(6));
            Assert.AreEqual(18, FlightRewardMeter.FlightsOnAverage(90), "90 pièces : environ 18 vols en moyenne");
        }

        [Test]
        public void FlightsAtBestUsesTheCapPerFlight()   // N au mieux : plafond de FlightRewardMeter (30 pièces par vol, chantier 11)
        {
            Assert.AreEqual(0, FlightRewardMeter.FlightsAtBest(0));
            Assert.AreEqual(1, FlightRewardMeter.FlightsAtBest(1));
            Assert.AreEqual(1, FlightRewardMeter.FlightsAtBest(30));
            Assert.AreEqual(2, FlightRewardMeter.FlightsAtBest(31));
            Assert.AreEqual(3, FlightRewardMeter.FlightsAtBest(90));
            Assert.Greater(FlightRewardMeter.FlightsOnAverage(90), FlightRewardMeter.FlightsAtBest(90), "la moyenne est plus haute que le meilleur cas");
        }

        [Test]
        public void BaseVarioIsFreeAndWristVarioIsTheBoughtOne()   // vario de base toujours là ; le poignet se paie
        {
            var inv = new Inventory();
            Assert.IsTrue(GearLoadout.HasVario(inv), "vario de base : fourni dès le départ");
            Assert.IsFalse(GearLoadout.HasWristVario(inv));
            inv.Articles.Add("acc_vario");
            Assert.IsTrue(GearLoadout.HasWristVario(inv));
            Assert.IsTrue(GearLoadout.HasVario(inv));
        }

        [Test]
        public void SecondColourPriceFollowsTheSingleRule()   // une seule règle : un coloris de plus = 10 % du modèle, 6 pièces au moins
        {
            var inv = new Inventory();
            inv.Articles.Add("jacket_alpin_bleu");
            Assert.AreEqual(ShopCatalog.ColourFloorPrice, inv.PriceOf("jacket_alpin_rouge"), "veste alpine 14 × 10 % = 1,4, plancher 6");
            var wing = new Inventory();
            wing.Articles.Add("wing_piej_cross_m_origine");
            Assert.AreEqual(13, wing.PriceOf("wing_piej_cross_s_origine"), "une 2e taille : 20 % de 65 pièces = 13");
            Assert.AreEqual(7, wing.PriceOf("wing_piej_cross_m_neon"), "un coloris de plus : 10 % de 65 = 6,5, arrondi à 7");
        }
    }
}
