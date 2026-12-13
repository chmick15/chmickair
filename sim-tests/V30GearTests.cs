using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// v30 : niveaux de l'équipement. Sellettes (traînée, bascule et roulis, protection à l'impact), niveau de la voile
// face au brevet du pilote, niveaux des articles. La sellette de référence (harness_std) ne change pas le vol :
// les calibrages des voiles (WingModelBenchTests, Gamme25) restent valables avec elle.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    [Category("V30Gear")]
    public class V30GearTests
    {
        static string Signed(float v, int d) => (v >= 0 ? "+" : "−") + Math.Abs(v).ToString("F" + d, System.Globalization.CultureInfo.InvariantCulture);

        // --- Sellettes : effets et référence --------------------------------------------------------------------

        [Test]
        public void Harness_Reference_IsNeutral()
        {
            var r = HarnessSpec.ForModel("harness_std");
            Assert.That(r.Equals(HarnessSpec.Reference), Is.True, "la standard de départ est la référence");
            Assert.That(r.DragFactor, Is.EqualTo(1f));
            Assert.That(r.ShiftGain, Is.EqualTo(1f));
            Assert.That(r.RollDamping, Is.EqualTo(0f));
            Assert.That(r.ImpactFactor, Is.EqualTo(1f));
            Assert.That(r.GlideGain(9f), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(HarnessSpec.ForModel("clé inconnue").Equals(HarnessSpec.Reference), Is.True, "clé inconnue : référence");
            Assert.That(HarnessSpec.ForModel(null).Equals(HarnessSpec.Reference), Is.True, "sans modèle : référence");
            Assert.That(HarnessEffectsOf("harness_std"), Is.Empty, "la référence n'affiche aucun effet");
        }

        [Test]
        public void Harness_Cocoon_KeepsItsV29Drag()
        {
            Assert.That(HarnessSpec.ForModel("harness_cocoon").DragFactor, Is.EqualTo(ShopCatalog.CocoonDragFactor).Within(1e-6f),
                        "le cocon garde sa traînée d'avant (0,93)");
        }

        [Test]
        public void Harness_Ladder_OrderedByLevel()
        {
            var std = HarnessSpec.ForModel("harness_std");
            var light = HarnessSpec.ForModel("harness_light");
            var cocoon = HarnessSpec.ForModel("harness_cocoon");
            var race = HarnessSpec.ForModel("harness_race");
            var airbag = HarnessSpec.ForModel("harness_airbag");
            // Traînée : compétition < cocon < standard ; l'airbag (coque dorsale) est plus traînante.
            Assert.That(race.DragFactor, Is.LessThan(cocoon.DragFactor));
            Assert.That(cocoon.DragFactor, Is.LessThan(std.DragFactor));
            Assert.That(airbag.DragFactor, Is.GreaterThan(std.DragFactor));
            // Protection à l'impact : airbag > cocon > standard > léger > compétition.
            Assert.That(airbag.ImpactFactor, Is.GreaterThan(cocoon.ImpactFactor));
            Assert.That(cocoon.ImpactFactor, Is.GreaterThan(std.ImpactFactor));
            Assert.That(light.ImpactFactor, Is.LessThan(std.ImpactFactor));
            Assert.That(race.ImpactFactor, Is.LessThan(light.ImpactFactor));
            // Sensibilité à la bascule : la compétition la plus vive, le cocon le plus calme.
            Assert.That(race.ShiftGain, Is.GreaterThan(light.ShiftGain));
            Assert.That(cocoon.ShiftGain, Is.LessThan(std.ShiftGain));
            // Roulis : le cocon et l'airbag amortissent, pas la compétition.
            Assert.That(cocoon.RollDamping, Is.GreaterThan(0f));
            Assert.That(airbag.RollDamping, Is.GreaterThan(0f));
            Assert.That(race.RollDamping, Is.EqualTo(0f));
        }

        [Test]
        public void Harness_ImpactLimit_ScalesTheCrashThreshold()
        {
            var airbag = HarnessSpec.ForModel("harness_airbag");
            Assert.That(airbag.ImpactLimit(Paraglider.ViolentVz), Is.EqualTo(Paraglider.ViolentVz * airbag.ImpactFactor).Within(1e-5f));
            Assert.That(airbag.ImpactLimit(Paraglider.ViolentVz), Is.GreaterThan(Paraglider.ViolentVz));
            var race = HarnessSpec.ForModel("harness_race");
            Assert.That(race.ImpactLimit(Paraglider.ViolentVz), Is.LessThan(Paraglider.ViolentVz), "la compétition crashe plus tôt");
        }

        [Test]
        public void Harness_Weight_CountsInTheFlightMass()
        {
            // Le poids de la sellette compte dans la masse portée (marche : fatigue) et dans la masse en vol.
            var inv = new Inventory { Coins = 500 };
            float before = GearLoadout.FlightMass(inv);
            inv.Buy("harness_race_gris");
            inv.Equip("harness_race_gris");
            float after = GearLoadout.FlightMass(inv);
            Assert.That(after - before, Is.EqualTo(1.9f - 3.5f).Within(1e-4f), "sellette compétition : 1,9 kg au lieu de 3,5 kg");
        }

        [Test]
        public void Harness_SimulatedWing_KeepsTheWingAndTheHarnessOnTheBody()
        {
            // La sellette agit sur la traînée du corps (PilotCdA), pas sur la voile : Cd0 de la voile inchangé.
            var inv = new Inventory { Coins = 500 };
            float cd0 = ShopCatalog.SimulatedWing(inv).Cd0;
            inv.Buy("harness_race_gris");
            inv.Equip("harness_race_gris");
            Assert.That(ShopCatalog.SimulatedWing(inv).Cd0, Is.EqualTo(cd0).Within(1e-7f));
            Assert.That(ShopCatalog.HarnessOf(inv).Equals(HarnessSpec.ForModel("harness_race")), Is.True);
        }

        [Test]
        public void Harness_RaceModel_IsInTheCatalogAsExpert()
        {
            var m = ClothingRange.Find("harness_race");
            Assert.That(m, Is.Not.Null);
            Assert.That(m.Slot, Is.EqualTo(ShopSlot.Harness));
            Assert.That(m.Price, Is.EqualTo(100));
            Assert.That(m.WeightKg, Is.EqualTo(1.9f).Within(1e-6f));
            Assert.That(m.Style, Is.EqualTo(ClothingStyle.HarnessRace));
            Assert.That(GearLevels.ClothingLevel("harness_race"), Is.EqualTo(GearLevel.Expert));
        }

        // --- Finesse : prédiction de la traînée de profil -------------------------------------------------------

        [Test]
        [TestCaseSource(nameof(FinesseCases))]
        public void Harness_GlideGain_MatchesTheSimulation(string wingKey, string harnessKey)
        {
            var h = HarnessSpec.ForModel(harnessKey);
            var spec = WingRange.SpecOf(wingKey, "M");
            var basis = SteadyWith(spec, HarnessSpec.Reference);
            var with = SteadyWith(spec, h);
            float measured = with.Glide - basis.Glide;
            float predicted = h.GlideGain(basis.Glide);
            TestContext.WriteLine($"{wingKey} {harnessKey} : finesse {basis.Glide:F2} → {with.Glide:F2} (mesuré {measured:+0.00;-0.00}, prédit {predicted:+0.00;-0.00})");
            Assert.That(measured, Is.EqualTo(predicted).Within(0.06f), wingKey + " " + harnessKey);
        }

        /// <summary>Vol stabilisé sans commande (air calme, 1 000 m, PTV 85 kg) avec une sellette donnée.</summary>
        static FlightBench.SteadyResult SteadyWith(WingSpec spec, HarnessSpec h)
        {
            var pg = FlightBench.Make(spec);
            pg.Harness = h;
            int settle = (int)(40f / FlightBench.Dt);
            for (int i = 0; i < settle; i++) pg.Step(FlightBench.Dt);
            return FlightBench.Measure(pg, 15f);
        }

        static IEnumerable<object[]> FinesseCases()
        {
            yield return new object[] { "niko_bio", "harness_cocoon" };
            yield return new object[] { "piej_cross", "harness_cocoon" };
            yield return new object[] { "niko_bio", "harness_race" };
            yield return new object[] { "piej_cross", "harness_race" };
        }

        // --- Roulis : amortissement et bascule -------------------------------------------------------------------

        [Test]
        public void Harness_RollDamping_CalmsTheRollAfterAShift()
        {
            float ref6 = RollRingAfterShift(HarnessSpec.Reference, out float refPeak);
            float damp6 = RollRingAfterShift(new HarnessSpec(1f, 1f, 0.15f, 1f), out float dampPeak);
            TestContext.WriteLine($"roulis après bascule : référence pic {refPeak:F1}°, reste à 6 s {ref6:F2}° ; amorti pic {dampPeak:F1}°, reste {damp6:F2}°");
            Assert.That(damp6 / dampPeak, Is.LessThan(ref6 / refPeak * 0.95f), "le roulis amorti retombe plus vite");
        }

        [Test]
        public void Harness_ShiftGain_ScalesTheWeightShift()
        {
            var pg = FlightBench.Make(WingRange.SpecOf("niko_bio", "M"));
            pg.Harness = HarnessSpec.ForModel("harness_race");
            Assert.That(pg.ShiftM, Is.EqualTo(Paraglider.WeightShiftM * 1.15f).Within(1e-6f));
            pg.Harness = HarnessSpec.Reference;
            Assert.That(pg.ShiftM, Is.EqualTo(Paraglider.WeightShiftM).Within(1e-6f));
        }

        /// <summary>Pic de roulis pendant une bascule de 3 s, puis roulis résiduel 6 s après la fin de la bascule (valeur absolue, °).</summary>
        static float RollRingAfterShift(HarnessSpec h, out float peak)
        {
            var spec = WingRange.SpecOf("niko_bio", "M");
            var pg = FlightBench.Make(spec);
            pg.Harness = h;
            float dt = FlightBench.Dt;
            for (int i = 0; i < (int)(30f / dt); i++) pg.Step(dt);
            peak = 0f;
            pg.WeightShift = 1f;
            for (int i = 0; i < (int)(3f / dt); i++)
            {
                pg.Step(dt);
                peak = Math.Max(peak, Math.Abs(pg.BankDeg));
            }
            pg.WeightShift = 0f;
            for (int i = 0; i < (int)(6f / dt); i++) pg.Step(dt);
            float ring = 0f;
            for (int i = 0; i < (int)(2f / dt); i++)
            {
                pg.Step(dt);
                ring = Math.Max(ring, Math.Abs(pg.BankDeg));
            }
            return ring;
        }

        // --- Niveaux de la voile et du pilote -----------------------------------------------------------------

        [Test]
        public void Wing_EveryModelHasALevel_ExpertIsTier3()
        {
            foreach (var m in WingRange.Models)
            {
                var lvl = GearLevels.WingLevel(m.Key);
                Assert.That(lvl == GearLevel.Expert, Is.EqualTo(m.Tier == 3), m.Key + " : expert ⇔ niveau 3 de la gamme");
            }
            Assert.That(GearLevels.WingLevel("niko_bio"), Is.EqualTo(GearLevel.Basic), "la voile de départ ne demande rien");
            Assert.That(GearLevels.WingLevel("niko_prado"), Is.EqualTo(GearLevel.Intermediate));
            Assert.That(GearLevels.WingLevel("piej_cross"), Is.EqualTo(GearLevel.Advanced));
        }

        [Test]
        public void Pilot_LevelFollowsTheBrevets()
        {
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags);
            Assert.That(GearLevels.PilotLevel(p), Is.EqualTo(GearLevel.Basic), "sans brevet");
            p.GrantLicence("decollage");
            Assert.That(GearLevels.PilotLevel(p), Is.EqualTo(GearLevel.Intermediate), "brevet initial");
            p.GrantLicence("cross");
            Assert.That(GearLevels.PilotLevel(p), Is.EqualTo(GearLevel.Advanced), "brevet de pilote");
            p.GrantLicence("siv");
            Assert.That(GearLevels.PilotLevel(p), Is.EqualTo(GearLevel.Expert), "formation SIV");
        }

        [Test]
        public void Wing_WarningOnlyWhenAboveThePilot()
        {
            Func<string, string> tr = k => k == "WING_LEVEL_WARN" ? "%s | %s" : k;
            Assert.That(GearLevels.WingWarning("niko_bio", GearLevel.Basic, tr), Is.Null, "la voile de départ ne prévient pas");
            Assert.That(GearLevels.WingWarning("niko_prado", GearLevel.Basic, tr), Is.Not.Null, "Prado sans brevet : avertissement");
            Assert.That(GearLevels.WingWarning("niko_prado", GearLevel.Intermediate, tr), Is.Null, "Prado avec le brevet initial : rien");
            var w = GearLevels.WingWarning("chmick_acro", GearLevel.Advanced, tr);
            Assert.That(w, Is.EqualTo("PILOT_NEED_3 | PILOT_LEVEL_2"), "Acro au brevet de pilote : il faut la formation SIV");
            Assert.That(GearLevels.WingWarning("chmick_acro", GearLevel.Expert, tr), Is.Null);
        }

        [Test]
        public void Articles_EveryOneHasALevelAndNoHiddenEffect()
        {
            foreach (var a in ShopCatalog.All)
            {
                var lvl = GearLevels.LevelOf(a);
                Assert.That((int)lvl, Is.InRange(0, 3), a.Id);
            }
            Assert.That(GearLevels.LevelOf(ShopCatalog.Get("acc_gps")), Is.EqualTo(GearLevel.Advanced));
            Assert.That(GearLevels.LevelOf(ShopCatalog.Get("acc_vario")), Is.EqualTo(GearLevel.Intermediate));
            Assert.That(GearLevels.LevelOf(ShopCatalog.Get("acc_anemo")), Is.EqualTo(GearLevel.Basic));
        }

        [Test]
        public void HarnessEffects_ReadInClear()
        {
            Func<string, string> tr = k => k == "GEAR_FX_DRAG" ? "traînée %s %" : k == "GEAR_FX_FINESSE" ? "finesse %s"
                : k == "GEAR_FX_SHIFT" ? "bascule %s %" : k == "GEAR_FX_ROLL" ? "roulis %s /s" : "protection %s %";
            var lines = GearLevels.HarnessEffects(HarnessSpec.ForModel("harness_cocoon"), tr, Signed);
            TestContext.WriteLine(string.Join(" · ", lines));
            Assert.That(lines.Count, Is.EqualTo(5));
            Assert.That(lines[0], Is.EqualTo("traînée −7 %"));
            Assert.That(lines[4], Is.EqualTo("protection +5 %"));
            var race = GearLevels.HarnessEffects(HarnessSpec.ForModel("harness_race"), tr, Signed);
            Assert.That(race, Has.Some.EqualTo("protection −10 %"));
        }

        static List<string> HarnessEffectsOf(string key)
            => GearLevels.HarnessEffects(HarnessSpec.ForModel(key), k => k, Signed);
    }
}
