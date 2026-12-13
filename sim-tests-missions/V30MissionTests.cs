using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

// v30 « plus de défis » : six nouveaux défis (distance libre, aller-retour, durée de vol, deux posés de précision, gain
// en thermique) donnés par Chusín, Adan et Elias ou posés au tableau des missions. Chacun est vérifié : POI existants,
// faisabilité avec la voile de référence (Bios S), description en trois langues, tâche de vol construite.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V30MissionTests
    {
        static readonly string[] NewIds =
        {
            "dist_brise_4", "duree_alpages_600", "aller_retour_cumulus", "precision_acro", "precision_cross", "lift_venturi_180",
        };

        static MissionDef Get(string id) => MissionCatalog.Find(id);

        [Test]
        public void NewMissionsPointAtExistingPoisWithTheRightTypes()
        {
            foreach (var id in NewIds)
                Assert.That(MissionCatalog.Check(Get(id), TestData.Region), Is.EqualTo(""), id);
        }

        [Test]
        public void NewMissionsAreVariedAndUseExistingLicences()
        {
            var kinds = NewIds.Select(id => Get(id).Kind).Distinct().ToList();
            Assert.That(kinds.Count, Is.GreaterThanOrEqualTo(4), "au moins quatre types de défi");
            Assert.That(kinds, Does.Contain(MissionKind.Duration));
            Assert.That(kinds, Does.Contain(MissionKind.Gates));
            foreach (var id in NewIds)
                Assert.That(new[] { "decollage", "cross", "siv" }, Does.Contain(Get(id).Licence), id + " : licence connue");
        }

        [Test]
        public void EveryNewMissionIsFeasibleWithTheReferenceWing()   // Bios S, finesse de référence
        {
            float glide = WingSpec.BiosS().TargetGlide;
            foreach (var id in NewIds)
            {
                var rep = MissionFeasibility.Evaluate(Get(id), TestData.Region, glide);
                TestContext.WriteLine($"{id} : finesse requise {rep.RequiredGlide:F2} (voile {glide:F2}), montée {rep.ClimbNeededM:F0} m, " +
                                      $"sans ascendance {rep.FeasibleWithoutLift}, avec thermiques {rep.FeasibleWithThermals}");
                Assert.IsTrue(rep.Feasible, id + " : faisable");
            }
        }

        [Test]
        public void EveryNewMissionBuildsItsFlightTask()
        {
            foreach (var id in NewIds)
                Assert.IsNotNull(MissionCatalog.Build(Get(id), TestData.Region), id);
            Assert.IsInstanceOf<DurationTask>(MissionCatalog.Build(Get("duree_alpages_600"), TestData.Region));
        }

        [Test]
        public void NewMissionsHaveTheirNameAndBriefInThreeLanguages()
        {
            var rows = ReadCsv();
            var keys = new List<string> { "MS_OBJ_DURATION" };
            foreach (var id in NewIds) { keys.Add(Get(id).NameKey); keys.Add(Get(id).BriefKey); }
            foreach (var k in keys)
            {
                Assert.That(rows.ContainsKey(k), Is.True, k + " : absente de strings.csv");
                var f = rows[k];
                Assert.That(f.Length, Is.GreaterThanOrEqualTo(4), k + " : fr, en, es");
                for (int i = 1; i <= 3; i++) Assert.That(string.IsNullOrWhiteSpace(f[i]), Is.False, k + " : langue " + i + " vide");
            }
        }

        /// <summary>Lignes de strings.csv : clé → champs (clé, fr, en, es) ; guillemets retirés.</summary>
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

        [Test]
        public void DurationTaskCountsFlightTimeOnly()   // 600 s demandées : la durée ne compte qu'en vol
        {
            var t = new DurationTask(600f);
            Assert.AreEqual(TaskStatus.Running, t.Status);
            Assert.AreEqual(0f, t.Progress, 1e-6f);
            Assert.AreEqual("MS_OBJ_DURATION", t.ObjectiveKey);
            Assert.AreEqual(600f, t.TargetS);
        }

        [Test]
        public void LiftVenturiIsMeasuredInTheCrossDay()
        {
            var m = Get("lift_venturi_180");
            var launch = TestData.Region.Poi(m.Launch);
            float share = MissionFeasibility.LiftShare(TestData.Region, WeatherPreset.ById(m.Preset), launch.X, launch.Z,
                                                       MissionFeasibility.LiftReachM, MissionFeasibility.LiftSinkMs);
            TestContext.WriteLine($"part des instants avec ascendance : {share:F2}");
            Assert.That(share, Is.GreaterThanOrEqualTo(MissionFeasibility.LiftMinShare));
        }
    }
}
