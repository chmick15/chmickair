using System;
using System.Diagnostics;
using NUnit.Framework;
using ChMickair.Sim.Audio;

// Chantier 6 (b) : « Veridis Futura » (longue forme 124 BPM, 160 mesures, 10 blocs de 16 mesures) et routage lobby multijoueur.
// La piste entière (≈ 120 Mo stéréo) n'est jamais gardée : les blocs sont rendus un à un et réduits en statistiques.
namespace ChMickair.Sim.Tests
{
    [Category("V34Veridis")]
    public class VeridisMusicTests
    {
        sealed class Stats
        {
            public double[] BarSq = new double[VeridisMusic.Bars];   // somme des carrés par mesure (2 canaux)
            public float Peak; public double Sq, Sum; public long N;
            public double MaxStep;                                    // plus grand saut d'un échantillon à l'autre, frontières de blocs et boucle comprises
            public float[] First = new float[2], Last = new float[2];
            public double[] BlockMs = new double[VeridisMusic.Blocks];
            public double[] BoundaryStep = new double[VeridisMusic.Blocks];
        }

        static Stats _st;
        static Stats Compute()
        {
            if (_st != null) return _st;
            var st = new Stats();
            var r = new VeridisMusic.Renderer();
            var blk = new float[VeridisMusic.MaxBlockFrames * 2];
            float[] prev = null;
            int frame0 = 0;
            for (int b = 0; b < VeridisMusic.Blocks; b++)
            {
                var sw = Stopwatch.StartNew();
                int n = r.RenderBlock(b, blk);
                st.BlockMs[b] = sw.Elapsed.TotalMilliseconds;
                if (b == 0) { st.First[0] = blk[0]; st.First[1] = blk[1]; }
                for (int i = 0; i < n; i++)
                    for (int c = 0; c < 2; c++)
                    {
                        float v = blk[i * 2 + c];
                        st.Peak = Math.Max(st.Peak, Math.Abs(v));
                        st.Sq += (double)v * v; st.Sum += v; st.N++;
                        double pv = i > 0 ? blk[(i - 1) * 2 + c] : (prev != null ? prev[c] : v);
                        double step = Math.Abs(v - pv);
                        st.MaxStep = Math.Max(st.MaxStep, step);
                        if (i == 0 && b > 0) st.BoundaryStep[b] = Math.Max(st.BoundaryStep[b], step);
                        int bar = Math.Min(VeridisMusic.Bars - 1, Array.BinarySearch(BarStarts, frame0 + i) is int ix && ix >= 0 ? ix : ~Array.BinarySearch(BarStarts, frame0 + i) - 1);
                        st.BarSq[bar] += (double)v * v;
                    }
                prev = new[] { blk[(n - 1) * 2], blk[(n - 1) * 2 + 1] };
                st.Last = prev;
                frame0 += n;
            }
            _st = st;
            return st;
        }

        static readonly int[] BarStarts = MakeBarStarts();
        static int[] MakeBarStarts()
        {
            var a = new int[VeridisMusic.Bars + 1];
            for (int i = 0; i <= VeridisMusic.Bars; i++) a[i] = VeridisMusic.BarStartSample(i);
            return a;
        }

        static double Rms(Stats st, int bar0, int bars)
        {
            double sq = 0; long n = 0;
            for (int b = bar0; b < bar0 + bars; b++) sq += st.BarSq[b];
            n = (long)(VeridisMusic.BarStartSample(bar0 + bars) - VeridisMusic.BarStartSample(bar0)) * 2;
            return Math.Sqrt(sq / n);
        }

