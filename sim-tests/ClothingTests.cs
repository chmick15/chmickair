using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// Vêtements par modèle et par coloris (ClothingRange, ShopCatalog, Outfit) : plusieurs modèles par emplacement, chacun
// avec une forme portée propre ; possession coloris par coloris ; l'équipement ne liste que les coloris possédés ; un essai
// ne change ni l'inventaire ni l'équipement ; S'équiper est le seul moyen de porter ; migration des anciennes sauvegardes.
namespace ChMickair.Sim.Tests
{
    [Category("Vetements")]
    public class ClothingTests
    {
        static ShopSlot[] ClothingSlots => new[]
        {
            ShopSlot.Harness, ShopSlot.Jacket, ShopSlot.Helmet, ShopSlot.Gloves, ShopSlot.Pants, ShopSlot.Shoes, ShopSlot.Softshell,
        };

        [Test]
        public void Catalog_HasSeveralModelsPerCategory_EachWithItsOwnShape()
        {
            var minModels = new Dictionary<ShopSlot, int>
            {
                { ShopSlot.Harness, 4 }, { ShopSlot.Jacket, 5 }, { ShopSlot.Helmet, 2 }, { ShopSlot.Gloves, 3 },
                { ShopSlot.Pants, 5 }, { ShopSlot.Shoes, 4 }, { ShopSlot.Softshell, 4 },
            };
            foreach (var slot in ClothingSlots)
            {
                var models = ClothingRange.Models.Where(m => m.Slot == slot).ToList();
                Assert.That(models.Count, Is.GreaterThanOrEqualTo(minModels[slot]), $"{slot} : modèles");
                Assert.That(models.Select(m => m.Style).Distinct().Count(), Is.EqualTo(models.Count),
                            $"{slot} : chaque modèle a sa forme portée (pas seulement une couleur)");
                Assert.That(models.Select(m => m.Key).Distinct().Count(), Is.EqualTo(models.Count), $"{slot} : clés uniques");
            }
            // Pantalons : standard, randonnée, technique, et (tenues du corps FBX) pantacourt et short.
            CollectionAssert.AreEquivalent(new[] { "pants_std", "pants_rando", "pants_tech", "pants_pantacourt", "pants_short" },
                ClothingRange.Models.Where(m => m.Slot == ShopSlot.Pants).Select(m => m.Key));
            // Veste de marche : coupe-vent, softshell, doudoune, et aucune.
            CollectionAssert.AreEquivalent(new[] { "softshell_none", "softshell_coupevent", "softshell_std", "softshell_doudoune" },
                ClothingRange.Models.Where(m => m.Slot == ShopSlot.Softshell).Select(m => m.Key));
        }

        [Test]
        public void Catalog_EveryClothingModelHasAPlausiblePriceAndWeight()
        {
            foreach (var m in ClothingRange.Models)
            {
                Assert.That(m.WeightKg, Is.InRange(0f, 6f), m.Key);
                Assert.That(m.Price, Is.InRange(0, 100), m.Key);
                Assert.That(m.Colours.Length, Is.InRange(1, 6), m.Key);   // v29 : casque intégral à 6 coloris (vert menthe ajouté)
                Assert.That(m.Colours.Select(c => c.Key).Distinct().Count(), Is.EqualTo(m.Colours.Length), $"{m.Key} : coloris uniques");
            }
            // Les sellettes : la légère est plus légère que la standard, l'airbag plus lourde.
            Assert.That(ShopCatalog.WeightOf("harness_light_gris"), Is.LessThan(ShopCatalog.WeightOf("harness_std_gris")));
            Assert.That(ShopCatalog.WeightOf("harness_airbag_gris"), Is.GreaterThan(ShopCatalog.WeightOf("harness_std_gris")));
            Assert.That(ShopCatalog.Get("softshell_doudoune_gris").Price, Is.GreaterThan(ShopCatalog.Get("softshell_coupevent_gris").Price));
        }

