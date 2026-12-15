using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using NUnit.Framework;

// Chantier 1b, semaine 1 : L1 (recommandation complète par leçon), L2 (conseils d'échec : décrochage, fermeture, balise), L3 (briefs qui
// enseignent la physique actuelle), prévisualisation des objectifs (tous visibles, mesure en direct) et MS1 à MS3 (voile conseillée par
// mission, briefs, barème des récompenses sans double paiement). Les 50 leçons du jeu, pas les 18 de la spécification d'origine.
namespace ChMickair.Sim.Tests
{
    public class V33Chantier1bTests
    {
        const float Dt = 1f / 120f;

        // ---------- strings.csv ----------
        static Dictionary<string, string[]> _csv;
        static Dictionary<string, string[]> Csv()
        {
            if (_csv != null) return _csv;
            var text = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../unity/ChMickair/Assets/StreamingAssets/i18n/strings.csv"));
            var map = new Dictionary<string, string[]>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cell.Append(c);
                    continue;
                }
                if (c == '"') quoted = true;
                else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(cell.ToString()); cell.Clear();
                    if (row.Count >= 4) map[row[0]] = new[] { row[1], row[2], row[3] };
                    row = new List<string>();
                }
                else cell.Append(c);
            }
            return _csv = map;
        }

        static string T(string key, int lang = 0)
        {
            Assert.IsTrue(Csv().TryGetValue(key, out var t), "clé absente de strings.csv : " + key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(t[lang]), key + " vide (langue " + lang + ")");
            return t[lang];
        }

        static readonly string[] Langs = { "fr", "en", "es" };

        // ---------- L1 : recommandation complète ----------

        [Test]
        public void EveryLessonHasAWingFromTheRangeAndALicenceStory()
        {
            var all = LessonCatalog.All();
            Assert.That(all.Count, Is.EqualTo(56), "56 leçons dans le jeu (pas 18) : 50 + 5 figures (chantier 9) + « Choisir sa voile » (L5)");
            foreach (var d in all)
            {
                var a = LessonAdvice.Of(d, all);
                Assert.IsNotEmpty(a.WingKey, d.Id + " : voile conseillée");
                Assert.IsNotNull(WingRange.Find(a.WingKey), d.Id + " : « " + a.WingKey + " » est dans les 24 modèles");
                Assert.AreEqual(d.Licence ?? "", a.LicenceGranted, d.Id);
                Assert.AreEqual(d.RewardCoins, a.Coins, d.Id);
                Assert.AreEqual(d.LicenceBonus, a.LicenceBonus, d.Id);
                T(WingRange.Find(a.WingKey).NameKey);
                if (a.LicenceRequired != "") Assert.That(Array.IndexOf(LessonAdvice.LicenceOrder, a.LicenceRequired), Is.GreaterThanOrEqualTo(0), d.Id);
            }
            Assert.AreEqual(24, WingRange.Models.Count, "la gamme compte 24 modèles");
        }

        [Test]
        public void WingTableHasNoStrayEntries()
        {
            var ids = new HashSet<string>(LessonCatalog.All().Select(l => l.Id));
            foreach (var k in new[] { "prevol", "triangle", "pil_accel", "spf_pose", "acro_360", "pf_plier" }) Assert.IsTrue(ids.Contains(k), k);
            Assert.AreEqual("", LessonAdvice.WingOfLesson("inconnue"));
        }

        [Test]
        public void RecommendedWingMatchesTheLevelOfTheLesson()
        {
            var all = LessonCatalog.All();
            foreach (var d in all)
            {
                var a = LessonAdvice.Of(d, all);
                var m = WingRange.Find(a.WingKey);
                int rank = LessonAdvice.Rank(a.LicenceRequired);
                var family = WingAdvice.FamilyOf(m);
                // Niveau du vendeur de la voile (0 à 3) : au plus le brevet déjà obtenu + 2 (Piej Cross 5 dès le thermique, comme à la spec).
                Assert.That(m.Tier, Is.LessThanOrEqualTo(rank + 2), d.Id + " : voile trop exigeante pour ce niveau");
                // Un parakite (freins courts) n'est conseillé qu'après le brevet SIV, ou prêté par l'école.
                if (family == WingFamily.Parakite) Assert.That(rank >= 3 || a.WingLent, d.Id + " : parakite avant le SIV");
                // Oreilles et descente rapide : jamais sur une mini-voile (les oreilles descendent peu).
                if (d.Id == "oreilles" || d.Id == "descente") Assert.AreNotEqual(WingFamily.Parakite, family, d.Id);
                // Fermetures provoquées : une voile tolérante (famille douce, les fermetures se rouvrent).
                if (d.NeedsIncidents) Assert.AreEqual(WingFamily.Gentle, family, d.Id + " : fermetures sur voile douce");
                // Voltige : famille hors EN (Acro).
                if (d.Tier == LessonCatalog.TierAcro) Assert.AreEqual(WingFamily.Acro, family, d.Id);
                // Avant le brevet de décollage : une voile EN-A / EN-B tolérante.
                if (rank == 0 && d.Index < 7) Assert.That(m.Tier, Is.LessThanOrEqualTo(2), d.Id);
            }
        }

        [Test]
        public void LentWingIsTheRecommendedWing()
        {
            foreach (var d in LessonCatalog.All())
            {
                var a = LessonAdvice.Of(d);
                string lent = LessonCatalog.LentWingModel(d);
                Assert.AreEqual(lent != "", a.WingLent, d.Id);
                if (lent != "") Assert.AreEqual(lent, a.WingKey, d.Id);
            }
            Assert.AreEqual(12, LessonCatalog.All().Count(d => LessonAdvice.Of(d).WingLent), "les sept leçons du speedfly et les cinq figures à régime (Acro M prêtée)");
        }

        [Test]
        public void RequiredLicenceFollowsTheChainOfLessons()
        {
            var all = LessonCatalog.All();
            string Req(string id) => LessonAdvice.RequiredLicence(School.Find(id, all), all);
            Assert.AreEqual("", Req("prevol"));
            Assert.AreEqual("", Req("premier_vol"), "le brevet de décollage s'obtient à ce vol");
            Assert.AreEqual("decollage", Req("approche"));
            Assert.AreEqual("decollage", Req("brevet_pilote"));
            Assert.AreEqual("cross", Req("siv_asym"));
            Assert.AreEqual("cross", Req("siv_frontale"));
            Assert.AreEqual("siv", Req("pente"));
            Assert.AreEqual("siv", Req("acro_roulis"), "l'acro exige la formation SIV");
            Assert.AreEqual("cross", Req("spf_gonflage"), "le speedfly exige le brevet de pilote");
            Assert.AreEqual("cross", Req("spf_pose"));
            Assert.AreEqual("decollage", Req("pf_arrondi"), "compléments : après l'approche");
        }

        [Test]
        public void LicenceLessonsListWhatTheCertificateUnlocks()
        {
            var all = LessonCatalog.All();
            foreach (var licence in LessonAdvice.LicenceOrder)
            {
                var d = LessonCatalog.ForLicence(licence);
                var a = LessonAdvice.Of(d, all);
                var missions = MissionCatalog.All().Where(m => m.Licence == licence).Select(m => m.Id).ToList();
                var comps = CompetitionCatalog.All().Where(c => c.Licence == licence).Select(c => c.Id).ToList();
                CollectionAssert.AreEquivalent(missions, a.MissionIds, licence + " : missions");
                CollectionAssert.AreEquivalent(comps, a.CompetitionIds, licence + " : compétitions");
                Assert.That(a.MissionIds.Count, Is.GreaterThan(0), licence);
                Assert.That(a.LicenceBonus, Is.GreaterThan(0), licence);
            }
            // Une leçon sans brevet n'ouvre rien.
            Assert.IsEmpty(LessonAdvice.Of(School.Find("virages", all), all).MissionIds);
            // Chaque mission du jeu est ouverte par un des trois brevets (aucune mission orpheline).
            foreach (var m in MissionCatalog.All()) Assert.That(LessonAdvice.Rank(m.Licence), Is.GreaterThan(0), m.Id);
        }

        [Test]
        public void AdviceTextsExistInThreeLanguages()
        {
            foreach (var k in new[] { "V33N3_FACT_OBJECTIVES", "V33N3_FACT_WING", "V33N3_WING_OWNED", "V33N3_WING_SHOP", "V33N3_FACT_UNLOCK_MISSIONS",
                                      "V33N3_FACT_UNLOCK_COMPS", "V33N3_FACT_NOFREE", "V33N3_HUD_DONE_MORE", "V33N3_HUD_MORE_TODO", "V33N3_MEAS_DIST",
                                      "V33N3_FAIL_COLLAPSE", "V33N3_FAIL_GATE", "V33N3_CAUSE_COLLAPSE", "V33N3_CAUSE_GATE", "V33N2_FACT_WING" })
                for (int l = 0; l < 3; l++) T(k, l);
            // Les gabarits à nombres gardent leurs arguments dans les trois langues.
            for (int l = 0; l < 3; l++)
            {
                StringAssert.Contains("%d", T("V33N3_FACT_OBJECTIVES", l));
                Assert.AreEqual(2, T("V33N3_FACT_WING", l).Split(new[] { "%s" }, StringSplitOptions.None).Length - 1, "voile et taille");
                Assert.AreEqual(2, System.Text.RegularExpressions.Regex.Matches(T("V33N3_HUD_DONE_MORE", l), "%d").Count);
            }
        }

        // ---------- Prévisualisation des objectifs ----------

        [Test]
        public void PreviewListsTheRealStepsOfEveryLesson()
        {
            var region = TestData.Region;
            int total = 0;
            foreach (var d in LessonCatalog.All())
            {
                var task = LessonCatalog.BuildFor(d, region);
                var lines = LessonPreview.Objectives(task, k => T(k));
                Assert.AreEqual(task.Count, lines.Count, d.Id + " : autant d'objectifs que d'étapes");
                Assert.That(lines.Count, Is.GreaterThanOrEqualTo(2), d.Id + " : au moins deux objectifs");
                for (int i = 0; i < lines.Count; i++)
                {
                    StringAssert.StartsWith(T(task.Steps[i].TextKey), lines[i], d.Id);
                    for (int l = 0; l < 3; l++) T(task.Steps[i].TextKey, l);   // texte de l'objectif dans les trois langues
                }
                // Les étapes de la fiche sont celles du vol (même construction, avec le posé et les balises de la région).
                var landing = LessonCatalog.LandingOf(d, region);
                var flown = LessonCatalog.Build(d, landing == null ? (Vector2?)null : new Vector2(landing.X, landing.Z), LessonCatalog.PointsOf(d, region));
                CollectionAssert.AreEqual(flown.Steps.Select(s => s.TextKey), task.Steps.Select(s => s.TextKey), d.Id);
                total += lines.Count;
            }
            TestContext.WriteLine(total + " objectifs prévisualisés sur 50 leçons");
        }

        [Test]
        public void GatesOfOneCourseAreNumbered()
        {
            var region = TestData.Region;
            var d = LessonCatalog.All().Find(l => l.Id == "triangle");
            var lines = LessonPreview.Objectives(LessonCatalog.BuildFor(d, region), k => T(k));
            Assert.AreEqual(4, lines.Count, "décollage et trois balises");
            StringAssert.EndsWith("(1/3)", lines[1]);
            StringAssert.EndsWith("(3/3)", lines[3]);
            StringAssert.DoesNotContain("/", lines[0].Replace("Lance", ""), "le décollage n'est pas numéroté");
        }

        [Test]
        public void ProgressTextShowsTheCountedObjective()
        {
            Assert.AreEqual("18/30 m", new LessonProgress(18.7f, 30f, MeasureUnit.Meters).Text("fr"));
            Assert.AreEqual("29/30 m", new LessonProgress(29.99f, 30f, MeasureUnit.Meters).Text("fr"), "jamais arrondi vers le haut");
            Assert.AreEqual("30/30 m", new LessonProgress(45f, 30f, MeasureUnit.Meters).Text("fr"), "borné à la cible");
            Assert.AreEqual("2/4 s", new LessonProgress(2.4f, 4f, MeasureUnit.Seconds).Text("fr"));
            Assert.AreEqual("120/180°", new LessonProgress(120f, 180f, MeasureUnit.Degrees).Text("fr"));
            Assert.AreEqual("3/6", new LessonProgress(3f, 6f, MeasureUnit.Count).Text("fr"));
            Assert.AreEqual("3,2/5,0 km", new LessonProgress(3250f, 5000f, MeasureUnit.Meters).Text("fr"));
            Assert.AreEqual("3.2/5.0 km", new LessonProgress(3250f, 5000f, MeasureUnit.Meters).Text("en"));
            Assert.AreEqual("42/25 m", new LessonProgress(41.2f, 25f, MeasureUnit.Meters, true).Text("fr"), "distance restante arrondie vers le haut");
            Assert.AreEqual("", default(LessonProgress).Text("fr"), "étape binaire : rien à mesurer");
            Assert.IsFalse(default(LessonProgress).Has);
            Assert.AreEqual(1f, new LessonProgress(20f, 25f, MeasureUnit.Meters, true).Fraction, "dans la zone : atteint");
            Assert.AreEqual(0.5f, new LessonProgress(50f, 25f, MeasureUnit.Meters, true).Fraction, 1e-4f);
        }

        [Test]
        public void HoldMeasureRisesMonotonicallyToItsTarget()
        {
            var h = new Hold(4f);
            var m = LessonCatalog.HoldMeasure(h);
            float prev = -1f;
            for (int i = 0; i < 4 * 120; i++)
            {
                h.Update(true, Dt);
                var p = m(null);
                Assert.That(p.Fraction, Is.GreaterThanOrEqualTo(prev));
                prev = p.Fraction;
            }
            Assert.AreEqual("4/4 s", m(null).Text("fr"));
            h.Update(false, Dt);
            Assert.AreEqual(0f, m(null).Fraction, "la condition rompue remet la mesure à zéro");
        }

        [Test]
        public void EveryMeasuredStepCanBeReadOnAFlyingPilot()
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 120f, 0f), 0f);
            var region = TestData.Region;
            int lessonsWithMeasure = 0, measured = 0, steps = 0;
            foreach (var d in LessonCatalog.All())
            {
                var task = LessonCatalog.BuildFor(d, region);
                bool any = false;
                foreach (var st in task.Steps)
                {
                    steps++;
                    if (st.Measure == null) continue;
                    var p = st.Measure(pg);
                    Assert.IsTrue(p.Has, d.Id + " : cible positive");
                    Assert.That(p.Value, Is.GreaterThanOrEqualTo(0f), d.Id);
                    Assert.That(p.Fraction, Is.InRange(0f, 1f), d.Id);
                    Assert.IsNotEmpty(p.Text("fr"));
                    any = true; measured++;
                }
                if (any) lessonsWithMeasure++;
                else TestContext.WriteLine(d.Id + " : objectifs tous binaires (✓ / ○)");
            }
            TestContext.WriteLine($"{measured} objectifs chiffrés sur {steps}, dans {lessonsWithMeasure} leçons sur 50");
            Assert.That(lessonsWithMeasure, Is.GreaterThanOrEqualTo(40), "la mesure en direct couvre presque toutes les leçons");
        }

        [Test]
        public void TaskExposesTheMeasureOfTheCurrentStepOnly()
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 120f, 0f), 0f);
            float v = 0f;
            bool done = false;
            var a = new LessonStep { TextKey = "A", Measure = p => new LessonProgress(v, 30f, MeasureUnit.Meters), Done = (p, dt) => done };
            var b = new LessonStep { TextKey = "B", Done = (p, dt) => false };
            var task = new LessonTask(new[] { a, b }, false);
            v = 18f;
            Assert.AreEqual("18/30 m", task.CurrentMeasure(pg).Text("fr"));
            done = true;
            task.Update(pg, Dt);
            Assert.AreEqual(1, task.Index);
            Assert.IsFalse(task.CurrentMeasure(pg).Has, "étape binaire : pas de mesure");
            Assert.IsFalse(task.CurrentMeasure(null).Has);
        }

        // ---------- Scénarios joués (même pilote scripté que LessonScenarioTests) ----------

        static void Neutral(Paraglider pg)
        {
            pg.RunInput = 0f; pg.RaiseInput = 0f;
            pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
            pg.CmdSpeedbar = 0f; pg.BigEars = false; pg.WeightShift = 0f;
        }

        static float Temper(Paraglider pg) => SimMath.Clamp((pg.InflationRate - 0.8f) / 0.6f, 0f, 1f);

        static void DriveLaunch(Paraglider pg)
        {
            if (pg.CurrentState == Paraglider.State.Inflating || pg.CurrentState == Paraglider.State.Ground)
            {
                pg.RunInput = 1f; pg.RaiseInput = 1f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = pg.CurrentState == Paraglider.State.Inflating ? Temper(pg) : 0f;
            }
            else if (pg.CurrentState == Paraglider.State.Flying && pg.HeightAboveGround() < Paraglider.TakeoffClimbM + 1f)
            {
                pg.RunInput = 1f; pg.RaiseInput = 1f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
            }
            else Neutral(pg);
        }

        static Paraglider Glider() => new Paraglider(WingSpec.BiosS(), LessonScenarioTests.Slope(20f), new ScenarioAir(new Vector3(0f, 0f, 1f)));

        [Test]
        public void TurnLessonShowsTheCountedProgressStepByStep()
        {
            var pg = Glider();
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "virages"));
            int lastIndex = 0;
            float prev = 0f;
            var seen = new List<string>();
            for (float t = 0f; t < 120f && task.Status == TaskStatus.Running; t += Dt)
            {
                if (task.Index == 0) DriveLaunch(pg);
                else { Neutral(pg); if (task.Index == 1) pg.CmdBrakeLeft = 0.5f; if (task.Index == 2) pg.CmdBrakeRight = 0.5f; }
                pg.Step(Dt);
                task.Update(pg, Dt);
                if (task.Index != lastIndex) { lastIndex = task.Index; prev = 0f; }
                var m = task.CurrentMeasure(pg);
                if (m.Has)
                {
                    Assert.That(m.Fraction, Is.GreaterThanOrEqualTo(prev - 1e-4f), "mesure monotone à l'étape " + task.Index);
                    prev = m.Fraction;
                    Assert.AreEqual(90f, m.Target, "virage de 90°");
                    if (seen.Count == 0 || seen[seen.Count - 1] != m.Text("fr")) seen.Add(m.Text("fr"));
                }
            }
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
            Assert.AreEqual(3, task.Index, "x/y : trois objectifs validés sur trois");
            Assert.That(seen.Count, Is.GreaterThan(4), "le compteur « n/90° » défile en direct");
            Assert.IsTrue(seen.Any(s => s.EndsWith("/90°")));
        }

        [Test]
        public void StallThenCrashIsAdvisedAsAStall()
        {
            var pg = Glider();
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var task = LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "virages"));
            bool stalled = false;
            for (float t = 0f; t < 90f && task.Status == TaskStatus.Running; t += Dt)
            {
                if (task.Index == 0) DriveLaunch(pg);
                else
                {
                    Neutral(pg);
                    if (pg.HeightAboveGround() > 12f) pg.CmdBrakeLeft = pg.CmdBrakeRight = 1f;   // course complète : décrochage volontaire
                }
                pg.Step(Dt);
                if (pg.Stalled) stalled = true;
                task.Update(pg, Dt);
            }
            TestContext.WriteLine($"état {pg.CurrentState}, décroché {stalled}, échec « {task.FailKey} »");
            Assert.IsTrue(stalled, "le scénario décroche la voile");
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual(LessonCatalog.FailStall, task.FailKey, "chute après décrochage : cause « décrochage »");
            Assert.AreEqual("V33N2_CAUSE_STALL", School.AdviceOf(task.FailKey));
        }

        [Test]
        public void LandingBeforeAGateIsAMissedGate()
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.StartInFlight(new Vector3(0f, 120f, 0f), 0f);
            var pts = new List<Vector2> { new Vector2(0f, -20000f), new Vector2(0f, -21000f) };   // hors de portée : le pilote se pose avant
            var task = LessonCatalog.Build(LessonCatalog.All().Find(d => d.Id == "speedfly"), null, pts);
            for (float t = 0f; t < 400f && task.Status == TaskStatus.Running; t += Dt)
            {
                Neutral(pg);
                float agl = pg.HeightAboveGround();
                if (agl < 3f) pg.CmdBrakeLeft = pg.CmdBrakeRight = SimMath.Clamp((3f - agl) / 2.6f, 0f, 1f);   // arrondi
                pg.Step(Dt);
                task.Update(pg, Dt);
            }
            TestContext.WriteLine($"état {pg.CurrentState}, échec « {task.FailKey} »");
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual(LessonCatalog.FailGate, task.FailKey, "posé avant la balise : balise manquée");
        }

        [Test]
        public void FailCausesAreAdvisedAndTranslated()
        {
            foreach (var key in new[] { LessonCatalog.FailStall, LessonCatalog.FailCollapse, LessonCatalog.FailGate })
            {
                string advice = School.AdviceOf(key);
                Assert.AreNotEqual("SCH_ADV_GENERIC", advice, key + " : un conseil précis");
                for (int l = 0; l < 3; l++) { T(key, l); T(advice, l); }
                Assert.AreNotEqual(RetryCause.Generic, RetryAdvice.CauseOf(key), key);
                Assert.AreEqual(advice, RetryAdvice.CauseKey(RetryAdvice.CauseOf(key)), key + " : même conseil à la reprise");
                Assert.Contains(key, RetryAdvice.KnownFailKeys);
            }
            // Toute clé d'échec connue a un conseil (sauf la clé vide : conseil générique).
            foreach (var key in RetryAdvice.KnownFailKeys.Where(k => k.StartsWith("LS_") || k.StartsWith("V33N"))) Assert.AreNotEqual("SCH_ADV_GENERIC", School.AdviceOf(key), key);
            // Le conseil de décrochage enseigne la récupération : lâcher, laisser reprendre de la vitesse, ~30 % de frein.
            StringAssert.Contains("30 pour cent", T("V33N2_CAUSE_STALL", 0));
            StringAssert.Contains("30 percent", T("V33N2_CAUSE_STALL", 1));
            StringAssert.Contains("30 por ciento", T("V33N2_CAUSE_STALL", 2));
            StringAssert.Contains("côté ouvert", T("V33N3_CAUSE_COLLAPSE", 0));
        }

        // ---------- L3 : briefs sur la physique actuelle ----------

        [Test]
        public void BriefsTeachTheCurrentBrakeCeilingAndEars()
        {
            string[] full = { "Maj", "Shift", "Mayús" };
            for (int l = 0; l < 3; l++)
            {
                string turn = T("LS_VIRAGES_BRIEF", l);
                StringAssert.Contains("{k:a}", turn);
                StringAssert.Contains("{k:d}", turn);
                StringAssert.Contains("90", turn, "plafond : 90 % du frein de décrochage");
                StringAssert.Contains(full[l], turn, "Maj = course complète");
                StringAssert.Contains(full[l], T("LS_DECOLLAGE_BRIEF", l));
                StringAssert.Contains(full[l], T("LS_PB_FREINS_BRIEF", l));
                string ears = T("LS_OREILLES_BRIEF", l);
                StringAssert.Contains("parakite", ears);
                StringAssert.Contains("2,6".Replace(',', l == 1 ? '.' : ','), ears, "descente des oreilles sur voile standard");
                Assert.IsFalse(turn.Contains("%") || ears.Contains("%"), "pas de % nu");
            }
            StringAssert.Contains("accélérateur", T("LS_OREILLES_BRIEF", 0));
            StringAssert.Contains("speedbar", T("LS_OREILLES_BRIEF", 1));
            StringAssert.Contains("acelerador", T("LS_OREILLES_BRIEF", 2));
            StringAssert.Contains("oreilles", T("LS_DESCENTE_BRIEF", 0).ToLowerInvariant());
        }

        // ---------- MS1 à MS3 : missions ----------

        [Test]
        public void EveryMissionHasARecommendedWingCoherentWithItsLevel()
        {
            foreach (var m in MissionCatalog.All())
            {
                var a = LessonAdvice.Of(m);
                Assert.IsNotEmpty(a.WingKey, m.Id);
                var model = WingRange.Find(a.WingKey);
                Assert.IsNotNull(model, m.Id + " : « " + a.WingKey + " » dans la gamme");
                int rank = LessonAdvice.Rank(m.Licence);
                Assert.That(model.Tier, Is.LessThanOrEqualTo(rank + 1), m.Id + " : voile trop exigeante pour le brevet de la mission");
                var family = WingAdvice.FamilyOf(model);
                Assert.That(family == WingFamily.Gentle || family == WingFamily.Lively, m.Id + " : une voile homologuée, ni parakite ni acro");
                if (m.Kind == MissionKind.Precision && rank <= 1) Assert.AreEqual(WingFamily.Gentle, family, m.Id + " : posé de précision sur voile douce");
                Assert.AreEqual(m.Licence, a.Licence);
            }
            Assert.AreEqual("", LessonAdvice.WingOfMission("inconnue"));
            Assert.AreEqual(MissionCatalog.All().Count, MissionCatalog.All().Select(m => m.Id).Distinct().Count());
        }

        [Test]
        public void MissionBriefsTeachImpulseBrakingAndRecovery()
        {
            string[] full = { "Maj", "Shift", "Mayús" };
            foreach (var id in new[] { "precision_saint_aile", "precision_port", "precision_ecole", "precision_acro", "precision_cross" })
                for (int l = 0; l < 3; l++)
                {
                    string b = T("MS_" + id.ToUpperInvariant() + "_BRIEF", l);
                    StringAssert.Contains(full[l], b, id + " : l'arrondi se fait à Maj");
                    StringAssert.Contains("{k:s}", b, id);
                    Assert.IsFalse(b.Contains("%"), id);
                }
            foreach (var id in new[] { "dist_venturi_8", "gates_brise", "gates_alpages" })
            {
                StringAssert.Contains("30 pour cent", T("MS_" + id.ToUpperInvariant() + "_BRIEF", 0), id);
                StringAssert.Contains("30 percent", T("MS_" + id.ToUpperInvariant() + "_BRIEF", 1), id);
                StringAssert.Contains("30 por ciento", T("MS_" + id.ToUpperInvariant() + "_BRIEF", 2), id);
            }
        }

        [Test]
        public void MissionRewardScaleIsCoherentWithLicencesAndFreeFlight()
        {
            // Barème par brevet (revue MS3, montants inchangés) : décollage 5-12, pilote 10-15, SIV 20-25.
            var band = new Dictionary<string, (int lo, int hi)> { { "decollage", (5, 12) }, { "cross", (10, 15) }, { "siv", (20, 25) } };
            foreach (var m in MissionCatalog.All())
            {
                var (lo, hi) = band[m.Licence];
                Assert.That(m.RewardCoins, Is.InRange(lo, hi), m.Id + " : barème du brevet « " + m.Licence + " »");
                Assert.That(m.RewardCoins, Is.LessThanOrEqualTo(FlightRewardValues.CapCoins), m.Id + " : jamais plus que le plafond d'un vol libre");
                // Jamais moins que ce que le même effort paierait en vol libre (bilan à paliers), sinon la mission ne vaut pas la peine.
                var s = new FlightSummary();
                if (m.Kind == MissionKind.Distance) s.DistanceM = m.TargetM;
                else if (m.Kind == MissionKind.Altitude) s.GainM = m.TargetM;
                else if (m.Kind == MissionKind.Duration) s.DurationS = m.TargetM;
                else continue;
                Assert.That(m.RewardCoins, Is.GreaterThanOrEqualTo(FlightBilans.Evaluate(s).Coins), m.Id + " : au moins le bilan du même effort");
            }
            // À brevet égal, plus loin ou plus haut paie plus (ou autant).
            foreach (var kind in new[] { MissionKind.Distance, MissionKind.Altitude })
            {
                var ms = MissionCatalog.All().Where(m => m.Kind == kind).OrderBy(m => m.TargetM).ToList();
                for (int i = 1; i < ms.Count; i++) Assert.That(ms[i].RewardCoins, Is.GreaterThanOrEqualTo(ms[i - 1].RewardCoins), ms[i].Id + " après " + ms[i - 1].Id);
            }
            // Les brevets paient plus que les leçons, et de plus en plus ; une leçon rapporte 2 à 5 pièces.
            var lessons = LessonCatalog.All();
            Assert.AreEqual(2, lessons.Min(d => d.RewardCoins));
            Assert.AreEqual(5, lessons.Max(d => d.RewardCoins));
            Assert.That(lessons.Min(d => d.RewardCoins), Is.GreaterThan(0));
            var bonus = LessonAdvice.LicenceOrder.Select(l => LessonCatalog.ForLicence(l).LicenceBonus).ToList();
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, bonus);
            Assert.That(MissionCatalog.All().Min(m => m.RewardCoins), Is.GreaterThanOrEqualTo(lessons.Max(d => d.RewardCoins)));
        }

        [Test]
        public void FreeFlightPaysNothingDuringALessonMissionOrCompetition()
        {
            Assert.IsTrue(FlightRewardValues.FreeFlightPays(false, false), "vol libre : le bilan paie");
            Assert.IsFalse(FlightRewardValues.FreeFlightPays(true, false), "leçon, mission ou défi de personnage : la récompense propre seule");
            Assert.IsFalse(FlightRewardValues.FreeFlightPays(false, true), "compétition : le podium seul");
            Assert.IsFalse(FlightRewardValues.FreeFlightPays(true, true));
        }

        [Test]
        public void CoinTipsDescribeTheRealScale()
        {
            var lessons = LessonCatalog.All();
            var missions = MissionCatalog.All();
            string[] range = { "{0} à {1}", "{0} to {1}", "{0} a {1}" };
            for (int l = 0; l < 3; l++)
            {
                string tips = T("MS_TIPS", l);
                StringAssert.Contains(string.Format(range[l], lessons.Min(d => d.RewardCoins), lessons.Max(d => d.RewardCoins)), tips, "leçons");
                StringAssert.Contains(string.Format(range[l], lessons.Min(d => d.LicenceBonus > 0 ? d.LicenceBonus : 99), lessons.Max(d => d.LicenceBonus)), tips, "brevets");
                StringAssert.Contains(string.Format(range[l], missions.Min(m => m.RewardCoins), missions.Max(m => m.RewardCoins)), tips, "missions");
                StringAssert.Contains(FlightRewardValues.CapCoins.ToString(), tips, "plafond d'un vol libre");
                StringAssert.Contains(FlightRewardValues.TierCoins[0] + ", " + FlightRewardValues.TierCoins[1] + (l == 0 ? " puis " : l == 1 ? " then " : " y ") + FlightRewardValues.TierCoins[2], tips, "paliers du bilan");
                StringAssert.DoesNotContain("1 pièce par 5 km", tips);
                StringAssert.DoesNotContain("20 pièces", tips);
                StringAssert.DoesNotContain("20 coins", tips);
                StringAssert.DoesNotContain("20 monedas", tips);
                string tip12 = T("LOAD_TIP_12", l);
                StringAssert.Contains(FlightRewardValues.CapCoins.ToString(), tip12);
            }
        }
    }
}
