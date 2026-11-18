using ChMickair.Sim.Hud;
using NUnit.Framework;

// Règles d'accessibilité (v20) : taille du texte, palettes daltonien, réduction des effets, alerte de chute.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class AccessRulesTests
    {
        [Test]
        public void Taille_du_texte_100_125_150()
        {
            Assert.AreEqual(1f, AccessRules.TextScale(0), 1e-6f);
            Assert.AreEqual(1.25f, AccessRules.TextScale(1), 1e-6f);
            Assert.AreEqual(1.5f, AccessRules.TextScale(2), 1e-6f);
        }

        [Test]
        public void Index_hors_plage_est_borne()
        {
            Assert.AreEqual(1f, AccessRules.TextScale(-3), 1e-6f);
            Assert.AreEqual(1.5f, AccessRules.TextScale(9), 1e-6f);
        }

        [Test]
        public void Corps_jamais_sous_16_px_avant_le_facteur()
        {
            Assert.AreEqual(16f, AccessRules.FontSize(12f, 1f), 1e-6f);     // indication trop petite : relevée
            Assert.AreEqual(16f * 1.5f, AccessRules.FontSize(9f, 1.5f), 1e-4f);
            Assert.AreEqual(30f * 1.25f, AccessRules.FontSize(30f, 1.25f), 1e-4f);   // titre : pas réduit
        }

        [Test]
        public void Palette_standard_vert_ambre_rouge()
        {
            AccessRules.StatusColor(AccessRules.Status.Good, false, out var r, out var g, out var b);
            Assert.Greater(g, r);
            Assert.Greater(g, b * 0.5f);
            AccessRules.StatusColor(AccessRules.Status.Bad, false, out r, out g, out b);
            Assert.Greater(r, g);
        }

        [Test]
        public void Palette_daltonien_bleu_et_orange_sans_vert()
        {
            AccessRules.StatusColor(AccessRules.Status.Good, true, out var r, out var g, out var b);
            Assert.Greater(b, r, "le bon posé est bleu");
            AccessRules.StatusColor(AccessRules.Status.Bad, true, out r, out g, out b);
            Assert.Greater(r, b, "le hors limites est orange");
            Assert.Greater(r, 0.9f);
            Assert.Less(g, 0.6f);
            // Trois états distincts.
            AccessRules.StatusColor(AccessRules.Status.Near, true, out r, out g, out b);
            Assert.AreNotEqual(0f, r);
            Assert.Greater(g, 0.7f);
        }

        [Test]
        public void Reduire_les_effets_coupe_le_fish_eye()
        {
            Assert.AreEqual(0f, AccessRules.Fisheye(0.5f, true), 1e-6f);
            Assert.AreEqual(0.5f, AccessRules.Fisheye(0.5f, false), 1e-6f);
            Assert.AreEqual(1f, AccessRules.Fisheye(3f, false), 1e-6f);
            Assert.AreEqual(0f, AccessRules.Fisheye(-1f, false), 1e-6f);
        }

        [Test]
        public void Reduire_les_effets_attenue_le_bloom()
        {
            Assert.AreEqual(1f, AccessRules.GlareFactor(false), 1e-6f);
            Assert.Less(AccessRules.GlareFactor(true), 0.5f);
        }

        [Test]
        public void Alerte_de_chute_seulement_en_l_air_sous_le_seuil()
        {
            Assert.IsTrue(AccessRules.SinkAlert(true, -2.6f, -2.5f));
            Assert.IsFalse(AccessRules.SinkAlert(true, -2.4f, -2.5f));
            Assert.IsFalse(AccessRules.SinkAlert(false, -5f, -2.5f), "au sol : pas d'alerte");
        }
    }
}
