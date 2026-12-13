using System;
using System.Collections.Generic;
using System.IO;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.Rendering;

// Affichage de la forêt procédurale (ForestField de la simulation) par instanciation GPU.
//
// Explication
// -----------
// Les arbres ne sont pas des objets Unity : ils sont calculés par la simulation, cellule
// par cellule, autour de la caméra. Ce composant reprend ces arbres et les dessine :
//  • près (< NearRadius)  : tronc + feuillage complet (LOD0), ombres portées ;
//  • moyen (< MidRadius)  : tronc + feuillage allégé (LOD1) ;
//  • loin (< FarRadius)   : silhouettes (billboards), une sur deux environ (FarKeep).
// Au-delà, la forêt se lit par la couleur du sol (couvert sombre, voir ValleyBuilder).
//
// Les listes de matrices sont reconstruites seulement quand la caméra change de bloc
// (BlockSize m) ; chaque image ne fait que soumettre les tampons (1023 instances par
// appel). Les arbres sont donc sur la MÊME position que les collisions (ObstacleField).
//
// Les instances sont soumises à chaque rendu de caméra de jeu (RenderPipelineManager.
// beginCameraRendering) : elles ne s'accumulent donc jamais d'une image à l'autre, y compris
// dans les captures en ligne de commande (sans boucle de jeu). Le composant trouve le monde
// (WorldLayout) de ValleyBootstrap en jeu, sinon en construit un (édition).
namespace ChMickair.Vegetation
{
    /// <summary>Maillages et matériaux d'une espèce × variante (remplis par VegetationBuilder).</summary>
    [Serializable]
    public sealed class TreeProto
    {
        public Mesh Trunk, Leaves0, Leaves1, Billboard;
        public Material TrunkMat, LeafMat, BillboardMat;
        /// <summary>Rayon de couronne de référence (m) du prototype, à RefHeight de hauteur.</summary>
        public float RefRadius = 1f;
    }

    [ExecuteAlways]
    public sealed class ForestStreamer : MonoBehaviour
    {
        /// <summary>Espèces × variantes (index = espèce × 2 + variante, comme TreePrototypes.Index).</summary>
        public const int ProtoCount = 8;
        /// <summary>Hauteur de référence des prototypes (m).</summary>
        public const float RefHeight = 10f;
        /// <summary>Taille des blocs de reconstruction (m) : multiple de la cellule de la simulation.</summary>
        public const float BlockSize = 64f;
        const int Chunk = 1023;

        public TreeProto[] Protos = new TreeProto[ProtoCount];
        public float NearRadius = 170f;
        public float MidRadius = 420f;
        public float FarRadius = 1100f;
        [Range(0f, 1f)] public float FarKeep = 0.5f;
        public bool ShadowsNear = true;

        WorldLayout _layout;
        /// <summary>Dossier de la région dessinée (StreamingAssets/Regions/…) : la Vallée du Mickair.</summary>
        static string RegionDir => Path.Combine(Application.streamingAssetsPath, "Regions", ChMickair.Game.ValleyBootstrap.RegionDirName);

        /// <summary>Forêt à dessiner : celle du monde de la Vallée (ValleyBootstrap en jeu, ou construit en édition).</summary>
        ForestField Forest => Layout.Forest;
        Vector2 _block = new Vector2(float.NaN, float.NaN);
        // v28 : deux jeux de listes. Le jeu affiché sert à dessiner ; le jeu suivant se remplit sur plusieurs images (budget
        // RebuildBudgetMs par image) et prend la place du premier quand il est complet. Les arbres restent aux positions du
        // monde, donc l'ancien jeu reste juste pendant la reconstruction (une couronne de 64 m de moins, quelques images).
        sealed class Set
        {
            public readonly Buf[] TrunkNear = NewBufs(), TrunkMid = NewBufs(), LeafNear = NewBufs(), LeafMid = NewBufs(), Bill = NewBufs();
            public void Clear()
            {
                Clear(TrunkNear); Clear(TrunkMid); Clear(LeafNear); Clear(LeafMid); Clear(Bill);
            }
            static void Clear(Buf[] bufs) { foreach (var b in bufs) b.Clear(); }
        }
        Set _shown = new Set(), _next = new Set();
        bool _hasShown;
        /// <summary>Temps maximal par image consacré à la reconstruction de la forêt (ms). Au premier calcul, tout d'un coup.</summary>
        public float RebuildBudgetMs = 1.5f;
        // Travail en cours : cellules à parcourir (paires ci, cj), centre du bloc visé.
        readonly List<int> _jobCells = new List<int>();
        Vector2 _jobCenter;
        int _jobNext;
        bool _jobActive;
        Bounds _bounds = new Bounds(Vector3.zero, new Vector3(200000f, 4000f, 200000f));