        [Test]
        public void Articles_AreModelByColour_AndTheStarterIsTheOnlyFreeOne()
        {
            var article = ShopCatalog.Get("jacket_alpin_rouge");
            Assert.That(article.ModelKey, Is.EqualTo("jacket_alpin"));
            Assert.That(article.ColourKey, Is.EqualTo("rouge"));
            Assert.That(article.Price, Is.EqualTo(ClothingRange.Find("jacket_alpin").Price), "un coloris coûte le prix du modèle");
            Assert.That(article.Style, Is.EqualTo(ClothingStyle.JacketAlpine));
            Assert.That(ShopCatalog.Get("jacket_std_bleu").Price, Is.EqualTo(0), "le départ est gratuit");
            Assert.That(ShopCatalog.Get("jacket_std_rouge").Price, Is.EqualTo(ShopCatalog.ColourFloorPrice),
                        "un autre coloris d'un modèle gratuit reste payant");
            Assert.That(ShopCatalog.ArticlesOfModel("jacket_alpin").Count, Is.EqualTo(ClothingRange.Find("jacket_alpin").Colours.Length));
        }

        [Test]
        public void Possession_IsPerColour()
        {
            var inv = new Inventory { Coins = 500 };
            inv.Buy("jacket_alpin_bleu");
            Assert.That(inv.Owns("jacket_alpin_bleu"), Is.True);
            Assert.That(inv.Owns("jacket_alpin_rouge"), Is.False, "un autre coloris n'est pas possédé");
            Assert.That(inv.OwnsModel("jacket_alpin"), Is.True);
            Assert.That(inv.OwnsModel("jacket_pro"), Is.False);
        }

        [Test]
        public void Equipment_ListsOnlyTheOwnedColours_InPaletteOrder()
        {
            var inv = new Inventory { Coins = 500 };
            Assert.That(GearLoadout.OwnedOf(inv, ShopSlot.Jacket), Is.EqualTo(new[] { "jacket_std_bleu" }), "le départ seulement");
            inv.Buy("jacket_alpin_vert");
            inv.Buy("jacket_alpin_bleu");
            CollectionAssert.AreEqual(new[] { "jacket_std_bleu", "jacket_alpin_bleu", "jacket_alpin_vert" }, GearLoadout.OwnedOf(inv, ShopSlot.Jacket),
                                      "seuls les coloris possédés, dans l'ordre du catalogue");
        }

        [Test]
        public void Trial_ShowsTheArticleWithoutChangingInventoryOrEquipment()
        {
            var inv = new Inventory { Coins = 500 };
            inv.Buy("harness_airbag_orange");
            var before = inv.ToJson();

            var tried = Outfit.Trial(inv, "harness_airbag_orange");
            Assert.That(tried.Of(ShopSlot.Harness), Is.EqualTo("harness_airbag_orange"), "l'essai porte l'article");
            Assert.That(tried.Styles.Harness, Is.EqualTo(ClothingStyle.HarnessAirbag), "et sa forme");
            Assert.That(inv.Worn(ShopSlot.Harness), Is.EqualTo("harness_std_gris"), "l'équipement réel ne change pas");
            Assert.That(inv.ToJson(), Is.EqualTo(before), "l'inventaire ne change pas");

            // Un essai d'un article non possédé est possible (on le regarde avant d'acheter) : rien ne change non plus.
            var unowned = Outfit.Trial(inv, "helmet_pro_jaune");
            Assert.That(unowned.Of(ShopSlot.Helmet), Is.EqualTo("helmet_pro_jaune"));
            Assert.That(inv.Owns("helmet_pro_jaune"), Is.False);
            Assert.That(inv.ToJson(), Is.EqualTo(before));
        }

        [Test]
        public void Selecting_DoesNotEquip_OnlyEquipDoes()
        {
            var inv = new Inventory { Coins = 500 };
            inv.Buy("gloves_cuir_marron");
            Outfit.Trial(inv, "gloves_cuir_marron");   // sélection : aucun effet sur le porté
            Assert.That(inv.Worn(ShopSlot.Gloves), Is.EqualTo("gloves_std_noir"));
            Assert.That(GearLoadout.Equip(inv, "gloves_cuir_marron", true), Is.EqualTo(EquipResult.Ok), "S'équiper : explicite");
            Assert.That(inv.Worn(ShopSlot.Gloves), Is.EqualTo("gloves_cuir_marron"));
            Assert.That(GearLoadout.Equip(inv, "gloves_cuir_gris", true), Is.EqualTo(EquipResult.NotOwned), "un coloris non acheté ne se porte pas");
        }

