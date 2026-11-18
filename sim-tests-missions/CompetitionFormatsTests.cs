using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// Formats de compétition (jalon 16) : règles et classement de la course longue, de la vitesse, de la distance libre,
// de la précision en série et du soaring de durée ; fin de manche ; avance rapide déterministe. Air calme (ScenarioAir)
// ou vraie région (préréglage de la compétition) : les IA sont en polaire loin de la cible, en physique complète près.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class CompetitionFormatsTests
    {
        const float Dt = 1f / 120f;

        static float Ground(float x, float z) => 0f;

        static FlightWorld FlatFlight(Atmosphere air) => new FlightWorld
        {
            Air = air, Hf = FlightBench.FlatWorld(), Ground = Ground, Obstacles = NoObstacles.Instance,
        };

        static FlightWorld RegionFlight(CompetitionDef d, int seed)
        {
            var region = TestData.Region;
            return new FlightWorld
            {
                Air = CompetitionCatalog.MakeWeather(d, region, seed),
                Hf = region.Hf,
                Ground = region.GroundAt,
                Obstacles = NoObstacles.Instance,
            };
        }

        /// <summary>Fait tourner une manche (temps réel, sans joueur) jusqu'à sa fin ou `maxS` secondes.</summary>
        static void RunToEnd(CompetitionRun run, float maxS)
        {
            for (int i = 0; i < maxS / Dt && run.Phase != RunPhase.Finished; i++) run.Step(Dt, i * Dt, null, Vector3.Zero);
        }

        [Test]
        public void EveryCompetitionIsWellFormedInTheRegion()
        {
            var region = TestData.Region;
            var defs = CompetitionCatalog.All();
            Assert.That(defs.Count, Is.GreaterThanOrEqualTo(7), "deux formats d'origine + cinq nouveaux");
            foreach (var d in defs)
            {
                Assert.AreEqual("", CompetitionCatalog.Check(d, region), d.Id);
                Assert.That(new[] { "decollage", "cross", "siv" }, Does.Contain(d.Licence), d.Id + " : licence connue");
                Assert.That(d.PrizeScale, Is.GreaterThanOrEqualTo(1), d.Id);
                Assert.That(d.NameKey, Is.Not.Empty, d.Id);
                Assert.That(d.BriefKey, Is.Not.Empty, d.Id);
                var course = CompetitionCatalog.Build(d, region);
                Assert.That(course.Start.Y, Is.GreaterThan(region.GroundAt(course.Start.X, course.Start.Z) + 19f), d.Id + " : départ en l'air");
            }
            Assert.That(defs.Select(d => d.Kind).Distinct().Count(), Is.EqualTo(4), "les quatre genres de compétition sont là");
            Assert.That(CompetitionCatalog.Find("precision_serie").Rounds, Is.EqualTo(3), "précision en série : trois manches");
            Assert.That(CompetitionCatalog.Find("course_longue").GatePois.Length, Is.GreaterThanOrEqualTo(3), "course longue : trois balises au moins");
            Assert.That(CompetitionCatalog.Find("soaring_duree").WingsOverride, Is.Not.Null, "soaring : parakites Nanard imposés");
        }

        [Test]
        public void DistanceRaceRanksByTheFarthestPointFromTheLaunch()   // air calme, vent nul : plus de 2 km, le plus loin gagne
        {
            var course = new CourseSpec { Start = new Vector3(0f, 500f, 0f), StartHeadingDeg = 0f, TargetX = 0f, TargetZ = -20000f };
            var roster = new List<AiEntry>
            {
                new AiEntry { Name = "fort", WingModel = "niko_bio", Size = "M", Level = AiLevel.Expert, Seed = 1 },
                new AiEntry { Name = "faible", WingModel = "niko_bio", Size = "M", Level = AiLevel.Beginner, Seed = 2 },
                new AiEntry { Name = "moyen", WingModel = "niko_bio", Size = "M", Level = AiLevel.Confirmed, Seed = 3 },
            };
            var run = new CompetitionRun(CompetitionKind.Distance, course, FlatFlight(new ScenarioAir(Vector3.Zero)), roster, null)
            { FullRadiusM = 0f, TimeLimitS = 900f };
            run.Begin();
            RunToEnd(run, 1000f);
            var st = run.Ranking();
            foreach (var s in st) TestContext.WriteLine($"  {s.Rank}. {s.Entrant.Name} {s.Status} {s.Value:F0} m");
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Finished));
            for (int i = 1; i < st.Count; i++) Assert.That(st[i].Value, Is.LessThanOrEqualTo(st[i - 1].Value), "classement par distance décroissante");
            Assert.That(st.All(s => s.Status != StandingStatus.Flying), Is.True, "tous posés (ou chutés) à la fin");
            Assert.That(st[0].Value, Is.GreaterThan(2000.0), "le meilleur part loin");
        }

        [Test]
        public void EnduranceRanksByTimeInTheAirAndStopsAtTheLanding()   // air calme : le plus longtemps en l'air gagne
        {
            var course = new CourseSpec { Start = new Vector3(0f, 300f, 0f), StartHeadingDeg = 0f, TargetX = 0f, TargetZ = 0f, CeilingM = 400f };
            var roster = new List<AiEntry>
            {
                new AiEntry { Name = "a", WingModel = "nanard_soar", Size = "M", Level = AiLevel.Expert, Seed = 4 },
                new AiEntry { Name = "b", WingModel = "nanard_mini", Size = "M", Level = AiLevel.Beginner, Seed = 5 },
            };
            var run = new CompetitionRun(CompetitionKind.Endurance, course, FlatFlight(new ScenarioAir(Vector3.Zero)), roster, null)
            { FullRadiusM = 0f, TimeLimitS = 900f };
            run.Begin();
            RunToEnd(run, 1000f);
            var st = run.Ranking();
            foreach (var s in st) TestContext.WriteLine($"  {s.Rank}. {s.Entrant.Name} {s.Status} {s.Value:F1} s en l'air");
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Finished));
            Assert.That(st[0].Value, Is.GreaterThanOrEqualTo(st[1].Value), "classement par temps en l'air décroissant");
            Assert.That(st[0].Value, Is.InRange(20.0, 900.0), "300 m de haut : plusieurs dizaines de secondes en l'air");
            Assert.That(st.Select(s => s.Entrant.AirTimeS).All(t => t > 0.0), Is.True);
        }

        [Test]
        public void PrecisionSeriesPlaysThreeRoundsAndRanksByTheTotal()
        {
            var course = new CourseSpec { Start = new Vector3(0f, 250f, 0f), StartHeadingDeg = 180f, TargetX = 0f, TargetZ = 900f };
            var roster = CompetitionCatalog.Roster(AiLevel.Expert, 21);
            var run = new CompetitionRun(CompetitionKind.Precision, course, FlatFlight(new ScenarioAir(new Vector3(0f, 0f, 1f))), roster, "Vous",
                                         rounds: 3)
            { PrecisionFullRadiusM = 0f, TimeLimitS = 420f };
            run.Begin();
            var rounds = new List<int> { run.Round };
            for (int i = 0; i < 3 * 420 * 120 && run.Phase != RunPhase.Finished; i++)
            {
                run.Step(Dt, i * Dt, null, Vector3.Zero);
                if (rounds[rounds.Count - 1] != run.Round) rounds.Add(run.Round);
            }
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Finished));
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, rounds, "trois manches, dans l'ordre");
            foreach (var e in run.Entrants) Assert.That(e.RoundM.Count, Is.EqualTo(3), e.Name + " : un score par manche");
            var st = run.Ranking();
            foreach (var s in st) TestContext.WriteLine($"  {s.Rank}. {s.Entrant.Name} {s.Status} total {s.Value:F1} m ({string.Join(" / ", s.Entrant.RoundM.Select(r => r.ToString("F1")))})");
            for (int i = 1; i < st.Count; i++) Assert.That(st[i].Value, Is.GreaterThanOrEqualTo(st[i - 1].Value), "total croissant (plus bas = mieux)");
            Assert.That(st[0].Value, Is.EqualTo(st[0].Entrant.SeriesTotalM).Within(0.01f));
        }

        [Test]
        public void SeriesRoundWithoutALandingCountsThePenalty()   // une manche sans posé vaut la pénalité
        {
            var course = new CourseSpec { Start = new Vector3(0f, 80f, 0f), StartHeadingDeg = 0f, TargetX = 0f, TargetZ = 3000f };
            var roster = new List<AiEntry> { new AiEntry { Name = "trop bas", WingModel = "niko_bio", Size = "M", Level = AiLevel.Beginner, Seed = 6 } };
            var run = new CompetitionRun(CompetitionKind.Precision, course, FlatFlight(new ScenarioAir(Vector3.Zero)), roster, null, rounds: 2)
            { PrecisionFullRadiusM = 0f, TimeLimitS = 300f };
            run.Begin();
            RunToEnd(run, 1000f);
            Assert.That(run.Entrants[0].RoundM.Count, Is.EqualTo(2));
            Assert.That(run.Entrants[0].RoundM.All(r => r >= CompetitionCatalog.SeriesPenaltyM), Is.True, "3 km trop loin : pénalité");
        }

        [Test]
        public void PrecisionAisLandInThePolarModelAndTheRunFinishes()   // précision : polaire (physique complète : posés non fiables, voir la doc)
        {
            var def = CompetitionCatalog.Find("precision_soaring");
            var region = TestData.Region;
            var course = CompetitionCatalog.Build(def, region);
            var roster = CompetitionCatalog.Roster(AiLevel.Expert, 3);
            var run = new CompetitionRun(CompetitionKind.Precision, course, RegionFlight(def, 3), roster, null) { PrecisionFullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
            run.Begin();
            RunToEnd(run, 420f);
            var st = run.Ranking();
            foreach (var s in st) TestContext.WriteLine($"  {s.Rank}. {s.Entrant.Name} {s.Status} {s.Value:F1} m");
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Finished));
            Assert.That(st.Count(s => s.Status == StandingStatus.Landed), Is.GreaterThanOrEqualTo(4), "au moins quatre posés sur cinq");
            Assert.That(st.Where(s => s.Status == StandingStatus.Landed).Select(s => s.Value).Max(), Is.LessThan(40.0));
        }

        [Test]
        public void FastForwardGivesTheSameResultAsRealTimeSteps()   // déterminisme : même pas, même temps, même découpage ignoré
        {
            var def = CompetitionCatalog.Find("precision_soaring");
            var region = TestData.Region;
            var course = CompetitionCatalog.Build(def, region);
            CompetitionRun Make() => new CompetitionRun(CompetitionKind.Precision, course, RegionFlight(def, 5),
                                                         CompetitionCatalog.Roster(AiLevel.Confirmed, 5), null);
            var real = Make();
            real.Begin();
            RunToEnd(real, 420f);

            var fast = Make();
            fast.Begin();
            // Avance rapide par lots de 700 pas (comme une image lente), jusqu'à la fin.
            int guard = 0;
            while (fast.Phase != RunPhase.Finished && guard++ < 10000)
            {
                if (fast.Skip(Dt, Vector3.Zero, null, 700) == 0) break;
            }
            Assert.That(fast.Phase, Is.EqualTo(RunPhase.Finished));
            var a = real.Ranking();
            var b = fast.Ranking();
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Entrant.Name, b[i].Entrant.Name);
                Assert.AreEqual(a[i].Status, b[i].Status);
                Assert.That(b[i].Value, Is.EqualTo(a[i].Value).Within(0.0), "valeurs identiques pas à pas");
            }
        }

        [Test]
        public void FastForwardStopsAtTheRoundChangeAndAtTheCondition()
        {
            var course = new CourseSpec { Start = new Vector3(0f, 250f, 0f), StartHeadingDeg = 180f, TargetX = 0f, TargetZ = 500f };
            var run = new CompetitionRun(CompetitionKind.Precision, course, FlatFlight(new ScenarioAir(Vector3.Zero)),
                                         CompetitionCatalog.Roster(AiLevel.Expert, 9), null, rounds: 2)
            { PrecisionFullRadiusM = 0f };
            run.Begin();
            int n = run.Skip(Dt, Vector3.Zero, () => run.RaceS > 3.0, 100000);
            Assert.That(run.RaceS, Is.GreaterThan(3.0).And.LessThan(3.1), "arrêt sur la condition");
            Assert.That(n, Is.GreaterThan(0));
            int total = 0;
            while (run.Round == 1 && total < 200000) total += run.Skip(Dt, Vector3.Zero, null, 2000);
            Assert.That(run.Round, Is.EqualTo(2), "arrêt au changement de manche, qui relance le compte à rebours");
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Countdown));
        }

        [Test]
        public void SkipKeepsTheSameTimeLineAsStep()   // LastTimeS suit le temps de l'air, Skip compris
        {
            var course = new CourseSpec { Start = new Vector3(0f, 300f, 0f), StartHeadingDeg = 0f, TargetX = 0f, TargetZ = 0f, CeilingM = 400f };
            var run = new CompetitionRun(CompetitionKind.Endurance, course, FlatFlight(new ScenarioAir(Vector3.Zero)),
                                         CompetitionCatalog.Roster(AiLevel.Expert, 2), null) { FullRadiusM = 0f };
            run.Begin();
            run.Step(Dt, 100.0, null, Vector3.Zero);
            run.Skip(Dt, Vector3.Zero, null, 120);
            Assert.That(run.LastTimeS, Is.EqualTo(100.0 + 120 * Dt).Within(1e-6));
        }

        [Test]
        public void PrizesScaleWithTheCompetition()
        {
            var longue = CompetitionCatalog.Find("course_longue");
            Assert.AreEqual(CompetitionCatalog.Prize(1) * longue.PrizeScale, CompetitionCatalog.PrizeFor(longue, 1));
            Assert.AreEqual(0, CompetitionCatalog.PrizeFor(longue, 9), "hors podium : rien");
            var progress = new CompetitionProgress(new Dictionary<string, object>());
            Assert.AreEqual(CompetitionCatalog.PrizeFor(longue, 1), progress.Record(longue.Id, 1, longue.PrizeScale));
            Assert.AreEqual(0, progress.Record(longue.Id, 1, longue.PrizeScale), "même rang : rien");
        }

        [Test]
        public void RegistrationIsOncePerCompetitionAndConsumedAtTheStart()
        {
            var flags = new Dictionary<string, object>();
            var p = new CompetitionProgress(flags);
            Assert.That(p.Registered("distance_libre"), Is.False);
            p.Register("distance_libre");
            Assert.That(new CompetitionProgress(flags).Registered("distance_libre"), Is.True, "l'inscription est gardée dans la sauvegarde");
            Assert.That(p.Consume("distance_libre"), Is.True);
            Assert.That(p.Remaining("distance_libre"), Is.EqualTo(2), "un essai consommé au départ (v18 : trois essais)");
        }

        [Test]
        public void ScoresKeepTheBestOnly()
        {
            var p = new CompetitionProgress(new Dictionary<string, object>());
            Assert.That(double.IsNaN(p.BestScore("precision_serie")), Is.True);
            Assert.That(p.RecordScore("precision_serie", 12.5, true), Is.True);
            Assert.That(p.RecordScore("precision_serie", 20.0, true), Is.False, "moins bien : pas de nouveau record");
            Assert.That(p.BestScore("precision_serie"), Is.EqualTo(12.5));
        }
    }
}
