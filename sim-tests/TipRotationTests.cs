using System;
using System.Collections.Generic;
using ChMickair.Sim;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class TipRotationTests
    {
        [Test]
        public void Never_repeats_within_memory_over_many_games()
        {
            var rng = new Random(7);
            var hist = new List<int>();
            int count = 12, keep = TipRotation.Memory(count);
            var shown = new List<int>();
            for (int i = 0; i < 500; i++)
            {
                int t = TipRotation.Pick(count, hist, n => rng.Next(n));
                Assert.That(t, Is.InRange(1, count));
                for (int k = Math.Max(0, shown.Count - keep); k < shown.Count; k++) Assert.AreNotEqual(shown[k], t);
                shown.Add(t);
                hist = TipRotation.Push(count, hist, t);
            }
        }

        [Test]
        public void Every_tip_gets_shown_and_history_round_trips()
        {
            var rng = new Random(3);
            var hist = new List<int>(); var seen = new HashSet<int>();
            for (int i = 0; i < 200; i++) { int t = TipRotation.Pick(12, hist, n => rng.Next(n)); seen.Add(t); hist = TipRotation.Push(12, hist, t); }
            Assert.AreEqual(12, seen.Count);
            Assert.AreEqual(hist, TipRotation.Parse(TipRotation.Serialize(hist)));
            CollectionAssert.IsEmpty(TipRotation.Parse("x,,-2"));
            Assert.AreEqual(1, TipRotation.Pick(1, new List<int> { 1 }, n => 0));
        }
    }
}
