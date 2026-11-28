using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

// Voile maillée à partir de la géométrie de la simulation (WingShape) :
//   - profil épais (extrados / intrados, type NACA cambré ~15 %), arc et corde de la sim ;
//   - une colonne de sommets par nervure + 3 intermédiaires : les caissons « gonflent »
//     entre les nervures (on voit les nervures et les coutures) ;
//   - ouvertures de caissons au bord d'attaque (intrados creusé, matériau sombre) ;
//   - bord de fuite festonné ; dégradé de couleurs paramétrable (texture procédurale) ;
//   - déformable à chaque image : freins (bord de fuite abaissé, répartition en envergure),
//     fermetures (l'avant du profil se replie sous la voile), oreilles (bouts repliés),
//     et voile étalée au sol (préparation du décollage) ;
//   - VOILE SOUPLE (SoftCanopy) : la forme ci-dessus est la CIBLE d'un tissu en masses-ressorts ;
//     le maillage et les points d'attache des suspentes suivent son déplacement (interpolation bilinéaire).
//     Le calcul des sommets et l'application du tissu sont faits en Burst (WingJobs.cs).
// Repère du maillage : repère voile Unity (voir GliderSimAdapter), ou repère pilote
// quand la voile est étalée au sol.
namespace ChMickair.Game.Glider
{
    [Serializable]
    public struct WingDesign
    {
        public Color LeadingEdge, Middle, TrailingEdge, Tips, Swoosh;
        public float UndersideDarken;   // intrados plus sombre (0 = identique à l'extrados)
        /// <summary>Motif (valeur de WingPattern de la simulation) : 0 dessin classique (flèche blanche), 1 chevrons,
        /// 2 bandes, 3 damier en bout d'aile, 4 dégradé vers les bouts, 5 diagonales. Les motifs gardent le fond.</summary>
        public int Pattern;
        /// <summary>Couleur du motif (sans effet pour le dessin classique).</summary>
        public Color Accent;
        /// <summary>Répétitions du motif sur la voile.</summary>
        public int Rep;

        /// <summary>Clé de cache du dessin (v20) : deux voiles de même modèle et coloris ont la même clé, donc la même
        /// texture de tissu et le même matériau (GliderMaterials.FabricTexture, Canopy).</summary>
        public string Key =>
            ColorUtility.ToHtmlStringRGBA(LeadingEdge) + ColorUtility.ToHtmlStringRGBA(Middle) + ColorUtility.ToHtmlStringRGBA(TrailingEdge)
            + ColorUtility.ToHtmlStringRGBA(Tips) + ColorUtility.ToHtmlStringRGBA(Swoosh) + ColorUtility.ToHtmlStringRGBA(Accent)
            + "_" + Pattern + "_" + Rep + "_" + Mathf.RoundToInt(UndersideDarken * 1000f);

        public static WingDesign Default => new WingDesign
        {
            LeadingEdge = new Color(1.00f, 0.50f, 0.06f),
            Middle = new Color(0.90f, 0.14f, 0.10f),
            TrailingEdge = new Color(0.10f, 0.14f, 0.36f),
            Tips = new Color(0.07f, 0.11f, 0.30f),
            Swoosh = new Color(0.96f, 0.96f, 0.94f),
            UndersideDarken = 0.10f,
            Pattern = 0,
            Accent = Color.white,
            Rep = 1,
        };
    }

    public enum LineRow { A = 0, B = 1, C = 2, Brake = 3 }

    public struct WingAttach
    {
        public LineRow Row;
        public int Side;        // −1 gauche, +1 droite
        public int Rib;
        public float X;         // position sur la corde (0 = bord d'attaque)
        public Vector3 Local;   // position courante (repère du maillage)
        /// <summary>Tension relâchée au point d'attache, 0 tendu … 1 couché (voile souple : déplacement du tissu).</summary>
        public float Slack;
    }

