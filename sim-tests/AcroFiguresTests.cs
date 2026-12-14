using System;
using System.Collections.Generic;
using NUnit.Framework;

// Chantier 9 (physique des figures de voltige) : un banc par figure, pilote scripté AU CLAVIER (mêmes touches que le jeu, passées
// par FlightControls : freins Q/D, S, Maj course complète, sellette, accélérateur Z), détection par AcroDetect (mesure pure),
// régimes AcroRegime. Voiles de voltige : Pivot, Vortex 3, Acro (tailles M). Conditions : 1 000 m ISA, PTV 85 kg, air calme.
// Valeurs de référence : docs/fr/figures-acro-lecons.md § 2 ; mesures : même fichier, tables « mesuré au banc ».
namespace ChMickair.Sim.Tests
{
    [Category("Acro")]
    public class AcroFiguresTests
    {
        /// <summary>Entrées clavier d'un pas (touches du jeu).</summary>
        delegate void Pilot(float t, Paraglider pg, ref FlightInput k);

        sealed class Run
        {
            public Paraglider Pg;
            public float MinHeight, MaxSink, MaxG, StartAlt;
            public float HeightLost => StartAlt - MinHeight;
            public bool StalledSeen;
            public readonly List<float> MinAltAt = new List<float>();   // plus bas depuis le départ, à chaque seconde
            /// <summary>Hauteur perdue (m) entre le départ et l'instant t (s) : point bas atteint avant t.</summary>
            public float LostBy(float t) => StartAlt - MinAltAt[Math.Min((int)t, MinAltAt.Count - 1)];
        }

        static bool Trace = Environment.GetEnvironmentVariable("ACROTRACE") != null;
        static Run Fly(string key, string size, Pilot pilot, float seconds, int hold = 0)
        {
            var spec = WingRange.SpecOf(key, size);
            var pg = FlightBench.Make(spec);
            var ctl = new FlightControls();
            var r = new Run { Pg = pg, StartAlt = (float)pg.Altitude(), MinHeight = (float)pg.Altitude() };
            int n = (int)(seconds / FlightBench.Dt);
            for (int i = 0; i < n; i++)
            {
                var k = new FlightInput { SymBrakeCap = 1f };
                pilot(i * FlightBench.Dt, pg, ref k);
                ctl.Apply(pg, FlightBench.Dt, false, k);
                pg.Step(FlightBench.Dt);
                r.MinHeight = Math.Min(r.MinHeight, (float)pg.Altitude());
                r.MaxSink = Math.Max(r.MaxSink, -pg.Vario);
                r.MaxG = Math.Max(r.MaxG, pg.GLoad);
                r.StalledSeen |= pg.Stalled;
                if (i % 120 == 0) r.MinAltAt.Add(r.MinHeight);
                Assert.IsTrue(float.IsFinite(pg.Airspeed) && float.IsFinite(pg.GLoad), "état fini");
                if (Trace && i % 120 == 0) TestContext.WriteLine($"TR {key} t{i / 120} h{pg.Altitude() - 1000:F0} V{pg.Airspeed:F1} bank{pg.LoadLeanDeg:F0} G{pg.GLoad:F1} st{(pg.Stalled ? 1 : 0)} col{pg.CollapsedFraction:F2} up{pg.Canopy.AxisY.Y:F2} tum{(pg.AcroDetect.TumbleActive ? 1 : 0)} clean{(AcroDetect.CleanFlight(pg) ? 1 : 0)} {pg.Acro.Mode}{(pg.Acro.Settling ? "S" : "")}");
            }
            return r;
        }

        // ---------------------------------------------------------------- pilotes scriptés (clavier)

        /// <summary>Wing over : sellette (E / Q) et frein (D / Q) du côté du virage, en alternance, 2,2 s par côté.</summary>
        static void WingOverPilot(float t, Paraglider pg, ref FlightInput k)
        {
            if (t < 2f || t > 2f + 5 * 2.2f) return;
            float ph = (t - 2f) / 2.2f; int n = (int)ph; bool right = n % 2 == 0; float frac = ph - n;
            if (frac < 0.5f) { if (right) { k.BrakeRightKey = true; k.ShiftRight = 1f; } else { k.BrakeLeftKey = true; k.ShiftLeft = 1f; } }
        }

