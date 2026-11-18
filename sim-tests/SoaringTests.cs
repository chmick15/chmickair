using System;
using System.Numerics;
using NUnit.Framework;

// Soaring de pente (v15) : la dune « Crête du Soaring » et le préréglage « soaring » (vent de nord, 9 m/s sur la crête).
// Un pilote automatique suit la crête d'est en ouest en compensant la dérive vers le sous-vent par le cap
// (commande de freins seule : aucune triche sur la trajectoire). Mêmes conditions pour la Niko Bio (voile standard)
// et la Nanard Mini (parakite) : 3 minutes, pas de perte d'altitude nette. Hors de la bande d'ascendance (vol trimé
// sous le vent de la crête, ou loin de la dune), l'altitude doit baisser.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class SoaringTests
    {
        const float Dt = 1f / 120f;
        const float Ptv = 85f;
        const float FlightS = 180f;

        static RegionData Region => TestData.Region;

        /// <summary>Pilote automatique de crête : vitesse sol voulue = le long de la crête (dir × 4 m/s) et vers le
        /// nord (vent) si l'on est sous le vent de la ligne ; le cap est celui de la vitesse AIR qui donne cette vitesse
        /// sol avec le vent mesuré au pilote (il faut voler en crabe, face au vent). Demi-tour aux extrémités.
        /// Commande : freins seuls, 30 % au plus.</summary>
        sealed class RidgePilot
        {
            public float TargetZ;
            public float XMin, XMax;
            public int Dir = 1;
            public Weather Wind;

            public void Control(Paraglider pg)
            {
                Vector3 p = pg.PilotWorldPosition();
                if (Dir > 0 && p.X > XMax) Dir = -1;
                if (Dir < 0 && p.X < XMin) Dir = 1;
                float ez = p.Z - TargetZ;                                  // > 0 : sous le vent de la ligne
                Vector3 wind = Wind.WindAt(p);
                float gx = Dir * 4f, gz = -SimMath.Clamp(0.3f * ez, -3f, 3f);
                float ax = gx - wind.X, az = gz - wind.Z;                  // vitesse air = vitesse sol − vent
                float want = (float)(Math.Atan2(ax, -az) * 180.0 / Math.PI); // cap (0 = nord), fwd = (sin h, −cos h)
                float err = FlightBench.WrapF(want - pg.CanopyHeadingDeg, -180f, 180f);
                float f = SimMath.Clamp(MathF.Abs(err) / 30f, 0f, 1f) * 0.3f;
                pg.CmdBrakeRight = err > 0f ? f : 0f;
                pg.CmdBrakeLeft = err < 0f ? f : 0f;
            }
        }

        /// <summary>Résultat d'un vol : variation d'altitude (m), hauteur sol minimale, état final, dérive (m).</summary>
        struct Flight
        {
            public float DeltaZ, MinAgl, MeanVario, DriftX;
            public Paraglider.State State;
            public override string ToString() => $"Δalt {DeltaZ:+0.0;-0.0} m, sol mini {MinAgl:0} m, vario moyen {MeanVario:+0.00;-0.00} m/s, dérive E {DriftX:+0;-0} m, état {State}";
        }

        static Weather SoaringWeather()
        {
            var preset = WeatherPreset.ById("soaring");
            return new Weather(Region, preset, 1) { Dynamic = false };
        }

        static Flight Fly(WingSpec spec, Weather w, Vector3 start, float headingDeg, float seconds, RidgePilot ctl)
        {
            var pg = new Paraglider(spec, Region.Hf, w) { PilotMass = Ptv - spec.CanopyMass, LakeLevel = Region.LakeLevel };
            pg.StartInFlight(start, headingDeg);
            float z0 = pg.PilotWorldPosition().Y, x0 = pg.PilotWorldPosition().X;
            float minAgl = float.MaxValue;
            int n = (int)(seconds / Dt);
            var state = pg.CurrentState;
            for (int i = 0; i < n; i++)
            {
                ctl?.Control(pg);
                w.Step(Dt);
                pg.Step(Dt);
                Vector3 p = pg.PilotWorldPosition();
                if (Region.Hf.Contains(p.X, p.Z)) minAgl = MathF.Min(minAgl, p.Y - Region.Hf.HeightAt(p.X, p.Z));
                state = pg.CurrentState;
                if (state != Paraglider.State.Flying) break;
            }
            Vector3 end = pg.PilotWorldPosition();
            float dz = end.Y - z0;
            return new Flight
            {
                DeltaZ = dz,
                MinAgl = minAgl,
                MeanVario = dz / seconds,
                DriftX = end.X - x0,
                State = state,
            };
        }

        /// <summary>Point de départ sur la face au vent : 80 m au-dessus du sol, cap est.</summary>
        static Vector3 FaceStart(float x, float z)
        {
            float g = Region.Hf.HeightAt(x, z);
            return new Vector3(x, g + 80f, z);
        }

        static RidgePilot Ridge(Weather w)
            => new RidgePilot
            {
                TargetZ = SoaringDune.CenterZ - 80f,
                XMin = SoaringDune.CenterX - 450f,
                XMax = SoaringDune.CenterX + 450f,
                Dir = 1,
                Wind = w,
            };

        [Test]
        public void DuneIsInTheRegion()
        {
            float crest = Region.Hf.HeightAt(SoaringDune.CenterX, SoaringDune.CenterZ);
            float ground = Region.Hf.HeightAt(SoaringDune.CenterX, SoaringDune.CenterZ + 600f);
            Assert.That(crest - ground, Is.InRange(120f, 170f), $"crête {crest:0} m, plaine {ground:0} m");
            Assert.That(Region.Poi("deco_soaring"), Is.Not.Null, "décollage « Crête du Soaring » absent");
            Assert.That(Region.Poi("atterro_soaring"), Is.Not.Null, "atterrissage « manche à air » absent");
        }

        [Test]
        public void NikoBioGainsOnTheRidge()
        {
            var w = SoaringWeather();
            var f = Fly(WingSpec.BiosS(), w, FaceStart(SoaringDune.CenterX - 300f, SoaringDune.CenterZ - 80f), 90f, FlightS, Ridge(w));
            TestContext.Out.WriteLine("Niko Bio S, crête, 3 min : " + f);
            Assert.That(f.State, Is.EqualTo(Paraglider.State.Flying), "la voile doit rester en vol");
            Assert.That(f.DeltaZ, Is.GreaterThanOrEqualTo(0f), $"perte d'altitude nette sur la crête : {f}");
        }

        [Test]
        public void NanardMiniGainsOnTheRidge()
        {
            var w = SoaringWeather();
            var mini = WingRange.SpecOf("nanard_mini", "M");
            var f = Fly(mini, w, FaceStart(SoaringDune.CenterX - 300f, SoaringDune.CenterZ - 80f), 90f, FlightS, Ridge(w));
            TestContext.Out.WriteLine("Nanard Mini M, crête, 3 min : " + f);
            Assert.That(f.State, Is.EqualTo(Paraglider.State.Flying), "le parakite doit rester en vol");
            Assert.That(f.DeltaZ, Is.GreaterThanOrEqualTo(0f), $"perte d'altitude nette sur la crête : {f}");
        }

        [Test]
        public void SinksOutsideTheLiftBand()
        {
            // Vol trimé (sans pilote), 600 m sous le vent de la crête puis loin de la dune, cap est : la dune ne porte plus.
            var w = SoaringWeather();
            var lee = Fly(WingSpec.BiosS(), w, FaceStart(SoaringDune.CenterX, SoaringDune.CenterZ + 600f), 90f, FlightS, null);
            TestContext.Out.WriteLine("Niko Bio S, sous le vent (600 m au sud), trimé : " + lee);
            Assert.That(lee.DeltaZ, Is.LessThan(-20f), $"sous le vent, l'air doit descendre : {lee}");

            var w2 = SoaringWeather();
            var far = Fly(WingSpec.BiosS(), w2, FaceStart(SoaringDune.CenterX, SoaringDune.CenterZ - 2500f), 90f, FlightS, null);
            TestContext.Out.WriteLine("Niko Bio S, hors dune (2,5 km au nord), trimé : " + far);
            Assert.That(far.DeltaZ, Is.LessThan(-20f), $"hors de la bande, l'altitude doit baisser : {far}");
        }
    }
}