    /// <summary>État de déformation demandé à la voile pour une image.</summary>
    public struct WingDeform
    {
        public float BrakeLeft, BrakeRight;
        public float BigEars;          // 0..1 (uniforme, sans simulation : captures)
        /// <summary>Oreilles par panneau de la simulation (0..1, part repliée) : prime sur BigEars quand il est fourni.</summary>
        public float[] EarsFold;
        public bool LaidOut;           // étalée au sol (ou en cours de rangement / étalage)
        public float GroundY;          // hauteur du sol (repère pilote) si étalée : plan de pose ; le relief est porté par le tissu
        public float LaidDistance;     // distance pilote → bord d'attaque si étalée
        // v25 : voile posée et remise (vue seulement) : hauteur au centre de la voile en tente (m), 0 = à plat au sol.
        public float TentM;
        // Avancement du rangement (sim : FoldProgress) : 0 = étalée en croissant au sol,
        // 1 = rangée (accordéon, paquet, puis sac). Ne sert que si LaidOut.
        public float Stow;
        // Voile souple : temps écoulé (s) depuis l'image précédente (0 = pas d'avance du tissu).
        public float Dt;
        // Voile souple : relief monde (x, z) → hauteur du sol, et poussée monde d'un obstacle (point, rayon).
        public Func<float, float, float> GroundWorld;
        public Func<Vector3, float, Vector3> ObstaclePush;
        // Suspentes (repère de la voile) : maillon par attache et longueur au repos (0 : pas de contrainte). Voir SoftCanopy.SetLinks.
        public Vector3[] AttachAnchor;
        public float[] AttachRest;
    }

    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class WingMeshBuilder : MonoBehaviour
    {
        public WingDesign Design = WingDesign.Default;
        [Range(2, 6)] public int SubPerCell = 4;
        [Range(12, 40)] public int ChordPoints = 26;
        /// <summary>Lumière transmise à travers le tissu (émission ∝ couleur), surtout visible de dessous.</summary>
        [Range(0f, 1f)] public float Translucency = 0.5f;

        // Profil : épaisseur relative, cambrure, position de cambrure maxi.
        static float T = 0.14f;
        const float M = 0.035f, P = 0.26f;
        const float OpenX = 0.075f;    // profondeur des ouvertures à l'intrados (fraction de corde)
        const float BrakeHinge = 0.55f;
        const float FoldHinge = 0.55f;
        const float SlackFull = 0.15f; // déplacement (m) du tissu à partir duquel un point d'attache est couché

        WingShape _shape;
        Mesh _mesh;
        int _cols, _rows, _total, _capStart;
        float[] _x;          // abscisses du profil (0..1)
        float[] _eta, _s;    // par colonne : envergure, position dans le caisson (0 = nervure)
        float _cellW, _ytMax, _yLowerRef, _foldHy, _earsHinge = 0.68f;
        readonly List<WingAttach> _attach = new List<WingAttach>();

        // Tables constantes (colonnes, lignes de corde + 4 lignes d'attache) et par image.
        NativeArray<PointItem> _items;
        NativeArray<float> _colEta, _colChord, _colSinA, _colCosA, _colBrake, _colFold, _colEars;
        NativeArray<float> _rowX, _rowYc, _rowYt, _rowThick, _rowSm86, _rowBrake2, _rowFoldSm, _rowOpenW;
        NativeArray<int> _rowFoldOn;
        NativeArray<float3> _base, _fin, _offs;   // cibles · sommets déplacés · déplacement par point du tissu
        NativeArray<int> _mapIdx, _nodeIdx;       // 4 points du tissu par sommet / point d'attache ; sommet de chaque nœud
        NativeArray<float3> _tgt;                 // cibles des nœuds du tissu
        NativeArray<float> _mapW, _mag;
        bool _built;

        // Voile souple
        SoftCanopy _soft;
        int[] _nodeVert, _chainRow;
        float[] _chainX, _ribInf;
        Vector3[] _tgtM;
        Vector2[] _crumple;     // par sommet : fermeture de la colonne (0 gonflé … 1 fermé) → canal UV2 du shader
        bool _crumpleZero = true;   // canal UV2 nul sur le maillage (voile gonflée : pas de réécriture)

        public IReadOnlyList<WingAttach> Attachments => _attach;
        public WingShape Shape => _shape;
        /// <summary>Tissu de la voile souple (nul avant Build).</summary>
        public SoftCanopy Soft => _soft;

        static float Yt(float x)
        {
            x = Mathf.Clamp01(x);
            return 5f * T * (0.2969f * Mathf.Sqrt(x) - 0.1260f * x - 0.3516f * x * x + 0.2843f * x * x * x - 0.1036f * x * x * x * x);
        }

        static float Yc(float x)
        {
            return x < P ? M / (P * P) * (2f * P * x - x * x) : M / ((1 - P) * (1 - P)) * ((1 - 2 * P) + 2 * P * x - x * x);
        }

        public void Build(WingShape shape)
        {
            if (_built) Dispose();
            _shape = shape;
            T = Mathf.Clamp(shape.Thickness, 0.08f, 0.22f);
            _earsHinge = Mathf.Clamp(1f - shape.BigEarsSpan, 0.4f, 0.9f);
            int n = shape.Cells;
            _cols = n * SubPerCell + 1;
            _rows = ChordPoints;
            _x = new float[_rows];
            for (int k = 0; k < _rows; k++) _x[k] = 0.5f * (1f - Mathf.Cos(Mathf.PI * k / (_rows - 1)));
            _eta = new float[_cols];
            _s = new float[_cols];
            for (int j = 0; j < _cols; j++)
            {
                _eta[j] = -1f + 2f * j / (_cols - 1);
                _s[j] = (j % SubPerCell) / (float)SubPerCell;
            }
            _cellW = shape.FlatSpan / Mathf.Max(1, n);
            _ytMax = Yt(0.3f);
            _yLowerRef = Yc(0.3f) - Yt(0.3f);
            _foldHy = Yc(FoldHinge) - Yt(FoldHinge);

            // Colonnes : corde, angle de l'arc (constants) ; creux des caissons par colonne.
            _colEta = new NativeArray<float>(_cols, Allocator.Persistent);
            _colChord = new NativeArray<float>(_cols, Allocator.Persistent);
            _colSinA = new NativeArray<float>(_cols, Allocator.Persistent);
            _colCosA = new NativeArray<float>(_cols, Allocator.Persistent);
            _colBrake = new NativeArray<float>(_cols, Allocator.Persistent);
            _colFold = new NativeArray<float>(_cols, Allocator.Persistent);
            _colEars = new NativeArray<float>(_cols, Allocator.Persistent);
            for (int j = 0; j < _cols; j++)
            {
                float eta = _eta[j];
                _colEta[j] = eta;
                _colChord[j] = shape.ChordAt(eta);
                float a = eta * shape.ArcHalfAngle;
                _colSinA[j] = Mathf.Sin(a);
                _colCosA[j] = Mathf.Cos(a);
            }

            // Lignes : rangs de corde, puis les 4 abscisses des points d'attache (A, B, C, freins).
            int rowsAll = _rows + 4;
            var rx = new float[rowsAll];
            for (int k = 0; k < _rows; k++) rx[k] = _x[k];
            rx[_rows] = shape.LineAChord; rx[_rows + 1] = shape.LineBChord; rx[_rows + 2] = shape.LineCChord; rx[_rows + 3] = 0.995f;
            _rowX = Table(rx);
            var yc = new float[rowsAll]; var yt = new float[rowsAll]; var th = new float[rowsAll]; var sm = new float[rowsAll];
            var b2 = new float[rowsAll]; var fs = new float[rowsAll]; var ow = new float[rowsAll]; var fo = new int[rowsAll];
            for (int r = 0; r < rowsAll; r++)
            {
                float x = rx[r];
                yc[r] = Yc(x);
                yt[r] = Yt(x);
                th[r] = Mathf.Sqrt(Mathf.Clamp01(Yt(x) / _ytMax));
                sm[r] = Smooth(0.86f, 1f, x);
                float q = x > BrakeHinge ? (x - BrakeHinge) / (1f - BrakeHinge) : 0f;
                b2[r] = q * q;
                fo[r] = x < FoldHinge + 0.08f ? 1 : 0;
                fs[r] = fo[r] != 0 ? Smooth(FoldHinge + 0.08f, FoldHinge - 0.12f, x) : 0f;
                ow[r] = x < OpenX ? Mathf.Sqrt(1f - x / OpenX) : -1f;
            }
            _rowYc = Table(yc); _rowYt = Table(yt); _rowThick = Table(th); _rowSm86 = Table(sm);
            _rowBrake2 = Table(b2); _rowFoldSm = Table(fs); _rowOpenW = Table(ow);
            _rowFoldOn = new NativeArray<int>(rowsAll, Allocator.Persistent);
            for (int r = 0; r < rowsAll; r++) _rowFoldOn[r] = fo[r];

            int grid = _cols * _rows;
            _capStart = 2 * grid;
            _total = 2 * grid + 4 * _rows;
            _crumple = new Vector2[_total];
            var uv = new Vector2[_total];
            for (int j = 0; j < _cols; j++)
            for (int k = 0; k < _rows; k++)
            {
                float u = (_eta[j] + 1f) * 0.5f;
                uv[j * _rows + k] = new Vector2(u, _x[k] * 0.5f);
                uv[grid + j * _rows + k] = new Vector2(u, 0.5f + _x[k] * 0.5f);
            }
            for (int t = 0; t < 2; t++)
            for (int k = 0; k < _rows; k++)
            {
                float u = t == 0 ? 0.001f : 0.999f;
                uv[_capStart + t * 2 * _rows + k] = new Vector2(u, _x[k] * 0.5f);
                uv[_capStart + t * 2 * _rows + _rows + k] = new Vector2(u, 0.5f + _x[k] * 0.5f);
            }

            // Triangles : sous-maillage 0 = tissu, 1 = intérieur des caissons (ouvertures)
            var fabric = new List<int>();
            var inside = new List<int>();
            for (int j = 0; j < _cols - 1; j++)
            for (int k = 0; k < _rows - 1; k++)
            {
                // extrados : vu du dessus
                int a = j * _rows + k, b = a + 1, d = a + _rows, e = d + 1;
                Add(fabric, a, d, e, b);
                // intrados : vu du dessous ; ouvertures = cellules creusées près du bord d'attaque
                int la = grid + a, lb = grid + b, ld = grid + d, le = grid + e;
                bool open = _x[k] < OpenX - 1e-4f && (_s[j] > 0f || _s[j + 1] > 0f);
                Add(open ? inside : fabric, la, lb, le, ld);
            }
            for (int t = 0; t < 2; t++)
            {
                int up = _capStart + t * 2 * _rows, lo = up + _rows;
                for (int k = 0; k < _rows - 1; k++)
                {
                    if (t == 1) Add(fabric, up + k, lo + k, lo + k + 1, up + k + 1);
                    else Add(fabric, up + k, up + k + 1, lo + k + 1, lo + k);
                }
            }

            BuildAttachments(n);
            BuildItems(n, grid);
            BuildSoft(n);

            if (_mesh != null) Kill(_mesh);   // v20 : un maillage précédent ne reste pas en mémoire
            _mesh = new Mesh { name = "Wing", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _built = true;
            UpdateShape(default);
            _mesh.uv = uv;
            FillCrumple();
            _mesh.SetUVs(1, _crumple);
            _crumpleZero = true;
            _mesh.subMeshCount = 2;
            _mesh.SetTriangles(fabric, 0);
            _mesh.SetTriangles(inside, 1);
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = _mesh;

            // v20 : texture et matériau du tissu sont PARTAGÉS par design (modèle + coloris) : une voile de plus du même
            // coloris ne recrée rien. Avant, chaque construction créait une texture et un matériau jamais libérés.
            string designKey = Design.Key + "_c" + n + "_t" + Mathf.RoundToInt(Translucency * 100f);
            var tex = GliderMaterials.FabricTexture("WingDesign_" + designKey, () => DesignTexture(Design, n));
            var mr = GetComponent<MeshRenderer>();
            mr.sharedMaterials = new[]
            {
                GliderMaterials.Canopy("WingFabric_" + designKey, tex, 0.42f, Translucency, 0.005f),
                GliderMaterials.Lit("WingInside", new Color(0.05f, 0.03f, 0.03f), 0.1f, 0f, 0, 1f, 1f, true),
            };
        }

        static NativeArray<float> Table(float[] v)
        {
            var a = new NativeArray<float>(v.Length, Allocator.Persistent);
            for (int i = 0; i < v.Length; i++) a[i] = v[i];
            return a;
        }

        static void Add(List<int> t, int a, int b, int c, int d)
        {
            t.Add(a); t.Add(b); t.Add(c);
            t.Add(a); t.Add(c); t.Add(d);
        }

        void BuildAttachments(int n)
        {
            _attach.Clear();
            float[] rowX = { _shape.LineAChord, _shape.LineBChord, _shape.LineCChord };
            // Une attache par nervure (A, B, C) : du centre vers le bout de chaque demi-voile.
            int first = n % 2 == 0 ? n / 2 + 1 : (n + 1) / 2;
            foreach (int side in new[] { -1, 1 })
            {
                for (int row = 0; row < 3; row++)
                {
                    for (int r = first; r <= n; r += 1)
                    {
                        if (r == n && row == 0) continue;   // pas d'A sur la nervure de bout
                        int rib = side > 0 ? r : n - r;
                        _attach.Add(new WingAttach { Row = (LineRow)row, Side = side, Rib = rib, X = rowX[row] });
                    }
                }
                // Freins : bord de fuite, nervures espacées de 3 cellules sur l'extérieur.
                for (int r = first + 2; r <= n; r += 3)
                {
                    int rib = side > 0 ? r : n - r;
                    _attach.Add(new WingAttach { Row = LineRow.Brake, Side = side, Rib = rib, X = 0.995f });
                }
            }
        }

        /// <summary>Items de calcul : sommets (extrados, intrados, caps) puis points d'attache. Index = index du sommet.</summary>
        void BuildItems(int n, int grid)
        {
            int nA = _attach.Count;
            var items = new PointItem[_total + nA];
            for (int j = 0; j < _cols; j++)
            for (int k = 0; k < _rows; k++)
            {
                items[j * _rows + k] = Item(j, k, true);
                items[grid + j * _rows + k] = Item(j, k, false);
            }
            for (int t = 0; t < 2; t++)
            {
                int j = t == 0 ? 0 : _cols - 1;
                for (int k = 0; k < _rows; k++)
                {
                    items[_capStart + t * 2 * _rows + k] = Item(j, k, true);
                    items[_capStart + t * 2 * _rows + _rows + k] = Item(j, k, false);
                }
            }
            for (int i = 0; i < nA; i++)
            {
                var a = _attach[i];
                items[_total + i] = new PointItem { J = a.Rib * SubPerCell, Row = _rows + (int)a.Row, Upper = 0, SPos = 0, Bump = 0f, BumpPow = 0f };
            }
            _items = new NativeArray<PointItem>(items, Allocator.Persistent);
        }

        PointItem Item(int j, int k, bool upper)
        {
            float bump = Mathf.Sin(Mathf.PI * _s[j]);
            return new PointItem
            {
                J = j, Row = k, Upper = upper ? 1 : 0, SPos = _s[j] > 0f ? 1 : 0,
                Bump = bump, BumpPow = Mathf.Pow(bump, 0.6f),
            };
        }

        /// <summary>Tissu souple : nœuds (nervure × 10), nœuds ↔ sommets, points d'attache ↔ nœuds.</summary>
        void BuildSoft(int n)
        {
            int ribs = n + 1;
            // Rangs de la chaîne de corde : le plus proche des abscisses 0,10 / 0,29 / 0,53 / 0,77 ; bord d'attaque et de fuite.
            _chainRow = new int[SoftCanopy.ChainPoints];
            _chainX = new float[SoftCanopy.ChainPoints];
            float[] want = { 0f, 0.10f, 0.29f, 0.53f, 0.77f, 1f };
            for (int c = 0; c < SoftCanopy.ChainPoints; c++)
            {
                int best = 0;
                for (int k = 1; k < _rows; k++)
                    if (Mathf.Abs(_x[k] - want[c]) < Mathf.Abs(_x[best] - want[c])) best = k;
                _chainRow[c] = best;
                _chainX[c] = _x[best];
            }
            _chainRow[0] = 0; _chainX[0] = _x[0];
            _chainRow[SoftCanopy.ChainPoints - 1] = _rows - 1; _chainX[SoftCanopy.ChainPoints - 1] = _x[_rows - 1];
            _soft = new SoftCanopy(ribs, _chainX);
            _ribInf = new float[ribs];

            // Nœud du tissu → sommet de la cible (extrados / intrados ; bords partagés).
            _nodeVert = new int[_soft.Points];
            int grid = _cols * _rows;
            for (int r = 0; r < ribs; r++)
            for (int m = 0; m < SoftCanopy.PerRib; m++)
            {
                int j = r * SubPerCell;
                int chain, lower;
                if (m == 0) { chain = 0; lower = 0; }
                else if (m == SoftCanopy.PerRib - 1) { chain = SoftCanopy.ChainPoints - 1; lower = 0; }
                else if (m <= 4) { chain = m; lower = 0; }
                else { chain = m - 4; lower = 1; }
                _nodeVert[r * SoftCanopy.PerRib + m] = (lower == 1 ? grid : 0) + j * _rows + _chainRow[chain];
            }

            // Sommets et points d'attache → pondérations sur les nœuds du tissu.
            int nA = _attach.Count;
            var idx = new int[(_total + nA) * 4];
            var w = new float[(_total + nA) * 4];
            for (int j = 0; j < _cols; j++)
            for (int k = 0; k < _rows; k++)
            {
                float rib = j / (float)SubPerCell;
                SoftCanopy.WeightsAt(rib, _x[k], _chainX, false, ribs, idx, w, (j * _rows + k) * 4);
                SoftCanopy.WeightsAt(rib, _x[k], _chainX, true, ribs, idx, w, (grid + j * _rows + k) * 4);
            }
            for (int t = 0; t < 2; t++)
            {
                float rib = t == 0 ? 0f : n;
                for (int k = 0; k < _rows; k++)
                {
                    int up = _capStart + t * 2 * _rows + k, lo = up + _rows;
                    SoftCanopy.WeightsAt(rib, _x[k], _chainX, false, ribs, idx, w, up * 4);
                    SoftCanopy.WeightsAt(rib, _x[k], _chainX, true, ribs, idx, w, lo * 4);
                }
            }
            for (int i = 0; i < nA; i++)
            {
                var a = _attach[i];
                SoftCanopy.WeightsAt(a.Rib, a.X, _chainX, true, ribs, idx, w, (_total + i) * 4);
            }
            // Poids des attaches sur le tissu (contrainte des suspentes, SoftCanopy) : entrées _total … _total + nA.
            _attIdx = new int[nA * 4];
            _attW = new float[nA * 4];
            Array.Copy(idx, _total * 4, _attIdx, 0, nA * 4);
            Array.Copy(w, _total * 4, _attW, 0, nA * 4);
            _soft.SetLinkWeights(_attIdx, _attW);
            _mapIdx = new NativeArray<int>(idx, Allocator.Persistent);
            _mapW = Table(w);
            _base = new NativeArray<float3>(_total + nA, Allocator.Persistent);
            _fin = new NativeArray<float3>(_total + nA, Allocator.Persistent);
            _offs = new NativeArray<float3>(_soft.Points, Allocator.Persistent);
            _tgt = new NativeArray<float3>(_soft.Points, Allocator.Persistent);
            _tgtM = new Vector3[_soft.Points];
            _nodeIdx = new NativeArray<int>(_nodeVert, Allocator.Persistent);
            _mag = new NativeArray<float>(nA, Allocator.Persistent);
        }

        /// <summary>Déplace la voile. Cibles calculées (Burst) ; le tissu avance d'un pas (WingDeform.Dt) ; chaque sommet
        /// et chaque point d'attache reçoit le déplacement interpolé de ses quatre points voisins (Burst).</summary>
        void ApplySoft(in WingDeform d)
        {
            int ribs = _soft.Ribs;
            // Rigidité du tissu : les rabats (oreilles) restent tendus, sinon le tissu mou tombe sous la gravité.
            for (int r = 0; r < ribs; r++)
            {
                int jc = r * SubPerCell;
                _ribInf[r] = Mathf.Lerp(_shape.InflationAt(_eta[jc]), 1f, _colEars[jc]);
            }
            // Cibles des nœuds : copie par un job (sommets → nœuds), puis un seul transfert vers le tissu.
            new GatherJob { Src = _base, Map = _nodeIdx, Dst = _tgt }.Run();
            _tgt.Reinterpret<Vector3>().CopyTo(_tgtM);
            _soft.SetTargets(_tgtM);
            _soft.SetLinks(d.AttachAnchor, d.AttachRest);
            _soft.Step(d.Dt, transform.localToWorldMatrix, d.GroundWorld, d.ObstaclePush, _ribInf, d.LaidOut);
            _offs.Reinterpret<Vector3>().CopyFrom(_soft.Offsets);
            new DisplaceJob { Base = _base, Off = _offs, Idx = _mapIdx, W = _mapW, Total = _total, Out = _fin, Mag = _mag }.Run();
            var fin = _fin.Reinterpret<Vector3>();
            var mag = _mag;
            float gap = 0f;
            for (int i = 0; i < _attach.Count; i++)
            {
                var a = _attach[i];
                // L'attache part du POINT RÉEL du tissu affiché : interpolation des sommets des nœuds voisins (même poids que
                // la contrainte). Le calcul rigide de l'attache (fin[_total + i]) s'écartait du tissu de plusieurs centimètres.
                var tq = Vector3.zero;
                for (int k = 0; k < 4; k++) tq += _attW[4 * i + k] * fin[_nodeVert[_attIdx[4 * i + k]]];
                gap = Mathf.Max(gap, Vector3.Distance(tq, fin[_total + i]));
                a.Local = tq;
                a.Slack = Mathf.Clamp01(mag[i] / SlackFull);
                _attach[i] = a;
            }
            MaxAttachCorrection = gap;
            _tgtReady = true;
        }

        int[] _attIdx;
        float[] _attW;
        bool _tgtReady;
        /// <summary>Décalage (m) entre l'ancienne attache rigide et le tissu affiché, dernière image : c'est l'erreur que la
        /// définition de l'attache (point réel du tissu) supprime. Information pour le banc.</summary>
        public float MaxAttachCorrection { get; private set; }
        /// <summary>Écart (m) entre chaque attache dessinée et le tissu affiché à cet endroit (interpolation des sommets
        /// affichés), recalculé maintenant. Contrôle du banc : ≤ 1 cm.</summary>
        public float DrawnGap()
        {
            float gap = 0f;
            if (!_built || _fin.Length == 0) return gap;
            var fin = _fin.Reinterpret<Vector3>();
            for (int i = 0; i < _attach.Count; i++)
            {
                var tq = Vector3.zero;
                for (int k = 0; k < 4; k++) tq += _attW[4 * i + k] * fin[_nodeVert[_attIdx[4 * i + k]]];
                gap = Mathf.Max(gap, Vector3.Distance(tq, _attach[i].Local));
            }
            return gap;
        }
        /// <summary>Vrai dès qu'une image de tissu a été calculée (cibles des attaches disponibles).</summary>
        public bool RigidReady => _built && _tgtReady;
        /// <summary>Position au repos (cible du tissu, sans déplacement) de l'attache i, repère de la voile : même pondération
        /// que l'attache elle-même. Image précédente.</summary>
        public Vector3 AttachRigid(int i)
        {
            var t = Vector3.zero;
            for (int k = 0; k < 4; k++) t += _attW[4 * i + k] * _tgtM[_attIdx[4 * i + k]];
            return t;
        }

        // ------------------------------------------------------------------
        // Déformation
        // ------------------------------------------------------------------

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Répartition d'un frein en envergure (p = 0 centre, 1 bout).</summary>
        static float BrakeSpan(float p) => Smooth(0.08f, 0.62f, p) * (1f - 0.3f * Smooth(0.85f, 1f, p));

        public void UpdateShape(WingDeform d)
        {
            if (_shape == null || !_built) return;
            for (int j = 0; j < _cols; j++)
            {
                float eta = _eta[j];
                float p = Mathf.Abs(eta);
                // Course de main → braquage du bord de fuite (après la garde).
                float hand = (eta < 0f ? d.BrakeLeft : d.BrakeRight) * _shape.BrakeHandTravelCm;
                float te = Mathf.Clamp01((hand - _shape.BrakeFreePlayCm) / Mathf.Max(1f, 65f - _shape.BrakeFreePlayCm));
                _colBrake[j] = te * BrakeSpan(p);
                // Oreilles : seuls les bouts (au-delà de la charnière) se replient ; le repli suit les panneaux de la sim.
                float fromSim = _shape.EarsAt(eta, d.EarsFold);
                _colEars[j] = fromSim >= 0f
                    ? fromSim * Smooth(_earsHinge - 0.02f, _earsHinge + 0.02f, p)
                    : d.BigEars * Smooth(_earsHinge, _earsHinge + 0.08f, p);
                // Fermeture : la sim allège le gonflage des caissons repliés (traînée). Côté forme, le rabat reste tendu :
                // pas de bord d'attaque replié sous la voile, pas de tissu qui pend.
                _colFold[j] = d.LaidOut ? 0f : Mathf.Clamp01(1f - _shape.InflationAt(eta)) * (1f - _colEars[j]);
            }
            var c = new WingConsts
            {
                ArcRadius = _shape.ArcRadius, Thickness = _shape.Thickness, YLowerRef = _yLowerRef,
                ArcCenterX = _shape.ArcCenter.x, ArcCenterY = _shape.ArcCenter.y, ArcCenterZ = _shape.ArcCenter.z,
                CellW = _cellW, EarsHinge = _earsHinge, ArcHalfAngle = _shape.ArcHalfAngle,
                FoldHinge = FoldHinge, FoldHy = _foldHy, YMax = Yc(0.3f) + Yt(0.3f), FlatSpan = _shape.FlatSpan,
                GroundY = d.GroundY, LaidDistance = d.LaidDistance, Stow = d.Stow, LaidOut = d.LaidOut ? 1 : 0,
                TentM = d.TentM,
                Time = UnityEngine.Time.time,
            };
            new WingPointsJob
            {
                Items = _items, ColEta = _colEta, ColChord = _colChord, ColSinA = _colSinA, ColCosA = _colCosA,
                ColBrake = _colBrake, ColFold = _colFold, ColEars = _colEars,
                RowX = _rowX, RowYc = _rowYc, RowYt = _rowYt, RowThick = _rowThick, RowSm86 = _rowSm86,
                RowBrake2 = _rowBrake2, RowFoldSm = _rowFoldSm, RowOpenW = _rowOpenW, RowFoldOn = _rowFoldOn,
                C = c, Out = _base,
            }.Run();
            ApplySoft(d);
            // Sommets du maillage (caps compris) : cible + déplacement du tissu.
            _mesh.SetVertices(_fin.GetSubArray(0, _total).Reinterpret<Vector3>());
            // Voile gonflée : le canal reste nul, on ne le réécrit pas à chaque image (coût CPU).
            bool folded = false;
            for (int j = 0; j < _cols && !folded; j++) folded = _colFold[j] > 0f;
            if (folded || !_crumpleZero)
            {
                FillCrumple();
                _mesh.SetUVs(1, _crumple);
                _crumpleZero = !folded;
            }
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        /// <summary>Canal UV2 : fermeture de chaque colonne (le shader plisse et assombrit le tissu replié).</summary>
        void FillCrumple()
        {
            int grid = _cols * _rows;
            for (int j = 0; j < _cols; j++)
            {
                float cr = _colFold[j];
                for (int k = 0; k < _rows; k++)
                {
                    _crumple[j * _rows + k] = new Vector2(cr, 0f);
                    _crumple[grid + j * _rows + k] = new Vector2(cr, 0f);
                }
            }
        }

        void OnDestroy() => ReleaseMesh();

        /// <summary>Libère le maillage et les tableaux natifs de la voile (v20). Appelé à la destruction ; le banc éditeur
        /// l'appelle directement (OnDestroy n'est pas envoyé aux composants en édition).</summary>
        public void ReleaseMesh()
        {
            Dispose();
            Kill(_mesh);
            _mesh = null;
        }

        /// <summary>Détruit un objet Unity (en édition, DestroyImmediate : Destroy n'y est pas permis).</summary>
        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        void Dispose()
        {
            if (!_built) return;
            _built = false;
            DisposeArray(ref _items); DisposeArray(ref _colEta); DisposeArray(ref _colChord); DisposeArray(ref _colSinA);
            DisposeArray(ref _colCosA); DisposeArray(ref _colBrake); DisposeArray(ref _colFold); DisposeArray(ref _colEars);
            DisposeArray(ref _rowX); DisposeArray(ref _rowYc); DisposeArray(ref _rowYt); DisposeArray(ref _rowThick);
            DisposeArray(ref _rowSm86); DisposeArray(ref _rowBrake2); DisposeArray(ref _rowFoldSm); DisposeArray(ref _rowOpenW);
            DisposeArray(ref _rowFoldOn); DisposeArray(ref _base); DisposeArray(ref _fin); DisposeArray(ref _offs);
            DisposeArray(ref _mapIdx); DisposeArray(ref _mapW); DisposeArray(ref _mag);
            DisposeArray(ref _nodeIdx); DisposeArray(ref _tgt);
        }

        static void DisposeArray<T>(ref NativeArray<T> a) where T : struct
        {
            if (a.IsCreated) a.Dispose();
        }

        /// <summary>Texture du tissu (v20 : 1024 × 512, non lisible après Apply : elle ne sert qu'à l'affichage).</summary>
        public static Texture2D DesignTexture(WingDesign d, int cells)
        {
            const int w = 1024, h = 512;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "WingDesign", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            var px = new Color32[w * h];
            for (int py = 0; py < h; py++)
            {
                float v = (py + 0.5f) / h;
                bool lower = v >= 0.5f;
                float x = lower ? (v - 0.5f) * 2f : v * 2f;   // corde
                for (int pxi = 0; pxi < w; pxi++)
                {
                    float u = (pxi + 0.5f) / w;
                    float eta = u * 2f - 1f;
                    float ae = Mathf.Abs(eta);
                    // dégradé corde : bord d'attaque → milieu → bord de fuite
                    var col = Color.Lerp(d.LeadingEdge, d.Middle, Smooth(0.18f, 0.48f, x + 0.12f * ae));
                    col = Color.Lerp(col, d.TrailingEdge, Smooth(0.62f, 0.92f, x + 0.25f * ae));
                    // bouts d'aile (frontière en biais)
                    col = Color.Lerp(col, d.Tips, Smooth(0.74f, 0.80f, ae + 0.10f * (1f - x)));
                    if (d.Pattern == RainbowPattern)
                    {
                        // arc-en-ciel (v26, code secret) : bandes multicolores le long de la corde, teinte qui tourne
                        col = Color.Lerp(col, RainbowBand(x * Mathf.Max(1, d.Rep) + 0.25f * eta), 0.92f);
                    }
                    else if (d.Pattern == 0)
                    {
                        // bande blanche en flèche (dessin classique)
                        float sw = ae * 0.85f + x * 0.55f;
                        float band = Smooth(0.030f, 0.018f, Mathf.Abs(sw - 0.78f));
                        col = Color.Lerp(col, d.Swoosh, band);
                        float band2 = Smooth(0.012f, 0.006f, Mathf.Abs(sw - 0.84f));
                        col = Color.Lerp(col, d.Swoosh, band2 * 0.9f);
                    }
                    else
                    {
                        // motif propre au coloris (voir WingPattern)
                        col = Color.Lerp(col, d.Accent, Motif(d.Pattern, d.Rep, x, eta, ae));
                    }
                    if (lower) col *= 1f - d.UndersideDarken;
                    // coutures des nervures (bords des caissons)
                    float cu = u * cells;
                    float dc = Mathf.Abs(cu - Mathf.Round(cu)) / cells * w;   // distance en pixels
                    float seam = Smooth(0.8f, 0.2f, dc);   // largeur de couture gardée à l'échelle de la texture (v20)
                    col *= 1f - 0.40f * seam;
                    // coutures en corde (panneaux de tissu) et renfort du bord d'attaque
                    foreach (float sx in new[] { 0.06f, 0.30f, 0.62f })
                        col *= 1f - 0.12f * Smooth(0.0035f, 0.001f, Mathf.Abs(x - sx));
                    if (x < 0.015f) col *= 0.85f;
                    // grain de tissu très léger
                    float grain = ((pxi * 7 + py * 13) % 5) * 0.006f;
                    col = new Color(col.r + grain, col.g + grain, col.b + grain);
                    px[py * w + pxi] = (Color32)col;
                }
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        /// <summary>Part de la couleur du motif (0 = fond, 1 = motif) en un point de la voile. x : corde (0 bord d'attaque
        /// → 1 bord de fuite), eta : envergure (−1 … 1), ae : |eta|. Motifs : 1 chevrons en V vers le bord de fuite,
        /// 2 bandes de corde, 3 damier en bout d'aile, 4 dégradé vers les bouts, 5 diagonales.</summary>
        static float Motif(int pattern, int rep, float x, float eta, float ae)
        {
            float n = Mathf.Max(1, rep);
            switch (pattern)
            {
                case 1: return Stripe(Frac(x * n + 0.8f * ae), 0.5f);
                case 2: return Stripe(Frac(x * n), 0.5f);
                case 3:
                {
                    float tip = Smooth(0.42f, 0.48f, ae);
                    int cell = (int)Mathf.Floor(x * n) + (int)Mathf.Floor(ae * n * 2f);
                    return (cell & 1) == 0 ? tip : 0f;
                }
                case 4: return 0.95f * Smooth(0.2f, 1f, ae);
                case 5: return Stripe(Frac(x * n + 0.7f * eta), 0.3f);
                default: return 0f;
            }
        }

        /// <summary>Valeur de WingPattern.Rainbow (v26) : motif multicolore, sans couleur d'accent.</summary>
        public const int RainbowPattern = 6;

        /// <summary>Couleur d'une bande arc-en-ciel à la position s (la teinte fait un tour tous les 1 de s).</summary>
        public static Color RainbowBand(float s) => Color.HSVToRGB(Frac(s), 0.78f, 0.96f);

        /// <summary>1 là où s &lt; duty (bord adouci), 0 au-delà.</summary>
        static float Stripe(float s, float duty) => Smooth(duty + 0.02f, duty - 0.02f, s);

        static float Frac(float v) => v - Mathf.Floor(v);
    }
}