        /// <summary>Looping : accélérateur 6 s (Z), puis les deux freins à fond (S + Maj) 1,3 s, mains relâchées.</summary>
        static void LoopPilot(float t, Paraglider pg, ref FlightInput k)
        {
            if (t < 6f) k.SpeedbarKey = true;
            else if (t < 7.3f) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
        }

        /// <summary>Spirale : frein droit (D) + sellette droite (E) + accélérateur (Z) pendant `holdS` s, puis relâché.</summary>
        static Pilot SpiralPilot(float holdS) => (float t, Paraglider pg, ref FlightInput k) =>
        {
            if (t < 2f || t > 2f + holdS) return;
            k.BrakeRightKey = true; k.ShiftRight = 1f; k.SpeedbarKey = true;
        };

        /// <summary>SAT : wing over jusqu'à 58° d'inclinaison de charge, puis les deux freins à fond `holdS` s, accélérateur sur la sortie.</summary>
        static Pilot SatPilot(float holdS)
        {
            float latch = -1f; int above = 0;   // le sommet doit durer ~0,1 s (pas un pic de mesure)
            return (float t, Paraglider pg, ref FlightInput k) =>
            {
                if (latch >= 0f)
                {
                    if (t - latch < holdS) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
                    else if (t - latch < holdS + 3.5f) k.SpeedbarKey = true;   // sortie : mains relâchées, puis accélérateur
                    return;
                }
                if (t < 2f) return;
                if (Math.Abs(pg.Acro.LeanSmoothDeg) >= 40f) { if (++above >= 6) { latch = t; return; } } else above = 0;
                float ph = (t - 2f) / 2.2f; int n = (int)ph; bool right = n % 2 == 0; float frac = ph - n;
                if (frac < 0.5f) { if (right) { k.BrakeRightKey = true; k.ShiftRight = 1f; } else { k.BrakeLeftKey = true; k.ShiftLeft = 1f; } }
            };
        }

        /// <summary>Hélicoptère : décrochage (S + Maj) 2 s, puis le frein gauche seul (Q + Maj) 4 s, tout relâché.</summary>
        static void HeliPilot(float t, Paraglider pg, ref FlightInput k)
        {
            if (t < 2f) return;
            if (t < 4f) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
            else if (t < 10f) { k.BrakeLeftKey = true; k.BrakeFullKey = true; }
            else if (t < 13.5f) k.SpeedbarKey = true;   // sortie : mains relâchées, puis accélérateur
        }

        static IEnumerable<TestCaseData> AcroWings()
        {
            yield return new TestCaseData("chmick_pivot", "M").SetName("Pivot_M");
            yield return new TestCaseData("chmick_vortex", "M").SetName("Vortex3_M");
            yield return new TestCaseData("chmick_acro", "M").SetName("Acro_M");
        }

        static string Rep(string name, AcroFigureReport r, Run run)
            => $"{name}: entered={r.Entered} completed={r.Completed} clean={r.CleanExit} rot={r.RotationDeg:F0}° peakG={r.PeakG:F2} during={r.PeakGDuring:F2}/{r.MeanGDuring:F2} sink={r.PeakSinkMs:F1} lost={r.HeightLostM:F0} m / run {run.HeightLost:F0} m, maxG={run.MaxG:F2} stalled={run.StalledSeen}";

        static string All(Run run)
        {
            var d = run.Pg.AcroDetect;
            string F(string n, AcroFigureReport r) => r.Entered ? $"[{n} c={r.Completed} rot={r.RotationDeg:F0} G={r.PeakG:F1}] " : "";
            return F("WO", d.WingOver) + F("LOOP", d.Loop) + F("SPI", d.Spiral) + F("SAT", d.Sat) + F("HEL", d.Helicopter) + F("INF", d.Infinity);
        }

