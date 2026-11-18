using System;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// Falaises : le marcheur ne va pas dans le vide. Il refuse un pas vers une pente de plus de 45° (montée comme descente,
// dans le sens du pas) ou vers un vide de plus de 2 m ; face à la paroi, il glisse le long du bord.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class WalkerCliffTests
    {
        static RegionData Region => TestData.Region;
        const float Dt = 1f / 120f;

        /// Le point le plus raide de la région (hors lac) : sa position, la direction de la montée, la pente.
        static void SteepestPoint(out Vector2 at, out Vector2 uphill, out float grad)
        {
            var hf = Region.Hf;
            grad = 0f;
            at = Vector2.Zero;
            uphill = Vector2.Zero;
            for (float z = hf.OriginZ + 200f; z < hf.OriginZ + hf.SizeM - 200f; z += 25f)
                for (float x = hf.OriginX + 200f; x < hf.OriginX + hf.SizeM - 200f; x += 25f)
                {
                    if (hf.HeightAt(x, z) < Region.LakeLevel + 10f) continue;
                    var g = hf.Gradient(x, z);
                    if (g.Length() > grad)
                    {
                        grad = g.Length();
                        at = new Vector2(x, z);
                        uphill = SimMath.SafeNormalize(g);
                    }
                }
        }

        [Test]
        public void NoStepIsSteeperThan45DegreesNorDropsMoreThanTwoMetres()
        {
            SteepestPoint(out var at, out var uphill, out float grad);
            Assert.That(grad, Is.GreaterThan(1.2f), "la région a une falaise (pente > 50°)");
            var w = new Walker(Region, WorldTestData.Trails) { FatigueEnabled = false };
            w.Teleport(at - uphill * 6f);
            int blocked = 0;
            for (int i = 0; i < 120 * 30; i++)
            {
                var before = w.Position;
                w.InputDir = uphill;   // droit dans la paroi, puis le long du bord
                w.Step(Dt);
                float run = new Vector2(w.Position.X - before.X, w.Position.Z - before.Z).Length();
                float rise = w.Position.Y - before.Y;
                if (run > 1e-4f)
                    Assert.That(MathF.Abs(rise) / run, Is.LessThanOrEqualTo(Walker.MaxClimbGradient + 1e-3f), $"pas {i} : pente de plus de 45°");
                Assert.That(-rise, Is.LessThanOrEqualTo(Walker.MaxDrop), $"pas {i} : vide de plus de 2 m");
                if (w.Blocked == WalkBlock.Steep) blocked++;
            }
            Assert.That(blocked, Is.GreaterThan(0), "la paroi a bien arrêté le marcheur au moins une fois");
        }

        /// Une paroi (pente > 60° dans le sens de la montée) dont le bord, perpendiculairement, est presque plat : là où
        /// le marcheur peut glisser. La direction de la montée et le point.
        static void WallWithOpenEdge(out Vector2 at, out Vector2 uphill)
        {
            var hf = Region.Hf;
            for (float z = hf.OriginZ + 200f; z < hf.OriginZ + hf.SizeM - 200f; z += 25f)
                for (float x = hf.OriginX + 200f; x < hf.OriginX + hf.SizeM - 200f; x += 25f)
                {
                    if (hf.HeightAt(x, z) < Region.LakeLevel + 10f) continue;
                    var g = hf.Gradient(x, z);
                    if (g.Length() < 1.2f) continue;
                    var up = SimMath.SafeNormalize(g);
                    var side = new Vector2(-up.Y, up.X);
                    if (MathF.Abs(Vector2.Dot(hf.Gradient(x, z), side)) < 0.2f)
                    {
                        at = new Vector2(x, z);
                        uphill = up;
                        return;
                    }
                }
            throw new InvalidOperationException("la région a une paroi à bord plat");
        }

        [Test]
        public void FacingACliffHeSlidesAlongTheEdge()
        {
            WallWithOpenEdge(out var at, out var uphill);
            var w = new Walker(Region, WorldTestData.Trails) { FatigueEnabled = false };
            w.Teleport(at - uphill * 6f);
            var start = new Vector2(w.Position.X, w.Position.Z);
            var side = new Vector2(-uphill.Y, uphill.X);
            float sideways = 0f;
            for (int i = 0; i < 120 * 20; i++)
            {
                w.InputDir = uphill;
                w.Step(Dt);
            }
            var moved = new Vector2(w.Position.X, w.Position.Z) - start;
            sideways = MathF.Abs(Vector2.Dot(moved, side));
            Assert.That(sideways, Is.GreaterThan(0.5f), "poussé contre la paroi, le marcheur glisse le long du bord (pas d'arrêt net)");
        }
    }
}
