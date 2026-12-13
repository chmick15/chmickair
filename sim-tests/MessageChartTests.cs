using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Charte des messages (chantier 2, UI/UX) : zones sans chevauchement, priorité (la sécurité remplace l'aide, jamais l'inverse),
// clés de message présentes en fr / en / es, aucun message brut (texte = clé), aucune taille de police géante codée en dur.
// Lit strings.csv et les sources Unity (mêmes fichiers que le jeu) : rien n'est recopié.
namespace ChMickair.Sim.Tests
{
    public class MessageChartTests
    {
        static string Assets => Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", ".."));
        static string Scripts => Path.Combine(Assets, "Scripts");

        // ------------------------------------------------------------------ zones

        [Test]
        public void FlightZones_DoNotOverlap_UnlessOneSilencesTheOther()
        {
            var bad = MessageZones.Conflicts(MessageZones.Flight());
            Assert.That(bad, Is.Empty, "zones en conflit (vol) : " + string.Join(", ", bad.Select(p => p.A + " × " + p.B)));
        }

        [Test]
        public void HikeZones_DoNotOverlap_UnlessOneSilencesTheOther()
        {
            var bad = MessageZones.Conflicts(MessageZones.Hike());
            Assert.That(bad, Is.Empty, "zones en conflit (à pied) : " + string.Join(", ", bad.Select(p => p.A + " × " + p.B)));
        }

        [Test]
        public void FlightZones_StayInsideTheScreen()
        {
            foreach (var z in MessageZones.Flight().Concat(MessageZones.Hike()))
            {
                Assert.GreaterOrEqual(z.Box.X, 0f, z.Name);
                Assert.GreaterOrEqual(z.Box.Y, 0f, z.Name);
                Assert.LessOrEqual(z.Box.Right, MessageZones.RefW, z.Name);
                Assert.LessOrEqual(z.Box.Bottom, MessageZones.RefH, z.Name);
            }
        }

        [Test]
        public void TipAndProgress_ShareTheCentre_ButNeverShowTogether()
        {
            // Le conseil et la progression se recouvrent par construction : la progression fait taire le conseil.
            var z = MessageZones.Flight();
            var tip = z.First(r => r.Role == MessageRole.Tip).Box;
            var prog = z.First(r => r.Role == MessageRole.Progress).Box;
            Assert.IsTrue(HudLayout.Overlaps(tip, prog));
            Assert.IsTrue(MessageArbiter.Suppresses(MessageRole.Progress, MessageRole.Tip));
            Assert.IsFalse(MessageArbiter.Resolve(ActiveRoles.Tip | ActiveRoles.Progress).HasFlag(ActiveRoles.Tip));
        }

        [Test]
        public void ProgressZone_IsAlone_AboveTheKeysRow_WithADefaultGap()
        {
            var z = MessageZones.Flight();
            var keys = z.First(r => r.Name == "Touches").Box;
            var prog = z.First(r => r.Role == MessageRole.Progress).Box;
            Assert.AreEqual(MessageZones.Default, keys.Y - prog.Bottom, 0.01f, "16 px entre la progression et la rangée des touches");
            Assert.IsFalse(HudLayout.Overlaps(keys, prog, 0f));
        }

        [Test]
        public void ZoneValues_FollowTheEightPixelGrid()
        {
            Assert.AreEqual(new[] { 8f, 16f, 32f }, new[] { MessageZones.Tight, MessageZones.Default, MessageZones.Section });
            var vals = new[] { MessageZones.KeysBottom, MessageZones.KeysHeight, MessageZones.ProgressBottom, MessageZones.ProgressHeight,
                               MessageZones.TipBottomFlight, MessageZones.TipBottomHike, MessageZones.TipHeight, MessageZones.ToastBottomFlight,
                               MessageZones.ToastBottomHike, MessageZones.ToastHeight, MessageZones.FlightEventTop, MessageZones.FlightEventHeight,
                               MessageZones.StackGap, MessageZones.HelpHeight, MessageZones.StatusHeight };
            foreach (float v in vals) Assert.AreEqual(0f, v % 8f, 0.001f, v + " n'est pas un multiple de 8");
        }

        [Test]
        public void Padding_FollowsTheTextSize()
        {
            Assert.AreEqual(8f, MessageZones.PaddingFor(18f));
            Assert.AreEqual(16f, MessageZones.PaddingFor(30f));
            Assert.AreEqual(40f, MessageZones.BlockHeight(8f, 18f, 40f, 160f), "bornée par le minimum");
            Assert.AreEqual(160f, MessageZones.BlockHeight(400f, 18f, 40f, 160f), "bornée par le maximum");
        }

        // ------------------------------------------------------------------ priorité

