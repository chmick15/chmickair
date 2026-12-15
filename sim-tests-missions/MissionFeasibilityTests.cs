using System.Collections.Generic;
using NUnit.Framework;

// Faisabilité des missions (v17) : chaque mission se fait avec la voile de départ (sans ascendance) ou, si son préréglage
// a des thermiques, avec une marge de finesse et une montée limitée. Relief réel de la région (TestData.Region).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class MissionFeasibilityTests
    {
        static float Glide => WingSpec.BiosS().TargetGlide;

        [Test]
        public void EveryMissionIsFeasibleWithTheStarterWingOrWithItsThermals()   // rapport par mission (sortie de test)
        {
            foreach (var m in MissionCatalog.All())
            {
                var rep = MissionFeasibility.Evaluate(m, TestData.Region, Glide);
                TestContext.WriteLine($"{m.Id} : finesse requise {rep.RequiredGlide:F1} (voile {Glide:F1}), montée {rep.ClimbNeededM:F0} m, " +
                                      $"arrivée {rep.ArrivalAglM:F0} m au-dessus du sol, sans ascendance {rep.FeasibleWithoutLift}, avec thermiques {rep.FeasibleWithThermals}");
                Assert.IsTrue(rep.Feasible, m.Id + " : mission infaisable (finesse " + rep.RequiredGlide + ", montée " + rep.ClimbNeededM + " m)");
            }
        }

        [Test]
        public void MissionsWithoutThermalsNeedNoMoreGlideThanTheStarterWing()   // sans ascendance : finesse requise ≤ voile
        {
            foreach (var m in MissionCatalog.All())
            {
                var preset = WeatherPreset.ById(m.Preset);
                if (m.Kind == MissionKind.Altitude || preset.ThermalMs >= MissionFeasibility.ThermalMinMs) continue;
                var rep = MissionFeasibility.Evaluate(m, TestData.Region, Glide);
                Assert.LessOrEqual(rep.RequiredGlide, Glide, m.Id + " : finesse requise sans ascendance");
                Assert.LessOrEqual(rep.ClimbNeededM, 0f, m.Id + " : pas de montée sans ascendance");
            }
        }

        [Test]
        public void GateCoursesDoNotPassOverSummitsHigherThanTheTakeOffWithoutThermals()   // balises : relief sous le décollage
        {
            foreach (var m in MissionCatalog.All())
            {
                if (m.Kind != MissionKind.Gates) continue;
                var rep = MissionFeasibility.Evaluate(m, TestData.Region, Glide);
                if (rep.ClimbNeededM > 0f)
                    Assert.IsTrue(rep.FeasibleWithThermals, m.Id + " : montée de " + rep.ClimbNeededM + " m sans préréglage thermique");
            }
        }

        [Test]
        public void ArrivalIsAboveTheGroundForEveryGlideOnlyMission()   // hauteur d'arrivée positive en planant à la finesse de la voile
        {
            foreach (var m in MissionCatalog.All())
            {
                if (m.Kind == MissionKind.Altitude || m.Kind == MissionKind.Precision) continue;
                var rep = MissionFeasibility.Evaluate(m, TestData.Region, Glide);
                if (rep.FeasibleWithoutLift) Assert.Greater(rep.ArrivalAglM, 0f, m.Id);
            }
        }

        [Test]
        public void TheCheckRejectsTheCoursesThatWereUnflyable()   // les anciennes balises (v16) : infaisables sans thermique
        {
            var r = TestData.Region;
            var oldAlpages = new MissionDef { Id = "old_alpages", Kind = MissionKind.Gates, Launch = "deco_alpages",
                GatePois = new[] { "saint_aile", "mont_venturi" }, Preset = "blue_morning" };
            var oldBrise = new MissionDef { Id = "old_brise", Kind = MissionKind.Gates, Launch = "deco_brise",
                GatePois = new[] { "dent_brise", "port_thermique" }, Preset = "blue_morning" };
            foreach (var m in new[] { oldAlpages, oldBrise })
            {
                var rep = MissionFeasibility.Evaluate(m, r, Glide);
                Assert.IsFalse(rep.Feasible, m.Id + " devait être infaisable");
                Assert.Greater(rep.ClimbNeededM, MissionFeasibility.ThermalClimbM, m.Id + " : montée trop grande");
            }
        }

        [Test]
        public void TheGatesOfTheCumulusNeverNeedThePeakAboveTheTakeOff()   // le Pic du Cumulus (3090 m) est plus haut que le décollage (2050 m)
        {
            var m = MissionCatalog.Find("gates_cumulus");
            var rep = MissionFeasibility.Evaluate(m, TestData.Region, Glide);
            Assert.LessOrEqual(rep.ClimbNeededM, 0f, "les balises sont sous le décollage");
        }

        [Test]
        public void ALiftMissionNeedsMeasuredLiftNotJustAThermalPreset()   // v27 : gain = ascendance mesurée (vent > chute), pas le préréglage
        {
            var calm = new MissionDef { Id = "calm_lift", Kind = MissionKind.Altitude, Launch = "deco_cumulus", TargetM = 200f, Preset = "calm" };
            Assert.IsFalse(MissionFeasibility.Evaluate(calm, TestData.Region, Glide).FeasibleWithThermals, "calme : aucune ascendance");
            var ridge = new MissionDef { Id = "ridge_lift", Kind = MissionKind.Altitude, Launch = "deco_soaring", TargetM = 80f, Preset = "soaring" };
            Assert.IsTrue(MissionFeasibility.Evaluate(ridge, TestData.Region, Glide).FeasibleWithThermals, "crête : ascendance mesurée");
        }
    }
}