        // ---------------------------------------------------------------- bancs

        // ---------------------------------------------------------------- 1. G et énergie

        [Test]
        public void G_StraightFlightReadsOneAndIsDeterministic()
        {
            var a = Fly("chmick_pivot", "M", (float t, Paraglider pg, ref FlightInput k) => { }, 20f);
            var b = Fly("chmick_pivot", "M", (float t, Paraglider pg, ref FlightInput k) => { }, 20f);
            Assert.That(a.Pg.AcroDetect.GSmooth, Is.EqualTo(1f).Within(0.12f), "vol droit : 1 G");
            Assert.That(a.Pg.AcroDetect.GSmooth, Is.EqualTo(b.Pg.AcroDetect.GSmooth), "déterministe");
            Assert.AreEqual(a.Pg.StateHash(), b.Pg.StateHash());
            a.Pg.AcroDetect.ResetPeaks();
            Assert.That(a.Pg.AcroDetect.GPeak, Is.EqualTo(a.Pg.AcroDetect.GSmooth).Within(1e-6f));
        }

        [Test]
        public void G_SmoothedPeakIsBelowRawAndAboveOne_InATurn()
        {
            var run = Fly("chmick_pivot", "M", (float t, Paraglider pg, ref FlightInput k) => { if (t > 2f) { k.BrakeRightKey = true; k.ShiftRight = 1f; } }, 25f);
            Assert.That(run.Pg.AcroDetect.GPeak, Is.GreaterThan(1.05f), "un virage engagé charge la voile");
            Assert.That(run.Pg.AcroDetect.GPeak, Is.LessThanOrEqualTo(run.MaxG + 0.05f), "le pic lissé ne dépasse pas la lecture brute");
        }

        [Test]
        public void Energy_ReaderIsConsistent()
        {
            var run = Fly("chmick_pivot", "M", (float t, Paraglider pg, ref FlightInput k) => { }, 5f);
            var e = FlightEnergy.Read(run.Pg);
            Assert.That(e.KineticHeightM, Is.EqualTo(e.AirspeedMs * e.AirspeedMs / (2f * Paraglider.G)).Within(0.8f), "v²/2g (vitesse pilote ≈ vitesse voile)");
            Assert.That(e.EnergyHeightM, Is.EqualTo(e.HeightAglM + e.KineticHeightM).Within(1e-3f));
            Assert.That(e.TotalJ, Is.EqualTo(e.KineticJ + e.PotentialJ).Within(1e-2f));
            Assert.That(e.MassKg, Is.EqualTo(85f).Within(1f), "voile + pilote");
            Assert.That(e.LoopSpeedShortfallMs, Is.GreaterThan(1f), "au trim il manque de la vitesse pour boucler");
            var fast = Fly("chmick_pivot", "M", (float t, Paraglider pg, ref FlightInput k) => { k.SpeedbarKey = true; }, 10f);
            Assert.That(FlightEnergy.Read(fast.Pg).LoopSpeedShortfallMs, Is.EqualTo(0f).Within(0.2f).Or.LessThan(1.5f), "à l'accélérateur, il en manque peu ou plus du tout");
        }

        // ---------------------------------------------------------------- 2. figures

        [Test, TestCaseSource(nameof(AcroWings))]
        public void F1_WingOver(string key, string size)
        {
            var run = Fly(key, size, WingOverPilot, 30f);
            var r = run.Pg.AcroDetect.WingOver;
            TestContext.WriteLine(key + Rep(" wingover", r, run));
            Assert.IsTrue(r.Entered && r.Completed, "wing over détecté (deux pics opposés) : " + Rep("wo", r, run));
            Assert.That(r.PeakBankDeg, Is.InRange(45f, 100f), "amplitude");
            Assert.That(r.PeakG, Is.InRange(1.1f, 2.0f), "G pic (spec 1,2 à 1,5)");
            Assert.IsFalse(r.StalledSeen, "pas de décrochage");
            Assert.IsTrue(r.CleanExit, "sortie en vol normal");
            Assert.That(r.HeightLostM, Is.LessThanOrEqualTo(60f), "hauteur perdue ≤ 60 m (minimum de la figure)");
            Assert.That(run.Pg.Acro.Mode, Is.EqualTo(AcroMode.None), "le wing over est du modèle seul : aucun régime");
        }

