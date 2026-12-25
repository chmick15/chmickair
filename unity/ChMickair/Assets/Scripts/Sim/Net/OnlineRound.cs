using System;
using System.Collections.Generic;
using System.Numerics;

// La manche en ligne (chantier 3, étapes 3 et 4), côté d'UN client : tout ce qu'il faut pour jouer une compétition
// multijoueur à partir d'une `NetSessionConfig` et d'un transport, SANS Unity ni Photon.
//
//   - Le monde est reconstruit à l'identique chez chacun : région, météo (préréglage + graine de manche), parcours, IA de
//     remplissage (physique polaire seule : leur niveau de détail ne dépend d'aucune position de joueur, donc le même partout).
//   - Tous les pilotes humains sont des `NetPilot` d'un `CompetitionRun` (« le joueur est un concurrent comme les autres ») :
//     le local envoie ses commandes à 15 Hz (visées 8 ticks plus tard : le tampon de gigue) et un instantané à 1 Hz ; les
//     distants rejouent ces commandes dans leur propre simulation et se recalent sur l'instantané (verrouillage souple).
//   - Le tick de la manche est PARTAGÉ : tick = horloge commune du transport × 120 − StartTick. Les commandes visent donc le
//     même tick chez tous : à graine et commandes égales, la manche est la même (test de déterminisme).
//   - Déconnexion : un pilote muet plus de 5 s (ou parti) est remplacé par une IA de niveau moyen, au même instantané, à un
//     tick annoncé par l'hôte ; il peut reprendre sa place. Abandon volontaire : hors course, 0 point.
//   - Fin de manche : classement du moteur → `Board` (points par rang, cumul sur les manches). Récompenses : aucune (gelées).
namespace ChMickair.Sim
{
    public sealed class OnlineRound
    {
        public const int StepHz = 120;
        public const float Dt = 1f / StepHz;
        /// <summary>Commandes à 15 Hz.</summary>
        public const int CommandEveryTicks = 8;
        /// <summary>Instantané à 1 Hz.</summary>
        public const int SnapshotEveryTicks = 120;
        /// <summary>Avance des commandes (ticks) : la gigue qu'on absorbe.</summary>
        public const int InputLeadTicks = 8;
        /// <summary>Silence au-delà duquel le pilote est remplacé par une IA (5 s).</summary>
        public const int ReplaceAfterTicks = 5 * StepHz;
        /// <summary>Délai (ticks) entre l'annonce d'un remplacement et son effet : le même tick chez tous.</summary>
        public const int ReplaceLeadTicks = 24;

        public readonly NetSessionConfig Config;
        public readonly CompetitionDef Def;
        public readonly RegionData Region;
        public readonly List<NetPilot> Pilots = new List<NetPilot>();
        public readonly NetPilot Local;
        public OnlineScoreboard Board { get; private set; }
        public CompetitionRun Run { get; private set; }
        public FlightWorld World { get; private set; }
        public Weather Weather { get; private set; }
        public int RoundNumber { get; private set; }
        /// <summary>Ticks écoulés depuis le début de la manche (le compte à rebours en fait partie).</summary>
        public long Tick { get; private set; }
        /// <summary>L'hôte décide des remplacements ; le client le met à jour si l'hôte change.</summary>
        public bool IsHost;
        /// <summary>Les pilotes distants suivent leurs instantanés au lieu d'être simulés (fantômes de la salle d'essai : personne ne regarde leur
        /// écran). À poser avant StartRound.</summary>
        public bool FollowRemotes;
        public bool RoundOver => Run != null && Run.Phase == RunPhase.Finished;
        public bool MatchOver => RoundOver && RoundNumber >= Config.Rounds;
        /// <summary>Remplacement à annoncer (hôte) : indice du pilote. Le client de session diffuse puis planifie.</summary>
        public event Action<int> ReplaceNeeded;
        /// <summary>Texte à afficher (clé, argument) : NET_PLAYER_LEFT, NET_RECONNECT.</summary>
        public event Action<string, string> Notice;

        readonly INetTransport _tx;
        readonly Paraglider _externalGlider;
        readonly IPilotSource _localSource;
        readonly HashSet<string> _abandoned = new HashSet<string>();
        readonly List<KeyValuePair<long, Action>> _scheduled = new List<KeyValuePair<long, Action>>();
        readonly byte[] _cmdBuf = new byte[NetWire.CommandSize];
        readonly byte[] _snapBuf = new byte[NetWire.SnapshotSize];
        readonly HashSet<int> _replaceAsked = new HashSet<int>();
        bool _boarded;

