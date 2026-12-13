using System.Collections.Generic;
using UnityEngine;

// Matériaux URP/Lit et textures procédurales (tissu, sangles, écran du vario).
// Aucune image externe : tout est calculé ici, à la première demande, puis mis en cache.
namespace ChMickair.Game.Glider
{
    public static class GliderMaterials
    {
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        /// <summary>Textures de tissu des voiles, par design (v20) : une seule par modèle+coloris.</summary>
        static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        static Texture2D _weave, _webbing, _leather, _noiseN, _quilt, _wrinkle;

        static bool _quitHooked;

        /// <summary>Libère les matériaux et textures en cache à la fermeture du jeu (v20). Les caches restent valides pendant
        /// la partie : une voile détruite ne libère pas le tissu partagé de son design.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void HookQuit()
        {
            if (_quitHooked) return;
            _quitHooked = true;
            Application.quitting += ReleaseAll;
        }

        public static void ReleaseAll()
        {
            foreach (var m in Cache.Values) Kill(m);
            foreach (var t in Textures.Values) Kill(t);
            foreach (var t in new[] { _weave, _webbing, _leather, _noiseN, _quilt, _wrinkle }) Kill(t);
            Cache.Clear();
            Textures.Clear();
            _weave = _webbing = _leather = _noiseN = _quilt = _wrinkle = null;
        }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        /// <summary>Texture de tissu d'un design (v20) : créée une fois, puis partagée par toutes les voiles de ce design.</summary>
        public static Texture2D FabricTexture(string key, System.Func<Texture2D> make)
        {
            if (Textures.TryGetValue(key, out var t) && t != null) return t;
            t = make();
            Textures[key] = t;
            return t;
        }

        /// <summary>Matériau de l'écran du vario (v20) : la texture n'est dessinée qu'à la première demande ; ensuite le
        /// matériau du cache est rendu sans nouvelle texture.</summary>
        public static Material VarioScreenMaterial(float vario, int alt, int gs, float emission)
        {
            if (Cache.TryGetValue("VarioScreen", out var m) && m != null) return m;
            return Emissive("VarioScreen", VarioScreen(vario, alt, gs), emission);
        }

        static int _screenVario = int.MinValue, _screenAlt = int.MinValue, _screenGs = int.MinValue;

        /// <summary>v26 : écran des instruments portés (vario de sellette et de poignet, GPS, anémomètre) : les valeurs
        /// affichées sont celles du vol, en direct (vario en 0,1 m/s, altitude en m, vitesse sol en km/h). La texture n'est
        /// refaite que quand une valeur affichée change ; l'ancienne est libérée.</summary>
        public static void SetVarioScreen(float vario, float altM, float groundKmh)
        {
            if (!Cache.TryGetValue("VarioScreen", out var m) || m == null) return;
            int v10 = Mathf.RoundToInt(vario * 10f);
            int alt = Mathf.Clamp(Mathf.RoundToInt(altM), 0, 9999);
            int gs = Mathf.Clamp(Mathf.RoundToInt(groundKmh), 0, 99);
            if (v10 == _screenVario && alt == _screenAlt && gs == _screenGs) return;
            _screenVario = v10; _screenAlt = alt; _screenGs = gs;
            var old = m.GetTexture("_BaseMap");
            var tex = VarioScreen(v10 / 10f, alt, gs);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_EmissionMap", tex);
            if (old != null && old != tex) Object.Destroy(old);
        }

        public static Shader LitShader()
        {
            var s = Shader.Find("Universal Render Pipeline/Lit");
            return s != null ? s : Shader.Find("Standard");
        }

