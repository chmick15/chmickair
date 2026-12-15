using NUnit.Framework;

// Cheveux sous le casque (agent 3/3) : règle pure de PilotHeadCover.
namespace ChMickair.Sim.Tests
{
    [Category("PiloteFbx")]
    public class PilotHeadCoverTests
    {
        [TestCase(HeadCoverKind.Bowl)]
        [TestCase(HeadCoverKind.Open)]
        [TestCase(HeadCoverKind.Full)]
        [TestCase(HeadCoverKind.Cap)]
        [TestCase(HeadCoverKind.Beanie)]
        public void Hair_above_the_shell_is_pulled_under_it(HeadCoverKind kind)
        {
            var s = PilotHeadCover.Shell(kind);
            // Mèche qui sort 3 cm au-dessus du sommet de la coque, puis une autre en avant-haut.
            foreach (var p in new[] { (0f, s.Cy + s.Ry + 0.03f, s.Cz), (0.02f, s.Cy + s.Ry * 0.9f, s.Cz + s.Rz * 0.6f + 0.03f) })
            {
                float x = p.Item1, y = p.Item2, z = p.Item3;
                Assert.That(s.Tuck(ref x, ref y, ref z, PilotHeadCover.Shrink), Is.True, kind + " : le sommet dépassait");
                float q = s.Locate(x, y, z, out _, out _);
                Assert.That(q, Is.EqualTo(PilotHeadCover.Shrink).Within(1e-3f), kind + " : ramené à la marge sous la coque");
            }
        }

        [TestCase(HeadCoverKind.Bowl)]
        [TestCase(HeadCoverKind.Cap)]
        [TestCase(HeadCoverKind.Beanie)]
        public void Hair_below_the_rim_at_the_back_stays_where_it_is(HeadCoverKind kind)
        {
            var s = PilotHeadCover.Shell(kind);
            // Queue de cheval : derrière et bien sous le bord de la coque, 6 cm hors de l'ellipsoïde.
            float x = 0f, y = s.Cy - s.Ry * 0.75f, z = s.Cz - s.Rz * 0.7f - 0.06f;
            float y0 = y, z0 = z;
            Assert.That(s.Tuck(ref x, ref y, ref z, PilotHeadCover.Shrink), Is.False);
            Assert.That(y, Is.EqualTo(y0)); Assert.That(z, Is.EqualTo(z0));
        }

        [Test]
        public void Hair_already_inside_is_untouched()
        {
            var s = PilotHeadCover.Shell(HeadCoverKind.Bowl);
            float x = 0.01f, y = s.Cy + s.Ry * 0.5f, z = s.Cz;
            Assert.That(s.Tuck(ref x, ref y, ref z, PilotHeadCover.Shrink), Is.False);
        }

        [Test]
        public void Cover_kind_follows_the_helmet_then_the_headwear()
        {
            Assert.That(PilotHeadCover.Of(true, true, false, ClothingStyle.HeadCap), Is.EqualTo(HeadCoverKind.Full), "le casque l'emporte sur la casquette");
            Assert.That(PilotHeadCover.Of(true, false, true, ClothingStyle.HeadNone), Is.EqualTo(HeadCoverKind.Open));
            Assert.That(PilotHeadCover.Of(true, false, false, ClothingStyle.HeadNone), Is.EqualTo(HeadCoverKind.Bowl));
            Assert.That(PilotHeadCover.Of(false, false, false, ClothingStyle.HeadPompon), Is.EqualTo(HeadCoverKind.Beanie));
            Assert.That(PilotHeadCover.Of(false, false, false, ClothingStyle.HeadCap), Is.EqualTo(HeadCoverKind.Cap));
            Assert.That(PilotHeadCover.Of(false, false, false, ClothingStyle.HeadNone), Is.EqualTo(HeadCoverKind.None));
        }

        [Test]
        public void Rim_is_interpolated_between_the_table_points()
        {
            var s = PilotHeadCover.Shell(HeadCoverKind.Bowl);
            Assert.That(s.Rim(0f), Is.EqualTo(8f).Within(1e-3f));
            Assert.That(s.Rim(180f), Is.EqualTo(-30f).Within(1e-3f));
            Assert.That(s.Rim(67.5f), Is.EqualTo((2.4f - 11f) / 2f).Within(1e-3f));
        }
    }
}
