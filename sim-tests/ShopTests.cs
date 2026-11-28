using System.Linq;
using NUnit.Framework;

// La boutique de vol libre (ShopCatalog, Inventory) : achat une fois (un exemplaire de voile, un coloris de vêtement),
// équipement par emplacement, sauvegarde (y compris l'ancienne sauvegarde sans boutique), niveau de conseil du vendeur,
// cohérence du catalogue.
namespace ChMickair.Sim.Tests
{
    [Category("Boutique")]
    public class ShopTests
    {
        const string Ecole = "wing_niko_ecole_m_origine";
        const string Cross = "wing_piej_cross_m_origine";
        const string Mini = "wing_nanard_mini_m_origine";
        const string CrossNeon = "wing_piej_cross_m_neon";

        [Test]
        public void Start_HasStarterGearOwnedAndWorn()
        {
            var inv = new Inventory();
            Assert.That(inv.Owns(ShopCatalog.DefaultWing) && inv.Owns("jacket_std_bleu") && inv.Owns("helmet_std_blanc") && inv.Owns("gloves_std_noir"));
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo(ShopCatalog.DefaultWing));
            Assert.That(inv.Worn(ShopSlot.Jacket), Is.EqualTo("jacket_std_bleu"));
            Assert.That(inv.Worn(ShopSlot.Helmet), Is.EqualTo("helmet_std_blanc"));
            Assert.That(inv.Worn(ShopSlot.Gloves), Is.EqualTo("gloves_std_noir"));
            Assert.That(inv.Owns(Ecole), Is.False);
            Assert.That(ShopCatalog.EquippedWing(inv).Model, Is.EqualTo("Bio"), "la Niko Bio est la voile de départ");
            Assert.That(ShopCatalog.EquippedWing(inv).Brand, Is.EqualTo("Niko"));
        }

        [Test]
        public void Buy_IsOnceAndChargesThePrice()
        {
            var inv = new Inventory { Coins = 10 };
            Assert.That(inv.Buy(Ecole), Is.EqualTo(Inventory.BuyResult.NoMoney), "10 pièces ne suffisent pas pour l'école");
            Assert.That(inv.Owns(Ecole), Is.False);
            inv.Coins = 100;
            Assert.That(inv.Buy(Ecole), Is.EqualTo(Inventory.BuyResult.Ok));
            Assert.That(inv.Coins, Is.EqualTo(100 - ShopCatalog.Get(Ecole).Price));
            Assert.That(inv.Buy(Ecole), Is.EqualTo(Inventory.BuyResult.Owned), "déjà possédé : pas de seconde facture");
            Assert.That(inv.Coins, Is.EqualTo(100 - ShopCatalog.Get(Ecole).Price));
        }