        /// <summary>Matériau URP/Lit. normal : 0 aucune, 1 tissage fin, 2 sangle, 3 cuir/grain,
        /// 4 rembourrage matelassé (coutures), 5 tissu froissé (plis + tissage).</summary>
        public static Material Lit(string key, Color color, float smoothness, float metallic = 0f,
                                   int normal = 0, float normalTiling = 20f, float normalStrength = 1f, bool doubleSided = false)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader()) { name = "Glider_" + key };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_SpecularHighlights", 1f);
            if (normal > 0)
            {
                var tex = normal == 1 ? Weave() : normal == 2 ? Webbing() : normal == 3 ? Leather() : normal == 4 ? Quilt() : Wrinkle();
                m.SetTexture("_BumpMap", tex);
                m.SetTextureScale("_BumpMap", new Vector2(normalTiling, normalTiling));
                m.SetTextureScale("_BaseMap", new Vector2(normalTiling, normalTiling));
                m.SetFloat("_BumpScale", normalStrength);
                m.EnableKeyword("_NORMALMAP");
            }
            if (doubleSided) SetDoubleSided(m);
            Cache[key] = m;
            return m;
        }

        public static void SetDoubleSided(Material m)
        {
            m.SetFloat("_Cull", 0f);
            if (m.HasProperty("_RenderFace")) m.SetFloat("_RenderFace", 0f);
            m.doubleSidedGI = true;
        }

        public static Material Textured(string key, Texture2D tex, float smoothness, bool doubleSided)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader()) { name = "Glider_" + key };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            if (doubleSided) SetDoubleSided(m);
            Cache[key] = m;
            return m;
        }

        /// <summary>Tissu de voile : texture, double face, légère émission qui imite la lumière
        /// transmise à travers le nylon (une voile vue de dessous, à contre-jour, est lumineuse).</summary>
        public static Material Fabric(string key, Texture2D tex, float smoothness, float translucency)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = Textured(key, tex, smoothness, true);
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", new Color(translucency, translucency, translucency));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        /// <summary>Tissu de voile : shader ChMickair/Canopy (double face, transmission, enveloppement diffus,
        /// ondulation). Repli sur le tissu Lit si le shader n'est pas disponible.</summary>
        public static Material Canopy(string key, Texture2D tex, float smoothness, float translucency, float ripple, bool inside = false)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            var sh = Shader.Find("ChMickair/Canopy");
            if (sh == null) return Fabric(key, tex, smoothness, translucency);
            m = new Material(sh) { name = "Glider_" + key };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smooth", smoothness);
            m.SetFloat("_Translucency", translucency);
            m.SetFloat("_Ripple", inside ? 0f : ripple);
            // Grain et plis du tissu : normale procédurale (fins plis) ; intensité de base + plis des colonnes fermées.
            m.SetTexture("_NormalMap", Wrinkle());
            m.SetFloat("_NormalScale", 5f);
            m.SetFloat("_NormalStrength", inside ? 0.1f : 0.30f);
            m.SetFloat("_CrumpleNormal", inside ? 0f : 0.9f);
            m.SetFloat("_Wrap", inside ? 0.2f : 0.4f);
            m.SetFloat("_Ambient", inside ? 0.45f : 1f);
            m.enableInstancing = false;
            Cache[key] = m;
            return m;
        }

        public static Material Emissive(string key, Texture2D tex, float emission)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader()) { name = "Glider_" + key };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.55f);
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", Color.white * emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            Cache[key] = m;
            return m;
        }

        // ------------------------------------------------------------------
        // Textures procédurales
        // ------------------------------------------------------------------

        static Texture2D NewNormal(int size, string name)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
        }

        /// <summary>Hauteur → normale (encodage compatible RGB et « AG » : R = x, G = y, B = z, A = 1).</summary>
        static void HeightToNormal(Texture2D t, float[] h, int n, float strength)
        {
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = h[y * n + (x + 1) % n] - h[y * n + (x + n - 1) % n];
                float dy = h[((y + 1) % n) * n + x] - h[((y + n - 1) % n) * n + x];
                var nn = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                px[y * n + x] = new Color32((byte)((nn.x * 0.5f + 0.5f) * 255), (byte)((nn.y * 0.5f + 0.5f) * 255),
                                            (byte)((nn.z * 0.5f + 0.5f) * 255), 255);
            }
            t.SetPixels32(px);
            t.Apply(true, false);
        }

        /// <summary>Tissage toile (veste, pantalon, sellette).</summary>
        public static Texture2D Weave()
        {
            if (_weave != null) return _weave;
            const int n = 128;
            var h = new float[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n * 16f * Mathf.PI, v = y / (float)n * 16f * Mathf.PI;
                float warp = Mathf.Sin(u) * 0.5f + 0.5f, weft = Mathf.Sin(v) * 0.5f + 0.5f;
                bool over = ((x / 8) + (y / 8)) % 2 == 0;
                h[y * n + x] = over ? warp * 0.8f + weft * 0.2f : weft * 0.8f + warp * 0.2f;
            }
            _weave = NewNormal(n, "Weave_N");
            HeightToNormal(_weave, h, n, 2.2f);
            return _weave;
        }

        /// <summary>Sangle tissée (élévateurs, sangles de sellette) : côtes longitudinales.</summary>
        public static Texture2D Webbing()
        {
            if (_webbing != null) return _webbing;
            const int n = 64;
            var h = new float[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                h[y * n + x] = Mathf.Abs(Mathf.Sin(x / (float)n * 12f * Mathf.PI)) * 0.8f + ((y % 4 < 2) ? 0.2f : 0f);
            _webbing = NewNormal(n, "Webbing_N");
            HeightToNormal(_webbing, h, n, 3f);
            return _webbing;
        }

        /// <summary>Grain irrégulier (cuir des chaussures, gants, coque du casque).</summary>
        public static Texture2D Leather()
        {
            if (_leather != null) return _leather;
            const int n = 128;
            var h = new float[n * n];
            var rng = new System.Random(7);
            var pts = new Vector2[40];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x / (float)n, y / (float)n);
                float d1 = 9f, d2 = 9f;
                foreach (var q in pts)
                {
                    var d = p - q;
                    d.x -= Mathf.Round(d.x);
                    d.y -= Mathf.Round(d.y);
                    float dd = d.magnitude;
                    if (dd < d1) { d2 = d1; d1 = dd; }
                    else if (dd < d2) d2 = dd;
                }
                h[y * n + x] = Mathf.Clamp01((d2 - d1) * 12f);
            }
            _leather = NewNormal(n, "Leather_N");
            HeightToNormal(_leather, h, n, 1.5f);
            return _leather;
        }

        /// <summary>Rembourrage matelassé : losanges bombés, coutures piquées en creux.</summary>
        public static Texture2D Quilt()
        {
            if (_quilt != null) return _quilt;
            const int n = 256;
            var h = new float[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                // deux familles de coutures en diagonale → losanges
                float a = (u + v) * 2f, b = (u - v + 1f) * 2f;
                float da = Mathf.Abs(a - Mathf.Round(a)), db = Mathf.Abs(b - Mathf.Round(b));
                float d = Mathf.Min(da, db);
                float puff = Mathf.Sqrt(Mathf.Clamp01(d * 2f));
                float stitch = ((x + y) / 3) % 2 == 0 && d < 0.012f ? -0.15f : 0f;
                h[y * n + x] = puff + stitch + 0.03f * Mathf.Sin(x * 1.7f) * Mathf.Sin(y * 1.3f);
            }
            _quilt = NewNormal(n, "Quilt_N");
            HeightToNormal(_quilt, h, n, 6f);
            return _quilt;
        }

        /// <summary>Tissu technique : plis doux à grande échelle + tissage fin.</summary>
        public static Texture2D Wrinkle()
        {
            if (_wrinkle != null) return _wrinkle;
            const int n = 256;
            var h = new float[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                float folds = Tile(u, v * 0.5f + 0.1f * Mathf.Sin(u * 6.283f), 4f) * 1.2f + Tile(u + 0.3f, v, 8f) * 0.5f;
                float weave = (Mathf.Sin(x * 1.5708f) + Mathf.Sin(y * 1.5708f)) * 0.012f;
                h[y * n + x] = folds + weave;
            }
            _wrinkle = NewNormal(n, "Wrinkle_N");
            HeightToNormal(_wrinkle, h, n, 9f);
            return _wrinkle;
        }

        /// <summary>Herbe/terre du sol des captures (couleur, bruit à plusieurs échelles).</summary>
        public static Texture2D GroundAlbedo()
        {
            const int n = 512;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Ground", anisoLevel = 8 };
            var px = new Color[n * n];
            var a = new Color(0.20f, 0.30f, 0.10f);
            var b = new Color(0.36f, 0.42f, 0.16f);
            var c = new Color(0.40f, 0.34f, 0.22f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                float f = Tile(u, v, 4f) * 0.5f + Tile(u, v, 16f) * 0.3f + Tile(u, v, 64f) * 0.2f;
                float g = Tile(u + 0.37f, v + 0.11f, 8f);
                var col = Color.Lerp(a, b, f);
                col = Color.Lerp(col, c, Mathf.SmoothStep(0.62f, 0.8f, g) * 0.6f);
                px[y * n + x] = col;
            }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        // Bruit de valeur périodique (tuile 1×1).
        static float Tile(float u, float v, float freq)
        {
            float x = u * freq, y = v * freq;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int p = Mathf.RoundToInt(freq);
            float h00 = Hash(xi % p, yi % p), h10 = Hash((xi + 1) % p, yi % p);
            float h01 = Hash(xi % p, (yi + 1) % p), h11 = Hash((xi + 1) % p, (yi + 1) % p);
            return Mathf.Lerp(Mathf.Lerp(h00, h10, fx), Mathf.Lerp(h01, h11, fx), fy);
        }

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h & 0xFFFF) / 65535f;
        }

        // ------------------------------------------------------------------
        // Écran du vario (afficheur « e-ink » dessiné en segments)
        // ------------------------------------------------------------------

        // v28 : texture et tampon de pixels de l'écran du vario, réutilisés d'un rendu à l'autre (un nouvel écran de 256 × 160
        // avec mipmaps et un tableau de 655 Ko à chaque changement de valeur faisait ~175 Ko d'allocations par image en vol).
        static Texture2D _varioTex;
        static Color[] _varioPx;

        public static Texture2D VarioScreen(float vario, int alt, int gs)
        {
            const int w = 256, h = 160;
            if (_varioTex == null) _varioTex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "VarioScreen", wrapMode = TextureWrapMode.Clamp };
            var t = _varioTex;
            var paper = new Color(0.80f, 0.82f, 0.77f);
            var ink = new Color(0.08f, 0.09f, 0.09f);
            _varioPx ??= new Color[w * h];
            var px = _varioPx;
            for (int i = 0; i < px.Length; i++) px[i] = paper;
            void Rect(int x0, int y0, int x1, int y1)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++) px[y * w + x] = ink;
            }
            // 7 segments : a b c d e f g
            int[] segs = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };
            void Digit(int x, int y, int d, int s)   // s = taille de segment, y = bas
            {
                int m = segs[d], th = Mathf.Max(2, s / 4);
                if ((m & 1) != 0) Rect(x, y + 2 * s, x + s, y + 2 * s + th);         // a (haut)
                if ((m & 2) != 0) Rect(x + s - th, y + s, x + s, y + 2 * s);         // b
                if ((m & 4) != 0) Rect(x + s - th, y, x + s, y + s);                 // c
                if ((m & 8) != 0) Rect(x, y, x + s, y + th);                         // d (bas)
                if ((m & 16) != 0) Rect(x, y, x + th, y + s);                        // e
                if ((m & 32) != 0) Rect(x, y + s, x + th, y + 2 * s);                // f
                if ((m & 64) != 0) Rect(x, y + s - th / 2, x + s, y + s + th - th / 2); // g
            }
            void Number(int x, int y, int value, int s, int digits)
            {
                for (int i = digits - 1; i >= 0; i--)
                {
                    Digit(x + i * (s + s / 2), y, value % 10, s);
                    value /= 10;
                    if (value == 0 && i > 0 && digits > 1) { digits = 0; break; }
                }
            }
            // gros vario : signe, unités, virgule, dixième
            int v10 = Mathf.RoundToInt(Mathf.Abs(vario) * 10f);
            Rect(14, 100, 44, 106);
            if (vario >= 0f) Rect(26, 88, 32, 118);
            Digit(60, 76, (v10 / 10) % 10, 26);
            Rect(94, 76, 100, 82);
            Digit(108, 76, v10 % 10, 26);
            // barres d'historique
            for (int i = 0; i < 30; i++)
            {
                float k = Mathf.Sin(i * 0.7f) * 0.5f + Mathf.Sin(i * 0.23f + 1f) * 0.6f;
                int hh = Mathf.RoundToInt(Mathf.Abs(k) * 12f) + 1;
                int x = 150 + i * 3;
                if (k > 0) Rect(x, 100, x + 2, 100 + hh); else Rect(x, 100 - hh, x + 2, 100);
            }
            Rect(8, 60, w - 8, 62);
            Rect(8, 140, w - 8, 141);
            // ALT, GS
            Number(14, 18, alt, 14, 4);
            Number(150, 18, gs, 14, 2);
            Rect(220, 146, 244, 154);   // batterie
            t.SetPixels(px);
            t.Apply(true, false);   // lisible : la texture est réutilisée au rendu suivant
            return t;
        }
    }
}
