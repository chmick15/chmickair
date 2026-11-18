using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.Audio;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures de l'écran titre (v20) et image de fond.
//  1. Background : rend la vallée (vue aérienne, comme la capture c_aerial_valley) et écrit StreamingAssets/Titre/fond_vallee.jpg,
//     image fixe de l'écran titre (1920 × 1080).
//       tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V20TitleCaptures.Background
//  2. Run : écran titre (FR et ES, avec et sans progression), dialogues Réglages, Crédits, Recommencer, transition.
//     Sortie : -captureDir (défaut docs/captures/menu), noms v20_titre_*.png. Avec GPU (sans --nographics).
//       tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V20TitleCaptures.Run
namespace ChMickair.EditorTools
{
    public static class V20TitleCaptures
    {
        const float Dt = 1f / 60f;

        public static void Background()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
            var cam = new GameObject("CaptureFondTitre").AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 80000f;
            cam.fieldOfView = 60f;
            // Vue aérienne de la vallée depuis les alpages (cap 230°, plongée 18°), comme la capture c_aerial_valley.
            var p = region.Poi("deco_alpages");
            float hr = 230f * Mathf.Deg2Rad;
            var fwd = new Vector2(Mathf.Sin(hr), -Mathf.Cos(hr));
            float back = -300f;
            float x = p.X - fwd.x * back * -1f, z = p.Z - fwd.y * back * -1f;
            float y = region.GroundAt(x, z) + 900f;
            cam.transform.position = new Vector3(x, y, -z);
            cam.transform.rotation = Quaternion.Euler(-18f, 230f, 0f);

            int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)) t.Flush();
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            string dir = Path.Combine(Application.streamingAssetsPath, "Titre");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "fond_vallee.jpg");
            File.WriteAllBytes(path, ImageConversion.EncodeToJPG(tex, 90));
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log("[Ch'Mickair] Fond de l'écran titre écrit : " + path);
        }

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(dir);
            int lang = Loc.LangIndex;
            EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
            var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (ts == null || cam == null) { Debug.LogError("[Ch'Mickair] Pas d'écran titre dans la scène Titre."); return; }
            UseNoProgress();   // avant la construction : le titre lit l'état de progression à la mise en page
            ts.Build();
            Debug.Log("[Ch'Mickair] Captures écran titre v20 → " + dir);

            // Français : sans progression, puis avec (lieu et pièces), recommencer, réglages, crédits, transition.
            GameSettings.SetLanguage(0);
            ts.Refresh();
            Settle(ts);
            Shot(cam, dir, "v20_titre_fr_sans_progression");
            UseProgress();
            ts.Refresh();
            Settle(ts);
            Shot(cam, dir, "v20_titre_fr_avec_progression");
            ts.ShowDialog(TitleScreen.TitleDialog.Restart, null);
            Settle(ts);
            Shot(cam, dir, "v20_titre_recommencer_fr");
            ts.ShowDialog(TitleScreen.TitleDialog.Settings, null);
            Settle(ts);
            Shot(cam, dir, "v20_titre_reglages_fr");
            ts.ShowDialog(TitleScreen.TitleDialog.Credits, null);
            Settle(ts);
            Shot(cam, dir, "v20_titre_credits_fr");
            ts.ShowDialog(TitleScreen.TitleDialog.Quit, null);
            Settle(ts);
            Shot(cam, dir, "v20_titre_quitter_fr");
            ts.ShowDialog(TitleScreen.TitleDialog.None, null);
            ts.SetFade(0.5f);   // milieu du fondu : pas d'image entre-temps (le fondu s'arrête)
            Shot(cam, dir, "v20_titre_transition");
            ts.SetFade(0f);

            // Espagnol : avec progression, puis sans.
            GameSettings.SetLanguage(2);
            Settle(ts);
            Shot(cam, dir, "v20_titre_es_avec_progression");
            UseNoProgress();
            ts.Refresh();
            Settle(ts);
            Shot(cam, dir, "v20_titre_es_sans_progression");
            ts.ShowDialog(TitleScreen.TitleDialog.Credits, null);
            Settle(ts);
            Shot(cam, dir, "v20_titre_credits_es");
            ts.ShowDialog(TitleScreen.TitleDialog.None, null);

            GameSettings.SetLanguage(lang);
            Debug.Log("[Ch'Mickair] Captures écran titre v20 terminées.");
        }

        /// <summary>Écran de chargement (barre à 95 %, avant la construction de la vallée) et menu Échap (pied : « Retour au titre »).
        ///   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V20TitleCaptures.Ingame -captureDir <dossier>
        /// Avec GPU. Noms : v20_chargement, v20_menu_jeu_pied.</summary>
        public static void Ingame()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var cam = boot.Cam;
            LoadingVeil.Show();
            LoadingVeil.SetProgress(0.95f);
            for (int i = 0; i < 12; i++) boot.Frame(Dt, new PlayInput());
            Shot(cam, dir, "v20_chargement");
            LoadingVeil.Discard();
            boot.Hud.OpenMenu(MainMenu.Tab.Weather);
            for (int i = 0; i < 40; i++) boot.Frame(Dt, new PlayInput());
            Shot(cam, dir, "v20_menu_jeu_pied");
            boot.Hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] Captures chargement et menu v20 terminées.");
        }

        static void UseNoProgress() => PlayerInventory.UseForTests(new ChMickair.Sim.Inventory(), firstLaunch: true);

        static void UseProgress()
        {
            var inv = new ChMickair.Sim.Inventory { Coins = 120 };
            ResumePoint.Record(inv, 0f, 0f, "vallee_mickair", "saint_aile");
            PlayerInventory.UseForTests(inv, firstLaunch: false);
        }

        /// <summary>Laisse le fondu d'ouverture et la mise en page se faire (images d'interface, focus).</summary>
        static void Settle(TitleScreen ts, float seconds = 1.2f)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) ts.Frame(Dt);
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, 1600, 900);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] capture " + name);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
