using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Captures d'accessibilité (v20) : Réglages (affichage : taille du texte, réduire les effets, daltonien) à 100 et 150 %,
// HUD à 150 % et à 100 % sur l'herbe (messages), approche en palette standard et daltonienne, carte en daltonien.
// Les réglages du joueur sont remis à leur valeur d'avant à la fin.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V20AccessCaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V20AccessCaptures
    {
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(dir);
            int oldScale = GameSettings.TextScaleIndex;
            bool oldReduce = GameSettings.ReduceEffects, oldBlind = GameSettings.ColorBlind;

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            Frames(boot, 0.5f);
            var hud = boot.Hud;
            var cam = boot.Cam;

            // 1. HUD à pied, texte à 150 % (message, aide, guidage, stats), puis 100 % sur l'herbe (contraste des messages).
            GameSettings.SetTextScaleIndex(2);
            hud.Message("Atterrissage : vise la zone plate, le vent tourne à l'approche", 60f);
            Frames(boot, 0.6f);
            Shot(cam, dir, "v20_access_hud_150", 1600, 900);

            GameSettings.SetTextScaleIndex(0);
            hud.Message("Atterrissage : vise la zone plate, le vent tourne à l'approche", 60f);
            Frames(boot, 0.6f);
            Shot(cam, dir, "v20_access_hud_contraste_100", 1600, 900);

            // 2. Approche : palette standard puis daltonienne (forme, libellé et couleur), avec un bon posé et un hors limites.
            var canvasGo = new GameObject("CaptureApproche");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            var panel = new ApproachPanel();
            panel.Build(canvasGo.transform);
            var bad = new ApproachReading(ApproachLevel.Bad, ApproachIssue.Descent, ApproachAdvice.Flare, 3.1f, 0.4f, 5f);
            var near = new ApproachReading(ApproachLevel.Near, ApproachIssue.Lateral, ApproachAdvice.Wind, 2.2f, 2.3f, 4f);
            var good = new ApproachReading(ApproachLevel.Good, ApproachIssue.None, ApproachAdvice.None, 1.2f, 0.3f, 4f);

            GameSettings.SetColorBlind(false);
            panel.Set(bad, false);
            Frames(boot, 0.3f);
            Shot(cam, dir, "v20_access_approche_standard_100", 1600, 900);

            GameSettings.SetColorBlind(true);
            panel.Set(bad, false);
            Frames(boot, 0.3f);
            Shot(cam, dir, "v20_access_approche_daltonien_100", 1600, 900);
            panel.Set(near, false);
            Frames(boot, 0.3f);
            Shot(cam, dir, "v20_access_approche_daltonien_proche", 1600, 900);
            panel.Set(good, false);
            Frames(boot, 0.3f);
            Shot(cam, dir, "v20_access_approche_daltonien_bon", 1600, 900);
            Object.DestroyImmediate(canvasGo);

            // 3. Carte en daltonien : formes par type de lieu (rond, carré, triangle).
            hud.ShowMap();
            Frames(boot, 0.8f);
            Shot(cam, dir, "v20_access_carte_daltonien", 1600, 900);
            hud.CloseOverlays();
            Frames(boot, 0.3f);

            // 4. Réglages : Affichage (taille du texte, réduire les effets, daltonien), 100 % puis 150 %.
            GameSettings.SetColorBlind(false);
            GameSettings.SetTextScaleIndex(0);
            hud.OpenMenu(MainMenu.Tab.Settings);
            Frames(boot, 0.3f);
            var menu = Priv<MainMenu>(hud, "_menu");
            typeof(MainMenu).GetMethod("OpenDisplay", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(menu, null);
            Frames(boot, 0.3f);
            Shot(cam, dir, "v20_access_reglages_100", 1600, 900);

            GameSettings.SetTextScaleIndex(2);
            GameSettings.SetReduceEffects(true);
            GameSettings.SetColorBlind(true);
            Frames(boot, 0.4f);
            Shot(cam, dir, "v20_access_reglages_150_reduire_daltonien", 1600, 900);

            // Retour aux réglages du joueur.
            GameSettings.SetTextScaleIndex(oldScale);
            GameSettings.SetReduceEffects(oldReduce);
            GameSettings.SetColorBlind(oldBlind);
            Frames(boot, 0.3f);
            hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] Captures d'accessibilité v20 → " + dir);
        }

        static T Priv<T>(object o, string field) where T : class
            => o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public).GetValue(o) as T;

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
    }
}
