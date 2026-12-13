using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;

// V33-RETRY-POSE (2026-12-07), demandes du client : (1) invites de la voile au sol : la voile se tue (S+Maj, LT+RT) avant
// d'être pliée ; (2) conseil à la reprise : chaque leçon, niveau de stage et défi × cause d'échec a un conseil non vide,
// traduit (fr, en, es).
namespace ChMickair.Sim.Tests
{
    public class V33RetryAdviceTests
    {
        static Dictionary<string, string[]> _csv;

        /// <summary>strings.csv lu en vrai CSV (guillemets, virgules dans les textes) : clé → (fr, en, es).</summary>
        static Dictionary<string, string[]> Csv()
        {
            if (_csv != null) return _csv;
            var text = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory,
                "../../../../unity/ChMickair/Assets/StreamingAssets/i18n/strings.csv"));
            var map = new Dictionary<string, string[]>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cell.Append(c);
                    continue;
                }
                if (c == '"') quoted = true;
                else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(cell.ToString()); cell.Clear();
                    if (row.Count >= 4) map[row[0]] = new[] { row[1], row[2], row[3] };
                    row = new List<string>();
                }
                else cell.Append(c);
            }
            return _csv = map;
        }

        static void AssertTranslated(string key, string what)
        {
            Assert.IsTrue(Csv().TryGetValue(key, out var t), $"{what} : clé {key} absente de strings.csv");
            for (int l = 0; l < 3; l++) Assert.IsFalse(string.IsNullOrWhiteSpace(t[l]), $"{what} : {key} vide en {(l == 0 ? "fr" : l == 1 ? "en" : "es")}");
        }

        static string Text(string causeKey, string topicKey, int lang)
            => RetryAdvice.Text(Csv()[causeKey][lang], Csv()[topicKey][lang]);

        [Test]
        public void EveryLessonStageAndChallengeHasAnAdviceForEveryCause()
        {
            int n = 0;
            var lessons = LessonCatalog.All();
            Assert.That(lessons.Count, Is.GreaterThanOrEqualTo(35), "35 leçons (index 0 à 34)");
            foreach (var fail in RetryAdvice.KnownFailKeys)
            {
                foreach (var d in lessons) { Check(AttemptKind.Lesson, d.Id, fail); n++; }
                foreach (var e in StageCatalog.All()) { Check(AttemptKind.Stage, e.Id, fail); n++; }
                foreach (var m in MissionCatalog.All()) { Check(AttemptKind.Mission, m.Id, fail); n++; }
            }
            TestContext.WriteLine($"{n} conseils vérifiés ({lessons.Count} leçons, {StageCatalog.All().Count} niveaux, {MissionCatalog.All().Count} défis × {RetryAdvice.KnownFailKeys.Length} causes)");
        }

        static void Check(AttemptKind kind, string id, string fail)
        {
            RetryAdvice.Keys(kind, id, fail, out var c, out var t);
            string what = $"{kind} {id} × « {fail} »";
            AssertTranslated(c, what);
            AssertTranslated(t, what);
            for (int l = 0; l < 3; l++)
            {
                string s = Text(c, t, l);
                Assert.That(s.Length, Is.GreaterThan(40), what + " : conseil trop court");
                Assert.IsTrue(char.IsUpper(s[0]), what + " : majuscule initiale");
            }
        }

        [Test]
        public void CauseIsTheMonitorAdviceWhenItExists()   // réutilise le conseil de la fenêtre d'échec (School.AdviceOf)
        {
            foreach (var fail in new[] { "LS_FAIL_CRASH", "LS_FAIL_TREE", "LS_FAIL_LANDED", "LS_FAIL_FAR", "LS_FAIL_LOW", "" })
                Assert.AreEqual(School.AdviceOf(fail), RetryAdvice.CauseKey(RetryAdvice.CauseOf(fail)), fail);
        }

        [Test]
        public void AdviceDependsOnCauseAndOnExercise()
        {
            RetryAdvice.Keys(AttemptKind.Lesson, "decollage", "LS_FAIL_CRASH", out var c1, out var t1);
            RetryAdvice.Keys(AttemptKind.Lesson, "decollage", RetryAdvice.PackedFailKey, out var c2, out var t2);
            RetryAdvice.Keys(AttemptKind.Lesson, "acro", "LS_FAIL_CRASH", out var c3, out var t3);
            Assert.AreNotEqual(c1, c2, "cause différente : autre conseil");
            Assert.AreEqual(t1, t2);
            Assert.AreEqual(c1, c3);
            Assert.AreNotEqual(t1, t3, "exercice différent : autre conseil");
            Assert.AreEqual("V33T_TOPIC_LAUNCH", t1);
            Assert.AreEqual("V33T_TOPIC_ACRO", t3);
            Assert.AreEqual(RetryCause.Spiral, RetryAdvice.CauseOf("LS_FAIL_SPIRAL"));
            Assert.AreEqual(RetryCause.Far, RetryAdvice.CauseOf("MS_FAIL_PRECISION_FAR"));
            Assert.AreEqual(RetryCause.Generic, RetryAdvice.CauseOf("CLE_INCONNUE"));
        }

        [Test]
        public void WingMustBeKilledBeforeFolding()   // demande client : « tuer la voile » avant « plier »
        {
            var S = Paraglider.WingStowage.Spread;
            Assert.AreEqual(WingGroundPrompt.KillOrRunKey, WingGroundPrompt.KeyFor(Paraglider.State.Ground, S, 1.4f, false, false), "voile au-dessus de la tête : courir ou tuer");
            Assert.AreEqual(WingGroundPrompt.KillOrRunKey, WingGroundPrompt.KeyFor(Paraglider.State.Inflating, S, 0.6f, false, false), "voile qui monte : courir ou tuer");
            Assert.AreEqual(WingGroundPrompt.KillKey, WingGroundPrompt.KeyFor(Paraglider.State.Settling, S, 0f, false, false), "posé, voile encore en l'air : la tuer");
            Assert.AreEqual("V33E_PROMPT_LANDED", WingGroundPrompt.KeyFor(Paraglider.State.Landed, S, 0f, false, false), "voile au sol : plier ou repartir");
            Assert.AreEqual("", WingGroundPrompt.KeyFor(Paraglider.State.Flying, S, 1f, false, false), "en vol : rien");
            CollectionAssert.AreEqual(new[] { WingGroundPrompt.KillKey, "V33E_PROMPT_LANDED", "V33E_PROMPT_FOLDING" }, WingGroundPrompt.AfterLandingSequence);
            foreach (var k in new[] { WingGroundPrompt.KillKey, WingGroundPrompt.KillOrRunKey })
            {
                AssertTranslated(k, "invite");
                // Une touche courte et sans espace avant « : » (pastille avec case de touche, GroundInvite) ; manette LT+RT.
                StringAssert.Contains("{c:killWing|{k:s}+", Csv()[k][0]);
                Assert.AreEqual("LT+RT", ControlLabels.PadName("killWing", "fr"));
            }
            StringAssert.Contains("Maj", Csv()[WingGroundPrompt.KillKey][0]);
            StringAssert.Contains("Shift", Csv()[WingGroundPrompt.KillKey][1]);
            StringAssert.Contains("Mayús", Csv()[WingGroundPrompt.KillKey][2]);
        }
    }
}
