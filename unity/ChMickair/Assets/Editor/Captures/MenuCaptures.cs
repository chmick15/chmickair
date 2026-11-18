using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Captures du menu principal (Échap) : les cinq onglets (Aller à…, Équipement, Météo, Pilotage, Réglages), le focus
// clavier, le bouton Quitter au focus (rouge) et le dialogue « Quitter le jeu ? », en français, anglais et espagnol.
// Sortie : docs/captures/menu/v15_*.png (ou -captureDir).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.MenuCaptures.Run -captureDir <dossier>
// 1280×720 : -captureW 1280 -captureH 720 -screen-width 1280 -screen-height 720 (le canevas suit la taille d'écran).
namespace ChMickair.EditorTools
{
    public static class MenuCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            int w = ArgInt("-captureW", 1600), h = ArgInt("-captureH", 900);
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            string tag = w == 1600 && h == 900 ? "" : "_" + w + "x" + h;
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            int lang = Loc.LangIndex;
            // Partie commencée (la vallée est déjà quittée) : le menu propose « Reprendre ».
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Debug.Log("[Ch'Mickair] Captures du menu → " + dir + " (" + w + "×" + h + ")");

            // 1. Français : les cinq onglets, le focus clavier, Quitter au focus, le dialogue ; puis la carte.
            hud.CloseOverlays();
            Tabs(boot, hud, cam, dir, "", tag, w, h, true);
            hud.CloseOverlays();
            hud.ShowMap();
            Frames(boot, 0.3f);
            Shot(cam, dir, "v15_carte_vide" + tag, w, h);
            var map = typeof(PlayHud).GetField("_map", Priv)?.GetValue(hud) as MapScreen;
            if (map != null) map.Select("deco_alpages");
            Frames(boot, 0.3f);
            Shot(cam, dir, "v15_carte_fiche" + tag, w, h);
            hud.CloseOverlays();

            // 2. Anglais et espagnol : les onglets et le dialogue (textes plus longs).
            SetLanguageAndShoot(boot, hud, cam, dir, tag, w, h, 1, "_en");
            SetLanguageAndShoot(boot, hud, cam, dir, tag, w, h, 2, "_es");

            GameSettings.SetLanguage(lang);
            hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] Captures du menu terminées.");
        }

        static void SetLanguageAndShoot(ValleyBootstrap boot, PlayHud hud, Camera cam, string dir, string tag, int w, int h, int index, string suffix)
        {
            hud.CloseOverlays();
            GameSettings.SetLanguage(index);
            // Le canevas du HUD est reconstruit : l'ancien, détruit en fin d'image, ne doit pas apparaître dans la capture.
            var current = typeof(PlayHud).GetField("_canvasGo", Priv)?.GetValue(hud) as GameObject;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.name == "PlayCanvas" && c.gameObject != current) Object.DestroyImmediate(c.gameObject);
            Tabs(boot, hud, cam, dir, suffix, tag, w, h, false);
            hud.CloseOverlays();
        }

        /// <summary>Les cinq onglets, puis Quitter au focus clavier (rouge) et le dialogue. En français, le focus
        /// du réglage de vitesse est aussi capturé (cadre doré du clavier).</summary>
        static void Tabs(ValleyBootstrap boot, PlayHud hud, Camera cam, string dir, string suffix, string tag, int w, int h, bool french)
        {
            hud.OpenMenu(MainMenu.Tab.Sites);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v15_menu_aller" + suffix + tag, w, h);
            hud.OpenMenu(MainMenu.Tab.Missions);   // v17 (lot 7) : fiche des leçons, retours à la ligne et pied de page
            Frames(boot, 0.5f);
            Shot(cam, dir, "v15_menu_missions" + suffix + tag, w, h);
            hud.OpenMenu(MainMenu.Tab.Gear);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v15_menu_equipement" + suffix + tag, w, h);
            hud.OpenMenu(MainMenu.Tab.Weather);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v15_menu_meteo" + suffix + tag, w, h);
            hud.OpenMenu(MainMenu.Tab.Flight);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v15_menu_pilotage" + suffix + tag, w, h);
            hud.OpenMenu(MainMenu.Tab.Settings);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v15_menu_reglages" + suffix + tag, w, h);

            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            var quit = typeof(MainMenu).GetField("_quit", Priv)?.GetValue(menu) as Button;
            if (quit == null) return;

            // Focus clavier sur la vitesse de marche (réglages, français) : cadre doré.
            if (french)
            {
                UiKit.KeyboardNav = true;
                string speedLabel = Loc.Get("SPEED_REAL");
                foreach (var b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                {
                    var t = b.GetComponentInChildren<TMP_Text>();
                    if (b.gameObject.activeInHierarchy && t != null && t.text.StartsWith(speedLabel))
                    {
                        UiKit.Events.SetSelectedGameObject(b.gameObject);
                        break;
                    }
                }
                Frames(boot, 0.2f);
                Shot(cam, dir, "v15_menu_focus_clavier" + tag, w, h);
            }

            // Quitter au focus clavier : rouge (même couleur que le survol). Le fondu des couleurs ne tourne pas
            // pendant les captures d'éditeur : la couleur de focus est donc posée directement.
            hud.OpenMenu(MainMenu.Tab.Weather);
            UiKit.KeyboardNav = true;
            UiKit.Events.SetSelectedGameObject(quit.gameObject);
            quit.targetGraphic.color = UiKit.DangerHigh;
            Frames(boot, 0.2f);
            Shot(cam, dir, "v15_menu_quitter_focus" + suffix + tag, w, h);
            UiKit.KeyboardNav = false;

            // Dialogue « Quitter le jeu ? » (le même clic que le joueur).
            quit.onClick.Invoke();
            Frames(boot, 0.3f);
            Shot(cam, dir, "v15_menu_quitter_dialogue" + suffix + tag, w, h);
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
            Object.DestroyImmediate(tex);
        }

        static int ArgInt(string name, int fallback)
        {
            string v = Arg(name);
            return int.TryParse(v, out int n) ? n : fallback;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
