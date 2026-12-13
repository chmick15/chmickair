using System;
using System.Collections.Generic;
using System.Numerics;

// Champ d'obstacles : la « géométrie de collision » du monde, en simulation pure.
//
// Explication
// -----------
// Le rendu dessine des objets détaillés (chalets, arbres, pylônes…) ; pour les
// collisions, on les remplace par quelques formes SIMPLES mais EXACTES, dont on
// sait calculer la distance signée (négative à l'intérieur) d'un point :
//
//  • Prisme   : un polygone convexe (x, y) extrudé le long de l'axe z local,
//               tourné d'un cap autour de la verticale. Une boîte est un prisme
//               à section rectangulaire ; un toit à deux pans, un prisme à
//               section triangulaire.
//  • Révolution : un polygone convexe (ρ, y) qui touche l'axe (ρ = 0), tourné
//               autour de la verticale. Cylindre (tronc, poteau, personne),
//               cône (couronne d'épicéa), tronc de cône (pylône), « boule » à
//               facettes (couronne de feuillu)… La distance à un solide de
//               révolution est exactement la distance, dans le demi-plan
//               méridien (ρ, y), au polygone : un calcul 2D !
//  • Capsule  : segment épaissi (câbles du téléphérique, montants de pylône).
//
// Toutes ces formes sont CONVEXES : la distance d'un point mobile p(t) = a + t·(b − a)
// à une forme convexe est une fonction convexe de t. Le balayage (SweepSphere)
// en profite : avance prudente (on avance de la distance libre, impossible de
// « sauter » par-dessus un obstacle), puis, si besoin, recherche du minimum et
// dichotomie. Aucun pas de temps ne peut traverser un mur, même à 200 m/s.
//
// Index spatial : grille régulière dans le plan (x, z) (cases de 16 m), au format
// « CSR » (un tableau d'index + un tableau de débuts de case) : zéro allocation
// pendant les requêtes. Chaque forme est rangée dans toutes les cases que touche
// sa boîte englobante. Les requêtes ne sont PAS réentrantes (marquage anti-
// doublon partagé) : à appeler depuis un seul fil, comme toute la simulation.
//
// Pratique : on ajoute les formes (AddBox, AddPrism, AddRevolve, AddCapsule…),
// puis Build() une fois ; ensuite Overlap / SweepSphere.
namespace ChMickair.Sim
{
    public sealed class ObstacleField : IObstacles
    {
        enum ShapeType : byte { Prism, Revolve, Capsule, Tree }

        struct Shape
        {
            public ShapeType Type;
            public ObstacleKind Kind;
            public int Owner;
            public Vector3 P;          // prisme : origine ; révolution : pied de l'axe ; capsule : A
            public Vector3 Q;          // capsule : B
            public float Cos, Sin;     // cap du prisme
            public float HalfZ;        // prisme : demi-longueur d'extrusion ; capsule : rayon
            public int PolyStart, PolyCount;
            public Vector3 Min, Max;   // boîte englobante (monde)
        }

        public const float DefaultCell = 16f;
        /// <summary>Tronc et couronne d'un arbre : identifiant constant (pas de chaîne par arbre).</summary>
        const string TreeId = "arbre";
        /// <summary>Tolérance de contact du balayage (m).</summary>
        public const float SweepEps = 1e-3f;
        /// <summary>Tolérance angulaire (v27) : un pas dont la composante « dans » l'obstacle ne dépasse pas cette
        /// fraction de sa longueur est un glissement, pas un contact (évite le zéro-progression sur les bords fins).</summary>
        public const float ContactSlide = 1e-3f;

        readonly float _cell;
        Shape[] _shapes = new Shape[256];
        int _shapeCount;
        readonly List<string> _ownerIds = new List<string>();
        // Polygones : sommets, normales sortantes des arêtes, décalages (n·v), arête sur l'axe.
        Vector2[] _pv = new Vector2[1024];
        Vector2[] _pn = new Vector2[1024];
        float[] _po = new float[1024];
        bool[] _pAxis = new bool[1024];
        int _polyCount;

        // Grille CSR
        float _gx0, _gz0;
        int _gnx, _gnz;
        int[] _cellStart = Array.Empty<int>();
        int[] _cellItems = Array.Empty<int>();
        int[] _stamp = Array.Empty<int>();
        int _query;
        bool _built;

