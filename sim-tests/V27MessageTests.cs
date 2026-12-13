using System.Collections.Generic;
using ChMickair.Sim;
using NUnit.Framework;

// v27 : messages lisibles et distinguables. File sans perte (tant qu'elle n'est pas pleine), durée de lecture,
// styles (info, alerte, objectif) et normalisation du code secret (ponctuation en bordure).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V27MessageQueueTests
    {
        // Affiche la file jusqu'au bout : renvoie les textes dans l'ordre d'affichage.
        static List<string> Play(MessageQueue q)
        {
            var shown = new List<string>();
            for (int i = 0; i < 200 && q.Current != null; i++)
            {
                shown.Add(q.Current.Text);
                q.Tick(q.Current.Left + 0.01f);
            }
            return shown;
        }

        [Test]
        public void ShortMessageAfterALongOneIsShown()
        {
            // Cas du constat : A dure 9 s, B (3 s) est mis en file pendant A. B doit s'afficher.
            var q = new MessageQueue();
            q.Post("A", 9f, MessageKind.Toast);
            q.Post("B", 3f, MessageKind.Toast);
            q.Tick(9.1f);
            Assert.AreEqual("B", q.Text);
            Assert.AreEqual(3f, q.Current.Total, 0.001f);
        }

        [Test]
        public void QueuedMessageKeepsItsFullDuration()
        {
            var q = new MessageQueue();
            q.Post("A", 1f, MessageKind.Toast);
            q.Post("B", 3f, MessageKind.Toast);
            q.Tick(1.1f);
            Assert.AreEqual("B", q.Text);
            q.Tick(2.9f);
            Assert.AreEqual("B", q.Text, "B reste 3 s entiers, même attendu longtemps");
            q.Tick(0.2f);
            Assert.AreEqual("", q.Text);
        }

        [Test]
        public void NothingIsLostWhileTheQueueIsNotFull()
        {
            var q = new MessageQueue();
            q.Post("cur", 30f, MessageKind.Toast);
            for (int i = 0; i < MessageQueue.MaxQueued; i++) q.Post("m" + i, 2f, MessageKind.Toast);
            Assert.AreEqual(MessageQueue.MaxQueued, q.Pending);
            var shown = Play(q);
            CollectionAssert.AreEqual(new[] { "cur", "m0", "m1", "m2", "m3", "m4", "m5" }, shown);
        }

        [Test]
        public void FullQueueEvictsTheOldestNonPriorityMessage()
        {
            var q = new MessageQueue();
            q.Post("cur", 30f, MessageKind.Crash);
            q.Post("e0", 2f, MessageKind.Event);
            q.Post("e1", 2f, MessageKind.Event);
            q.Post("t0", 2f, MessageKind.Toast);
            q.Post("e2", 2f, MessageKind.Event);
            q.Post("e3", 2f, MessageKind.Event);
            q.Post("e4", 2f, MessageKind.Event);
            Assert.AreEqual(MessageQueue.MaxQueued, q.Pending);
            q.Post("e5", 2f, MessageKind.Event);   // plein : le toast (le moins prioritaire) cède
            Assert.AreEqual(MessageQueue.MaxQueued, q.Pending);
            var shown = Play(q);
            CollectionAssert.DoesNotContain(shown, "t0", "le toast le moins prioritaire est abandonné");
            CollectionAssert.Contains(shown, "e0", "les événements restent");
            CollectionAssert.Contains(shown, "e5");
        }

        [Test]
        public void FullQueueOfSameKindEvictsTheOldest()
        {
            var q = new MessageQueue();
            q.Post("cur", 30f, MessageKind.Crash);
            for (int i = 0; i < MessageQueue.MaxQueued; i++) q.Post("e" + i, 2f, MessageKind.Event);
            q.Post("new", 2f, MessageKind.Event);
            var shown = Play(q);
            CollectionAssert.DoesNotContain(shown, "e0", "le plus ancien de même catégorie est abandonné");
            CollectionAssert.Contains(shown, "new");
        }

        [Test]
        public void AlertsAreNeverEvicted()
        {
            var q = new MessageQueue();
            q.Post("cur", 30f, MessageKind.Crash);
            for (int i = 0; i < MessageQueue.MaxQueued; i++) q.Post("a" + i, 6f, MessageKind.Crash);
            q.Post("new", 2f, MessageKind.Toast);   // plein d'alertes : seul le nouveau toast cède
            var shown = Play(q);
            for (int i = 0; i < MessageQueue.MaxQueued; i++) CollectionAssert.Contains(shown, "a" + i, "une alerte n'est jamais abandonnée");
            CollectionAssert.DoesNotContain(shown, "new");
        }

        [Test]
        public void ObjectiveInterruptsEventAndEventResumes()
        {
            var q = new MessageQueue();
            q.Post("evenement", 10f, MessageKind.Event);
            q.Post("Mission : bonne chance", 5f, MessageKind.Objective);
            Assert.AreEqual("Mission : bonne chance", q.Text);
            q.Tick(5.1f);
            Assert.AreEqual("evenement", q.Text);
        }
    }

    [TestFixture]
    public class V27MessageReadingTimeTests
    {
        [Test]
        public void WordCountSplitsOnWhitespace()
        {
            Assert.AreEqual(3, ReadingTime.WordCount("un deux trois"));
            Assert.AreEqual(2, ReadingTime.WordCount("  a   b  "));
            Assert.AreEqual(0, ReadingTime.WordCount(""));
            Assert.AreEqual(0, ReadingTime.WordCount(null));
        }

        [Test]
        public void ShortMessageKeepsItsBaseDuration()
        {
            Assert.AreEqual(20f, ReadingTime.Seconds("accueil", 20f, false), 0.001f);
            Assert.AreEqual(3f, ReadingTime.Seconds("+5 pièces", 3f, false), 0.001f);
        }

        [Test]
        public void AlertLastsAtLeastSixSeconds()
        {
            Assert.AreEqual(6f, ReadingTime.Seconds("Crash", 4f, true), 0.001f);
            Assert.AreEqual(6f, ReadingTime.Seconds("Crash", 1f, true), 0.001f);
        }

        [Test]
        public void LongTextGetsAboutThirtyFiveHundredthsPerWord()
        {
            // EVENT_FALL_VERTICAL : 19 mots, émis avec 4 s : 19 x 0,35 = 6,65 s.
            string text = string.Join(" ", System.Linq.Enumerable.Repeat("mot", 19));
            Assert.AreEqual(19, ReadingTime.WordCount(text));
            Assert.AreEqual(6.65f, ReadingTime.Seconds(text, 4f, true), 0.001f);
            // EVENT_OVERSHOOT : 24 mots (non-alerte), émis avec 5 s : 24 x 0,35 = 8,4 s.
            string over = string.Join(" ", System.Linq.Enumerable.Repeat("mot", 24));
            Assert.AreEqual(8.4f, ReadingTime.Seconds(over, 5f, false), 0.001f);
        }

        [Test]
        public void QueueAppliesReadingTimeToItsMessages()
        {
            var q = new MessageQueue();
            string over = string.Join(" ", System.Linq.Enumerable.Repeat("mot", 24));
            q.Post(over, 5f, MessageKind.Event);
            Assert.AreEqual(8.4f, q.Current.Total, 0.001f);
            q.Post("Accélère", 1f, MessageKind.Toast);   // moins prioritaire : attend la fin de la lecture
            q.Tick(8.5f);
            Assert.AreEqual("Accélère", q.Text, "la lecture entière est accordée avant le message suivant");
        }
    }

    [TestFixture]
    public class V27MessageStyleTests
    {
        [Test]
        public void CrashIsAnAlertObjectiveIsAnObjectiveTheRestIsInfo()
        {
            Assert.AreEqual(MessageStyle.Alert, MessageStyles.Of(MessageKind.Crash));
            Assert.AreEqual(MessageStyle.Objective, MessageStyles.Of(MessageKind.Objective));
            Assert.AreEqual(MessageStyle.Info, MessageStyles.Of(MessageKind.Event));
            Assert.AreEqual(MessageStyle.Info, MessageStyles.Of(MessageKind.Toast));
            Assert.AreEqual(MessageStyle.Info, MessageStyles.Of(MessageKind.Welcome));
        }

        [Test]
        public void PriorityOrderPutsAlertsAboveObjectivesAboveEvents()
        {
            Assert.That(MessageKind.Objective > MessageKind.Event);
            Assert.That(MessageKind.Crash > MessageKind.Objective);
        }
    }

    [TestFixture]
    public class V27SecretCodeTests
    {
        [TestCase("¡Bicicleta!")]
        [TestCase("bicicleta.")]
        [TestCase("« bicicleta »")]
        [TestCase("...bicicleta?? ")]
        public void EdgePunctuationAndSpacesAreIgnored(string typed)
        {
            Assert.AreEqual(SecretCodeResult.Bicycle, SecretCode.Check(typed), $"« {typed} » débloque le vélo");
            Assert.AreEqual("bicicleta", SecretCode.Normalize(typed));
        }

        [Test]
        public void InnerPunctuationStillCounts()
        {
            Assert.AreEqual("bi.cicleta", SecretCode.Normalize("bi.cicleta"));
            Assert.AreEqual(SecretCodeResult.Unknown, SecretCode.Check("bi.cicleta"));
        }
    }
}