        [Test]
        public void TempoIs124AndLengthIs160Bars()
        {
            Assert.AreEqual(124.0, VeridisMusic.Bpm);
            Assert.AreEqual(160, VeridisMusic.Bars);
            Assert.AreEqual(10, VeridisMusic.Blocks);
            Assert.AreEqual(160 * 4 * 60.0 / 124.0, VeridisMusic.DurationSeconds, 1.0 / VeridisMusic.Rate, "durée exacte (≈ 309,7 s), sans dérive");
            Assert.AreEqual(124.0, 60.0 * VeridisMusic.Rate * 4 * VeridisMusic.Bars / VeridisMusic.TotalSamples, 1e-3, "tempo réel à 1/1000 BPM");
            Assert.That(VeridisMusic.DurationSeconds, Is.InRange(305.0, 315.0), "≈ 5 min 10 s");
            int sum = 0;
            for (int b = 0; b < VeridisMusic.Blocks; b++) { sum += VeridisMusic.BlockFrames(b); Assert.That(VeridisMusic.BlockFrames(b), Is.LessThan(VeridisMusic.MaxBlockFrames)); }
            Assert.AreEqual(VeridisMusic.TotalSamples, sum, "les blocs couvrent la piste exactement");
            Assert.AreEqual(60.0 / 124.0 * VeridisMusic.Rate, VeridisMusic.BarSamplesExact / 4, 1e-6);
            Assert.AreEqual(new[] { 0, 32, 64, 80, 96, 128 }, VeridisMusic.SectionStart, "arrangement 32-32-16-16-32-32");
        }

        [Test]
        public void RenderIsDeterministic()
        {
            var a = new float[VeridisMusic.MaxBlockFrames * 2];
            var b = new float[VeridisMusic.MaxBlockFrames * 2];
            int n = new VeridisMusic.Renderer().RenderBars(30, 4, a);      // à cheval sur intro → build
            new VeridisMusic.Renderer().RenderBars(30, 4, b);
            for (int i = 0; i < n * 2; i++) Assert.AreEqual(a[i], b[i], 0f);
        }

        [Test]
        public void RenderIsIndependentOfBlockSplit()
        {
            // Mesures 30–33 rendues d'un coup = jointure de deux rendus (30-31 et 32-33) : mêmes échantillons.
            var r = new VeridisMusic.Renderer();
            var whole = new float[VeridisMusic.MaxBlockFrames * 2];
            int nw = r.RenderBars(30, 4, whole);
            var b0 = new float[VeridisMusic.MaxBlockFrames * 2];
            var b1 = new float[VeridisMusic.MaxBlockFrames * 2];
            int n0 = r.RenderBars(30, 2, b0); r.RenderBars(32, 2, b1);
            double maxDiff = 0;
            for (int i = 0; i < nw; i++)
                for (int c = 0; c < 2; c++)
                {
                    float expect = i < n0 ? b0[i * 2 + c] : b1[(i - n0) * 2 + c];
                    maxDiff = Math.Max(maxDiff, Math.Abs(whole[i * 2 + c] - expect));
                }
            TestContext.Out.WriteLine($"écart max de découpage {maxDiff:E2}");
            Assert.That(maxDiff, Is.LessThan(2e-4), "raccord des blocs identique au rendu continu");
        }

        [Test]
        public void LevelsAreWithinOtherTracksBounds()
        {
            var st = Compute();
            double rms = Math.Sqrt(st.Sq / st.N);
            TestContext.Out.WriteLine($"peak {st.Peak:F4} rms {rms:F4} dc {st.Sum / st.N:F5}");
            Assert.That(st.Peak, Is.InRange(0.30f, VeridisMusic.Peak), "crête sous le plafond doux 0,45 (jamais d'écrêtage)");
            Assert.That(st.Peak, Is.LessThan(0.4501f));
            Assert.That(rms, Is.GreaterThan(0.03).And.LessThan(0.20), "ni silencieuse ni forte (même ordre que « dale » et « volt »)");
            Assert.That(Math.Abs(st.Sum / st.N), Is.LessThan(0.02), "pas de décalage continu");
            Assert.That(st.Peak / rms, Is.LessThan(16.0), "rapport crête/RMS raisonnable");
        }

