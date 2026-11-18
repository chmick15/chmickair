using System;
using System.Numerics;
using NUnit.Framework;

// Calibrage du modèle simplifié (PolarFlight) contre la physique complète (Paraglider) : même air calme, mêmes
// commandes. Les IA lointaines volent en polaire ; cet écart doit rester modeste pour que la course soit équitable.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class PolarTests
    {
        const float Dt = 1f / 120f;

        static float Ground(float x, float z) => 0f;

        /// <summary>Moyenne du vario (m/s) sur la seconde moitié d'un vol de `seconds` en air calme, commandes fixes.</summary>
        static float FullVario(float seconds, float speedbar, float brakeLeft, float brakeRight, out float turnDegPerS, out float airspeed)
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new ScenarioAir(Vector3.Zero));
            pg.IncidentsEnabled = false;
            pg.StartInFlight(new Vector3(0f, 1000f, 0f), 0f);
            float sum = 0f, dh = 0f, prev = 0f;
            int n = (int)(seconds * 120), half = n / 2;
            float sumAir = 0f;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                pg.CmdSpeedbar = speedbar;
                pg.CmdBrakeLeft = brakeLeft;
                pg.CmdBrakeRight = brakeRight;
                pg.Step(Dt);
                if (i == half) prev = pg.HeadingDeg;
                if (i >= half)
                {
                    dh += TaskRulesWrap(pg.HeadingDeg - prev);
                    prev = pg.HeadingDeg;
                    sum += pg.Vario; sumAir += pg.Airspeed; k++;
                }
            }
            turnDegPerS = dh / (seconds / 2f);
            airspeed = sumAir / k;
            return sum / k;
        }

        static float TaskRulesWrap(float d)
        {
            d %= 360f;
            if (d > 180f) d -= 360f;
            if (d <= -180f) d += 360f;
            return d;
        }

        /// <summary>Même vol avec le modèle simplifié : même commande (speedbar, freins gauche et droit = turn).</summary>
        static float PolarVario(float seconds, float speedbar, float brakeLeft, float brakeRight, out float turnDegPerS, out float airspeed)
        {
            var p = new PolarFlight();
            p.Set(new Vector3(0f, 1000f, 0f), 0f, PolarFlight.TrimMs, 0f);
            var air = new ScenarioAir(Vector3.Zero);
            float sum = 0f, sumAir = 0f, dh = 0f, prev = 0f;
            int n = (int)(seconds * 120), half = n / 2, k = 0;
            float turn = brakeRight - brakeLeft;
            var cmd = new AiCommand { Turn = turn, Flare = Math.Min(brakeLeft, brakeRight), Speedbar = speedbar };
            for (int i = 0; i < n; i++)
            {
                p.Step(Dt, air, Ground, 0f, cmd);
                if (i == half) prev = p.HeadingDeg;
                if (i >= half)
                {
                    dh += TaskRulesWrap(p.HeadingDeg - prev);
                    prev = p.HeadingDeg;
                    sum += p.VarioMs; sumAir += p.AirspeedMs; k++;
                }
            }
            turnDegPerS = dh / (seconds / 2f);
            airspeed = sumAir / k;
            return sum / k;
        }

        [Test]
        public void PolarSinkAtTrimMatchesTheFullPhysics()
        {
            float full = FullVario(40f, 0f, 0f, 0f, out float fTurn, out float fAir);
            float polar = PolarVario(40f, 0f, 0f, 0f, out float pTurn, out float pAir);
            TestContext.WriteLine($"TRIM  physique : vario {full:F2} m/s, vitesse air {fAir:F1} m/s | polaire : vario {polar:F2} m/s, vitesse {pAir:F1} m/s");
            Assert.That(full, Is.InRange(-1.4f, -0.8f), "le trim de la physique complète : ~1,05 m/s de sinus");
            Assert.That(polar, Is.EqualTo(full).Within(Math.Abs(full) * 0.25f), "polaire au trim : ±25 % de la physique");
        }

        [Test]
        public void PolarSinkWithSpeedbarMatchesTheFullPhysics()
        {
            float full = FullVario(40f, 0.8f, 0f, 0f, out _, out float fAir);
            float polar = PolarVario(40f, 0.8f, 0f, 0f, out _, out float pAir);
            TestContext.WriteLine($"ACCÉLÉRATEUR  physique : vario {full:F2} m/s, vitesse {fAir:F1} m/s | polaire : vario {polar:F2} m/s, vitesse {pAir:F1} m/s");
            Assert.That(fAir, Is.GreaterThan(PolarFlight.TrimMs + 1f), "l'accélérateur accélère la physique complète");
            Assert.That(polar, Is.EqualTo(full).Within(Math.Abs(full) * 0.35f), "polaire accélérée : ±35 % de la physique");
        }

        [Test]
        public void PolarTurnRateMatchesTheFullPhysicsCircle()
        {
            FullVario(30f, 0f, 0f, 0.5f, out float fTurn, out float fAir);
            float polar = PolarVario(30f, 0f, 0f, 0.5f, out float pTurn, out float pAir);
            TestContext.WriteLine($"VIRAGE 50 % frein  physique : {fTurn:F1} °/s, vitesse {fAir:F1} m/s | polaire : {pTurn:F1} °/s, vitesse {pAir:F1} m/s");
            Assert.That(fTurn, Is.GreaterThan(10f), "le frein tourne la voile complète");
            Assert.That(pTurn, Is.EqualTo(fTurn).Within(Math.Abs(fTurn) * 0.5f), "virage de la polaire : ±50 % de la physique");
        }

        [Test]
        public void PolarFlightIsDeterministic()
        {
            var a = new PolarFlight(); var b = new PolarFlight();
            a.Set(new Vector3(10f, 500f, 20f), 45f, 10f, 0f);
            b.Set(new Vector3(10f, 500f, 20f), 45f, 10f, 0f);
            var air = new ScenarioAir(new Vector3(1f, 0.5f, -2f));
            var c = new AiCommand { Turn = 0.3f, Speedbar = 0.2f };
            for (int i = 0; i < 5000; i++) { a.Step(Dt, air, Ground, i * Dt, c); b.Step(Dt, air, Ground, i * Dt, c); }
            Assert.AreEqual(a.X, b.X); Assert.AreEqual(a.Y, b.Y); Assert.AreEqual(a.Z, b.Z); Assert.AreEqual(a.HeadingDeg, b.HeadingDeg);
        }
    }
}
