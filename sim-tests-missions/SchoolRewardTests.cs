using System.Collections.Generic;
using NUnit.Framework;

// École, v18 : pièces dès la première réussite de chaque leçon (une seule fois), bonus à chaque brevet (10, 20, 30), et la
// condition manquante d'une leçon verrouillée, avec sa progression (leçon précédente, leçon exigée, vols).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class SchoolRewardTests
    {
        [Test]
        public void EveryLessonPaysItsFirstPassAndEachBrevetPaysItsBonusOnce()
        {
            var all = LessonCatalog.All();
            var p = new MissionProgress(new Dictionary<string, object>());
            var prevol = School.Find("prevol", all);
            Assert.AreEqual(2, prevol.RewardCoins, "une leçon d'initiation : 2 pièces");
            Assert.AreEqual(2, School.PassReward(prevol, p.PassLesson("prevol"), false), "première réussite : 2 pièces");
            Assert.AreEqual(0, School.PassReward(prevol, p.PassLesson("prevol"), false), "rejouer une leçon réussie ne paie plus");

            var premier = School.Find("premier_vol", all);
            bool granted = p.GrantLicence(premier.Licence, "2026-11-17");
            Assert.AreEqual(3 + 10, School.PassReward(premier, p.PassLesson(premier.Id), granted), "premier vol : 3 pièces + 10 du brevet");
            Assert.AreEqual(0, School.PassReward(premier, p.PassLesson(premier.Id), p.GrantLicence(premier.Licence)),
                            "le brevet ne rapporte son bonus qu'une fois");
        }

        [Test]
        public void BrevetBonusesAreTenTwentyThirtyAndLessonsPayTwoOrThree()
        {
            var all = LessonCatalog.All();
            foreach (var d in all)
            {
                Assert.That(d.RewardCoins, Is.InRange(2, 5), d.Id + " : 2 à 5 pièces à la première réussite (v26 : leçons de la progression, 3 à 5)");
                if (d.Licence != "") Assert.That(d.LicenceBonus, Is.GreaterThan(0), d.Id + " délivre un brevet : un bonus");
                else Assert.AreEqual(0, d.LicenceBonus, d.Id + " : pas de brevet, pas de bonus");
            }
            Assert.AreEqual(10, School.Find("premier_vol", all).LicenceBonus, "brevet initial : 10");
            Assert.AreEqual(20, School.Find("brevet_pilote", all).LicenceBonus, "brevet de pilote : 20");
            Assert.AreEqual(30, School.Find("siv_frontale", all).LicenceBonus, "qualification SIV : 30");
        }

        [Test]
        public void LockedLessonNamesTheLessonBeforeIt()
        {
            var all = LessonCatalog.All();
            var p = new MissionProgress(new Dictionary<string, object>());
            var virages = School.Find("virages", all);
            var b = School.BlockOf(virages, p, all);
            Assert.AreEqual(BlockKind.Lesson, b.Kind);
            Assert.AreEqual("decollage", b.Lesson.Id, "la leçon 3 est verrouillée : il faut d'abord la leçon 2 (décollage)");
            Assert.AreEqual(BlockKind.None, School.BlockOf(School.Find("prevol", all), p, all).Kind, "la première leçon est ouverte");
        }

        [Test]
        public void BrevetLockShowsTheMissingLessonThenTheFlightCount()   // « Brevet : 3 vols (2/3) »
        {
            var all = LessonCatalog.All();
            var p = new MissionProgress(new Dictionary<string, object>());
            var brevet = School.Find("brevet_pilote", all);
            foreach (var id in new[] { "prevol", "gonflage", "decollage", "virages", "sellette", "oreilles", "thermique", "premier_vol", "approche" })
                p.PassLesson(id);
            p.AddFlight(); p.AddFlight();
            var b = School.BlockOf(brevet, p, all);
            Assert.AreEqual(BlockKind.Flights, b.Kind);
            Assert.AreEqual(2, b.Have, "deux vols faits");
            Assert.AreEqual(3, b.Need, "trois exigés");
            p.AddFlight();
            Assert.AreEqual(BlockKind.None, School.BlockOf(brevet, p, all).Kind, "trois vols : le brevet est ouvert");
            Assert.IsTrue(p.LessonUnlocked(brevet, all));
        }

        [Test]
        public void MissingRequiredLessonIsNamedBeforeTheFlights()
        {
            var all = LessonCatalog.All();
            var p = new MissionProgress(new Dictionary<string, object>());
            var brevet = School.Find("brevet_pilote", all);
            foreach (var id in new[] { "prevol", "gonflage", "decollage", "virages", "sellette", "oreilles", "premier_vol", "approche" })
                p.PassLesson(id);
            p.AddFlight(); p.AddFlight(); p.AddFlight();
            var b = School.BlockOf(brevet, p, all);
            Assert.AreEqual(BlockKind.Lesson, b.Kind, "la thermique manque : elle passe avant le compte des vols");
            Assert.AreEqual("thermique", b.Lesson.Id);
        }
    }
}
