using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// v28 : hameaux comme destinations. Chacun a un lieu routable par le sentier (« Suivre le sentier »), un arrêt de navette,
// se marche de bout en bout depuis Saint-Aile, et sa fiche (HamletSheet) donne les personnes présentes et les services.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class HamletDestinationTests
    {
        static RegionData Region => TestData.Region;
        const string Village = "saint_aile";
        const float Dt = 1f / 20f;

        static Npcs _npcs;
        static Hamlets _hamlets;
        static TrailNetwork _trails;
        static Shuttle _shuttle;
        static WorldLayout _layout;
        static CableCar _cable;

        static void Build()
        {
            if (_layout != null) return;
            _npcs = new Npcs(Region);
            _hamlets = new Hamlets(Region, _npcs);
            // Réseau propre à ce test : les hameaux y sont ajoutés comme dans ValleyBootstrap.
            _trails = new TrailNetwork(Region);
            _cable = new CableCar(Region);
            _shuttle = new Shuttle(Region, _trails, _hamlets);
            _layout = new WorldLayout(Region, _trails, _npcs, _hamlets, _cable, _shuttle);
            _trails.AddHamlets(_hamlets, _layout.FountainItems);
        }

        static Vector3 VillagePos => Region.PoiPosition(Village);

        [Test]
        public void EveryHamletIsARouteDestinationFromTheVillage()
        {
            Build();
            Assert.That(_hamlets.List.Count, Is.EqualTo(7), "sept hameaux");
            foreach (var h in _hamlets.List)
            {
                Assert.That(_trails.HasRoute(h.Id), Is.True, h.Id + " : un lieu routable (« Suivre le sentier »)");
                var route = _trails.RouteToPoi(VillagePos, h.Id);
                Assert.That(route.Count, Is.GreaterThan(1), h.Id + " : itinéraire depuis Saint-Aile");
                // Arrivée : la gourde de la fontaine (point où l'on peut se tenir ; la fontaine occupe le centre).
                float d = Vector3.Distance(route[route.Count - 1], _layout.FountainItems[h.Id]);
                Assert.That(d, Is.LessThan(0.5f), h.Id + " : l'itinéraire arrive à la gourde du hameau");
                // Le raccord hors sentier reste court : le hameau est relié au sentier ou à son arrêt de navette.
                var nearest = _trails.NodePosition(_trails.NearestNode(h.Pos));
                Assert.That(Vector3.Distance(nearest, h.Pos), Is.LessThan(400f), h.Id + " : relié à un sentier à moins de 400 m");
            }
        }

        [Test]
        public void HamletNodesDoNotChangeTheTrails()
        {
            // Un hameau n'est pas « sur le sentier » et ne doit pas attirer le plus proche nœud de sentier.
            Build();
            var plain = new TrailNetwork(Region);
            foreach (var h in _hamlets.List)
            {
                Assert.That(_trails.IsOnTrail(h.Pos.X, h.Pos.Z), Is.EqualTo(plain.IsOnTrail(h.Pos.X, h.Pos.Z)), h.Id + " : sur le sentier comme avant");
                Assert.That(_trails.DistanceToTrail(h.Pos.X, h.Pos.Z), Is.EqualTo(plain.DistanceToTrail(h.Pos.X, h.Pos.Z)).Within(1e-3f), h.Id + " : distance au sentier inchangée");
                int n = _trails.NearestNode(h.Pos);
                Assert.That(Vector3.Distance(_trails.NodePosition(n), h.Pos), Is.GreaterThan(1f), h.Id + " : le plus proche nœud est un nœud de sentier");
            }
            foreach (var poi in Region.Pois.Where(p => plain.HasRoute(p.Id)))
                Assert.That(_trails.RouteToPoi(VillagePos, poi.Id).Count, Is.EqualTo(plain.RouteToPoi(VillagePos, poi.Id).Count), poi.Id + " : itinéraire inchangé");
        }

        [Test]
        public void EveryHamletHasAShuttleStopReachedFromTheVillage()
        {
            Build();
            foreach (var h in _hamlets.List)
            {
                Assert.That(_shuttle.Stops.ContainsKey(h.Id), Is.True, h.Id + " : arrêt de navette");
                var route = _shuttle.Route(Village, h.Id);
                Assert.That(route.Count, Is.GreaterThan(1), h.Id + " : trajet de navette depuis Saint-Aile");
                Assert.That(Vector3.Distance(route[route.Count - 1], _shuttle.Stops[h.Id].Pos), Is.LessThan(0.5f), h.Id + " : le trajet arrive à l'arrêt");
            }
        }

        [Test]
        public void WalkerReachesEveryHamletFromTheVillage()
        {
            Build();
            var failures = new List<string>();
            foreach (var h in _hamlets.List)
            {
                var w = new Walker(Region, _trails) { Obstacles = _layout.Obstacles, DeckLevel = _cable.DeckLevel, FatigueEnabled = false, AllowSnow = true };
                w.Teleport(SimMath.XZ(VillagePos));
                bool arrived = false;
                w.Arrived += id => arrived |= id == h.Id;
                var path = _trails.RouteToPoi(w.Position, h.Id);
                double len = TrailNetwork.GetPathStats(path).LengthM;
                w.FollowRoute(path, h.Id);
                // Même marge que les sentiers de bout en bout (TrailWalkRegressionTests) : marche simulée, limite large.
                double limit = len / 0.1 + 1200, sim = 0;
                while (sim < limit && w.IsFollowing && !arrived) { w.Step(Dt); sim += Dt; }
                if (!arrived)
                    failures.Add($"{h.Id} : arrêté après {sim:0} s, bloqué « {w.Blocked} » à ({w.Position.X:0},{w.Position.Z:0}), {w.DistanceM:0} m sur {len:0} m");
            }
            Assert.That(failures, Is.Empty, "hameaux non atteints à pied depuis Saint-Aile");
        }

        [Test]
        public void HamletIsAVillagePlaceWithItsName()
        {
            Build();
            foreach (var h in _hamlets.List)
            {
                var p = HamletSheet.PoiOf(h);
                Assert.That(p.Id, Is.EqualTo(h.Id));
                Assert.That(p.Type, Is.EqualTo("village"), h.Id + " : catégorie village (carte et « Aller à… »)");
                Assert.That(p.Name, Is.EqualTo(h.Name));
                Assert.That(p.Secret, Is.False, h.Id + " : toujours visible");
                Assert.That(HamletSheet.Find(_hamlets, h.Id), Is.SameAs(h));
            }
            Assert.That(HamletSheet.Find(_hamlets, "inconnu"), Is.Null);
            Assert.That(HamletSheet.Find(null, "granges"), Is.Null);
        }

        [Test]
        public void SheetListsServicesOfEveryHamlet()
        {
            Build();
            foreach (var h in _hamlets.List)
            {
                var svc = HamletSheet.Services(h, _shuttle);
                Assert.That(svc, Does.Contain(HamletSheet.ServiceFountain), h.Id + " : fontaine");
                Assert.That(svc, Does.Contain(HamletSheet.ServiceShuttle), h.Id + " : arrêt de navette");
            }
        }

        [Test]
        public void SheetNamesThePeopleStayingAtTheHamlet()
        {
            Build();
            // Mathilde (hameau du Crêt) et Gaspard (hameau des Prés) sont posés à côté de leur hameau.
            Assert.That(HamletSheet.Residents(_hamlets.Get("hameau_crete"), _npcs), Does.Contain("mathilde"), "Mathilde au hameau du Crêt");
            Assert.That(HamletSheet.Residents(_hamlets.Get("hameau_pres"), _npcs), Does.Contain("gaspard"), "Gaspard au hameau des Prés");
            // Un personnage est compté au plus dans un hameau.
            foreach (var id in _npcs.Ids)
            {
                int count = _hamlets.List.Count(h => HamletSheet.Residents(h, _npcs).Contains(id));
                Assert.That(count, Is.LessThanOrEqualTo(1), id + " : dans au plus un hameau");
            }
        }
    }
}
