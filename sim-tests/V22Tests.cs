using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ChMickair.Sim;
using ChMickair.Sim.Hud;

// v22 : brevet propre à chaque compétition (leçon 8, 10 ou 12), vent sur la boussole (direction et convention de la
// flèche), textes des finitions (clics → jetons manette, sauvegarde manuelle, accord « vols », pièces nommant le niveau).
namespace ChMickair.Sim.Tests
{
    [Category("V22")]
    public class V22Tests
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
            if (cur.Length > 0 || fields.Count > 0) { fields.Add(cur.ToString()); rows.Add(new List<string>(fields)); }
            return rows;
        }

        static string Placeholders(string s) => string.Join(" ", Regex.Matches(s, @"%[\d.]*[dsf]").Cast<Match>().Select(m => m.Value));

        // --- Brevet propre à la compétition ---------------------------------------------------------

        [Test]
        public void LicenceNumbersFollowTheSchoolLessons()   // décollage = leçon 8, brevet de pilote = 10, SIV = 12
        {
            Assert.AreEqual(8, LessonCatalog.LessonNumberForLicence("decollage"));
            Assert.AreEqual(10, LessonCatalog.LessonNumberForLicence("cross"));
            Assert.AreEqual(12, LessonCatalog.LessonNumberForLicence("siv"));
            Assert.AreEqual(0, LessonCatalog.LessonNumberForLicence(""));
            Assert.AreEqual(0, LessonCatalog.LessonNumberForLicence("inconnu"));
            Assert.IsNull(LessonCatalog.ForLicence(null));
        }

        [Test]
        public void EveryCompetitionNamesTheLessonThatGivesItsLicence()
        {
            var comps = CompetitionCatalog.All();
            Assert.That(comps.Count, Is.GreaterThan(0));
            foreach (var d in comps)
            {
                Assert.That(d.Licence, Is.Not.Empty, d.Id);
                Assert.That(LessonCatalog.LessonNumberForLicence(d.Licence), Is.GreaterThan(0), d.Id);
            }
            // Les trois brevets demandés par les compétitions se distinguent (leçons 8, 10 et 12 sont toutes présentes).
            var numbers = comps.Select(d => LessonCatalog.LessonNumberForLicence(d.Licence)).Distinct().OrderBy(n => n).ToList();
            CollectionAssert.AreEqual(new[] { 8, 10, 12 }, numbers);
        }

        // --- Vent sur la boussole --------------------------------------------------------------------

        static void Bearing(float wx, float wz, float expectedDeg)
        {
            Assert.That(WindDial.FromBearingDeg(wx, wz), Is.EqualTo(expectedDeg).Within(0.01f), $"vent ({wx}, {wz})");
        }

        [Test]
        public void WindArrowPointsToWhereTheWindComesFrom()
        {
            Bearing(0f, 1f, 0f);      // souffle vers le sud (+z) : vient du nord
            Bearing(-1f, 0f, 90f);    // souffle vers l'ouest (−x) : vient de l'est
            Bearing(1f, 0f, 270f);    // souffle vers l'est : vient de l'ouest
            Bearing(0f, -1f, 180f);   // souffle vers le nord : vient du sud
            Bearing(-0.7f, 0.7f, 45f); // vient du nord-est
        }

        [Test]
        public void WindAngleOnTheDialTurnsWithTheHeadingInFlight()
        {
            Assert.That(WindDial.ScreenAngleDeg(0f, 0f), Is.EqualTo(0f).Within(0.001f));       // à pied : nord en haut
            Assert.That(WindDial.ScreenAngleDeg(90f, 0f), Is.EqualTo(90f).Within(0.001f));
            Assert.That(WindDial.ScreenAngleDeg(90f, 90f), Is.EqualTo(0f).Within(0.001f));    // face au vent : flèche en haut
            Assert.That(WindDial.ScreenAngleDeg(10f, 350f), Is.EqualTo(20f).Within(0.001f)); // passage par le nord
            Assert.That(WindDial.ScreenAngleDeg(350f, 10f), Is.EqualTo(340f).Within(0.001f));
        }

        [Test]
        public void WithoutAnemometerTheDirectionIsOnlyIndicative()
        {
            Assert.IsTrue(WindDial.IsIndicative(false));
            Assert.IsFalse(WindDial.IsIndicative(true));
        }

        // --- Textes des finitions -----------------------------------------------------------------------

        [Test]
        public void ClickWordingBecomesControllerTokens()
        {
            foreach (var key in new[] { "MAP_HINT", "MAP_WP_HINT", "MAP_WP_PLACED_HERE", "GPS_HINT_MAP", "GPS_WP_HINT" })
            {
                for (int col = 0; col < 3; col++)
                {
                    string s = T(key, col).ToLowerInvariant();
                    Assert.That(s, Does.Not.Contain("click"), key);
                    Assert.That(s, Does.Not.Contain("clic"), key + " " + col);
                    Assert.That(s, Does.Not.Contain("clique"), key + " " + col);
                    Assert.That(T(key, col), Does.Contain("{c:accept|"), key + " " + col);
                }
            }
        }

        [Test]
        public void SavingFromTheMenuHasItsOwnTexts()
        {
            Assert.AreEqual("Aucune sauvegarde pour l'instant", T("SAVE_NEVER", 0));
            Assert.AreEqual("No save yet", T("SAVE_NEVER", 1));
            foreach (var key in new[] { "MENU_SAVE", "SAVE_NOW", "SAVE_MANUAL_DONE", "SAVE_MANUAL_FLIGHT" })
                for (int col = 0; col < 3; col++) Assert.That(T(key, col), Is.Not.Empty, key + " " + col);
            Assert.That(T("SAVE_MANUAL_DONE", 0), Does.Contain("%s"));
            Assert.That(T("SAVE_MANUAL_FLIGHT", 0), Does.Contain("au sol"));
        }

        [Test]
        public void PlaceholdersMatchInEveryLanguage()
        {
            foreach (var key in new[] { "CP_LICENCE_REQ", "CP_FACT_PRIZE", "SAVE_MANUAL_DONE", "SHOP_FLIGHTS", "SHOP_FLIGHTS_COST",
                                        "SHOP_FLIGHT_ONE", "SHOP_FLIGHT_MANY", "EVENT_LANDED", "MAP_WP_PLACED", "WING_TRY_SHOP" })
            {
                string fr = Placeholders(T(key, 0));
                Assert.AreEqual(fr, Placeholders(T(key, 1)), key + " en");
                Assert.AreEqual(fr, Placeholders(T(key, 2)), key + " es");
            }
        }

        [Test]
        public void CompetitionPrizesNameTheLevel()
        {
            Assert.That(T("CP_FACT_PRIZE", 0), Does.StartWith("Pièces (niveau %s"));
            Assert.That(T("CP_FACT_PRIZE", 1), Does.StartWith("Coins (%s level"));
            Assert.That(T("CP_FACT_PRIZE", 2), Does.StartWith("Monedas (nivel %s"));
        }

        [Test]
        public void FlightCountsAgreeInTheirPlurals()   // « 1 vol », « 3 vols » (et « 1 flight », « 3 flights »)
        {
            Assert.AreEqual("%d vol", T("SHOP_FLIGHT_ONE", 0));
            Assert.AreEqual("%d vols", T("SHOP_FLIGHT_MANY", 0));
            Assert.AreEqual("%d flight", T("SHOP_FLIGHT_ONE", 1));
            Assert.AreEqual("%d flights", T("SHOP_FLIGHT_MANY", 1));
            Assert.That(T("SHOP_FLIGHTS", 0), Does.Not.Contain("(s)"));
            Assert.That(T("SHOP_FLIGHTS_COST", 0), Does.Not.Contain("(s)"));
            Assert.AreEqual("1 vol", TextFormat.Plural(1, k => Table()[k][0], "SHOP_FLIGHT_ONE", "SHOP_FLIGHT_MANY"));
            Assert.AreEqual("3 vols", TextFormat.Plural(3, k => Table()[k][0], "SHOP_FLIGHT_ONE", "SHOP_FLIGHT_MANY"));
        }

        [Test]
        public void SpanishFlightHelpSaysHarnessNotWeight()
        {
            Assert.That(T("HELP_FLIGHT", 2), Does.Not.Contain("peso"));
            Assert.That(T("HELP_FLIGHT", 2), Does.Contain("arnés"));
            Assert.That(T("EVENT_LANDED", 2), Does.Contain("Velocidad vertical"));
        }

        [Test]
        public void FreeFlightTipsNoLongerSayRecordOfTheFlight()
        {
            Assert.That(T("MS_TIPS", 0), Does.Not.Contain("record du vol"));
            Assert.That(T("LOAD_TIP_12", 0), Does.Not.Contain("record du vol"));
            // v34 (chantier 11 + 1b) : la paie au-dessus du point le plus haut a été remplacée par le bilan de vol à paliers ;
            // les astuces décrivent désormais le bilan et son plafond de 30 pièces.
            Assert.That(T("MS_TIPS", 0), Does.Contain("bilan"));
            Assert.That(T("MS_TIPS", 0), Does.Contain("30"));
            Assert.That(T("LOAD_TIP_12", 0), Does.Not.Contain("150 m"));
        }

        [Test]
        public void SchoolSlopeHasItsTranslatedName()
        {
            Assert.AreEqual("Pente-école du Soaring", T("POI_NAME_pente_ecole", 0));
            Assert.AreEqual("Soaring training slope", T("POI_NAME_pente_ecole", 1));
            Assert.AreEqual("Pendiente escuela del Soaring", T("POI_NAME_pente_ecole", 2));
        }

        [Test]
        public void JargonIsExplainedInTheGlossary()
        {
            Assert.That(T("GLOSS_DERIVE", 0), Is.EqualTo("Dérive"));
            Assert.That(T("GLOSS_REMBALLER", 0), Is.EqualTo("Remballer"));
            Assert.That(T("GA_RIGHT", 0), Is.EqualTo("Redresser la voile"));
        }
    }
}
