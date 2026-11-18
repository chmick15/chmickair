using System.Collections.Generic;
using System.IO;
using ChMickair.Game.Buildings;
using UnityEditor;
using UnityEngine;

// Matériaux des villages (URP/Lit) : un matériau par BMat.
//
// Explication
// -----------
// Les textures viennent des téléchargements CC0 (tools/fetch_assets_buildings.sh) :
// couleur, normale (OpenGL) et occlusion. Le motif est fixé par le matériau en
// mètres (les UV des bâtiments sont en mètres : une planche fait la même taille
// partout). Les matériaux sans texture (verre, peinture, acier, eau) sont
// procéduraux : une couleur et une rugosité. Le panneau « NAVETTE » reçoit une
// texture écrite ici même, en police pixel 5 × 7 (aucune police système requise).
namespace ChMickair.EditorTools
{
    public static class VillageMaterials
    {
        public const string MatDir = "Assets/Generated/Villages/Materials";
        public const string TexDir = "Assets/Generated/Villages/Textures";

        struct Spec
        {
            public string Tex;       // dossier PolyHaven (null = procédural)
            public float Tile;       // taille d'un motif (m)
            public Color Tint;
            public float Smooth, Metal;
        }

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        static readonly Dictionary<BMat, Spec> Specs = new Dictionary<BMat, Spec>
        {
            [BMat.Stone]         = new Spec { Tex = "castle_wall_slates", Tile = 2.2f, Tint = C(0.92f, 0.9f, 0.86f), Smooth = 0.10f },
            [BMat.Plaster]       = new Spec { Tex = "white_plaster_02", Tile = 3.5f, Tint = C(1.0f, 0.97f, 0.9f), Smooth = 0.06f },
            [BMat.WoodH]         = new Spec { Tex = "planks_brown_10", Tile = 2.4f, Tint = C(0.95f, 0.85f, 0.72f), Smooth = 0.18f },
            [BMat.WoodH2]        = new Spec { Tex = "weathered_planks", Tile = 2.2f, Tint = C(0.82f, 0.8f, 0.76f), Smooth = 0.12f },
            [BMat.WoodV]         = new Spec { Tex = "weathered_planks", Tile = 1.4f, Tint = C(0.9f, 0.88f, 0.84f), Smooth = 0.12f },
            [BMat.Beam]          = new Spec { Tex = "rough_wood", Tile = 1.6f, Tint = C(0.85f, 0.78f, 0.68f), Smooth = 0.14f },
            [BMat.RoofSlate]     = new Spec { Tex = "roof_slates_02", Tile = 1.3f, Tint = C(0.9f, 0.9f, 0.9f), Smooth = 0.3f },
            [BMat.RoofMetal]     = new Spec { Tex = "box_profile_metal_sheet", Tile = 1.1f, Tint = C(0.75f, 0.8f, 0.82f), Smooth = 0.4f, Metal = 0.6f },
            [BMat.RoofRed]       = new Spec { Tex = "roof_slates_02", Tile = 1.3f, Tint = C(0.7f, 0.28f, 0.2f), Smooth = 0.3f },
            [BMat.Tin]           = new Spec { Tex = "box_profile_metal_sheet", Tile = 1.1f, Tint = C(0.42f, 0.6f, 0.56f), Smooth = 0.25f, Metal = 0.1f },
            [BMat.MetalGrey]     = new Spec { Tex = "green_metal_rust", Tile = 1.2f, Tint = C(0.55f, 0.58f, 0.57f), Smooth = 0.3f, Metal = 0.35f },
            [BMat.Concrete]      = new Spec { Tex = "concrete_wall_008", Tile = 3.0f, Tint = C(0.9f, 0.89f, 0.87f), Smooth = 0.08f },
            [BMat.ShutterGreen]  = new Spec { Tex = "weathered_planks", Tile = 1.4f, Tint = C(0.2f, 0.36f, 0.26f), Smooth = 0.2f },
            [BMat.ShutterRed]    = new Spec { Tex = "weathered_planks", Tile = 1.4f, Tint = C(0.6f, 0.2f, 0.16f), Smooth = 0.2f },
            [BMat.ShutterNatural] = new Spec { Tex = "rough_wood", Tile = 1.4f, Tint = C(1.0f, 0.9f, 0.75f), Smooth = 0.14f },
            // Procéduraux.
            [BMat.Glass]         = new Spec { Tint = C(0.13f, 0.19f, 0.23f), Smooth = 0.9f },
            [BMat.Frame]         = new Spec { Tint = C(0.9f, 0.88f, 0.82f), Smooth = 0.35f },
            [BMat.Steel]         = new Spec { Tint = C(0.55f, 0.57f, 0.6f), Smooth = 0.5f, Metal = 0.9f },
            [BMat.Yellow]        = new Spec { Tint = C(0.95f, 0.74f, 0.05f), Smooth = 0.25f },
            [BMat.Red]           = new Spec { Tint = C(0.78f, 0.12f, 0.1f), Smooth = 0.3f },
            [BMat.White]         = new Spec { Tint = C(0.93f, 0.93f, 0.9f), Smooth = 0.3f },
            [BMat.Dark]          = new Spec { Tint = C(0.12f, 0.12f, 0.13f), Smooth = 0.3f },
            [BMat.Water]         = new Spec { Tint = C(0.1f, 0.26f, 0.32f), Smooth = 0.92f },
            [BMat.Sign]          = new Spec { Tint = C(1f, 1f, 1f), Smooth = 0.3f },
            [BMat.SignCable]     = new Spec { Tint = C(1f, 1f, 1f), Smooth = 0.3f },
        };

