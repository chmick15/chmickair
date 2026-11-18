using System;
using System.IO;
using ChMickair.Sim;
using ChMickair.Vegetation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures de contrôle de la végétation (en complément de ValleyCaptures) : vues rases
// (herbe, éboulis, lisière), diagnostic des couches de détail, et temps de rendu moyen
// d'une image 1600 × 900 (lecture GPU incluse) pour comparer à la cible de 60 IPS.
//   Unity -batchmode -projectPath unity/ChMickair -executeMethod ChMickair.EditorTools.Vegetation.VegetationCaptures.Run -captureDir <dossier> -quit
namespace ChMickair.EditorTools.Vegetation
{
    public static class VegetationCaptures
    {
        static ForestStreamer _forest;
        static bool _withForest = true;

        /// <summary>Une image : la forêt (ForestStreamer) se soumet à chaque rendu de caméra.</summary>
        static void Frame(Camera cam)
        {
            if (_forest != null) _forest.enabled = _withForest;
            cam.Render();
        }

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            _forest = UnityEngine.Object.FindAnyObjectByType<ForestStreamer>();
            // Terrains : caches (basemap, détails, normales) reconstruits avant toute mesure.
            foreach (var t in UnityEngine.Object.FindObjectsByType<Terrain>()) t.Flush();
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
            var cam = new GameObject("VegCaptureCam").AddComponent<Camera>();
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 30000f;
            cam.fieldOfView = 60f;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;


            // Temps de rendu : vue de village (à hauteur d'homme) et vue aérienne.
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            var v = new SN.Vector2(6500f, 921f);
            var eyeV = new Vector3(v.X, region.GroundAt(v.X, v.Y) + 1.7f, -v.Y);
            Timing(cam, rt, tex, "village", eyeV, eyeV + new Vector3(0f, -0.03f, 1f) * 500f);
            var a = new SN.Vector2(7850f, -2319f);
            var eyeA = new Vector3(a.X, region.GroundAt(a.X, a.Y) + 900f, -a.Y);
            Timing(cam, rt, tex, "aerien", eyeA, eyeA + new Vector3(0f, -0.3f, 1f).normalized * 300f);

            // Décomposition : on coupe tour à tour les détails, la végétation, les ombres.
            var terrains = UnityEngine.Object.FindObjectsByType<Terrain>();
            var sun = GameObject.Find("Soleil").GetComponent<Light>();
            float density = terrains[0].detailObjectDensity;
            foreach (var t in terrains) t.detailObjectDensity = 0f;
            Timing(cam, rt, tex, "village_sans_details", eyeV, eyeV + new Vector3(0f, -0.03f, 1f) * 500f);
            foreach (var t in terrains) t.detailObjectDensity = density;
            _withForest = false;
            Timing(cam, rt, tex, "village_sans_foret", eyeV, eyeV + new Vector3(0f, -0.03f, 1f) * 500f);
            _withForest = true;
            foreach (var t in terrains) t.drawTreesAndFoliage = false;
            _withForest = false;
            Timing(cam, rt, tex, "village_sans_vegetation", eyeV, eyeV + new Vector3(0f, -0.03f, 1f) * 500f);
            _withForest = true;
            foreach (var t in terrains) t.drawTreesAndFoliage = true;
            var shadows = sun.shadows;
            sun.shadows = LightShadows.None;
            Timing(cam, rt, tex, "village_sans_ombres", eyeV, eyeV + new Vector3(0f, -0.03f, 1f) * 500f);
            sun.shadows = shadows;
            Timing(cam, rt, tex, "village_tout", eyeV, eyeV + new Vector3(0f, -0.03f, 1f) * 500f);

            // Même pose aérienne que ValleyCaptures (c_aerial_valley), avec et sans végétation.
            var poi = region.Poi("deco_alpages");
            float hr = 230f * Mathf.Deg2Rad;
            float ax = poi.X - Mathf.Sin(hr) * 300f, az = poi.Z + Mathf.Cos(hr) * 300f;
            cam.transform.position = new Vector3(ax, region.GroundAt(ax, az) + 900f, -az);
            cam.transform.rotation = Quaternion.Euler(18f, 230f, 0f);
            Snap(cam, Path.Combine(dir, "j_aerien_avec_vegetation.png"));
            foreach (var t in terrains) t.drawTreesAndFoliage = false;
            _withForest = false;
            Snap(cam, Path.Combine(dir, "k_aerien_sans_vegetation.png"));
            _withForest = true;
            foreach (var t in terrains) t.drawTreesAndFoliage = true;

            // Vues rases (après les mesures : les gros changements de position perturbent le terrain).
            var meadow = Find(region, 7850f, -2319f, (x, z) => Band(region, x, z, 1000f, 1400f) && Slope(region, x, z) < 6f && region.ForestDensity(x, z) < 0.05f);
            Shot(cam, dir, "f_herbe_rase", region, meadow, 1.6f, 9f, -6f);
            var scree = Find(region, -4950f, 7400f, (x, z) => Band(region, x, z, 1900f, 2400f) && Slope(region, x, z) > 28f && Slope(region, x, z) < 40f);
            Shot(cam, dir, "g_eboulis", region, scree, 1.8f, 12f, -12f);
            var edge = Find(region, -3975f, 2952f, (x, z) => Band(region, x, z, 1000f, 1450f) && region.ForestDensity(x, z) > 0.75f);
            Shot(cam, dir, "h_lisiere", region, edge, 2f, 30f, -4f);


