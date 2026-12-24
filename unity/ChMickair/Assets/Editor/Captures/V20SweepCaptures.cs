using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Balayage complet de l'interface (v20, lot « zéro défaut d'affichage ») : pour une langue et une résolution,
// chaque écran à 100, 125 et 150 % de taille de texte. Titre (scène Titre), menu de jeu (Aller à…, Défis, Équipement,
// Météo, Pilotage, Réglages, Affichage, Glossaire, Sauvegarde, Quitter), carte, boutique (liste, fiche voile, fiche
// vêtement), sac, chargement, HUD à pied, HUD en vol, check-list (école), approche, alerte « Chute rapide ».
// Pour chaque image, un audit des textes TMP (débordement, troncature) écrit `audit_<lang>_<res>.txt`.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V20SweepCaptures.Run -captureDir <dossier> -captureLang fr -captureW 1600 -captureH 900
// 1280×720 : -captureW 1280 -captureH 720 -screen-width 1280 -screen-height 720 (le canevas suit la taille d'écran).
// Avec GPU (sans --nographics). Les réglages du joueur (langue, taille du texte) sont rétablis à la fin.
namespace ChMickair.EditorTools
{
    public static class V20SweepCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        static string _dir, _tag, _screen, _audit;
        static int _w, _h;

        public static void Run()
        {
            _w = ArgInt("-captureW", 1600);
            _h = ArgInt("-captureH", 900);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(_dir);
            string langArg = Arg("-captureLang") ?? "fr";
            int lang = langArg == "es" ? 2 : langArg == "en" ? 1 : 0;
            string scalesArg = Arg("-captureScales") ?? "0,1,2";
            // Réglages du joueur à rétablir (les valeurs lues au départ, ou celles passées en argument).
            int oldLang = ArgInt("-restoreLang", Loc.LangIndex);
            int oldScale = ArgInt("-restoreScale", GameSettings.TextScaleIndex);
            _audit = Path.Combine(_dir, "audit_" + langArg + "_" + _w + "x" + _h + ".txt");
            File.WriteAllText(_audit, "");

            GameSettings.SetLanguage(lang);
            foreach (var s in scalesArg.Split(','))
            {
                int scale = int.Parse(s);
                GameSettings.SetTextScaleIndex(scale);
                _tag = langArg + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + _w + "x" + _h;
                Debug.Log("[Ch'Mickair] Balayage " + _tag + " → " + _dir);
                TitleShots();
                if (ArgInt("-titleOnly", 0) == 0) GameShots();
            }

            // Écrit directement les préférences : les écrans de la dernière scène s'abonnent à la langue (un changement
            // de langue appellerait des objets détruits).
            PlayerPrefs.SetInt("cm.lang", oldLang);
            PlayerPrefs.SetInt("cm.textscale", oldScale);
            PlayerPrefs.Save();
            Debug.Log("[Ch'Mickair] Balayage terminé : " + langArg + " " + _w + "×" + _h + " → " + _dir);
        }

        // ------------------------------------------------------------------ écran titre

