using System;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// Décollage libre (LaunchSite) : eau, bâtiment, forêt, pente, vent de dos, vent de face et cap.
// Terrain synthétique (carte de 1 km, maille 25 m) ; les obstacles sont simulés par une interface factice.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class LaunchSiteTests
    {
        const int N = 41;           // 40 mailles de 25 m = 1 km
        const float Spacing = 25f;
        static readonly Vector3 Centre = new Vector3(500f, 0f, 500f);

        // Terrain : hauteur = h0 + pente·x (la pente monte vers +x quand pente > 0).
        static Heightfield Slope(float h0, float slopeTan)
        {
            var data = new float[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                    data[j * N + i] = h0 + slopeTan * (i * Spacing);
            return Heightfield.FromArrays(0f, 0f, Spacing, N, data);
        }

        static Heightfield Flat(float h = 100f) => Slope(h, 0f);

        static float Tan(float deg) => (float)Math.Tan(deg * Math.PI / 180.0);

        /// <summary>Obstacle factice : touche toujours, de la nature donnée.</summary>
        sealed class Blocker : IObstacles
        {
            public ObstacleKind Kind;
            public bool Overlap(Vector3 center, float radius, out Contact contact)
            {
                contact = new Contact { Kind = Kind, Normal = Vector3.UnitY, Depth = 0.5f, Id = "test" };
                return true;
            }
            public bool SweepSphere(Vector3 a, Vector3 b, float radius, out float t, out Contact contact)
            {
                t = 1f;
                contact = default;
                return false;
            }
        }

        /// <summary>Compare un cap à un autre modulo 2π (les zéros signés donnent −π).</summary>
        static void AssertSameDirection(float expected, float actual)
        {
            Assert.That(Math.Sin(actual), Is.EqualTo(Math.Sin(expected)).Within(1e-3), "sinus du cap");
            Assert.That(Math.Cos(actual), Is.EqualTo(Math.Cos(expected)).Within(1e-3), "cosinus du cap");
        }

        [Test]
        public void FlatWithStrongWindIsOkAndFacesTheWind()
        {
            // Vent qui vient du sud (il souffle vers le nord, −z) : on fait face au sud.
            var v = LaunchSite.Evaluate(Flat(), NoObstacles.Instance, -2000f, Centre, new Vector3(0f, 0f, -8f), out float h);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Ok));
            AssertSameDirection((float)Math.PI, h);   // cap sud : fwd = (sin h, 0, −cos h) = (0, 0, +1)
        }

        [Test]
        public void FlatWithLightWindIsTooFlat()
        {
            var v = LaunchSite.Evaluate(Flat(), NoObstacles.Instance, -2000f, Centre, new Vector3(0f, 0f, -5f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.TooFlat));
        }

        [Test]
        public void FlatWithoutWindIsTooFlat()
        {
            var v = LaunchSite.Evaluate(Flat(), NoObstacles.Instance, -2000f, Centre, Vector3.Zero, out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.TooFlat));
        }

        [Test]
        public void SlopeWithoutWindIsOkAndHeadingIsSteepestDescent()
        {
            // Pente dégagée de 18° qui monte vers +x, vent nul : décollage accepté, cap = ligne de plus grande pente descendante (vers −x).
            var v = LaunchSite.Evaluate(Slope(100f, Tan(18f)), NoObstacles.Instance, -2000f, Centre, Vector3.Zero, out float h);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Ok));
            AssertSameDirection(-(float)(Math.PI / 2.0), h);   // fwd = (sin h, 0, −cos h) = (−1, 0, 0)
        }

        [Test]
        public void SlopeBelowTwelveDegreesWithoutWindIsTooFlat()
        {
            var v = LaunchSite.Evaluate(Slope(100f, Tan(10f)), NoObstacles.Instance, -2000f, Centre, Vector3.Zero, out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.TooFlat));
        }

        [Test]
        public void TailwindOnASlopeIsRefusedFromThreeMetresPerSecond()
        {
            // La pente de 18° descend vers −x : un vent qui souffle vers −x est un vent de dos.
            var hf = Slope(100f, Tan(18f));
            Assert.That(LaunchSite.Evaluate(hf, NoObstacles.Instance, -2000f, Centre, new Vector3(-3.5f, 0f, 0f), out _),
                        Is.EqualTo(LaunchVerdict.Downwind));
            Assert.That(LaunchSite.Evaluate(hf, NoObstacles.Instance, -2000f, Centre, new Vector3(-2f, 0f, 0f), out _),
                        Is.EqualTo(LaunchVerdict.Ok));
        }

        [Test]
        public void HeadwindOnASlopeIsAccepted()
        {
            // Vent qui vient de la pente (de +x) : vent de face, décollage accepté.
            var v = LaunchSite.Evaluate(Slope(100f, Tan(18f)), NoObstacles.Instance, -2000f, Centre, new Vector3(4f, 0f, 0f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Ok));
        }

        [Test]
        public void TooSteepSlopeIsRefused()
        {
            var hf = Slope(100f, Tan(40f));
            var v = LaunchSite.Evaluate(hf, NoObstacles.Instance, -2000f, Centre, Vector3.Zero, out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.TooSteep));
        }

        [Test]
        public void SlopeAtTheLimitIsAccepted()
        {
            var hf = Slope(100f, Tan(30f));
            var v = LaunchSite.Evaluate(hf, NoObstacles.Instance, -2000f, Centre, new Vector3(4f, 0f, 0f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Ok));
        }

        [Test]
        public void WaterIsRefused()
        {
            // Le lac est au niveau du sol : le point est sous l'eau.
            var v = LaunchSite.Evaluate(Flat(100f), NoObstacles.Instance, 100f, Centre, new Vector3(0f, 0f, -8f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Water));
        }

        [Test]
        public void BuildingIsRefused()
        {
            var v = LaunchSite.Evaluate(Flat(), new Blocker { Kind = ObstacleKind.Building }, -2000f, Centre, new Vector3(0f, 0f, -8f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Building));
        }

        [Test]
        public void TreesAndRocksAreRefused()
        {
            var v = LaunchSite.Evaluate(Flat(), new Blocker { Kind = ObstacleKind.Tree }, -2000f, Centre, new Vector3(0f, 0f, -8f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Encumbered));
            v = LaunchSite.Evaluate(Flat(), new Blocker { Kind = ObstacleKind.Rock }, -2000f, Centre, new Vector3(0f, 0f, -8f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Encumbered));
        }

        [Test]
        public void OutOfMapIsRefused()
        {
            var v = LaunchSite.Evaluate(Flat(), NoObstacles.Instance, -2000f, new Vector3(5f, 0f, 5f), new Vector3(0f, 0f, -8f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.OutOfMap));
            Assert.That(LaunchSite.Evaluate(null, NoObstacles.Instance, -2000f, Centre, new Vector3(0f, 0f, -8f), out _),
                        Is.EqualTo(LaunchVerdict.OutOfMap));
        }

        [Test]
        public void ObstacleVerdictsComeBeforeSlopeAndWind()
        {
            // Une forêt sur une pente trop forte : le message « encombré » prime.
            var v = LaunchSite.Evaluate(Slope(100f, Tan(40f)), new Blocker { Kind = ObstacleKind.Tree }, -2000f, Centre, new Vector3(-4f, 0f, 0f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Encumbered));
        }

        [Test]
        public void NoObstaclesMeansNoRefusalOnTheSameGround()
        {
            // Même terrain, mêmes entrées : sans obstacle, le décollage est accepté.
            var v = LaunchSite.Evaluate(Flat(), NoObstacles.Instance, -2000f, Centre, new Vector3(0f, 0f, -8f), out _);
            Assert.That(v, Is.EqualTo(LaunchVerdict.Ok));
        }

        [Test]
        public void HysteresisOnFlatWindAcceptsAboveMarginAndKeepsUntilBelowMargin()
        {
            // Seuil « terrain plat » 7 m/s (v15 : sur plat, course + vent doivent atteindre la vitesse de trim), marge 0,5 :
            // entrée à 7,5 m/s, maintien jusqu'à 6,5 m/s.
            var flat = Flat();
            Vector3 Wind(float v) => new Vector3(0f, 0f, -v);
            Assert.That(LaunchSite.Evaluate(flat, NoObstacles.Instance, -2000f, Centre, Wind(7.3f), out _, false, 0.5f),
                        Is.EqualTo(LaunchVerdict.TooFlat), "7,3 m/s refusé à l'entrée");
            Assert.That(LaunchSite.Evaluate(flat, NoObstacles.Instance, -2000f, Centre, Wind(7.5f), out _, false, 0.5f),
                        Is.EqualTo(LaunchVerdict.Ok), "7,5 m/s accepté à l'entrée");
            Assert.That(LaunchSite.Evaluate(flat, NoObstacles.Instance, -2000f, Centre, Wind(6.7f), out _, true, 0.5f),
                        Is.EqualTo(LaunchVerdict.Ok), "6,7 m/s reste accepté");
            Assert.That(LaunchSite.Evaluate(flat, NoObstacles.Instance, -2000f, Centre, Wind(6.4f), out _, true, 0.5f),
                        Is.EqualTo(LaunchVerdict.TooFlat), "6,4 m/s est refusé");
        }

        [Test]
        public void HysteresisOnTailwindRefusesAboveMarginAndKeepsUntilFarAbove()
        {
            // Vent de dos : seuil 3 m/s, marge 0,5. Refusé à l'entrée dès 2,5 m/s, toléré jusqu'à 3,5 m/s une fois accepté.
            var hf = Slope(100f, Tan(18f));
            Vector3 Tail(float v) => new Vector3(-v, 0f, 0f);
            Assert.That(LaunchSite.Evaluate(hf, NoObstacles.Instance, -2000f, Centre, Tail(2.8f), out _, false, 0.5f),
                        Is.EqualTo(LaunchVerdict.Downwind), "2,8 m/s de dos refusé à l'entrée");
            Assert.That(LaunchSite.Evaluate(hf, NoObstacles.Instance, -2000f, Centre, Tail(2.8f), out _, true, 0.5f),
                        Is.EqualTo(LaunchVerdict.Ok), "2,8 m/s de dos toléré si déjà accepté");
            Assert.That(LaunchSite.Evaluate(hf, NoObstacles.Instance, -2000f, Centre, Tail(3.6f), out _, true, 0.5f),
                        Is.EqualTo(LaunchVerdict.Downwind), "3,6 m/s de dos refusé même si déjà accepté");
        }
    }

    /// <summary>« Repartir » depuis le sol (LaunchSite.Relaunch, v17) : mêmes seuils que le décollage libre.</summary>
    [TestFixture]
    public class RelaunchVerdictTests
    {
        static float TanDeg(float deg) => (float)Math.Tan(deg * Math.PI / 180.0);

        [Test]
        public void Plat_refuse_sous_7_ms_de_vent_de_face()
        {
            Assert.AreEqual(LaunchVerdict.TooFlat, LaunchSite.Relaunch(Vector2.Zero, Vector2.Zero));
            Assert.AreEqual(LaunchVerdict.TooFlat, LaunchSite.Relaunch(Vector2.Zero, new Vector2(6f, 0f)));
            Assert.AreEqual(LaunchVerdict.Ok, LaunchSite.Relaunch(Vector2.Zero, new Vector2(7f, 0f)));
        }

        [Test]
        public void Pente_sous_12_degres_compte_comme_plat()
        {
            var g = new Vector2(TanDeg(5f), 0f);
            Assert.AreEqual(LaunchVerdict.TooFlat, LaunchSite.Relaunch(g, new Vector2(1f, 0f)));
        }

        [Test]
        public void Pente_de_15_degres_part_sans_vent_et_refuse_le_vent_de_dos()
        {
            var g = new Vector2(TanDeg(15f), 0f);            // monte vers +x : on descend vers −x
            Assert.AreEqual(LaunchVerdict.Ok, LaunchSite.Relaunch(g, Vector2.Zero));
            Assert.AreEqual(LaunchVerdict.Ok, LaunchSite.Relaunch(g, new Vector2(5f, 0f)));   // vent de face
            Assert.AreEqual(LaunchVerdict.Downwind, LaunchSite.Relaunch(g, new Vector2(-5f, 0f)));   // vent de dos
        }
    }
}
