using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using ChMickair.Sim;

// v24 : le vélo posé (descendre et le laisser sur place, le monter à moins de 3 m, le faire venir ailleurs, un seul vélo),
// pentes (poussée au-delà de 25 %, vitesse décroissante avec la pente), Maj (pédaler fort : 28 km/h, énergie) et sauvegarde.
namespace ChMickair.Sim.Tests
{
    [Category("V24")]
    public class V24Tests
    {
        const float Dt = WorldTestData.Dt;

        // ---------------------------------------------------------------- pentes et vitesse

        [TestCase(0.20f, false)]
        [TestCase(0.25f, false)]   // le seuil lui-même : on roule encore
        [TestCase(0.26f, true)]
        [TestCase(0.40f, true)]
        public void BikeIsPushedOnlyBeyondTwentyFivePercent(float s, bool pushed)
        {
            Assert.That(Bicycle.MustPush(s), Is.EqualTo(pushed), $"pente {s:0.00} : poussé {pushed}");
        }

        [Test]
        public void RidingSpeedIsEighteenKmhOnTheFlatAndFallsUphill()
        {
            Assert.That(Bicycle.RidingSpeed(0f, true), Is.EqualTo(5f).Within(1e-4f), "plat sur sentier : 18 km/h");
            float prev = Bicycle.RidingSpeed(0f, true);
            foreach (float s in new[] { 0.05f, 0.10f, 0.15f, 0.20f, 0.25f })
            {
                float v = Bicycle.RidingSpeed(s, true);
                Assert.That(v, Is.LessThan(prev), $"pente {s:0.00} : plus lent que la pente précédente");
                prev = v;
            }
            Assert.That(Bicycle.RidingSpeed(0.25f, true), Is.GreaterThan(0f), "à 25 % on roule encore");
        }

        [Test]
        public void PedalingHardIsTwentyEightKmhOnTheFlat()
        {
            Assert.That(Bicycle.RidingSpeed(0f, true, true) * 3.6f, Is.EqualTo(28f).Within(0.01f), "Maj : 28 km/h sur le plat");
            Assert.That(Bicycle.RidingSpeed(0f, true, false), Is.EqualTo(Bicycle.RidingSpeed(0f, true)), "sans Maj : inchangé");
            float prev = Bicycle.RidingSpeed(0f, true, true);
            foreach (float s in new[] { 0.05f, 0.10f, 0.15f, 0.20f, 0.25f })
            {
                float v = Bicycle.RidingSpeed(s, true, true);
                Assert.That(v, Is.LessThan(prev), $"Maj, pente {s:0.00} : décroissant avec la pente");
                prev = v;
            }
        }

        static Walker Rider(Vector2 pos, float heading, bool run)
        {
            var w = new Walker(TestData.Region, WorldTestData.Trails) { Riding = true, FatigueEnabled = true };
            w.Teleport(pos, heading);
            w.InputDir = new Vector2(MathF.Sin(heading), -MathF.Cos(heading));
            w.InputRun = run;
            return w;
        }

        [Test]
        public void PedalingHardRaisesTheSpeedByTwentyEightEighteenthsAndCostsMoreEnergy()
        {
            var p = TestData.Region.Poi("saint_aile");
            var pos = new Vector2(p.X, p.Z);
            int checkedDirections = 0;
            for (int k = 0; k < 8; k++)
            {
                float heading = k * MathF.PI / 4f;
                var walk = Rider(pos, heading, run: false);
                var pedal = Rider(pos, heading, run: true);
                walk.Step(Dt);
                pedal.Step(Dt);
                if (walk.Pushing || walk.Blocked != WalkBlock.None || pedal.Blocked != WalkBlock.None) continue;
                if (walk.Speed <= 0f || pedal.Speed <= 0f) continue;
                Assert.That(pedal.Speed / walk.Speed, Is.EqualTo(28f / 18f).Within(1e-3f), $"cap {k}: Maj = × 28/18");
                Assert.That(1.0 - pedal.Energy, Is.GreaterThan(1.0 - walk.Energy), $"cap {k}: pédaler fort use plus d'énergie");
                checkedDirections++;
            }
            Assert.That(checkedDirections, Is.GreaterThan(0), "au moins une direction praticable pour le test");
        }

