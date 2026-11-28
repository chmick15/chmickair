using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

// v21 (finitions vers 8/10, retours des testeurs) : libellés de la manette rendus (jetons {c:}, {k:}, {p:}), recommencer
// (titre et sauvegarde), unités des messages de posé, multiplicateurs des compétitions, conseil de voile vers la boutique,
// textes espagnols (paracaídas de reserva, 2900 m, arnés, clima). Lit strings.csv (même fichier que l'interface Unity).
namespace ChMickair.Sim.Tests
{
    public class V21TextTests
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

        static string Lang(int col) => new[] { "fr", "en", "es" }[col];
        static string T(string key, int col) => Table()[key][col].Replace(' ', ' ');

        static readonly Func<char, string> Letter = c => char.ToUpperInvariant(c).ToString();

        /// <summary>Texte rendu comme à l'écran : manette si `pad`, sinon clavier.</summary>
        static string Shown(string key, int col, bool pad) => ControlLabels.Resolve(T(key, col), pad, Lang(col), Letter);

        // ------------------------------------------------------------------ manette et clavier

        [Test]
        public void LoadTipOneShowsTheStickNotRB()
        {
            Assert.AreEqual("Astuce : X étale la voile face au vent, puis stick gauche ↑ pour la gonfler.", Shown("LOAD_TIP_1", 0, true));
            Assert.AreEqual("Astuce : E étale la voile face au vent, puis W/Haut pour la gonfler.", Shown("LOAD_TIP_1", 0, false));
            Assert.That(Shown("LOAD_TIP_1", 0, true), Does.Not.Contain("RB"));
        }

        [Test]
        public void CanopyOnGroundNamesThePackKeyOnce()
        {
            Assert.AreEqual("Voile au sol : X pour la ranger", Shown("EVENT_CANOPY_DOWN", 0, true));
            Assert.AreEqual("Voile au sol : Espace pour la ranger", Shown("EVENT_CANOPY_DOWN", 0, false));
            Assert.AreEqual("Wing on the ground: X to pack it", Shown("EVENT_CANOPY_DOWN", 1, true));
        }

        [Test]
        public void FoehnConfirmNamesTheInteractKey()
        {
            Assert.That(Shown("LAUNCH_FOEHN_CONFIRM", 0, true), Does.EndWith("Appuie encore sur X."));
            Assert.That(Shown("LAUNCH_FOEHN_CONFIRM", 0, false), Does.EndWith("Appuie encore sur E."));
        }

        [Test]
        public void MapAndBagHintsUseTheirTokens()
        {
            Assert.AreEqual("Fermer (Select)", Shown("MAP_CLOSE", 0, true));
            Assert.AreEqual("Fermer (M)", Shown("MAP_CLOSE", 0, false));
            Assert.That(Shown("TOAST_BAG_FULL", 0, true), Does.Contain("(abandonne un objet, Select + ↓, pour le prendre)"));
            Assert.That(Shown("TOAST_BAG_FULL", 0, false), Does.Contain("(abandonne un objet, I, pour le prendre)"));
            Assert.That(Shown("PROMPT_BAG_FULL", 0, true), Does.Contain("(Select + ↓)"));
            Assert.AreEqual("Carte (Select) : A pour poser un repère", Shown("GPS_WP_HINT", 0, true));   // v22 : jeton manette, plus « clic »
            Assert.AreEqual("Select, then A on a place: route", Shown("GPS_HINT_MAP", 1, true));   // v22 : jeton manette
        }

        [Test]
        public void SelectingIsTheAcceptKeyNotSelect()
        {
            Assert.That(Shown("GEAR_HINT", 0, true), Does.StartWith("A pour essayer"));
            Assert.That(Shown("GEAR_HINT", 0, false), Does.StartWith("Entrée pour essayer"));
            Assert.That(Shown("GEAR_WALK_NOTE", 0, true), Does.Contain("A, puis S'équiper"));
            Assert.That(Shown("INV_EQUIP_TITLE", 0, true), Does.Contain("A sur un article"));
            foreach (var key in new[] { "GEAR_HINT", "GEAR_WALK_NOTE", "INV_EQUIP_TITLE" })
                for (int c = 0; c < 3; c++)
                    Assert.That(T(key, c), Does.Not.Contain("sélectionne").And.Not.Contain("Sélectionne").And.Not.Contain("selecciona").And.Not.Contain("Selecciona"), key);
        }

