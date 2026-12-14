using System;
using System.Diagnostics;
using NUnit.Framework;
using ChMickair.Sim.Audio;

// Chantier 6 (c) : « Dale Tiempo al Tiempo » (124 BPM, 84 mesures, rendu par blocs) et (d) routage SetTrack par état de jeu.
namespace ChMickair.Sim.Tests
{
    [Category("V34Dale")]
    public class DaleMusicTests
    {
        static float[] _all;       // piste complète, stéréo entrelacée (≈ 62 Mo) : rendue une fois pour les tests de niveau
        static float[] All()
        {
            if (_all != null) return _all;
            var r = new DaleMusic.Renderer();
            _all = new float[DaleMusic.TotalSamples * 2];
            var blk = new float[DaleMusic.MaxBlockFrames * 2];
            int pos = 0;
            for (int b = 0; b < DaleMusic.Blocks; b++)
            {
                int n = r.RenderBlock(b, blk);
                Array.Copy(blk, 0, _all, pos * 2, n * 2);
                pos += n;
            }
            Assert.AreEqual(DaleMusic.TotalSamples, pos);
            return _all;
        }

        [Test]
        public void TempoIs124AndLengthIs84Bars()
        {
            Assert.AreEqual(124.0, DaleMusic.Bpm);
            Assert.AreEqual(84, DaleMusic.Bars);
            Assert.AreEqual(84 * 4 * 60.0 / 124.0, DaleMusic.DurationSeconds, 1.0 / DaleMusic.Rate, "durée exacte, sans dérive");
            Assert.AreEqual(124.0, 60.0 * DaleMusic.Rate * 4 * DaleMusic.Bars / DaleMusic.TotalSamples, 1e-3, "tempo réel à 1/1000 BPM");
            Assert.That(DaleMusic.DurationSeconds, Is.InRange(162.0, 163.5));
            int sum = 0;
            for (int b = 0; b < DaleMusic.Blocks; b++) sum += DaleMusic.BlockFrames(b);
            Assert.AreEqual(DaleMusic.TotalSamples, sum, "les 7 blocs couvrent la piste exactement");
            Assert.That(DaleMusic.BlockFrames(0), Is.LessThan(DaleMusic.MaxBlockFrames));
        }

        [Test]
        public void RenderIsDeterministic()
        {
            var a = new float[DaleMusic.MaxBlockFrames * 2];
            var b = new float[DaleMusic.MaxBlockFrames * 2];
            int n = new DaleMusic.Renderer().RenderBlock(2, a);
            new DaleMusic.Renderer().RenderBlock(2, b);
            for (int i = 0; i < n * 2; i++) Assert.AreEqual(a[i], b[i], 0f);
        }

        [Test]
        public void RenderIsIndependentOfBlockSplit()
        {
            // Mesures 10–13 rendues d'un coup = jointure des blocs 0 (12 mesures, mesures 10-11) et 1 (12-13) : mêmes échantillons.
            var r = new DaleMusic.Renderer();
            var whole = new float[DaleMusic.MaxBlockFrames * 2];
            int nw = r.RenderBars(10, 4, whole);
            var b0 = new float[DaleMusic.MaxBlockFrames * 2];
            var b1 = new float[DaleMusic.MaxBlockFrames * 2];
            int n0 = r.RenderBlock(0, b0), n1 = r.RenderBlock(1, b1);
            int off = DaleMusic.BarStartSample(10) - DaleMusic.BarStartSample(0);
            double maxDiff = 0;
            for (int i = 0; i < nw; i++)
            {
                float expect = off + i < n0 ? b0[(off + i) * 2] : b1[(off + i - n0) * 2];
                maxDiff = Math.Max(maxDiff, Math.Abs(whole[i * 2] - expect));
            }
            Assert.That(maxDiff, Is.LessThan(2e-4), "raccord des blocs identique au rendu continu (aucun clic aux frontières)");
        }

        [Test]
        public void LevelsAreWithinOtherTracksBounds()
        {
            var x = All();
            float peak = 0f; double sq = 0, sum = 0;
            foreach (var v in x) { peak = Math.Max(peak, Math.Abs(v)); sq += (double)v * v; sum += v; }
            double rms = Math.Sqrt(sq / x.Length);
            TestContext.Out.WriteLine($"peak {peak:F4} rms {rms:F4} dc {sum / x.Length:F5}");
            Assert.That(peak, Is.InRange(0.40f, 0.45f), "crête sous le plafond doux 0,45 (jamais d'écrêtage)");
            Assert.That(rms, Is.GreaterThan(0.02).And.LessThan(0.20), "ni silencieuse ni forte");
            Assert.That(Math.Abs(sum / x.Length), Is.LessThan(0.02), "pas de décalage continu");
            Assert.That(peak / rms, Is.LessThan(14.0), "rapport crête/RMS raisonnable");
        }

