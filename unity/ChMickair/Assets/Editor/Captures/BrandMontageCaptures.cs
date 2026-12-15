using System.IO;
using ChMickair.Game;
using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Montage de marque (bloc 4, écrans titre et chargement) : le pilote FBX en tenue de vol sous sa voile, vu de trois quarts arrière,
// au-dessus de la vallée (scène Vallee), puis un voile Nuit de la palette (opaque à gauche, là où se posent logo et texte, ≥ 60 %
// pour le contraste AA) est composé sur l'image. Sorties : Assets/Branding/Resources/Branding/montage-16x9.jpg (1600 × 900) et
// montage-21x9.jpg (2520 × 1080). Régénérer (rendu GPU requis, sans --nographics) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BrandMontageCaptures.Run
namespace ChMickair.EditorTools
{
    public static class BrandMontageCaptures
    {
        const string OutDir = "Assets/Branding/Resources/Branding";

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
            GearLook.Apply(new Inventory { PilotSex = PilotSex.Man });
            var view = ParagliderView.Create(new GameObject("MontageRoot").transform, GliderSimAdapter.CreateDisplayGlider());
            view.UseRestCanopy = false;
            for (int f = 0; f < 3; f++) { view.Pose = new GliderPose { BrakeLeft = 0.12f, BrakeRight = 0.12f }; view.StepTime = 1f / 60f; view.Refresh(); }

            var camGo = new GameObject("MontageCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 80000f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)) t.Flush();

            var p = region.Poi("deco_alpages");
            float yaw = 230f, hr = yaw * Mathf.Deg2Rad;
            var fwd = new Vector3(Mathf.Sin(hr), 0f, Mathf.Cos(hr));
            var right = new Vector3(fwd.z, 0f, -fwd.x);
            var camPos = new Vector3(p.X, region.GroundAt(p.X, p.Z) + 900f, -p.Z);
            cam.transform.position = camPos;
            cam.transform.rotation = Quaternion.Euler(9f, yaw, 0f);
            cam.fieldOfView = 52f;
            view.transform.SetPositionAndRotation(camPos + fwd * 13f + right * 3.8f + Vector3.up * -1.5f, Quaternion.Euler(0f, yaw + 32f, 0f));

            Directory.CreateDirectory(OutDir);
            Make(cam, 1600, 900, "montage-16x9", 2048);
            Make(cam, 2520, 1080, "montage-21x9", 4096);
            Debug.Log("[Ch'Mickair] Montage de marque écrit dans " + OutDir);
        }

        static void Make(Camera cam, int w, int h, string name, int maxSize)
        {
            var baked = ParagliderCaptures.BakeSkins();
            var rt = new RenderTexture(new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
            cam.targetTexture = rt; cam.aspect = w / (float)h;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            ParagliderCaptures.UnbakeSkins(baked);

            var night = BrandMontageNight();
            var px = tex.GetPixels32();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1), v = y / (float)(h - 1);      // v = 0 en bas
                    // Voile Nuit : ≥ 0,78 à gauche (logo, boutons), 0,60 jusqu'à 38 % de la largeur, puis s'efface vers le pilote ; bas assombri.
                    float a = u < 0.38f ? Mathf.Lerp(0.82f, 0.62f, u / 0.38f) : Mathf.Lerp(0.62f, 0.14f, Mathf.SmoothStep(0f, 1f, (u - 0.38f) / 0.40f));
                    a = Mathf.Max(a, Mathf.Lerp(0.55f, 0f, v / 0.35f));
                    var c = px[y * w + x];
                    px[y * w + x] = new Color32((byte)Mathf.Lerp(c.r, night.r, a), (byte)Mathf.Lerp(c.g, night.g, a), (byte)Mathf.Lerp(c.b, night.b, a), 255);
                }
            tex.SetPixels32(px); tex.Apply();
            string path = OutDir + "/" + name + ".jpg";
            File.WriteAllBytes(path, ImageConversion.EncodeToJPG(tex, 88));
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.maxTextureSize = maxSize; ti.mipmapEnabled = false; ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
        }

        static Color32 BrandMontageNight() => new Color32(0x05, 0x08, 0x0B, 255);
    }
}
