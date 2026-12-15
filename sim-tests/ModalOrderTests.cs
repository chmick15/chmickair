using System.Collections.Generic;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Règle des modales au sol (retours client 2026-12-14, « chevauchement des menus ») : jamais deux panneaux visibles ;
// ordre fenêtre extérieure > bilan de vol > menu « Au sol » ; la liste d'étapes « Voile à remettre » attend.
namespace ChMickair.Sim.Tests
{
    public class ModalOrderTests
    {
        [Test]
        public void NeverTwoModalsVisible_ForEveryCombination()
        {
            foreach (bool ext in new[] { false, true })
                foreach (bool bilan in new[] { false, true })
                    foreach (bool ground in new[] { false, true })
                    {
                        var shown = ModalOrder.Visible(ext, bilan, ground);
                        int asked = (ext ? 1 : 0) + (bilan ? 1 : 0) + (ground ? 1 : 0);
                        Assert.AreEqual(asked == 0, shown == Modal.None);
                        bool groundOk = ModalOrder.GroundMenuMayOpen(ext, bilan);
                        Assert.AreEqual(!ext && !bilan, groundOk);
                        // Le menu « Au sol » n'est visible que s'il est seul dans la file.
                        if (shown == Modal.GroundMenu) Assert.IsFalse(ext || bilan);
                    }
        }

        [Test]
        public void BilanComesBeforeGroundMenu_ThenGroundMenuAppearsOnDismiss()
        {
            Assert.AreEqual(Modal.FlightBilan, ModalOrder.Visible(false, true, true), "crash : le bilan d'abord");
            Assert.IsFalse(ModalOrder.GroundMenuMayOpen(false, true));
            Assert.AreEqual(Modal.GroundMenu, ModalOrder.Visible(false, false, true), "bilan fermé : le menu « Au sol »");
            Assert.AreEqual(Modal.External, ModalOrder.Visible(true, true, true), "résultat ou moniteur : avant tout");
        }

        [Test]
        public void StepsList_HiddenWhileAnyModalIsOpen()
        {
            Assert.IsTrue(ModalOrder.StepsListAllowed(false, false, false));
            Assert.IsFalse(ModalOrder.StepsListAllowed(false, true, false), "derrière le bilan");
            Assert.IsFalse(ModalOrder.StepsListAllowed(false, false, true), "derrière le menu « Au sol »");
            Assert.IsFalse(ModalOrder.StepsListAllowed(true, false, false));
        }

        [Test]
        public void GroundMenu_RecommendsFirstPossibleRow()
        {
            var items = new List<GroundItem>
            {
                new GroundItem(GroundAction.Rescue, true), new GroundItem(GroundAction.Relaunch, false), new GroundItem(GroundAction.Pack, false),
            };
            Assert.AreEqual(0, GroundMenu.Recommended(items), "secours posé : remballer d'abord");
            items = new List<GroundItem>
            {
                new GroundItem(GroundAction.Righting, false), new GroundItem(GroundAction.Relaunch, false), new GroundItem(GroundAction.Pack, true),
            };
            Assert.AreEqual(2, GroundMenu.Recommended(items));
            Assert.AreEqual(-1, GroundMenu.Recommended(new List<GroundItem> { new GroundItem(GroundAction.Pack, false) }));
        }
    }
}
