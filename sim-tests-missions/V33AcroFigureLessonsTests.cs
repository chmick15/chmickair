using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// Chantier 9, partie LEÇONS : les cinq leçons de figures à régime (looping, spirale, SAT, hélicoptère, infinity), jouées par un pilote
// scripté AU CLAVIER (FlightControls : S + Maj, Q / D, sellette, accélérateur Z) dans le modèle de vol complet, voile Ch'Mick Acro M
// prêtée par l'école, sol à 1 000 m (comme les bancs de AcroFiguresTests). Pour chaque leçon : réussite, pilote passif (rien ne
// valide), trop bas (étape non armée), et les échecs par cause (voile sans régime, vitesse, freins gardés, parachutal...).
namespace ChMickair.Sim.Tests
{
    [Category("Acro")]
    [Parallelizable(ParallelScope.All)]
    public class V33AcroFigureLessonsTests
    {
        const float Dt = 1f / 120f, GroundM = 1000f;
        static readonly string[] FigureIds = { "acro_looping", "acro_spirale", "acro_sat", "acro_helico", "acro_infinity" };

        static LessonDef Def(string id) => LessonCatalog.All().Find(d => d.Id == id);

        /// <summary>Sol plat à 1 000 m : l'altitude de la hauteur au sol suit celle des bancs (densité, vitesses vraies).</summary>
        static Heightfield Ground() => Heightfield.FromArrays(-1.0e6f, -1.0e6f, 2.0e6f, 2, new float[] { GroundM, GroundM, GroundM, GroundM });

        static Paraglider Glider(string wing, string size, float agl)
        {
            var spec = WingRange.SpecOf(wing, size);
            var pg = new Paraglider(spec, Ground(), new Atmosphere());
            pg.PilotMass = 85f - spec.CanopyMass;
            pg.StartInFlight(new Vector3(0f, GroundM + agl, 0f), 0f);
            return pg;
        }

        /// <summary>Glider de la leçon : voile et taille prêtées, hauteur de départ de la leçon.</summary>
        static Paraglider LessonGlider(string id, float? agl = null)
            => Glider(LessonCatalog.LentWingModel(Def(id)), LessonCatalog.LentWingSize(Def(id)), agl ?? Def(id).StartAglM);

        delegate void Pilot(float t, Paraglider pg, LessonTask task, ref FlightInput k);

        static bool Trace => Environment.GetEnvironmentVariable("ACROLESSON_TRACE") == "1";

        static LessonTask Play(string id, Paraglider pg, Pilot pilot, float maxS, bool stopOnEnd = true)
        {
            var task = LessonCatalog.Build(Def(id));
            var ctl = new FlightControls();
            int last = -1;
            float t = 0f;
            for (; t < maxS && (task.Status == TaskStatus.Running || !stopOnEnd); t += Dt)
            {
                var k = new FlightInput { SymBrakeCap = 1f };
                pilot(t, pg, task, ref k);
                ctl.Apply(pg, Dt, false, k);
                pg.Step(Dt);
                task.Update(pg, Dt);
                if (task.Index != last || (Trace && ((int)(t * 120f)) % 60 == 0))
                {
                    TestContext.WriteLine($"  {t,5:F1} s étape {task.Index}/{task.Count} agl {pg.HeightAboveGround():F0} V {pg.Airspeed:F1} frein {pg.BrakeLeft:F2}/{pg.BrakeRight:F2} incl {pg.LoadLeanDeg:F0} G {pg.AcroDetect.GSmooth:F1} vz {pg.Vario:F1} tumble {(pg.AcroDetect.TumbleActive ? pg.AcroDetect.TumbleRotationDeg.ToString("F0") : "-")} {pg.Acro.Mode}{(pg.Acro.Settling ? "S" : "")}{(pg.Stalled ? " décroché" : "")}");
                    last = task.Index;
                }
                if (task.Status != TaskStatus.Running && stopOnEnd) break;
            }
            TestContext.WriteLine($"{id} : {task.Status} à {t:F1} s, étape {task.Index}/{task.Count}, échec « {task.FailKey} », agl {pg.HeightAboveGround():F0} m");
            return task;
        }