        [Test, TestCaseSource(nameof(AcroWings))]
        public void F2_Loop(string key, string size)
        {
            var run = Fly(key, size, LoopPilot, 40f);
            var r = run.Pg.AcroDetect.Loop;
            TestContext.WriteLine(key + Rep(" loop", r, run));
            Assert.IsTrue(r.Entered && r.Completed, "looping détecté : " + Rep("loop", r, run));
            Assert.That(r.RotationDeg, Is.InRange(270f, 480f), "un tour de tangage");
            Assert.That(r.PeakGDuring, Is.InRange(2.0f, 3.5f), "G au point bas (spec 2 à 3)");
            Assert.That(run.MaxG, Is.LessThanOrEqualTo(3.6f));
            Assert.IsTrue(r.CleanExit, "sortie en vol normal");
            Assert.That(run.LostBy(20f), Is.LessThanOrEqualTo(150f), "hauteur perdue ≤ 150 m (minimum de la figure)");
            Assert.IsFalse(run.Pg.AcroDetect.Sat.Completed || run.Pg.AcroDetect.Infinity.Completed, "pas confondu avec un SAT");
        }

        [Test, TestCaseSource(nameof(AcroWings))]
        public void F3_AsymmetricSpiral(string key, string size)
        {
            var run = Fly(key, size, SpiralPilot(9f), 40f);
            var r = run.Pg.AcroDetect.Spiral;
            TestContext.WriteLine(key + Rep(" spiral", r, run));
            Assert.IsTrue(r.Entered && r.Completed, "spirale détectée : " + Rep("spiral", r, run));
            Assert.That(r.RotationDeg, Is.GreaterThanOrEqualTo(360f), "au moins un tour tenu");
            Assert.That(r.PeakGDuring, Is.InRange(1.5f, 3.8f), "G (spec 1,5 à 3,5)");
            Assert.That(r.PeakSinkMs, Is.InRange(12f, 22f), "chute (spec 12 à 20)");
            Assert.That(r.PeakBankDeg, Is.InRange(55f, 100f));
            Assert.IsTrue(r.CleanExit, "sortie en vol normal");
            Assert.That(run.LostBy(20f), Is.LessThanOrEqualTo(300f), "hauteur perdue ≤ 300 m (minimum de la figure)");
        }

        [Test, TestCaseSource(nameof(AcroWings))]
        public void F3_EngagedSpiralDoesNotStall(string key, string size)
        {
            // « La spirale engagée décroche encore » (jalons 8 et 9) : sur les voiles de voltige elle tient, sans décrochage ni vrille.
            var run = Fly(key, size, SpiralPilot(9f), 12f);
            Assert.IsFalse(run.Pg.AcroDetect.Spiral.StalledSeen, "aucun décrochage tenu pendant la spirale");
            Assert.That(run.MaxG, Is.LessThan(4.5f), "la charge ne diverge pas (7 à 9 G au modèle seul)");
            Assert.That(run.MaxSink, Is.LessThan(24f));
        }

        [Test, TestCaseSource(nameof(AcroWings))]
        public void F4_Sat(string key, string size)
        {
            var run = Fly(key, size, SatPilot(1.5f), 40f);
            var r = run.Pg.AcroDetect.Sat;
            TestContext.WriteLine(key + Rep(" sat", r, run));
            Assert.IsTrue(r.Entered && r.Completed, "SAT détecté : " + Rep("sat", r, run));
            Assert.That(r.RotationDeg, Is.InRange(330f, 650f), "un tour de culbute");
            Assert.That(run.MaxG, Is.InRange(2.0f, 3.5f), "G pic (spec 2 à 3)");
            Assert.That(r.PeakSinkMs, Is.InRange(10f, 17f), "chute (spec 10 à 15)");
            Assert.IsTrue(r.CleanExit, "sortie en vol normal");
            Assert.That(run.LostBy(20f), Is.LessThanOrEqualTo(250f), "hauteur perdue ≤ 250 m (minimum de la figure)");
            Assert.IsFalse(run.Pg.AcroDetect.Infinity.Completed, "un seul tour : pas un infinity");
        }

