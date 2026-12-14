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

// Captures de la refonte des menus (14/12/2026) : boutique (liste, filtres, tri, fiche), menu Échap (Défis, Réglages, Équipement,
// Aller à…) en français, anglais, espagnol, en 1600 × 900 (-captureW / -captureH).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V34MenusCaptures.Run -captureDir <dossier> -screen-width 1600 -screen-height 900
namespace ChMickair.EditorTools
{
    public static class V34MenusCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            int w = Arg("-captureW", 1600), h = Arg("-captureH", 900);
            string dir = ArgS("-captureDir") ?? "Captures/v34_menus";
            Directory.CreateDirectory(dir);
            var inv = new Inventory { Coins = 362 };
            inv.Articles.Add("wing_niko_ecole_m_origine");
            inv.Articles.Add("jacket_alpin_rouge");
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_capture.json"));
            var cam = boot.Cam;
            var hud = boot.Hud;
            int lang = Loc.LangIndex;
            Frames(boot, 0.5f);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.5f);

            foreach (var (idx, suffix) in new[] { (0, "fr"), (1, "en"), (2, "es") })
            {
                GameSettings.SetLanguage(idx);
                hud.CloseOverlays();
                var current = typeof(PlayHud).GetField("_canvasGo", Priv)?.GetValue(hud) as GameObject;
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.name == "PlayCanvas" && c.gameObject != current) Object.DestroyImmediate(c.gameObject);

                // Boutique : voiles (liste complète), filtre Nanard + tri prix décroissant, vêtements, fiche d'une voile.
                game.OpenShop();
                Frames(boot, 0.6f);
                game.ShopWindow.Select("wing_nanard_soar_m_origine");
                Frames(boot, 0.6f);
                Shot(cam, dir, "boutique_voiles_" + suffix, w, h);
                if (idx == 0)
                {
                    game.ShopWindow.OpenGamme("Nanard");
                    Frames(boot, 0.6f);
                    Shot(cam, dir, "boutique_filtre_nanard_" + suffix, w, h);
                    typeof(ShopWindow).GetMethod("PickSort", Priv).Invoke(game.ShopWindow, new object[] { 2 });
                    Frames(boot, 0.6f);
                    Shot(cam, dir, "boutique_filtre_tri_prix_" + suffix, w, h);
                    game.ShopWindow.ShowGammes();
                    game.ShopWindow.SelectSlot(ShopSlot.Jacket);
                    Frames(boot, 0.6f);
                    Shot(cam, dir, "boutique_vetements_" + suffix, w, h);
                    game.ShopWindow.SelectGroup(ShopWindow.Group.Wing);
                    UiKit.KeyboardNav = true;
                }
                game.CloseWindow();
                Frames(boot, 0.3f);

                // Menu Échap : Défis (école), Réglages, Équipement, Aller à…
                hud.OpenMenu(MainMenu.Tab.Missions);
                Frames(boot, 0.5f);
                Shot(cam, dir, "menu_defis_" + suffix, w, h);
                hud.OpenMenu(MainMenu.Tab.Settings);
                Frames(boot, 0.5f);
                Shot(cam, dir, "menu_reglages_" + suffix, w, h);
                if (idx == 0)
                {
                    hud.OpenMenu(MainMenu.Tab.Gear);
                    Frames(boot, 0.5f);
                    Shot(cam, dir, "menu_equipement_" + suffix, w, h);
                    hud.OpenMenu(MainMenu.Tab.Sites);
                    Frames(boot, 0.5f);
                    Shot(cam, dir, "menu_aller_" + suffix, w, h);
                    hud.OpenMenu(MainMenu.Tab.Weather);
                    Frames(boot, 0.5f);
                    Shot(cam, dir, "menu_meteo_" + suffix, w, h);
                    hud.OpenMenu(MainMenu.Tab.Flight);
                    Frames(boot, 0.5f);
                    Shot(cam, dir, "menu_pilotage_" + suffix, w, h);
                }
                hud.CloseOverlays();
            }
            GameSettings.SetLanguage(lang);
            Debug.Log("[Ch'Mickair] Captures des menus terminées → " + dir);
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

        static int Arg(string name, int fallback) => int.TryParse(ArgS(name), out int n) ? n : fallback;

        static string ArgS(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