        // ---------------------------------------------------------------- le vélo posé

        [Test]
        public void ThereIsNoBikeUntilTheSecretCodeBringsOne()
        {
            var bike = new BikeParking();
            Assert.That(bike.Exists, Is.False, "au départ : pas de vélo dans le monde");
            Assert.That(BikeParking.Decide(false, MountBlock.None, bike.Exists, bike.InReach(Vector2.Zero)), Is.EqualTo(BikeAction.None),
                "sans vélo, K ne fait rien (v25 : le vélo ne vient que par le code secret)");
            Assert.That(BikeParking.PromptKey(false, bike.Exists, bike.InReach(Vector2.Zero)), Is.EqualTo(""), "pas d'invite sans vélo");
        }

        [Test]
        public void ParkedBikeIsMountedWithinThreeMetresAndNotFetchedFurtherAway()
        {
            var bike = new BikeParking();
            var spot = new Vector2(100f, 50f);
            bike.Park(spot, 0.3f);
            var near = spot + new Vector2(2.9f, 0f);
            var far = spot + new Vector2(3.1f, 0f);
            Assert.That(bike.InReach(near), Is.True, "à 2,9 m : on peut monter");
            Assert.That(bike.InReach(far), Is.False, "à 3,1 m : hors de portée");
            Assert.That(BikeParking.Decide(false, MountBlock.None, bike.Exists, bike.InReach(near)), Is.EqualTo(BikeAction.Mount));
            Assert.That(BikeParking.PromptKey(false, bike.Exists, bike.InReach(near)), Is.EqualTo("BIKE_PROMPT_MOUNT"));
            Assert.That(BikeParking.Decide(false, MountBlock.None, bike.Exists, bike.InReach(far)), Is.EqualTo(BikeAction.Far),
                "loin du vélo posé, K ne le fait pas venir (v25) : un message dit où il est");
            Assert.That(BikeParking.PromptKey(false, bike.Exists, bike.InReach(far)), Is.EqualTo(""), "loin : pas d'invite K");
        }

        [Test]
        public void RidingKDismountsAndTheBikeStaysWhereItWas()
        {
            var bike = new BikeParking();
            var here = new Vector2(10f, -4f);
            Assert.That(BikeParking.Decide(true, MountBlock.None, true, true), Is.EqualTo(BikeAction.Dismount));
            Assert.That(BikeParking.Decide(true, MountBlock.InVehicle, true, true), Is.EqualTo(BikeAction.Dismount), "descendre est toujours permis");
            Assert.That(BikeParking.PromptKey(true, true, true), Is.EqualTo("BIKE_PROMPT_DISMOUNT"));
            // Le randonneur descend : le vélo est posé là, il reste à portée tant qu'on n'a pas marché plus de 3 m.
            bike.Park(here, 1.0f);
            Assert.That(bike.Pos, Is.EqualTo(here));
            Assert.That(bike.InReach(here + new Vector2(0f, 2f)), Is.True, "encore à portée : K remonte");
            Assert.That(bike.InReach(here + new Vector2(0f, 5f)), Is.False, "parti à 5 m : K le fera venir");
        }

        [Test]
        public void ThereIsOnlyOneBike()
        {
            var bike = new BikeParking();
            var old = new Vector2(10f, 10f);
            bike.Park(old, 0f);
            var player = new Vector2(500f, -200f);
            var spot = BikeParking.SummonSpot(player, 0.5f, _ => true);
            bike.Park(spot, 0.5f);
            Assert.That(bike.Pos, Is.EqualTo(spot), "le vélo est à côté du randonneur");
            Assert.That(bike.InReach(old), Is.False, "l'ancien vélo a disparu : un seul vélo dans le monde");
            Assert.That(Vector2.Distance(spot, player), Is.EqualTo(BikeParking.SummonSideM).Within(1e-3f), "à 1 m du randonneur");
        }

