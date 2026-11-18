using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// Choix de la taille de voile et PTV (v18, lot C) : la taille conseillée au pilote (WingFit), la taille qui corrige un
// article hors PTV, le vent récent du conseil de voile (Anemometer.HasRecent) et le dessin « origine » propre à chaque
// modèle. Les textes (PTV, sac) sont dans Game ; ici, la logique qu'ils affichent.
namespace ChMickair.Sim.Tests
{
    [Category("Equipement")]
    public class GearFitTests
    {
        // Pilote nu 75 kg, matériel de départ (sellette standard, veste, casque, gants, pantalon, chaussures) : ~81,3 kg sans voile.

        [Test]
        public void Advise_StarterKit_TakesSizeS_ForStandardPilot()
        {
            var inv = new Inventory();
            var fit = WingFit.Advise(inv, "niko_bio", 75f);
            Assert.AreEqual("S", fit.Size, "pilote de 75 kg : la Niko Bio S (PTV 75–95) convient");
            Assert.IsTrue(fit.Inside);
            Assert.That(fit.TotalKg, Is.InRange(84f, 87f), "masse en vol avec la taille S : pilote, matériel et voile (4,2 kg)");
        }

        [Test]
        public void Advise_HeavierPilot_TakesSizeM()
        {
            var inv = new Inventory();
            var fit = WingFit.Advise(inv, "niko_bio", 90f);
            Assert.AreEqual("M", fit.Size, "pilote de 90 kg : la taille S serait hors PTV (96,5 kg), la M (85–105) convient");
            Assert.IsTrue(fit.Inside);
        }

        [Test]
        public void Advise_NoSizeFits_ReturnsNearestOutside()
        {
            var inv = new Inventory();
            var fit = WingFit.Advise(inv, "niko_bio", 40f);
            Assert.IsFalse(fit.Inside, "pilote de 40 kg : aucune taille de la Niko Bio ne convient");
            Assert.AreEqual("S", fit.Size, "la taille la plus proche de sa plage (la plus légère)");
        }

        [Test]
        public void FixSize_WrongSize_NamesTheSizeThatFits()
        {
            var inv = new Inventory();
            // Pilote de 65 kg : la taille M (85–105) est trop lourde pour le pilote ; la S convient.
            string article = ShopCatalog.WingId("niko_bio", "M", "origine");
            Assert.AreEqual("S", WingFit.FixSize(inv, article, 65f), "une taille S conviendrait");
            // Une taille qui convient déjà ne se corrige pas.
            Assert.IsNull(WingFit.FixSize(inv, ShopCatalog.DefaultWing, 75f), "la voile de départ convient : rien à corriger");
        }

        [Test]
        public void Advise_ChangesWithWhatIsCarried()
        {
            // Un accessoire emporté (radio, 0,35 kg) ajoute à la masse : la taille conseillée ne change pas ici, mais la masse oui.
            var inv = new Inventory();
            float before = WingFit.Advise(inv, "niko_bio", 75f).TotalKg;
            inv.Articles.Add("acc_radio");
            float after = WingFit.Advise(inv, "niko_bio", 75f).TotalKg;
            Assert.AreEqual(0.35f, after - before, 0.001f, "la radio emportée compte dans la masse en vol");
        }

        [Test]
        public void Anemometer_NoReadingInTheLastFiveSeconds_IsNotRecent()
        {
            // Sans mesure récente, la moyenne vaut 0 : le conseil doit alors prendre le vent instantané (v18).
            var an = new Anemometer();
            an.Add(0.0, new Vector2(4f, 0f));
            Assert.IsTrue(an.HasRecent(3.0));
            Assert.IsFalse(an.HasRecent(20.0));
            Assert.AreEqual(0f, an.MeanKmh(20.0), 0.001f);
        }

        [Test]
        public void StarterWing_FitsAStrollWind_SoTheAdviceDoesNotSayNoneFits()
        {
            var inv = new Inventory();
            var adv = GearAdvice.For(inv, 12f, 500f);
            Assert.IsTrue(adv.WingFits, "vent de 12 km/h : la voile de départ (6–30 km/h) convient");
            Assert.AreEqual(ShopCatalog.DefaultWing, adv.Wing);
        }

        [Test]
        public void OriginDesign_IsDistinctForEachModel()
        {
            // Le coloris « origine » a son dessin propre à chaque modèle (motif et répétitions).
            var looks = WingRange.Models.Select(m => (m.OriginPattern, m.OriginRep)).ToList();
            Assert.AreEqual(WingRange.Models.Count, looks.Distinct().Count(), "pas deux modèles au même dessin d'origine");
            Assert.AreEqual(WingPattern.Classic, WingRange.Find(WingRange.DefaultModel).OriginPattern, "la Niko Bio garde le dessin d'origine");
        }

        [Test]
        public void CommonColours_AreNamedAndSober()
        {
            // Les six coloris communs : au moins un motif sobre (classique) pour l'origine, les autres en aplat.
            Assert.AreEqual(6, WingRange.Common.Length);
            Assert.IsTrue(WingRange.Common.All(c => c.Pattern == WingPattern.Classic && c.Rep == 1), "coloris communs unis");
        }
    }
}
