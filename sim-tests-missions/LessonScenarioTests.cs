using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Réussite des leçons sur des scénarios simulés : un pilote scripté (mêmes commandes que le clavier) joue chaque leçon
// dans le modèle de vol réel ; la leçon doit se terminer par Succeeded. Terrain : pente de 20° descendant vers le nord
// (décollage « deco_brise »), ou plat pour le posé.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class LessonScenarioTests
    {
        const float Dt = 1f / 120f;

        /// <summary>Terrain incliné de `deg` degrés : le sol descend vers le nord (−z), comme une pente de décollage.</summary>
        public static Heightfield Slope(float deg)
        {
            const int n = 241; const float sp = 25f, o = -3000f;
            float tan = MathF.Tan(deg * MathF.PI / 180f);
            var d = new float[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) d[j * n + i] = tan * (o + j * sp);
            return Heightfield.FromArrays(o, o, sp, n, d);
        }

        static Paraglider MakeGlider(Heightfield hf, Atmosphere air) => new Paraglider(WingSpec.BiosS(), hf, air);

        /// <summary>Commande de freinage pour la temporisation pendant le gonflage (même règle que les tests de décollage).</summary>
        static float Temper(Paraglider pg) => SimMath.Clamp((pg.InflationRate - 0.8f) / 0.6f, 0f, 1f);

        /// <summary>Joue une leçon : `drive` fixe les commandes avant chaque pas, la leçon lit ensuite le résultat.</summary>
        static LessonTask Play(string id, Paraglider pg, Action<Paraglider, LessonTask> drive, float maxS, out float t, bool verbose = true)
        {
            var def = LessonCatalog.All().Find(d => d.Id == id);
            var task = LessonCatalog.Build(def);
            t = 0f;
            int lastIndex = -1;
            string lastState = "";
            for (; t < maxS && task.Status == TaskStatus.Running; t += Dt)
            {
                drive(pg, task);
                pg.Step(Dt);
                task.Update(pg, Dt);
                if (verbose && (task.Index != lastIndex || pg.CurrentState.ToString() != lastState))
                {
                    TestContext.WriteLine($"  {t,6:F1} s  étape {task.Index}/{task.Count}  état {pg.CurrentState}  AGL {pg.HeightAboveGround():F1}  cap {pg.HeadingDeg:F0}  freins {pg.BrakeLeft:F2}/{pg.BrakeRight:F2}  sellette {pg.WeightShift:F2}  vario {pg.Vario:F2}");
                    lastIndex = task.Index;
                    lastState = pg.CurrentState.ToString();
                }
            }
            TestContext.WriteLine($"{id} : {task.Status} à {t:F1} s, étape {task.Index}/{task.Count}, échec « {task.FailKey} »");
            return task;
        }

        /// <summary>Pilote de décollage : courir (W), temporiser aux freins jusqu'au vol. Après le vol, rien.</summary>
        static void DriveLaunch(Paraglider pg)
        {
            if (pg.CurrentState == Paraglider.State.Inflating || pg.CurrentState == Paraglider.State.Ground)
            {
                pg.RunInput = 1f;
                pg.RaiseInput = 1f;
                float b = pg.CurrentState == Paraglider.State.Inflating ? Temper(pg) : 0f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = b;
            }
            else if (pg.CurrentState == Paraglider.State.Flying && pg.HeightAboveGround() < Paraglider.TakeoffClimbM + 1f)
            {
                // Premiers mètres : le pilote continue de courir (sinon la voile décroche et le pilote s'écrase).
                pg.RunInput = 1f;
                pg.RaiseInput = 1f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
            }
            else
            {
                pg.RunInput = 0f;
                pg.RaiseInput = 0f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
            }
        }

        static void Neutral(Paraglider pg)
        {
            pg.RunInput = 0f;
            pg.RaiseInput = 0f;
            pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
            pg.CmdSpeedbar = 0f;
            pg.BigEars = false;
            pg.WeightShift = 0f;
        }

        [Test]
        public void GonflageLessonIsPassedByTemperingTheWing()   // gonflage dos voile, temporisé 4 s au-dessus de la tête
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("gonflage", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);   // temporisation : voile au-dessus, pilote qui retient la voile (course lente, freins légers)
                p.RunInput = 0.5f;
                p.RaiseInput = 0.5f;
                p.CmdBrakeLeft = p.CmdBrakeRight = 0.1f;
            }, 60f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "gonflage réussi : " + task.FailKey);
        }

        [Test]
        public void PreflightLessonIsPassedOnlyWithTheWingFacingTheWind()   // v17 : pré-vol, voile étalée face au vent (vent de nord : cap 0)
        {
            var pg = MakeGlider(Slope(15f), new ScenarioAir(new Vector3(0f, 0f, 1f)));   // vent venant du nord
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("prevol", pg, ChecklistPilot, 30f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "face au vent : réussi");

            var back = MakeGlider(Slope(15f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            back.PrepareLaunch(Vector3.Zero, MathF.PI);   // dos au vent : la voile est étalée vers le nord
            var bad = Play("prevol", back, ChecklistPilot, 30f, out float s2, verbose: false);
            Assert.AreEqual(TaskStatus.Running, bad.Status, "dos au vent : la leçon ne se valide pas");
        }

        /// <summary>Pilote de la check-list : neutre, et chaque case manuelle est cochée au tour suivant (touche Entrée).</summary>
        static void ChecklistPilot(Paraglider p, LessonTask t)
        {
            Neutral(p);
            if (t.Index < t.Steps.Count && t.Steps[t.Index].Manual) t.Confirm();
        }

        [Test]
        public void PreflightChecklistWaitsForEachManualTick()   // v19 : sans confirmation, la check-list reste sur sa première case
        {
            var pg = MakeGlider(Slope(15f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("prevol", pg, (p, t) => Neutral(p), 8f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Running, task.Status);
            Assert.AreEqual(1, task.Index, "case « sellette et mousquetons » : à cocher à la main");
            Assert.IsTrue(task.Steps[task.Index].Manual);
        }

        [Test]
        public void DecollageLessonLiftsOffAndFliesStable()
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("decollage", pg, (p, t) => { if (t.Index == 0) DriveLaunch(p); else Neutral(p); }, 90f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "décollage réussi");
        }

        [Test]
        public void TurnsWithBrakesAreMadeBothWays()
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("virages", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 1) p.CmdBrakeLeft = 0.5f;
                if (t.Index == 2) p.CmdBrakeRight = 0.5f;
            }, 120f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "virages au frein réussis");
        }

        [Test]
        public void TurnsWithWeightShiftAreMade()
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("sellette", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 1) p.WeightShift = -1f;
                if (t.Index == 2) p.WeightShift = 1f;
            }, 240f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "virages à la sellette réussis");
        }

        [Test]
        public void EarsAndSpeedbarLessonIsPassed()
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("oreilles", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 1) p.BigEars = true;
                if (t.Index == 2) p.CmdSpeedbar = 1f;
            }, 120f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "oreilles et accélérateur réussis");
        }

        [Test]
        public void ThermalLessonGainsThirtyMetres()
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f), updraft: 2.5f));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("thermique", pg, (p, t) => { if (t.Index == 0) DriveLaunch(p); else Neutral(p); }, 240f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "thermique : 30 m gagnés");
        }

        [Test]
        public void ApproachLessonEndsWithAStandingLanding()
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(new Vector3(0f, 0f, 3f)));
            pg.StartInFlight(new Vector3(0f, 60f, 0f), 0f);
            var task = Play("approche", pg, (p, t) =>
            {
                Neutral(p);
                if (t.Index == 1)
                {
                    float b = SimMath.Clamp((3f - p.HeightAboveGround()) / 2.6f, 0f, 1f);
                    p.CmdBrakeLeft = p.CmdBrakeRight = b;
                }
            }, 200f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "approche et posé réussis");
        }

        [Test]
        public void AsymmetricCollapseLessonIsPassed()
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("siv_asym", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 2 && p.CollapsedFraction > 0.05f) p.CmdBrakeRight = 0.3f;
            }, 200f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "SIV asymétrique réussi");
        }

        [Test]
        public void FrontalCollapseLessonIsPassed()
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("siv_frontale", pg, (p, t) => { if (t.Index == 0) DriveLaunch(p); else Neutral(p); }, 200f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "SIV frontale réussi");
        }
    }
}