        /// <summary>Monde de la simulation (partagé avec ValleyBootstrap en jeu).</summary>
        public WorldLayout Layout
        {
            get
            {
                if (_layout != null) return _layout;
                var boot = FindAnyObjectByType<ChMickair.Game.ValleyBootstrap>();
                if (boot != null && boot.Layout != null) return _layout = boot.Layout;
                var region = RegionData.Load(RegionDir);
                var trails = new TrailNetwork(region);
                var npcs = new Npcs(region);
                var hamlets = new Hamlets(region, npcs);
                var cable = new CableCar(region);
                var shuttle = new Shuttle(region, trails, hamlets);
                return _layout = new WorldLayout(region, trails, npcs, hamlets, cable, shuttle);
            }
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            // Distances et ombres des arbres proches : celles du préréglage graphique, suivies à chaque changement (v20).
            ChMickair.Game.UI.GameSettings.Changed += ApplyFromSettings;
            ApplyFromSettings();
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            ChMickair.Game.UI.GameSettings.Changed -= ApplyFromSettings;
        }

        void ApplyFromSettings()
        {
            var g = ChMickair.Game.UI.GameSettings.Gfx;
            SetRanges(g.NearRadius, g.MidRadius, g.FarRadius, g.ForestShadows);
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam.cameraType != CameraType.Game) return;
            long m0 = System.GC.GetTotalMemory(false);
            Submit(cam);
            ChMickair.Game.Competition.CompetitionTiming.ForestAlloc += System.Math.Max(0L, System.GC.GetTotalMemory(false) - m0);
        }

        /// <summary>Soumet la forêt vue par `cam` : reconstruit si la caméra a changé de bloc.</summary>
        void Submit(Camera cam)
        {
            Vector3 eye = cam.transform.position;
            if (Protos == null || Protos.Length != ProtoCount) return;
            float sx = eye.x, sz = -eye.z;   // repère de la simulation
            var block = new Vector2(Mathf.Floor(sx / BlockSize), Mathf.Floor(sz / BlockSize));
            if (block != _block)
            {
                _block = block;
                StartRebuild(new Vector2((block.x + 0.5f) * BlockSize, (block.y + 0.5f) * BlockSize));
            }
            // Reconstruction étalée (v28) : le premier calcul est complet ; ensuite, RebuildBudgetMs par image au plus.
            if (_jobActive) RunRebuild(_hasShown ? RebuildBudgetMs : double.MaxValue);
            var s = _shown;
            for (int p = 0; p < ProtoCount; p++)
            {
                var pr = Protos[p];
                if (pr == null || pr.Trunk == null || pr.Leaves0 == null) continue;
                Draw(cam, s.TrunkNear[p], pr.Trunk, pr.TrunkMat, ShadowsNear ? ShadowCastingMode.On : ShadowCastingMode.Off);
                Draw(cam, s.LeafNear[p], pr.Leaves0, pr.LeafMat, ShadowsNear ? ShadowCastingMode.On : ShadowCastingMode.Off);
                Draw(cam, s.TrunkMid[p], pr.Trunk, pr.TrunkMat, ShadowCastingMode.Off);
                Draw(cam, s.LeafMid[p], pr.Leaves1 != null ? pr.Leaves1 : pr.Leaves0, pr.LeafMat, ShadowCastingMode.Off);
                if (pr.Billboard != null) Draw(cam, s.Bill[p], pr.Billboard, pr.BillboardMat, ShadowCastingMode.Off);
            }
        }

        /// <summary>Nombre de reconstructions depuis le lancement (vérification : un aperçu 3D ne doit pas en provoquer).</summary>
        public int Rebuilds { get; private set; }

        /// <summary>Distances des bandes et ombres des arbres proches (préréglage graphique, v20). Une reconstruction a lieu
        /// au prochain rendu si une valeur change.</summary>
        public void SetRanges(float near, float mid, float far, bool shadowsNear)
        {
            if (near == NearRadius && mid == MidRadius && far == FarRadius && shadowsNear == ShadowsNear) return;
            NearRadius = near;
            MidRadius = mid;
            FarRadius = far;
            ShadowsNear = shadowsNear;
            _block = new Vector2(float.NaN, float.NaN);
            _hasShown = false;   // les bandes changent : premier calcul complet, pas étalé
        }

        /// <summary>Lance la reconstruction des listes autour de `c` (repère simulation) : le jeu suivant est vidé, puis rempli
        /// par RunRebuild, un budget par image (v28).</summary>
        void StartRebuild(Vector2 c)
        {
            Rebuilds++;
            _next.Clear();
            _jobCells.Clear();
            _jobCenter = c;
            float R = FarRadius;
            for (int cj = ForestField.CellIndex(c.y - R); cj <= ForestField.CellIndex(c.y + R); cj++)
                for (int ci = ForestField.CellIndex(c.x - R); ci <= ForestField.CellIndex(c.x + R); ci++)
                {
                    _jobCells.Add(ci);
                    _jobCells.Add(cj);
                }
            _jobNext = 0;
            _jobActive = true;
        }