        public ObstacleField(float cellSize = DefaultCell) { _cell = cellSize; }

        public int ShapeCount => _shapeCount;
        public int OwnerCount => _ownerIds.Count;
        public float CellSize => _cell;
        public string OwnerId(int owner) => _ownerIds[owner];

        /// <summary>Forêt procédurale (ForestField) : ses arbres sont des formes de collision, générées
        /// à la demande par cellule, sans être rangés dans la grille. Null : pas de forêt.</summary>
        public ForestField Forest;
        readonly Vector2[] _crown = new Vector2[8];

        // ------------------------------------------------------------ construction

        /// <summary>Déclare un objet (maison, arbre…) ; renvoie son numéro, à passer aux Add*.</summary>
        public int AddOwner(string id)
        {
            _ownerIds.Add(id);
            return _ownerIds.Count - 1;
        }

        /// <summary>Boîte tournée d'un cap `yaw` autour de la verticale. `center` = centre de la boîte,
        /// `half` = demi-dimensions locales (x, y, z). Repère local : +z → (sin yaw, 0, cos yaw),
        /// +x → (cos yaw, 0, −sin yaw) (comme Basis(Vector3.UP, yaw) de Godot).</summary>
        public void AddBox(int owner, ObstacleKind kind, Vector3 center, float yaw, Vector3 half)
        {
            var poly = new[]
            {
                new Vector2(-half.X, -half.Y), new Vector2(half.X, -half.Y),
                new Vector2(half.X, half.Y), new Vector2(-half.X, half.Y),
            };
            AddPrism(owner, kind, center, yaw, poly, half.Z);
        }

        /// <summary>Prisme : polygone convexe `poly` (x, y locaux, autour de `origin`) extrudé
        /// sur z local ∈ [−halfZ, halfZ], tourné de `yaw`.</summary>
        public void AddPrism(int owner, ObstacleKind kind, Vector3 origin, float yaw, Vector2[] poly, float halfZ)
        {
            var s = new Shape
            {
                Type = ShapeType.Prism, Kind = kind, Owner = owner, P = origin,
                Cos = MathF.Cos(yaw), Sin = MathF.Sin(yaw), HalfZ = halfZ,
            };
            AddPolygon(ref s, poly, false);
            // Boîte englobante : on transforme les 2·n sommets.
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            foreach (var v in poly)
                for (int k = -1; k <= 1; k += 2)
                {
                    var w = LocalToWorld(s, new Vector3(v.X, v.Y, k * halfZ));
                    min = Vector3.Min(min, w);
                    max = Vector3.Max(max, w);
                }
            s.Min = min;
            s.Max = max;
            Push(s);
        }

        /// <summary>Solide de révolution autour de la verticale passant par `basePoint` ;
        /// `profile` = polygone convexe (ρ ≥ 0, y relatif) qui doit toucher l'axe ρ = 0.</summary>
        public void AddRevolve(int owner, ObstacleKind kind, Vector3 basePoint, Vector2[] profile)
        {
            var s = new Shape { Type = ShapeType.Revolve, Kind = kind, Owner = owner, P = basePoint };
            AddPolygon(ref s, profile, true);
            float rMax = 0f, yMin = float.MaxValue, yMax = float.MinValue;
            foreach (var v in profile)
            {
                rMax = MathF.Max(rMax, v.X);
                yMin = MathF.Min(yMin, v.Y);
                yMax = MathF.Max(yMax, v.Y);
            }
            s.Min = basePoint + new Vector3(-rMax, yMin, -rMax);
            s.Max = basePoint + new Vector3(rMax, yMax, rMax);
            Push(s);
        }

        /// <summary>Cylindre vertical (rayon r, de y0 à y1 au-dessus de basePoint).</summary>
        public void AddCylinder(int owner, ObstacleKind kind, Vector3 basePoint, float r, float y0, float y1)
            => AddRevolve(owner, kind, basePoint, new[] { new Vector2(0, y0), new Vector2(r, y0), new Vector2(r, y1), new Vector2(0, y1) });

