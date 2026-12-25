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
            foreach (var t in new[] { _weave, _webbing, _leather, _noiseN, _quilt, _wrinkle, _bodyN, _torsoN, _torsoA, _webA, _webN }) Kill(t);
            Cache.Clear();
            Textures.Clear();
            _weave = _webbing = _leather = _noiseN = _quilt = _wrinkle = null;
            _bodyN = _torsoN = _torsoA = _webA = _webN = null;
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
            bool bar = PushHistory(vario);
            if (!bar && v10 == _screenVario && alt == _screenAlt && gs == _screenGs) return;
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
            t.SetPixels32(NormalPixels(h, n, strength));
            t.Apply(true, false);
        }

        /// <summary>Normales d'un relief périodique (calcul pur : utilisable sur un autre fil).</summary>
        static Color32[] NormalPixels(float[] h, int n, float strength)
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
            return px;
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

        // Historique vrai du vario : une valeur par seconde de vol, sur la dernière demi-minute.
        const int HistoryN = 30;
        static readonly float[] _history = new float[HistoryN];
        static float _historyNext, _historySum;
        static int _historyCount;

        /// <summary>Note le vario du vol (appelé à chaque image) ; vrai quand une nouvelle barre s'ajoute à l'historique.</summary>
        static bool PushHistory(float vario)
        {
            float now = Time.time;
            if (now + 5f < _historyNext || now > _historyNext + 5f) { System.Array.Clear(_history, 0, HistoryN); _historyNext = now + 1f; _historySum = 0f; _historyCount = 0; }
            _historySum += vario; _historyCount++;
            if (now < _historyNext) return false;
            System.Array.Copy(_history, 1, _history, 0, HistoryN - 1);
            _history[HistoryN - 1] = _historySum / _historyCount;
            _historySum = 0f; _historyCount = 0; _historyNext = now + 1f;
            return true;
        }

        // Petites lettres 3 × 5 (unités et intitulés de l'écran), une ligne = 3 bits, de haut en bas.
        static int Glyph(char c) => c switch
        {
            'A' => 0b010_101_111_101_101, 'L' => 0b100_100_100_100_111, 'T' => 0b111_010_010_010_010, 'M' => 0b101_111_111_101_101, 'S' => 0b111_100_111_001_111,
            'K' => 0b101_110_100_110_101, 'H' => 0b101_101_111_101_101, '/' => 0b001_001_010_100_100, 'V' => 0b101_101_101_101_010, 'I' => 0b111_010_010_010_111,
            'R' => 0b110_101_110_101_101, 'O' => 0b111_101_101_101_111, _ => 0,
        };

        /// <summary>Écran « encre électronique » : gros vario signé, historique réel des 30 dernières secondes, altitude et vitesse sol, avec leurs unités.</summary>
        public static Texture2D VarioScreen(float vario, int alt, int gs)
        {
            const int w = 384, h = 256;
            if (_varioTex == null) _varioTex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "VarioScreen", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var t = _varioTex;
            var paper = new Color(0.84f, 0.86f, 0.80f);
            var ink = new Color(0.05f, 0.06f, 0.06f);
            _varioPx ??= new Color[w * h];
            var px = _varioPx;
            for (int i = 0; i < px.Length; i++) px[i] = paper;
            void Rect(int x0, int y0, int x1, int y1)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++) px[y * w + x] = ink;
            }
            int[] segs = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };
            void Digit(int x, int y, int d, int s, int th)   // s = taille de segment, y = bas
            {
                int m = segs[d];
                if ((m & 1) != 0) Rect(x, y + 2 * s - th, x + s, y + 2 * s);
                if ((m & 2) != 0) Rect(x + s - th, y + s, x + s, y + 2 * s);
                if ((m & 4) != 0) Rect(x + s - th, y, x + s, y + s);
                if ((m & 8) != 0) Rect(x, y, x + s, y + th);
                if ((m & 16) != 0) Rect(x, y, x + th, y + s);
                if ((m & 32) != 0) Rect(x, y + s, x + th, y + 2 * s);
                if ((m & 64) != 0) Rect(x, y + s - th / 2, x + s, y + s + th - th / 2);
            }
            void Number(int right, int y, int value, int s, int th)   // aligné à droite
            {
                int x = right - s;
                do { Digit(x, y, value % 10, s, th); value /= 10; x -= s + s * 2 / 5; } while (value > 0);
            }
            void Text(int x, int y, string txt, int k)
            {
                foreach (char c in txt)
                {
                    int g = Glyph(c);
                    for (int row = 0; row < 5; row++) for (int col = 0; col < 3; col++)
                        if ((g >> (14 - row * 3 - col) & 1) != 0) Rect(x + col * k, y + (4 - row) * k, x + (col + 1) * k, y + (5 - row) * k);
                    x += 4 * k;
                }
            }
            // Gros vario : signe, unités, virgule, dixième.
            int v10 = Mathf.Min(199, Mathf.RoundToInt(Mathf.Abs(vario) * 10f));
            const int vy = 118;
            Rect(14, vy + 44, 46, vy + 54);
            if (vario >= 0f) Rect(25, vy + 33, 35, vy + 65);
            if (v10 >= 100) Rect(56, vy, 66, vy + 98);
            Digit(76, vy, (v10 / 10) % 10, 49, 11);
            Rect(134, vy, 145, vy + 11);
            Digit(154, vy, v10 % 10, 49, 11);
            Text(214, vy, "M/S", 5);
            // Historique : montée au-dessus de la ligne, descente au-dessous.
            const int hx = 214, hy = 184;
            Rect(hx, hy, hx + 5 * HistoryN, hy + 1);
            for (int i = 0; i < HistoryN; i++)
            {
                int hh = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(_history[i]) * 9f), 0, 34);
                if (hh == 0) continue;
                if (_history[i] > 0) Rect(hx + i * 5, hy, hx + i * 5 + 4, hy + hh); else Rect(hx + i * 5, hy - hh, hx + i * 5 + 4, hy);
            }
            Rect(10, 100, w - 10, 103);
            Text(14, 76, "ALT", 4); Number(168, 14, alt, 27, 7); Text(174, 14, "M", 4);
            Text(214, 76, "KM/H", 4); Number(330, 14, gs, 27, 7);
            Rect(344, 80, 370, 92); Rect(370, 83, 373, 89);   // batterie
            for (int i = 0; i < w; i++) { px[i] = px[(h - 1) * w + i] = ink; }
            for (int j = 0; j < h; j++) { px[j * w] = px[j * w + w - 1] = ink; }
            t.SetPixels(px);
            t.Apply(true, false);   // lisible : la texture est réutilisée au rendu suivant
            return t;
        }

        // ------------------------------------------------------------------
        // Matières de la vue pilote (lot 3) : vues à quelques dizaines de centimètres
        // ------------------------------------------------------------------

        static Texture2D _bodyN, _torsoN, _torsoA, _webA, _webN;

        static float Folds(float u, float v)
        {
            // Plis d'un tissu porté : ondes tordues par un bruit, en crêtes douces, à deux échelles.
            float w1 = Tile(u, v, 3f) - 0.5f, w2 = Tile(u + 0.37f, v + 0.21f, 5f) - 0.5f;
            float a = Mathf.Sin((v * 4f + w1 * 2.6f) * Mathf.PI), b = Mathf.Sin((u * 3f + v * 2f + w2 * 2.4f) * Mathf.PI);
            return 0.55f * (1f - a * a) * Tile(u + 0.11f, v, 4f) + 0.35f * (1f - b * b) * Tile(u, v + 0.53f, 6f) + 0.25f * Tile(u, v, 9f);
        }

        sealed class FpPixels { public Color32[] Body, TorsoN, TorsoA; }
        const int BodyN = 1024, BodyRep = 4, TorsoN = 1024;
        static System.Threading.Tasks.Task<FpPixels> _fpTask;
        static FpPixels _fpPixels;

        /// <summary>Prépare les matières de la vue pilote sur d'autres fils, dès le chargement (≈ 1,7 s de calcul) : le premier passage en vue pilote ne marque pas d'arrêt.</summary>
        public static void PrewarmFirstPerson()
        {
            if (_fpTask != null || _fpPixels != null || _torsoN != null) return;
#if !UNITY_WEBGL || UNITY_EDITOR
            _fpTask = System.Threading.Tasks.Task.Run(ComputeFp);
#endif
        }

        static FpPixels Fp()
        {
            if (_fpPixels == null) { _fpPixels = _fpTask != null ? _fpTask.Result : ComputeFp(); _fpTask = null; }
            return _fpPixels;
        }

        static void Rows(int n, System.Action<int> row)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            for (int y = 0; y < n; y++) row(y);
