using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// v29 : l'heure de la journée avance selon la vitesse du temps (figée, ×1, ×10, ×30, ×60), reprend à 5 h après 21 h,
    /// se change sans sauter, et se sauvegarde. Les missions et leçons (heure figée) ne bougent pas.
    public class V29ClockTests
    {
        static RegionData Region => TestData.Region;

        static Weather Make(float hour, bool dynamic = true, float speed = 1f)
        {
            var preset = WeatherPreset.ById("cross_day");
            preset.StartHour = hour;
            return new Weather(Region, preset, 1) { Dynamic = dynamic, DaySpeed = speed };
        }

        static void Run(Weather w, double seconds)
        {
            int n = (int)Math.Round(seconds * 120.0);
            for (int i = 0; i < n; i++) w.Step(1f / 120f);
        }

        [Test]
        public void WrapKeepsTheHourInsideTheDay()
        {
            Assert.AreEqual(5f, WorldClock.Wrap(3f), "avant 5 h : 5 h");
            Assert.AreEqual(12f, WorldClock.Wrap(12f), "dans la journée : inchangé");
            Assert.AreEqual(5f, WorldClock.Wrap(21f), "21 h : le lendemain à 5 h");
            Assert.AreEqual(7f, WorldClock.Wrap(23f), "23 h : 7 h du matin (même décalage)");
            Assert.AreEqual(5f, WorldClock.Wrap(float.NaN), "valeur absurde : 5 h");
            Assert.AreEqual(0, WorldClock.DayIndex(12.0));
            Assert.AreEqual(1, WorldClock.DayIndex(21.5));
            Assert.AreEqual(2, WorldClock.DayIndex(37.0));
        }

        [Test]
        public void HourAdvancesWithTheChosenSpeed()
        {
            var real = Make(10f, true, 1f);
            Run(real, 600);                                  // 10 min à ×1
            Assert.AreEqual(10f + 600.0 / 3600.0, real.Hour(), 0.01, "réel ×1 : 10 min = 10 min d'horloge");

            var fast = Make(10f, true, 60f);
            Run(fast, 60);                                   // 1 min à ×60
            Assert.AreEqual(11f, fast.Hour(), 0.01, "×60 : une minute réelle = une heure");

            var tenx = Make(10f, true, 10f);
            Run(tenx, 360);                                  // 6 min à ×10 = 1 h
            Assert.AreEqual(11f, tenx.Hour(), 0.01, "×10");
        }

        [Test]
        public void FrozenClockDoesNotMove()
        {
            var w = Make(14f, false, 60f);
            Run(w, 3600);
            Assert.AreEqual(14f, w.Hour(), 0.001f, "temps figé : l'heure ne bouge pas, même à ×60");
        }

        [Test]
        public void DayRestartsAtFiveAfterTwentyOne()
        {
            var w = Make(20f, true, 60f);
            Assert.AreEqual(0, w.DayIndex());
            Run(w, 30);                                      // +0,5 h
            Assert.AreEqual(20.5f, w.Hour(), 0.02f);
            Run(w, 30);                                      // 21 h : reprise à 5 h
            Assert.AreEqual(5f, w.Hour(), 0.05f, "21 h passé : le lendemain à 5 h");
            Assert.AreEqual(1, w.DayIndex(), "un jour de plus");
        }

        [Test]
        public void ChangingTheSpeedDoesNotJumpTheHour()
        {
            var w = Make(10f, true, 1f);
            Run(w, 900);                                     // 15 min à ×1
            float before = w.Hour();
            w.DaySpeed = 60f;
            Assert.AreEqual(before, w.Hour(), 1e-4f, "changer la vitesse ne fait pas sauter l'heure");
            Run(w, 60);
            Assert.AreEqual(before + 1f, w.Hour(), 0.02f, "ensuite, la nouvelle vitesse s'applique");
        }

        [Test]
        public void SetClockHourRestartsTheDay()
        {
            var w = Make(10f, true, 60f);
            Run(w, 120);
            w.SetClockHour(15f);
            Assert.AreEqual(15f, w.Hour(), 1e-4f, "reprise d'une heure sauvegardée");
            Run(w, 60);
            Assert.AreEqual(16f, w.Hour(), 0.02f);
        }

        [Test]
        public void SavedHourRoundTripsAndRejectsGarbage()
        {
            var flags = new Dictionary<string, object>();
            Assert.That(!WorldClock.TryRead(flags, out _), "rien d'enregistré : faux");
            WorldClock.Record(flags, 13.25f);
            Assert.That(WorldClock.TryRead(flags, out float h) && Math.Abs(h - 13.25f) < 1e-4f, "aller-retour de l'heure");
            WorldClock.Record(flags, 22f);
            Assert.That(WorldClock.TryRead(flags, out h) && Math.Abs(h - 6f) < 1e-4f, "une heure au-delà de 21 h est ramenée dans la journée");
            flags[WorldClock.FlagKey] = new Dictionary<string, object> { { "h", double.NaN } };
            Assert.That(!WorldClock.TryRead(flags, out _), "NaN : illisible");
            flags[WorldClock.FlagKey] = new Dictionary<string, object> { { "h", 3.0 } };
            Assert.That(!WorldClock.TryRead(flags, out _), "avant 5 h : illisible");
            flags[WorldClock.FlagKey] = "pas un dictionnaire";
            Assert.That(!WorldClock.TryRead(flags, out _), "mauvais type : illisible");
        }

        [Test]
        public void ForcedMissionWeatherKeepsItsStartHour()
        {
            // Mission, leçon, compétition : Dynamic = false, l'heure de départ reste celle du scénario.
            var w = new Weather(Region, WeatherPreset.ById("cross_day"), 1) { Dynamic = false, DaySpeed = 60f };
            w.Preset.StartHour = 14f;
            Run(w, 3600);
            Assert.AreEqual(14f, w.Hour(), 0.001f, "épreuve : heure figée à 14 h");
        }
    }
}
