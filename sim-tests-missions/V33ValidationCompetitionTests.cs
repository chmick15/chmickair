using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// V33-VALIDATION : une compétition ne paie que le joueur classé. Avant, la distance libre, le soaring de durée et la précision en
// série payaient le dernier rang même hors course (accident, aucun posé) : des pièces sans rien faire.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33ValidationCompetitionTests
    {
        const float Dt = 1f / 120f;

        static CompetitionRun Solo(CompetitionKind kind, int rounds = 1)
        {
            var course = new CourseSpec { Start = new Vector3(0f, 100f, 0f), TargetX = 0f, TargetZ = -2000f };
            var world = new FlightWorld { Air = new ScenarioAir(Vector3.Zero), Hf = FlightBench.FlatWorld(), Ground = (x, z) => 0f, Obstacles = NoObstacles.Instance };
            var run = new CompetitionRun(kind, course, world, new List<AiEntry>(), "Vous", rounds) { TimeLimitS = 120f };
            run.Begin();
            return run;
        }

        static void Play(CompetitionRun run, Paraglider pg)
        {
            for (int i = 0; i < 400 * 120 && run.Phase != RunPhase.Finished; i++)
            {
                if (pg != null) pg.Step(Dt);
                run.Step(Dt, i * Dt, pg, Vector3.Zero);
            }
        }

        [TestCase(CompetitionKind.Distance), TestCase(CompetitionKind.Endurance), TestCase(CompetitionKind.Race), TestCase(CompetitionKind.Precision)]
        public void APlayerWhoNeverFliesIsNotPaid(CompetitionKind kind)   // pas de parapente : hors course, rang 1 sur 1 mais rien de payé
        {
            var run = Solo(kind);
            Play(run, null);
            TestContext.WriteLine($"{kind} : rang {run.PlayerRank()}, payé {run.ClassedPlayerRank()}");
            Assert.AreEqual(0, run.ClassedPlayerRank(), kind + " : hors course, rien");
        }

        [Test]
        public void APrecisionSeriesWithoutLandingsIsNotPaid()
        {
            var run = Solo(CompetitionKind.Precision, 2);
            Play(run, null);
            Assert.AreEqual(RunPhase.Finished, run.Phase);
            Assert.AreEqual(0, run.ClassedPlayerRank(), "deux manches sans posé : rien (avant : le rang de la pénalité était payé)");
        }

        [Test]
        public void ADistanceFlightThatLandsIsRanked()   // posé sans accident : classé et payé
        {
            var run = Solo(CompetitionKind.Distance);
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 30f, 0f), 0f);
            for (int i = 0; i < 400 * 120 && run.Phase != RunPhase.Finished; i++)
            {
                if (pg.HeightAboveGround() < 3f) pg.CmdBrakeLeft = pg.CmdBrakeRight = SimMath.Clamp((3f - pg.HeightAboveGround()) / 2.6f, 0f, 1f);
                pg.Step(Dt);
                run.Step(Dt, i * Dt, pg, Vector3.Zero);
            }
            TestContext.WriteLine($"état {pg.CurrentState}, rang payé {run.ClassedPlayerRank()}");
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState);
            Assert.AreEqual(1, run.ClassedPlayerRank());
        }
    }
}
