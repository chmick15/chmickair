using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Retours de vol 10/12, § 5 : hauteur minimale par étape de leçon. Sous la hauteur, l'étape n'est ni déclenchée ni validée et la
// leçon dit « remonte d'abord » ; la hauteur requise est lisible au brief.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class LessonHeightTests
    {
        const float Dt = 1f / 120f;

        static Paraglider At(float agl)
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, agl, 0f), 0f);
            return pg;
        }

        [Test]
        public void StepBelowItsHeightWaitsAndTellsThePilotWithoutEntering()
        {
            bool entered = false, done = false;
            var step = new LessonStep { TextKey = "X", MinAglM = 100f, Enter = pg => entered = true, Done = (pg, dt) => done = true };
            var task = new LessonTask(new[] { step }, false);
            var low = At(30f);
            task.Update(low, Dt);
            Assert.IsTrue(task.NeedHeight, "trop bas : « remonte d'abord »");
            Assert.AreEqual(100f, task.NeedHeightM);
            Assert.That(task.NeedHeightNowM, Is.InRange(25f, 32f));
            Assert.IsFalse(entered, "l'action de l'étape (fermeture provoquée…) n'est pas déclenchée");
            Assert.IsFalse(done);
            Assert.AreEqual(0, task.Index);
            var high = At(150f);
            task.Update(high, Dt);
            Assert.IsFalse(task.NeedHeight);
            Assert.IsTrue(entered);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status);
        }

        [Test]
        public void StepStaysArmedOnceTheHeightWasReached()
        {
            int calls = 0;
            var step = new LessonStep { TextKey = "X", MinAglM = 100f, Done = (pg, dt) => ++calls >= 3 };
            var task = new LessonTask(new[] { step }, false);
            task.Update(At(150f), Dt);
            Assert.AreEqual(1, calls);
            task.Update(At(60f), Dt);   // une figure fait perdre de la hauteur : pas de retour en arrière
            Assert.IsFalse(task.NeedHeight);
            Assert.AreEqual(2, calls);
        }

        [Test]
        public void GroundStepsAreNeverGated()
        {
            var step = new LessonStep { TextKey = "X", MinAglM = 100f, Done = (pg, dt) => true };
            var task = new LessonTask(new[] { step }, false);
            var pg0 = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere());
            task.Update(pg0, Dt);   // pas en vol : la contrainte ne s'applique pas
            Assert.IsFalse(task.NeedHeight);
        }

        static IEnumerable<LessonTask> AllTasks()
        {
            var region = TestData.Region;
            foreach (var d in LessonCatalog.All())
                yield return LessonCatalog.Build(d, LessonCatalog.LandingOf(d, region) is Poi p ? new Vector2(p.X, p.Z) : (Vector2?)null, LessonCatalog.PointsOf(d, region));
            foreach (var e in StageCatalog.All())
                yield return StageCatalog.Build(e, StageCatalog.LandingOf(e, region), StageCatalog.PointsOf(e, region), StageCatalog.SiteOf(e, region));
        }

        [Test]
        public void EveryHeightKeyMatchesARealStepAndIsAboveTheAcroFloor()
        {
            var keys = new HashSet<string>();
            foreach (var t in AllTasks()) foreach (var s in t.Steps) keys.Add(s.TextKey);
            foreach (var k in LessonHeights.Keys)
            {
                Assert.IsTrue(keys.Contains(k), "clé inconnue (faute de frappe ?) : " + k);
                float m = LessonHeights.ForStep(k);
                if (k == "ST_SIV7_DEPLOY") Assert.AreEqual(RescueChute.MinDeployHeightM, m, "secours : sa hauteur d'ouverture");
                else Assert.GreaterOrEqual(m, LessonCatalog.AcroMinAglM + 30f, k + " : 30 m au moins au-dessus du seuil « trop bas »");
            }
        }

        [Test]
        public void StepsAreSetOnRealLessons()
        {
            Assert.AreEqual(0f, LessonHeights.RequiredFor(LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "prevol"))), "pré-vol : aucune hauteur");
            Assert.AreEqual(LessonHeights.CollapseM, LessonHeights.RequiredFor(LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "siv_asym"))));
            Assert.AreEqual(LessonHeights.EarsM, LessonHeights.RequiredFor(LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "descente"))));
            Assert.AreEqual(LessonHeights.FigureM, LessonHeights.RequiredFor(LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "acro"))));
            var siv = LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "siv_frontale"));
            bool found = false;
            foreach (var s in siv.Steps) if (s.TextKey == "LS_SIV_FRONT") { found = true; Assert.AreEqual(LessonHeights.CollapseM, s.MinAglM); }
            Assert.IsTrue(found);
        }

        [Test]
        public void ProvokedCollapseWaitsForTheHeight()
        {
            var d = LessonCatalog.All().Find(x => x.Id == "siv_asym");
            var task = LessonCatalog.Build(d);
            // On saute aux étapes de fermeture : le pilote est à 40 m, la fermeture ne doit pas être provoquée.
            var pg = At(40f);
            var steps = new List<LessonStep>(task.Steps);
            int collapseIdx = steps.FindIndex(s => s.TextKey == "LS_SIV_ASYM");
            var only = new LessonTask(new[] { steps[collapseIdx] }, false);
            for (int i = 0; i < 240; i++) { only.Update(pg, Dt); pg.Step(Dt); }
            Assert.IsTrue(only.NeedHeight);
            Assert.AreEqual(0f, pg.CollapsedFraction, 1e-4f, "pas de fermeture provoquée trop bas");
        }
    }
}
