using System;
using System.Collections.Generic;
using System.Numerics;

// Navette à la demande (v29) : un seul minibus, garé à un arrêt ou en route entre deux arrêts. Quand le joueur attend à un
// arrêt, le minibus part de l'endroit où il est garé et roule par les chemins jusqu'à lui (« elle revient chercher le
// joueur ») ; le profil de vitesse est celui de la navette (ShuttleProfile). Le trajet du joueur à bord est géré par le
// Walker ; à l'arrivée, le minibus est garé à l'arrêt d'arrivée. Horloge propre (Now, secondes de jeu) : elle avance avec le
// temps du jeu, plus vite quand le joueur accélère un trajet. Au lancement (et après chargement), le minibus est garé à
// son arrêt d'origine. Pur (aucun objet Unity) ; testé dans sim-tests-world (ShuttleBusTests).
namespace ChMickair.Sim
{
    /// <summary>État du minibus à un instant : position (repère de la simulation), cap (x, z, unitaire), vitesse réelle
    /// (m/s) et arrêt (index) quand il est garé, −1 en route.</summary>
    public readonly struct BusState
    {
        public readonly Vector3 Pos;
        public readonly Vector2 Dir;
        public readonly float Speed;
        public readonly int Stop;

        public BusState(Vector3 pos, Vector2 dir, float speed, int stop)
        {
            Pos = pos;
            Dir = dir;
            Speed = speed;
            Stop = stop;
        }
    }

    public sealed class ShuttleBus
    {
        /// <summary>s : arrêt du minibus à un quai (il attend les passagers) avant de repartir pour une demande en attente.</summary>
        public const double DwellS = 20.0;
        /// <summary>v33 : le minibus se gare ParkBackM mètres avant l'arrêt (centre de la caisse) ; sa porte avant est à
        /// DoorAheadM devant son centre. Le joueur attend au quai, devant la porte, sans être sous la caisse.</summary>
        public const float ParkBackM = 4.5f, DoorAheadM = 3.2f;

        readonly Vector3[] _stops;
        readonly Vector3[] _park;                    // point de stationnement (centre de la caisse) de chaque arrêt
        readonly Vector2[] _head;                    // cap du minibus garé à chaque arrêt (unitaire)
        readonly bool[] _parkKnown;                  // _park[k] est-il calculé (paresseux : pas de tracé au lancement)
        readonly Func<int, int, List<Vector3>> _route;
        readonly Func<float, float, float> _height;
        readonly Dictionary<(int, int), double> _durations = new Dictionary<(int, int), double>();

        int _parked;                 // arrêt où le minibus est garé (valide hors trajet)
        int _target = -1;            // arrêt visé par le trajet en cours (−1 : garé)
        int _pending = -1;           // arrêt demandé pendant un trajet : repris après le quai
        double _parkedAt;            // instant (s) où le minibus s'est garé pour la dernière fois
        double _t0, _dur;            // départ du trajet en cours et sa durée (s)
        List<Vector2> _path = new List<Vector2>();
        ShuttleProfile _prof;
        Vector2 _dir = new Vector2(0f, 1f);

        /// <summary>Horloge du minibus (s de jeu).</summary>
        public double Now { get; private set; }

        /// <param name="stops">Positions des arrêts (repère de la simulation), dans l'ordre de la navette.</param>
        /// <param name="home">Arrêt où le minibus est garé au départ.</param>
        /// <param name="route">Chemin (points) d'un arrêt à un autre.</param>
        /// <param name="height">Relief (x, z) : hauteur du minibus sur la route.</param>
        public ShuttleBus(Vector3[] stops, int home, Func<int, int, List<Vector3>> route, Func<float, float, float> height)
        {
            _stops = stops;
            _route = route;
            _height = height;
            _parked = home;
            _park = new Vector3[stops.Length];
            _head = new Vector2[stops.Length];
            _parkKnown = new bool[stops.Length];
        }

