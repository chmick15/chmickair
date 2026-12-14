using System;
using System.Collections.Generic;
using System.Numerics;

// Forêt procédurale : les arbres ne sont PAS stockés, ils sont DÉFINIS par cellule.
//
// Explication
// -----------
// Une forêt alpine compte 300 à 600 arbres par hectare : des millions d'arbres sur
// la vallée. Les stocker (ancienne liste de WorldLayout : 17 639 arbres, des points
// épars) ne ressemble pas à une forêt, et coûte cher. Ici, le monde est découpé en
// cellules de 16 m ; chaque cellule contient 4 × 4 emplacements de 4 m. Dans chaque
// emplacement, un tirage déterministe (hash de la cellule et de l'emplacement, graine
// fixe) décide s'il y a un arbre, où, de quelle espèce et de quelle taille.
//
//  • Densité : la carte de forêt de la région (RegionData.ForestDensity) donne la
//    proportion de couvert ; on la traduit en arbres par m² (≈ 0,06 au cœur d'une
//    forêt fermée, soit 600 par hectare avant clairières et bruit), réduite au-dessus de la limite des arbres
//    (≈ 2 200 m, quelques arbres isolés au-delà), près du lac et sur les fortes pentes.
//  • Clairières et lisières : bruit de valeurs à grande échelle (≈ 110 m) qui vide
//    quelques clairières ; bruit fin (≈ 9 m) qui casse la régularité.
//  • Étagement : feuillus en dessous de ~1 100 m, épicéas et sapins 850-1 800 m,
//    mélèzes 1 450-1 750 m et pins cembro au-dessus de 1 700 m (vers la limite).
//  • Exclusions (sentiers, bâtiments, zones libres) : un prédicat fourni par
//    WorldLayout, évalué à la génération de chaque arbre (une seule fois par cellule).
//
// Une cellule se calcule en quelques µs et se met en cache (ObstacleField ne demande
// que les cellules voisines d'une requête ; le rendu charge les cellules autour de la
// caméra). Le même monde sort toujours, quel que soit l'ordre des requêtes : le cache
// ne change jamais le résultat, seulement le temps de calcul.
//
// Pratique : var f = new ForestField(region, accept); f.Cell(ci, cj) ; f.CollectIn(…).
namespace ChMickair.Sim
{
    public sealed class ForestField
    {
        /// <summary>Côté d'une cellule (m).</summary>
        public const float CellSize = 16f;
        /// <summary>Côté d'un emplacement dans la cellule (m) : 4 × 4 par cellule.</summary>
        public const float SubSize = 4f;
        /// <summary>Densité au cœur d'une forêt fermée (arbres/m² ≈ 500 par hectare).</summary>
        public const float MaxDensity = 0.06f;
        /// <summary>Limite des arbres (m) : au-delà, arbres isolés seulement.</summary>
        public const float TreeLine = 2200f;
        /// <summary>Hauteur de référence d'un épicéa (m), avant échelle s × sy.</summary>
        public const float BaseHeight = 17f;
        /// <summary>Borne sûre du rayon de couronne de tout arbre (m) : fixe la portée des requêtes.</summary>
        public const float MaxCrownRadius = 7.25f;
        /// <summary>Graine du monde (même valeur que la région : « seed 4242 »).</summary>
        public const uint Seed = 4242u;

        readonly RegionData _region;
        readonly Func<TreeInstance, bool> _accept;
        readonly Dictionary<long, TreeInstance[]> _cache = new Dictionary<long, TreeInstance[]>();
        /// Cache direct (accès sans table de hachage) : les requêtes d'une même zone retrouvent leur cellule.
        struct Slot { public int Ci, Cj; public TreeInstance[] Trees; }
        const int SlotCount = 4096;
        readonly Slot[] _slots = new Slot[SlotCount];
        static readonly TreeInstance[] NoTrees = Array.Empty<TreeInstance>();

        /// <summary>Nombre maximal de cellules gardées en cache (au-delà : cache vidé, sans effet sur le monde).</summary>
        public int CacheLimit = 50000;

        public ForestField(RegionData region, Func<TreeInstance, bool> accept = null)
        {
            _region = region;
            _accept = accept;
        }

        public RegionData Region => _region;
        public int CachedCells => _cache.Count;