        [Test]
        public void ReserveTipDoesNotRepeatThePadInBrackets()
        {
            Assert.AreEqual("Astuce : maintiens R 1 s pour lancer le secours.", Shown("LOAD_TIP_10", 0, false));
            Assert.AreEqual("Tip: hold R for 1 s to launch the reserve.", Shown("LOAD_TIP_10", 1, false));
            Assert.That(Shown("LOAD_TIP_10", 0, true), Does.Contain("Select + A 1 s"));
            Assert.That(T("LOAD_TIP_10", 0), Does.Not.Contain("manette"));
        }

        [Test]
        public void TitleNoteNamesTheMenuButtonForBothInputs()
        {
            Assert.That(Shown("TITLE_NOTE_SETTINGS", 0, true), Does.Contain("(Start)"));
            Assert.That(Shown("TITLE_NOTE_SETTINGS", 0, false), Does.Contain("(Échap)"));
        }

        // ------------------------------------------------------------------ recommencer

        [Test]
        public void TitleButtonSaysStartOverOnlyWithProgress()
        {
            Assert.AreEqual("Recommencer", T("TITLE_RESTART", 0));
            Assert.AreEqual("Start over", T("TITLE_RESTART", 1));
            Assert.AreEqual("Empezar de nuevo", T("TITLE_RESTART", 2));
            Assert.AreEqual("Nouvelle partie", T("TITLE_NEW", 0));
        }

        [Test]
        public void RestartQuestionArchivesAndNeverErases()
        {
            for (int c = 0; c < 3; c++)
            {
                string q = T("SAVE_ASK_RESTART", c);
                Assert.That(q, Does.Contain("archiv"), $"{Lang(c)} : archivé");
                Assert.That(q.ToLowerInvariant(), Does.Not.Contain("effac").And.Not.Contain("erase").And.Not.Contain("borrar todo"), $"{Lang(c)} : pas d'effacement");
                Assert.That(q, Does.Contain("%s"), $"{Lang(c)} : compte à remplir");
            }
            Assert.AreEqual("Oui, archiver et recommencer", T("SAVE_YES_RESTART", 0));
            Assert.AreEqual("Recommencer", T("SAVE_RESTART", 0));
        }

        // ------------------------------------------------------------------ unités des messages de posé

        [Test]
        public void TouchdownFollowsTheSpeedUnitInEveryLanguage()
        {
            Assert.AreEqual("Atterrissage réussi ! 1,2 m/s vertical, 5,0 m/s au sol",
                TextFormat.Touchdown(T("EVENT_LANDED", 0), -1.24f, 5f, false, "fr"));
            Assert.AreEqual("Landing successful! 1.2 m/s down, 18 km/h ground speed",
                TextFormat.Touchdown(T("EVENT_LANDED", 1), -1.24f, 5f, true, "en"));
            Assert.AreEqual("¡Aterrizaje logrado! Velocidad vertical 1,2 m/s, 18 km/h en tierra",
                TextFormat.Touchdown(T("EVENT_LANDED", 2), -1.24f, 5f, true, "es"));
            Assert.AreEqual("Posé un peu dur, réussi : 2,6 m/s vertical, 36 km/h au sol (arrondis plus tard et plus fermement)",
                TextFormat.Touchdown(T("EVENT_HARD_LANDING", 0), -2.6f, 10f, true, "fr"));
        }

        [Test]
        public void LandingLinesNoLongerFixKilometresPerHour()
        {
            foreach (var key in new[] { "EVENT_LANDED", "EVENT_HARD_LANDING" })
                for (int c = 0; c < 3; c++)
                {
                    Assert.That(T(key, c), Does.Contain("%s"), $"{key} ({Lang(c)}) : vitesse au choix");
                    Assert.That(T(key, c), Does.Not.Contain("km/h"), $"{key} ({Lang(c)}) fixe l'unité");
                }
        }

        [Test]
        public void LessonNumberReadsAsOneDotNumberAndName()
        {
            Assert.AreEqual("1 · Pré-vol et vent", TextFormat.LessonNumber("1. Pré-vol et vent"));
            Assert.AreEqual("10 · Brevet de pilote (examen)", TextFormat.LessonNumber("10. Brevet de pilote (examen)"));
            Assert.AreEqual("Sans numéro", TextFormat.LessonNumber("Sans numéro"));
            Assert.AreEqual("Leçon 1 · Pré-vol et vent : suis les consignes à l'écran.",
                T("LS_STARTED", 0).Replace("%s", TextFormat.LessonNumber("1. Pré-vol et vent")));
        }

