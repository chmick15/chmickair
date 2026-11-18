using System.Collections.Generic;
using NUnit.Framework;

// Règle unique des essais de compétition (v20, bloquant 5 des tests v19) : l'essai est consommé au départ de la
// manche ; une manche arrêtée AVANT le signal le rend (et son numéro d'essai avec lui : même météo, pas de relance
// favorable) ; après le signal, il est perdu (arrêt, téléportation, fermeture du jeu).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class CompetitionRuleTests
    {
        const string Id = "course_alpages";

        [Test]
        public void StoppingBeforeTheSignalRefundsTheAttempt()
        {
            Assert.IsTrue(CompetitionProgress.RefundsOnStop(RunPhase.Countdown), "compte à rebours : l'essai revient");
            var p = new CompetitionProgress(new Dictionary<string, object>());
            p.Register(Id);
            Assert.IsTrue(p.Consume(Id), "le départ consomme un essai");
            Assert.AreEqual(CompetitionProgress.MaxTries - 1, p.Remaining(Id));
            p.NextAttempt(Id);
            p.Refund(Id);
            Assert.AreEqual(CompetitionProgress.MaxTries, p.Remaining(Id), "rendu");
            Assert.AreEqual(0, p.Attempts(Id), "le numéro d'essai revient aussi");
        }

        [Test]
        public void RelaunchAfterARefundGivesTheSameWeatherNotANewOne()
        {
            var p = new CompetitionProgress(new Dictionary<string, object>());
            p.Register(Id);
            p.Consume(Id);
            int first = p.NextAttempt(Id);
            int seed1 = CompetitionCatalog.AttemptSeed(Id, AiLevel.Confirmed, first);
            p.Refund(Id);
            p.Consume(Id);
            int again = p.NextAttempt(Id);
            Assert.AreEqual(seed1, CompetitionCatalog.AttemptSeed(Id, AiLevel.Confirmed, again), "même essai, même graine : pas de relance favorable");
        }

        [Test]
        public void StoppingAfterTheSignalKeepsTheAttemptUsed()
        {
            Assert.IsFalse(CompetitionProgress.RefundsOnStop(RunPhase.Running), "après le signal : consommé");
            Assert.IsFalse(CompetitionProgress.RefundsOnStop(RunPhase.Finished));
            var p = new CompetitionProgress(new Dictionary<string, object>());
            p.Register(Id);
            p.Consume(Id);
            p.NextAttempt(Id);
            Assert.AreEqual(CompetitionProgress.MaxTries - 1, p.Remaining(Id), "sans remboursement, l'essai reste perdu");
        }

        [Test]
        public void RefundNeverExceedsTheRegistration()
        {
            var p = new CompetitionProgress(new Dictionary<string, object>());
            p.Register(Id);
            p.Refund(Id);
            p.Refund(Id);
            Assert.AreEqual(CompetitionProgress.MaxTries, p.Remaining(Id), "plafonné à MaxTries");
        }
    }
}
