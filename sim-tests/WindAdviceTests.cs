using System;
using System.Numerics;
using NUnit.Framework;

// Anémomètre (moyenne, rafales, direction), verdict de décollage selon le vent (terrain synthétique), recommandation
// d'équipement selon le vent et l'altitude.
namespace ChMickair.Sim.Tests
{
    [Category("Vent")]
    public class WindAdviceTests
    {
        const int N = 41;
        const float Spacing = 25f;
        static readonly Vector3 Centre = new Vector3(500f, 0f, 500f);

        static Heightfield Slope(float h0, float slopeTan)
        {
            var data = new float[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                    data[j * N + i] = h0 + slopeTan * (i * Spacing);
            return Heightfield.FromArrays(0f, 0f, Spacing, N, data);
        }

        static float Tan(float deg) => (float)Math.Tan(deg * Math.PI / 180.0);

        [Test]
        public void Anemometer_MeanGustAndBearing()
        {
            var an = new Anemometer();
            Assert.That(an.HasReading, Is.False);
            // Vent de 4 m/s qui souffle vers l'est : il vient de l'ouest (270°).
            for (double t = 0; t <= 4.0; t += 0.25) an.Add(t, new Vector2(4f, 0f));
            Assert.That(an.MeanKmh(4.0), Is.EqualTo(14.4f).Within(0.05f));
            Assert.That(an.BearingDeg(4.0), Is.EqualTo(270f).Within(0.5f));
            Assert.That(an.GustKmh(4.0), Is.EqualTo(14.4f).Within(0.05f));
            // Une rafale de 9 m/s à t = 5 : elle compte dans les rafales (10 s), pas dans la moyenne.
            an.Add(5.0, new Vector2(9f, 0f));
            Assert.That(an.GustKmh(5.0), Is.EqualTo(32.4f).Within(0.05f));
            Assert.That(an.MeanKmh(5.0), Is.LessThan(20f));
            // Dix secondes plus tard, la rafale est oubliée.
            Assert.That(an.GustKmh(20.0), Is.EqualTo(0f));
        }

        [Test]
        public void Anemometer_CompassPoints()
        {
            Assert.That(Anemometer.Point(0f), Is.EqualTo(0));
            Assert.That(Anemometer.Point(44f), Is.EqualTo(1));
            Assert.That(Anemometer.Point(225f), Is.EqualTo(5), "sud-ouest");
            Assert.That(Anemometer.Point(359f), Is.EqualTo(0));
        }

        [Test]
        public void Launch_FlatGround_HeadwindIsOkForTheWing_TooStrongAndTooWeakOutside()
        {
            var hf = Slope(100f, 0f);
            // Vent de 8 m/s (28,8 km/h) venant du sud : terrain plat, on fait face au vent ; plage 6–30 km/h.
            var v = WindAdvice_Eval(hf, new Vector2(0f, -8f), 6f, 30f, out float h);
            Assert.That(v, Is.EqualTo(LaunchAdviceVerdict.Ok));
            Assert.That(Math.Sin(h), Is.EqualTo(0.0).Within(1e-3), "face au vent : cap vers le nord-sud");
            Assert.That(WindAdvice_Eval(hf, new Vector2(0f, -10f), 6f, 30f, out _), Is.EqualTo(LaunchAdviceVerdict.TooStrong), "36 km/h");
            Assert.That(WindAdvice_Eval(hf, new Vector2(0f, -1f), 6f, 30f, out _), Is.EqualTo(LaunchAdviceVerdict.TooWeak), "3,6 km/h");
            // Terrain plat : 3 m/s de face ne suffisent pas (7 m/s, comme le décollage réel) : « trop faible ».
            Assert.That(WindAdvice_Eval(hf, new Vector2(0f, -3f), 6f, 30f, out _), Is.EqualTo(LaunchAdviceVerdict.TooWeak), "plat : 7 m/s minimum");
        }

        [Test]
        public void Launch_SlopeTailwindIsDownwind()
        {
            var hf = Slope(100f, Tan(20f));
            // Décollage sur la pente : le cap est la ligne de plus grande pente. Un vent qui pousse dans ce sens est « vent arrière ».
            var v0 = LaunchSite.Evaluate(hf, null, -2000f, Centre, Vector3.Zero, out float h);
            Assert.That(v0, Is.EqualTo(LaunchVerdict.Ok));
            var fwd = new Vector2((float)Math.Sin(h), -(float)Math.Cos(h));
            Assert.That(WindAdvice_Eval(hf, fwd * 3f, 6f, 30f, out _), Is.EqualTo(LaunchAdviceVerdict.Downwind));
            Assert.That(WindAdvice_Eval(hf, -fwd * 3f, 6f, 30f, out _), Is.EqualTo(LaunchAdviceVerdict.Ok), "vent de face : décollable");
        }

        static LaunchAdviceVerdict WindAdvice_Eval(Heightfield hf, Vector2 wind, float minKmh, float maxKmh, out float h)
            => LaunchAdvice.Evaluate(hf, null, -2000f, Centre, wind, minKmh, maxKmh, out h);

        [Test]
        public void Advice_LightWindPicksTheLargestWingWindyPicksTheSmallest()
        {
            var inv = new Inventory { Coins = 500 };
            inv.Articles.Add("wing_niko_ecole_m_origine");
            inv.Articles.Add("wing_piej_cross_m_origine");
            inv.Articles.Add("wing_nanard_mini_m_origine");
            // Vent faible (8 km/h) : école (25 m²… la plus grande du lot) plutôt que cross ou mini.
            var light = GearAdvice.For(inv, 8f, 800f);
            Assert.That(light.Wing, Is.EqualTo("wing_niko_ecole_m_origine").Or.EqualTo("wing_niko_bio_s_origine"), "vent faible : voile la plus grande");
            Assert.That(light.WingFits, Is.True);
            // Vent fort (20 km/h) : la mini (14 à 46 km/h) — la plus chargée qui convient.
            var strong = GearAdvice.For(inv, 20f, 800f);
            Assert.That(strong.Wing, Is.EqualTo("wing_nanard_mini_m_origine"));
            Assert.That(strong.WingFits, Is.True);
        }

        [Test]
        public void Advice_ClothesFollowAltitudeAndCold()
        {
            var inv = new Inventory { Coins = 500 };
            inv.Articles.Add("softshell_std_gris");
            inv.Articles.Add("jacket_alpin_bleu");
            inv.Articles.Add("gloves_thermo_noir");
            var warm = GearAdvice.For(inv, 3f, 600f);
            Assert.That(warm.Softshell, Is.EqualTo("softshell_none_aucun"), "au chaud : pas de softshell");
            var cold = GearAdvice.For(inv, 10f, 2600f);
            Assert.That(cold.FeelsC, Is.LessThan(ChMickair.Sim.GearAdvice.ColdC));
            Assert.That(cold.Softshell, Is.EqualTo("softshell_std_gris"));
            Assert.That(cold.Gloves, Is.EqualTo("gloves_thermo_noir"));
            Assert.That(cold.Jacket, Is.EqualTo("jacket_alpin_bleu"));
        }

        [Test]
        public void Advice_ApplyEquipsOwnedRecommendations()
        {
            var inv = new Inventory { Coins = 500 };
            inv.Articles.Add("wing_nanard_mini_m_origine");
            inv.Articles.Add("gloves_thermo");
            var adv = GearAdvice.For(inv, 20f, 2600f);
            adv.Apply(inv, true);
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo("wing_nanard_mini_m_origine"));
            Assert.That(adv.Apply(inv, false), Is.EqualTo(0), "rien à changer");
        }
    }
}
