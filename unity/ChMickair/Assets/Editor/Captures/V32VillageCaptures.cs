using System;
using System.Globalization;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.Sky;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v32 des villages vus de loin : le village de Saint-Aile en vol, à environ 500 m et 2 km, lumière de
// jour (14 h), avec ciel, brume et graphismes du préréglage Haut. La caméra est posée après chaque image du jeu, juste
// avant la capture, pour que la pose ne soit pas écrasée par la caméra de jeu.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V32VillageCaptures.Run -captureDir <dossier> -captureTag avant
// Fichiers : <tag>_500m.png et <tag>_2km.png. Compilation seule : -executeMethod ChMickair.EditorTools.V32VillageCaptures.Ping
namespace ChMickair.EditorTools
{
    public static class V32VillageCaptures
    {
        const float Dt = 1f / 60f;

        /// <summary>Ne fait rien : vérifie que le projet compile et que la classe se charge.</summary>
        public static void Ping() => Debug.Log("[Ch'Mickair] V32VillageCaptures : compilé.");

        public static void Run()
        {
            int w = 1280, h = 720;
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v32_villages"));
            string tag = Arg("-captureTag") ?? "capture";
            Directory.CreateDirectory(dir);

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            GameSettings.SetQuality(GameSettings.PresetHigh);
            SkyRig.ApplyEditorState(boot.Region, 14f, 1f, (SkyQuality)GameSettings.Gfx.Sky);
            var poi = boot.Region.Poi("saint_aile");
            // Centre du village en repère Unity, au niveau du sol.
            var centre = new Vector3(poi.X, 0f, -poi.Z);
            centre.y = boot.Region.GroundAt(poi.X, poi.Z);
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[Ch'Mickair] V32 village Saint-Aile : centre {0:0.0} {1:0.0} {2:0.0}", centre.x, centre.y, centre.z));

            boot.TeleportTo(poi);
            Frames(boot, 1.0f);
            hud.CloseOverlays();

            // Direction d'approche : depuis le sud-est (horizontal), la caméra regarde le village.
            var dir2 = new Vector3(0.6f, 0f, 0.8f).normalized;
            Pose(cam, centre, dir2, 500f, 200f);
            Settle(boot, cam, centre, dir2, 500f, 200f, 60);
            Shot(cam, dir, tag + "_500m", w, h);

            Pose(cam, centre, dir2, 2000f, 500f);
            Settle(boot, cam, centre, dir2, 2000f, 500f, 60);
            Shot(cam, dir, tag + "_2km", w, h);

            if (Arg("-diag") == "1") Diagnose(boot, cam, centre, dir2, dir, w, h);

            Debug.Log("[Ch'Mickair] Captures v32 villages (" + tag + ") terminées → " + dir);
        }

        /// <summary>Diagnostic : masque, un à un, les racines de la scène (vue à 2 km) pour trouver l'objet qui produit les blocs.</summary>
        static void Diagnose(ValleyBootstrap boot, Camera cam, Vector3 centre, Vector3 dir, string outDir, int w, int h)
        {
            // Forêt (instances GPU, sans rendus de scène) : composant coupé puis rétabli.
            var forest = UnityEngine.Object.FindAnyObjectByType<ChMickair.Vegetation.ForestStreamer>();
            if (forest != null)
            {
                forest.enabled = false;
                Pose(cam, centre, dir, 2000f, 500f);
                Shot(cam, outDir, "diag_sans_ForestStreamer_2km", w, h);
                forest.enabled = true;
            }
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var r in roots)
            {
                int n = r.GetComponentsInChildren<Renderer>(true).Length;
                Debug.Log($"[Ch'Mickair] V32 diag racine « {r.name} » : {n} rendus, actif {r.activeSelf}");
            }
            foreach (var r in roots)
            {
                if (!r.activeSelf || r.GetComponentsInChildren<Renderer>(true).Length == 0) continue;
                r.SetActive(false);
                Pose(cam, centre, dir, 2000f, 500f);
                Shot(cam, outDir, "diag_sans_" + r.name.Replace(' ', '_') + "_2km", w, h);
                r.SetActive(true);
            }
        }

        /// <summary>Pose la caméra à `dist` m du centre (direction `dir`), `height` m au-dessus du sol, regard vers le village.</summary>
        static void Pose(Camera cam, Vector3 centre, Vector3 dir, float dist, float height)
        {
            var target = centre + Vector3.up * 15f;
            var pos = centre + dir * dist;
            pos.y = centre.y + height;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos));
        }

        /// <summary>Quelques images de jeu (streaming, LOD, ombres) ; la pose est rétablie après chacune.</summary>
        static void Settle(ValleyBootstrap boot, Camera cam, Vector3 centre, Vector3 dir, float dist, float height, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                boot.Frame(Dt, new PlayInput());
                Pose(cam, centre, dir, dist, height);
            }
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] V32 capture : " + name + ".png");
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
