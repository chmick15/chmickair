using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v32 « contenu » (défis sommet et photo, repère des décollages à pied), avec graphismes :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V32ContenuCaptures.Run -captureDir <dossier>
// Scénario scripté par le même Frame que le jeu ; sans sauvegarde (savePath null) : état de départ propre.
namespace ChMickair.EditorTools
{
    public static class V32ContenuCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/v32_contenu";
            Directory.CreateDirectory(dir);
            // Inventaire d'essai : la sauvegarde du joueur n'est ni lue ni écrite.
            PlayerInventory.UseForTests(new ChMickair.Sim.Inventory());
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
            var region = boot.Region;
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            // 1. Repère du décollage à pied : Décollage des Alpages, vu à pied à une dizaine de mètres.
            var alpages = region.Poi("deco_alpages");
            Place(boot, new SN.Vector2(alpages.X - 9f, alpages.Z - 9f), new SN.Vector2(alpages.X, alpages.Z));
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "v32_repere_decollage_pied");

            // 2. Photo : Saint-Aile vue de 200 m (le village dans le viseur, 8 m au-dessus de son repère).
            var village = region.Poi("saint_aile");
            Place(boot, new SN.Vector2(village.X, village.Z + 200f), new SN.Vector2(village.X, village.Z));
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "v32_photo_cadrage");
            Frames(boot, Dt, new PlayInput { PhotoPressed = true });
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v32_photo_reussie");

            var prog = new ChallengeProgress(game.Inv.Flags);
            Debug.Log("[Ch'Mickair] v32 captures : photo Saint-Aile " + (prog.PhotoDone("photo_saint_aile") ? "réussie" : "non réussie")
                      + ", pièces " + game.Inv.Coins + ", dossier " + dir);
        }

        /// <summary>Pose le randonneur en `from`, face à `to` (cap de la marche et de la caméra).</summary>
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
            var f = o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null) Debug.LogError("[Ch'Mickair] Champ introuvable : " + name);
            else f.SetValue(o, value);
        }

        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, input);
        }

        /// <summary>Image du jeu composée avec l'interface (même méthode que les autres captures du Hike &amp; Fly).</summary>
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
