using System;
using System.Collections.Generic;
using System.Numerics;

// Réseau de sentiers balisés : graphe pour calculer un itinéraire (A*),
// et index spatial pour savoir rapidement si l'on marche sur un sentier.
//
// Chaque point de sentier devient un nœud du graphe ; deux points consécutifs
// sont reliés. Les sentiers qui partent du même lieu partagent leur extrémité
// (même coordonnées) : on fusionne les nœuds à moins de 2 m.
namespace ChMickair.Sim
{
    /// <summary>Longueur horizontale, dénivelé positif et négatif d'un itinéraire (m).</summary>
    public struct PathStats
    {
        public float LengthM, AscentM, DescentM;
        public PathStats(float length, float up, float down) { LengthM = length; AscentM = up; DescentM = down; }
    }

    public sealed class TrailNetwork
    {
        public const float MergeDist = 2f;
        public const float HashCell = 50f;
        /// <summary>Distance (m) en dessous de laquelle on considère être « sur le sentier ».</summary>
        public const float OnTrailDist = 4f;

        public readonly RegionData Region;
        readonly List<Vector3> _positions = new List<Vector3>();
        /// Voisins de chaque nœud (graphe non orienté, comme AStar3D.connect_points).
        readonly List<List<int>> _neighbors = new List<List<int>>();
        /// Segments (index de nœuds a, b) rangés par case de 50 m pour les requêtes de proximité.
        readonly Dictionary<(int, int), List<(int A, int B)>> _grid = new Dictionary<(int, int), List<(int, int)>>();
        readonly Dictionary<string, int> _poiNode = new Dictionary<string, int>();
        /// Lieux routables qui ne sont pas des POI de la région (hameaux, v28) : position d'arrivée.
        readonly Dictionary<string, Vector3> _targets = new Dictionary<string, Vector3>();
        /// Nombre de nœuds de sentier (les premiers de _positions) : les nœuds de hameau viennent après.
        int _trailNodes;

        static readonly (int, int)[] MergeNeighbors = { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) };

        public TrailNetwork(RegionData region)
        {
            Region = region;
            foreach (var t in region.Trails)
            {
                int prev = -1;
                foreach (var p in t.Points)
                {
                    int node = NodeFor(new Vector3(p.X, region.Hf.HeightAt(p.X, p.Y), p.Y));
                    if (prev >= 0 && prev != node)
                    {
                        Connect(prev, node);
                        IndexSegment(prev, node);
                    }
                    prev = node;
                }
            }
            _trailNodes = _positions.Count;
            foreach (var p in region.Pois)
            {
                var pos = new Vector3(p.X, p.Y, p.Z);
                int nearest = NearestNode(pos);
                if (nearest >= 0 && Vector3.Distance(_positions[nearest], pos) < 30f)
                    _poiNode[p.Id] = nearest;
            }
        }

        public int NodeCount => _positions.Count;

        int NodeFor(Vector3 pos)
        {
            var key = Key(pos.X, pos.Z);
            foreach (var dk in MergeNeighbors)
            {
                if (!_grid.TryGetValue((key.Item1 + dk.Item1, key.Item2 + dk.Item2), out var segs)) continue;
                foreach (var seg in segs)
                {
                    if (Vector3.Distance(_positions[seg.A], pos) < MergeDist) return seg.A;
                    if (Vector3.Distance(_positions[seg.B], pos) < MergeDist) return seg.B;
                }
            }
            int id = _positions.Count;
            _positions.Add(pos);
            _neighbors.Add(new List<int>());
            // Nœud isolé (un seul point) : on l'indexe comme un segment dégénéré.
            Cell(key).Add((id, id));
            return id;
        }

        void Connect(int a, int b)
        {
            if (!_neighbors[a].Contains(b)) _neighbors[a].Add(b);
            if (!_neighbors[b].Contains(a)) _neighbors[b].Add(a);
        }

        List<(int A, int B)> Cell((int, int) key)
        {
            if (!_grid.TryGetValue(key, out var l)) { l = new List<(int, int)>(); _grid[key] = l; }
            return l;
        }

        static (int, int) Key(float x, float z) => ((int)MathF.Floor(x / HashCell), (int)MathF.Floor(z / HashCell));

        void IndexSegment(int a, int b)
        {
            var pa = _positions[a];
            var pb = _positions[b];
            var k0 = Key(MathF.Min(pa.X, pb.X), MathF.Min(pa.Z, pb.Z));
            var k1 = Key(MathF.Max(pa.X, pb.X), MathF.Max(pa.Z, pb.Z));
            for (int kx = k0.Item1; kx <= k1.Item1; kx++)
                for (int kz = k0.Item2; kz <= k1.Item2; kz++)
                    Cell((kx, kz)).Add((a, b));
        }

