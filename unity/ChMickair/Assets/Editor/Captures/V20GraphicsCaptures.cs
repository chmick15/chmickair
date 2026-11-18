using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.Sky;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v20 des préréglages graphiques : la même vue de la vallée en Haut (référence), Bas et Ultra ; l'onglet
// Réglages et le dialogue « Affichage » ; et le contrôle de la forêt pendant un aperçu 3D (reconstructions de
// ForestStreamer : caméra d'aperçu de type Game puis Preview). Aucune écriture dans la sauvegarde du joueur.
// Les réglages graphiques de l'éditeur sont rétablis à la fin.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V20GraphicsCaptures.Run -captureDir <dossier>
// Compilation seule (sans capture) : -executeMethod ChMickair.EditorTools.V20GraphicsCaptures.Ping
namespace ChMickair.EditorTools
{
    public static class V20GraphicsCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>Ne fait rien : vérifie que le projet compile et que la classe se charge.</summary>
        public static void Ping() => Debug.Log("[Ch'Mickair] V20GraphicsCaptures : compilé.");

        public static void Run()
        {
            int w = 1280, h = 720;
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(dir);

            var inv = new Inventory { Coins = 37 };
            PlayerInventory.UseForTests(inv, firstLaunch: false);
            int original = GameSettings.QualityMode;

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            var deco = boot.Region.Poi("deco_alpages");
            boot.TeleportTo(deco);
            Frames(boot, 1.0f);

            // 1. La même vue en Haut (référence), Bas et Ultra : préréglage, ciel (nuages, bloom), ombres, forêt, anticrénelage.
            SkyRig rig = null;
            foreach (int p in new[] { GameSettings.PresetHigh, GameSettings.PresetLow, GameSettings.PresetUltra })
            {
                string name = p == GameSettings.PresetLow ? "bas" : p == GameSettings.PresetUltra ? "ultra" : "haut";
                GameSettings.SetQuality(p);
                var g = GameSettings.Gfx;
                if (rig != null) rig.Dispose();
                rig = SkyRig.ApplyEditorState(boot.Region, 14f, 1f, (SkyQuality)g.Sky);
                rig.SetBloom(g.Bloom);
                Frames(boot, 1.0f);
                hud.CloseOverlays();
                Frames(boot, 0.2f);
                Shot(cam, dir, "v20_graphismes_vallee_" + name, w, h);
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[Ch'Mickair] V20 {0} : rendu {1:0} %, ombres {2:0} m / {3} cascades / {4} px, MSAA {5}, SMAA {6}, forêt {7:0}/{8:0}/{9:0} m, nuages {10}, bloom {11}",
                    name, g.RenderScale * 100f, g.ShadowDistance, g.Cascades, g.ShadowRes, g.Msaa, g.Smaa,
                    g.NearRadius, g.MidRadius, g.FarRadius, (SkyQuality)g.Sky, g.Bloom));
            }

            // 2. Onglet Réglages (même vue) en Bas et Ultra, puis le dialogue « Affichage » (en Haut).
            foreach (int p in new[] { GameSettings.PresetLow, GameSettings.PresetUltra, GameSettings.PresetHigh })
            {
                string name = p == GameSettings.PresetLow ? "bas" : p == GameSettings.PresetUltra ? "ultra" : "haut";
                GameSettings.SetQuality(p);
                hud.CloseOverlays();
                hud.OpenMenu(MainMenu.Tab.Settings);
                Frames(boot, 0.6f);
                Shot(cam, dir, "v20_graphismes_reglages_" + name, w, h);
            }
            Invoke(menu, "OpenDisplay");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v20_graphismes_affichage", w, h);
            Invoke(menu, "HideDisplay");
            hud.CloseOverlays();

            // 3. Forêt pendant un aperçu 3D (onglet Équipement) : la caméra d'aperçu était de type Game (reconstructions à
            // chaque image), elle est maintenant de type Preview. Mesure des deux, même pose.
            var forest = UnityEngine.Object.FindAnyObjectByType<ChMickair.Vegetation.ForestStreamer>();
            int before = MeasurePreview(boot, forest, CameraType.Game);
            int after = MeasurePreview(boot, forest, CameraType.Preview);
            Debug.Log(string.Format("[Ch'Mickair] V20 forêt : reconstructions pendant l'aperçu 3D × 3 images : caméra Game {0}, caméra Preview {1}.",
                before, after));

            hud.CloseOverlays();
            GameSettings.SetQuality(original);
            Debug.Log("[Ch'Mickair] Captures v20 graphismes terminées → " + dir);
        }

        /// <summary>Rend trois fois la vignette d'un article (aperçu 3D) en alternant avec un rendu de la caméra de jeu, avec la
        /// caméra d'aperçu du type donné ; renvoie le nombre de reconstructions de la forêt pendant ce temps.</summary>
        static int MeasurePreview(ValleyBootstrap boot, ChMickair.Vegetation.ForestStreamer forest, CameraType type)
        {
            foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                if (c.name == "Camera apercu") c.cameraType = type;
            string article = null;
            foreach (var a in ShopCatalog.All) { article = a.Id; break; }
            int r0 = forest != null ? forest.Rebuilds : 0;
            for (int i = 0; i < 3; i++)
            {
                boot.Cam.Render();
                GearThumbs.Clear();
                GearThumbs.Of(PlayerInventory.Shared, article, boot.Cam);
            }
            boot.Cam.Render();
            int r1 = forest != null ? forest.Rebuilds : 0;
            GearThumbs.Clear();
            return r1 - r0;
        }

        static void Invoke(object target, string method, params object[] args)
        {
            if (target == null) return;
            var m = target.GetType().GetMethod(method, Priv | BindingFlags.Public);
            if (m == null) { Debug.LogWarning("[Ch'Mickair] méthode absente : " + method); return; }
            m.Invoke(target, args);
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
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
