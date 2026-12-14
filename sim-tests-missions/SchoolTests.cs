using System;
using System.Collections.Generic;
using NUnit.Framework;

// École (v17, 12 leçons) : états des leçons, proposition du moniteur (leçon suivante après réussite, reprise avec conseil après
// échec), sauvegarde de la proposition, diplômes (licences nommées, date d'obtention), migration des anciennes licences
// (valeur `true` → date inconnue) et point d'accès de l'école, devant le moniteur.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class SchoolTests
    {
        static List<LessonDef> All => LessonCatalog.All();

        [Test]
        public void OnlyTheFirstLessonIsOpenAtTheStart()
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var states = new List<LessonState>();
            foreach (var d in All) states.Add(School.StateOf(d, p, All));
            Assert.AreEqual(LessonState.Available, states[0]);
            for (int i = 1; i < states.Count; i++) Assert.AreEqual(LessonState.Locked, states[i], "leçon " + i);
        }

        [Test]
        public void PassingALessonOpensTheNextOneOnly()
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var gonflage = School.Find("gonflage", All);
            var decollage = School.Find("decollage", All);
            p.PassLesson(gonflage.Id);
            Assert.AreEqual(LessonState.Passed, School.StateOf(gonflage, p, All));
            Assert.AreEqual(LessonState.Available, School.StateOf(decollage, p, All));
            Assert.AreEqual(LessonState.Locked, School.StateOf(School.Find("virages", All), p, All));
        }

        [Test]
        public void AfterAPassTheMonitorProposesTheNextLesson()
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var decollage = School.Find("decollage", All);
            p.PassLesson(decollage.Id);
            var offer = School.AfterPass(decollage, p, All);
            Assert.IsNotNull(offer);
            Assert.AreEqual(SchoolOffer.Next, offer.Kind);
            Assert.AreEqual("virages", offer.LessonId, "la leçon d'après : virages aux freins");
            Assert.IsFalse(offer.Announced, "pas encore proposée au sol");
        }

        [Test]
        public void NoProposalWhenTheNextLessonIsAlreadyPassedOrWhenTheSchoolIsFinished()
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var decollage = School.Find("decollage", All);
            p.PassLesson("virages");
            Assert.IsNull(School.AfterPass(decollage, p, All), "la suivante est déjà réussie");
            var last = School.Find("siv_frontale", All);
            Assert.IsNull(School.AfterPass(last, p, All), "dernière leçon : rien à proposer");
        }

        [Test]
        public void AfterAFailTheMonitorProposesAnotherTryWithAdviceForTheCause()
        {
            var thermique = School.Find("thermique", All);
            var crash = School.AfterFail(thermique, "LS_FAIL_CRASH");
            Assert.AreEqual(SchoolOffer.Retry, crash.Kind);
            Assert.AreEqual("thermique", crash.LessonId, "on reprend la même leçon");
            Assert.AreEqual("SCH_ADV_CRASH", crash.AdviceKey);
            Assert.AreEqual("SCH_ADV_TREE", School.AfterFail(thermique, "LS_FAIL_TREE").AdviceKey);
            Assert.AreEqual("SCH_ADV_LANDED", School.AfterFail(thermique, "LS_FAIL_LANDED").AdviceKey);
            Assert.AreEqual("SCH_ADV_GENERIC", School.AfterFail(thermique, "").AdviceKey);
        }

        [Test]
        public void TheOfferSurvivesASaveAndLoadWithItsAnnouncedFlag()   // même écriture JSON que progress.json
        {
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags);
            p.SetOffer(new SchoolOffer { Kind = SchoolOffer.Next, LessonId = "virages" });
            p.MarkOfferAnnounced();
            string json = JsonWriter.Write(new Dictionary<string, object> { { "flags", flags } });
            var q = new MissionProgress((Dictionary<string, object>)((Dictionary<string, object>)MiniJson.Parse(json))["flags"]);
            var o = q.Offer;
            Assert.IsNotNull(o);
            Assert.AreEqual(SchoolOffer.Next, o.Kind);
            Assert.AreEqual("virages", o.LessonId);
            Assert.IsTrue(o.Announced, "le moniteur est déjà venu : pas de deuxième apparition automatique");
            q.SetOffer(null);
            Assert.IsNull(q.Offer, "une proposition retirée ne revient pas");
        }

        [Test]
        public void TheDiplomasAreTheThreeLicencesInLessonOrder()
        {
            var list = School.Diplomas(All);
            Assert.AreEqual(new[] { "decollage", "cross", "siv" }, list.ConvertAll(d => d.Licence).ToArray());
            foreach (var d in list)
                Assert.AreEqual(d.LessonId, All.Find(l => l.Licence == d.Licence).Id, "le diplôme est délivré par sa leçon");
        }

        [Test]
        public void ADiplomaKeepsItsDateAndAnOldLicenceGetsAnUnknownDate()
        {
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags);
            Assert.IsTrue(p.GrantLicence("decollage", "2026-11-16"));
            Assert.IsFalse(p.GrantLicence("decollage", "2030-01-01"), "un diplôme ne s'obtient qu'une fois");
            Assert.AreEqual("2026-11-16", p.LicenceDate("decollage"));
            Assert.AreEqual("", p.LicenceDate("cross"), "non obtenu : pas de date");
            Assert.IsFalse(p.HasLicence("cross"));
        }

        [Test]
        public void MigrationTurnsTheOldBooleanLicencesIntoDatedOnesWithUnknownDate()   // jalon 6 : licence = true
        {
            var licences = new Dictionary<string, object> { { "decollage", true }, { "cross", true } };
            var flags = new Dictionary<string, object> { { "missions", new Dictionary<string, object> { { "licences", licences } } } };
            var p = new MissionProgress(flags);
            Assert.IsTrue(p.HasLicence("decollage"), "la licence reste acquise");
            Assert.IsTrue(p.HasLicence("cross"));
            Assert.IsFalse(p.HasLicence("siv"));
            Assert.AreEqual("", p.LicenceDate("decollage"), "date inconnue");
            Assert.IsInstanceOf<string>(licences["decollage"], "la valeur est désormais une date");
            // Une nouvelle licence, après migration, garde sa date.
            p.GrantLicence("siv", "2026-11-20");
            Assert.AreEqual("2026-11-20", p.LicenceDate("siv"));
        }

        [Test]
        public void GroundLessonsLaunchFromTheSoftSlopeAndTheInFlightOnesFromTheNearestAdaptedTakeoff()   // v17 : lieux réels
        {
            var r = TestData.Region;
            Assert.AreEqual("takeoff", r.Poi(LessonCatalog.InFlight).Type, "décollage adapté pour les leçons en vol");
            Assert.AreEqual("takeoff", r.Poi(LessonCatalog.Ridge).Type, "crête du Soaring : départ de l'examen (v26)");
            Assert.AreEqual("landing", r.Poi(LessonCatalog.Landing).Type, "atterrissage de l'école");
            Assert.AreEqual("landing", r.Poi(LessonCatalog.ExamLanding).Type, "posé de Saint-Aile (cross, v26)");
            foreach (var d in All)
            {
                string want = d.Id == "approche" || d.Id == "descente" || d.Id == "pil_approche_u" || d.Id == "pil_approche_s" || d.Id == "av_courte" || d.Id == "pil_tangage" ? LessonCatalog.Landing
                            : d.Id == "thermique" || d.Id == "siv_asym" || d.Id == "siv_frontale" || d.Id == "centrage" || d.Id == "plouf" ? LessonCatalog.InFlight
                            : d.Id == "manche" || d.Id == "vent" ? LessonCatalog.Ridge
                            : d.Id == "brevet_pilote" || d.Id == "pente" || d.Id == "soaring" || d.Id == "pil_huit" || d.Id == "pil_accel" || d.Id == "av_fermeture" ? LessonCatalog.Ridge
                            : d.Id == "acro" || d.Id == "av_engage" || d.Id == "av_wingover" ? "atterro_port"
                            : d.Id == "speedfly" || d.Id == "longue" || d.Id == "triangle" ? "deco_cumulus"
                            // V33-LECONS : compléments au posé de l'école, acro à la rive du lac, speedfly au couloir (sauf les deux premières).
                            : d.Tier == LessonCatalog.TierComplements ? LessonCatalog.Landing
                            : d.Tier == LessonCatalog.TierAcro ? LessonCatalog.AcroSiteId
                            : d.Tier == LessonCatalog.TierSpeedfly && d.Id != "spf_gonflage" && d.Id != "spf_court" ? StageCatalog.SpeedflySiteId
                            : LessonCatalog.SoftSiteId;
                Assert.AreEqual(want, d.Site, "lieu de la leçon " + d.Id);
                var site = LessonCatalog.SiteOf(d, r);
                Assert.IsNotNull(site, "lieu existant : " + d.Id);
                Assert.AreEqual(d.Site == LessonCatalog.AcroSiteId ? "shore" : d.Start == LessonStart.Ground ? "takeoff" : "landing", site.Type, "type du lieu de " + d.Id);
            }
        }

        [Test]
        public void SoftSiteIsARegularSlopeIntoTheWind()   // V33-DECOLLAGE : pente régulière sur TOUTE la course, face au vent de nord, à l'école
        {
            // Avant (v17) : pente mesurée sur ±12,5 m autour du point seulement (13–15°) ; la course partait 12 m en arrière,
            // descendait 20 m puis tombait dans un creux et remontait : aucun envol sans vent. On mesure donc la course entière.
            var r = TestData.Region;
            var site = LessonCatalog.SiteOf(All[0], r);
            float h = site.HeadingDeg * (float)Math.PI / 180f;
            float fx = (float)Math.Sin(h), fz = -(float)Math.Cos(h);
            float sx = site.X - fx * 12f, sz = site.Z - fz * 12f;   // départ réel : 12 m en arrière (remise en place des décollages)
            for (int d = 0; d < 50; d += 6)
            {
                float a = r.GroundAt(sx + fx * d, sz + fz * d), b = r.GroundAt(sx + fx * (d + 6), sz + fz * (d + 6));
                Assert.That((a - b) / 6f, Is.InRange(0.18f, 0.50f), $"pente sous la course entre {d} et {d + 6} m");
            }
            float mean = (r.GroundAt(sx, sz) - r.GroundAt(sx + fx * 48f, sz + fz * 48f)) / 48f;
            Assert.That(mean, Is.InRange(0.25f, 0.45f), "pente moyenne de la course (≈ 20°)");
            float cross = Math.Abs(r.GroundAt(sx + fz * 10f, sz - fx * 10f) - r.GroundAt(sx - fz * 10f, sz + fx * 10f)) / 20f;
            Assert.That(cross, Is.LessThan(0.12f), "dévers faible");
            Assert.That(Math.Abs(site.HeadingDeg), Is.LessThanOrEqualTo(20f), "face au nord (vent de nord du préréglage « soaring »)");
            var landing = r.Poi(LessonCatalog.Landing);
            double near = Math.Sqrt((site.X - landing.X) * (site.X - landing.X) + (site.Z - landing.Z) * (site.Z - landing.Z));
            Assert.That(near, Is.LessThan(350.0), "près de l'atterrissage de l'école (et de l'école)");
        }

        [Test]
        public void TheFirstOfferIsTheFirstLessonAndWaitsForTheMonitor()   // proposition initiale : leçon 1, à la première rencontre
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var offer = p.Offer;
            Assert.IsNotNull(offer, "une partie neuve a une proposition");
            Assert.AreEqual(SchoolOffer.Next, offer.Kind);
            Assert.AreEqual(LessonCatalog.FirstId, offer.LessonId);
            Assert.IsFalse(offer.Announced, "le moniteur ne l'a pas encore proposée à l'école");
            Assert.AreEqual(LessonCatalog.FirstId, School.FirstOffer().LessonId);
        }

        [Test]
        public void TheOfferSurvivesAnAbandonedLessonAndTheSaveAfterIt()   // 1.8 : abandonner une leçon garde la proposition
        {
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags);
            p.SetOffer(new SchoolOffer { Kind = SchoolOffer.Retry, LessonId = "virages", AdviceKey = "SCH_ADV_CRASH" });
            // Commencer la leçon puis l'abandonner (voile rangée) : rien n'écrit la proposition.
            var again = new MissionProgress(flags);
            Assert.AreEqual(SchoolOffer.Retry, again.Offer.Kind, "la reprise reste proposée");
            Assert.AreEqual("virages", again.Offer.LessonId);
            Assert.AreEqual("SCH_ADV_CRASH", again.Offer.AdviceKey);
        }

        [Test]
        public void TheCursusHasThirtyFiveLessonsAndThreeDiplomasInOrder()   // cursus : pré-vol, premier vol, examen, fermetures, v26, v28, puis v30 (pilotage)
        {
            // V33-LECONS : 15 leçons de parcours ajoutées après (index 35 à 49, V33LeconsTests) ; le cursus garde ses 35 leçons.
            var lessons = All.FindAll(d => !LessonCatalog.IsTrack(d.Tier));
            Assert.AreEqual(35, lessons.Count);
            Assert.AreEqual(56, All.Count);   // chantier 9 : + 5 figures (index 50 à 54) ; chantier 1b L5 : + « Choisir sa voile » (index 55)
            var ids = lessons.ConvertAll(d => d.Id);
            CollectionAssert.AreEqual(new[] { "prevol", "gonflage", "decollage", "virages", "sellette", "oreilles", "thermique",
                                              "premier_vol", "approche", "brevet_pilote", "siv_asym", "siv_frontale",
                                              "pente", "soaring", "acro", "speedfly", "longue", "triangle",
                                              "descente", "centrage", "manche", "vent", "plouf",
                                              "pil_droit", "pil_virages", "pil_freins", "pil_approche_u",
                                              "pil_huit", "pil_tangage", "pil_accel", "pil_approche_s",
                                              "av_engage", "av_wingover", "av_fermeture", "av_courte" }, ids);
            var diplomas = School.Diplomas(lessons);
            CollectionAssert.AreEqual(new[] { "decollage", "cross", "siv" }, diplomas.ConvertAll(d => d.Licence));
            CollectionAssert.AreEqual(new[] { "premier_vol", "brevet_pilote", "siv_frontale" }, diplomas.ConvertAll(d => d.LessonId));
        }

        [Test]
        public void TheBrevetDePiloteNeedsItsLessonsAndThreeFlights()   // examen : virages, sellette, thermique, approche, et 3 vols
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var brevet = School.Find("brevet_pilote", All);
            foreach (var id in new[] { "prevol", "gonflage", "decollage", "virages", "sellette", "oreilles", "thermique", "premier_vol", "approche" })
                p.PassLesson(id);
            Assert.IsFalse(p.LessonUnlocked(brevet, All), "2 vols seulement");
            p.AddFlight();
            p.AddFlight();
            Assert.AreEqual(2, p.Flights);
            Assert.IsFalse(p.LessonUnlocked(brevet, All), "il manque un vol");
            p.AddFlight();
            Assert.IsTrue(p.LessonUnlocked(brevet, All), "3 vols et les leçons : l'examen s'ouvre");
            var p2 = new MissionProgress(new Dictionary<string, object>());
            p2.AddFlight(); p2.AddFlight(); p2.AddFlight();
            Assert.IsFalse(p2.LessonUnlocked(brevet, All), "vols seuls : les leçons manquent");
        }

        [Test]
        public void ALessonPassedStaysOpenAndAMigratedSaveKeepsItsDiplomas()   // migration v16 → v17
        {
            var flags = new Dictionary<string, object>();
            var old = new Dictionary<string, object>
            {
                { "lessons", new Dictionary<string, object> { { "gonflage", true }, { "decollage", true }, { "virages", true }, { "sellette", true },
                                                             { "oreilles", true }, { "thermique", true }, { "approche", true }, { "siv_asym", true }, { "siv_frontale", true } } },
                { "licences", new Dictionary<string, object> { { "decollage", "2026-11-01" }, { "cross", "2026-11-02" }, { "siv", "2026-11-03" } } },
            };
            flags["missions"] = old;
            var p = new MissionProgress(flags);
            Assert.AreEqual("2026-11-01", p.LicenceDate("decollage"), "diplômes gardés avec leur date");
            Assert.AreEqual("2026-11-02", p.LicenceDate("cross"));
            Assert.AreEqual("2026-11-03", p.LicenceDate("siv"));
            Assert.IsNull(p.Offer, "une sauvegarde v16 avec des leçons passées n'a pas de proposition initiale");
            foreach (var id in new[] { "gonflage", "decollage", "virages", "sellette", "oreilles", "thermique", "approche", "siv_asym", "siv_frontale" })
                Assert.AreEqual(LessonState.Passed, School.StateOf(School.Find(id, All), p, All), id + " reste réussie");
            Assert.AreEqual(LessonState.Available, School.StateOf(School.Find("prevol", All), p, All), "le pré-vol, nouveau, est ouvert");
            Assert.AreEqual(LessonState.Available, School.StateOf(School.Find("premier_vol", All), p, All), "le premier vol s'ouvre après la thermique");
            Assert.AreEqual(3, p.Flights, "vols : le brevet de pilote déjà obtenu compte 3 vols");
            Assert.AreEqual(LessonState.Available, School.StateOf(School.Find("brevet_pilote", All), p, All), "l'examen reste ouvert à qui a le brevet");
            Assert.IsTrue(p.HasLicence("cross"));
        }

        [Test]
        public void PrecisionCompetitionsNeedADiplomaWhoseLessonEndsOnALanding()   // Précision : le diplôme requis inclut le posé
        {
            foreach (var c in CompetitionCatalog.All())
            {
                if (c.Kind != CompetitionKind.Precision) continue;
                var lesson = All.Find(d => d.Licence == c.Licence);
                Assert.IsNotNull(lesson, "diplôme " + c.Licence + " de " + c.Id);
                Assert.IsTrue(lesson.LandingIsSuccess || !string.IsNullOrEmpty(lesson.Landing),
                              c.Id + " : le diplôme " + c.Licence + " (leçon " + lesson.Id + ") inclut un posé");
            }
        }

        [Test]
        public void TheMonitorComesToSuggestOnlyOnFootNearHimAtTheSchoolOnce()   // proposition au sol, à l'école, une fois
        {
            var offer = School.FirstOffer();
            Assert.IsTrue(School.ComesToSuggest(offer, onFoot: true, nearMonitor: true), "à pied, près de lui : il propose");
            Assert.IsFalse(School.ComesToSuggest(offer, onFoot: true, nearMonitor: false), "ailleurs : il ne vient pas");
            Assert.IsFalse(School.ComesToSuggest(offer, onFoot: false, nearMonitor: true), "en vol : rien");
            Assert.IsFalse(School.ComesToSuggest(null, onFoot: true, nearMonitor: true), "sans proposition : rien");
            offer.Announced = true;
            Assert.IsFalse(School.ComesToSuggest(offer, onFoot: true, nearMonitor: true), "déjà proposée : il ne revient pas seul");
        }

        [Test]
        public void TheEntrancePointIsInFrontOfTheMonitorFacingTheSchool()
        {
            var npc = new System.Numerics.Vector3(100f, 500f, 200f);
            var hut = new System.Numerics.Vector3(100f, 500f, 206.5f);   // l'école est 6,5 m au sud (+z)
            var (x, z, heading) = School.EntrancePoint(npc, hut);
            Assert.AreEqual(100f, x, 0.01f);
            Assert.AreEqual(197.5f, z, 0.01f, "2,5 m côté rue, à l'opposé de l'école");
            // Le cap pointe vers l'école : (sin, −cos) = (0, +1).
            double rad = heading * Math.PI / 180.0;
            Assert.AreEqual(0.0, Math.Sin(rad), 1e-4);
            Assert.AreEqual(1.0, -Math.Cos(rad), 1e-4);
        }

        [Test]
        public void AfterAPassTheResultProposesTheNextLessonAndNamesTheLicence()   // v24 : fenêtre au sol après une réussite
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var premier = School.Find("premier_vol", All);
            p.PassLesson(premier.Id);
            var r = School.ResultOf(premier, true, "", "decollage", p, All);
            Assert.IsTrue(r.Passed);
            Assert.AreEqual("decollage", r.Licence, "le brevet obtenu est dit dans la même fenêtre");
            Assert.IsNotNull(r.Offer, "la suite est proposée");
            Assert.AreEqual(SchoolOffer.Next, r.Offer.Kind);
            Assert.AreEqual("approche", r.Offer.LessonId);
            Assert.AreEqual("approche", r.Next.Id);
            Assert.AreEqual(BlockKind.None, r.Blocked.Kind, "la suivante est ouverte");
        }

        [Test]
        public void AfterTheLastLessonTheResultProposesNothingAndHasNoNextLesson()   // v24 : félicitations, pas de suite (v30 : l'approche courte, fin du pilotage avancé)
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var last = School.Find("av_courte", All);
            p.PassLesson(last.Id);
            var r = School.ResultOf(last, true, "", "", p, All);
            Assert.IsTrue(r.Passed);
            Assert.IsNull(r.Offer, "dernière leçon : aucune proposition");
            Assert.IsNull(r.Next, "pas de leçon suivante");
            Assert.AreEqual("", r.Licence, "pas de brevet à la fin de la progression");
        }

        [Test]
        public void ANextLessonThatIsStillLockedIsNamedWithItsReason()   // v24 : brevet de pilote, 3 vols exigés
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            foreach (var id in new[] { "virages", "sellette", "thermique", "approche" }) p.PassLesson(id);
            var approche = School.Find("approche", All);
            var r = School.ResultOf(approche, true, "", "", p, All);
            Assert.IsNull(r.Offer, "le brevet de pilote n'est pas encore ouvert : rien à proposer");
            Assert.AreEqual("brevet_pilote", r.Next.Id);
            Assert.AreEqual(BlockKind.Flights, r.Blocked.Kind, "la raison : les vols manquants");
            Assert.AreEqual(0, r.Blocked.Have);
            Assert.AreEqual(3, r.Blocked.Need);
        }

        [Test]
        public void AfterAFailTheResultProposesTheSameLessonAgainWithItsAdvice()   // v24 : échec → recommencer, avec conseil
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            var thermique = School.Find("thermique", All);
            var r = School.ResultOf(thermique, false, "LS_FAIL_TREE", "", p, All);
            Assert.IsFalse(r.Passed);
            Assert.AreEqual("LS_FAIL_TREE", r.FailKey);
            Assert.IsNotNull(r.Offer);
            Assert.AreEqual(SchoolOffer.Retry, r.Offer.Kind);
            Assert.AreEqual("thermique", r.Offer.LessonId, "recommencer la même leçon");
            Assert.AreEqual("SCH_ADV_TREE", r.Offer.AdviceKey);
            Assert.AreEqual("", r.Licence);
        }

        [Test]
        public void EachLessonStartsWithTheWingItNeedsPackedForPreflightSpreadOnTheGroundAndInFlightForApproach()   // v25.5
        {
            foreach (var d in All)
            {
                var want = d.Id == "prevol" ? WingStart.Packed : d.Start == LessonStart.Air ? WingStart.Air : WingStart.Spread;   // v26 : acrobatie et approche en vol
                Assert.AreEqual(want, LessonCatalog.StartWingOf(d), "voile au départ de " + d.Id);
            }
            Assert.AreEqual(WingStart.Air, LessonCatalog.StartWingOf(All.Find(l => l.Start == LessonStart.Air)));
        }
    }
}