        [Test]
        public void Outfit_Worn_FollowsTheInventory_AndStylesMatchTheModels()
        {
            var inv = new Inventory { Coins = 500 };
            inv.Buy("shoes_hike_orange");
            inv.Equip("shoes_hike_orange");
            inv.Buy("softshell_doudoune_nuit");
            inv.Equip("softshell_doudoune_nuit");
            var worn = Outfit.Worn(inv);
            Assert.That(worn.Of(ShopSlot.Shoes), Is.EqualTo("shoes_hike_orange"));
            var styles = worn.Styles;
            Assert.That(styles.Shoes, Is.EqualTo(ClothingStyle.ShoesHike));
            Assert.That(styles.Softshell, Is.EqualTo(ClothingStyle.SoftDown));
            Assert.That(styles.Harness, Is.EqualTo(ClothingStyle.HarnessStd), "les emplacements non changés gardent leur forme");
            Assert.That(new OutfitStyles(ClothingStyle.HarnessStd, ClothingStyle.JacketStd, ClothingStyle.HelmetBowl, ClothingStyle.GlovesFine,
                                         ClothingStyle.PantsStd, ClothingStyle.ShoesHigh, ClothingStyle.SoftNone), Is.EqualTo(OutfitStyles.Starter));
        }

        [Test]
        public void Migration_OldSave_KeepsEveryOwnedModelWithItsColourAndWornColour()
        {
            // Sauvegarde d'avant la version 3 : identifiants par modèle, coloris choisi à part (libre à l'époque).
            string json = "{\"version\":2,\"mode\":0,\"items\":{},\"gear\":{},\"coins\":5,\"flags\":{}," +
                          "\"articles\":{\"jacket_std\":true,\"jacket_alpin\":true,\"helmet_pro\":true,\"harness_light\":true,\"wing_niko_bio_s_origine\":true}," +
                          "\"colors\":{\"jacket_alpin\":2,\"helmet_pro\":3}," +
                          "\"worn\":{\"jacket\":\"jacket_alpin\",\"helmet\":\"helmet_pro\",\"harness\":\"harness_light\"}}";
            var inv = new Inventory();
            Assert.That(inv.FromJson(json), Is.True);
            // Le coloris était libre : tous les coloris du modèle sont gardés.
            foreach (var id in ShopCatalog.ArticlesOfModel("jacket_alpin"))
                Assert.That(inv.Owns(id), Is.True, id);
            Assert.That(inv.Owns("helmet_pro_bleu") && inv.Owns("helmet_pro_jaune"), Is.True);
            Assert.That(inv.Owns("harness_light_bleu"), Is.True);
            // Porté au coloris choisi (même indice dans la palette) : veste alpine vert (indice 2), casque intégral bleu (indice 3).
            Assert.That(inv.Worn(ShopSlot.Jacket), Is.EqualTo("jacket_alpin_vert"));
            Assert.That(inv.Worn(ShopSlot.Helmet), Is.EqualTo("helmet_pro_bleu"));
            Assert.That(inv.Worn(ShopSlot.Harness), Is.EqualTo("harness_light_gris"), "sans coloris noté : le premier");
            Assert.That(inv.Owns(ShopCatalog.DefaultWing) && inv.Owns("jacket_std_bleu"), Is.True, "le départ reste possédé");
            Assert.That(inv.Coins, Is.EqualTo(5));
        }

        [Test]
        public void Version3Save_RoundTripsOwnedColoursAndWorn()
        {
            var inv = new Inventory { Coins = 300 };
            inv.Buy("jacket_pro_noir");
            inv.Equip("jacket_pro_noir");
            var back = new Inventory();
            Assert.That(back.FromJson(inv.ToJson()), Is.True);
            Assert.That(back.Owns("jacket_pro_noir") && !back.Owns("jacket_pro_bleu"), Is.True);
            Assert.That(back.Worn(ShopSlot.Jacket), Is.EqualTo("jacket_pro_noir"));
            Assert.That(inv.ToJson().Contains("\"version\":3"), Is.True);
        }

        [Test]
        public void Advice_PicksAnOwnedColourOfTheModel()
        {
            var inv = new Inventory { Coins = 300 };
            inv.Buy("softshell_std_nuit");
            var adv = GearAdvice.For(inv, 5f, 1500f);   // froid : doit proposer la veste de marche possédée
            Assert.That(adv.Softshell, Is.EqualTo("softshell_std_nuit"));
        }
    }
}
