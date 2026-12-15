using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Socle multijoueur (Sim/Net) : format filaire, tampon de commandes, instantanés, recalage,
// horloge et config de session. Le transport (Fusion) n'existe pas ici : les tests simulent le
// réseau (gigue, pertes, trous) en rejouant les paquets à la main, ce qui permet de prouver
// l'architecture sans Photon — et de la re-tester après chaque modification de la physique.
namespace ChMickair.Sim.Tests
{
    static class NetHarness
    {
        public const float Dt = 1f / 120f;

        public static Paraglider InFlight(Vector3 pos, float headingRad = 0f, float speed = 10.5f)
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(pos, headingRad, speed);
            return pg;
        }

        /// <summary>Scénario de vol scripté : virage droit 30 % pendant `turnS`, accélérateur
        // pendant `barS`, puis freins deux mains (flare) pendant `flareS`. Renvoie la commande
        // de vol pour le temps `t` (s).</summary>
        /// <summary>Rampe de la touche de frein d'avant M1 (0 → 60 % à PullRate), recalculée pas à pas comme FlightControls : mêmes chiffres, même vol.</summary>
        static float KeyRamp(double t)
        {
            int n = (int)Math.Round(t / Dt);
            float v = 0f;
            for (int k = 0; k <= n; k++) v = SimMath.MoveToward(v, FlightControls.KeyBrakeMax, Dt * FlightControls.PullRate);
            return v;
        }

        public static FlightInput Script(double t, double turnS = 5, double barS = 5, double flareS = 4)
        {
            var fi = new FlightInput();
            if (t < turnS) fi.BrakeRightAxis = KeyRamp(t);   // gâchette à 60 % : le virage d'avant M1 (une touche seule plafonne désormais à 0,9 × le décrochage de la voile)
            else if (t < turnS + barS) fi.SpeedbarKey = true;
            else if (t < turnS + barS + flareS) { fi.BrakesBothKey = true; fi.BrakeFullKey = true; }
            return fi;
        }