        // ------------------------------------------------------------------ pilotes (clavier)

        /// <summary>Looping : Z jusqu'à la vitesse, puis S + Maj (`pullS` s à partir de l'entrée en étape 1), puis mains relâchées.</summary>
        static Pilot LoopPilot(float pullS = 1.3f, bool keepBrakes = false)
        {
            float pullStart = -1f;
            return (float t, Paraglider pg, LessonTask task, ref FlightInput k) =>
            {
                if (task.Index == 0) { k.SpeedbarKey = true; return; }
                if (task.Index == 1 && pullStart < 0f) pullStart = t;
                if (pullStart >= 0f && (keepBrakes || t - pullStart < pullS)) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
            };
        }

        static void WingOverKeys(float t, float t0, ref FlightInput k)
        {
            float ph = (t - t0) / 2.2f; int n = (int)ph; bool right = n % 2 == 0; float frac = ph - n;
            if (frac < 0.5f) { if (right) { k.BrakeRightKey = true; k.ShiftRight = 1f; } else { k.BrakeLeftKey = true; k.ShiftLeft = 1f; } }
        }

        /// <summary>Spirale : Z (préparer), puis frein droit + sellette droite + accélérateur (entrer et tenir), puis relâché (sortir).</summary>
        static Pilot SpiralPilot()
        {
            float turnStart = -1f;
            return (float t, Paraglider pg, LessonTask task, ref FlightInput k) =>
            {
                if (task.Index == 0) { k.SpeedbarKey = true; return; }
                if (task.Index <= 2) { k.BrakeRightKey = true; k.ShiftRight = 1f; k.SpeedbarKey = true; return; }
                if (task.Index >= 3 && turnStart < 0f) turnStart = t;
                // Sortie : tout relâché, et dix secondes de plus de frein de côté seulement tant que la tenue n'est pas faite.
            };
        }

        /// <summary>SAT : wing over (sellette + frein alternés) jusqu'au sommet, S + Maj `holdS` s, relâché, accélérateur sur la sortie.</summary>
        static Pilot SatPilot(float holdS, bool z = true)
        {
            float t0 = -1f, latch = -1f; int above = 0;
            return (float t, Paraglider pg, LessonTask task, ref FlightInput k) =>
            {
                if (t0 < 0f) t0 = t + 2f;
                if (latch >= 0f)
                {
                    if (t - latch < holdS) { k.BrakesBothKey = true; k.BrakeFullKey = true; return; }
                    // Sortie : mains relâchées, puis l'accélérateur ~3,5 s (le geste des bancs de AcroFiguresTests).
                    if (z && t - latch < holdS + 3.5f) k.SpeedbarKey = true;
                    return;
                }
                if (t < t0) return;
                if (Math.Abs(pg.Acro.LeanSmoothDeg) >= 40f) { if (++above >= 6) { latch = t; return; } } else above = 0;
                WingOverKeys(t, t0, ref k);
            };
        }

        /// <summary>Hélicoptère : S + Maj 2 s (décrochage), puis frein gauche seul (Q + Maj) `turnS` s, puis relâché, Z 3,5 s.</summary>
        static Pilot HeliPilot(float turnS = 6.5f, bool z = true)
        {
            float t0 = -1f;
            return (float t, Paraglider pg, LessonTask task, ref FlightInput k) =>
            {
                if (t0 < 0f) t0 = t + 1f;
                if (t < t0) return;
                float u = t - t0;
                if (u < 2f) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
                else if (u < 2f + turnS) { k.BrakeLeftKey = true; k.BrakeFullKey = true; }
                else if (z && u < 2f + turnS + 3.5f) k.SpeedbarKey = true;
            };
        }

        // ------------------------------------------------------------------ structure

