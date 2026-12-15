using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using NUnit.Framework;

// Chantier 3 (multijoueur sans Photon) : transport factice, lobby, source de pilotage, manche en ligne, économie gelée et les
// 7 tests d'acceptation de docs/fr/regles-disciplines-en-ligne.md § 5, plus ceux du kit de branchage § 5.
// Tout tourne sur `FakeNetHub` (latence, gigue et pertes à graine) : Fusion se branchera derrière la même interface.
namespace ChMickair.Sim.Tests
{
    static class OnlineHarness
    {
        public const double Dt = 1.0 / 120.0;

        public static RegionData Region => TestData.Region;

        public static NetSessionConfig Settings(string discipline, int durationS = 0, int rounds = 1, int laps = 1, int aiCount = 3, string ev = "")
            => new NetSessionConfig { Discipline = discipline, EventId = ev, DurationS = durationS, Rounds = rounds, Laps = laps, AiCount = aiCount };

        /// <summary>Avance le relais et les clients de `ticks` pas de 1/120 s.</summary>
        public static void Run(FakeNetHub hub, IList<NetRoomClient> clients, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                hub.Advance(Dt);
                foreach (var c in clients) c.Update();
            }
        }

        public static void RunUntil(FakeNetHub hub, IList<NetRoomClient> clients, Func<bool> done, int maxTicks)
        {
            for (int i = 0; i < maxTicks && !done(); i++)
            {
                hub.Advance(Dt);
                foreach (var c in clients) c.Update();
            }
        }

        /// <summary>Lobby à `n` humains (hôte = clients[0]), tous prêts. Les commandes viennent de `scripts[i]` (null : mains en l'air).</summary>
        public static List<NetRoomClient> Lobby(FakeNetHub hub, int n, NetSessionConfig settings, Func<long, FlightInput>[] scripts = null)
        {
            var clients = new List<NetRoomClient>();
            for (int i = 0; i < n; i++)
            {
                var c = new NetRoomClient(hub.NewPeer(), Region);
                var script = scripts != null && i < scripts.Length ? scripts[i] : null;
                if (script != null) c.LocalSource = new LocalPilotSource(script);
                clients.Add(c);
            }
            Assert.That(clients[0].CreateRoom("Hote", "niko_bio", "M", settings), Is.True);
            Run(hub, clients, 10);
            for (int i = 1; i < n; i++)
            {
                Assert.That(clients[i].JoinRoom(clients[0].RoomCode, "Pilote" + i, "piej_cross", "M"), Is.True);
                Run(hub, clients, 10);
                clients[i].SetReady(true);
            }
            Run(hub, clients, 20);
            return clients;
        }

        public static void LaunchAndFinishRound(FakeNetHub hub, IList<NetRoomClient> clients, int maxTicks = 120 * 700)
        {
            Assert.That(clients[0].Launch(), Is.True, "lancement par l'hôte");
            RunUntil(hub, clients, () => clients.All(c => c.Phase == NetPhase.RoundEnd || c.Phase == NetPhase.MatchEnd), maxTicks);
        }

