using System.Collections.Generic;
using NUnit.Framework;

// v25 : filtres et sélection de la carte (touche M) : un bit par ligne de la légende, « Other » toujours affiché,
// tri par distance des éléments affichés, défilement en boucle au clavier et à la manette.
namespace ChMickair.Sim.Tests
{
    [Category("V25")]
    public class V25MapFilterTests
    {
        static IList<MapPick> Picks(params MapPick[] p) => p;

        [Test]
        public void LegendHasTwelveRowsAndOneBitEach()
        {
            Assert.AreEqual(12, MapFilter.Legend.Length);
            Assert.AreEqual(12, CountBits(MapFilter.AllMask));
            foreach (var c in MapFilter.Legend) Assert.IsTrue(MapFilter.Has(MapFilter.AllMask, c), c.ToString());
        }

        static int CountBits(int m)
        {
            int n = 0;
            for (; m != 0; m &= m - 1) n++;
            return n;
        }

        [Test]
        public void OtherIsAlwaysShownAndNeverSelectable()
        {
            Assert.IsTrue(MapFilter.Shown(0, MapCategory.Other));
            Assert.IsFalse(MapFilter.Selectable(MapCategory.Other));
            Assert.IsFalse(MapFilter.Selectable(MapCategory.Player), "Toi n'est pas un élément de liste");
            Assert.IsTrue(MapFilter.Selectable(MapCategory.Takeoff));
        }

        [Test]
        public void ToggleAndSetRoundTrip()
        {
            int m = MapFilter.AllMask;
            m = MapFilter.Toggle(m, MapCategory.Stop);
            Assert.IsFalse(MapFilter.Shown(m, MapCategory.Stop));
            Assert.IsTrue(MapFilter.Shown(m, MapCategory.Takeoff));
            m = MapFilter.Toggle(m, MapCategory.Stop);
            Assert.AreEqual(MapFilter.AllMask, m);
            m = MapFilter.Set(m, MapCategory.House, false);
            m = MapFilter.Set(m, MapCategory.House, false);   // idempotent
            Assert.IsFalse(MapFilter.Has(m, MapCategory.House));
            Assert.AreEqual(MapFilter.AllMask, MapFilter.Set(m, MapCategory.House, true));
        }

        [Test]
        public void NoneHidesEveryLegendCategoryButNotOther()
        {
            Assert.IsFalse(MapFilter.Shown(0, MapCategory.Waypoint));
            Assert.IsFalse(MapFilter.Shown(0, MapCategory.Player));
            Assert.IsTrue(MapFilter.Shown(0, MapCategory.Other));
        }

        [Test]
        public void CleanDropsUnknownBits()
        {
            Assert.AreEqual(MapFilter.AllMask, MapFilter.Clean(-1));
            Assert.AreEqual(0, MapFilter.Clean(1 << 20));
            Assert.AreEqual(MapFilter.Bit(MapCategory.Takeoff), MapFilter.Clean(MapFilter.Bit(MapCategory.Takeoff) | (1 << 25)));
        }

        [Test]
        public void PoiTypesMapToTheirCategory()
        {
            Assert.AreEqual(MapCategory.Takeoff, MapFilter.OfPoi("takeoff"));
            Assert.AreEqual(MapCategory.Landing, MapFilter.OfPoi("landing"));
            Assert.AreEqual(MapCategory.Summit, MapFilter.OfPoi("summit"));
            Assert.AreEqual(MapCategory.Village, MapFilter.OfPoi("village"));
            Assert.AreEqual(MapCategory.Other, MapFilter.OfPoi("inconnu"));
            Assert.AreEqual(MapCategory.Other, MapFilter.OfPoi(null));
        }

        [Test]
        public void OrderSortsVisibleItemsByDistance()
        {
            var p = Picks(
                new MapPick("far", MapCategory.Takeoff, 300f, 0f),
                new MapPick("near", MapCategory.Landing, 10f, 0f),
                new MapPick("mid", MapCategory.Summit, 0f, 100f));
            var o = MapFilter.Order(p, MapFilter.AllMask, 0f, 0f);
            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, o);
        }

        [Test]
        public void OrderDropsHiddenCategoriesAndNonSelectable()
        {
            var p = Picks(
                new MapPick("deco", MapCategory.Takeoff, 50f, 0f),
                new MapPick("atterro", MapCategory.Landing, 20f, 0f),
                new MapPick("toi", MapCategory.Player, 0f, 0f),
                new MapPick("objet", MapCategory.Other, 1f, 0f));
            int mask = MapFilter.Set(MapFilter.AllMask, MapCategory.Landing, false);
            var o = MapFilter.Order(p, mask, 0f, 0f);
            CollectionAssert.AreEqual(new[] { 0 }, o, "seul le décollage est affiché et sélectionnable");
            Assert.AreEqual(0, MapFilter.Order(p, 0, 0f, 0f).Count, "filtre vide : rien à parcourir");
        }

        [Test]
        public void OrderKeepsListOrderForEqualDistances()
        {
            var p = Picks(
                new MapPick("a", MapCategory.Village, 0f, 40f),
                new MapPick("b", MapCategory.Village, 40f, 0f),
                new MapPick("c", MapCategory.Village, -40f, 0f));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, MapFilter.Order(p, MapFilter.AllMask, 0f, 0f));
        }

        [Test]
        public void StepWrapsInBothDirections()
        {
            Assert.AreEqual(1, MapFilter.Step(0, 3, 1));
            Assert.AreEqual(0, MapFilter.Step(2, 3, 1), "avance : retour au premier");
            Assert.AreEqual(2, MapFilter.Step(0, 3, -1), "recule : va au dernier");
        }

        [Test]
        public void StepWithNothingChosenStartsAtAnEnd()
        {
            Assert.AreEqual(0, MapFilter.Step(-1, 3, 1));
            Assert.AreEqual(2, MapFilter.Step(-1, 3, -1));
            Assert.AreEqual(-1, MapFilter.Step(0, 0, 1), "liste vide");
            Assert.AreEqual(-1, MapFilter.Step(-1, 0, -1), "liste vide, en reculant");
        }

        [Test]
        public void StepWithOneItemStaysOnIt()
        {
            Assert.AreEqual(0, MapFilter.Step(0, 1, 1));
            Assert.AreEqual(0, MapFilter.Step(0, 1, -1));
        }
    }
}
