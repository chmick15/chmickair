using NUnit.Framework;
using ChMickair.Sim;

// Tenue du corps FBX : recoloration PURE de l'atlas (PilotAtlas). La partie Unity (maillage, cache de textures) est contrôlée par les captures.
namespace ChMickair.Sim.Tests
{
    [Category("PilotAtlas")]
    public class PilotAtlasTests
    {
        [Test]
        public void BonesClassifiedByZone()
        {
            Assert.AreEqual(PilotZone.Top, PilotAtlas.ZoneOfBone("chest"));
            Assert.AreEqual(PilotZone.Sleeve, PilotAtlas.ZoneOfBone("upper_arm_left"));
            Assert.AreEqual(PilotZone.Forearm, PilotAtlas.ZoneOfBone("forearm.R"));
            Assert.AreEqual(PilotZone.Legs, PilotAtlas.ZoneOfBone("thigh.L"));
            Assert.AreEqual(PilotZone.Legs, PilotAtlas.ZoneOfBone("shin.R"));
            Assert.AreEqual(PilotZone.None, PilotAtlas.ZoneOfBone("head"));
            Assert.IsTrue(PilotAtlas.IsPelvis("hips"));
            Assert.IsTrue(PilotAtlas.IsPelvis("pelvis"));
            Assert.IsTrue(PilotAtlas.IsFootBone("foot_left"));
            Assert.IsTrue(PilotAtlas.IsFootBone("toe.L_end"));
            Assert.IsFalse(PilotAtlas.IsFootBone("shin.L"));
            Assert.IsTrue(PilotAtlas.IsSkinTexel(210, 160, 140));
            Assert.IsFalse(PilotAtlas.IsSkinTexel(140, 40, 40));   // chemisier rouge : pas de la peau
        }

        [Test]
        public void PelvisByTexelColour()
        {
            Assert.AreEqual(PilotZone.Bottom, PilotAtlas.PelvisZone(false, 40, 70, 120));   // denim
            Assert.AreEqual(PilotZone.Top, PilotAtlas.PelvisZone(false, 70, 90, 85));        // t-shirt gris-vert
            Assert.AreEqual(PilotZone.Bottom, PilotAtlas.PelvisZone(true, 20, 20, 22));      // jupe noire
            Assert.AreEqual(PilotZone.Top, PilotAtlas.PelvisZone(true, 150, 30, 40));        // chemisier rouge
        }

        [Test]
        public void RasterizeCoversTriangleAndNotOutside()
        {
            const int n = 32;
            var z = new byte[n * n];
            PilotAtlas.Rasterize(z, n, 0.1f, 0.1f, 0.6f, 0.1f, 0.1f, 0.6f, PilotZone.Top);
            Assert.AreEqual((byte)PilotZone.Top, z[8 * n + 8]);      // dedans
            Assert.AreEqual((byte)PilotZone.None, z[28 * n + 28]);   // loin
            Assert.AreEqual((byte)PilotZone.None, z[2 * n + 28]);
        }

        [Test]
        public void DilateGrowsOnlyIntoEmpty()
        {
            const int n = 16;
            var z = new byte[n * n];
            z[8 * n + 8] = (byte)PilotZone.Bottom;
            PilotAtlas.Dilate(z, n, 2);
            Assert.AreEqual((byte)PilotZone.Bottom, z[8 * n + 10]);
            Assert.AreEqual((byte)PilotZone.None, z[8 * n + 12]);
            Assert.AreEqual((byte)PilotZone.Bottom, z[8 * n + 8]);
        }

        static void Pix(byte[] a, int i, byte r, byte g, byte b) { a[i * 4] = r; a[i * 4 + 1] = g; a[i * 4 + 2] = b; a[i * 4 + 3] = 255; }

        [Test]
        public void BakeKeepsFoldsAndChangesHue()
        {
            // Deux texels du haut : un clair, un sombre (plis) ; un texel du bas ; un texel hors zone (copié tel quel).
            var src = new byte[4 * 4];
            Pix(src, 0, 150, 150, 150); Pix(src, 1, 100, 100, 100); Pix(src, 2, 60, 80, 120); Pix(src, 3, 7, 8, 9);
            var zones = new byte[] { 1, 1, 2, 0 };
            var avg = PilotAtlas.AverageLum(src, zones, 2);
            Assert.AreEqual(125f, avg[1], 0.01f);
            var look = new PilotAtlasLook { TopR = 1f, TopG = 0f, TopB = 0f, BottomR = 0f, BottomG = 0f, BottomB = 1f, SkinGainR = 1, SkinGainG = 1, SkinGainB = 1 };
            var dst = new byte[src.Length];
            PilotAtlas.Bake(src, dst, zones, 2, avg, look);
            Assert.Greater(dst[0], dst[4]);                  // le texel clair reste plus clair que le sombre
            Assert.AreEqual(0, dst[1]); Assert.AreEqual(0, dst[2]);   // rouge pur teinté
            Assert.AreEqual(0, dst[8]); Assert.Greater(dst[10], 100); // bas : bleu
            Assert.AreEqual(7, dst[12]); Assert.AreEqual(9, dst[14]); // hors zone : copie
            Assert.AreEqual(255, dst[3]);
        }

