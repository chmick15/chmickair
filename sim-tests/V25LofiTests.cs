using System;
using NUnit.Framework;
using ChMickair.Sim.Audio;

// v25 : musique d'accompagnement en vol (boucle lo-fi procédurale) : tempo et longueur de boucle, déterminisme,
// niveau, absence de clics (sauts entre échantillons, raccord de la boucle), sections distinctes.
namespace ChMickair.Sim.Tests
{
    [Category("V25")]
    public class V25LofiTests
    {
        static float[] _loop;
        static float[] Loop => _loop ??= LofiMusic.Render();

        [Test]
        public void Tempo90BpmAndWholeBars()
        {
            Assert.AreEqual(90, Math.Round(60.0 * LofiMusic.Rate / LofiMusic.BeatSamples));
            Assert.AreEqual(16 * LofiMusic.BarSamples, LofiMusic.LoopSamples);
            Assert.That(LofiMusic.LoopSamples / (double)LofiMusic.Rate, Is.InRange(40.0, 45.0), "boucle d'environ 43 s");
        }

        [Test]
        public void RenderIsDeterministicAndHasTheRightLength()
        {
            Assert.AreEqual(LofiMusic.LoopSamples, Loop.Length);
            var again = LofiMusic.Render();
            Assert.That(again.Length == Loop.Length, "même longueur");
            for (int i = 0; i < Loop.Length; i += 9973)
                Assert.AreEqual(Loop[i], again[i], 0f, "même boucle à chaque rendu (graine fixe)");
        }

        [Test]
        public void LevelIsAudibleButNotLoud()
        {
            float peak = 0f;
            double sq = 0, sum = 0;
            foreach (var x in Loop) { peak = Math.Max(peak, Math.Abs(x)); sq += x * x; sum += x; }
            Assert.That(peak, Is.InRange(0.40f, 0.46f), "pic fixé à 0,45");
            Assert.That(Math.Sqrt(sq / Loop.Length), Is.GreaterThan(0.02), "pas silencieuse");
            Assert.That(Math.Abs(sum / Loop.Length), Is.LessThan(0.02), "pas de décalage continu");
        }

        [Test]
        public void NoClicksBetweenSamples()
        {
            double maxStep = 0;
            for (int i = 1; i < Loop.Length; i++) maxStep = Math.Max(maxStep, Math.Abs(Loop[i] - Loop[i - 1]));
            Assert.That(maxStep, Is.LessThan(0.12), "aucun saut brusque entre deux échantillons");
        }

        [Test]
        public void LoopSeamIsContinuous()
        {
            // Raccord de la fin au début : le saut n'excède pas le plus grand saut interne.
            double maxStep = 0;
            for (int i = 1; i < Loop.Length; i++) maxStep = Math.Max(maxStep, Math.Abs(Loop[i] - Loop[i - 1]));
            double seam = Math.Abs(Loop[0] - Loop[Loop.Length - 1]);
            Assert.That(seam, Is.LessThanOrEqualTo(maxStep + 1e-6), "raccord sans clic");
            Assert.That(seam, Is.LessThan(0.12));
        }

        [Test]
        public void SectionsDiffer()
        {
            int sec = LofiMusic.BarSamples * LofiMusic.BarsPerSection;
            for (int a = 0; a < LofiMusic.Sections; a++)
                for (int b = a + 1; b < LofiMusic.Sections; b++)
                {
                    double diff = 0, energy = 0;
                    for (int i = 0; i < sec; i++)
                    {
                        float x = Loop[a * sec + i], y = Loop[b * sec + i];
                        diff += (x - y) * (x - y);
                        energy += x * x;
                    }
                    Assert.That(diff / Math.Max(energy, 1e-9), Is.GreaterThan(0.2), $"sections {a} et {b} variées");
                }
        }
    }
}
