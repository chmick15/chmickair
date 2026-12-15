using System.Linq;
using NUnit.Framework;

// v30 : personnage spécial (Jimena Julez) et sa voile Rufus. Code « kim_possible », déblocage une seule fois, choix sauvegardé,
// voile hors gamme (ni boutique, ni achat, ni vente), équipement forcé pour le personnage, fiche de vol EN-B. Logique pure.
namespace ChMickair.Sim.Tests
{
    public class V30SpecialTests
    {
        static Inventory Fresh() => new Inventory();

        // ------------------------------------------------------------------ code et déblocage

        [Test]
        public void Code_unlocks_once_and_grants_the_wing()
        {
            var inv = Fresh();
            Assert.That(SecretCodes.Redeem(inv, "kim_possible"), Is.EqualTo(SecretCodeResult.Character));
            Assert.That(SpecialPilot.Unlocked(inv), Is.True);
            Assert.That(inv.Owns(SpecialPilot.WingArticle), Is.True, "la voile Rufus est possédée après le code");
            Assert.That(SecretCodes.Redeem(inv, "kim_possible"), Is.EqualTo(SecretCodeResult.CodeUsed), "une seule fois");
        }

        [Test]
        public void Code_is_accepted_with_case_accents_spaces_or_underscore()
        {
            foreach (var text in new[] { "Kim_Possible", "  KIM_POSSIBLE ", "kim possible", "Kim Possible" })
            {
                var inv = Fresh();
                Assert.That(SecretCodes.Redeem(inv, text), Is.EqualTo(SecretCodeResult.Character), text);
            }
        }

        [Test]
        public void Wrong_code_does_not_unlock()
        {
            var inv = Fresh();
            Assert.That(SecretCodes.Redeem(inv, "kim"), Is.EqualTo(SecretCodeResult.Unknown));
            Assert.That(SecretCodes.Redeem(inv, "kimpossible"), Is.EqualTo(SecretCodeResult.Unknown));
            Assert.That(SpecialPilot.Unlocked(inv), Is.False);
        }

        [Test]
        public void Other_codes_keep_working()
        {
            var inv = Fresh();
            Assert.That(SecretCodes.Redeem(inv, "parapente"), Is.EqualTo(SecretCodeResult.Coins));
            Assert.That(SecretCodes.Redeem(inv, "arcoiris"), Is.EqualTo(SecretCodeResult.Rainbow));
            Assert.That(SecretCodes.Redeem(inv, "bicicleta"), Is.EqualTo(SecretCodeResult.Bicycle));
        }

        // ------------------------------------------------------------------ choix du personnage

        [Test]
        public void Choice_is_refused_before_the_code()
        {
            var inv = Fresh();
            Assert.That(SpecialPilot.Choose(inv, true), Is.False);
            Assert.That(SpecialPilot.Active(inv), Is.False);
        }

        [Test]
        public void Choosing_the_character_equips_the_rufus_and_back_restores_the_normal_wing()
        {
            var inv = Fresh();
            SecretCodes.Redeem(inv, "kim_possible");
            string normalWing = inv.Worn(ShopSlot.Wing);

            Assert.That(SpecialPilot.Choose(inv, true), Is.True);
            Assert.That(SpecialPilot.Active(inv), Is.True);
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo(SpecialPilot.WingArticle));
            Assert.That(ShopCatalog.EquippedWing(inv).Model, Is.EqualTo("Rufus"));
            Assert.That(ShopCatalog.SimulatedWing(inv).Model, Is.EqualTo("Rufus"), "la simulation vole la voile Rufus");

