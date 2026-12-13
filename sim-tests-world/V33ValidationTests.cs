using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// V33-VALIDATION : (1) un pilote passif (il décolle au clavier puis ne touche plus à rien, ou ne fait rien s'il part en vol) ne valide
// aucune leçon, aucun niveau de stage, aucune mission, sauf exemption justifiée ; (2) les tâches corrigées par ce lot sont réussies par
// un pilote scripté dans les conditions du jeu (relief, décor, météo et heure, voile du joueur, départ à pied ou en vol).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33ValidationTests
    {
        /// <summary>Tâches qu'un pilote passif réussit, avec la raison pour laquelle c'est accepté (docs/fr/audit-validation-v33.md).</summary>
        public static readonly Dictionary<string, string> PassiveExemptions = new Dictionary<string, string>
        {
            { "dist_alpages_3", "défi de distance : décoller à pied puis planer 3 km sans se poser (6 min) ; le plané droit est une façon légitime" },
            { "dist_brise_4", "défi de distance : décoller à pied puis planer 4 km (8 min)" },
            { "dist_cumulus_6", "défi de distance : décoller à pied puis planer 6 km (8 min)" },
            { "hike_soaring", "hike & fly : l'action est la montée à pied (55 min, HikeFlyTask.Walked) ; le vol de 315 m vers la balise de 60 m suit" },
        };

        public static IEnumerable<string> LessonIds() { foreach (var d in LessonCatalog.All()) yield return d.Id; }
        public static IEnumerable<string> StageIds() { foreach (var e in StageCatalog.All()) yield return e.Id; }
        public static IEnumerable<string> MissionIds() { foreach (var m in MissionCatalog.All()) yield return m.Id; }

        static void Passive(ValidationRig r) { if (r.TakeoffS < 0f) r.LaunchKeys(); else ValidationRig.Neutral(r.Pg); }

        static void ExpectNotValidated(string id, TaskStatus st, string detail)
        {
            TestContext.WriteLine($"passif {id} : {st} {detail}");
            if (PassiveExemptions.TryGetValue(id, out var why)) { Assert.Pass("exemption : " + why); return; }
            Assert.AreNotEqual(TaskStatus.Succeeded, st, id + " : validé sans action (" + detail + ")");
        }

        [TestCaseSource(nameof(LessonIds))]
        public void PassivePilotDoesNotPassTheLesson(string id)
        {
            var (rig, task) = V33Tasks.Lesson(id);
            var st = rig.Run(task, Passive, 600f);
            ExpectNotValidated(id, st, $"à {rig.T:F0} s, étape {task.Index}/{task.Count} « {task.FailKey} »");
        }

        [TestCaseSource(nameof(StageIds))]
        public void PassivePilotDoesNotPassTheStageLevel(string id)
        {
            var (rig, task) = V33Tasks.Stage(id);
            var st = rig.Run(task, Passive, 600f);
            ExpectNotValidated(id, st, $"à {rig.T:F0} s, étape {task.Index}/{task.Count} « {task.FailKey} »");
        }

        [TestCaseSource(nameof(MissionIds))]
        public void PassivePilotDoesNotPassTheMission(string id)
        {
            var (rig, task) = V33Tasks.Mission(id);
            var st = rig.Run(task, Passive, 1500f);
            ExpectNotValidated(id, st, $"à {rig.T:F0} s « {task.FailKey} »");
        }

        [Test]
        public void HikeAndFlyIsNotValidatedWithoutTheWalk()   // la mission exemptée ci-dessus : sans la marche, le vol échoue
        {
            var m = MissionCatalog.Find("hike_soaring");
            var r = TestData.Region;
            var rig = new ValidationRig(m.Preset, m.Hour);
            rig.Ground(r.Poi(m.Launch));
            var task = (HikeFlyTask)MissionCatalog.Build(m, r);
            var st = rig.Run(task, Passive, 300f);
            Assert.AreEqual(TaskStatus.Failed, st);
            Assert.AreEqual("MS_FAIL_NOT_AT_LAUNCH", task.FailKey);
        }

        // ---- Tâches corrigées : réussite par un pilote scripté, dans les conditions du jeu ----

        static void Done(string id, ValidationRig rig, LessonTask task, TaskStatus st)
        {
            TestContext.WriteLine($"{id} : {st} à {rig.T:F0} s, étape {task.Index}/{task.Count} « {task.FailKey} », état {rig.Pg.CurrentState}");
            Assert.AreEqual(TaskStatus.Succeeded, st, id + " : " + task.FailKey);
        }

        [Test]
        public void ApproachLessonLandsInTheThirtyMetreZoneInTheRealWind()   // air : 60 m au-dessus du posé du Soaring, préréglage « soaring »
        {
            var (rig, task) = V33Tasks.Lesson("approche");
            var target = new Vector2(TestData.Region.Poi(LessonCatalog.Landing).X, TestData.Region.Poi(LessonCatalog.Landing).Z);
            var st = rig.Run(task, r => HoverPilot.Over(r.Pg, target, r.Wind, 1f, 10.5f, 15f), 300f);
            Done("approche", rig, task, st);
        }

        [Test]
        public void AsymmetricCollapseLessonIsPassedWithTheCounterBrake()   // Alpages, « blue_morning », départ à pied
        {
            var (rig, task) = V33Tasks.Lesson("siv_asym");
            var st = rig.Run(task, r =>
            {
                if (!r.Launched) { r.LaunchKeys(); return; }
                ValidationRig.Neutral(r.Pg);
                if ((task.Index == 2 && r.Pg.CollapsedFraction > 0.05f) || task.Index == 3) r.Pg.CmdBrakeRight = 0.3f;
            }, 300f);
            Done("siv_asym", rig, task, st);
        }

        [Test]
        public void FrontalCollapseLessonIsPassedWithTheSurgeDamped()
        {
            var (rig, task) = V33Tasks.Lesson("siv_frontale");
            var st = rig.Run(task, r =>
            {
                if (!r.Launched) { r.LaunchKeys(); return; }
                ValidationRig.Neutral(r.Pg);
                if (task.Index == 3) r.Pg.CmdBrakeLeft = r.Pg.CmdBrakeRight = 0.3f;
            }, 300f);
            Done("siv_frontale", rig, task, st);
        }

        [Test]
        public void AdvancedCollapseLessonIsPassedWithCounterBrakeAndHeading()   // Crête du Soaring, « soaring », départ à pied
        {
            var (rig, task) = V33Tasks.Lesson("av_fermeture");
            float cap = float.NaN;
            var st = rig.Run(task, r =>
            {
                if (!r.Launched) { r.LaunchKeys(); return; }
                ValidationRig.Neutral(r.Pg);
                if (task.Index >= 2 && float.IsNaN(cap)) cap = r.Pg.HeadingDeg;
                if ((task.Index == 2 && r.Pg.CollapsedFraction > 0.05f) || task.Index == 3) r.Pg.CmdBrakeRight = 0.3f;
                if (task.Index == 4) r.SteerHeading(cap, 0.15f);
            }, 300f);
            Done("av_fermeture", rig, task, st);
        }

        [Test]
        public void SivFrontalLevelIsPassedWithTheSurgeDamped()   // stage SIV 3 : au-dessus du lac, en vol
        {
            var (rig, task) = V33Tasks.Stage("siv_3");
            var st = rig.Run(task, r =>
            {
                ValidationRig.Neutral(r.Pg);
                if (task.Index == 2) r.Pg.CmdBrakeLeft = r.Pg.CmdBrakeRight = 0.3f;
            }, 200f);
            Done("siv_3", rig, task, st);
        }

        static (Vector2 Origin, Vector2 Fwd) Ridge(Poi site) => (new Vector2(site.X, site.Z), StageCatalog.Fwd(site));

        [Test]
        public void SoaringLessonTurnsBackAndGainsInTheRidgeLift()   // Crête du Soaring, « soaring », départ à pied
        {
            var (rig, task) = V33Tasks.Lesson("soaring");
            var (o, f) = Ridge(TestData.Region.Poi(LessonCatalog.Ridge));
            int dir = 1;
            var st = rig.Run(task, r =>
            {
                if (!r.Launched) { r.LaunchKeys(); return; }
                ValidationRig.Neutral(r.Pg);
                if (task.Index == 2 && r.Agl > 25f) r.Pg.CmdBrakeLeft = 0.4f;
                else if (task.Index == 3) r.RidgeLoiter(o, f, 80f, 300f, ref dir);
            }, 300f);
            Done("soaring", rig, task, st);
        }

        [TestCase("sor_1"), TestCase("sor_3")]
        public void SoaringLevelsAreFlownAlongTheLakeCrest(string id)   // Crête du Lac, « soaring » : allers-retours (sor_1), demi-tour puis gain (sor_3)
        {
            var (rig, task) = V33Tasks.Stage(id);
            var (o, f) = Ridge(StageCatalog.SiteOf(StageCatalog.Find(id), TestData.Region));
            int dir = 1;
            var st = rig.Run(task, r =>
            {
                if (!r.Launched) { r.LaunchKeys(); return; }
                ValidationRig.Neutral(r.Pg);
                if (id == "sor_3" && task.Index == 1) { if (r.Agl > 25f) r.Pg.CmdBrakeLeft = 0.4f; return; }
                r.RidgeLoiter(o, f, 80f, 200f, ref dir);
            }, 400f);
            Done(id, rig, task, st);
        }

        [Test]
        public void LongDistanceLessonClimbsInAThermalThenGoesFiveKilometres()   // Cumulus, « cross_day » 14 h, voile de départ
        {
            var (rig, task) = V33Tasks.Lesson("longue");
            float h = rig.StartHeadingDeg * MathF.PI / 180f;
            var far = new Vector2(rig.StartPos.X, rig.StartPos.Z) + new Vector2(MathF.Sin(h), -MathF.Cos(h)) * 8000f;
            var st = rig.Run(task, r =>
            {
                if (!r.Launched) { r.LaunchKeys(); return; }
                r.AiTo(far, false, task.Index == 1 ? float.MaxValue : r.StartPos.Y + 400f);
            }, 1500f);
            Done("longue", rig, task, st);
        }

        [Test]
        public void FirstFlightLessonLandsWithinThirtyMetresOfTheSoaringWindsock()   // pente-école à pied, « soaring », voile de départ
        {
            var (rig, task) = V33Tasks.Lesson("premier_vol");
            var land = TestData.Region.Poi(LessonCatalog.Landing);
            var target = new Vector2(land.X, land.Z);
            var st = rig.Run(task, r =>
            {
                if (!r.Launched) { r.LaunchKeys(); return; }
                if (Vector2.Distance(r.XZ, target) > 120f) r.AiTo(target, true);
                else HoverPilot.Over(r.Pg, target, r.Wind, 1f, 10.5f, 15f);
            }, 400f);
            Done("premier_vol", rig, task, st);
        }

        [Test]
        public void PilotExamGainsEightyMetresOnTheRidgeThenLandsWithinTwentyFiveMetres()   // Crête du Soaring à pied, « soaring »
        {
            var (rig, task) = V33Tasks.Lesson("brevet_pilote");
            var land = TestData.Region.Poi(LessonCatalog.Landing);
            var target = new Vector2(land.X, land.Z);
            var (o, f) = Ridge(TestData.Region.Poi(LessonCatalog.Ridge));
            int dir = 1;
            var st = rig.Run(task, r =>
            {
                if (!r.Launched) { r.LaunchKeys(); return; }
                ValidationRig.Neutral(r.Pg);
                if (task.Index == 1) { r.RidgeLoiter(o, f, 80f, 400f, ref dir); return; }
                HoverPilot.Over(r.Pg, target, r.Wind, 3f, 14f, 15f);
                r.Pg.BigEars = Vector2.Distance(r.XZ, target) < 40f && r.Agl > 15f;
            }, 600f);
            Done("brevet_pilote", rig, task, st);
        }

        /// <summary>Missions : le pilote virtuel (AiPilot, niveau expert, mêmes commandes que le clavier) vole la mission depuis un
        /// départ à pied, avec la voile de départ : balise suivante, cible du posé, ou loin devant (distance, gain, durée, en
        /// enroulant les ascendances).</summary>
        [TestCaseSource(nameof(MissionIds))]
        public void MissionIsFlownByAScriptedPilotInTheGameConditions(string id)
        {
            var m = MissionCatalog.Find(id);
            var (rig, task) = V33Tasks.Mission(id);
            var r0 = TestData.Region;
            GatesTask gates = task as GatesTask ?? (task as HikeFlyTask)?.Flight as GatesTask;
            Vector2 aim;
            float h = rig.StartHeadingDeg * MathF.PI / 180f;
            var ahead = new Vector2(rig.StartPos.X, rig.StartPos.Z) + new Vector2(MathF.Sin(h), -MathF.Cos(h)) * 15000f;
            bool landing = m.Kind == MissionKind.Precision;
            if (landing) aim = new Vector2(r0.Poi(m.Target).X, r0.Poi(m.Target).Z); else aim = ahead;
            var st = rig.Run(task, r =>
            {
                if (!r.Launched) { r.LaunchKeys(); return; }
                var a = aim;
                if (gates != null && gates.Course.Next.HasValue) a = new Vector2(gates.Course.Next.Value.X, gates.Course.Next.Value.Z);
                r.AiTo(a, landing);
            }, 2400f);
            TestContext.WriteLine($"{id} : {st} à {rig.T:F0} s « {task.FailKey} », état {rig.Pg.CurrentState}");
            Assert.AreEqual(TaskStatus.Succeeded, st, id + " : " + task.FailKey);
        }
    }
}
