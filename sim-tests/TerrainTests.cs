using System;
using System.Diagnostics;
using System.Numerics;
using NUnit.Framework;

// Relief fin (ADR-029) : déterminisme de l'affinage, lac intact, décollages et atterrissages
// conformes, sentiers praticables, temps de chargement.
namespace ChMickair.Sim.Tests
{
    public class TerrainTests
    {
        static RegionData Region => TestData.Region;

        /// Fenêtre de la grille grossière (w × w points) : pour un affinage rapide dans les tests.
        static Heightfield Window(Heightfield c, int i0, int j0, int w)
        {
            var data = new float[w * w];
            for (int j = 0; j < w; j++)
            for (int i = 0; i < w; i++) data[j * w + i] = c.Data[(j0 + j) * c.N + i0 + i];
            return Heightfield.FromArrays(c.OriginX + i0 * c.Spacing, c.OriginZ + j0 * c.Spacing, c.Spacing, w, data);
        }

        static float SlopeDeg(Vector2 g) => MathF.Atan(g.Length()) * 180f / MathF.PI;

        [Test]
        public void FineGridIsFourTimesDenserOverTheSameMap()
        {
            var r = Region;
            Assert.AreEqual(r.Coarse.SizeM, r.Hf.SizeM, 0.01f, "même emprise");
            Assert.AreEqual(r.Coarse.Spacing / 4f, r.Hf.Spacing, 1e-4f);
            Assert.AreEqual(r.Coarse.OriginX, r.Hf.OriginX);
            Assert.AreEqual(r.Coarse.OriginZ, r.Hf.OriginZ);
        }

        [Test]
        public void FineReliefIsDeterministic()
        {
            var r = Region;
            var spec = RefineSpec.FromRegion(r);
            var win = Window(r.Coarse, 300, 300, 120);   // 3 km autour de Port-Thermique et du lac
            var o = new RefineOptions { Droplets = 200_000, ThermalPasses = 6 };
            var a = TerrainRefiner.Refine(win, spec, o);
            var b = TerrainRefiner.Refine(win, spec, o);
            Assert.AreEqual(a.N, b.N);
            int diff = 0;
            for (int k = 0; k < a.Data.Length; k++) if (a.Data[k] != b.Data[k]) diff++;
            Assert.AreEqual(0, diff, "même entrée, même relief fin (bit à bit)");
        }

        [Test]
        public void LakeIsIntact()
        {
            // Tout point de la grille grossière sous le niveau du lac + 8 m reste à son altitude d'origine.
            var r = Region;
            var c = r.Coarse;
            float lim = r.LakeLevel + 8f;
            int checkedCount = 0, moved = 0, shoreFlips = 0;
            for (int j = 0; j < c.N; j++)
            for (int i = 0; i < c.N; i++)
            {
                float x = c.OriginX + i * c.Spacing, z = c.OriginZ + j * c.Spacing;
                float hc = c.Data[j * c.N + i];
                float hf = r.Hf.HeightAt(x, z);
                if (hc < lim)
                {
                    checkedCount++;
                    if (MathF.Abs(hf - hc) > 0.01f) moved++;
                }
                // Rives : hors bande de rive, le lac (sous 452 m) est du même côté dans les deux relief.
                if (MathF.Abs(hc - r.LakeLevel) > 15f && (hc < r.LakeLevel) != (hf < r.LakeLevel)) shoreFlips++;
            }
            TestContext.WriteLine($"points sous le lac + 8 m : {checkedCount} ; modifiés : {moved} ; rives inversées : {shoreFlips}");
            Assert.That(checkedCount, Is.GreaterThan(1000), "le lac est dans la région");
            Assert.AreEqual(0, moved, "lac et rives : relief d'origine");
            Assert.AreEqual(0, shoreFlips, "aucune rive inversée");
        }

        [Test]
        public void TakeoffsKeepTheirSlope()
        {
            var r = Region;
            foreach (var p in r.PoisOfType("takeoff"))
            {
                var gf = r.Hf.Gradient(p.X, p.Z);
                var gc = r.Coarse.Gradient(p.X, p.Z);
                float slopeDiff = MathF.Abs(SlopeDeg(gf) - SlopeDeg(gc));
                Assert.That(slopeDiff, Is.LessThanOrEqualTo(2f), "pente du décollage conservée ±2° : " + p.Id);
                Assert.That(MathF.Abs(r.Hf.HeightAt(p.X, p.Z) - r.Coarse.HeightAt(p.X, p.Z)), Is.LessThan(0.5f), "cote du décollage : " + p.Id);
            }
        }

