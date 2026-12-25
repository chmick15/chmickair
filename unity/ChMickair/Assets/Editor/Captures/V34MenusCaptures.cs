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
using UnityEngine.UI;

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
            ScrollProof(boot, hud, cam, dir, w, h);
            Debug.Log("[Ch'Mickair] Captures des menus terminées → " + dir);
        }

        // Réglages et Défis à 100 / 125 / 150 % en fr / en / es (retouches du 2026-12-14) : sections, pied d'aide, onglets.
        //   ... -executeMethod ChMickair.EditorTools.V34MenusCaptures.RunScales -captureDir <dossier>
        public static void RunScales()
        {
            int w = Arg("-captureW", 1600), h = Arg("-captureH", 900);
            string dir = ArgS("-captureDir") ?? "Captures/v34_menus_echelles";
            Directory.CreateDirectory(dir);
            PlayerInventory.UseForTests(new Inventory { Coins = 362 });
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_capture.json"));
            var hud = boot.Hud;
            int lang = Loc.LangIndex, scaleSaved = GameSettings.TextScaleIndex;
            Frames(boot, 0.5f);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.5f);
            foreach (var (idx, suffix) in new[] { (0, "fr"), (1, "en"), (2, "es") })
                for (int scale = 0; scale < 3; scale++)
                {
                    GameSettings.SetLanguage(idx);
                    GameSettings.SetTextScaleIndex(scale);
                    hud.CloseOverlays();
                    var current = typeof(PlayHud).GetField("_canvasGo", Priv)?.GetValue(hud) as GameObject;
                    foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                        if (c.name == "PlayCanvas" && c.gameObject != current) Object.DestroyImmediate(c.gameObject);
                    Frames(boot, 0.3f);
                    string tag = suffix + "_" + (100 + 25 * scale);
                    foreach (var (tab, name) in new[] { (MainMenu.Tab.Sites, "aller"), (MainMenu.Tab.Missions, "defis"), (MainMenu.Tab.Gear, "equipement"),
                                                         (MainMenu.Tab.Weather, "meteo"), (MainMenu.Tab.Flight, "pilotage"), (MainMenu.Tab.Settings, "reglages") })
                    {
                        hud.OpenMenu(tab);
                        Frames(boot, 0.5f);
                        Shot(boot.Cam, dir, name + "_" + tag, w, h);
                        if (tab == MainMenu.Tab.Missions)
                        {
                            // Section « Missions » (avec le défi du jour) : sous-onglet 1.
                            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
                            var missions = typeof(MainMenu).GetField("_missions", Priv)?.GetValue(menu);
                            if (missions != null)
                            {
                                var secType = missions.GetType().GetNestedType("Section", BindingFlags.NonPublic);
                                missions.GetType().GetMethod("SetSection", Priv).Invoke(missions, new object[] { System.Enum.ToObject(secType, 1) });
                                Frames(boot, 0.4f);
                                Shot(boot.Cam, dir, "missions_" + tag, w, h);
                            }
                        }
                        if (tab == MainMenu.Tab.Settings)
                        {
                            foreach (var sr in Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                                if (sr.transform.parent != null && sr.transform.parent.name == "PageSettings")
                                { sr.content.anchoredPosition = new Vector2(0f, Mathf.Min(sr.content.rect.height - 300f, 330f)); }
                            Frames(boot, 0.3f);
                            Shot(boot.Cam, dir, "reglages_son_" + tag, w, h);
                        }
                        hud.CloseOverlays();
                    }
                }
            GameSettings.SetLanguage(lang);
            GameSettings.SetTextScaleIndex(scaleSaved);
            Debug.Log("[Ch'Mickair] Captures des échelles terminées → " + dir);
        }

        // Recette du 23/12/2026 : les six onglets, chaque section des Réglages, listes ouvertes ; français, 100 et 150 % (≈ 40 s).
        //   ... -executeMethod ChMickair.EditorTools.V34MenusCaptures.RunRecette -captureDir <dossier>
        public static void RunRecette()
        {
            int w = Arg("-captureW", 1600), h = Arg("-captureH", 900);
            string dir = ArgS("-captureDir") ?? "Captures/recette_menus";
            Directory.CreateDirectory(dir);
            PlayerInventory.UseForTests(new Inventory { Coins = 362 });
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_capture.json"));
            var hud = boot.Hud;
            int lang = Loc.LangIndex, scaleSaved = GameSettings.TextScaleIndex;
            Frames(boot, 0.5f);
            GameSettings.SetLanguage(0);
            foreach (int scale in new[] { 0, 2 })
            {
                GameSettings.SetTextScaleIndex(scale);
                hud.CloseOverlays();
                var current = typeof(PlayHud).GetField("_canvasGo", Priv)?.GetValue(hud) as GameObject;
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.name == "PlayCanvas" && c.gameObject != current) Object.DestroyImmediate(c.gameObject);
                Frames(boot, 0.3f);
                string tag = "_" + (100 + 25 * scale);
                foreach (MainMenu.Tab tab in System.Enum.GetValues(typeof(MainMenu.Tab)))
                {
                    hud.OpenMenu(tab);
                    Frames(boot, 0.4f);
                    Shot(boot.Cam, dir, tab + tag, w, h);
                }
                var menu = typeof(PlayHud).GetField("_menu", Priv).GetValue(hud) as MainMenu;
                for (int sec = 1; sec < 4; sec++)
                {
                    typeof(MainMenu).GetMethod("ShowSection", Priv).Invoke(menu, new object[] { sec, true });
                    Frames(boot, 0.2f);
                    Shot(boot.Cam, dir, "Section" + sec + tag, w, h);
                }
                foreach (var (sec, field) in new[] { (1, "_musicTrack"), (2, "_quality") })
                {
                    typeof(MainMenu).GetMethod("ShowSection", Priv).Invoke(menu, new object[] { sec, true });
                    var pick = typeof(MainMenu).GetField(field, Priv).GetValue(menu) as UiKit.Picker;
                    pick.Button.onClick.Invoke();
                    Frames(boot, 0.2f);
                    Shot(boot.Cam, dir, "Liste" + field + tag, w, h);
                    UiKit.Picker.ConsumeCancel();
                }
                typeof(MainMenu).GetMethod("ShowSection", Priv).Invoke(menu, new object[] { 0, true });
                typeof(MainMenu).GetMethod("OpenDisplay", Priv).Invoke(menu, null);
                Frames(boot, 0.2f);
                Shot(boot.Cam, dir, "Affichage" + tag, w, h);
                hud.CloseOverlays();
            }
            GameSettings.SetLanguage(lang);
            GameSettings.SetTextScaleIndex(scaleSaved);
        }

        // Preuve (retour client 2026-12-14) : un changement de réglage (curseur de musique, volume, bascule, liste) ne déplace NI le
        // défilement NI le focus, à 100 %, 125 % et 150 %. Journal « [Ch'Mickair] SCROLLPROOF … » avant / après ; deux captures par taille.
        static void ScrollProof(ValleyBootstrap boot, PlayHud hud, Camera cam, string dir, int w, int h)
        {
            int saved = GameSettings.TextScaleIndex;
            for (int scale = 0; scale < 3; scale++)
            {
                GameSettings.SetTextScaleIndex(scale);
                Frames(boot, 0.5f);
                hud.OpenMenu(MainMenu.Tab.Settings);
                Frames(boot, 0.5f);
                ScrollRect page = null;
                foreach (var sr in Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (sr.transform.parent != null && sr.transform.parent.name == "PageSettings") page = sr;
                if (page == null) { Debug.LogError("[Ch'Mickair] SCROLLPROOF : page Réglages introuvable"); continue; }
                page.verticalNormalizedPosition = 0.45f;
                Frames(boot, 0.2f);
                float before = page.content.anchoredPosition.y;
                var es = UiKit.Events;
                var focusBefore = es != null ? es.currentSelectedGameObject : null;
                UiKit.KeyboardNav = false;
                // Curseur de musique : sélection à la souris + 30 changements de valeur, bascule, liste de piste.
                UiKit.Slider01 music = null;
                foreach (var sl in page.content.GetComponentsInChildren<UiKit.Slider01>(true)) music = sl;   // dernier curseur du groupe (musique ou plus bas)
                if (es != null && music != null) es.SetSelectedGameObject(music.gameObject);
                for (int i = 0; i < 30; i++) { GameSettings.SetGameMusicVolume(0.1f + 0.02f * i); GameSettings.SetMasterVolume(0.5f + 0.01f * i); Frames(boot, 0.03f); }
                GameSettings.SetGameMusic(!GameSettings.GameMusic); Frames(boot, 0.1f);
                GameSettings.SetGameMusic(!GameSettings.GameMusic); Frames(boot, 0.1f);
                GameSettings.SetGameMusicTrackIndex(4); Frames(boot, 0.1f);
                GameSettings.SetGameMusicTrackIndex(0); Frames(boot, 0.3f);
                float after = page.content.anchoredPosition.y;
                var focusAfter = es != null ? es.currentSelectedGameObject : null;
                bool sameFocus = (focusAfter == null ? null : focusAfter.name) == (music != null ? music.gameObject.name : null);
                Debug.Log("[Ch'Mickair] SCROLLPROOF taille=" + (100 + 25 * scale) + "% avant=" + before.ToString("0.0") + " apres=" + after.ToString("0.0")
                          + " verticalNormalized=" + page.verticalNormalizedPosition.ToString("0.000") + " focusConserve=" + sameFocus
                          + " => " + (Mathf.Approximately(before, after) ? "OK" : "ECHEC"));
                Shot(cam, dir, "reglages_apres_curseur_" + (100 + 25 * scale), w, h);
                hud.CloseOverlays();
            }
            GameSettings.SetTextScaleIndex(saved);
            Frames(boot, 0.3f);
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