        /// <summary>Indice de cellule d'une coordonnée (x ou z, m).</summary>
        public static int CellIndex(float v) => (int)MathF.Floor(v / CellSize);

        /// <summary>Arbres d'une cellule (cache). Le tableau est partagé : ne pas le modifier.</summary>
        public TreeInstance[] Cell(int ci, int cj)
        {
            // Concordance v34 : verrou — le champ est partagé entre pilotes/tests qui tournent en parallèle
            // (Dictionary et emplacements non sûrs en accès concurrent). Coût négligeable sur un seul fil.
            lock (_cache) return CellUnsafe(ci, cj);
        }

        TreeInstance[] CellUnsafe(int ci, int cj)
        {
            int h = (ci * 73856093 ^ cj * 19349663) & (SlotCount - 1);
            ref var slot = ref _slots[h];
            if (slot.Trees != null && slot.Ci == ci && slot.Cj == cj) return slot.Trees;
            long key = ((long)ci << 32) ^ (uint)cj;
            if (!_cache.TryGetValue(key, out var trees))
            {
                trees = Generate(ci, cj);
                if (_cache.Count >= CacheLimit) _cache.Clear();
                _cache[key] = trees;
            }
            slot = new Slot { Ci = ci, Cj = cj, Trees = trees };
            return trees;
        }

        public void ClearCache()
        {
            lock (_cache)
            {
                _cache.Clear();
                Array.Clear(_slots, 0, _slots.Length);
            }
        }

        /// <summary>Calcule les arbres d'une cellule, sans cache (pure : même résultat à chaque appel).</summary>
        public TreeInstance[] Generate(int ci, int cj)
        {
            var hf = _region.Hf;
            float x0 = ci * CellSize, z0 = cj * CellSize;
            var scratch = new List<TreeInstance>(16);   // locale : Generate est appelable en parallèle
            var rnd = new Rand(Hash(ci, cj, Seed));
            for (int k = 0; k < 16; k++)
            {
                // Huit tirages par emplacement, toujours dans cet ordre (même si l'arbre est refusé).
                float jx = rnd.Next(), jz = rnd.Next(), keep = rnd.Next(), sRoll = rnd.Next(), syRoll = rnd.Next();
                float yawRoll = rnd.Next(), tintRoll = rnd.Next(), speciesRoll = rnd.Next();
                float x = x0 + (k % 4 + 0.12f + 0.76f * jx) * SubSize;
                float z = z0 + (k / 4 + 0.12f + 0.76f * jz) * SubSize;
                if (!hf.Contains(x, z, 2f)) continue;
                float h = hf.HeightAt(x, z);
                float p = Density(_region, x, z, h) * SubSize * SubSize;
                if (keep >= p) continue;
                float s = 0.75f + 0.55f * sRoll;
                float sy = 0.9f + 0.3f * syRoll;
                var tree = MakeTree(new Vector3(x, h, z), yawRoll * 2f * MathF.PI, s, sy, (tintRoll - 0.5f) * 0.12f,
                    Species(h, speciesRoll));
                if (_accept != null && !_accept(tree)) continue;
                scratch.Add(tree);
            }
            return scratch.Count == 0 ? NoTrees : scratch.ToArray();
        }

        /// <summary>Recopie dans `into` les arbres dont la position est dans le rectangle [x0, x1] × [z0, z1].</summary>
        public void CollectIn(float x0, float z0, float x1, float z1, List<TreeInstance> into)
        {
            for (int cj = CellIndex(z0); cj <= CellIndex(z1); cj++)
                for (int ci = CellIndex(x0); ci <= CellIndex(x1); ci++)
                    foreach (var t in Cell(ci, cj))
                        if (t.Pos.X >= x0 && t.Pos.X <= x1 && t.Pos.Z >= z0 && t.Pos.Z <= z1) into.Add(t);
        }

        /// <summary>Nombre d'arbres dont la position est dans le rectangle.</summary>
        public int CountIn(float x0, float z0, float x1, float z1)
        {
            int n = 0;
            for (int cj = CellIndex(z0); cj <= CellIndex(z1); cj++)
                for (int ci = CellIndex(x0); ci <= CellIndex(x1); ci++)
                    foreach (var t in Cell(ci, cj))
                        if (t.Pos.X >= x0 && t.Pos.X <= x1 && t.Pos.Z >= z0 && t.Pos.Z <= z1) n++;
            return n;
        }

