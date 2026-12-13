using ChMickair.Sim.Hud;
using NUnit.Framework;

// Grille de mise en page (lot V33, espacement 8/16/32) : arrondi au pas de 8, tailles centrées, échelle des espacements.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class UiGridTests
    {
        [Test]
        public void Arrondi_au_multiple_de_8()
        {
            Assert.AreEqual(8f, UiGrid.Snap(9f), 1e-6f);
            Assert.AreEqual(16f, UiGrid.Snap(12f), 1e-6f);
            Assert.AreEqual(-8f, UiGrid.Snap(-4f + -3.5f), 1e-6f);
            Assert.AreEqual(0f, UiGrid.Snap(3f), 1e-6f);
        }

        [Test]
        public void Taille_centree_multiple_de_16()
        {
            Assert.AreEqual(368f, UiGrid.SnapSize(362f, true), 1e-6f);
            Assert.AreEqual(360f, UiGrid.SnapSize(356f, false), 1e-6f);
            Assert.AreEqual(2f, UiGrid.SnapSize(2f, false), 1e-6f);   // filet de 2 px : épaisseur conservée
            Assert.AreEqual(0f, UiGrid.SnapSize(0f, true), 1e-6f);
        }

        [Test]
        public void Bords_centres_restent_sur_la_grille()
        {
            // Canevas 1600 × 896 : centre à 800 et 448 ; un élément centré de largeur multiple de 16 a ses bords sur 8.
            float w = UiGrid.SnapSize(720f, true);
            Assert.IsTrue(UiGrid.OnGrid(800f - w / 2f));
            Assert.IsTrue(UiGrid.OnGrid(448f - UiGrid.SnapSize(620f, true) / 2f));
            Assert.IsTrue(UiGrid.OnGrid(896f));
        }

        [Test]
        public void Segment_pose_sur_la_grille()
        {
            UiGrid.SnapSpan(-398.1f, 720f, out float s, out float len);   // bords -398 et 322 : arrondis à -400 et 320
            Assert.AreEqual(-400f, s, 1e-6f);
            Assert.AreEqual(720f, len, 1e-6f);
            UiGrid.SnapSpan(9.3f, 2f, out s, out len);                     // filet : épaisseur conservée
            Assert.AreEqual(8f, s, 1e-6f);
            Assert.AreEqual(2f, len, 1e-6f);
        }

        [Test]
        public void Echelle_des_espacements()
        {
            Assert.IsTrue(UiGrid.IsScaleGap(8f));
            Assert.IsTrue(UiGrid.IsScaleGap(16f));
            Assert.IsTrue(UiGrid.IsScaleGap(32f));
            Assert.IsFalse(UiGrid.IsScaleGap(12f));
            Assert.IsFalse(UiGrid.IsScaleGap(24f));
        }

        [Test]
        public void Padding_suit_la_taille_du_texte()
        {
            Assert.AreEqual(8f, UiGrid.PadForTextSize(18f), 1e-6f);
            Assert.AreEqual(8f, UiGrid.PadForTextSize(14f), 1e-6f);
            Assert.AreEqual(16f, UiGrid.PadForTextSize(21f), 1e-6f);
            Assert.AreEqual(32f, UiGrid.PadForTextSize(34f), 1e-6f);
        }
    }
}
