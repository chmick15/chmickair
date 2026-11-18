using System.IO;
using UnityEditor;
using UnityEngine;

// Textures de végétation fabriquées par code à partir des photos CC0 Poly Haven :
// on « tamponne » des rameaux (sapin, pin) ou des feuilles (feuillu) sur une
// tige pour obtenir des CARTES DE BRANCHE (texture couleur + alpha) que les
// arbres procéduraux utilisent. Tout est calculé sur le CPU, à partir des
// fichiers JPG d'origine (couleur + alpha séparés), puis enregistré en PNG.
namespace ChMickair.EditorTools.Vegetation
{
    /// <summary>Image RGBA en mémoire (origine en bas à gauche, comme Texture2D).</summary>
    public sealed class Img
    {
        public readonly int W, H;
        public readonly Color[] P;
        public Img(int w, int h, Color fill) { W = w; H = h; P = new Color[w * h]; for (int i = 0; i < P.Length; i++) P[i] = fill; }
        Img(int w, int h, Color[] p) { W = w; H = h; P = p; }

        /// <summary>Charge couleur (JPG) et, si donné, alpha (canal rouge d'un autre JPG).</summary>
        public static Img Load(string diff, string alpha = null, int maxSize = 2048)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(diff));
            var c = t.GetPixels();
            int w = t.width, h = t.height;
            if (alpha != null)
            {
                var ta = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                ta.LoadImage(File.ReadAllBytes(alpha));
                var a = ta.GetPixels();
                for (int i = 0; i < c.Length; i++) c[i].a = a[i].r;
                Object.DestroyImmediate(ta);
            }
            Object.DestroyImmediate(t);
            var img = new Img(w, h, c);
            while (img.W > maxSize) img = img.Half();
            return img;
        }

        Img Half()
        {
            var o = new Img(W / 2, H / 2, Color.clear);
            for (int y = 0; y < o.H; y++)
            for (int x = 0; x < o.W; x++)
            {
                int i = 2 * y * W + 2 * x;
                o.P[y * o.W + x] = (P[i] + P[i + 1] + P[i + W] + P[i + W + 1]) * 0.25f;
            }
            return o;
        }

        public Color Bilinear(float u, float v)
        {
            float fx = Mathf.Clamp(u * W - 0.5f, 0, W - 1.001f), fy = Mathf.Clamp(v * H - 0.5f, 0, H - 1.001f);
            int x = (int)fx, y = (int)fy;
            float ax = fx - x, ay = fy - y;
            var a = Color.Lerp(P[y * W + x], P[y * W + x + 1], ax);
            var b = Color.Lerp(P[(y + 1) * W + x], P[(y + 1) * W + x + 1], ax);
            return Color.Lerp(a, b, ay);
        }

        /// <summary>
        /// Tamponne la zone `src` (u0, v0, u1, v1 en UV, origine en bas à gauche) de
        /// l'image `s` : la base de l'élément (milieu du bas de la zone) va au point
        /// `basePx` (pixels), son axe (vers le haut de la zone) suit l'angle `ang`
        /// (rad, 0 = +x), longueur `len` pixels ; `shade` assombrit, `tint` teinte.
        /// </summary>
        public void Stamp(Img s, Vector4 src, Vector2 basePx, float ang, float len, float shade = 1f, Color? tint = null, bool flip = false)
        {
            float aspect = (src.z - src.x) * s.W / ((src.w - src.y) * s.H);
            float wid = len * aspect;
            var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            var perp = new Vector2(-dir.y, dir.x);
            var c = tint ?? Color.white;
            float r = Mathf.Sqrt(len * len + wid * wid * 0.25f) + 2f;
            int x0 = Mathf.Max(0, (int)(basePx.x - r)), x1 = Mathf.Min(W - 1, (int)(basePx.x + r));
            int y0 = Mathf.Max(0, (int)(basePx.y - r)), y1 = Mathf.Min(H - 1, (int)(basePx.y + r));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var d = new Vector2(x + 0.5f - basePx.x, y + 0.5f - basePx.y);
                float along = Vector2.Dot(d, dir) / len;
                float across = Vector2.Dot(d, perp) / wid + 0.5f;
                if (along < 0f || along > 1f || across < 0f || across > 1f) continue;
                if (flip) across = 1f - across;
                var col = s.Bilinear(Mathf.Lerp(src.x, src.z, across), Mathf.Lerp(src.y, src.w, along));
                float a = Mathf.Clamp01((col.a - 0.35f) * 3f);
                if (a <= 0f) continue;
                int i = y * W + x;
                var o = P[i];
                var rgb = new Color(col.r * c.r * shade, col.g * c.g * shade, col.b * c.b * shade);
                P[i] = new Color(Mathf.Lerp(o.r, rgb.r, a), Mathf.Lerp(o.g, rgb.g, a), Mathf.Lerp(o.b, rgb.b, a), Mathf.Max(o.a, a));
            }
        }

        /// <summary>Trait épais (tige, rameau) de couleur `c`, épaisseur décroissante.</summary>
        public void Line(Vector2 a, Vector2 b, float w0, float w1, Color c)
        {
            float len = Vector2.Distance(a, b);
            int n = Mathf.CeilToInt(len);
            for (int k = 0; k <= n; k++)
            {
                float t = k / (float)Mathf.Max(1, n);
                var p = Vector2.Lerp(a, b, t);
                float w = Mathf.Lerp(w0, w1, t) * 0.5f;
                for (int y = (int)(p.y - w - 1); y <= (int)(p.y + w + 1); y++)
                for (int x = (int)(p.x - w - 1); x <= (int)(p.x + w + 1); x++)
                {
                    if (x < 0 || y < 0 || x >= W || y >= H) continue;
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), p);
                    float cov = Mathf.Clamp01(w + 0.5f - d);
                    if (cov <= 0f) continue;
                    int i = y * W + x;
                    float shade = 0.8f + 0.2f * Mathf.Clamp01((p.y - y) / Mathf.Max(w, 0.5f) + 0.5f);
                    var o = P[i];
                    P[i] = new Color(Mathf.Lerp(o.r, c.r * shade, cov), Mathf.Lerp(o.g, c.g * shade, cov), Mathf.Lerp(o.b, c.b * shade, cov), Mathf.Max(o.a, cov));
                }
            }
        }

        /// <summary>Copie la zone `src` (UV) dans une nouvelle image w×h.</summary>
        public Img Crop(Vector4 src, int w, int h)
        {
            var o = new Img(w, h, Color.clear);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                o.P[y * w + x] = Bilinear(Mathf.Lerp(src.x, src.z, (x + 0.5f) / w), Mathf.Lerp(src.y, src.w, (y + 0.5f) / h));
            return o;
        }

        /// <summary>Copie `s` dans la zone (x, y, w, h) en pixels.</summary>
        public void Blit(Img s, int ox, int oy, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                P[(oy + y) * W + ox + x] = s.Bilinear((x + 0.5f) / w, (y + 0.5f) / h);
        }

        /// <summary>
        /// Remplit la couleur des pixels transparents par celle des voisins opaques
        /// (évite les liserés sombres dans les mipmaps) ; le reste prend la couleur moyenne.
        /// </summary>
        public void Dilate(int passes = 16)
        {
            var mean = Color.black; float n = 0f;
            for (int i = 0; i < P.Length; i++) if (P[i].a > 0.5f) { mean += P[i]; n++; }
            mean = n > 0 ? mean / n : Color.gray;
            var known = new bool[P.Length];
            for (int i = 0; i < P.Length; i++) known[i] = P[i].a > 0.02f;
            for (int pass = 0; pass < passes; pass++)
            {
                var next = (bool[])known.Clone();
                for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (known[i]) continue;
                    Color s = Color.black; int k = 0;
                    if (x > 0 && known[i - 1]) { s += P[i - 1]; k++; }
                    if (x < W - 1 && known[i + 1]) { s += P[i + 1]; k++; }
                    if (y > 0 && known[i - W]) { s += P[i - W]; k++; }
                    if (y < H - 1 && known[i + W]) { s += P[i + W]; k++; }
                    if (k == 0) continue;
                    s /= k;
                    P[i] = new Color(s.r, s.g, s.b, P[i].a);
                    next[i] = true;
                }
                known = next;
            }
            for (int i = 0; i < P.Length; i++) if (!known[i]) P[i] = new Color(mean.r, mean.g, mean.b, P[i].a);
        }

        /// <summary>Enregistre en PNG et importe (alpha testé : couverture des mipmaps préservée).</summary>
        public Texture2D Save(string assetPath, bool alpha = true, int maxSize = 2048)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t.SetPixels(P);
            t.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            File.WriteAllBytes(assetPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = alpha;
            ti.mipmapEnabled = true;
            ti.mipMapsPreserveCoverage = alpha;
            ti.alphaTestReferenceValue = 0.5f;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = maxSize;
            ti.anisoLevel = 4;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }
    }

    /// <summary>Atlas de cartes de branches / feuillages (bandes horizontales).</summary>
    public static class FoliageAtlas
    {
        const string PH = "Assets/ThirdParty/PolyHaven/Models";
        static string F(string id, string map) => $"{PH}/{id}/{id}_{map}_2k.jpg";

        // Zones des rameaux dans les atlas Poly Haven (u0, v0, u1, v1), origine en bas à gauche ;
        // la tige de chaque rameau est en bas de sa zone.
        static Vector4 TL(float x0, float y0, float x1, float y1) => new Vector4(x0, 1f - y1, x1, 1f - y0);
        static readonly Vector4[] FirTwigs =
        {
            TL(0.312f, 0.406f, 0.637f, 0.777f), TL(0.637f, 0.461f, 0.949f, 0.828f),
            TL(0.656f, 0.047f, 0.934f, 0.367f), TL(0.191f, 0.055f, 0.414f, 0.312f),
        };
        static readonly Vector4 PineTwig = TL(0.035f, 0.047f, 0.215f, 0.441f);
        // Feuilles isolées de tree_small_02 (pétiole à gauche ou à droite : la rotation aléatoire s'en moque).
        static readonly Vector4[] Leaves =
        {
            TL(0.244f, 0.413f, 0.400f, 0.500f), TL(0.262f, 0.531f, 0.412f, 0.625f),
            TL(0.562f, 0.531f, 0.694f, 0.600f), TL(0.562f, 0.425f, 0.688f, 0.500f),
            TL(0.712f, 0.356f, 0.831f, 0.431f), TL(0.062f, 0.319f, 0.200f, 0.400f),
        };

        public const int Rows = 4;   // 0,1 = variantes claires ; 2,3 = mêmes variantes, assombries (intérieur du houppier)

        /// <summary>
        /// Atlas 1024×2048 de 4 cartes de branche 1024×512 (tige de gauche à droite,
        /// au milieu de la bande). `kind` : 0 épicéa, 1 mélèze (clairsemé), 2 pin (touffes au bout).
        /// </summary>
        public static Img ConiferBranches(int kind, int seed)
        {
            var src = kind == 2 ? Img.Load(F("pine_tree_01", "twig_diff"), F("pine_tree_01", "twig_alpha"))
                                : Img.Load(F("fir_tree_01", "twig_diff"), F("fir_tree_01", "twig_alpha"));
            var bark = new Color(0.30f, 0.22f, 0.15f);
            var img = new Img(1024, 2048, new Color(0.2f, 0.25f, 0.12f, 0f));
            for (int row = 0; row < Rows; row++)
            {
                var rng = new System.Random(seed * 31 + (row % 2) * 7);
                float shade = row >= 2 ? 0.62f : 1f;
                float cy = row * 512 + 256;
                var a = new Vector2(4, cy);
                var b = new Vector2(1010, cy + (float)(rng.NextDouble() - 0.5) * 40f);
                img.Line(a, b, 14f, 3f, bark * shade);
                int n = kind == 1 ? 16 : kind == 2 ? 22 : 30;
                for (int k = 0; k < n; k++)
                {
                    float t = kind == 2 ? 0.45f + 0.55f * (float)rng.NextDouble()
                                        : 0.06f + 0.94f * (k + (float)rng.NextDouble()) / n;
                    var p = Vector2.Lerp(a, b, t);
                    int side = (k % 2 == 0) ? 1 : -1;
                    float spread = kind == 2 ? 70f : 50f + 15f * (float)rng.NextDouble();
                    float ang = side * spread * Mathf.Deg2Rad + (float)(rng.NextDouble() - 0.5) * 0.3f;
                    // Rameaux plus longs au milieu de la branche, plus courts au bout.
                    float len = (kind == 2 ? 300f : 230f) * (0.55f + 0.6f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.25f + t * 0.8f)));
                    len *= 0.8f + 0.4f * (float)rng.NextDouble();
                    // On reste dans la bande (pas de rameau coupé net par le bord).
                    float maxLen = (240f) / Mathf.Max(0.2f, Mathf.Abs(Mathf.Sin(ang)));
                    len = Mathf.Min(len, maxLen, (1020f - p.x) / Mathf.Max(0.25f, Mathf.Cos(ang)));
                    var tw = kind == 2 ? PineTwig : FirTwigs[rng.Next(FirTwigs.Length)];
                    float sh = shade * (0.8f + 0.25f * (float)rng.NextDouble());
                    img.Stamp(src, tw, p, ang, len, sh, null, rng.NextDouble() < 0.5);
                }
                // Bourgeon terminal : un rameau dans l'axe au bout de la branche.
                var tip = kind == 2 ? PineTwig : FirTwigs[0];
                img.Stamp(src, tip, Vector2.Lerp(a, b, 0.78f), Mathf.Atan2(b.y - a.y, b.x - a.x), 210f, shade);
            }
            img.Dilate();
            return img;
        }

        /// <summary>Atlas 1024×1024 de 4 bouquets de feuilles 512×512 (2 variantes × claire / sombre).</summary>
        public static Img LeafClusters(int seed)
        {
            var src = Img.Load(F("tree_small_02", "leaves_diff"), F("tree_small_02", "leaves_alpha"));
            var img = new Img(1024, 1024, new Color(0.2f, 0.3f, 0.1f, 0f));
            var twig = new Color(0.28f, 0.22f, 0.16f);
            for (int tile = 0; tile < 4; tile++)
            {
                var rng = new System.Random(seed * 17 + (tile % 2) * 5);
                float shade = tile >= 2 ? 0.6f : 1f;
                var c = new Vector2((tile % 2) * 512 + 256, (tile / 2) * 512 + 256);
                // Quelques rameaux qui partent du centre-bas.
                for (int k = 0; k < 5; k++)
                {
                    float an = Mathf.Lerp(0.5f, 2.6f, k / 4f);
                    img.Line(c + new Vector2(0, -150), c + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * 200f, 6f, 2f, twig * shade);
                }
                for (int k = 0; k < 110; k++)
                {
                    // Point dans un disque (plus dense au centre), feuille orientée vers l'extérieur.
                    float rr = Mathf.Sqrt((float)rng.NextDouble()) * 190f;
                    float th = (float)rng.NextDouble() * Mathf.PI * 2f;
                    var p = c + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * rr;
                    float ang = th + (float)(rng.NextDouble() - 0.5) * 1.6f;
                    float len = 70f + 40f * (float)rng.NextDouble();
                    var tint = new Color(0.9f + 0.2f * (float)rng.NextDouble(), 1f, 0.85f + 0.2f * (float)rng.NextDouble());
                    img.Stamp(src, Leaves[rng.Next(Leaves.Length)], p, ang, len, shade * (0.7f + 0.35f * (float)rng.NextDouble()), tint);
                }
            }
            img.Dilate();
            return img;
        }
    }
}
