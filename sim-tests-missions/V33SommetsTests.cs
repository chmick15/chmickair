using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// v33 « sommets » : la course longue du Cumulus reste faisable avec une voile intermédiaire (Prado 8,9), et les départs à pied
// des défis sommet tiennent en 1 h 30. Les calculs sont dans docs/fr/audit-defis-v33.md (section « fait »).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33SommetsTests
    {
        const float Dt = 1f / 120f;

        /// <summary>Longueur du parcours (départ, puis balises dans l'ordre) et finesse requise en partant du départ réel
        /// de la compétition (en l'air, StartAltM au-dessus du décollage) jusqu'à l'altitude du sol de la dernière balise.</summary>
        static (float Length, float Glide) CourseGlide(CompetitionDef d)
        {
            var course = CompetitionCatalog.Build(d, TestData.Region);
            float length = 0f, px = course.Start.X, pz = course.Start.Z;
            foreach (var g in course.Gates) { length += Vector2.Distance(new Vector2(g.X, g.Z), new Vector2(px, pz)); px = g.X; pz = g.Z; }
            var last = course.Gates[course.Gates.Count - 1];
            float drop = course.Start.Y - TestData.Region.GroundAt(last.X, last.Z);
            return (length, length / drop);
        }

        /// <summary>Dénivelé (m) de la dalle la plus plate d'un parking (12 directions, dalle 12 m × 7 m, sans terrassement).</summary>
        static float PadRange(Vector2 c)
        {
            float best = float.MaxValue;
            for (int k = 0; k < 12; k++)
            {
                float a = k * MathF.PI / 12f;
                var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
                var n = new Vector2(-d.Y, d.X);
                float mn = float.MaxValue, mx = float.MinValue;
                for (float u = -6f; u <= 6f; u += 1f)
                    for (float v = -3.5f; v <= 3.5f; v += 1f)
                    {
                        var p = c + d * u + n * v;
                        float h = TestData.Region.GroundAt(p.X, p.Y);
                        mn = Math.Min(mn, h); mx = Math.Max(mx, h);
                    }
                best = Math.Min(best, mx - mn);
            }
            return best;
        }

        [Test]
        public void SummitParkingsAreBelow2450WithACarPadOnGentleGround()   // v33 (révisé) : parking plausible, sous 2 450 m, dalle peu dénivelée
        {
            foreach (var c in SummitChallenges.All())
            {
                float y = TestData.Region.GroundAt(c.StartX, c.StartZ);
                var centre = new Vector2(c.StartX, c.StartZ);
                float bd = TestData.Region.TrailDistance(c.StartX, c.StartZ, 100f);
                float range = PadRange(centre);
                TestContext.WriteLine($"{c.Id} : parking {c.Start} à {y:F0} m, dalle {range:F2} m de dénivelé, sentier à {bd:F0} m");
                Assert.LessOrEqual(y, 2450f, c.Id + " : au plus 2 450 m");
                Assert.Less(range, 1.2f, c.Id + " : dalle terrassable (dénivelé < 1,2 m)");
                Assert.Less(bd, 12f, c.Id + " : au bord de la route, de la piste ou du sentier");
            }
        }

        [Test]
        public void LongCourseNeedsLessGlideThanAnIntermediateWing()   // v33 : départ réel (en l'air) → finesse requise < Prado (8,9)
        {
            var d = CompetitionCatalog.Find("course_longue");
            var (length, glide) = CourseGlide(d);
            TestContext.WriteLine($"course longue : {length / 1000f:F1} km, finesse requise (départ réel) {glide:F2} ; Prado {WingSpec.Prado().TargetGlide:F1}");
            Assert.Less(length, 11500f, "toujours une course longue, mais un peu plus courte (11 km)");
            Assert.Less(glide, 0.8f * WingSpec.Prado().TargetGlide, "marge de 20 % sur la voile intermédiaire");
        }

        [Test]
        public void LongCourseIsFlyableWithAnIntermediateWingWithoutLift()   // MissionFeasibility (départ au décollage) : Prado sans ascendance
        {
            var d = CompetitionCatalog.Find("course_longue");
            var m = new MissionDef { Id = d.Id, Kind = MissionKind.Gates, Launch = d.Launch, Preset = d.Preset, GatePois = d.GatePois };
            var prado = MissionFeasibility.Evaluate(m, TestData.Region, WingSpec.Prado().TargetGlide);
            var randa = MissionFeasibility.Evaluate(m, TestData.Region, WingSpec.Randa().TargetGlide);
            TestContext.WriteLine($"finesse requise {prado.RequiredGlide:F2} : Prado sans ascendance {prado.FeasibleWithoutLift}, " +
                                  $"Randa (8,0) avec thermiques {randa.FeasibleWithThermals}");
            Assert.IsTrue(prado.FeasibleWithoutLift, "la voile intermédiaire passe sans ascendance");
            Assert.IsTrue(randa.Feasible, "la voile intermédiaire la plus simple passe avec les thermiques du préréglage");
            Assert.Less(prado.RequiredGlide, 0.95f * WingSpec.Prado().TargetGlide, "marge sur la finesse requise");
        }

        [Test]
        public void LongCourseIsFinishedByIntermediateAisInCalmAir()   // pilotes scriptés (physique complète), air calme : trois IA à la voile Prado
        {
            var d = CompetitionCatalog.Find("course_longue");
            var course = CompetitionCatalog.Build(d, TestData.Region);
            var weather = new Weather(TestData.Region, WeatherPreset.ById("calm"), 1);
            var flight = new FlightWorld
            {
                Air = weather,
                Hf = TestData.Region.Hf,
                Ground = TestData.Region.GroundAt,
                Obstacles = NoObstacles.Instance,
            };
            var roster = new List<AiEntry>();
            for (int i = 0; i < 3; i++) roster.Add(new AiEntry { Name = "p" + i, WingModel = "niko_prado", Size = "M", Level = AiLevel.Confirmed, Seed = (ulong)(40 + i) });
            var run = new CompetitionRun(CompetitionKind.Race, course, flight, roster, null) { FullRadiusM = 1e6f, TimeLimitS = d.TimeLimitS };
            run.Begin();
            for (int i = 0; i < (int)(d.TimeLimitS * 120) && run.Phase != RunPhase.Finished; i++)
                run.Step(Dt, i * Dt, null, course.Start);
            var st = run.Ranking();
            foreach (var s in st) TestContext.WriteLine($"  {s.Rank}. {s.Entrant.Name} {s.Status} {s.Value:F0} s, balises {s.Entrant.GatesPassed}/{course.Gates.Count}");
            Assert.That(st.Count(s => s.Status == StandingStatus.Finished), Is.EqualTo(3), "les trois arrivent dans le temps limite");
        }
    }
}
