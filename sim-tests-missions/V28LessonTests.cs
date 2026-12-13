using System;
using NUnit.Framework;

// École v28 : cinq leçons de pilotage après le triangle (index 18 à 22). Numérotation et récompenses du catalogue,
// hauteur de départ de la descente (assez pour la spirale), rayon du posé de précision, et ordre de déblocage (après le triangle).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V28LessonTests
    {
        [Test]
        public void TheFiveNewLessonsFollowTheTriangleNumberedAndPaidInOrder()
        {
            var all = LessonCatalog.All();
            string[] ids = { "descente", "centrage", "manche", "vent", "plouf" };
            for (int k = 0; k < ids.Length; k++)
            {
                var d = all[18 + k];
                Assert.AreEqual(ids[k], d.Id, "ordre");
                Assert.AreEqual(18 + k, d.Index);
                Assert.That(d.RewardCoins, Is.InRange(4, 5), d.Id + " : 4 à 5 pièces");
                Assert.AreEqual("", d.Licence, d.Id + " : pas de brevet");
                Assert.AreEqual(0, d.LicenceBonus, d.Id + " : pas de bonus de brevet");
                Assert.AreEqual(0, d.MinFlights, d.Id + " : pas de vols exigés");
            }
            Assert.AreEqual("triangle", all[17].Id, "la leçon 18 reste le triangle");
        }

        [Test]
        public void TheDescentStartsHighEnoughForASpiralAndAGentleExit()   // descente : départ en vol, plus de 100 m au-dessus de 40 m
        {
            var d = LessonCatalog.All().Find(l => l.Id == "descente");
            Assert.AreEqual(LessonStart.Air, d.Start);
            Assert.That(d.StartAglM, Is.GreaterThanOrEqualTo(LessonCatalog.AcroMinAglM + 100f), "assez de hauteur pour les oreilles et la spirale");
            Assert.AreEqual("calm", d.Preset, "air calme : la chute est celle de la voile, sans ascendance");
        }

        [Test]
        public void TheWindsockPassIsSixtyMetresAroundTheSoaringWindsockBelowFortyMetres()   // manche : balise à 60 m, sous 40 m, depuis la Crête
        {
            var d = LessonCatalog.All().Find(l => l.Id == "manche");
            Assert.AreEqual(LessonCatalog.MancheRadiusM, d.PointRadiusM, 1e-3f);
            CollectionAssert.AreEqual(new[] { LessonCatalog.Landing }, d.Points);
            Assert.AreEqual(LessonCatalog.Ridge, d.Site);
            Assert.AreEqual(40f, LessonCatalog.MancheMaxAglM, 1e-3f);
        }

        [Test]
        public void TheMorningSinkLessonFliesOneAndAHalfKilometresFromItsTakeOff()   // plouf : 1,5 km à vol d'oiseau, depuis les Alpages
        {
            var d = LessonCatalog.All().Find(l => l.Id == "plouf");
            Assert.AreEqual(1500f, d.TargetM, 1e-3f);
            Assert.AreEqual(LessonCatalog.InFlight, d.Site, "décollage des Alpages (1 250 m, finesse requise 3,3)");
            Assert.AreEqual("blue_morning", d.Preset);
        }
    }
}
