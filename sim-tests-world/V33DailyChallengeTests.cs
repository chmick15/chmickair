using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Défi du jour et étapes guidées de mission (MS5) : chaque modèle de défi est réussi de bout en bout par un pilote scripté (décollage à
// pied, vol, balises) dans les conditions du jeu, avec TOUS ses jalons ; un pilote passif ne valide pas le défi. Les jalons des
// missions du catalogue sont validés par le même pilote (distances, balises, durée, posé de précision, hike & fly). Les règles de date,
// de série et de récompense (purs) sont dans sim-tests-missions/V33DailyTests.cs.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33DailyChallengeTests
    {
        public static IEnumerable<string> ModelIds() { foreach (var m in DailyChallenges.Models()) yield return m.Id; }

        /// <summary>Missions dont le pilote scripté valide tous les jalons : les six missions réussies par lui (V33ValidationTests.
        /// ScriptedMissions), le hike & fly, un posé de précision (jalons seuls : le posé lui-même reste hors de portée du pilote scripté)
        /// et la durée (idem). Le gain d'altitude n'y est pas : aucun pilote scripté ne trouve l'ascendance (voir l'audit de validation).</summary>
        public static IEnumerable<string> StepMissionIds()
        {
            foreach (var id in V33ValidationTests.ScriptedMissions) yield return id;
            yield return "precision_saint_aile";
            yield return "duree_alpages_600";
        }

        static (ValidationRig Rig, IFlightTask Task, MissionStepper Steps) Setup(MissionDef m)
        {
            var r = TestData.Region;
            var rig = new ValidationRig(m.Preset, m.Hour);
            rig.Ground(r.Poi(m.Launch));
            var task = MissionCatalog.Build(m, r);
            var steps = MissionSteps.For(m, task, r);
            if (task is HikeFlyTask h) { h.UpdateOnFoot(r.Poi(m.Launch).X, r.Poi(m.Launch).Z, 0f); steps.UpdateOnFoot(0f); }   // la marche est vérifiée à part
            return (rig, task, steps);
        }

        static float Ceiling(MissionDef m, ValidationRig r)
            => m.Kind == MissionKind.Altitude || m.Kind == MissionKind.Duration ? float.MaxValue : r.StartPos.Y + 600f;

        /// <summary>Le pilote virtuel vole le défi depuis un départ à pied (comme V33ValidationTests.MissionIsFlownByAScriptedPilot...) :
        /// la tâche, puis le suivi des jalons, avancent à chaque pas comme dans le jeu (MissionController.OnFlightStep).</summary>
        static (TaskStatus St, MissionStepper Steps, ValidationRig Rig, IFlightTask Task) Fly(MissionDef m, float maxS = 2400f)
        {
            var (rig, task, steps) = Setup(m);
            var r0 = TestData.Region;
            GatesTask gates = task as GatesTask ?? (task as HikeFlyTask)?.Flight as GatesTask;
            float h = rig.StartHeadingDeg * MathF.PI / 180f;
            var ahead = new Vector2(rig.StartPos.X, rig.StartPos.Z) + new Vector2(MathF.Sin(h), -MathF.Cos(h)) * 15000f;
            bool landing = m.Kind == MissionKind.Precision;
            var st = TaskStatus.Running;
            while (rig.T < maxS && st == TaskStatus.Running)
            {
                rig.Step(r =>
                {
                    if (!r.Launched) { r.LaunchKeys(); return; }
                    if (landing)
                    {
                        var tp = new Vector2(r0.Poi(m.Target).X, r0.Poi(m.Target).Z);
                        if (Vector2.Distance(r.XZ, tp) > 350f) r.AiTo(tp, false, r.StartPos.Y + 200f); else r.AiTo(tp, true);
                        return;
                    }
                    var a = ahead;
                    if (gates != null && gates.Course.Next.HasValue) a = new Vector2(gates.Course.Next.Value.X, gates.Course.Next.Value.Z);
                    r.SeekTo(a, Ceiling(m, r));
                });
                task.Update(rig.Pg, ValidationRig.Dt);
                steps.Update(rig.Pg, ValidationRig.Dt);
                st = task.Status;
            }
            return (st, steps, rig, task);
        }

        [TestCaseSource(nameof(ModelIds))]
        public void EveryDailyModelIsFlownByAScriptedPilotWithAllItsSteps(string id)
        {
            var m = DailyChallenges.Def(DailyChallenges.FindModel(id));
            var (st, steps, rig, task) = Fly(m);
            TestContext.WriteLine($"{id} : {st} à {rig.T:F0} s « {task.FailKey} », jalons {steps.DoneCount}/{steps.Count}, état {rig.Pg.CurrentState}");
            Assert.AreEqual(TaskStatus.Succeeded, st, id + " : " + task.FailKey);
            Assert.AreEqual(steps.Count, steps.DoneCount, id + " : jalons non validés par le pilote scripté");
            Assert.GreaterOrEqual(steps.Count, 2, id + " : au moins deux actions guidées");
        }

        [TestCaseSource(nameof(ModelIds))]
        public void PassivePilotDoesNotValidateTheDailyModel(string id)
        {
            var m = DailyChallenges.Def(DailyChallenges.FindModel(id));
            var (rig, task, steps) = Setup(m);
            var st = TaskStatus.Running;
            while (rig.T < 1500f && st == TaskStatus.Running)
            {
                rig.Step(r => { if (r.TakeoffS < 0f) r.LaunchKeys(); else ValidationRig.Neutral(r.Pg); });
                task.Update(rig.Pg, ValidationRig.Dt);
                steps.Update(rig.Pg, ValidationRig.Dt);
                st = task.Status;
            }
            TestContext.WriteLine($"passif {id} : {st} à {rig.T:F0} s « {task.FailKey} », jalons {steps.DoneCount}/{steps.Count}");
            Assert.AreNotEqual(TaskStatus.Succeeded, st, id + " : validé sans action");
            Assert.Less(steps.DoneCount, steps.Count, id + " : tous les jalons validés sans action");
        }

        [TestCaseSource(nameof(StepMissionIds))]
        public void MissionStepsAreValidatedByTheScriptedPilot(string id)
        {
            var m = MissionCatalog.Find(id);
            var (st, steps, rig, task) = Fly(m);
            var missing = new List<string>();
            for (int i = 0; i < steps.Count; i++) if (!steps.IsDone(i)) missing.Add(steps.Steps[i].TextKey);
            TestContext.WriteLine($"{id} : {st} à {rig.T:F0} s « {task.FailKey} », jalons {steps.DoneCount}/{steps.Count}, manque {string.Join(",", missing)}");
            Assert.AreEqual(steps.Count, steps.DoneCount, id + " : jalons non validés (" + string.Join(",", missing) + ")");
        }

        [Test]
        public void HikeAndFlyStepsAreWalkThenCleanFlightThenTheGoalGate()   // le vol de la mission (V33ValidationTests) valide les trois jalons
        {
            var (rig, task, steps) = Setup(MissionCatalog.Find("hike_soaring"));
            Assert.IsTrue(steps.IsDone(0), "monter à pied au décollage : validé à l'arrivée au décollage");
            var st = TaskStatus.Running;
            var fly = V33ValidationTests.HikeToTheGoal();   // depuis le 24/12/2026, le but est un posé
            while (rig.T < 600f && st == TaskStatus.Running)
            {
                rig.Step(fly);
                task.Update(rig.Pg, ValidationRig.Dt);
                steps.Update(rig.Pg, ValidationRig.Dt);
                st = task.Status;
            }
            Assert.AreEqual(TaskStatus.Succeeded, st);
            Assert.AreEqual(3, steps.DoneCount);
            Assert.AreEqual("MS_STEP_GOAL", steps.Steps[2].TextKey);
        }

        public static IEnumerable<string> ActionMissionIds()   // jalons qui demandent un geste : balises et posé (la distance et la durée se valident aussi en planant)
        {
            foreach (var id in StepMissionIds()) { var m = MissionCatalog.Find(id); if (m.Kind == MissionKind.Gates || m.Kind == MissionKind.Precision) yield return id; }
        }

        [TestCaseSource(nameof(ActionMissionIds))]
        public void PassivePilotDoesNotValidateTheMissionStepsEither(string id)
        {
            var m = MissionCatalog.Find(id);
            var (rig, task, steps) = Setup(m);
            while (rig.T < 1500f && task.Status == TaskStatus.Running)
            {
                rig.Step(r => { if (r.TakeoffS < 0f) r.LaunchKeys(); else ValidationRig.Neutral(r.Pg); });
                task.Update(rig.Pg, ValidationRig.Dt);
                steps.Update(rig.Pg, ValidationRig.Dt);
            }
            // Un jalon se valide par un geste ; les jalons de marche (hike & fly) sont validés à pied, hors vol passif.
            Assert.Less(steps.DoneCount, steps.Count, id + " : tous les jalons validés sans action");
        }
    }
}
