using NUnit.Framework;
using ChMickair.Sim;

// Chantier 10 (FPV) : choix de posture selon l'état du pilote, cadrage, mains = fraction de frein, lissage borné.
namespace ChMickair.Sim.Tests
{
    [Category("FpvPosture")]
    public class PilotPostureTests
    {
        const float Dt = 1f / 120f;
        static readonly Paraglider.PilotPhase Air = Paraglider.PilotPhase.Airborne;

        [Test]
        public void PhaseDrivesPosture()
        {
            Assert.AreEqual(BodyPosture.Lying, PilotPosture.Choose(Paraglider.PilotPhase.Down, false, false, 1f));
            Assert.AreEqual(BodyPosture.Standing, PilotPosture.Choose(Paraglider.PilotPhase.Recovering, false, false, 1f));
            Assert.AreEqual(BodyPosture.Standing, PilotPosture.Choose(Paraglider.PilotPhase.Ready, false, false, 1f));
            Assert.AreEqual(BodyPosture.Seated, PilotPosture.Choose(Air, false, false, 1f));
            Assert.AreEqual(BodyPosture.Approach, PilotPosture.Choose(Air, true, false, 1f));
        }

        [Test]
        public void NeverStandingInTheAir()
        {
            foreach (bool approach in new[] { false, true })
                foreach (bool acro in new[] { false, true })
                    for (float up = -1f; up <= 1f; up += 0.1f)
                        Assert.AreNotEqual(BodyPosture.Standing, PilotPosture.Choose(Air, approach, acro, up));
        }

        [Test]
        public void SupineOnlyDuringFigureOrInverted()
        {
            Assert.AreEqual(BodyPosture.Seated, PilotPosture.Choose(Air, false, false, 0.1f), "pas de figure : assis");
            Assert.AreEqual(BodyPosture.Supine, PilotPosture.Choose(Air, false, true, 0.0f), "figure, dos vers le haut");
            Assert.AreEqual(BodyPosture.Seated, PilotPosture.Choose(Air, false, true, 0.9f), "figure mais tête en haut : assis");
            Assert.AreEqual(BodyPosture.Supine, PilotPosture.Choose(Air, false, false, -0.9f), "tête en bas : dorsal");
            Assert.AreEqual(BodyPosture.Supine, PilotPosture.Choose(Air, true, true, -0.5f), "la figure prime sur l'approche");
        }

        [Test]
        public void SimulationReadingMatchesChoice()
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new System.Numerics.Vector3(0f, 800f, 0f), 0f);
            for (int i = 0; i < 120; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.PilotPhase.Airborne, pg.PilotPhaseNow);
            Assert.AreEqual(BodyPosture.Seated, PilotPosture.Of(pg, 1f));
            Assert.AreEqual(BodyPosture.Supine, PilotPosture.Of(pg, -0.9f));
        }

        [Test]
        public void HandsFollowBrakeFraction()
        {
            Assert.AreEqual(0f, PilotPosture.HandDropM(0f, 80f), 1e-6f);
            Assert.AreEqual(0.40f, PilotPosture.HandDropM(0.5f, 80f), 1e-6f);
            Assert.AreEqual(0.80f, PilotPosture.HandDropM(1f, 80f), 1e-6f);
            Assert.AreEqual(0.80f, PilotPosture.HandDropM(3f, 80f), 1e-6f, "borné à la course totale");
            // Une seule main : l'autre ne bouge pas.
            Assert.Greater(PilotPosture.HandDropM(0.6f, 80f), PilotPosture.HandDropM(0f, 80f));
        }

        [Test]
        public void SimulatedHandsTrackBrakeInput()
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new System.Numerics.Vector3(0f, 800f, 0f), 0f);
            for (int i = 0; i < 240; i++) pg.Step(Dt);
            float rest = pg.PilotState.HandLeftCm;
            pg.SetBrakesCm(0.5f * pg.Spec.BrakeHandTravelCm, 0f);
            for (int i = 0; i < 360; i++) pg.Step(Dt);
            float half = pg.PilotState.HandLeftCm;
            pg.SetBrakesCm(pg.Spec.BrakeHandTravelCm, 0f);
            for (int i = 0; i < 360; i++) pg.Step(Dt);
            float full = pg.PilotState.HandLeftCm;
            Assert.Greater(half, rest + 5f, "frein 50 % : la main descend");
            Assert.Greater(full, half + 5f, "frein 100 % : plus bas encore");
            Assert.AreEqual(rest, pg.PilotState.HandRightCm, 2f, "frein de côté : l'autre main reste en haut");
        }

        [Test]
        public void EyeRigsKeepTheEyeBehindAndAboveCocoon()
        {
            foreach (var p in new[] { BodyPosture.Seated, BodyPosture.Approach, BodyPosture.Supine, BodyPosture.Standing })
            {
                var r = PilotPosture.RigFor(p);
                Assert.Less(r.OffsetZ, 0f, "jamais devant l'œil : " + p);
                Assert.Greater(r.OffsetZ, -0.18f, "vue pilote : la caméra reste aux yeux (avant : 26 cm derrière, on voyait un corps sans tête) : " + p);
                Assert.GreaterOrEqual(r.OffsetY, 0f, "pas sous l'œil : " + p);
            }
            Assert.Greater(PilotPosture.SeatedRig.TiltDownDeg, 0f, "assis : cadre vers le cocon et les mains");
            Assert.Less(PilotPosture.SupineRig.TiltDownDeg, PilotPosture.SeatedRig.TiltDownDeg, "dorsal : cadre relevé vers la voile");
        }

        [Test]
        public void HeadHoldsTheHorizonInFlightButNotInFigures()
        {
            Assert.AreEqual(-14f, PilotPosture.HeadPitchDeg(-20f), 1e-4f, "piqué de 20° : 14° rattrapés");
            Assert.AreEqual(14f, PilotPosture.HeadPitchDeg(20f), 1e-4f);
            Assert.AreEqual(0f, PilotPosture.HeadPitchDeg(80f), 1e-4f, "figure : l'image tourne avec le corps");
            float prev = PilotPosture.HeadPitchDeg(-90f);
            for (float p = -90f; p <= 90f; p += 1f)
            {
                float h = PilotPosture.HeadPitchDeg(p);
                Assert.Less(System.Math.Abs(h - prev), 2f, "pas de saut à " + p);
                prev = h;
            }
        }

        [Test]
        public void BrakeLookIsBoundedAndMonotonic()
        {
            Assert.AreEqual(0f, PilotPosture.BrakeLookDeg(0f, 0f), 1e-6f);
            Assert.AreEqual(PilotPosture.BrakeLookMaxDeg, PilotPosture.BrakeLookDeg(1f, 1f), 1e-6f);
            Assert.AreEqual(PilotPosture.BrakeLookMaxDeg, PilotPosture.BrakeLookDeg(5f, 5f), 1e-6f);
            Assert.Less(PilotPosture.BrakeLookDeg(0.3f, 0f), PilotPosture.BrakeLookDeg(0.6f, 0f));
        }

        [Test]
        public void ApproachIsBoundedAndConverges()
        {
            float v = 8f;
            for (int i = 0; i < 20; i++)
            {
                float n = PilotPosture.Approach(v, -8f, 40f, 0.1f);
                Assert.LessOrEqual(System.Math.Abs(n - v), 40f * 0.1f + 1e-4f, "pas borné");
                v = n;
            }
            Assert.AreEqual(-8f, v, 1e-4f);
            Assert.AreEqual(5f, PilotPosture.Approach(5f, 5f, 40f, 0.1f));
        }
    }
}
