using System;
using System.Numerics;

// Source de pilotage unifiée (chantier 3, étape 3). Tout pilote d'une manche en ligne est un `Entrant` de `CompetitionRun` ;
// ce qui change, c'est d'où viennent ses commandes :
//   - `LocalPilotSource`  : le joueur (clavier, manette) ou un script de test — une fonction qui rend la commande du tick ;
//   - `NetPilot`          : un pilote distant, commandes reçues par le réseau (NetInputBuffer) et recalage (NetReconciler) ;
//   - `AiPilotSource`     : un pilote automatique (IA de remplissage « humaine », pilote fantôme du mode local factice).
// Le contrat est volontairement minimal : une commande brute par tick (`FlightInput`, la même que le clavier).
namespace ChMickair.Sim
{
    public interface IPilotSource
    {
        /// <summary>Commande brute du tick `tick` (tick de la manche, 120 Hz).</summary>
        FlightInput ReadFlightInput(long tick);
    }

    public sealed class LocalPilotSource : IPilotSource
    {
        readonly Func<long, FlightInput> _read;
        public LocalPilotSource(Func<long, FlightInput> read) { _read = read ?? throw new ArgumentNullException(nameof(read)); }
        public FlightInput ReadFlightInput(long tick) => _read(tick);
    }

    /// <summary>Pilote automatique : les décisions d'`AiPilot` (les mêmes que les IA du solo) traduites en commandes de clavier.
    /// Sert de « pilote fantôme » au mode local factice et de remplaçant d'un pilote déconnecté.</summary>
    public sealed class AiPilotSource : IPilotSource
    {
        readonly OnlineRound _round;
        readonly NetPilot _pilot;
        readonly AiPilot _ai;
        FlightInput _held;
        long _lastDecided = long.MinValue;

        public AiPilotSource(OnlineRound round, NetPilot pilot, AiLevel level, ulong seed)
        {
            _round = round; _pilot = pilot; _ai = new AiPilot(level, seed);
        }

        public FlightInput ReadFlightInput(long tick)
        {
            // Une décision tous les 8 ticks (15 Hz) suffit : la manche n'échantillonne pas plus souvent.
            if (tick - _lastDecided < 8 && _lastDecided != long.MinValue) return _held;
            float dt = _lastDecided == long.MinValue ? 8f / 120f : (tick - _lastDecided) / 120f;
            _lastDecided = tick;
            var run = _round.Run;
            var g = _pilot.Glider;
            if (run == null || g == null) return _held;
            var p = g.PilotWorldPosition();
            var entrant = _pilot.Entrant;
            var (tx, tz, landing) = run.Target(entrant);
            var w = run.World;
            float ground = w.Ground(tx, tz);
            double timeS = run.LastTimeS;
            var wind = w.Air.WindAt(p, (float)timeS);
            float pathMax = float.NegativeInfinity;
            for (int k = 1; k <= 8; k++)
            {
                float f = k / 9f;
                pathMax = MathF.Max(pathMax, w.Ground(p.X + (tx - p.X) * f, p.Z + (tz - p.Z) * f));
            }
            var sense = new AiSense
            {
                X = p.X, Y = p.Y, Z = p.Z, HeadingDeg = g.HeadingDeg, Vario = g.Vario,
                AglM = p.Y - w.Ground(p.X, p.Z),
                TargetX = tx, TargetZ = tz, TargetAltM = ground, Landing = landing, PathGroundM = pathMax,
                CeilingM = run.Course.CeilingM, WindX = wind.X, WindZ = wind.Z, Air = w.Air, TimeS = (float)timeS,
            };
            var c = _ai.Decide(sense, dt);
            _held = new FlightInput
            {
                BrakeLeftAxis = SimMath.Clamp(c.Flare + MathF.Max(0f, -c.Turn), 0f, 1f),
                BrakeRightAxis = SimMath.Clamp(c.Flare + MathF.Max(0f, c.Turn), 0f, 1f),
                SpeedbarKey = c.Speedbar > 0.5f,
                ShiftLeft = MathF.Max(0f, -c.Shift),
                ShiftRight = MathF.Max(0f, c.Shift),
            };
            return _held;
        }
    }