        [Test]
        public void SummonSpotTriesTheSidesThenStaysPut()
        {
            var p = new Vector2(0f, 0f);
            var left = BikeParking.SummonSpot(p, 0f, q => q.X < -0.5f);
            Assert.That(left.X, Is.LessThan(-0.5f), "un côté libre est pris");
            Assert.That(Vector2.Distance(left, p), Is.EqualTo(BikeParking.SummonSideM).Within(1e-3f));
            Assert.That(BikeParking.SummonSpot(p, 0f, _ => false), Is.EqualTo(p), "aucun point libre : le vélo reste au randonneur");
        }

        [TestCase(MountBlock.InVehicle, "BIKE_NOT_IN_VEHICLE")]
        [TestCase(MountBlock.OnDeck, "BIKE_NOT_ON_DECK")]
        [TestCase(MountBlock.Flying, "BIKE_NOT_FLYING")]
        public void BikeIsRefusedInShuttleOnCableCarAndInFlight(MountBlock block, string key)
        {
            var bike = new BikeParking();
            bike.Park(Vector2.Zero, 0f);
            Assert.That(BikeParking.Decide(false, block, true, true), Is.EqualTo(BikeAction.Refused));
            Assert.That(BikeParking.Decide(false, block, false, false), Is.EqualTo(BikeAction.Refused), "même sans vélo posé, le motif reste");
            Assert.That(Bicycle.MountBlockKey(block), Is.EqualTo(key));
        }

        [Test]
        public void LockedBikeDoesNothing()
        {
            Assert.That(BikeParking.Decide(false, MountBlock.Locked, false, false), Is.EqualTo(BikeAction.None));
        }

        // ---------------------------------------------------------------- sauvegarde

        [Test]
        public void ParkedBikeIsSavedAndRestoredInTheSameRegion()
        {
            var flags = new Dictionary<string, object>();
            var bike = new BikeParking();
            BikeRecord.Write(flags, bike, "vallee_mickair");
            Assert.That(flags.ContainsKey(BikeRecord.FlagKey), Is.False, "pas de vélo : pas de drapeau");

            bike.Park(new Vector2(-1234.5f, 678.25f), 2.1f);
            BikeRecord.Write(flags, bike, "vallee_mickair");
            var back = new BikeParking();
            Assert.That(BikeRecord.Read(flags, "vallee_mickair", back), Is.True, "relu dans la même région");
            Assert.That(back.Exists, Is.True);
            Assert.That(back.Pos, Is.EqualTo(bike.Pos));
            Assert.That(back.Heading, Is.EqualTo(bike.Heading));

            Assert.That(BikeRecord.Read(flags, "autre_region", new BikeParking()), Is.False, "autre région : pas de vélo");
            flags[BikeRecord.FlagKey] = "illisible";
            Assert.That(BikeRecord.Read(flags, "vallee_mickair", new BikeParking()), Is.False, "drapeau illisible : pas de vélo");
            flags[BikeRecord.FlagKey] = new Dictionary<string, object> { { "x", double.NaN }, { "z", 1.0 }, { "region", "vallee_mickair" } };
            Assert.That(BikeRecord.Read(flags, "vallee_mickair", new BikeParking()), Is.False, "position non finie : pas de vélo");
        }

        [Test]
        public void ParkedBikeSurvivesTheSaveFile()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "chmickair_test_bike_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var inv = new Inventory();
                var bike = new BikeParking();
                bike.Park(new Vector2(321.5f, -77.25f), 4.0f);
                BikeRecord.Write(inv.Flags, bike, "vallee_mickair");
                inv.Save(path);

                var inv2 = new Inventory();
                Assert.That(inv2.LoadSaved(path), Is.True);
                var back = new BikeParking();
                Assert.That(BikeRecord.Read(inv2.Flags, "vallee_mickair", back), Is.True, "relu depuis le fichier JSON");
                Assert.That(back.Pos, Is.EqualTo(bike.Pos));
                Assert.That(back.Heading, Is.EqualTo(bike.Heading).Within(1e-6f));
            }
            finally
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }
    }
}
