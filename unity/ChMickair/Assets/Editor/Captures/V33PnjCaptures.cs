using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures du lot v33 « PNJ » (repère « quête à faire » au-dessus des personnages, carte avec les repères, dialogue de Bruno) :
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.V33PnjCaptures.Run -captureDir <dossier>
// Sans sauvegarde (inventaire d'essai neuf) : toutes les quêtes sont à prendre au départ, donc tous les repères sont allumés.
namespace ChMickair.EditorTools
{
    public static class V33PnjCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/v33_pnj";
            Directory.CreateDirectory(dir);
            PlayerInventory.UseForTests(new Inventory());
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            Frames(boot, 1.0f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            // 1. Marcel (quête de la cloche à prendre) : repère doré au-dessus de sa tête, à 6 m.
            var marcel = boot.Npcs.Positions["marcel"];
            var m = new SN.Vector2(marcel.X, marcel.Z);
            Place(boot, m + new SN.Vector2(2.5f, -6f), m);
            Frames(boot, 1.2f, new PlayInput());
            Shot(cam, dir, "v33_pnj_reperes_marcel");

            // 2. Bruno : conseil du cobra (dialogue, puis texte).
            var bruno = boot.Npcs.Positions["bruno"];
            var b = new SN.Vector2(bruno.X, bruno.Z);
            Place(boot, b + new SN.Vector2(1.2f, -1.6f), b);   // à 2 m : sous le rayon de conversation (4 m)
            Frames(boot, 0.5f, new PlayInput());
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 0.5f, new PlayInput());
            game.DialogWindow.Perform("tech_cobra");
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v33_pnj_bruno_cobra");
            Frames(boot, Dt, new PlayInput { MenuPressed = true });
            Frames(boot, 0.5f, new PlayInput());

            // 3. Carte (M) avec les repères de quête.
            boot.Hud.ShowMap();
            Frames(boot, 0.6f, new PlayInput());
            Shot(cam, dir, "v33_pnj_carte_reperes");
            boot.Hud.CloseOverlays();
            Frames(boot, 0.5f, new PlayInput());
            Debug.Log("[Ch'Mickair] Captures v33 PNJ terminées → " + dir);
        }

        /// <summary>Pose le randonneur en `from`, face à `to` (même méthode que HikeFlyCaptures).</summary>
        static void Place(ValleyBootstrap boot, SN.Vector2 from, SN.Vector2 to)
        {
            var d = SN.Vector2.Normalize(to - from);
            float heading = Mathf.Atan2(d.X, -d.Y);
            boot.Walker.Teleport(from, heading);
            boot.Walker.StopRoute();
            SetField(boot, "_yaw", heading * Mathf.Rad2Deg);
            SetField(boot, "_pitch", -12f);
            SetField(boot, "_prevPos", boot.Walker.Position);
        }

        static void SetField(object o, string name, object value)
        {
            var f = o.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f == null) Debug.LogError("[Ch'Mickair] Champ introuvable : " + name);
            else f.SetValue(o, value);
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
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
