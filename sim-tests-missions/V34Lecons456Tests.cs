using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

// Chantier 1b, fin de l'école, partie leçons : L4 (recommandation contextuelle du moniteur : voile hors plage de PTV, parakite, leçon
// ratée deux fois), L5 (leçon « Choisir sa voile », à la boutique : quatre gestes du joueur, aucune validation passive) et L6 (briefs
// du speedfly alignés sur les règles de la discipline en ligne ; le circuit partagé attend le multijoueur).
namespace ChMickair.Sim.Tests
{
    public class V34Lecons456Tests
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

        static readonly List<LessonDef> All = LessonCatalog.All();

        static MissionProgress Passed(params string[] ids)
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            foreach (var id in ids) p.PassLesson(id);
            return p;
        }

        /// <summary>Les lessons du cursus d'origine jusqu'à l'identifiant donné (inclus), toutes réussies.</summary>
        static MissionProgress PassedUpTo(string lastId)
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            foreach (var d in All.Where(l => !LessonCatalog.IsTrack(l.Tier)).OrderBy(l => l.Index))
            {
                p.PassLesson(d.Id);
                if (d.Id == lastId) break;
            }
            return p;
        }

        // ---------- L5 : « Choisir sa voile » ----------

        [Test]
        public void ShopLessonIsAOneLessonTrackOpenedByTheFirstFlight()
        {
            var d = School.Find(ShopLesson.Id, All);
            Assert.IsNotNull(d);
            Assert.AreEqual(55, d.Index);
            Assert.AreEqual(LessonCatalog.TierWing, d.Tier);
            Assert.IsTrue(LessonCatalog.IsTrack(d.Tier));
            Assert.IsTrue(d.AtShop);
            CollectionAssert.AreEqual(new[] { "premier_vol" }, d.Requires);
            var p = new MissionProgress(new Dictionary<string, object>());
            Assert.IsFalse(p.LessonUnlocked(d, All), "fermée avant le premier vol");
            Assert.AreEqual("premier_vol", School.BlockOf(d, p, All).Lesson.Id);
            p.PassLesson("premier_vol");
            Assert.IsTrue(p.LessonUnlocked(d, All), "ouverte après le premier vol");
            Assert.AreEqual("decollage", LessonAdvice.RequiredLicence(d, All));
            Assert.AreEqual("niko_bio", LessonAdvice.Of(d, All).WingKey);
            Assert.AreEqual("V34L5_TIER", LessonCatalog.TierTitleKey(d.Tier));
            Assert.AreEqual("", d.Licence, "pas de brevet : seulement des pièces");
            Assert.AreEqual(3, d.RewardCoins);
        }

        [Test]
        public void ShopLessonHasFourExplicitFootGesturesAndNothingValidatesBySitting()
        {
            var d = School.Find(ShopLesson.Id, All);
            var task = LessonCatalog.Build(d);
            Assert.AreEqual(4, task.Count, "au moins 3 actions du joueur (règle commune des leçons)");
            foreach (var s in task.Steps) { Assert.IsTrue(s.OnFoot, s.TextKey); Assert.IsFalse(s.Manual, s.TextKey + " : pas de case passive"); }
            for (int i = 0; i < 20000; i++) task.UpdateOnFoot(Dt);   // 166 s sans rien faire
            Assert.AreEqual(TaskStatus.Running, task.Status);
            Assert.AreEqual(0, task.Index);
            // Les étapes suivantes ne se valident pas dans le désordre : choisir sans avoir ouvert la boutique ne fait rien.
            task.Flags.Set(ShopLesson.Chosen);
            task.UpdateOnFoot(Dt);
            Assert.AreEqual(0, task.Index);
            // Chaque geste fait avancer d'une étape, dans l'ordre.
            task.Flags.Set(ShopLesson.Opened);
            task.UpdateOnFoot(Dt);
            Assert.AreEqual(1, task.Index);
            task.Flags.Set(ShopLesson.SizeFit);
            task.UpdateOnFoot(Dt);
            Assert.AreEqual(2, task.Index);
            task.Flags.Set(ShopLesson.TriedOn);
            task.UpdateOnFoot(Dt);
            Assert.AreEqual(3, task.Index);
            Assert.AreEqual(TaskStatus.Running, task.Status);
            task.UpdateOnFoot(Dt);   // le dernier geste (Chosen) était déjà fait : la leçon se termine
            Assert.AreEqual(TaskStatus.Succeeded, task.Status);
        }

        [Test]
        public void ShopLessonIsPassedByTheFourShopGestures()
        {
            var d = School.Find(ShopLesson.Id, All);
            var task = LessonCatalog.Build(d);
            foreach (var g in new[] { ShopLesson.Opened, ShopLesson.SizeFit, ShopLesson.TriedOn, ShopLesson.Chosen })
            {
                for (int i = 0; i < 100; i++) task.UpdateOnFoot(Dt);
                Assert.AreEqual(TaskStatus.Running, task.Status, "pas fini avant le geste « " + g + " »");
                task.Flags.Set(g);
                task.UpdateOnFoot(Dt);
            }
            Assert.AreEqual(TaskStatus.Succeeded, task.Status);
            Assert.AreEqual(1f, task.Progress);
        }

        [Test]
        public void ShopFlagsBelongToOneTaskAndAFitIsInsideTheRangeOnly()
        {
            var d = School.Find(ShopLesson.Id, All);
            var a = LessonCatalog.Build(d);
            var b = LessonCatalog.Build(d);
            a.Flags.Set(ShopLesson.Opened);
            Assert.IsFalse(b.Flags.Has(ShopLesson.Opened), "les événements ne se partagent pas entre deux essais");
            Assert.IsTrue(ShopLesson.IsFit(FitStatus.Inside));
            Assert.IsFalse(ShopLesson.IsFit(FitStatus.Edge));
            Assert.IsFalse(ShopLesson.IsFit(FitStatus.Outside));
        }

        [Test]
        public void ShopLessonTextsExistInThreeLanguagesAndDescribeTheGestures()
        {
            for (int l = 0; l < 3; l++)
            {
                foreach (var k in new[] { "V34L5_NAME", "V34L5_BRIEF", "V34L5_OPEN", "V34L5_SIZE", "V34L5_TRY", "V34L5_CHOOSE", "V34L5_TIER", "V34L5_PLACE",
                                          "V34L5_STARTED", "V34L5_PACK_FIRST", "V34L5_FACT_ONFOOT", "V34L4_ADV_PTV_CHOOSE", "V34L4_ADV_PTV_SHOP",
                                          "V34L4_ADV_PARAKITE" })
                    T(k, l);
                StringAssert.Contains("%d", T("V34L4_REPEAT", l));
                StringAssert.Contains("%s", T("V34L4_REPEAT", l));
                StringAssert.StartsWith("56.", T("V34L5_NAME", l));
            }
            StringAssert.Contains("{c:interact|E}", T("V34L5_OPEN", 0));
            foreach (var s in LessonCatalog.Build(School.Find(ShopLesson.Id, All)).Steps) T(s.TextKey);
        }

        // ---------- L4 : recommandation contextuelle ----------

        [Test]
        public void WithoutAProfileTheMonitorKeepsTheDefaultChain()
        {
            foreach (var d in All.Where(l => !LessonCatalog.IsTrack(l.Tier)).Take(8))
            {
                var p = PassedUpTo(d.Id);
                var plain = School.AfterPass(d, p, All);
                var coached = SchoolCoach.AfterPass(d, p, All, null);
                Assert.AreEqual(plain?.LessonId, coached?.LessonId, d.Id);
                Assert.AreEqual("", coached?.AdviceKey ?? "", d.Id);
            }
            Assert.AreEqual("gonflage", SchoolCoach.AfterPass(All[0], Passed("prevol"), All, SchoolProfile.Neutral).LessonId);
        }

        [Test]
        public void ABeginnerWithAWingOutsideHisRangeIsSentToChooseAWingAfterTheFirstFlight()
        {
            var d = School.Find("premier_vol", All);
            var p = PassedUpTo("premier_vol");
            var offer = SchoolCoach.AfterPass(d, p, All, new SchoolProfile { WingOutOfPtv = true });
            Assert.AreEqual(SchoolOffer.Next, offer.Kind);
            Assert.AreEqual(ShopLesson.Id, offer.LessonId);
            Assert.AreEqual(SchoolCoach.AdvPtvChoose, offer.AdviceKey);
            // Dans la plage : la chaîne par défaut (l'approche).
            Assert.AreEqual("approche", SchoolCoach.AfterPass(d, p, All, new SchoolProfile { WingOutOfPtv = false }).LessonId);
            // Avant le premier vol, « Choisir sa voile » est fermée : le moniteur garde la suite et dit de passer à la boutique.
            var early = School.Find("virages", All);
            var offerEarly = SchoolCoach.AfterPass(early, PassedUpTo("virages"), All, new SchoolProfile { WingOutOfPtv = true });
            Assert.AreEqual("sellette", offerEarly.LessonId);
            Assert.AreEqual(SchoolCoach.AdvPtvShop, offerEarly.AdviceKey);
        }

        [Test]
        public void OnceTheWingLessonIsDoneTheMonitorOnlyAdvisesTheShopThenResumesTheCursus()
        {
            var shop = School.Find(ShopLesson.Id, All);
            var p = PassedUpTo("premier_vol");
            p.PassLesson(ShopLesson.Id);
            // Encore hors plage après la leçon : le conseil boutique accompagne la suite, la leçon n'est pas reproposée.
            var offer = SchoolCoach.AfterPass(School.Find("premier_vol", All), p, All, new SchoolProfile { WingOutOfPtv = true });
            Assert.AreEqual("approche", offer.LessonId);
            Assert.AreEqual(SchoolCoach.AdvPtvShop, offer.AdviceKey);
            // La leçon finie (un parcours à une seule leçon) : le cursus reprend à la première leçon à faire.
            var resume = SchoolCoach.AfterPass(shop, p, All, SchoolProfile.Neutral);
            Assert.AreEqual("approche", resume.LessonId);
            Assert.AreEqual("", resume.AdviceKey);
            // Le résultat que le moniteur dit au sol porte la même offre.
            var res = School.ResultOf(shop, true, "", "", p, All, SchoolProfile.Neutral);
            Assert.AreEqual("approche", res.Offer.LessonId);
        }

        [Test]
        public void ADriverOfAMiniWingIsOfferedTheSpeedflyTrackOnceTheTrackIsOpen()
        {
            var parakite = new SchoolProfile { OwnsParakite = true };
            // Brevet de pilote passé : le parcours speedfly est ouvert.
            var p = PassedUpTo("brevet_pilote");
            var d = School.Find("brevet_pilote", All);
            var offer = SchoolCoach.AfterPass(d, p, All, parakite);
            Assert.AreEqual("spf_gonflage", offer.LessonId);
            Assert.AreEqual(SchoolCoach.AdvParakite, offer.AdviceKey);
            Assert.AreEqual("siv_asym", SchoolCoach.AfterPass(d, p, All, SchoolProfile.Neutral).LessonId, "sans parakite : la chaîne par défaut");
            // Avant le brevet de pilote, le parcours est fermé : rien ne change.
            var early = School.Find("approche", All);
            Assert.AreEqual("brevet_pilote", SchoolCoach.AfterPass(early, PassedUpTo("approche"), All, parakite)?.LessonId ?? "brevet_pilote");
            // Dans le parcours, la suite du parcours (pas de nouvelle offre de départ).
            p.PassLesson("spf_gonflage");
            var spf = School.Find("spf_gonflage", All);
            Assert.AreEqual("spf_court", SchoolCoach.AfterPass(spf, p, All, parakite).LessonId);
            // Le PTV passe avant : on ne propose pas une voile de plus à qui vole hors plage.
            var done = PassedUpTo("brevet_pilote");
            done.PassLesson(ShopLesson.Id);
            var both = SchoolCoach.AfterPass(d, done, All, new SchoolProfile { OwnsParakite = true, WingOutOfPtv = true });
            Assert.AreEqual("siv_asym", both.LessonId);
            Assert.AreEqual(SchoolCoach.AdvPtvShop, both.AdviceKey);
        }

        [Test]
        public void TheOfferAndItsAdviceSurviveTheSave()
        {
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags);
            p.SetOffer(new SchoolOffer { Kind = SchoolOffer.Next, LessonId = ShopLesson.Id, AdviceKey = SchoolCoach.AdvPtvChoose });
            var again = new MissionProgress(flags).Offer;
            Assert.AreEqual(ShopLesson.Id, again.LessonId);
            Assert.AreEqual(SchoolCoach.AdvPtvChoose, again.AdviceKey);
        }

        [Test]
        public void FailuresInARowAreCountedPerLessonAndResetByAPass()
        {
            var flags = new Dictionary<string, object>();
            var log = new LessonFailLog(flags);
            Assert.AreEqual(0, log.Count("virages"));
            Assert.AreEqual(1, log.Add("virages"));
            Assert.AreEqual(2, log.Add("virages"));
            Assert.AreEqual(1, log.Add("sellette"));
            Assert.AreEqual(2, new LessonFailLog(flags).Count("virages"), "gardé dans les flags (sauvegarde)");
            log.Reset("virages");
            Assert.AreEqual(0, new LessonFailLog(flags).Count("virages"));
            Assert.AreEqual(1, new LessonFailLog(flags).Count("sellette"), "les autres leçons gardent leur compte");
        }

        [Test]
        public void TheRepeatReminderStartsAtTheSecondFailureAndNamesTheLessonTopic()
        {
            var d = School.Find("approche", All);
            Assert.AreEqual("", SchoolCoach.RepeatKey(d, 0));
            Assert.AreEqual("", SchoolCoach.RepeatKey(d, 1));
            Assert.AreEqual(RetryAdvice.TopicKey(RetryAdvice.TopicOf(d)), SchoolCoach.RepeatKey(d, 2));
            Assert.AreEqual("", SchoolCoach.RepeatKey(null, 5));
            foreach (var l in All)
            {
                string key = SchoolCoach.RepeatKey(l, 2);
                Assert.AreNotEqual("", key, l.Id);
                for (int lang = 0; lang < 3; lang++) T(key, lang);
            }
        }

        // ---------- L6 : speedfly aligné sur la discipline en ligne ----------

        [Test]
        public void SpeedflyBriefsTeachTheOnlineDisciplineRulesInThreeLanguages()
        {
            var rules = new[] { new[] { "dans l'ordre", "accélérateur", "frein", "repasse" }, new[] { "in order", "speedbar", "brake", "flown again" }, new[] { "en orden", "acelerador", "freno", "repite" } };
            for (int l = 0; l < 3; l++)
                foreach (var key in new[] { "LS_SPEEDFLY_BRIEF", "V33N2_SPF_BALISES_BRIEF" })
                {
                    string t = T(key, l);
                    foreach (var w in rules[l])
                        if (key == "V33N2_SPF_BALISES_BRIEF" || w != "dans l'ordre" && w != "in order" && w != "en orden")
                            StringAssert.Contains(w, t, key + " (" + l + ")");
                }
        }

        [Test]
        public void TheSpeedflyCorridorTheLessonsFlyIsAPoiTheOnlineDisciplineCanReuse()
        {
            var r = TestData.Region;
            Assert.IsNotNull(r.Poi(StageCatalog.SpeedflySiteId), "couloir du speedfly");
            Assert.IsNotNull(r.Poi("deco_speedfly"), "décollage de la discipline en ligne (règles § 1.1)");
            foreach (var d in All.Where(x => x.Tier == LessonCatalog.TierSpeedfly && x.Site == StageCatalog.SpeedflySiteId))
                Assert.IsNotNull(LessonCatalog.SiteOf(d, r), d.Id);
            // Le couloir (balises et posé) est calculé depuis le départ : une seule source pour la leçon et, plus tard, la discipline.
            var gates = School.Find("spf_balises", All);
            Assert.AreEqual(3, LessonCatalog.PointsOf(gates, r).Count);
        }
    }
}