        /// <summary>Raised à la fin de `StartRound` : le jeu place alors le parapente du joueur et prépare l'affichage.</summary>
        public event Action<OnlineRound> Started;

        /// <summary>`localId` : identifiant du pilote local dans `Config.Pilots` (« p » + pair). `externalGlider` : le parapente du
        /// joueur, piloté par le jeu hors de la manche. La manche possède sa météo (`Weather`, avancée à chaque tick de manche : la
        /// même chez tous) ; le jeu l'adopte au départ (`Started`) pour que son parapente vole dans le même air.</summary>
        public OnlineRound(NetSessionConfig cfg, string localId, RegionData region, INetTransport tx, IPilotSource localSource,
                           Paraglider externalGlider = null)
        {
            Config = cfg ?? throw new ArgumentNullException(nameof(cfg));
            Region = region ?? throw new ArgumentNullException(nameof(region));
            Def = OnlineDisciplines.BuildDef(cfg) ?? throw new ArgumentException("Discipline inconnue : " + cfg.Discipline);
            string err = CompetitionCatalog.Check(Def, region);
            if (err != "") throw new ArgumentException(err);
            _tx = tx;
            _localSource = localSource;
            _externalGlider = externalGlider;
            for (int i = 0; i < cfg.Pilots.Count; i++)
            {
                bool local = cfg.Pilots[i].Id == localId;
                var p = new NetPilot(i, cfg.Pilots[i], local) { Source = local ? localSource : null, ExternalGlider = local && externalGlider != null };
                Pilots.Add(p);
                if (local) Local = p;
            }
            Board = new OnlineScoreboard(Def.Kind);
        }

        /// <summary>Graine de météo de la manche `round` : celle de la salle pour la 1re, une graine dérivée déterministe ensuite.</summary>
        public static int RoundSeed(NetSessionConfig cfg, CompetitionDef def, int round)
        {
            if (round <= 1) return cfg.WeatherSeed;
            return CompetitionCatalog.AttemptSeed(def.Id, (AiLevel)cfg.AiLevel, (int)((cfg.WeatherSeed + (long)round) % 1000003L));
        }

        /// <summary>Monte la manche `round` (1 à Rounds) : monde, IA, pilotes humains placés au départ, compte à rebours engagé.</summary>
        public void StartRound(int round)
        {
            RoundNumber = round;
            Tick = 0;
            _boarded = false;
            _scheduled.Clear();
            _replaceAsked.Clear();
            int seed = RoundSeed(Config, Def, round);
            var course = CompetitionCatalog.Build(Def, Region);
            Weather = CompetitionCatalog.MakeWeather(Def, Region, seed);
            Weather.Update(0.0);
            Atmosphere air = Weather;
            World = new FlightWorld { Air = air, Hf = Region.Hf, Ground = Region.GroundAt, Obstacles = NoObstacles.Instance };

            // IA de remplissage : le souhait du lobby, plafonné aux places libres ; un nom pris par un humain est suffixé.
            var roster = CompetitionCatalog.Roster(Def, (AiLevel)Config.AiLevel, (ulong)seed);
            var ai = new List<AiEntry>();
            int fill = Config.FillAiCount;
            for (int i = 0; i < roster.Count && ai.Count < fill; i++)
            {
                var e = roster[i];
                while (NameTaken(e.Name)) e.Name += " (IA)";
                ai.Add(e);
            }
            Run = new CompetitionRun(Def.Kind, course, World, ai, null, 1) { TimeLimitS = Def.TimeLimitS, FullRadiusM = 0f };
            for (int i = 0; i < Pilots.Count; i++)
            {
                var p = Pilots[i];
                p.Replaced = false;
                p.Abandoned = false;
                p.FollowOnly = FollowRemotes;
                p.StarvedTicks = 0;
                p.Buffer.Reset();
                p.Reconciler.Reset();
                if (p.ExternalGlider) p.Glider = _externalGlider;
                else
                {
                    string wing = OnlineDisciplines.WingFor(Def, p.Entry, i);
                    p.Glider = new Paraglider(WingRange.SpecOf(wing, string.IsNullOrEmpty(p.Entry.Size) ? "M" : p.Entry.Size), Region.Hf, air)
                    {
                        IncidentsEnabled = false,   // déterminisme : pas d'incident aléatoire en ligne
                        Obstacles = NoObstacles.Instance,
                    };
                }
                p.Entrant = Run.AddHuman(p.Entry.Name, p.Glider, i);
            }
            Run.Begin();
            for (int i = 0; i < Pilots.Count; i++)
            {
                var p = Pilots[i];
                if (p.ExternalGlider) continue;   // le jeu place le parapente du joueur lui-même
                p.Glider.StartInFlight(Run.StartPosition(i), Run.StartHeadingDeg * SimMath.Deg2Rad, 10.5f);
            }
            Board = round == 1 ? new OnlineScoreboard(Def.Kind) : Board;
            _abandoned.Clear();
            Started?.Invoke(this);
        }

