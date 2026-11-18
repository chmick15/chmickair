using System.IO;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures des lots 2 et 3 (v17) : indicateur d'approche vert et rouge, crash avec l'aide « Tiens les freins », HUD en vol
// complet, réduit et immersion. Le parapente est piloté par la simulation (vitesses de descente posées pour les cas limites).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V17LotCaptures.Run -captureDir <dossier absolu>
// (avec GPU, sans --nographics). Images 1600×900.
namespace ChMickair.EditorTools
{
    public static class V17LotCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/lot23";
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
            GameSettings.SetHudMode(GameSettings.HudFull);

            // 1. Approche sous 3 m, dans les limites : panneau vert.
            // Le vol de banc part à vitesse de trajet : on freine (S) en descendant jusqu'à passer sous 3 m, puis on attend
            // un instant où toutes les limites sont tenues (vert). Sans vert au bout de 40 s, la capture reste rouge/orange.
            boot.StartFlightForBench(12f, 0f);
            var braking = new PlayInput { Flight = new FlightInput { BrakesBothKey = true } };
            var pg = boot.Parapente;
            for (int i = 0; i < 40 * 60; i++)
            {
                boot.Frame(Dt, braking);
                if (pg.CurrentState != Paraglider.State.Flying) break;
                var r = ApproachAdvisor.Evaluate(true, pg.HeightAboveGround(), pg.CollapsedFraction, pg.PilotDescentMs, pg.PilotLateralMs, pg.PilotAlignedMs);
                if (r.Level == ApproachLevel.Good && pg.HeightAboveGround() < 2.6f) break;
            }
            Debug.Log("[Ch'Mickair] approche vert : hauteur " + pg.HeightAboveGround().ToString("0.0") + " m, descente " + pg.PilotDescentMs.ToString("0.0") + ", dérive " + pg.PilotLateralMs.ToString("0.0") + ", vitesse " + pg.PilotAlignedMs.ToString("0.0"));
            Frames(boot, 0.1f);
            Shot(cam, dir, "v17_sol_approche_vert");

            // Posé : les freins restent tenus jusqu'au toucher (arrondi), puis l'aide du posé (une seule ligne) est prise.
            for (int i = 0; i < 20 * 60 && (pg.CurrentState == Paraglider.State.Flying || pg.CurrentState == Paraglider.State.Ground
                                            || pg.CurrentState == Paraglider.State.Settling); i++)
                boot.Frame(Dt, braking);
            Frames(boot, 0.8f);
            Shot(cam, dir, "v17_sol_pose_aide");

            // 2. Approche sous 3 m, descente trop rapide (4 m/s) : panneau rouge, conseil « arrondis plus tard et plus ferme ».
            boot.StartFlightForBench(2.4f, 0f);
            boot.Parapente.Pilot.Velocity = new System.Numerics.Vector3(0f, -4f, 0f);
            Frames(boot, 0.05f);
            Shot(cam, dir, "v17_sol_approche_rouge");

            // 3. Crash (descente 9 m/s) : le pilote est couché, la voile n'est pas encore affalée : « Tiens les freins ».
            boot.StartFlightForBench(1.5f, 0f);
            boot.Parapente.Pilot.Velocity = new System.Numerics.Vector3(0f, -9f, 0f);
            Frames(boot, 0.4f);
            Shot(cam, dir, "v17_sol_crash_freins");

            // 4. HUD en vol : complet, réduit, immersion (même vol, à 120 m).
            boot.StartFlightForBench(120f, 0f);
            Frames(boot, 1.5f);
            GameSettings.SetHudMode(GameSettings.HudFull);
            Frames(boot, 0.3f);
            Shot(cam, dir, "v17_hud_complet");
            GameSettings.SetHudMode(GameSettings.HudReduced);
            Frames(boot, 0.3f);
            Shot(cam, dir, "v17_hud_reduit");
            GameSettings.SetHudMode(GameSettings.HudImmersion);
            Frames(boot, 0.3f);
            Shot(cam, dir, "v17_hud_immersion");
            GameSettings.SetHudMode(GameSettings.HudFull);
            hud.CloseOverlays();

            // 5. Réglages : interface en vol, IPS, champ de vision (onglet Réglages).
            hud.OpenMenu(MainMenu.Tab.Settings);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v17_reglages_interface");
            hud.CloseOverlays();

            Debug.Log("[Ch'Mickair] Captures lot 2-3 terminées.");
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] capture " + name);
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
