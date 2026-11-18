using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures des textes qui citent une touche (jetons {k:x}), sur une disposition forcée AZERTY puis QWERTY.
// Sortie : docs/captures/jeu/v12_touches_<disposition>_*.png (ou -captureDir). Journal : la table lettre → libellé
// et les textes résolus, pour chaque disposition.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.KeyLabelCaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class KeyLabelCaptures
    {
        const float Dt = 1f / 60f;

        public static void Run()
        {
            int w = 1600, h = 900;
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(dir);

            // Disposition réelle de la machine de capture, pour le journal.
            Loc.ForceKeyLayout(null);
            Debug.Log("[Ch'Mickair] Touches, disposition réelle : " + Table());

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            // Première disposition forcée avant la construction de l'interface : aucun abonné à rebâtir.
            Loc.ForceKeyLayout("azerty");
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            int lang = Loc.LangIndex;
            GameSettings.SetLanguage(0);

            Layout(boot, hud, cam, dir, w, h, "azerty");
            Loc.ForceKeyLayout("qwerty");
            CleanOldCanvas(hud);
            Layout(boot, hud, cam, dir, w, h, "qwerty");

            Loc.ForceKeyLayout(null);
            GameSettings.SetLanguage(lang);
            hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] Captures des touches terminées.");
        }

        static void Layout(ValleyBootstrap boot, PlayHud hud, Camera cam, string dir, int w, int h, string layout)
        {
            Debug.Log("[Ch'Mickair] Disposition " + layout + " : " + Table());
            Debug.Log("[Ch'Mickair] " + layout + " — HELP_HIKE : " + Loc.Get("HELP_HIKE"));
            Debug.Log("[Ch'Mickair] " + layout + " — HELP_FLIGHT : " + Loc.Get("HELP_FLIGHT"));
            Debug.Log("[Ch'Mickair] " + layout + " — REC_1 : " + Loc.Get("REC_1") + " | REC_3 : " + Loc.Get("REC_3"));
            Debug.Log("[Ch'Mickair] " + layout + " — MENU_CONTROLS : " + Loc.Get("MENU_CONTROLS"));

            // Marche : aide du randonneur.
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            Shot(cam, dir, "v12_touches_" + layout + "_1_marche", w, h);

            // Vol : aide du pilotage.
            boot.StartFlightForBench(250f, 0f);
            Frames(boot, 2.5f);
            Shot(cam, dir, "v12_touches_" + layout + "_2_vol", w, h);

            // Menu : pilotage et réglages (commandes), pied de page.
            hud.OpenMenu(MainMenu.Tab.Flight);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v12_touches_" + layout + "_3_menu_pilotage", w, h);
            hud.OpenMenu(MainMenu.Tab.Settings);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v12_touches_" + layout + "_4_menu_reglages", w, h);
            hud.CloseOverlays();

            // Carte : fermeture (M).
            hud.ShowMap();
            Frames(boot, 0.4f);
            Shot(cam, dir, "v12_touches_" + layout + "_5_carte", w, h);
            hud.CloseOverlays();
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.3f);
        }

        // Le canevas du HUD est reconstruit au changement de disposition : l'ancien ne doit pas apparaître dans la capture.
        static void CleanOldCanvas(PlayHud hud)
        {
            var current = typeof(PlayHud).GetField("_canvasGo", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(hud) as GameObject;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.name == "PlayCanvas" && c.gameObject != current) Object.DestroyImmediate(c.gameObject);
        }

        static string Table()
        {
            var sb = new System.Text.StringBuilder();
            for (char c = 'a'; c <= 'z'; c++) sb.Append(char.ToUpperInvariant(c)).Append('=').Append(Loc.KeyLabel(c)).Append(' ');
            return sb.ToString().TrimEnd();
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

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
