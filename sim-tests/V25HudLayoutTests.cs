using System;
using System.Collections.Generic;
using NUnit.Framework;
using ChMickair.Sim.Hud;

// v25 : disposition du HUD sans chevauchement (zones réservées, calcul pur de HudLayout).
namespace ChMickair.Sim.Tests
{
    [Category("V25")]
    public class V25HudLayoutTests
    {
        [Test]
        public void Overlaps_DetectsRealOverlapOnly()
        {
            var a = new HudBox(0, 0, 100, 100);
            Assert.IsTrue(HudLayout.Overlaps(a, new HudBox(50, 50, 100, 100)));
            Assert.IsFalse(HudLayout.Overlaps(a, new HudBox(100, 0, 50, 50)), "contact de bord : pas un chevauchement");
            Assert.IsFalse(HudLayout.Overlaps(a, new HudBox(200, 200, 10, 10)));
            Assert.IsFalse(HudLayout.Overlaps(a, new HudBox(10, 10, 0, 50)), "élément vide ignoré");
        }

        [Test]
        public void FindOverlaps_ListsEveryPair()
        {
            var items = new List<(string, HudBox)>
            {
                ("Stats", new HudBox(18, 50, 340, 204)),
                ("Message", new HudBox(390, 116, 820, 72)),
                ("Guidage", new HudBox(380, 78, 840, 28)),
                ("Vario", new HudBox(1280, 20, 300, 236)),
            };
            Assert.AreEqual(0, HudLayout.FindOverlaps(items).Count, "disposition réservée : aucun recouvrement");
            items.Add(("Remise", new HudBox(100, 200, 200, 100)));
            var pairs = HudLayout.FindOverlaps(items);
            Assert.AreEqual(1, pairs.Count);
            Assert.AreEqual("Stats", pairs[0].A);
            Assert.AreEqual("Remise", pairs[0].B);
            Assert.AreEqual(0, HudLayout.FindOverlaps(new List<(string, HudBox)> { ("A", new HudBox(0, 0, 10, 10)), ("B", new HudBox(20, 0, 10, 10)) }).Count);
        }

        [Test]
        public void MessageWidth_FollowsFreeBand()
        {
            // À pied : le bloc de gauche finit à 372 px (titre) ; la mini-carte commence à 1372 px.
            float hike = HudLayout.MessageWidth(372f, 1372f, 18f);
            Assert.AreEqual(964f, hike, 0.01f);
            // En vol : rien à gauche ; le vario commence à 1280 px.
            float flight = HudLayout.MessageWidth(0f, 1280f, 24f);
            Assert.AreEqual(1232f, flight, 0.01f);
            // Zone étroite : jamais sous le minimum, pour que le texte reste lisible.
            Assert.AreEqual(300f, HudLayout.MessageWidth(600f, 800f, 40f));
        }

        [Test]
        public void TextHeight_IsBounded()
        {
            Assert.AreEqual(40f, HudLayout.TextHeight(20f, 40f, 160f));
            Assert.AreEqual(96f, HudLayout.TextHeight(96f, 40f, 160f));
            Assert.AreEqual(160f, HudLayout.TextHeight(400f, 40f, 160f));
        }

        [Test]
        public void WindDial_StaysAboveWrappedHelp()
        {
            // Aide à pied à 150 % sur trois lignes : bord haut à 110 px du bas ; le bloc du vent ne descend pas dessous.
            Assert.AreEqual(118f, HudLayout.WindDialBottom(70f, 110f, 8f), 0.01f);
            // Aide courte : le bloc reste à sa place (70 px).
            Assert.AreEqual(70f, HudLayout.WindDialBottom(70f, 40f, 8f), 0.01f);
        }

        [Test]
        public void Below_StacksWithGap()
        {
            Assert.AreEqual(130f, HudLayout.Below(26f, 80f, 24f), 0.01f);
        }
    }
}