        /// <summary>Avance la reconstruction d'au plus `budgetMs` (ms). Complète, son jeu prend la place du jeu affiché.</summary>
        void RunRebuild(double budgetMs)
        {
            var forest = Forest;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            double limit = budgetMs * System.Diagnostics.Stopwatch.Frequency / 1000.0;
            while (_jobNext < _jobCells.Count)
            {
                AddCell(forest, _jobCells[_jobNext], _jobCells[_jobNext + 1], _jobCenter);
                _jobNext += 2;
                if (System.Diagnostics.Stopwatch.GetTimestamp() - t0 > limit) return;
            }
            var done = _shown;
            _shown = _next;
            _next = done;
            _jobActive = false;
            _hasShown = true;
        }

        /// <summary>Ajoute à la reconstruction en cours les arbres d'une cellule de la simulation, proches de `c`.</summary>
        void AddCell(ForestField forest, int ci, int cj, Vector2 c)
        {
            float R = FarRadius, R2 = R * R;
            foreach (var t in forest.Cell(ci, cj))
            {
                float dx = t.Pos.X - c.x, dz = t.Pos.Z - c.y;
                float d2 = dx * dx + dz * dz;
                if (d2 > R2) continue;
                int p = ProtoIndex(t);
                if (Protos[p] == null) continue;
                float w = t.CrownRadius / Protos[p].RefRadius;
                float hs = t.Height / RefHeight;
                var m = Matrix4x4.TRS(new Vector3(t.Pos.X, t.Pos.Y, -t.Pos.Z),
                    Quaternion.Euler(0f, -t.Yaw * Mathf.Rad2Deg, 0f), new Vector3(w, hs, w));
                float d = Mathf.Sqrt(d2);
                if (d < NearRadius) { _next.TrunkNear[p].Add(m); _next.LeafNear[p].Add(m); }
                else if (d < MidRadius) { _next.TrunkMid[p].Add(m); _next.LeafMid[p].Add(m); }
                else if (t.Tint / 0.12f + 0.5f < FarKeep) _next.Bill[p].Add(m);
            }
        }

        /// <summary>Index de prototype d'un arbre : espèce × 2 + variante (variante tirée de sa position).</summary>
        static int ProtoIndex(in ChMickair.Sim.TreeInstance t)
        {
            float h = Mathf.Sin(t.Pos.X * 12.9898f + t.Pos.Z * 78.233f) * 43758.5453f;
            int variant = Mathf.Clamp((int)((h - Mathf.Floor(h)) * 2f), 0, 1);
            return (int)t.Species * 2 + variant;
        }

        void Draw(Camera cam, Buf buf, Mesh mesh, Material mat, ShadowCastingMode shadows)
        {
            if (mat == null || buf.Total == 0) return;
            var rp = new RenderParams(mat)
            {
                worldBounds = _bounds,
                shadowCastingMode = shadows,
                receiveShadows = true,
                camera = cam,
            };
            for (int c = 0; c < buf.Counts.Count; c++)
                if (buf.Counts[c] > 0)
                    Graphics.RenderMeshInstanced(rp, mesh, 0, buf.Chunks[c], buf.Counts[c]);
        }

        /// <summary>Nombre d'arbres actuellement soumis (tous bandes et espèces confondus).</summary>
        public int SubmittedTrees
        {
            get
            {
                int n = 0;
                for (int p = 0; p < ProtoCount; p++)
                    n += _shown.TrunkNear[p].Total + _shown.TrunkMid[p].Total + _shown.Bill[p].Total;
                return n;
            }
        }

        static Buf[] NewBufs()
        {
            var a = new Buf[ProtoCount];
            for (int i = 0; i < a.Length; i++) a[i] = new Buf();
            return a;
        }

        /// <summary>Tampon de matrices découpé en tranches de 1023 (réutilisé d'une reconstruction à l'autre).</summary>
        sealed class Buf
        {
            public readonly List<Matrix4x4[]> Chunks = new List<Matrix4x4[]>();
            public readonly List<int> Counts = new List<int>();
            public int Total;

            public void Clear()
            {
                Total = 0;
                for (int i = 0; i < Counts.Count; i++) Counts[i] = 0;
            }

            public void Add(Matrix4x4 m)
            {
                int c = Total / Chunk, k = Total - c * Chunk;
                if (c == Chunks.Count) Chunks.Add(new Matrix4x4[Chunk]);
                if (c == Counts.Count) Counts.Add(0);
                Chunks[c][k] = m;
                Counts[c] = k + 1;
                Total++;
            }
        }
    }
}
