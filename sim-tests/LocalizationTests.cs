using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

// Textes et formats (v19) : virgule décimale en français et en espagnol (point en anglais), glossaire complet dans les
// trois langues, aucune cellule vide dans strings.csv, pas d'ancien nom de boutique, clés des nouveaux écrans présentes.
// Lit strings.csv et Glossary.cs (mêmes fichiers que l'interface Unity) : rien n'est recopié.
namespace ChMickair.Sim.Tests
{
    public class LocalizationTests
    {
        // Même repérage que PlaceNameTests : StreamingAssets (dossier de la région, deux niveaux plus haut).
        static string StreamingAssets => Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", ".."));
        static string CsvPath => Path.Combine(StreamingAssets, "i18n", "strings.csv");
        static string GlossaryPath => Path.GetFullPath(Path.Combine(StreamingAssets, "..", "Scripts", "Game", "UI", "Glossary.cs"));

        // ------------------------------------------------------------------ décimales

        [TestCase(1.5, 1, "fr", "1,5")]
        [TestCase(1.5, 1, "es", "1,5")]
        [TestCase(1.5, 1, "en", "1.5")]
        [TestCase(-0.25, 2, "fr", "-0,25")]
        [TestCase(-0.25, 2, "en", "-0.25")]
        [TestCase(12.0, 0, "fr", "12")]
        [TestCase(3.14159, 3, "es", "3,142")]
        public void Decimal_UsesCommaInFrenchAndSpanishOnly(double value, int digits, string lang, string expected)
        {
            Assert.AreEqual(expected, TextFormat.Decimal(value, digits, lang));
        }

        [Test]
        public void Km_UsesLanguageDecimalSeparator()
        {
            Assert.AreEqual("1,2 km", TextFormat.Km(1200f, "fr"));
            Assert.AreEqual("1,2 km", TextFormat.Km(1200f, "es"));
            Assert.AreEqual("1.2 km", TextFormat.Km(1200f, "en"));
            Assert.AreEqual("850 m", TextFormat.Km(850f, "fr"));
        }

        // ------------------------------------------------------------------ strings.csv

        [Test]
        public void StringsCsv_RowsHaveAllCellsFilled()
        {
            var rows = ParseCsv(File.ReadAllText(CsvPath, Encoding.UTF8));
            var empty = new List<string>();
            for (int i = 1; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.Count < 4) { empty.Add("ligne " + (i + 1) + " : " + r.Count + " champs"); continue; }
                for (int c = 1; c < 4; c++)
                    if (string.IsNullOrWhiteSpace(r[c])) empty.Add(r[0] + " (colonne " + c + ")");
            }
            Assert.That(empty, Is.Empty, "cellules vides : " + string.Join(", ", empty));
        }

