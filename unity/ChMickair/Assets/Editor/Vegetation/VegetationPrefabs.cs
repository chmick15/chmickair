using System.Collections.Generic;
using System.IO;
using ChMickair.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Prototypes d'arbres pour le Terrain Unity (TreePrototype) : 4 espèces × 2 variantes,
// fabriqués par code. Chaque arbre = un tronc (écorce Poly Haven) + des cartes de
// branches ou de feuilles (atlas de VegTextures.cs), découpées par alpha.
// LODGroup :
//   LOD0 (près)   : tronc + toutes les cartes ;
//   LOD1 (moyen)  : tronc + une carte sur deux ;
//   LOD2 (loin)   : deux plans croisés portant une SILHOUETTE du LOD0 (alpha, projetée sur le CPU).
// Référence : 10 m de haut. VegetationBuilder règle l'échelle de chaque instance
// (heightScale = H / 10 m, widthScale = rayon de couronne / rayon de référence).
namespace ChMickair.EditorTools.Vegetation
{
    /// <summary>Tampon de maillage : sommets, normales, UV et triangles.</summary>
    public sealed class MeshData
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();

        public int VertexCount => _v.Count;

        public int AddVertex(Vector3 p, Vector3 n, Vector2 uv)
        {
            _v.Add(p);
            _n.Add(n);
            _uv.Add(uv);
            return _v.Count - 1;
        }

        public void Tri(int a, int b, int c)
        {
            _t.Add(a);
            _t.Add(b);
            _t.Add(c);
        }

        /// <summary>Quadrilatère a (bas-gauche), b (bas-droite), c (haut-droite), d (haut-gauche).</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u0, float v0, float u1, float v1, Vector3 n)
        {
            int i = AddVertex(a, n, new Vector2(u0, v0));
            AddVertex(b, n, new Vector2(u1, v0));
            AddVertex(c, n, new Vector2(u1, v1));
            AddVertex(d, n, new Vector2(u0, v1));
            Tri(i, i + 2, i + 1);
            Tri(i, i + 3, i + 2);
        }

