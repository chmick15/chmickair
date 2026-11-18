using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    public class RegionTests
    {
        [Test]
        public void RegionLoads()
        {
            var r = TestData.Region;
            Assert.AreEqual("vallee_mickair", r.Id);
            // ADR-029 : la grille grossière (25 m) reste celle de la forêt et de la météo ;
            // la simulation et le rendu lisent le relief fin (6,25 m, 4 fois plus de points par côté).
            Assert.AreEqual(961, r.Coarse.N);
            Assert.AreEqual(3841, r.Hf.N);
            Assert.AreEqual(24000f, r.Hf.SizeM, 0.01f);
            Assert.That(r.Pois.Count, Is.GreaterThan(10));
            Assert.That(r.Trails.Count, Is.GreaterThanOrEqualTo(10));
        }

        [Test]
        public void PoiHeightsMatchBakedValues()
        {
            var r = TestData.Region;
            var p = r.Poi("saint_aile");
            Assert.AreEqual(p.Y, r.Hf.HeightAt(p.X, p.Z), 1.0);
        }

        [Test]
        public void RngIsDeterministic()
        {
            var a = new Rng(42); var b = new Rng(42);
            for (int k = 0; k < 100; k++) Assert.AreEqual(a.NextU32(), b.NextU32());
        }
    }
}
