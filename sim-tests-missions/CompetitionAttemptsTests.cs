using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// Compétitions, v18 : essais d'une inscription, graine par essai (météo et IA), records et pièces par niveau d'IA
// (×1, ×1,5, ×2), migration des sauvegardes v17, et dispersion réelle des posés des IA selon leur niveau.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class CompetitionAttemptsTests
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
        public void AttemptSeedChangesWithTheAttemptAndTheLevelButNotAcrossCalls()
        {
            int a1 = CompetitionCatalog.AttemptSeed("precision_soaring", AiLevel.Confirmed, 1);
            int a2 = CompetitionCatalog.AttemptSeed("precision_soaring", AiLevel.Confirmed, 2);
            Assert.AreNotEqual(a1, a2, "un essai de plus, une autre graine");
            Assert.AreEqual(a1, CompetitionCatalog.AttemptSeed("precision_soaring", AiLevel.Confirmed, 1), "déterministe (tests)");
            Assert.AreNotEqual(a1, CompetitionCatalog.AttemptSeed("precision_soaring", AiLevel.Expert, 1), "le niveau change la graine");
            Assert.AreNotEqual(a1, CompetitionCatalog.AttemptSeed("course_alpages", AiLevel.Confirmed, 1), "la compétition aussi");
            var seeds = Enumerable.Range(1, 20).Select(n => CompetitionCatalog.AttemptSeed("distance_libre", AiLevel.Beginner, n)).ToList();
            Assert.AreEqual(20, seeds.Distinct().Count(), "vingt essais, vingt graines");
            Assert.IsTrue(seeds.All(s => s > 0), "graines positives");
        }

        [Test]
        public void LevelMultipliesThePrizesAndRecordsStayPerLevel()
        {
            Assert.AreEqual(1, CompetitionCatalog.LevelMultTenths(AiLevel.Beginner) / 10);
            Assert.AreEqual(30, CompetitionCatalog.LevelPrizeFor(1, 1, AiLevel.Beginner), "débutant : table ×1");
            Assert.AreEqual(45, CompetitionCatalog.LevelPrizeFor(1, 1, AiLevel.Confirmed), "confirmé : ×1,5");
            Assert.AreEqual(60, CompetitionCatalog.LevelPrizeFor(1, 1, AiLevel.Expert), "expert : ×2");
            Assert.AreEqual(8, CompetitionCatalog.LevelPrizeFor(5, 1, AiLevel.Confirmed), "5 × 1,5 = 7,5, arrondi à 8");
            Assert.AreEqual(0, CompetitionCatalog.LevelPrizeFor(9, 1, AiLevel.Expert), "hors podium : rien");

            var p = new CompetitionProgress(new Dictionary<string, object>());
            Assert.AreEqual(45, p.Record("course_alpages", 1, 1, AiLevel.Confirmed), "premier 1er rang, confirmé : 45");
            Assert.AreEqual(0, p.BestRank("course_alpages", AiLevel.Beginner), "le record débutant reste vide");
            Assert.AreEqual(30, p.Record("course_alpages", 1, 1, AiLevel.Beginner), "le débutant a son propre record : 30");
            Assert.AreEqual(60, p.Record("course_alpages", 1, 1, AiLevel.Expert), "l'expert a le sien : 60");
            Assert.AreEqual(0, p.Record("course_alpages", 1, 1, AiLevel.Confirmed), "même niveau, même rang : rien");
            Assert.AreEqual(0, p.Record("course_alpages", 3, 1, AiLevel.Confirmed), "un moins bon rang ne paie rien");
            Assert.AreEqual(1, p.BestRank("course_alpages", AiLevel.Confirmed));
            Assert.AreEqual(1, p.BestRank("course_alpages", AiLevel.Expert));
        }

        [Test]
        public void ScoreRecordsAreSeparatePerLevel()
        {
            var p = new CompetitionProgress(new Dictionary<string, object>());
            Assert.IsTrue(p.RecordScore("precision_soaring", 4.0, true, AiLevel.Expert));
            Assert.IsTrue(double.IsNaN(p.BestScore("precision_soaring", AiLevel.Beginner)), "pas de record débutant");
            Assert.AreEqual(4.0, p.BestScore("precision_soaring", AiLevel.Expert));
            Assert.IsTrue(p.RecordScore("precision_soaring", 9.0, true, AiLevel.Beginner), "un record débutant, indépendant");
            Assert.AreEqual(4.0, p.BestScore("precision_soaring", AiLevel.Expert), "le record expert n'est pas touché");
        }

        [Test]
        public void SaveFromV17ReadsItsRecordsAndRegistrationAsBeginner()
        {
            var flags = new Dictionary<string, object>
            {
                ["competitions"] = new Dictionary<string, object>
                {
                    ["course_alpages"] = new Dictionary<string, object> { ["best"] = 2.0, ["tries"] = 3.0, ["score"] = 512.0 },
                    ["_registered"] = new Dictionary<string, object> { ["distance_libre"] = true },
                },
            };
            var p = new CompetitionProgress(flags);
            Assert.AreEqual(2, p.BestRank("course_alpages"), "le record v17 vaut pour le débutant");
            Assert.AreEqual(0, p.BestRank("course_alpages", AiLevel.Expert), "pas de record expert");
            Assert.AreEqual(512.0, p.BestScore("course_alpages"));
            Assert.AreEqual(3, p.Tries("course_alpages"));
            Assert.AreEqual(1, p.Remaining("distance_libre"), "une inscription v17 vaut un essai");
            Assert.IsTrue(p.Consume("distance_libre"));
            Assert.IsFalse(p.Registered("distance_libre"));
        }

        [Test]
        public void AttemptsAreCountedAndTheOrganiserMustBeMetToRenew()
        {
            var flags = new Dictionary<string, object>();
            var p = new CompetitionProgress(flags);
            Assert.AreEqual(1, p.NextAttempt("course_alpages"));
            Assert.AreEqual(2, p.NextAttempt("course_alpages"));
            Assert.AreEqual(2, new CompetitionProgress(flags).Attempts("course_alpages"), "les départs survivent à une relecture");
            Assert.IsFalse(p.Met, "l'organisatrice n'a pas encore été rencontrée");
            p.MarkMet();
            Assert.IsTrue(new CompetitionProgress(flags).Met, "rencontrée : le renouvellement est ouvert");
        }

        [Test]
        public void PrecisionLandingSpreadFollowsTheAiLevel()   // dispersion réelle des posés : débutant ±25, confirmé ±10, expert ±3
        {
            var def = CompetitionCatalog.Find("precision_soaring");
            var course = CompetitionCatalog.Build(def, TestData.Region);
            var means = new Dictionary<AiLevel, double>();
            var maxes = new Dictionary<AiLevel, double>();
            foreach (AiLevel level in new[] { AiLevel.Beginner, AiLevel.Confirmed, AiLevel.Expert })
            {
                var d = new List<double>();
                for (int seed = 1; seed <= 4; seed++)
                {
                    int s = 40 + seed * 7 + (int)level;
                    var run = new CompetitionRun(CompetitionKind.Precision, course, RegionFlight(s, def.Preset),
                                                 CompetitionCatalog.Roster(def, level, (ulong)s), null)
                    {
                        FullRadiusM = 0f, TimeLimitS = def.TimeLimitS,
                    };
                    run.Begin();
                    for (int i = 0; i < 420 * 120 && run.Phase != RunPhase.Finished; i++) run.Step(Dt, i * Dt, null, Vector3.Zero);
                    foreach (var e in run.Entrants)
                        if (!e.IsPlayer && e.Landed && !float.IsNaN(e.DistanceM)) d.Add(e.DistanceM);
                }
                means[level] = d.Count > 0 ? d.Average() : double.NaN;
                maxes[level] = d.Count > 0 ? d.Max() : double.NaN;
                TestContext.WriteLine($"{level}: {d.Count} posés, moyenne {means[level]:F1} m, max {maxes[level]:F1} m");
            }
            Assert.That(means[AiLevel.Beginner], Is.GreaterThan(means[AiLevel.Confirmed]), "le débutant pose plus loin");
            Assert.That(means[AiLevel.Confirmed], Is.GreaterThan(means[AiLevel.Expert]), "le confirmé pose plus loin que l'expert");
            Assert.That(maxes[AiLevel.Beginner], Is.GreaterThan(10.0), "la dispersion du débutant ne s'efface pas avant le posé");
            Assert.That(maxes[AiLevel.Expert], Is.LessThan(maxes[AiLevel.Beginner] / 2), "l'expert reste dans un cercle serré");
        }

    }
}