        [Test]
        public void NoClicksAndLoopSeamIsContinuous()
        {
            var x = All();
            double maxStep = 0;
            for (int c = 0; c < 2; c++)
                for (int i = 1; i < DaleMusic.TotalSamples; i++)
                    maxStep = Math.Max(maxStep, Math.Abs(x[i * 2 + c] - x[(i - 1) * 2 + c]));
            int where = 0; for (int i = 1; i < DaleMusic.TotalSamples; i++) if (Math.Abs(x[i * 2 + 1] - x[(i - 1) * 2 + 1]) >= maxStep - 1e-9 || Math.Abs(x[i * 2] - x[(i - 1) * 2]) >= maxStep - 1e-9) where = i;
            TestContext.Out.WriteLine($"maxStep {maxStep:F4} à la mesure {where / DaleMusic.BarSamplesExact:F2}");
            TestContext.Out.WriteLine($"where {where} samples {x[(where-1)*2]} {x[where*2]} / {x[(where-1)*2+1]} {x[where*2+1]}");
            Assert.That(maxStep, Is.LessThan(0.40), "aucun saut brusque (les seuls sauts sont les attaques de bruit des percussions)");
            int last = DaleMusic.TotalSamples - 1;
            for (int c = 0; c < 2; c++)
                Assert.That(Math.Abs(x[c] - x[last * 2 + c]), Is.LessThanOrEqualTo(maxStep + 1e-6), "raccord de boucle sans clic");
            // Frontières de blocs : le plus grand saut dans ±16 échantillons ne dépasse pas celui du reste de la piste.
            int pos = 0;
            for (int b = 0; b < DaleMusic.Blocks - 1; b++)
            {
                pos += DaleMusic.BlockFrames(b);
                double m = 0;
                for (int i = pos - 16; i < pos + 16; i++) m = Math.Max(m, Math.Abs(x[i * 2] - x[(i - 1) * 2]));
                Assert.That(m, Is.LessThanOrEqualTo(maxStep));
            }
        }

        [Test]
        public void DropsCarryMoreEnergyThanBreakdownAndIntro()
        {
            var x = All();
            double Rms(int bar0, int bars)
            {
                int a = DaleMusic.BarStartSample(bar0), b = DaleMusic.BarStartSample(bar0 + bars);
                double sq = 0;
                for (int i = a * 2; i < b * 2; i++) sq += (double)x[i] * x[i];
                return Math.Sqrt(sq / ((b - a) * 2));
            }
            double intro = Rms(0, 4), drop1 = Rms(18, 12), breakdown = Rms(33, 6), drop2 = Rms(54, 12), outro = Rms(78, 6);
            TestContext.Out.WriteLine($"intro {intro:F3} drop1 {drop1:F3} breakdown {breakdown:F3} drop2 {drop2:F3} outro {outro:F3}");
            Assert.That(drop1, Is.GreaterThan(1.5 * breakdown));
            Assert.That(drop2, Is.GreaterThan(1.5 * breakdown));
            Assert.That(drop1, Is.GreaterThan(1.5 * intro));
            Assert.That(drop2, Is.GreaterThan(drop1 * 0.9), "le second drop est au moins aussi plein que le premier");
            Assert.That(drop2, Is.GreaterThan(1.5 * outro));
        }

        [Test]
        public void StereoPanIsAnimatedAndBounded()
        {
            for (double t = 0; t < 84; t += 0.37)
            {
                Assert.That(DaleMusic.PanAt(t, 6, 0.3, 0.7), Is.InRange(0.3 - 1e-12, 0.7 + 1e-12));
                Assert.That(DaleMusic.PanAt(t, 3, 0, 1), Is.InRange(0.0, 1.0));
            }
            Assert.That(DaleMusic.PanAt(1.5, 6, 0.3, 0.7) - DaleMusic.PanAt(0, 6, 0.3, 0.7), Is.GreaterThan(0.1), "le pan bouge");
            // Dans le second drop, la balance gauche/droite par mesure varie (shakers et mid bass animés), le total reste centré.
            var x = All();
            double lo = 9, hi = -9, sl = 0, sr = 0;
            for (int bar = 52; bar < 68; bar++)
            {
                int a = DaleMusic.BarStartSample(bar), b = DaleMusic.BarStartSample(bar + 1);
                double el = 0, er = 0;
                for (int i = a; i < b; i++) { el += (double)x[i * 2] * x[i * 2]; er += (double)x[i * 2 + 1] * x[i * 2 + 1]; }
                double bal = (el - er) / (el + er);
                lo = Math.Min(lo, bal); hi = Math.Max(hi, bal); sl += el; sr += er;
            }
            TestContext.Out.WriteLine($"balance par mesure : {lo:F3} … {hi:F3}");
            Assert.That(hi - lo, Is.GreaterThan(0.003), "la balance varie au fil des mesures");
            Assert.That(Math.Abs(sl - sr) / (sl + sr), Is.LessThan(0.1), "image stéréo centrée sur l'ensemble");
        }

