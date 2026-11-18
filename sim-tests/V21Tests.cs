using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using ChMickair.Sim;
using ChMickair.Sim.Hud;

// v21 : check-list pré-vol à 9 cases (poignée du secours et goupilles), clé de texte présente dans les trois langues,
// compteur de collection unique (boutique et Équipement), palette daltonienne à trois teintes distinctes.
namespace ChMickair.Sim.Tests
{
    [Category("V21")]
    public class V21Tests
    {
        static string StreamingAssets => Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", ".."));
        static string CsvPath => Path.Combine(StreamingAssets, "i18n", "strings.csv");

        [Test]
        public void PreFlightChecklistHasNineSteps_IncludingTheReserveHandle()   // v21 : 9e case
        {
            var def = LessonCatalog.All().First(d => d.Id == "prevol");
            var task = LessonCatalog.Build(def);
            Assert.AreEqual(9, task.Steps.Count, "la check-list pré-vol compte 9 étapes");
            Assert.AreEqual(1, task.Steps.Count(s => s.TextKey == "LS_CHK_RESCUE_HANDLE"), "une case « poignée du secours »");
            Assert.AreEqual("LS_CHK_RESCUE_HANDLE", task.Steps[6].TextKey, "placée juste après « secours en place »");
            Assert.IsTrue(task.Steps[6].Manual, "validée à la main");
        }

        [Test]
        public void ReserveHandleKeyExistsInFrenchEnglishAndSpanish()
        {
            var line = File.ReadAllLines(CsvPath, Encoding.UTF8).FirstOrDefault(l => l.StartsWith("LS_CHK_RESCUE_HANDLE,", StringComparison.Ordinal));
            Assert.IsNotNull(line, "clé présente dans strings.csv");
            Assert.That(line, Does.Contain("Poignée"), "texte français");
            Assert.That(line, Does.Contain("Reserve handle"), "texte anglais");
            Assert.That(line, Does.Contain("Asa del paracaídas"), "texte espagnol");
        }

        [Test]
        public void CollectionCountIsTheSameForShopAndGear()   // v21 : voiles et vêtements, gratuits compris, un seul total
        {
            var inv = new Inventory();
            GearLoadout.CollectionCount(inv, out int owned, out int total);
            int expected = ShopCatalog.All.Count(a => a.IsWing || ShopCatalog.IsClothing(a));
            Assert.AreEqual(expected, total, "le total compte voiles et vêtements, gratuits compris");
            Assert.That(owned, Is.InRange(0, total), "possédés : sous le total");
            Assert.Greater(owned, 0, "les articles gratuits de départ sont comptés comme possédés");
            var more = new Inventory();
            more.Articles.Add(ShopCatalog.All.First(a => a.IsWing && a.Price > 0).Id);
            GearLoadout.CollectionCount(more, out int owned2, out int total2);
            Assert.AreEqual(total, total2, "le total ne change pas avec les achats");
            Assert.AreEqual(owned + 1, owned2, "un achat de voile ajoute un possédé");
        }

        [Test]
        public void ColourBlindStatesAreThreeDistinctTints()   // v21 : bon, limite, hors limites ne se confondent pas
        {
            AccessRules.StatusColor(AccessRules.Status.Good, true, out var r1, out var g1, out var b1);
            AccessRules.StatusColor(AccessRules.Status.Near, true, out var r2, out var g2, out var b2);
            AccessRules.StatusColor(AccessRules.Status.Bad, true, out var r3, out var g3, out var b3);
            float d12 = Dist(r1, g1, b1, r2, g2, b2), d23 = Dist(r2, g2, b2, r3, g3, b3), d13 = Dist(r1, g1, b1, r3, g3, b3);
            Assert.That(d12, Is.GreaterThan(0.5f), "bon et limite : teintes séparées");
            Assert.That(d23, Is.GreaterThan(0.5f), "limite et hors limites : teintes séparées (l'ambre et l'orange se confondaient)");
            Assert.That(d13, Is.GreaterThan(0.5f), "bon et hors limites : teintes séparées");
        }

        static float Dist(float r1, float g1, float b1, float r2, float g2, float b2)
        {
            float dr = r1 - r2, dg = g1 - g2, db = b1 - b2;
            return MathF.Sqrt(dr * dr + dg * dg + db * db);
        }
    }
}
