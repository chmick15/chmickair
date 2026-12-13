using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;

// Stages (v30) : 16 niveaux en trois stages (SIV au-dessus du lac, speedfly au Couloir du Speedfly, soaring à la Crête du Lac).
// Structure et progression ; faisabilité sur le relief réel (finesse du posé speedfly, portance de la crête, départ de la rive) ;
// un niveau joué par un pilote scripté (secours) ; textes présents en fr, en et es.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class StageTests
    {
        const float Dt = 1f / 120f;

        static StageExercise Level(string id) => StageCatalog.Find(id);

        [Test]
        public void ThreeStagesWithSevenFourAndFiveLevelsNumberedInOrder()
        {
            var all = StageCatalog.All();
            Assert.AreEqual(16, all.Count, "7 + 4 + 5 niveaux");
            var ids = new HashSet<string>();
            foreach (var e in all) Assert.IsTrue(ids.Add(e.Id), "identifiant unique : " + e.Id);
            foreach (var stage in StageCatalog.StageOrder)
            {
                int expected = stage == StageIds.Siv ? 7 : stage == StageIds.Speedfly ? 4 : 5;
                var levels = all.FindAll(e => e.StageId == stage);
                Assert.AreEqual(expected, levels.Count, stage + " : nombre de niveaux");
                for (int k = 0; k < levels.Count; k++) Assert.AreEqual(k + 1, levels[k].Level, stage + " : rang");
            }
        }

        [Test]
        public void EveryLevelHasAKnownPresetASmallRewardAndABuildableStepList()
        {
            var region = TestData.Region;
            foreach (var e in StageCatalog.All())
            {
                Assert.IsNotNull(WeatherPreset.ById(e.Preset), e.Id + " : préréglage connu (" + e.Preset + ")");
                Assert.That(e.RewardCoins, Is.InRange(2, 5), e.Id + " : 2 à 5 pièces");
                var site = StageCatalog.SiteOf(e, region);
                Assert.IsNotNull(site, e.Id + " : lieu");
                var task = StageCatalog.Build(e, StageCatalog.LandingOf(e, region), StageCatalog.PointsOf(e, region), site);
                Assert.That(task.Count, Is.GreaterThan(0), e.Id + " : au moins une étape");
                foreach (var st in task.Steps) Assert.IsNotEmpty(st.TextKey, e.Id + " : consigne");
                Assert.IsNotNull(StageCatalog.AsLesson(e), e.Id + " : vue leçon");
            }
        }

        [Test]
        public void LevelsUnlockOneAfterTheOtherAndPayTheirCoinsOnce()
        {
            var flags = new Dictionary<string, object>();
            var sp = new StageProgress(flags);
            var s1 = Level("spd_1");
            var s2 = Level("spd_2");
            Assert.IsTrue(sp.Unlocked(s1), "premier niveau ouvert");
            Assert.IsFalse(sp.Unlocked(s2), "deuxième niveau fermé tant que le premier n'est pas réussi");
            Assert.IsTrue(sp.Pass("spd_1", out bool paid), "première réussite");
            Assert.IsTrue(paid, "pièces de la première réussite");
            Assert.IsTrue(sp.Unlocked(s2), "le niveau suivant s'ouvre");
            Assert.IsFalse(sp.Pass("spd_1", out bool paidAgain), "rejouer ne redonne rien");
            Assert.IsFalse(paidAgain, "pièces payées une seule fois");
            Assert.AreEqual(1, sp.PassedIn(StageIds.Speedfly, StageCatalog.All()));
            var reloaded = new StageProgress(flags);
            Assert.IsTrue(reloaded.Passed("spd_1"), "la réussite est dans les flags de l'inventaire");
            Assert.AreEqual("spd_1", StageCatalog.Previous(s2).Id);
            Assert.AreEqual("spd_3", StageCatalog.Next(Level("spd_2")).Id);
            Assert.IsNull(StageCatalog.Next(Level("spd_4")), "dernier niveau : rien après");
        }

        [Test]
        public void SpeedflyLandingTargetNeedsLessGlideThanTheCometaHasAtTrim()   // faisabilité : finesse requise contre finesse de la Cometa 1
        {
            var region = TestData.Region;
            var e = Level("spd_4");
            var site = StageCatalog.SiteOf(e, region);
            var target = StageCatalog.LandingOf(e, region).Value;
            float groundTarget = region.GroundAt(target.X, target.Y);
            float length = Vector2.Distance(new Vector2(site.X, site.Z), target);
            float loss = site.Y - groundTarget;
            float required = length / loss;
            float cometa = WingSpec.Cometa().TargetGlide;
            TestContext.WriteLine($"posé speedfly : {length:F0} m, perte {loss:F0} m, finesse requise {required:F2} ; Cometa 1 : {cometa:F1}");
            Assert.That(loss, Is.GreaterThan(100f), "le posé est nettement plus bas que le décollage");
            Assert.That(required, Is.LessThanOrEqualTo(cometa * 0.85f), "réussite atteignable en planant, avec marge");
            Assert.AreEqual(StageCatalog.SpeedflyTargetM, length, 1f);
        }

        [Test]
        public void SpeedflySlalomGatesAlternateAcrossTheFallLine()
        {
            var region = TestData.Region;
            var e = Level("spd_2");
            var site = StageCatalog.SiteOf(e, region);
            var pts = StageCatalog.PointsOf(e, region);
            Assert.AreEqual(3, pts.Count);
            double h = site.HeadingDeg * Math.PI / 180.0;
            var f = new Vector2((float)Math.Sin(h), -(float)Math.Cos(h));
            var right = new Vector2(-f.Y, f.X);
            float prevAlong = 0f;
            for (int k = 0; k < pts.Count; k++)
            {
                var d = pts[k] - new Vector2(site.X, site.Z);
                float along = Vector2.Dot(d, f), lat = Vector2.Dot(d, right);
                Assert.That(along, Is.GreaterThan(prevAlong), "les balises avancent dans la pente");
                Assert.AreEqual(k % 2 == 0 ? 1 : -1, Math.Sign(lat), "alternance droite / gauche");
                Assert.That(Math.Abs(lat), Is.EqualTo(StageCatalog.SpeedflyGateLatM).Within(1f));
                prevAlong = along;
            }
        }

        [Test]
        public void SoaringCrestHasRidgeLiftOnMostOfTheTimeWithTheSoaringPreset()   // faisabilité : bande et gain de 20 m
        {
            var region = TestData.Region;
            var e = Level("sor_1");
            var site = StageCatalog.SiteOf(e, region);
            var share = MissionFeasibility.LiftShare(region, WeatherPreset.ById(e.Preset), site.X, site.Z, 1500f, MissionFeasibility.LiftSinkMs);
            TestContext.WriteLine($"portance de crête (préréglage {e.Preset}) : {share:F2} des instants");
            Assert.That(share, Is.GreaterThanOrEqualTo(MissionFeasibility.LiftMinShare), "ascendance de pente assez souvent pour tenir la bande");
        }

        /// <summary>Pilote de crête (v32) : vol le long de la crête pour gagner de la hauteur (cap en crabe, freins seuls).</summary>
        static void RidgeLoiter(Paraglider p, Weather w, float targetZ, float xMin, float xMax, ref int dir)
        {
            Vector3 q = p.PilotWorldPosition();
            if (dir > 0 && q.X > xMax) dir = -1;
            if (dir < 0 && q.X < xMin) dir = 1;
            float ez = q.Z - targetZ;
            Vector3 wind = w.WindAt(q);
            float gx = dir * 4f, gz = -SimMath.Clamp(0.3f * ez, -3f, 3f);
            float ax = gx - wind.X, az = gz - wind.Z;
            float want = MathF.Atan2(ax, -az) * 180f / MathF.PI;
            float err = FlightBench.WrapF(want - p.CanopyHeadingDeg, -180f, 180f);
            float f = SimMath.Clamp(MathF.Abs(err) / 30f, 0f, 1f) * 0.3f;
            p.CmdBrakeRight = err > 0f ? f : 0f;
            p.CmdBrakeLeft = err < 0f ? f : 0f;
        }

        /// <summary>Posé sur la crête (v32) : pilote scripté dans le vol réel (préréglage « soaring », 8 à 9 m/s de vent de nord) :
        /// 60 s de crête pour gagner de la hauteur, puis tient sur place au-dessus du décollage et descend (oreilles à moins de
        /// 30 m du posé). Finale sous 15 m : sans oreilles ni accélérateur, 15 % de frein au plus (le pilote garde sa vitesse ;
        /// tenir sur place à 50-60 % de frein près du sol finissait en chute de 4 m/s et en crash).</summary>
        [Test]
        public void SoaringCrestLandingIsFlownFromTheRidgeWithTheSoaringPreset()
        {
            var region = TestData.Region;
            var e = Level("sor_4");
            var site = StageCatalog.SiteOf(e, region);
            var target = StageCatalog.LandingOf(e, region).Value;
            var w = new Weather(region, WeatherPreset.ById(e.Preset), 1) { Dynamic = false };
            var spec = WingSpec.BiosS();
            var pg = new Paraglider(spec, region.Hf, w) { PilotMass = 85f - spec.CanopyMass, LakeLevel = region.LakeLevel };
            float g0 = region.GroundAt(site.X, site.Z);
            pg.StartInFlight(new Vector3(site.X, g0 + 40f, site.Z), site.HeadingDeg * MathF.PI / 180f);
            var task = StageCatalog.Build(e, target, StageCatalog.PointsOf(e, region), site);
            int dir = 1;
            float t = 0f;
            const float FinalM = 15f;   // finale : sous 15 m, sans oreilles, sans accélérateur, 15 % de frein au plus
            for (; t < 300f && task.Status == TaskStatus.Running; t += Dt)
            {
                if (t < 60f) RidgeLoiter(pg, w, site.Z - 80f, site.X - 100f, site.X + 100f, ref dir);
                else
                {
                    var pz = TaskRules.PilotXZ(pg);
                    // Tient sur place dans l'ascendance et descend aux oreilles au-dessus du posé ; finale sous FinalM sans oreilles.
                    HoverPilot.Over(pg, target, w.WindAt(pg.PilotWorldPosition()), 3f, 14f, FinalM);
                    pg.BigEars = Vector2.Distance(pz, target) < 30f && pg.HeightAboveGround() > FinalM;
                }
                w.Step(Dt);
                pg.Step(Dt);
                task.Update(pg, Dt);
            }
            TestContext.WriteLine($"posé crête : {task.Status} à {t:F1} s, étape {task.Index}/{task.Count}, échec « {task.FailKey} », état {pg.CurrentState}, hauteur {pg.HeightAboveGround():F0} m");
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "posé sur la crête : " + task.FailKey);
        }

        [Test]
        public void SivStartsFromTheLakeShoreFacingTheWater()
        {
            var region = TestData.Region;
            var site = StageCatalog.SiteOf(Level("siv_1"), region);
            Assert.That(site.Y, Is.LessThan(region.LakeLevel + 8f), "la rive est au niveau du lac");
            // Cap 0 : la pente de devant est vers −z (convention des décollages) ; l'eau doit commencer à quelques dizaines de mètres.
            Assert.That(region.GroundAt(site.X, site.Z - 60f), Is.LessThanOrEqualTo(region.LakeLevel + 0.5f), "eau droit devant, à 60 m");
            Assert.That(region.GroundAt(site.X, site.Z), Is.GreaterThan(region.LakeLevel + 1f), "le départ est sur la terre");
        }

        [Test]
        public void SivReserveLevelIsPassedWhenTheReserveIsOpen()   // scénario scripté : secours déployé à 150 m, niveau réussi
        {
            var pg = new Paraglider(WingSpec.BiosS(), LessonScenarioTests.Slope(0f), new ScenarioAir(Vector3.Zero));
            pg.Rescue.Equipped = true;
            pg.StartInFlight(new Vector3(0f, StageCatalog.SivStartAglM, 0f), 0f);
            var task = StageCatalog.Build(Level("siv_7"));
            Assert.IsFalse(task.Steps[0].Done(pg, Dt), "pas de réussite avant le secours");
            Assert.IsTrue(pg.DeployRescue(), "le secours s'ouvre à 150 m");
            for (int i = 0; i < 120 * 4 && task.Status == TaskStatus.Running; i++)
            {
                pg.Step(Dt);
                task.Update(pg, Dt);
            }
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "niveau réussi, le secours ouvert ne compte pas comme une fin de vol");
        }

        [Test]
        public void SivLevelsWithCollapsesRunWithTheIncidentsOn()
        {
            foreach (var id in new[] { "siv_2", "siv_3" }) Assert.IsTrue(Level(id).NeedsIncidents, id + " : incidents activés");
            Assert.IsFalse(Level("siv_1").NeedsIncidents, "oreilles : pas de fermeture");
            foreach (var e in StageCatalog.All())
                if (e.StageId == StageIds.Siv) Assert.IsTrue(e.NeedsRescue, e.Id + " : secours prêté");
        }

        [Test]
        public void TheSpeedflyAdviceNamesTheCometaWithAHarnessAndAFullFaceHelmet()
        {
            var g = StageGear.Speedfly;
            Assert.AreEqual(3, g.Length);
            Assert.AreEqual("wing", g[0].Slot);
            Assert.AreEqual("chmick_cometa", g[0].Model, "Cometa 1 en premier");
            Assert.AreEqual("nanard_mini", g[0].AltModel, "Mini en repli");
            Assert.AreEqual("harness_light", g[1].Model, "sellette légère");
            Assert.AreEqual("helmet_pro", g[2].Model, "casque intégral");
        }

        [Test]
        public void EveryStageTextExistsInFrenchEnglishAndSpanish()
        {
            var table = ReadStrings();
            var keys = new List<string> { "MS_SECTION_STAGES", "ST_STARTED", "ST_PASSED", "ST_PASSED_PAY", "ST_NEXT", "ST_STAGE_DONE",
                "ST_FAILED", "ST_PASSED_TITLE", "ST_RESULT_LINE", "ST_LOCKED", "ST_FACT_LEVELS", "ST_FACT_RESCUE", "ST_FACT_GEAR",
                "ST_GEAR_ITEM", "ST_GEAR_HAVE", "ST_GEAR_NEED", "ST_GEAR_EQUIP", "ST_GEAR_DONE", "ST_GEAR_ALREADY",
                "ST_STAGE_SIV", "ST_STAGE_SPEEDFLY", "ST_STAGE_SOARING" };
            foreach (var e in StageCatalog.All())
            {
                keys.Add(e.NameKey);
                keys.Add(e.BriefKey);
                foreach (var st in Lessons(e).Steps) keys.Add(st.TextKey);
            }
            foreach (var k in keys)
            {
                Assert.IsTrue(table.TryGetValue(k, out var cells), "clé absente : " + k);
                for (int c = 0; c < 3; c++) Assert.IsNotEmpty(cells[c], k + " : langue " + c);
            }
        }

        static LessonTask Lessons(StageExercise e)
        {
            var region = TestData.Region;
            return StageCatalog.Build(e, StageCatalog.LandingOf(e, region), StageCatalog.PointsOf(e, region), StageCatalog.SiteOf(e, region));
        }

        /// <summary>Lit strings.csv (fr, en, es) : clé → trois textes. Guillemets gérés, sans retour à la ligne dans les textes.</summary>
        static Dictionary<string, string[]> ReadStrings()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !Directory.Exists(Path.Combine(d.FullName, "unity"))) d = d.Parent;
            var path = Path.Combine(d.FullName, "unity/ChMickair/Assets/StreamingAssets/i18n/strings.csv");
            var table = new Dictionary<string, string[]>();
            foreach (var line in File.ReadAllLines(path))
            {
                var cells = ParseCsvLine(line);
                if (cells.Count >= 4 && !table.ContainsKey(cells[0])) table[cells[0]] = new[] { cells[1], cells[2], cells[3] };
            }
            return table;
        }

        static List<string> ParseCsvLine(string line)
        {
            var list = new List<string>();
            var cur = new System.Text.StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (quoted)
                {
                    if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                    else if (ch == '"') quoted = false;
                    else cur.Append(ch);
                }
                else if (ch == '"') quoted = true;
                else if (ch == ',') { list.Add(cur.ToString()); cur.Clear(); }
                else cur.Append(ch);
            }
            list.Add(cur.ToString());
            return list;
        }
    }
}
