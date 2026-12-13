using System;
using System.Collections.Generic;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// v29 : navette à la demande (ShuttleBus) : le minibus est garé à un arrêt, part chercher le joueur, roule sur le tracé à
// vitesse réelle (sans saut de position), se pose à l'arrivée, et enchaîne une demande faite pendant un trajet.
// Terrain plat synthétique (trois arrêts alignés), puis la vraie région (durées des trajets, affichées).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class ShuttleBusTests
    {
        static readonly Vector3[] Stops =
        {
            new Vector3(0, 0, 0), new Vector3(1000, 0, 0), new Vector3(2000, 0, 0), new Vector3(3000, 0, 0),
        };

        static List<Vector3> Line(int a, int b)
        {
            var list = new List<Vector3> { Stops[a] };
            if (a != b) list.Add(Stops[b]);
            return list;
        }

        static ShuttleBus Bus(int home = 0) => new ShuttleBus(Stops, home, Line, (x, z) => 100f);

        static void TickFor(ShuttleBus bus, double seconds)
        {
            for (double t = 0; t < seconds; t += 0.1) bus.Tick(0.1);
        }

        [Test]
        public void ParkedBusIsAtHomeAndBoardsAtOnceWhenAskedThere()
        {
            var bus = Bus(0);
            Assert.That(bus.IsAt(0), Is.True, "garé à l'arrêt d'origine");
            bus.Request(0);
            Assert.That(bus.Moving, Is.False, "déjà là : il ne bouge pas");
            Assert.That(bus.EtaS(0), Is.EqualTo(0.0));
        }

        [Test]
        public void BusComesBackToThePassengerAndStopsAtTheStop()
        {
            var bus = Bus(0);
            bus.Park(2);                       // le joueur a fini son trajet à l'arrêt 2
            bus.Request(0);                    // il veut repartir de l'arrêt 0 : le minibus revient
            Assert.That(bus.Moving, Is.True, "le minibus part chercher le joueur");
            double eta = bus.EtaS(0);
            Assert.That(eta, Is.EqualTo(bus.Duration(2, 0)).Within(0.2), "arrivée dans la durée du trajet 2 → 0");
            TickFor(bus, eta - 1.0);
            Assert.That(bus.IsAt(0), Is.False, "pas encore arrivé");
            TickFor(bus, 2.0);
            Assert.That(bus.IsAt(0), Is.True, "arrivé à l'arrêt 0 : garé, on peut monter");
        }

        [Test]
        public void MovingBusIsOnTheRoadAtCruiseWithoutJumps()
        {
            var bus = Bus(0);
            bus.Park(3);
            bus.Request(0);
            var prev = bus.State();
            float maxStep = 0f, maxSpeed = 0f;
            bool sawRoad = false;
            for (int i = 0; i < 10000 && bus.Moving; i++)
            {
                bus.Tick(0.05);
                var b = bus.State();
                if (b.Stop < 0) sawRoad = true;
                maxStep = MathF.Max(maxStep, Vector2.Distance(new Vector2(prev.Pos.X, prev.Pos.Z), new Vector2(b.Pos.X, b.Pos.Z)));
                maxSpeed = MathF.Max(maxSpeed, b.Speed);
                prev = b;
            }
            Assert.That(sawRoad, Is.True, "visible en route entre deux arrêts");
            Assert.That(maxSpeed, Is.LessThanOrEqualTo(ShuttleProfile.Cruise + 0.01f));
            Assert.That(maxSpeed, Is.GreaterThan(ShuttleProfile.Cruise * 0.9f), "atteint la vitesse de croisière sur la ligne droite");
            Assert.That(maxStep, Is.LessThanOrEqualTo(ShuttleProfile.Cruise * 0.05f + 0.05f), "pas de saut de position");
            Assert.That(bus.ParkedAt, Is.EqualTo(0), "garé à l'arrêt demandé");
        }

        [Test]
        public void RequestMadeWhileDrivingIsServedAfterArrival()
        {
            var bus = Bus(0);
            bus.Park(2);
            bus.Request(3);                    // il part vers 3…
            Assert.That(bus.Moving, Is.True);
            bus.Request(0);                    // …puis un autre joueur attend à 0 : il ira après
            TickFor(bus, bus.Duration(2, 3) + 1.0);
            Assert.That(bus.IsAt(3), Is.True, "arrivé à 3 : garé le temps du quai (on peut y monter)");
            TickFor(bus, ShuttleBus.DwellS + bus.Duration(3, 0) + 2.0);
            Assert.That(bus.IsAt(0), Is.True, "puis reparti, garé à 0 à la fin");
        }

        [Test]
        public void ParkForcesTheStopAndCancelsTheTrip()
        {
            var bus = Bus(0);
            bus.Park(2);
            bus.Request(0);
            bus.Park(0);                       // Entrée : arriver tout de suite
            Assert.That(bus.IsAt(0), Is.True);
            Assert.That(bus.Moving, Is.False);
        }

        [Test]
        public void EtaFromAParkedBusIsTheTripDuration()
        {
            var bus = Bus(0);
            Assert.That(bus.EtaS(2), Is.EqualTo(bus.Duration(0, 2)).Within(1e-6));
            Assert.That(bus.Duration(0, 2), Is.GreaterThan(bus.Duration(0, 1)), "plus loin, plus long");
        }

        [Test]
        public void V33ParkedBusStopsBeforeTheQuayNotOnIt()
        {
            var bus = Bus(0);
            bus.Park(2);
            var park = bus.ParkPos(2);
            Assert.That(Vector2.Distance(new Vector2(park.X, park.Z), new Vector2(Stops[2].X, Stops[2].Z)),
                        Is.EqualTo(ShuttleBus.ParkBackM).Within(0.01f), "garé 4,5 m avant le quai : le joueur n'est pas sous la caisse");
            Assert.That(bus.State().Pos.X, Is.EqualTo(park.X).Within(1e-3f), "l'état du minibus garé est sa place de stationnement");
            Assert.That(bus.State().Stop, Is.EqualTo(2));
            Assert.That(bus.IsAt(2), Is.True, "toujours garé à l'arrêt 2");
        }

        [Test]
        public void V33DoorIsAheadOfTheParkedBusOnTheSideOfArrival()
        {
            var bus = Bus(0);
            bus.Park(2);                       // dernier arrivage : depuis l'arrêt 3 (à l'est), cap vers l'ouest
            var head = bus.ParkHead(2);
            Assert.That(head.X, Is.EqualTo(-1f).Within(1e-3f), "cap vers l'ouest : l'avant est côté quai");
            var park = bus.ParkPos(2);         // centre de la caisse : 4,5 m à l'est du quai
            Assert.That(park.X, Is.EqualTo(2000f + ShuttleBus.ParkBackM).Within(0.01f));
            var door = bus.DoorPos(2);         // 3,2 m devant le centre, vers le quai
            Assert.That(door.X, Is.EqualTo(park.X - ShuttleBus.DoorAheadM).Within(0.01f), "la porte avant est devant la caisse");
            Assert.That(Vector2.Distance(new Vector2(door.X, door.Z), new Vector2(Stops[2].X, Stops[2].Z)), Is.LessThan(ShuttleBus.ParkBackM),
                        "le point de montée est entre la caisse et le quai");
        }

        [Test]
        public void V33RideStartsAndEndsAtTheParkingPlaces()
        {
            var bus = Bus(0);
            var start = bus.ParkPos(0);
            var path = bus.Ride(0, 2);
            Assert.That(path[0].X, Is.EqualTo(start.X).Within(1e-3f), "le trajet part de la place de stationnement");
            var end = path[path.Count - 1];
            Assert.That(end.X, Is.LessThan(Stops[2].X), "il finit devant le quai (le joueur descend à la porte)");
            Assert.That(bus.ParkPos(2).X, Is.EqualTo(end.X).Within(1e-3f), "le minibus est garé là où le trajet finit");
            Assert.That(bus.Duration(0, 2), Is.GreaterThan(0.0));
        }

        [Test]
        public void V33ApproachLegEndsAtTheParkingPlace()
        {
            var bus = Bus(0);
            bus.Park(2);
            bus.Request(0);
            double eta = bus.EtaS(0);
            TickFor(bus, eta + 1.0);
            Assert.That(bus.IsAt(0), Is.True);
            Assert.That(bus.State().Pos.X, Is.EqualTo(bus.ParkPos(0).X).Within(1e-3f), "arrivé à sa place devant le quai 0");
            Assert.That(bus.ParkPos(0).X, Is.GreaterThan(Stops[0].X), "devant le quai 0, du côté d'où il vient");
        }

        [Test]
        public void V33ShortRouteKeepsTheStopItself()
        {
            var tight = new Vector3[] { new Vector3(0, 0, 0), new Vector3(2, 0, 0) };
            var bus = new ShuttleBus(tight, 0, (a, b) => new List<Vector3> { tight[a], tight[b] }, (x, z) => 0f);
            var p = bus.ParkPos(1);
            Assert.That(p.X, Is.EqualTo(2f).Within(1e-3f), "un tracé plus court que 4,5 m : le minibus reste au quai");
        }

        [Test]
        public void RealRegionTripsAreRoutableAndTimed()
        {
            var region = TestData.Region;
            var npcs = new Npcs(region);
            var hamlets = new Hamlets(region, npcs);
            var trails = new TrailNetwork(region);
            var cable = new CableCar(region);
            var shuttle = new Shuttle(region, trails, hamlets);
            var layout = new WorldLayout(region, trails, npcs, hamlets, cable, shuttle);
            trails.AddHamlets(hamlets, layout.FountainItems);

            var list = shuttle.StopList;
            var pos = new Vector3[list.Count];
            for (int i = 0; i < list.Count; i++) pos[i] = list[i].Pos;
            var bus = new ShuttleBus(pos, 0, (a, b) => shuttle.Route(list[a].Id, list[b].Id), (x, z) => region.Hf.HeightAt(x, z));
            for (int k = 1; k < list.Count; k++)
            {
                double d = bus.Duration(0, k);
                Assert.That(d, Is.GreaterThan(0.0), list[k].Id + " : trajet depuis Saint-Aile");
                TestContext.Out.WriteLine($"[v29] navette depuis Saint-Aile → {list[k].Id} : {d / 60:0.0} min à 50 km/h");
            }
            var st = bus.State();
            Assert.That(st.Stop, Is.EqualTo(0), "garé à Saint-Aile au départ");
        }
    }
}
