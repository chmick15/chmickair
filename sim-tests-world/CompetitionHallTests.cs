using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// Bâtiment des compétitions (jalon 16) : l'abri de l'organisateur, agrandi, sur un terrain plat, hors des sentiers, des
// décollages, des atterrissages et des autres bâtiments, à proximité de Saint-Aile ; et l'inscription auprès de lui
// (licence exigée, une inscription par compétition, consommée au départ).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class CompetitionHallTests
    {
        static RegionData Region => TestData.Region;

        /// <summary>Le bâtiment des compétitions : l'abri de l'organisateur (Building.Group = Npcs.Organiser).</summary>
        static Building Hall => LayoutTestData.Layout.Buildings.Single(b => b.Group == Npcs.Organiser);

        static float Dist(Vector2 a, Vector2 b) => Vector2.Distance(a, b);

        [Test]
        public void TheHallIsTheOrganisersHutScaledUp()
        {
            var h = Hall;
            Assert.AreEqual(BuildingKind.Hut, h.Kind);
            Assert.AreEqual(WorldLayout.HallScale, h.Scale.X, 1e-4f, "abri agrandi (bâtiment des compétitions)");
            Assert.AreEqual(WorldLayout.HallScale, h.Scale.Z, 1e-4f);
            Assert.That(Npcs.Organiser, Is.Not.EqualTo(""), "l'organisateur est un personnage à part entière");
            Assert.That(LayoutTestData.Layout.Props.Any(p => p.Kind == PropKind.Person && p.Ref == Npcs.Organiser), Is.True,
                        "le personnage est posé dans la scène");
        }

        [Test]
        public void TheHallIsNearSaintAileAndAwayFromTakeoffsAndLandings()
        {
            var h = Hall;
            var at = new Vector2(h.Pos.X, h.Pos.Z);
            var village = Region.Poi("saint_aile");
            float dVillage = Dist(at, new Vector2(village.X, village.Z));
            TestContext.Progress.WriteLine($"Bâtiment des compétitions : {dVillage:0} m de Saint-Aile");
            Assert.That(dVillage, Is.InRange(30f, 130f), "au village de Saint-Aile, à l'écart des maisons");
            foreach (var p in Region.Pois.Where(p => p.Type == "takeoff" || p.Type == "landing"))
            {
                float d = Dist(at, new Vector2(p.X, p.Z));
                float clear = p.Type == "landing" ? MathF.Max(p.Radius, 50f) + 10f : 60f;
                Assert.That(d, Is.GreaterThan(clear), p.Id + " : hors de l'aire d'envol ou d'atterrissage");
            }
        }

        [Test]
        public void TheHallStandsOnFlatGroundOutOfTheTrails()
        {
            var h = Hall;
            float yaw = h.Yaw;
            var half = h.HalfFootprint;
            var center = new Vector2(h.Pos.X, h.Pos.Z);
            var foot = Foot.Rect(center, yaw, half);
            float lo = float.MaxValue, hi = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                var c = foot.Corner(k);
                float y = Region.Hf.HeightAt(c.X, c.Y);
                lo = MathF.Min(lo, y); hi = MathF.Max(hi, y);
            }
            float mid = Region.Hf.HeightAt(center.X, center.Y);
            lo = MathF.Min(lo, mid); hi = MathF.Max(hi, mid);
            TestContext.Progress.WriteLine($"Emprise du bâtiment des compétitions : dénivelé {hi - lo:0.00} m sous les angles");
            Assert.That(hi - lo, Is.LessThan(1.5f), "terrain plat sous l'emprise");
            Assert.That(LayoutTestData.Layout.TrailDistance(center, yaw, half), Is.GreaterThanOrEqualTo(WorldLayout.BuildingTrailClearance),
                        "hors des sentiers");
        }

        [Test]
        public void TheHallOverlapsNoOtherBuilding()
        {
            var h = Hall;
            var foot = Foot.Rect(new Vector2(h.Pos.X, h.Pos.Z), h.Yaw, h.HalfFootprint);
            foreach (var b in LayoutTestData.Layout.Buildings)
            {
                if (b == h) continue;
                var other = Foot.Rect(new Vector2(b.Pos.X, b.Pos.Z), b.Yaw, b.HalfFootprint);
                Assert.That(Foot.Distance(foot, other), Is.GreaterThan(0.5f), b.Id + " : pas de chevauchement");
            }
        }

        // -------------------------------------------------------------- inscriptions

        static Inventory Fresh() => new Inventory();

        [Test]
        public void RegistrationNeedsTheLicenceAndIsOncePerCompetition()
        {
            var npcs = new Npcs(Region);
            var inv = Fresh();
            var discovered = new HashSet<string>();
            var no = npcs.Apply("comp_reg:distance_libre", inv, discovered);
            Assert.That(no.Ok, Is.False, "sans licence « cross » : pas d'inscription");
            new MissionProgress(inv.Flags).GrantLicence("cross");
            var yes = npcs.Apply("comp_reg:distance_libre", inv, discovered);
            Assert.That(yes.Ok, Is.True, yes.MessageKey);
            var again = npcs.Apply("comp_reg:distance_libre", inv, discovered);
            Assert.That(again.Ok, Is.False, "une seule inscription à la fois");
            Assert.That(new CompetitionProgress(inv.Flags).Registered("distance_libre"), Is.True);
        }

        [Test]
        public void TheOrganiserOffersTheListResultsAndRegistrationsOnly()
        {
            var npcs = new Npcs(Region);
            var inv = Fresh();
            var opts = npcs.Options(Npcs.Organiser, inv).Select(o => o.Action).ToList();
            CollectionAssert.Contains(opts, "comp_list");
            CollectionAssert.Contains(opts, "comp_results");
            int regs = opts.Count(a => a.StartsWith("comp_reg:", StringComparison.Ordinal));
            Assert.AreEqual(CompetitionCatalog.All().Count, regs, "une inscription par compétition");
            new MissionProgress(inv.Flags).GrantLicence("cross");
            npcs.Apply("comp_reg:distance_libre", inv, new HashSet<string>());
            var after = npcs.Options(Npcs.Organiser, inv).Select(o => o.Action).Count(a => a.StartsWith("comp_reg:", StringComparison.Ordinal));
            Assert.AreEqual(regs - 1, after, "une compétition inscrite n'est plus proposée");
            Assert.AreEqual("V33P_ORG_HELLO", npcs.Greeting(Npcs.Organiser, inv));
        }
    }
}
