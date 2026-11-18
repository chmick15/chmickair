using System.IO;
using ChMickair.Sim;
using ChMickair.Vegetation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures de contrôle de la vallée (rendu réel, sans lancer le jeu) :
//   Unity -batchmode -projectPath unity/ChMickair -executeMethod ChMickair.EditorTools.ValleyCaptures.Run -captureDir <dossier> -quit
// (ne PAS passer -nographics : il faut le GPU pour rendre).
namespace ChMickair.EditorTools
{
    public static class ValleyCaptures
    {
        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
            var cam = new GameObject("CaptureCam").AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 80000f;
            cam.fieldOfView = 60f;

            Shot(cam, region, dir, "a_village_eye", "saint_aile", 1.7f, 0f, 25f, -2f);
            Shot(cam, region, dir, "b_deco_view", "deco_alpages", 1.7f, 0f, 212f, -6f);
            Shot(cam, region, dir, "c_aerial_valley", "deco_alpages", 900f, -300f, 230f, -18f);
            Shot(cam, region, dir, "d_summit", "pic_cumulus", 40f, -400f, 160f, -8f);
            Shot(cam, region, dir, "e_lake", "port_thermique", 60f, 200f, 60f, -6f);
            Debug.Log("[Ch'Mickair] Captures vallée écrites dans " + dir);
        }

        // Caméra placée à `back` m derrière le lieu (selon le cap) et `up` m au-dessus du sol.
        static void Shot(Camera cam, RegionData region, string dir, string name, string poi, float up, float back, float headingDeg, float pitchDeg)
        {
            var p = region.Poi(poi);
            float hr = headingDeg * Mathf.Deg2Rad;
            var fwdSim = new Vector2(Mathf.Sin(hr), -Mathf.Cos(hr));      // cap → direction dans le plan sim (x, z)
            float x = p.X - fwdSim.x * back * -1f, z = p.Z - fwdSim.y * back * -1f;
            float y = region.GroundAt(x, z) + up;
            cam.transform.position = new Vector3(x, y, -z);
            cam.transform.rotation = Quaternion.Euler(-pitchDeg, headingDeg, 0f);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            foreach (var t in Object.FindObjectsByType<Terrain>()) t.Flush();
            cam.Render();
            cam.Render();
            // Temps de rendu moyen (CPU + GPU, MSAA 4, 1 600 × 900) sur 20 images : mesure de l'IPS (ADR-029).
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) cam.Render();
            double ms = sw.Elapsed.TotalMilliseconds / 20.0;
            Debug.Log($"[Ch'Mickair] Rendu {name} : {ms:0.0} ms par image (≈ {1000.0 / ms:0} IPS)");
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
        }

        public static void Diag()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            foreach (var t in Object.FindObjectsByType<Terrain>())
            {
                var td = t.terrainData;
                var a = td.GetAlphamaps(0, 0, td.alphamapWidth, td.alphamapHeight);
                var sums = new float[td.alphamapLayers];
                for (int y = 0; y < td.alphamapHeight; y += 8)
                for (int x = 0; x < td.alphamapWidth; x += 8)
                for (int k = 0; k < td.alphamapLayers; k++) sums[k] += a[y, x, k];
                Debug.Log($"[Diag] {t.name} layers={td.terrainLayers.Length} alphaLayers={td.alphamapLayers} res={td.alphamapResolution} sums={string.Join(",", System.Array.ConvertAll(sums, v => v.ToString("0")))} mat={t.materialTemplate?.shader?.name}");
            }
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
