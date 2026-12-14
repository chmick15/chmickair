using System;
using System.Diagnostics;
using NUnit.Framework;
using ChMickair.Sim.Audio;

// Chantier 6 (a) : « Volt » (mélodic techno 124 BPM, 16 mesures, rendu par blocs) et mix 0,40 en manche de compétition.
namespace ChMickair.Sim.Tests
{
    [Category("V34Volt")]
    public class VoltMusicTests
    {
        static float[] _all;       // boucle complète, stéréo entrelacée (≈ 12 Mo)
        static float[] All()
        {
            if (_all != null) return _all;
            var r = new VoltMusic.Renderer();
            _all = new float[VoltMusic.TotalSamples * 2];
            var blk = new float[VoltMusic.MaxBlockFrames * 2];
            int pos = 0;
            for (int b = 0; b < VoltMusic.Blocks; b++)
            {
                int n = r.RenderBlock(b, blk);
                Array.Copy(blk, 0, _all, pos * 2, n * 2);
                pos += n;
            }
            Assert.AreEqual(VoltMusic.TotalSamples, pos);
            return _all;
        }

        static double Rms(float[] x, int bar0, int bars)
        {
            int a = VoltMusic.BarStartSample(bar0), b = VoltMusic.BarStartSample(bar0 + bars);
            double sq = 0;
            for (int i = a * 2; i < b * 2; i++) sq += (double)x[i] * x[i];
            return Math.Sqrt(sq / ((b - a) * 2));
        }

        [Test]
        public void TempoIs124AndLengthIs16Bars()
        {
            Assert.AreEqual(124.0, VoltMusic.Bpm);
            Assert.AreEqual(16, VoltMusic.Bars);
            Assert.AreEqual(16 * 4 * 60.0 / 124.0, VoltMusic.DurationSeconds, 1.0 / VoltMusic.Rate, "durée exacte (≈ 30,97 s), sans dérive");
            Assert.AreEqual(124.0, 60.0 * VoltMusic.Rate * 4 * VoltMusic.Bars / VoltMusic.TotalSamples, 1e-3, "tempo réel à 1/1000 BPM");
            Assert.That(VoltMusic.DurationSeconds, Is.InRange(30.5, 31.5));
            int sum = 0;
            for (int b = 0; b < VoltMusic.Blocks; b++) { sum += VoltMusic.BlockFrames(b); Assert.That(VoltMusic.BlockFrames(b), Is.LessThan(VoltMusic.MaxBlockFrames)); }
            Assert.AreEqual(VoltMusic.TotalSamples, sum, "les blocs couvrent la boucle exactement");
            // Un kick tous les temps : 4 par mesure, les mesures de beat ont bien 4 coups espacés d'un temps (60/124 s).
            Assert.AreEqual(60.0 / 124.0 * VoltMusic.Rate, VoltMusic.BarSamplesExact / 4, 1e-6);
        }

        [Test]
        public void RenderIsDeterministic()
        {
            var a = new float[VoltMusic.MaxBlockFrames * 2];
            var b = new float[VoltMusic.MaxBlockFrames * 2];
            int n = new VoltMusic.Renderer().RenderBlock(1, a);
            new VoltMusic.Renderer().RenderBlock(1, b);
            for (int i = 0; i < n * 2; i++) Assert.AreEqual(a[i], b[i], 0f);
        }

        [Test]
        public void RenderIsIndependentOfBlockSplit()
        {
            // Mesures 6–9 rendues d'un coup = jointure des blocs 0 (mesures 6-7) et 1 (8-9) : mêmes échantillons.
            var r = new VoltMusic.Renderer();
            var whole = new float[VoltMusic.MaxBlockFrames * 2];
            int nw = r.RenderBars(6, 4, whole);
            var b0 = new float[VoltMusic.MaxBlockFrames * 2];
            var b1 = new float[VoltMusic.MaxBlockFrames * 2];
            int n0 = r.RenderBlock(0, b0); r.RenderBlock(1, b1);
            int off = VoltMusic.BarStartSample(6);
            double maxDiff = 0;
            for (int i = 0; i < nw; i++)
                for (int c = 0; c < 2; c++)
                {
                    int g = off + i;
                    float expect = g < n0 ? b0[g * 2 + c] : b1[(g - n0) * 2 + c];
                    maxDiff = Math.Max(maxDiff, Math.Abs(whole[i * 2 + c] - expect));
                }
            TestContext.Out.WriteLine($"écart max de découpage {maxDiff:E2}");
            Assert.That(maxDiff, Is.LessThan(2e-4), "raccord des blocs identique au rendu continu");
        }

