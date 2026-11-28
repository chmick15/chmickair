using System;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// Obstacle de face : le randonneur qui pousse droit dans un tronc isolé s'arrête contre lui, le signale, et ne le
// contourne pas (le joueur règle sa direction). Un mur de troncs jointifs bloque aussi. Le contournement automatique
// (Walker.Deflect, v26) a été retiré : il dépendait du pas de temps (1× bloqué, ×8 et ×50 glissait jusqu'à 250 m).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class WalkerDeflectTests
    {
        static RegionData Region => TestData.Region;
        const float Dt = 1f / 60f;

        /// Un point du relief quasi plat (pente < 3 %) près de `near`, pour que la pente ne bloque pas le test.
        static Vector2 FlatPoint(Vector2 near)
        {
            for (float r = 0f; r < 300f; r += 10f)
                for (int k = 0; k < 16; k++)
                {
                    var q = near + new Vector2(MathF.Cos(k * MathF.PI / 8f), MathF.Sin(k * MathF.PI / 8f)) * r;
                    var g = Region.Hf.Gradient(q.X, q.Y);
                    if (g.Length() < 0.03f && Region.Hf.HeightAt(q.X, q.Y) > Region.LakeLevel + 5f
                        && Region.Hf.Contains(q.X, q.Y, 80f) && Trails.DistanceToTrail(q.X, q.Y) > 15f)
                        return q;
                }
            Assert.Fail("pas de terrain plat près de " + near);
            return near;
        }

        static TrailNetwork Trails => WorldTestData.Trails;

        static ObstacleField Columns(Vector2 at, int count, float spacing, bool along, float radius)
        {
            var obs = new ObstacleField();
            int o = obs.AddOwner("obstacle");
            for (int i = 0; i < count; i++)
            {
                float off = (i - (count - 1) * 0.5f) * spacing;
                var c = along ? new Vector2(at.X, at.Y + off) : new Vector2(at.X + off, at.Y);
                obs.AddCylinder(o, ObstacleKind.Tree, new Vector3(c.X, Region.Hf.HeightAt(c.X, c.Y), c.Y), radius, -0.5f, 3f);
            }
            obs.Build();
            return obs;
        }

        [Test]
        public void HeadOnTrunkBlocksAndSaysSo()
        {
            var c = FlatPoint(new Vector2(Region.Poi("saint_aile").X, Region.Poi("saint_aile").Z));
            var obs = Columns(c, 1, 0f, true, 0.5f);
            var w = new Walker(Region, Trails) { Obstacles = obs, FatigueEnabled = false };
            w.Teleport(new Vector2(c.X - 3f, c.Y));
            w.InputDir = new Vector2(1f, 0f);   // droit vers le tronc
            bool blocked = false;
            for (int i = 0; i < 60 * 8; i++)
            {
                w.Step(Dt);
                blocked |= w.Blocked == WalkBlock.Obstacle;
                Assert.That(w.Position.X, Is.LessThan(c.X + 0.5f), "le tronc n'est ni traversé ni contourné");
            }
            Assert.That(blocked, Is.True, "le blocage devant le tronc est signalé");
        }

        /// Sur un sentier, en forêt : un tronc posé sur le tracé, droit devant le randonneur, se contourne (TryDetour).
        /// Jamais de traversée : le corps ne recouvre pas le tronc à aucun pas.
        [Test]
        public void ContournesATrunkOnAForestTrail()
        {
            Vector2 p = default, d = default;
            bool found = false;
            foreach (var t in Region.Trails)
            {
                for (int k = 0; k + 1 < t.Points.Length && !found; k++)
                {
                    var a = t.Points[k]; var b = t.Points[k + 1];
                    float len = Vector2.Distance(a, b);
                    if (len < 30f) continue;
                    var u = (b - a) / len;
                    var mid = a + u * (len * 0.5f);
                    bool flat = true;
                    foreach (float s in new[] { -8f, 0f, 8f })
                    {
                        var q = mid + u * s;
                        if (Region.Hf.Gradient(q.X, q.Y).Length() > 0.08f) flat = false;
                    }
                    if (!flat) continue;
                    p = mid; d = u; found = true;
                }
                if (found) break;
            }
            Assert.That(found, Is.True, "un tronçon de sentier plat, d'au moins 30 m");
            // Un tronc au milieu du tracé (cylindre de 0,5 m), dans la forêt ; le sentier ne passe jamais à travers.
            var obs = Columns(p, 1, 0f, true, 0.5f);
            var w = new Walker(Region, Trails) { Obstacles = obs, FatigueEnabled = false };
            w.Teleport(p - d * 8f);
            w.InputDir = d;
            bool passed = false;
            for (int i = 0; i < 60 * 20 && !passed; i++)
            {
                w.Step(Dt);
                var xz = new Vector2(w.Position.X, w.Position.Z);
                Assert.That(Vector2.Distance(xz, p), Is.GreaterThan(0.5f + Walker.BodyRadius - 0.05f), $"traversée du tronc au pas {i}");
                passed = Vector2.Dot(xz - p, d) > 3f;
            }
            Assert.That(passed, Is.True, $"le randonneur contourne le tronc sur le sentier : pos={w.Position} p={p} blocked={w.Blocked}");
        }

        [Test]
        public void WallStillBlocksAndSaysSo()
        {
            var c = FlatPoint(new Vector2(Region.Poi("saint_aile").X, Region.Poi("saint_aile").Z));
            // Un mur de troncs jointifs (12 m) : aucune déviation de 60° ne le dépasse.
            var obs = Columns(c, 14, 0.9f, true, 0.5f);
            var w = new Walker(Region, Trails) { Obstacles = obs, FatigueEnabled = false };
            w.Teleport(new Vector2(c.X - 3f, c.Y));
            w.InputDir = new Vector2(1f, 0f);
            bool blocked = false;
            for (int i = 0; i < 60 * 4; i++)
            {
                w.Step(Dt);
                blocked |= w.Blocked == WalkBlock.Obstacle;
            }
            Assert.That(w.Position.X, Is.LessThan(c.X - 0.5f), "le mur n'est pas traversé");
            Assert.That(blocked, Is.True, "le mur est signalé comme obstacle");
        }
    }
}
