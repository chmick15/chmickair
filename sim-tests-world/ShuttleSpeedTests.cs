using System;
using System.Collections.Generic;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// Navette (v23) : profil de vitesse du tracé (ShuttleProfile) et suspension du minibus (MinibusBody).
// Terrain synthétique (carte de 1 km, maille 25 m), comme LaunchSiteTests.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class ShuttleSpeedTests
    {
        const int N = 41;
        const float Spacing = 25f;
        static readonly Vector2 Here = new Vector2(500f, 500f);
        static readonly Vector2 East = new Vector2(1f, 0f);

        // Hauteur = pente·x : la pente monte vers +x quand slopeTan > 0.
        static Heightfield Slope(float slopeTan)
        {
            var data = new float[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                    data[j * N + i] = 100f + slopeTan * (i * Spacing);
            return Heightfield.FromArrays(0f, 0f, Spacing, N, data);
        }

        // Profil de vitesse (v23) : départ et arrivée à l'arrêt, rampes de 1,8 m/s², virages, pentes.
        static Func<float, float, float> Flat => (x, z) => 100f;
        static Func<float, float, float> Uphill => (x, z) => 100f + 0.2f * x;
        static Func<float, float, float> Downhill => (x, z) => 100f - 0.2f * x;

        static List<Vector2> Line(float length, float step = 10f)
        {
            var pts = new List<Vector2>();
            for (float x = 0f; x <= length + 1e-3f; x += step) pts.Add(new Vector2(x, 0f));
            return pts;
        }

        static float MaxSpeed(ShuttleProfile p)
        {
            float m = 0f;
            for (float s = 0f; s <= p.Length; s += 0.5f) m = MathF.Max(m, p.SpeedAt(s));
            return m;
        }

        [Test]
        public void StraightFlatRoadReachesFiftyKmHAndStopsAtBothEnds()
        {
            var p = ShuttleProfile.Build(Line(2000f), Flat);
            Assert.That(MaxSpeed(p), Is.EqualTo(ShuttleProfile.Cruise).Within(0.01f), "en ligne droite : 14 m/s (50 km/h)");
            Assert.That(p.SpeedAt(0f), Is.EqualTo(0f), "départ de l'arrêt");
            Assert.That(p.SpeedAt(p.Length), Is.EqualTo(0f), "arrivée à l'arrêt");
            // 2 km à 14 m/s plus les rampes (14 / 1,8 ≈ 7,8 s, moitié de la distance sur chaque rampe).
            Assert.That(p.Duration, Is.InRange(148f, 156f), "durée réelle du trajet");
        }

        [Test]
        public void SpeedRampsNeverExceedAccelerationOrBrakingLimits()
        {
            // Un tracé avec des virages et une montée : la vitesse ne saute jamais (v² ne change que de 2·a·Δs).
            var pts = new List<Vector2> { new Vector2(0, 0), new Vector2(300, 0), new Vector2(300, 80), new Vector2(360, 80), new Vector2(360, 400) };
            var p = ShuttleProfile.Build(pts, (x, z) => 100f + 0.1f * Math.Max(0f, z - 80f) * 0.5f);
            // Contrôle aux points du profil (pas de 1 m, tracé à longueurs entières) : la contrainte y est exacte.
            float ds = 1f;
            for (float s = ds; s <= p.Length; s += ds)
            {
                float v0 = p.SpeedAt(s - ds), v1 = p.SpeedAt(s);
                float dv2 = v1 * v1 - v0 * v0;
                Assert.That(dv2, Is.LessThanOrEqualTo(2f * ShuttleProfile.Accel * ds + 1e-3f), $"accélération trop forte à {s:0.0} m");
                Assert.That(dv2, Is.GreaterThanOrEqualTo(-2f * ShuttleProfile.Brake * ds - 1e-3f), $"freinage trop fort à {s:0.0} m");
            }
        }

        [Test]
        public void TightCornerSlowsTheShuttleDown()
        {
            // Virage à 90° sur des tronçons de 10 m : rayon ≈ 6,4 m, vitesse ≤ √(2·6,4) ≈ 3,6 m/s au coin.
            var pts = new List<Vector2> { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10), new Vector2(10, 300) };
            var p = ShuttleProfile.Build(pts, Flat);
            Assert.That(p.SpeedAt(10f), Is.LessThan(3.8f), "au coin serré : ralentit");
            Assert.That(p.SpeedAt(10f), Is.GreaterThan(1f), "mais ne s'arrête pas");
        }

        [Test]
        public void GentleBendKeepsMostOfTheSpeed()
        {
            // Courbe de rayon 60 m (vertex tous les 5 m) : √(2·60) ≈ 11 m/s, presque la croisière.
            var pts = new List<Vector2>();
            for (int i = 0; i <= 40; i++)
            {
                float a = i * (5f / 60f);
                pts.Add(new Vector2(60f * MathF.Sin(a), 60f - 60f * MathF.Cos(a)));
            }
            var p = ShuttleProfile.Build(pts, Flat);
            Assert.That(p.SpeedAt(p.Length * 0.5f), Is.GreaterThan(9f), "courbe douce : vitesse presque pleine (≈ √(2·60) ≈ 11 m/s au point)");
        }

        [Test]
        public void UphillSlowsDownAndDownhillLessSo()
        {
            float up = MaxSpeed(ShuttleProfile.Build(Line(1500f), Uphill));
            float down = MaxSpeed(ShuttleProfile.Build(Line(1500f), Downhill));
            Assert.That(up, Is.EqualTo(ShuttleProfile.Cruise * 0.68f).Within(0.05f), "montée à 20 % : × 0,68");
            Assert.That(down, Is.EqualTo(ShuttleProfile.Cruise * 0.84f).Within(0.05f), "descente à 20 % : × 0,84");
            Assert.That(up, Is.LessThan(down));
        }

        [Test]
        public void VerySteepSlopeKeepsAMinimumSpeed()
        {
            var steep = ShuttleProfile.Build(Line(600f), (x, z) => 100f + 0.5f * x);
            Assert.That(MaxSpeed(steep), Is.EqualTo(ShuttleProfile.Cruise * 0.4f).Within(0.05f), "relief très raide : 0,4 × croisière au minimum");
        }

        [Test]
        public void RemainingTimeCountsDownToZero()
        {
            var p = ShuttleProfile.Build(Line(1000f), Flat);
            Assert.That(p.TimeRemaining(0f), Is.EqualTo(p.Duration).Within(1e-3f));
            Assert.That(p.TimeRemaining(500f), Is.InRange(p.Duration / 2f - 3f, p.Duration / 2f + 3f));
            Assert.That(p.TimeRemaining(p.Length), Is.EqualTo(0f));
        }

        [Test]
        public void CoincidentPointsAreIgnored()
        {
            var p = ShuttleProfile.Build(new List<Vector2> { new Vector2(0, 0), new Vector2(0, 0), new Vector2(100, 0) }, Flat);
            Assert.That(p.Length, Is.EqualTo(100f).Within(1e-3f));
        }

        // Suspension : un plan (pente régulière) est suivi sans ralentir ; une bosse sous la caisse oblige à ralentir.
        [Test]
        public void SmoothSlopeIsFollowedAtFullSpeed()
        {
            Assert.That(MinibusBody.RoughnessFactor(Slope(0.3f), Here, East), Is.EqualTo(1f).Within(1e-4f));
        }

        // Relief fin (1 m) : une bosse ou une marche sous la caisse, comme sur les pentes accidentées.
        static readonly Vector2 FineCentre = new Vector2(100f, 100f);
        static Heightfield Fine(Func<int, int, float> h)
        {
            const int M = 200;
            var data = new float[M * M];
            for (int j = 0; j < M; j++)
                for (int i = 0; i < M; i++)
                    data[j * M + i] = h(i, j);
            return Heightfield.FromArrays(0f, 0f, 1f, M, data);
        }

        [Test]
        public void BumpUnderTheBodySlowsTheMinibus()
        {
            // Crête étroite (1 m) de 1,5 m sous l'axe de la caisse : les roues restent au sol, la caisse est touchée.
            var hf = Fine((i, j) => i == 100 ? 1.5f : 0f);
            Assert.That(MinibusBody.RoughnessFactor(hf, FineCentre, East), Is.LessThan(0.5f), "sur une bosse, le minibus ralentit");
        }

        [Test]
        public void OneWheelOutOfTravelSlowsTheMinibus()
        {
            // Trou de 1,5 m sous l'avant gauche : le plan de caisse ne suit pas, la roue sort de son débattement.
            var hf = Fine((i, j) => (i >= 101 && i <= 103 && j >= 98 && j <= 100) ? -1.5f : 0f);
            Assert.That(MinibusBody.RoughnessFactor(hf, FineCentre, East), Is.LessThan(0.6f), "une roue hors débattement fait ralentir");
            Assert.That(MinibusBody.RoughnessFactor(Fine((i, j) => 0f), FineCentre, East), Is.EqualTo(1f));
        }
}
}
