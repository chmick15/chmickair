using System;
using System.Numerics;
using NUnit.Framework;

// Crash à ~5 g (retours client v12) : après un crash, la voile retombe au sol en 5 s au plus, même avec du vent
// (3 m/s), sur plat et sur pente de 35° (pente raide enneigée) ; les suspentes ne s'étirent jamais au-delà de
// 1,01 × leur longueur au repos pendant la chute de la voile. Le pilote est lâché de 1,5 m à 7 m/s (impact vertical).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class CrashCanopyTests
    {
        const float Dt = 1f / 120f;
        const float LieDeadlineS = 5f;
        const float LineTolerance = 1.01f;

        /// <summary>Sol incliné : hauteur = tan × x (monte vers +x), grille 4 km, origine à x = −2000 m.</summary>
        static Heightfield Slope(float deg)
        {
            const int n = 161;
            const float sp = 25f, ox = -2000f;
            float tan = MathF.Tan(deg * MathF.PI / 180f);
            var data = new float[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    data[j * n + i] = tan * (ox + i * sp);
            return Heightfield.FromArrays(ox, -2000f, sp, n, data);
        }

        static float MaxLineRatio(Paraglider pg)
        {
            float m = 0f;
            var shift = new Vector3(-pg.WeightShiftActual * Paraglider.WeightShiftM, 0f, 0f);
            foreach (var ln in pg.Lines)
                m = MathF.Max(m, Vector3.Distance(pg.Pilot.ToWorld(ln.PilotPoint + shift), pg.Canopy.ToWorld(ln.CanopyPoint)) / ln.RestLength);
            return m;
        }

        /// <summary>Crash : vol de 2 s à 30 m (cap de départ), puis chute verticale à 7 m/s, pilote à 1,5 m du sol.</summary>
        static Paraglider Crash(float slopeDeg, Vector3 wind, float impactMs = 7f)
        {
            var pg = new Paraglider(WingSpec.BiosS(), Slope(slopeDeg), new UniformWindAtmosphere(wind));
            pg.StartInFlight(new Vector3(0f, 30f, 0f), 0f);
            for (int i = 0; i < 2 * 120; i++) pg.Step(Dt);
            var feet = pg.PilotWorldPosition();
            float dy = pg.Hf.HeightAt(feet.X, feet.Z) + 1.5f - feet.Y;
            pg.Pilot.Position += new Vector3(0f, dy, 0f);
            pg.Canopy.Position += new Vector3(0f, dy, 0f);
            pg.Pilot.Velocity = new Vector3(0f, -impactMs, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < 10 * 120 && pg.CurrentState != Paraglider.State.Crashed; i++) pg.Step(Dt);
            return pg;
        }

        public static System.Collections.Generic.IEnumerable<TestCaseData> Cases()
        {
            foreach (float slope in new[] { 0f, 35f })
                foreach (Vector3 wind in new[] { new Vector3(0f, 0f, 3f), new Vector3(0f, 0f, -3f), new Vector3(3f, 0f, 0f), new Vector3(-3f, 0f, 0f) })
                    yield return new TestCaseData(slope, wind)
                        .SetName($"crash 5 g pente {slope}° vent {wind.X:F0}/{wind.Z:F0} m/s : voile couchée en ≤ 5 s");
        }

        [Test, TestCaseSource(nameof(Cases))]
        public void CanopyLiesWithin5sAfterCrash(float slope, Vector3 wind)
        {
            var pg = Crash(slope, wind);
            Assert.AreEqual(Paraglider.State.Crashed, pg.CurrentState, "le pilote crashe");
            float tDown = -1f, worst = 0f;
            for (int i = 0; i < (int)(8f / Dt); i++)
            {
                pg.Step(Dt);
                worst = MathF.Max(worst, MaxLineRatio(pg));
                if (tDown < 0f && pg.CanopyDown) tDown = i * Dt;
            }
            TestContext.WriteLine($"couchée à {tDown:F2} s, rapport max suspentes {worst:F3}, relevé possible {pg.CanStandUp}");
            Assert.IsTrue(tDown >= 0f && tDown <= LieDeadlineS, "voile couchée dans les 5 s");
            Assert.That(worst, Is.LessThanOrEqualTo(LineTolerance), "suspentes ≤ 1,01 pendant la chute de la voile");
        }

        [Test]
        public void StandUpIsProposedAfterCrashOnSteepSlope()
        {
            var pg = Crash(35f, new Vector3(0f, 0f, 3f));
            // Remise (frein tenu) puis relevé : le relevé doit être proposé dans les 30 s.
            bool stand = false;
            for (int i = 0; i < 30 * 120 && !stand; i++)
            {
                pg.CmdBrakeLeft = pg.CmdBrakeRight = (pg.CanopyNeedsRighting || pg.RightingProgress > 0f) ? 0.6f : 0f;
                if (pg.CanStandUp) { stand = true; break; }
                pg.Step(Dt);
            }
            Assert.IsTrue(stand, "relevé proposé (voile remise, pilote au repos) sur pente de 35°");
            Assert.IsTrue(pg.StandUp());
            for (int i = 0; i < 6 * 120 && pg.CurrentState == Paraglider.State.Crashed; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "relevé fini : posé, debout");
            Assert.AreEqual(0f, pg.LyingFraction, 1e-4f, "pilote debout");
        }
    }
}
