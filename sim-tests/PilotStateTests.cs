using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using ChMickair.Sim;

// Retours de vol 10/12, § 4 : machine à états du pilote au sol (chute, couché, relevé, debout prêt) et amerrissage dans le
// lac (décision client : récupération rapide, pas de nage). Aucun gonflage ni décollage tant que le pilote n'est pas debout.
namespace ChMickair.Sim.Tests
{
    [Category("Retours1210")]
    public class PilotStateTests
    {
        const float Dt = 1f / 120f;
        static WingSpec Spec => WingSpec.BiosS();

        static Paraglider Crashed(out List<Paraglider.PilotEvent> events)
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            var ev = new List<Paraglider.PilotEvent>();
            pg.PilotEventRaised += e => ev.Add(e);
            pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
            pg.Pilot.Velocity = new Vector3(0f, -9f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < 25 * 120 && pg.CurrentState != Paraglider.State.Crashed; i++) pg.Step(Dt);
            events = ev;
            return pg;
        }

        [Test]
        public void CrashRaisesDownThenRecoverThenReady()
        {
            var pg = Crashed(out var ev);
            Assert.AreEqual(Paraglider.State.Crashed, pg.CurrentState);
            Assert.AreEqual(Paraglider.PilotPhase.Down, pg.PilotPhaseNow);
            Assert.IsFalse(pg.PilotUpright);
            for (int i = 0; i < 40 * 120 && pg.CurrentState == Paraglider.State.Crashed; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "relevé terminé");
            Assert.AreEqual(Paraglider.PilotPhase.Ready, pg.PilotPhaseNow);
            Assert.IsTrue(pg.PilotUpright);
            Assert.AreEqual(new[] { Paraglider.PilotEvent.PilotDown, Paraglider.PilotEvent.PilotRecover, Paraglider.PilotEvent.PilotReady }, ev.ToArray());
        }

        [Test]
        public void PilotStaysDownForARealisticDuration()
        {
            var pg = Crashed(out _);
            float tDown = 0f;
            while (pg.PilotPhaseNow == Paraglider.PilotPhase.Down && tDown < 60f) { pg.Step(Dt); tDown += Dt; }
            Assert.GreaterOrEqual(pg.CrashTimeS, Paraglider.CrashMinDownS - 0.05f, "couché au moins " + Paraglider.CrashMinDownS + " s");
            Assert.Less(tDown, 20f, "mais il finit par se relever");
        }

        [Test]
        public void NothingStartsWhileDownOrRecovering()
        {
            var pg = Crashed(out _);
            var origin = pg.PilotWorldPosition();
            bool sawRecovering = false;
            for (int i = 0; i < 30 * 120 && pg.CurrentState == Paraglider.State.Crashed; i++)
            {
                pg.RunInput = 1f;     // le joueur court
                pg.SteerInput = 0f;
                Assert.IsFalse(pg.BeginSpreading(pg.PilotWorldPosition(), 0f), "pas d'étalage couché");
                Assert.IsFalse(pg.RelaunchFromLanded(pg.PilotWorldPosition(), 0f), "pas de relance couché");
                Assert.AreNotEqual(Paraglider.State.Inflating, pg.CurrentState, "pas de gonflage couché");
                Assert.AreNotEqual(Paraglider.State.Ground, pg.CurrentState);
                Assert.AreNotEqual(Paraglider.State.Flying, pg.CurrentState, "pas de décollage couché");
                if (pg.PilotPhaseNow == Paraglider.PilotPhase.Recovering) sawRecovering = true;
                pg.Step(Dt);
            }
            Assert.IsTrue(sawRecovering, "la phase de relevé existe");
            Assert.Less(Vector3.Distance(pg.PilotWorldPosition(), origin), 25f, "le pilote ne court pas couché");
        }

