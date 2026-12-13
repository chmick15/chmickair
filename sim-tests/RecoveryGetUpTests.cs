using System;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// <summary>v27 : Haut (W) relève ou relance seulement après une intention claire (GetUpGate), pas en courant juste après le posé.</summary>
    [Parallelizable(ParallelScope.All)]
    public class RecoveryGetUpTests
    {
        const float Dt = 1f / 120f;

        /// <summary>Tient Haut `seconds` sur le sol (ou hors sol) ; vrai si l'action a été déclenchée pendant ce temps.</summary>
        static bool Holds(GetUpGate g, float seconds, bool onGround = true)
        {
            bool fired = false;
            for (int i = 0; i < (int)Math.Round(seconds / Dt); i++) fired |= g.Update(Dt, onGround, true);
            return fired;
        }

        /// <summary>Relâche Haut `seconds` sur le sol.</summary>
        static void Release(GetUpGate g, float seconds)
        {
            for (int i = 0; i < (int)Math.Round(seconds / Dt); i++) g.Update(Dt, true, false);
        }

        /// <summary>Nombre de déclenchements pendant `seconds` de Haut tenu sur le sol.</summary>
        static int CountFires(GetUpGate g, float seconds)
        {
            int n = 0;
            for (int i = 0; i < (int)Math.Round(seconds / Dt); i++) if (g.Update(Dt, true, true)) n++;
            return n;
        }

        [Test]
        public void HoldingUpFromTheLandingFiresOnlyAfterTheDelayAndTheHold()   // 1,5 s après le posé, puis Haut tenu 0,5 s
        {
            var g = new GetUpGate();
            Assert.IsFalse(Holds(g, GetUpGate.SettleS - 0.1f), "pendant le délai : rien");
            Assert.IsFalse(Holds(g, 0.4f), "délai passé, Haut tenu depuis moins de 0,5 s : rien");
            Assert.IsTrue(Holds(g, 0.5f), "Haut tenu 0,5 s après le délai : relève ou relance");
        }

        [Test]
        public void ARunningTapRightAfterTheLandingDoesNothing()   // courir juste après le posé (Haut tenu tout de suite) : pas de relance
        {
            var g = new GetUpGate();
            Assert.IsFalse(Holds(g, 1.0f), "Haut tenu à l'atterrissage : rien");
            Assert.IsFalse(Holds(g, 0.4f), "toujours dans le délai : rien");
        }

        [Test]
        public void ATapAfterTheDelayIsTooShort()   // une simple pression (moins de 0,5 s) ne déclenche rien
        {
            var g = new GetUpGate();
            Release(g, GetUpGate.SettleS + 0.2f);
            Assert.IsFalse(Holds(g, 0.3f), "pression brève : rien");
            Release(g, 0.1f);
            Assert.IsFalse(Holds(g, 0.3f), "nouvelle pression brève : rien");
        }

        [Test]
        public void OnePressFiresOnceUntilUpIsReleased()   // Haut gardé enfoncé : un seul déclenchement (une action refusée ne se répète pas)
        {
            var g = new GetUpGate();
            Assert.AreEqual(1, CountFires(g, 4f), "un déclenchement pendant 4 s de Haut tenu");
            Release(g, 0.1f);
            Assert.AreEqual(1, CountFires(g, 1f), "relâché puis tenu de nouveau : un déclenchement");
        }

        [Test]
        public void LeavingTheGroundRestartsTheDelay()   // en l'air ou hors sol, le délai recommence
        {
            var g = new GetUpGate();
            Assert.AreEqual(1, CountFires(g, 3f));
            g.Update(Dt, false, true);
            Assert.IsFalse(Holds(g, GetUpGate.SettleS - 0.1f, onGround: true), "après un passage hors sol : délai à refaire");
            Assert.IsFalse(Holds(g, 5f, onGround: false), "hors sol : jamais de déclenchement");
        }
    }
}
