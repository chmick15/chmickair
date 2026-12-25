using System;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// <summary>Sensations de la vue pilote (lot 2) : tête en ressort, G, virage, rafales, chocs.</summary>
    [Category("FpvPosture")]
    public class HeadMotionTests
    {
        const float Dt = 1f / 60f;
        static HeadMotion Run(float s, Vector3 accel, float g = 1f, float turn = 0f, float gust = 0f, float free = 1f, float k = 1f, float dt = Dt)
        {
            var h = new HeadMotion();
            for (int i = 0; i < (int)Math.Round(s / dt); i++) h.Step(dt, accel * dt, g, turn, gust, free, k);
            return h;
        }

        [Test]
        public void StraightFlightKeepsTheImageStill()
        {
            var h = Run(3f, Vector3.Zero);
            Assert.AreEqual(0f, h.Offset.Length(), 1e-5f);
            Assert.AreEqual(0f, h.PitchDeg, 1e-4f); Assert.AreEqual(0f, h.YawDeg, 1e-4f); Assert.AreEqual(0f, h.RollDeg, 1e-4f);
        }

        [Test]
        public void GLoadPressesTheHeadDown()
        {
            var h = Run(3f, new Vector3(0f, 9.81f, 0f), 2f, 40f);
            Assert.IsTrue(h.Offset.Y < -0.02f && h.Offset.Y > -0.05f, "2 G : quelques centimètres, " + h.Offset.Y);
            Assert.IsTrue(h.PitchDeg > 1f && h.PitchDeg < 2f, "menton : " + h.PitchDeg);
        }

        [Test]
        public void GazeLeadsIntoTheTurnUnlessThePlayerLooksAround()
        {
            Assert.IsTrue(Run(3f, Vector3.Zero, 1.1f, 20f).YawDeg > 4f, "à droite");
            Assert.IsTrue(Run(3f, Vector3.Zero, 1.1f, -20f).YawDeg < -4f, "à gauche");
            Assert.AreEqual(0f, Run(3f, Vector3.Zero, 1.1f, 20f, 0f, 0f).YawDeg, 1e-3f, "le joueur regarde déjà ailleurs");
            Assert.IsTrue(Run(6f, Vector3.Zero, 3f, 400f).YawDeg <= HeadMotion.MaxLeadDeg + 0.01f);
        }

        [Test]
        public void TouchdownShockIsFeltThenFades()
        {
            var h = new HeadMotion();
            h.Step(Dt, new Vector3(0f, 2f, 0f), 1f, 0f, 0f, 1f, 1f);   // 2 m/s arrêtés d'un coup
            float worst = 0f;
            for (int i = 0; i < 20; i++) { h.Step(Dt, Vector3.Zero, 1f, 0f, 0f, 1f, 1f); worst = Math.Min(worst, h.Offset.Y); }
            Assert.IsTrue(worst < -0.03f, "choc visible : " + worst);
            for (int i = 0; i < 50; i++) h.Step(Dt, Vector3.Zero, 1f, 0f, 0f, 1f, 1f);
            Assert.IsTrue(h.Offset.Length() < 0.003f, "revenu en une seconde : " + h.Offset.Length());
        }

        [Test]
        public void TurbulenceTremblesOnlyWhenTheAirReallyMoves()
        {
            Assert.AreEqual(0f, Run(2f, Vector3.Zero, 1f, 0f, 0.5f).PitchDeg, 1e-3f, "air calme");
            var h = new HeadMotion(); float max = 0f;
            for (int i = 0; i < 240; i++) { h.Step(Dt, Vector3.Zero, 1f, 0f, 8f, 1f, 1f); max = Math.Max(max, Math.Abs(h.PitchDeg)); }
            Assert.IsTrue(max > 0.15f && max <= HeadMotion.MaxTrembleDeg + 1e-3f, "air agité : " + max);
        }

        [Test]
        public void StaysBoundedWhateverHappensAndIgnoresTeleports()
        {
            var rng = new Random(3); var h = new HeadMotion();
            for (int i = 0; i < 6000; i++)
            {
                var dv = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 8f;
                h.Step(0.004f + 0.05f * (float)rng.NextDouble(), dv, 6f * (float)rng.NextDouble(), 800f * ((float)rng.NextDouble() - 0.5f), 40f * (float)rng.NextDouble(), 1f, 1f);
                Assert.IsTrue(h.Offset.Length() <= HeadMotion.MaxOffsetM + 1e-4f);
                Assert.IsTrue(Math.Abs(h.PitchDeg) < 8f && Math.Abs(h.YawDeg) < 13f && Math.Abs(h.RollDeg) < 3f);
            }
            h = new HeadMotion();
            h.Step(Dt, new Vector3(50f, 0f, 0f), 1f, 0f, 0f, 1f, 1f);
            for (int i = 0; i < 10; i++) h.Step(Dt, Vector3.Zero, 1f, 0f, 0f, 1f, 1f);
            Assert.AreEqual(0f, h.Offset.Length(), 1e-6f, "téléportation : pas de choc");
        }

        [Test]
        public void ZeroIntensityIsAStillImageAndFrameRateDoesNotMatter()
        {
            var off = Run(2f, new Vector3(0f, 9.81f, 0f), 2f, 30f, 8f, 1f, 0f);
            Assert.AreEqual(0f, off.Offset.Length() + Math.Abs(off.PitchDeg) + Math.Abs(off.YawDeg) + Math.Abs(off.RollDeg), 1e-6f);
            var a = Run(2f, new Vector3(0f, 6f, 0f), 1.6f, 15f, 0f, 1f, 1f, 1f / 30f);
            var b = Run(2f, new Vector3(0f, 6f, 0f), 1.6f, 15f, 0f, 1f, 1f, 1f / 120f);
            Assert.AreEqual(b.Offset.Y, a.Offset.Y, 0.004f); Assert.AreEqual(b.YawDeg, a.YawDeg, 0.1f);
        }
    }
}