        static void TitleShots()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
            var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (ts == null || cam == null) { Debug.LogError("[Ch'Mickair] Pas d'écran titre dans la scène Titre."); return; }
            // v21 : -captureProgress 0 : premier lancement (sans progression), pour « Nouvelle partie ».
            if (ArgInt("-captureProgress", 1) == 1) UseProgress();
            else PlayerInventory.UseForTests(new Inventory { Coins = 0 }, firstLaunch: true);
            ts.Build();
            Settle(ts);
            Shot(cam, "titre_principal");
            ts.ShowDialog(TitleScreen.TitleDialog.Settings, null);
            Settle(ts);
            Shot(cam, "titre_reglages");
            ts.ShowDialog(TitleScreen.TitleDialog.Restart, null);
            Settle(ts);
            Shot(cam, "titre_recommencer");
            ts.ShowDialog(TitleScreen.TitleDialog.Quit, null);
            Settle(ts);
            Shot(cam, "titre_quitter");
            ts.ShowDialog(TitleScreen.TitleDialog.Credits, null);
            Settle(ts);
            Shot(cam, "titre_credits");
            ts.ShowDialog(TitleScreen.TitleDialog.None, null);
        }

        // ------------------------------------------------------------------ vallée : HUD, menu, boutique, vol

        static void GameShots()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_sweep.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.ApplyEquipment(inv);
            var cam = boot.Cam;
            var hud = boot.Hud;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);

            // Chargement (barre à 95 %).
            LoadingVeil.Show();
            LoadingVeil.SetProgress(0.95f);
            Frames(boot, 0.2f);
            Shot(cam, "chargement");
            LoadingVeil.Discard();

            // HUD à pied, avec un message.
            hud.Message("Atterrissage : vise la zone plate, le vent tourne à l'approche", 60f);
            Frames(boot, 0.6f);
            Shot(cam, "hud_pied");
            hud.CloseOverlays();

            // Menu : cinq onglets, sections de Défis, sous-dialogues.
            hud.OpenMenu(MainMenu.Tab.Sites);
            Frames(boot, 0.5f);
            Shot(cam, "menu_aller");
            var menu = Field<MainMenu>(hud, "_menu");
            hud.OpenMenu(MainMenu.Tab.Missions);
            string[] sections = { "defis_ecole", "defis_missions", "defis_competitions" };
            for (int i = 0; i < sections.Length; i++)
            {
                SetSection(menu.Missions, i);
                Frames(boot, 0.5f);
                Shot(cam, "menu_" + sections[i]);
            }
            hud.OpenMenu(MainMenu.Tab.Gear);
            Frames(boot, 0.5f);
            Shot(cam, "menu_equipement");
            hud.OpenMenu(MainMenu.Tab.Weather);
            Frames(boot, 0.5f);
            Shot(cam, "menu_meteo");
            hud.OpenMenu(MainMenu.Tab.Flight);
            Frames(boot, 0.5f);
            Shot(cam, "menu_pilotage");
            ScrollControlsDown();
            Frames(boot, 0.3f);
            Shot(cam, "menu_pilotage_bas");
            hud.OpenMenu(MainMenu.Tab.Settings);
            Frames(boot, 0.5f);
            Shot(cam, "menu_reglages");

            // Sous-dialogues : Affichage, Sauvegarde, Glossaire, Quitter.
            Invoke(menu, "OpenDisplay");
            Frames(boot, 0.4f);
            Shot(cam, "menu_affichage");
            hud.OpenMenu(MainMenu.Tab.Settings);
            Invoke(menu, "OpenSave");
            Frames(boot, 0.4f);
            Shot(cam, "menu_sauvegarde");
            hud.OpenMenu(MainMenu.Tab.Sites);
            Invoke(menu, "ShowGlossary", true);
            Frames(boot, 0.4f);
            Shot(cam, "menu_glossaire");
            Invoke(menu, "ShowGlossary", false);
            hud.OpenMenu(MainMenu.Tab.Weather);
            Invoke(menu, "ShowQuitConfirm");
            Frames(boot, 0.4f);
            Shot(cam, "menu_quitter");
            hud.CloseOverlays();
            Frames(boot, 0.2f);

            // Carte : fiche d'un lieu ouverte.
            hud.ShowMap();
            Frames(boot, 0.6f);
            var map = Field<MapScreen>(hud, "_map");
            if (map != null) map.Select("deco_alpages");
            Frames(boot, 0.4f);
            Shot(cam, "carte");
            hud.CloseOverlays();
            Frames(boot, 0.2f);

            // Boutique : liste des gammes, fiche d'une voile, fiche d'une veste, sac.
            game.OpenShop();
            Frames(boot, 0.6f);
            game.ShopWindow.ShowGammes();
            Frames(boot, 0.5f);
            Shot(cam, "boutique_liste");
            game.ShopWindow.Select("wing_niko_ecole_m_origine");
            Frames(boot, 0.5f);
            Shot(cam, "boutique_fiche_voile");
            game.ShopWindow.SelectSlot(ShopSlot.Jacket);
            game.ShopWindow.Select("jacket_alpin_rouge");
            Frames(boot, 0.5f);
            Shot(cam, "boutique_fiche_vetement");
            game.CloseWindow();
            Frames(boot, 0.3f);
            OpenWindow(game, 3);   // Window.Bag
            Frames(boot, 0.5f);
            Shot(cam, "sac");
            game.CloseWindow();
            Frames(boot, 0.3f);

            // École à pied : check-list de la leçon « gonflage ».
            var mc = boot.Missions;
            mc.StartLesson(LessonCatalog.All()[0]);
            Frames(boot, 0.6f);
            Shot(cam, "checklist_pied");
            mc.Stop(null);
            Frames(boot, 0.3f);

            // En vol : HUD, approche (palette standard, puis daltonienne), check-list « virages », alerte « Chute rapide ».
            boot.StartFlightForBench(250f, 0f);
            Frames(boot, 2.5f);
            hud.CloseOverlays();
            Shot(cam, "hud_vol");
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
            panel.Set(bad, false);
            Frames(boot, 0.3f);
            Shot(cam, "approche");
            UnityEngine.Object.DestroyImmediate(canvasGo);
            Frames(boot, 0.2f);
            mc.StartLesson(LessonCatalog.All()[2]);
            Frames(boot, 1.5f);
            Shot(cam, "checklist_vol");
            mc.Stop(null);
            Frames(boot, 0.3f);
            var sink = Field<TextMeshProUGUI>(hud, "_sinkBanner");
            if (sink != null)
            {
                sink.gameObject.SetActive(true);
                UiKit.SetText(sink, Loc.Get("ALERT_SINK"));
                sink.color = UiKit.StatusColor(AccessRules.Status.Bad);
                Shot(cam, "alerte_chute");
                sink.gameObject.SetActive(false);
            }
            boot.StartFlightForBench(250f, 0f);   // nouvelle vue propre pour la suite
            Frames(boot, 0.2f);
        }

        // ------------------------------------------------------------------ outils

        /// <summary>Inventaire d'essai : voile, sellette, veste, casque, gants et GPS ; pièces assez pour que la boutique soit pleine.</summary>
        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 150 };
            string[] items = {
                "wing_niko_ecole_m_origine", "wing_piej_cross_m_origine", "harness_light_gris", "harness_airbag_orange",
                "jacket_alpin_rouge", "jacket_pro_vert", "helmet_pro_bleu", "gloves_cuir_noir", "acc_gps"
            };
            foreach (var id in items) inv.Articles.Add(id);
            inv.Equip("wing_niko_ecole_m_origine");
            inv.Equip("harness_light_gris");
            inv.Equip("jacket_alpin_rouge");
            inv.Equip("helmet_pro_bleu");
            return inv;
        }

        static void UseProgress()
        {
            var inv = new Inventory { Coins = 120 };
            ResumePoint.Record(inv, 0f, 0f, "vallee_mickair", "saint_aile");
            PlayerInventory.UseForTests(inv, firstLaunch: false);
        }

        static void ScrollControlsDown()
        {
            foreach (var sr in UnityEngine.Object.FindObjectsByType<ScrollRect>(FindObjectsSortMode.None))
                if (sr.name == "Zone commandes" || (sr.content != null && sr.content.name == "Contenu commandes"))
                    sr.verticalNormalizedPosition = 0f;
        }

        static void OpenWindow(HikeFlyGame game, int window)
        {
            var m = typeof(HikeFlyGame).GetMethod("OpenWindow", Priv);
            if (m == null) { Debug.LogError("[Ch'Mickair] OpenWindow absent"); return; }
            m.Invoke(game, new object[] { Enum.ToObject(m.GetParameters()[0].ParameterType, window) });
        }

        static void SetSection(MissionsMenu missions, int index)
        {
            if (missions == null) return;
            var method = missions.GetType().GetMethod("SetSection", Priv);
            var secType = missions.GetType().GetNestedType("Section", BindingFlags.NonPublic);
            if (method == null || secType == null) return;
            method.Invoke(missions, new object[] { Enum.ToObject(secType, index) });
        }

        static void Invoke(object target, string name, params object[] args)
        {
            if (target == null) return;
            var m = target.GetType().GetMethod(name, Priv);
            if (m == null) { Debug.LogError("[Ch'Mickair] méthode absente : " + name); return; }
            m.Invoke(target, args.Length == 0 ? null : args);
        }

        static T Field<T>(object o, string name) where T : class
            => o?.GetType().GetField(name, Priv)?.GetValue(o) as T;

        static void Settle(TitleScreen ts, float seconds = 1.2f)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) ts.Frame(Dt);
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string screen)
        {
            string name = screen + "__" + _tag;
            Audit(screen);
            UnityEngine.Object.FindAnyObjectByType<TitleScreen>()?.FitBackgroundTo((float)_w / _h);   // en lot, Screen n'a pas la taille de l'image
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>Textes visibles qui débordent leur cadre (hauteur ou largeur sans retour à la ligne) ou sont tronqués.</summary>
        static void Audit(string screen)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                t.ForceMeshUpdate();
                var r = t.rectTransform.rect;
                float dh = t.preferredHeight - r.height;
                float dw = t.enableWordWrapping ? 0f : t.preferredWidth - r.width;
                bool trunc = t.isTextTruncated;
                if (dh > 2f || dw > 2f || trunc)
                    File.AppendAllText(_audit, _tag + " | " + screen + " | " + t.gameObject.name + " | " + t.text.Replace("\n", " ")
                        + " | dh=" + dh.ToString("0.0") + " dw=" + dw.ToString("0.0") + (trunc ? " TRONQUE" : "") + "\n");
            }
        }

        static int ArgInt(string name, int fallback)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name && int.TryParse(a[i + 1], out int v)) return v;
            return fallback;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