        [Test]
        public void SkinGainOnlyOnSkinTexels()
        {
            var src = new byte[2 * 4];
            Pix(src, 0, 200, 150, 120);   // peau
            Pix(src, 1, 235, 235, 235);   // blanc de l'œil
            var zones = new byte[] { 3, 3 };
            var avg = PilotAtlas.AverageLum(src, zones, 2);
            var look = new PilotAtlasLook { SkinGainR = 0.5f, SkinGainG = 0.5f, SkinGainB = 0.5f };
            var dst = new byte[src.Length];
            PilotAtlas.Bake(src, dst, zones, 2, avg, look);
            Assert.AreEqual(100, dst[0]);
            Assert.AreEqual(235, dst[4]);
        }

        [Test]
        public void HairOnlyWhenRequested()
        {
            var src = new byte[4]; Pix(src, 0, 80, 60, 40);
            var zones = new byte[] { 4 };
            var avg = PilotAtlas.AverageLum(src, zones, 1);
            var off = new PilotAtlasLook { HairOn = false, HairR = 1, SkinGainR = 1, SkinGainG = 1, SkinGainB = 1 };
            var dst = new byte[4];
            PilotAtlas.Bake(src, dst, zones, 1, avg, off);
            Assert.AreEqual(80, dst[0]);
            var on = off; on.HairOn = true; on.HairR = 0.9f; on.HairG = 0.8f; on.HairB = 0.2f;
            PilotAtlas.Bake(src, dst, zones, 1, avg, on);
            Assert.AreEqual((int)System.Math.Round(0.9f * 255), dst[0]);
        }

        [Test]
        public void BarePartsTakeTheSkinColour()
        {
            var src = new byte[3 * 4];
            Pix(src, 0, 90, 90, 90); Pix(src, 1, 90, 90, 90); Pix(src, 2, 90, 90, 90);
            var zones = new byte[] { (byte)PilotZone.Forearm, (byte)PilotZone.ShinLo, (byte)PilotZone.Legs };
            var avg = PilotAtlas.AverageLum(src, zones, 1);
            var look = new PilotAtlasLook { TopR = 0f, TopG = 0f, TopB = 1f, BottomR = 0f, BottomG = 1f, BottomB = 0f, SkinR = 1f, SkinG = 0.5f, SkinB = 0.25f, SkinGainR = 1, SkinGainG = 1, SkinGainB = 1 };
            var dst = new byte[src.Length];
            look.Bare = 0;
            PilotAtlas.Bake(src, dst, zones, 1, avg, look);   // tout habillé : avant-bras bleu, tibia vert, cuisse verte
            Assert.AreEqual(255, dst[2]); Assert.AreEqual(255, dst[5]); Assert.AreEqual(255, dst[9]);
            look.Bare = PilotBare.Forearms | PilotBare.Capri;
            PilotAtlas.Bake(src, dst, zones, 1, avg, look);
            Assert.AreEqual(255, dst[0]);   // avant-bras nu : peau
            Assert.AreEqual(255, dst[4]);   // bas du tibia nu (pantacourt)
            Assert.AreEqual(255, dst[9]);   // la cuisse reste couverte
            Assert.AreEqual(PilotBare.ThighLow | PilotBare.ShinHi | PilotBare.ShinLo, PilotBare.Short);
        }

        [Test]
        public void VestRecolorsTheTorsoButNotTheSleeves()
        {
            var src = new byte[2 * 4];
            Pix(src, 0, 90, 90, 90); Pix(src, 1, 90, 90, 90);
            var zones = new byte[] { (byte)PilotZone.Top, (byte)PilotZone.Sleeve };
            var avg = PilotAtlas.AverageLum(src, zones, 1);
            var look = new PilotAtlasLook { TopB = 1f, VestOn = true, VestR = 1f, SkinGainR = 1, SkinGainG = 1, SkinGainB = 1 };
            var dst = new byte[src.Length];
            PilotAtlas.Bake(src, dst, zones, 1, avg, look);
            Assert.AreEqual(255, dst[0]);   // buste : couleur du gilet (rouge)
            Assert.AreEqual(255, dst[6]);   // manche : couleur de la veste (bleu)
            var plain = look; plain.VestOn = false;
            Assert.AreNotEqual(plain.Key(), look.Key());
        }

        [Test]
        public void KeyDistinguishesCombinations()
        {
            var a = new PilotAtlasLook { TopR = 0.2f, SkinGainR = 1, SkinGainG = 1, SkinGainB = 1 };
            var b = a; b.TopR = 0.3f;
            var c = a; c.HairOn = true;
            Assert.AreEqual(a.Key(), a.Key());
            Assert.AreNotEqual(a.Key(), b.Key());
            Assert.AreNotEqual(a.Key(), c.Key());
        }

        [Test]
        public void BootAnkleKeepsFeetOnGround()
        {
            foreach (var sex in new[] { PilotSex.Man, PilotSex.Woman })
            {
                var fit = PilotBodyRig.Fit(sex, 0.90f, PilotBodyRig.BootAnkle / PilotBodyRig.BodyScale(sex));
                Assert.AreEqual(PilotBodyRig.BootAnkle, fit.AnkleHeight, 1e-5f);
                Assert.GreaterOrEqual(fit.LegStretch, 1f);
            }
        }
    }
}