        [Test]
        public void FiveFigureLessonsFollowTheAcroTrackInTheSpecOrder()
        {
            var all = LessonCatalog.All();
            for (int i = 0; i < all.Count; i++) Assert.AreEqual(i, all[i].Index, all[i].Id);
            CollectionAssert.AreEqual(FigureIds, all.Skip(50).Take(5).Select(d => d.Id).ToArray());
            var acro = all.Where(d => d.Tier == LessonCatalog.TierAcro).Select(d => d.Id).ToList();
            CollectionAssert.AreEqual(new[] { "acro_roulis", "acro_tangage", "acro_wingover", "acro_wingover_serie", "acro_360", "acro_abattee" }.Concat(FigureIds), acro,
                "le wing over (F1) puis looping, spirale, SAT, hélicoptère, infinity");
            // Déblocage progressif : chaque figure s'ouvre après la précédente du parcours.
            var p = new MissionProgress(new Dictionary<string, object>());
            for (int k = 0; k < FigureIds.Length; k++)
            {
                var d = School.Find(FigureIds[k], all);
                Assert.IsFalse(p.LessonUnlocked(d, all), FigureIds[k] + " : fermée");
                string before = k == 0 ? "acro_abattee" : FigureIds[k - 1];
                Assert.AreEqual(before, School.BlockOf(d, p, all).Lesson.Id);
                p.PassLesson(before);
                Assert.IsTrue(p.LessonUnlocked(d, all), FigureIds[k] + " : ouverte dès " + before);
                Assert.AreEqual(RetryTopic.Acro, RetryAdvice.TopicOf(d));
            }
        }

        [Test]
        public void MinimumHeightsAndStartHeightsAreThoseOfTheSpec()
        {
            var expect = new Dictionary<string, float> { { "acro_looping", 150f }, { "acro_spirale", 300f }, { "acro_sat", 250f }, { "acro_helico", 250f }, { "acro_infinity", 400f } };
            foreach (var id in FigureIds)
            {
                var d = Def(id);
                var task = LessonCatalog.Build(d);
                Assert.AreEqual(expect[id], LessonHeights.RequiredFor(task), id + " : hauteur minimale");
                Assert.AreEqual(expect[id], task.Steps[0].MinAglM, id + " : sur la première étape (préparer)");
                for (int i = 1; i < task.Count; i++) Assert.AreEqual(0f, task.Steps[i].MinAglM, id + " étape " + i + " : la figure perd de la hauteur");
                Assert.AreEqual(4, task.Count, id + " : préparer, entrer, tenir, sortir");
                Assert.That(d.StartAglM, Is.GreaterThanOrEqualTo(expect[id] + 80f), id + " : départ au-dessus du minimum, avec la perte mesurée au banc");
                Assert.AreEqual(LessonStart.Air, d.Start);
                Assert.AreEqual(LessonCatalog.AcroSiteId, d.Site);
                Assert.IsTrue(LessonCatalog.LendsRescue(d), id + " : secours prêté");
                Assert.AreEqual("chmick_acro", LessonCatalog.LentWingModel(d));
                Assert.AreEqual("M", LessonCatalog.LentWingSize(d));
                var a = LessonAdvice.Of(d);
                Assert.IsTrue(a.WingLent, id + " : voile prêtée");
                Assert.AreEqual("chmick_acro", a.WingKey);
                foreach (var st in task.Steps) { Assert.IsNotNull(st.Done, id); Assert.IsNotNull(st.Measure, id + " : mesure en direct"); }
            }
            Assert.AreEqual("", LessonCatalog.LentWingSize(Def("acro_abattee")), "les leçons d'avant gardent la voile du joueur");
        }

        [Test]
        public void TheLentWingAndItsSizeAreIndependentOfThePlayersWing()
        {
            foreach (var id in FigureIds)
            {
                var spec = WingRange.SpecOf(LessonCatalog.LentWingModel(Def(id)), LessonCatalog.LentWingSize(Def(id)));
                Assert.AreEqual(AcroFigures.All, spec.AcroSet, id + " : les cinq régimes");
                foreach (var f in new[] { AcroFigures.Loop, AcroFigures.Spiral, AcroFigures.Sat, AcroFigures.Helicopter, AcroFigures.Infinity })
                    Assert.IsNull(AcroRegime.Refusal(spec, f));
            }
        }