        [Test]
        public void BlockRenderTimeIsSmallAndAllocationFree()
        {
            var r = new DaleMusic.Renderer();
            var blk = new float[DaleMusic.MaxBlockFrames * 2];
            r.RenderBlock(0, blk);                        // amorçage JIT
            long before = GC.GetAllocatedBytesForCurrentThread();
            double worst = 0, total = 0;
            for (int b = 0; b < DaleMusic.Blocks; b++)
            {
                var sw = Stopwatch.StartNew();
                r.RenderBlock(b, blk);
                double ms = sw.Elapsed.TotalMilliseconds;
                worst = Math.Max(worst, ms); total += ms;
            }
            long alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            TestContext.Out.WriteLine($"rendu d'un bloc de 12 mesures (23 s) : pire {worst:F0} ms, moyenne {total / DaleMusic.Blocks:F0} ms, allocations {alloc} octets");
            Assert.That(worst, Is.LessThan(4000), "un bloc se rend bien plus vite que sa durée de lecture (23 s), en tâche de fond");
            Assert.That(alloc, Is.LessThan(4096), "aucune allocation pendant le rendu");
        }

        // ——— (d) routage par état de jeu ———

        [TestCase(true, false, 0f, false, false, "ciel-bemol")]
        [TestCase(false, true, 10f, false, false, "vallee")]
        [TestCase(false, false, 0f, false, false, "vallee")]
        [TestCase(false, true, 14f, false, false, "vallee-montee")]
        [TestCase(false, true, 10f, true, false, "volt")]             // speedfly : volt (V34Volt)
        [TestCase(false, true, 10f, false, true, "volt")]              // manche de compétition
        public void StateToTrackWithFallback(bool menu, bool flight, float v, bool speedfly, bool comp, string expected)
        {
            var c = new MusicContext { InMenu = menu, InFlight = flight, AirspeedMs = v, SpeedflyWing = speedfly, CompetitionRound = comp };
            Assert.AreEqual(expected, MusicTracks.Resolve(MusicRouter.Wanted(c)));
        }

        [Test]
        public void WantedTracksMatchTheClientDecisions()
        {
            Assert.AreEqual("volt", MusicRouter.Wanted(new MusicContext { InFlight = true, SpeedflyWing = true }));
            Assert.AreEqual("volt", MusicRouter.Wanted(new MusicContext { CompetitionRound = true }));
            Assert.AreEqual("veridis", MusicRouter.Wanted(new MusicContext { MultiLobby = true }));
            Assert.AreEqual("dale", MusicRouter.Wanted(new MusicContext { MultiRound = true, CompetitionRound = true }));
            Assert.AreEqual("ciel-bemol", MusicRouter.Wanted(new MusicContext { InMenu = true, InFlight = true }));
        }

        [Test]
        public void MissingTracksFallBackAndNewTracksTakeOver()
        {
            Assert.AreEqual("veridis", MusicTracks.Resolve("veridis"));      // veridis jouable (chantier 6 b)
            var noVeridis = new System.Collections.Generic.HashSet<string>(MusicTracks.Available);
            noVeridis.Remove("veridis");
            Assert.AreEqual("ciel-bemol", MusicTracks.Resolve("veridis", noVeridis), "repli si veridis manque");
            Assert.AreEqual("volt", MusicTracks.Resolve("volt"));
            Assert.AreEqual("dale", MusicTracks.Resolve("dale"));
            var noVolt = new System.Collections.Generic.HashSet<string>(MusicTracks.Available);
            noVolt.Remove("volt");
            Assert.AreEqual("vallee-montee", MusicTracks.Resolve("volt", noVolt), "repli si volt manque");
            var noDale = new System.Collections.Generic.HashSet<string> { "vallee", "vallee-montee", "ciel-bemol" };
            Assert.AreEqual("vallee-montee", MusicTracks.Resolve("dale", noDale));
            Assert.AreEqual("vallee", MusicTracks.Resolve("n-importe-quoi"));
            Assert.IsTrue(MusicTracks.IsDale("Dale"));
        }

        [Test]
        public void RouterWaitsBeforeSwitchingAndNeverFlaps()
        {
            var r = new MusicRouter();
            var calm = new MusicContext { InFlight = true, AirspeedMs = 10f };
            var fast = new MusicContext { InFlight = true, AirspeedMs = 14f };
            Assert.AreEqual("vallee", r.Update(0.1f, calm));
            for (int i = 0; i < 20; i++) Assert.AreEqual("vallee", r.Update(0.1f, fast), "2 s de vitesse : pas encore");
            for (int i = 0; i < 25; i++) r.Update(0.1f, fast);
            Assert.AreEqual("vallee-montee", r.Current);
            for (int i = 0; i < 40; i++) r.Update(0.1f, i % 2 == 0 ? calm : fast);
            Assert.AreEqual("vallee-montee", r.Current, "une vitesse qui oscille ne rebascule pas");
            for (int i = 0; i < 90; i++) r.Update(0.1f, calm);
            Assert.AreEqual("vallee", r.Current, "retour au calme après un long moment");
            r.Update(0.5f, new MusicContext { InMenu = true });
            Assert.AreEqual("ciel-bemol", r.Update(0.5f, new MusicContext { InMenu = true }));
        }
    }
}
