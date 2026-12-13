using NUnit.Framework;

// Lot V33-ECOLE-FLUX : fin d'un essai (leçon, stage, défi). Bandeau qui disparaît toujours, choix après un échec,
// « Recommencer » stable (même énergie de départ, répétable), « Quitter » qui oublie l'essai.
namespace ChMickair.Sim.Tests
{
    public class V33EcoleFluxTests
    {
        [Test]
        public void FailureAlwaysOffersRetryThenQuit()
        {
            var c = AttemptFlow.Choices(false);
            Assert.AreEqual(2, c.Count);
            Assert.AreEqual(AttemptChoice.Retry, c[0], "Recommencer en premier (focus par défaut)");
            Assert.AreEqual(AttemptChoice.Quit, c[1]);
            Assert.AreEqual(0, AttemptFlow.Choices(true).Count);
        }

        [Test]
        public void ResultWindowOpensForEveryFailureAndForLessonSuccess()
        {
            foreach (var k in new[] { AttemptKind.Lesson, AttemptKind.Stage, AttemptKind.Mission })
                Assert.IsTrue(AttemptFlow.OpensWindow(k, false), k + " raté : fenêtre");
            Assert.IsTrue(AttemptFlow.OpensWindow(AttemptKind.Lesson, true), "leçon réussie : le moniteur");
            Assert.IsFalse(AttemptFlow.OpensWindow(AttemptKind.Stage, true));
            Assert.IsFalse(AttemptFlow.OpensWindow(AttemptKind.Mission, true));
            Assert.IsFalse(AttemptFlow.OpensWindow(AttemptKind.None, false));
        }

        [Test]
        public void WindowWaitsForReadingDelayUnlessDismissedAndNeverOverAnotherWindow()
        {
            Assert.IsFalse(AttemptFlow.WindowReady(false, false, false, false, 1f, false), "délai de lecture");
            Assert.IsTrue(AttemptFlow.WindowReady(false, false, false, false, AttemptFlow.WindowDelayS, false));
            Assert.IsTrue(AttemptFlow.WindowReady(false, false, false, false, 0.2f, true), "Échap / B : tout de suite");
            Assert.IsFalse(AttemptFlow.WindowReady(true, false, false, false, 9f, true), "tâche en cours");
            Assert.IsFalse(AttemptFlow.WindowReady(false, true, false, false, 9f, false), "compétition");
            Assert.IsFalse(AttemptFlow.WindowReady(false, false, true, false, 9f, false), "menu ouvert");
            Assert.IsFalse(AttemptFlow.WindowReady(false, false, false, true, 9f, false), "autre fenêtre ouverte : on attend");
        }

        [Test]
        public void BannerDisappearsOnDismissTimeoutAndClear()
        {
            var b = new ResultBanner();
            Assert.IsFalse(b.Visible);
            b.Begin();
            Assert.IsTrue(b.Visible);
            b.Dismiss();
            Assert.IsFalse(b.Visible, "Échap / B / choix");
            Assert.IsTrue(b.Active && b.Dismissed);
            b.Begin();
            Assert.IsFalse(b.Visible, "un second Begin du même essai ne le rallume pas");

            b.Clear();
            b.Begin();
            for (int i = 0; i < 100; i++) b.Tick(0.1f);
            Assert.IsFalse(b.Visible, "délai : " + ResultBanner.AutoHideS + " s au plus");
            b.Clear();
            Assert.IsFalse(b.Active);
            b.Dismiss();
            Assert.IsFalse(b.Dismissed, "renvoi sans résultat : sans effet");
        }

        [Test]
        public void RetryGivesBackTheFirstStartEnergyEveryTime()
        {
            var m = new AttemptMemory();
            Assert.IsFalse(m.CanRetry);
            Assert.AreEqual(0.8, m.Begin(AttemptKind.Lesson, "approche", 0.8, false), 1e-9);
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(0.8, m.Begin(AttemptKind.Lesson, "approche", 0.3 - i * 0.05, true), 1e-9, "essai " + (i + 2));
            Assert.IsTrue(m.CanRetry);
            // Un autre essai (ou un nouveau départ depuis le moniteur) repart de l'énergie du moment.
            Assert.AreEqual(0.5, m.Begin(AttemptKind.Stage, "siv1", 0.5, true), 1e-9);
            Assert.AreEqual(0.4, m.Begin(AttemptKind.Stage, "siv1", 0.4, false), 1e-9);
            m.Forget();
            Assert.IsFalse(m.CanRetry, "Quitter : rien à recommencer");
            Assert.AreEqual(0.2, m.Begin(AttemptKind.Stage, "siv1", 0.2, true), 1e-9, "après Quitter, plus d'énergie mémorisée");
        }