        [Test]
        public void StringsCsv_KeysAreUnique()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var dup = new List<string>();
            var rows = ParseCsv(File.ReadAllText(CsvPath, Encoding.UTF8));
            for (int i = 1; i < rows.Count; i++)
                if (rows[i].Count > 0 && rows[i][0].Length > 0 && !seen.Add(rows[i][0])) dup.Add(rows[i][0]);
            Assert.That(dup, Is.Empty, "clés en double : " + string.Join(", ", dup));
        }

        [Test]
        public void Glossary_EveryTermIsDefinedInThreeLanguages()
        {
            var table = Table();
            var terms = GlossaryTerms();
            Assert.That(terms.Count, Is.GreaterThanOrEqualTo(26), "le glossaire doit couvrir les termes de v18 et v19");
            var missing = new List<string>();
            foreach (var t in terms)
                foreach (var key in new[] { "GLOSS_" + t, "GLOSS_" + t + "_DEF" })
                {
                    if (!table.TryGetValue(key, out var cells)) { missing.Add(key + " (absente)"); continue; }
                    for (int c = 0; c < 3; c++)
                        if (string.IsNullOrWhiteSpace(cells[c])) missing.Add(key + " (" + new[] { "fr", "en", "es" }[c] + ")");
                }
            Assert.That(missing, Is.Empty, string.Join(", ", missing));
        }

        [Test]
        public void Glossary_AglIsNamedAglInEnglish()
        {
            var table = Table();
            Assert.That(table["GLOSS_AGL_DEF"][1], Does.Contain("shown as AGL"));
            Assert.That(table["GLOSS_AGL_DEF"][1], Does.Not.Contain("SOL"));
        }

        [Test]
        public void TwoShops_HaveTheirNamesInEveryLanguage()
        {
            var table = Table();
            // Aucune ancienne enseigne commune : « Mickair Shop » a disparu des trois langues.
            foreach (var kv in table)
                for (int c = 0; c < 3; c++)
                    Assert.That(kv.Value[c], Does.Not.Contain("Mickair Shop"), kv.Key);
            Assert.That(table["SHOP_TITLE"][0], Is.EqualTo("Boutique de vol libre · Théo"));
            Assert.That(table["MAP_LUCIE_SHOP"][0], Is.EqualTo("Matériel de marche · Lucie"));
        }

        [Test]
        public void NewScreenKeysExist()
        {
            var table = Table();
            string[] keys =
            {
                "LOADING", "LOAD_SUBTITLE", "LOAD_TIP_1", "LOAD_TIP_2", "LOAD_TIP_3", "LOAD_TIP_4", "LOAD_TIP_5", "LOAD_TIP_6",
                "MENU_PITCH", "MENU_TAB_MISSIONS", "MS_SECTION_SCHOOL", "MS_SECTION_MISSIONS", "MS_SECTION_COMP",
                "MS_FACT_ONCE", "CP_PAID_BEST", "CP_REST_TO_EARN", "CP_STOP", "CP_SPREAD",
            };
            var missing = new List<string>();
            foreach (var k in keys) if (!table.ContainsKey(k)) missing.Add(k);
            Assert.That(missing, Is.Empty);
            // Trois lignes de but du jeu à l'accueil.
            Assert.That(table["MENU_PITCH"][0].Split('\n').Length, Is.EqualTo(3));
        }

        [Test]
        public void Spanish_UsesFlightVocabulary()
        {
            var table = Table();
            Assert.That(table["EVENT_CRASH"][2], Does.StartWith("Impacto"));
            Assert.That(table["CP_OVER"][2], Does.Contain("Manga"));
            Assert.That(table["POI_NAME_port_thermique"][2], Is.EqualTo("Puerto Térmico"));
            Assert.That(table["POI_NAME_pic_cumulus"][2], Is.EqualTo("Pico del Cumulus"));
            Assert.That(table["SHOP_STAT_GLIDE"][2], Is.EqualTo("Planeo"));
            Assert.That(table["FH_AGL"][2], Does.Contain("AGL"));
            Assert.That(table["EVENT_WING_PACKED"][2], Does.Contain("recogida"));
        }

        // ------------------------------------------------------------------ outils

        static Dictionary<string, string[]> Table()
        {
            var table = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var row in ParseCsv(File.ReadAllText(CsvPath, Encoding.UTF8)))
                if (row.Count >= 4 && row[0] != "keys") table[row[0]] = new[] { row[1], row[2], row[3] };
            return table;
        }

        /// <summary>Identifiants du tableau Terms de Glossary.cs (« "SELLETTE", … »).</summary>
        static List<string> GlossaryTerms()
        {
            string src = File.ReadAllText(GlossaryPath, Encoding.UTF8);
            int start = src.IndexOf("Terms =", StringComparison.Ordinal);
            int end = src.IndexOf("};", start, StringComparison.Ordinal);
            var list = new List<string>();
            foreach (Match m in Regex.Matches(src.Substring(start, end - start), "\"([A-Z_]+)\""))
                list.Add(m.Groups[1].Value);
            return list;
        }

        /// <summary>Lignes du CSV : champs entre guillemets, guillemets doublés, retours à la ligne internes.</summary>
        static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var fields = new List<string>();
            var cur = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cur.Append(c);
                    continue;
                }
                if (c == '"') { quoted = true; continue; }
                if (c == ',') { fields.Add(cur.ToString()); cur.Clear(); continue; }
                if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    fields.Add(cur.ToString());
                    cur.Clear();
                    rows.Add(new List<string>(fields));
                    fields.Clear();
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0 || fields.Count > 0)
            {
                fields.Add(cur.ToString());
                rows.Add(new List<string>(fields));
            }
            return rows;
        }
    }
}
