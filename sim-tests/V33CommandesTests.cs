using NUnit.Framework;

// v33 (lot V33-COMMANDES) : dosage clavier (molette par paliers), regard au clavier, libellés manette des touches.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V33CommandesTests
    {
        [Test]
        public void DosageSnapsToTenPercentSteps()
        {
            Assert.AreEqual(60, KeyDosage.Snap(55));
            Assert.AreEqual(50, KeyDosage.Snap(54));
            Assert.AreEqual(20, KeyDosage.Snap(5), "borné en bas à 20 %");
            Assert.AreEqual(100, KeyDosage.Snap(130), "borné en haut à 100 %");
        }

        [Test]
        public void WheelNotchesMoveOneStepAndStayBounded()
        {
            Assert.AreEqual(70, KeyDosage.Step(60, 1), "un cran de molette vers le haut : +10 %");
            Assert.AreEqual(50, KeyDosage.Step(60, -1));
            Assert.AreEqual(100, KeyDosage.Step(100, 1), "pas au-delà de 100 %");
            Assert.AreEqual(20, KeyDosage.Step(20, -3), "pas en deçà de 20 %");
            Assert.AreEqual(0.6f, KeyDosage.ToCap(60), 1e-6f);
            Assert.AreEqual(1f, KeyDosage.ToCap(100), 1e-6f);
        }

        [Test]
        public void SymmetricBrakeHonoursItsCapAndKeepsDefaultWhenUnset()
        {
            var pg = FlightBench.Make(WingSpec.BiosS());
            var c = new FlightControls();
            var sym = new FlightInput { BrakesBothKey = true, SymBrakeCap = 0.3f };
            for (int i = 0; i < 120; i++) c.Apply(pg, 1f / 60f, false, sym);   // 2 s
            Assert.AreEqual(0.3f, pg.CmdBrakeLeft, 1e-4f, "S au plafond réglé à la molette (30 %)");
            Assert.AreEqual(0.3f, pg.CmdBrakeRight, 1e-4f);
            var key = new FlightInput { BrakeLeftKey = true };
            for (int i = 0; i < 120; i++) c.Apply(pg, 1f / 60f, false, key);
            // M1 (chantier voiles) : le plafond d'une touche seule est celui de la voile (0,9 × frein de décrochage), quel que soit le réglage de S.
            Assert.AreEqual(WingStall.SideKeyCap(pg.Spec), pg.CmdBrakeLeft, 1e-4f, "une touche seule garde le plafond de la voile quel que soit le réglage de S");
        }

        [Test]
        public void SpeedbarCapLimitsTheKeyboardAccelerator()
        {
            var pg = FlightBench.Make(WingSpec.BiosS());
            var c = new FlightControls();
            var bar = new FlightInput { SpeedbarKey = true, SpeedbarCap = 0.5f, MoveForward = 0f };
            for (int i = 0; i < 180; i++) c.Apply(pg, 1f / 60f, false, bar);   // 3 s
            Assert.AreEqual(0.5f, pg.CmdSpeedbar, 1e-4f, "accélérateur au plafond réglé (Alt + molette)");
            var def = new FlightInput { SpeedbarKey = true };
            var pg2 = FlightBench.Make(WingSpec.BiosS());
            var c2 = new FlightControls();
            for (int i = 0; i < 180; i++) c2.Apply(pg2, 1f / 60f, false, def);
            Assert.AreEqual(1f, pg2.CmdSpeedbar, 1e-4f, "sans réglage : 100 % comme avant v33");
        }

        [Test]
        public void KeyLookAxisHandlesDirectionsAndCancelling()
        {
            var none = LookKeys.Axis(false, false, false, false);
            Assert.AreEqual(0f, none.X); Assert.AreEqual(0f, none.Y);
            var up = LookKeys.Axis(true, false, false, false);
            Assert.AreEqual(1f, up.Y, 1e-6f); Assert.AreEqual(0f, up.X, 1e-6f);
            var diag = LookKeys.Axis(true, false, false, true);
            Assert.AreEqual(1f, diag.Length(), 1e-5f, "diagonale ramenée à une norme de 1");
            var cancel = LookKeys.Axis(true, true, false, false);
            Assert.AreEqual(0f, cancel.Y, 1e-6f, "haut et bas ensemble s'annulent");
        }

        [Test]
        public void PadLabelsForNewBindingsAreDistinct()
        {
            // Lettres réservées au clavier : chacune a un libellé manette propre (pas de deux touches sur la même combinaison).
            string[] letters = { "f", "g", "y", "o", "p", "k", "l", "c", "x", "r" };
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var l in letters)
            {
                string label = ControlLabels.PadLetter(l[0]);
                Assert.NotNull(label, "libellé manette de " + l);
                Assert.IsTrue(seen.Add(label), "libellé manette en double : " + label);
            }
            Assert.AreEqual("Select + RS", ControlLabels.PadLetter('f'), "F recentre (stick droit)");
            Assert.AreEqual("Select + Y", ControlLabels.PadLetter('y'), "Y : avance rapide");
            Assert.AreEqual("Select + Start", ControlLabels.PadLetter('o'), "O : photo");
        }

        [Test]
        public void KeyTokensShowPadOrKeyboardLabels()
        {
            string key(char c) => char.ToUpperInvariant(c).ToString();
            Assert.AreEqual("Y", ControlLabels.Resolve("{p:y}", false, "fr", key));
            Assert.AreEqual("Select + Y", ControlLabels.Resolve("{p:y}", true, "fr", key));
            Assert.AreEqual("Select + Start", ControlLabels.Resolve("{k:o}", true, "fr", key));
        }
    }
}
