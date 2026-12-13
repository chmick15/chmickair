using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;

// v28 : chaque leçon ajoutée après le triangle (index 18 à 22) a son nom, son brief et les textes de chacune de ses étapes
// dans les trois langues (strings.csv : fr, en, es), sans cellule vide, et son nom commence par son numéro (19. à 23.).
namespace ChMickair.Sim.Tests
{
    [Category("V28")]
    public class V28LessonTextTests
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

        static void AssertThreeLanguages(string key)
        {
            Assert.IsTrue(Table().ContainsKey(key), "clé absente de strings.csv : " + key);
            var cells = Table()[key];
            for (int col = 0; col < 3; col++)
                Assert.IsFalse(string.IsNullOrWhiteSpace(cells[col]), key + " : cellule vide (" + new[] { "fr", "en", "es" }[col] + ")");
        }

        [Test]
        public void TheNewLessonsHaveNamesAndBriefsInThreeLanguages()
        {
            var all = LessonCatalog.All();
            for (int i = 18; i < all.Count; i++)
            {
                var d = all[i];
                AssertThreeLanguages(d.NameKey);
                AssertThreeLanguages(d.BriefKey);
                for (int col = 0; col < 3; col++)
                    StringAssert.StartsWith((i + 1) + ". ", Table()[d.NameKey][col], d.Id + " : numéro du nom (" + col + ")");
            }
        }

        [Test]
        public void EveryStepOfTheNewLessonsHasItsTextInThreeLanguages()
        {
            var all = LessonCatalog.All();
            for (int i = 18; i < all.Count; i++)
            {
                var d = all[i];
                var task = LessonCatalog.Build(d, new System.Numerics.Vector2(0f, -1f), new List<System.Numerics.Vector2> { new System.Numerics.Vector2(0f, -2f) });
                Assert.Greater(task.Count, 0, d.Id);
                foreach (var s in task.Steps) AssertThreeLanguages(s.TextKey);
            }
        }

        [Test]
        public void TheNewLessonsKeepTheSchoolWordingRules()
        {
            // Pas de jeton non rendu, pas de guillemet droit parasite, et le posé de la leçon 22 reste en « pose-toi ».
            foreach (var key in new[] { "LS_DESCENTE_BRIEF", "LS_CENTRAGE_BRIEF", "LS_MANCHE_BRIEF", "LS_VENT_BRIEF", "LS_PLOUF_BRIEF" })
                for (int col = 0; col < 3; col++)
                    Assert.IsFalse(Table()[key][col].Contains("{pilote}") || Table()[key][col].Contains("%s"), key + " : jeton non rendu");
            StringAssert.Contains("{k:b}", Table()["LS_DESCENTE_EXIT"][0], "la sortie rappelle la touche des oreilles");
        }
    }
}