        public static void StepScripted(Paraglider pg, FlightControls controls, double t, bool accessible = false)
        {
            controls.Apply(pg, Dt, accessible, Script(t));
            pg.Step(Dt);
        }
    }

    [TestFixture]
    public class NetInputTests
    {
        [Test]
        public void RoundTripKeepsKeysAndAxes()
        {
            var fi = new FlightInput
            {
                BrakeLeftKey = true, BrakesBothKey = false, BrakeFullKey = true, SpeedbarKey = true,
                BigEarsKey = false, BrakeRightKey = false,
                BrakeLeftAxis = 0.33f, BrakeRightAxis = 0.9f,
                ShiftLeft = 0f, ShiftRight = 0.5f, MoveForward = 0.8f,
            };
            var n = NetInput.FromFlightInput(in fi);
            var buffer = new byte[NetInput.EncodedSize];
            Assert.That(n.Encode(buffer), Is.EqualTo(NetInput.EncodedSize));
            var back = NetInput.Decode(buffer, NetInput.EncodedSize).ToFlightInput();

            Assert.That(back.BrakeLeftKey, Is.True);
            Assert.That(back.BrakeFullKey, Is.True);
            Assert.That(back.SpeedbarKey, Is.True);
            Assert.That(back.BrakesBothKey, Is.False);
            Assert.That(back.BrakeLeftAxis, Is.EqualTo(0.33f).Within(1f / 255f));
            Assert.That(back.BrakeRightAxis, Is.EqualTo(0.9f).Within(1f / 255f));
            // Sellette : seule la différence compte pour FlightControls (ShiftRight − ShiftLeft).
            Assert.That(back.ShiftRight - back.ShiftLeft, Is.EqualTo(0.5f).Within(1f / 127f));
            Assert.That(back.MoveForward, Is.EqualTo(0.8f).Within(1f / 255f));
        }

        [Test]
        public void PacketIsFiveBytes()
        {
            var fi = new FlightInput { BrakesBothKey = true, ShiftLeft = 0.2f };
            var n = NetInput.FromFlightInput(in fi);
            var buffer = new byte[8];
            Assert.That(n.Encode(buffer), Is.EqualTo(5));
        }

        [Test]
        public void ZeroInputRoundTripsToHandsUp()
        {
            var zero = default(FlightInput);
            var n = NetInput.FromFlightInput(in zero);
            var buffer = new byte[NetInput.EncodedSize];
            n.Encode(buffer);
            var back = NetInput.Decode(buffer, NetInput.EncodedSize).ToFlightInput();
            Assert.That(back.ShiftRight - back.ShiftLeft, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(back.MoveForward, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(back.BrakeLeftKey || back.BrakeRightKey || back.BrakesBothKey
                        || back.SpeedbarKey || back.BigEarsKey, Is.False);
        }

        [Test]
        public void ShortPacketDecodesToZero()
        {
            var back = NetInput.Decode(new byte[] { 1, 2 }, 2);
            Assert.That(back.BrakeLeftKey, Is.False);
            Assert.That(back.MoveForward, Is.EqualTo(0f));
        }
    }

    [TestFixture]
    public class NetInputBufferTests
    {
        static NetInput Input(float move = 0f) => new NetInput { MoveForward = move };

        [Test]
        public void ServesMostRecentPacketAtOrBeforeTick()
        {
            var b = new NetInputBuffer();
            Assert.That(b.Push(100, Input(0.1f)), Is.True);
            Assert.That(b.Push(108, Input(0.5f)), Is.True);
            Assert.That(b.Sample(100).MoveForward, Is.EqualTo(0.1f).Within(1e-6f));
            Assert.That(b.Sample(107).MoveForward, Is.EqualTo(0.1f).Within(1e-6f));
            Assert.That(b.Sample(108).MoveForward, Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(b.Sample(119).MoveForward, Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(b.Starved, Is.False);
        }

        [Test]
        public void RejectsDuplicatesAndLatePackets()
        {
            var b = new NetInputBuffer();
            Assert.That(b.Push(100, Input()), Is.True);
            Assert.That(b.Push(100, Input()), Is.False, "doublon");
            Assert.That(b.Push(108, Input()), Is.True);
            Assert.That(b.Push(104, Input()), Is.False, "paquet en retard");
        }

        [Test]
        public void RejectsHugeGapAndLetsSessionResync()
        {
            var b = new NetInputBuffer();
            Assert.That(b.Push(100, Input()), Is.True);
            Assert.That(b.Push(100 + NetInputBuffer.MaxLagTicks + 1, Input()), Is.False);
            Assert.That(b.Push(100 + NetInputBuffer.MaxLagTicks, Input()), Is.True, "à la limite, ça passe");
        }

        [Test]
        public void HoldsLastInputThroughAGap()
        {
            var b = new NetInputBuffer();
            b.Push(100, Input(0.4f));
            b.Push(108, Input(0.6f));   // le paquet à 116 est « perdu »
            Assert.That(b.Sample(117).MoveForward, Is.EqualTo(0.6f).Within(1e-6f), "trou : tenir la dernière");
            Assert.That(b.Starved, Is.False, "un trou court n'est pas une pénurie");
            Assert.That(b.Sample(140).MoveForward, Is.EqualTo(0.6f).Within(1e-6f));
            Assert.That(b.Starved, Is.True, "silence de 0,25 s : pénurie signalée");
        }

        [Test]
        public void StreamAliveWithinReachIsNotStarved()
        {
            var b = new NetInputBuffer();
            // Flux lent mais régulier (un paquet toutes les 24 ticks, 5 Hz) : entre deux
            // paquets, le prochain est en vue (moins de `StarveAfterTicks`), pas de pénurie.
            for (int t = 0; t <= 240; t += 24) b.Push(t, Input(0.5f));
            for (int t = 0; t <= 240; t += 6) b.Sample(t);
            Assert.That(b.Starved, Is.False);
        }

        [Test]
        public void ServingStaleInputFlagsStarved()
        {
            var b = new NetInputBuffer();
            b.Push(0, Input(0.7f));
            b.Push(240, Input(0.7f));   // trou de 2 s au milieu
            Assert.That(b.Sample(120).MoveForward, Is.EqualTo(0.7f).Within(1e-6f), "la dernière commande est servie");
            Assert.That(b.Starved, Is.True, "1 s de commande rejouée : signal honnête de pénurie");
        }

        [Test]
        public void BeforeFirstPacketHandsUpAndAfterResetZero()
        {
            var b = new NetInputBuffer();
            Assert.That(b.Sample(50).MoveForward, Is.EqualTo(0f), "rien reçu : mains en l'air");
            b.Push(100, Input(1f));
            b.Sample(101);
            b.Reset();
            Assert.That(b.Sample(200).MoveForward, Is.EqualTo(0f), "après reset : zéro, pas la dernière commande");
        }
    }

    [TestFixture]
    public class NetSnapshotTests
    {
        [Test]
        public void CaptureReadsPublicStateAndReseedRebuildsFlight()
        {
            var a = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), MathF.PI / 2f);
            var controls = new FlightControls();
            for (int i = 0; i < 5 * 120; i++) NetHarness.StepScripted(a, controls, i * NetHarness.Dt);

            var snap = NetSnapshot.Capture(a.Pilot.Position.Length() > 0 ? 600 : 600, a);
            Assert.That(snap.State, Is.EqualTo(Paraglider.State.Flying));
            Assert.That(snap.SpeedMs, Is.GreaterThan(5f));

            var b = NetHarness.InFlight(new Vector3(0f, 1200f, 500f));
            snap.ApplyHard(b);
            Assert.That(b.CurrentState, Is.EqualTo(Paraglider.State.Flying), "reprise en vol propre");
            Assert.That(snap.ErrorM(b), Is.LessThan(1f), "recalage fort : pilote à la position de l'instantané");
            float speed = MathF.Sqrt(b.Pilot.Velocity.X * b.Pilot.Velocity.X + b.Pilot.Velocity.Z * b.Pilot.Velocity.Z);
            Assert.That(speed, Is.EqualTo(snap.SpeedMs).Within(1.5f));
            for (int i = 0; i < 3 * 120; i++) { b.Step(NetHarness.Dt); }
            Assert.That(b.CurrentState, Is.EqualTo(Paraglider.State.Flying));
            Assert.That(float.IsNaN(b.Pilot.Position.X) || float.IsNaN(b.Pilot.Position.Y), Is.False, "aucun NaN après reprise");
        }

        [Test]
        public void WireRoundTripKeepsState()
        {
            var pg = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 1f);
            var controls = new FlightControls();
            for (int i = 0; i < 2 * 120; i++) NetHarness.StepScripted(pg, controls, i * NetHarness.Dt);
            var snap = NetSnapshot.Capture(777, pg);

            var buffer = new byte[NetSnapshot.EncodedSize];
            Assert.That(snap.Encode(buffer), Is.EqualTo(NetSnapshot.EncodedSize));
            var back = NetSnapshot.Decode(buffer, NetSnapshot.EncodedSize);

            Assert.That(back.Tick, Is.EqualTo(777L));
            Assert.That(back.Position, Is.EqualTo(snap.Position).Within(1e-3f));
            Assert.That(back.Velocity, Is.EqualTo(snap.Velocity).Within(1e-3f));
            Assert.That(back.CanopyHeadingDeg, Is.EqualTo(snap.CanopyHeadingDeg).Within(1e-3f));
            Assert.That(back.State, Is.EqualTo(snap.State));
            Assert.That(back.FeetOnGround, Is.EqualTo(snap.FeetOnGround));
        }
    }

    [TestFixture]
    public class NetReconcilerTests
    {
        [Test]
        public void BelowToleranceDoesNothing()
        {
            var pg = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var snap = NetSnapshot.Capture(0, pg);   // capturé sur le même état
            var r = new NetReconciler();
            r.Observe(snap);
            Assert.That(r.Correct(pg, NetHarness.Dt), Is.EqualTo(NetCorrection.None));
            Assert.That(snap.ErrorM(pg), Is.LessThan(NetReconciler.TolM));
        }

        [Test]
        public void SoftCorrectionConvergesWithoutOvershoot()
        {
            // v34 : instantanés en repère monde, frais à chaque tick (le test d'avant comparait un instantané vieux de 3 s à un
            // pilote qui avait volé 3 s de plus, ce que seul le repère local rendait « proche »).
            var a = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var b = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var ca = new FlightControls();
            var cb = new FlightControls();
            for (int i = 0; i < 3 * 120; i++)
            {
                NetHarness.StepScripted(a, ca, i * NetHarness.Dt);
                NetHarness.StepScripted(b, cb, i * NetHarness.Dt);
            }
            // Perturbation : l'état local du pilote distant a dérivé de quelques mètres.
            NetSnapshot.Capture(0, b).Nudge(b, new Vector3(6f, 2f, 4f), new Vector3(1f, 0f, 0.5f));   // pilote et voile décalés ensemble : une vraie dérive
            float start = NetSnapshot.Capture(360, a).ErrorM(b);
            Assert.That(start, Is.GreaterThan(5f));

            var r = new NetReconciler();
            float worst = 0f;
            var seen = new HashSet<NetCorrection>();
            for (int i = 3 * 120; i < 6 * 120; i++)
            {
                NetHarness.StepScripted(a, ca, i * NetHarness.Dt);
                NetHarness.StepScripted(b, cb, i * NetHarness.Dt);
                var snap = NetSnapshot.Capture(i, a);
                r.Observe(snap);
                seen.Add(r.Correct(b, NetHarness.Dt));
                worst = MathF.Max(worst, snap.ErrorM(b));
                Assert.That(float.IsNaN(b.Pilot.Position.X), Is.False);
            }
            var last = NetSnapshot.Capture(0, a);
            Assert.That(seen, Does.Contain(NetCorrection.Soft), "le rattrapage doux a travaillé");
            Assert.That(seen, Does.Not.Contain(NetCorrection.Hard), "6 m : pas de recalage fort");
            Assert.That(last.ErrorM(b), Is.LessThan(NetReconciler.TolM), "convergé vers l'instantané");
            Assert.That(worst, Is.LessThan(start + 0.5f), "l'écart n'a jamais dépassé le point de départ");
        }

        [Test]
        public void HardCorrectionBeyondThreshold()
        {
            var a = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var controls = new FlightControls();
            for (int i = 0; i < 3 * 120; i++) NetHarness.StepScripted(a, controls, i * NetHarness.Dt);
            var snap = NetSnapshot.Capture(360, a);

            var b = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);   // v34 : mêmes coordonnées monde (l'instantané est en repère monde)
            for (int i = 0; i < 3 * 120; i++) NetHarness.StepScripted(b, controls, i * NetHarness.Dt);
            b.Pilot.Position += new Vector3(120f, 0f, 0f);   // 120 m d'écart : au-delà de HardM

            var r = new NetReconciler();
            r.Observe(snap);
            Assert.That(r.Correct(b, NetHarness.Dt), Is.EqualTo(NetCorrection.Hard));
            Assert.That(snap.ErrorM(b), Is.LessThan(1f), "recalé franchement sur l'instantané");
            Assert.That(b.CurrentState, Is.EqualTo(Paraglider.State.Flying));
        }

        [Test]
        public void StateMismatchReportsInsteadOfReseeding()
        {
            var a = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            a.Step(NetHarness.Dt);
            var snap = NetSnapshot.Capture(10, a);
            snap.State = Paraglider.State.Landed;   // le pilote distant s'est posé

            var b = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            b.Step(NetHarness.Dt);
            var before = b.Pilot.Position;

            var r = new NetReconciler();
            r.Observe(snap);
            Assert.That(r.Correct(b, NetHarness.Dt), Is.EqualTo(NetCorrection.StateMismatch));
            Assert.That(b.Pilot.Position, Is.EqualTo(before), "aucune écriture : la session clôt le pilote");
        }

        [Test]
        public void NudgeMovesPilotAndCanopyTogether()
        {
            var pg = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            pg.Step(NetHarness.Dt);
            float arcBefore = (pg.Canopy.Position - pg.Pilot.Position).Length();
            var snap = NetSnapshot.Capture(1, pg);
            snap.Nudge(pg, new Vector3(0.5f, 0.25f, -0.5f), Vector3.Zero);
            float arcAfter = (pg.Canopy.Position - pg.Pilot.Position).Length();
            Assert.That(MathF.Abs(arcAfter - arcBefore), Is.LessThan(1e-4f), "l'arc des suspentes est préservé");
        }
    }

    [TestFixture]
    public class NetClockTests
    {
        [Test]
        public void KeepsSmallestOffsetEstimate()
        {
            var clock = new NetClock();
            Assert.That(clock.Ready, Is.False);
            Assert.That(clock.Observe(1000, 700), Is.True, "première observation : +300");
            Assert.That(clock.OffsetTicks, Is.EqualTo(300));
            Assert.That(clock.Observe(1200, 850), Is.False, "paquet plus lent (+350), estimation ignorée");
            Assert.That(clock.Observe(1200, 950), Is.True, "paquet plus rapide : +250");
            Assert.That(clock.OffsetTicks, Is.EqualTo(250));
            Assert.That(clock.ToLocal(1500), Is.EqualTo(1250));
        }

        [Test]
        public void ResetClears()
        {
            var clock = new NetClock();
            clock.Observe(100, 90);
            clock.Reset();
            Assert.That(clock.Ready, Is.False);
            Assert.That(clock.OffsetTicks, Is.EqualTo(0));
        }
    }

    [TestFixture]
    public class NetSessionConfigTests
    {
        [Test]
        public void JsonRoundTrip()
        {
            var c = new NetSessionConfig
            {
                RegionId = "ceillac",
                WeatherPreset = "blue_morning",
                WeatherSeed = 42,
                StartSimTime = 3600,
                StartTick = 432000,
            };
            c.Pilots.Add(new NetPilotEntry { Id = "p1", Name = "Ch'Mick", WingModel = "bios_s", Size = "M" });
            c.Pilots.Add(new NetPilotEntry { Id = "p2", Name = "Gaspard", WingModel = "volta_13", Size = "S" });

            var back = NetSessionConfig.Decode(c.Encode());
            Assert.That(back.RegionId, Is.EqualTo("ceillac"));
            Assert.That(back.WeatherPreset, Is.EqualTo("blue_morning"));
            Assert.That(back.WeatherSeed, Is.EqualTo(42));
            Assert.That(back.StartTick, Is.EqualTo(432000L));
            Assert.That(back.Pilots.Count, Is.EqualTo(2));
            Assert.That(back.Pilots[0].Name, Is.EqualTo("Ch'Mick"));
            Assert.That(back.Pilots[1].Size, Is.EqualTo("S"));
        }

        [Test]
        public void EncodeIsDeterministic()
        {
            var a = new NetSessionConfig { RegionId = "r", WeatherPreset = "p", WeatherSeed = 7 };
            a.Pilots.Add(new NetPilotEntry { Id = "p1", Name = "A", WingModel = "w", Size = "M" });
            var b = new NetSessionConfig { RegionId = "r", WeatherPreset = "p", WeatherSeed = 7 };
            b.Pilots.Add(new NetPilotEntry { Id = "p1", Name = "A", WingModel = "w", Size = "M" });
            Assert.That(a.Encode(), Is.EqualTo(b.Encode()));
        }

        [Test]
        public void BadJsonDecodesToEmpty()
        {
            var c = NetSessionConfig.Decode("not json");
            Assert.That(c.RegionId, Is.Empty);
            Assert.That(c.Pilots.Count, Is.EqualTo(0));
        }
    }

    /// <summary>L'épreuve de bout en bout : deux parapentes pilotés par le même scénario,
    // dont l'un reçoit ses commandes « par le réseau » (gigue, pertes, trous) et se recale
    // sur des instantanés à 1 Hz. Preuve de l'architecture sans transport réel.</summary>
    [TestFixture]
    public class NetSessionSimulationTests
    {
        const int SnapshotEveryTicks = 120;   // 1 Hz
        const double DurationS = 20;

        [Test]
        public void SameInputsSameWorldIsBitIdentical()
        {
            var a = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var b = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var ca = new FlightControls();
            var cb = new FlightControls();
            for (int i = 0; i < (int)(DurationS * 120); i++)
            {
                NetHarness.StepScripted(a, ca, i * NetHarness.Dt);
                NetHarness.StepScripted(b, cb, i * NetHarness.Dt);
            }
            Assert.That(b.Pilot.Position, Is.EqualTo(a.Pilot.Position), "déterminisme : mêmes entrées, même monde");
            Assert.That(b.CurrentState, Is.EqualTo(Paraglider.State.Flying));
        }

        [Test]
        public void JitterAndLossesStayBoundedWithSnapshots()
        {
            var local = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var remote = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var localControls = new FlightControls();
            var remoteControls = new FlightControls();
            var buffer = new NetInputBuffer();
            var reconciler = new NetReconciler();
            var rng = new Rng(20260101);   // gigue et pertes déterministes (reproductibles)

            int total = (int)(DurationS * 120);
            int nextSnapshotTick = SnapshotEveryTicks;
            for (int i = 0; i < total; i++)
            {
                // Le pilote distant émet ses commandes à 15 Hz, visées 8 ticks plus tard
                // (une demi-gigue moyenne) ; ~8 % des paquets sont perdus.
                if (i % 8 == 0 && rng.Randf() > 0.08f)
                {
                    int jitter = rng.Randi(9);                  // 0..8 ticks de gigue
                    var fi = NetHarness.Script(i * NetHarness.Dt);
                    buffer.Push(i + 8 + jitter, NetInput.FromFlightInput(in fi));
                }

                NetHarness.StepScripted(local, localControls, i * NetHarness.Dt);

                var net = buffer.Sample(i);
                remoteControls.Apply(remote, NetHarness.Dt, false, net.ToFlightInput());
                remote.Step(NetHarness.Dt);
                if (buffer.Starved) reconciler.Reset();   // le pilote ne répond plus : on attend

                // Instantanés : à chaque seconde, le client distant nous envoie où il EST,
                // et le réconciliateur recadre notre simulation de son vol.
                if (i >= nextSnapshotTick)
                {
                    var snap = NetSnapshot.Capture(i, local);   // chez lui, il est comme « local »
                    reconciler.Observe(snap);
                    nextSnapshotTick += SnapshotEveryTicks;
                }
                reconciler.Correct(remote, NetHarness.Dt);
            }

            Assert.That(float.IsNaN(remote.Pilot.Position.X) || float.IsNaN(remote.Pilot.Position.Y), Is.False, "aucun NaN");
            Assert.That(remote.CurrentState, Is.EqualTo(Paraglider.State.Flying), "le vol distant reste sain");
            float finalGap = Vector3.Distance(local.Pilot.Position, remote.Pilot.Position);
            Assert.That(finalGap, Is.LessThan(25f), $"écart final contenu par les instantanés (mesuré : {finalGap:F1} m)");
        }

        [Test]
        public void CleanStreamStaysVeryClose()
        {
            var local = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var remote = NetHarness.InFlight(new Vector3(0f, 1500f, 0f), 0f);
            var localControls = new FlightControls();
            var remoteControls = new FlightControls();
            var buffer = new NetInputBuffer();
            var reconciler = new NetReconciler();

            int total = (int)(DurationS * 120);
            int nextSnapshotTick = SnapshotEveryTicks;
            for (int i = 0; i < total; i++)
            {
                if (i % 8 == 0)
                {
                    var fi = NetHarness.Script(i * NetHarness.Dt);
                    buffer.Push(i + 8, NetInput.FromFlightInput(in fi));   // latence fixe de 8 ticks
                }
                NetHarness.StepScripted(local, localControls, i * NetHarness.Dt);
                var net = buffer.Sample(i);
                remoteControls.Apply(remote, NetHarness.Dt, false, net.ToFlightInput());
                remote.Step(NetHarness.Dt);
                if (i >= nextSnapshotTick)
                {
                    reconciler.Observe(NetSnapshot.Capture(i, local));
                    nextSnapshotTick += SnapshotEveryTicks;
                }
                reconciler.Correct(remote, NetHarness.Dt);
            }
            float finalGap = Vector3.Distance(local.Pilot.Position, remote.Pilot.Position);
            Assert.That(finalGap, Is.LessThan(8f), $"flux propre : quasi coïncidence (mesuré : {finalGap:F1} m)");
        }
    }
}