            Assert.That(SpecialPilot.Choose(inv, false), Is.True);
            Assert.That(SpecialPilot.Active(inv), Is.False);
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo(normalWing), "retour au pilote normal : sa voile revient");
        }

        [Test]
        public void Special_pilot_cannot_switch_wing()
        {
            var inv = Fresh();
            SecretCodes.Redeem(inv, "kim_possible");
            SpecialPilot.Choose(inv, true);
            var other = ShopCatalog.DefaultWing;
            inv.GrantArticle("wing_piej_randa_m_azur");
            Assert.That(inv.Equip("wing_piej_randa_m_azur"), Is.False);
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo(SpecialPilot.WingArticle));
            Assert.That(other, Is.Not.EqualTo(SpecialPilot.WingArticle));
        }

        [Test]
        public void Choice_survives_a_save_round_trip()
        {
            var inv = Fresh();
            SecretCodes.Redeem(inv, "kim_possible");
            SpecialPilot.Choose(inv, true);
            var copy = new Inventory();
            copy.FromDict(inv.ToDict());
            Assert.That(SpecialPilot.Unlocked(copy), Is.True);
            Assert.That(SpecialPilot.Active(copy), Is.True);
            Assert.That(copy.Worn(ShopSlot.Wing), Is.EqualTo(SpecialPilot.WingArticle));
            Assert.That(copy.Owns(SpecialPilot.WingArticle), Is.True);
        }

        // ------------------------------------------------------------------ voile hors gamme

        [Test]
        public void Rufus_is_not_in_the_shop_or_the_wing_range()
        {
            Assert.That(ShopCatalog.All.Any(a => a.Id == SpecialPilot.WingArticle), Is.False);
            Assert.That(WingRange.Models.Any(m => m.Key == SpecialPilot.Model.Key), Is.False);
            Assert.That(ShopCatalog.Exists(SpecialPilot.WingArticle), Is.True, "indexée pour l'équipement");
        }

        [Test]
        public void Rufus_cannot_be_bought_nor_sold()
        {
            var inv = Fresh();
            Assert.That(inv.Buy(SpecialPilot.WingArticle), Is.EqualTo(Inventory.BuyResult.Secret));
            SecretCodes.Redeem(inv, "kim_possible");
            SpecialPilot.Choose(inv, false);
            Assert.That(inv.SellValue(SpecialPilot.WingArticle), Is.EqualTo(0));
            Assert.That(inv.Sell(SpecialPilot.WingArticle), Is.Not.EqualTo(Inventory.SellResult.Ok));
            Assert.That(inv.Owns(SpecialPilot.WingArticle), Is.True);
        }

        [Test]
        public void Rufus_is_a_single_pink_and_beige_colour_with_the_mole_pattern()
        {
            var c = SpecialPilot.Colour;
            Assert.That(c.Pattern, Is.EqualTo(WingPattern.Mole));
            Assert.That(c.Secret, Is.True);
            Assert.That(SpecialPilot.Model.Colours.Length, Is.EqualTo(1));
            Assert.That(c.Main.X, Is.GreaterThan(c.Main.Y), "rose-beige : rouge plus fort que le vert");
        }

        [Test]
        public void Rufus_flight_sheet_is_an_easy_en_b_wing()
        {
            var spec = SpecialPilot.RufusSpec();
            Assert.That(spec.Certification, Is.EqualTo("EN-B"));
            Assert.That(spec.AlphaStall, Is.GreaterThanOrEqualTo(0.30f), "décrochage doux");
            Assert.That(spec.AngularDamping, Is.GreaterThanOrEqualTo(1.5f), "stable en roulis");
            Assert.That(spec.TargetTopKmh, Is.LessThanOrEqualTo(50f), "vitesse modérée");
            Assert.That(spec.TargetMinSink, Is.InRange(1.0f, 1.3f));
            Assert.That(spec.TargetGlide, Is.InRange(7f, 9.5f));
            Assert.That(spec.CanopyMass, Is.GreaterThan(0f));
        }

        [Test]
        [Category("GammeBanc")]
        public void Rufus_FicheMedieeParLeBanc()     // même banc que les autres voiles (WingModelBenchTests), PTV 85 kg, 1 000 m
        {
            var spec = SpecialPilot.RufusSpec();
            var trim = FlightBench.Steady(spec, 0, 0, 0);
            var top = FlightBench.Steady(spec, 0, 0, 1);
            TestContext.WriteLine($"rufus : trim {trim.Kmh:F1} (fiche {spec.TargetTrimKmh}), accéléré {top.Kmh:F1} (fiche {spec.TargetTopKmh}), " +
                                  $"finesse {trim.Glide:F2} (fiche {spec.TargetGlide}), chute {trim.Sink:F2} (fiche {spec.TargetMinSink})");
            Assert.That(trim.Kmh, Is.InRange(spec.TargetTrimKmh - 2.5f, spec.TargetTrimKmh + 2.5f), "vitesse bras hauts");
            Assert.That(top.Kmh, Is.InRange(spec.TargetTopKmh - 3f, spec.TargetTopKmh + 3f), "accéléré");
            Assert.That(trim.Glide, Is.InRange(spec.TargetGlide - 1f, spec.TargetGlide + 1f), "finesse");
            Assert.That(trim.Sink, Is.InRange(spec.TargetMinSink - 0.3f, spec.TargetMinSink + 0.3f), "chute mini");
        }

        [Test]
        [Category("GammeBanc")]
        public void Rufus_VirageStabiliseSansSpirale()     // frein 30 % : virage tenu, chute normale
        {
            var t = FlightBench.Turn(SpecialPilot.RufusSpec(), 0.3f);
            TestContext.WriteLine($"rufus virage 30 % : {t}");
            Assert.That(t.Period, Is.LessThan(60f), "le virage se referme");
            Assert.That(t.Sink, Is.LessThan(3.0f), "chute de spirale");
        }

        [Test]
        public void Rufus_article_is_free_and_worn_by_the_character_only()
        {
            Assert.That(SpecialPilot.Article.Price, Is.EqualTo(0));
            Assert.That(SpecialPilot.Article.IsWing, Is.True);
            Assert.That(SpecialPilot.Article.Secret, Is.True);
            Assert.That(ShopCatalog.Get(SpecialPilot.WingArticle).WingSize, Is.EqualTo("M"));
        }
    }
}