        [Test, TestCaseSource(nameof(AcroWings))]
        public void F5_Helicopter(string key, string size)
        {
            var run = Fly(key, size, HeliPilot, 40f);
            var r = run.Pg.AcroDetect.Helicopter;
            TestContext.WriteLine(key + Rep(" heli", r, run));
            Assert.IsTrue(r.Entered && r.Completed, "hélicoptère détecté : " + Rep("heli", r, run));
            Assert.That(r.RotationDeg, Is.GreaterThanOrEqualTo(360f), "au moins un tour à plat");
            Assert.That(r.MeanGDuring, Is.InRange(0.5f, 1.3f), "G pendant la rotation (spec 0,5 à 1)");
            Assert.That(r.PeakGDuring, Is.LessThanOrEqualTo(1.5f));
            Assert.That(r.PeakSinkMs, Is.InRange(8f, 17f), "chute à plat, voile décrochée");
            Assert.IsTrue(r.CleanExit, "sortie en vol normal");
            Assert.That(run.LostBy(20f), Is.LessThanOrEqualTo(250f), "hauteur perdue ≤ 250 m (minimum de la figure)");
        }

        [Test, TestCaseSource(nameof(AcroWings))]
        public void F6_InfinityTumbling(string key, string size)
        {
            var run = Fly(key, size, SatPilot(6f), 45f);
            var r = run.Pg.AcroDetect.Infinity;
            TestContext.WriteLine(key + " " + All(run));
            TestContext.WriteLine(key + Rep(" infinity", r, run));
            Assert.IsTrue(r.Entered && r.Completed, "infinity détecté : " + Rep("inf", r, run));
            Assert.That(r.Count, Is.GreaterThanOrEqualTo(1), "au moins un cycle entier de culbute");
            Assert.That(r.RotationDeg, Is.GreaterThanOrEqualTo(600f), "deux cycles");
            Assert.That(run.MaxG, Is.InRange(3.0f, 5.0f), "G pic (spec 3 à 4 et plus)");
            Assert.IsTrue(r.CleanExit, "sortie en vol normal");
            Assert.That(run.LostBy(25f), Is.LessThanOrEqualTo(400f), "hauteur perdue ≤ 400 m (minimum de la figure)");
        }

        // ---------------------------------------------------------------- 3. voile hors voltige, énergie, non-régression

        [Test]
        public void NonAcroWing_FiguresAreRefusedAndDangerousButNeverCrash()
        {
            foreach (var key in new[] { "niko_bio", "niko_ecole", "piej_cross", "nanard_mini" })
            {
                var spec = WingRange.SpecOf(key, "M");
                Assert.AreEqual("ACRO_WING_REFUSED", AcroRegime.Refusal(spec, AcroFigures.Loop), key);
                Assert.AreEqual("ACRO_WING_REFUSED", AcroRegime.Refusal(spec, AcroFigures.Sat), key);
                Assert.IsNull(AcroRegime.Refusal(WingRange.SpecOf("chmick_pivot", "M"), AcroFigures.Loop));
                foreach (Pilot pilot in new Pilot[] { LoopPilot, SatPilot(1.5f), HeliPilot, SpiralPilot(9f) })
                {
                    var run = Fly(key, "M", pilot, 35f);
                    var d = run.Pg.AcroDetect;
                    Assert.AreEqual(AcroMode.None, run.Pg.Acro.Mode, key + " : aucun régime hors voltige");
                    // Le modèle seul peut culbuter ou vriller (c'est dangereux et réaliste) : on ne vérifie que l'absence de régime et la finitude.
                    Assert.IsTrue(double.IsFinite(run.Pg.Altitude()), key + " : état fini");
                }
                // Le looping tenté sur une voile de classe EN : voile décrochée (dangereux), jamais une figure.
                var loop = Fly(key, "M", LoopPilot, 30f);
                Assert.IsTrue(loop.StalledSeen, key + " : le looping tenté décroche la voile");
            }
        }