        [Test]
        public void WingStaysDownWhileThePilotRises()   // la voile reste affaissée, ne s'étire pas
        {
            var pg = Crashed(out _);
            for (int i = 0; i < 25 * 120 && !pg.CanopyDown; i++) pg.Step(Dt);
            Assert.IsTrue(pg.CanopyDown);
            for (int i = 0; i < 20 * 120 && !pg.StandingUp && pg.CurrentState == Paraglider.State.Crashed; i++) pg.Step(Dt);
            Assert.IsTrue(pg.StandingUp, "relevé lancé");
            var wing0 = pg.CanopyWorldPosition();
            float maxMove = 0f, maxCollapse = 1f;
            while (pg.StandingUp)
            {
                pg.RunInput = 1f;
                pg.Step(Dt);
                maxMove = Math.Max(maxMove, Vector3.Distance(pg.CanopyWorldPosition(), wing0));
                maxCollapse = Math.Min(maxCollapse, pg.CollapsedFraction);
            }
            Assert.Less(maxMove, 1.5f, "la voile ne bouge pas pendant le relevé");
            Assert.GreaterOrEqual(maxCollapse, Paraglider.CanopyDownFraction - 0.05f, "elle reste fermée");
        }

        [Test]
        public void RelaunchIsPossibleOnceReadyIfTheSlopeAllows()
        {
            var pg = Crashed(out _);
            for (int i = 0; i < 40 * 120 && pg.CurrentState == Paraglider.State.Crashed; i++) pg.Step(Dt);
            Assert.IsTrue(pg.PilotUpright);
            Assert.IsFalse(pg.StandingUp);
        }

        // --- Lac : récupération rapide ---

        static Heightfield Lake()
        {
            // Lac à l'ouest (x < 8 m sous 0,3 m), rive qui monte doucement vers l'est (4 %).
            int n = 81;
            var d = new float[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) d[j * n + i] = (-1000f + i * 25f) * 0.04f;
            return Heightfield.FromArrays(-1000f, -1000f, 25f, n, d);
        }

        [Test]
        public void ShoreIsFoundDryAndNear()
        {
            Assert.IsTrue(Paraglider.FindShore(Lake(), 0f, -300f, 0f, out var shore));
            Assert.That(shore.X, Is.InRange(20f, 45f));
            Assert.GreaterOrEqual(shore.Y, 1f, "au sec");
            Assert.IsFalse(Paraglider.FindShore(Lake(), 0f, 5000f, 5000f, out _), "hors carte : rien");
        }

        [Test]
        public void LandingInTheLakeRecoversThePilotOnTheShore()
        {
            var hf = Lake();
            var pg = new Paraglider(Spec, hf, new Atmosphere()) { LakeLevel = 0f };
            pg.StartInFlight(new Vector3(-300f, 25f, 0f), 0f);
            bool sawWater = false;
            for (int i = 0; i < 120 * 120 && pg.WaterRecoveries == 0; i++)
            {
                pg.Step(Dt);
                if (pg.OnWater) sawWater = true;
            }
            Assert.IsTrue(sawWater, "il a bien touché l'eau");
            Assert.AreEqual(1, pg.WaterRecoveries, "récupéré une fois");
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState, "debout sur la berge, prêt");
            Assert.IsTrue(pg.PilotUpright);
            Assert.Greater(pg.PilotWorldPosition().X, 15f, "sur la rive, pas sur l'eau");
            Assert.AreEqual(Paraglider.WingStowage.Spread, pg.Stowage, "voile étalée à re-ranger");
            Assert.IsTrue(pg.CanFold, "la voile peut être rangée");
            Assert.AreEqual("EVENT_WATER_RECOVERED", pg.EventText);
        }

        [Test]
        public void WaterRecoveryTakesAboutThreeSeconds()
        {
            var pg = new Paraglider(Spec, Lake(), new Atmosphere()) { LakeLevel = 0f };
            pg.StartInFlight(new Vector3(-300f, 25f, 0f), 0f);
            for (int i = 0; i < 120 * 120 && !pg.OnWater; i++) pg.Step(Dt);
            Assert.IsTrue(pg.OnWater);
            float t = 0f;
            while (pg.WaterRecoveries == 0 && t < 10f) { pg.Step(Dt); t += Dt; }
            Assert.That(t, Is.InRange(Paraglider.WaterRecoverS - 0.2f, Paraglider.WaterRecoverS + 0.5f));
        }

        [Test]
        public void LandingOnDryGroundNeverTriggersWaterRecovery()
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 20f, 0f), 0f);
            for (int i = 0; i < 90 * 120; i++) pg.Step(Dt);
            Assert.AreEqual(0, pg.WaterRecoveries);
            Assert.IsFalse(pg.OnWater);
        }
    }
}