        bool NameTaken(string name)
        {
            foreach (var p in Pilots) if (p.Entry.Name == name) return true;
            return false;
        }

        // ------------------------------------------------------------------ pas de simulation

        /// <summary>Un pas de simulation (120 Hz). L'appelant avance la manche jusqu'au tick partagé.</summary>
        public void Step()
        {
            if (Run == null || Run.Phase == RunPhase.Finished) return;
            long t = Tick;
            for (int i = 0; i < _scheduled.Count; i++)
                if (_scheduled[i].Key <= t) { var a = _scheduled[i].Value; _scheduled.RemoveAt(i--); a(); }
            if (Run.Phase == RunPhase.Running)
            {
                for (int i = 0; i < Pilots.Count; i++)
                {
                    var p = Pilots[i];
                    if (p.Replaced) continue;
                    if (p.IsLocal) StepLocal(p, t);
                    else StepRemote(p, t);
                }
            }
            Weather.Step(Dt);
            Run.Step(Dt, Weather.TimeS, null, Vector3.Zero);
            Tick++;
            if (Run.Phase == RunPhase.Finished && !_boarded)
            {
                _boarded = true;
                Board.AddRound(Run.Ranking(), _abandoned);
            }
        }

        void StepLocal(NetPilot p, long t)
        {
            if (t % CommandEveryTicks == 0 && _localSource != null)
            {
                var fi = _localSource.ReadFlightInput(t);
                var raw = new byte[NetInput.EncodedSize];
                NetInput.FromFlightInput(in fi).Encode(raw);
                var q = NetInput.Decode(raw, raw.Length);   // l'émetteur applique ce que les autres recevront
                long target = t + InputLeadTicks;
                if (!p.ExternalGlider) p.Buffer.Push(target, q);
                if (_tx != null && _tx.InRoom)
                {
                    int n = NetWire.EncodeCommand(_cmdBuf, p.Index, target, in q);
                    _tx.Send(-1, NetChannel.Command, _cmdBuf, n);
                }
            }
            if (t > 0 && t % SnapshotEveryTicks == 0 && _tx != null && _tx.InRoom && p.Glider != null)
            {
                // Le parapente du jeu court sans le retard des commandes : l'instantané porte le tick où le distant le rejoue.
                long stamp = p.ExternalGlider ? t + InputLeadTicks : t;
                var snap = NetSnapshot.Capture(stamp, p.Glider);
                int n = NetWire.EncodeSnapshot(_snapBuf, p.Index, in snap);
                _tx.Send(-1, NetChannel.Snapshot, _snapBuf, n);
            }
            if (!p.Entrant.Ended) p.Step(t, Dt);
        }

        void StepRemote(NetPilot p, long t)
        {
            if (p.Entrant.Ended) return;
            var c = p.Step(t, Dt);
            if (c == NetCorrection.StateMismatch)
            {
                // L'instantané fait foi : c'est le client du pilote qui sait comment son vol s'est fini.
                var s = p.Reconciler.Target;
                p.Entrant.Position = s.Position;
                p.Entrant.Ended = true;
                p.Entrant.Landed = s.State == Paraglider.State.Landed;
                return;
            }
            p.SilentTicks++;
            if (IsHost && p.SilentTicks > ReplaceAfterTicks && _replaceAsked.Add(p.Index)) ReplaceNeeded?.Invoke(p.Index);
        }

        // ------------------------------------------------------------------ paquets reçus