        [Test]
        public void NonAcroWings_HaveNoAcroSetAndNormalFlightIsUnchanged()
        {
            int acro = 0;
            foreach (var m in WingRange.Models)
            {
                var spec = m.Spec("M");
                bool isAcro = m.Key == "chmick_acro" || m.Key == "chmick_pivot" || m.Key == "chmick_vortex";
                Assert.AreEqual(isAcro, spec.AcroSet != AcroFigures.None, m.Key);
                if (isAcro) acro++;
            }
            Assert.AreEqual(3, acro, "trois voiles de voltige");
            // Vol normal d'une voile de voltige : mêmes positions avec et sans AcroSet (aucun régime ne s'active).
            Pilot normal = (float t, Paraglider pg, ref FlightInput k) =>
            {
                if (t > 2f && t < 9f) { k.BrakeRightKey = true; }
                if (t > 12f && t < 18f) { k.BrakeLeftKey = true; }
                if (t > 20f && t < 25f) k.SpeedbarKey = true;
                if (t > 32f && t < 34f) k.BrakesBothKey = true;   // freins symétriques à vitesse de vol normale (pas après l'accélérateur : ce serait un looping)
            };
            foreach (var key in new[] { "chmick_pivot", "chmick_vortex", "chmick_acro" })
            {
                var with = Fly(key, "M", normal, 38f);
                var specNone = WingRange.SpecOf(key, "M"); specNone.AcroSet = AcroFigures.None;
                var pg2 = FlightBench.Make(specNone); var ctl = new FlightControls();
                for (int i = 0; i < (int)(38f / FlightBench.Dt); i++)
                {
                    var k = new FlightInput { SymBrakeCap = 1f };
                    normal(i * FlightBench.Dt, pg2, ref k);
                    ctl.Apply(pg2, FlightBench.Dt, false, k);
                    pg2.Step(FlightBench.Dt);
                }
                Assert.AreEqual(pg2.StateHash(), with.Pg.StateHash(), key + " : vol normal identique au bit près (régime vu : " + with.Pg.Acro.Mode + " rot " + with.Pg.Acro.RotationDeg + " " + All(with) + ")");
                Assert.AreEqual(AcroMode.None, with.Pg.Acro.Mode);
            }
        }

        [Test]
        public void Figures_AreDeterministic()
        {
            var a = Fly("chmick_pivot", "M", SatPilot(6f), 30f);
            var b = Fly("chmick_pivot", "M", SatPilot(6f), 30f);
            Assert.AreEqual(a.Pg.StateHash(), b.Pg.StateHash());
            Assert.AreEqual(a.Pg.AcroDetect.Infinity.RotationDeg, b.Pg.AcroDetect.Infinity.RotationDeg);
        }

        [Test]
        public void Loop_WithoutEnergyIsNotBoosted()
        {
            // Sans vitesse (pas d'accélérateur : 12 m/s), tirer les freins ne fait PAS boucler : décrochage, comme dans la réalité.
            var run = Fly("chmick_pivot", "M", (float t, Paraglider pg, ref FlightInput k) => { if (t > 3f && t < 4.3f) { k.BrakesBothKey = true; k.BrakeFullKey = true; } }, 30f);
            Assert.IsFalse(run.Pg.AcroDetect.Loop.Completed, "pas d'énergie : pas de looping");
            Assert.AreEqual(0, (int)run.Pg.Acro.Cycles);
            Assert.IsFalse(run.Pg.Acro.Active);
        }

