using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// v30 « hike & fly » : partir à pied d'un lieu bas, monter à pied au décollage désigné, voler jusqu'au but. Le chronomètre
// compte la marche et le vol. Côté compétition : première balise en vol passée par la moitié des IA (six graines × confirmé
// et expert), IA qui marchent avant de voler (temps de montée estimé, allure par niveau), joueur qui doit marcher jusqu'au
// décollage pour être dans la manche. Faisabilité : vol (MissionFeasibility) + marche sous 1 h 30 (WalkPace).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V30HikeFlyTests
    {
        const float Dt = 1f / 120f;

        static FlightWorld World(CompetitionDef def, int seed)
        {
            var region = TestData.Region;
            return new FlightWorld
            {
                Air = CompetitionCatalog.MakeWeather(def, region, seed),
                Hf = region.Hf,
                Ground = region.GroundAt,
                Obstacles = NoObstacles.Instance,
            };
        }

        [Test]
        public void HikeMissionIsWellFormedAndLowerIsBetter()
        {
            var m = MissionCatalog.Find("hike_soaring");
            Assert.That(MissionCatalog.Check(m, TestData.Region), Is.EqualTo(""));
            Assert.That(m.Kind, Is.EqualTo(MissionKind.HikeFly));
            Assert.IsTrue(m.LowerIsBetter, "le temps total (marche + vol) : plus bas = mieux");
            Assert.IsInstanceOf<HikeFlyTask>(MissionCatalog.Build(m, TestData.Region));
        }

        [Test]
        public void TheClockCountsTheWalkUntilTheTakeOffIsReached()
        {
            var m = MissionCatalog.Find("hike_soaring");
            var launch = TestData.Region.Poi(m.Launch);
            var task = new HikeFlyTask(launch.X, launch.Z, new GatesTask(new[] { new Gate(0, 0, 1) }));
            Assert.AreEqual("MS_OBJ_HIKE_WALK", task.ObjectiveKey);
            for (int i = 0; i < 600; i++) task.UpdateOnFoot(launch.X - 300f, launch.Z, Dt);   // 5 s, 300 m du décollage
            Assert.IsFalse(task.Walked);
            Assert.AreEqual(5f, task.ClockS, 0.01f, "le chronomètre court déjà");
            for (int i = 0; i < 120; i++) task.UpdateOnFoot(launch.X - 10f, launch.Z, Dt);   // arrivé : 10 m du décollage
            Assert.IsTrue(task.Walked);
            Assert.AreEqual(5f, task.WalkS, 0.02f, "la marche jusqu'au décollage est figée à 5 s (arrivée au premier pas)");
            Assert.AreEqual("MS_OBJ_HIKE_FLY", task.ObjectiveKey);
            Assert.AreEqual(0f, task.Score, "pas de score avant le but");
        }

        [Test]
        public void HikeFeasibilityUsesTheFlightAndTheWalk()   // vol depuis la crête du Soaring, marche depuis Saint-Aile
        {
            var m = MissionCatalog.Find("hike_soaring");
            float glide = WingSpec.BiosS().TargetGlide;
            var rep = MissionFeasibility.Evaluate(m, TestData.Region, glide);
            double walkS = WalkPace.EstimateS(TestData.Region, m.WalkFrom, m.Launch);
            TestContext.WriteLine($"marche estimée {walkS / 60:F0} min ; finesse requise {rep.RequiredGlide:F2} ; avec thermiques {rep.FeasibleWithThermals}");
            Assert.That(walkS, Is.GreaterThan(0), "une marche réelle");
            Assert.That(walkS, Is.LessThanOrEqualTo(WalkPace.MaxWalkS));
            Assert.IsTrue(rep.Feasible, "le vol de la crête du Soaring au posé du Soaring est faisable");
        }

        [Test]
        public void ANoWalkRouteMakesTheHikeInfeasible()   // lieu de départ inconnu : pas de marche, pas de défi
        {
            var m = new MissionDef { Id = "x", Kind = MissionKind.HikeFly, WalkFrom = "pas_un_lieu", Launch = "deco_soaring", GatePois = new[] { "atterro_soaring" }, Preset = "blue_morning" };
            Assert.IsFalse(MissionFeasibility.Evaluate(m, TestData.Region, WingSpec.BiosS().TargetGlide).Feasible);
        }

        [Test]
        public void TheAiPaceIsSlowerForBeginnersAndFasterForExperts()
        {
            double b = 0, c = 0, e = 0;
            for (ulong seed = 1; seed <= 20; seed++)
                for (int i = 0; i < 5; i++)
                {
                    b += CompetitionCatalog.PaceFactor(AiLevel.Beginner, seed, i);
                    c += CompetitionCatalog.PaceFactor(AiLevel.Confirmed, seed, i);
                    e += CompetitionCatalog.PaceFactor(AiLevel.Expert, seed, i);
                }
            TestContext.WriteLine($"allure moyenne : débutant {b / 100:F3}, confirmé {c / 100:F3}, expert {e / 100:F3}");
            Assert.That(b, Is.GreaterThan(c)); Assert.That(c, Is.GreaterThan(e));
            Assert.That(PaceFactorRange(), Is.True, "entre 0,85 et 1,2");
        }

        static bool PaceFactorRange()
        {
            for (ulong seed = 1; seed <= 50; seed++)
                for (int i = 0; i < 5; i++)
                    foreach (var l in new[] { AiLevel.Beginner, AiLevel.Confirmed, AiLevel.Expert })
                    {
                        double f = CompetitionCatalog.PaceFactor(l, seed, i);
                        if (f < 0.85 || f > 1.2) return false;
                    }
            return true;
        }

        [Test]
        public void HikeCompetitionIsFlyableWithTheReferenceWing()
        {
            var def = CompetitionCatalog.Find("montee_soaring");
            Assert.That(CompetitionCatalog.Check(def, TestData.Region), Is.EqualTo(""));
            var course = CompetitionCatalog.Build(def, TestData.Region);
            Assert.IsTrue(course.HasWalk);
            TestContext.WriteLine($"marche de référence : {course.WalkEstimateS / 60:F0} min");
            var m = new MissionDef { Id = def.Id, Kind = MissionKind.HikeFly, WalkFrom = def.WalkFrom, Launch = def.Launch, GatePois = def.GatePois, Preset = def.Preset };
            var rep = MissionFeasibility.Evaluate(m, TestData.Region, WingSpec.BiosS().TargetGlide);
            Assert.IsTrue(rep.Feasible, "la course se vole avec la voile de référence après la marche");
        }

        [Test]
        public void HalfTheAisPassTheFirstFlightGateAfterTheirWalk()   // 6 graines × (confirmé, expert) × 5 IA
        {
            var def = CompetitionCatalog.Find("montee_soaring");
            var course = CompetitionCatalog.Build(def, TestData.Region);
            int passed = 0, total = 0;
            foreach (var lvl in new[] { AiLevel.Confirmed, AiLevel.Expert })
                for (int seed = 1; seed <= 6; seed++)
                {
                    var run = new CompetitionRun(CompetitionKind.Race, course, World(def, seed), CompetitionCatalog.Roster(def, lvl, (ulong)seed), null)
                    { FullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
                    run.Begin();
                    for (int i = 0; i < 900 * 120 && run.Phase != RunPhase.Finished; i++)
                    {
                        run.Step(Dt, i * Dt, null, course.Start);
                        if (run.Entrants.Where(x => !x.IsPlayer).All(x => x.GatesPassed >= 1 || x.Ended)) break;
                    }
                    foreach (var x in run.Entrants.Where(x => !x.IsPlayer))
                    {
                        total++;
                        if (x.GatesPassed >= 1) passed++;
                        Assert.That(x.WalkS, Is.GreaterThan(0), "chaque IA a marché avant de voler");
                    }
                }
            TestContext.WriteLine($"première balise en vol : {passed} / {total}");
            Assert.That(passed, Is.GreaterThanOrEqualTo(total / 2));
        }

        [Test]
        public void TheSoaringClimbEndsWithALanding()   // la course finissait dès l'envol (balise de 400 m de rayon, atterrissage à 315 m)
        {
            var def = CompetitionCatalog.Find("montee_soaring");
            var course = CompetitionCatalog.Build(def, TestData.Region);
            Assert.IsTrue(course.LandToFinish);
            var goal = course.Gates[course.Gates.Count - 1];
            foreach (var lvl in new[] { AiLevel.Beginner, AiLevel.Confirmed, AiLevel.Expert })
            {
                int arrived = 0, total = 0;
                for (int seed = 1; seed <= 8; seed++)
                {
                    var run = new CompetitionRun(CompetitionKind.Race, course, World(def, seed), CompetitionCatalog.Roster(def, lvl, (ulong)seed), null)
                    { FullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
                    run.Begin();
                    for (int i = 0; i < 1800 * 120 && run.Phase != RunPhase.Finished; i++) run.Step(Dt, i * Dt, null, course.Start);
                    foreach (var x in run.Entrants)
                    {
                        total++;
                        float d = TaskRules.Horizontal(x.Position.X, x.Position.Z, goal.X, goal.Z);
                        TestContext.WriteLine($"{lvl} {seed} {x.Name} : {(x.Finished ? "arrivée" : "hors course")}, fini {x.Ended}, à {d:F0} m, vol {x.ShownEndS - x.WalkS:F0} s");
                        if (!x.Finished) continue;
                        arrived++;
                        Assert.IsTrue(x.Landed, "arriver, c'est se poser");
                        Assert.That(d, Is.LessThanOrEqualTo(def.FinishLandingM));
                        Assert.That(x.FinishS - x.WalkS, Is.GreaterThan(20.0), "un vrai vol");
                    }
                }
                TestContext.WriteLine($"{lvl} : {arrived} / {total} arrivés");
                Assert.That(arrived, Is.GreaterThanOrEqualTo(total * 7 / 10), lvl + " : la plupart se posent à l'arrivée");
            }
        }

        [Test]
        public void AiTimesIncludeTheirWalk()   // l'arrivée d'une IA = vol simulé + marche estimée
        {
            var def = CompetitionCatalog.Find("montee_soaring");
            var course = CompetitionCatalog.Build(def, TestData.Region);
            var run = new CompetitionRun(CompetitionKind.Race, course, World(def, 3), CompetitionCatalog.Roster(def, AiLevel.Expert, 3), null)
            { FullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
            run.Begin();
            for (int i = 0; i < (int)def.TimeLimitS * 120 && run.Phase != RunPhase.Finished; i++)
            {
                run.Step(Dt, i * Dt, null, course.Start);
                if (run.Entrants.All(x => x.Finished || x.Ended)) break;
            }
            foreach (var x in run.Entrants.Where(x => x.Finished))
                Assert.That(x.FinishS, Is.GreaterThanOrEqualTo(x.WalkS), x.Name + " : arrivée après sa marche");
        }

        [Test]
        public void LiveRankingNeverShowsAnArrivalBeforeItsTime()   // recette du 24/12/2026 : les temps d'arrivée s'affichaient dès le départ
        {
            var def = CompetitionCatalog.Find("montee_soaring");
            var course = CompetitionCatalog.Build(def, TestData.Region);
            var run = new CompetitionRun(CompetitionKind.Race, course, World(def, 3), CompetitionCatalog.Roster(def, AiLevel.Expert, 3), "Vous")
            { FullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
            run.Begin();
            var walker = new Vector3(course.WalkX - 1500f, 0f, course.WalkZ);
            var seen = new System.Collections.Generic.HashSet<StandingStatus>();
            int early = 0;
            for (int i = 0; i < ((int)def.TimeLimitS + 10) * 120 && run.Phase != RunPhase.Finished; i++)
            {
                run.StepWalk(Dt, i * Dt, walker, walker);
                if (i % 600 != 0 || run.Phase != RunPhase.Running) continue;
                var rows = run.Ranking();
                Assert.AreEqual(6, rows.Count);
                foreach (var s in rows)
                {
                    if (s.Entrant.IsPlayer) { Assert.AreEqual(StandingStatus.Walking, s.Status, "le joueur n'a pas décollé"); continue; }
                    seen.Add(s.Status);
                    if (run.RaceS < s.Entrant.WalkS) { Assert.AreEqual(StandingStatus.Walking, s.Status, s.Entrant.Name + " marche encore"); Assert.AreEqual(0, run.ShownGates(s.Entrant)); }
                    if (s.Entrant.Finished && run.RaceS < s.Entrant.FinishS) { early++; Assert.That(s.Status, Is.Not.EqualTo(StandingStatus.Finished)); Assert.IsNaN(s.Value); }
                    if (s.Status == StandingStatus.Finished) Assert.That(s.Value, Is.LessThanOrEqualTo(run.RaceS));
                }
            }
            Assert.That(early, Is.GreaterThan(0), "le cas du défaut est bien passé");
            Assert.That(seen, Does.Contain(StandingStatus.Walking));
            Assert.That(seen, Does.Contain(StandingStatus.Flying));
            Assert.That(seen, Does.Contain(StandingStatus.Finished));
            Assert.AreEqual(RunPhase.Finished, run.Phase);
            foreach (var s in run.Ranking().Where(s => s.Entrant.Finished)) Assert.AreEqual(s.Entrant.FinishS, s.Value, "résultat final inchangé");
        }

        [Test]
        public void ThePlayerMustWalkToTheTakeOffBeforeFlying()   // le joueur est dans la manche, mais n'est « arrivé » qu'au décollage
        {
            var def = CompetitionCatalog.Find("montee_soaring");
            var course = CompetitionCatalog.Build(def, TestData.Region);
            var run = new CompetitionRun(CompetitionKind.Race, course, World(def, 2), CompetitionCatalog.Roster(def, AiLevel.Confirmed, 2), "Vous")
            { FullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
            run.Begin();
            var far = new Vector3(course.WalkX - 300f, 0f, course.WalkZ);
            for (int i = 0; i < 600; i++) run.StepWalk(Dt, i * Dt, far, far);   // compte à rebours (5 s), puis 0 s de marche utile
            Assert.AreEqual(RunPhase.Running, run.Phase);
            Assert.IsFalse(run.Entrants[0].Walked, "300 m du décollage : pas encore arrivé");
            var at = new Vector3(course.WalkX, 0f, course.WalkZ);
            run.StepWalk(Dt, 6.0, at, at);
            Assert.IsTrue(run.Entrants[0].Walked, "arrivé au décollage désigné");
        }
    }
}
