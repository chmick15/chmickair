using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Missions et école (jalon 6) : balises dans l'ordre, distance, gain, posé de précision, leçons (échec sur crash,
// enchaînement), catalogue contre la région réelle, progression et sauvegarde.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class MissionTests
    {
        const float Dt = 1f / 120f;

        static Paraglider Flat(Atmosphere air) => new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), air);

        // ------------------------------------------------------------------
        // Balises
        // ------------------------------------------------------------------

        [Test]
        public void GateCountsOnlyTheNextGateInOrder()   // une balise hors ordre ne compte pas ; dans l'ordre, si
        {
            var c = new GateCourse(new List<Gate> { new Gate(0f, 0f, 100f), new Gate(1000f, 0f, 100f) });
            Assert.IsFalse(c.Update(1000f, 0f), "la 2e balise, franchie avant la 1re, ne compte pas");
            Assert.AreEqual(0, c.Passed);
            Assert.IsTrue(c.Update(0f, 0f), "1re balise validée");
            Assert.IsFalse(c.Completed);
            Assert.IsTrue(c.Update(1000f, 0f), "2e balise validée ensuite");
            Assert.IsTrue(c.Completed);
            Assert.IsNull(c.Next);
        }

        [Test]
        public void GateRadiusIsRespected()   // cylindre de rayon R : dedans compte, dehors non
        {
            var c = new GateCourse(new List<Gate> { new Gate(0f, 0f, 100f) });
            Assert.IsFalse(c.Update(150f, 0f));
            Assert.IsFalse(c.Update(0f, 100.5f));
            Assert.IsTrue(c.Update(99f, 0f));
        }

        [Test]
        public void GatesTaskTimesTheCourseFromTakeOff()   // parcours terminé dès le premier passage : temps > 0, succès
        {
            var pg = Flat(new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 80f, 0f), 0f);
            var task = new GatesTask(new List<Gate> { new Gate(0f, 0f, 150f) });
            for (int i = 0; i < 20 * 120 && task.Status == TaskStatus.Running; i++) { pg.Step(Dt); task.Update(pg, Dt); }
            Assert.AreEqual(TaskStatus.Succeeded, task.Status);
            Assert.That(task.Score, Is.GreaterThan(0f).And.LessThan(2f), "temps de parcours, en secondes");
        }

        // ------------------------------------------------------------------
        // Distance, gain, posé
        // ------------------------------------------------------------------

        [Test]
        public void DistanceTaskSucceedsOnceFarEnoughFromTheLaunch()   // 10 m/s de vent arrière : 300 m à vol d'oiseau atteints
        {
            var pg = Flat(new ScenarioAir(new Vector3(0f, 0f, -10f)));
            pg.StartInFlight(new Vector3(0f, 200f, 0f), 0f);
            var task = new DistanceTask(0f, 0f, 300f);
            for (int i = 0; i < 120 * 120 && task.Status == TaskStatus.Running; i++) { pg.Step(Dt); task.Update(pg, Dt); }
            Assert.AreEqual(TaskStatus.Succeeded, task.Status);
            Assert.That(task.MaxM, Is.GreaterThanOrEqualTo(300f));
        }

        [Test]
        public void GainTaskCountsOnlyClimbsInLift()   // ascendant de 3 m/s : 20 m de gain cumulés, le plancher ne compte pas
        {
            var pg = Flat(new ScenarioAir(Vector3.Zero, updraft: 3f));
            pg.StartInFlight(new Vector3(0f, 100f, 0f), 0f);
            var task = new GainTask(20f);
            for (int i = 0; i < 120 * 120 && task.Status == TaskStatus.Running; i++) { pg.Step(Dt); task.Update(pg, Dt); }
            Assert.AreEqual(TaskStatus.Succeeded, task.Status);
            Assert.That(task.GainM, Is.GreaterThanOrEqualTo(20f));
        }

        [Test]
        public void GainTaskIgnoresSinkingAir()   // air calme : le pilote descend, rien ne se cumule, et le posé fait échouer
        {
            var pg = Flat(new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 30f, 0f), 0f);
            var task = new GainTask(20f);
            for (int i = 0; i < 120 * 60 && task.Status == TaskStatus.Running; i++) { pg.Step(Dt); task.Update(pg, Dt); }
            Assert.AreEqual(0f, task.GainM, 0.01f);
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.That(task.FailKey, Is.EqualTo("MS_FAIL_LANDED").Or.EqualTo("MS_FAIL_CRASH"), "posé ou chute, selon la vitesse");
        }

        [Test]
        public void PrecisionScoreFallsFromHundredAtTheCentreToZeroAtFiftyMetres()
        {
            Assert.AreEqual(100f, PrecisionTask.Points(0f), 0.01f);
            Assert.AreEqual(50f, PrecisionTask.Points(25f), 0.01f);
            Assert.AreEqual(0f, PrecisionTask.Points(50f), 0.01f);
            Assert.AreEqual(0f, PrecisionTask.Points(120f), 0.01f);
        }

        /// <summary>Atterrissage simulé à vent de face : renvoie le point posé (x, z) pour un départ en (0, 60 m, 0).</summary>
        static Vector2 LandingPoint(float windZ, out TaskStatus status)
        {
            var pg = Flat(new ScenarioAir(new Vector3(0f, 0f, windZ)));
            pg.StartInFlight(new Vector3(0f, 60f, 0f), 0f);
            for (int i = 0; i < 200 * 120 && pg.CurrentState != Paraglider.State.Landed && pg.CurrentState != Paraglider.State.Crashed; i++)
            {
                float b = SimMath.Clamp((3f - pg.HeightAboveGround()) / 2.6f, 0f, 1f);
                pg.CmdBrakeLeft = pg.CmdBrakeRight = b;
                pg.Step(Dt);
            }
            status = pg.CurrentState == Paraglider.State.Landed ? TaskStatus.Succeeded : TaskStatus.Failed;
            var p = pg.PilotWorldPosition();
            return new Vector2(p.X, p.Z);
        }

        [Test]
        public void PrecisionTaskScoresALandingNearTheTargetAndFailsOneFarAway()
        {
            var spot = LandingPoint(3f, out var st);
            Assert.AreEqual(TaskStatus.Succeeded, st, "posé de référence");

            var near = Flat(new ScenarioAir(new Vector3(0f, 0f, 3f)));
            near.StartInFlight(new Vector3(0f, 60f, 0f), 0f);
            var task = new PrecisionTask(spot.X + 10f, spot.Y);   // cible à 10 m du posé
            for (int i = 0; i < 200 * 120 && task.Status == TaskStatus.Running; i++)
            {
                float b = SimMath.Clamp((3f - near.HeightAboveGround()) / 2.6f, 0f, 1f);
                near.CmdBrakeLeft = near.CmdBrakeRight = b;
                near.Step(Dt);
                task.Update(near, Dt);
            }
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "posé à 10 m de la cible : réussi");
            Assert.That(task.Score, Is.InRange(60f, 85f), "score : 100 − 10/50 × 100 = 80 (à quelques mètres près)");

            var far = Flat(new ScenarioAir(new Vector3(0f, 0f, 3f)));
            far.StartInFlight(new Vector3(0f, 60f, 0f), 0f);
            var miss = new PrecisionTask(spot.X + 200f, spot.Y);
            for (int i = 0; i < 200 * 120 && miss.Status == TaskStatus.Running; i++)
            {
                float b = SimMath.Clamp((3f - far.HeightAboveGround()) / 2.6f, 0f, 1f);
                far.CmdBrakeLeft = far.CmdBrakeRight = b;
                far.Step(Dt);
                miss.Update(far, Dt);
            }
            Assert.AreEqual(TaskStatus.Failed, miss.Status, "posé à 200 m : raté");
            Assert.AreEqual("MS_FAIL_PRECISION_FAR", miss.FailKey);
        }

        // ------------------------------------------------------------------
        // Leçons
        // ------------------------------------------------------------------

        [Test]
        public void EachLessonHasItsSteps()   // trente-cinq leçons (v17, v26, v28, v30), étapes dans l'ordre pédagogique
        {
            var expected = new Dictionary<string, int>
            {
                { "prevol", 9 }, { "gonflage", 3 }, { "decollage", 3 }, { "virages", 3 }, { "sellette", 3 }, { "oreilles", 3 },
                { "thermique", 3 }, { "premier_vol", 3 }, { "approche", 2 }, { "brevet_pilote", 3 }, { "siv_asym", 5 }, { "siv_frontale", 5 },
                { "pente", 2 }, { "soaring", 4 }, { "acro", 3 }, { "speedfly", 3 }, { "longue", 3 }, { "triangle", 4 },
                { "descente", 4 }, { "centrage", 4 }, { "manche", 2 }, { "vent", 2 }, { "plouf", 3 },
                { "pil_droit", 2 }, { "pil_virages", 3 }, { "pil_freins", 3 }, { "pil_approche_u", 2 }, { "pil_huit", 4 },
                { "pil_tangage", 2 }, { "pil_accel", 3 }, { "pil_approche_s", 3 }, { "av_engage", 2 }, { "av_wingover", 4 },
                { "av_fermeture", 5 }, { "av_courte", 2 },
                // V33-LECONS : compléments, acro au-dessus du lac, speedfly (index 35 à 49).
                { "pf_arrondi", 3 }, { "pf_plier", 3 },
                { "acro_roulis", 2 }, { "acro_tangage", 2 }, { "acro_wingover", 2 }, { "acro_wingover_serie", 2 }, { "acro_360", 2 }, { "acro_abattee", 3 },
                { "spf_gonflage", 3 }, { "spf_court", 2 }, { "spf_pente", 2 }, { "spf_slalom", 5 }, { "spf_balises", 4 }, { "spf_vitesse", 4 }, { "spf_pose", 3 },
                // Chantier 9 : figures à régime (index 50 à 54) : préparer, entrer, tenir, sortir.
                { "acro_looping", 4 }, { "acro_spirale", 4 }, { "acro_sat", 4 }, { "acro_helico", 4 }, { "acro_infinity", 4 },
                // Chantier 1b (L5) : « Choisir sa voile » (index 55) : ouvrir la boutique, choisir une taille, essayer, acheter ou équiper.
                { "choix_voile", 4 },
            };
            var all = LessonCatalog.All();
            Assert.AreEqual(expected.Count, all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                Assert.AreEqual(i, all[i].Index, "ordre des leçons");
                Assert.AreEqual(expected[all[i].Id], LessonCatalog.Build(all[i], null, LessonCatalog.PointsOf(all[i], TestData.Region)).Count, "étapes de " + all[i].Id);
            }
        }

        [Test]
        public void ACrashFailsTheLessonWithItsReason()   // chute en vol : la leçon échoue, avec la raison « écrasé »
        {
            var pg = Flat(new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
            pg.Pilot.Velocity = new Vector3(0f, -9f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            var def = LessonCatalog.All().Find(d => d.Id == "virages");
            var task = LessonCatalog.Build(def);
            for (int i = 0; i < 10 * 120 && task.Status == TaskStatus.Running; i++) { pg.Step(Dt); task.Update(pg, Dt); }
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual("LS_FAIL_CRASH", task.FailKey);
        }

        // ------------------------------------------------------------------
        // Catalogue contre la région réelle
        // ------------------------------------------------------------------

        [Test]
        public void EveryMissionPointExistsInTheRegionWithTheRightType()
        {
            var r = TestData.Region;
            foreach (var m in MissionCatalog.All())
                Assert.AreEqual("", MissionCatalog.Check(m, r), m.Id);
            foreach (var d in LessonCatalog.All())
            {
                var p = LessonCatalog.SiteOf(d, r);
                Assert.IsNotNull(p, "lieu de leçon " + d.Id);
                // V33-LECONS : l'acro part de la rive du lac (point du stage SIV, type « shore »).
                Assert.AreEqual(d.Site == LessonCatalog.AcroSiteId ? "shore" : d.Start == LessonStart.Ground ? "takeoff" : "landing", p.Type, "type du lieu de " + d.Id);
                if (d.Landing != "") Assert.AreEqual("landing", r.Poi(d.Landing)?.Type, "posé visé de " + d.Id);
            }
        }

        [Test]
        public void MissionTargetsAreInsideTheMapAndReachable()   // distance : le point à la distance demandée est dans la carte, au moins dans une direction
        {
            var r = TestData.Region;
            foreach (var m in MissionCatalog.All())
            {
                if (m.Kind != MissionKind.Distance && m.Kind != MissionKind.Altitude) continue;
                var l = r.Poi(m.Launch);
                bool reachable = false;
                for (int k = 0; k < 16 && !reachable; k++)
                {
                    double a = k * Math.PI / 8.0;
                    float x = l.X + (float)Math.Cos(a) * (m.Kind == MissionKind.Distance ? m.TargetM : 0f);
                    float z = l.Z + (float)Math.Sin(a) * (m.Kind == MissionKind.Distance ? m.TargetM : 0f);
                    reachable = r.Hf.Contains(x, z, 0f);
                }
                Assert.IsTrue(reachable, m.Id + " : la distance demandée sort de la carte");
            }
        }

        [Test]
        public void GateMissionsHaveOrderedGatesInsideTheMap()
        {
            var r = TestData.Region;
            foreach (var m in MissionCatalog.All())
            {
                if (m.Kind != MissionKind.Gates) continue;
                var gates = MissionCatalog.GatesOf(m, r);
                Assert.AreEqual(m.GatePois.Length, gates.Count, m.Id);
                Assert.That(gates.Count, Is.GreaterThanOrEqualTo(2), m.Id + " : au moins deux balises");
                foreach (var g in gates) Assert.IsTrue(r.Hf.Contains(g.X, g.Z, 0f), m.Id);
            }
        }

        [Test]
        public void EveryMissionBuildsItsTask()
        {
            var r = TestData.Region;
            foreach (var m in MissionCatalog.All())
            {
                var t = MissionCatalog.Build(m, r);
                Assert.IsNotNull(t, m.Id);
                Assert.AreEqual(TaskStatus.Running, t.Status, m.Id);
            }
        }

        // ------------------------------------------------------------------
        // Progression et sauvegarde
        // ------------------------------------------------------------------

        [Test]
        public void LessonsUnlockOneAfterAnother()   // la leçon N exige la N−1 réussie
        {
            var all = LessonCatalog.All();
            var p = new MissionProgress(new Dictionary<string, object>());
            Assert.IsTrue(p.LessonUnlocked(all[0], all));
            Assert.IsFalse(p.LessonUnlocked(all[1], all));
            Assert.IsTrue(p.PassLesson("prevol"));
            Assert.IsFalse(p.PassLesson("prevol"), "réussite déjà acquise");
            Assert.IsTrue(p.LessonUnlocked(all[1], all));
            Assert.IsFalse(p.LessonUnlocked(all[2], all));
        }

        [Test]
        public void MissionsNeedTheirLicence()
        {
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags);
            var mission = MissionCatalog.Find("gates_brise");   // licence SIV
            Assert.IsFalse(p.MissionUnlocked(mission));
            Assert.IsTrue(p.GrantLicence("siv"));
            Assert.IsTrue(p.MissionUnlocked(mission));
            Assert.IsTrue(p.MissionUnlocked(MissionCatalog.Find("gates_brise")) && p.HasLicence(""), "sans licence : toujours ouvert");
        }

        [Test]
        public void BestScoreKeepsTheBetterRunAndPayOnlyOnce()   // balises : le plus bas temps ; pièces une seule fois
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var gates = MissionCatalog.Find("gates_cumulus");
            p.Record(gates, true, 800, out bool pay1);
            p.Record(gates, true, 650, out bool pay2);
            p.Record(gates, true, 900, out bool pay3);
            Assert.IsTrue(pay1);
            Assert.IsFalse(pay2);
            Assert.IsFalse(pay3);
            Assert.AreEqual(650, p.Best(gates.Id), 0.001);
            Assert.AreEqual(3, p.Tries(gates.Id));
            Assert.IsTrue(p.MissionDone(gates.Id));

            var dist = MissionCatalog.Find("dist_alpages_3");
            p.Record(dist, false, 1200, out _);
            Assert.IsTrue(double.IsNaN(p.Best(dist.Id)), "un échec ne fait pas de meilleur score");
            Assert.IsFalse(p.MissionDone(dist.Id));
            p.Record(dist, true, 3100, out _);
            p.Record(dist, true, 3050, out _);
            Assert.AreEqual(3100, p.Best(dist.Id), 0.001, "distance : le plus long");
        }

        [Test]
        public void ProgressSurvivesASaveAndLoad()   // même écriture JSON que progress.json, relue à l'identique
        {
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags);
            p.PassLesson("gonflage");
            p.PassLesson("decollage");
            p.GrantLicence("decollage");
            p.Record(MissionCatalog.Find("dist_alpages_3"), true, 3200, out _);
            string json = JsonWriter.Write(new Dictionary<string, object> { { "flags", flags } });
            var back = (Dictionary<string, object>)MiniJson.Parse(json);
            var flags2 = (Dictionary<string, object>)back["flags"];
            var q = new MissionProgress(flags2);
            Assert.IsTrue(q.LessonPassed("decollage"));
            Assert.IsFalse(q.LessonPassed("virages"));
            Assert.IsTrue(q.HasLicence("decollage"));
            Assert.AreEqual(3200, q.Best("dist_alpages_3"), 0.001);
            Assert.IsTrue(q.MissionDone("dist_alpages_3"));
        }
    }
}