#else
            System.Threading.Tasks.Parallel.For(0, n, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, row);
#endif
        }

        static FpPixels ComputeFp()
        {
            var o = new FpPixels();
            // Plis du corps : une tuile, recopiée.
            int tile = BodyN / BodyRep;
            var one = new float[tile * tile];
            Rows(tile, y => { for (int x = 0; x < tile; x++) one[y * tile + x] = Folds(x / (float)tile, y / (float)tile); });
            var px = NormalPixels(one, tile, 9f);
            o.Body = new Color32[BodyN * BodyN];
            for (int y = 0; y < BodyN; y++) for (int x = 0; x < BodyN; x++) o.Body[y * BodyN + x] = px[(y % tile) * tile + x % tile];
            ComputeTorso(o);
            return o;
        }

        /// <summary>Relief du corps du modèle en vue pilote (manches, pantalon) : plis répétés sur l'atlas.</summary>
        public static Texture2D BodyFoldsNormal()
        {
            if (_bodyN != null) return _bodyN;
            _bodyN = NewNormal(BodyN, "BodyFolds_N");
            _bodyN.SetPixels32(Fp().Body);
            _bodyN.Apply(true, false);
            return _bodyN;
        }

        /// <summary>Buste de la vue pilote (1 tuile = tout le buste ; u : tour du corps, devant en 0,75 ; v : de la taille au cou) : plis, coutures piquées, tissu ripstop.
        /// La couleur assombrit les creux, les coutures et le tissu sous les bretelles ; elle se multiplie par la couleur de la veste.</summary>
        public static void TorsoCloth(out Texture2D albedo, out Texture2D normal)
        {
            if (_torsoN == null || _torsoA == null)
            {
                var p = Fp();
                _torsoN = NewNormal(TorsoN, "TorsoCloth_N");
                _torsoN.SetPixels32(p.TorsoN); _torsoN.Apply(true, false);
                _torsoA = new Texture2D(TorsoN, TorsoN, TextureFormat.RGBA32, true) { name = "TorsoCloth", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                _torsoA.SetPixels32(p.TorsoA); _torsoA.Apply(true, false);
                BodyFoldsNormal();
                _fpPixels = null;   // 12 Mo rendus
            }
            albedo = _torsoA; normal = _torsoN;
        }

        static void ComputeTorso(FpPixels o)
        {
            const int n = TorsoN;
            var h = new float[n * n]; var c = new Color32[n * n];
            Rows(n, y => { for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                float folds = Folds(u, v);
                float front = Mathf.Abs(u - 0.75f);                                   // 0 devant, au milieu
                // Coutures : côtés, empiècement de poitrine, ligne des poches.
                float seam = Mathf.Min(Mathf.Abs(Mathf.Abs(u - 0.5f) - 0.5f), Mathf.Abs(u - 0.5f));
                float yoke = Mathf.Abs(v - (0.70f + 0.10f * front));
                float s = Mathf.Min(seam, yoke);
                float groove = Mathf.Exp(-Mathf.Pow(s / 0.0022f, 2f));
                bool stitchLine = Mathf.Abs(s - 0.0075f) < 0.0011f;
                bool stitch = stitchLine && (((x + y) / 7) & 1) == 0;
                float rip = ((x % 14) == 0 || (y % 14) == 0) ? 0.018f : 0f;            // ripstop
                // Le tissu se resserre près de la fermeture et des bretelles.
                float gather = Mathf.Exp(-front / 0.03f) * 0.10f * Mathf.Sin(v * 150f + Tile(u, v, 6f) * 6f);
                h[y * n + x] = folds + gather - 0.10f * groove + rip + (stitch ? 0.03f : 0f);
                float shade = 0.80f + 0.26f * Mathf.Clamp01(folds * 1.5f) - 0.35f * groove + (stitch ? 0.22f : 0f) - rip * 1.5f;
                float strap = Mathf.Exp(-Mathf.Pow((front - 0.135f) / 0.035f, 2f));    // ombre portée des bretelles
                shade *= 1f - 0.28f * strap;
                shade *= Mathf.Lerp(0.80f, 1f, Mathf.Clamp01(v / 0.25f));              // creux de la taille
                byte g = (byte)(Mathf.Clamp01(shade) * 255f);
                c[y * n + x] = new Color32(g, g, g, 255);
            } });
            o.TorsoN = NormalPixels(h, n, 7f);
            o.TorsoA = c;
        }

        /// <summary>Matériau à la tuile unique (couleur × texture, relief) des pièces de la vue pilote.</summary>
        public static Material Cloth(string key, Color color, Texture2D albedo, Texture2D normal, float bump, float smoothness)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader()) { name = "Glider_" + key };
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", albedo);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", bump);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.EnableKeyword("_NORMALMAP");
            Cache[key] = m;
            return m;
        }

        /// <summary>Sangle tissée (élévateurs, bretelles) : armure en chevrons, gris sombre et non noir uni, pour garder du relief à l'ombre.</summary>
        public static Material WebbingMaterial()
        {
            if (Cache.TryGetValue("Webbing", out var m) && m != null) return m;
            const int n = 128;
            var c = new Color32[n * n]; var h = new float[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int px = x % 16, py = y % 16;
                float chevron = Mathf.Abs(((px < 8 ? px : 16 - px) + py) % 8 - 4) / 4f;
                float k = 0.62f + 0.38f * chevron;
                h[y * n + x] = chevron * 0.6f + 0.2f * Mathf.Sin(x * Mathf.PI / 4f);
                byte g = (byte)(k * 255f);
                c[y * n + x] = new Color32(g, g, g, 255);
            }
            _webA = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "WebbingCloth", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            _webA.SetPixels32(c); _webA.Apply(true, false);
            _webN = NewNormal(n, "WebbingCloth_N");
            HeightToNormal(_webN, h, n, 2.2f);
            m = Cloth("Webbing", new Color(0.085f, 0.088f, 0.098f), _webA, _webN, 0.8f, 0.22f);
            m.SetTextureScale("_BaseMap", new Vector2(3f, 5f));
            m.SetTextureScale("_BumpMap", new Vector2(3f, 5f));
            return m;
        }
    }
}
