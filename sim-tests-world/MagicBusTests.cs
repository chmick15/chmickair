using System;
using System.Collections.Generic;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// v30 : bus magique (code « bus_magique ») : conduite sur terrain plat et en pente, collision, virage, règles de K,
// apparition à côté du joueur, sauvegarde et code secret (répétable, il remplace l'ancien bus).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class MagicBusTests
    {
        const float Dt = 0.05f;

        static float Flat(float x, float z) => 0f;

        static void Run(MagicBus bus, double seconds, float throttle, float steer, bool road,
                        Func<float, float, float> height = null, Func<Vector2, Vector2, Vector2> move = null)
        {
            var h = height ?? new Func<float, float, float>(Flat);
            for (double t = 0; t < seconds; t += Dt)
                bus.Drive(Dt, throttle, steer, road, h, move);
        }

        static MagicBus Driving(Vector2 at, float heading = 0f)
        {
            var bus = new MagicBus();
            bus.Summon(at, heading);
            Assert.That(bus.Board(), Is.True);
            return bus;
        }

        [Test]
        public void V33RevertGivesBackThePreviousPoseAtRest()
        {
            var bus = Driving(new Vector2(0f, 0f), 0f);
            Run(bus, 2.0, 1f, 0f, true);
            Assert.That(bus.Speed, Is.GreaterThan(3f), "en marche");
            var before = new Vector2(0.5f, 0.2f);
            bus.Revert(before, 0.3f);
            Assert.That(bus.Pos.X, Is.EqualTo(before.X).Within(1e-6f));
            Assert.That(bus.Heading, Is.EqualTo(0.3f).Within(1e-6f));
            Assert.That(bus.Speed, Is.EqualTo(0f), "arrêté contre l'obstacle");
            Assert.That(bus.Hit, Is.True);
            Assert.That(bus.Driven, Is.True, "le joueur reste au volant");
        }

        [Test]
        public void BoardAndLeaveNeedAnExistingBusAndAStop()
        {
            var bus = new MagicBus();
            Assert.That(bus.Board(), Is.False, "pas de bus : rien à monter");
            bus.Summon(Vector2.Zero, 0f);
            Assert.That(bus.Leave(), Is.False, "pas au volant : rien à quitter");
            Assert.That(bus.Board(), Is.True);
            Assert.That(bus.Board(), Is.False, "déjà au volant");
            Run(bus, 3.0, 1f, 0f, true);
            Assert.That(bus.Leave(), Is.False, "le bus roule : on ne descend pas");
            bus.Stop();
            Assert.That(bus.Driven, Is.False, "descente forcée (téléportation) : le bus reste là");
            Assert.That(bus.Exists, Is.True);
        }

        [Test]
        public void LeaveWorksOnceStopped()
        {
            var bus = Driving(Vector2.Zero);
            Assert.That(bus.Leave(), Is.True, "arrêté : on descend");
            Assert.That(bus.Driven, Is.False);
            Assert.That(bus.Pos, Is.EqualTo(Vector2.Zero), "le bus reste à sa place");
        }

        [Test]
        public void AcceleratesOnRoadUpToCruiseOnly()
        {
            var bus = Driving(Vector2.Zero);
            Run(bus, 60.0, 1f, 0f, true);
            Assert.That(bus.SignedSpeed, Is.LessThanOrEqualTo(MagicBus.Cruise + 1e-3f), "pas plus vite que la croisière sur route");
            Assert.That(bus.SignedSpeed, Is.GreaterThan(MagicBus.Cruise * 0.95f), "atteint la croisière sur le plat");
        }

        [Test]
        public void OffRoadIsSlowerThanOnRoad()
        {
            var bus = Driving(Vector2.Zero);
            Run(bus, 60.0, 1f, 0f, false);
            float cap = MagicBus.Cruise * MagicBus.OffRoadFactor;
            Assert.That(bus.SignedSpeed, Is.LessThanOrEqualTo(cap + 1e-3f), "hors chemin : au plus ≈ 48 km/h");
            Assert.That(bus.SignedSpeed, Is.GreaterThan(cap * 0.9f));
        }

        [Test]
        public void UphillCapsTheSpeed()
        {
            // Pente de 25 % dans le sens de la marche (le cap nord : le relief monte vers le nord, −z).
            float Uphill(float x, float z) => -0.25f * z;
            var bus = Driving(Vector2.Zero, 0f);
            Run(bus, 60.0, 1f, 0f, true, Uphill);
            float cap = MagicBus.Cruise * ShuttleProfile.SlopeFactor(0.25f);   // 0,6 × croisière
            Assert.That(bus.SignedSpeed, Is.LessThanOrEqualTo(cap + 1e-3f), "la montée ne dépasse jamais le plafond de pente");
            var flat = Driving(Vector2.Zero, 0f);
            Run(flat, 60.0, 1f, 0f, true);
            Assert.That(bus.SignedSpeed, Is.LessThan(flat.SignedSpeed * 0.7f), "la montée ralentit nettement le bus");
        }

        [Test]
        public void BrakingSlowsGentlyAndDoesNotFlipAtOnce()
        {
            var bus = Driving(Vector2.Zero);
            Run(bus, 30.0, 1f, 0f, true);
            float v0 = bus.SignedSpeed;
            Run(bus, 1.0, -1f, 0f, true);
            Assert.That(bus.SignedSpeed, Is.EqualTo(v0 - MagicBus.MaxBrake * 1.0f).Within(0.3f), "freinage à fond");
            Assert.That(bus.SignedSpeed, Is.GreaterThanOrEqualTo(0f), "le frein ne fait pas reculer d'un coup");
        }

        [Test]
        public void SteerRightTurnsClockwiseAndLeftBack()
        {
            var bus = Driving(Vector2.Zero, 0f);
            Run(bus, 2.0, 1f, 0f, true);
            float h0 = bus.Heading;
            Run(bus, 1.0, 0f, 1f, true);
            Assert.That(bus.Heading, Is.GreaterThan(h0), "à droite : le cap augmente (vers l'est)");
            float h1 = bus.Heading;
            Run(bus, 1.0, 0f, -1f, true);
            Assert.That(bus.Heading, Is.LessThan(h1), "à gauche : le cap diminue");
        }

        [Test]
        public void ReverseSteeringIsMirrored()
        {
            var bus = Driving(Vector2.Zero, 0f);
            Run(bus, 1.0, -1f, 0f, true);   // marche arrière
            Assert.That(bus.SignedSpeed, Is.LessThan(0f), "recule");
            float h0 = bus.Heading;
            Run(bus, 1.0, -1f, 1f, true);   // recule en tournant la roue à droite : l'avant part à gauche
            Assert.That(bus.Heading, Is.LessThan(h0), "en marche arrière, la roue à droite fait tourner l'avant à gauche");
        }

        [Test]
        public void TurnRateIsLimitedAtSpeed()
        {
            var bus = Driving(Vector2.Zero, 0f);
            Run(bus, 60.0, 1f, 0f, true);
            float v = bus.Speed;
            float h0 = bus.Heading;
            bus.Drive(0.01f, 0f, 1f, true, Flat, null);
            float omega = Math.Abs(bus.Heading - h0) / 0.01f;
            Assert.That(omega, Is.LessThanOrEqualTo(MagicBus.MaxLateral / v * 1.02f), "à allure de route, le virage reste large");
        }

        [Test]
        public void ObstacleStopsTheBus()
        {
            // Mur à x = 10 : le bus, cap est, s'arrête contre lui.
            Vector2 Wall(Vector2 from, Vector2 to) => to.X > 10f ? new Vector2(10f, to.Y) : to;
            var bus = Driving(Vector2.Zero, MathF.PI / 2f);
            bool sawHit = false;
            for (double t = 0; t < 20.0; t += Dt)
            {
                bus.Drive(Dt, 1f, 0f, true, Flat, Wall);
                if (bus.Hit)
                {
                    sawHit = true;
                    Assert.That(bus.SignedSpeed, Is.EqualTo(0f), "arrêté contre le mur");
                }
                Assert.That(bus.Pos.X, Is.LessThanOrEqualTo(10f + 1e-3f), "pas au-delà du mur");
            }
            Assert.That(sawHit, Is.True, "le bus a touché le mur");
        }

        [Test]
        public void ParkedBusHoldsOnGentleSlopeAndRollsOnSteepOne()
        {
            var gentle = Driving(Vector2.Zero, 0f);
            float gentleGrade(float x, float z) => -0.1f * z;   // 10 % : tient
            Run(gentle, 2.0, 0f, 0f, true, gentleGrade);
            Assert.That(gentle.SignedSpeed, Is.EqualTo(0f), "pente douce : le bus tient à l'arrêt");

            var steep = Driving(Vector2.Zero, 0f);
            float steepGrade(float x, float z) => -0.5f * z;    // 50 % : il recule
            Run(steep, 2.0, 0f, 0f, true, steepGrade);
            Assert.That(steep.SignedSpeed, Is.LessThan(0f), "forte pente : le bus recule");
        }

        [Test]
        public void SummonSpotIsBesideThePlayerOnFreeGround()
        {
            var p = new Vector2(100f, 50f);
            var spot = MagicBus.SummonSpot(p, 0f, q => true);
            Assert.That(Vector2.Distance(spot, p), Is.EqualTo(MagicBus.SpotDistM).Within(1e-3f));
            Assert.That(spot.X, Is.GreaterThan(p.X), "à droite du joueur (cap nord)");

            var blocked = MagicBus.SummonSpot(p, 0f, q => q.X > p.X + 0.5f ? false : true);
            Assert.That(blocked.X, Is.LessThan(p.X), "à droite gênée : le bus passe à gauche");
        }

        [Test]
        public void RulesOfK()
        {
            Assert.That(MagicBusRules.Decide(true, true, true, true, false), Is.EqualTo(MagicBusAction.Leave));
            Assert.That(MagicBusRules.Decide(true, true, true, false, false), Is.EqualTo(MagicBusAction.Stopping));
            Assert.That(MagicBusRules.Decide(false, false, false, true, false), Is.EqualTo(MagicBusAction.None));
            Assert.That(MagicBusRules.Decide(true, false, false, true, false), Is.EqualTo(MagicBusAction.Far));
            Assert.That(MagicBusRules.Decide(true, false, true, true, true), Is.EqualTo(MagicBusAction.None), "le vélo reçoit K");
            Assert.That(MagicBusRules.Decide(true, false, true, true, false), Is.EqualTo(MagicBusAction.Board));
            Assert.That(MagicBusRules.BlocksTakeoff(true), Is.True, "pas de décollage dans le bus");
            Assert.That(MagicBusRules.BlocksTakeoff(false), Is.False);
        }

        [Test]
        public void SummoningAgainReplacesTheBus()
        {
            var bus = new MagicBus();
            bus.Summon(new Vector2(1f, 1f), 0f);
            bus.Summon(new Vector2(200f, -40f), 1f);
            Assert.That(bus.Pos, Is.EqualTo(new Vector2(200f, -40f)), "un seul bus : le neuf remplace l'ancien");
            Assert.That(bus.Driven, Is.False);
        }

        [Test]
        public void SaveRecordRoundTripsAndChecksTheRegion()
        {
            var flags = new Dictionary<string, object>();
            var bus = new MagicBus();
            bus.Summon(new Vector2(12.5f, -7f), 0.75f);
            MagicBusRecord.Write(flags, bus, "vallee");
            var back = new MagicBus();
            Assert.That(MagicBusRecord.Read(flags, "vallee", back), Is.True);
            Assert.That(back.Exists, Is.True);
            Assert.That(back.Pos.X, Is.EqualTo(12.5f).Within(1e-4f));
            Assert.That(back.Heading, Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(MagicBusRecord.Read(flags, "autre", new MagicBus()), Is.False, "autre région : pas de bus");
            MagicBusRecord.Write(flags, new MagicBus(), "vallee");
            Assert.That(flags.ContainsKey(MagicBusRecord.FlagKey), Is.False, "sans bus, pas de drapeau");
        }

        // v33 (V33-BUS) : vitesses plus vives, turbo (Maj / A) et montée des pentes.

        static void RunTurbo(MagicBus bus, double seconds, float throttle, bool road,
                             Func<float, float, float> height = null, Func<Vector2, Vector2, Vector2> move = null)
        {
            var h = height ?? new Func<float, float, float>(Flat);
            for (double t = 0; t < seconds; t += Dt)
                bus.Drive(Dt, throttle, 0f, road, h, move, true);
        }

        [Test]
        public void V33CruiseIsNearlyReachedInEightSeconds()
        {
            var bus = Driving(Vector2.Zero);
            Run(bus, 3.0, 1f, 0f, true);
            Assert.That(bus.Speed, Is.InRange(MagicBus.Cruise * 0.4f, MagicBus.Cruise * 0.7f), "à 3 s : encore en accélération");
            Run(bus, 5.0, 1f, 0f, true);
            Assert.That(bus.Speed, Is.GreaterThanOrEqualTo(MagicBus.Cruise * 0.9f), "à 8 s : près de la croisière (plausible, pas une lenteur)");
        }

        [Test]
        public void OffRoadCruiseIsAboutFiftyKmh()
        {
            var bus = Driving(Vector2.Zero);
            Run(bus, 60.0, 1f, 0f, false);
            Assert.That(bus.Speed * 3.6f, Is.InRange(44f, 49f), "hors chemin : ≈ 48 km/h");
        }

        [Test]
        public void V33TurboRisesProgressivelyAndNeedsGas()
        {
            var bus = Driving(Vector2.Zero);
            Run(bus, 10.0, 1f, 0f, true);
            Assert.That(bus.Boost, Is.EqualTo(0f), "sans turbo, rien");
            RunTurbo(bus, 0.3, 1f, true);
            Assert.That(bus.Boost, Is.EqualTo(0.2f).Within(0.02f), "le turbo monte en 1,5 s, pas d'un coup");
            Assert.That(bus.Speed, Is.LessThan(MagicBus.Cruise * 1.1f), "pas de saut de vitesse");
            RunTurbo(bus, 1.2, 1f, true);
            Assert.That(bus.Boost, Is.EqualTo(1f).Within(1e-3f), "plein turbo après 1,5 s");

            var idle = Driving(Vector2.Zero);
            RunTurbo(idle, 2.0, 0f, true);
            Assert.That(idle.Boost, Is.EqualTo(0f), "sans gaz, le turbo ne s'engage pas");
        }

        [Test]
        public void TurboReachesAboutOneHundredTwentyKmhOnRoadAndFallsBack()
        {
            var bus = Driving(Vector2.Zero);
            RunTurbo(bus, 40.0, 1f, true);
            Assert.That(bus.Speed * 3.6f, Is.InRange(112f, 121f), "turbo sur route : ≈ 120 km/h");
            Assert.That(bus.Speed, Is.LessThanOrEqualTo(MagicBus.Cruise * (1f + MagicBus.TurboFactor) + 1e-3f));
            Run(bus, 0.3, 1f, 0f, true);
            Assert.That(bus.Boost, Is.EqualTo(0.5f).Within(0.02f), "le turbo retombe en 0,6 s");
            Run(bus, 0.4, 1f, 0f, true);
            Assert.That(bus.Boost, Is.EqualTo(0f), "relâché : plus de turbo");
            Run(bus, 15.0, 1f, 0f, true);
            Assert.That(bus.Speed, Is.InRange(MagicBus.Cruise * 0.97f, MagicBus.Cruise * 1.02f), "revient à la croisière, sans frein");
        }

        [Test]
        public void V33TurboStillStopsAgainstAWall()
        {
            Vector2 Wall(Vector2 from, Vector2 to) => to.X > 10f ? new Vector2(10f, to.Y) : to;
            var bus = Driving(Vector2.Zero, MathF.PI / 2f);
            for (double t = 0; t < 30.0; t += Dt)
            {
                bus.Drive(Dt, 1f, 0f, true, Flat, Wall, true);
                Assert.That(bus.Pos.X, Is.LessThanOrEqualTo(10f + 1e-3f), "turbo : pas au-delà du mur");
            }
            Assert.That(bus.Hit, Is.True, "le turbo ne traverse pas");
        }

        [Test]
        public void V33ClimbsSteepSlopesFromStandstill()
        {
            // Pente de 35 % : le bus monte, à l'allure permise sur la pente (≈ 0,4 × croisière).
            float Up35(float x, float z) => -0.35f * z;
            var bus = Driving(Vector2.Zero, 0f);
            Run(bus, 20.0, 1f, 0f, true, Up35);
            Assert.That(bus.SignedSpeed, Is.GreaterThan(1f), "pente de 35 % : le bus avance");
            Assert.That(-bus.Pos.Y, Is.GreaterThan(20f), "il a gagné plus de 20 m en 20 s");

            // Pente de 45 % : il monte encore, lentement (sa limite est la gravité, sous l'accélération à plein gaz).
            float Up45(float x, float z) => -0.45f * z;
            var steep = Driving(Vector2.Zero, 0f);
            Run(steep, 20.0, 1f, 0f, true, Up45);
            Assert.That(-steep.Pos.Y, Is.GreaterThan(10f), "pente de 45 % : toujours montante");
            Assert.That(steep.Hit, Is.False, "sans obstacle, pas de contact");
        }

        [Test]
        public void V33TurboClimbsTheSameSlopeFasterThanCruise()
        {
            float Up25(float x, float z) => -0.25f * z;
            var cruise = Driving(Vector2.Zero, 0f);
            Run(cruise, 30.0, 1f, 0f, true, Up25);
            var turbo = Driving(Vector2.Zero, 0f);
            RunTurbo(turbo, 30.0, 1f, true, Up25);
            Assert.That(turbo.SignedSpeed, Is.GreaterThan(cruise.SignedSpeed), "le turbo monte plus vite");
            Assert.That(turbo.SignedSpeed, Is.LessThanOrEqualTo(MagicBus.Cruise * (1f + MagicBus.TurboFactor) * ShuttleProfile.SlopeFactor(0.25f) + 1e-3f), "sous le plafond de pente");
        }

        [Test]
        public void SecretCodeSummonsRepeatably()
        {
            var inv = new ChMickair.Sim.Inventory();
            Assert.That(SecretCodes.Redeem(inv, "bus_magique"), Is.EqualTo(SecretCodeResult.Bus));
            Assert.That(SecretCodes.Redeem(inv, "bus_magique"), Is.EqualTo(SecretCodeResult.Bus), "répétable : le nouveau remplace l'ancien");
            Assert.That(SecretCodes.Redeem(inv, "Bus Magique"), Is.EqualTo(SecretCodeResult.Bus), "casse et espace");
            Assert.That(SecretCodes.Redeem(inv, "bus_magiq"), Is.EqualTo(SecretCodeResult.Unknown));
        }
    }
}
