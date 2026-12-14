using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// Lot V33-LECONS (demande client du 2026-12-08) : trois parcours de leçons ajoutés après le cursus (index 35 à 49) :
// compléments du cursus (arrondi, tuer et plier), acro au-dessus du lac (6 leçons), speedfly avec la Cometa 1 (7 leçons).
// Structure, déblocage dans le parcours, textes, conseils de reprise ; puis chaque leçon jouée par un pilote scripté (mêmes
// commandes que le clavier) dans le modèle de vol réel : une réussite ET un échec par leçon.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33LeconsTests
    {
        const float Dt = 1f / 120f;

        static readonly string[] Complements = { "pf_arrondi", "pf_plier" };
        static readonly string[] AcroIds = { "acro_roulis", "acro_tangage", "acro_wingover", "acro_wingover_serie", "acro_360", "acro_abattee" };
        static readonly string[] SpeedflyIds = { "spf_gonflage", "spf_court", "spf_pente", "spf_slalom", "spf_balises", "spf_vitesse", "spf_pose" };
        static IEnumerable<string> NewIds => Complements.Concat(AcroIds).Concat(SpeedflyIds);

        static LessonDef Def(string id) => LessonCatalog.All().Find(d => d.Id == id);
        static WingSpec PlayerWing => WingSpec.BiosS();   // voile de départ du jeu (Bio S)
        static WingSpec Cometa => WingRange.SpecOf(LessonCatalog.SpeedflyWingModel, "M");

        // ------------------------------------------------------------------ structure et déblocage

        [Test]
        public void FifteenLessonsInThreeTracksAfterTheOriginalCursus()
        {
            var all = LessonCatalog.All();
            Assert.AreEqual(56, all.Count, "35 + 15 leçons + 5 figures (chantier 9) + « Choisir sa voile » (L5)");
            CollectionAssert.AreEqual(NewIds.ToArray(), all.Skip(35).Take(15).Select(d => d.Id).ToArray(), "ordre des parcours");
            CollectionAssert.AreEqual(new[] { "acro_looping", "acro_spirale", "acro_sat", "acro_helico", "acro_infinity" }, all.Skip(50).Take(5).Select(d => d.Id).ToArray(), "figures à régime, à la suite");
            Assert.AreEqual(ShopLesson.Id, all[55].Id, "« Choisir sa voile » en dernier (index 55)");
            for (int i = 0; i < all.Count; i++) Assert.AreEqual(i, all[i].Index, all[i].Id + " : index");
            CollectionAssert.AreEqual(Complements, all.Where(d => d.Tier == LessonCatalog.TierComplements).Select(d => d.Id));
            CollectionAssert.AreEqual(AcroIds.Concat(new[] { "acro_looping", "acro_spirale", "acro_sat", "acro_helico", "acro_infinity" }), all.Where(d => d.Tier == LessonCatalog.TierAcro).Select(d => d.Id));
            CollectionAssert.AreEqual(SpeedflyIds, all.Where(d => d.Tier == LessonCatalog.TierSpeedfly).Select(d => d.Id));
            foreach (var d in all.Skip(35))
            {
                Assert.AreEqual("", d.Licence, d.Id + " : pas de brevet");
                Assert.That(d.RewardCoins, Is.InRange(3, 5), d.Id + " : pièces");
                Assert.IsNotNull(WeatherPreset.ById(d.Preset), d.Id + " : préréglage");
                Assert.AreNotEqual("", LessonCatalog.TierTitleKey(d.Tier), d.Id + " : titre de parcours");
            }
            Assert.AreEqual(3, School.Diplomas(all).Count, "les trois brevets restent");
        }

        [Test]
        public void EachTrackOpensAfterItsPrerequisiteThenLessonByLesson()
        {
            var all = LessonCatalog.All();
            var p = new MissionProgress(new Dictionary<string, object>());
            foreach (var first in new[] { ("pf_arrondi", "approche"), ("acro_roulis", "siv_frontale"), ("spf_gonflage", "brevet_pilote") })
            {
                var d = School.Find(first.Item1, all);
                Assert.IsFalse(p.LessonUnlocked(d, all), first.Item1 + " : fermée avant " + first.Item2);
                Assert.AreEqual(first.Item2, School.BlockOf(d, p, all).Lesson.Id, "la raison : " + first.Item2);
                p.PassLesson(first.Item2);
                Assert.IsTrue(p.LessonUnlocked(d, all), first.Item1 + " : ouverte dès " + first.Item2 + " réussie (pas besoin de la leçon d'index précédent)");
            }
            foreach (var track in new[] { Complements, AcroIds, SpeedflyIds })
                for (int k = 1; k < track.Length; k++)
                {
                    var d = School.Find(track[k], all);
                    Assert.IsFalse(p.LessonUnlocked(d, all), track[k] + " : fermée tant que la précédente n'est pas réussie");
                    Assert.AreEqual(track[k - 1], School.BlockOf(d, p, all).Lesson.Id);
                    var offer = School.AfterPass(School.Find(track[k - 1], all), WithPassed(p, track[k - 1]), all);
                    Assert.AreEqual(track[k], offer?.LessonId, "le moniteur propose la suite du parcours");
                    Assert.IsTrue(p.LessonUnlocked(d, all));
                }
            Assert.IsNull(School.NextLesson(School.Find("av_courte", all), all), "le cursus d'origine finit toujours à l'approche courte");
            Assert.AreEqual("brevet_pilote", School.NextLesson(School.Find("approche", all), all).Id, "la chaîne d'origine ne change pas");
        }

        static MissionProgress WithPassed(MissionProgress p, string id) { p.PassLesson(id); return p; }

        [Test]
        public void EveryNewLessonHasASiteAndBuildsWithItsMarksOnTheRealRegion()
        {
            var r = TestData.Region;
            foreach (var id in NewIds)
            {
                var d = Def(id);
                var site = LessonCatalog.SiteOf(d, r);
                Assert.IsNotNull(site, id + " : lieu");
                var landing = LessonCatalog.LandingOf(d, r);
                var pts = LessonCatalog.PointsOf(d, r);
                var task = LessonCatalog.Build(d, landing == null ? (Vector2?)null : new Vector2(landing.X, landing.Z), pts);
                Assert.That(task.Count, Is.GreaterThan(1), id + " : étapes");
                Assert.That(LessonCatalog.Build(d).Count, Is.GreaterThan(0), id + " : fiche (sans repères)");
                if (id == "spf_balises") Assert.AreEqual(3, pts.Count, "trois balises du couloir");
                if (id == "spf_pose" || id == "pf_arrondi" || id == "pf_plier") Assert.IsNotNull(landing, id + " : posé visé");
            }
            Assert.IsTrue(LessonCatalog.LendsRescue(Def("acro_360")), "acro : secours prêté");
            Assert.AreEqual("chmick_cometa", LessonCatalog.LentWingModel(Def("spf_pente")), "speedfly : Cometa prêtée");
            Assert.AreEqual("", LessonCatalog.LentWingModel(Def("pf_arrondi")));
        }

        [Test]
        public void TheAcroStartIsHighAboveTheLakeShore()
        {
            var site = LessonCatalog.SiteOf(Def("acro_roulis"), TestData.Region);
            Assert.AreEqual(LessonCatalog.AcroSiteId, site.Id);
            Assert.AreEqual(150f, Def("acro_roulis").StartAglM, "150 m : de la marge au-dessus des 40 m des figures");
        }

        [Test]
        public void RetryAdviceHasACauseForEachNewFailKeyAndTheRightTopic()
        {
            Assert.AreEqual(RetryCause.Spiral, RetryAdvice.CauseOf(LessonCatalog.FailOverbank));
            Assert.AreEqual(RetryCause.Stall, RetryAdvice.CauseOf(LessonCatalog.FailStall));
            Assert.AreEqual(RetryCause.LongRun, RetryAdvice.CauseOf(LessonCatalog.FailRun));
            Assert.AreEqual(RetryCause.HardLanding, RetryAdvice.CauseOf(LessonCatalog.FailHard));
            Assert.AreEqual(RetryTopic.Acro, RetryAdvice.TopicOf(Def("acro_tangage")));
            Assert.AreEqual(RetryTopic.Speedfly, RetryAdvice.TopicOf(Def("spf_balises")));
            Assert.AreEqual(RetryTopic.Launch, RetryAdvice.TopicOf(Def("spf_court")));
            Assert.AreEqual(RetryTopic.Landing, RetryAdvice.TopicOf(Def("pf_arrondi")));
            Assert.AreEqual("V33N2_CAUSE_HARD", School.AdviceOf(LessonCatalog.FailHard), "le moniteur dit la même chose");
        }

        // ------------------------------------------------------------------ pilote scripté

        static Heightfield Slope(float deg) => LessonScenarioTests.Slope(deg);

        static LessonTask Play(string id, Paraglider pg, Action<Paraglider, LessonTask, float> drive, float maxS,
                               IList<Vector2> points = null, Vector2? landing = null)
        {
            var task = LessonCatalog.Build(Def(id), landing, points);
            float t = 0f;
            int last = -1;
            for (; t < maxS && task.Status == TaskStatus.Running; t += Dt)
            {
                drive(pg, task, t);
                pg.Step(Dt);
                task.Update(pg, Dt);
                if (task.Index != last || (Environment.GetEnvironmentVariable("V33N2_TRACE") == "1" && ((int)(t * 120f)) % 30 == 0))
                {
                    TestContext.WriteLine($"  {t,6:F1} s étape {task.Index}/{task.Count} {pg.CurrentState} z {TaskRules.PilotXZ(pg).Y:F0} v {pg.Airspeed:F1} freins {pg.BrakeLeft:F2} AGL {pg.HeightAboveGround():F1} incl {pg.LoadLeanDeg:F0} assiette {pg.LinePitchDeg:F0} vario {pg.Vario:F1}");
                    last = task.Index;
                }
            }
            var end = TaskRules.PilotXZ(pg);
            TestContext.WriteLine($"{id} : {task.Status} à {t:F1} s, étape {task.Index}/{task.Count}, échec « {task.FailKey} », fin ({end.X:F0}, {end.Y:F0}) {pg.CurrentState}");
            return task;
        }

        static void Neutral(Paraglider p)
        {
            p.RunInput = 0f; p.RaiseInput = 0f;
            p.CmdBrakeLeft = p.CmdBrakeRight = 0f;
            p.CmdSpeedbar = 0f; p.BigEars = false; p.WeightShift = 0f;
        }

        static float Temper(Paraglider pg) => SimMath.Clamp((pg.InflationRate - 0.8f) / 0.6f, 0f, 1f);

        /// <summary>Décollage : courir et tirer les A, temporiser au gonflage, courir encore les premiers mètres.</summary>
        static bool DriveLaunch(Paraglider pg)
        {
            if (pg.CurrentState == Paraglider.State.Inflating || pg.CurrentState == Paraglider.State.Ground)
            {
                pg.RunInput = 1f; pg.RaiseInput = 1f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = pg.CurrentState == Paraglider.State.Inflating ? Temper(pg) : 0f;
                return true;
            }
            if (pg.CurrentState == Paraglider.State.Flying && pg.HeightAboveGround() < Paraglider.TakeoffClimbM + 1f)
            {
                pg.RunInput = 1f; pg.RaiseInput = 1f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
                return true;
            }
            return false;
        }

        /// <summary>Acro : départ en vol au-dessus d'un sol plat (le lac), voile du joueur.</summary>
        static Paraglider AcroGlider(float agl)
        {
            var pg = new Paraglider(PlayerWing, FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, agl, 0f), 0f);
            return pg;
        }

        /// <summary>Alterne gauche / droite toutes les `halfS` secondes : `side` vaut −1 puis +1.</summary>
        static int Alt(float t, float halfS) => ((int)(t / halfS)) % 2 == 0 ? -1 : 1;

        // ------------------------------------------------------------------ acro : réussite et échec

        [Test]
        public void AcroRollIsFlownWithTheHarnessAlone()
        {
            var task = Play("acro_roulis", AcroGlider(150f), (p, k, t) => { Neutral(p); if (k.Index == 0) p.WeightShift = Alt(t, 2f); }, 90f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void AcroRollWithBrakesDoesNotCountAndTooLowFails()
        {
            var brakes = Play("acro_roulis", AcroGlider(150f), (p, k, t) => { Neutral(p); int s = Alt(t, 2f); p.WeightShift = s; if (s < 0) p.CmdBrakeLeft = 0.5f; else p.CmdBrakeRight = 0.5f; }, 25f);
            Assert.AreEqual(0, brakes.Index, "aux freins, ce n'est pas un roulis à la sellette");
            var low = Play("acro_roulis", AcroGlider(48f), (p, k, t) => { Neutral(p); p.WeightShift = Alt(t, 2f); }, 90f);
            Assert.AreEqual(TaskStatus.Failed, low.Status);
            Assert.AreEqual("LS_FAIL_LOW", low.FailKey);
        }

        [Test]
        public void AcroPitchIsPumpedThenDamped()
        {
            var task = Play("acro_tangage", AcroGlider(150f), (p, k, t) =>
            {
                Neutral(p);
                if (k.Index == 0 && Alt(t, 1.5f) < 0) p.CmdBrakeLeft = p.CmdBrakeRight = 0.5f;
            }, 90f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void AcroPitchFailsBelowFortyMetres()
        {
            var task = Play("acro_tangage", AcroGlider(46f), (p, k, t) => { Neutral(p); if (Alt(t, 1.5f) < 0) p.CmdBrakeLeft = p.CmdBrakeRight = 0.5f; }, 90f);
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual("LS_FAIL_LOW", task.FailKey);
        }

        /// <summary>Wing-over : frein et sellette du même côté, cadence `halfS` s.</summary>
        static void WingOver(Paraglider p, float t, float halfS, float brake = 0.6f)
        {
            int s = Alt(t, halfS);
            p.WeightShift = s;
            if (s < 0) p.CmdBrakeLeft = brake; else p.CmdBrakeRight = brake;
        }

        [Test]
        public void AcroWingOversAreFlownWithBrakeAndHarness()
        {
            var one = Play("acro_wingover", AcroGlider(150f), (p, k, t) => { Neutral(p); if (k.Index == 0) WingOver(p, t, 2f); }, 90f);
            Assert.AreEqual(TaskStatus.Succeeded, one.Status, one.FailKey);
            var serie = Play("acro_wingover_serie", AcroGlider(150f), (p, k, t) => { Neutral(p); if (k.Index == 0) WingOver(p, t, 2f); }, 120f);
            Assert.AreEqual(TaskStatus.Succeeded, serie.Status, serie.FailKey);
        }

        [Test]
        public void AcroWingOversWithBrakesAloneStayTooFlatAndTooSlowACadenceGoesOverTheTop()
        {
            var flat = Play("acro_wingover", AcroGlider(150f), (p, k, t) => { Neutral(p); int s = Alt(t, 2f); if (s < 0) p.CmdBrakeLeft = 0.3f; else p.CmdBrakeRight = 0.3f; }, 30f);
            Assert.AreEqual(0, flat.Index, "freins seuls, 30 % : moins de 35° d'inclinaison");
            var slow = Play("acro_wingover_serie", AcroGlider(150f), (p, k, t) => { Neutral(p); WingOver(p, t, 3f); }, 60f);
            Assert.AreEqual(TaskStatus.Failed, slow.Status, "3 s par côté : la voile part en vrille");
            Assert.That(slow.FailKey, Is.AnyOf(LessonCatalog.FailOverbank, "LS_FAIL_LOW"));
        }

        [Test]
        public void AcroTwoEngagedTurnsWithTheBrakeAloneThenACleanExit()
        {
            var task = Play("acro_360", AcroGlider(150f), (p, k, t) => { Neutral(p); if (k.Index == 0) p.CmdBrakeRight = 0.55f; }, 120f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void AcroEngagedTurnWithTheHarnessBecomesADivingSpiralAndFails()
        {
            var task = Play("acro_360", AcroGlider(150f), (p, k, t) => { Neutral(p); p.CmdBrakeRight = 0.5f; p.WeightShift = 1f; }, 60f);
            Assert.AreEqual(TaskStatus.Failed, task.Status, "sellette engagée : spirale qui pique");
            Assert.That(task.FailKey, Is.AnyOf("LS_FAIL_SPIRAL", LessonCatalog.FailOverbank));
        }

        [Test]
        public void AcroSurgeIsProvokedAndDamped()
        {
            bool released = false;
            var task = Play("acro_abattee", AcroGlider(150f), (p, k, t) =>
            {
                Neutral(p);
                if (k.Index == 0) p.CmdBrakeLeft = p.CmdBrakeRight = 0.6f;
                else if (k.Index == 1)
                {
                    // Relâché franc, puis freins à 40 % dès que la voile passe devant (8° au-dessus de l'assiette de départ).
                    if (p.LinePitchDeg > 10f) released = true;
                    if (released && p.LinePitchDeg > 4f) p.CmdBrakeLeft = p.CmdBrakeRight = 0.45f;
                }
            }, 90f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void AcroSurgeWithFullBrakesStallsAndFails()
        {
            var task = Play("acro_abattee", AcroGlider(150f), (p, k, t) => { Neutral(p); p.CmdBrakeLeft = p.CmdBrakeRight = 1f; }, 30f);
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual(LessonCatalog.FailStall, task.FailKey);
        }

        // ------------------------------------------------------------------ compléments : arrondi, tuer et plier

        static readonly Vector3 ApproachWind = new Vector3(0f, 0f, 3f);   // vent du nord, 11 km/h

        static Paraglider Approach(float agl, WingSpec spec = null)
        {
            var pg = new Paraglider(spec ?? PlayerWing, FlightBench.FlatWorld(), new ScenarioAir(ApproachWind));
            pg.StartInFlight(new Vector3(0f, agl, 0f), 0f);   // au-dessus du posé visé (l'origine), face au vent
            return pg;
        }

        /// <summary>Approche : tours au-dessus de la cible tant qu'on est au-dessus de 14 m, puis finale vers la cible et arrondi
        /// progressif.</summary>
        static void Land(Paraglider p, Vector2 target)
        {
            Neutral(p);
            float h = p.HeightAboveGround();
            if (h < 3f) { Flare(p); return; }
            var pos = TaskRules.PilotXZ(p);
            var orbit = target;
            var aim = h > 14f ? orbit : target;
            if (h > 14f && Vector2.Distance(pos, orbit) < 25f) { p.CmdBrakeRight = 0.35f; return; }
            float want = MathF.Atan2(aim.X - pos.X, -(aim.Y - pos.Y)) * 180f / MathF.PI;
            float err = TaskRules.WrapDeg(want - p.HeadingDeg);
            if (err < -6f) p.CmdBrakeLeft = 0.4f; else if (err > 6f) p.CmdBrakeRight = 0.4f;
        }

        /// <summary>Arrondi progressif (même geste que le test de l'approche) : freins de 0 à 100 % entre `fromM` (3 m ; 4 m pour la
        /// Cometa, plus rapide) et 0,4 m.</summary>
        static void Flare(Paraglider p, float fromM = 3f)
        {
            float b = SimMath.Clamp((fromM - p.HeightAboveGround()) / (fromM - 0.4f), 0f, 1f);
            if (b > 0f) p.CmdBrakeLeft = p.CmdBrakeRight = b;
        }

        [Test]
        public void FlareLessonEndsWithASoftStandingLandingInTheZone()
        {
            var task = Play("pf_arrondi", Approach(45f), (p, k, t) => Land(p, Vector2.Zero), 180f, landing: Vector2.Zero);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void FlareLessonWithoutFlareFailsAsAHardLanding()
        {
            var task = Play("pf_arrondi", Approach(45f), (p, k, t) => { Land(p, Vector2.Zero); if (p.HeightAboveGround() < 3f) Neutral(p); }, 180f, landing: Vector2.Zero);
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual(LessonCatalog.FailHard, task.FailKey);
        }

        [Test]
        public void LandKillAndFoldLesson()
        {
            var task = Play("pf_plier", Approach(25f), (p, k, t) =>
            {
                Neutral(p);
                if (k.Index == 0) Land(p, Vector2.Zero);
                else if (k.Index == 1) p.CmdBrakeLeft = p.CmdBrakeRight = 1f;   // tuer la voile
                else if (k.Index == 2 && p.CanFold) p.StartFolding();          // plier (touche I)
            }, 120f, landing: Vector2.Zero);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void LandKillAndFoldFailsWhenLandingOutsideTheZone()
        {
            var task = Play("pf_plier", Approach(25f), (p, k, t) => Land(p, new Vector2(0f, 150f)), 180f, landing: Vector2.Zero);   // posé à 150 m de la zone
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual("LS_FAIL_FAR", task.FailKey);
        }

        // ------------------------------------------------------------------ speedfly (Cometa 1)

        /// <summary>Couloir de synthèse : pente régulière de `deg` vers le nord (−z) sur `lengthM` m, puis replat (le pied du couloir).</summary>
        static Heightfield Corridor(float deg, float lengthM)
        {
            const int n = 241; const float sp = 25f, o = -3000f;
            float tan = MathF.Tan(deg * MathF.PI / 180f);
            var d = new float[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) d[j * n + i] = tan * MathF.Max(o + j * sp, -lengthM);
            return Heightfield.FromArrays(o, o, sp, n, d);
        }

        static Paraglider SlopeGlider(float deg, float wind, float lengthM = 5000f)
        {
            var pg = new Paraglider(Cometa, lengthM < 5000f ? Corridor(deg, lengthM) : Slope(deg), new ScenarioAir(new Vector3(0f, 0f, wind)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            return pg;
        }

        [Test]
        public void SpeedflyInflationReachesTheKillStepAndTheKillWorks()
        {
            var pg = SlopeGlider(20f, 1f);
            var task = Play("spf_gonflage", pg, (p, k, t) => { if (k.Index == 0) { DriveLaunch(p); return; } Neutral(p); p.RunInput = 0.2f; p.RaiseInput = 1f; }, 8f);
            Assert.AreEqual(2, task.Index, "petite voile tenue 3 s au-dessus de la tête");
            bool done = false;
            for (float t = 0f; t < 4f && !done; t += Dt)
            {
                Neutral(pg);
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 1f;
                pg.Step(Dt);
                task.Update(pg, Dt);
                done = task.Status == TaskStatus.Succeeded;
            }
            Assert.IsTrue(done, "freins à fond : la Cometa s'affale, la leçon est réussie");
        }

        [Test]
        public void SpeedflyInflationIsNotDoneWithoutRunning()
        {
            var task = Play("spf_gonflage", SlopeGlider(20f, 1f), (p, k, t) => Neutral(p), 10f);
            Assert.AreEqual(0, task.Index, "sans courir ni tirer les A, la voile reste au sol");
        }

        [Test]
        public void SpeedflyShortTakeoffAndLanding()   // pente-école réelle, préréglage « soaring », Cometa, départ du jeu (12 m en arrière)
        {
            var r = TestData.Region;
            var site = LessonCatalog.SiteOf(Def("spf_court"), r);
            var pg = new Paraglider(Cometa, r.Hf, new Weather(r, WeatherPreset.ById(Def("spf_court").Preset), 1) { Dynamic = false }) { LakeLevel = r.LakeLevel };
            float h = site.HeadingDeg * MathF.PI / 180f;
            float x = site.X - MathF.Sin(h) * 12f, z = site.Z + MathF.Cos(h) * 12f;
            pg.PrepareLaunch(new Vector3(x, r.GroundAt(x, z), z), h);
            var task = Play("spf_court", pg, (p, k, t) =>
            {
                if (k.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                Flare(p, 4f);
            }, 60f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void SpeedflyShortTakeoffFailsOnALongRunOverFlatGround()
        {
            var pg = new Paraglider(Cometa, FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("spf_court", pg, (p, k, t) => { Neutral(p); p.RunInput = 1f; p.RaiseInput = 1f; p.CmdBrakeLeft = p.CmdBrakeRight = 0.1f; }, 40f);
            Assert.AreEqual(TaskStatus.Failed, task.Status, "sans pente ni vent, la Cometa ne décolle pas en 45 m");
            Assert.AreEqual(LessonCatalog.FailRun, task.FailKey);
        }

        // Couloir : pente régulière de 27° (relief moyen du Couloir du Speedfly), cap 0, vent faible de face.
        const float CouloirDeg = 27f;

        [Test]
        public void SpeedflyFollowsTheSlopeLow()
        {
            var task = Play("spf_pente", SlopeGlider(CouloirDeg, 1f), (p, k, t) =>
            {
                if (k.Index == 0 && DriveLaunch(p)) return;
                Neutral(p);
                bool high = p.HeightAboveGround() > 10f;   // oreilles et accélérateur pour rester près de la pente
                p.BigEars = high; p.CmdSpeedbar = high ? 1f : 0f;
            }, 120f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void SpeedflyFollowingTheSlopeTooHighDoesNotCount()
        {
            var pg = new Paraglider(Cometa, FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 200f, 0f), 0f);
            var task = Play("spf_pente", pg, (p, k, t) => Neutral(p), 30f);
            Assert.AreEqual(1, task.Index, "à 200 m du sol, le vol ne compte pas comme « près de la pente »");
        }

        [Test]
        public void SpeedflySTurnsAlongTheSlope()
        {
            int slalomStep = -1;
            var task = Play("spf_slalom", SlopeGlider(CouloirDeg, 1f), (p, k, t) =>
            {
                if (k.Index == 0 && DriveLaunch(p)) return;
                Neutral(p);
                // Chaque virage commence avec 35 m de hauteur au moins, voile revenue à plat (la pente s'éloigne en ligne droite), puis continue jusqu'au bout.
                if (k.Index != slalomStep && k.Index >= 1 && p.HeightAboveGround() > 35f && MathF.Abs(p.LoadLeanDeg) < 10f) slalomStep = k.Index;
                if (k.Index == slalomStep) { if ((k.Index - 1) % 2 == 0) p.CmdBrakeLeft = 0.3f; else p.CmdBrakeRight = 0.3f; }
            }, 120f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void SpeedflySTurnsTooLowFail()
        {
            var pg = new Paraglider(Cometa, FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 9f, 0f), 0f);   // en vol, 9 m au-dessus d'un replat
            var task = Play("spf_slalom", pg, (p, k, t) => { Neutral(p); p.CmdBrakeLeft = 0.5f; }, 60f);
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.That(task.FailKey, Is.AnyOf("LS_FAIL_LOW", "LS_FAIL_LANDED", "LS_FAIL_CRASH"));
        }

        /// <summary>Vers le repère de la leçon : frein du côté de l'écart de cap.</summary>
        static void Steer(Paraglider p, LessonAim? aim, float brake = 0.25f)
        {
            if (!aim.HasValue) return;
            var pos = TaskRules.PilotXZ(p);
            float want = MathF.Atan2(aim.Value.P.X - pos.X, -(aim.Value.P.Y - pos.Y)) * 180f / MathF.PI;
            float err = TaskRules.WrapDeg(want - p.HeadingDeg);
            if (err < -8f) p.CmdBrakeLeft = brake; else if (err > 8f) p.CmdBrakeRight = brake;
        }

        [Test]
        public void SpeedflyGatesAreCrossedInOrder()
        {
            var gates = LessonCatalog.CorridorGates(Vector2.Zero, 0f);
            var task = Play("spf_balises", SlopeGlider(CouloirDeg, 1f), (p, k, t) =>
            {
                if (k.Index == 0 && DriveLaunch(p)) return;
                Neutral(p);
                Steer(p, k.Aim);
                p.BigEars = p.HeightAboveGround() > 30f;
            }, 180f, points: gates);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void SpeedflyGatesMissedWhenFlyingStraightAway()
        {
            var gates = LessonCatalog.CorridorGates(Vector2.Zero, 0f);
            var task = Play("spf_balises", SlopeGlider(CouloirDeg, 1f), (p, k, t) =>
            {
                if (k.Index == 0 && DriveLaunch(p)) return;
                Neutral(p);
                p.CmdBrakeRight = 0.3f;   // part à droite, hors du couloir
            }, 90f, points: gates);
            Assert.AreNotEqual(TaskStatus.Succeeded, task.Status);
            Assert.That(task.Index, Is.LessThan(task.Count), "balises non passées");
        }

        [Test]
        public void SpeedflySpeedbarEarsAndGlide()
        {
            var task = Play("spf_vitesse", SlopeGlider(CouloirDeg, 1f), (p, k, t) =>
            {
                if (k.Index == 0 && DriveLaunch(p)) return;
                Neutral(p);
                // Accélérateur puis oreilles seulement avec de la hauteur (la pente s'éloigne en ligne droite).
                if (k.Index == 1 && p.HeightAboveGround() > 15f) p.CmdSpeedbar = 1f;
                if (k.Index == 2 && p.HeightAboveGround() > 20f) p.BigEars = true;
            }, 120f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void SpeedflySpeedbarTooLowFails()
        {
            var pg = new Paraglider(Cometa, FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 12f, 0f), 0f);   // en vol, 12 m au-dessus d'un replat : l'accélération finit trop bas
            var task = Play("spf_vitesse", pg, (p, k, t) => { Neutral(p); p.CmdSpeedbar = 1f; p.BigEars = true; }, 60f);
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.That(task.FailKey, Is.AnyOf("LS_FAIL_LOW", "LS_FAIL_LANDED", "LS_FAIL_CRASH"));
        }

        [Test]
        public void SpeedflyPreciseLandingAtTheFootOfTheCorridor()
        {
            // Cible 120 m après le pied d'une pente de 250 m ; le pilote accélère, puis perd sa hauteur en S aux oreilles et arrondit.
            var target = new Vector2(0f, -370f);
            var task = Play("spf_pose", SlopeGlider(CouloirDeg, 1f, 250f), (p, k, t) =>
            {
                if (k.Index == 0 && DriveLaunch(p)) return;
                Neutral(p);
                if (k.Index == 1) { p.CmdSpeedbar = 1f; return; }
                var pos = TaskRules.PilotXZ(p);
                float dist = Vector2.Distance(pos, target);
                float h = p.HeightAboveGround();
                // Finale : freins à 25 % sous 12 m (la Cometa ralentit et ne plonge pas), arrondi à partir de 4 m.
                // L'abattée (voile devant, au pied de la pente) s'amortit aux freins.
                float baseBrake = p.LinePitchDeg > 6f ? 0.45f : 0.25f;
                if (h < 12f) { Flare(p, 4f); p.CmdBrakeLeft = p.CmdBrakeRight = MathF.Max(p.CmdBrakeLeft, baseBrake); return; }
                if (p.LinePitchDeg > 6f) { p.CmdBrakeLeft = p.CmdBrakeRight = 0.45f; return; }
                if (dist < 60f) { Steer(p, k.Aim, 0.2f); return; }
                Steer(p, k.Aim, 0.3f);
                p.BigEars = h > 0.25f * dist;
            }, 180f, landing: target);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void SpeedflyLandingOutsideTheTargetFails()
        {
            var target = new Vector2(400f, -320f);
            var task = Play("spf_pose", SlopeGlider(CouloirDeg, 1f, 250f), (p, k, t) =>
            {
                if (k.Index == 0 && DriveLaunch(p)) return;
                Neutral(p);
                if (k.Index == 1) { p.CmdSpeedbar = 1f; return; }
                p.BigEars = p.HeightAboveGround() > 6f;
                Flare(p, 4f);
            }, 180f, landing: target);
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.That(task.FailKey, Is.AnyOf("LS_FAIL_FAR", "LS_FAIL_CRASH"));
        }
    }
}
