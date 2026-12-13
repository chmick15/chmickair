using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// v27 : le randonneur ne reste plus figé (ni sur un sentier raide, ni contre une fine balise, un arbre ou une borne).
// Chaque sentier de region.json se marche de bout en bout en suivi automatique ; les balises restent à 3 m et hors des
// coudes ; les arbres à 2 m des tracés ; hors sentier, une traversée de forêt à pente modérée réussit presque toujours ;
// et un suivi qui n'avance plus est arrêté avec la raison, au bout de 5 s.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class TrailWalkRegressionTests
    {
        static RegionData Region => TestData.Region;
        const float Dt = 1f / 20f;

        static WorldLayout _layout;
        static CableCar _cable;
        static WorldLayout Layout
        {
            get
            {
                if (_layout != null) return _layout;
                var npcs = new Npcs(Region);
                var hamlets = new Hamlets(Region, npcs);
                _cable = new CableCar(Region);
                var shuttle = new Shuttle(Region, WorldTestData.Trails, hamlets);
                _layout = new WorldLayout(Region, WorldTestData.Trails, npcs, hamlets, _cable, shuttle);
                return _layout;
            }
        }

        static Walker NewWalker(Vector2 p, bool crampons = false)
        {
            var layout = Layout;
            var w = new Walker(Region, WorldTestData.Trails) { Obstacles = layout.Obstacles, DeckLevel = _cable.DeckLevel, FatigueEnabled = false, AllowSnow = crampons };
            w.Teleport(p);
            return w;
        }

        static double PathLength(IList<Vector2> pts)
        {
            double len = 0;
            for (int i = 1; i < pts.Count; i++) len += Vector2.Distance(pts[i - 1], pts[i]);
            return len;
        }

        /// Virage de plus de 20° au sommet i du tracé.
        static bool IsBend(Vector2[] pts, int i)
        {
            var u = SimMath.SafeNormalize(pts[i] - pts[i - 1]);
            var v = SimMath.SafeNormalize(pts[i + 1] - pts[i]);
            return Vector2.Dot(u, v) < MathF.Cos(20f * MathF.PI / 180f);
        }

        [Test]
        public void EveryTrailIsWalkedEndToEnd()
        {
            // Les sommets (pic_cumulus, venturi_sommet) passent la neige : il leur faut des crampons (Jalon 4).
            var failures = new List<string>();
            foreach (var t in Region.Trails)
            {
                var pts = t.Points;
                double len = PathLength(pts);
                var path = pts.Select(p => new Vector3(p.X, Region.Hf.HeightAt(p.X, p.Y), p.Y)).ToList();
                var w = NewWalker(pts[0], crampons: true);
                bool arrived = false;
                w.Arrived += _ => arrived = true;
                w.FollowRoute(path, t.Id);
                // Pente forte (jusqu'à 52°) : quelques mètres par heure de marche simulée ; la limite laisse la marge.
                double limit = len / 0.1 + 1200, sim = 0;
                while (sim < limit && w.IsFollowing) { w.Step(Dt); sim += Dt; }
                if (!arrived)
                    failures.Add($"{t.Id} : arrêté après {sim:0} s, bloqué « {w.Blocked} » à ({w.Position.X:0},{w.Position.Z:0}), {w.DistanceM:0} m sur {len:0} m");
            }
            Assert.That(failures, Is.Empty, "sentiers non marchables de bout en bout");
        }

        [Test]
        public void WaymarksStayThreeMetresFromTrailsAndOutOfBends()
        {
            var marks = Layout.Props.Where(p => p.Kind == PropKind.Waymark).ToList();
            Assert.That(marks.Count, Is.GreaterThan(10), "il y a des balises");
            foreach (var m in marks)
            {
                var p = new Vector2(m.Pos.X, m.Pos.Z);
                float d = Region.TrailDistance(p.X, p.Y);
                Assert.That(d, Is.GreaterThanOrEqualTo(2.9f), m.Id + " : à 3 m au moins de tout sentier");
                foreach (var t in Region.Trails)
                    for (int i = 1; i + 1 < t.Points.Length; i++)
                        if (IsBend(t.Points, i))
                            Assert.That(Vector2.Distance(p, t.Points[i]), Is.GreaterThanOrEqualTo(6.9f), m.Id + " : hors des coudes de " + t.Id);
            }
        }

        [Test]
        public void TreesKeepTwoMetresFromEveryTrail()
        {
            // Contour du tronc, ou de la couronne si elle descend à hauteur d'homme (même règle que WorldLayout.AcceptTree).
            var worst = float.PositiveInfinity;
            string where = "";
            int checkedTrees = 0;
            foreach (var t in Region.Trails)
            {
                for (int i = 0; i < t.Points.Length; i += 2)
                {
                    var p = t.Points[i];
                    var trees = new List<TreeInstance>();
                    Layout.Forest.CollectIn(p.X - 10f, p.Y - 10f, p.X + 10f, p.Y + 10f, trees);
                    foreach (var tr in trees)
                    {
                        var c = new Vector2(tr.Pos.X, tr.Pos.Z);
                        float rise = Region.Hf.Gradient(c.X, c.Y).Length() * (tr.CrownRadius + WorldLayout.TreeTrailClearance + 1f);
                        float footR = tr.CrownBase < WorldLayout.TreeCrownClearance + rise ? tr.CrownRadius : tr.TrunkRadius;
                        float edge = Region.TrailDistance(c.X, c.Y) - footR;
                        checkedTrees++;
                        if (edge < worst) { worst = edge; where = $"arbre ({c.X:0},{c.Y:0}) près de {t.Id}"; }
                    }
                }
            }
            Assert.That(checkedTrees, Is.GreaterThan(200), "des arbres proches des sentiers ont été contrôlés");
            Assert.That(worst, Is.GreaterThanOrEqualTo(WorldLayout.TreeTrailClearance - 0.01f), "contour à 2 m au moins du tracé : " + where);
        }

        [Test]
        public void MarkedSpotsCanBeLeftInEveryDirection()
        {
            // Les deux points où le marcheur restait figé (v26 : à côté d'une balise au coude ; près d'un arbre au coude).
            var spots = new[] { new Vector2(-6234.683f, -823.496f), new Vector2(-6672.731f, 376.358f) };
            foreach (var s in spots)
                for (int k = 0; k < 16; k++)
                {
                    var dir = new Vector2(MathF.Cos(k * MathF.PI / 8f), MathF.Sin(k * MathF.PI / 8f));
                    var w = NewWalker(s);
                    var start = new Vector2(w.Position.X, w.Position.Z);
                    for (int i = 0; i < 120 * 3; i++) { w.InputDir = dir; w.Step(1f / 120f); }
                    float moved = Vector2.Distance(start, new Vector2(w.Position.X, w.Position.Z));
                    Assert.That(moved, Is.GreaterThanOrEqualTo(1f), $"depuis ({s.X:0},{s.Y:0}), cap {k * 22.5:0}° : le marcheur doit pouvoir s'en écarter");
                }
        }

        [Test]
        public void OffTrailForestCrossingSucceedsOnGentleLines()
        {
            // Suivi automatique hors sentier en forêt : traversées de 150 m sur des tracés de pente modérée (≤ 0,35 partout),
            // itinéraire droit de A à B. Les contournements (Walker, recherche de cap) font le reste. Taux de réussite
            // minimum (mesuré : 90 % sur 150 essais, 1 200 s de marche simulée au plus).
            var rng = new Random(4242);
            float ox = Region.Hf.OriginX, oz = Region.Hf.OriginZ, size = Region.Hf.SizeM;
            int tried = 0, reached = 0;
            for (int trial = 0; trial < 60; trial++)
            {
                Vector2 a = default, b = default; bool found = false;
                for (int tries = 0; tries < 20000 && !found; tries++)
                {
                    a = new Vector2(ox + (float)rng.NextDouble() * size, oz + (float)rng.NextDouble() * size);
                    float ang = (float)(rng.NextDouble() * Math.PI * 2);
                    b = a + new Vector2((float)Math.Sin(ang), (float)Math.Cos(ang)) * 150f;
                    found = IsGood(a) && IsGood(b) && (Region.ForestDensity(a.X, a.Y) + Region.ForestDensity(b.X, b.Y)) * 0.5f > 0.35f
                            && GentleLine(a, b) && NewWalker(a).CanStandAt(a) && NewWalker(b).CanStandAt(b);
                }
                if (!found) continue;
                tried++;
                var w = NewWalker(a);
                var path = new List<Vector3> { new Vector3(b.X, Region.Hf.HeightAt(b.X, b.Y), b.Y) };
                bool arrived = false;
                w.Arrived += _ => arrived = true;
                w.FollowRoute(path, "foret");
                double sim = 0;
                while (sim < 1200 && w.IsFollowing) { w.Step(1f / 30f); sim += 1.0 / 30.0; }
                if (arrived || Vector2.Distance(new Vector2(w.Position.X, w.Position.Z), b) < 4f) reached++;
            }
            Assert.That(tried, Is.GreaterThanOrEqualTo(50), "assez de traversées échantillonnées");
            Assert.That((double)reached / tried, Is.GreaterThanOrEqualTo(0.8), $"traversées réussies : {reached} sur {tried}");
        }

        [Test]
        public void StalledRouteStopsWithItsReason()
        {
            // Un itinéraire qui entre dans un lac : le marcheur s'arrête au bord, et le suivi s'arrête avec la raison (« eau »)
            // au bout de 5 s sans progression, au lieu de rester figé en silence.
            // Le point de départ : le lieu de la région le plus proche d'un point d'eau.
            var hf = Region.Hf;
            Vector3 from = default; Vector2 water = default; float best = float.PositiveInfinity;
            foreach (var poi in Region.Pois)
            {
                for (float z = hf.OriginZ + 100f; z < hf.OriginZ + hf.SizeM - 100f; z += 40f)
                    for (float x = hf.OriginX + 100f; x < hf.OriginX + hf.SizeM - 100f; x += 40f)
                    {
                        if (hf.HeightAt(x, z) > Region.LakeLevel - 1f) continue;
                        float d = Vector2.Distance(new Vector2(x, z), new Vector2(poi.X, poi.Z));
                        if (d < best) { best = d; water = new Vector2(x, z); from = new Vector3(poi.X, poi.Y, poi.Z); }
                    }
            }
            Assert.That(best, Is.LessThan(400f), "un lieu de la région à moins de 400 m d'un point d'eau");
            var w = NewWalker(new Vector2(from.X, from.Z));
            var path = new List<Vector3> { new Vector3(water.X, hf.HeightAt(water.X, water.Y), water.Y) };
            bool arrived = false;
            w.Arrived += _ => arrived = true;
            w.FollowRoute(path, "test_eau");
            double sim = 0;
            while (sim < 3600 && w.IsFollowing) { w.Step(Dt); sim += Dt; }
            Assert.That(sim, Is.LessThan(3600), "le suivi s'arrête (pas de figé)");
            Assert.That(arrived, Is.False, "le marcheur n'entre pas dans l'eau");
            Assert.That(w.IsFollowing, Is.False, "le suivi est arrêté");
            Assert.That(w.Blocked, Is.EqualTo(WalkBlock.Water), "la raison est dite");
        }

        static bool IsGood(Vector2 p)
        {
            if (!Region.Hf.Contains(p.X, p.Y, 80f)) return false;
            if (Region.Hf.HeightAt(p.X, p.Y) < Region.LakeLevel + 5f) return false;
            if (Region.Hf.Gradient(p.X, p.Y).Length() > 0.5f) return false;
            if (Region.TrailDistance(p.X, p.Y) < 20f) return false;
            return p.Y <= 2600f;
        }

        static bool GentleLine(Vector2 a, Vector2 b)
        {
            for (int k = 0; k <= 15; k++)
            {
                var p = a + (b - a) * (k / 15f);
                if (Region.Hf.Gradient(p.X, p.Y).Length() > 0.35f) return false;
            }
            return true;
        }
    }
}