        [Test]
        public void Safety_SilencesHintsAndTips()
        {
            var shown = MessageArbiter.Resolve(ActiveRoles.Safety | ActiveRoles.KeyHint | ActiveRoles.Tip | ActiveRoles.Toast | ActiveRoles.FlightEvent);
            Assert.IsTrue(shown.HasFlag(ActiveRoles.Safety));
            Assert.IsFalse(shown.HasFlag(ActiveRoles.KeyHint), "l'aide contextuelle cède à la sécurité");
            Assert.IsFalse(shown.HasFlag(ActiveRoles.Tip), "le conseil cède à la sécurité");
            Assert.IsTrue(shown.HasFlag(ActiveRoles.FlightEvent), "l'événement de vol a sa zone");
            Assert.IsTrue(shown.HasFlag(ActiveRoles.Toast), "le ramassage a sa zone");
        }

        [Test]
        public void Hints_NeverSilenceSafety_OrAnythingHigher()
        {
            foreach (MessageRole lower in new[] { MessageRole.KeyHint, MessageRole.Tip, MessageRole.Toast })
                foreach (MessageRole higher in Enum.GetValues(typeof(MessageRole)))
                    if (MessageArbiter.Priority(higher) > MessageArbiter.Priority(lower))
                        Assert.IsFalse(MessageArbiter.Suppresses(lower, higher), lower + " ne doit pas faire taire " + higher);
            Assert.IsTrue(MessageArbiter.Allowed(MessageRole.Safety, ActiveRoles.KeyHint | ActiveRoles.Tip | ActiveRoles.Progress));
        }

        [Test]
        public void Suppression_IsAlwaysFromHigherToLowerPriority()
        {
            foreach (MessageRole a in Enum.GetValues(typeof(MessageRole)))
                foreach (MessageRole b in Enum.GetValues(typeof(MessageRole)))
                    if (MessageArbiter.Suppresses(a, b))
                    {
                        Assert.Greater(MessageArbiter.Priority(a), MessageArbiter.Priority(b));
                        Assert.IsFalse(MessageArbiter.Suppresses(b, a), "pas de suppression réciproque");
                    }
        }

        [Test]
        public void KeyHint_StaysVisibleDuringProgress()
        {
            // La touche « Espace maintenu : plus vite » (rangée du bas) accompagne la progression du pliage.
            Assert.IsTrue(MessageArbiter.Resolve(ActiveRoles.Progress | ActiveRoles.KeyHint).HasFlag(ActiveRoles.KeyHint));
        }

        // ------------------------------------------------------------------ chaînes (fr / en / es)

        /// <summary>Clés des messages éphémères de l'écran de jeu qu'aucune recherche de source ne trouverait (choisies dans un tableau).</summary>
        static readonly string[] CatalogKeys =
        {
            "PROGRESS_SPREAD", "PROGRESS_FOLD", "PROGRESS_RIGHT",
            "V33E_PROMPT_SPREADING", "V33E_PROMPT_FOLDING", "V33E_PROMPT_READY", "V33E_PROMPT_LANDED",
            "V33T_PROMPT_KILL", "V33T_PROMPT_RUN_OR_KILL",
            "HELP_SPREAD", "HELP_FOLDING", "HELP_FLIGHT", "HELP_FLIGHT_INFLATE", "HELP_RESCUE", "HELP_LANDED", "HELP_LANDED_NO",
            "FH_RESCUE", "FH_BIG_EARS", "FH_COLLAPSED", "FH_STALLED", "FH_COLLAPSE_LEFT", "FH_COLLAPSE_RIGHT",
            "ALERT_SINK", "ADVICE_TAG", "EVENT_LANDED", "EVENT_HARD_LANDING", "EVENT_TREE", "EVENT_COLLAPSE", "EVENT_TAKEOFF",
        };

        static Dictionary<string, List<string>> LoadStrings()
        {
            var path = Path.Combine(Assets, "StreamingAssets", "i18n", "strings.csv");
            var d = new Dictionary<string, List<string>>();
            foreach (var r in ParseCsv(File.ReadAllText(path, Encoding.UTF8))) d[r[0]] = r;
            return d;
        }

