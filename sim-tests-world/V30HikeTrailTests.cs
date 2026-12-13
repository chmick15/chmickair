using System;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// v30 « hike & fly » sur le réseau réel : le départ à pied (Saint-Aile) rejoint la crête du Soaring par les
// sentiers existants (RouteToPoi), la marche tient sous 1 h 30, et l'estimation de Naismith (WalkPace, utilisée pour les IA)
// reste dans un facteur deux du temps d'itinéraire annoncé.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V30HikeTrailTests
    {
        static RegionData Region => TestData.Region;
        static TrailNetwork Trails => WorldTestData.Trails;

        [Test]
        public void TheHikeHasARouteOnTheExistingTrails()
        {
            var from = Region.PoiPosition("saint_aile");
            var route = Trails.RouteToPoi(from, "deco_soaring");
            Assert.That(route.Count, Is.GreaterThan(1), "un itinéraire à pied jusqu'à la crête du Soaring");
            float hours = Trails.RouteHours(route);
            float estS = (float)WalkPace.EstimateS(Region, "saint_aile", "deco_soaring");
            TestContext.WriteLine($"itinéraire {hours * 60f:F0} min, estimation {estS / 60f:F0} min");
            Assert.That(hours * 3600f, Is.LessThanOrEqualTo(WalkPace.MaxWalkS), "moins d'une heure et demie");
            Assert.That(estS, Is.InRange(hours * 3600f * 0.5f, hours * 3600f * 2f), "l'estimation des IA reste proche de l'itinéraire");
        }

        [Test]
        public void TheHikeStartsOnFootAtTheLandingAndEndsAtTheTakeOff()
        {
            var m = MissionCatalog.Find("hike_soaring");
            Assert.That(Region.Poi(m.WalkFrom).Type, Is.EqualTo("village"), "départ à pied : village (lieu bas)");
            Assert.That(Region.Poi(m.Launch).Type, Is.EqualTo("takeoff"));
            var c = CompetitionCatalog.Find("montee_soaring");
            Assert.That(CompetitionCatalog.Check(c, Region), Is.EqualTo(""));
            Assert.That(Trails.RouteToPoi(Region.PoiPosition(c.WalkFrom), c.Launch).Count, Is.GreaterThan(1), "la course part par les sentiers");
        }
    }
}
