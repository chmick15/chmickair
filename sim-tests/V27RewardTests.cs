using System.Collections.Generic;
using NUnit.Framework;

// v27 : failles des récompenses de temps. Un pas compté est borné (0,25 s, comme SimClock) ; le plafond horaire est signalé
// une seule fois par heure de jeu active et par activité.
namespace ChMickair.Sim.Tests
{
    [Category("V27")]
    public class TimeRewardCapTests
    {
        static TimeRewards Make() => new TimeRewards(new Dictionary<string, object>());

        [Test]
        public void TimeRewardClampLimitsOneStepToQuarterSecond()
        {
            Assert.That(TimeRewardRules.ClampTickS(1800.0), Is.EqualTo(0.25));
            Assert.That(TimeRewardRules.ClampTickS(0.1), Is.EqualTo(0.1).Within(1e-12));
            Assert.That(TimeRewardRules.ClampTickS(-3.0), Is.EqualTo(-3.0));   // invalide : Tick le refuse
        }

        [Test]
        public void TimeRewardHugeStepDoesNotFillTheHourlyCap()
        {
            var r = Make();
            // Une image figée de 30 min : sans borne, elle remplirait le plafond de marche (12 pièces) d'un coup.
            var p = r.Tick(RewardActivity.Walk, TimeRewardRules.ClampTickS(1800.0));
            Assert.That(p.Any, Is.False);
            Assert.That(p.Coins, Is.EqualTo(0));
            Assert.That(r.TotalS(RewardActivity.Walk), Is.EqualTo(0.25).Within(1e-9));
        }

        [Test]
        public void TimeRewardCapIsSignalledOncePerHour()
        {
            var r = Make();
            int capSignals = 0, coins = 0;
            // Deux heures de marche d'affilée (1 s par pas) : le plafond (12 pièces) tombe à 6 blocs, une fois par heure.
            for (int i = 0; i < 7200; i++)
            {
                var p = r.Tick(RewardActivity.Walk, 1.0);
                if (p.CapReached) capSignals++;
                coins += p.Coins;
            }
            Assert.That(capSignals, Is.EqualTo(2), "un signal par heure de jeu active");
            Assert.That(coins, Is.EqualTo(24), "12 pièces par heure");
        }

        [Test]
        public void TimeRewardCapSignalIsPerActivity()
        {
            var r = Make();
            // Le vol a son propre plafond (18 pièces) : le signal de marche n'en tient pas lieu. Une heure par activité, à la suite.
            int walkSignals = 0, flySignals = 0;
            for (int i = 0; i < 3600; i++) if (r.Tick(RewardActivity.Walk, 1.0).CapReached) walkSignals++;
            for (int i = 0; i < 3600; i++) if (r.Tick(RewardActivity.Fly, 1.0).CapReached) flySignals++;
            Assert.That(walkSignals, Is.EqualTo(1));
            Assert.That(flySignals, Is.EqualTo(1));
        }

        [Test]
        public void TimeRewardNoSignalBeforeTheCapIsReached()
        {
            var r = Make();
            for (int i = 0; i < 300 * 5; i++)   // 25 min de marche : 10 pièces, plafond (12) non atteint
            {
                Assert.That(r.Tick(RewardActivity.Walk, 1.0).CapReached, Is.False);
            }
        }
    }
}
