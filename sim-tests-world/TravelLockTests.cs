using System.Collections.Generic;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// Verrou de trajet (v20, bloquant 1 des tests v19) : pendant une navette, une cabine ou une attente à quai, la
// téléportation est refusée ; une téléportation remet le marcheur et son véhicule à l'arrêt. Entrée au téléphérique
// pose le randonneur au quai d'arrivée. A n'arrive plus tout de suite (Y maintenu 1 s, libellé manette).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class TravelLockTests
    {
        static RegionData Region => TestData.Region;
        const float Dt = 1f / 120f;

        [Test]
        public void EveryTripRefusesTeleportation()
        {
            Assert.IsFalse(TravelRules.TeleportAllowed(shuttling: true, cableBusy: false, cableWaiting: false), "navette en route");
            Assert.IsFalse(TravelRules.TeleportAllowed(shuttling: false, cableBusy: true, cableWaiting: false), "cabine embarquée ou en approche");
            Assert.IsFalse(TravelRules.TeleportAllowed(shuttling: false, cableBusy: false, cableWaiting: true), "attente à quai");
            Assert.IsTrue(TravelRules.TeleportAllowed(shuttling: false, cableBusy: false, cableWaiting: false), "à pied : permis");
        }

        [Test]
        public void TeleportLeavesNoVehicleOrRouteBehind()
        {
            var w = new Walker(Region, WorldTestData.Trails) { FatigueEnabled = false };
            w.VehicleSpeed = 12f;
            w.FollowRoute(new List<Vector3> { new Vector3(10f, 0f, 10f), new Vector3(200f, 0f, 10f) }, "shuttle:test");
            Assert.IsTrue(w.IsFollowing);
            w.Teleport(new Vector2(0f, 0f));
            Assert.IsFalse(w.IsFollowing, "la téléportation arrête l'itinéraire");
            Assert.AreEqual(0f, w.VehicleSpeed, "et le véhicule : plus de vitesse de navette");
            Assert.AreEqual(0f, w.Speed, "le véhicule repartira de l'arrêt");
        }

        [Test]
        public void SkipRideLandsAtTheArrivalStationGoingUp()
        {
            var cc = new CableCar(Region);
            cc.Board(true);
            cc.SkipWait();
            cc.SkipRide();
            Assert.AreEqual(CablePhase.Idle, cc.Phase);
            Assert.That(Vector3.Distance(cc.ArrivalPoint(), cc.BoardPoint(false)), Is.LessThan(0.01f), "posé au quai d'arrivée (le haut)");
            Assert.That(Vector3.Distance(cc.ArrivalPoint(), cc.BoardPoint(true)), Is.GreaterThan(50f), "et non au quai de départ");
        }

        [Test]
        public void SkipRideLandsAtTheArrivalStationGoingDown()
        {
            var cc = new CableCar(Region);
            cc.Board(false);
            cc.SkipWait();
            cc.SkipRide();
            Assert.That(Vector3.Distance(cc.ArrivalPoint(), cc.BoardPoint(true)), Is.LessThan(0.01f), "descente : posé au quai du bas");
        }

        [Test]
        public void SkipAfterAWaitingBoardingReachesTheArrivalStation()
        {
            var cc = new CableCar(Region);
            cc.Board(true);
            Assert.AreEqual(CablePhase.Waiting, cc.Phase);
            double t = cc.SkipWait() + cc.SkipRide();
            Assert.Greater(t, 0.0, "le trajet compte du temps");
            Assert.That(Vector3.Distance(cc.ArrivalPoint(), cc.BoardPoint(false)), Is.LessThan(0.01f));
        }

        [Test]
        public void ArriveNowIsHeldOnTheYButtonNotA()
        {
            Assert.AreEqual("Y maintenu 1 s", ControlLabels.Resolve("{c:skip|Entrée}", true, "fr", c => c.ToString()), "arriver tout de suite : Y maintenu");
            Assert.AreEqual("hold Y 1 s", ControlLabels.Resolve("{c:skip|Enter}", true, "en", c => c.ToString()), "arrive now: hold Y");
            Assert.AreEqual("A", ControlLabels.Resolve("{c:run|Maj}", true, "fr", c => c.ToString()), "courir : A");
            Assert.AreEqual("A", ControlLabels.Resolve("{c:accept|Entrée}", true, "fr", c => c.ToString()), "valider : A");
            Assert.AreEqual("Entrée", ControlLabels.Resolve("{c:skip|Entrée}", false, "fr", c => c.ToString()), "clavier : Entrée");
        }
    }
}
