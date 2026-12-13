using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures du lot v33 « ÉNIGMES » (Aubin, ermite conteur : repère, énigme, indices, réaction après le code, carte) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33EnigmesCaptures.Run -captureDir <dossier> -capLang fr|es
// (avec graphismes, sans --nographics). Inventaire d'essai neuf : Aubin attend sa première énigme ; le code « parapente »
// est saisi au milieu de la séquence (SecretCodes.Redeem, comme dans Réglages) pour la capture de réaction.
namespace ChMickair.EditorTools
{
    public static class V33EnigmesCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/v33_enigmes";
            string lang = Arg("-capLang") ?? "fr";
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(lang == "es" ? 2 : lang == "en" ? 1 : 0);
            var inv = new Inventory();
            PlayerInventory.UseForTests(inv);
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

            // 1. Aubin dans son lieu, repère de quête (énigme à poser) au-dessus de sa tête.
            var p = boot.Npcs.Positions[RiddleRules.SageId];
            var a = new SN.Vector2(p.X, p.Z);
            Place(boot, a + new SN.Vector2(2.5f, -6f), a);   // vue de loin : le repère est visible au-dessus de sa tête
            Frames(boot, 1.2f, new PlayInput());
            Shot(cam, dir, $"v33_enigmes_{lang}_repere_aubin");
            Place(boot, a + new SN.Vector2(1.2f, -1.6f), a);   // à 2 m : sous le rayon de conversation (4 m)

            // 2. Conversation : l'énigme (première visite).
            Frames(boot, 0.5f, new PlayInput());
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 0.5f, new PlayInput());
            game.DialogWindow.Perform(RiddleRules.ActionAsk + SecretCodes.CoinsCode);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, $"v33_enigmes_{lang}_enigme");

            // 3. Deuxième visite : indice 2, puis indice 3 (le plus direct).
            game.DialogWindow.Perform(RiddleRules.ActionHint + SecretCodes.CoinsCode);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, $"v33_enigmes_{lang}_indice2");
            game.DialogWindow.Perform(RiddleRules.ActionHint + SecretCodes.CoinsCode);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, $"v33_enigmes_{lang}_indice3");

            // 3 bis. « Proposer une réponse » : la saisie s'ouvre (clavier ou clavier à l'écran de la manette).
            game.DialogWindow.Perform(RiddleRules.ActionAnswer);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, $"v33_enigmes_{lang}_reponse");
            game.CloseWindow();
            Frames(boot, 0.5f, new PlayInput());
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 0.5f, new PlayInput());

            // 4. Le code est trouvé (saisi dans Réglages) : Aubin réagit et propose la récompense.
            SecretCodes.Redeem(inv, SecretCodes.CoinsCode);
            game.CloseWindow();
            Frames(boot, 0.5f, new PlayInput());
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, $"v33_enigmes_{lang}_reaction_code");

            // 5. Carte : Aubin est rencontré, son repère et sa cabane apparaissent.
            game.CloseWindow();
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.ShowMap();
            Frames(boot, 0.6f, new PlayInput());
            Shot(cam, dir, $"v33_enigmes_{lang}_carte");
            boot.Hud.CloseOverlays();
            Frames(boot, 0.5f, new PlayInput());
            Debug.Log("[Ch'Mickair] Captures v33 énigmes (" + lang + ") terminées → " + dir);
        }

        /// <summary>Pose le randonneur en `from`, face à `to` (même méthode que V33PnjCaptures).</summary>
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