        [Test]
        public void LandingsAreFlat()
        {
            var r = Region;
            foreach (var p in r.PoisOfType("landing"))
            {
                float h0 = r.Hf.HeightAt(p.X, p.Z);
                float maxDev = 0f;
                for (float dx = -25f; dx <= 25f; dx += 2.5f)
                for (float dz = -25f; dz <= 25f; dz += 2.5f)
                {
                    if (dx * dx + dz * dz > 25f * 25f) continue;
                    maxDev = MathF.Max(maxDev, MathF.Abs(r.Hf.HeightAt(p.X + dx, p.Z + dz) - h0));
                }
                Assert.That(maxDev, Is.LessThan(0.05f), "atterrissage plat dans 25 m : " + p.Id);
                Assert.That(MathF.Abs(h0 - p.Y), Is.LessThan(1f), "cote de l'atterrissage : " + p.Id);
            }
        }

        [Test]
        public void VillageBottomsAreLevel()
        {
            // Fond de vallée aplani dans 100 m, sauf au bord du lac : là, le verrou du lac (relief d'origine
            // sous le niveau + 8 m) est prioritaire ; on ne mesure donc que les points secs.
            var r = Region;
            foreach (var p in r.PoisOfType("village"))
            {
                float h0 = r.Hf.HeightAt(p.X, p.Z);
                float maxDev = 0f;
                for (float dx = -100f; dx <= 100f; dx += 5f)
                for (float dz = -100f; dz <= 100f; dz += 5f)
                {
                    if (dx * dx + dz * dz > 100f * 100f) continue;
                    float h = r.Hf.HeightAt(p.X + dx, p.Z + dz);
                    if (h < r.LakeLevel + 8f) continue;
                    maxDev = MathF.Max(maxDev, MathF.Abs(h - h0));
                }
                Assert.That(maxDev, Is.LessThan(0.05f), "fond de vallée aplani dans 100 m (hors rive) : " + p.Id);
            }
        }

        [Test]
        public void TrailsStayWalkable()
        {
            // Pente le long des sentiers : pas plus raide que le relief d'origine, et jamais au-delà de 2 (Tobler ≈ 0).
            var r = Region;
            float maxFine = 0f, maxCoarse = 0f;
            int overFine = 0, overCoarse = 0;
            foreach (var t in r.Trails)
            for (int k = 0; k + 1 < t.Points.Length; k++)
            {
                var a = t.Points[k]; var b = t.Points[k + 1];
                int n = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(a, b) / 2f));
                for (int i = 0; i <= n; i++)
                {
                    var p = Vector2.Lerp(a, b, (float)i / n);
                    float gf = r.Hf.Gradient(p.X, p.Y).Length();
                    float gc = r.Coarse.Gradient(p.X, p.Y).Length();
                    maxFine = MathF.Max(maxFine, gf); maxCoarse = MathF.Max(maxCoarse, gc);
                    if (gf > 1f) overFine++;
                    if (gc > 1f) overCoarse++;
                }
            }
            TestContext.WriteLine($"sentiers : pente max fine {maxFine:0.00} (grossière {maxCoarse:0.00}) ; points > 1 : {overFine} (grossière {overCoarse})");
            Assert.That(maxFine, Is.LessThanOrEqualTo(2f), "aucune marche impossible sur un sentier");
            Assert.That(overFine, Is.LessThanOrEqualTo(overCoarse), "pas plus de passages raides que sur le relief d'origine");
        }

        [Test]
        public void RegionLoadsQuickly()
        {
            var sw = Stopwatch.StartNew();
            var r = RegionData.Load(TestData.RegionDir);
            sw.Stop();
            TestContext.WriteLine($"chargement de la région (relief fin inclus) : {sw.ElapsedMilliseconds} ms");
            Assert.That(r.Hf.N, Is.EqualTo(3841));
            Assert.That(sw.Elapsed.TotalSeconds, Is.LessThan(10.0), "chargement < 10 s");
        }
    }
}
