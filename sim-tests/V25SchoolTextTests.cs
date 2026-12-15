using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

// v25.2 : aucun texte de l'école (et des leçons) n'affiche de jeton non remplacé : « {pilote} », « %s », « PILOT_NAME ».
// Lit strings.csv (même fichier que l'interface) et rend chaque texte comme le jeu : nom du pilote (PilotProfile.Fill),
// puis arguments de format. Vérifie aussi les noms des pilotes IA de compétition (Chus et Nieves au circuit).
namespace ChMickair.Sim.Tests
{
    [Category("V25")]
    public class V25SchoolTextTests
    {
        const string PilotSample = "Zoé";
        static string CsvPath => Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv");

        /// <summary>Nombre d'arguments de format que l'école (et la leçon) passe à chaque clé qui en contient.</summary>
        static readonly Dictionary<string, int> FormatArgs = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "SCH_OFFER_FIRST", 1 }, { "SCH_OFFER_NEXT", 1 }, { "SCH_OFFER_RETRY", 1 }, { "SCH_ADVICE", 1 },
            { "SCH_IN_FLIGHT_NEXT", 1 }, { "SCH_BTN_YES_NEXT", 1 }, { "SCH_BTN_YES_RETRY", 1 }, { "SCH_LESSON_ROW", 2 },
            { "SCH_STARTED", 1 }, { "SCH_RES_PASSED", 1 }, { "SCH_RES_LICENCE", 1 }, { "SCH_RES_NEXT", 2 }, { "SCH_RES_LOCKED", 2 },
            { "LS_FAILED", 1 }, { "LS_PASSED_LICENCE", 1 }, { "LS_STARTED", 1 }, { "LS_HUD_STEP", 2 }, { "LS_PAID", 1 },
            { "LS_NEED_LESSON", 1 }, { "LS_NEED_FLIGHTS", 3 }, { "LS_NEXT", 1 }, { "LS_NEED_HEIGHT", 2 },
        };

        static readonly Regex Placeholder = new Regex(@"%[.\d]*[sdf]");
        // Jeton de texte non rendu : {mot} (les jetons de touches {k:x}, {p:x}, {c:nom|…} sont rendus par ControlLabels).
        static readonly Regex LeftoverBrace = new Regex(@"\{(?!k:|p:|c:)[^{}]*\}");
        // Nom de variable en majuscules, comme PILOT_NAME.
        static readonly Regex LeftoverIdentifier = new Regex(@"\b[A-Z]{2,}_[A-Z_]+\b");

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

        /// <summary>Texte rendu comme à l'écran : nom du pilote, puis arguments de format (valeur factice « X »).
        /// Renvoie null si le nombre d'arguments ne correspond pas à celui déclaré.</summary>
        static string Render(string key, int col, out int placeholders)
        {
            string s = PilotProfile.Fill(Table()[key][col], PilotSample);
            placeholders = Placeholder.Matches(s).Count;
            return Placeholder.Replace(s, "X");
        }

        [Test]
        public void TextesDeLEcoleSontTousRemplis()
        {
            var problems = new List<string>();
            foreach (var key in Table().Keys)
            {
                if (!(key.StartsWith("SCH_", StringComparison.Ordinal) || key.StartsWith("LS_", StringComparison.Ordinal)
                      || key == "LESSON_TIP_HINT")) continue;
                for (int col = 0; col < 3; col++)
                {
                    string raw = Table()[key][col];
                    if (raw.Contains("%") && !FormatArgs.ContainsKey(key))
                    {
                        problems.Add(key + " : format sans nombre d'arguments déclaré");
                        break;
                    }
                    string shown = Render(key, col, out int placeholders);
                    if (FormatArgs.TryGetValue(key, out int args) && placeholders != args)
                        problems.Add(key + " [" + col + "] : " + placeholders + " arguments au lieu de " + args);
                    if (shown.Contains("%")) problems.Add(key + " [" + col + "] : « % » restant");
                    if (shown.Contains("{pilote}")) problems.Add(key + " [" + col + "] : {pilote} restant");
                    foreach (Match m in LeftoverBrace.Matches(shown)) problems.Add(key + " [" + col + "] : jeton " + m.Value);
                    foreach (Match m in LeftoverIdentifier.Matches(shown)) problems.Add(key + " [" + col + "] : nom de variable " + m.Value);
                }
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void LaLeconUnDisZoeEtNonLeJeton()
        {
            // Julien propose la leçon 1 à la première rencontre : le nom saisi doit remplacer le jeton (v25.2).
            string shown = PilotProfile.Fill(Table()["SCH_OFFER_FIRST"][0], PilotSample);
            StringAssert.StartsWith("Salut Zoé ! Julien ici.", shown);
            StringAssert.DoesNotContain("{pilote}", shown);
            StringAssert.StartsWith("Hi Zoé, Julien here.", PilotProfile.Fill(Table()["SCH_OFFER_FIRST"][1], PilotSample));
            StringAssert.StartsWith("Hola Zoé, soy Julien.", PilotProfile.Fill(Table()["SCH_OFFER_FIRST"][2], PilotSample));
        }

        [Test]
        public void LaLecon1DitDeTuerLaVoileAuxFreinsAFond()
        {
            // Consigne (non condition de fin) : freins à fond, Maj, dans les trois langues ; la touche Maj est un jeton de commande.
            StringAssert.Contains("{k:s} + {c:fullBrakes|Maj}", Table()["LS_PREVOL_BRIEF"][0]);
            StringAssert.Contains("{k:s} + {c:fullBrakes|Shift}", Table()["LS_PREVOL_BRIEF"][1]);
            StringAssert.Contains("{k:s} + {c:fullBrakes|Mayús}", Table()["LS_PREVOL_BRIEF"][2]);
        }

        [Test]
        public void FreinsAFondSeDisentSPlusMajAuClavier()
        {
            // v27 : Maj seule ne freine pas (il faut une touche de frein : S = les deux). Au clavier, le texte dit « S + Maj » ;
            // à la manette, le jeton {c:brakesBoth|…} donne « LT + RT » et ne laisse aucun nom de touche clavier.
            string[] langs = { "fr", "en", "es" };
            string[] combo = { "S + Maj", "S + Shift", "S + Mayús" };
            string[] bare = { "Maj", "Shift", "Mayús" };
            Func<char, string> letter = ch => char.ToUpperInvariant(ch).ToString();
            foreach (var key in new[] { "LS_GONFLAGE_KILL", "LS_GONFLAGE_BRIEF", "HELP_FLIGHT", "MENU_CONTROLS_FLIGHT" })
                for (int c = 0; c < 3; c++)
                {
                    string kb = ControlLabels.Resolve(Table()[key][c], false, langs[c], letter);
                    StringAssert.Contains(combo[c], kb, $"{key} ({langs[c]}) : clavier");
                    string pad = ControlLabels.Resolve(Table()[key][c], true, langs[c], letter);
                    StringAssert.Contains("LT + RT", pad, $"{key} ({langs[c]}) : manette");
                    foreach (var word in bare)
                        Assert.That(pad, Does.Not.Contain(word), $"{key} ({langs[c]}) garde « {word} » avec la manette");
                }
        }

        [Test]
        public void PseudonymeNettoyeAvantRemplacement()
        {
            Assert.AreEqual("Salut Zoé !", PilotProfile.Fill("Salut {pilote} !", "  Zoé  "));
            Assert.AreEqual("Salut Pilote !", PilotProfile.Fill("Salut {pilote} !", ""));
            Assert.AreEqual("Sans jeton", PilotProfile.Fill("Sans jeton", "Zoé"));
        }

        [Test]
        public void PilotesIADeCompetitionNomsDistincts()
        {
            var names = CompetitionCatalog.PilotNames;
            Assert.That(new HashSet<string>(names).Count, Is.EqualTo(names.Length), "noms distincts");
            CollectionAssert.Contains(names, "Chus");
            CollectionAssert.Contains(names, "Nieves");
            CollectionAssert.DoesNotContain(names, "Théo", "Théo est le vendeur de la boutique");
            foreach (var n in names) Assert.That(n.Length, Is.LessThanOrEqualTo(PilotProfile.MaxNameLength));
        }
    }
}