        [Test]
        public void KeysInResultWindow()
        {
            Assert.AreEqual(AttemptChoice.Quit, AttemptFlow.ChoiceForKeys(true, false));
            Assert.AreEqual(AttemptChoice.Retry, AttemptFlow.ChoiceForKeys(false, true));
            Assert.AreEqual(AttemptChoice.Retry, AttemptFlow.ChoiceForKeys(true, true), "L l'emporte");
            Assert.IsNull(AttemptFlow.ChoiceForKeys(false, false));
        }

        [Test]
        public void FailTitlesExistInThreeLanguages()
        {
            var csv = System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory,
                "../../../../unity/ChMickair/Assets/StreamingAssets/i18n/strings.csv"));
            foreach (var k in new[] { AttemptKind.Lesson, AttemptKind.Stage, AttemptKind.Mission })
                StringAssert.Contains("\n" + AttemptFlow.FailTitleKey(k) + ",", csv, k.ToString());
            foreach (var key in new[] { "V33E_BTN_RETRY", "V33E_BTN_QUIT", "V33E_ABANDONED_RETRY", "V33E_RESULT_KEYS", "V33E_PROMPT_READY", "V33E_PROMPT_LANDED", "V33E_PROMPT_FOLDING", "V33E_PROMPT_SPREADING" })
                StringAssert.Contains("\n" + key + ",", csv, key);
        }

        [Test]
        public void WingOnTheGroundAlwaysHasAPromptExceptWhenAnotherPanelSpeaks()
        {
            var S = Paraglider.WingStowage.Spread;
            Assert.AreEqual("V33E_PROMPT_SPREADING", WingGroundPrompt.KeyFor(Paraglider.State.Inflating, Paraglider.WingStowage.Spreading, 0f, false, false));
            Assert.AreEqual("V33E_PROMPT_READY", WingGroundPrompt.KeyFor(Paraglider.State.Inflating, S, 0f, false, false), "voile étalée : gonfler ou plier");
            Assert.AreEqual(WingGroundPrompt.KillOrRunKey, WingGroundPrompt.KeyFor(Paraglider.State.Inflating, S, 0.5f, false, false), "voile qui monte : courir ou tuer la voile (V33-RETRY-POSE)");
            Assert.AreEqual("V33E_PROMPT_LANDED", WingGroundPrompt.KeyFor(Paraglider.State.Landed, S, 0f, false, false), "posé normal : repartir ou plier");
            Assert.AreEqual("V33E_PROMPT_FOLDING", WingGroundPrompt.KeyFor(Paraglider.State.Landed, Paraglider.WingStowage.Folding, 0f, false, false));
            Assert.AreEqual("", WingGroundPrompt.KeyFor(Paraglider.State.Landed, S, 0f, false, true), "voile à remettre : le guide parle");
            Assert.AreEqual("", WingGroundPrompt.KeyFor(Paraglider.State.Landed, S, 0f, true, false), "secours posé : le menu « Au sol » parle");
            Assert.AreEqual("", WingGroundPrompt.KeyFor(Paraglider.State.Flying, S, 1f, false, false));
            Assert.AreEqual("", WingGroundPrompt.KeyFor(Paraglider.State.Crashed, S, 0f, false, false));
            Assert.AreEqual("", WingGroundPrompt.KeyFor(Paraglider.State.Landed, Paraglider.WingStowage.Packed, 0f, false, false));
        }

        [Test]
        public void AbandonByPackingKeepsRetry()
        {
            Assert.IsTrue(AttemptFlow.KeepsRetryAfterAbandon(true));
            Assert.IsFalse(AttemptFlow.KeepsRetryAfterAbandon(false));
        }
    }
}
