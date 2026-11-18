using System.Linq;
using NUnit.Framework;

// Équipement choisi dans le menu (GearLoadout) : on ne porte que ce qu'on possède (coloris par coloris), une voile ne
// change qu'à pied voile rangée, la sellette légère allège le sac seulement si elle est portée, et tout cela survit à la
// sauvegarde.
namespace ChMickair.Sim.Tests
{
    [Category("Equipement")]
    public class GearLoadoutTests
    {
        static Inventory Owning(params string[] articles)
        {
            var inv = new Inventory { Coins = 500 };
            foreach (var a in articles) inv.Articles.Add(a);
            return inv;
        }

        [Test]
        public void OwnedOf_ListsOnlyPossessedArticlesOfTheSlot_InCatalogOrder()
        {
            var inv = Owning("wing_niko_ecole_m_origine", "wing_nanard_mini_m_origine");
            var wings = GearLoadout.OwnedOf(inv, ShopSlot.Wing);
            CollectionAssert.AreEqual(new[] { "wing_niko_bio_s_origine", "wing_niko_ecole_m_origine", "wing_nanard_mini_m_origine" }, wings);
            CollectionAssert.AreEqual(new[] { "jacket_std_bleu" }, GearLoadout.OwnedOf(inv, ShopSlot.Jacket));
        }

        [Test]
        public void Equip_NotOwned_IsRefusedAndChangesNothing()
        {
            var inv = new Inventory();
            Assert.That(GearLoadout.Equip(inv, "jacket_pro_bleu", true), Is.EqualTo(EquipResult.NotOwned));
            Assert.That(inv.Worn(ShopSlot.Jacket), Is.EqualTo("jacket_std_bleu"));
            Assert.That(GearLoadout.Equip(inv, "inconnu", true), Is.EqualTo(EquipResult.NotOwned));
        }

        [Test]
        public void Equip_OwnedClothing_IsWornAtOnce()
        {
            var inv = Owning("helmet_pro_bleu");
            Assert.That(GearLoadout.Equip(inv, "helmet_pro_bleu", false), Is.EqualTo(EquipResult.Ok));
            Assert.That(inv.Worn(ShopSlot.Helmet), Is.EqualTo("helmet_pro_bleu"));
        }

        [Test]
        public void Equip_WingRefusedUnlessWalkingWithCanopyPacked()
        {
            var inv = Owning("wing_niko_ecole_m_origine");
            Assert.That(GearLoadout.Equip(inv, "wing_niko_ecole_m_origine", false), Is.EqualTo(EquipResult.WingNotPacked));
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo("wing_niko_bio_s_origine"), "la voile reste la même");
            Assert.That(GearLoadout.Equip(inv, "wing_niko_ecole_m_origine", true), Is.EqualTo(EquipResult.Ok));
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo("wing_niko_ecole_m_origine"));
            Assert.That(ShopCatalog.EquippedWing(inv).Model, Is.EqualTo("École 2"));
        }

        [Test]
        public void Harness_IsAnArticle_WornOnlyWhenOwned_AndLightensThePack()
        {
            var inv = new Inventory { Mode = InventoryMode.Backpack, Coins = 200 };
            float baseKg = inv.PackKg();
            Assert.That(GearLoadout.Equip(inv, "harness_light_gris", true), Is.EqualTo(EquipResult.NotOwned));
            inv.Buy("harness_light_gris");
            Assert.That(GearLoadout.Equip(inv, "harness_light_gris", true), Is.EqualTo(EquipResult.Ok));
            float expected = baseKg - ShopCatalog.WeightOf("harness_std_gris") + ShopCatalog.WeightOf("harness_light_gris");
            Assert.That(inv.PackKg(), Is.EqualTo(expected).Within(1e-4f), "sellette légère portée : le sac pèse la sellette légère");
            Assert.That(inv.PackKg(), Is.LessThan(baseKg - 1f), "sellette légère : plus d'un kilo de moins que la sellette de départ");
            GearLoadout.Equip(inv, "harness_std_gris", true);
            Assert.That(inv.PackKg(), Is.EqualTo(baseKg).Within(1e-4f), "rangée : retour à la sellette de départ");
        }

        [Test]
        public void Accessories_AreActiveWhenOwned_AndCountTheirWeight()
        {
            var inv = new Inventory { Coins = 100 };
            Assert.That(GearLoadout.OwnedAccessories(inv), Is.Empty);
            float baseKg = inv.PackKg();
            inv.Buy("acc_anemo");
            inv.Buy("acc_flask");
            CollectionAssert.AreEqual(new[] { "acc_anemo", "acc_flask" }, GearLoadout.OwnedAccessories(inv));
            Assert.That(inv.HasAccessory("acc_anemo"), Is.True);
            Assert.That(inv.PackKg(), Is.EqualTo(baseKg + ShopCatalog.WeightOf("acc_anemo") + ShopCatalog.WeightOf("acc_flask")).Within(1e-4f));
            Assert.That(GearLoadout.Equip(inv, "acc_anemo", true), Is.EqualTo(EquipResult.Ok), "un accessoire est actif sans être équipé");
        }

        [Test]
        public void Choices_SurviveSaveAndLoad()
        {
            var inv = Owning("wing_piej_cross_m_origine", "jacket_pro_vert", "harness_light_gris");
            GearLoadout.Equip(inv, "jacket_pro_vert", true);
            GearLoadout.Equip(inv, "harness_light_gris", true);

            var back = new Inventory();
            Assert.That(back.FromJson(inv.ToJson()), Is.True);
            Assert.That(back.Worn(ShopSlot.Jacket), Is.EqualTo("jacket_pro_vert"));
            Assert.That(back.Worn(ShopSlot.Harness), Is.EqualTo("harness_light_gris"));
        }

        [Test]
        public void OldSave_WithLightHarnessGear_BecomesWornArticle()
        {
            var old = new Inventory();
            Assert.That(old.FromJson("{\"version\":1,\"mode\":0,\"items\":{},\"gear\":{\"light_harness\":true,\"boots\":true},\"coins\":0,\"flags\":{}}"), Is.True);
            Assert.That(old.HasGear("light_harness") || old.HasGear("boots"), Is.False, "le matériel d'avant devient des articles");
            Assert.That(old.Owns("harness_light_gris") && old.Worn(ShopSlot.Harness) == "harness_light_gris", Is.True, "sellette légère portée");
            Assert.That(old.Owns("shoes_hike_brun") && old.Worn(ShopSlot.Shoes) == "shoes_hike_brun", Is.True, "chaussures de marche équipées");
        }
    }
}
