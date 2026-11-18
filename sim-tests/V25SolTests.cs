using System.Numerics;
using NUnit.Framework;
using ChMickair.Sim;

// v25 « au sol », point 4 (règle du client) : K ne sert qu'à monter ou descendre, à moins de 3 m du vélo posé. Loin du vélo,
// K ne fait rien (un message dit où le vélo est resté). Le vélo n'arrive à côté du pilote que par le code secret « bicicleta »
// (Réglages), qui remplace l'ancien : un seul vélo. Sans vélo jamais débloqué, K ne fait rien.
namespace ChMickair.Sim.Tests
{
    [Category("V25")]
    public class V25SolTests
    {
        [TestCase(0f)]
        [TestCase(2.9f)]
        public void KMountsOnlyWithinReach(float distanceM)
        {
            var bike = new BikeParking();
            bike.Park(Vector2.Zero, 0.3f);
            var pilot = new Vector2(distanceM, 0f);
            Assert.That(BikeParking.Decide(false, MountBlock.None, bike.Exists, bike.InReach(pilot)), Is.EqualTo(BikeAction.Mount));
            Assert.That(BikeParking.PromptKey(false, bike.Exists, bike.InReach(pilot)), Is.EqualTo("BIKE_PROMPT_MOUNT"));
        }

        [TestCase(3.1f)]
        [TestCase(50f)]
        [TestCase(60f)]
        [TestCase(2000f)]
        public void FarFromTheBikeKDoesNothingAndShowsNoPrompt(float distanceM)
        {
            var bike = new BikeParking();
            bike.Park(Vector2.Zero, 0.3f);
            var pilot = new Vector2(distanceM, 0f);
            Assert.That(BikeParking.Decide(false, MountBlock.None, bike.Exists, bike.InReach(pilot)), Is.EqualTo(BikeAction.Far));
            Assert.That(BikeParking.PromptKey(false, bike.Exists, bike.InReach(pilot)), Is.EqualTo(""));
            // Le vélo n'a pas bougé : K loin ne le fait pas venir.
            Assert.That(bike.Pos, Is.EqualTo(Vector2.Zero));
        }

        [Test]
        public void WithoutABikeKDoesNothing()
        {
            var bike = new BikeParking();
            Assert.That(BikeParking.Decide(false, MountBlock.None, bike.Exists, bike.InReach(Vector2.Zero)), Is.EqualTo(BikeAction.None));
            Assert.That(BikeParking.PromptKey(false, bike.Exists, bike.InReach(Vector2.Zero)), Is.EqualTo(""));
        }

        [Test]
        public void TheSecretCodeReplacesTheBikeNextToThePilot()
        {
            // Code : le vélo neuf apparaît à 1 m du pilote, loin de l'ancien ; un seul vélo reste (Park remplace la position).
            var bike = new BikeParking();
            bike.Park(new Vector2(0f, 0f), 0f);
            var pilot = new Vector2(5000f, 3000f);
            Assert.That(BikeParking.Decide(false, MountBlock.None, bike.Exists, bike.InReach(pilot)), Is.EqualTo(BikeAction.Far));
            var spot = BikeParking.SummonSpot(pilot, 0f, _ => true);
            bike.Park(spot, 0f);
            Assert.That(Vector2.Distance(bike.Pos, pilot), Is.EqualTo(BikeParking.SummonSideM).Within(1e-3f));
            Assert.That(bike.InReach(pilot), Is.True, "le vélo neuf est à portée : K suivant le monte");
            Assert.That(Vector2.Distance(bike.Pos, Vector2.Zero), Is.GreaterThan(1000f), "l'ancien vélo a disparu");
        }

        [Test]
        public void AWalkAlongARouteIsNotAVehicleTrip()
        {
            // Itinéraire suivi à pied (carte) : pas un trajet (TravelRules) ; K loin du vélo ne fait rien, sans refus.
            bool trip = TravelRules.Travelling(false, false, false);
            Assert.That(trip, Is.False);
            Assert.That(Bicycle.CheckMount(true, trip, false, false), Is.EqualTo(MountBlock.None));
            Assert.That(BikeParking.Decide(false, MountBlock.None, true, false), Is.EqualTo(BikeAction.Far));
        }

        [Test]
        public void VehiclesAndFlightStillRefuseWithAReason()
        {
            bool shuttle = TravelRules.Travelling(true, false, false);
            var block = Bicycle.CheckMount(true, shuttle, false, false);
            Assert.That(block, Is.EqualTo(MountBlock.InVehicle));
            Assert.That(BikeParking.Decide(false, block, true, false), Is.EqualTo(BikeAction.Refused));
            Assert.That(Bicycle.MountBlockKey(block), Is.EqualTo("BIKE_NOT_IN_VEHICLE"));

            Assert.That(Bicycle.CheckMount(true, false, true, false), Is.EqualTo(MountBlock.OnDeck));
            var flying = Bicycle.CheckMount(true, false, false, true);
            Assert.That(flying, Is.EqualTo(MountBlock.Flying));
            Assert.That(Bicycle.MountBlockKey(flying), Is.EqualTo("BIKE_NOT_FLYING"));
            Assert.That(Bicycle.CheckMount(false, false, false, false), Is.EqualTo(MountBlock.Locked));
        }

        [Test]
        public void RidingDownAlwaysWorks()
        {
            Assert.That(BikeParking.Decide(true, MountBlock.InVehicle, true, true), Is.EqualTo(BikeAction.Dismount));
        }
    }
}
