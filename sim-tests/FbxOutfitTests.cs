using System.Linq;
using NUnit.Framework;

// Agent 3/3 du pilote FBX (2026-12-15) : tenue de Jimena Julez (débloquée par le code « kim_possible » seul) et accessoires de la boutique
// (casquettes, bonnets, tours de cou). Logique pure : aucune référence au moteur.
namespace ChMickair.Sim.Tests
{
    [Category("PiloteFbx")]
    public class FbxOutfitTests
    {
        static Inventory Fresh() => new Inventory();
        static Inventory Unlocked() { var inv = new Inventory(); SecretCodes.Redeem(inv, "kim_possible"); return inv; }

        // ------------------------------------------------------------------ Jimena : verrouillée sans le code

        [Test]
        public void Jimena_option_is_hidden_and_the_outfit_refused_without_the_code()
        {
            var inv = Fresh();
            Assert.That(SpecialPilot.OptionVisible(inv), Is.False, "pas d'option avant le code");
            Assert.That(SpecialPilot.Choose(inv, true), Is.False, "choix refusé sans le code");
            Assert.That(SpecialPilot.Active(inv), Is.False);
            var worn = Outfit.Worn(inv).Styles;
            Assert.That(SpecialPilot.StylesFor(inv, worn), Is.EqualTo(worn), "la tenue réelle est inchangée sans le code");
        }

        [Test]
        public void Jimena_flag_written_by_hand_does_not_unlock_the_outfit()
        {
            var inv = Fresh();
            inv.Flags[SpecialPilot.ChoiceFlag] = SpecialPilot.Jimena;   // sauvegarde bricolée : le choix sans le déblocage ne vaut rien
            Assert.That(SpecialPilot.Active(inv), Is.False);
            Assert.That(SpecialPilot.OptionVisible(inv), Is.False);
        }

        // ------------------------------------------------------------------ Jimena : disponible avec le code, gratuite

        [Test]
        public void Jimena_is_selectable_after_the_code_for_free_and_wears_her_own_outfit()
        {
            var inv = Unlocked();
            int coins = inv.Coins;
            Assert.That(SpecialPilot.OptionVisible(inv), Is.True);
            Assert.That(SpecialPilot.Choose(inv, true), Is.True);
            Assert.That(inv.Coins, Is.EqualTo(coins), "sans coût");
            var worn = Outfit.Worn(inv).Styles;
            var s = SpecialPilot.StylesFor(inv, worn);
            Assert.That(s.Jacket, Is.EqualTo(ClothingStyle.JacketPull), "haut à col roulé, manches longues");
            Assert.That(s.Pants, Is.EqualTo(ClothingStyle.PantsCargo), "pantalon cargo");
            Assert.That(s.Shoes, Is.EqualTo(ClothingStyle.ShoesLow), "baskets basses");
            Assert.That(s.Gloves, Is.EqualTo(ClothingStyle.GlovesFine));
            Assert.That(s.Softshell, Is.EqualTo(ClothingStyle.SoftNone));
            Assert.That(s.Headwear, Is.EqualTo(ClothingStyle.HeadNone));
            Assert.That(s.Neck, Is.EqualTo(ClothingStyle.NeckNone), "le col roulé couvre le cou");
            Assert.That(s.Harness, Is.EqualTo(worn.Harness), "la sellette reste celle de la sauvegarde");
            Assert.That(s.Helmet, Is.EqualTo(worn.Helmet), "le casque reste celui de la sauvegarde");
            // Retour au pilote normal : la tenue réelle revient telle quelle.
            SpecialPilot.Choose(inv, false);
            Assert.That(SpecialPilot.StylesFor(inv, worn), Is.EqualTo(worn));
        }

        [Test]
        public void Jimena_outfit_colours_are_black_top_khaki_pants_dark_shoes_red_hair()
        {
            Assert.That(SpecialPilot.TopColour.X, Is.LessThan(0.15f));
            Assert.That(SpecialPilot.GlovesColour.X, Is.LessThan(0.15f));
            Assert.That(SpecialPilot.ShoesColour.X, Is.LessThan(0.15f));
            Assert.That(SpecialPilot.PantsColour.X, Is.GreaterThan(SpecialPilot.PantsColour.Z), "kaki / beige : plus de rouge que de bleu");
            Assert.That(SpecialPilot.HairColour.X, Is.GreaterThan(SpecialPilot.HairColour.Y * 2f), "roux : le rouge domine");
        }

        // ------------------------------------------------------------------ Jimena : persistance, ancienne sauvegarde

        [Test]
        public void Jimena_outfit_persists_through_a_save()
        {
            var inv = Unlocked();
            SpecialPilot.Choose(inv, true);
            var copy = new Inventory();
            copy.FromDict(inv.ToDict());
            Assert.That(SpecialPilot.OptionVisible(copy), Is.True);
            Assert.That(SpecialPilot.StylesFor(copy, Outfit.Worn(copy).Styles).Jacket, Is.EqualTo(ClothingStyle.JacketPull));
        }

        [Test]
        public void Old_save_with_the_legacy_nell_value_is_still_recognised()
        {
            var inv = Fresh();
            inv.Flags[SpecialPilot.UnlockFlag] = true;
            inv.Flags[SpecialPilot.ChoiceFlag] = SpecialPilot.LegacyNellValue;   // « nell_varga » : valeur d'avant le renommage
            var copy = new Inventory();
            copy.FromDict(inv.ToDict());
            Assert.That(SpecialPilot.Active(copy), Is.True);
            Assert.That(SpecialPilot.StylesFor(copy, Outfit.Worn(copy).Styles).Jacket, Is.EqualTo(ClothingStyle.JacketPull));
        }

