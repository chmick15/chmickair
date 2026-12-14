using System;
using System.Numerics;
using NUnit.Framework;
using ChMickair.Sim;

// Parachute de secours (v19, v21 : 30 m et phase d'ouverture) : loi de descente, conditions d'ouverture, descente en vol isolée de la voile principale,
// posé sous secours, remballage au sol avant de repartir.
namespace ChMickair.Sim.Tests
{
    [Category("V19")]
    public class RescueTests
    {
        const float Dt = 1f / 120f;

        static Paraglider Flying(float altitudeM)
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, altitudeM, 0f), 0f);
            pg.Rescue.Equipped = true;
            return pg;
        }

        [Test]
        public void DescentSettlesAt5Point2()
        {
            Assert.AreEqual(RescueChute.DescentMs, RescueChute.DescentAt(1.2f, 30f), 1e-3f, "stabilisée après l'ouverture");
            Assert.AreEqual(1.2f, RescueChute.DescentAt(1.2f, 0f), 1e-5f, "à l'ouverture : la descente de départ");
            float at3 = RescueChute.DescentAt(10f, 3f);
            Assert.That(at3, Is.InRange(5.2f, 5.5f), "un secours ouvert vite (10 m/s) est à 5,2–5,5 m/s après 3 s");
        }

        [Test]
        public void CannotOpenWithoutTheItemOrHigh()
        {
            var c = new RescueChute();
            Assert.IsFalse(c.CanDeploy(true, 50f), "pas de secours porté");
            c.Equipped = true;
            Assert.IsFalse(c.CanDeploy(false, 50f), "hors vol : refusé");
            Assert.IsFalse(c.CanDeploy(true, RescueChute.MinDeployHeightM - 0.1f), "trop bas");
            Assert.IsTrue(c.CanDeploy(true, 50f));
        }

        [Test]
        public void OpeningPhaseLastsThreeSecondsWithAPeakAndALossOfAboutFifteenMetres()   // v21 : phase d'ouverture
        {
            Assert.AreEqual(3f, RescueChute.OpenPhaseS, 1e-5f);
            Assert.AreEqual(RescueChute.OpenPeakMs, RescueChute.DescentAt(1.2f, 1.5f), 1e-3f, "pic de descente à mi-phase");
            Assert.That(RescueChute.DescentAt(1.2f, 0.5f), Is.GreaterThan(1.2f), "le gonflage accélère la descente");
            float loss = 0f;
            for (float t = 0f; t < RescueChute.OpenPhaseS; t += Dt) loss += RescueChute.DescentAt(1.2f, t) * Dt;
            Assert.That(loss, Is.InRange(13f, 18f), "la phase d'ouverture fait perdre environ 15 m");
        }

        [Test]
        public void DeployNeedsThirtyMetresAtLeast()   // v21 : 30 m minimum (au lieu de 8 m)
        {
            Assert.AreEqual(30f, RescueChute.MinDeployHeightM, 1e-5f);
            var c = new RescueChute { Equipped = true };
            Assert.IsFalse(c.CanDeploy(true, 29.9f), "29,9 m : refusé");
            Assert.IsTrue(c.CanDeploy(true, 30f), "30 m : accepté");
            Assert.IsFalse(Flying(29f).DeployRescue(), "29 m : refusé en vol");
            Assert.IsTrue(Flying(32f).DeployRescue(), "32 m : ouvert");
        }

        [Test]
        public void OnceOpenItCannotOpenAgainUntilRepacked()
        {
            var c = new RescueChute { Equipped = true };
            c.Deploy(2f, Vector2.Zero);
            Assert.IsFalse(c.CanDeploy(true, 50f), "déjà ouvert");
            c.Land(5.2f);
            Assert.IsTrue(c.Used);
            Assert.IsFalse(c.CanDeploy(true, 50f), "posé : à remballer d'abord");
            c.Repack();
            Assert.IsFalse(c.Used);
            Assert.IsTrue(c.CanDeploy(true, 50f), "remballé : de nouveau prêt");
        }

        [Test]
        public void HardLandingFromSixMetresPerSecond()
        {
            var c = new RescueChute { Equipped = true };
            c.Deploy(0f, Vector2.Zero);
            c.Land(5.4f);
            Assert.IsFalse(c.HardLanding, "5,4 m/s : posé sous secours");
            var d = new RescueChute { Equipped = true };
            d.Deploy(0f, Vector2.Zero);
            d.Land(6.2f);
            Assert.IsTrue(d.HardLanding, "6,2 m/s : crash sous secours");
        }

        [Test]
        public void DeployIsRefusedOnTheGroundAndTooLow()
        {
            var ground = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere()) { };
            ground.Rescue.Equipped = true;
            ground.PrepareLaunch(Vector3.Zero, 0f);
            Assert.IsFalse(ground.DeployRescue(), "au sol : refusé");
            var low = Flying(4f);
            Assert.IsFalse(low.DeployRescue(), "4 m : trop bas");
            Assert.AreNotEqual(Paraglider.State.Rescue, low.CurrentState);
        }

        [Test]
        public void OpenRescueDescendsAtAboutFiveMetresPerSecondAndLands()
        {
            var pg = Flying(200f);
            Assert.IsTrue(pg.DeployRescue());
            Assert.AreEqual(Paraglider.State.Rescue, pg.CurrentState);
            for (int i = 0; i < (int)(10f / Dt); i++) pg.Step(Dt);
            float alt10 = pg.HeightAboveGround();
            for (int i = 0; i < (int)(10f / Dt); i++) pg.Step(Dt);
            float alt20 = pg.HeightAboveGround();
            Assert.That(alt10 - alt20, Is.InRange(49f, 55f), "10 s à 5,2 m/s ≈ 52 m");
            Assert.That(pg.Vario, Is.InRange(-5.5f, -5.0f), "le variomètre lit la descente sous secours");

            for (int i = 0; i < (int)(60f / Dt) && pg.CurrentState == Paraglider.State.Rescue; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "posé sous secours");
            Assert.IsTrue(pg.Rescue.Used);
            Assert.IsFalse(pg.Rescue.HardLanding);
            Assert.That(pg.Rescue.LandingVz, Is.InRange(5.0f, 5.6f));
            Assert.IsTrue(pg.PilotState.Standing, "le pilote est debout au posé");
            Assert.AreEqual(Paraglider.WingStowage.Spread, pg.Stowage, "la voile reste étalée au sol, à remballer");
            Assert.AreEqual("EVENT_RESCUE_LANDED", pg.EventText, "message du posé (pas de crash)");
        }

        [Test]
        public void RescueMustBeRepackedBeforeRelaunching()
        {
            var pg = Flying(120f);
            pg.DeployRescue();
            for (int i = 0; i < (int)(90f / Dt) && pg.CurrentState == Paraglider.State.Rescue; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState);
            Assert.IsFalse(pg.CanRelaunchFromLanded, "posé sous secours : pas de relance avant le remballage");
            Assert.IsTrue(pg.CanRepackRescue);
            Assert.IsTrue(pg.RepackRescue());
            Assert.IsFalse(pg.Rescue.Used);
            Assert.IsFalse(pg.CanRepackRescue);
        }

        [Test]
        public void GroundMenuOffersRepackAfterARescueLanding()
        {
            var pg = Flying(120f);
            pg.DeployRescue();
            for (int i = 0; i < (int)(90f / Dt) && pg.CurrentState == Paraglider.State.Rescue; i++) pg.Step(Dt);
            var items = GroundMenu.Items(pg);
            int rescue = items.FindIndex(i => i.Action == GroundAction.Rescue);
            int relaunch = items.FindIndex(i => i.Action == GroundAction.Relaunch);
            Assert.GreaterOrEqual(rescue, 0, "une ligne « remballer le secours »");
            Assert.IsTrue(items[rescue].Enabled);
            Assert.IsTrue(relaunch < 0 || rescue < relaunch, "remballer avant de repartir");
            Assert.IsFalse(relaunch >= 0 && items[relaunch].Enabled, "repartir est grisé tant que le secours n'est pas remballé");
        }

        [Test]
        public void LandedRescueStopsTheWingBeingPackedUntilItIsRepacked()   // v20 : le secours posé se remballe d'abord
        {
            var pg = Flying(120f);
            pg.DeployRescue();
            for (int i = 0; i < (int)(90f / Dt) && pg.CurrentState == Paraglider.State.Rescue; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState);
            Assert.IsFalse(pg.CanFold, "pas de pliage tant que le secours est posé");
            Assert.IsFalse(pg.StartFolding());
            Assert.AreEqual(Paraglider.WingStowage.Spread, pg.Stowage, "la voile reste étalée");
            var items = GroundMenu.Items(pg);
            Assert.AreEqual(GroundAction.Rescue, items[0].Action, "« remballer le secours » est la première ligne du menu");
            var pack = items.Find(i => i.Action == GroundAction.Pack);
            Assert.IsFalse(pack.Enabled, "ranger est grisé");
            Assert.AreEqual("GA_WHY_RESCUE_FIRST", GroundMenu.WhyKey(pg, GroundAction.Pack), "et dit pourquoi");
            Assert.IsTrue(pg.RepackRescue());
            Assert.IsTrue(pg.CanFold, "remballé : la voile se plie");
            Assert.IsTrue(pg.StartFolding());
        }

        [Test]
        public void PackingAwayAlwaysLeavesTheRescueStowed()   // v20 : au départ ou à la téléportation, le secours est prêt
        {
            var pg = Flying(120f);
            pg.DeployRescue();
            for (int i = 0; i < (int)(90f / Dt) && pg.CurrentState == Paraglider.State.Rescue; i++) pg.Step(Dt);
            Assert.IsTrue(pg.Rescue.Used);
            pg.PackAway(Vector3.Zero);
            Assert.IsFalse(pg.Rescue.Used, "le secours est remballé avec la voile");
            Assert.AreEqual(Paraglider.WingStowage.Packed, pg.Stowage);
        }

        [Test]
        public void MainCanopyIsBackNearThePilotAfterARescueLandingAndRepack()   // retours 14/12 : suspentes trop longues après le remballage
        {
            var pg = Flying(150f);
            pg.DeployRescue();
            for (int i = 0; i < (int)(90f / Dt) && pg.CurrentState == Paraglider.State.Rescue; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState);
            float d0 = (pg.CanopyWorldPosition() - pg.PilotWorldPosition()).Length();
            Assert.That(d0, Is.LessThan(pg.Spec.LineLength + 2f), "voile à côté du pilote au posé");
            Assert.IsTrue(pg.RepackRescue());
            for (int i = 0; i < 240; i++) pg.Step(Dt);
            float d1 = (pg.CanopyWorldPosition() - pg.PilotWorldPosition()).Length();
            Assert.That(d1, Is.LessThan(pg.Spec.LineLength + 2f), "voile toujours à côté du pilote après le remballage");
            Assert.IsFalse(float.IsNaN(d1));
        }

        [Test]
        public void MainCanopyPhysicsIsNotRunWhileRescueIsOpen()   // le secours isole la voile principale de sa simulation
        {
            var pg = Flying(150f);
            pg.DeployRescue();
            pg.Step(Dt);
            Assert.IsTrue(pg.Rescue.Open);
            Assert.AreEqual(0f, pg.CollapsedFraction, "voile principale : aucun effondrement simulé");
            Assert.AreEqual(Paraglider.State.Rescue, pg.CurrentState);
        }

        // --- Refonte du secours (retours de vol 10/12, § 3a-3e) ---

        [Test]
        public void ThrowThenInflateThenStableStages()   // 3b : lancer, gonflage, stable
        {
            var c = new RescueChute { Equipped = true };
            Assert.AreEqual(RescueChute.Stage.None, c.OpenStage);
            c.Deploy(1.2f, Vector2.Zero);
            Assert.AreEqual(RescueChute.Stage.Throw, c.OpenStage);
            Assert.AreEqual(0f, c.DomeInflation, 1e-6f, "pendant le lancer, la coupole n'est pas gonflée");
            for (float t = 0f; t < 1.5f; t += Dt) c.Advance(Dt, Vector2.Zero);
            Assert.AreEqual(RescueChute.Stage.Inflating, c.OpenStage);
            Assert.That(c.DomeInflation, Is.InRange(0.01f, 0.99f));
            for (float t = 0f; t < 2f; t += Dt) c.Advance(Dt, Vector2.Zero);
            Assert.AreEqual(RescueChute.Stage.Stable, c.OpenStage);
            Assert.AreEqual(1f, c.DomeInflation, 1e-5f);
        }

        [Test]
        public void DomeInflationAndMainDeflationAreMonotonicAndBounded()   // 3c, 3d
        {
            float prevI = 0f, prevD = 0f;
            for (float t = 0f; t <= 4f; t += 0.05f)
            {
                float i = RescueChute.DomeInflationAt(t), d = RescueChute.MainDeflationAt(t);
                Assert.That(i, Is.InRange(0f, 1f)); Assert.That(d, Is.InRange(0f, 1f));
                Assert.GreaterOrEqual(i, prevI - 1e-6f); Assert.GreaterOrEqual(d, prevD - 1e-6f);
                prevI = i; prevD = d;
            }
            Assert.AreEqual(0f, RescueChute.MainDeflationAt(0f), 1e-6f);
            Assert.AreEqual(1f, RescueChute.MainDeflationAt(RescueChute.MainDeflateS), 1e-5f);
            Assert.AreEqual(1f, RescueChute.DomeInflationAt(RescueChute.OpenPhaseS), 1e-5f);
        }

        [Test]
        public void MainWingDeflatesWhileTheDomeOpens()   // 3d : la voile principale ne reste pas pendante
        {
            var pg = Flying(300f);
            Assert.IsTrue(pg.DeployRescue());
            pg.Step(Dt);
            Assert.Less(pg.Rescue.MainDeflation, 0.05f, "au lancer, la voile est encore presque entière");
            for (int i = 0; i < (int)(3f / Dt); i++) pg.Step(Dt);
            Assert.AreEqual(1f, pg.Rescue.MainDeflation, 1e-4f, "3 s après : dégonflée et détachée");
            Assert.AreEqual(1f, pg.Rescue.DomeInflation, 1e-4f, "et la coupole est gonflée");
        }

        [Test]
        public void PilotIsUprightUnderTheRescueEvenIfTheWingLeftHimTilted()   // 3c : pas d'inclinaison anormale
        {
            var pg = Flying(300f);
            // Pilote très incliné à l'ouverture (voile en torsion).
            pg.Pilot.Orientation = Quaternion.Normalize(pg.Pilot.Orientation * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.9f));
            Assert.IsTrue(pg.DeployRescue());
            for (int i = 0; i < (int)(8f / Dt); i++) pg.Step(Dt);
            float upY = Vector3.Transform(Vector3.UnitY, pg.Pilot.Orientation).Y;
            Assert.Greater(upY, 0.97f, "après 8 s, le pilote est quasi vertical (< 14° d'inclinaison)");
            var dome = pg.RescueDomeWorldPosition() - pg.PilotWorldPosition();
            Assert.That(dome.Length(), Is.InRange(4.2f, 4.8f), "la coupole est au bout des suspentes");
            Assert.Greater(dome.Y, 4.0f, "au-dessus du pilote");
        }

        [Test]
        public void SwayDampsOut()   // 3c : oscillation amortie
        {
            float a0 = Math.Abs(RescueChute.SwayAt(0.2f, 0f));
            Assert.AreEqual(0.2f, a0, 1e-5f);
            float peakLate = 0f;
            for (float t = 12f; t < 16f; t += 0.01f) peakLate = Math.Max(peakLate, Math.Abs(RescueChute.SwayAt(0.2f, t)));
            Assert.Less(peakLate, 0.2f * 0.1f, "après 12 s l'oscillation est sous 10 % de l'amplitude de départ");
        }

        [Test]
        public void SteeringIsLimitedAndTurnsTheHeading()   // 3c : contrôle directionnel limité
        {
            var c = new RescueChute { Equipped = true };
            c.Deploy(1.2f, Vector2.Zero, 0f);
            for (float t = 0f; t < 3.2f; t += Dt) c.Advance(Dt, Vector2.Zero, 1f);
            float h0 = c.HeadingRad;
            for (float t = 0f; t < 2f; t += Dt) c.Advance(Dt, Vector2.Zero, 1f);
            float rate = (c.HeadingRad - h0) / 2f;
            Assert.AreEqual(RescueChute.MaxYawRateRadS, rate, 0.02f, "taux de virage plafonné");
            Assert.Greater(c.Drift.Length(), 0.3f, "une petite avancée dans le cap");
            Assert.Less(c.Drift.Length(), RescueChute.SteerGlideMs + 0.1f);
            var d = new RescueChute { Equipped = true };
            d.Deploy(1.2f, Vector2.Zero, 0f);
            for (float t = 0f; t < 0.5f; t += Dt) d.Advance(Dt, Vector2.Zero, 1f);
            Assert.AreEqual(0f, d.YawRateRad, 1e-6f, "pas de virage pendant le lancer");
        }

        [Test]
        public void BrakeInputTurnsThePilotUnderTheRescue()
        {
            var pg = Flying(400f);
            pg.DeployRescue();
            for (int i = 0; i < (int)(4f / Dt); i++) pg.Step(Dt);
            float h0 = pg.HeadingDeg;
            pg.CmdBrakeRight = 1f;
            for (int i = 0; i < (int)(3f / Dt); i++) pg.Step(Dt);
            float dh = pg.HeadingDeg - h0;
            if (dh < -180f) dh += 360f; if (dh > 180f) dh -= 360f;
            Assert.That(dh, Is.InRange(40f, 70f), "3 s à 0,35 rad/s ≈ 60°, vers la droite");
        }

        [Test]
        public void ResetClearsAnOpenOrLandedRescue()   // 3a : un « Recommencer » pendant l'ouverture ne bloque plus la voile
        {
            var pg = Flying(200f);
            pg.DeployRescue();
            for (int i = 0; i < 120; i++) pg.Step(Dt);
            Assert.IsTrue(pg.Rescue.Open);
            pg.StartInFlight(new Vector3(0f, 200f, 0f), 0f);
            Assert.AreEqual(RescueChute.Phase.Stowed, pg.Rescue.State, "remis rangé");
            Assert.AreEqual(Paraglider.State.Flying, pg.CurrentState);
            pg.Step(Dt);
            Assert.AreNotEqual(Paraglider.State.Rescue, pg.CurrentState);
            Assert.IsTrue(pg.DeployRescue(), "le secours peut s'ouvrir de nouveau");

            // posé sous secours puis départ en vol : plus à remballer
            var q = Flying(40f);
            q.DeployRescue();
            for (int i = 0; i < (int)(60f / Dt) && q.CurrentState == Paraglider.State.Rescue; i++) q.Step(Dt);
            Assert.IsTrue(q.Rescue.Used);
            q.StartInFlight(new Vector3(0f, 200f, 0f), 0f);
            Assert.IsFalse(q.Rescue.Used);
        }

        [Test]
        public void RepackRefusalsExplainWhy()   // 3a : retour d'information clair
        {
            var pg = Flying(200f);
            Assert.AreEqual("RESCUE_REPACK_FLYING", pg.RepackRescueRefusal(), "en vol");
            pg.DeployRescue();
            Assert.AreEqual("RESCUE_REPACK_FLYING", pg.RepackRescueRefusal(), "secours ouvert");
            for (int i = 0; i < (int)(120f / Dt) && pg.CurrentState == Paraglider.State.Rescue; i++) pg.Step(Dt);
            Assert.AreEqual("", pg.RepackRescueRefusal(), "posé sous secours : possible");
            Assert.IsTrue(pg.RepackRescue());
            Assert.AreEqual("RESCUE_ALREADY_PACKED", pg.RepackRescueRefusal());
        }
    }
}
