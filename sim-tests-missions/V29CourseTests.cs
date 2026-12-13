using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// v29 : la course longue (« Course longue du Cumulus ») est jouable. Sa première balise était au sol à 3 091 m, alors que le
// départ est à 2 350 m : aucune IA ne l'atteignait. Le tracé part maintenant des atterrissages du Soaring, de l'école puis de
// Saint-Aile. Critères : au moins la moitié des IA passent la balise 1 (six graines × niveaux confirmé et expert), et la
// course reste faisable pour le joueur (MissionFeasibility, avec la voile de référence).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V29CourseTests
    {
        const float Dt = 1f / 120f;

        static FlightWorld RegionFlight(int seed, string preset)
        {
            var region = TestData.Region;
            return new FlightWorld
            {
                Air = new Weather(region, WeatherPreset.ById(preset), seed),
                Hf = region.Hf,
                Ground = region.GroundAt,
                Obstacles = NoObstacles.Instance,
            };
        }

        [Test]
        public void LongCourseFirstGateIsReachedByHalfTheAis()   // 6 graines × (confirmé, expert) × 5 IA : au moins 30 passages sur 60
        {
            var def = CompetitionCatalog.Find("course_longue");
            var region = TestData.Region;
            Assert.AreEqual("", CompetitionCatalog.Check(def, region));
            var course = CompetitionCatalog.Build(def, region);
            int passed = 0, total = 0;
            foreach (var lvl in new[] { AiLevel.Confirmed, AiLevel.Expert })
            {
                for (int seed = 1; seed <= 6; seed++)
                {
                    var run = new CompetitionRun(CompetitionKind.Race, course, RegionFlight(seed, def.Preset),
                                                 CompetitionCatalog.Roster(def, lvl, (ulong)seed), null)
                    { FullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
                    run.Begin();
                    // Jusqu'à la première balise de chacun (ou sa chute), 15 min au plus.
                    for (int i = 0; i < 900 * 120 && run.Phase != RunPhase.Finished; i++)
                    {
                        run.Step(Dt, i * Dt, null, course.Start);
                        if (run.Entrants.Where(e => !e.IsPlayer).All(e => e.GatesPassed >= 1 || e.Ended)) break;
                    }
                    foreach (var e in run.Entrants.Where(x => !x.IsPlayer))
                    {
                        total++;
                        if (e.GatesPassed >= 1) passed++;
                    }
                    TestContext.WriteLine($"{lvl} graine {seed} : " + string.Join(" ", run.Entrants.Where(x => !x.IsPlayer).Select(e =>
                        $"{e.Name}={(e.GatesPassed >= 1 ? "B1" : e.Ended ? "posé" : "vol")}")));
                }
            }
            TestContext.WriteLine($"balise 1 : {passed} / {total}");
            Assert.That(passed, Is.GreaterThanOrEqualTo(total / 2), "au moins la moitié des IA passent la balise 1");
        }

        [Test]
        public void LongCourseIsFlyableByThePlayer()   // faisable avec les thermiques du préréglage, avec la voile de référence
        {
            var def = CompetitionCatalog.Find("course_longue");
            var m = new MissionDef
            {
                Id = def.Id, Kind = MissionKind.Gates, Launch = def.Launch, Preset = def.Preset, GatePois = def.GatePois,
            };
            float glide = WingSpec.BiosS().TargetGlide;
            var rep = MissionFeasibility.Evaluate(m, TestData.Region, glide);
            TestContext.WriteLine($"finesse requise {rep.RequiredGlide:F2} (voile {glide:F2}), montée {rep.ClimbNeededM:F0} m, " +
                                  $"sans ascendance {rep.FeasibleWithoutLift}, avec thermiques {rep.FeasibleWithThermals}");
            Assert.IsTrue(rep.Feasible, "la course longue est faisable (thermiques ou planée)");
            Assert.That(rep.ClimbNeededM, Is.LessThanOrEqualTo(MissionFeasibility.ThermalClimbM));
        }

        [Test]
        public void LongCourseIsFinishedInTheTimeLimit()   // course entière : les experts arrivent dans le temps imparti
        {
            var def = CompetitionCatalog.Find("course_longue");
            var course = CompetitionCatalog.Build(def, TestData.Region);
            var run = new CompetitionRun(CompetitionKind.Race, course, RegionFlight(1, def.Preset),
                                         CompetitionCatalog.Roster(def, AiLevel.Expert, 1), null)
            { FullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
            run.Begin();
            for (int i = 0; i < (int)(def.TimeLimitS * 120) + 600 * 120 && run.Phase != RunPhase.Finished; i++)
                run.Step(Dt, i * Dt, null, course.Start);
            var st = run.Ranking();
            foreach (var s in st) TestContext.WriteLine($"  {s.Rank}. {s.Entrant.Name} {s.Status} {s.Value:F0} s, balises {s.Entrant.GatesPassed}/3");
            Assert.That(st.Count(s => s.Status == StandingStatus.Finished), Is.GreaterThanOrEqualTo(3), "trois IA expertes arrivent");
        }
    }
}