        [Test]
        public void Equip_OnlyOwned_AndOnlyChangesItsSlot()
        {
            var inv = new Inventory { Coins = 500 };
            Assert.That(inv.Equip(Mini), Is.False, "pas possédé : pas équipable");
            inv.Buy(Mini);
            Assert.That(inv.Equip(Mini), Is.True);
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo(Mini));
            Assert.That(inv.Worn(ShopSlot.Jacket), Is.EqualTo("jacket_std_bleu"), "les autres emplacements ne bougent pas");
            Assert.That(ShopCatalog.EquippedWing(inv).Certification, Is.EqualTo("Hors EN"));
        }

        [Test]
        public void Wings_EachColourIsAnotherExemplar_AndTheWornOneIsTheBoughtOne()
        {
            var inv = new Inventory { Coins = 500 };
            Assert.That(inv.Buy(CrossNeon), Is.EqualTo(Inventory.BuyResult.Ok), "l'autre coloris s'achète");
            Assert.That(inv.Buy(Cross), Is.EqualTo(Inventory.BuyResult.Ok), "le coloris d'origine est un autre exemplaire");
            Assert.That(inv.Owns(CrossNeon) && inv.Owns(Cross), Is.True);
            Assert.That(inv.Equip(CrossNeon), Is.True);
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo(CrossNeon), "équipé : l'exemplaire acheté dans ce coloris");
        }

        [Test]
        public void SaveAndLoad_KeepsOwnershipAndWornGear()
        {
            var inv = new Inventory { Coins = 300 };
            inv.Buy(Cross);
            inv.Equip(Cross);
            inv.Buy("helmet_pro_rouge");
            inv.Equip("helmet_pro_rouge");
            string json = inv.ToJson();

            var back = new Inventory();
            Assert.That(back.FromJson(json), Is.True);
            Assert.That(back.Owns(Cross) && back.Owns("helmet_pro_rouge"));
            Assert.That(back.Worn(ShopSlot.Wing), Is.EqualTo(Cross));
            Assert.That(back.Worn(ShopSlot.Helmet), Is.EqualTo("helmet_pro_rouge"));
            Assert.That(ShopCatalog.EquippedWing(back).Model, Is.EqualTo("Cross 5"));
        }

        [Test]
        public void OldSave_WithoutShop_GetsStarterGear()
        {
            var old = new Inventory();
            Assert.That(old.FromJson("{\"version\":1,\"mode\":0,\"items\":{},\"gear\":{\"boots\":true},\"coins\":12,\"flags\":{}}"), Is.True);
            Assert.That(old.Coins, Is.EqualTo(12));
            Assert.That(old.Owns("shoes_hike_brun"), Is.True, "l'ancien matériel est gardé (article)");
            Assert.That(old.Owns(ShopCatalog.DefaultWing) && old.Owns("jacket_std_bleu"), Is.True, "la boutique donne le matériel de départ");
            Assert.That(old.Worn(ShopSlot.Wing), Is.EqualTo(ShopCatalog.DefaultWing));
        }

        [Test]
        public void EquippedWing_UnknownKeyFallsBackToBios()
        {
            var inv = new Inventory();
            inv.WornItems["wing"] = "wing_inconnue";
            Assert.That(ShopCatalog.EquippedWing(inv).Model, Is.EqualTo("Bio"));
            Assert.That(ShopCatalog.EquippedWing(null).Model, Is.EqualTo("Bio"), "sans inventaire : la Bios");
        }

        [Test]
        public void Level_FollowsTheWingOwned()
        {
            var inv = new Inventory();
            Assert.That(ShopCatalog.Level(inv), Is.EqualTo(0), "débutant");
            inv.Coins = 1000;
            inv.Buy(Ecole);
            Assert.That(ShopCatalog.Level(inv), Is.EqualTo(1));
            inv.Buy(Cross);
            Assert.That(ShopCatalog.Level(inv), Is.EqualTo(2));
            inv.Buy(Mini);
            Assert.That(ShopCatalog.Level(inv), Is.EqualTo(3));
        }

        [Test]
        public void Catalog_IsConsistent()
        {
            foreach (var a in ShopCatalog.All)
            {
                // Une voile : son coloris est celui de l'achat (un exemplaire). Vêtements : un article par coloris de la palette.
                // Accessoires : un seul coloris.
                if (a.IsWing) Assert.That(a.Colors.Length, Is.EqualTo(1), a.Id);
                else if (a.Garment != null) Assert.That(a.Colors.Length, Is.EqualTo(1), a.Id);
                Assert.That(a.Colors.All(c => c.X >= 0 && c.X <= 1 && c.Y >= 0 && c.Y <= 1 && c.Z >= 0 && c.Z <= 1), Is.True, a.Id);
                if (a.IsWing)
                    Assert.That(a.Model, Is.Not.Null, $"{a.Id} : voile connue");
                if (a.Price == 0 && !a.Secret)   // v26 : le coloris secret arc-en-ciel vaut 0 mais ne se vend pas
                    Assert.That(ShopCatalog.DefaultOf(a.Slot), Is.EqualTo(a.Id), $"{a.Id} gratuit : c'est le matériel de départ");
            }
            // Prix croissants dans la gamme de voiles (un exemplaire par modèle).
            int e = ShopCatalog.Get(Ecole).Price, c = ShopCatalog.Get(Cross).Price, m = ShopCatalog.Get(Mini).Price;
            Assert.That(e, Is.LessThan(c));
            Assert.That(c, Is.LessThan(m));
            // Tous les emplacements ont un article de départ, possédé, gratuit.
            foreach (var s in ShopCatalog.WornSlots)
                Assert.That(ShopCatalog.Get(ShopCatalog.DefaultOf(s)).Price, Is.EqualTo(0));
            Assert.That(ShopCatalog.All.Count(a => a.IsWing), Is.EqualTo(WingRange.Models.Sum(m => m.Colours.Length) * WingRange.Sizes.Length));
        }
    }
}