        /// <summary>Crée (ou met à jour) les matériaux et renvoie la table BMat → Material.</summary>
        public static Dictionary<BMat, Material> Build()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(TexDir);
            var sign = MakeSignTexture();
            var cableSign = MakeTextTexture("telepherique_panneau", new[] { "TELEPHERIQUE", "SAINT-AILE <> CUMULUS", "ENTREE : FORFAIT REQUIS" });
            var table = new Dictionary<BMat, Material>();
            foreach (BMat m in System.Enum.GetValues(typeof(BMat)))
            {
                if (m == BMat.Count) continue;
                table[m] = Make(m, m == BMat.Sign ? sign : m == BMat.SignCable ? cableSign : null);
            }
            AssetDatabase.SaveAssets();
            return table;
        }

        static Material Make(BMat m, Texture2D signTex)
        {
            string path = $"{MatDir}/{m}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = m.ToString() };
                AssetDatabase.CreateAsset(mat, path);
            }
            var s = Specs[m];
            mat.SetColor("_BaseColor", s.Tint);
            mat.SetFloat("_Smoothness", s.Smooth);
            mat.SetFloat("_Metallic", s.Metal);
            mat.SetTexture("_BaseMap", null);
            mat.SetTexture("_BumpMap", null);
            mat.SetTexture("_OcclusionMap", null);
            mat.DisableKeyword("_NORMALMAP");
            if ((m == BMat.Sign || m == BMat.SignCable) && signTex != null)
            {
                mat.SetTexture("_BaseMap", signTex);
                mat.SetTextureScale("_BaseMap", Vector2.one);
            }
            else if (s.Tex != null)
            {
                var diff = Load($"Assets/ThirdParty/PolyHaven/Textures/{s.Tex}/{s.Tex}_diff_2k.jpg");
                var nor = Load($"Assets/ThirdParty/PolyHaven/Textures/{s.Tex}/{s.Tex}_nor_gl_2k.jpg");
                var ao = Load($"Assets/ThirdParty/PolyHaven/Textures/{s.Tex}/{s.Tex}_ao_2k.jpg");
                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", new Vector2(1f / s.Tile, 1f / s.Tile));
                if (nor != null)
                {
                    mat.SetTexture("_BumpMap", nor);
                    mat.SetFloat("_BumpScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (ao != null) mat.SetTexture("_OcclusionMap", ao);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D Load(string path)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) Debug.LogWarning($"[Ch'Mickair] Texture manquante : {path} (lancer tools/fetch_assets_buildings.sh)");
            return t;
        }

        // ------------------------------------------------------------ panneau « NAVETTE »

        // Police pixel 5 × 7 (seules les lettres utiles au panneau).
        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['N'] = new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
            ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['V'] = new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" },
            ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
            ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
            ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['B'] = new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" },
            ['C'] = new[] { "01110", "10001", "10000", "10000", "10000", "10001", "01110" },
            ['D'] = new[] { "11100", "10010", "10001", "10001", "10001", "10010", "11100" },
            ['F'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
            ['G'] = new[] { "01110", "10001", "10000", "10111", "10001", "10001", "01111" },
            ['H'] = new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['I'] = new[] { "01110", "00100", "00100", "00100", "00100", "00100", "01110" },
            ['J'] = new[] { "00111", "00010", "00010", "00010", "00010", "10010", "01100" },
            ['K'] = new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" },
            ['L'] = new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
            ['M'] = new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" },
            ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['P'] = new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
            ['Q'] = new[] { "01110", "10001", "10001", "10001", "10101", "10010", "01101" },
            ['R'] = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
            ['S'] = new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" },
            ['U'] = new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['W'] = new[] { "10001", "10001", "10001", "10101", "10101", "10101", "01010" },
            ['Y'] = new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" },
            ['0'] = new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" },
            ['1'] = new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" },
            ['2'] = new[] { "01110", "10001", "00001", "00010", "00100", "01000", "11111" },
            ['3'] = new[] { "11111", "00010", "00100", "00010", "00001", "10001", "01110" },
            ['4'] = new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" },
            ['5'] = new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" },
            ['6'] = new[] { "00110", "01000", "10000", "11110", "10001", "10001", "01110" },
            ['7'] = new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" },
            ['8'] = new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" },
            ['9'] = new[] { "01110", "10001", "10001", "01111", "00001", "00010", "01100" },
            ['-'] = new[] { "00000", "00000", "00000", "11111", "00000", "00000", "00000" },
            ['<'] = new[] { "00010", "00100", "01000", "10000", "01000", "00100", "00010" },
            ['>'] = new[] { "01000", "00100", "00010", "00001", "00010", "00100", "01000" },
            ['.'] = new[] { "00000", "00000", "00000", "00000", "00000", "01100", "01100" },
            [':'] = new[] { "00000", "01100", "01100", "00000", "01100", "01100", "00000" },
            ['/'] = new[] { "00001", "00010", "00010", "00100", "01000", "01000", "10000" },
            [' '] = new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" },
        };

        /// <summary>Panneau à plusieurs lignes (texte blanc sur bleu, cadre jaune) : 1024 × 256, police 5 × 7 à l'échelle 7.
        /// Les lettres accentuées sont écrites sans accent (police pixel) ; « <> » tient lieu de flèche ↔.</summary>
        static Texture2D MakeTextTexture(string name, string[] lines)
        {
            const int W = 1024, H = 256, scale = 7;
            var px = new Color32[W * H];
            var blue = new Color32(18, 58, 104, 255);
            var white = new Color32(245, 245, 240, 255);
            var yellow = new Color32(242, 189, 13, 255);
            for (int i = 0; i < px.Length; i++) px[i] = blue;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (x < 10 || y < 10 || x >= W - 10 || y >= H - 10) px[y * W + x] = yellow;
            int lineH = 7 * scale, gap = 14;
            int totalH = lines.Length * lineH + (lines.Length - 1) * gap;
            int top = (H + totalH) / 2;
            for (int li = 0; li < lines.Length; li++)
            {
                string text = lines[li];
                int glyphW = 5 * scale, adv = glyphW + scale;
                int total = text.Length * adv - scale;
                int x0 = (W - total) / 2;
                int y0 = top - (li + 1) * lineH - li * gap;
                for (int k = 0; k < text.Length; k++)
                {
                    if (!Glyphs.TryGetValue(text[k], out var g)) continue;
                    for (int r = 0; r < 7; r++)
                        for (int c = 0; c < 5; c++)
                        {
                            if (g[r][c] != '1') continue;
                            int bx = x0 + k * adv + c * scale;
                            int by = y0 + (6 - r) * scale;
                            for (int dy = 0; dy < scale; dy++)
                                for (int dx = 0; dx < scale; dx++)
                                    px[(by + dy) * W + bx + dx] = white;
                        }
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.Apply();
            string path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Texture 384 × 256 : « NAVETTE » noir sur fond jaune, cadre noir fin.</summary>
        static Texture2D MakeSignTexture()
        {
            const int W = 384, H = 256, scale = 8;
            const string text = "NAVETTE";
            var px = new Color32[W * H];
            var yellow = new Color32(242, 189, 13, 255);
            var black = new Color32(20, 18, 14, 255);
            for (int i = 0; i < px.Length; i++) px[i] = yellow;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (x < 8 || y < 8 || x >= W - 8 || y >= H - 8) px[y * W + x] = black;

            int glyphW = 5 * scale, glyphH = 7 * scale, gap = scale;
            int total = text.Length * (glyphW + gap) - gap;
            int x0 = (W - total) / 2, y0 = (H - glyphH) / 2;
            for (int k = 0; k < text.Length; k++)
            {
                var g = Glyphs[text[k]];
                for (int r = 0; r < 7; r++)
                    for (int c = 0; c < 5; c++)
                    {
                        if (g[r][c] != '1') continue;
                        int bx = x0 + k * (glyphW + gap) + c * scale;
                        int by = y0 + (6 - r) * scale;   // ligne 0 = haut du glyphe
                        for (int dy = 0; dy < scale; dy++)
                            for (int dx = 0; dx < scale; dx++)
                                px[(by + dy) * W + bx + dx] = black;
                    }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.Apply();
            string path = $"{TexDir}/navette_panneau.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