        /// <summary>Distance horizontale au sentier le plus proche (Infinity si aucun à moins de 100 m).</summary>
        public float DistanceToTrail(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.PositiveInfinity;
            var key = Key(x, z);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!_grid.TryGetValue((key.Item1 + dx, key.Item2 + dz), out var segs)) continue;
                    foreach (var seg in segs)
                    {
                        var a = SimMath.XZ(_positions[seg.A]);
                        var b = SimMath.XZ(_positions[seg.B]);
                        best = MathF.Min(best, Vector2.Distance(p, ClosestPointToSegment(p, a, b)));
                    }
                }
            return best;
        }

        /// <summary>Point du segment [a, b] le plus proche de p (Geometry2D.get_closest_point_to_segment).</summary>
        public static Vector2 ClosestPointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var d = b - a;
            float l2 = d.LengthSquared();
            if (l2 < 1e-20f) return a;
            float t = Vector2.Dot(p - a, d) / l2;
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return a + d * t;
        }

        public bool IsOnTrail(float x, float z) => DistanceToTrail(x, z) <= OnTrailDist;

        /// <summary>Nœud de sentier le plus proche (distance 3D, à égalité le plus petit index) ; −1 si réseau vide.
        /// Les nœuds de hameau (v28) ne sont pas candidats : le raccord reste sur le sentier.</summary>
        public int NearestNode(Vector3 pos)
        {
            int best = -1;
            float bestD = float.PositiveInfinity;
            for (int i = 0; i < _trailNodes; i++)
            {
                float d = Vector3.DistanceSquared(_positions[i], pos);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        public Vector3 NodePosition(int id) => _positions[id];

        /// <summary>Plus court chemin entre deux nœuds (A*, coût et heuristique = distance 3D,
        /// comme AStar3D de Godot). Liste des positions, vide si aucun chemin.</summary>
        public List<Vector3> GetPointPath(int from, int to)
        {
            var path = new List<Vector3>();
            var ids = GetIdPath(from, to);
            foreach (int id in ids) path.Add(_positions[id]);
            return path;
        }

        public List<int> GetIdPath(int from, int to)
        {
            var result = new List<int>();
            int n = _positions.Count;
            if (from < 0 || to < 0 || from >= n || to >= n) return result;
            if (from == to) { result.Add(from); return result; }
            var g = new float[n];
            var prev = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { g[i] = float.PositiveInfinity; prev[i] = -1; }
            var end = _positions[to];
            var open = new MinHeap();
            g[from] = 0f;
            open.Push(Vector3.Distance(_positions[from], end), 0f, from);
            bool found = false;
            while (open.Count > 0)
            {
                var (_, gs, id) = open.Pop();
                if (closed[id] || gs > g[id]) continue;   // entrée périmée
                if (id == to) { found = true; break; }
                closed[id] = true;
                foreach (int nb in _neighbors[id])
                {
                    if (closed[nb]) continue;
                    float tentative = g[id] + Vector3.Distance(_positions[id], _positions[nb]);
                    if (tentative >= g[nb]) continue;
                    g[nb] = tentative;
                    prev[nb] = id;
                    open.Push(tentative + Vector3.Distance(_positions[nb], end), tentative, nb);
                }
            }
            if (!found) return result;
            for (int c = to; c != -1; c = prev[c]) result.Add(c);
            result.Reverse();
            return result;
        }

        /// <summary>Itinéraire depuis une position quelconque jusqu'à un lieu (id de POI).
        /// Renvoie la liste des points à suivre (le premier = rejoindre le sentier).
        /// Vide si le lieu n'est pas relié au réseau (ex. décollage secret).</summary>
        public List<Vector3> RouteToPoi(Vector3 from, string poiId)
        {
            if (!_poiNode.TryGetValue(poiId, out int goal)) return new List<Vector3>();
            int start = NearestNode(from);
            var path = GetPointPath(start, goal);
            if (path.Count == 0) return path;
            var end = _targets.TryGetValue(poiId, out var at) ? at : Region.PoiPosition(poiId);
            if (Vector3.Distance(path[path.Count - 1], end) > 1f) path.Add(end);
            return path;
        }

        public bool HasRoute(string poiId) => _poiNode.ContainsKey(poiId);

        /// <summary>Hameaux (v28) routables : un nœud à leur point d'arrivée (la gourde de la fontaine, posée là où l'on peut
        /// se tenir ; le centre est occupé par la fontaine), relié au nœud de sentier le plus proche (sentier, ou arrêt de
        /// navette déjà raccordé à son sentier). Le nœud n'est pas indexé : il ne compte pas comme « sur le sentier ».
        /// Appelé une fois, après la construction (ValleyBootstrap) ; `arrivals` = WorldLayout.FountainItems.</summary>
        public void AddHamlets(Hamlets hamlets, IReadOnlyDictionary<string, Vector3> arrivals)
        {
            foreach (var h in hamlets.List)
            {
                var at = arrivals.TryGetValue(h.Id, out var f) ? f : h.Pos;
                int near = NearestNode(at);
                if (near < 0) continue;
                int id = _positions.Count;
                _positions.Add(at);
                _neighbors.Add(new List<int>());
                Connect(id, near);
                _poiNode[h.Id] = id;
                _targets[h.Id] = at;
            }
        }

        /// <summary>Longueur, D+ et D- d'une suite de points.</summary>
        public static PathStats GetPathStats(IReadOnlyList<Vector3> path)
        {
            float length = 0f, up = 0f, down = 0f;
            for (int k = 0; k < path.Count - 1; k++)
            {
                var a = path[k];
                var b = path[k + 1];
                length += Vector2.Distance(SimMath.XZ(a), SimMath.XZ(b));
                float dh = b.Y - a.Y;
                if (dh > 0f) up += dh;
                else down -= dh;
            }
            return new PathStats(length, up, down);
        }

        /// <summary>Temps de marche indicatif des panneaux (norme DIN 33466, utilisée par les
        /// clubs alpins) : 4 km/h à plat, 300 m/h en montée, 500 m/h en descente ;
        /// on prend le plus grand des deux temps + la moitié du plus petit.</summary>
        public static float HikingTimeHours(float lengthM, float ascentM, float descentM)
        {
            float tH = lengthM / 4000f;
            float tV = ascentM / 300f + descentM / 500f;
            return MathF.Max(tH, tV) + MathF.Min(tH, tV) * 0.5f;
        }

        /// <summary>Temps annoncé d'un itinéraire (v20) : les tronçons sur sentier au temps des panneaux, les tronçons
        /// hors sentier au temps des panneaux divisé par le facteur hors sentier (×0,75 : le marcheur y avance moins vite).
        /// Chaque tronçon est classé par son milieu.</summary>
        public float RouteHours(IReadOnlyList<Vector3> path, float offTrailFactor = Walker.OffTrailFactorDefault)
        {
            float onL = 0f, onUp = 0f, onDown = 0f, offL = 0f, offUp = 0f, offDown = 0f;
            for (int k = 0; k < path.Count - 1; k++)
            {
                var a = path[k];
                var b = path[k + 1];
                float len = Vector2.Distance(SimMath.XZ(a), SimMath.XZ(b));
                float dh = b.Y - a.Y;
                bool on = IsOnTrail((a.X + b.X) * 0.5f, (a.Z + b.Z) * 0.5f);
                if (on) { onL += len; if (dh > 0f) onUp += dh; else onDown -= dh; }
                else { offL += len; if (dh > 0f) offUp += dh; else offDown -= dh; }
            }
            float factor = offTrailFactor > 0f ? offTrailFactor : 1f;
            return HikingTimeHours(onL, onUp, onDown) + HikingTimeHours(offL, offUp, offDown) / factor;
        }

        public static string FormatDuration(float hours)
        {
            // arrondi à 5 min comme les panneaux
            int minutes = (int)MathF.Round(hours * 60f / 5f, MidpointRounding.AwayFromZero) * 5;
            if (minutes < 60) return Math.Max(minutes, 5) + " min";
            return (minutes / 60) + " h " + (minutes % 60).ToString("00");
        }

        /// File de priorité minimale (tas binaire) pour l'A* : f croissant, puis g décroissant
        /// (à égalité, on préfère le nœud le plus avancé, comme Godot), puis index croissant.
        sealed class MinHeap
        {
            readonly List<(float F, float G, int Id)> _h = new List<(float, float, int)>();
            public int Count => _h.Count;

            static bool Less((float F, float G, int Id) a, (float F, float G, int Id) b)
            {
                if (a.F != b.F) return a.F < b.F;
                if (a.G != b.G) return a.G > b.G;
                return a.Id < b.Id;
            }

            public void Push(float f, float g, int id)
            {
                _h.Add((f, g, id));
                int i = _h.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (!Less(_h[i], _h[p])) break;
                    (_h[i], _h[p]) = (_h[p], _h[i]);
                    i = p;
                }
            }

            public (float F, float G, int Id) Pop()
            {
                var top = _h[0];
                int last = _h.Count - 1;
                _h[0] = _h[last];
                _h.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, m = i;
                    if (l < _h.Count && Less(_h[l], _h[m])) m = l;
                    if (r < _h.Count && Less(_h[r], _h[m])) m = r;
                    if (m == i) break;
                    (_h[i], _h[m]) = (_h[m], _h[i]);
                    i = m;
                }
                return top;
            }
        }
    }
}
