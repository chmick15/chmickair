using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures du bloc 3, lots 2 et 3 (2026-12-15) : dialogue Quitter, boutique, GPS + jauges + vario en vol, carte M ; FR 100 % et ES 150 %.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.Bloc3Lot23Captures.Run -captureDir <dossier> -screen-width 1600 -screen-height 900
namespace ChMickair.EditorTools
{
    public static class Bloc3Lot23Captures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            int w = 1600, h = 900;
            string dir = ArgS("-captureDir") ?? "Captures/bloc3_lot23";
            Directory.CreateDirectory(dir);
            var inv = new Inventory { Coins = 362 };
            inv.Articles.Add("wing_niko_ecole_m_origine");
            inv.Articles.Add("acc_gps");
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_capture.json"));
            var cam = boot.Cam; var hud = boot.Hud;
            int lang = Loc.LangIndex, scaleSaved = GameSettings.TextScaleIndex;
            Frames(boot, 0.5f);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.5f);
            foreach (var (idx, scale, tag) in new[] { (0, 0, "fr100"), (2, 2, "es150") })
            {
                GameSettings.SetLanguage(idx);
                GameSettings.SetTextScaleIndex(scale);
                hud.CloseOverlays();
                var current = typeof(PlayHud).GetField("_canvasGo", Priv)?.GetValue(hud) as GameObject;
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.name == "PlayCanvas" && c.gameObject != current) Object.DestroyImmediate(c.gameObject);
                Frames(boot, 0.3f);

                hud.OpenMenu(MainMenu.Tab.Settings);
                Frames(boot, 0.4f);
                var menu = typeof(PlayHud).GetField("_menu", Priv).GetValue(hud) as MainMenu;
                typeof(MainMenu).GetMethod("ShowQuitConfirm", Priv).Invoke(menu, null);
                Frames(boot, 0.4f);
                Shot(cam, dir, "dialogue_quitter_" + tag, w, h);
                hud.CloseOverlays();
                Frames(boot, 0.2f);

                game.OpenShop();
                Frames(boot, 0.6f);
                game.ShopWindow.Select("wing_nanard_soar_m_origine");
                Frames(boot, 0.6f);
                Shot(cam, dir, "boutique_" + tag, w, h);
                game.CloseWindow();
                Frames(boot, 0.3f);

                boot.StartFlightForBench(120f, 0f);
                Frames(boot, 1.5f);
                GameSettings.SetHudMode(ChMickair.Sim.Hud.HudModes.Complete);
                Frames(boot, 0.5f);
                var gps = typeof(PlayHud).GetField("_gps", Priv)?.GetValue(hud);
                var labs = gps?.GetType().GetField("_labels", Priv)?.GetValue(gps) as TMPro.TextMeshProUGUI[];
                if (labs != null) Debug.Log("[Ch'Mickair] GPSLABEL0 '" + labs[0].text + "' color " + labs[0].color + " active " + labs[0].gameObject.activeInHierarchy + " rect " + labs[0].rectTransform.rect + " size " + labs[0].fontSize + " pos " + labs[0].rectTransform.anchoredPosition + " pivot " + labs[0].rectTransform.pivot + " anch " + labs[0].rectTransform.anchorMin + " world " + labs[0].transform.position + " parent " + labs[0].transform.parent.name + " alpha " + labs[0].canvasRenderer.GetAlpha() + " cull " + labs[0].canvasRenderer.cull);
                labs[0].ForceMeshUpdate();
                Debug.Log("[Ch'Mickair] GPSLABEL0 chars " + labs[0].textInfo.characterCount + " vis " + labs[0].textInfo.characterInfo[0].isVisible + " font " + labs[0].font.name + " mat " + labs[0].fontSharedMaterial.name + " overflow " + labs[0].overflowMode + " wrap " + labs[0].enableWordWrapping + " autosize " + labs[0].enableAutoSizing + " mesh " + labs[0].textBounds);
                var vals = gps?.GetType().GetField("_values", Priv)?.GetValue(gps) as TMPro.TextMeshProUGUI[];
                if (vals != null) Debug.Log("[Ch'Mickair] GPSVAL0 '" + vals[0].text + "' pos " + vals[0].rectTransform.anchoredPosition + " world " + vals[0].transform.position);
                Shot(cam, dir, "vol_gps_jauges_" + tag, w, h);
                hud.ShowMap();
                Frames(boot, 0.6f);
                Shot(cam, dir, "carte_" + tag, w, h);
                hud.CloseOverlays();
                boot.TeleportTo(boot.Region.Poi("deco_alpages"));
                Frames(boot, 0.5f);
            }
            GameSettings.SetLanguage(lang);
            GameSettings.SetTextScaleIndex(scaleSaved);
            Debug.Log("[Ch'Mickair] Captures bloc 3 lots 2-3 terminées → " + dir);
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

        static string ArgS(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
