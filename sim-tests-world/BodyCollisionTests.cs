using System;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// Le randonneur et la caméra ne traversent ni les troncs (forêt affichée = forme de collision), ni les falaises.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class BodyCollisionTests
    {
        static RegionData Region => TestData.Region;
        const float Dt = 1f / 60f;

        /// Un arbre de la forêt réelle, assez haut pour que le tronc soit dégagé, et le monde de collision qui le contient.
        static ObstacleField ForestWorld(out TreeInstance tree)
        {
            var forest = new ForestField(Region);
            var obs = new ObstacleField { Forest = forest };
            obs.Build();
            tree = default;
            for (int cj = 0; cj < 400 && tree.Height == 0f; cj++)
                for (int ci = 0; ci < 400 && tree.Height == 0f; ci++)
                {
                    var trees = forest.Cell(ci, cj);
                    foreach (var t in trees)
                        if (t.Species == TreeSpecies.Spruce && t.Height > 12f && Region.Hf.Contains(t.Pos.X, t.Pos.Z, 40f)) { tree = t; break; }
                }
            Assert.That(tree.Height, Is.GreaterThan(0f), "la forêt de test contient un épicéa");
            return obs;
        }

        [Test]
        public void TrunkCollisionMatchesTheDrawnTrunk()
        {
            // ForestStreamer dessine le tronc à Trunk (22 mm/m de haut, épicéa) × hauteur de l'arbre.
            var obs = ForestWorld(out var t);
            Assert.That(t.TrunkRadius, Is.EqualTo(0.022f * t.Height).Within(1e-4f), "rayon du tronc = rayon affiché");
            Assert.That(ForestField.TrunkTop(t.Species, t.CrownBase, t.Height), Is.EqualTo(t.CrownBase + 0.06f * t.Height).Within(1e-4f));
            // Un corps (0,3 m) ne s'approche pas à moins de tronc + corps de l'axe, à hauteur de hanche comme de poitrine.
            var dir = new Vector3(1f, 0f, 0f);
            foreach (float h in new[] { 0.75f, 1.35f })
            {
                var from = t.Pos + new Vector3(t.TrunkRadius + 3f, h, 0f);
                var to = t.Pos + new Vector3(0f, h, 0f);
                Assert.That(obs.SweepSphere(from, to, 0.3f, out float s, out _), Is.True, $"le tronc bloque à {h} m");
                var hit = from + (to - from) * s;
                float d = new Vector2(hit.X - t.Pos.X, hit.Z - t.Pos.Z).Length();
                Assert.That(d, Is.GreaterThanOrEqualTo(t.TrunkRadius + 0.3f - 0.02f), "le corps s'arrête au tronc dessiné, pas à l'intérieur");
            }
        }

        [Test]
        public void WalkerNeverEntersATrunk()
        {
            var obs = ForestWorld(out var t);
            var w = new Walker(Region, WorldTestData.Trails) { Obstacles = obs, FatigueEnabled = false };
            var start = new Vector2(t.Pos.X + t.TrunkRadius + 2.5f, t.Pos.Z);
            w.Teleport(start);
            // Marcheur qui fonce vers le tronc, puis contourne (il glisse le long de l'écorce).
            float minD = float.MaxValue;
            for (int i = 0; i < 60 * 12; i++)
            {
                var toTree = new Vector2(t.Pos.X - w.Position.X, t.Pos.Z - w.Position.Z);
                w.InputDir = i < 60 * 3 ? SimMath.SafeNormalize(toTree) : SimMath.SafeNormalize(new Vector2(-toTree.Y, toTree.X));
                w.Step(Dt);
                float d = new Vector2(w.Position.X - t.Pos.X, w.Position.Z - t.Pos.Z).Length();
                minD = MathF.Min(minD, d);
            }
            Assert.That(minD, Is.GreaterThanOrEqualTo(t.TrunkRadius + 0.3f - 0.03f), "le randonneur ne traverse pas le tronc");
        }

        [Test]
        public void CameraSweepStopsAtTrunk()
        {
            // Même test que la caméra (ChaseCamera/Clearance) : un balayage de 0,3 m depuis le sujet ne traverse pas le tronc.
            var obs = ForestWorld(out var t);
            var eye = t.Pos + new Vector3(-(t.TrunkRadius + 4f), 1.6f, 0f);
            var head = t.Pos + new Vector3(t.TrunkRadius + 6f, 1.6f, 0f);
            bool hit = obs.SweepSphere(eye, head, 0.3f, out float s, out _);
            Assert.That(hit, Is.True);
            var p = eye + (head - eye) * s;
            Assert.That(new Vector2(p.X - t.Pos.X, p.Z - t.Pos.Z).Length(), Is.GreaterThanOrEqualTo(t.TrunkRadius), "la caméra s'arrête devant le tronc");
        }

        [Test]
        public void WalkerDoesNotClimbACliffOnATrail()
        {
            // Relief : on cherche une falaise (plus de 45°) dans la région et on y marche droit dedans, sur ou hors sentier.
            var hf = Region.Hf;
            float bestG = 0f; float bx = 0f, bz = 0f; Vector2 bdir = Vector2.Zero;
            for (float z = hf.OriginZ + 200f; z < hf.OriginZ + hf.SizeM - 200f; z += 25f)
                for (float x = hf.OriginX + 200f; x < hf.OriginX + hf.SizeM - 200f; x += 25f)
                {
                    if (hf.HeightAt(x, z) < Region.LakeLevel + 10f) continue;
                    var g = hf.Gradient(x, z);
                    if (g.Length() > bestG) { bestG = g.Length(); bx = x; bz = z; bdir = SimMath.SafeNormalize(g); }
                }
            Assert.That(bestG, Is.GreaterThan(1.2f), "la région a une falaise (pente > 50°)");
            var w = new Walker(Region, WorldTestData.Trails) { FatigueEnabled = false };
            w.Teleport(new Vector2(bx, bz) - bdir * 6f);
            float maxSlope = 0f;
            for (int i = 0; i < 60 * 20; i++)
            {
                var before = w.Position;
                w.InputDir = bdir;
                w.Step(Dt);
                float run = new Vector2(w.Position.X - before.X, w.Position.Z - before.Z).Length();
                if (run > 0.01f) maxSlope = MathF.Max(maxSlope, (w.Position.Y - before.Y) / run);
            }
            Assert.That(maxSlope, Is.LessThanOrEqualTo(1.05f), "on ne grimpe pas une falaise (plus de 45°), même sur un sentier");
        }
    }
}