        [Test]
        public void LevelsAreWithinOtherTracksBounds()
        {
            var x = All();
            float peak = 0f; double sq = 0, sum = 0;
            foreach (var v in x) { peak = Math.Max(peak, Math.Abs(v)); sq += (double)v * v; sum += v; }
            double rms = Math.Sqrt(sq / x.Length);
            TestContext.Out.WriteLine($"peak {peak:F4} rms {rms:F4} dc {sum / x.Length:F5}");
            Assert.That(peak, Is.InRange(0.30f, VoltMusic.Peak), "crête sous le plafond doux 0,45 (jamais d'écrêtage)");
            Assert.That(peak, Is.LessThan(0.4501f));
            Assert.That(rms, Is.GreaterThan(0.03).And.LessThan(0.20), "ni silencieuse ni forte (même ordre que « dale »)");
            Assert.That(Math.Abs(sum / x.Length), Is.LessThan(0.02), "pas de décalage continu");
            Assert.That(peak / rms, Is.LessThan(14.0), "rapport crête/RMS raisonnable");
        }

        [Test]
        public void LoopSeamIsContinuousAndHasNoClicks()
        {
            var x = All();
            double maxStep = 0;
            for (int c = 0; c < 2; c++)
                for (int i = 1; i < VoltMusic.TotalSamples; i++)
                    maxStep = Math.Max(maxStep, Math.Abs(x[i * 2 + c] - x[(i - 1) * 2 + c]));
            TestContext.Out.WriteLine($"maxStep {maxStep:F4}");
            Assert.That(maxStep, Is.LessThan(0.40), "aucun saut brusque (seulement les attaques de bruit des percussions)");
            int last = VoltMusic.TotalSamples - 1;
            for (int c = 0; c < 2; c++)
                Assert.That(Math.Abs(x[c] - x[last * 2 + c]), Is.LessThanOrEqualTo(maxStep + 1e-6), "raccord de boucle 16 → 0 sans clic");
            // Autour du raccord et de la frontière des blocs, pas plus de saut que partout ailleurs.
            int mid = VoltMusic.BlockFrames(0);
            double m = 0;
            for (int i = mid - 16; i < mid + 16; i++) m = Math.Max(m, Math.Abs(x[i * 2] - x[(i - 1) * 2]));
            Assert.That(m, Is.LessThanOrEqualTo(maxStep));
            // Les sons de fin de boucle se prolongent sur le début : la mesure 0 contient la queue de la mesure 15.
            var r = new VoltMusic.Renderer();
            var tail = new float[VoltMusic.MaxBlockFrames * 2];
            int n = r.RenderBars(0, 1, tail);
            double e0 = 0; for (int i = 0; i < 4000 * 2; i++) e0 += (double)tail[i] * tail[i];
            Assert.That(e0, Is.GreaterThan(0), "la queue de la fin de boucle déborde sur le début");
        }

        [Test]
        public void SectionsGrowInEnergy()
        {
            var x = All();
            double intro = Rms(x, 0, 4), build = Rms(x, 4, 4), beat = Rms(x, 8, 4), drop = Rms(x, 12, 4);
            TestContext.Out.WriteLine($"intro {intro:F3} build {build:F3} beat {beat:F3} drop {drop:F3}");
            Assert.That(build, Is.GreaterThan(intro * 1.1), "la basse entre : plus d'énergie que l'intro");
            Assert.That(beat, Is.GreaterThan(build * 1.1), "le beat complet entre : plus d'énergie que la montée");
            Assert.That(drop, Is.GreaterThan(beat * 0.95), "le drop est au moins aussi plein que le beat");
            Assert.That(VoltMusic.ActiveLayers(0), Is.EqualTo(3));
            Assert.That(VoltMusic.ActiveLayers(15), Is.EqualTo(12), "douze couches au drop");
            // Le kick tombe sur chaque temps : l'énergie basse à l'attaque d'un temps dépasse celle du milieu du temps.
            int beatLen = (int)(VoltMusic.BarSamplesExact / 4);
            int s0 = VoltMusic.BarStartSample(9);
            double atk = 0, mid = 0;
            for (int t = 0; t < 4; t++)
            {
                for (int i = 0; i < 2000; i++) { double v = x[(s0 + t * beatLen + i) * 2]; atk += v * v; }
                for (int i = beatLen * 3 / 4; i < beatLen * 3 / 4 + 2000; i++) { double v = x[(s0 + t * beatLen + i) * 2]; mid += v * v; }
            }
            Assert.That(atk, Is.GreaterThan(mid * 2), "un coup de grosse caisse à chaque temps");
        }

