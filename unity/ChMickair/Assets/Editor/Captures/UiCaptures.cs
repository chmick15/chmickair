using System.IO;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures de l'interface (1600×900) : marche, vol 1re et 3e personne avec vario, compas et jauges,
// GPS, carte (à pied et en vol), menu Partir / Météo / Pilotage / Réglages, bulletin.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.UiCaptures.Run -captureDir <dossier>
// Le scénario passe par le même `Frame` que le jeu (entrées scriptées), comme PlayCaptures.
namespace ChMickair.EditorTools
{
    public static class UiCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/ui";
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
            Debug.Log("[Ch'Mickair] Captures d'interface → " + dir);

            // 1. Menu d'accueil : Météo + bulletin (comme au lancement).
            hud.CloseOverlays();
            hud.OpenStartMenu();
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "ui_menu_meteo");
            hud.OpenMenu(MainMenu.Tab.Sites);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "ui_menu_partir");
            hud.OpenMenu(MainMenu.Tab.Flight);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "ui_menu_pilotage");
            hud.OpenMenu(MainMenu.Tab.Settings);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "ui_menu_reglages");
            hud.ShowBulletin();
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "ui_bulletin");
            hud.CloseOverlays();

            // 2. À pied : HUD de randonnée, puis marche.
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "ui_marche");
            Frames(boot, 4.0f, new PlayInput { Move = new Vector2(0f, 1f) });
            hud.CycleGps();
            Frames(boot, 0.2f, new PlayInput());
            Shot(cam, dir, "ui_marche_gps_compact");
            hud.CycleGps();
            hud.ShowMap();
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "ui_carte_marche");
            hud.CloseOverlays();
            hud.CycleGps();   // masqué → grand (taille par défaut du vol)

            // 3. Décollage : étalage, gonflage, vol.
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 1.0f, new PlayInput());
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 2.0f, new PlayInput());
            Shot(cam, dir, "ui_etalage");
            Frames(boot, 7.0f, new PlayInput());
            var run = new PlayInput { Flight = new FlightInput { MoveForward = 1f, SpeedbarKey = true } };
            Frames(boot, 2.0f, run);
            float t = 0f;
            while (boot.Parapente.CurrentState != Paraglider.State.Flying && t < 40f)
            {
                Frames(boot, 0.5f, run);
                t += 0.5f;
            }
            Frames(boot, 4.0f, new PlayInput());
            Shot(cam, dir, "ui_vol_1re_personne");
            Frames(boot, Dt, new PlayInput { ViewPressed = true });
            Frames(boot, 2.0f, new PlayInput { Flight = new FlightInput { BrakeLeftKey = true } });
            Shot(cam, dir, "ui_vol_3e_personne_virage");
            Frames(boot, 20f, new PlayInput());
            hud.ShowMap();
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "ui_carte_vol");
            hud.CloseOverlays();
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "ui_vol_gps");
            hud.OpenMenu(MainMenu.Tab.Flight);
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "ui_menu_pilotage_en_vol");
            hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] Captures d'interface terminées.");
        }

        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, input);
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, W, H);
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