        /// <summary>Tronc de cône vertical (rayon r0 en y0, r1 en y1 ; r1 = 0 : cône).</summary>
        public void AddFrustum(int owner, ObstacleKind kind, Vector3 basePoint, float r0, float y0, float r1, float y1)
        {
            if (r1 <= 1e-4f)
                AddRevolve(owner, kind, basePoint, new[] { new Vector2(0, y0), new Vector2(r0, y0), new Vector2(0, y1) });
            else
                AddRevolve(owner, kind, basePoint, new[] { new Vector2(0, y0), new Vector2(r0, y0), new Vector2(r1, y1), new Vector2(0, y1) });
        }

        /// <summary>Capsule : segment [a, b] épaissi de r.</summary>
        public void AddCapsule(int owner, ObstacleKind kind, Vector3 a, Vector3 b, float r)
        {
            var s = new Shape
            {
                Type = ShapeType.Capsule, Kind = kind, Owner = owner, P = a, Q = b, HalfZ = r,
                Min = Vector3.Min(a, b) - new Vector3(r), Max = Vector3.Max(a, b) + new Vector3(r),
            };
            Push(s);
        }

        void Push(in Shape s)
        {
            if (_built) throw new InvalidOperationException("ObstacleField : Build() déjà appelé");
            if (_shapeCount == _shapes.Length) Array.Resize(ref _shapes, _shapes.Length * 2);
            _shapes[_shapeCount++] = s;
        }