        [Test]
        public void SweepStaysInRange()
        {
            for (double t = 0; t < 32; t += 0.37)
            {
                Assert.That(VoltMusic.SweepAt(t, 16, 250, 2200), Is.InRange(250 - 1e-9, 2200 + 1e-9));
                Assert.AreEqual(VoltMusic.SweepAt(t, 16, 250, 2200), VoltMusic.SweepAt(t + 16, 16, 250, 2200), 1e-9, "balayage périodique sur la boucle");
            }
        }

        [Test]
        public void BlockRenderTimeIsSmallAndAllocationFree()
        {
            var r = new VoltMusic.Renderer();
            var blk = new float[VoltMusic.MaxBlockFrames * 2];
            r.RenderBlock(0, blk);                        // amorçage JIT
            long before = GC.GetAllocatedBytesForCurrentThread();
            double worst = 0, total = 0;
            for (int b = 0; b < VoltMusic.Blocks; b++)
            {
                var sw = Stopwatch.StartNew();
                r.RenderBlock(b, blk);
                double ms = sw.Elapsed.TotalMilliseconds;
                worst = Math.Max(worst, ms); total += ms;
            }
            long alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            TestContext.Out.WriteLine($"rendu d'un bloc de 8 mesures (15,5 s) : pire {worst:F0} ms, moyenne {total / VoltMusic.Blocks:F0} ms, allocations {alloc} octets");
            Assert.That(worst, Is.LessThan(4000), "un bloc se rend bien plus vite que sa durée de lecture (15,5 s), en tâche de fond");
            Assert.That(alloc, Is.LessThan(4096), "aucune allocation pendant le rendu");
        }

        // ——— routage et mix ———

        [Test]
        public void SpeedflyAndCompetitionRoundsRouteToVolt()
        {
            Assert.IsTrue(MusicTracks.Available.Contains("volt"));
            var speedfly = new MusicContext { InFlight = true, SpeedflyWing = true, AirspeedMs = 20f };
            var round = new MusicContext { InFlight = true, CompetitionRound = true };
            Assert.AreEqual("volt", MusicTracks.Resolve(MusicRouter.Wanted(speedfly)));
            Assert.AreEqual("volt", MusicTracks.Resolve(MusicRouter.Wanted(round)));
            var r = new MusicRouter();
            Assert.AreEqual("vallee", r.Update(0.1f, new MusicContext { InFlight = true, AirspeedMs = 9f }));
            for (int i = 0; i < 10; i++) r.Update(0.1f, speedfly);
            Assert.AreEqual("volt", r.Current, "speedfly : volt après 0,5 s tenue");
        }

        [Test]
        public void RoundLevelIs040OnlyDuringCompetitionRounds()
        {
            Assert.AreEqual(0.30f, MusicRouter.NormalLevel);
            Assert.AreEqual(0.40f, MusicRouter.RoundLevel);
            var calm = new MusicContext { InFlight = true, AirspeedMs = 9f };
            var speedfly = new MusicContext { InFlight = true, SpeedflyWing = true };
            var round = new MusicContext { InFlight = true, CompetitionRound = true };
            Assert.AreEqual(0.30f, MusicRouter.LevelFor("vallee", calm));
            Assert.AreEqual(0.30f, MusicRouter.LevelFor("volt", speedfly), "speedfly hors manche : niveau normal");
            Assert.AreEqual(0.40f, MusicRouter.LevelFor("volt", round));
            Assert.AreEqual(0.30f, MusicRouter.LevelFor("vallee", round), "tant que la piste de manche n'est pas arrivée, niveau normal");
            var r = new MusicRouter();
            r.Update(0.1f, calm);
            Assert.AreEqual(0.30f, r.Level);
            for (int i = 0; i < 10; i++) r.Update(0.1f, round);
            Assert.AreEqual("volt", r.Current);
            Assert.AreEqual(0.40f, r.Level, "manche de compétition : volt à 0,40");
            // Fin de manche : retour au niveau normal (la piste, elle, ne change qu'après le délai habituel).
            r.Update(0.1f, new MusicContext { InFlight = true, SpeedflyWing = true });
            Assert.AreEqual("volt", r.Current);
            Assert.AreEqual(0.30f, r.Level, "la manche finie, retour à 0,30");
            for (int i = 0; i < 100; i++) r.Update(0.1f, calm);
            Assert.AreEqual("vallee", r.Current);
            Assert.AreEqual(0.30f, r.Level);
        }
    }
}
