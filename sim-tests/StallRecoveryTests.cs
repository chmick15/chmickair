using System;
using System.Collections.Generic;
using System.Linq;
using ChMickair.Sim;
using NUnit.Framework;

namespace ChMickair.SimTests
{
    /// <summary>Retour client du 24/12/2026 : « impossible de récupérer quelle que soit la voile » après un décrochage. Mains hautes,
    /// chaque voile doit revoler d'elle-même, quelle que soit la façon dont elle a décroché.</summary>
    [Parallelizable(ParallelScope.All)]
    public class StallRecoveryTests
    {
        const float Dt = FlightBench.Dt;
        static IEnumerable<string> AllModels() => WingRange.Models.Select(m => m.Key);

        static FlightInput Both() => new FlightInput { BrakesBothKey = true, BrakeFullKey = true };
        static FlightInput Side(bool full) => new FlightInput { BrakeRightKey = true, ShiftRight = 1f, BrakeFullKey = full };

        static readonly (string Name, Func<float, FlightInput> Keys, float End)[] Entries =
        {
            ("symétrique bref", t => t < 2f ? default : Both(), 5.5f),
            ("symétrique tenu", t => t < 2f ? default : Both(), 11f),
            ("un frein tenu", t => t < 2f ? default : Side(true), 12f),
            ("virage puis deux freins", t => t < 2f ? default : t < 5f ? Side(false) : Both(), 8.5f),
            ("spirale puis deux freins", t => t < 2f ? default : t < 8f ? Side(true) : Both(), 11.5f),
            ("accéléré puis deux freins", t => t < 6f ? new FlightInput { SpeedbarKey = true } : Both(), 9.5f),
        };

        [Test, TestCaseSource(nameof(AllModels))]
        public void HandsUpAlwaysFliesAgain(string key)
        {
            foreach (var e in Entries)
            {
                var pg = FlightBench.Make(WingRange.SpecOf(key, "M"));
                var c = new FlightControls();
                for (float t = 0f; t < e.End; t += Dt)
                {
                    var k = e.Keys(t);
                    k.SymBrakeCap = 1f;
                    c.Apply(pg, Dt, false, k);
                    pg.Step(Dt);
                }
                float ok = 0f, back = -1f;
                for (float t = 0f; t < 25f && back < 0f; t += Dt)
                {
                    c.Apply(pg, Dt, false, new FlightInput { SymBrakeCap = 1f });
                    pg.Step(Dt);
                    ok = IncidentBench.Flying(pg) ? ok + Dt : 0f;
                    if (ok >= 2f) back = t - 2f;
                }
                Assert.That(back, Is.GreaterThanOrEqualTo(-0.1f), key + ", " + e.Name + " : mains hautes, la voile revole");
                Assert.That(back, Is.LessThan(10f), key + ", " + e.Name + " : reprise rapide");
            }
        }

        [Test]
        public void HoldingTheBrakesKeepsTheStall()
        {
            var pg = FlightBench.Make(WingRange.SpecOf("piej_vieja", "M"));
            var c = new FlightControls();
            int stalled = 0, n = 0;
            for (float t = 0f; t < 12f; t += Dt)
            {
                var k = t < 2f ? default : Both();
                k.SymBrakeCap = 1f;
                c.Apply(pg, Dt, false, k);
                pg.Step(Dt);
                Assert.That(pg.Recovering && pg.BrakeLeft > Paraglider.HandsUpBrake, Is.False, "freins tenus : aucune aide");
                if (t > 6f) { n++; if (pg.Stalled) stalled++; }
            }
            Assert.That(stalled, Is.GreaterThan(n * 8 / 10), "freins tenus : le décrochage dure");
        }
    }
}