        void AddPolygon(ref Shape s, Vector2[] poly, bool revolve)
        {
            int n = poly.Length;
            if (n < 3) throw new ArgumentException("polygone : au moins 3 sommets");
            // Sens trigonométrique imposé (normales sortantes = (e.y, −e.x)).
            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % n];
                area += a.X * b.Y - b.X * a.Y;
            }
            while (_polyCount + n > _pv.Length)
            {
                int m = _pv.Length * 2;
                Array.Resize(ref _pv, m);
                Array.Resize(ref _pn, m);
                Array.Resize(ref _po, m);
                Array.Resize(ref _pAxis, m);
            }
            s.PolyStart = _polyCount;
            s.PolyCount = n;
            for (int i = 0; i < n; i++)
                _pv[_polyCount + i] = area >= 0f ? poly[i] : poly[n - 1 - i];
            for (int i = 0; i < n; i++)
            {
                var a = _pv[_polyCount + i];
                var b = _pv[_polyCount + (i + 1) % n];
                var e = b - a;
                var nn = SimMath.SafeNormalize(new Vector2(e.Y, -e.X));
                _pn[_polyCount + i] = nn;
                _po[_polyCount + i] = Vector2.Dot(nn, a);
                // Arête posée sur l'axe de révolution : ce n'est pas une vraie surface.
                _pAxis[_polyCount + i] = revolve && MathF.Abs(a.X) < 1e-5f && MathF.Abs(b.X) < 1e-5f;
            }
            _polyCount += n;
        }

        /// <summary>Range les formes dans la grille. À appeler une fois, après tous les Add*.</summary>
        public void Build()
        {
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            for (int i = 0; i < _shapeCount; i++)
            {
                min = Vector3.Min(min, _shapes[i].Min);
                max = Vector3.Max(max, _shapes[i].Max);
            }
            if (_shapeCount == 0) { min = Vector3.Zero; max = Vector3.One; }
            _gx0 = MathF.Floor(min.X / _cell) * _cell;
            _gz0 = MathF.Floor(min.Z / _cell) * _cell;
            _gnx = Math.Max((int)MathF.Ceiling((max.X - _gx0) / _cell), 1) + 1;
            _gnz = Math.Max((int)MathF.Ceiling((max.Z - _gz0) / _cell), 1) + 1;
            var counts = new int[_gnx * _gnz + 1];
            var cells = new HashSet<int>();
            for (int pass = 0; pass < 2; pass++)
            {
                int[] fill = null;
                if (pass == 1)
                {
                    // Débuts de case (somme cumulée).
                    int acc = 0;
                    for (int c = 0; c < counts.Length; c++) { int k = counts[c]; counts[c] = acc; acc += k; }
                    _cellStart = (int[])counts.Clone();
                    _cellItems = new int[acc];
                    fill = counts;
                }
                for (int i = 0; i < _shapeCount; i++)
                {
                    cells.Clear();
                    ShapeCells(i, cells);
                    // Ordre déterministe : HashSet<int> énumère dans l'ordre d'insertion ici
                    // (aucune suppression), lui-même déterministe.
                    foreach (int c in cells)
                    {
                        if (pass == 0) counts[c]++;
                        else _cellItems[fill[c]++] = i;
                    }
                }
            }
            _stamp = new int[_shapeCount];
            _built = true;
        }

        void ShapeCells(int i, HashSet<int> cells)
        {
            ref var s = ref _shapes[i];
            if (s.Type == ShapeType.Capsule)
            {
                // Long câble : on découpe en tronçons pour ne pas remplir toute sa boîte englobante.
                float len = Vector3.Distance(s.P, s.Q);
                int n = Math.Max((int)MathF.Ceiling(len / (_cell * 0.5f)), 1);
                for (int k = 0; k < n; k++)
                {
                    var a = Vector3.Lerp(s.P, s.Q, (float)k / n);
                    var b = Vector3.Lerp(s.P, s.Q, (float)(k + 1) / n);
                    AddCells(MathF.Min(a.X, b.X) - s.HalfZ, MathF.Min(a.Z, b.Z) - s.HalfZ,
                             MathF.Max(a.X, b.X) + s.HalfZ, MathF.Max(a.Z, b.Z) + s.HalfZ, cells);
                }
                return;
            }
            AddCells(s.Min.X, s.Min.Z, s.Max.X, s.Max.Z, cells);
        }

        void AddCells(float x0, float z0, float x1, float z1, HashSet<int> cells)
        {
            CellRange(x0, z0, x1, z1, out int i0, out int j0, out int i1, out int j1);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    cells.Add(j * _gnx + i);
        }

        void CellRange(float x0, float z0, float x1, float z1, out int i0, out int j0, out int i1, out int j1)
        {
            i0 = Math.Max((int)MathF.Floor((x0 - _gx0) / _cell), 0);
            j0 = Math.Max((int)MathF.Floor((z0 - _gz0) / _cell), 0);
            i1 = Math.Min((int)MathF.Floor((x1 - _gx0) / _cell), _gnx - 1);
            j1 = Math.Min((int)MathF.Floor((z1 - _gz0) / _cell), _gnz - 1);
        }

        // ------------------------------------------------------------ requêtes

        public bool Overlap(Vector3 center, float radius, out Contact contact)
        {
            contact = default;
            if (!_built) return false;
            CellRange(center.X - radius, center.Z - radius, center.X + radius, center.Z + radius, out int i0, out int j0, out int i1, out int j1);
            float best = 0f;
            Shape bestS = default;
            Vector3 bestN = Vector3.Zero;
            bool hit = false;
            int q = NextQuery();
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int c = j * _gnx + i;
                    for (int k = _cellStart[c], e = _cellStart[c + 1]; k < e; k++)
                    {
                        int id = _cellItems[k];
                        if (_stamp[id] == q) continue;
                        _stamp[id] = q;
                        ref var s = ref _shapes[id];
                        if (center.X + radius < s.Min.X || center.X - radius > s.Max.X ||
                            center.Y + radius < s.Min.Y || center.Y - radius > s.Max.Y ||
                            center.Z + radius < s.Min.Z || center.Z - radius > s.Max.Z) continue;
                        float d = SignedDistance(s, center, out var n);
                        float depth = radius - d;
                        if (depth > best)
                        {
                            best = depth;
                            bestS = s;
                            bestN = n;
                            hit = true;
                        }
                    }
                }
            if (Forest != null)
            {
                var lo = center - new Vector3(radius);
                var hi = center + new Vector3(radius);
                for (int cj = ForestField.CellIndex(lo.Z - ForestField.MaxCrownRadius); cj <= ForestField.CellIndex(hi.Z + ForestField.MaxCrownRadius); cj++)
                    for (int ci = ForestField.CellIndex(lo.X - ForestField.MaxCrownRadius); ci <= ForestField.CellIndex(hi.X + ForestField.MaxCrownRadius); ci++)
                        foreach (var tr in Forest.Cell(ci, cj))
                        {
                            if (!TreeMayMeet(tr, lo, hi)) continue;
                            float d = TreeSD(tr, center, out var n);
                            float depth = radius - d;
                            if (depth > best)
                            {
                                best = depth;
                                bestS = TreeShape(tr);
                                bestN = n;
                                hit = true;
                            }
                        }
            }
            if (!hit) return false;
            contact = MakeContact(bestS, bestN, best);
            return true;
        }

        public bool SweepSphere(Vector3 a, Vector3 b, float radius, out float t, out Contact contact)
        {
            t = 1f;
            contact = default;
            if (!_built) return false;
            // Long trajet : on le découpe en tronçons de 2 cases, traités dans l'ordre ;
            // le premier tronçon touché donne le premier obstacle rencontré.
            float len = Vector3.Distance(a, b);
            int pieces = Math.Max((int)MathF.Ceiling(len / (2f * _cell)), 1);
            for (int p = 0; p < pieces; p++)
            {
                float t0 = (float)p / pieces, t1 = (float)(p + 1) / pieces;
                var pa = Vector3.Lerp(a, b, t0);
                var pb = Vector3.Lerp(a, b, t1);
                if (SweepPiece(pa, pb, radius, out float tp, out contact))
                {
                    t = t0 + (t1 - t0) * tp;
                    return true;
                }
            }
            return false;
        }

        bool SweepPiece(Vector3 a, Vector3 b, float radius, out float tBest, out Contact contact)
        {
            tBest = 1f;
            contact = default;
            var lo = Vector3.Min(a, b) - new Vector3(radius);
            var hi = Vector3.Max(a, b) + new Vector3(radius);
            CellRange(lo.X, lo.Z, hi.X, hi.Z, out int i0, out int j0, out int i1, out int j1);
            bool hit = false;
            Shape bestS = default;
            int bestIdx = int.MaxValue;
            Vector3 bestN = Vector3.Zero;
            float bestDepth = 0f;
            int q = NextQuery();
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int c = j * _gnx + i;
                    for (int k = _cellStart[c], e = _cellStart[c + 1]; k < e; k++)
                    {
                        int id = _cellItems[k];
                        if (_stamp[id] == q) continue;
                        _stamp[id] = q;
                        ref var s = ref _shapes[id];
                        if (hi.X < s.Min.X || lo.X > s.Max.X || hi.Y < s.Min.Y || lo.Y > s.Max.Y || hi.Z < s.Min.Z || lo.Z > s.Max.Z) continue;
                        if (SweepShape(s, a, b, radius, tBest, out float th, out var n, out float depth) && th < tBest + 1e-7f
                            && (!hit || th < tBest || id < bestIdx))
                        {
                            tBest = th;
                            bestS = s;
                            bestIdx = id;
                            bestN = n;
                            bestDepth = depth;
                            hit = true;
                        }
                    }
                }
            if (Forest != null)
            {
                for (int cj = ForestField.CellIndex(lo.Z - ForestField.MaxCrownRadius); cj <= ForestField.CellIndex(hi.Z + ForestField.MaxCrownRadius); cj++)
                    for (int ci = ForestField.CellIndex(lo.X - ForestField.MaxCrownRadius); ci <= ForestField.CellIndex(hi.X + ForestField.MaxCrownRadius); ci++)
                        foreach (var tr in Forest.Cell(ci, cj))
                        {
                            if (!TreeMayMeet(tr, lo, hi)) continue;
                            var s = TreeShape(tr);
                            if (SweepShape(s, a, b, radius, tBest, out float th, out var n, out float depth) && th < tBest + 1e-7f
                                && (!hit || th < tBest))
                            {
                                tBest = th;
                                bestS = s;
                                bestIdx = int.MaxValue;
                                bestN = n;
                                bestDepth = depth;
                                hit = true;
                            }
                        }
            }
            if (!hit) { tBest = 1f; return false; }
            contact = MakeContact(bestS, bestN, bestDepth);
            return true;
        }

        /// Premier instant t ∈ [0, tMax] où la sphère touche la forme.
        bool SweepShape(in Shape s, Vector3 a, Vector3 b, float r, float tMax, out float t, out Vector3 n, out float depth)
        {
            t = 0f;
            depth = 0f;
            var ab = b - a;
            float len = ab.Length();
            float f0 = SignedDistance(s, a, out n) - r;
            if (f0 <= SweepEps)
            {
                // Déjà au contact (à 1 mm près) au départ : seul compte le mouvement qui s'enfonce
                // (on peut toujours s'écarter d'un mur qu'on touche, ni glisser le long de lui).
                // v27 : un pas qui s'écarte ou seulement tangent n'est PAS un contact (sinon, une
                // forme fine touchée au départ bloquait tout pas, même le glissement : progression nulle).
                if (len < 1e-9f || Vector3.Dot(ab, n) >= -ContactSlide * len) return false;
                depth = MathF.Max(-f0, 0f);
                return true;
            }
            if (len < 1e-9f) return false;
            // 1) Avance prudente : la distance est 1-lipschitzienne, avancer de f ne traverse rien.
            float f = f0;
            for (int it = 0; it < 24; it++)
            {
                t += f / len;
                if (t > tMax) return false;
                f = SignedDistance(s, a + ab * t, out n) - r;
                if (f < SweepEps) { depth = MathF.Max(-f, 0f); return true; }
            }
            // 2) Cas rasant (rare) : f est convexe en t → minimum par section dorée,
            //    puis dichotomie sur la partie décroissante.
            float lo = t, hi = tMax;
            const float g = 0.381966f;
            float m1 = lo + (hi - lo) * g, m2 = hi - (hi - lo) * g;
            float f1 = SignedDistance(s, a + ab * m1, out _) - r, f2 = SignedDistance(s, a + ab * m2, out _) - r;
            for (int it = 0; it < 40 && hi - lo > 1e-6f; it++)
            {
                if (f1 < f2) { hi = m2; m2 = m1; f2 = f1; m1 = lo + (hi - lo) * g; f1 = SignedDistance(s, a + ab * m1, out _) - r; }
                else { lo = m1; m1 = m2; f1 = f2; m2 = hi - (hi - lo) * g; f2 = SignedDistance(s, a + ab * m2, out _) - r; }
            }
            float tm = (lo + hi) * 0.5f;
            if (SignedDistance(s, a + ab * tm, out _) - r > SweepEps) return false;
            float l2 = t, h2 = tm;
            for (int it = 0; it < 40; it++)
            {
                float mid = (l2 + h2) * 0.5f;
                if (SignedDistance(s, a + ab * mid, out _) - r > 0f) l2 = mid;
                else h2 = mid;
            }
            t = h2;
            f = SignedDistance(s, a + ab * t, out n) - r;
            depth = MathF.Max(-f, 0f);
            return true;
        }

        Contact MakeContact(in Shape s, Vector3 n, float depth)
            => new Contact { Kind = s.Kind, Normal = n, Depth = depth, Id = s.Owner >= 0 ? _ownerIds[s.Owner] : TreeId };

        int NextQuery()
        {
            if (++_query == int.MaxValue)
            {
                Array.Clear(_stamp, 0, _stamp.Length);
                _query = 1;
            }
            return _query;
        }

        // ------------------------------------------------------------ arbres (forêt procédurale)

        /// Marge sous le sol : le tronc s'enfonce un peu (comme les bâtiments).
        const float TreeSkirt = 0.5f;

        /// Forme de collision d'un arbre : P = pied, Q = (base de couronne, hauteur, rayon de couronne),
        /// HalfZ = rayon du tronc, Cos = espèce (entier stocké en flottant : pas de champ dédié).
        static Shape TreeShape(in TreeInstance t)
        {
            float R = t.CrownRadius;
            return new Shape
            {
                Type = ShapeType.Tree, Kind = ObstacleKind.Tree, Owner = -1, P = t.Pos,
                Q = new Vector3(t.CrownBase, t.Height, R), Cos = (float)(int)t.Species, HalfZ = t.TrunkRadius,
                Min = new Vector3(t.Pos.X - R, t.Pos.Y - TreeSkirt, t.Pos.Z - R),
                Max = new Vector3(t.Pos.X + R, t.Pos.Y + t.Height, t.Pos.Z + R),
            };
        }

        /// Un arbre peut-il toucher la boîte [lo, hi] (enveloppe de la couronne et du tronc) ?
        static bool TreeMayMeet(in TreeInstance t, Vector3 lo, Vector3 hi)
        {
            float R = t.CrownRadius;
            return hi.X >= t.Pos.X - R && lo.X <= t.Pos.X + R && hi.Z >= t.Pos.Z - R && lo.Z <= t.Pos.Z + R
                && hi.Y >= t.Pos.Y - TreeSkirt && lo.Y <= t.Pos.Y + t.Height;
        }

        /// Distance signée d'un point à l'arbre : min(tronc, couronne). Tronc : rectangle en (ρ, y) ;
        /// couronne : polygone convexe en (ρ, y) (ForestField.CrownVerts).
        float TreeSD(in Shape s, Vector3 c, out Vector3 normal)
            => TreeSD(s.P, s.Q.X, s.Q.Y, s.Q.Z, s.HalfZ, (TreeSpecies)(int)s.Cos, c, out normal);

        /// Distance signée d'un arbre de la forêt (sans passer par une forme : rapide).
        float TreeSD(in TreeInstance t, Vector3 c, out Vector3 normal)
            => TreeSD(t.Pos, t.CrownBase, t.Height, t.CrownRadius, t.TrunkRadius, t.Species, c, out normal);

        float TreeSD(Vector3 p, float cb, float H, float R, float tr, TreeSpecies sp, Vector3 c, out Vector3 normal)
        {
            var d = c - p;
            float rho = MathF.Sqrt(d.X * d.X + d.Z * d.Z);
            float rx = 1f, rz = 0f;
            if (rho > 1e-6f) { rx = d.X / rho; rz = d.Z / rho; }

            // Tronc : boîte ρ ∈ [0, tr], y ∈ [−skirt, cb + 0,3] (distance exacte en 2D).
            float y0 = -TreeSkirt, y1 = ForestField.TrunkTop(sp, cb, H);
            float cy = 0.5f * (y0 + y1), hy = 0.5f * (y1 - y0), cr = 0.5f * tr;
            float dr = rho - cr, dy = d.Y - cy;
            float qx = MathF.Abs(dr) - cr, qy = MathF.Abs(dy) - hy;
            float ox = MathF.Max(qx, 0f), oy = MathF.Max(qy, 0f);
            float trunkD;
            Vector2 tn;
            if (ox > 0f || oy > 0f)
            {
                float len = MathF.Sqrt(ox * ox + oy * oy);
                trunkD = len;
                tn = new Vector2(ox * Sgn(dr), oy * Sgn(dy)) / len;
            }
            else if (qx > qy) { trunkD = qx; tn = new Vector2(Sgn(dr), 0f); }
            else { trunkD = qy; tn = new Vector2(0f, Sgn(dy)); }

            int n = ForestField.CrownVerts(sp, cb, H, R, _crown);
            float crownD = ConvexSD(_crown, n, new Vector2(rho, d.Y), out var cn);
            if (trunkD <= crownD)
            {
                normal = new Vector3(tn.X * rx, tn.Y, tn.X * rz);
                return trunkD;
            }
            normal = new Vector3(cn.X * rx, cn.Y, cn.X * rz);
            return crownD;
        }

        static float Sgn(float v) => v >= 0f ? 1f : -1f;

        /// Distance signée à un polygone convexe (ρ ≥ 0, sens trigonométrique) ; l'arête sur l'axe
        /// ρ = 0 n'est pas une surface (comme dans Poly2D).
        static float ConvexSD(Vector2[] v, int n, Vector2 p, out Vector2 normal)
        {
            // Une passe : maximum des demi-plans (dedans/dehors) et, pour l'intérieur, la face la plus proche.
            float maxSd = float.NegativeInfinity, pen = float.PositiveInfinity;
            normal = Vector2.UnitY;
            for (int i = 0; i < n; i++)
            {
                var a = v[i];
                var b = v[i + 1 < n ? i + 1 : 0];
                var e = b - a;
                float len2 = e.X * e.X + e.Y * e.Y;
                if (len2 < 1e-18f) continue;
                float inv = 1f / MathF.Sqrt(len2);
                var nn = new Vector2(e.Y * inv, -e.X * inv);
                float sd = nn.X * (p.X - a.X) + nn.Y * (p.Y - a.Y);
                if (sd > maxSd) maxSd = sd;
                // Arête posée sur l'axe de révolution : ce n'est pas une surface.
                if (MathF.Abs(a.X) < 1e-5f && MathF.Abs(b.X) < 1e-5f) continue;
                if (-sd < pen) { pen = -sd; normal = nn; }
            }
            if (maxSd <= 0f) return -pen;
            // Extérieur : point du contour le plus proche.
            float best = float.PositiveInfinity;
            var bq = p;
            for (int i = 0; i < n; i++)
            {
                var q = TrailNetwork.ClosestPointToSegment(p, v[i], v[i + 1 < n ? i + 1 : 0]);
                float d2 = Vector2.DistanceSquared(p, q);
                if (d2 < best) { best = d2; bq = q; }
            }
            float dist = MathF.Sqrt(best);
            normal = dist > 1e-9f ? (p - bq) / dist : Vector2.UnitY;
            return dist;
        }

        // ------------------------------------------------------------ géométrie

        static Vector3 LocalToWorld(in Shape s, Vector3 l)
            => s.P + new Vector3(l.X * s.Cos + l.Z * s.Sin, l.Y, -l.X * s.Sin + l.Z * s.Cos);

        /// <summary>Distance signée du point à la forme (négative à l'intérieur) et normale sortante.</summary>
        float SignedDistance(in Shape s, Vector3 c, out Vector3 normal)
        {
            switch (s.Type)
            {
                case ShapeType.Capsule:
                {
                    var ab = s.Q - s.P;
                    float l2 = ab.LengthSquared();
                    float u = l2 > 1e-12f ? SimMath.Clamp(Vector3.Dot(c - s.P, ab) / l2, 0f, 1f) : 0f;
                    var d = c - (s.P + ab * u);
                    float dl = d.Length();
                    normal = dl > 1e-9f ? d / dl : Vector3.UnitY;
                    return dl - s.HalfZ;
                }
                case ShapeType.Revolve:
                {
                    var d = c - s.P;
                    float rho = MathF.Sqrt(d.X * d.X + d.Z * d.Z);
                    float sd = Poly2D(s.PolyStart, s.PolyCount, new Vector2(rho, d.Y), out var n2);
                    float rx = 1f, rz = 0f;
                    if (rho > 1e-6f) { rx = d.X / rho; rz = d.Z / rho; }
                    normal = new Vector3(n2.X * rx, n2.Y, n2.X * rz);
                    return sd;
                }
                case ShapeType.Tree:
                    return TreeSD(s, c, out normal);
                default:
                {
                    var d = c - s.P;
                    float lx = d.X * s.Cos - d.Z * s.Sin;
                    float lz = d.X * s.Sin + d.Z * s.Cos;
                    float sd2 = Poly2D(s.PolyStart, s.PolyCount, new Vector2(lx, d.Y), out var n2);
                    float sz = lz >= 0f ? 1f : -1f;
                    float dz = MathF.Abs(lz) - s.HalfZ;
                    float dist;
                    Vector3 ln;
                    if (sd2 > 0f && dz > 0f)
                    {
                        dist = MathF.Sqrt(sd2 * sd2 + dz * dz);
                        ln = new Vector3(n2.X * sd2, n2.Y * sd2, sz * dz) / dist;
                    }
                    else if (sd2 > dz)
                    {
                        dist = sd2;
                        ln = new Vector3(n2.X, n2.Y, 0f);
                    }
                    else
                    {
                        dist = dz;
                        ln = new Vector3(0f, 0f, sz);
                    }
                    normal = new Vector3(ln.X * s.Cos + ln.Z * s.Sin, ln.Y, -ln.X * s.Sin + ln.Z * s.Cos);
                    return dist;
                }
            }
        }

        /// Distance signée 2D à un polygone convexe, normale sortante.
        float Poly2D(int start, int count, Vector2 p, out Vector2 n)
        {
            float maxSd = float.NegativeInfinity;
            int end = start + count;
            for (int i = start; i < end; i++)
            {
                float sd = Vector2.Dot(_pn[i], p) - _po[i];
                if (sd > maxSd) maxSd = sd;
            }
            if (maxSd <= 0f)
            {
                // Intérieur : la face (réelle) la plus proche.
                float pen = float.PositiveInfinity;
                n = Vector2.UnitY;
                for (int i = start; i < end; i++)
                {
                    if (_pAxis[i]) continue;
                    float d = _po[i] - Vector2.Dot(_pn[i], p);
                    if (d < pen) { pen = d; n = _pn[i]; }
                }
                return -pen;
            }
            // Extérieur : point du contour le plus proche.
            float best = float.PositiveInfinity;
            var bq = p;
            for (int i = start; i < end; i++)
            {
                var a = _pv[i];
                var b = _pv[i + 1 < end ? i + 1 : start];
                var q = TrailNetwork.ClosestPointToSegment(p, a, b);
                float d2 = Vector2.DistanceSquared(p, q);
                if (d2 < best) { best = d2; bq = q; }
            }
            float dist = MathF.Sqrt(best);
            n = dist > 1e-9f ? (p - bq) / dist : Vector2.UnitY;
            return dist;
        }
    }
}