        static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var fields = new List<string>();
            var cur = new StringBuilder();
            bool q = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (q)
                {
                    if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; } else q = false; }
                    else cur.Append(c);
                    continue;
                }
                if (c == '"') { q = true; continue; }
                if (c == ',') { fields.Add(cur.ToString()); cur.Clear(); continue; }
                if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    fields.Add(cur.ToString()); cur.Clear();
                    if (fields.Count > 1 || fields[0].Length > 0) rows.Add(new List<string>(fields));
                    fields.Clear();
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0 || fields.Count > 0) { fields.Add(cur.ToString()); rows.Add(fields); }
            return rows;
        }

        /// <summary>Toutes les clés de message trouvées dans les sources : Raise("…"), Message/Pickup/Advice(Loc|PlayTexts.Get("…")),
        /// et les familles de textes du HUD (PROGRESS_, HELP_, EVENT_, ALERT_, FH_, APP_, GA_, REC_, ADVICE_, V33E_PROMPT_, V33T_PROMPT_).</summary>
        static SortedSet<string> ScanSourceKeys()
        {
            var keys = new SortedSet<string>(CatalogKeys);
            var rx1 = new Regex("Raise\\(\\s*\"([A-Z0-9_]+)\"");
            var rx2 = new Regex("(?:Message|Pickup|Advice)\\(\\s*(?:PlayTexts|Loc)\\.(?:Get|F)\\(\\s*\"([A-Z0-9_]+)\"");
            var rx3 = new Regex("(?:Loc|PlayTexts)\\.(?:Get|F)\\(\\s*\"((?:PROGRESS|HELP|EVENT|ALERT|FH|APP|GA|REC|ADVICE|V33E_PROMPT|V33T_PROMPT)_[A-Z0-9_]*)\"");
            foreach (var f in Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories))
            {
                string s = File.ReadAllText(f, Encoding.UTF8);
                foreach (var rx in new[] { rx1, rx2, rx3 })
                    foreach (Match m in rx.Matches(s)) keys.Add(m.Groups[1].Value);
            }
            return keys;
        }

        [Test]
        public void EveryMessageKey_ExistsInThreeLanguages()
        {
            var table = LoadStrings();
            var keys = ScanSourceKeys();
            Assert.Greater(keys.Count, 60, "la recherche dans les sources doit trouver les messages");
            var bad = new List<string>();
            foreach (var k in keys)
            {
                if (!table.TryGetValue(k, out var r) || r.Count < 4) { bad.Add(k + " (absente)"); continue; }
                for (int c = 1; c <= 3; c++)
                    if (string.IsNullOrWhiteSpace(r[c])) bad.Add(k + " (colonne " + c + " vide)");
            }
            Assert.That(bad, Is.Empty, "clés de message sans traduction : " + string.Join(", ", bad));
        }

        [Test]
        public void NoMessage_IsItsOwnKey_AndEnglishDiffersFromFrench()
        {
            // Un texte égal à sa clé est un texte brut ; en, es et fr identiques seraient une traduction oubliée (sauf noms propres courts).
            var table = LoadStrings();
            var bad = new List<string>();
            foreach (var k in ScanSourceKeys())
            {
                if (!table.TryGetValue(k, out var r) || r.Count < 4) continue;
                for (int c = 1; c <= 3; c++) if (r[c].Trim() == k) bad.Add(k + " (colonne " + c + " = la clé)");
                if (r[1].Length > 24 && r[1] == r[2] && !r[1].Contains("{")) bad.Add(k + " (fr = en)");
            }
            Assert.That(bad, Is.Empty, string.Join(", ", bad));
        }

        [Test]
        public void ProgressTexts_FitTheirZone_InEveryLanguage()
        {
            // Zone de progression : 624 px, texte de 24 px (≈ 14 px par caractère au plus, « 100 % » compris) : 40 caractères au plus.
            var table = LoadStrings();
            foreach (var k in new[] { "PROGRESS_SPREAD", "PROGRESS_FOLD", "PROGRESS_RIGHT" })
                for (int c = 1; c <= 3; c++)
                {
                    string t = table[k][c].Replace("%d", "100").Replace("%%", "%");
                    Assert.LessOrEqual(t.Length, 40, k + " colonne " + c + " : « " + t + " » dépasse la zone de progression");
                }
        }

        [Test]
        public void KeyRowHints_AreShortEnough_ForTheirPill()
        {
            // Rangée des touches : une pastille « touche : action », action de 36 caractères au plus (une ligne, jamais tronquée).
            var table = LoadStrings();
            foreach (var k in new[] { "V33E_PROMPT_SPREADING", "V33E_PROMPT_FOLDING" })
                for (int c = 1; c <= 3; c++)
                {
                    string t = Regex.Replace(table[k][c], "\\{c:[A-Za-z]+\\|([^}]*)\\}", "$1");
                    Assert.LessOrEqual(t.Length, 40, k + " colonne " + c + " : « " + t + " »");
                    Assert.IsFalse(t.Contains("…"), k + " ne répète plus la progression (« Pliage… ») : elle est au centre");
                }
        }

        // ------------------------------------------------------------------ pas de taille géante codée en dur

        [Test]
        public void NoHardCodedGiantFontSize_InHudAndMenus()
        {
            var rx = new Regex("fontSize(?:Max)?\\s*=\\s*([0-9]+(?:\\.[0-9]+)?)f?\\s*;");
            var bad = new List<string>();
            foreach (var dir in new[] { "Play", "UI", "Missions", "Competition" })
            {
                string d = Path.Combine(Scripts, "Game", dir);
                if (!Directory.Exists(d)) continue;
                foreach (var f in Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories))
                    foreach (Match m in rx.Matches(File.ReadAllText(f, Encoding.UTF8)))
                        if (float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) > 48f)
                            bad.Add(Path.GetFileName(f) + " : " + m.Value);
            }
            Assert.That(bad, Is.Empty, "taille de police géante codée en dur : " + string.Join(", ", bad));
        }
    }
}
