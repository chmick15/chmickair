using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// Critères d'acceptation chiffrés du dossier docs/recherche/physique-reference.md, § 12.
// Un test par critère (identifiant du dossier en tête de test, source entre parenthèses).
// Conditions par défaut : Windtech Bios S, PTV 85 kg, air calme, 1 000 m ISA, vitesses TAS,
// 40 s de mise en régime, moyenne sur 15 s.
//
// Un critère NON ATTEINT est marqué [Ignore("…écart mesuré…")] au lieu d'être affaibli.
// Les critères dont la grandeur n'est pas encore modélisée (thermiques, profil de vent,
// Dryden) sont marqués [Ignore] avec la raison.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    [Category("Physique-reference")]
    public class FlightCriteriaTests
    {
        const float Dt = FlightBench.Dt;
        static WingSpec Spec => WingSpec.BiosS();
        const float G = Paraglider.G;

        // Polaire aux freins partagée (0 → 80 cm par pas de 2,5 cm), 1 000 m, 85 kg.
        static readonly Lazy<List<FlightBench.SteadyResult>> Polar =
            new Lazy<List<FlightBench.SteadyResult>>(() => FlightBench.BrakePolar(Spec, 80f, 2.5f));
        static readonly Lazy<FlightBench.SteadyResult> Trim = new Lazy<FlightBench.SteadyResult>(() => FlightBench.Steady(Spec, 0, 0, 0));
        static readonly Lazy<FlightBench.SteadyResult> Top = new Lazy<FlightBench.SteadyResult>(() => FlightBench.Steady(Spec, 0, 0, 1));

        /// <summary>Vitesse mini stabilisée : la plus basse vitesse de la polaire non décrochée.</summary>
        static FlightBench.SteadyResult MinSpeed => Polar.Value.Where(p => !p.Stalled).OrderBy(p => p.Kmh).First();
        /// <summary>Chute mini : la plus faible chute non décrochée.</summary>
        static FlightBench.SteadyResult MinSink => Polar.Value.Where(p => !p.Stalled).OrderBy(p => p.Sink).First();
        /// <summary>Premier point décroché de la polaire (course de frein en cm).</summary>
        static float StallBrakeCm => Polar.Value.First(p => p.Stalled).BrakeCm;

        // =====================================================================
        // 12.1 Polaire et performances
        // =====================================================================

        [Test]
        public void P1_TrimSpeed()   // Hook 3 25 : 38,2 [M] ; Orbea 2 : 37 [C]
        {
            float v = Trim.Value.Kmh;
            TestContext.WriteLine($"P1 trim {v:F2} km/h");
            Assert.That(v, Is.InRange(36.5f, 39.5f), $"vitesse bras hauts {v:F1} km/h (cible 38,0 ± 1,5)");
        }

        [Test]
        public void P2_TopSpeed()    // Hook 3 : 51,8 [M]
        {
            float v = Top.Value.Kmh;
            TestContext.WriteLine($"P2 accéléré {v:F2} km/h");
            Assert.That(v, Is.InRange(47.5f, 52.5f), $"vitesse accélérée {v:F1} km/h (cible 50 ± 2,5)");
        }

        [Test]
        public void P3_MinSpeed()    // EN 4.1.3 < 25 [N] ; Hook 3 24,1 [M]
        {
            float v = MinSpeed.Kmh;
            TestContext.WriteLine($"P3 vitesse mini {v:F2} km/h à {MinSpeed.BrakeCm:F1} cm");
            Assert.That(v, Is.InRange(22.5f, 25.5f), $"vitesse mini {v:F1} km/h (cible 24 ± 1,5 et < 25)");
            Assert.That(v, Is.LessThan(25f));
        }

        [Test]
        public void P4_MinSink()     // Hook 3 : 1,02 m/s [M]
        {
            float s = MinSink.Sink;
            TestContext.WriteLine($"P4 chute mini {s:F3} m/s à {MinSink.Kmh:F1} km/h");
            Assert.That(s, Is.InRange(0.95f, 1.15f), $"chute mini {s:F2} m/s (cible 1,05 ± 0,10)");
        }

        [Test]
        public void P5_SinkSpeed()   // Hook 3 : 33,2 km/h, soit V_min + 9,1 [M]
        {
            float v = MinSink.Kmh;
            float vmin = MinSpeed.Kmh;
            TestContext.WriteLine($"P5 vitesse à chute mini {v:F1} km/h, vitesse mini {vmin:F1}");
            Assert.That(v, Is.InRange(31f, 35f), $"vitesse à chute mini {v:F1} km/h (cible 33 ± 2)");
            Assert.That(v - vmin, Is.GreaterThanOrEqualTo(7f), $"écart à la vitesse mini {v - vmin:F1} km/h (≥ 7)");
        }

        [Test]
        public void P6_MaxGlide()    // Hook 3 : 9,3 à 37,4 km/h [M]
        {
            var best = Polar.Value.OrderByDescending(p => p.Glide).First();
            TestContext.WriteLine($"P6 finesse max {best.Glide:F2} à {best.Kmh:F1} km/h");
            Assert.That(best.Glide, Is.InRange(8.7f, 9.7f), $"finesse max {best.Glide:F2} (cible 9,2 ± 0,5)");
            Assert.That(best.Kmh, Is.InRange(36f, 40f), $"vitesse de finesse max {best.Kmh:F1} km/h");
        }

        [Test]
        public void P7_BrakeRange()  // EN 4.1.3 > 10 [N] ; Hook 3 : 14 km/h [M]
        {
            float range = Trim.Value.Kmh - MinSpeed.Kmh;
            TestContext.WriteLine($"P7 plage aux freins {range:F1} km/h");
            Assert.That(range, Is.GreaterThanOrEqualTo(12f), $"plage aux freins {range:F1} km/h (≥ 12)");
        }

        [Test]
        public void P8_SecondRegime()   // forme de polaire [M] [T]
        {
            float minSink = MinSink.Sink;
            float atMinSpeed = MinSpeed.Sink;
            TestContext.WriteLine($"P8 chute à la vitesse mini {atMinSpeed:F2} m/s (chute mini {minSink:F2})");
            Assert.That(atMinSpeed, Is.GreaterThanOrEqualTo(minSink + 0.3f), $"second régime : {atMinSpeed:F2} vs {minSink:F2} m/s");
            // Pas de saut brusque entre deux réglages de frein à 5 % d'écart (4 cm) avant le décrochage.
            var pts = Polar.Value.Where(p => !p.Stalled).ToList();
            float maxJump = 0f;
            for (int i = 2; i < pts.Count; i++) maxJump = MathF.Max(maxJump, MathF.Abs(pts[i].Sink - pts[i - 2].Sink));
            TestContext.WriteLine($"P8 saut maximal de chute entre réglages {maxJump:F2} m/s");
            Assert.That(maxJump, Is.LessThanOrEqualTo(0.5f), $"saut de chute {maxJump:F2} m/s entre réglages de 5 cm");
        }

        [Test]
        public void P9_TopSinkAndGlide()   // classes [E], Hook 3 implicite
        {
            var t = Top.Value;
            TestContext.WriteLine($"P9 accéléré : chute {t.Sink:F2} m/s, finesse {t.Glide:F2}");
            Assert.That(t.Sink, Is.InRange(2.0f, 2.6f), $"chute à vitesse max {t.Sink:F2} m/s");
            Assert.That(t.Glide, Is.InRange(6.0f, 7.5f), $"finesse à vitesse max {t.Glide:F2}");
        }

        [Test]
        public void P10_MassSimilarity()   // [T] ; Arolla 2 [C]
        {
            var a = FlightBench.Steady(Spec, 0, 0, 0, ptv: 95f);
            var b = FlightBench.Steady(Spec, 0, 0, 0, ptv: 75f);
            float ratio = a.Kmh / b.Kmh;
            float expected = MathF.Sqrt(95f / 75f);
            TestContext.WriteLine($"P10 V95/V75 = {ratio:F4} (√(95/75) = {expected:F4}), finesse {a.Glide:F2} / {b.Glide:F2}");
            Assert.That(ratio, Is.EqualTo(expected).Within(0.02f * expected));
            Assert.That(MathF.Abs(a.Glide - b.Glide), Is.LessThanOrEqualTo(0.2f), "finesse ± 0,2");
        }

        [Test]
        public void P11_AltitudeSimilarity()   // [T] [R27]
        {
            float ias0 = 0f, iasMax = 0f, iasMin = float.MaxValue;
            foreach (float h in new[] { 200f, 1000f, 2000f, 3000f, 4000f })   // 0 m non testé : le banc pose le pilote sur le sol plat
            {
                var r = FlightBench.Steady(Spec, 0, 0, 0, altitude: h);
                float rho = Atmosphere.AirDensity(h);
                float ias = r.Kmh * MathF.Sqrt(rho / 1.225f);
                if (h == 1000f) ias0 = ias;
                iasMax = MathF.Max(iasMax, ias); iasMin = MathF.Min(iasMin, ias);
                TestContext.WriteLine($"P11 {h,5:F0} m : TAS {r.Kmh:F2}, IAS {ias:F2} km/h");
            }
            Assert.That((iasMax - iasMin) / ias0, Is.LessThanOrEqualTo(0.01f), "IAS constante à ±1 %");
        }

        [Test]
        public void P12_IsaDensity()   // [R27]
        {
            float[] expected = { 1.2250f, 1.1116f, 1.0065f, 0.9091f };
            for (int i = 0; i < 4; i++)
            {
                float r = Atmosphere.AirDensity(1000f * i);
                Assert.That(r, Is.EqualTo(expected[i]).Within(0.001f * expected[i]), $"ρ({1000 * i} m)");
            }
        }

        [Test]
        public void P13_SymmetricBrakeTravel()   // EN 4.1.4 [N] ; Hook 3 : 65 cm [M]
        {
            float cm = StallBrakeCm;
            TestContext.WriteLine($"P13 décrochage symétrique à {cm:F1} cm");
            Assert.That(cm, Is.GreaterThanOrEqualTo(60f), $"débattement jusqu'au décrochage {cm:F1} cm (≥ 60)");
        }

        // =====================================================================
        // 12.2 Virages, spirale
        // =====================================================================

        /// <summary>Virage stabilisé : ω mesuré, inclinaison de charge (résultante des suspentes),
        /// inclinaison de l'axe mi-mousquetons → voile, vitesse air, facteur de charge.</summary>
        static (float omega, float bank, float load, float tas, float g, float sink) StableTurn(WingSpec spec, float brakeRight, float shift)
        {
            var pg = FlightBench.Make(spec);
            for (int i = 0; i < 20 * 120; i++)
            {
                float k = SimMath.Clamp(i / 240f, 0f, 1f);
                pg.CmdBrakeRight = brakeRight * k;
                pg.WeightShift = shift * k;
                pg.Step(Dt);
            }
            float prev = pg.CanopyHeadingDeg, turned = 0f, bank = 0f, load = 0f, tas = 0f, g = 0f, sink = 0f;
            int n = 20 * 120;
            for (int i = 0; i < n; i++)
            {
                pg.Step(Dt);
                turned += MathF.Abs(FlightBench.WrapF(pg.CanopyHeadingDeg - prev, -180f, 180f));
                prev = pg.CanopyHeadingDeg;
                bank += MathF.Abs(pg.BankDeg); load += MathF.Abs(pg.LoadLeanDeg);
                tas += pg.Airspeed; g += pg.GLoad; sink += -pg.Vario;
            }
            float T = n * Dt;
            return (turned * SimMath.Deg2Rad / T, bank / n, load / n, tas / n, g / n, sink / n);
        }

        [Test]
        public void V1_TurnRate()   // [T] : ω = g·tan φ / V, φ = inclinaison de charge (résultante des suspentes)
        {
            var t = StableTurn(Spec, 0.5f, 0f);
            float phi = t.load * SimMath.Deg2Rad;
            float expected = G * MathF.Tan(phi) / t.tas;
            TestContext.WriteLine($"V1 ω {t.omega:F4} rad/s, φ charge {t.load:F1}° (axe {t.bank:F1}°), V {t.tas:F2} m/s, théorie {expected:F4}");
            Assert.That(t.omega, Is.EqualTo(expected).Within(0.10f * expected), $"ω mesuré {t.omega:F4} vs g·tanφ/V {expected:F4}");
        }

        [Test]
        public void V2_LoadFactor()   // [T] : n = 1/cos φ (accéléromètre pilote)
        {
            var t = StableTurn(Spec, 0.5f, 0f);
            float expected = 1f / MathF.Cos(t.load * SimMath.Deg2Rad);
            TestContext.WriteLine($"V2 n {t.g:F3}, 1/cos φ charge {expected:F3}");
            Assert.That(t.g, Is.EqualTo(expected).Within(0.05f * expected));
        }

        [Test]
        public void V3_SinkInTurn30()   // [T] : 1,3-1,8 m/s à φ = 30°
        {
            // Freinage (balayage par pas de 2,5 %) dont l'inclinaison de charge moyenne est la plus
            // proche de 30°. Au-delà de ~75 % de frein, l'inclinaison redescend (la voile se rapproche
            // du décrochage) : une dichotomie n'a pas de sens sur cette courbe non monotone.
            float best = float.MaxValue, bestB = 0f, bestLoad = 0f, bestSink = 0f;
            for (float b = 0.5f; b <= 0.9f + 1e-4f; b += 0.025f)
            {
                var t = StableTurn(Spec, b, 0f);
                if (MathF.Abs(t.load - 30f) < best) { best = MathF.Abs(t.load - 30f); bestB = b; bestLoad = t.load; bestSink = t.sink; }
            }
            TestContext.WriteLine($"V3 frein {bestB:P1} : φ charge {bestLoad:F1}°, chute {bestSink:F2} m/s");
            Assert.That(bestLoad, Is.InRange(28f, 32f), $"inclinaison de charge atteinte {bestLoad:F1}° (30 ± 2)");
            Assert.That(bestSink, Is.InRange(1.3f, 1.8f), $"chute en virage à φ {bestLoad:F1}° : {bestSink:F2} m/s");
        }

        [Test]
        public void V4_SpiralReach()   // EN 4.1.9 et 4.1.22 [N] ; DHV 3,5-5 G [M]
        {
            var s = IncidentBench.Spiral(Spec, 60f, 1f, 14f);
            TestContext.WriteLine($"V4 {s}");
            Assert.That(s.MaxSink, Is.GreaterThanOrEqualTo(14f), $"chute max {s.MaxSink:F1} m/s (≥ 14)");
            Assert.That(s.MaxG, Is.GreaterThanOrEqualTo(3f), $"facteur de charge max {s.MaxG:F2} G (≥ 3)");
            Assert.That(s.LastTurnS, Is.LessThanOrEqualTo(4f), $"360° en {s.LastTurnS:F2} s (≤ 4)");
        }

        [Test]
        public void V5_SpiralBounds()   // DHV [M]
        {
            var s = IncidentBench.Spiral(Spec, 60f, 1f, 14f);
            TestContext.WriteLine($"V5 chute max {s.MaxSink:F1} m/s, {s.MaxG:F2} G");
            Assert.That(s.MaxSink, Is.LessThanOrEqualTo(25f));
            Assert.That(s.MaxG, Is.LessThanOrEqualTo(5.5f));
        }

        [Test]

        [Ignore("V6 : sortie de spirale en 1 689° (cible < 720°), fermeture 92 %, inclinaison 160° à l'entrée : roulis et incidence non amortis en sortie (§ 15.18)")]
        public void V6_SpiralExit()   // EN 4.1.22 [N]
        {
            var s = IncidentBench.Spiral(Spec, 60f, 1f, 14f);
            TestContext.WriteLine($"V6 {s}");
            Assert.That(s.Exited, Is.True, "sortie spontanée");
            Assert.That(s.ExitDeg, Is.LessThan(720f), $"sortie en {s.ExitDeg:F0}° (< 720)");
            Assert.That(s.MaxCollapseExit, Is.LessThanOrEqualTo(0.10f), $"fermeture pendant la sortie {s.MaxCollapseExit:P0}");
        }

        [Test]

        [Ignore("V7 : spirale douce non obtenue (25 cm de frein sans sellette : 1,8 m/s, 360° en 27,8 s, pas de spirale ; cible 3-5 m/s) (§ 15.18)")]
        public void V7_GentleSpiral()   // EN 4.1.8 [N] ; procédure 3-5 m/s [R15]
        {
            var s = IncidentBench.Spiral(Spec, 25f, 0f, 3f);
            TestContext.WriteLine($"V7 {s}");
            Assert.That(s.Exited, Is.True, "sortie spontanée");
            Assert.That(s.MaxSink, Is.InRange(3f, 5f), $"chute en spirale douce {s.MaxSink:F2} m/s");
        }

        [Test]
        public void V8_SeatOnlyTurn()   // test existant : sellette seule
        {
            var t = FlightBench.Turn(Spec, 0f, 1f);
            TestContext.WriteLine($"V8 sellette : 360° en {t.Period:F1} s");
            Assert.That(t.Period, Is.LessThan(90f));
        }

        // =====================================================================
        // 12.3 Dynamique
        // =====================================================================

        [Test]

        [Ignore("D1 : amortissement ζ = 0,12 (cible 0,2-0,6) ; période 1,46 s dans la plage (§ 15.18)")]
        public void D1_ShortPeriod()   // Benedetti [R22] : 1-3 s, ζ 0,2-0,6
        {
            var r = IncidentBench.ShortPeriod(Spec);
            TestContext.WriteLine($"D1 période {r.period:F2} s, ζ {r.zeta:F2}, pic {r.peakDeg:F2}");
            Assert.That(r.period, Is.InRange(1f, 3f));
            Assert.That(r.zeta, Is.InRange(0.2f, 0.6f));
        }

        [Test]
        public void D2_PitchPendulum()   // Benedetti [R22] : 4-9 s ; Nagy et Rohács ≈ 5 s
        {
            var amps = IncidentBench.PitchOscillation(Spec, out float period);
            TestContext.WriteLine($"D2 période {period:F2} s, {amps.Count} extremums, amplitudes {string.Join(" ", amps.Take(8).Select(a => a.ToString("F2")))}");
            Assert.That(period, Is.InRange(4f, 9f));
            Assert.That(amps.Count, Is.GreaterThanOrEqualTo(7), "moins de 3 cycles observés");
            Assert.That(amps[6] / amps[0], Is.LessThanOrEqualTo(0.5f), "amplitude divisée par 2 en 3 cycles");
        }

        [Test]
        public void D3_SpeedbarRelease()   // EN 4.1.5 [N]
        {
            var r = IncidentBench.SpeedbarRelease(Spec);
            TestContext.WriteLine($"D3 {r}");
            Assert.That(r.SurgeDeg, Is.LessThan(30f), $"abattée {r.SurgeDeg:F1}°");
            Assert.That(r.MaxCollapse, Is.LessThanOrEqualTo(0.10f), "pas de fermeture");
        }

        [Test]

        [Ignore("D4 : pics de roulis 17,4 / 11,3 / 14,2 / 8,9 / 11,7 / 6,9° : le 3e pic dépasse le 2e, amortissement en roulis insuffisant (§ 15.18)")]
        public void D4_RollDamping()   // EN 4.1.7 [N]
        {
            var amps = IncidentBench.RollImpulse(Spec);
            TestContext.WriteLine($"D4 pics de roulis : {string.Join(" ", amps.Take(6).Select(a => a.ToString("F2")))}");
            Assert.That(amps.Count, Is.GreaterThanOrEqualTo(2));
            for (int i = 1; i < amps.Count; i++)
                Assert.That(amps[i], Is.LessThanOrEqualTo(amps[i - 1] + 0.5f), $"pic {i} plus grand que le précédent");
        }

        [Test]

        [Ignore("D5 : 180° aux élévateurs arrière en 28,2 s (cible < 20 s) ; pas de décrochage (§ 15.18)")]
        public void D5_RearRiserTurn()   // EN 4.1.23 [N]
        {
            var r = IncidentBench.RearRiserTurn(Spec, 15f);
            TestContext.WriteLine($"D5 180° en {r.seconds:F1} s, décrochage {r.stalled}");
            Assert.That(r.seconds, Is.GreaterThan(0f), "180° non atteint en 40 s");
            Assert.That(r.seconds, Is.LessThan(20f));
            Assert.IsFalse(r.stalled);
        }

        [Test]
        public void D6_CommandRobustness()   // robustesse [E]
        {
            var sp = IncidentBench.SpeedbarRelease(Spec);
            var br = IncidentBench.BrakeRelease(Spec, 50f);
            TestContext.WriteLine($"D6 accéléré : {sp}\nD6 freins : {br}");
            Assert.That(sp.MaxNodeSpeed, Is.LessThan(30f));
            Assert.That(br.MaxNodeSpeed, Is.LessThan(30f));
            Assert.That(sp.MaxLineTensionG, Is.LessThan(10f));
            Assert.That(br.MaxLineTensionG, Is.LessThan(10f));
        }

        // =====================================================================
        // 12.4 Incidents
        // =====================================================================

        [Test]
        public void I1_FullStall()   // EN 4.1.13 [N]
        {
            var s = IncidentBench.FullStall(Spec);
            TestContext.WriteLine($"I1 {s}");
            Assert.That(s.SurgeDeg, Is.LessThanOrEqualTo(30f), $"abattée {s.SurgeDeg:F0}° (≤ 30)");
            Assert.That(s.MaxCollapseAfter, Is.LessThanOrEqualTo(0.30f), $"fermeture après {s.MaxCollapseAfter:P0}");
            Assert.That(s.EntryBackDeg, Is.LessThan(45f), $"bascule arrière {s.EntryBackDeg:F0}°");
        }

        [Test]
        public void I2_Parachutal()   // EN 4.1.11 [N]
        {
            var r = IncidentBench.Parachutal(Spec);
            TestContext.WriteLine($"I2 {r}");
            Assert.That(r.Exited, Is.True, "pas de sortie");
            Assert.That(r.ExitS, Is.LessThan(3f), $"sortie en {r.ExitS:F2} s");
            Assert.That(r.SurgeDeg, Is.InRange(0f, 30f), $"abattée {r.SurgeDeg:F0}°");
        }

        [Test]
        public void I3_AsymmetricCollapse50()   // EN 4.1.14 [N]
        {
            var c = IncidentBench.Collapse(Spec, 0.5f);
            TestContext.WriteLine($"I3 {c}");
            Assert.That(c.TurnBeforeReopenDeg, Is.LessThan(180f));
            Assert.That(c.TotalTurnDeg, Is.LessThan(360f));
            Assert.That(c.ReopenS, Is.GreaterThan(0f), "pas de réouverture spontanée");
        }

        [Test]

        [Ignore("I4 : grande fermeture accélérée non reproduite : chute max 2,4 m/s, abattée 7° (DHV : 15-24 m/s, 60-90°) (§ 15.18)")]
        public void I4_LargeAcceleratedCollapse()   // DHV [M]
        {
            var c = IncidentBench.Collapse(Spec, 0.5f, accelerated: true);
            TestContext.WriteLine($"I4 {c}");
            Assert.That(c.MaxSink, Is.InRange(15f, 24f), $"chute max {c.MaxSink:F1} m/s");
            Assert.That(c.SurgeDeg, Is.InRange(60f, 90f), $"abattée {c.SurgeDeg:F0}°");
            Assert.That(c.AltLoss, Is.InRange(40f, 60f), $"perte d'altitude {c.AltLoss:F0} m");
            Assert.That(c.TotalTurnDeg, Is.InRange(180f, 360f), $"virage {c.TotalTurnDeg:F0}°");
        }

        [Test]

        [Ignore("I5 : vol droit impossible : contre-frein 58 cm contre 65 cm de décrochage (marge 11 %), dérive 56°/10 s, 180° côté ouvert non atteint (§ 15.18)")]
        public void I5_HeldCollapse()   // EN 4.1.15 [N]
        {
            var h = IncidentBench.HeldCollapse(Spec, StallBrakeCm);
            TestContext.WriteLine($"I5 {h}");
            Assert.That(h.Straight, Is.True, "vol droit impossible");
            Assert.That(h.Turn180S, Is.GreaterThan(0f).And.LessThan(10f), $"180° côté ouvert en {h.Turn180S:F1} s");
            Assert.That(h.CounterBrakeCm, Is.LessThan(0.5f * h.StallBrakeCm), "marge de frein < 50 %");
        }

        [Test]
        public void I6_FrontalCollapse()   // EN 4.1.10 [N] ; DHV [M]
        {
            var c = IncidentBench.Frontal(Spec, 0.5f);
            TestContext.WriteLine($"I6 {c}");
            Assert.That(c.BackDeg, Is.LessThan(45f), $"bascule arrière {c.BackDeg:F0}°");
            Assert.That(c.ReopenS, Is.GreaterThan(0f).And.LessThan(3f), $"réouverture en {c.ReopenS:F2} s");
            Assert.That(c.TotalTurnDeg, Is.LessThan(90f));
        }

        [Test]

        [Ignore("I7 : oreilles + accélérateur 2,99 m/s (cible 3,5-4,5) ; oreilles seules 2,59 m/s dans la plage ; oreilles à 31,8 km/h contre 38,9 au trim (§ 15.18)")]
        public void I7_BigEars()   // DHV [M]
        {
            var ears = IncidentBench.BigEars(Spec, false);
            var earsSpeed = IncidentBench.BigEars(Spec, true);
            float trim = Trim.Value.Kmh;
            TestContext.WriteLine($"I7 oreilles {ears}\noreilles + accélérateur {earsSpeed}");
            Assert.That(ears.Sink, Is.InRange(2.5f, 3.0f), $"chute oreilles {ears.Sink:F2} m/s");
            Assert.That(ears.Kmh, Is.InRange(trim - 5f, trim + 0.5f), "vitesse oreilles vs trim");
            Assert.That(earsSpeed.Sink, Is.InRange(3.5f, 4.5f), $"chute oreilles + accélérateur {earsSpeed.Sink:F2} m/s");
        }

        [Test]

        [Ignore("I8 : abattée 34° au relâché des B (cible <= 30°) ; sortie 4,3 s (cible < 3) ; chute 9,0 m/s dans la plage (§ 15.18)")]
        public void I8_BLineStall()   // DHV [M] ; EN 4.1.19 [N]
        {
            var r = IncidentBench.BLineStall(Spec);
            TestContext.WriteLine($"I8 {r}");
            Assert.That(r.SteadySink, Is.InRange(6f, 10f), $"chute décrochage aux B {r.SteadySink:F2} m/s");
            Assert.That(r.Exited, Is.True, "pas de sortie");
            Assert.That(r.ExitS, Is.LessThan(3f));
            Assert.That(r.SurgeDeg, Is.InRange(0f, 30f));
        }

        [Test]
        public void I9_SpinTendency()   // EN 4.1.16-18 [N]
        {
            var t = IncidentBench.SpinTendency(Spec, 60f);
            var p = IncidentBench.ProvokedSpin(Spec);
            TestContext.WriteLine($"I9 {t}\nI9 vrille provoquée {p}");
            Assert.IsFalse(t.Spun, "vrille au frein seul tiré franchement");
            if (p.Spun) Assert.That(p.RotationAfterReleaseDeg, Is.LessThan(90f), "vrille non arrêtée en 90°");
        }

        [Test]
        public void I10_IncidentsDisabledCannotCollapse()   // test existant
        {
            var pg = FlightBench.Make(Spec);
            pg.IncidentsEnabled = false;
            for (int i = 0; i < 600; i++) pg.Step(Dt);
            pg.ProvokeCollapse(-1, 0.5f);
            Assert.AreEqual(0f, pg.CollapsedFraction);
        }

        // =====================================================================
        // 12.5 Décollage, atterrissage, sol
        // =====================================================================

        [Test]
        public void L1_TakeoffAirspeed()   // [T] : vitesse air à l'envol entre V_min et trim (23-38 km/h)
        {
            var region = TestData.Region;
            var p = region.Poi("deco_alpages");
            var pg = new Paraglider(Spec, region.Hf, new Atmosphere());
            pg.PrepareLaunch(region.PoiPosition("deco_alpages"), p.HeadingDeg * SimMath.Deg2Rad);
            float kmh = -1f;
            bool onFoot = false;   // pieds posés pendant la course (le premier tick de course n'est pas un envol)
            for (int i = 0; i < 30 * 120 && kmh < 0f; i++)
            {
                pg.RunInput = pg.CurrentState != Paraglider.State.Flying ? 1f : 0f;
                pg.RaiseInput = pg.RunInput;   // Z/Haut : courir ET tirer les A
                pg.Step(Dt);
                // Envol = les pieds quittent le sol pendant la course. L'état « Flying » n'arrive
                // qu'à 1,5 m de hauteur, après une accélération de ~0,7 s (42 km/h) : ce n'est pas l'envol.
                if (pg.CurrentState == Paraglider.State.Ground)
                {
                    if (pg.FeetOnGround) onFoot = true;
                    else if (onFoot) kmh = pg.Airspeed * 3.6f;
                }
            }
            TestContext.WriteLine($"L1 vitesse air à l'envol {kmh:F1} km/h (TAS, altitude du décollage {p.Y:F0} m)");
            Assert.That(kmh, Is.InRange(23f, 38f), $"vitesse air à l'envol {kmh:F1} km/h");
        }

        [Test]
        public void L4_NoPenetrationIntoObstacle()   // avenant : aucune pénétration > 5 cm
        {
            var wall = new BoxObstacle(new Vector3(-50f, 0f, -30f), new Vector3(50f, 80f, -20f));
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere()) { Obstacles = wall };
            pg.StartInFlight(new Vector3(0f, 30f, 0f), 0f);
            float maxPen = 0f;
            for (int i = 0; i < 40 * 120; i++)
            {
                pg.Step(Dt);
                maxPen = MathF.Max(maxPen, pg.MaxPenetration);
            }
            TestContext.WriteLine($"L4 pénétration max {maxPen * 100f:F1} cm, état {pg.CurrentState}, événement {pg.EventText}");
            Assert.That(pg.LastContact.Id, Is.EqualTo("test:wall"), "la voile n'a jamais touché le mur : test sans portée");
            Assert.That(maxPen, Is.LessThanOrEqualTo(0.05f), "pénétration d'un nœud dans un obstacle");
        }

        // =====================================================================
        // 12.6 Aérologie (A1-A7 du dossier § 9) : non implémentée. Aucun test tant que le modèle
        // (profil logarithmique du vent, thermiques, Dryden, pente) n'existe pas : un test vide passerait sans rien vérifier.
        // =====================================================================

        // =====================================================================
        // 12.7 Numérique
        // =====================================================================

        [Test]

        [Ignore("N1 : chute à dt = 1/240 s de 1,171 m/s contre 1,211 à 1/120 (-3,3 %) ; trim -0,2 % ; la chute oscille de ±0,1 m/s (§ 15.18)")]
        public void N1_TimeStepIndependence()   // [T]
        {
            var fine = FlightBench.Steady(Spec, 0, 0, 0, dt: 1f / 240f);
            var coarse = FlightBench.Steady(Spec, 0, 0, 0, dt: 1f / 60f);
            var mid = Trim.Value;
            TestContext.WriteLine($"N1 trim 1/60 {coarse.Kmh:F3}, 1/120 {mid.Kmh:F3}, 1/240 {fine.Kmh:F3} km/h ; chute {coarse.Sink:F4} / {mid.Sink:F4} / {fine.Sink:F4}");
            Assert.That(MathF.Abs(coarse.Kmh - fine.Kmh) / fine.Kmh, Is.LessThan(0.005f), "trim < 0,5 %");
            Assert.That(MathF.Abs(coarse.Sink - fine.Sink) / fine.Sink, Is.LessThan(0.01f), "chute < 1 %");
        }

        [Test]
        public void N2_GalileanInvariance()   // [T]
        {
            var still = Trim.Value;
            foreach (var w in new[] { new Vector3(10f, 0f, 0f), new Vector3(0f, 0f, 15f), new Vector3(-7f, 0f, 7f) })
            {
                var r = FlightBench.Steady(Spec, 0, 0, 0, atmosphere: new UniformWindAtmosphere(w));
                TestContext.WriteLine($"N2 vent {w}: vitesse air {r.Kmh:F3} km/h, chute {r.Sink:F4} m/s");
                Assert.That(MathF.Abs(r.Kmh - still.Kmh), Is.LessThanOrEqualTo(0.1f), $"vitesse air avec vent {w}");
                Assert.That(MathF.Abs(r.Sink - still.Sink), Is.LessThanOrEqualTo(0.01f), $"chute avec vent {w}");
            }
        }

        [Test]
        public void N3_FloatingOrigin()   // [T]
        {
            var far = FlightBench.Steady(Spec, 0, 0, 0, start: new Vector3(100000f, 0f, -100000f));
            var still = Trim.Value;
            TestContext.WriteLine($"N3 à 141 km : {far.Kmh:F3} km/h, chute {far.Sink:F4} m/s ; origine : {still.Kmh:F3}, {still.Sink:F4}");
            Assert.That(MathF.Abs(far.Kmh - still.Kmh) / still.Kmh, Is.LessThanOrEqualTo(0.001f));
            Assert.That(MathF.Abs(far.Sink - still.Sink) / still.Sink, Is.LessThanOrEqualTo(0.001f));
        }

        [Test]
        public void N4_Determinism()   // ADR-005 (test existant reformulé)
        {
            var a = FlightBench.Make(Spec);
            var b = FlightBench.Make(Spec);
            for (int i = 0; i < 2000; i++)
            {
                a.CmdBrakeLeft = b.CmdBrakeLeft = 0.3f * (1f + MathF.Sin(i * 0.01f)) * 0.5f;
                a.Step(Dt); b.Step(Dt);
            }
            Assert.AreEqual(a.StateHash(), b.StateHash());
        }

        [Test]
        public void N5_EnergyBalance()   // [T] : m·g·V_z = traînée × V
        {
            var pg = FlightBench.Make(Spec);
            for (int i = 0; i < 40 * 120; i++) pg.Step(Dt);
            double pAero = 0, sink = 0;
            int n = 15 * 120;
            for (int i = 0; i < n; i++)
            {
                pg.Step(Dt);
                pAero += pg.AeroPower; sink += -pg.Vario;
            }
            pAero /= n; sink /= n;
            float mg = (pg.Canopy.GravityMass + pg.Pilot.GravityMass) * G;
            TestContext.WriteLine($"N5 puissance aéro {-pAero:F1} W, m·g·V_z {mg * sink:F1} W");
            Assert.That(MathF.Abs((float)(-pAero) - mg * (float)sink) / (mg * (float)sink), Is.LessThanOrEqualTo(0.02f));
        }

        // =====================================================================
        // Budget de calcul (hors critères § 12)
        // =====================================================================

        [Test, NonParallelizable]   // v34 : mesure de temps — seule, sinon les tests voisins faussent le chronomètre
        public void StepTimeBudget()   // consigne : < 0,3 ms par tick de 1/120 s
        {
            var pg = FlightBench.Make(Spec);
            for (int i = 0; i < 600; i++) pg.Step(Dt);          // échauffement
            var sw = Stopwatch.StartNew();
            const int ticks = 2400;
            for (int i = 0; i < ticks; i++) pg.Step(Dt);
            sw.Stop();
            double msPerTick = sw.Elapsed.TotalMilliseconds / ticks;
            TestContext.WriteLine($"temps par tick (vol) : {msPerTick:F4} ms");
            Assert.That(msPerTick, Is.LessThan(0.3), "budget de 0,3 ms par tick dépassé");
        }

        // =====================================================================
        // Utilitaires
        // =====================================================================

        /// <summary>Pavé plein : obstacle de test (mur) pour la collision voile / pilote.</summary>
        sealed class BoxObstacle : IObstacles
        {
            readonly Vector3 _min, _max;
            public BoxObstacle(Vector3 min, Vector3 max) { _min = min; _max = max; }

            public bool Overlap(Vector3 c, float r, out Contact contact)
            {
                var q = Vector3.Clamp(c, _min, _max);
                var d = c - q;
                float dist = d.Length();
                if (dist >= r && dist > 0f) { contact = default; return false; }
                Vector3 n;
                float depth;
                if (dist > 1e-6f) { n = d / dist; depth = r - dist; }
                else
                {
                    // Centre à l'intérieur : sortie par la face la plus proche.
                    float dx = MathF.Min(c.X - _min.X, _max.X - c.X), dy = MathF.Min(c.Y - _min.Y, _max.Y - c.Y), dz = MathF.Min(c.Z - _min.Z, _max.Z - c.Z);
                    if (dx <= dy && dx <= dz) n = new Vector3(c.X - _min.X < _max.X - c.X ? -1f : 1f, 0f, 0f);
                    else if (dy <= dz) n = new Vector3(0f, c.Y - _min.Y < _max.Y - c.Y ? -1f : 1f, 0f);
                    else n = new Vector3(0f, 0f, c.Z - _min.Z < _max.Z - c.Z ? -1f : 1f);
                    depth = r + MathF.Min(dx, MathF.Min(dy, dz));
                }
                contact = new Contact { Kind = ObstacleKind.Building, Normal = n, Depth = depth, Id = "test:wall" };
                return true;
            }

            public bool SweepSphere(Vector3 a, Vector3 b, float r, out float t, out Contact contact)
            {
                t = 1f; contact = default;
                for (int i = 0; i <= 20; i++)
                {
                    float s = i / 20f;
                    if (Overlap(Vector3.Lerp(a, b, s), r, out contact)) { t = s; return true; }
                }
                return false;
            }
        }
    }
}
