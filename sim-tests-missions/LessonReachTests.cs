using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Objectifs des leçons atteignables depuis leur départ (v26) : relief réel de la région (TestData.Region). Une leçon qui
// demande d'aller loin (distance, balises, posé) doit tenir avec la finesse de la voile, et avec les thermiques quand son
// préréglage en a. Le posé de l'examen part désormais de la Crête du Soaring, à quelques centaines de mètres.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class LessonReachTests
    {
        static float Glide => WingSpec.BiosS().TargetGlide;

        /// <summary>Estimation d'un objectif de leçon, par la même règle que les missions (MissionFeasibility).</summary>
        static FeasibilityReport Reach(LessonDef d, float wingGlide)
        {
            var r = TestData.Region;
            if (d.Points.Length > 0)
            {
                var gates = new MissionDef { Id = d.Id, Kind = MissionKind.Gates, Launch = d.Site, GatePois = d.Points, Preset = d.Preset };
                return MissionFeasibility.Evaluate(gates, r, wingGlide);
            }
            if (d.TargetM > 0f)
            {
                var dist = new MissionDef { Id = d.Id, Kind = MissionKind.Distance, Launch = d.Site, TargetM = d.TargetM, Preset = d.Preset };
                return MissionFeasibility.Evaluate(dist, r, wingGlide);
            }
            var pre = new MissionDef { Id = d.Id, Kind = MissionKind.Precision, Launch = d.Site, Target = d.Landing, Preset = d.Preset };
            return MissionFeasibility.Evaluate(pre, r, wingGlide);
        }

        [Test]
        public void TheExamLandingIsCloseToItsRidgeTakeOffAndReachableByGlide()   // v26 : examen de la Crête du Soaring (v27 : sans thermique, préréglage soaring)
        {
            var d = LessonCatalog.All().Find(l => l.Id == "brevet_pilote");
            var r = TestData.Region;
            var a = r.Poi(d.Site); var b = r.Poi(d.Landing);
            float dist = (float)System.Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
            Assert.Less(dist, 1000f, "posé à moins de 1 km du départ");
            Assert.Greater(a.Y - r.GroundAt(b.X, b.Z), 80f, "assez de hauteur pour rejoindre le posé");
            var rep = Reach(d, Glide);
            Assert.IsTrue(rep.Feasible, "examen faisable : finesse " + rep.RequiredGlide);
        }

        [Test]
        public void EveryNewLessonObjectiveIsReachableFromItsStart()   // v26 : vol de pente … triangle, depuis le départ
        {
            foreach (var d in LessonCatalog.All())
            {
                if (d.Index < 12) continue;
                var rep = Reach(d, Glide);
                if (d.Id == "speedfly")
                {
                    // Accélérateur enfoncé : la finesse baisse ; l'objectif doit tenir avec 80 % de la finesse de la voile.
                    rep = Reach(d, Glide * 0.8f);
                    Assert.IsTrue(rep.FeasibleWithoutLift, "speedfly : finesse requise " + rep.RequiredGlide);
                    continue;
                }
                // Objectifs sans trajet (voir leurs tests) : pente, soaring, acro, et v28 descente, centrage (gain), vent (sur place).
                // v30 : pilotage sans trajet (virages, freins, vol droit, tangage, accélérateur, wing-over, fermeture).
                if (d.Id == "pente" || d.Id == "soaring" || d.Id == "acro" || d.Id == "descente" || d.Id == "centrage" || d.Id == "vent") continue;
                if (d.Index >= 23 && d.Landing == "" && d.Points.Length == 0 && d.TargetM == 0f) continue;
                Assert.IsTrue(rep.Feasible, d.Id + " : finesse requise " + rep.RequiredGlide + ", montée " + rep.ClimbNeededM + " m");
            }
        }

        [Test]
        public void TheRidgeAndTheLakeStartsGiveTheHeightTheLessonsAsk()   // v26 : pente, soaring et acrobatie ont de la hauteur
        {
            var r = TestData.Region;
            var ridge = r.Poi(LessonCatalog.Ridge);
            Assert.AreEqual("takeoff", ridge.Type);
            Assert.Greater(ridge.Y - r.GroundAt(r.Poi(LessonCatalog.Landing).X, r.Poi(LessonCatalog.Landing).Z), 80f, "la crête domine le posé de l'école");
            var lake = LessonCatalog.All().Find(l => l.Id == "acro");
            Assert.AreEqual(LessonStart.Air, lake.Start);
            Assert.GreaterOrEqual(lake.StartAglM, LessonCatalog.AcroMinAglM + 60f, "marge avant le seuil de 40 m");
            Assert.IsNotNull(r.Poi(lake.Site), "le lac : posé de référence");
        }

        [Test]
        public void EachLessonWithAGuideHasItsPointsAndLandingInTheRegion()   // v26 : repères existants (balises, posé)
        {
            var r = TestData.Region;
            foreach (var d in LessonCatalog.All())
            {
                // V33-LECONS : les balises du couloir (spf_balises) sont calculées depuis le départ, pas des POI (V33LeconsTests).
                if (!LessonCatalog.IsTrack(d.Tier)) Assert.AreEqual(d.Points.Length, LessonCatalog.PointsOf(d, r).Count, d.Id + " : balises connues");
                if (!string.IsNullOrEmpty(d.Landing)) Assert.IsNotNull(LessonCatalog.LandingOf(d, r), d.Id + " : posé connu");
                if (d.Start == LessonStart.Ground && d.Site != LessonCatalog.SoftSiteId) Assert.IsNotNull(r.Poi(d.Site), d.Id + " : décollage connu");
            }
        }
    }
}