        // ------------------------------------------------------------------ boutique : casquettes, bonnets, tours de cou

        [Test]
        public void Headwear_and_neck_start_empty_and_weigh_nothing()
        {
            var inv = Fresh();
            Assert.That(inv.Worn(ShopSlot.Headwear), Is.EqualTo(ShopCatalog.DefaultHeadwear));
            Assert.That(inv.Worn(ShopSlot.Neck), Is.EqualTo(ShopCatalog.DefaultNeck));
            Assert.That(ShopCatalog.WeightOf(ShopCatalog.DefaultHeadwear), Is.EqualTo(0f));
            Assert.That(ShopCatalog.WeightOf(ShopCatalog.DefaultNeck), Is.EqualTo(0f));
            Assert.That(Outfit.Worn(inv).Styles.Headwear, Is.EqualTo(ClothingStyle.HeadNone));
            Assert.That(Outfit.Worn(inv).Styles.Neck, Is.EqualTo(ClothingStyle.NeckNone));
            Assert.That(OutfitStyles.Starter, Is.EqualTo(Outfit.Worn(inv).Styles), "le départ ne change pas");
            CollectionAssert.Contains(ShopCatalog.WornSlots, ShopSlot.Headwear);
            CollectionAssert.Contains(ShopCatalog.WornSlots, ShopSlot.Neck);
        }

        [Test]
        public void Catalogue_has_caps_beanies_and_neck_gaiters_in_six_colours()
        {
            var head = ClothingRange.Models.Where(m => m.Slot == ShopSlot.Headwear && m.Key != "headwear_none").ToList();
            var neck = ClothingRange.Models.Where(m => m.Slot == ShopSlot.Neck && m.Key != "neck_none").ToList();
            CollectionAssert.AreEquivalent(new[] { "cap_std", "beanie_std", "beanie_pompon" }, head.Select(m => m.Key));
            CollectionAssert.AreEquivalent(new[] { "neck_gaiter", "neck_fleece" }, neck.Select(m => m.Key));
            foreach (var m in head.Concat(neck))
            {
                Assert.That(m.Colours.Length, Is.EqualTo(6), m.Key + " : six coloris");
                Assert.That(m.Price, Is.InRange(1, 30), m.Key + " : prix modeste (accessoires de confort)");
                Assert.That(m.WeightKg, Is.InRange(0.01f, 0.2f), m.Key);
            }
            Assert.That(head.Select(m => m.Style).Distinct().Count(), Is.EqualTo(3), "chaque modèle a sa forme");
            Assert.That(neck.Select(m => m.Style).Distinct().Count(), Is.EqualTo(2));
            Assert.That(ShopCatalog.Get("neck_fleece_noir").Price, Is.GreaterThan(ShopCatalog.Get("neck_gaiter_noir").Price), "la polaire coûte plus que le tube fin");
            Assert.That(GearLevels.LevelOf(ShopCatalog.Get("neck_fleece_noir")), Is.EqualTo(GearLevel.Intermediate));
        }

        [Test]
        public void Headwear_can_be_bought_equipped_and_shows_in_the_styles()
        {
            var inv = Fresh();
            inv.Coins = 100;
            Assert.That(inv.Buy("cap_std_rouge"), Is.EqualTo(Inventory.BuyResult.Ok));
            Assert.That(inv.Buy("neck_gaiter_bleu"), Is.EqualTo(Inventory.BuyResult.Ok));
            Assert.That(inv.Equip("cap_std_rouge"), Is.True);
            Assert.That(inv.Equip("neck_gaiter_bleu"), Is.True);
            var s = Outfit.Worn(inv).Styles;
            Assert.That(s.Headwear, Is.EqualTo(ClothingStyle.HeadCap));
            Assert.That(s.Neck, Is.EqualTo(ClothingStyle.NeckGaiter));
            Assert.That(GearLoadout.FlightMass(inv), Is.GreaterThan(GearLoadout.FlightMass(Fresh())), "le poids porté compte");
            // Essayer ne change rien.
            var other = Fresh();
            var trial = Outfit.Trial(other, "beanie_pompon_noir");
            Assert.That(trial.Styles.Headwear, Is.EqualTo(ClothingStyle.HeadPompon));
            Assert.That(other.Worn(ShopSlot.Headwear), Is.EqualTo(ShopCatalog.DefaultHeadwear));
            // Sauvegarde.
            var copy = new Inventory();
            copy.FromDict(inv.ToDict());
            Assert.That(copy.Worn(ShopSlot.Headwear), Is.EqualTo("cap_std_rouge"));
            Assert.That(copy.Worn(ShopSlot.Neck), Is.EqualTo("neck_gaiter_bleu"));
        }

        [Test]
        public void Headwear_and_neck_have_three_language_texts()
        {
            var csv = System.IO.File.ReadAllLines(System.IO.Path.GetFullPath(System.IO.Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv")));
            var keys = csv.Select(l => l.Split(',')[0]).ToHashSet();
            foreach (var m in ClothingRange.Models.Where(m => m.Slot == ShopSlot.Headwear || m.Slot == ShopSlot.Neck))
            {
                CollectionAssert.Contains(keys, m.NameKey);
                CollectionAssert.Contains(keys, m.DescKey);
                foreach (var c in m.Colours) CollectionAssert.Contains(keys, "SHOP_CCOL_" + c.Key.ToUpperInvariant());
            }
        }
    }
}
