using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v22 (nouvelles fonctions) : écran « Ton pilote » (homme et femme, FR), pilote femme en jeu, mini-carte à pied
// (vue complète, sans chevauchement), vélo à l'arrêt, vélo en roulant, message secret « bicicleta ».
// Une exécution par lot ; sortie : -captureDir (scratchpad). Sans sauvegarde écrite (inventaire d'essai).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V22NewCaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V22NewCaptures
    {
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/v22"));
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(0);
            GameSettings.SetTextScaleIndex(0);
            TitleCaptures(dir);
            HikeCaptures(dir);
            Debug.Log("[Ch'Mickair] captures v22 écrites : " + dir);
        }

        /// <summary>Écran « Ton pilote » : homme, puis femme (aperçu 3D et champ du nom).</summary>
        static void TitleCaptures(string dir)
        {
            foreach (var sex in new[] { PilotSex.Man, PilotSex.Woman })
            {
                var inv = new Inventory { PilotSex = sex, PilotName = "Pilote" };
                PlayerInventory.UseForTests(inv, firstLaunch: true);
                EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
                var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
                var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
                if (ts == null || cam == null) { Debug.LogError("[Ch'Mickair] Pas d'écran titre."); return; }
                ts.Build();
                ts.ShowDialog(TitleScreen.TitleDialog.Pilot, null);
                Settle(ts, 2.0f);
                Shot(cam, dir, "v22_pilote_" + (sex == PilotSex.Woman ? "femme" : "homme") + "_fr");
            }
        }

        /// <summary>À pied : pilote femme en jeu, mini-carte, vélo à l'arrêt, message secret, vélo en roulant.</summary>
        static void HikeCaptures(string dir)
        {
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Simple, PilotSex = PilotSex.Woman, PilotName = "Anaïs" };
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.8f);
            boot.ApplyEquipment(inv);
            Frames(boot, 0.6f);

            // Pilote femme en jeu, mini-carte affichée (vue complète du HUD).
            Frames(boot, 1.0f);
            Shot(boot.Cam, dir, "v22_pilote_femme_en_jeu");

            // Message secret (v27 : la frappe des lettres n'existe plus, le code se saisit dans Réglages) : image neutre.
            var secret = new PlayInput();
            game.HikeFrame(Dt, ref secret);
            Frames(boot, 1.0f);
            Shot(boot.Cam, dir, "v22_message_secret");

            // Vélo à l'arrêt, à côté du randonneur (sur un sentier, face à la carte).
            Frames(boot, 0.6f);
            Shot(boot.Cam, dir, "v22_velo_a_l_arret");

            // Monter (K), rouler sur le sentier en tenant la direction avant.
            var trail = boot.Region.Trails[0];
            var p = trail.Points[trail.Points.Length / 2];
            boot.Walker.Teleport(new SN.Vector2(p.X, p.Y));
            var mount = new PlayInput { BikePressed = true };
            game.HikeFrame(Dt, ref mount);
            for (int i = 0; i < 60 * 6; i++)
            {
                boot.Frame(Dt, new PlayInput { Move = new Vector2(0f, 1f) });
            }
            Frames(boot, 0.3f);
            Shot(boot.Cam, dir, "v22_velo_en_roulant");
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static readonly Vector3 PilotStageOrigin = new Vector3(600f, -4000f, 0f);

        /// <summary>Laisse le titre et l'aperçu 3D se mettre en place (le driver de l'aperçu ne tourne pas en batch : on le fait tourner ici).</summary>
        static void Settle(TitleScreen ts, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++)
            {
                ts.Frame(Dt);
                GearPreview.Get("pilote", PilotStageOrigin, 440, 520, null).Tick(Dt);
            }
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
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
