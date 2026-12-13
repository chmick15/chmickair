using System;
using NUnit.Framework;
using ChMickair.Sim.Audio;

// v27 : musiques d'ambiance procédurales (Ciel Bémol et Vallée, calmres et montées) : tempo et longueur de boucle,
// déterminisme, niveau, absence de clics (sauts entre échantillons, raccord de la boucle), pistes distinctes,
// reconnaissance des noms de pistes.
namespace ChMickair.Sim.Tests
{
    [Category("V27")]
    public class AmbienceMusicTests
    {
        static readonly AmbienceTrack[] Tracks =
        {
            AmbienceTrack.CielBemol, AmbienceTrack.CielBemolMontee, AmbienceTrack.Vallee, AmbienceTrack.ValleeMontee,
        };

        [Test]
        public void TempiMatchTheValidatedTracks()
        {
            Assert.AreEqual(69, Math.Round(60.0 * AmbienceMusic.Rate / AmbienceMusic.BeatSamples(AmbienceTrack.CielBemol)));
            Assert.AreEqual(94, Math.Round(60.0 * AmbienceMusic.Rate / AmbienceMusic.BeatSamples(AmbienceTrack.CielBemolMontee)));
            Assert.AreEqual(84, Math.Round(60.0 * AmbienceMusic.Rate / AmbienceMusic.BeatSamples(AmbienceTrack.Vallee)));
            Assert.AreEqual(104, Math.Round(60.0 * AmbienceMusic.Rate / AmbienceMusic.BeatSamples(AmbienceTrack.ValleeMontee)));
        }

        [Test]
        public void LoopsAreSixteenWholeBars([Values] AmbienceTrack track)
        {
            Assert.AreEqual(AmbienceMusic.BeatSamples(track) * AmbienceMusic.TotalBeats, AmbienceMusic.LoopSamples(track));
            Assert.AreEqual(AmbienceMusic.BarSamples(track) * AmbienceMusic.Bars, AmbienceMusic.LoopSamples(track));
            double seconds = AmbienceMusic.LoopSamples(track) / (double)AmbienceMusic.Rate;
            Assert.That(seconds, Is.InRange(35.0, 62.0), $"boucle de 16 mesures à {AmbienceMusic.Bpm(track)} BPM");
        }

        [Test]
        public void RenderIsDeterministicAndHasTheRightLength([Values] AmbienceTrack track)
        {
            var loop = AmbienceMusic.Render(track);
            Assert.AreEqual(AmbienceMusic.LoopSamples(track), loop.Length);
            var again = AmbienceMusic.Render(track);
            for (int i = 0; i < loop.Length; i += 9973)
                Assert.AreEqual(loop[i], again[i], 0f, "même boucle à chaque rendu (graine fixe)");
        }

        [Test]
        public void LevelIsAudibleButNotLoud([Values] AmbienceTrack track)
        {
            var loop = AmbienceMusic.Render(track);
            float peak = 0f;
            double sq = 0, sum = 0;
            foreach (var x in loop) { peak = Math.Max(peak, Math.Abs(x)); sq += x * x; sum += x; }
            Assert.That(peak, Is.InRange(0.40f, 0.46f), "pic fixé à 0,45");
            Assert.That(Math.Sqrt(sq / loop.Length), Is.GreaterThan(0.02), "pas silencieuse");
            Assert.That(Math.Abs(sum / loop.Length), Is.LessThan(0.02), "pas de décalage continu");
        }

        [Test]
        public void NoClicksBetweenSamples([Values] AmbienceTrack track)
        {
            var loop = AmbienceMusic.Render(track);
            double maxStep = 0;
            for (int i = 1; i < loop.Length; i++) maxStep = Math.Max(maxStep, Math.Abs(loop[i] - loop[i - 1]));
            Assert.That(maxStep, Is.LessThan(0.12), "aucun saut brusque entre deux échantillons");
        }

        [Test]
        public void LoopSeamIsContinuous([Values] AmbienceTrack track)
        {
            var loop = AmbienceMusic.Render(track);
            double maxStep = 0;
            for (int i = 1; i < loop.Length; i++) maxStep = Math.Max(maxStep, Math.Abs(loop[i] - loop[i - 1]));
            double seam = Math.Abs(loop[0] - loop[loop.Length - 1]);
            Assert.That(seam, Is.LessThanOrEqualTo(maxStep + 1e-6), "raccord sans clic");
            Assert.That(seam, Is.LessThan(0.12));
        }

        [Test]
        public void TheFourTracksDiffer()
        {
            var rendered = new float[Tracks.Length][];
            for (int t = 0; t < Tracks.Length; t++) rendered[t] = AmbienceMusic.Render(Tracks[t]);
            int n = Math.Min(Math.Min(rendered[0].Length, rendered[1].Length), Math.Min(rendered[2].Length, rendered[3].Length));
            for (int a = 0; a < Tracks.Length; a++)
                for (int b = a + 1; b < Tracks.Length; b++)
                {
                    double diff = 0, energy = 0;
                    for (int i = 0; i < n; i++)
                    {
                        double x = rendered[a][i], y = rendered[b][i];
                        diff += (x - y) * (x - y);
                        energy += x * x;
                    }
                    Assert.That(diff / Math.Max(energy, 1e-9), Is.GreaterThan(0.2), $"{Tracks[a]} et {Tracks[b]} distinctes");
                }
        }

        [Test]
        public void TrackNamesAreRecognised()
        {
            Assert.IsTrue(AmbienceMusic.TryParse("ciel-bemol", out var t1));
            Assert.AreEqual(AmbienceTrack.CielBemol, t1);
            Assert.IsTrue(AmbienceMusic.TryParse("CielBemolMontee", out var t2));
            Assert.AreEqual(AmbienceTrack.CielBemolMontee, t2);
            Assert.IsTrue(AmbienceMusic.TryParse("vallée", out var t3));
            Assert.AreEqual(AmbienceTrack.Vallee, t3);
            Assert.IsTrue(AmbienceMusic.TryParse("vallee_montee", out var t4));
            Assert.AreEqual(AmbienceTrack.ValleeMontee, t4);
            Assert.IsFalse(AmbienceMusic.TryParse("inconnue", out var t5));
            Assert.AreEqual(AmbienceTrack.Vallee, t5, "piste par défaut en cas de nom inconnu");
        }
    }
}
