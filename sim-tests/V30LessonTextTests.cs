using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using NUnit.Framework;

// v30 : les douze leçons de pilotage (index 23 à 34) et les titres de leurs niveaux ont leur nom, leur brief et les textes de
// chaque étape dans les trois langues (strings.csv : fr, en, es), sans cellule vide. Le nom commence par son numéro (24. à 35.).
namespace ChMickair.Sim.Tests
{
    [Category("V30")]
    public class V30LessonTextTests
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
        public void TheTwelvePilotingLessonsHaveNamesAndBriefsNumberedInThreeLanguages()
        {
            var all = LessonCatalog.All();
            for (int i = 23; i < all.Count; i++)
            {
                var d = all[i];
                AssertThreeLanguages(d.NameKey);
                AssertThreeLanguages(d.BriefKey);
                for (int col = 0; col < 3; col++)
                    StringAssert.StartsWith((i + 1) + ". ", Table()[d.NameKey][col], d.Id + " : numéro du nom (" + col + ")");
            }
        }

        [Test]
        public void EveryStepOfThePilotingLessonsHasItsTextInThreeLanguages()
        {
            var all = LessonCatalog.All();
            for (int i = 23; i < all.Count; i++)
            {
                var d = all[i];
                // Deux balises pour que toutes les étapes à balises (huit, speedfly, triangle) soient construites.
                var task = LessonCatalog.Build(d, new Vector2(0f, -1f), new List<Vector2> { new Vector2(0f, -2f), new Vector2(0f, -3f) });
                Assert.Greater(task.Count, 0, d.Id);
                foreach (var s in task.Steps) AssertThreeLanguages(s.TextKey);
            }
        }

        [Test]
        public void TheThreeTierTitlesAndTheSpiralFailureHaveTheirText()
        {
            AssertThreeLanguages("SCH_TIER_BASIQUE");
            AssertThreeLanguages("SCH_TIER_NORMAL");
            AssertThreeLanguages("SCH_TIER_AVANCE");
            AssertThreeLanguages("LS_FAIL_SPIRAL");
        }

        [Test]
        public void ThePilotingTextsKeepTheSchoolWordingRules()
        {
            // Pas de jeton non rendu dans les noms et les briefs.
            foreach (var d in LessonCatalog.All())
            {
                if (d.Index < 23) continue;
                foreach (var key in new[] { d.NameKey, d.BriefKey })
                    for (int col = 0; col < 3; col++)
                        Assert.IsFalse(Table()[key][col].Contains("{pilote}") || Table()[key][col].Contains("%s"), key + " : jeton non rendu");
            }
        }
    }
}
