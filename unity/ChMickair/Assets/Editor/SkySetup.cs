using System.Collections.Generic;
using System.IO;
using ChMickair.Game.Sky;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Captures du ciel (nuages, soleil, brume) en vol, sans lancer le jeu. La scène est ouverte,
// le ciel y est appliqué en mémoire (JAMAIS sauvegardé) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.SkySetup.Run -captureDir <dossier> [-skyHours 10,14,18]
// Une capture par heure et par point de vue, 1600×900.
namespace ChMickair.EditorTools
{
    public static class SkySetup
    {
        const int W = 1600, H = 900;

        sealed class Shot
        {
            public string Name, Poi;
            public float Up, Heading, Pitch;      // Up : hauteur au-dessus du sol (m)
            public float Back;                    // recul par rapport au lieu (m), selon le cap inverse
        }

        static readonly Shot[] Shots =
        {
            new Shot { Name = "a_cumulus", Poi = "deco_cumulus", Up = 1000f, Back = 0f, Heading = 20f, Pitch = -2f },
            new Shot { Name = "b_valle", Poi = "saint_aile", Up = 1200f, Back = 600f, Heading = 200f, Pitch = 5f },
        };

        [MenuItem("Ch'Mickair/Ciel : captures")]
        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/ciel";
            string hoursArg = Arg("-skyHours") ?? "10,14,18";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));

            var cam = new GameObject("CielCaptureCam").AddComponent<Camera>();
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 60000f;
            cam.fieldOfView = 60f;
            cam.enabled = false;
            var camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.requiresDepthTexture = true;

            foreach (var hs in hoursArg.Split(','))
            {
                float hour = float.Parse(hs, System.Globalization.CultureInfo.InvariantCulture);
                var rig = SkyRig.ApplyEditorState(region, hour, 1f, SkyQuality.High);
                int clouds = rig.CurrentWeather.Clouds().Count;
                Debug.Log($"[Ch'Mickair] Ciel {hour} h : {clouds} cumulus, base {rig.CurrentWeather.ConvectionTop():0} m");
                string tag = "h" + hour.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
                foreach (var s in Shots)
                {
                    var p = region.Poi(s.Poi);
                    float hr = s.Heading * Mathf.Deg2Rad;
                    // Cap de la caméra dans le plan (x, z) monde Unity : (sin, cos).
                    Vector3 fwd = new Vector3(Mathf.Sin(hr), 0f, Mathf.Cos(hr));
                    Vector3 at = new Vector3(p.X, 0f, -p.Z);
                    at -= fwd * s.Back;
                    float ground = region.GroundAt(at.x, -at.z);
                    cam.transform.position = new Vector3(at.x, ground + s.Up, at.z);
                    cam.transform.rotation = Quaternion.Euler(-s.Pitch, s.Heading, 0f);
                    rig.Follow(cam.transform.position);
                    foreach (var t in Object.FindObjectsByType<Terrain>()) t.Flush();
                    Render(cam, dir, tag + "_" + s.Name);
                }
            }
            Debug.Log("[Ch'Mickair] Captures du ciel écrites dans " + Path.GetFullPath(dir));
        }

        static void Render(Camera cam, string dir, string name)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.aspect = W / (float)H;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