        public void OnCommandPacket(int peer, byte[] data)
        {
            if (!NetWire.DecodeCommand(data, out int idx, out long target, out var input)) return;
            if (idx < 0 || idx >= Pilots.Count) return;
            var p = Pilots[idx];
            if (p.IsLocal || p.Peer != peer || p.Replaced) return;   // un pair ne parle que pour son pilote
            if (p.Buffer.Push(target, in input)) p.SilentTicks = 0;
            else if (p.Buffer.LastTick >= 0 && target - p.Buffer.LastTick > NetInputBuffer.MaxLagTicks) { p.Buffer.Reset(); p.Buffer.Push(target, in input); p.SilentTicks = 0; }
        }

        public void OnSnapshotPacket(int peer, byte[] data)
        {
            if (!NetWire.DecodeSnapshot(data, out int idx, out var snap)) return;
            if (idx < 0 || idx >= Pilots.Count) return;
            var p = Pilots[idx];
            if (p.IsLocal || p.Peer != peer || p.Replaced) return;
            p.OnSnapshot(in snap);
        }

        // ------------------------------------------------------------------ déconnexion, retour, abandon

        /// <summary>Planifie le remplacement du pilote `idx` par une IA de niveau moyen au tick `tick`, à l'instantané `snap`
        /// (octets d'un `NetSnapshot`, ou vide : la dernière position connue). Appelé chez tous au même tick annoncé par l'hôte.</summary>
        public void ScheduleReplace(int idx, long tick, byte[] snap)
        {
            if (idx < 0 || idx >= Pilots.Count) return;
            _scheduled.Add(new KeyValuePair<long, Action>(tick, () => ReplaceByAi(idx, snap)));
        }

        public void ScheduleReclaim(int idx, long tick)
        {
            if (idx < 0 || idx >= Pilots.Count) return;
            _scheduled.Add(new KeyValuePair<long, Action>(tick, () => Reclaim(idx)));
        }

        void ReplaceByAi(int idx, byte[] snapBytes)
        {
            var p = Pilots[idx];
            if (p.Replaced || p.Entrant == null || p.Entrant.Ended) return;
            Vector3 pos = p.Glider.PilotWorldPosition();
            float heading = p.Glider.CanopyHeadingDeg;
            if (snapBytes != null && snapBytes.Length >= NetSnapshot.EncodedSize)
            {
                var s = NetSnapshot.Decode(snapBytes, snapBytes.Length);
                pos = s.Position; heading = s.CanopyHeadingDeg;
            }
            var entry = new AiEntry
            {
                Name = p.Entry.Name, WingModel = OnlineDisciplines.WingFor(Def, p.Entry, idx), Size = string.IsNullOrEmpty(p.Entry.Size) ? "M" : p.Entry.Size,
                Level = AiLevel.Confirmed, Seed = (ulong)CompetitionCatalog.AttemptSeed(Def.Id, AiLevel.Confirmed, idx + 1),
            };
            var ai = new Competitor(entry);
            ai.Place(pos, heading);
            Run.ReplaceHumanByAi(p.Entrant, ai);
            p.Replaced = true;
            Notice?.Invoke("NET_PLAYER_LEFT", p.Entry.Name);
        }

        void Reclaim(int idx)
        {
            var p = Pilots[idx];
            if (!p.Replaced || p.Entrant == null) return;
            var ai = p.Entrant.Ai;
            if (ai != null && !ai.Ended && !p.ExternalGlider)
            {
                // Reprise sur la position de l'IA : repasse par StartInFlight, comme tout recalage fort.
                p.Glider.StartInFlight(ai.Position, ai.HeadingDeg * SimMath.Deg2Rad, 10.5f);
            }
            Run.ReplaceAiByHuman(p.Entrant, p.Glider);
            p.Buffer.Reset();
            p.Reconciler.Reset();
            p.Replaced = false;
            p.SilentTicks = 0;
            _replaceAsked.Remove(idx);
            Notice?.Invoke("NET_RECONNECT", p.Entry.Name);
        }

        /// <summary>Abandon volontaire : hors course, 0 point.</summary>
        public void Abandon(int idx)
        {
            if (idx < 0 || idx >= Pilots.Count) return;
            var p = Pilots[idx];
            p.Abandoned = true;
            _abandoned.Add(p.Entry.Name);
            if (p.Entrant != null) { p.Entrant.Ended = true; p.Entrant.Landed = false; }
        }

        /// <summary>Pilote d'un pair (−1 si aucun).</summary>
        public int PilotOfPeer(int peer)
        {
            for (int i = 0; i < Pilots.Count; i++) if (Pilots[i].Peer == peer) return i;
            return -1;
        }
    }
}
