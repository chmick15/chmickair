using System;
using System.Numerics;
using NUnit.Framework;

// Ascendance des leçons de gain d'altitude (v27) : pour chaque leçon qui a une étape « repérer » ou « gagner » de l'altitude
// (thermique, soaring, brevet de pilote), le vent réel (relief, préréglage, heure de la leçon) doit offrir, à moins de
// 1 500 m du départ, une ascendance plus forte que la chute de la voile école (WingSpec.Ecole, 1,15 m/s), à 60 à 300 m
// au-dessus du sol, à au moins un tiers des instants testés (0 à 1 800 s, pas de 150 s). Puis le gain de l'examen se fait
// vraiment dans le modèle de vol (pilote de crête scripté, freins seuls), et laisse assez de hauteur pour rejoindre le posé.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class LessonLiftTests
    {
        const float Dt = 1f / 120f;
        /// <summary>Rayon atteignable depuis le départ d'une leçon (m) : portée planée d'une hauteur de 200 m (≈ 8,2 × 200 m).</summary>
        const float ReachM = 1500f;
        /// <summary>Part minimale des instants où l'ascendance doit exister (un tiers).</summary>
        const float MinShare = 1f / 3f;

        static float Sink => WingSpec.Ecole().TargetMinSink;

        static bool IsGainStep(string key) => key.EndsWith("_GAIN") || key.EndsWith("_FIND");

        /// <summary>Instants (0..1 800 s, pas de 150 s) où l'ascendance dépasse la chute école à moins de `ReachM` du départ,
        /// à 60, 120, 200 ou 300 m au-dessus du sol. Renvoie le nombre d'instants réussis, le total et le plus fort vent vu.</summary>
        static (int Ok, int Total, float Best) LiftOf(LessonDef d)
        {
            var r = TestData.Region;
            var pr = WeatherPreset.ById(d.Preset);
            if (d.Hour > 0f) pr.StartHour = d.Hour;           // comme la leçon (SetWeatherOverride)
            var w = new Weather(r, pr, 1) { Dynamic = false };
            var site = LessonCatalog.SiteOf(d, r);
            int ok = 0, total = 0;
            float best = float.NegativeInfinity;
            for (double t = 0; t <= 1800; t += 150)
            {
                w.TimeS = t; w.Update(t); total++;
                bool found = false;
                for (float x = site.X - ReachM; x <= site.X + ReachM && !found; x += 100f)
                    for (float z = site.Z - ReachM; z <= site.Z + ReachM && !found; z += 100f)
                    {
                        float dx = x - site.X, dz = z - site.Z;
                        if (dx * dx + dz * dz > ReachM * ReachM) continue;
                        float ground = r.GroundAt(x, z);
                        foreach (float agl in new[] { 60f, 120f, 200f, 300f })
                        {
                            float v = w.WindAt(new Vector3(x, ground + agl, z), (float)t).Y;
                            if (v > best) best = v;
                            if (v > Sink) { found = true; break; }
                        }
                    }
                if (found) ok++;
            }
            return (ok, total, best);
        }

        [Test]
        public void EveryLessonGainStepFindsLiftAboveTheSchoolWingSinkWithinReach()   // v27 : thermique, soaring, brevet
        {
            int lessons = 0;
            foreach (var d in LessonCatalog.All())
            {
                var task = LessonCatalog.Build(d);
                bool gain = false;
                foreach (var s in task.Steps) if (IsGainStep(s.TextKey)) gain = true;
                if (!gain) continue;
                lessons++;
                var (ok, total, best) = LiftOf(d);
                TestContext.WriteLine($"{d.Id} [{d.Preset}, {(d.Hour > 0 ? d.Hour : 0)} h] : ascendance > {Sink:F2} m/s à {ReachM:F0} m sur {ok}/{total} instants (max {best:F2} m/s)");
                Assert.GreaterOrEqual((float)ok / total, MinShare, $"{d.Id} : pas d'ascendance utilisable ({ok}/{total} instants, max {best:F2} m/s)");
            }
            Assert.GreaterOrEqual(lessons, 5, "thermique, soaring, brevet de pilote, centrage (v28) et longue distance (V33-VALIDATION) ont une étape de gain d'altitude");
        }

        [Test]
        public void TheExamGainLeavesHeightToGlideBackToTheLanding()   // v27 : 80 m de gain, puis la portée jusqu'au posé
        {
            var r = TestData.Region;
            var ridge = r.Poi(LessonCatalog.Ridge);
            var land = r.Poi(LessonCatalog.Landing);
            float dist = (float)Math.Sqrt((ridge.X - land.X) * (ridge.X - land.X) + (ridge.Z - land.Z) * (ridge.Z - land.Z));
            float height = ridge.Y - r.GroundAt(land.X, land.Z) + LessonCatalog.BrevetGainM;
            float needed = dist / WingSpec.Ecole().TargetGlide;
            TestContext.WriteLine($"examen : gain {LessonCatalog.BrevetGainM:F0} m, hauteur au posé {height:F0} m, perte en planant {needed:F0} m sur {dist:F0} m");
            Assert.Greater(height - needed, 50f, "il reste plus de 50 m à la fin de la portée");
        }

        /// <summary>Pilote de crête scripté (même principe que SoaringTests) : vol le long de la crête, cap en crabe, freins seuls.</summary>
        sealed class RidgeFlier
        {
            public float TargetZ, XMin, XMax;
            public int Dir = 1;
            public Weather Wind;

            public void Control(Paraglider pg)
            {
                Vector3 p = pg.PilotWorldPosition();
                if (Dir > 0 && p.X > XMax) Dir = -1;
                if (Dir < 0 && p.X < XMin) Dir = 1;
                float ez = p.Z - TargetZ;
                Vector3 wind = Wind.WindAt(p);
                float gx = Dir * 4f, gz = -SimMath.Clamp(0.3f * ez, -3f, 3f);
                float ax = gx - wind.X, az = gz - wind.Z;
                float want = (float)(Math.Atan2(ax, -az) * 180.0 / Math.PI);
                float err = FlightBench.WrapF(want - pg.CanopyHeadingDeg, -180f, 180f);
                float f = SimMath.Clamp(MathF.Abs(err) / 30f, 0f, 1f) * 0.3f;
                pg.CmdBrakeRight = err > 0f ? f : 0f;
                pg.CmdBrakeLeft = err < 0f ? f : 0f;
            }
        }

        [Test]
        public void TheRidgePilotGainsTheExamHeightInTheRealWeather()   // v27 : vol réel (préréglage soaring) depuis la crête
        {
            var r = TestData.Region;
            var ridge = r.Poi(LessonCatalog.Ridge);
            var w = new Weather(r, WeatherPreset.ById(LessonCatalog.GroundPreset), 1) { Dynamic = false };
            var spec = WingSpec.Ecole();
            var pg = new Paraglider(spec, r.Hf, w) { PilotMass = 85f - spec.CanopyMass, LakeLevel = r.LakeLevel };
            pg.StartInFlight(new Vector3(ridge.X, r.GroundAt(ridge.X, ridge.Z) + 60f, ridge.Z), 0f);
            float z0 = pg.PilotWorldPosition().Y;
            var ctl = new RidgeFlier { TargetZ = ridge.Z - 80f, XMin = ridge.X - 450f, XMax = ridge.X + 450f, Dir = 1, Wind = w };
            float gain = 0f, t80 = -1f, t = 0f;
            for (int i = 0; i < 120 * 240 && pg.CurrentState == Paraglider.State.Flying; i++)
            {
                ctl.Control(pg);
                w.Step(Dt);
                pg.Step(Dt);
                t += Dt;
                gain = Math.Max(gain, pg.PilotWorldPosition().Y - z0);
                if (t80 < 0f && gain >= LessonCatalog.BrevetGainM) t80 = t;
            }
            TestContext.WriteLine($"vol de crête (240 s max) : gain max {gain:F1} m, {LessonCatalog.BrevetGainM:F0} m atteints à {t80:F0} s");
            Assert.GreaterOrEqual(gain, LessonCatalog.BrevetGainM, "le gain de l'examen se fait dans l'ascendance de crête");
        }
    }
}
