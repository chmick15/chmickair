using System;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// École de vol libre (v16) : son emplacement sur la vraie région. Terrain plat, hors des sentiers et des autres
// bâtiments, à proximité d'un atterrissage et d'une pente (Crête du Soaring), et le moniteur se tient devant elle.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class SchoolPlacementTests
    {
        static RegionData Region => TestData.Region;

        /// <summary>L'école : l'abri du moniteur (Building.Group = School.MonitorId).</summary>
        static Building Hut => LayoutTestData.Layout.Buildings.Single(b => b.Group == ChMickair.Sim.School.MonitorId);

        static float Dist(Vector3 a, Vector3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        [Test]
        public void TheSchoolIsOneHutOfTheMonitorAndNearALandingAndASlope()
        {
            var hut = Hut;
            Assert.AreEqual(BuildingKind.Hut, hut.Kind, "l'école est un abri de personnage");
            var land = Region.Poi("atterro_soaring");
            var slope = Region.Poi("deco_soaring");
            var at = new Vector3(hut.Pos.X, hut.Pos.Y, hut.Pos.Z);
            float dLand = Dist(at, new Vector3(land.X, 0f, land.Z)), dSlope = Dist(at, new Vector3(slope.X, 0f, slope.Z));
            TestContext.Progress.WriteLine($"École : {dLand:0} m de l'atterrissage du Soaring, {dSlope:0} m de la Crête du Soaring");
            Assert.That(dLand, Is.InRange(100f, 250f), "à proximité de l'atterrissage");
            Assert.That(dSlope, Is.LessThan(400f), "à proximité de la pente");
        }

        [Test]
        public void TheSchoolStandsOnFlatGroundOutOfTheTrails()
        {
            var hut = Hut;
            var c = new Vector2(hut.Pos.X, hut.Pos.Z);
            float spread = 0f;
            float h0 = Region.Hf.HeightAt(c.X, c.Y);
            for (float a = 0f; a < 360f; a += 45f)
                for (float r = 6f; r <= 14f; r += 4f)
                {
                    var q = c + new Vector2(MathF.Sin(a * MathF.PI / 180f), MathF.Cos(a * MathF.PI / 180f)) * r;
                    spread = MathF.Max(spread, MathF.Abs(Region.Hf.HeightAt(q.X, q.Y) - h0));
                }
            Assert.That(spread, Is.LessThan(2.5f), "terrain plat autour de l'école (pas de talus sous les fondations)");
            float trail = LayoutTestData.Layout.TrailDistance(c, hut.Yaw, hut.HalfFootprint);
            Assert.That(trail, Is.GreaterThanOrEqualTo(WorldLayout.BuildingTrailClearance), "hors des sentiers");
            Assert.That(Region.LakeLevel, Is.LessThan(h0 - 5f), "hors de l'eau");
        }

        [Test]
        public void TheSchoolDoesNotOverlapAnyOtherBuildingOrReservedPlace()
        {
            var hut = Hut;
            var c = new Vector3(hut.Pos.X, hut.Pos.Y, hut.Pos.Z);
            float rHut = hut.HalfFootprint.Length();
            foreach (var b in LayoutTestData.Layout.Buildings)
            {
                if (b == hut) continue;
                var bc = new Vector3(b.Pos.X, b.Pos.Y, b.Pos.Z);
                Assert.That(Dist(c, bc), Is.GreaterThan(rHut + b.HalfFootprint.Length()), $"ne recouvre pas {b.Id}");
            }
            foreach (var p in Region.Pois)
            {
                // Les aires d'envol et d'atterrissage (rayon 50 m au moins) restent libres ; l'atterrissage visé est à 150 m.
                float keep = p.Type == "landing" ? 60f : p.Type == "takeoff" ? 40f : 0f;
                if (keep > 0f) Assert.That(Dist(c, new Vector3(p.X, 0f, p.Z)), Is.GreaterThan(keep), $"hors de l'aire de {p.Id}");
            }
        }

        [Test]
        public void TheMonitorStandsInFrontOfTheSchoolAndTheEntrancePointFacesIt()
        {
            var npc = LayoutTestData.Npcs.Positions[ChMickair.Sim.School.MonitorId];
            var hut = Hut;
            float d = Dist(npc, hut.Pos);
            Assert.That(d, Is.InRange(5.5f, 7.5f), "le moniteur est à 6,5 m de l'école, devant sa façade");
            var (x, z, heading) = ChMickair.Sim.School.EntrancePoint(npc, hut.Pos);
            double rad = heading * Math.PI / 180.0;
            var toHut = new Vector2(hut.Pos.X - npc.X, hut.Pos.Z - npc.Z) / d;
            Assert.AreEqual(toHut.X, Math.Sin(rad), 0.02, "le cap pointe vers l'école (x)");
            Assert.AreEqual(toHut.Y, -Math.Cos(rad), 0.02, "le cap pointe vers l'école (z)");
            Assert.That(Dist(new Vector3(x, 0f, z), npc), Is.InRange(2.4f, 2.6f), "point d'accès à 2,5 m du moniteur");
        }
    }
}