        // =============================================================== densité

        /// <summary>Densité d'arbres (arbres/m²) au point (x, z) : couvert forestier × altitude ×
        /// pente × clairières × bruit fin. Fonction pure, sans cache.</summary>
        public static float Density(RegionData r, float x, float z, float h)
        {
            float cover = SimMath.Smoothstep(0.2f, 0.7f, r.ForestDensity(x, z));
            if (cover <= 0f) return 0f;
            float alt = AltitudeFactor(r, h);
            if (alt <= 0f) return 0f;
            float slope = 1f - SimMath.Smoothstep(0.6f, 0.9f, r.Hf.Gradient(x, z).Length());
            float clear = SimMath.Smoothstep(0.30f, 0.46f, 0.7f * Noise2(x / 110f, z / 110f) + 0.3f * Noise2(x / 37f + 91f, z / 37f + 17f));
            float fine = 0.75f + 0.5f * Noise2(x / 9f + 3f, z / 9f + 5f);
            return MaxDensity * cover * alt * slope * clear * fine;
        }

        /// <summary>Facteur d'altitude : rien au bord du lac, pleine forêt entre ~600 m et 1 900 m,
        /// fin vers la limite des arbres (2 200 m), puis quelques arbres isolés.</summary>
        public static float AltitudeFactor(RegionData r, float h)
        {
            float shore = SimMath.Smoothstep(r.LakeLevel + 25f, r.LakeLevel + 90f, h);
            float upper = 1f - SimMath.Smoothstep(1900f, TreeLine, h);
            float isolated = 0.03f * (1f - SimMath.Smoothstep(TreeLine, TreeLine + 200f, h));
            return shore * MathF.Max(upper, isolated);
        }

        /// <summary>Espèce selon l'étage de végétation des Alpes du Nord (poids continus, tirage `roll` ∈ [0, 1)).</summary>
        public static TreeSpecies Species(float h, float roll)
        {
            float wB = 1f - SimMath.Smoothstep(850f, 1250f, h);                                       // feuillus (hêtres, érables)
            float wS = 0.12f + 0.9f * SimMath.Smoothstep(800f, 1100f, h) * (1f - SimMath.Smoothstep(1600f, 1900f, h)); // épicéas, sapins
            float wL = 0.9f * SimMath.Smoothstep(1450f, 1750f, h);                                    // mélèzes
            float wP = 0.9f * SimMath.Smoothstep(1700f, 2000f, h);                                    // pins cembro
            float u = roll * (wB + wS + wL + wP);
            if ((u -= wB) < 0f) return TreeSpecies.Broadleaf;
            if ((u -= wS) < 0f) return TreeSpecies.Spruce;
            if ((u -= wL) < 0f) return TreeSpecies.Larch;
            return TreeSpecies.Pine;
        }

        /// <summary>Dimensions d'un arbre : l'épicéa sert d'étalon (H = 17 m × s × sy, couronne
        /// R = 0,24 H, base de couronne à 0,15 H, tronc Ø 0,6 m × s) ; chaque espèce a ses proportions.
        /// Près de la limite des arbres, le sommet s'écrase (nanisme).</summary>
        public static TreeInstance MakeTree(Vector3 pos, float yaw, float s, float sy, float tint, TreeSpecies sp)
        {
            float H = BaseHeight * s * sy;
            float dwarf = 1f - 0.4f * SimMath.Smoothstep(TreeLine - 300f, TreeLine + 60f, pos.Y);
            float cb, R, trunkRatio, rRatio;
            switch (sp)
            {
                case TreeSpecies.Larch: H *= 1.1f; cb = 0.2f; R = 0.19f; trunkRatio = 0.024f; rRatio = 1f; break;
                case TreeSpecies.Pine: H *= 0.85f; cb = 0.45f; R = 0.2f; trunkRatio = 0.026f; rRatio = 1f; break;
                case TreeSpecies.Broadleaf: H *= 0.9f; cb = 0.3f; R = 0.3f; trunkRatio = 0.034f; rRatio = 0.3f / 0.32f; break;
                default: cb = 2f / 13.5f; R = 3.2f / 13.5f; trunkRatio = 0.022f; rRatio = 1f; break;
            }
            H *= dwarf;
            // Tronc : rayon à la base tel qu'il est affiché (ForestStreamer : prototype × échelle de la couronne),
            // pour que le randonneur et la caméra ne traversent pas le tronc dessiné (voir TrunkTop).
            float trunk = trunkRatio * H * rRatio;
            return new TreeInstance
            {
                Pos = pos, Yaw = yaw, Species = sp, Height = H, TrunkRadius = trunk,
                CrownBase = cb * H, CrownRadius = R * H, Tint = tint,
            };
        }

