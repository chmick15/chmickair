using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// V33-RETRY-POSE (2026-12-07) : « Recommencer » pendant le relevé d'un crash. Retour client : « au décollage il a la
// dernière pose qu'il avait au sol, le décollage ne va pas et la voile s'étire ». Cause : la fraction couchée du crash
// (LyingFraction), la pose du pilote, la fermeture de la voile et les minuteries du crash survivaient à la remise en
// place (PackAway / SpreadNow / StartInFlight) ; la vue couchait encore le corps et y attachait la voile.
// Règle : tout départ (remise en place d'une leçon, téléportation, étalage, départ en vol) part d'un pilote debout et
// neutre, comme un parapente neuf, quel que soit l'instant du relevé.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33RetryPoseTests
    {
        const float Dt = 1f / 120f;
        static WingSpec Spec => WingSpec.BiosS();

        static void CrashHard(Paraglider pg)
        {
            pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
            pg.Pilot.Velocity = new Vector3(0f, -9f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < 25 * 120 && pg.CurrentState != Paraglider.State.Crashed; i++) pg.Step(Dt);
            for (int i = 0; i < 25 * 120 && !pg.CanopyDown; i++) pg.Step(Dt);
        }

        /// <summary>Crash, puis relevé arrêté à la fraction `frac` du mouvement (0 : tout de suite, 1 : fini) ;
        /// frac &lt; 0 : couché, relevé pas encore lancé.</summary>
        static Paraglider CrashedAndRising(float frac)
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            CrashHard(pg);
            Assert.AreEqual(Paraglider.State.Crashed, pg.CurrentState, "crash");
            if (frac < 0f) return pg;
            for (int i = 0; i < 10 * 120 && !pg.StandingUp; i++) { if (pg.CanStandUp) pg.StandUp(); else pg.Step(Dt); }
            Assert.IsTrue(pg.StandingUp, "relevé lancé");
            float lf0 = pg.LyingFraction;
            while (pg.StandingUp && pg.LyingFraction > lf0 * (1f - frac)) pg.Step(Dt);
            Assert.IsTrue(pg.StandingUp && pg.LyingFraction > 0f, "relevé en cours au moment de la remise en place");
            return pg;
        }

        static void AssertNeutralStanding(Paraglider pg, string what)
        {
            Assert.AreEqual(0f, pg.LyingFraction, what + " : plus de fraction couchée");
            Assert.AreEqual(0f, pg.CrashTimeS, what + " : minuterie du crash remise");
            Assert.IsFalse(pg.StandingUp, what + " : plus de relevé en cours");
            Assert.IsFalse(pg.PilotState.Lying, what + " : pose : pas couché");
            Assert.AreEqual(0f, pg.PilotState.LyingFraction, what + " : pose : fraction couchée nulle");
            Assert.AreEqual(0f, pg.CollapsedFraction, what + " : voile ouverte (plus de fermeture du crash)");
            Assert.IsFalse(pg.Stalled, what + " : pas de décrochage résiduel");
        }

        public static IEnumerable<TestCaseData> Instants()
        {
            yield return new TestCaseData(-1f).SetName("couché, relevé pas lancé");
            yield return new TestCaseData(0.03f).SetName("relevé : tout de suite");
            yield return new TestCaseData(0.5f).SetName("relevé : à mi-course");
            yield return new TestCaseData(0.95f).SetName("relevé : juste avant la fin");
        }

        [Test, TestCaseSource(nameof(Instants))]
        public void LessonRestartDuringStandUpStartsStandingAndNeutral(float frac)   // PlaceForLesson : PackAway puis SpreadNow
        {
            var pg = CrashedAndRising(frac);
            pg.PackAway(new Vector3(100f, 0f, 100f));
            AssertNeutralStanding(pg, "au sac");
            Assert.IsTrue(pg.SpreadNow(new Vector3(100f, 0f, 100f), 0.5f), "étalage immédiat accepté");
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState);
            AssertNeutralStanding(pg, "voile étalée");
            Assert.IsTrue(pg.PilotState.Standing, "pose : debout dès la remise en place (avant le premier pas)");
            pg.Step(Dt);
            AssertNeutralStanding(pg, "premier pas");
            Assert.IsTrue(pg.PilotState.Standing, "pose : debout");
        }

        [Test, TestCaseSource(nameof(Instants))]
        public void TeleportThenSpreadDuringStandUpStartsNeutral(float frac)   // « Aller à… », navette, refuge : PackAway puis E (BeginSpreading)
        {
            var pg = CrashedAndRising(frac);
            pg.PackAway(new Vector3(-200f, 0f, 50f));
            Assert.IsTrue(pg.BeginSpreading(new Vector3(-200f, 0f, 50f), 1f), "étalage accepté");
            for (int i = 0; i < 20 * 120 && pg.Stowage != Paraglider.WingStowage.Spread; i++)
            {
                pg.Step(Dt);
                Assert.AreEqual(0f, pg.PilotState.LyingFraction, "pendant l'étalage : jamais couché");
            }
            Assert.AreEqual(Paraglider.WingStowage.Spread, pg.Stowage);
            AssertNeutralStanding(pg, "étalée après la téléportation");
        }

        [Test, TestCaseSource(nameof(Instants))]
        public void AirStartDuringStandUpIsNotLying(float frac)   // leçon ou niveau qui part en vol, compétition (StartInFlight)
        {
            var pg = CrashedAndRising(frac);
            pg.PackAway(new Vector3(0f, 0f, 0f));
            pg.StartInFlight(new Vector3(0f, 200f, 0f), 0f);
            Assert.AreEqual(0f, pg.LyingFraction, "en vol : plus de fraction couchée");
            Assert.IsFalse(pg.PilotState.Lying || pg.PilotState.LyingFraction > 0f, "pose : pas couché");
            Assert.IsFalse(pg.PilotState.Standing, "pose en vol : assis dans la sellette");
            pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Flying, pg.CurrentState);
            Assert.AreEqual(0f, pg.LyingFraction);
        }

        /// <summary>Décollage (course, gonflage temporisé aux freins) jusqu'au vol, au plus 30 s ; renvoie la durée (s) ou NaN.</summary>
        static float LaunchTime(Paraglider pg)
        {
            for (int i = 0; i < 30 * 120; i++)
            {
                bool inflating = pg.CurrentState == Paraglider.State.Inflating;
                bool onGround = inflating || pg.CurrentState == Paraglider.State.Ground;
                pg.RunInput = onGround ? 1f : 0f;
                pg.RaiseInput = pg.RunInput;
                if (onGround) pg.CmdBrakeLeft = pg.CmdBrakeRight = inflating ? SimMath.Clamp((pg.InflationRate - 0.8f) / 0.6f, 0f, 1f) : 0.3f;
                pg.Step(Dt);
                Assert.AreEqual(0f, pg.PilotState.LyingFraction, "pendant le décollage : jamais couché");
                if (pg.CurrentState == Paraglider.State.Flying) return (i + 1) * Dt;
            }
            return float.NaN;
        }

        [Test, TestCaseSource(nameof(Instants))]
        public void TakeoffAfterRestartMatchesAFreshGlider(float frac)
        {
            var wind = new UniformWindAtmosphere(new Vector3(0f, 0f, 5f));
            var fresh = new Paraglider(Spec, FlightBench.FlatWorld(), wind);
            fresh.PackAway(new Vector3(100f, 0f, 100f));
            fresh.SpreadNow(new Vector3(100f, 0f, 100f), 0f);
            float tFresh = LaunchTime(fresh);

            var pg = CrashedAndRising(frac);
            pg.Atmosphere = wind;
            pg.PackAway(new Vector3(100f, 0f, 100f));
            pg.SpreadNow(new Vector3(100f, 0f, 100f), 0f);
            float t = LaunchTime(pg);
            TestContext.WriteLine($"décollage : neuf {tFresh:F2} s, après Recommencer {t:F2} s");
            Assert.IsFalse(float.IsNaN(tFresh), "référence : décollage d'un parapente neuf");
            Assert.IsFalse(float.IsNaN(t), "décollage après Recommencer");
            Assert.AreEqual(tFresh, t, 0.05f, "même décollage qu'un parapente neuf");
        }

        [Test]
        public void RepeatedRestartsNeverAccumulateState()   // 3 instants × 3 répétitions sur le même parapente
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            foreach (float frac in new[] { 0.03f, 0.5f, 0.95f })
                for (int rep = 0; rep < 3; rep++)
                {
                    pg.Atmosphere = new Atmosphere();
                    CrashHard(pg);
                    for (int i = 0; i < 10 * 120 && !pg.StandingUp; i++) { if (pg.CanStandUp) pg.StandUp(); else pg.Step(Dt); }
                    float lf0 = pg.LyingFraction;
                    while (pg.StandingUp && pg.LyingFraction > lf0 * (1f - frac)) pg.Step(Dt);
                    pg.PackAway(new Vector3(100f, 0f, 100f));
                    pg.SpreadNow(new Vector3(100f, 0f, 100f), 0f);
                    AssertNeutralStanding(pg, $"relevé {frac:P0}, essai {rep + 1}");
                    pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 5f));
                    Assert.IsFalse(float.IsNaN(LaunchTime(pg)), $"relevé {frac:P0}, essai {rep + 1} : décollage");
                }
        }
    }
}