        [Test]
        public void LoopSeamAndBlockBoundariesHaveNoClicks()
        {
            var st = Compute();
            TestContext.Out.WriteLine($"maxStep {st.MaxStep:F4}, frontières " + string.Join(" ", st.BoundaryStep));
            Assert.That(st.MaxStep, Is.LessThan(0.40), "aucun saut brusque (seulement les attaques de bruit des percussions)");
            for (int b = 1; b < VeridisMusic.Blocks; b++)
                Assert.That(st.BoundaryStep[b], Is.LessThan(0.05), $"frontière des blocs {b - 1}/{b} sans clic");
            for (int c = 0; c < 2; c++)
                Assert.That(Math.Abs(st.First[c] - st.Last[c]), Is.LessThan(0.05), "raccord de boucle 160 → 0 sans clic");
            // Les sons de fin de boucle se prolongent sur le début : la mesure 0 contient la queue de la mesure 159.
            var r = new VeridisMusic.Renderer();
            var tail = new float[VeridisMusic.MaxBlockFrames * 2];
            r.RenderBars(0, 1, tail);
            double e0 = 0; for (int i = 0; i < 4000 * 2; i++) e0 += (double)tail[i] * tail[i];
            Assert.That(e0, Is.GreaterThan(0), "la queue de la fin de boucle déborde sur le début");
        }

        [Test]
        public void SectionsFollowTheArrangementEnergy()
        {
            var st = Compute();
            double intro = Rms(st, 0, 32), build = Rms(st, 32, 32), brk1 = Rms(st, 64, 16), brk2 = Rms(st, 80, 16), drop = Rms(st, 96, 32), outro = Rms(st, 128, 32);
            TestContext.Out.WriteLine($"intro {intro:F3} build {build:F3} break1 {brk1:F3} break2 {brk2:F3} drop {drop:F3} sortie {outro:F3}");
            Assert.That(build, Is.GreaterThan(intro * 1.3), "le build ajoute basse, kick et arpège");
            Assert.That(brk1, Is.LessThan(build * 0.9), "break 1 : on retombe (sans basse ni batterie)");
            Assert.That(brk2, Is.GreaterThan(brk1), "break 2 remonte (kick, chœur, arpège)");
            Assert.That(drop, Is.GreaterThan(build * 1.1).And.GreaterThan(brk2), "le drop est le sommet de la forme");
            Assert.That(outro, Is.LessThan(drop * 0.85), "la sortie redescend");
            Assert.That(outro, Is.GreaterThan(intro), "la sortie reste plus pleine que l'intro (kick et basse)");
            Assert.That(VeridisMusic.ActiveLayers(0), Is.EqualTo(2), "intro : épiano + nappe");
            Assert.That(VeridisMusic.ActiveLayers(100), Is.GreaterThan(VeridisMusic.ActiveLayers(70)));
            Assert.That(VeridisMusic.ActiveLayers(100), Is.EqualTo(10), "dix couches au drop");
            Assert.AreEqual(5, VeridisMusic.SectionOf(159));
            Assert.AreEqual(4, VeridisMusic.SectionOf(96));
            Assert.AreEqual(2, VeridisMusic.SectionOf(79));
            // Le kick tombe sur chaque temps au drop.
            var r = new VeridisMusic.Renderer();
            var x = new float[VeridisMusic.MaxBlockFrames * 2];
            int n = r.RenderBars(100, 1, x);
            int beatLen = (int)(VeridisMusic.BarSamplesExact / 4);
            double atk = 0, mid = 0;
            for (int t = 0; t < 4; t++)
            {
                for (int i = 0; i < 2000; i++) { double v = x[(t * beatLen + i) * 2]; atk += v * v; }
                for (int i = beatLen * 3 / 4; i < beatLen * 3 / 4 + 2000; i++) { double v = x[(t * beatLen + i) * 2]; mid += v * v; }
            }
            Assert.That(atk, Is.GreaterThan(mid * 2), "un coup de grosse caisse à chaque temps");
        }

