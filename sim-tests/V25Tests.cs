using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;

// v25 (restes des testeurs) : achat (accord neutre), liste des compétitions (pas de « brevet brevet »), conseil de voile
// qui ne propose jamais une voile déjà possédée, libellés de la navette, « Coloris d'origine ». Lit strings.csv.
namespace ChMickair.Sim.Tests
{
    [Category("V25")]
    public class V25Tests
    {
        static string CsvPath => Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv");

        static Dictionary<string, string[]> _table;
        static Dictionary<string, string[]> Table()
        {
            if (_table != null) return _table;
            _table = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var rows = ParseCsv(File.ReadAllText(CsvPath, Encoding.UTF8));
            for (int i = 1; i < rows.Count; i++)
                if (rows[i].Count >= 4 && rows[i][0].Length > 0) _table[rows[i][0]] = new[] { rows[i][1], rows[i][2], rows[i][3] };
            return _table;
        }

        static string T(string key, int col) => Table()[key][col];

        /// <summary>Analyse CSV à guillemets (« "" » = guillemet, virgules et retours à la ligne protégés).</summary>
        static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else field.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(field.ToString()); field.Clear();
                    rows.Add(row); row = new List<string>();
                }
                else field.Append(c);
            }
            if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
            return rows;
        }

        [Test]
        public void AchatEstNeutreEnFrEnEsEtEn()
        {
            StringAssert.Contains("Achat fait : %s.", T("SHOP_BOUGHT", 0));
            StringAssert.DoesNotContain("acheté", T("SHOP_BOUGHT", 0), "plus d'accord au masculin (veste féminine)");
            StringAssert.StartsWith("Bought: %s.", T("SHOP_BOUGHT", 1));
            StringAssert.StartsWith("Compra hecha: %s.", T("SHOP_BOUGHT", 2));
        }

        [Test]
        public void ListeDesCompetitionsNeRepetePasBrevet()
        {
            for (int col = 0; col < 3; col++)
            {
                string line = T("CP_LIST_LINE", col);
                Assert.That(line.Split(new[] { "%s" }, StringSplitOptions.None).Length - 1, Is.EqualTo(3), "trois champs : nom, genre, titre");
                Assert.That(line, Does.Not.Contain("brevet %s").And.Not.Contain("certificate %s").And.Not.Contain("título %s"));
            }
            StringAssert.DoesNotStartWith("Qualification", T("LIC_SIV", 0));
            Assert.AreEqual("Formation sécurité (SIV)", T("LIC_SIV", 0));
        }

        [Test]
        public void OrigineDevientColorisDorigine()
        {
            Assert.AreEqual("Coloris d'origine", T("SHOP_WCOL_ORIGINE", 0));
            Assert.AreEqual("Original colour", T("SHOP_WCOL_ORIGINE", 1));
            Assert.AreEqual("Color original", T("SHOP_WCOL_ORIGINE", 2));
        }

        [Test]
        public void NavetteAClesLibellesEtVirguleDecimale()
        {
            foreach (var key in new[] { "SHUTTLE_ALT", "SHUTTLE_CROW" })
                for (int col = 0; col < 3; col++) StringAssert.Contains("%s", T(key, col));
            Assert.AreEqual("%s à vol d'oiseau", T("SHUTTLE_CROW", 0));
            Assert.AreEqual("1,9 km", ChMickair.Sim.TextFormat.Km(1900f, "fr"));
            Assert.AreEqual("1,9 km", ChMickair.Sim.TextFormat.Km(1900f, "es"));
            Assert.AreEqual("1.9 km", ChMickair.Sim.TextFormat.Km(1900f, "en"));
        }

        [Test]
        public void ConseilDeVoileNeProposeJamaisUneVoilePossedee()
        {
            var inv = new Inventory { Coins = 5000 };
            string first = GearAdvice.ShopWingFor(50f, inv);
            Assert.That(first, Is.Not.Null, "une voile de la boutique couvre 50 km/h");
            inv.Buy(first);
            string second = GearAdvice.ShopWingFor(50f, inv);
            Assert.That(second == null || (second != first && !inv.Owns(second)), "la voile déjà achetée n'est jamais proposée");
            var adv = GearAdvice.For(inv, 50f, 1500f);
            Assert.That(adv.ShopWing == null || !inv.Owns(adv.ShopWing), "le conseil ne nomme pas une voile possédée");
        }

        [Test]
        public void ConseilDeVoileSansVoilePossedeeProposeUneVoileBoutique()
        {
            var inv = new Inventory { Coins = 5000 };
            var adv = GearAdvice.For(inv, 50f, 1500f);
            Assert.That(adv.WingFits, Is.False);
            Assert.That(adv.ShopWing, Is.Not.Null);
            Assert.That(inv.Owns(adv.ShopWing), Is.False);
        }
    }
}
