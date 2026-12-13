using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// École v30 : parcours de pilotage en trois niveaux (basique, normal, avancé), douze leçons ajoutées après la plouf (index 23 à 34).
// Ordre, niveaux, déblocage par niveau (le niveau suivant s'ouvre quand le précédent est fini), récompenses, et sauvegardes
// (les identifiants et index des leçons existantes ne bougent pas).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V30LessonTests
    {
        static readonly string[] Original =
        {
            "prevol", "gonflage", "decollage", "virages", "sellette", "oreilles", "thermique", "premier_vol", "approche", "brevet_pilote",
            "siv_asym", "siv_frontale", "pente", "soaring", "acro", "speedfly", "longue", "triangle", "descente", "centrage", "manche",
            "vent", "plouf",
        };

        static readonly string[] Basic = { "pil_droit", "pil_virages", "pil_freins", "pil_approche_u" };
        static readonly string[] Normal = { "pil_huit", "pil_tangage", "pil_accel", "pil_approche_s" };
        static readonly string[] Advanced = { "av_engage", "av_wingover", "av_fermeture", "av_courte" };

        /// <summary>Progression avec les vingt-trois leçons du cursus d'origine réussies.</summary>
        static MissionProgress PassedOriginal()
        {
            var p = new MissionProgress(new Dictionary<string, object>());
            foreach (var id in Original) p.PassLesson(id);
            return p;
        }

        [Test]
        public void TheOriginalLessonsKeepTheirIdsAndIndices()   // sauvegardes : les leçons existantes ne bougent pas
        {
            var all = LessonCatalog.All();
            for (int i = 0; i < Original.Length; i++)
            {
                Assert.AreEqual(Original[i], all[i].Id, "identifiant de la leçon " + i);
                Assert.AreEqual(i, all[i].Index, "index de « " + Original[i] + " »");
                Assert.AreEqual("", all[i].Tier, "pas de niveau pour « " + Original[i] + " »");
            }
        }

        [Test]
        public void TheThreeTiersHaveFourLessonsEachAfterThePlouf()   // 12 leçons : basique (23 à 26), normal (27 à 30), avancé (31 à 34)
        {
            var all = LessonCatalog.All();
            Assert.AreEqual(35, all.Count(d => !LessonCatalog.IsTrack(d.Tier)), "35 leçons de cursus (V33-LECONS : parcours ajoutés après)");
            CollectionAssert.AreEqual(Basic, all.Where(d => d.Tier == LessonCatalog.TierBasic).Select(d => d.Id));
            CollectionAssert.AreEqual(Normal, all.Where(d => d.Tier == LessonCatalog.TierNormal).Select(d => d.Id));
            CollectionAssert.AreEqual(Advanced, all.Where(d => d.Tier == LessonCatalog.TierAdvanced).Select(d => d.Id));
            for (int i = 23; i < all.Count; i++) Assert.AreNotEqual("", all[i].Tier, all[i].Id + " : niveau");
        }

        [Test]
        public void TheNewLessonsFollowTheOriginalCursusInOrder()
        {
            var all = LessonCatalog.All();
            var expected = Basic.Concat(Normal).Concat(Advanced).ToArray();
            for (int k = 0; k < expected.Length; k++)
            {
                var d = all[23 + k];
                Assert.AreEqual(expected[k], d.Id);
                Assert.AreEqual(23 + k, d.Index);
            }
        }

        [Test]
        public void TheNewLessonsGrantNoLicenceAndNeedNoFlight()   // pilotage : des pièces, pas de brevet ni de vols exigés
        {
            foreach (var d in LessonCatalog.All().Skip(23).Where(l => !LessonCatalog.IsTrack(l.Tier)))
            {
                Assert.AreEqual("", d.Licence, d.Id + " : pas de brevet");
                Assert.AreEqual(0, d.LicenceBonus, d.Id + " : pas de bonus de brevet");
                Assert.AreEqual(0, d.MinFlights, d.Id + " : pas de vols exigés");
                Assert.That(d.RewardCoins, Is.InRange(3, 5), d.Id + " : pièces de la première réussite");
            }
            Assert.AreEqual(3, School.Diplomas(LessonCatalog.All()).Count, "les trois brevets du cursus d'origine restent");
        }

        [Test]
        public void EachLevelOpensWhenThePreviousLessonIsPassed()   // déblocage : chaîne d'index, le niveau suivant après le précédent
        {
            var all = LessonCatalog.All();
            var p = PassedOriginal();
            Assert.IsTrue(p.LessonUnlocked(all[23], all), "la première leçon de pilotage s'ouvre après la plouf");
            for (int k = 1; k < 12; k++)
            {
                Assert.IsFalse(p.LessonUnlocked(all[23 + k], all), all[23 + k].Id + " : verrouillée tant que la précédente n'est pas réussie");
                p.PassLesson(all[22 + k].Id);
                Assert.IsTrue(p.LessonUnlocked(all[23 + k], all), all[23 + k].Id + " : ouverte dès la précédente réussie");
            }
            p.PassLesson(all[34].Id);
            Assert.IsTrue(all.Skip(23).Take(12).All(d => p.LessonPassed(d.Id)), "les douze leçons se réussissent dans l'ordre");
        }

        [Test]
        public void TheNormalLevelStaysLockedUntilTheBasicLevelIsFinished()
        {
            var all = LessonCatalog.All();
            var p = PassedOriginal();
            foreach (var id in Basic.Take(3)) p.PassLesson(id);
            var firstNormal = School.Find("pil_huit", all);
            Assert.AreEqual(BlockKind.Lesson, School.BlockOf(firstNormal, p, all).Kind, "le normal attend le basique");
            Assert.AreEqual("pil_approche_u", School.BlockOf(firstNormal, p, all).Lesson.Id, "la leçon bloquante est la dernière du basique");
            p.PassLesson("pil_approche_u");
            Assert.AreEqual(LessonState.Available, School.StateOf(firstNormal, p, all), "le normal s'ouvre dès le basique fini");
        }

        [Test]
        public void TheAdvancedLevelOpensOnlyAfterTheNormalLevel()
        {
            var all = LessonCatalog.All();
            var p = PassedOriginal();
            foreach (var id in Basic.Concat(Normal.Take(3))) p.PassLesson(id);
            var firstAdvanced = School.Find("av_engage", all);
            Assert.AreEqual(LessonState.Locked, School.StateOf(firstAdvanced, p, all));
            p.PassLesson("pil_approche_s");
            Assert.AreEqual(LessonState.Available, School.StateOf(firstAdvanced, p, all));
        }

        [Test]
        public void TheMonitorOffersTheFirstPilotingLessonAfterThePlouf()   // la proposition du moniteur suit l'ordre : plouf, puis pil_droit
        {
            var all = LessonCatalog.All();
            var p = PassedOriginal();
            var offer = School.AfterPass(School.Find("plouf", all), p, all);
            Assert.IsNotNull(offer, "pil_droit s'ouvre après la plouf réussie");
            Assert.AreEqual("pil_droit", offer.LessonId);
        }
    }
}
