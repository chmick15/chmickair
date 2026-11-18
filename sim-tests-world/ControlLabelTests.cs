using System.Collections.Generic;
using System.IO;
using System.Text;
using ChMickair.Sim;
using NUnit.Framework;

// Libellés des commandes (v19, recommandation 6) : les aides affichent la touche du clavier ou celle de la manette
// (stick, gâchettes, RB, LB, X…) selon le dernier périphérique. Contrôle des textes des leçons 2 (gonflage), 3
// (décollage) et 5 (sellette), en mode manette, dans les trois langues, et de tous les jetons du fichier de textes.
namespace ChMickair.Sim.Tests
{
    [Category("Manette")]
    public class ControlLabelTests
    {
        static string Lower(char c) => char.ToUpperInvariant(c).ToString();   // libellé clavier US (test)

        static string Pad(string text, string lang = "fr") => ControlLabels.Resolve(text, true, lang, Lower);
        static string Kbd(string text, string lang = "fr") => ControlLabels.Resolve(text, false, lang, Lower);

        static string StringsPath
        {
            get
            {
                var d = new DirectoryInfo(System.AppContext.BaseDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "unity"))) d = d.Parent;
                return Path.Combine(d.FullName, "unity/ChMickair/Assets/StreamingAssets/i18n/strings.csv");
            }
        }

        /// <summary>Lecture du fichier de textes (champs entre guillemets, guillemets doublés, retours à la ligne).</summary>
        static Dictionary<string, string[]> LoadStrings()
        {
            var table = new Dictionary<string, string[]>();
            var text = File.ReadAllText(StringsPath, Encoding.UTF8);
            var fields = new List<string>();
            var cur = new StringBuilder();
            bool quoted = false, first = true;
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
                    if (!first && fields.Count >= 4 && fields[0].Length > 0) table[fields[0]] = new[] { fields[1], fields[2], fields[3] };
                    fields.Clear();
                    first = false;
                    continue;
                }
                cur.Append(c);
            }
            return table;
        }

        static string Text(Dictionary<string, string[]> t, string key, int lang) => t[key][lang];

        [Test]
        public void Keyboard_Rendering_IsUnchanged_ForNamedControls()
        {
            Assert.AreEqual("WASD : marcher", Kbd("{c:move|{k:w}{k:a}{k:s}{k:d}} : marcher"));
            Assert.AreEqual("Maj : courir", Kbd("{c:run|Maj} : courir"));
        }

        [Test]
        public void Pad_NamedControls_ShowThePadInput()
        {
            Assert.AreEqual("stick gauche : marcher", Pad("{c:move|{k:w}{k:a}{k:s}{k:d}} : marcher"));
            Assert.AreEqual("A : courir", Pad("{c:run|Maj} : courir"));
            Assert.AreEqual("stick gauche ↑ : courir et gonfler", Pad("{c:up|{k:w}} : courir et gonfler"));
            Assert.AreEqual("left stick ↑", Pad("{c:up|{k:w}}", "en"));
            Assert.AreEqual("stick izquierdo ← →", Pad("{c:shift|{k:q} / {k:e}}", "es"));
        }

        [Test]
        public void Pad_LetterTokens_UseTheRightButtons()
        {
            Assert.AreEqual("X", Pad("{k:e}"));                 // interagir, décoller : X
            Assert.AreEqual("LT", Pad("{k:a}"));
            Assert.AreEqual("RT", Pad("{k:d}"));
            Assert.AreEqual("LB", Pad("{k:b}"));
            Assert.AreEqual("Select + LB", Pad("{k:x}"));
            Assert.AreEqual("Select + ↓", Pad("{p:i}"));
            Assert.AreEqual("Select", Pad("{p:m}"));
            Assert.AreEqual("Y", Pad("{c:groundMenu|Tab}"));
            Assert.AreEqual("Start", Pad("{c:menu|Échap}"));
            Assert.AreEqual("A", Pad("{c:accept|Entrée}"));
            Assert.AreEqual("X", Pad("{c:fold|Espace}"));
            Assert.AreEqual("Select + B", Pad("{c:tip|?}"));
            Assert.AreEqual("gâchettes à fond", Pad("{c:fullBrakes|Maj}"));
        }

        [Test]
        public void Keyboard_Rendering_Of_PadTokens_IsTheKeyboardText()
        {
            Assert.AreEqual("Tab", Kbd("{c:groundMenu|Tab}"));
            Assert.AreEqual("E : décoller", Kbd("{c:interact|{k:e}} : décoller"));
        }

        static readonly string[] LessonKeys =
        {
            "LS_GONFLAGE_INFLATE", "LS_GONFLAGE_HOLD", "LS_LAUNCH", "LS_DECOLLAGE_STABLE", "LS_SELLETTE_LEFT", "LS_SELLETTE_RIGHT",
        };

        [Test]
        public void Lessons_2_3_5_InPadMode_NameTheStickNotTheWrongButton()
        {
            var t = LoadStrings();
            for (int lang = 0; lang < 3; lang++)
            {
                string code = new[] { "fr", "en", "es" }[lang];
                // Leçon 2 (gonflage) : courir et tenir la voile au-dessus = stick vers le haut (pas RB).
                foreach (var key in new[] { "LS_GONFLAGE_INFLATE", "LS_GONFLAGE_HOLD" })
                {
                    string s = Pad(Text(t, key, lang), code);
                    Assert.IsFalse(s.Contains("RB"), key + " (" + code + ") : RB n'est pas le stick : " + s);
                    Assert.IsTrue(s.Contains(code == "en" ? "left stick ↑" : code == "es" ? "stick izquierdo ↑" : "stick gauche ↑"),
                        key + " (" + code + ") : le stick vers le haut doit être nommé : " + s);
                }
                // Leçon 3 (décollage) : courir jusqu'au décollage, puis relâcher le stick vers le haut.
                foreach (var key in new[] { "LS_LAUNCH", "LS_DECOLLAGE_STABLE" })
                {
                    string s = Pad(Text(t, key, lang), code);
                    Assert.IsFalse(s.Contains("RB"), key + " (" + code + ") : " + s);
                    Assert.IsTrue(s.Contains("↑"), key + " (" + code + ") : le stick vers le haut doit être nommé : " + s);
                }
                // Leçon 5 (sellette) : stick gauche ← ou →, pas la touche X ni RB.
                string left = Pad(Text(t, "LS_SELLETTE_LEFT", lang), code);
                string right = Pad(Text(t, "LS_SELLETTE_RIGHT", lang), code);
                Assert.IsTrue(left.Contains("←"), "LS_SELLETTE_LEFT (" + code + ") : " + left);
                Assert.IsTrue(right.Contains("→"), "LS_SELLETTE_RIGHT (" + code + ") : " + right);
                foreach (var s in new[] { left, right })
                {
                    Assert.IsFalse(s.Contains(" X") || s.Contains("X ") || s.Contains("RB"), "la sellette n'est pas sur X : " + s);
                }
            }
        }

        [Test]
        public void EveryText_ResolvesCompletely_InBothModes()
        {
            var t = LoadStrings();
            foreach (var kv in t)
            {
                for (int lang = 0; lang < 3; lang++)
                {
                    string code = new[] { "fr", "en", "es" }[lang];
                    foreach (bool pad in new[] { false, true })
                    {
                        string s = ControlLabels.Resolve(kv.Value[lang], pad, code, Lower);
                        Assert.IsFalse(s.Contains("{c:"), kv.Key + " (" + code + ", pad=" + pad + ") : jeton {c:} non rendu : " + s);
                        Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(s, @"\{[kp]:[a-z]\}"),
                            kv.Key + " (" + code + ", pad=" + pad + ") : jeton {k:} non rendu : " + s);
                    }
                }
            }
        }

        [Test]
        public void PadNames_ExistInEveryLanguage()
        {
            foreach (var name in new[] { "move", "up", "shift", "shiftL", "shiftR", "look", "run", "brakes", "fullBrakes", "speedbar",
                                         "ears", "interact", "fold", "menu", "back", "accept", "groundMenu", "tip" })
                foreach (var lang in new[] { "fr", "en", "es" })
                    Assert.IsNotNull(ControlLabels.PadName(name, lang), name + " / " + lang);
        }
    }
}