    /// <summary>Un pilote HUMAIN d'une manche en ligne (local ou distant) : son parapente, ses commandes (tampon + source),
    /// son recalage par instantanés. Le pilote distant reçoit ses commandes par `OnCommand` et ses instantanés par `OnSnapshot` ;
    /// le local lit sa `Source` à 15 Hz. La physique reste la nôtre : aucun `NetworkObject`, que des commandes.</summary>
    public sealed class NetPilot : IPilotSource
    {
        public readonly int Index;
        public readonly int Peer;
        public readonly string Id;
        public readonly NetPilotEntry Entry;
        public readonly bool IsLocal;
        public Paraglider Glider;
        public Entrant Entrant;
        /// <summary>Source des commandes du pilote local (clavier ou script) ; null pour un distant.</summary>
        public IPilotSource Source;
        /// <summary>Le parapente local est simulé hors de la manche (le jeu le pilote avec ses propres rampes) : la manche n'y touche pas.</summary>
        public bool ExternalGlider;
        public readonly FlightControls Controls = new FlightControls();
        public readonly NetInputBuffer Buffer = new NetInputBuffer();
        public readonly NetReconciler Reconciler = new NetReconciler();
        /// <summary>Le pilote a quitté (remplacé par une IA) ou abandonné.</summary>
        public bool Replaced, Abandoned;
        /// <summary>Faux : pas de recalage par instantanés (mesures : écart brut de la simulation pure).</summary>
        public bool CorrectionEnabled = true;
        /// <summary>Ticks consécutifs sans commande (hôte : au-delà de 5 s, le pilote est remplacé par une IA).</summary>
        public int StarvedTicks;
        /// <summary>Ticks de manche sans nouvelle commande de ce pilote (remise à zéro à chaque paquet reçu).</summary>
        public int SilentTicks;
        public NetSnapshot LastSnapshot;
        public bool HasSnapshot;
        public NetCorrection LastCorrection;
        public int HardCorrections, SoftCorrections;
        /// <summary>Pilote distant suivi par ses seuls instantanés, sans simuler sa voile (clients fantômes de la salle d'essai).</summary>
        public bool FollowOnly;
        readonly System.Collections.Generic.List<NetSnapshot> _pending = new System.Collections.Generic.List<NetSnapshot>();

        public NetPilot(int index, NetPilotEntry entry, bool isLocal)
        {
            Index = index; Entry = entry; Id = entry.Id; IsLocal = isLocal;
            Peer = ParsePeer(entry.Id);
        }

        /// <summary>Identifiant de pilote d'un pair : « p » + numéro de pair.</summary>
        public static string IdOf(int peer) => "p" + peer.ToString(System.Globalization.CultureInfo.InvariantCulture);

        static int ParsePeer(string id)
        {
            if (!string.IsNullOrEmpty(id) && id[0] == 'p' && int.TryParse(id.Substring(1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n)) return n;
            return -1;
        }

        public FlightInput ReadFlightInput(long tick) => Buffer.Sample(tick).ToFlightInput();

        public void OnCommand(long targetTick, in NetInput input) => Buffer.Push(targetTick, input);

        /// <summary>Instantané reçu : appliqué quand le tick de la manche l'atteint (le tampon d'attente garde l'ordre).</summary>
        public void OnSnapshot(in NetSnapshot snap)
        {
            LastSnapshot = snap;
            HasSnapshot = true;
            _pending.Add(snap);
        }

        /// <summary>Un pas du pilote (tick courant, dt) : commandes → voile → recalage (après le pas, comme les tests du socle).
        /// Renvoie la correction faite (StateMismatch : le pilote doit être clos).</summary>
        public NetCorrection Step(long tick, float dt)
        {
            if (FollowOnly && !IsLocal) return Follow(tick, dt);
            if (!ExternalGlider)
            {
                Controls.Apply(Glider, dt, false, Buffer.Sample(tick).ToFlightInput());
                Glider.Step(dt);
            }
            if (IsLocal) return NetCorrection.None;
            // Pénurie : le pilote ne répond plus, on attend (pas de recalage sur du vieux).
            if (Buffer.Starved) { Reconciler.Reset(); StarvedTicks++; }
            else StarvedTicks = 0;
            for (int i = 0; i < _pending.Count; i++)
            {
                if (_pending[i].Tick > tick) continue;
                Reconciler.Observe(_pending[i]);
                _pending.RemoveAt(i--);
            }
            if (!CorrectionEnabled) return NetCorrection.None;
            var c = Reconciler.Correct(Glider, dt, tick);
            if (c == NetCorrection.Hard) HardCorrections++;
            else if (c == NetCorrection.Soft) SoftCorrections++;
            LastCorrection = c;
            return c;
        }

        /// <summary>Suivi léger : la voile est posée sur chaque instantané échu, puis glisse à sa dernière vitesse.</summary>
        NetCorrection Follow(long tick, float dt)
        {
            int due = -1;
            for (int i = 0; i < _pending.Count; i++)
                if (_pending[i].Tick <= tick && (due < 0 || _pending[i].Tick >= _pending[due].Tick)) due = i;
            if (due >= 0)
            {
                var s = _pending[due];
                _pending.RemoveAll(x => x.Tick <= tick);
                Reconciler.Observe(s);
                if (s.Terminal) return NetCorrection.StateMismatch;   // vol fini : la manche clôt ce pilote
                s.ApplyHard(Glider);
                return NetCorrection.Hard;
            }
            if (Reconciler.HasTarget) Reconciler.Target.Nudge(Glider, Reconciler.Target.Velocity * dt, System.Numerics.Vector3.Zero);
            return NetCorrection.None;
        }
    }
}