        /// <summary>Silhouette orthographique vue de face (+z) : couvre dans `img` les pixels des triangles, colorés `color`.
        /// Cadre : hauteur 2 × `half` centrée sur `centreY`, largeur proportionnelle au rapport de l'image (origine en bas).</summary>
        public void RasterizeFront(Img img, float half, float centreY, Color color)
        {
            float hw = half * img.W / img.H;
            float y0 = centreY - half;
            Vector2 ToPx(Vector3 p) => new Vector2((p.x + hw) / (2f * hw) * img.W, (p.y - y0) / (2f * half) * img.H);
            for (int t = 0; t + 2 < _t.Count; t += 3)
            {
                Vector2 a = ToPx(_v[_t[t]]), b = ToPx(_v[_t[t + 1]]), c = ToPx(_v[_t[t + 2]]);
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 1e-9f) continue;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), 0, img.W - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))), 0, img.W - 1);
                int y0p = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), 0, img.H - 1);
                int y1p = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))), 0, img.H - 1);
                for (int y = y0p; y <= y1p; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 q = new Vector2(x + 0.5f, y + 0.5f);
                        float w0 = ((b.x - q.x) * (c.y - q.y) - (c.x - q.x) * (b.y - q.y)) / area;
                        float w1 = ((c.x - q.x) * (a.y - q.y) - (a.x - q.x) * (c.y - q.y)) / area;
                        float w2 = 1f - w0 - w1;
                        if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                        img.P[y * img.W + x] = new Color(color.r, color.g, color.b, 1f);
                    }
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetUVs(0, _uv);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Outils d'actifs : dossiers, matériaux, maillages enregistrés.</summary>
    public static class VegAssets
    {
        public static void EnsureFolder(string path)
        {
            var parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        /// <summary>Feuillage : URP Lit découpé par alpha, double face, ombres portées.</summary>
        public static Material Cutout(string path, Texture tex, Color tint, float cutoff)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cutoff", cutoff);
            mat.SetFloat("_Cull", 0f);
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", 0.1f);
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>Matériau opaque (écorce, rochers) avec normale facultative.</summary>
        public static Material Opaque(string path, Texture diff, Texture nor, float smoothness, Color tint)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", diff);
            mat.SetColor("_BaseColor", tint);
            if (nor != null)
            {
                mat.SetTexture("_BumpMap", nor);
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        public static Mesh SaveMesh(Mesh m, string path)
        {
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }

    public static class TreePrototypes
    {
        public const string Dir = "Assets/Generated/Vegetation/Trees";
        public const float RefHeight = 10f;
        public const int Variants = 2;
        public const int Count = 4 * Variants;
        static readonly string[] Names = { "epicea", "meleze", "pin", "feuillu" };

        /// <summary>Cb : bas de couronne / hauteur ; R : rayon de couronne / hauteur ;
        /// Trunk : rayon du tronc à la base / hauteur ; Atlas : type d'atlas (−1 = feuillu).</summary>
        public struct Shape
        {
            public float Cb, R, Trunk;
            public int Atlas;
        }

        /// <summary>Index de prototype = espèce × variantes + variante (ordre de ChMickair.Sim.TreeSpecies).</summary>
        public static int Index(TreeSpecies sp, int variant) => (int)sp * Variants + variant;

        /// <summary>Rayon de couronne de référence (m) : widthScale = rayon réel / cette valeur.</summary>
        public static float RefRadius(TreeSpecies sp) => ShapeOf(sp).R * RefHeight;

        /// <summary>Proportions tirées de WorldLayout.MakeTree (mêmes ratios que la simulation).</summary>
        public static Shape ShapeOf(TreeSpecies sp)
        {
            switch (sp)
            {
                case TreeSpecies.Larch: return new Shape { Cb = 0.20f, R = 0.19f, Trunk = 0.024f, Atlas = 1 };
                case TreeSpecies.Pine: return new Shape { Cb = 0.45f, R = 0.20f, Trunk = 0.026f, Atlas = 2 };
                case TreeSpecies.Broadleaf: return new Shape { Cb = 0.30f, R = 0.32f, Trunk = 0.034f, Atlas = -1 };
                default: return new Shape { Cb = 2f / 13.5f, R = 3.2f / 13.5f, Trunk = 0.022f, Atlas = 0 };
            }
        }

        /// <summary>Crée les 8 prototypes (à appeler dans une scène jetable : rendu des silhouettes).</summary>
        public static GameObject[] BuildAll()
        {
            foreach (var sub in new[] { "Tex", "Mat", "Mesh" }) VegAssets.EnsureFolder(Dir + "/" + sub);
            var protos = new GameObject[Count];
            for (int s = 0; s < 4; s++)
                for (int v = 0; v < Variants; v++)
                    protos[Index((TreeSpecies)s, v)] = BuildOne((TreeSpecies)s, v);
            return protos;
        }

        static GameObject BuildOne(TreeSpecies sp, int v)
        {
            var sh = ShapeOf(sp);
            string sname = Names[(int)sp];
            string id = $"{sname}_{v}";
            var rng = new System.Random(101 * (int)sp + 13 * v + 7);
            float H = RefHeight, cbM = sh.Cb * H, Rm = sh.R * H;
            bool conifer = sh.Atlas >= 0;

            // Feuillage : atlas (rameaux ou feuilles), découpé par alpha.
            Img atlas = conifer ? FoliageAtlas.ConiferBranches(sh.Atlas, v + 1) : FoliageAtlas.LeafClusters(v + 1);
            var foliageTex = atlas.Save($"{Dir}/Tex/{id}_feuillage.png", true, 2048);
            var foliageMat = VegAssets.Cutout($"{Dir}/Mat/{id}_feuillage.mat", foliageTex, Tint(sp, v), 0.45f);

            // Tronc : écorce (conifères) ou rameaux (feuillus), partagé par les variantes.
            string trunkMatPath = $"{Dir}/Mat/{sname}_tronc.mat";
            var trunkMat = AssetDatabase.LoadAssetAtPath<Material>(trunkMatPath);
            // L'écorce photographiée est très sombre : on l'éclaircit (teinte multiplicative).
            if (trunkMat == null) trunkMat = VegAssets.Opaque(trunkMatPath, TrunkTex(sp, "diff"), TrunkTex(sp, "nor_gl"), 0.2f,
                conifer ? new Color(1.12f, 1.08f, 1.02f) : new Color(1.2f, 1.12f, 1.0f));
            float r0 = sh.Trunk * H, r1 = r0 * 0.4f;
            float topY = conifer ? cbM + 0.6f : H * 0.6f;
            var trunkMd = new MeshData();
            AddTube(trunkMd, 0f, topY, r0, r1, 12, 0.5f);
            var trunkMesh = VegAssets.SaveMesh(trunkMd.ToMesh(id + "_tronc"), $"{Dir}/Mesh/{id}_tronc.asset");

            // Cartes : LOD0 (toutes) et LOD1 (une sur deux).
            var fol0 = new MeshData();
            var fol1 = new MeshData();
            if (conifer)
            {
                var cards = ConiferCards(sp, sh, rng);
                for (int i = 0; i < cards.Count; i++)
                {
                    AddCard(fol0, cards[i]);
                    if (i % 2 == 0) AddCard(fol1, cards[i]);
                }
            }
            else
            {
                var center = new Vector3(0f, cbM + (H - cbM) * 0.5f, 0f);
                float rx = Rm * 0.95f, ry = (H - cbM) * 0.5f;
                for (int i = 0; i < 80; i++)
                {
                    // Point dans l'ellipsoïde de la couronne (plus dense vers le centre).
                    float u = (float)rng.NextDouble() * 2f - 1f;
                    float th = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float rr = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                    float f = 0.45f + 0.55f * Mathf.Sqrt((float)rng.NextDouble());
                    var p = center + new Vector3(Mathf.Cos(th) * rr * rx, u * ry, Mathf.Sin(th) * rr * rx) * f;
                    float size = Rm * (0.42f + 0.2f * (float)rng.NextDouble());
                    float yaw = (float)rng.NextDouble() * Mathf.PI;
                    int tile = rng.Next(4);
                    AddLeafSprite(fol0, p, size, yaw, tile);
                    if (i % 2 == 0) AddLeafSprite(fol1, p, size, yaw, tile);
                }
            }
            var fol0Mesh = VegAssets.SaveMesh(fol0.ToMesh(id + "_lod0"), $"{Dir}/Mesh/{id}_lod0.asset");
            var fol1Mesh = VegAssets.SaveMesh(fol1.ToMesh(id + "_lod1"), $"{Dir}/Mesh/{id}_lod1.asset");

            var root = new GameObject($"Arbre_{id}");
            var rTrunk = AddRenderer(root, "Tronc", trunkMesh, trunkMat);
            var rFol0 = AddRenderer(root, "Feuillage_LOD0", fol0Mesh, foliageMat);
            var rFol1 = AddRenderer(root, "Feuillage_LOD1", fol1Mesh, foliageMat);
            rFol1.shadowCastingMode = ShadowCastingMode.Off;   // ombres des arbres lointains : coût inutile

            // LOD2 : silhouette projetée du LOD0 (sans le LOD1).
            rFol1.gameObject.SetActive(false);
            var sil = Silhouette(fol0, trunkMd, H, MeanOpaque(atlas));
            sil.Dilate(8);
            var silTex = sil.Save($"{Dir}/Tex/{id}_silhouette.png", true, 512);
            var silMat = VegAssets.Cutout($"{Dir}/Mat/{id}_silhouette.mat", silTex, Tint(sp, v), 0.4f);
            var bbMd = new MeshData();
            AddBillboards(bbMd, H, SilhouetteHalf(H));
            var bbMesh = VegAssets.SaveMesh(bbMd.ToMesh(id + "_billboard"), $"{Dir}/Mesh/{id}_billboard.asset");
            var rBb = AddRenderer(root, "Billboard", bbMesh, silMat);
            rBb.shadowCastingMode = ShadowCastingMode.Off;
            rFol1.gameObject.SetActive(true);

            var lg = root.AddComponent<LODGroup>();
            lg.SetLODs(new[]
            {
                new LOD(0.10f, new Renderer[] { rTrunk, rFol0 }),
                new LOD(0.03f, new Renderer[] { rTrunk, rFol1 }),
                new LOD(0.008f, new Renderer[] { rBb }),
            });
            lg.RecalculateBounds();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/{id}.prefab");
            Object.DestroyImmediate(root);
            Debug.Log($"[Ch'Mickair] Arbre {id} : LOD0 {fol0.VertexCount} sommets, LOD1 {fol1.VertexCount}.");
            return prefab;
        }

        static Texture2D TrunkTex(TreeSpecies sp, string map)
        {
            string id = sp == TreeSpecies.Broadleaf ? "tree_small_02" : sp == TreeSpecies.Pine ? "pine_tree_01" : "fir_tree_01";
            string file = sp == TreeSpecies.Broadleaf ? "branch" : "bark";
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/ThirdParty/PolyHaven/Models/{id}/{id}_{file}_{map}_2k.jpg");
        }

        static Color Tint(TreeSpecies sp, int v)
        {
            Color c;
            switch (sp)
            {
                case TreeSpecies.Larch: c = new Color(1.05f, 1.02f, 0.78f); break;
                case TreeSpecies.Pine: c = new Color(0.92f, 1.0f, 0.9f); break;
                case TreeSpecies.Broadleaf: c = new Color(1.0f, 1.04f, 0.9f); break;
                default: c = new Color(0.9f, 1.0f, 0.92f); break;
            }
            return v == 0 ? c : c * new Color(1.08f, 0.96f, 0.88f);
        }

        struct Card
        {
            public Vector3 Base, Dir;
            public int Row;
        }

        /// <summary>Étages de cartes : bas (branches tombantes, plus sombres à l'intérieur) vers le haut.</summary>
        static List<Card> ConiferCards(TreeSpecies sp, Shape sh, System.Random rng)
        {
            float H = RefHeight, cbM = sh.Cb * H, Rm = sh.R * H;
            bool pine = sp == TreeSpecies.Pine, larch = sp == TreeSpecies.Larch;
            int tiers = larch ? 7 : pine ? 5 : 10;
            int perTier = larch ? 4 : 6;
            var list = new List<Card>();
            for (int k = 0; k < tiers; k++)
            {
                float t = k / (float)(tiers - 1);
                float z, len, pitchDeg;
                if (pine)
                {
                    z = Mathf.Lerp(H * 0.42f, H * 0.9f, t);
                    len = Rm * (0.55f + 0.5f * Mathf.Sin(Mathf.PI * (0.15f + 0.7f * t)));
                    pitchDeg = Mathf.Lerp(-8f, 10f, t);
                }
                else
                {
                    z = Mathf.Lerp(cbM + 0.4f, H * 0.96f, t);
                    len = Rm * Mathf.Lerp(1.0f, 0.12f, Mathf.Pow(t, 0.85f));
                    pitchDeg = Mathf.Lerp(-34f, 2f, t);   // branches du bas tombantes
                }
                float offset = (float)rng.NextDouble() * Mathf.PI * 2f;
                for (int j = 0; j < perTier; j++)
                {
                    float a = offset + j * Mathf.PI * 2f / perTier + ((float)rng.NextDouble() - 0.5f) * 0.5f;
                    float L = len * (0.85f + 0.3f * (float)rng.NextDouble());
                    float p = (pitchDeg + ((float)rng.NextDouble() - 0.5f) * 8f) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Sin(a) * Mathf.Cos(p)) * L;
                    int row = (t < 0.4f && rng.NextDouble() < 0.6) ? 2 + rng.Next(2) : rng.Next(2);
                    list.Add(new Card { Base = new Vector3(0f, z, 0f), Dir = dir, Row = row });
                }
            }
            return list;
        }

        /// <summary>Carte de branche : atlas 2:1 (1024 × 512 par rangée), tige le long de Dir,
        /// hauteur = |Dir| / 2 (perpendiculaire à Dir, dans un plan vertical).</summary>
        static void AddCard(MeshData md, Card c)
        {
            Vector3 a = c.Dir;
            Vector3 half = Vector3.ProjectOnPlane(Vector3.up, a.normalized);
            if (half.sqrMagnitude < 1e-6f) half = Vector3.forward;
            half = half.normalized * (a.magnitude * 0.25f);
            Vector3 b0 = c.Base - half, b1 = c.Base + half;
            float v0 = c.Row * 0.25f;
            md.Quad(b0, b0 + a, b1 + a, b1, 0f, v0, 1f, v0 + 0.25f, Vector3.up);
        }

        /// <summary>Sprite de feuilles (un amas de l'atlas, tuile 512² sur 1024²).</summary>
        static void AddLeafSprite(MeshData md, Vector3 center, float size, float yaw, int tile)
        {
            var h = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * (size * 0.5f);
            var up = Vector3.up * (size * 0.5f);
            float u0 = (tile % 2) * 0.5f, v0 = (tile / 2) * 0.5f;
            md.Quad(center - h - up, center + h - up, center + h + up, center - h + up, u0, v0, u0 + 0.5f, v0 + 0.5f, Vector3.up);
        }

        /// <summary>Tronc conique (anneaux à deux niveaux), normales radiales.</summary>
        static void AddTube(MeshData md, float y0, float y1, float r0, float r1, int sides, float vPerM)
        {
            var ringStart = new int[2];
            for (int ring = 0; ring < 2; ring++)
            {
                float y = ring == 0 ? y0 : y1, r = ring == 0 ? r0 : r1;
                ringStart[ring] = md.VertexCount;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    md.AddVertex(n * r + new Vector3(0f, y, 0f), n, new Vector2(k / (float)sides, y * vPerM));
                }
            }
            for (int k = 0; k < sides; k++)
            {
                int a0 = ringStart[0] + k, a1 = a0 + 1, b0 = ringStart[1] + k, b1 = b0 + 1;
                md.Tri(a0, b0, b1);
                md.Tri(a0, b1, a1);
            }
        }

        /// <summary>Deux plans croisés (silhouette rendue, rapport 3:4), centrés sur la hauteur de l'arbre.</summary>
        static void AddBillboards(MeshData md, float H, float half)
        {
            float y0 = H * 0.5f - half, y1 = H * 0.5f + half;
            float bw = 2f * half * 0.75f;
            md.Quad(new Vector3(-bw / 2f, y0, 0f), new Vector3(bw / 2f, y0, 0f), new Vector3(bw / 2f, y1, 0f), new Vector3(-bw / 2f, y1, 0f), 0f, 0f, 1f, 1f, Vector3.back);
            md.Quad(new Vector3(0f, y0, -bw / 2f), new Vector3(0f, y0, bw / 2f), new Vector3(0f, y1, bw / 2f), new Vector3(0f, y1, -bw / 2f), 0f, 0f, 1f, 1f, Vector3.left);
        }

        static float SilhouetteHalf(float H) => H * 0.5f + 0.4f;

        /// <summary>Silhouette du LOD0 vue de face (projection orthographique, fond transparent), calculée sur le CPU :
        /// le rendu par caméra donnait un aplat gris, et chaque arbre lointain devenait un rectangle pâle.
        /// Cadre identique à la carte de billboard : hauteur 2 × SilhouetteHalf(H), centrée sur H/2.</summary>
        static Img Silhouette(MeshData foliage, MeshData trunk, float H, Color leaf)
        {
            const int W = 384, Hp = 512;
            float half = SilhouetteHalf(H);
            var img = new Img(W, Hp, Color.clear);
            trunk.RasterizeFront(img, half, H * 0.5f, new Color(0.22f, 0.17f, 0.12f));
            foliage.RasterizeFront(img, half, H * 0.5f, leaf);
            return img;
        }

        /// <summary>Couleur moyenne des pixels opaques d'un atlas (teinte de la silhouette lointaine).</summary>
        static Color MeanOpaque(Img img)
        {
            var m = Color.black;
            float n = 0f;
            foreach (var p in img.P)
                if (p.a > 0.5f) { m += new Color(p.r, p.g, p.b, 1f); n++; }
            return n > 0f ? m / n : Color.gray;
        }

        static MeshRenderer AddRenderer(GameObject root, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return mr;
        }
    }
}