        /// <summary>Hauteur (m, au-dessus du pied) où s'arrête le tronc affiché : conifère, sous la couronne
        /// (cb + 0,06 H) ; feuillu, 0,6 H (comme les prototypes de VegetationPrefabs).</summary>
        public static float TrunkTop(TreeSpecies sp, float cb, float H) => sp == TreeSpecies.Broadleaf ? 0.6f * H : cb + 0.06f * H;

        /// <summary>Sommets (ρ, y) du profil convexe de la couronne (sens trigonométrique, ρ ≥ 0) ;
        /// cône (épicéa, mélèze), couronne haute et arrondie (pin), couronne à facettes (feuillu).
        /// Écrit dans `buf` (≥ 8 places) et renvoie le nombre de sommets.</summary>
        public static int CrownVerts(TreeSpecies sp, float cb, float H, float R, Vector2[] buf)
        {
            float c = H - cb;
            switch (sp)
            {
                case TreeSpecies.Pine:
                    buf[0] = new Vector2(0, cb); buf[1] = new Vector2(0.55f * R, cb); buf[2] = new Vector2(R, cb + 0.35f * c);
                    buf[3] = new Vector2(0.8f * R, cb + 0.75f * c); buf[4] = new Vector2(0, H);
                    return 5;
                case TreeSpecies.Broadleaf:
                    buf[0] = new Vector2(0, cb); buf[1] = new Vector2(0.6f * R, cb); buf[2] = new Vector2(R, cb + 0.3f * c);
                    buf[3] = new Vector2(R, cb + 0.62f * c); buf[4] = new Vector2(0.55f * R, cb + 0.95f * c); buf[5] = new Vector2(0, H);
                    return 6;
                default:
                    buf[0] = new Vector2(0, cb); buf[1] = new Vector2(R, cb); buf[2] = new Vector2(0, H);
                    return 3;
            }
        }

        public static Vector2[] CrownProfile(in TreeInstance t)
        {
            var buf = new Vector2[8];
            int n = CrownVerts(t.Species, t.CrownBase, t.Height, t.CrownRadius, buf);
            Array.Resize(ref buf, n);
            return buf;
        }

        // =============================================================== bruit et hash

        static uint Mix(uint h)
        {
            unchecked
            {
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
                return h;
            }
        }

        static uint Hash(int i, int j, uint salt)
        {
            unchecked { return Mix((uint)i * 0x8da6b343u ^ (uint)j * 0xd8163841u ^ salt); }
        }

        /// <summary>Bruit de valeurs (lissé, ∈ [0, 1)) au point (x, z) de la grille unité.</summary>
        static float Noise2(float x, float z)
        {
            int i = (int)MathF.Floor(x), j = (int)MathF.Floor(z);
            float fx = x - i, fz = z - j;
            float u = fx * fx * (3f - 2f * fx), v = fz * fz * (3f - 2f * fz);
            float a = Lattice(i, j), b = Lattice(i + 1, j), c = Lattice(i, j + 1), d = Lattice(i + 1, j + 1);
            return SimMath.Lerp(SimMath.Lerp(a, b, u), SimMath.Lerp(c, d, u), v);
        }

        static float Lattice(int i, int j) => (Hash(i, j, Seed ^ 0x51ed27u) >> 8) * (1f / 16777216f);

        /// <summary>Suite pseudo-aléatoire d'une cellule (même graine → même suite).</summary>
        struct Rand
        {
            uint _s;
            public Rand(uint seed) { _s = seed; }
            public float Next()
            {
                unchecked { _s = Mix(_s + 0x9E3779B9u); }
                return (_s >> 8) * (1f / 16777216f);
            }
        }
    }
}
