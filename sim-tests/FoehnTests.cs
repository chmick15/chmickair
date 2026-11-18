using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Fœhn (v17) : le bulletin ne conseille aucun décollage et l'écrit ; le décollage (E) demande une confirmation.
// Le fœhn n'est pas interdit : une seconde pression dans les 8 s décolle.
namespace ChMickair.Sim.Tests
{
    public class FoehnTests
    {
        static RegionData Region => TestData.Region;

        static Weather MakeWeather(string id, float hour)
        {
            var preset = WeatherPreset.ById(id);
            preset.StartHour = hour;
            return new Weather(Region, preset, 1) { Dynamic = false };
        }

        [Test]
        public void FoehnBulletinAdvisesNoTakeoffAndSaysSo()
        {
            foreach (float hour in new[] { 10f, 13f, 16f })
            {
                var r = WeatherBulletin.Compose(MakeWeather("foehn", hour), Region);
                Assert.AreEqual("BULLETIN_NO_FLIGHT_FOEHN", r.NoFlightKey, $"fœhn {hour} h : « vol déconseillé »");
                Assert.AreEqual(0, r.Takeoffs.Count, $"fœhn {hour} h : aucun décollage conseillé");
                CollectionAssert.Contains(r.RiskKeys, "BULLETIN_RISK_FOEHN");
            }
        }

        [Test]
        public void OtherPresetsDoNotCarryTheNoFlightWarning()
        {
            foreach (var p in WeatherPreset.All())
            {
                if (p.Foehn) continue;
                var r = WeatherBulletin.Compose(MakeWeather(p.Id, 13f), Region);
                Assert.AreEqual("", r.NoFlightKey, $"préréglage {p.Id} : pas d'avertissement de fœhn");
                Assert.That(r.Takeoffs.Count <= 2, $"{p.Id} : au plus deux décollages conseillés");
            }
        }

        [Test]
        public void LaunchOutsideFoehnNeedsNoConfirmation()
        {
            var gate = new FoehnGate();
            Assert.That(gate.TryLaunch(false, 0.0), "hors fœhn : décollage direct");
            Assert.That(gate.TryLaunch(false, 0.1), "hors fœhn : toujours direct");
            Assert.That(!gate.Pending(0.2), "hors fœhn : aucune question en attente");
        }

        [Test]
        public void FoehnLaunchAsksOnceThenGoesOnSecondPress()
        {
            var gate = new FoehnGate();
            Assert.That(!gate.TryLaunch(true, 100.0), "première pression : pas de décollage, question posée");
            Assert.That(gate.Pending(101.0), "la question reste en attente");
            Assert.That(gate.TryLaunch(true, 103.0), "seconde pression dans les 8 s : on décolle");
            Assert.That(!gate.Pending(103.5), "la question est soldée après le décollage");
        }

        [Test]
        public void FoehnConfirmationExpires()
        {
            var gate = new FoehnGate();
            Assert.That(!gate.TryLaunch(true, 10.0));
            Assert.That(!gate.TryLaunch(true, 10.0 + FoehnGate.ConfirmWindowS + 1.0), "après 8 s, la confirmation ne vaut plus : on redemande");
            Assert.That(gate.TryLaunch(true, 10.0 + FoehnGate.ConfirmWindowS + 2.0), "puis la seconde pression décolle");
        }

        [Test]
        public void ResetForgetsThePendingQuestion()
        {
            var gate = new FoehnGate();
            gate.TryLaunch(true, 5.0);
            gate.Reset();
            Assert.That(!gate.TryLaunch(true, 6.0), "après une remise à zéro, la première pression redemande");
        }
    }
}