        [Test]
        public void Loop_HoldingTheBrakesOnTheDorsalSideAbortsTheFigure()
        {
            // « Pas de frein pendant la face dorsale » : les freins gardés tirés après le premier quart de tour font avorter le looping.
            var run = Fly("chmick_pivot", "M", (float t, Paraglider pg, ref FlightInput k) =>
            {
                if (t < 6f) k.SpeedbarKey = true; else if (t < 11f) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
            }, 30f);
            Assert.IsTrue(run.Pg.Acro.Aborted || !run.Pg.AcroDetect.Loop.Completed, "freins tenus en face dorsale : figure avortée");
        }

        /// <summary>Wing over à cadence `period` s, puis deux freins pleins `delay` s après que l'inclinaison de charge a franchi 55° (sommet), tenus `hold` s.</summary>
        static Pilot SatGesture(float period, float delay, float hold)
        {
            float latch = -1f; int above = 0;   // le sommet doit durer ~0,1 s (pas un pic de mesure)
            return (float t, Paraglider pg, ref FlightInput k) =>
            {
                if (latch >= 0f) { if (t - latch >= delay && t - latch < delay + hold) { k.BrakesBothKey = true; k.BrakeFullKey = true; } else if (t - latch >= delay + hold && t - latch < delay + hold + 3.5f) k.SpeedbarKey = true; return; }
                if (t < 2f) return;
                if (Math.Abs(pg.Acro.LeanSmoothDeg) >= 40f) { if (++above >= 6) { latch = t; return; } } else above = 0;
                float ph = (t - 2f) / period; int n = (int)ph; bool right = n % 2 == 0; float frac = ph - n;
                if (frac < 0.5f) { if (right) { k.BrakeRightKey = true; k.ShiftRight = 1f; } else { k.BrakeLeftKey = true; k.ShiftLeft = 1f; } }
            };
        }

        static bool SeesMode(string key, Pilot pilot, AcroMode mode, float seconds = 30f)
        {
            var spec = WingRange.SpecOf(key, "M");
            var pg = FlightBench.Make(spec); var ctl = new FlightControls(); bool seen = false;
            for (int i = 0; i < (int)(seconds / FlightBench.Dt); i++)
            {
                var k = new FlightInput { SymBrakeCap = 1f };
                pilot(i * FlightBench.Dt, pg, ref k);
                ctl.Apply(pg, FlightBench.Dt, false, k);
                pg.Step(FlightBench.Dt);
                seen |= pg.Acro.Mode == mode;
            }
            return seen;
        }

        [Test, TestCaseSource(nameof(AcroWings))]
        public void F4_SatGestureEngagesTheRegime_ManyTimings(string key, string size)
        {
            foreach (float period in new[] { 2.2f, 2.4f, 2.6f })
                foreach (float delay in new[] { 0f, 0.3f, 0.6f })
                    Assert.IsTrue(SeesMode(key, SatGesture(period, delay, 1.5f), AcroMode.Sat), $"{key} cadence {period} s, freins {delay} s après le sommet : Acro.Mode doit passer à Sat");
        }

        [Test, TestCaseSource(nameof(AcroWings))]
        public void F6_InfinityGestureEngagesTheRegime_ManyTimings(string key, string size)
        {
            foreach (float period in new[] { 2.2f, 2.4f, 2.6f })
                foreach (float delay in new[] { 0f, 0.3f, 0.6f })
                    Assert.IsTrue(SeesMode(key, SatGesture(period, delay, 5f), AcroMode.Infinity, 40f), $"{key} cadence {period} s, freins {delay} s après le sommet, tenus : Acro.Mode doit passer à Infinity");
        }

        [Test]
        public void F4_SatNeverEngagesWithoutTheWingOverTop()
        {
            // Freins pleins à plat (sans sommet de wing over) : pas de SAT.
            Assert.IsFalse(SeesMode("chmick_pivot", (float t, Paraglider pg, ref FlightInput k) => { if (t > 3f && t < 5f) { k.BrakesBothKey = true; k.BrakeFullKey = true; } }, AcroMode.Sat));
        }
    }
}
