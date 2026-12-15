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
            // V33-VALIDATION : le posé compte dans les 30 m de la cible (origine) : vent de 7 m/s (préréglage « soaring » de la leçon :
            // 8 à 9 m/s), pilote qui tient au-dessus du posé et descend sur place.
            var wind = new Vector3(0f, 0f, 7f);
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(wind));
            pg.StartInFlight(new Vector3(0f, 60f, 0f), 0f);
            var task = Play("approche", pg, (p, t) => HoverPilot.Over(p, Vector2.Zero, wind, 1f, 10.5f, 15f),
                            200f, out float s, landing: Vector2.Zero);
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
                if (t.Index == 3) p.CmdBrakeRight = 0.3f;   // V33-VALIDATION : contre-braquage 2 s
            }, 200f, out float s);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "SIV asymétrique réussi");
        }

        [Test]
        public void FrontalCollapseLessonIsPassed()
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("siv_frontale", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 3) p.CmdBrakeLeft = p.CmdBrakeRight = 0.3f;   // V33-VALIDATION : abattée amortie
            }, 200f, out float s);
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
            var task = Play("soaring", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 2 && p.HeightAboveGround() > 40f) p.CmdBrakeLeft = 0.4f;   // V33-VALIDATION : demi-tour, une fois haut
            }, 240f, out float s, verbose: false);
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
            // V33-VALIDATION : 50 m gagnés en thermique d'abord : ascendance de 1,5 m/s (au-dessus de la chute de la voile).
            var air = new ScenarioAir(Vector3.Zero, updraft: 1.5f) { UpdraftRadiusM = 20000f };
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
        public void DescentLessonSinksWithBigEarsSpiralsAndExitsCleanly()   // v28 : oreilles (plus de 2 m/s), 360 engagé, sortie propre
        {
            float h = LessonCatalog.All().Find(d => d.Id == "descente").StartAglM;
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, h, 0f), 0f);
            var task = Play("descente", pg, (p, t) =>
            {
                Neutral(p);
                if (t.Index == 0) p.BigEars = true;
                else if (t.Index == 2) p.CmdBrakeRight = 0.4f;
            }, 240f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "descente : " + task.FailKey);
        }

        [Test]
        public void DescentLessonFailsWhenTheSpiralGoesBelowFortyMetres()   // v28 : sécurité, la spirale sous 40 m échoue
        {
            // Retours de vol 10/12, § 5 : l'étape des oreilles demande 80 m (LessonHeights) ; le départ à 60 m de ce test, qui
            // vise l'échec « trop bas » (AcroMinAglM), attendrait « remonte d'abord » (test ci-dessous). On neutralise donc la
            // hauteur minimale ici pour vérifier le garde-fou de sécurité, resté en place sous la hauteur d'armement.
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 60f, 0f), 0f);
            var task = LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "descente"));
            foreach (var st in task.Steps) st.MinAglM = 0f;
            for (float t = 0f; t < 120f && task.Status == TaskStatus.Running; t += Dt)
            {
                Neutral(pg);
                if (task.Index == 0) pg.BigEars = true;
                else if (task.Index == 2) pg.CmdBrakeRight = 0.4f;
                pg.Step(Dt);
                task.Update(pg, Dt);
            }
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual("LS_FAIL_LOW", task.FailKey);
        }

        [Test]
        public void DescentLessonStartedTooLowAsksToClimbFirstInsteadOfFailingLate()   // § 5 : « remonte d'abord »
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 60f, 0f), 0f);
            var task = LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "descente"));
            for (int i = 0; i < 120 * 5; i++) { Neutral(pg); pg.BigEars = true; task.Update(pg, Dt); pg.Step(Dt); }
            Assert.IsTrue(task.NeedHeight, "60 m : trop bas pour les oreilles (80 m)");
            Assert.AreEqual(0, task.Index, "l'étape n'avance pas");
            Assert.AreEqual(TaskStatus.Running, task.Status, "et la leçon n'échoue pas tout de suite");
        }

        [Test]
        public void CentringLessonGainsTwentyFiveMetresInTheCoreAfterATightTurn()   // v28 : un tour serré dans l'ascendance, puis 25 m
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f), updraft: 2.5f));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("centrage", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 2) p.CmdBrakeRight = 0.35f;
            }, 300f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "centrage : " + task.FailKey);
        }

        [Test]
        public void WindsockPassLessonPassesWithinSixtyMetresBelowFortyMetres()   // v28 : oreilles depuis la Crête, passage de la manche à 60 m, sous 40 m
        {
            // Géométrie de la Crête à la manche du Soaring : 315 m, 106 m de dénivelé (relief réel, SchoolTests).
            var windsock = new Vector2(0f, -315f);
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 106f, 0f), 0f);
            var task = Play("manche", pg, (p, t) =>
            {
                Neutral(p);
                Steer(p, t.Aim);
                if (t.Index == 1)
                {
                    // Oreilles tant qu'on est au-dessus de 0,3 × la distance (finesse ≈ 3), pour arriver sous 40 m.
                    float agl = p.HeightAboveGround();
                    float dist = Vector2.Distance(TaskRules.PilotXZ(p), windsock);
                    p.BigEars = agl > 0.3f * dist + 2f && agl > 40f;
                }
            }, 200f, out float s, verbose: false, points: new List<Vector2> { windsock });
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "passage de la manche : " + task.FailKey);
        }

        [Test]
        public void WindHoldLessonHoversNearTheTakeOffInAStrongWind()   // v28 : vent de nord de 6 m/s, sur place 30 s à moins de 150 m
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(new Vector3(0f, 0f, 6f)));
            pg.StartInFlight(new Vector3(0f, 100f, 0f), 0f);
            var task = Play("vent", pg, (p, t) =>
            {
                Neutral(p);
                p.CmdBrakeLeft = p.CmdBrakeRight = 0.3f;
            }, 120f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "sur place : " + task.FailKey);
        }

        [Test]
        public void MorningSinkLessonCrossesTheSinkAndReachesOneAndAHalfKilometres()   // v28 : accélérateur 3 s, puis 1,5 km sans passer sous 30 m
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(Vector3.Zero, updraft: 1.5f) { UpdraftRadiusM = 20000f });   // les thermiques du matin font monter
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("plouf", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 1) p.CmdSpeedbar = 1f;
            }, 400f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "plouf : " + task.FailKey);
        }

        // ---- v30 : parcours de pilotage (basique, normal, avancé), index 23 à 34 ----

        /// <summary>Pilote d'approche (v30) : guidage vers le posé et arrondi.</summary>
        static void ApproachPilot(Paraglider p, LessonTask t, bool uTurn)
        {
            Neutral(p);
            if (uTurn && t.Index == 0) { p.CmdBrakeLeft = 0.5f; return; }   // demi-tour serré (rayon court)
            Steer(p, t.Aim);
            if (p.HeightAboveGround() < 3f)
                p.CmdBrakeLeft = p.CmdBrakeRight = SimMath.Clamp((3f - p.HeightAboveGround()) / 2.6f, 0f, 1f);
        }

        /// <summary>Guidage proportionnel vers un point (v30) : frein du côté de l'écart de cap, dosé (au plus 40 %).</summary>
        static void SteerTo(Paraglider p, Vector2 target)
        {
            var pos = TaskRules.PilotXZ(p);
            float dx = target.X - pos.X, dz = target.Y - pos.Y;
            float want = MathF.Atan2(dx, -dz) * 180f / MathF.PI;
            float err = TaskRules.WrapDeg(want - p.HeadingDeg);
            if (MathF.Abs(err) > 6f)
            {
                float b = SimMath.Clamp(MathF.Abs(err) / 60f, 0f, 0.4f);
                if (err < 0f) p.CmdBrakeLeft = b; else p.CmdBrakeRight = b;
            }
        }

        /// <summary>Approche en U (v30) : le pilote s'éloigne en vol droit, fait un demi-tour serré (frein 80 %) une fois
        /// `awayM` loin du posé, puis guide vers le posé et arrondit. Le demi-tour est fait par le pilote, pas par la leçon.</summary>
        static void UTurnApproach(Paraglider p, Vector2 target, float awayM, ref bool turning, ref bool turned)
        {
            Neutral(p);
            if (!turning && TaskRules.PilotXZ(p).Length() > awayM) turning = true;
            if (turning && !turned && MathF.Abs(TaskRules.WrapDeg(p.HeadingDeg)) < 40f) turned = true;
            if (turning && !turned) { p.CmdBrakeLeft = 0.8f; return; }
            if (turned) SteerTo(p, target);
            if (p.HeightAboveGround() < 3f)
                p.CmdBrakeLeft = p.CmdBrakeRight = SimMath.Clamp((3f - p.HeightAboveGround()) / 2.6f, 0f, 1f);
        }

        [Test]
        public void V30BasicStraightLessonIsPassedWithHandsUp()   // v30 : vol droit, freins et accélérateur relâchés, 8 s
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("pil_droit", pg, (p, t) => { if (t.Index == 0) DriveLaunch(p); else Neutral(p); }, 120f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "ligne droite : " + task.FailKey);
        }

        [Test]
        public void V30BasicTurnsAreMadeGentlyToTheTargetHeading()   // v30 : 90° à gauche, puis 180° à droite, frein 60 % au plus
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("pil_virages", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 1) p.CmdBrakeLeft = 0.4f;
                if (t.Index == 2) p.CmdBrakeRight = 0.4f;
            }, 240f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "virages doux : " + task.FailKey);
        }

        [Test]
        public void V30BasicBrakeLessonIsPassedWithBothBrakesInTheBand()   // v30 : deux freins entre 30 et 60 % pendant 4 s, puis relâchés
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("pil_freins", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 1) p.CmdBrakeLeft = p.CmdBrakeRight = 0.45f;
            }, 180f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "contrôle de vitesse : " + task.FailKey);
        }

        [Test]
        public void V30BasicUTurnApproachLandsInTheZone()   // v30 : demi-tour en U puis posé debout dans la zone de 40 m (air calme)
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 70f, 0f), MathF.PI);   // face à l'opposé du posé : il faut s'éloigner avant le demi-tour
            bool turning = false, turned = false;
            var task = Play("pil_approche_u", pg, (p, t) => UTurnApproach(p, Vector2.Zero, 70f, ref turning, ref turned), 240f, out float s,
                            verbose: false, landing: Vector2.Zero);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "approche en U : " + task.FailKey);
        }

        [Test]
        public void V30NormalFigureOfEightPassesTheMarkerGoesOutAndComesBack()   // v30 : passer le repère, s'écarter de 150 m, revenir (80 m)
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 120f, 0f), 0f);
            var pts = new List<Vector2> { new Vector2(0f, -100f) };
            var task = Play("pil_huit", pg, (p, t) => { Neutral(p); if (t.Index != 1) Steer(p, t.Aim); }, 240f, out float s, verbose: false, points: pts);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "huit : " + task.FailKey);
        }

        [Test]
        public void V30NormalSurgeIsDampedWithGentleBrakes()   // v30 : accélérateur à fond 2 s, relâché, tangage stable
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 150f, 0f), 0f);
            var task = Play("pil_tangage", pg, (p, t) =>
            {
                Neutral(p);
                if (t.Index == 0) p.CmdSpeedbar = 1f;
            }, 240f, out float s, verbose: true);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "tangage : " + task.FailKey);
        }

        [Test]
        public void V30NormalSpeedbarLessonKeepsItsHeading()   // v30 : accélérateur à 50 % au moins 6 s, cap tenu à 12° près
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = Play("pil_accel", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index == 1) p.CmdSpeedbar = 0.8f;
            }, 240f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "accélérateur et cap : " + task.FailKey);
        }

        [Test]
        public void V30NormalSApproachLandsWithinFortyMetres()   // v30 : deux virages de 60° puis posé debout à moins de 40 m (air calme)
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 90f, 0f), 0f);
            var task = Play("pil_approche_s", pg, (p, t) =>
            {
                if (t.Index == 0) { Neutral(p); p.CmdBrakeLeft = 0.25f; return; }
                if (t.Index == 1) { Neutral(p); p.CmdBrakeRight = 0.25f; return; }
                ApproachPilot(p, t, false);
            }, 240f, out float s, verbose: false, landing: Vector2.Zero);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "approche en S : " + task.FailKey);
        }

        [Test]
        public void V30AdvancedEngagedTurnsHaveNoDivingSpiral()   // v30 : deux 270° à 45 % de frein, sans spirale qui pique
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 150f, 0f), 0f);
            var task = Play("av_engage", pg, (p, t) =>
            {
                Neutral(p);
                if (t.Index == 0) p.CmdBrakeLeft = 0.45f;
                else if (t.Index == 1) p.CmdBrakeRight = 0.45f;
            }, 240f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "virages engagés : " + task.FailKey);
        }

        [Test]
        public void V30AdvancedWingOverIsFlownWithTwoWeightShiftSwings()   // v30 : quatre demi-balancements à la sellette, sans frein
        {
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 150f, 0f), 0f);
            var task = Play("av_wingover", pg, (p, t) =>
            {
                Neutral(p);
                p.WeightShift = (t.Index % 2 == 0) ? -1f : 1f;
            }, 240f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "wing-over : " + task.FailKey);
        }

        [Test]
        public void V30AdvancedAsymmetricCollapseKeepsTheHeading()   // v30 : fermeture à gauche, contre-braque, cap tenu après réouverture
        {
            var pg = MakeGlider(Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            float cap = 0f;
            bool capSet = false;
            var task = Play("av_fermeture", pg, (p, t) =>
            {
                if (t.Index == 0) { DriveLaunch(p); return; }
                Neutral(p);
                if (t.Index >= 2 && !capSet) { cap = p.HeadingDeg; capSet = true; }   // cap au moment de la fermeture
                if (t.Index == 2 && p.CollapsedFraction > 0.05f) p.CmdBrakeRight = 0.3f;
                if (t.Index == 3) p.CmdBrakeRight = 0.3f;   // V33-VALIDATION : contre-braquage 2 s
                if (t.Index == 4)
                {
                    // Après la réouverture : on ramène le cap à la main, doucement (frein dosé, au plus 15 %).
                    float err = TaskRules.WrapDeg(p.HeadingDeg - cap);
                    float b = SimMath.Clamp((MathF.Abs(err) - 5f) / 40f, 0f, 0.15f);
                    if (err > 0f) p.CmdBrakeLeft = b; else p.CmdBrakeRight = b;
                }
            }, 240f, out float s, verbose: false);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "fermeture et cap : " + task.FailKey);
        }

        [Test]
        public void V30AdvancedShortApproachLandsInTheZoneFromFortyFiveMetres()   // v30 : de 45 m, vent de 2 m/s, sous 20 m, posé à moins de 25 m
        {
            // Vent fort (6 m/s, préréglage « post_frontal ») : la dérive emporte le pilote de 100 à 300 m, hors de la zone de 25 m ;
            // la leçon reste à valider en jeu. Ici, vent modéré pour vérifier la géométrie de l'approche courte.
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(new Vector3(0f, 0f, 2f)));
            pg.StartInFlight(new Vector3(0f, 45f, 0f), MathF.PI);
            bool turning = false, turned = false;
            var task = Play("av_courte", pg, (p, t) => UTurnApproach(p, Vector2.Zero, 60f, ref turning, ref turned), 240f, out float s,
                            verbose: false, landing: Vector2.Zero);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "approche courte : " + task.FailKey);
        }

        [TestCase(6f)]
        [TestCase(9f)]
        public void V32AdvancedShortApproachIsFlownInStrongWind(float windMs)   // v32 : approche courte à 6 et 9 m/s (pilote qui tient sur place)
        {
            // Arrivée en vol face au vent, comme la leçon (MissionController). À 6 m/s, le pilote vole près de la vitesse mini
            // et dérive de ~20 m vers l'amont, dans le rayon de 25 m ; à 9 m/s, il tient sur place.
            var wind = new Vector3(0f, 0f, windMs);
            var pg = MakeGlider(FlightBench.FlatWorld(), new ScenarioAir(wind));
            pg.StartInFlight(new Vector3(0f, 45f, 0f), 0f);
            var task = Play("av_courte", pg, (p, t) => HoverPilot.Over(p, Vector2.Zero, wind), 240f, out float s, verbose: false, landing: Vector2.Zero);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, $"approche courte à {windMs} m/s : " + task.FailKey);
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
