using System.Collections.Generic;
using System.IO;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using SN = System.Numerics;

// Construit la scène de la Vallée du Mickair à partir de la région cuite :
// 5 × 5 tuiles de Terrain Unity (4,8 km chacune, 1025² points = 4,69 m) dont
// chaque point est pris EXACTEMENT sur le relief fin de la simulation
// (Heightfield.HeightAt, 6,25 m, ADR-029), couches de sol CC0 peintes selon
// pente, courbure (crêtes, ravines), altitude, orientation, forêt et rivages,
// ciel, brume, lac, soleil.
// Lancement : menu « Ch'Mickair/Construire la vallée » ou
//   Unity -batchmode -projectPath unity/ChMickair -executeMethod ChMickair.EditorTools.ValleyBuilder.Build -quit
namespace ChMickair.EditorTools
{
    public static class ValleyBuilder
    {
        const int Tiles = 5;           // 5 × 4 800 m = 24 km (768 mailles fines par tuile)
        const int Res = 1025;          // points par côté de tuile (2^n + 1)
        internal const int SplatRes = 1024;
        const string OutDir = "Assets/Generated/Valley";
        const string ScenePath = "Assets/Scenes/Vallee.unity";

        // Couches de sol (ordre = canaux de la splatmap) : (nom, couleur, normale, rugosité, AO, hauteur, répétition en m).
        // SIX couches (ADR-029) : l'éboulis clair (gravier) s'ajoute à la roche, à la prairie, à l'alpage, au sous-bois et à la neige.
        static string PH(string id, string map) => $"Assets/ThirdParty/PolyHaven/Textures/{id}/{id}_{map}_2k.jpg";
        static string CG(string id, string map) => $"Assets/ThirdParty/ambientCG/{id}/{id}_2K-JPG_{map}.jpg";
        internal static readonly (string name, string diff, string nor, string rough, string ao, string disp, float tile)[] Layers =
        {
            ("prairie", CG("Grass004", "Color"), CG("Grass004", "NormalGL"), CG("Grass004", "Roughness"), CG("Grass004", "AmbientOcclusion"), CG("Grass004", "Displacement"), 5f), // 0 prairie verte
            ("alpage", PH("aerial_grass_rock", "diff"), PH("aerial_grass_rock", "nor_gl"), PH("aerial_grass_rock", "rough"), PH("aerial_grass_rock", "ao"), PH("aerial_grass_rock", "disp"), 14f), // 1 alpage sec (et sentiers)
            ("foret", PH("forrest_ground_03", "diff"), PH("forrest_ground_03", "nor_gl"), PH("forrest_ground_03", "rough"), PH("forrest_ground_03", "ao"), PH("forrest_ground_03", "disp"), 8f), // 2 sous-bois (teinté, voir ForestDiffuse)
            ("roche", CG("Rock030", "Color"), CG("Rock030", "NormalGL"), CG("Rock030", "Roughness"), CG("Rock030", "AmbientOcclusion"), CG("Rock030", "Displacement"), 18f), // 3 roche grise : parois, crêtes, berges
            ("neige", PH("snow_02", "diff"), PH("snow_02", "nor_gl"), PH("snow_02", "rough"), PH("snow_02", "ao"), PH("snow_02", "disp"), 12f), // 4 neige
            ("eboulis", CG("Gravel022", "Color"), CG("Gravel022", "NormalGL"), CG("Gravel022", "Roughness"), CG("Gravel022", "AmbientOcclusion"), CG("Gravel022", "Displacement"), 14f), // 5 éboulis clair (cônes, ravines)
        };
        internal const int LayerAlpage = 1, LayerForest = 2, LayerRock = 3, LayerSnow = 4, LayerScree = 5;
        /// <summary>Direction du soleil (repère simulation), d'après la lumière de ValleyBuilder (42°, 150°).</summary>
        static readonly Vector3 SunToSim = SunDirectionSim();

