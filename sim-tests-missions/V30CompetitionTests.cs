using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// v30 « plus de compétitions » : trois compétitions de plus, sur trois sites différents (Speedfly, Acro du Lac, Venturi).
// Course aux balises courte en thermique (Tour des Prés), précision d'atterrissage en série (Acro), course multi-balises
// (Tour des crêtes). Critères : balises atteignables (sous le départ), au moins la moitié des IA passent la première balise
// (ou se posent, en précision) sur six graines × niveaux confirmé et expert, et la manche reste faisable avec la voile de
// référence (MissionFeasibility).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V30CompetitionTests
    {
        const float Dt = 1f / 120f;
        static readonly string[] NewIds = { "tour_des_pres", "precision_acro_serie", "tour_des_cretes" };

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
        public void NewCompetitionsAreWellFormedOnThreeOtherSites()
        {
            foreach (var id in NewIds)
            {
                var def = CompetitionCatalog.Find(id);
                Assert.IsNotNull(def, id);
                Assert.That(CompetitionCatalog.Check(def, TestData.Region), Is.EqualTo(""), id);
                Assert.That(def.NamesOverride, Is.Not.Null.And.Length.EqualTo(5), id + " : cinq IA nommées");
                Assert.AreEqual(5, def.NamesOverride.Distinct().Count(), id + " : noms distincts");
                Assert.That(new[] { "decollage", "cross", "siv" }, Does.Contain(def.Licence), id + " : licence connue");
            }
            var launches = NewIds.Select(id => CompetitionCatalog.Find(id).Launch).Distinct().ToList();
            Assert.AreEqual(3, launches.Count, "trois sites différents");
        }

        [Test]
        public void EveryNewRaceGateIsBelowTheStartAndInReach()   // pas de balise au sol au-dessus du départ (erreur de la course longue, v29)
        {
            foreach (var id in NewIds.Where(i => CompetitionCatalog.Find(i).Kind == CompetitionKind.Race))
            {
                var def = CompetitionCatalog.Find(id);
                var course = CompetitionCatalog.Build(def, TestData.Region);
                foreach (var g in course.Gates)
                {
                    float ground = TestData.Region.GroundAt(g.X, g.Z);
                    TestContext.WriteLine($"{id} : balise à {ground:F0} m au sol, départ à {course.Start.Y:F0} m");
                    Assert.That(ground, Is.LessThan(course.Start.Y - 50f), id + " : balise sous le départ");
                    Assert.That(ground, Is.LessThan(course.CeilingM), id + " : balise sous le plafond");
                }
            }
        }

        [Test]
        public void NewRacesHaveTheirFirstGateReachedByHalfTheAis()   // 6 graines × (confirmé, expert) × 5 IA
        {
            foreach (var id in NewIds.Where(i => CompetitionCatalog.Find(i).Kind == CompetitionKind.Race))
            {
                var def = CompetitionCatalog.Find(id);
                Assert.That(CompetitionCatalog.Check(def, TestData.Region), Is.EqualTo(""), id);
                var course = CompetitionCatalog.Build(def, TestData.Region);
                int passed = 0, total = 0;
                foreach (var lvl in new[] { AiLevel.Confirmed, AiLevel.Expert })
                {
                    for (int seed = 1; seed <= 6; seed++)
                    {
                        var run = new CompetitionRun(CompetitionKind.Race, course, World(def, seed),
                                                     CompetitionCatalog.Roster(def, lvl, (ulong)seed), null)
                        { FullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
                        run.Begin();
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
                        TestContext.WriteLine($"{id} {lvl} graine {seed} : " + string.Join(" ", run.Entrants.Where(x => !x.IsPlayer).Select(e =>
                            $"{e.Name}={(e.GatesPassed >= 1 ? "B1" : e.Ended ? "posé" : "vol")}")));
                    }
                }
                TestContext.WriteLine($"{id} : balise 1 : {passed} / {total}");
                Assert.That(passed, Is.GreaterThanOrEqualTo(total / 2), id + " : au moins la moitié des IA passent la balise 1");
            }
        }

        [Test]
        public void NewPrecisionSeriesHasHalfTheAisLanding()   // précision en série : les IA se posent dans chaque manche
        {
            var def = CompetitionCatalog.Find("precision_acro_serie");
            var course = CompetitionCatalog.Build(def, TestData.Region);
            int landed = 0, total = 0;
            foreach (var lvl in new[] { AiLevel.Confirmed, AiLevel.Expert })
            {
                for (int seed = 1; seed <= 6; seed++)
                {
                    var run = new CompetitionRun(CompetitionKind.Precision, course, World(def, seed),
                                                 CompetitionCatalog.Roster(def, lvl, (ulong)seed), null, def.Rounds)
                    { PrecisionFullRadiusM = 0f, TimeLimitS = def.TimeLimitS };
                    run.Begin();
                    for (int i = 0; i < (int)((def.TimeLimitS + 120f) * def.Rounds * 120) && run.Phase != RunPhase.Finished; i++)
                        run.Step(Dt, i * Dt, null, course.Start);
                    foreach (var e in run.Entrants.Where(x => !x.IsPlayer))
                    {
                        total += def.Rounds;
                        landed += e.RoundLanded.Count(l => l);
                    }
                    TestContext.WriteLine($"précision {lvl} graine {seed} : posés {run.Entrants.Where(x => !x.IsPlayer).Sum(e => e.RoundLanded.Count(l => l))} / {5 * def.Rounds}");
                }
            }
            TestContext.WriteLine($"précision en série : posés {landed} / {total}");
            Assert.That(landed, Is.GreaterThanOrEqualTo(total / 2), "au moins la moitié des posés des IA sur les trois manches");
        }

        [Test]
        public void NewCompetitionsAreFlyableWithTheReferenceWing()   // faisabilité estimée (Bios S), comme la course longue
        {
            float glide = WingSpec.BiosS().TargetGlide;
            foreach (var id in NewIds)
            {
                var def = CompetitionCatalog.Find(id);
                MissionDef m;
                if (def.Kind == CompetitionKind.Precision)
                    m = new MissionDef { Id = id, Kind = MissionKind.Precision, Launch = def.Launch, Target = def.Target, Preset = def.Preset };
                else
                    m = new MissionDef { Id = id, Kind = MissionKind.Gates, Launch = def.Launch, GatePois = def.GatePois, Preset = def.Preset };
                var rep = MissionFeasibility.Evaluate(m, TestData.Region, glide);
                TestContext.WriteLine($"{id} : finesse requise {rep.RequiredGlide:F2} (voile {glide:F2}), montée {rep.ClimbNeededM:F0} m, " +
                                      $"sans ascendance {rep.FeasibleWithoutLift}, avec thermiques {rep.FeasibleWithThermals}");
                Assert.IsTrue(rep.Feasible, id + " : faisable");
            }
        }
    }
}
