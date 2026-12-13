using System;
using System.Numerics;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// v29 : énergie du pilote. Elle se recharge au repos, en marche lente et en vol calme, se vide en montée, en course
    /// et en pilotant ; sous le seuil, marche, montée et commandes sont un peu moins bonnes ; la course est impossible
    /// sous 15 % ; la barre dit si elle baisse, remonte ou reste stable.
    public class V29EnergyTests
    {
        const float Dt = WorldTestData.Dt;

        /// Marcheur au bord du lac saint_aile (terrain plat, sentier) avec l'énergie donnée.
        static Walker At(double energy, bool fatigue = true)
        {
            var w = WorldTestData.FlatWalker();
            w.Energy = energy;
            w.FatigueEnabled = fatigue;
            return w;
        }

        static Walker WithInput(Walker w, Vector2 dir, bool run) { w.InputDir = dir; w.InputRun = run; return w; }

        [Test]
        public void EffectsStartOnlyBelowTheThreshold()
        {
            Assert.AreEqual(1f, EnergyRules.WalkFactor(1.0, 0f), "frais : marche normale");
            Assert.AreEqual(1f, EnergyRules.WalkFactor(0.3, 0f), 1e-5f, "au seuil : pas encore d'effet");
            Assert.That(EnergyRules.WalkFactor(0.1, 0f) < EnergyRules.WalkFactor(0.25, 0f), "plus bas, plus lent");
            Assert.That(EnergyRules.WalkFactor(0.1, 0.1f) < EnergyRules.WalkFactor(0.1, 0f), "en montée, la fatigue pèse davantage");
            Assert.AreEqual(1f, EnergyRules.ControlRateFactor(0.9), "commandes : normales au-dessus du seuil");
            Assert.AreEqual(0.6f, EnergyRules.ControlRateFactor(0.0), 1e-5f, "commandes : à vide, réactions un peu retardées");
            Assert.AreEqual(0.75f, EnergyRules.BrakeFactor(0.0), 1e-5f, "freins : à vide, 75 % de la force");
            Assert.That(!EnergyRules.CanRun(0.1) && EnergyRules.CanRun(0.2), "course impossible sous 15 %");
        }

        [Test]
        public void TrendReadsFallingRisingOrSteady()
        {
            Assert.AreEqual(EnergyTrend.Steady, EnergyRules.TrendOf(0.0));
            Assert.AreEqual(EnergyTrend.Rising, EnergyRules.TrendOf(0.001));
            Assert.AreEqual(EnergyTrend.Falling, EnergyRules.TrendOf(-0.001));
        }

        [Test]
        public void RestingRecoversAndTrendSaysRising()
        {
            var w = At(0.5);
            for (int i = 0; i < 120 * 10; i++) w.Step(Dt);     // 10 s immobile
            Assert.That(w.Energy > 0.5 + 10.0 / 480.0 * 0.9, $"à l'arrêt, l'énergie remonte ({w.Energy:0.000})");
            Assert.AreEqual(EnergyTrend.Rising, w.Trend, "la barre dit « remonte »");
            var still = At(1.0);
            for (int i = 0; i < 120 * 10; i++) still.Step(Dt);
            Assert.AreEqual(EnergyTrend.Steady, still.Trend, "énergie pleine à l'arrêt : stable");
        }

        [Test]
        public void SlowWalkRecoversWhileFastWalkDrains()
        {
            var slow = At(0.5);
            slow.InputDir = new Vector2(0.15f, 0f);             // une pression légère : marche lente, à plat
            for (int i = 0; i < 120 * 120; i++) slow.Step(Dt);
            Assert.That(slow.Speed < EnergyRules.SlowWalkMs, $"marche lente ({slow.Speed:0.00} m/s)");
            Assert.That(slow.Energy > 0.5, $"la marche lente récupère ({slow.Energy:0.000})");
        }

        [Test]
        public void RunningIsRefusedWhenExhausted()
        {
            var tired = WithInput(At(0.1), new Vector2(1f, 0f), true);
            var walking = WithInput(At(0.1), new Vector2(1f, 0f), false);
            var fresh = WithInput(At(1.0), new Vector2(1f, 0f), true);
            tired.Step(Dt);
            walking.Step(Dt);
            fresh.Step(Dt);
            Assert.AreEqual(walking.Speed, tired.Speed, 1e-4f, "épuisé : on ne court pas, on marche");
            Assert.That(fresh.Speed > 1.5f * tired.Speed, "frais : la course est bien plus rapide");
        }

        [Test]
        public void TiredWalkingIsSlowerThanFresh()
        {
            var fresh = WithInput(At(1.0), new Vector2(1f, 0f), false);
            var tired = WithInput(At(0.1), new Vector2(1f, 0f), false);
            fresh.Step(Dt);
            tired.Step(Dt);
            Assert.That(tired.Speed < fresh.Speed, $"fatigué : plus lent ({tired.Speed:0.00} < {fresh.Speed:0.00} m/s)");
        }

        [Test]
        public void FlightCalmRecoversAfterAPause()
        {
            var w = At(0.5);
            for (int i = 0; i < 120 * 60; i++) w.FlightEnergyStep(Dt, 0f, false);   // 1 min de vol calme
            Assert.That(w.Energy > 0.55, $"vol calme : l'énergie remonte ({w.Energy:0.000})");
            Assert.AreEqual(EnergyTrend.Rising, w.Trend);
        }

        [Test]
        public void ActiveFlyingDrainsAndTrendSaysFalling()
        {
            var w = At(0.9);
            for (int i = 0; i < 120 * 600; i++) w.FlightEnergyStep(Dt, 1f, false);  // 10 min de commandes tenues
            Assert.That(w.Energy < 0.85, $"vol actif : l'énergie baisse ({w.Energy:0.000})");
            Assert.AreEqual(EnergyTrend.Falling, w.Trend);
            var r = At(0.9);
            for (int i = 0; i < 120 * 30; i++) r.FlightEnergyStep(Dt, 0f, true);   // 30 s de course au décollage
            Assert.That(r.Energy < 0.9, "la course au décollage coûte de l'énergie");
        }

        [Test]
        public void NoEnergyChangeWithoutFatigue()
        {
            var w = At(1.0, false);
            for (int i = 0; i < 120 * 60; i++) w.FlightEnergyStep(Dt, 1f, true);
            Assert.AreEqual(1.0, w.Energy, "fatigue désactivée : énergie constante");
        }

        [Test]
        public void ActivityCountsTheControlsInUse()
        {
            Assert.AreEqual(0f, EnergyRules.Activity(0, 0, 0, 0, false, 0, 0), "commandes au neutre : vol calme");
            Assert.That(EnergyRules.Activity(0.8f, 0, 0, 0, false, 0, 0) > EnergyRules.CalmActivity, "un frein tenu : vol actif");
            Assert.AreEqual(1f, EnergyRules.Activity(1, 1, 1, 1, true, 1, 1), 1e-6f, "tout tenu : activité maximale");
        }
    }
}