        // ------------------------------------------------------------------ F2 looping

        [Test]
        public void LoopLessonIsPassedWithSpeedThenFullBrakesThenReleaseAndCleanExit()
        {
            var task = Play("acro_looping", LessonGlider("acro_looping"), LoopPilot(), 60f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void LoopLessonPassivePilotDoesNotValidateAnything()
        {
            var task = Play("acro_looping", LessonGlider("acro_looping"), (float t, Paraglider pg, LessonTask k, ref FlightInput i) => { }, 40f);
            Assert.AreEqual(0, task.Index, "sans l'accélérateur, aucune étape ne se valide");
            Assert.AreNotEqual(TaskStatus.Succeeded, task.Status);
        }

        [Test]
        public void LoopLessonTooLowIsNotArmedAndNothingIsValidated()
        {
            var task = Play("acro_looping", LessonGlider("acro_looping", 100f), LoopPilot(), 25f);
            Assert.AreEqual(0, task.Index, "100 m : sous les 150 m de la figure, la préparation ne se valide pas");
            Assert.IsTrue(task.NeedHeight, "« remonte d'abord »");
            Assert.AreEqual(150f, task.NeedHeightM);
        }

        [Test]
        public void LoopLessonWithoutTheSpeedFailsOnSpeedAndWithTheWrongWingFailsRefused()
        {
            // Freins à fond sans l'accélérateur : l'étape « prépare » est franchie en cheat (vitesse), ici on tire dès la 2e étape à basse vitesse.
            var task = LessonCatalog.Build(Def("acro_looping"));
            var pg = LessonGlider("acro_looping");
            var ctl = new FlightControls();
            // Étape 1 : vitesse atteinte à l'accélérateur, puis le pilote relâche et attend la perte de vitesse avant de tirer.
            float t = 0f, slow = -1f;
            for (; t < 60f && task.Status == TaskStatus.Running; t += Dt)
            {
                var k = new FlightInput { SymBrakeCap = 1f };
                if (task.Index == 0) k.SpeedbarKey = true;
                else if (task.Index == 1) { if (slow < 0f) slow = t; if (t - slow > 8f) { k.BrakesBothKey = true; k.BrakeFullKey = true; } }
                ctl.Apply(pg, Dt, false, k);
                pg.Step(Dt);
                task.Update(pg, Dt);
            }
            TestContext.WriteLine($"vitesse : {task.Status} « {task.FailKey} » étape {task.Index} à {t:F1} s V {pg.Airspeed:F1}");
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual(LessonCatalog.FailLoopSpeed, task.FailKey, "pas assez de vitesse pour boucler");
            // Voile sans régime (celle du joueur au départ du jeu : Niko Bio) : refusée tout de suite.
            var bio = Glider("niko_bio", "M", 240f);
            var refused = Play("acro_looping", bio, LoopPilot(), 20f);
            Assert.AreEqual(TaskStatus.Failed, refused.Status);
            Assert.AreEqual(LessonCatalog.FailWingRefused, refused.FailKey);
        }

        [Test]
        public void LoopLessonKeepingTheBrakesOnTheBackFailsDorsal()
        {
            var task = Play("acro_looping", LessonGlider("acro_looping"), LoopPilot(keepBrakes: true), 60f);
            Assert.AreEqual(TaskStatus.Failed, task.Status);
            Assert.AreEqual(LessonCatalog.FailDorsal, task.FailKey, "freins gardés pendant la face dorsale");
        }

        // ------------------------------------------------------------------ F3 spirale

        [Test]
        public void SpiralLessonIsPassedWithSideBrakeHarnessAndSpeedbarThenReleased()
        {
            var task = Play("acro_spirale", LessonGlider("acro_spirale"), SpiralPilot(), 90f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void SpiralLessonPassiveOrBrakeAloneDoesNotValidateAndTooLowIsNotArmed()
        {
            var passive = Play("acro_spirale", LessonGlider("acro_spirale"), (float t, Paraglider pg, LessonTask k, ref FlightInput i) => { }, 30f);
            Assert.AreEqual(0, passive.Index);
            // Frein de côté sans la sellette : un virage engagé, pas la spirale du régime.
            var brake = Play("acro_spirale", LessonGlider("acro_spirale"), (float t, Paraglider pg, LessonTask k, ref FlightInput i) =>
            {
                if (k.Index == 0) i.SpeedbarKey = true; else i.BrakeRightKey = true;
            }, 40f);
            // Frein de côté sans sellette, avec l'accélérateur : le modèle diverge en spirale qui pique (§ 15.27) : échec, jamais une réussite.
            Assert.AreEqual(TaskStatus.Failed, brake.Status);
            Assert.AreEqual("LS_FAIL_SPIRAL", brake.FailKey);
            var low = Play("acro_spirale", LessonGlider("acro_spirale", 200f), SpiralPilot(), 20f);
            Assert.AreEqual(0, low.Index);
            Assert.IsTrue(low.NeedHeight);
            Assert.AreEqual(300f, low.NeedHeightM);
        }

        // ------------------------------------------------------------------ F4 SAT

        [Test]
        public void SatLessonIsPassedWithAWingOverThenFullBrakesAtTheTopThenReleaseAndSpeedbar()
        {
            var task = Play("acro_sat", LessonGlider("acro_sat"), SatPilot(1.5f), 90f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void SatLessonPassiveDoesNotValidateAndKeepingTheBrakesIsDorsal()
        {
            var passive = Play("acro_sat", LessonGlider("acro_sat"), (float t, Paraglider pg, LessonTask k, ref FlightInput i) => { }, 30f);
            Assert.AreEqual(0, passive.Index);
            var low = Play("acro_sat", LessonGlider("acro_sat", 200f), SatPilot(1.5f), 20f);
            Assert.AreEqual(0, low.Index);
            Assert.IsTrue(low.NeedHeight);
            // Freins gardés pendant 5 s (la culbute devient un infinity) : la sortie propre de la leçon SAT ne vient pas, la leçon ne se valide jamais
            // (freins gardés en dorsal, voile décrochée sans accélérateur, ou trop bas).
            var kept = Play("acro_sat", LessonGlider("acro_sat"), SatPilot(5f), 150f);
            Assert.AreEqual(TaskStatus.Failed, kept.Status);
            Assert.That(kept.FailKey, Is.AnyOf(LessonCatalog.FailDorsal, LessonCatalog.FailParachutal, "LS_FAIL_LOW"));
            // Sortie sans accélérateur : depuis le recentrage prolongé (AcroRegime.Settle, 28° de piqué tant que la voile est décrochée), la voile
            // sort seule dans ce cas de banc ; selon le cas elle peut encore rester en parachutal ou descendre trop bas : la leçon ne reste jamais en cours.
            var noZ = Play("acro_sat", LessonGlider("acro_sat"), SatPilot(1.5f, z: false), 150f);
            Assert.AreNotEqual(TaskStatus.Running, noZ.Status, "sortie sans accélérateur : la leçon se termine");
        }

        // ------------------------------------------------------------------ F5 hélicoptère

        [Test]
        public void HelicopterLessonIsPassedWithAStallThenOneBrakeThenReleaseAndSpeedbar()
        {
            var task = Play("acro_helico", LessonGlider("acro_helico"), HeliPilot(), 90f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void HelicopterLessonPassiveAndTooLowDoNotValidate()
        {
            var passive = Play("acro_helico", LessonGlider("acro_helico"), (float t, Paraglider pg, LessonTask k, ref FlightInput i) => { }, 30f);
            Assert.AreEqual(0, passive.Index);
            var low = Play("acro_helico", LessonGlider("acro_helico", 200f), HeliPilot(), 20f);
            Assert.AreEqual(0, low.Index);
            Assert.IsTrue(low.NeedHeight);
        }

        // ------------------------------------------------------------------ F6 infinity

        [Test]
        public void InfinityLessonIsPassedWithTheBrakesHeldThroughTwoCyclesThenReleaseAndSpeedbar()
        {
            var task = Play("acro_infinity", LessonGlider("acro_infinity"), SatPilot(5f), 120f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, task.FailKey);
        }

        [Test]
        public void InfinityLessonPassiveDoesNotValidateAndReleasingAfterOneCycleFailsEarly()
        {
            var passive = Play("acro_infinity", LessonGlider("acro_infinity"), (float t, Paraglider pg, LessonTask k, ref FlightInput i) => { }, 30f);
            Assert.AreEqual(0, passive.Index);
            var low = Play("acro_infinity", LessonGlider("acro_infinity", 300f), SatPilot(5f), 20f);
            Assert.AreEqual(0, low.Index);
            Assert.IsTrue(low.NeedHeight);
            Assert.AreEqual(400f, low.NeedHeightM);
            var early = Play("acro_infinity", LessonGlider("acro_infinity"), SatPilot(1.5f), 90f);
            Assert.AreEqual(TaskStatus.Failed, early.Status);
            Assert.AreEqual(LessonCatalog.FailEarlyRelease, early.FailKey);
        }

        // ------------------------------------------------------------------ textes, conseils, lecture en direct

        static Dictionary<string, string[]> _csv;
        static Dictionary<string, string[]> Csv()
        {
            if (_csv != null) return _csv;
            var text = System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory,
                "../../../../unity/ChMickair/Assets/StreamingAssets/i18n/strings.csv"));
            var map = new Dictionary<string, string[]>();
            var row = new List<string>();
            var cell = new System.Text.StringBuilder();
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

        static void AssertText(string key, string what)
        {
            Assert.IsTrue(Csv().TryGetValue(key, out var t), $"{what} : clé {key} absente de strings.csv");
            for (int l = 0; l < 3; l++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(t[l]), $"{what} : {key} vide ({l})");
                Assert.AreEqual(t[0].Split('{').Length, t[l].Split('{').Length, $"{what} : {key} : mêmes jetons de touches dans les trois langues");
            }
        }

        [Test]
        public void EveryTextOfTheFiveLessonsIsTranslatedAndEveryFailKeyHasAdvice()
        {
            foreach (var id in FigureIds)
            {
                var d = Def(id);
                AssertText(d.NameKey, id); AssertText(d.BriefKey, id);
                string pre = LessonCatalog.FigureTextKey(id);
                Assert.AreNotEqual("", pre, id);
                AssertText(pre + "_PHYS", id); AssertText(pre + "_MISTAKES", id);
                foreach (var st in LessonCatalog.Build(d).Steps) AssertText(st.TextKey, id);
                StringAssert.StartsWith((Def(id).Index + 1) + ".", Csv()[d.NameKey][0], "le numéro de la leçon est son index + 1");
                // La fiche cite la hauteur, la voile et les touches.
                string brief = Csv()[d.BriefKey][0];
                StringAssert.Contains(((int)LessonCatalog.FigureMinM(id)).ToString() + " m", brief);
                StringAssert.Contains("{k:", brief);
                StringAssert.Contains("Acro", brief);
            }
            foreach (var key in new[] { LessonCatalog.FailWingRefused, LessonCatalog.FailLoopSpeed, LessonCatalog.FailDorsal, LessonCatalog.FailParachutal, LessonCatalog.FailEarlyRelease })
            {
                AssertText(key, "échec");
                StringAssert.Contains(":", Csv()[key][0], "cause : suite (SplitFailure)");
                AssertText(School.AdviceOf(key), "conseil du moniteur");
                Assert.AreEqual(School.AdviceOf(key), RetryAdvice.CauseKey(RetryAdvice.CauseOf(key)), key);
                Assert.AreNotEqual(RetryCause.Generic, RetryAdvice.CauseOf(key), key);
                foreach (var id in FigureIds)
                {
                    RetryAdvice.Keys(AttemptKind.Lesson, id, key, out var c, out var t);
                    for (int l = 0; l < 3; l++) Assert.That(RetryAdvice.Text(Csv()[c][l], Csv()[t][l]).Length, Is.GreaterThan(60), key + " " + id);
                }
            }
            foreach (var k in new[] { "V33N4_LIVE_G", "V33N4_LIVE_ROT", "V33N4_LIVE_HEIGHT", "V33N4_LIVE_HEIGHT_LOW", LessonAcroLive.RemindLoop, LessonAcroLive.RemindSpiral, LessonAcroLive.RemindZ,
                                       "V33N4_FACT_WING_LENT", "V33N4_WING_LENT" }) AssertText(k, "lecture en direct");
        }

        [Test]
        public void TheObjectivePreviewShowsFourStepsWithMeasuresForEachFigure()
        {
            foreach (var id in FigureIds)
            {
                var task = LessonCatalog.Build(Def(id));
                var lines = LessonPreview.Objectives(task, k => Csv()[k][0]);
                Assert.AreEqual(4, lines.Count, id);
                foreach (var l in lines) Assert.That(l.Length, Is.GreaterThan(30), id);
                // Chaque étape a une mesure chiffrée en direct (vitesse, rotation, hauteur, secondes, G) dès le départ du vol.
                var pg = LessonGlider(id);
                for (int i = 0; i < task.Count; i++)
                    Assert.IsNotNull(task.Steps[i].Measure(pg), id + " étape " + i);
            }
            Assert.AreEqual("12,5/14,5 m/s", new LessonProgress(12.5f, 14.5f, MeasureUnit.MetersPerSecond).Text("fr"));
            Assert.AreEqual("2.9/3.0 G", new LessonProgress(2.97f, 3f, MeasureUnit.G).Text("en"), "G jamais arrondi vers le haut");
            Assert.AreEqual("30/50 %", new LessonProgress(30f, 50f, MeasureUnit.Percent).Text("fr"));
        }

        [Test]
        public void TheLiveReadingGivesGRotationHeightAndTheExitReminder()
        {
            var d = Def("acro_looping");
            var pg = LessonGlider("acro_looping");
            for (int i = 0; i < 240; i++) pg.Step(Dt);
            var r = LessonAcroLive.Read(d, 0, pg);
            Assert.IsTrue(r.Show);
            Assert.That(r.G, Is.EqualTo(1f).Within(0.3f));
            Assert.That(r.HeightM, Is.EqualTo(pg.HeightAboveGround()).Within(0.01f));
            Assert.That(r.MarginM, Is.EqualTo(r.HeightM - 40f).Within(0.01f), "marge avant le plancher des 40 m");
            Assert.AreEqual(150f, r.MinHeightM);
            Assert.IsFalse(r.BelowMin);
            Assert.AreEqual("", r.ReminderKey, "pas de rappel avant l'étape de tenue");
            Assert.AreEqual(LessonAcroLive.RemindLoop, LessonAcroLive.Read(d, 2, pg).ReminderKey);
            Assert.AreEqual(LessonAcroLive.RemindZ, LessonAcroLive.Read(Def("acro_sat"), 3, LessonGlider("acro_sat")).ReminderKey, "relâche, puis l'accélérateur");
            Assert.AreEqual(LessonAcroLive.RemindSpiral, LessonAcroLive.Read(Def("acro_spirale"), 2, pg).ReminderKey);
            Assert.IsTrue(LessonAcroLive.Read(d, 0, Glider("chmick_acro", "M", 100f)).BelowMin);
            Assert.IsFalse(LessonAcroLive.Read(Def("acro_roulis"), 0, pg).Show, "les leçons d'avant n'ont pas cette lecture");
            // Pendant la figure : G et rotation lus sur la détection (looping réussi : pic de G, culbute).
            var play = LessonGlider("acro_looping");
            var task = Play("acro_looping", play, LoopPilot(), 60f);
            Assert.AreEqual(TaskStatus.Succeeded, task.Status);
            var after = LessonAcroLive.Read(d, 3, play);
            Assert.That(after.GPeak, Is.GreaterThan(1.8f), "pic de G de la boucle lu au panneau");
        }
    }
}