        [Test]
        public void ApproachValuesCarryTheirUnitsOnce()
        {
            Assert.That(T("APP_VALUES", 0), Does.Contain("Descente %s m/s (max 2,5)"));
            Assert.That(T("APP_VALUES", 0), Does.Contain("dérive %s (max %s)"));
            Assert.That(T("APP_VALUES", 0), Does.Not.Contain("/ 2,5"));
            Assert.That(T("APP_VALUES", 1), Does.Contain("Sink %s m/s (max 2.5)"));
        }

        // ------------------------------------------------------------------ compétitions

        [Test]
        public void LevelMultiplierIsWrittenLikeTheSheet()
        {
            Assert.AreEqual("1", CompetitionCatalog.LevelMultText(AiLevel.Beginner, "fr"));
            Assert.AreEqual("1,5", CompetitionCatalog.LevelMultText(AiLevel.Confirmed, "fr"));
            Assert.AreEqual("1.5", CompetitionCatalog.LevelMultText(AiLevel.Confirmed, "en"));
            Assert.AreEqual("2", CompetitionCatalog.LevelMultText(AiLevel.Expert, "es"));
        }

        [Test]
        public void CompetitionTextsPointToTheRightPlaces()
        {
            Assert.That(T("CP_REG_NO_LICENCE", 0), Does.Contain("Défis › Compétitions"));
            Assert.That(T("CP_REG_NO_LICENCE", 0), Does.Not.Contain("Missions"));
            // v22 : le brevet est celui de la compétition (gabarit : nom du brevet, numéro de leçon).
            Assert.AreEqual("Brevet requis : %s (leçon %d à l'école)", T("CP_LICENCE_REQ", 0));
            Assert.That(T("CP_MENU_LEVEL", 0), Does.Contain("(pièces ×%s)"));
            Assert.That(T("CP_MENU_LEVEL", 0), Does.Contain("Niveau des IA : %s"));
            Assert.AreEqual("Les IA plus fortes rapportent plus.", T("CP_LEVEL_HINT", 0));
            Assert.That(T("CP_NEXT_LEVEL", 0), Does.Contain("%s").And.Contain("×%s"));
        }

        // ------------------------------------------------------------------ conseil de voile

        [Test]
        public void WingAdviceWhenNoOwnedWingFitsNamesAShopWing()
        {
            Assert.That(T("WING_TRY_SHOP", 0), Does.StartWith("aucune ne convient — essaie la %s à la boutique"));
            var inv = new Inventory { Coins = 1000 };
            var adv = GearAdvice.For(inv, 50f, 1500f);
            Assert.That(adv.WingFits, Is.False);
            Assert.That(adv.ShopWing, Is.Not.Null, "une voile de la boutique est proposée");
            Assert.That(ShopCatalog.Get(adv.ShopWing).IsWing, Is.True);
            bool anyCovers = false;
            foreach (var a in ShopCatalog.All)
                if (a.IsWing && 50f >= a.WindMinKmh && 50f <= a.WindMaxKmh) anyCovers = true;
            if (anyCovers)
                Assert.That(50f >= ShopCatalog.Get(adv.ShopWing).WindMinKmh && 50f <= ShopCatalog.Get(adv.ShopWing).WindMaxKmh,
                    "la voile proposée couvre le vent quand il en existe une");
        }

        [Test]
        public void WingAdviceNamesNoShopWingWhenOneFits()
        {
            var inv = new Inventory { Coins = 1000 };
            inv.Buy("wing_nanard_mini_m_origine");   // Mini : 14–46 km/h
            var adv = GearAdvice.For(inv, 40f, 1500f);
            Assert.That(adv.WingFits, Is.True);
            Assert.That(adv.ShopWing, Is.Null);
        }

        // ------------------------------------------------------------------ espagnol

        [Test]
        public void SpanishReserveIsAlwaysTheReserveParachute()
        {
            foreach (var kv in Table())
            {
                string es = kv.Value[2];
                Assert.That(es, Does.Not.Contain("emergencia"), kv.Key);
                Assert.That(Regex.IsMatch(es, "(?i)paraca[ií]das(?! de reserva)"), Is.False, $"{kv.Key} : « paracaídas » sans « de reserva »");
            }
        }

        [Test]
        public void SpanishFiguresAndTermsAreFixed()
        {
            Assert.That(T("WX_CROSS_DAY_SUMMARY", 2), Does.Contain("hacia 2900 m"));
            Assert.AreEqual("Arnés", T("FH_SHIFT", 2));
            Assert.AreEqual("Clima: %s", T("MS_FACT_WEATHER", 2));
        }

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
    }
}
