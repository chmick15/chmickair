using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures du bloc 4 : écran titre, écran de chargement, menu pause (en-tête logo, bouton « Retour au jeu » teal),
// en FR / EN / ES, à 100 % et 150 % de taille du texte. Rendu GPU requis :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BrandScreensCaptures.Run -captureDir <dossier> [-captureSize 1600x900]
// Sorties : <dossier>/{titre,chargement,menu}_<fr|en|es>_<100|150>.png
namespace ChMickair.EditorTools
{
    public static class BrandScreensCaptures
    {
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/brand_ecrans";
            Directory.CreateDirectory(dir);
            var size = (Arg("-captureSize") ?? "1600x900").Split('x');
            int w = int.Parse(size[0]), h = int.Parse(size[1]);
            string[] langs = { "fr", "en", "es" };
            int[] scales = { 0, 2 };   // 100 %, 150 %
            string only = Arg("-captureOnly");   // ex. « fr_100 » : une seule combinaison
            for (int li = 0; li < 3; li++)
                foreach (int sc in scales)
                {
                    GameSettings.SetLanguage(li);
                    GameSettings.SetTextScaleIndex(sc);
                    string tag = langs[li] + "_" + (sc == 0 ? "100" : "150");
                    if (only != null && only != tag) continue;

                    EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
                    var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
                    var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
                    ts.Build(); ts.Refresh();
                    for (int i = 0; i < 80; i++) ts.Frame(Dt);
                    FocusOn("TITLE_CREDITS", ts);   // le focus (or) ne doit pas masquer la couleur du bouton principal (teal)
                    Shot(cam, dir, "titre_" + tag, w, h);

                    PlayerInventory.UseForTests(new Inventory { Coins = 40 });
                    EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
                    var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
                    boot.EnsureInit();
                    var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_brand_" + tag + ".json"));
                    boot.TeleportTo(boot.Region.Poi("deco_alpages"));
                    for (int i = 0; i < 40; i++) boot.Frame(Dt, new PlayInput());
                    LoadingVeil.Show();
                    LoadingVeil.SetProgress(0.6f);
                    for (int i = 0; i < 30; i++) boot.Frame(Dt, new PlayInput());
                    Shot(boot.Cam, dir, "chargement_" + tag, w, h);
                    LoadingVeil.Discard();
                    boot.Hud.OpenMenu(MainMenu.Tab.Sites);
                    for (int i = 0; i < 40; i++) boot.Frame(Dt, new PlayInput());
                    FocusOn("MENU_TAB_GEAR", null);
                    for (int i = 0; i < 4; i++) boot.Frame(Dt, new PlayInput());
                    Shot(boot.Cam, dir, "menu_" + tag, w, h);
                    boot.Hud.CloseOverlays();
                }
            GameSettings.SetTextScaleIndex(0);
            Debug.Log("[Ch'Mickair] Captures du bloc 4 → " + dir);
        }

        static void FocusOn(string key, TitleScreen ts)
        {
            string text = Loc.Get(key);
            foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                var t = b.GetComponentInChildren<TMPro.TMP_Text>();
                if (t == null || !t.text.Contains(text)) continue;
                UiKit.Events?.SetSelectedGameObject(b.gameObject);
                if (ts != null) for (int i = 0; i < 4; i++) ts.Frame(Dt);
                return;
            }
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