        [MenuItem("Ch'Mickair/Construire la vallée")]
        public static void Build()
        {
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
            var trails = new TrailNetwork(region);
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory("Assets/Scenes");
            var hf = region.Hf;

            float minH = float.MaxValue, maxH = float.MinValue;
            foreach (var h in hf.Data) { if (h < minH) minH = h; if (h > maxH) maxH = h; }
            minH = Mathf.Min(minH, region.LakeLevel) - 20f;
            maxH += 20f;
            float tileSize = hf.SizeM / Tiles;

            var layers = BuildTerrainLayers();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Vallee");
            var terrains = new Terrain[Tiles, Tiles];

            for (int tz = 0; tz < Tiles; tz++)
            for (int tx = 0; tx < Tiles; tx++)
            {
                // Coin (x min, z_unity min) de la tuile. Unity z = −(sim z).
                float x0 = hf.OriginX + tx * tileSize;
                float zu0 = -(hf.OriginZ + hf.SizeM) + tz * tileSize;
                var td = new TerrainData { heightmapResolution = Res };
                td.size = new Vector3(tileSize, maxH - minH, tileSize);
                var heights = new float[Res, Res];
                float step = tileSize / (Res - 1);
                for (int r = 0; r < Res; r++)
                for (int c = 0; c < Res; c++)
                {
                    float xu = x0 + c * step, zu = zu0 + r * step;
                    heights[r, c] = (hf.HeightAt(xu, -zu) - minH) / (maxH - minH);
                }
                // L'asset doit exister AVANT de peindre : les textures de mélange
                // (splatmaps) sont des sous-assets, perdus sinon.
                td.terrainLayers = layers;
                td.alphamapResolution = SplatRes;
                AssetDatabase.CreateAsset(td, $"{OutDir}/Terrain_{tx}_{tz}.asset");
                td.SetHeights(0, 0, heights);
                td.SetAlphamaps(0, 0, Splat(region, trails, x0, zu0, tileSize));
                EditorUtility.SetDirty(td);

                var go = Terrain.CreateTerrainGameObject(td);
                go.name = $"Terrain_{tx}_{tz}";
                go.transform.SetParent(root.transform);
                go.transform.position = new Vector3(x0, minH, zu0);
                var t = go.GetComponent<Terrain>();
                t.heightmapPixelError = 5f;
                t.basemapDistance = 1000f;
                t.drawInstanced = true;
                t.shadowCastingMode = ShadowCastingMode.On;
                t.groupingID = 1;
                t.allowAutoConnect = true;
                terrains[tx, tz] = t;
            }

            BuildLake(root, region);
            BuildLightAndSky();
            var boot = new GameObject("Bootstrap");
            boot.AddComponent<ChMickair.Game.ValleyBootstrap>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath)) list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Ch'Mickair] Vallée construite : {Tiles * Tiles} tuiles, {Res}² points, altitude {minH:0}–{maxH:0} m.");
        }

        /// <summary>Filtrage anisotrope des textures de sol : sans lui, les pentes vues de biais
        /// s'étirent en bandes diagonales (constaté sur les versants de la vallée).</summary>
        static void Aniso(string path)
        {
            if (!File.Exists(path)) return;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null || ti.anisoLevel >= 8) return;
            ti.anisoLevel = 8;
            ti.SaveAndReimport();
        }

        /// <summary>Couches de sol (mêmes textures et mask maps que la Vallée). `outDir` : dossier des actifs (Vallée par défaut).</summary>
        internal static TerrainLayer[] BuildTerrainLayers(string outDir = OutDir)
        {
            Directory.CreateDirectory($"{outDir}/Masks");
            var result = new TerrainLayer[Layers.Length];
            for (int i = 0; i < Layers.Length; i++)
            {
                var L = Layers[i];
                Aniso(L.diff); Aniso(L.nor);
                var tl = new TerrainLayer
                {
                    diffuseTexture = L.name == "foret" ? ForestDiffuse(outDir, L.diff) : AssetDatabase.LoadAssetAtPath<Texture2D>(L.diff),
                    normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(L.nor),
                    maskMapTexture = BuildMask(outDir, L.name, L.rough, L.ao, L.disp),
                    tileSize = new Vector2(L.tile, L.tile),
                    normalScale = 1f,
                };
                // Avec une mask map, URP lit métal (R), AO (G), hauteur (B), lissé (A).
                tl.maskMapRemapMin = Vector4.zero;
                tl.maskMapRemapMax = new Vector4(0f, 1f, 1f, L.name == "snow_02" ? 0.55f : 0.35f);
                if (tl.diffuseTexture == null) Debug.LogWarning($"[Ch'Mickair] Texture manquante : {L.diff} (lancer tools/fetch_assets.sh)");
                AssetDatabase.CreateAsset(tl, $"{outDir}/Layer_{i}_{L.name}.terrainlayer");
                result[i] = tl;
            }
            return result;
        }

        // Mask map URP (1024²) : R = métal (0), G = occlusion, B = hauteur (mélange
        // des couches par la hauteur), A = lissé = 1 − rugosité. Fichiers sources lus
        // directement (les textures importées ne sont pas lisibles par script).
        static Texture2D BuildMask(string outDir, string name, string rough, string ao, string disp)
        {
            string path = $"{outDir}/Masks/{name}_mask.png";
            Texture2D Load(string p)
            {
                var t = new Texture2D(2, 2);
                if (File.Exists(p)) t.LoadImage(File.ReadAllBytes(p));
                return t;
            }
            var r = Load(rough); var a = Load(ao); var d = Load(disp);
            const int N = 1024;
            var outT = new Texture2D(N, N, TextureFormat.RGBA32, false, true);
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                float rg = r.width > 2 ? r.GetPixelBilinear(u, v).r : 0.85f;
                float oc = a.width > 2 ? a.GetPixelBilinear(u, v).r : 1f;
                float h = d.width > 2 ? d.GetPixelBilinear(u, v).r : 0.5f;
                px[y * N + x] = new Color(0f, oc, h, 1f - rg);
            }
            outT.SetPixels32(px);
            File.WriteAllBytes(path, outT.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.sRGBTexture = false;
            ti.anisoLevel = 8;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Sous-bois : la texture de sol de forêt, assombrie et verdie (couvert vu de loin).
        /// Écrite une fois dans Assets/Generated/Valley/Masks (lecture des pixels par script).</summary>
        static Texture2D ForestDiffuse(string outDir, string src)
        {
            string path = $"{outDir}/Masks/foret_diffuse.png";
            var t = new Texture2D(2, 2);
            if (File.Exists(src)) t.LoadImage(File.ReadAllBytes(src));
            if (t.width > 2)
            {
                var px = t.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    px[i] = new Color32(
                        (byte)Mathf.Clamp(px[i].r * 0.50f, 0f, 255f),
                        (byte)Mathf.Clamp(px[i].g * 0.66f, 0f, 255f),
                        (byte)Mathf.Clamp(px[i].b * 0.44f, 0f, 255f), 255);
                }
                var outT = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
                outT.SetPixels32(px);
                File.WriteAllBytes(path, outT.EncodeToPNG());
                Object.DestroyImmediate(outT);
            }
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            Aniso(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Direction vers le soleil, en repère simulation (lumière de ValleyBuilder : 42° de hauteur, 150° de cap).</summary>
        static Vector3 SunDirectionSim()
        {
            var toSunUnity = -(Quaternion.Euler(42f, 150f, 0f) * Vector3.forward);
            return new Vector3(toSunUnity.x, toSunUnity.y, -toSunUnity.z);
        }

        /// <summary>Marche douce de a (0) à b (1), en fonction de la valeur x (a et b dans l'ordre voulu).</summary>
        static float SS(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // Règles de peinture du sol (ajustables ; transitions douces, sans contours nets) :
        //  - prairie (vert) dans la vallée et les creux ;
        //  - alpage sec (jaune) en altitude (≥ 1 150 m) et sur les versants exposés au soleil ;
        //  - sous-bois sombre SOUS les arbres, jamais sur les crêtes rocheuses ;
        //  - roche nue : parois (pente > ~40°), crêtes nettes (courbure positive), berges du lac ;
        //  - éboulis clair : cônes au pied des parois et dans les ravines (pente 22–36°, courbure négative) ;
        //  - neige au-dessus de ~2 650 m, moins sur les versants au soleil (adret) ;
        //  - sentier (couche alpage) à moins de 1,5 m de l'axe.
        // Pente et courbure viennent du relief fin lissé (différences à 12 m et 30 m) : la maille de 6,25 m
        // est trop bruitée pour peindre. Chaque limite est brouillée par un bruit de Perlin à deux échelles.
        internal static float[,,] Splat(RegionData region, TrailNetwork trails, float x0, float zu0, float size)
        {
            var hf = region.Hf;
            var a = new float[SplatRes, SplatRes, Layers.Length];
            float step = size / (SplatRes - 1);
            var w = new float[Layers.Length];
            const float e = 12f, c = 30f;
            for (int r = 0; r < SplatRes; r++)
            for (int col = 0; col < SplatRes; col++)
            {
                float x = x0 + col * step, z = -(zu0 + r * step);
                float h = hf.HeightAt(x, z);
                float gx = (hf.HeightAt(x + e, z) - hf.HeightAt(x - e, z)) / (2f * e);
                float gz = (hf.HeightAt(x, z + e) - hf.HeightAt(x, z - e)) / (2f * e);
                float slopeDeg = Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
                // Normale du relief (repère simulation) : face au soleil = adret.
                var normal = new Vector3(-gx, 1f, -gz).normalized;
                float adret = SS(0.62f, 0.85f, Vector3.Dot(normal, SunToSim));
                // Courbure : moyenne des quatre voisins à 30 m moins le point. Négatif = crête, positif = creux.
                float k = (hf.HeightAt(x + c, z) + hf.HeightAt(x - c, z) + hf.HeightAt(x, z + c) + hf.HeightAt(x, z - c)) * 0.25f - h;
                float crest = SS(2f, 8f, -k);
                float gully = SS(2f, 8f, k);
                float n1 = Mathf.PerlinNoise(x * 0.013f, z * 0.013f) - 0.5f;
                float n2 = Mathf.PerlinNoise(x * 0.045f + 3f, z * 0.045f + 9f) - 0.5f;
                float dry = Mathf.Clamp01(0.5f + (Mathf.PerlinNoise(x * 0.0021f + 7f, z * 0.0021f) - 0.5f) * 1.2f);
                float forest = region.ForestDensity(x, z);
                float trail = Mathf.Clamp01((2.2f - trails.DistanceToTrail(x, z)) / 0.7f);

                // Roche : parois raides, crêtes, berges. Éboulis : pentes intermédiaires, cônes et ravines.
                float cliff = SS(36f + n1 * 6f, 44f + n1 * 4f, slopeDeg);
                float ridgeRock = crest * SS(24f, 34f, slopeDeg + n2 * 6f);
                float shore = Mathf.Clamp01(1f - (h - region.LakeLevel - 1f) / 4f);
                float rock = Mathf.Clamp01(Mathf.Max(cliff, Mathf.Max(ridgeRock * 0.9f, shore)));
                float scree = SS(22f + n2 * 5f, 30f + n2 * 4f, slopeDeg) * (1f - cliff) * (0.35f + 0.65f * Mathf.Max(gully, SS(1900f, 2300f, h + n1 * 200f)));
                scree = Mathf.Clamp01(scree * (1f - rock * 0.7f));
                float snow = Mathf.Clamp01((h - 2650f + n1 * 160f - slopeDeg * 4f - adret * 120f) / 120f);
                float canopy = SS(0.25f + n2 * 0.25f, 0.65f + n2 * 0.25f, forest)
                             * SS(2150f, 1900f, h + n2 * 80f) * (1f - rock);

                // Alpage sec : altitude, versants au soleil, zones sèches ; plus vert dans les creux.
                float alp = SS(1150f, 1900f, h + n2 * 150f) * (0.3f + 0.7f * adret);
                alp = Mathf.Clamp01(alp * (0.6f + 0.4f * dry) + 0.1f * dry * SS(1400f, 1800f, h));
                alp *= 1f - 0.5f * gully;

                // Composition : prairie / alpage, puis sous-bois, éboulis, roche, neige, sentier par-dessus.
                w[0] = 1f - alp;
                w[LayerAlpage] = alp;
                float keep = 1f - canopy;
                w[0] *= keep; w[LayerAlpage] *= keep;
                w[LayerForest] = canopy;
                keep = 1f - scree;
                for (int k2 = 0; k2 < w.Length; k2++) if (k2 != LayerScree) w[k2] *= keep;
                w[LayerScree] = scree;
                keep = 1f - rock;
                for (int k2 = 0; k2 < w.Length; k2++) if (k2 != LayerRock) w[k2] *= keep;
                w[LayerRock] = rock;
                keep = 1f - snow;
                for (int k2 = 0; k2 < w.Length; k2++) if (k2 != LayerSnow) w[k2] *= keep;
                w[LayerSnow] = snow;
                float onTrail = trail * (1f - snow);
                keep = 1f - onTrail;
                for (int k2 = 0; k2 < w.Length; k2++) w[k2] *= keep;
                w[LayerAlpage] += onTrail;

                float sum = 0f;
                foreach (var v in w) sum += v;
                if (sum < 1e-5f) { System.Array.Clear(w, 0, w.Length); w[0] = 1f; sum = 1f; }
                for (int k2 = 0; k2 < w.Length; k2++) a[r, col, k2] = w[k2] / sum;
            }
            return a;
        }

        static void BuildLake(GameObject root, RegionData region)
        {
            var lake = GameObject.CreatePrimitive(PrimitiveType.Plane);
            lake.name = "Lac";
            lake.transform.SetParent(root.transform);
            lake.transform.position = new Vector3(0f, region.LakeLevel, 0f);
            lake.transform.localScale = new Vector3(10000f, 1f, 10000f);   // plan de 100 km
            Object.DestroyImmediate(lake.GetComponent<Collider>());
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.05f, 0.16f, 0.22f));
            mat.SetFloat("_Smoothness", 0.92f);
            AssetDatabase.CreateAsset(mat, $"{OutDir}/Lac.mat");
            lake.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void BuildLightAndSky()
        {
            var sun = new GameObject("Soleil");
            var l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.6f;
            l.color = new Color(1f, 0.96f, 0.9f);
            l.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42f, 150f, 0f);
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetFloat("_Exposure", 1.2f);
            AssetDatabase.CreateAsset(sky, $"{OutDir}/Ciel.mat");
            RenderSettings.skybox = sky;
            RenderSettings.sun = l;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            // Brume de distance : bleutée, très légère (visibilité ~60 km).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.66f, 0.76f, 0.88f);
            RenderSettings.fogDensity = 0.000028f;
            DynamicGI.UpdateEnvironment();
        }
    }
}