        /// <summary>Vrai pendant un trajet du minibus vers un arrêt (il vient chercher quelqu'un, ou il revient).</summary>
        public bool Moving => _target >= 0;
        /// <summary>Arrêt où le minibus est garé, −1 en route.</summary>
        public int ParkedAt => Moving ? -1 : _parked;
        /// <summary>Vrai si le minibus est garé à l'arrêt k (portes ouvertes, on peut monter).</summary>
        public bool IsAt(int k) => !Moving && _parked == k;

        /// <summary>Avance l'horloge de `dt` secondes de jeu et pose le minibus quand il arrive.</summary>
        public void Tick(double dt)
        {
            Now += dt;
            if (Moving && Now >= _t0 + _dur)
            {
                _parked = _target;
                _target = -1;
                _parkedAt = _t0 + _dur;
            }
            // Une demande reçue pendant un trajet : le minibus marque le quai (on peut y monter), puis part.
            if (!Moving && _pending >= 0 && Now >= _parkedAt + DwellS)
            {
                int next = _pending;
                _pending = -1;
                if (next != _parked) StartLeg(next, _parkedAt + DwellS);
            }
        }

        /// <summary>Un joueur attend à l'arrêt k : le minibus y va (depuis l'arrêt où il est garé, ou après le trajet en cours).</summary>
        public void Request(int k)
        {
            if (k < 0 || k >= _stops.Length) return;
            if (Moving)
            {
                if (k != _target) _pending = k;
                return;
            }
            if (_parked != k) StartLeg(k, Now);
        }

        /// <summary>Le minibus est posé à l'arrêt k sans attendre (Entrée : « arriver tout de suite », fin de course).</summary>
        public void Park(int k)
        {
            _target = -1;
            _pending = -1;
            _parked = k;
            _parkedAt = Now;
        }

        /// <summary>Secondes de jeu avant que le minibus soit garé à l'arrêt k (0 s'il y est) ; estimation si son trajet part ailleurs.</summary>
        public double EtaS(int k)
        {
            if (IsAt(k)) return 0.0;
            if (!Moving) return Duration(_parked, k);
            double remaining = Math.Max(0.0, _t0 + _dur - Now);
            return k == _target ? remaining : remaining + Duration(_target, k);
        }

        /// <summary>Durée (s, vitesse réelle) d'un trajet de minibus de l'arrêt a à l'arrêt b.</summary>
        public double Duration(int a, int b)
        {
            if (a == b) return 0.0;
            if (!_durations.TryGetValue((a, b), out var d))
            {
                d = Profile(a, b).Duration;
                _durations[(a, b)] = d;
            }
            return d;
        }

        /// <summary>État du minibus maintenant : garé à son arrêt, ou en route sur le trajet en cours.</summary>
        public BusState State()
        {
            if (!Moving) return new BusState(ParkPos(_parked), ParkHead(_parked), 0f, _parked);
            float s = _prof.DistanceAt((float)Math.Clamp(Now - _t0, 0.0, _dur));
            var p = PointAlong(_path, s, out var d);
            if (d.LengthSquared() > 1e-8f) _dir = d;
            return new BusState(new Vector3(p.X, _height(p.X, p.Y), p.Y), _dir, _prof.SpeedAt(s), -1);
        }

        void StartLeg(int to, double t0)
        {
            var leg = LegPath(_parked, to);
            _path = new List<Vector2>();
            foreach (var q in leg) _path.Add(new Vector2(q.X, q.Z));
            _prof = ShuttleProfile.Build(_path, _height);
            SetPark(to, leg);
            _t0 = t0;
            _dur = _prof.Duration;
            _target = to;
            _parked = -1;
        }

        ShuttleProfile Profile(int a, int b)
        {
            var pts = new List<Vector2>();
            foreach (var q in LegPath(a, b)) pts.Add(new Vector2(q.X, q.Z));
            return ShuttleProfile.Build(pts, _height);
        }

        // ------------------------------------------------------------------
        // Stationnement (v33)
        // ------------------------------------------------------------------

        /// <summary>Centre de la caisse quand le minibus est garé à l'arrêt k.</summary>
        public Vector3 ParkPos(int k)
        {
            EnsurePark(k);
            return _park[k];
        }

        /// <summary>Cap du minibus garé à l'arrêt k (unitaire, x/z) : sens de son dernier arrivage.</summary>
        public Vector2 ParkHead(int k)
        {
            EnsurePark(k);
            return _head[k];
        }

