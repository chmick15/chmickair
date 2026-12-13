using NUnit.Framework;

// v29 : finesse au GPS lisible seulement quand elle a un sens (vitesse sol suffisante, dénivelé suffisant, valeur plausible).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V29GpsTests
    {
        [Test]
        public void CurrentGlideIsDashAtAStandstill()   // au sol, vitesse quasi nulle : pas de finesse
        {
            Assert.That(Waypoint.CurrentGlide(0.5f, -1f), Is.NaN);
            Assert.That(Waypoint.CurrentGlide(2.9f, -0.8f), Is.NaN, "sous 3 m/s, « — »");
        }

        [Test]
        public void CurrentGlideIsInfiniteWhenClimbingOrFlat()   // en ascendance ou à plat : planer sans fin, « — » affiché
        {
            Assert.That(Waypoint.CurrentGlide(10f, 0f), Is.EqualTo(float.PositiveInfinity));
            Assert.That(Waypoint.CurrentGlide(10f, 1.2f), Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void CurrentGlideIsTheRatioInASaneRange()
        {
            Assert.AreEqual(10f, Waypoint.CurrentGlide(10f, -1f), 1e-4f);
            Assert.That(Waypoint.CurrentGlide(20f, -0.1f), Is.NaN, "200 : au-delà de 30, illisible");
        }

        [Test]
        public void RequiredGlideIsDashWhenLessThanTenMetresToLose()   // le cas de la capture : 2631 avec quelques mètres
        {
            Assert.That(Waypoint.RequiredGlideShown(26317f, 0.5f), Is.NaN);
            Assert.That(Waypoint.RequiredGlideShown(300f, 9.9f), Is.NaN);
            Assert.AreEqual(10f, Waypoint.RequiredGlideShown(300f, 30f), 1e-4f);
        }

        [Test]
        public void RequiredGlideIsDashWhenAbsurd()
        {
            Assert.That(Waypoint.RequiredGlideShown(5000f, 20f), Is.NaN, "250 : au-delà de 30");
        }

        [Test]
        public void ReachableStillComparesTheTwoReadableGlides()
        {
            Assert.IsTrue(Waypoint.Reachable(Waypoint.RequiredGlideShown(300f, 30f), Waypoint.CurrentGlide(10f, -0.5f)));
            Assert.IsFalse(Waypoint.Reachable(Waypoint.RequiredGlideShown(300f, 30f), Waypoint.CurrentGlide(4f, -0.5f)));
        }
    }
}