            // Vue rapprochée du point où il y a le plus de rochers.
            Shot(cam, dir, "i_rochers", region, RockHotspot(terrains, region), 1.5f, 15f, -30f);

            Diagnose();
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] Captures végétation écrites dans " + dir);
        }

        static void Diagnose()
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Terrain>())
            {
                var td = t.terrainData;
                var sums = new long[td.detailPrototypes.Length];
                for (int l = 0; l < sums.Length; l++)
                {
                    var m = td.GetDetailLayer(0, 0, td.detailWidth, td.detailHeight, l);
                    foreach (var c in m) sums[l] += c;
                }
                Debug.Log($"[Diag] {t.name} arbres={td.treeInstanceCount} protos={td.treePrototypes.Length} details={td.detailPrototypes.Length} " +
                          $"sommes={string.Join(",", Array.ConvertAll(sums, s => s.ToString()))} distDetail={t.detailObjectDistance} " +
                          $"densite={t.detailObjectDensity} collect={t.collectDetailPatches} flags={t.editorRenderFlags}");
            }
        }

        /// <summary>Cellule de détail où se trouvent le plus de rochers (couches 4 et 5), en coordonnées simulation.</summary>
        static SN.Vector2 RockHotspot(Terrain[] terrains, RegionData r)
        {
            float best = -1f;
            SN.Vector2 at = new SN.Vector2(0f, 0f);
            foreach (var t in terrains)
            {
                var td = t.terrainData;
                int res = td.detailWidth;
                float cell = td.size.x / res;
                var m = td.GetDetailLayer(0, 0, res, res, VegetationDetails.RockA);
                var m2 = td.GetDetailLayer(0, 0, res, res, VegetationDetails.RockA + 1);
                for (int y = 0; y < res; y++)
                    for (int x = 0; x < res; x++)
                    {
                        float n = m[y, x] + m2[y, x];
                        if (n <= best) continue;
                        best = n;
                        float wx = t.transform.position.x + (x + 0.5f) * cell;
                        float zu = t.transform.position.z + (y + 0.5f) * cell;
                        at = new SN.Vector2(wx, -zu);
                    }
            }
            Debug.Log($"[Ch'Mickair] Rochers : cellule la plus dense ({at.X:0}, {at.Y:0}) m, {best} rochers.");
            return at;
        }

        static bool Band(RegionData r, float x, float z, float lo, float hi)
        {
            float h = r.Hf.HeightAt(x, z);
            return h >= lo && h <= hi;
        }

        static float Slope(RegionData r, float x, float z) => Mathf.Atan(r.Hf.Gradient(x, z).Length()) * Mathf.Rad2Deg;

        /// <summary>Point de la simulation le plus proche de (cx, cz) vérifiant `pred` (balayage de la grille).</summary>
        static SN.Vector2 Find(RegionData r, float cx, float cz, Func<float, float, bool> pred)
        {
            SN.Vector2 best = new SN.Vector2(cx, cz);
            float bestD = float.MaxValue;
            var hf = r.Hf;
            for (int j = 0; j < hf.N; j += 2)
                for (int i = 0; i < hf.N; i += 2)
                {
                    float x = hf.OriginX + i * hf.Spacing, z = hf.OriginZ + j * hf.Spacing;
                    float d = (x - cx) * (x - cx) + (z - cz) * (z - cz);
                    if (d >= bestD || !pred(x, z)) continue;
                    bestD = d;
                    best = new SN.Vector2(x, z);
                }
            Debug.Log($"[Ch'Mickair] Point de vue trouvé : ({best.X:0}, {best.Y:0}) m, altitude {r.Hf.HeightAt(best.X, best.Y):0} m.");
            return best;
        }

        static void Snap(Camera cam, string file)
        {
            Frame(cam);
            var rt = cam.targetTexture;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>Caméra à `eyeH` m au-dessus du point `p`, regardant `ahead` m plus loin avec une pente `pitch` (°).</summary>
        static void Shot(Camera cam, string dir, string name, RegionData region, SN.Vector2 p, float eyeH, float ahead, float pitch)
        {
            var eye = new Vector3(p.X, region.GroundAt(p.X, p.Y) + eyeH, -p.Y);
            var fwd = new Vector3(0f, Mathf.Sin(pitch * Mathf.Deg2Rad), 1f).normalized;
            cam.transform.position = eye;
            cam.transform.LookAt(eye + fwd * ahead);
            Frame(cam);
            Frame(cam);
            var rt = cam.targetTexture;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>Temps moyen d'une image (rendu + lecture du tampon), 40 images après un échauffement.</summary>
        static void Timing(Camera cam, RenderTexture rt, Texture2D tex, string label, Vector3 eye, Vector3 look)
        {
            cam.transform.position = eye;
            cam.transform.LookAt(look);
            foreach (var t in UnityEngine.Object.FindObjectsByType<Terrain>()) t.Flush();
            for (int i = 0; i < 20; i++) Frame(cam);   // échauffement (textures, caches)
            const int N = 60;
            var ms = new double[N];
            var sw = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < N; i++)
            {
                sw.Restart();
                Frame(cam);
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                RenderTexture.active = null;
                ms[i] = sw.Elapsed.TotalMilliseconds;
            }
            Array.Sort(ms);
            Debug.Log($"[Ch'Mickair] Temps de rendu {label} : médiane {ms[N / 2]:0.0} ms, ~{1000.0 / ms[N / 2]:0} IPS (1600 × 900, lecture incluse).");
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