        /// <summary>Point devant la porte avant du minibus garé à l'arrêt k (le joueur y descend ou y monte).</summary>
        public Vector3 DoorPos(int k)
        {
            var p = ParkPos(k);
            var h = ParkHead(k);
            return new Vector3(p.X + h.X * DoorAheadM, p.Y, p.Z + h.Y * DoorAheadM);
        }

        /// <summary>Trajet à bord, du stationnement de l'arrêt `from` à celui de `to` (le joueur est au centre de la caisse
        /// au départ et à l'arrivée). Le minibus garé à `to` à l'arrivée ; à appeler quand le minibus est garé à `from`.</summary>
        public List<Vector3> Ride(int from, int to)
        {
            var leg = LegPath(from, to);
            SetPark(to, leg);
            return leg;
        }

        /// <summary>Tracé d'un trajet du minibus de a à b : part du stationnement de a, s'arrête ParkBackM avant b.</summary>
        List<Vector3> LegPath(int a, int b)
        {
            var pts = new List<Vector3>(_route(a, b));
            if (pts.Count < 2) return pts;
            pts[0] = ParkPos(a);
            TrimTail(pts, ParkBackM);
            return pts;
        }

        void EnsurePark(int k)
        {
            if (_parkKnown[k]) return;
            _parkKnown[k] = true;
            // Par défaut, le minibus arrive de l'arrêt suivant (il stationne du côté d'où il vient).
            int from = (k + 1) % _stops.Length;
            if (from == k || _route == null)
            {
                _park[k] = _stops[k];
                _head[k] = new Vector2(0f, 1f);
                return;
            }
            var pts = new List<Vector3>(_route(from, k));
            if (pts.Count < 2)
            {
                _park[k] = _stops[k];
                _head[k] = new Vector2(0f, 1f);
                return;
            }
            TrimTail(pts, ParkBackM);
            SetPark(k, pts);
        }

        void SetPark(int k, List<Vector3> leg)
        {
            _parkKnown[k] = true;
            _park[k] = leg[leg.Count - 1];
            if (leg.Count >= 2)
            {
                var a = leg[leg.Count - 2];
                var b = leg[leg.Count - 1];
                var d = new Vector2(b.X - a.X, b.Z - a.Z);
                if (d.LengthSquared() > 1e-8f) _head[k] = Vector2.Normalize(d);
            }
            _durations.Clear();   // les trajets qui partent de ce stationnement changent
        }

        /// <summary>Raccourcit le tracé de `back` mètres à son extrémité (le minibus s'arrête avant le quai). Garde au moins
        /// deux points ; un tracé plus court que `back` est laissé tel quel.</summary>
        static void TrimTail(List<Vector3> pts, float back)
        {
            float left = back;
            while (pts.Count >= 2 && left > 1e-4f)
            {
                var a = pts[pts.Count - 2];
                var b = pts[pts.Count - 1];
                float seg = Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
                if (pts.Count > 2 && seg <= left)
                {
                    pts.RemoveAt(pts.Count - 1);
                    left -= seg;
                    continue;
                }
                if (seg <= left + 1e-3f) break;
                pts[pts.Count - 1] = Vector3.Lerp(a, b, (seg - left) / seg);
                left = 0f;
            }
        }

        /// <summary>Point du tracé à `s` mètres du départ (2D, interpolé) et cap du segment (nul si dégénéré).</summary>
        static Vector2 PointAlong(IList<Vector2> pts, float s, out Vector2 dir)
        {
            dir = Vector2.Zero;
            if (pts.Count == 0) return Vector2.Zero;
            float acc = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                float seg = Vector2.Distance(pts[i - 1], pts[i]);
                if (seg < 1e-6f) continue;
                if (acc + seg >= s || i == pts.Count - 1)
                {
                    dir = (pts[i] - pts[i - 1]) / seg;
                    float f = Math.Clamp((s - acc) / seg, 0f, 1f);
                    return Vector2.Lerp(pts[i - 1], pts[i], f);
                }
                acc += seg;
            }
            return pts[pts.Count - 1];
        }
    }
}
