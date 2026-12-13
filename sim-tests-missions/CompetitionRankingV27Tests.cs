using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// v27 : classement sans allocation (RankingInto, tampon réutilisé) : même résultat que Ranking() à chaque pas de la manche,
// y compris en cours de manche (clés NaN, IA encore en vol) et en fin de manche.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class CompetitionRankingV27Tests
    {
        const float Dt = 1f / 120f;

        [Test]
        public void CompetitionRankingIntoMatchesRankingDuringAndAfterARun()
        {
            var course = new CourseSpec { Start = new Vector3(0f, 500f, 0f), StartHeadingDeg = 0f, TargetX = 0f, TargetZ = -20000f };
            var roster = CompetitionCatalog.Roster(AiLevel.Expert, 3);
            var world = new FlightWorld { Air = new ScenarioAir(Vector3.Zero), Hf = FlightBench.FlatWorld(), Ground = (x, z) => 0f, Obstacles = NoObstacles.Instance };
            var run = new CompetitionRun(CompetitionKind.Distance, course, world, roster, null) { FullRadiusM = 0f, TimeLimitS = 900f };
            run.Begin();
            var buf = new List<Standing>();
            int checks = 0;
            int guard = 0;
            while (run.Phase != RunPhase.Finished && guard++ < 10000)
            {
                if (run.Skip(Dt, Vector3.Zero, null, 200) == 0) break;
                run.RankingInto(buf);
                var fresh = run.Ranking();
                Assert.That(buf.Count, Is.EqualTo(fresh.Count));
                for (int i = 0; i < fresh.Count; i++)
                {
                    Assert.That(buf[i].Rank, Is.EqualTo(fresh[i].Rank));
                    Assert.That(buf[i].Entrant, Is.SameAs(fresh[i].Entrant));
                    Assert.That(buf[i].Status, Is.EqualTo(fresh[i].Status));
                    if (double.IsNaN(fresh[i].Value)) Assert.That(double.IsNaN(buf[i].Value), Is.True);
                    else Assert.That(buf[i].Value, Is.EqualTo(fresh[i].Value).Within(0.0));
                }
                checks++;
            }
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Finished));
            Assert.That(checks, Is.GreaterThan(1), "le classement a été comparé en cours de manche");
        }

        [Test]
        public void CompetitionRankingIntoClearsThePreviousContent()
        {
            var course = new CourseSpec { Start = new Vector3(0f, 300f, 0f), StartHeadingDeg = 0f, TargetX = 0f, TargetZ = 0f, CeilingM = 400f };
            var roster = CompetitionCatalog.Roster(AiLevel.Beginner, 5);
            var world = new FlightWorld { Air = new ScenarioAir(Vector3.Zero), Hf = FlightBench.FlatWorld(), Ground = (x, z) => 0f, Obstacles = NoObstacles.Instance };
            var run = new CompetitionRun(CompetitionKind.Endurance, course, world, roster, null) { FullRadiusM = 0f, TimeLimitS = 900f };
            run.Begin();
            var buf = new List<Standing>();
            run.RankingInto(buf);
            run.RankingInto(buf);   // deux appels : pas de doublons
            Assert.That(buf.Count, Is.EqualTo(roster.Count));
        }
    }
}