        [Test]
        public void SweepStaysInRangeAndLoopsAt160()
        {
            foreach (int per in new[] { 4, 8, 16 })
            {
                Assert.AreEqual(0, 160 % per, "la période divise la boucle : filtre sans saut au raccord");
                for (double t = 0; t < 40; t += 0.37)
                {
                    Assert.That(VeridisMusic.SweepAt(t, per, 500, 5000), Is.InRange(500 - 1e-9, 5000 + 1e-9));
                    Assert.AreEqual(VeridisMusic.SweepAt(t, per, 500, 5000), VeridisMusic.SweepAt(t + per, per, 500, 5000), 1e-9);
                }
            }
        }

        [Test]
        public void BlockRenderTimeIsSmallAndAllocationFree()
        {
            var r = new VeridisMusic.Renderer();
            var blk = new float[VeridisMusic.MaxBlockFrames * 2];
            r.RenderBars(0, 4, blk);                       // amorçage JIT
            var proc = Process.GetCurrentProcess();
            long before = GC.GetAllocatedBytesForCurrentThread();
            double worstCpu = 0, totalCpu = 0, worstWall = 0;
            for (int b = 0; b < VeridisMusic.Blocks; b++)
            {
                proc.Refresh();
                var cpu0 = proc.TotalProcessorTime;
                var sw = Stopwatch.StartNew();
                r.RenderBlock(b, blk);
                double wall = sw.Elapsed.TotalMilliseconds;
                proc.Refresh();
                double cpu = (proc.TotalProcessorTime - cpu0).TotalMilliseconds;     // temps CPU : insensible à la charge de la machine
                worstCpu = Math.Max(worstCpu, cpu); totalCpu += cpu; worstWall = Math.Max(worstWall, wall);
            }
            long alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            TestContext.Out.WriteLine($"rendu d'un bloc de 16 mesures (31 s) : CPU pire {worstCpu:F0} ms, moyenne {totalCpu / VeridisMusic.Blocks:F0} ms (mur pire {worstWall:F0} ms), allocations {alloc} octets");
            TestContext.Out.WriteLine($"mémoire en jeu : 2 blocs × {VeridisMusic.MaxBlockFrames * 8 / 1048576} Mo");
            Assert.That(worstCpu, Is.LessThan(1500), "un bloc de 16 mesures se rend en moins de 1,5 s de CPU (≈ 31 s de musique ; 32 mesures dépassaient ce budget au drop), en tâche de fond");
            Assert.That(alloc, Is.LessThan(4096), "aucune allocation pendant le rendu");
        }

        // ——— routage ———

        [Test]
        public void MultiplayerLobbyRoutesToVeridis()
        {
            Assert.IsTrue(MusicTracks.Available.Contains("veridis"));
            Assert.IsTrue(MusicTracks.IsVeridis("Veridis"));
            var lobby = new MusicContext { MultiLobby = true };
            Assert.AreEqual("veridis", MusicTracks.Resolve(MusicRouter.Wanted(lobby)), "plus de repli « ciel-bemol »");
            var r = new MusicRouter();
            Assert.AreEqual("vallee", r.Update(0.1f, new MusicContext { InFlight = true, AirspeedMs = 9f }));
            for (int i = 0; i < 10; i++) r.Update(0.1f, lobby);
            Assert.AreEqual("veridis", r.Current, "lobby : veridis après 0,5 s tenue");
            Assert.AreEqual(MusicRouter.NormalLevel, r.Level, "lobby : niveau discret 0,30");
            Assert.AreEqual("veridis", MusicTracks.Resolve("veridis"));
            var without = new System.Collections.Generic.HashSet<string>(MusicTracks.Available);
            without.Remove("veridis");
            Assert.AreEqual("ciel-bemol", MusicTracks.Resolve("veridis", without), "repli conservé si la piste manquait");
            // La manche multijoueur reste sur « dale ».
            Assert.AreEqual("dale", MusicTracks.Resolve(MusicRouter.Wanted(new MusicContext { MultiLobby = true, MultiRound = true })));
        }
    }
}
