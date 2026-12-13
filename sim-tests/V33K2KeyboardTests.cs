using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// v33 (lot V33-COMMANDES-2) : clavier à l'écran pour la saisie à la manette (grille, curseur, édition du texte) et aide des
// commandes par périphérique ({kb:…} au clavier, {pad:…} à la manette ; aucun mot d'un autre périphérique).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V33K2KeyboardTests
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

        // Analyseur CSV minimal (guillemets, guillemets doublés, retours à la ligne dans les champs).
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
                if (c == ',') { fields.Add(cur.ToString()); cur.Length = 0; continue; }
                if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    fields.Add(cur.ToString());
                    cur.Length = 0;
                    rows.Add(fields);
                    fields = new List<string>();
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0 || fields.Count > 0) { fields.Add(cur.ToString()); rows.Add(fields); }
            return rows;
        }

        static readonly string[] Langs = { "fr", "en", "es" };
        static Func<char, string> Letter => ch => char.ToUpperInvariant(ch).ToString();

        static string Render(string key, int lang, bool pad) => ControlLabels.Resolve(Table()[key][lang], pad, Langs[lang], Letter);

        // ------------------------------------------------------------------ grille

        [Test]
        public void EveryLayoutHasDigitsLettersUnderscoreAndTheFiveControls()
        {
            foreach (KeyboardLayout layout in Enum.GetValues(typeof(KeyboardLayout)))
            {
                var m = new VirtualKeyboardModel(layout);
                Assert.AreEqual(VirtualKeyboardModel.RowCount, 5, layout.ToString());
                var digits = new StringBuilder();
                for (int k = 0; k < m.RowLength(0); k++) digits.Append(m.KeyAt(0, k).Char);
                Assert.AreEqual("1234567890", digits.ToString(), layout.ToString() + " : chiffres");
                Assert.True(VirtualKeyboardModel.CanType(layout, "kim_possible"), layout + " : « kim_possible » tapable");
                Assert.True(VirtualKeyboardModel.CanType(layout, "bicicleta"), layout + " : « bicicleta » tapable");
                Assert.True(VirtualKeyboardModel.CanType(layout, "bus_magique"), layout + " : « bus_magique » tapable");
                var last = new[] { VirtualKeyKind.Shift, VirtualKeyKind.Space, VirtualKeyKind.Backspace, VirtualKeyKind.Cancel, VirtualKeyKind.Ok };
                for (int k = 0; k < last.Length; k++)
                    Assert.AreEqual(last[k], m.KeyAt(4, k).Kind, layout + " : commande " + k);
                bool underscore = false;
                for (int k = 0; k < m.RowLength(3); k++)
                    if (m.KeyAt(3, k).Char == '_') underscore = true;
                Assert.True(underscore, layout + " : « _ » sur la grille (les codes en contiennent)");
            }
        }

        [Test]
        public void LayoutFollowsTheLanguage()
        {
            Assert.AreEqual(KeyboardLayout.Azerty, VirtualKeyboardModel.LayoutFor("fr"));
            Assert.AreEqual(KeyboardLayout.Qwerty, VirtualKeyboardModel.LayoutFor("en"));
            Assert.AreEqual(KeyboardLayout.QwertySpanish, VirtualKeyboardModel.LayoutFor("es"));
            var azerty = new VirtualKeyboardModel(KeyboardLayout.Azerty);
            Assert.AreEqual("azertyuiop", Row(azerty, 1));
            Assert.AreEqual("qsdfghjklm", Row(azerty, 2));
            var qwerty = new VirtualKeyboardModel(KeyboardLayout.Qwerty);
            Assert.AreEqual("qwertyuiop", Row(qwerty, 1));
            Assert.AreEqual("asdfghjkl", Row(qwerty, 2));
        }

        static string Row(VirtualKeyboardModel m, int row)
        {
            var sb = new StringBuilder();
            for (int k = 0; k < m.RowLength(row); k++) sb.Append(m.KeyAt(row, k).Char);
            return sb.ToString();
        }

        [Test]
        public void FrenchNamesWithAccentsCanBeTypedOnAzerty()
        {
            Assert.True(VirtualKeyboardModel.CanType(KeyboardLayout.Azerty, "Anaïs"));
            Assert.True(VirtualKeyboardModel.CanType(KeyboardLayout.Azerty, "Chloé"));
            Assert.True(VirtualKeyboardModel.CanType(KeyboardLayout.QwertySpanish, "José"));
            Assert.False(VirtualKeyboardModel.CanType(KeyboardLayout.Qwerty, "ç"), "pas de ç en QWERTY");
        }

        [Test]
        public void CursorStartsOnTheFirstLetterAndStaysInsideTheRow()
        {
            var m = new VirtualKeyboardModel(KeyboardLayout.Azerty);
            Assert.AreEqual('a', m.Current.Char, "départ : première lettre");
            m.Move(0, -1);
            Assert.AreEqual(0, m.Col, "gauche au bord : reste");
            m.Move(0, 100);
            Assert.AreEqual(m.RowLength(1) - 1, m.Col, "droite : dernière case de la rangée");
            m.Move(-100, 0);
            Assert.AreEqual(0, m.Row, "haut : chiffres, sans dépasser la grille");
            m.Move(100, 0);
            Assert.AreEqual(VirtualKeyboardModel.RowCount - 1, m.Row, "bas : commandes");
        }

        [Test]
        public void VerticalMoveKeepsTheColumnWhenTheRowIsLongEnough()
        {
            var m = new VirtualKeyboardModel(KeyboardLayout.Qwerty);
            m.Select(1, 4);   // « t » de qwerty
            m.Move(1, 0);
            Assert.AreEqual(2, m.Row);
            Assert.AreEqual(4, m.Col);
            Assert.AreEqual('g', m.Current.Char, "même colonne, rangée suivante (a s d f g…)");
            m.Select(3, 8);   // rangée 3 de qwerty : 9 touches (zxcvbnm _ -), la dernière est «-»
            Assert.AreEqual('-', m.Current.Char);
            m.Move(1, 0);
            Assert.AreEqual(4, m.Row);
            Assert.AreEqual(4, m.Col, "rangée des commandes plus courte : ramené sur la dernière case (Valider)");
            Assert.AreEqual(VirtualKeyKind.Ok, m.Current.Kind);
        }

        // ------------------------------------------------------------------ édition

        [Test]
        public void TapTypesLowercaseThenUppercaseAfterShift()
        {
            var m = new VirtualKeyboardModel(KeyboardLayout.Qwerty);   // le curseur part de « q »
            Assert.AreEqual(VirtualKeyAction.Insert, m.Tap("", 0, out var r1));
            Assert.AreEqual("q", r1);
            Assert.AreEqual(VirtualKeyAction.ToggleShift, m.ToggleShift());
            Assert.True(m.Upper);
            m.Tap("q", 0, out var r2);
            Assert.AreEqual("qQ", r2, "majuscule après Maj");
            m.ToggleShift();
            Assert.False(m.Upper, "une seconde bascule revient aux minuscules");
        }

        [Test]
        public void ShiftAlsoTurnsAccentedLettersUpper()
        {
            var m = new VirtualKeyboardModel(KeyboardLayout.Azerty);
            m.Select(3, 0);   // « w » : rangée 3, première lettre
            m.ToggleShift();
            Assert.AreEqual("W", ToText(m, ""));
            m.Select(3, 2);   // « c »
            Assert.AreEqual("C", ToText(m, ""));
            m.Select(3, 6);   // « é » : première touche accentuée
            Assert.AreEqual('é', m.Current.Char);
            Assert.AreEqual("É", ToText(m, ""), "É en majuscule");
        }

        static string ToText(VirtualKeyboardModel m, string text)
        {
            m.Tap(text, 0, out var r);
            return r;
        }

        [Test]
        public void MaxLengthStopsTheTextAtTheFieldLimit()
        {
            var m = new VirtualKeyboardModel(KeyboardLayout.Qwerty);
            string text = "abcdefghijklmnop";   // 16 caractères : la limite du nom de pilote
            var action = m.Tap(text, 16, out var result);
            Assert.AreEqual(VirtualKeyAction.Insert, action, "l'action reste une saisie");
            Assert.AreEqual(text, result, "rien de plus à 16 caractères");
            Assert.AreEqual("abcd", TextEntryEdit.Insert("abc", 'd', 0), "sans limite (0) : ajout");
        }

        [Test]
        public void BackspaceRemovesTheLastCharacterAndSpaceAndSymbolsAreInserted()
        {
            var m = new VirtualKeyboardModel(KeyboardLayout.Qwerty);
            Assert.AreEqual(VirtualKeyAction.Backspace, m.Backspace("kim_", out var r1));
            Assert.AreEqual("kim", r1);
            Assert.AreEqual("", TextEntryEdit.Backspace(""), "effacer un texte vide : rien");
            m.Select(4, 1);   // Espace
            m.Tap("kim", 0, out var r2);
            Assert.AreEqual("kim ", r2);
            m.Select(3, 8);   // « - »
            Assert.AreEqual('-', m.Current.Char);
            m.Select(3, 7);   // « _ » de qwerty (zxcvbnm _ -)
            Assert.AreEqual('_', m.Current.Char);
            m.Tap("kim", 0, out var r3);
            Assert.AreEqual("kim_", r3);
        }

        [Test]
        public void ControlKeysReturnTheirAction()
        {
            var m = new VirtualKeyboardModel(KeyboardLayout.Qwerty);
            m.Select(4, 3);
            Assert.AreEqual(VirtualKeyAction.Cancel, m.Tap("abc", 0, out var r1));
            Assert.AreEqual("abc", r1, "annuler ne touche pas au texte");
            m.Select(4, 4);
            Assert.AreEqual(VirtualKeyAction.Ok, m.Tap("abc", 0, out var r2));
            Assert.AreEqual(VirtualKeyAction.Ok, VirtualKeyboardModel.Validate(), "Start valide");
        }

        [Test]
        public void ClickOnAKeyWorksLikeTheCursor()
        {
            var m = new VirtualKeyboardModel(KeyboardLayout.Azerty);
            Assert.False(m.Select(5, 0), "rangée inexistante : refusé");
            Assert.False(m.Select(0, 10), "colonne inexistante : refusé");
            Assert.True(m.Select(2, 1));
            Assert.AreEqual('s', m.Current.Char);
        }

        // ------------------------------------------------------------------ aide par périphérique

        [Test]
        public void KbAndPadBlocksShowOnlyTheirOwnDevice()
        {
            string text = "a{kb:(clavier {k:w})}b{pad:(manette {k:w})}c";
            Assert.AreEqual("a(clavier W)bc", ControlLabels.Resolve(text, false, "fr", Letter));
            Assert.AreEqual("ab(manette RB)c", ControlLabels.Resolve(text, true, "fr", Letter));
        }

        static readonly string[] HelpKeys =
        {
            "MENU_CONTROLS", "MENU_CONTROLS_GROUND", "MENU_CONTROLS_FLIGHT", "MENU_CONTROLS_MENUS", "MENU_CONTROLS_COMP",
            "MENU_NAV", "MENU_FOOTER", "GA_HINT", "PREVIEW_HINT", "MINIMAP_SHOWN", "MINIMAP_HIDDEN",
            "HELP_HIKE", "HELP_RIDE", "HELP_FLIGHT", "HELP_FLIGHT_INFLATE", "HELP_SPREAD", "HELP_LANDED", "HELP_LANDED_NO",
            "HELP_ABORTED", "HELP_CRASH", "HELP_CRASH_LOWER", "HELP_COBRA", "HELP_MIN", "HELP_COLLAPSES", "HELP_RESCUE_KEY",
            "V33K_DIALOG_HINT", "TITLE_HELP_KEY", "VIEW_HINT", "MAP_HINT", "MAP_WP_HINT", "PROMPT_TRAVEL",
        };

        // Mots propres au clavier (ne doivent pas apparaître à la manette) et à la manette (pas au clavier).
        static readonly Regex[] KeyboardOnly =
        {
            new Regex(@"\b(Alt|Ctrl|Échap|Entrée|Esc|Intro|Enter|Espace|Espacio|Space|Maj|Mayús|Shift|Tab|molette|wheel|rueda|pavé|keypad|teclado|flèche|flèches|Flèches|arrows|Arrows|Flechas|flechas|souris|Souris|mouse|Mouse|ratón|Ratón|AZERTY|QWERTY|touches|keys|teclas)\b"),
            new Regex(@"=/−"),
        };
        static readonly Regex[] PadOnly =
        {
            new Regex(@"\b(stick|Stick|manette|Manette|gamepad|Gamepad|mando|Mando|gâchettes?|gatillos?|triggers?|Start\b|Select \+|LT|RT|LB|RB|croix|Croix|cruceta|Cruceta|D-pad)"),
        };

        [Test]
        public void PadLinesShowNoKeyboardWordAndKeyboardLinesNoPadWord()
        {
            foreach (var key in HelpKeys)
                for (int lang = 0; lang < 3; lang++)
                {
                    string pad = Render(key, lang, true);
                    string kb = Render(key, lang, false);
                    foreach (var rx in KeyboardOnly)
                        Assert.False(rx.IsMatch(pad), $"{key} ({Langs[lang]}) : mot clavier à la manette : {pad}");
                    foreach (var rx in PadOnly)
                        Assert.False(rx.IsMatch(kb), $"{key} ({Langs[lang]}) : mot manette au clavier : {kb}");
                }
        }

        [Test]
        public void ControlCardsKeepTheirContentPerDevice()
        {
            // Aide à pied : le regard garde la souris au clavier, le stick droit à la manette.
            StringAssert.Contains("pavé 8 2 4 6", Render("MENU_CONTROLS", 0, false));
            StringAssert.Contains("stick droit", Render("MENU_CONTROLS", 0, true));
            // En vol : la molette et Ctrl ne restent qu'au clavier, la gâchette à la manette.
            StringAssert.Contains("Ctrl + molette", Render("MENU_CONTROLS_FLIGHT", 0, false));
            StringAssert.DoesNotContain("molette", Render("MENU_CONTROLS_FLIGHT", 0, true));
            StringAssert.Contains("LT + RT", Render("MENU_CONTROLS_FLIGHT", 0, true));
            // Menus : Flèches au clavier, croix ou stick à la manette ; B ferme à la manette seulement.
            StringAssert.Contains("Flèches", Render("MENU_CONTROLS_MENUS", 0, false));
            StringAssert.Contains("Croix ou stick", Render("MENU_CONTROLS_MENUS", 0, true));
            StringAssert.Contains("B : fermer", Render("MENU_CONTROLS_MENUS", 0, true));
            StringAssert.DoesNotContain("B", Render("MENU_CONTROLS_MENUS", 0, false).Replace("Échap", ""));
            // Au sol : Tab au clavier, Y à la manette (le texte « Tab ou Y » ne doit plus apparaître).
            StringAssert.Contains("Tab", Render("MENU_CONTROLS_GROUND", 0, false));
            StringAssert.Contains("Y : menu", Render("MENU_CONTROLS_GROUND", 0, true));
        }

        [Test]
        public void InterfaceKeyIsSelectUpWithThePadNotStart()
        {
            Assert.AreEqual("Select + ↑", ControlLabels.PadLetter('h'));
            Assert.AreEqual("Start", ControlLabels.Resolve("{c:menu|Échap}", true, "fr", Letter));
        }
    }
}
