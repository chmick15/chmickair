using System;
using ChMickair.Sim.Audio;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// <summary>Sons du pilote (lot 4) : vent selon la tête, grincements, sifflement des suspentes.</summary>
    [Category("FpvPosture")]
    public class PilotEarLawTests
    {
        [Test]
        public void WindMovesToTheExposedEar()
        {
            Assert.AreEqual(0f, PilotEarLaw.Pan(0f), 1e-5f, "de face : au milieu");
            Assert.Greater(PilotEarLaw.Pan(90f), 0.5f, "regard à gauche : vent sur l'oreille droite");
            Assert.Less(PilotEarLaw.Pan(-90f), -0.5f);
            Assert.AreEqual(1f, PilotEarLaw.Gain(0f), 1e-5f);
            Assert.Greater(PilotEarLaw.Gain(90f), PilotEarLaw.Gain(0f)); Assert.Less(PilotEarLaw.Gain(180f), PilotEarLaw.Gain(0f));
            Assert.Less(PilotEarLaw.Brightness(180f), 0.7f, "dans le dos : plus sourd");
        }

        [Test]
        public void LinesSingWithSpeedAndLoad()
        {
            Assert.AreEqual(0f, PilotEarLaw.LineLoudness(8f, 1f), "vol lent : silence");
            Assert.Greater(PilotEarLaw.LineLoudness(18f, 1f), PilotEarLaw.LineLoudness(12f, 1f));
            Assert.Greater(PilotEarLaw.LineLoudness(18f, 3f), PilotEarLaw.LineLoudness(18f, 1f));
            Assert.LessOrEqual(PilotEarLaw.LineLoudness(60f, 9f), 1f);
            Assert.That(PilotEarLaw.LinePitch(60f, 9f), Is.InRange(0.7f, 1.5f));
        }

        [Test]
        public void HarnessIsSilentInSteadyFlightAndCreaksWhenLoadChanges()
        {
            var c = new HarnessCreak(); int n = 0;
            for (int i = 0; i < 3600; i++) if (c.Step(1f / 60f, 1f + 0.01f * MathF.Sin(i * 0.05f), 0f) > 0f) n++;
            Assert.AreEqual(0, n, "une minute de vol stable : aucun grincement");
            float t = 0f, last = -9f;
            for (int i = 0; i < 1200; i++)
            {
                t += 1f / 60f;
                if (c.Step(1f / 60f, 1.5f + MathF.Sin(t * 3f), MathF.Sin(t * 1.5f)) <= 0f) continue;
                Assert.GreaterOrEqual(t - last, HarnessCreak.MinGapS - 0.02f, "jamais en rafale"); last = t; n++;
            }
            Assert.That(n, Is.InRange(5, 29), "20 s de wing-over");
        }
    }
}
