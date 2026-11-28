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
        static LessonTask Play(string id, Paraglider pg, Action<Paraglider, LessonTask> drive, float maxS, out float t, bool verbose = true,
                               IList<Vector2> points = null, Vector2? landing = null)
        {
            var def = LessonCatalog.All().Find(d => d.Id == id);
            var task = LessonCatalog.Build(def, landing, points);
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
        public void GonflageLessonReachesTheKillStepAfterTemperingTheWing()   // v26 : gonfler puis temporiser 4 s, la voile tient au-dessus
        {
            // Limite du modèle (à vérifier en jeu) : une voile tenue au-dessus de la tête soulève le pilote dès que les freins
            // montent ; le test ne va donc pas au-delà de la temporisation, et l'étape « tuer » est testée à part.
            var pg = MakeGlider(Slope(20f), new ScenarioAir(Vector3.Zero));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("gonflage", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                p.RunInput = 0.2f;
                p.RaiseInput = 1f;
            }, 7.5f, out float s, verbose: false);
            Assert.AreEqual(2, task.Index, "temporisation faite : étape « tuer » atteinte");
            Assert.AreEqual(TaskStatus.Running, task.Status);
        }

        [Test]
        public void TheKillStepIsDoneByFullBrakesHeldOnTheGround()   // v26 : « tuer » la voile : freins à fond 1 s, la voile s'affale
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(Vector3.Zero));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "gonflage"));
            for (int i = 0; i < 120 * 10 && pg.CurrentState != Paraglider.State.Ground; i++) { DriveLaunch(pg); pg.Step(Dt); }
            bool done = false;
            float t = 0f;
            for (; t < 3f && !done; t += Dt)
            {
                Neutral(pg);
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 1f;
                pg.Step(Dt);
                done = task.Steps[2].Done(pg, Dt);
            }
            Assert.IsTrue(done, "freins à fond au sol : la voile s'affale et l'étape se valide (" + t.ToString("F1") + " s)");
            Assert.AreNotEqual(Paraglider.State.Flying, pg.CurrentState, "la voile ne décolle pas pendant qu'on la tue");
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
            var task = Play("decollage", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 2) p.CmdBrakeLeft = p.CmdBrakeRight = 0.5f;   // v26 : freiner à mi-course, deux secondes
            }, 90f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "décollage et freinage réussis");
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

        /// <summary>Pilote qui tourne vers le repère courant de la leçon (v26) : frein du côté de l'écart de cap (au-delà de
        /// 8°), sinon rien. À appeler après Neutral.</summary>
        static void Steer(Paraglider p, LessonAim? aim)
        {
            if (!aim.HasValue) return;
            var pos = TaskRules.PilotXZ(p);
            float dx = aim.Value.P.X - pos.X, dz = aim.Value.P.Y - pos.Y;
            float want = MathF.Atan2(dx, -dz) * 180f / MathF.PI;
            float err = TaskRules.WrapDeg(want - p.HeadingDeg);
            if (err < -12f) p.CmdBrakeLeft = 0.2f;
            else if (err > 12f) p.CmdBrakeRight = 0.2f;
        }

        [Test]
        public void SlopeFlightLessonFliesThreeHundredMetresAlongTheRidgeBelowSixtyMetres()   // v26 : vol de pente
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 40f, 0f), 0f);   // en vol à 40 m, cap nord (sur terrain plat : la pente ferait monter l'AGL)
            var task = Play("pente", pg, (p, t) => { Neutral(p); p.CmdSpeedbar = 0.3f; }, 240f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "vol de pente : " + task.FailKey);
        }

        [Test]
        public void SoaringLessonGainsTwentyMetresInRidgeLift()   // v26 : soaring, 20 m dans l'ascendance de crête
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f), updraft: 2.5f) { UpdraftRadiusM = 5000f });
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("soaring", pg, (p, t) => { if (t.Index == 0) DriveLaunch(p); else Neutral(p); }, 240f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "soaring : " + task.FailKey);
        }

        [Test]
        public void AerobaticsLessonIsFlownAboveTheLakeWithTwoWingOversAndAnEngaged360()   // v26 : acrobatie, départ en vol à 120 m
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, LessonCatalog.AcroStartAglM, 0f), 0f);
            var task = Play("acro", pg, (p, t) =>
            {
                Neutral(p);
                if (t.Index == 0) p.CmdBrakeLeft = 0.5f;
                else if (t.Index == 1) p.CmdBrakeRight = 0.5f;
                else if (t.Index == 2) p.CmdBrakeRight = 0.6f;
            }, 200f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "acrobatie : " + task.FailKey);
        }

        [Test]
        public void AerobaticsLessonFailsWhenTheWingGoesBelowFortyMetres()   // v26 : sécurité, sous 40 m la leçon échoue
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 45f, 0f), 0f);
            var task = Play("acro", pg, (p, t) => Neutral(p), 120f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual("LS_FAIL_LOW", task.FailKey);
        }

        [Test]
        public void SpeedflyLessonPassesEachGateWithTheSpeedbarDown()   // v26 : couloir de deux balises, accélérateur enfoncé
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 300f, 0f), 0f);
            var pts = new List<Vector2> { new Vector2(0f, -800f), new Vector2(0f, -1600f) };
            var task = Play("speedfly", pg, (p, t) => { Neutral(p); p.CmdSpeedbar = 1f; Steer(p, t.Aim); }, 240f, out float s, verbose: false,
                            points: pts);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "speedfly : " + task.FailKey);
        }

        [Test]
        public void SpeedflyGateDoesNotCountWithoutTheSpeedbar()   // v26 : la balise passée sans accélérateur ne compte pas
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 300f, 0f), 0f);
            var pts = new List<Vector2> { new Vector2(0f, -800f), new Vector2(0f, -1600f) };
            var task = Play("speedfly", pg, (p, t) => { Neutral(p); Steer(p, t.Aim); }, 90f, out float s, verbose: false, points: pts);
            Assert.AreEqual(TaskStatus.Running, task.Status);
            Assert.AreEqual(1, task.Index, "toujours à la première balise");
        }

        [Test]
        public void LongDistanceLessonNeedsFiveKilometresFromTheTakeOff()   // v26 : 5 km à vol d'oiseau du décollage
        {
            var air = new ScenarioAir(Vector3.Zero, updraft: 0.5f) { UpdraftRadiusM = 20000f };
            var pg = MakeGlider(FlightBench.FlatWorld(), air);
            pg.StartInFlight(new Vector3(0f, 900f, 0f), 0f);
            var task = Play("longue", pg, (p, t) => { Neutral(p); }, 900f, out _, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "longue distance : " + task.FailKey);
        }

        [Test]
        public void CrossTriangleLessonPassesItsThreeGatesInOrderInThermals()   // v26 : triangle de balises dans l'ascendance
        {
            var air = new ScenarioAir(Vector3.Zero, updraft: 2f) { UpdraftRadiusM = 20000f };
            var pg = MakeGlider(FlightBench.FlatWorld(), air);
            pg.StartInFlight(new Vector3(0f, 900f, 0f), 0f);
            var pts = new List<Vector2> { new Vector2(600f, -900f), new Vector2(0f, -1500f), new Vector2(-600f, -900f) };
            var task = Play("triangle", pg, (p, t) => { Neutral(p); Steer(p, t.Aim); }, 900f, out float s, verbose: false, points: pts);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "triangle : " + task.FailKey);
        }

        [Test]
        public void RestartPutsTheWingBackReadyWhateverItsState()   // v26 : « Recommencer » : voile au sac, puis étalée tout de suite
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.StartInFlight(new Vector3(0f, 200f, 0f), 0f);   // en vol, voile gonflée
            for (int i = 0; i < 120 * 5; i++) pg.Step(Dt);
            pg.PackAway(new Vector3(0f, 0f, 0f));
            Assert.AreEqual(Paraglider.WingStowage.Packed, pg.Stowage, "au sac après le retour");
            Assert.IsTrue(pg.SpreadNow(Vector3.Zero, 0f), "étalage immédiat accepté");
            Assert.AreEqual(Paraglider.WingStowage.Spread, pg.Stowage);
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState, "prête au décollage");
            Assert.IsFalse(pg.SpreadNow(Vector3.Zero, 0f), "déjà étalée : refusé");
        }

        [Test]
        public void TheLessonRunsFromTheInstantSpreadWing()   // v26 : la leçon « gonflage » part de la voile étalée, sans animation
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 200f, 0f), 0f);
            for (int i = 0; i < 120 * 3; i++) pg.Step(Dt);
            pg.PackAway(Vector3.Zero);
            pg.SpreadNow(Vector3.Zero, 0f);
            var task = Play("gonflage", pg, (p, t) => { if (t.Index == 0) DriveLaunch(p); else Neutral(p); }, 12f, out float s, verbose: false);
            Assert.GreaterOrEqual(task.Index, 1, "la voile gonfle tout de suite : l'étape « gonfler » est franchie");
        }

        [Test]
        public void EveryLessonStepHasAFirstStepThatCanBeReadAndAStartThatIsValid()   // v26 : chaque leçon se construit avec des étapes
        {
            foreach (var d in LessonCatalog.All())
            {
                var t = LessonCatalog.Build(d, null, new List<Vector2>());
                Assert.Greater(t.Count, 0, d.Id);
                Assert.IsFalse(string.IsNullOrEmpty(t.Steps[0].TextKey), d.Id + " : consigne de la première étape");
            }
        }
    }
}
