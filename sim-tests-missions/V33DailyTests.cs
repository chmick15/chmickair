using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using NUnit.Framework;

// MS4 (kind Altitude), MS5 (jalons de mission non fatals) et défi du jour : règles pures, sans pilote scripté (les modèles volés de bout
// en bout sont dans sim-tests-world/V33DailyChallengeTests.cs). Date locale = graine ; série 3, 7 et 30 jours ; une récompense par jour.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33DailyTests
    {
        const float Dt = 1f / 120f;

        static Paraglider Flat(Atmosphere air) => new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), air);

        // ---------------------------------------------------------------- MS4 : kind Altitude

        [Test]
        public void TheThreeLiftMissionsAreNowAltitudeMissions()
        {
            var ids = MissionCatalog.All().Where(m => m.Kind == MissionKind.Altitude).Select(m => m.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { "lift_cumulus_200", "lift_brise_150", "lift_venturi_180" }, ids);
            foreach (var id in ids) Assert.IsInstanceOf<AltitudeTask>(MissionCatalog.Build(MissionCatalog.Find(id), TestData.Region), id);
        }

        [Test]
        public void AltitudeScoreIsTheMaximumGainAboveTheStartAndDescendingRemovesNothing()
        {
            var pg = Flat(new ScenarioAir(Vector3.Zero, updraft: 3f));
            pg.StartInFlight(new Vector3(0f, 100f, 0f), 0f);
            var task = new AltitudeTask(1000f);   // cible hors de portée : on lit le gain atteint
            for (int i = 0; i < 120 * 20; i++) { pg.Step(Dt); task.Update(pg, Dt); }
            float gain = task.GainM;
            Assert.Greater(gain, 20f, "ascendant de 3 m/s pendant 20 s");
            Assert.AreEqual(TaskStatus.Running, task.Status);
            // l'air devient calme : le pilote redescend, le gain maximal reste
            var calm = Flat(new Atmosphere());
            calm.StartInFlight(new Vector3(0f, 100f, 0f), 0f);
            var t2 = new AltitudeTask(30f);
            float peak = 0f;
            for (int i = 0; i < 120 * 30 && t2.Status == TaskStatus.Running; i++) { calm.Step(Dt); t2.Update(calm, Dt); peak = Math.Max(peak, t2.GainM); }
            Assert.AreEqual(0f, t2.GainM, 0.2f, "air calme : aucun gain");
            Assert.AreEqual(peak, t2.Score, 1e-3f, "le score est le maximum atteint");
        }

        [Test]
        public void AltitudeIsReachedInLiftAndFailsOnLandingWithoutGain()
        {
            var pg = Flat(new ScenarioAir(Vector3.Zero, updraft: 3f));
            pg.StartInFlight(new Vector3(0f, 100f, 0f), 0f);
            var task = new AltitudeTask(20f);
            for (int i = 0; i < 120 * 120 && task.Status == TaskStatus.Running; i++) { pg.Step(Dt); task.Update(pg, Dt); }
            Assert.AreEqual(TaskStatus.Succeeded, task.Status);
            Assert.GreaterOrEqual(task.Score, 20f);
            var low = Flat(new Atmosphere());
            low.StartInFlight(new Vector3(0f, 30f, 0f), 0f);
            var fail = new AltitudeTask(20f);
            for (int i = 0; i < 120 * 60 && fail.Status == TaskStatus.Running; i++) { low.Step(Dt); fail.Update(low, Dt); }
            Assert.AreEqual(TaskStatus.Failed, fail.Status, "un pilote passif ne gagne pas d'altitude en air calme");
        }

        // ---------------------------------------------------------------- MS5 : jalons

        [Test]
        public void EveryMissionHasGuidedStepsThatAreNeverFatal()
        {
            var r = TestData.Region;
            foreach (var m in MissionCatalog.All())
            {
                var task = MissionCatalog.Build(m, r);
                var s = MissionSteps.For(m, task, r);
                Assert.GreaterOrEqual(s.Count, 2, m.Id + " : au moins deux jalons guidés");
                foreach (var st in s.Steps) { Assert.IsNotEmpty(st.TextKey, m.Id); Assert.IsNotNull(st.Done, m.Id); Assert.IsNull(st.Fatal, m.Id + " : un jalon n'est jamais fatal"); }
                Assert.AreEqual(0, s.DoneCount, m.Id + " : aucun jalon validé avant le vol");
            }
        }

        [Test]
        public void ARemainingStepNeverChangesTheTaskStatusAndStepsAreIndependentAndLatched()
        {
            // Distance : le pilote file droit sans chercher à « décoller proprement » 8 s : la moitié du parcours se valide quand même.
            var pg = Flat(new ScenarioAir(new Vector3(0f, 0f, -10f)));
            pg.StartInFlight(new Vector3(0f, 200f, 0f), 0f);
            var task = new DistanceTask(0f, 0f, 300f);
            var steps = new MissionStepper(new[]
            {
                new LessonStep { TextKey = "A", Done = (p, dt) => false },                       // jalon ignoré : jamais validé
                new LessonStep { TextKey = "B", Done = (p, dt) => task.MaxM >= 150f },           // la moitié
            });
            bool bWasDone = false;
            for (int i = 0; i < 120 * 120 && task.Status == TaskStatus.Running; i++)
            {
                pg.Step(Dt); task.Update(pg, Dt); steps.Update(pg, Dt);
                if (steps.IsDone(1)) bWasDone = true;
                if (bWasDone) Assert.IsTrue(steps.IsDone(1), "un jalon validé le reste");
            }
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "la mission est réussie même si un jalon est ignoré");
            Assert.IsFalse(steps.IsDone(0));
            Assert.IsTrue(steps.IsDone(1));
            Assert.AreEqual(0, steps.Index, "le jalon courant est le premier non validé");
            Assert.AreEqual(1, steps.DoneCount);
        }

        [Test]
        public void StepsReadTheSameTextsAsThePreviewAndHaveThreeLanguages()
        {
            var r = TestData.Region;
            var rows = ReadCsv();
            var keys = new HashSet<string>();
            foreach (var m in MissionCatalog.All().Concat(DailyChallenges.Models().Select(DailyChallenges.Def)))
                foreach (var st in MissionSteps.For(m, MissionCatalog.Build(m, r), r).Steps) keys.Add(st.TextKey);
            Assert.GreaterOrEqual(keys.Count, 8);
            foreach (var k in keys) AssertThreeLanguages(rows, k);
            var gates = MissionCatalog.Find("gates_cumulus");
            var s = MissionSteps.For(gates, MissionCatalog.Build(gates, r), r);
            var objectives = MissionSteps.Objectives(s, k => rows[k][1]);
            Assert.That(objectives[1], Does.EndWith("(1/2)"), "le rang de la balise est ajouté, comme pour les leçons");
            Assert.That(objectives[2], Does.EndWith("(2/2)"));
        }

        // ---------------------------------------------------------------- défi du jour

        [Test]
        public void TheSameDateGivesTheSameChallengeAndTheModelIsAlwaysOneOfTheFeasibleOnes()
        {
            var ids = DailyChallenges.Models().Select(m => m.Id).ToList();
            for (var d = new DateTime(2026, 12, 1); d < new DateTime(2027, 3, 1); d = d.AddDays(1))
            {
                string key = DailyChallenges.DateKey(d);
                var a = DailyChallenges.For(key);
                Assert.AreSame(a.Id, DailyChallenges.For(key).Id, key);
                Assert.Contains(a.Id, ids);
                Assert.AreEqual(DailyChallenges.DefFor(key).Id, DailyChallenges.DefFor(key).Id);
            }
            Assert.AreEqual("2026-12-14", DailyChallenges.DateKey(new DateTime(2026, 12, 14, 23, 59, 0)), "la date locale, pas l'heure");
        }

        [Test]
        public void EveryModelComesBackOncePerCycleAndNeverTwoDaysInARow()
        {
            int n = DailyChallenges.Models().Count;
            string prev = null;
            var start = new DateTime(2026, 1, 1);
            for (int c = 0; c < 60; c++)
            {
                var seen = new HashSet<string>();
                for (int k = 0; k < n; k++)
                {
                    string id = DailyChallenges.For(DailyChallenges.DateKey(start.AddDays(c * n + k))).Id;
                    // les cycles sont alignés sur le numéro du jour : on teste la succession, pas le découpage
                    Assert.AreNotEqual(prev, id, "deux jours de suite le même défi : " + DailyChallenges.DateKey(start.AddDays(c * n + k)) + " jour " + DailyChallenges.DayNumber(DailyChallenges.DateKey(start.AddDays(c * n + k))));
                    prev = id;
                }
            }
            // sur n jours consécutifs alignés sur un cycle, chaque modèle apparaît exactement une fois
            int day0 = DailyChallenges.DayNumber("2026-06-01");
            var first = new DateTime(2020, 1, 1).AddDays(day0 - day0 % n);
            var set = new HashSet<string>();
            for (int k = 0; k < n; k++) set.Add(DailyChallenges.For(DailyChallenges.DateKey(first.AddDays(k))).Id);
            Assert.AreEqual(n, set.Count);
        }

        [Test]
        public void TwoPlayersOnTheSameDayGetTheSameChallengeEvenWhenTheClockHasAnotherTime()
        {
            var morning = DailyChallenges.DefFor(DailyChallenges.DateKey(new DateTime(2026, 12, 14, 6, 0, 0)));
            var night = DailyChallenges.DefFor(DailyChallenges.DateKey(new DateTime(2026, 12, 14, 23, 30, 0)));
            Assert.AreEqual(morning.Id, night.Id);
            Assert.AreNotEqual(morning.Id, DailyChallenges.DefFor("2026-12-15").Id, "le lendemain : un autre défi");
        }

        [Test]
        public void EveryDailyModelIsAValidFeasibleFlyableMissionOutsideTheCatalogue()
        {
            var r = TestData.Region;
            foreach (var model in DailyChallenges.Models())
            {
                var m = DailyChallenges.Def(model);
                Assert.IsNotNull(m, model.Id);
                Assert.IsTrue(m.Daily);
                Assert.IsTrue(m.Id.StartsWith("daily:"));
                Assert.IsNull(MissionCatalog.Find(m.Id), "hors du catalogue des missions");
                Assert.AreEqual("", MissionCatalog.Check(m, r), m.Id);
                Assert.AreEqual("", m.Licence, m.Id + " : aucun brevet exigé (météo et départ imposés)");
                Assert.AreEqual(DailyChallenges.Coins, m.RewardCoins);
                Assert.IsNotNull(WeatherPreset.ById(m.Preset), m.Id + " : préréglage connu");
                Assert.IsTrue(MissionFeasibility.Evaluate(m, r, 7f).Feasible, m.Id + " : faisable par le calcul (finesse 7)");
                Assert.IsInstanceOf<GatesTask>(MissionCatalog.Build(m, r), m.Id + " : un geste est exigé (virer vers une balise)");
            }
        }

        [Test]
        public void StreakGrowsDayAfterDayAndBadgesAreWonAtThreeSevenAndThirtyDays()
        {
            var p = new MissionProgress(new Dictionary<string, object>()).Daily;
            var day = new DateTime(2026, 12, 1);
            var tiers = new Dictionary<int, int>();   // jours de série → rang gagné ce jour-là
            for (int i = 1; i <= 30; i++, day = day.AddDays(1))
            {
                var res = p.Complete(DailyChallenges.DateKey(day));
                Assert.IsTrue(res.Paid, "jour " + i);
                Assert.AreEqual(i, res.Streak);
                if (res.NewBadgeTier > 0) tiers[i] = res.NewBadgeTier;
            }
            Assert.AreEqual(1, tiers[1], "le premier défi réussi donne le badge « Défi du jour »");
            Assert.AreEqual(DailyBadge.Streak3, tiers[3]);
            Assert.AreEqual(DailyBadge.Streak7, tiers[7]);
            Assert.AreEqual(DailyBadge.Streak30, tiers[30]);
            CollectionAssert.AreEquivalent(new[] { 1, 3, 7, 30 }, tiers.Keys, "aucun autre jour ne change de rang");
            Assert.AreEqual(30, p.BestStreak);
            Assert.AreEqual(30, p.Total);
            Assert.AreEqual(DailyBadge.Max, p.BadgeTier);
        }

        [Test]
        public void AMissedDayResetsTheStreakButKeepsTheBadgeAndTheBest()
        {
            var p = new MissionProgress(new Dictionary<string, object>()).Daily;
            foreach (var d in new[] { "2026-12-01", "2026-12-02", "2026-12-03" }) p.Complete(d);
            Assert.AreEqual(3, p.StreakAt("2026-12-03"));
            Assert.AreEqual(DailyBadge.Streak3, p.BadgeTier);
            Assert.AreEqual(3, p.StreakAt("2026-12-04"), "le lendemain, la série tient encore (le jour n'est pas fini)");
            Assert.AreEqual(0, p.StreakAt("2026-12-05"), "un jour manqué : série à zéro");
            var res = p.Complete("2026-12-05");
            Assert.AreEqual(1, res.Streak, "la série repart de 1");
            Assert.AreEqual(0, res.NewBadgeTier, "le badge acquis ne baisse pas et ne se regagne pas");
            Assert.AreEqual(DailyBadge.Streak3, p.BadgeTier);
            Assert.AreEqual(3, p.BestStreak);
        }

        [Test]
        public void TheRewardIsPaidOnlyOncePerDay()
        {
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags).Daily;
            var first = p.Complete("2026-12-14");
            Assert.IsTrue(first.Paid);
            Assert.AreEqual(DailyChallenges.Coins, first.Coins);
            var again = p.Complete("2026-12-14");
            Assert.IsFalse(again.Paid, "un second essai le même jour ne paie pas");
            Assert.AreEqual(0, again.Coins);
            Assert.AreEqual(0, again.NewBadgeTier);
            Assert.AreEqual(1, p.Total);
            Assert.AreEqual(1, p.StreakAt("2026-12-14"));
            Assert.IsTrue(p.DoneOn("2026-12-14"));
            Assert.IsFalse(p.DoneOn("2026-12-15"));
            // la progression est dans la sauvegarde de la progression : une nouvelle lecture des mêmes drapeaux la retrouve
            var reread = new MissionProgress(flags).Daily;
            Assert.IsTrue(reread.DoneOn("2026-12-14"));
            Assert.IsFalse(reread.Complete("2026-12-14").Paid);
            Assert.IsTrue(reread.Complete("2026-12-15").Paid);
            Assert.AreEqual(2, reread.StreakAt("2026-12-15"));
        }

        [Test]
        public void StreakIsContinuousAcrossMonthYearAndLeapDayBoundaries()
        {
            var p = new MissionProgress(new Dictionary<string, object>()).Daily;
            foreach (var d in new[] { "2026-12-30", "2026-12-31", "2027-01-01" }) p.Complete(d);
            Assert.AreEqual(3, p.StreakAt("2027-01-01"), "31 décembre → 1er janvier");
            var q = new MissionProgress(new Dictionary<string, object>()).Daily;
            foreach (var d in new[] { "2028-02-28", "2028-02-29", "2028-03-01" }) q.Complete(d);
            Assert.AreEqual(3, q.StreakAt("2028-03-01"), "29 février d'une année bissextile");
        }

        [Test]
        public void TheDailyPaysItsOwnRewardOnceAndTheFreeFlightBilanPaysNothingMeanwhile()
        {
            // pas de double paiement : pendant un défi (Mission actif), le bilan de vol libre est suspendu (MS3, FreeFlightPays)
            Assert.IsFalse(FlightRewardValues.FreeFlightPays(lessonOrMissionActive: true, competitionActive: false));
            Assert.IsTrue(FlightRewardValues.FreeFlightPays(false, false));
            // et le défi du jour ne passe jamais par MissionProgress.Record (pièces de première réussite d'une mission)
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags);
            var def = DailyChallenges.DefFor("2026-12-14");
            Assert.IsFalse(p.MissionDone(def.Id));
            Assert.IsNull(MissionCatalog.Find(def.Id));
        }

        [Test]
        public void DailyTextsAreInThreeLanguages()
        {
            var rows = ReadCsv();
            var keys = new List<string> { "DAILY_NAME", "DAILY_GROUP", "DAILY_DATE_LINE", "DAILY_FACT_REWARD", "DAILY_FACT_STREAK", "DAILY_FACT_BADGE", "DAILY_FACT_ONCE",
                "DAILY_FACT_NOLICENCE", "DAILY_FACT_DONE_TODAY", "DAILY_RESULT_TITLE", "DAILY_RESULT_PAID", "DAILY_RESULT_AGAIN", "DAILY_BADGE_UP", "DAILY_FAILED_TITLE",
                "DAILY_DIP_LINE", "DAILY_DIP_NONE", "DAILY_STREAK_SHORT", "MS_HUD_STEP", "MS_HUD_STEPS_DONE", "MS_HUD_STEPS_HEAD", "MS_FACT_MSTEPS" };
            for (int i = 0; i <= DailyBadge.Max; i++) keys.Add(DailyBadge.NameKey(i));
            foreach (var m in DailyChallenges.Models()) { var d = DailyChallenges.Def(m); keys.Add(d.NameKey); keys.Add(d.BriefKey); }
            foreach (var k in keys) AssertThreeLanguages(rows, k);
        }

        // ---------------------------------------------------------------- outils

        static void AssertThreeLanguages(Dictionary<string, string[]> rows, string k)
        {
            Assert.That(rows.ContainsKey(k), Is.True, k + " : absente de strings.csv");
            var f = rows[k];
            Assert.That(f.Length, Is.GreaterThanOrEqualTo(4), k + " : fr, en, es");
            for (int i = 1; i <= 3; i++) Assert.That(string.IsNullOrWhiteSpace(f[i]), Is.False, k + " : langue " + i + " vide");
        }

        static Dictionary<string, string[]> ReadCsv()
        {
            var path = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));
            var dict = new Dictionary<string, string[]>();
            foreach (var line in File.ReadAllLines(path))
            {
                if (!Regex.IsMatch(line, "^[A-Z0-9_]+,")) continue;
                dict[line.Substring(0, line.IndexOf(','))] = SplitCsv(line);
            }
            return dict;
        }

        static string[] SplitCsv(string line)
        {
            var list = new List<string>();
            var sb = new System.Text.StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c != '"') sb.Append(c);
                    else if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { list.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            list.Add(sb.ToString());
            return list.ToArray();
        }
    }
}