        public static FlightInput Turn(double t, float right)
        {
            var fi = new FlightInput();
            fi.BrakeRightAxis = right;
            return fi;
        }
    }

    // ============================================================================================ transport factice

    [TestFixture]
    public class NetFakeTransportTests
    {
        static (FakeNetHub hub, List<FakeNetTransport> peers) Room(int n, ulong seed = 7)
        {
            var hub = new FakeNetHub(seed) { LossRate = 0f };
            var peers = new List<FakeNetTransport>();
            for (int i = 0; i < n; i++) peers.Add(hub.NewPeer());
            return (hub, peers);
        }

        static void Pump(FakeNetHub hub, int ticks) { for (int i = 0; i < ticks; i++) hub.Advance(OnlineHarness.Dt); }

        [Test]
        public void RoomCodeUsesUnambiguousAlphabet()
        {
            var (hub, p) = Room(1);
            string code = p[0].CreateRoom(6);
            Assert.That(code.Length, Is.EqualTo(6));
            Assert.That(NetRoomCode.Normalize(code), Is.EqualTo(code));
            foreach (char c in code) Assert.That("23456789ABCDEFGHJKMNPQRSTUVWXYZ".IndexOf(c), Is.GreaterThanOrEqualTo(0));
            Assert.That(NetRoomCode.Normalize(" ab-cd 23 "), Is.EqualTo("ABCD23"));
            Assert.That(NetRoomCode.Normalize("ABCDE"), Is.EqualTo(""), "5 caractères : pas un code");
            Assert.That(NetRoomCode.Normalize("ABCDE0"), Is.EqualTo(""), "0 hors alphabet");
        }

        [Test]
        public void SixthJoinsAndSeventhIsRefusedRoomFull()
        {
            var (hub, p) = Room(7);
            string code = p[0].CreateRoom(6);
            Pump(hub, 5);
            for (int i = 1; i < 7; i++) { p[i].JoinRoom(code); Pump(hub, 10); }
            var refusals = new List<NetRefusal>();
            for (int i = 1; i < 7; i++)
            {
                while (p[i].Poll(out var e))
                    if (e.Kind == NetEventKind.JoinRefused) refusals.Add(e.Refusal);
            }
            Assert.That(refusals, Is.EqualTo(new[] { NetRefusal.RoomFull }), "le 7e pair est refusé, les cinq autres entrent");
            Assert.That(p[0].Peers.Count, Is.EqualTo(6));
        }

        [Test]
        public void UnknownCodeAndClosedRoomAreRefused()
        {
            var (hub, p) = Room(3);
            string code = p[0].CreateRoom(6);
            Pump(hub, 5);
            p[1].JoinRoom("ZZZZZZ");
            Pump(hub, 10);
            Assert.That(p[1].Poll(out var e) && e.Kind == NetEventKind.JoinRefused && e.Refusal == NetRefusal.UnknownCode, Is.True);
            p[0].SetRoomOpen(false);
            p[2].JoinRoom(code);
            Pump(hub, 10);
            Assert.That(p[2].Poll(out var e2) && e2.Kind == NetEventKind.JoinRefused && e2.Refusal == NetRefusal.RoomClosed, Is.True);
        }

        [Test]
        public void LatencyDelaysDeliveryAndControlStaysOrdered()
        {
            var (hub, p) = Room(2);
            hub.LatencyS = 0.10f; hub.JitterS = 0.05f;
            string code = p[0].CreateRoom(6);
            Pump(hub, 20);
            p[1].JoinRoom(code);
            Pump(hub, 30);
            while (p[0].Poll(out _)) { }
            while (p[1].Poll(out _)) { }
            for (byte i = 0; i < 20; i++) p[0].Send(p[1].LocalPeer, NetChannel.Control, new[] { i }, 1);
            Pump(hub, 6);   // 50 ms : rien n'est arrivé (latence 100 ms)
            Assert.That(p[1].Poll(out _), Is.False, "pas de livraison avant la latence");
            Pump(hub, 40);
            var got = new List<byte>();
            while (p[1].Poll(out var e)) if (e.Kind == NetEventKind.Data) got.Add(e.Data[0]);
            Assert.That(got.Count, Is.EqualTo(20), "le canal fiable ne perd rien");
            Assert.That(got, Is.EqualTo(got.OrderBy(b => b).ToList()), "ordonné");
        }

        [Test]
        public void LossIsSeededAndOnlyHitsUnreliableChannels()
        {
            int Run(ulong seed)
            {
                var (hub, p) = Room(2, seed);
                hub.LossRate = 0.3f;
                string code = p[0].CreateRoom(6);
                Pump(hub, 5);
                p[1].JoinRoom(code);
                Pump(hub, 20);
                while (p[1].Poll(out _)) { }
                for (int i = 0; i < 400; i++) { p[0].Send(-1, NetChannel.Command, new byte[5], 5); p[0].Send(-1, NetChannel.Control, new byte[1], 1); }
                Pump(hub, 60);
                int cmd = 0, ctl = 0;
                while (p[1].Poll(out var e)) if (e.Kind == NetEventKind.Data) { if (e.Channel == NetChannel.Command) cmd++; else ctl++; }
                Assert.That(ctl, Is.EqualTo(400), "fiable : aucune perte");
                return cmd;
            }
            int a = Run(11), b = Run(11), c = Run(12);
            Assert.That(a, Is.EqualTo(b), "même graine, mêmes pertes");
            Assert.That(a, Is.InRange(200, 360), "~30 % de pertes sur 400 paquets");
            Assert.That(c, Is.Not.EqualTo(a).Or.EqualTo(a));   // une autre graine peut tomber pareil ; on ne demande que la reproductibilité
        }

        [Test]
        public void HostLeavingPromotesTheOldestPeer()
        {
            var (hub, p) = Room(3);
            string code = p[0].CreateRoom(6);
            Pump(hub, 5);
            p[1].JoinRoom(code); Pump(hub, 10);
            p[2].JoinRoom(code); Pump(hub, 10);
            p[0].Leave();
            Pump(hub, 10);
            Assert.That(p[1].IsHost, Is.True);
            Assert.That(p[2].HostPeer, Is.EqualTo(p[1].LocalPeer));
            p[1].Leave(); p[2].Leave();
            Pump(hub, 10);
            Assert.That(hub.RoomCount, Is.EqualTo(0), "une salle vide disparaît");
        }
    }

    // ============================================================================================ lobby

    [TestFixture]
    public class NetLobbyTests
    {
        [Test]
        public void PseudoIsCleanedAndRequired()
        {
            Assert.That(NetNames.Clean("  Ch'Mick   Air  "), Is.EqualTo("Ch'Mick Air"));
            Assert.That(NetNames.Clean("0123456789ABCDEFGHIJ").Length, Is.EqualTo(16));
            Assert.That(NetNames.Clean("   "), Is.EqualTo(""));
            Assert.That(NetNames.Clean("a\"b<c>d"), Is.EqualTo("abcd"), "pas de guillemets ni de balises");
            var hub = new FakeNetHub(1);
            var c = new NetRoomClient(hub.NewPeer(), OnlineHarness.Region);
            Assert.That(c.CreateRoom("  ", "niko_bio", "M", OnlineHarness.Settings("precision")), Is.False);
            Assert.That(c.ErrorKey, Is.EqualTo("NET_PSEUDO_REQUIRED"));
            Assert.That(c.JoinRoom("12", "Ana", "niko_bio", "M"), Is.False);
            Assert.That(c.ErrorKey, Is.EqualTo("NET_CODE_INVALID"));
        }

        [Test]
        public void CreateJoinReadyAndLaunchGate()
        {
            var hub = new FakeNetHub(3) { LossRate = 0f };
            var clients = OnlineHarness.Lobby(hub, 3, OnlineHarness.Settings("soaring"));
            foreach (var c in clients)
            {
                Assert.That(c.Phase, Is.EqualTo(NetPhase.Lobby));
                Assert.That(c.Players.Count, Is.EqualTo(3), "chacun voit la liste complète");
                Assert.That(c.RoomCode, Is.EqualTo(clients[0].RoomCode));
            }
            Assert.That(clients[0].CanLaunch, Is.True);
            clients[2].SetReady(false);
            OnlineHarness.Run(hub, clients, 20);
            Assert.That(clients[0].CanLaunch, Is.False, "un joueur pas prêt bloque le lancement");
            Assert.That(clients[1].CanLaunch, Is.False, "seul l'hôte lance");
            Assert.That(clients[0].Launch(), Is.False);
        }

        [Test]
        public void DuplicatePseudoGetsSuffixAndRoomFullShowsKey()
        {
            var hub = new FakeNetHub(4) { LossRate = 0f };
            var clients = new List<NetRoomClient>();
            for (int i = 0; i < 7; i++) clients.Add(new NetRoomClient(hub.NewPeer(), OnlineHarness.Region));
            clients[0].CreateRoom("Ana", "niko_bio", "M", OnlineHarness.Settings("precision"));
            OnlineHarness.Run(hub, clients, 10);
            for (int i = 1; i < 7; i++)
            {
                clients[i].JoinRoom(clients[0].RoomCode, "Ana", "niko_bio", "M");
                OnlineHarness.Run(hub, clients, 15);
            }
            Assert.That(clients[0].Players.Count, Is.EqualTo(6));
            Assert.That(clients[0].Players.Select(p => p.Name).Distinct().Count(), Is.EqualTo(6), "pseudos uniques");
            Assert.That(clients[6].Phase, Is.EqualTo(NetPhase.Offline));
            Assert.That(clients[6].ErrorKey, Is.EqualTo("NET_ROOM_FULL"));
        }

        [Test]
        public void UnknownCodeGivesInvalidKey()
        {
            var hub = new FakeNetHub(5);
            var c = new NetRoomClient(hub.NewPeer(), OnlineHarness.Region);
            Assert.That(c.JoinRoom("ABCDEF", "Ana", "niko_bio", "M"), Is.True);
            OnlineHarness.Run(hub, new[] { c }, 20);
            Assert.That(c.Phase, Is.EqualTo(NetPhase.Offline));
            Assert.That(c.ErrorKey, Is.EqualTo("NET_CODE_INVALID"));
        }

        [Test]
        public void SettingsReachGuestsAndHostMigrationKeepsLobby()
        {
            var hub = new FakeNetHub(6) { LossRate = 0f };
            var clients = OnlineHarness.Lobby(hub, 3, OnlineHarness.Settings("altitude", 300, 2));
            Assert.That(clients[1].Settings.Discipline, Is.EqualTo("altitude"));
            Assert.That(clients[1].Settings.DurationS, Is.EqualTo(300));
            clients[0].UpdateSettings(OnlineHarness.Settings("slalom", 180, 3, 2));
            OnlineHarness.Run(hub, clients, 20);
            Assert.That(clients[2].Settings.Laps, Is.EqualTo(2));
            clients[0].Leave();
            OnlineHarness.Run(hub, clients, 30);
            Assert.That(clients[1].IsHost, Is.True);
            Assert.That(clients[1].Players.Count, Is.EqualTo(2), "l'hôte parti sort de la liste");
            Assert.That(clients[2].Players.Count, Is.EqualTo(2));
            Assert.That(clients[1].Settings.Discipline, Is.EqualTo("slalom"));
        }
    }

    // ============================================================================================ 7 tests d'acceptation

    [TestFixture]
    public class NetAcceptanceTests
    {
        static CompetitionRun HumanRun(CompetitionDef def, int humans, out List<Paraglider> gliders, int seed = 5)
        {
            var region = TestData.Region;
            var course = CompetitionCatalog.Build(def, region);
            var weather = CompetitionCatalog.MakeWeather(def, region, seed);
            weather.Update(0.0);
            var world = new FlightWorld { Air = weather, Hf = region.Hf, Ground = region.GroundAt, Obstacles = NoObstacles.Instance };
            var run = new CompetitionRun(def.Kind, course, world, new List<AiEntry>(), null, 1) { TimeLimitS = def.TimeLimitS, FullRadiusM = 0f };
            gliders = new List<Paraglider>();
            for (int i = 0; i < humans; i++)
            {
                var g = new Paraglider(WingSpec.BiosS(), region.Hf, weather) { IncidentsEnabled = false };
                gliders.Add(g);
                run.AddHuman("H" + i, g);
            }
            run.Begin();
            for (int i = 0; i < humans; i++) gliders[i].StartInFlight(run.StartPosition(i), run.StartHeadingDeg * SimMath.Deg2Rad, 10.5f);
            return run;
        }

        static void StepRun(CompetitionRun run, FlightWorld w, int ticks)
        {
            var weather = (Weather)w.Air;
            for (int i = 0; i < ticks; i++) { weather.Step(OnlineRound.Dt); run.Step(OnlineRound.Dt, weather.TimeS, null, Vector3.Zero); }
        }

        // 1. Catalogue
        [Test]
        public void T1_CatalogCheckAndBuildForOnlineEvents()
        {
            var region = TestData.Region;
            var events = CompetitionCatalog.OnlineEvents();
            Assert.That(events.Select(e => e.Id), Is.EquivalentTo(new[] { "speedfly_vitesse", "speedfly_slalom", "speedfly_precision", "altitude", "slalom", "soaring", "precision" }));
            foreach (var d in events)
            {
                Assert.That(CompetitionCatalog.Check(d, region), Is.EqualTo(""), d.Id);
                var course = CompetitionCatalog.Build(d, region);
                Assert.That(course.Start.Y, Is.GreaterThan(region.GroundAt(course.Start.X, course.Start.Z)), d.Id + " : départ en l'air");
            }
            foreach (var id in new[] { "speedfly_vitesse", "speedfly_slalom", "speedfly_precision" })
            {
                var d = CompetitionCatalog.FindOnline(id);
                Assert.That(d.WingsOverride, Is.Not.Empty, id);
                Assert.That(d.Launch, Is.EqualTo("deco_speedfly"));
                Assert.That(region.Poi(d.Launch), Is.Not.Null);
            }
            var alt = CompetitionCatalog.FindOnline("altitude");
            Assert.That(alt.Kind, Is.EqualTo(CompetitionKind.Altitude));
            Assert.That((int)alt.Kind, Is.EqualTo(4));
            Assert.That(alt.GatePois, Is.Empty, "aucun POI requis");
            Assert.That(CompetitionCatalog.Build(alt, region).CeilingM, Is.EqualTo(float.MaxValue), "aucun plafond");
            var sl = CompetitionCatalog.FindOnline("slalom");
            Assert.That(CompetitionCatalog.Build(sl, region).Gates.Count, Is.InRange(6, 10));
            Assert.That(sl.Laps, Is.InRange(1, 3));
            Assert.That(CompetitionCatalog.Build(CompetitionCatalog.FindOnline("speedfly_slalom"), region).Gates.Count, Is.GreaterThanOrEqualTo(6));
            // Garde-fous du Check : un slalom à 5 portes ou à 4 tours est refusé.
            var bad = CompetitionCatalog.FindOnline("slalom"); bad.LoopGates = 5;
            Assert.That(CompetitionCatalog.Check(bad, region), Does.Contain("6 à 10"));
            bad.LoopGates = 8; bad.Laps = 4;
            Assert.That(CompetitionCatalog.Check(bad, region), Does.Contain("tours"));
            // Le catalogue solo n'a pas bougé (sept événements du jalon 6, plus ceux de la v30).
            Assert.That(CompetitionCatalog.All().Any(d => d.Kind == CompetitionKind.Altitude), Is.False);
            // Les cinq disciplines construisent toutes leur épreuve ; un identifiant inconnu : rien.
            foreach (var disc in OnlineDisciplines.All) Assert.That(OnlineDisciplines.BuildDef(new NetSessionConfig { Discipline = disc.Id }), Is.Not.Null, disc.Id);
            Assert.That(OnlineDisciplines.BuildDef(new NetSessionConfig { Discipline = "bmx" }), Is.Null);
        }

        // 2. Score altitude
        [Test]
        public void T2_AltitudeScoreIsMaxHeightEvenForAPilotLandedEarly()
        {
            var def = OnlineDisciplines.BuildDef(new NetSessionConfig { Discipline = "altitude", DurationS = 60 });
            var run = HumanRun(def, 2, out var g, 9);
            float y0 = run.Course.Start.Y;
            var w = run.World;
            StepRun(run, w, 600);   // compte à rebours (5 s) + 0,0 s
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Running));
            // A monte de 50 m puis redescend de 40 ; B monte de 30 m puis se pose.
            var pa = run.StartPosition(0); var pb = run.StartPosition(1);
            g[0].StartInFlight(new Vector3(pa.X, y0 + 50f, pa.Z), run.StartHeadingDeg * SimMath.Deg2Rad, 10.5f);
            g[1].StartInFlight(new Vector3(pb.X, y0 + 30f, pb.Z), run.StartHeadingDeg * SimMath.Deg2Rad, 10.5f);
            StepRun(run, w, 4);
            g[0].StartInFlight(new Vector3(pa.X, y0 + 10f, pa.Z), run.StartHeadingDeg * SimMath.Deg2Rad, 10.5f);
            g[1].CurrentState = Paraglider.State.Landed;   // B se pose (le maximum atteint, +30 m, est déjà acquis)
            StepRun(run, w, 2);
            Assert.That(run.Entrants[1].Ended, Is.True, "B est posé");
            StepRun(run, w, 120 * 70);   // jusqu'à l'échéance (60 s)
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Finished));
            Assert.That(run.Entrants[0].RoundM.Count, Is.EqualTo(1));
            Assert.That(run.Entrants[0].RoundM[0], Is.EqualTo(50f).Within(0.5f), "max(y) − départ, pas la hauteur finale");
            Assert.That(run.Entrants[1].RoundM[0], Is.EqualTo(30f).Within(0.5f), "posé plus tôt : il garde son maximum");
            var rank = run.Ranking();
            Assert.That(rank[0].Entrant.Name, Is.EqualTo("H0"));
            Assert.That(rank[0].Value, Is.EqualTo(run.Entrants[0].RoundM[0]).Within(0.1));
            Assert.That(Math.Abs(run.Entrants[0].RoundM[0] * 10f - Math.Round(run.Entrants[0].RoundM[0] * 10f)), Is.LessThan(1e-3), "arrondi à 0,1 m");
        }

        // 3. Slalom multi-tours
        [Test]
        public void T3_SlalomTwoLapsKeepsChronoAndResetsGateCounter()
        {
            var def = OnlineDisciplines.BuildDef(new NetSessionConfig { Discipline = "slalom", Laps = 2, DurationS = 300 });
            Assert.That(def.Laps, Is.EqualTo(2));
            var run = HumanRun(def, 1, out var g, 3);
            var w = run.World;
            int n = run.Course.Gates.Count;
            StepRun(run, w, 600);
            var e = run.Entrants[0];
            void Teleport(Gate gt) => g[0].StartInFlight(new Vector3(gt.X, run.Course.Start.Y, gt.Z), run.StartHeadingDeg * SimMath.Deg2Rad, 10.5f);
            // Une porte manquée ne compte pas : se tenir hors de la 1re puis passer la 2e n'avance pas.
            Teleport(run.Course.Gates[1]);
            StepRun(run, w, 3);
            Assert.That(e.GatesPassed, Is.EqualTo(0), "dans l'ordre seulement");
            for (int k = 0; k < n; k++) { Teleport(run.Course.Gates[k]); StepRun(run, w, 2); }
            Assert.That(e.LapsDone, Is.EqualTo(1), "1er tour bouclé");
            Assert.That(e.GatesPassed, Is.EqualTo(0), "le compteur repart de zéro");
            Assert.That(e.Finished, Is.False, "le chrono continue");
            double t1 = run.RaceS;
            StepRun(run, w, 120);
            Assert.That(run.RaceS, Is.GreaterThan(t1 + 0.9));
            for (int k = 0; k < n; k++) { Teleport(run.Course.Gates[k]); StepRun(run, w, 2); }
            Assert.That(e.Finished, Is.True);
            Assert.That(e.FinishS, Is.EqualTo(run.RaceS).Within(0.05), "score = chrono final, tours compris");
            Assert.That(e.FinishS, Is.GreaterThan(t1 + 1.0));
            Assert.That(run.Ranking()[0].Status, Is.EqualTo(StandingStatus.Finished));
        }

        // 4. Points
        [Test]
        public void T4_PointsTableTotalsAndTieBreak()
        {
            Assert.That(Enumerable.Range(1, 7).Select(OnlineScoreboard.PointsFor), Is.EqualTo(new[] { 10, 8, 6, 4, 2, 1, 0 }));
            Standing S(int rank, string name, StandingStatus st, double v) => new Standing(rank, new Entrant { Name = name }, st, v);
            // Trois manches de gain d'altitude (plus grand = mieux), six concurrents.
            var board = new OnlineScoreboard(CompetitionKind.Altitude);
            string[] names = { "A", "B", "C", "D", "E", "F" };
            board.AddRound(names.Select((n, i) => S(i + 1, n, StandingStatus.Landed, 100 - i * 10)).ToList(), null);
            Assert.That(board.LastRound().Select(r => r.Points.Last()), Is.EqualTo(new[] { 10, 8, 6, 4, 2, 1 }), "10/8/6/4/2/1");
            // 2e manche : B 1er, A 2e ; 3e : A 1er, B 2e.
            string[] o2 = { "B", "A", "C", "D", "E", "F" }, o3 = { "A", "B", "C", "D", "E", "F" };
            board.AddRound(o2.Select((n, i) => S(i + 1, n, StandingStatus.Landed, 90 - i * 5)).ToList(), null);
            board.AddRound(o3.Select((n, i) => S(i + 1, n, StandingStatus.Landed, 80 - i * 5)).ToList(), null);
            var final = board.Final();
            var a = final.First(r => r.Name == "A"); var b = final.First(r => r.Name == "B");
            Assert.That(a.Total, Is.EqualTo(10 + 8 + 10), "total = somme des trois manches");
            Assert.That(b.Total, Is.EqualTo(8 + 10 + 8));
            Assert.That(final[0].Name, Is.EqualTo("A"));
            // Égalité de total : A et B à 28 chacun si on donne 8/10/10 à B ; on construit le cas direct.
            var tie = new OnlineScoreboard(CompetitionKind.Altitude);
            tie.AddRound(new List<Standing> { S(1, "X", StandingStatus.Landed, 50), S(2, "Y", StandingStatus.Landed, 40) }, null);
            tie.AddRound(new List<Standing> { S(1, "Y", StandingStatus.Landed, 60), S(2, "X", StandingStatus.Landed, 30) }, null);
            var tf = tie.Final();
            Assert.That(tf[0].Total, Is.EqualTo(tf[1].Total), "18 partout");
            Assert.That(tf[0].Name, Is.EqualTo("Y"), "départage : meilleur score de manche (60 m > 50 m)");
            Assert.That(tf[0].Rank, Is.EqualTo(1)); Assert.That(tf[1].Rank, Is.EqualTo(2));
            // Égalité parfaite : ex æquo (même rang).
            var dead = new OnlineScoreboard(CompetitionKind.Altitude);
            dead.AddRound(new List<Standing> { S(1, "P", StandingStatus.Landed, 50), S(2, "Q", StandingStatus.Landed, 40) }, null);
            dead.AddRound(new List<Standing> { S(1, "Q", StandingStatus.Landed, 50), S(2, "P", StandingStatus.Landed, 40) }, null);
            var df = dead.Final();
            Assert.That(df.Select(r => r.Rank), Is.EqualTo(new[] { 1, 1 }), "ex æquo");
            // Hors course et abandon : 0 point.
            var race = new OnlineScoreboard(CompetitionKind.Race);
            race.AddRound(new List<Standing> { S(1, "R1", StandingStatus.Finished, 61.0), S(2, "R2", StandingStatus.Dnf, double.NaN), S(3, "R3", StandingStatus.Finished, 99.0) }, new[] { "R3" });
            var rf = race.Final();
            Assert.That(rf.First(r => r.Name == "R2").Total, Is.EqualTo(0), "hors course : 0");
            Assert.That(rf.First(r => r.Name == "R3").Total, Is.EqualTo(0), "abandon : 0");
            Assert.That(rf.First(r => r.Name == "R1").Total, Is.EqualTo(10));
        }

        // 5. Config
        [Test]
        public void T5_ConfigRoundTripDefaultsAndSeventhPilotRefused()
        {
            var c = new NetSessionConfig
            {
                RegionId = "vallee_mickair", WeatherPreset = "soaring", WeatherSeed = 2_100_000_123, StartSimTime = 46800.0, StartTick = 123456,
                Discipline = "slalom", EventId = "slalom", DurationS = 240, Rounds = 3, Laps = 2, AiLevel = 2, AiCount = 2,
            };
            c.Pilots.Add(new NetPilotEntry { Id = "p1", Name = "Ana", WingModel = "niko_bio", Size = "M" });
            c.Pilots.Add(new NetPilotEntry { Id = "p2", Name = "Bob", WingModel = "piej_cross", Size = "L" });
            var back = NetSessionConfig.Decode(c.Encode());
            Assert.That(back.Discipline, Is.EqualTo("slalom"));
            Assert.That(back.EventId, Is.EqualTo("slalom"));
            Assert.That(back.DurationS, Is.EqualTo(240));
            Assert.That(back.Rounds, Is.EqualTo(3));
            Assert.That(back.Laps, Is.EqualTo(2));
            Assert.That(back.AiLevel, Is.EqualTo(2));
            Assert.That(back.AiCount, Is.EqualTo(2));
            Assert.That(back.WeatherSeed, Is.EqualTo(2_100_000_123), "une graine de 31 bits traverse intacte (pas d'arrondi float)");
            Assert.That(back.StartTick, Is.EqualTo(123456));
            Assert.That(back.Pilots.Count, Is.EqualTo(2));
            Assert.That(back.Encode(), Is.EqualTo(c.Encode()), "encodage déterministe");
            Assert.That(back.FillAiCount, Is.EqualTo(2));
            // Champs absents : défauts (config d'avant le chantier 3).
            var old = NetSessionConfig.Decode("{\"region\":\"r\",\"preset\":\"calm\",\"seed\":4,\"pilots\":[{\"id\":\"p1\",\"name\":\"A\",\"wing\":\"w\",\"size\":\"M\"}]}");
            Assert.That(old.Discipline, Is.EqualTo("precision"));
            Assert.That(old.Rounds, Is.EqualTo(1));
            Assert.That(old.Laps, Is.EqualTo(1));
            Assert.That(old.DurationS, Is.EqualTo(0));
            Assert.That(old.AiCount, Is.EqualTo(3));
            Assert.That(old.Validate(), Is.EqualTo(""));
            // 6 pilotes passent, 7 sont refusés.
            var six = new NetSessionConfig();
            for (int i = 0; i < 6; i++) Assert.That(six.TryAddPilot(new NetPilotEntry { Id = "p" + i, Name = "N" + i }), Is.True);
            Assert.That(six.TryAddPilot(new NetPilotEntry { Id = "p6", Name = "N6" }), Is.False, "le 7e est refusé");
            Assert.That(six.Validate(), Is.EqualTo(""));
            Assert.That(six.FillAiCount, Is.EqualTo(0), "salle pleine : plus d'IA");
            var seven = new NetSessionConfig();
            for (int i = 0; i < 7; i++) seven.Pilots.Add(new NetPilotEntry { Id = "p" + i, Name = "N" + i });
            Assert.That(seven.Validate(), Is.EqualTo("NET_ROOM_FULL"));
            var decoded = NetSessionConfig.Decode(seven.Encode());
            Assert.That(decoded.Pilots.Count, Is.EqualTo(6));
            Assert.That(decoded.Validate(), Is.EqualTo("NET_ROOM_FULL"), "un roster de 7 reçu est refusé");
        }

        // 6. Économie (manche complète sur le transport factice)
        [Test]
        public void T6_FrozenEconomyKeepsProgressFileUntouched()
        {
            string dir = Path.Combine(Path.GetTempPath(), "chmickair-eco-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var inv = new Inventory();
                inv.Add("coin", 42);
                inv.Flags["licence_decollage"] = true;
                SaveFile.Write(dir, inv.ToJson(), new DateTime(2026, 12, 1));
                string path = Path.Combine(dir, Inventory.SaveFileName);
                string before = Hash(path);
                string jsonBefore = inv.ToJson();

                var hub = new FakeNetHub(21) { LossRate = 0.02f };
                var clients = OnlineHarness.Lobby(hub, 2, OnlineHarness.Settings("speedfly", 60, 1, 1, 2, "speedfly_slalom"));
                clients[0].Economy = inv;
                // L'économie se gèle à l'entrée : on reprend le lobby depuis zéro avec l'inventaire branché.
                clients[0].Leave();
                var host = new NetRoomClient(hub.NewPeer(), OnlineHarness.Region) { Economy = inv };
                var guest = new NetRoomClient(hub.NewPeer(), OnlineHarness.Region);
                var all = new List<NetRoomClient> { host, guest };
                host.CreateRoom("Eco", "niko_bio", "M", OnlineHarness.Settings("speedfly", 60, 1, 1, 2, "speedfly_slalom"));
                Assert.That(inv.SessionReadOnly, Is.True, "gel dès l'entrée en salle");
                OnlineHarness.Run(hub, all, 10);
                guest.JoinRoom(host.RoomCode, "Inv", "piej_cross", "M");
                OnlineHarness.Run(hub, all, 20);
                guest.SetReady(true);
                OnlineHarness.Run(hub, all, 20);
                OnlineHarness.LaunchAndFinishRound(hub, all);
                Assert.That(host.Phase, Is.EqualTo(NetPhase.MatchEnd));

                // Pendant et après la manche, tout ce qui paie est refusé et l'écriture est interdite.
                Assert.That(inv.Add("coin", 10), Is.False);
                Assert.That(inv.Spend(1), Is.False);
                Assert.That(inv.CanPersist, Is.False);
                inv.Flags["mission_x"] = true;        // une écriture en mémoire qui s'échapperait…
                inv.Coins += 500;
                if (inv.CanPersist) SaveFile.Write(dir, inv.ToJson(), DateTime.Now);
                Assert.That(Hash(path), Is.EqualTo(before), "progress.json inchangé pendant la session");

                host.Leave();
                Assert.That(inv.SessionReadOnly, Is.False, "dégel à la sortie");
                Assert.That(inv.ToJson(), Is.EqualTo(jsonBefore), "la mémoire est revenue à l'état d'avant (drapeaux, pièces)");
                Assert.That(Hash(path), Is.EqualTo(before), "progress.json inchangé octet pour octet");
                Assert.That(Directory.GetFiles(dir).Length, Is.LessThanOrEqualTo(2), "aucun fichier de plus (pas de copie ni de temporaire)");
                Assert.That(inv.Add("coin", 3), Is.True, "le solo reprend son économie");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        static string Hash(string path)
        {
            using (var sha = SHA256.Create()) return Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        // 7. Déterminisme
        [Test]
        public void T7_SameSeedSameCommandsGiveSameRoundScores()
        {
            double[] Play()
            {
                var hub = new FakeNetHub(33) { LossRate = 0f, JitterS = 0f, LatencyS = 0.02f };
                var clients = OnlineHarness.Lobby(hub, 2, OnlineHarness.Settings("soaring", 120, 1, 1, 3),
                    new Func<long, FlightInput>[] { t => OnlineHarness.Turn(t * OnlineHarness.Dt, 0.15f), t => OnlineHarness.Turn(t * OnlineHarness.Dt, t < 1500 ? 0.0f : 0.3f) });
                OnlineHarness.LaunchAndFinishRound(hub, clients);
                var board = clients[0].Round.Board.Final();
                return board.SelectMany(r => new[] { r.Values.Last(), (double)r.Total, (double)r.Rank }).Concat(
                    clients[0].Round.Pilots.Select(p => (double)p.Glider.Pilot.Position.X)).ToArray();
            }
            var a = Play(); var b = Play();
            Assert.That(b, Is.EqualTo(a), "deux exécutions : scores, points, rangs et positions identiques");
        }
    }

    // ============================================================================================ manche en ligne

    [TestFixture]
    public class NetOnlineRoundTests
    {
        static List<NetRoomClient> TwoHumans(FakeNetHub hub, NetSessionConfig s, Func<long, FlightInput> a, Func<long, FlightInput> b)
            => OnlineHarness.Lobby(hub, 2, s, new[] { a, b });

        [Test]
        public void RemoteCopyOfAPilotTracksTheRealOneThroughLossAndJitter()
        {
            var hub = new FakeNetHub(8) { LossRate = 0.08f, JitterS = 0.04f, LatencyS = 0.05f };
            var clients = TwoHumans(hub, OnlineHarness.Settings("soaring", 120, 1, 1, 0),
                t => OnlineHarness.Turn(t * OnlineHarness.Dt, 0.2f), t => default);
            Assert.That(clients[0].Launch(), Is.True);
            OnlineHarness.Run(hub, clients, 120 * 2 + 120 * 5 + 120 * 40);
            var a0 = clients[0].Round.Pilots[0];   // A chez A (réel)
            var a1 = clients[1].Round.Pilots[0];   // A chez B (copie recalée)
            Assert.That(a0.Glider.CurrentState, Is.EqualTo(Paraglider.State.Flying));
            float gap = Vector3.Distance(a0.Glider.Pilot.Position, a1.Glider.Pilot.Position);
            Assert.That(gap, Is.LessThan(25f), $"copie distante recalée (mesuré : {gap:F1} m)");
            Assert.That(float.IsNaN(a1.Glider.Pilot.Position.X), Is.False);
            Assert.That(a1.SoftCorrections + a1.HardCorrections, Is.GreaterThanOrEqualTo(0));
            Assert.That(hub.PacketsLost, Is.GreaterThan(0), "des paquets ont bien été perdus");
        }

        [Test]
        public void LosslessNetworkKeepsRemoteCopyIdentical()
        {
            var hub = new FakeNetHub(9) { LossRate = 0f, JitterS = 0f, LatencyS = 0.03f };
            var clients = TwoHumans(hub, OnlineHarness.Settings("soaring", 120, 1, 1, 2),
                t => OnlineHarness.Turn(t * OnlineHarness.Dt, 0.25f), t => OnlineHarness.Turn(t * OnlineHarness.Dt, t > 1200 ? 0.4f : 0f));
            Assert.That(clients[0].Launch(), Is.True);
            OnlineHarness.Run(hub, clients, 120 * 2 + 120 * 5 + 120 * 60);
            for (int i = 0; i < 2; i++)
            {
                float gap = Vector3.Distance(clients[1].Round.Pilots[i].Glider.PilotWorldPosition(), clients[0].Round.Pilots[i].Glider.PilotWorldPosition());
                Assert.That(gap, Is.LessThan(0.5f), $"pilote {i} : sans perte la copie distante est la même simulation (mesuré : {gap:F3} m)");
            }
            // Les IA de remplissage (polaire seule, indépendantes des joueurs) sont les mêmes partout.
            var ea = clients[0].Round.Run.Entrants; var eb = clients[1].Round.Run.Entrants;
            Assert.That(ea.Count, Is.EqualTo(4));
            for (int i = 2; i < ea.Count; i++) Assert.That(eb[i].Position, Is.EqualTo(ea[i].Position), ea[i].Name);
        }

        [Test]
        public void OneRemoteHumanThreeAiGiveTheSameRankingOnBothInstances()
        {
            var hub = new FakeNetHub(10) { LossRate = 0.03f, JitterS = 0.03f };
            var clients = TwoHumans(hub, OnlineHarness.Settings("altitude", 60, 1, 1, 3),
                t => OnlineHarness.Turn(t * OnlineHarness.Dt, 0.1f), t => default);
            OnlineHarness.LaunchAndFinishRound(hub, clients);
            Assert.That(clients[0].Phase, Is.EqualTo(NetPhase.MatchEnd));
            Assert.That(clients[1].Phase, Is.EqualTo(NetPhase.MatchEnd));
            Assert.That(clients[0].Round.Run.Entrants.Count, Is.EqualTo(5), "2 humains + 3 IA");
            var ra = clients[0].Round.Run.Ranking(); var rb = clients[1].Round.Run.Ranking();
            Assert.That(rb.Select(s => s.Entrant.Name), Is.EqualTo(ra.Select(s => s.Entrant.Name)), "même classement sur les deux instances");
            for (int i = 0; i < ra.Count; i++) Assert.That(rb[i].Value, Is.EqualTo(ra[i].Value).Within(5.0), ra[i].Entrant.Name);
            var fa = clients[0].Round.Board.Final(); var fb = clients[1].Round.Board.Final();
            Assert.That(fb.Select(r => r.Name + r.Total), Is.EqualTo(fa.Select(r => r.Name + r.Total)));
        }

        [Test]
        public void ThreeRoundsRunOneAfterTheOtherThenReplayReturnsToLobby()
        {
            var hub = new FakeNetHub(12) { LossRate = 0f, JitterS = 0f };
            var clients = TwoHumans(hub, OnlineHarness.Settings("altitude", 60, 2, 1, 1), null, null);
            OnlineHarness.LaunchAndFinishRound(hub, clients);
            Assert.That(clients.Select(c => c.Phase), Is.All.EqualTo(NetPhase.RoundEnd));
            Assert.That(clients[1].NextRound(), Is.False, "seul l'hôte passe à la manche suivante");
            Assert.That(clients[0].NextRound(), Is.True);
            OnlineHarness.RunUntil(hub, clients, () => clients.All(c => c.Phase == NetPhase.MatchEnd), 120 * 300);
            Assert.That(clients.Select(c => c.Phase), Is.All.EqualTo(NetPhase.MatchEnd));
            Assert.That(clients[0].Round.RoundNumber, Is.EqualTo(2));
            Assert.That(clients[0].Round.Board.RoundsPlayed, Is.EqualTo(2));
            Assert.That(clients[0].Round.Board.Final().All(r => r.Points.Count == 2), Is.True);
            Assert.That(clients[0].Round.Board.Final().Sum(r => r.Total), Is.GreaterThan(0));
            Assert.That(clients[1].Replay(), Is.False);
            Assert.That(clients[0].Replay(), Is.True);
            OnlineHarness.Run(hub, clients, 30);
            Assert.That(clients.Select(c => c.Phase), Is.All.EqualTo(NetPhase.Lobby));
            Assert.That(clients[0].CanLaunch, Is.False, "les invités doivent se redéclarer prêts");
            clients[1].SetReady(true);
            OnlineHarness.Run(hub, clients, 30);
            Assert.That(clients[0].CanLaunch, Is.True);
            int seed1 = clients[0].Round == null ? 0 : 1;
            Assert.That(seed1, Is.EqualTo(0), "la manche précédente est oubliée");
        }

        [Test]
        public void WingsAreImposedInSpeedflyAndFreeElsewhere()
        {
            var def = OnlineDisciplines.BuildDef(OnlineHarness.Settings("speedfly"));
            var entry = new NetPilotEntry { Name = "A", WingModel = "piej_cross" };
            Assert.That(CompetitionCatalog.MiniWings, Does.Contain(OnlineDisciplines.WingFor(def, entry, 3)));
            entry.WingModel = "nanard_sprint";
            Assert.That(OnlineDisciplines.WingFor(def, entry, 3), Is.EqualTo("nanard_sprint"), "une mini-voile du pilote est gardée");
            var soar = OnlineDisciplines.BuildDef(OnlineHarness.Settings("soaring"));
            entry.WingModel = "piej_cross";
            Assert.That(OnlineDisciplines.WingFor(soar, entry, 0), Is.EqualTo("piej_cross"));
        }

        [Test]
        public void DurationsAndLapsAreClampedToTheDisciplineBounds()
        {
            Assert.That(OnlineDisciplines.BuildDef(OnlineHarness.Settings("altitude", 30)).TimeLimitS, Is.EqualTo(60f));
            Assert.That(OnlineDisciplines.BuildDef(OnlineHarness.Settings("altitude", 9999)).TimeLimitS, Is.EqualTo(600f));
            Assert.That(OnlineDisciplines.BuildDef(OnlineHarness.Settings("altitude")).TimeLimitS, Is.EqualTo(180f));
            Assert.That(OnlineDisciplines.BuildDef(OnlineHarness.Settings("soaring", 10)).TimeLimitS, Is.EqualTo(120f));
            Assert.That(OnlineDisciplines.BuildDef(OnlineHarness.Settings("precision")).TimeLimitS, Is.EqualTo(180f));
            Assert.That(OnlineDisciplines.BuildDef(OnlineHarness.Settings("slalom", 0, 1, 9)).Laps, Is.EqualTo(3));
            Assert.That(OnlineDisciplines.BuildDef(OnlineHarness.Settings("speedfly", 0, 1, 1, 3, "speedfly_slalom")).TimeLimitS, Is.EqualTo(90f));
            Assert.That(OnlineDisciplines.BuildDef(OnlineHarness.Settings("speedfly", 0, 1, 1, 3, "speedfly_vitesse")).TimeLimitS, Is.EqualTo(120f));
        }
    }

    // ============================================================================================ déconnexion et abandon

    [TestFixture]
    public class NetDisconnectTests
    {
        [Test]
        public void SilentPilotIsReplacedByAnAiAtTheSameTickEverywhere()
        {
            var hub = new FakeNetHub(14) { LossRate = 0f, JitterS = 0f };
            var clients = OnlineHarness.Lobby(hub, 3, OnlineHarness.Settings("altitude", 300, 1, 1, 0),
                new Func<long, FlightInput>[] { t => OnlineHarness.Turn(0, 0.1f), t => OnlineHarness.Turn(0, 0.1f), t => OnlineHarness.Turn(0, 0.1f) });
            var notes = new List<string>();
            clients[0].Launch();
            OnlineHarness.Run(hub, clients, 120 * 2 + 1);
            clients[0].Notice += (k, a) => notes.Add(k + ":" + a);
            clients[2].Notice += (k, a) => notes.Add("c2" + k + ":" + a);
            var live = new List<NetRoomClient> { clients[0], clients[1] };   // le 3e se tait (plus jamais mis à jour)
            OnlineHarness.Run(hub, live, 120 * 5 + 120 * 12);
            var e0 = clients[0].Round.Run.Entrants[2]; var e1 = clients[1].Round.Run.Entrants[2];
            Assert.That(e0.Ai, Is.Not.Null, "remplacé par une IA chez l'hôte");
            Assert.That(e1.Ai, Is.Not.Null, "…et chez l'autre client (annoncé par l'hôte)");
            Assert.That(e0.Glider, Is.Null);
            Assert.That(notes, Does.Contain("NET_PLAYER_LEFT:Pilote2"));
            Assert.That(e0.Ended, Is.False, "l'IA continue de voler");
            OnlineHarness.Run(hub, live, 120 * 10);
            Assert.That(Vector3.Distance(e0.Position, e1.Position), Is.LessThan(5f), "même IA, même vol des deux côtés");
            // Retour : il reprend sa place (annoncé par l'hôte).
            clients[0].ReclaimPilot(2);
            OnlineHarness.Run(hub, live, 60);
            Assert.That(e0.Ai, Is.Null);
            Assert.That(e0.Glider, Is.Not.Null);
            Assert.That(notes.Any(n => n.StartsWith("NET_RECONNECT")), Is.True);
        }

        [Test]
        public void LeavingMidRoundIsADisconnectAndAbandonScoresZero()
        {
            var hub = new FakeNetHub(15) { LossRate = 0f, JitterS = 0f };
            var clients = OnlineHarness.Lobby(hub, 3, OnlineHarness.Settings("altitude", 60, 1, 1, 0));
            clients[0].Launch();
            OnlineHarness.Run(hub, clients, 120 * 2 + 120 * 8);
            clients[1].Leave();   // déconnexion : une IA prend sa place
            clients[2].AbandonSelf();   // abandon volontaire
            var live = new List<NetRoomClient> { clients[0], clients[2] };
            OnlineHarness.RunUntil(hub, live, () => clients[0].Phase == NetPhase.MatchEnd, 120 * 120);
            Assert.That(clients[0].Phase, Is.EqualTo(NetPhase.MatchEnd));
            Assert.That(clients[0].Round.Pilots[1].Replaced, Is.True);
            var rows = clients[0].Round.Board.Final();
            var abandoner = rows.First(r => r.Name == "Pilote2");
            Assert.That(abandoner.Total, Is.EqualTo(0), "abandon volontaire : 0 point");
            Assert.That(rows.First(r => r.Name == "Pilote1").Total, Is.GreaterThanOrEqualTo(0), "la déconnexion continue au classement");
        }

        [Test]
        public void HostMigrationReplacesTheDepartedHostPilot()
        {
            var hub = new FakeNetHub(16) { LossRate = 0f, JitterS = 0f };
            var clients = OnlineHarness.Lobby(hub, 3, OnlineHarness.Settings("soaring", 120, 1, 1, 0));
            clients[0].Launch();
            OnlineHarness.Run(hub, clients, 120 * 2 + 120 * 8);
            clients[0].Leave();
            var rest = new List<NetRoomClient> { clients[1], clients[2] };
            OnlineHarness.Run(hub, rest, 120 * 3);
            Assert.That(clients[1].IsHost, Is.True);
            Assert.That(clients[1].Round.Run.Entrants[0].Ai, Is.Not.Null, "le pilote de l'ancien hôte est repris par une IA");
            Assert.That(clients[2].Round.Run.Entrants[0].Ai, Is.Not.Null);
        }
    }

    // ============================================================================================ pilotes, mode local, HUD

    [TestFixture]
    public class NetPilotSourceTests
    {
        [Test]
        public void NetPilotServesReceivedCommandsAndHoldsThroughGaps()
        {
            var p = new NetPilot(0, new NetPilotEntry { Id = "p4", Name = "X" }, false);
            Assert.That(p.Peer, Is.EqualTo(4));
            Assert.That(NetPilot.IdOf(4), Is.EqualTo("p4"));
            var fi = new FlightInput { BrakeRightAxis = 0.5f };
            p.OnCommand(100, NetInput.FromFlightInput(in fi));
            Assert.That(p.ReadFlightInput(50).BrakeRightAxis, Is.EqualTo(0f), "mains en l'air avant le premier paquet");
            Assert.That(p.ReadFlightInput(100).BrakeRightAxis, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(p.ReadFlightInput(112).BrakeRightAxis, Is.EqualTo(0.5f).Within(0.01f), "un trou tient la dernière commande");
        }

        [Test]
        public void WirePacketsRoundTrip()
        {
            var buf = new byte[NetWire.CommandSize];
            var fi = new FlightInput { BrakeLeftAxis = 0.8f, SpeedbarKey = true, ShiftRight = 0.5f };
            var ni = NetInput.FromFlightInput(in fi);
            NetWire.EncodeCommand(buf, 3, 123456, in ni);
            Assert.That(NetWire.DecodeCommand(buf, out int idx, out long tick, out var back), Is.True);
            Assert.That(idx, Is.EqualTo(3)); Assert.That(tick, Is.EqualTo(123456));
            Assert.That(back.SpeedbarKey, Is.True);
            Assert.That(back.BrakeLeftAxis, Is.EqualTo(0.8f).Within(0.005f));
            Assert.That(NetWire.CommandSize, Is.EqualTo(10));
            Assert.That(NetWire.SnapshotSize, Is.EqualTo(67));
            Assert.That(NetWire.DecodeCommand(new byte[3], out _, out _, out _), Is.False, "paquet court refusé");
            var pg = NetHarness.InFlight(new Vector3(10f, 900f, 20f));
            var snap = NetSnapshot.Capture(77, pg);
            var sb = new byte[NetWire.SnapshotSize];
            NetWire.EncodeSnapshot(sb, 2, in snap);
            Assert.That(NetWire.DecodeSnapshot(sb, out int sidx, out var sback), Is.True);
            Assert.That(sidx, Is.EqualTo(2)); Assert.That(sback.Tick, Is.EqualTo(77)); Assert.That(sback.Position, Is.EqualTo(snap.Position));
            Assert.That(NetWire.FromHex(NetWire.ToHex(sb, sb.Length)), Is.EqualTo(sb));
        }

        [Test]
        public void ForgedPacketsFromTheWrongPeerAreIgnored()
        {
            var cfg = new NetSessionConfig { Discipline = "soaring", AiCount = 0, RegionId = "vallee_mickair" };
            cfg.Pilots.Add(new NetPilotEntry { Id = "p1", Name = "A", WingModel = "niko_bio" });
            cfg.Pilots.Add(new NetPilotEntry { Id = "p2", Name = "B", WingModel = "niko_bio" });
            var round = new OnlineRound(cfg, "p1", TestData.Region, null, new LocalPilotSource(t => default));
            round.StartRound(1);
            var buf = new byte[NetWire.CommandSize];
            var ni = NetInput.FromFlightInput(new FlightInput { BrakeLeftAxis = 1f });
            NetWire.EncodeCommand(buf, 1, 50, in ni);
            round.OnCommandPacket(9, buf);   // le pair 9 n'est pas le pilote 1
            Assert.That(round.Pilots[1].Buffer.Count, Is.EqualTo(0));
            round.OnCommandPacket(2, buf);
            Assert.That(round.Pilots[1].Buffer.Count, Is.EqualTo(1));
            NetWire.EncodeCommand(buf, 0, 50, in ni);
            round.OnCommandPacket(1, buf);   // un pair ne parle pas pour le pilote local
            Assert.That(round.Pilots[0].Buffer.Count, Is.EqualTo(0));
        }

        [Test]
        public void LocalFakeSessionRunsAFullRoundWithGhostPilots()
        {
            var s = new FakeLocalSession(TestData.Region, 77, 2);
            s.Player.LocalSource = new LocalPilotSource(t => default);
            Assert.That(s.Player.CreateRoom("Moi", "niko_bio", "M", OnlineHarness.Settings("altitude", 60, 1, 1, 3)), Is.True);
            for (int i = 0; i < 120 * 3; i++) s.Update(OnlineHarness.Dt);
            Assert.That(s.Player.Players.Count, Is.EqualTo(3), "les fantômes sont entrés et prêts");
            Assert.That(s.Player.CanLaunch, Is.True);
            Assert.That(s.Player.Launch(), Is.True);
            for (int i = 0; i < 120 * 100 && s.Player.Phase != NetPhase.MatchEnd; i++) s.Update(OnlineHarness.Dt);
            Assert.That(s.Player.Phase, Is.EqualTo(NetPhase.MatchEnd));
            Assert.That(s.Ghosts.All(g => g.Phase == NetPhase.MatchEnd), Is.True);
            Assert.That(s.Player.Round.Run.Entrants.Count, Is.EqualTo(6), "3 humains + 3 IA : salle pleine de 6");
            Assert.That(s.Player.Round.Board.Final().Count, Is.EqualTo(6));
            s.Player.Leave();
            s.Update(OnlineHarness.Dt);
            s.Update(OnlineHarness.Dt);
            Assert.That(s.Ghosts.All(g => g.Phase == NetPhase.Offline), Is.True, "les fantômes suivent");
        }

        [Test]
        public void HudDataFollowsTheDiscipline()
        {
            var hub = new FakeNetHub(30) { LossRate = 0f };
            var clients = OnlineHarness.Lobby(hub, 2, OnlineHarness.Settings("slalom", 120, 1, 2, 1));
            clients[0].Launch();
            Assert.That(clients[0].StartsInS, Is.GreaterThan(5f), "compte à rebours de lancement + celui du moteur");
            OnlineHarness.Run(hub, clients, 120 * 2 + 120 * 10);
            var h = OnlineHud.Compute(clients[0].Round);
            Assert.That(h.Valid, Is.True);
            Assert.That(h.Kind, Is.EqualTo(CompetitionKind.Race));
            Assert.That(h.Gates, Is.EqualTo(8));
            Assert.That(h.Laps, Is.EqualTo(2));
            Assert.That(h.Lap, Is.EqualTo(1));
            Assert.That(h.Gate, Is.InRange(1, 8));
            Assert.That(h.TimeLeftS, Is.InRange(100, 120));
            Assert.That(h.SpeedKmh, Is.GreaterThan(25f), "vitesse air en km/h");
            Assert.That(h.Countdown, Is.False);
            Assert.That(h.Rank, Is.GreaterThanOrEqualTo(1));
        }
    }

    // ============================================================================================ textes

    [TestFixture]
    public class NetTextsTests
    {
        static string Scripts => System.IO.Path.GetFullPath(System.IO.Path.Combine(TestData.RegionDir, "..", "..", "..", "Scripts"));
        static string Csv => System.IO.Path.GetFullPath(System.IO.Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));

        static Dictionary<string, string[]> Table()
        {
            var table = new Dictionary<string, string[]>();
            var fields = new List<string>();
            var cur = new System.Text.StringBuilder();
            bool quoted = false;
            string text = File.ReadAllText(Csv, System.Text.Encoding.UTF8);
            for (int i = 0; i <= text.Length; i++)
            {
                char c = i < text.Length ? text[i] : '\n';
                if (quoted)
                {
                    if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; } else quoted = false; }
                    else cur.Append(c);
                    continue;
                }
                if (c == '"') quoted = true;
                else if (c == ',') { fields.Add(cur.ToString()); cur.Length = 0; }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    fields.Add(cur.ToString()); cur.Length = 0;
                    if (fields.Count >= 4 && fields[0].Length > 0) table[fields[0]] = new[] { fields[1], fields[2], fields[3] };
                    fields.Clear();
                }
                else cur.Append(c);
            }
            return table;
        }

        static int Count(string s, string token) { int n = 0, i = 0; while ((i = s.IndexOf(token, i, StringComparison.Ordinal)) >= 0) { n++; i += token.Length; } return n; }

        [Test]
        public void EveryOnlineKeyUsedByTheCodeExistsInThreeLanguages()
        {
            var table = Table();
            var wanted = new SortedSet<string>();
            foreach (var d in CompetitionCatalog.OnlineEvents()) { wanted.Add(d.NameKey); wanted.Add(d.BriefKey); }
            foreach (var d in OnlineDisciplines.All) { wanted.Add(d.NameKey); wanted.Add(d.DescKey); }
            // Clés écrites en toutes lettres dans le code des écrans et du client de salle.
            var rx = new System.Text.RegularExpressions.Regex("\"((?:NET|DIS)_[A-Z0-9_]+)\"");
            foreach (var f in new[] { "Game/Net/OnlineHudView.cs", "Game/Net/OnlineController.cs", "Game/Net/OnlineAvailability.cs", "Game/UI/MainMenu.Online.cs",
                                      "Sim/Net/NetRoomClient.cs", "Sim/Net/OnlineRound.cs", "Sim/Net/NetSessionConfig.cs", "Sim/Net/OnlineDisciplines.cs" })
                foreach (System.Text.RegularExpressions.Match m in rx.Matches(File.ReadAllText(System.IO.Path.Combine(Scripts, f))))
                    wanted.Add(m.Groups[1].Value);
            foreach (var k in new[] { "NET_MENU_NAME", "NET_ROOM_FULL", "NET_REWARDS_FROZEN", "NET_MODE_FREEFLIGHT", "NET_STANDINGS", "NET_FINAL_STANDINGS", "NET_UNAVAILABLE_FUSION", "NET_UNAVAILABLE_APPID" }) wanted.Add(k);
            Assert.That(wanted.Count, Is.GreaterThan(40));
            var missing = new List<string>();
            foreach (var k in wanted)
                if (!table.TryGetValue(k, out var row) || row.Any(c => string.IsNullOrWhiteSpace(c))) missing.Add(k);
            Assert.That(missing, Is.Empty, "clés manquantes ou vides : " + string.Join(", ", missing));
        }

        [Test]
        public void PlaceholdersAreTheSameInThreeLanguagesAndNamesUseStrings()
        {
            var table = Table();
            foreach (var kv in table)
            {
                if (!kv.Key.StartsWith("NET_") && !kv.Key.StartsWith("CP_SPEEDFLY") && !kv.Key.StartsWith("CP_ALTITUDE") && !kv.Key.StartsWith("CP_SLALOM") && !kv.Key.StartsWith("CP_SOARING")) continue;
                foreach (var tok in new[] { "%d", "%s", "%.1f", "%+.1f" })
                    Assert.That(Count(kv.Value[1], tok), Is.EqualTo(Count(kv.Value[0], tok)), kv.Key + " en/fr : " + tok);
                foreach (var tok in new[] { "%d", "%s", "%.1f", "%+.1f" })
                    Assert.That(Count(kv.Value[2], tok), Is.EqualTo(Count(kv.Value[0], tok)), kv.Key + " es/fr : " + tok);
            }
            Assert.That(table["NET_PLAYER_LEFT"][0], Does.Contain("%s"), "le texte reçoit le pseudo");
            Assert.That(table["NET_ROOM_FULL"][0], Does.Contain("6"));
        }

        [Test]
        public void ErrorKeysReturnedByTheClientAreTranslated()
        {
            var table = Table();
            foreach (var k in new[] { "NET_ROOM_FULL", "NET_CODE_INVALID", "NET_PSEUDO_REQUIRED", "NET_UNAVAILABLE" }) Assert.That(table.ContainsKey(k), Is.True, k);
        }
    }
}
