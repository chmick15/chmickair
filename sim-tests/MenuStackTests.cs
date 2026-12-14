using System.Collections.Generic;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Pile des menus (retours client 2026-12-14) : jamais deux menus visibles, retour prévisible, pas de réouverture involontaire.
namespace ChMickair.Sim.Tests
{
    public class MenuStackTests
    {
        [Test]
        public void NeverTwoMenus_ExceptBulletinOrGlossaryOverPause()
        {
            var all = new[] { MenuKind.Pause, MenuKind.Map, MenuKind.Bulletin, MenuKind.Glossary, MenuKind.Window, MenuKind.FlightBilan, MenuKind.GroundMenu };
            foreach (var first in all)
                foreach (var second in all)
                {
                    var s = new MenuStack();
                    Assert.IsTrue(s.Open(first));
                    bool ok = s.Open(second);
                    bool expected = first == MenuKind.Pause && (second == MenuKind.Bulletin || second == MenuKind.Glossary);
                    Assert.AreEqual(expected, ok, first + " puis " + second);
                    Assert.AreEqual(expected ? second : first, s.Top);
                }
        }

        [Test]
        public void Escape_ReturnsToPreviousThenCloses_ThenOpensPauseOnNextPress()
        {
            var s = new MenuStack();
            Assert.AreEqual(EscapeResult.OpenedPause, s.Escape(1));
            s.Open(MenuKind.Bulletin);
            Assert.AreEqual(EscapeResult.ReturnedToPrevious, s.Escape(2));
            Assert.AreEqual(MenuKind.Pause, s.Top);
            Assert.AreEqual(EscapeResult.ClosedAll, s.Escape(3));
            Assert.AreEqual(0, s.Count);
            Assert.AreEqual(EscapeResult.OpenedPause, s.Escape(4), "appui suivant : la pause s'ouvre");
        }

        [Test]
        public void Escape_ThatClosedAPanel_NeverReopensPauseInTheSameFrame()
        {
            var s = new MenuStack();
            s.Open(MenuKind.Map);
            Assert.AreEqual(EscapeResult.ClosedAll, s.Escape(10));
            Assert.AreEqual(EscapeResult.Ignored, s.Escape(10), "même image : pas de réouverture");
            Assert.AreEqual(EscapeResult.OpenedPause, s.Escape(11));
        }

        [Test]
        public void Escape_WithPauseForbidden_DoesNothing()
        {
            var s = new MenuStack();
            Assert.AreEqual(EscapeResult.Ignored, s.Escape(1, false));
            Assert.AreEqual(0, s.Count);
        }

        [Test]
        public void PauseAndCursor_FollowOpenMenus_ExceptFlightBilan()
        {
            var s = new MenuStack();
            Assert.IsFalse(s.Paused);
            s.Open(MenuKind.FlightBilan);
            Assert.IsFalse(s.Paused, "le bilan ne met pas le jeu en pause");
            s.Clear();
            foreach (var k in new[] { MenuKind.Pause, MenuKind.Map, MenuKind.Window, MenuKind.GroundMenu })
            {
                s.Clear();
                s.Open(k);
                Assert.IsTrue(s.Paused, k.ToString());
            }
        }

        [Test]
        public void Sync_FollowsRealState_AndRefusesASecondMenu()
        {
            var s = new MenuStack();
            var refused = s.Sync(new List<(MenuKind, bool)> { (MenuKind.Window, true), (MenuKind.Map, false) });
            Assert.IsEmpty(refused);
            refused = s.Sync(new List<(MenuKind, bool)> { (MenuKind.Window, true), (MenuKind.Map, true) });
            CollectionAssert.AreEqual(new[] { MenuKind.Map }, refused, "la carte ne s'ouvre pas par-dessus une fenêtre");
            Assert.AreEqual(MenuKind.Window, s.Top);
            s.Sync(new List<(MenuKind, bool)> { (MenuKind.Window, false), (MenuKind.Map, false) });
            Assert.AreEqual(0, s.Count);
        }

        [Test]
        public void ClosingTheTopFromOutside_RevealsThePauseBelow()
        {
            var s = new MenuStack();
            s.Open(MenuKind.Pause);
            s.Open(MenuKind.Glossary);
            s.Remove(MenuKind.Glossary);
            Assert.AreEqual(MenuKind.Pause, s.Top);
        }
    }
}

namespace ChMickair.Sim.Tests
{
    public class MenuNavigationTests
    {
        [Test]
        public void Tabs_LoopBothWays()
        {
            Assert.AreEqual(1, ChMickair.Sim.Hud.MenuNavigation.NextTab(0, 1, 6));
            Assert.AreEqual(0, ChMickair.Sim.Hud.MenuNavigation.NextTab(5, 1, 6));
            Assert.AreEqual(5, ChMickair.Sim.Hud.MenuNavigation.NextTab(0, -1, 6));
        }

        [Test]
        public void List_StopsAtEnds_AndFirstUsefulSkipsDisabled()
        {
            Assert.AreEqual(0, ChMickair.Sim.Hud.MenuNavigation.Move(0, -1, 4));
            Assert.AreEqual(3, ChMickair.Sim.Hud.MenuNavigation.Move(3, 1, 4));
            Assert.AreEqual(-1, ChMickair.Sim.Hud.MenuNavigation.Move(0, 1, 0));
            Assert.AreEqual(1, ChMickair.Sim.Hud.MenuNavigation.FirstUseful(new[] { false, true, true }));
            Assert.AreEqual(-1, ChMickair.Sim.Hud.MenuNavigation.FirstUseful(new[] { false }));
            Assert.IsNull(ChMickair.Sim.Hud.MenuNavigation.ReasonOrNull(true, "x"));
            Assert.AreEqual("x", ChMickair.Sim.Hud.MenuNavigation.ReasonOrNull(false, "x"));
        }
    }
}
