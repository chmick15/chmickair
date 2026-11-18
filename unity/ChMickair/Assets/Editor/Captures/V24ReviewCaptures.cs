using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// v24 (révision de lisibilité des menus) : périmètre écran titre (et dialogues : Recommencer, Réglages, Crédits, Quitter,
// Ton pilote), écran de chargement, menu principal (en-tête, onglets, Équipement, Météo, Pilotage, Réglages et sous-pages,
// Sauvegarde, Affichage, Glossaire, questions et confirmations). Une langue et une résolution par lancement ; les trois
// tailles de texte (100, 125, 150 %) sont faites dans le même lancement. Audit des débordements : audit_<lang>_<res>.txt.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V24ReviewCaptures.Run -captureDir <dossier> -captureLang fr -captureW 1600 -captureH 900
// 1280×720 : ajouter -screen-width 1280 -screen-height 720. Avec GPU (sans --nographics).
// Options : -captureScales 0,1,2 ; -captureSpot <id du lieu de reprise> (défaut atterro_soaring).
namespace ChMickair.EditorTools
{
    public static class V24ReviewCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        static string _dir, _tag, _audit;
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
            string spot = Arg("-captureSpot") ?? "atterro_soaring";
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
                Debug.Log("[Ch'Mickair] v24 révision " + _tag + " → " + _dir);
                TitleShots(spot);
                MenuShots();
            }

            // Réglages du joueur rétablis (préférences écrites directement : les écrans de la dernière scène s'abonnent à la langue).
            PlayerPrefs.SetInt("cm.lang", oldLang);
            PlayerPrefs.SetInt("cm.textscale", oldScale);
            PlayerPrefs.Save();
            Debug.Log("[Ch'Mickair] v24 révision terminée : " + langArg + " " + _w + "×" + _h + " → " + _dir);
        }

        // ------------------------------------------------------------------ écran titre et dialogues

        static void TitleShots(string spot)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
            var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (ts == null || cam == null) { Debug.LogError("[Ch'Mickair] Pas d'écran titre dans la scène Titre."); return; }

            // Avec progression : « Continuer » (focus par défaut), puis Recommencer, Réglages, Crédits, Quitter.
            UseProgress(spot, "Pilote");
            ts.Build();
            ts.Refresh();
            Settle(ts);
            Shot(cam, "titre_avec_progression");
            var newGame = Field<Button>(ts, "_newGame");
            UiKit.Events.SetSelectedGameObject(newGame.gameObject);   // focus hors « Continuer » : sa couleur de repos
            Settle(ts, 0.3f);
            Shot(cam, "titre_avec_progression_repos");
            ts.ShowDialog(TitleScreen.TitleDialog.Restart, null);
            Settle(ts);
            Shot(cam, "titre_recommencer");
            ts.ShowDialog(TitleScreen.TitleDialog.Settings, null);
            Settle(ts);
            Shot(cam, "titre_reglages");
            ts.ShowDialog(TitleScreen.TitleDialog.Credits, null);
            Settle(ts);
            Shot(cam, "titre_credits");
            ts.ShowDialog(TitleScreen.TitleDialog.Quit, null);
            Settle(ts);
            Shot(cam, "titre_quitter");
            ts.ShowDialog(TitleScreen.TitleDialog.None, null);

            // Nom long (16 caractères) et lieu long : la sous-ligne doit tenir dans le bouton.
            UseProgress(spot, "Maximilienne-Ka");
            ts.Refresh();
            Settle(ts);
            Shot(cam, "titre_avec_progression_nom_long");
            ts.ShowDialog(TitleScreen.TitleDialog.None, null);

            // Sans progression : pas de « Continuer » ; « Nouvelle partie », Réglages, Crédits, Quitter ; puis « Ton pilote ».
            UseNoProgress();
            ts.Refresh();
            Settle(ts);
            Shot(cam, "titre_sans_progression");
            ts.ShowDialog(TitleScreen.TitleDialog.Pilot, null);
            Settle(ts);
            Shot(cam, "titre_pilote");
            ts.ShowDialog(TitleScreen.TitleDialog.None, null);
            ts.ShowDialog(TitleScreen.TitleDialog.Settings, null);
            Settle(ts);
            Shot(cam, "titre_reglages_sans_progression");
            ts.ShowDialog(TitleScreen.TitleDialog.None, null);
        }

        // ------------------------------------------------------------------ chargement, menu principal

        static void MenuShots()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v24.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.ApplyEquipment(inv);
            var cam = boot.Cam;
            var hud = boot.Hud;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);

            LoadingVeil.Show();
            LoadingVeil.SetProgress(0.95f);
            Frames(boot, 0.2f);
            Shot(cam, "chargement");
            LoadingVeil.Discard();

            hud.OpenMenu(MainMenu.Tab.Sites);
            Frames(boot, 0.5f);
            Shot(cam, "menu_aller");
            var menu = Field<MainMenu>(hud, "_menu");

            hud.OpenMenu(MainMenu.Tab.Gear);
            Frames(boot, 0.5f);
            Shot(cam, "menu_equipement");
            hud.OpenMenu(MainMenu.Tab.Weather);
            Frames(boot, 0.5f);
            Shot(cam, "menu_meteo");
            hud.OpenMenu(MainMenu.Tab.Flight);
            Frames(boot, 0.5f);
            Shot(cam, "menu_pilotage");
            ScrollPageDown(menu, MainMenu.Tab.Flight);
            Frames(boot, 0.3f);
            Shot(cam, "menu_pilotage_bas");

            hud.OpenMenu(MainMenu.Tab.Settings);
            Frames(boot, 0.5f);
            Shot(cam, "menu_reglages");
            ScrollPageDown(menu, MainMenu.Tab.Settings);
            Frames(boot, 0.3f);
            Shot(cam, "menu_reglages_bas");
            ScrollPageDown(menu, MainMenu.Tab.Settings, 0f);

            // Sous-dialogues de Réglages : Affichage, Sauvegarde (et sa question), Glossaire, Quitter.
            Invoke(menu, "OpenDisplay");
            Frames(boot, 0.4f);
            Shot(cam, "menu_affichage");
            Invoke(menu, "HideDisplay");
            hud.OpenMenu(MainMenu.Tab.Settings);
            Invoke(menu, "OpenSave");
            Frames(boot, 0.4f);
            Shot(cam, "menu_sauvegarde");
            Invoke(menu, "AskRestart");
            Frames(boot, 0.4f);
            Shot(cam, "menu_question_recommencer");
            Invoke(menu, "HideAsk", true);
            Invoke(menu, "HideSave", false);
            hud.OpenMenu(MainMenu.Tab.Sites);
            Invoke(menu, "ShowGlossary", true);
            Frames(boot, 0.4f);
            Shot(cam, "menu_glossaire");
            Invoke(menu, "ShowGlossary", false);
            hud.OpenMenu(MainMenu.Tab.Weather);
            Invoke(menu, "ShowQuitConfirm");
            Frames(boot, 0.4f);
            Shot(cam, "menu_quitter");
            Invoke(menu, "HideQuitConfirm", false);
            hud.CloseOverlays();
            Frames(boot, 0.2f);
        }

        // ------------------------------------------------------------------ outils

        /// <summary>Inventaire d'essai : voile, sellette, veste, casque, gants et GPS (même que le balayage v20).</summary>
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

        static void UseNoProgress() => PlayerInventory.UseForTests(new Inventory { Coins = 0 }, firstLaunch: true);

        static void UseProgress(string spot, string pilot)
        {
            var inv = new Inventory { Coins = 1765, PilotName = pilot };
            ResumePoint.Record(inv, 0f, 0f, "vallee_mickair", spot);
            PlayerInventory.UseForTests(inv, firstLaunch: false);
        }

        /// <summary>Remet le défilement de toutes les zones d'une page de menu à `pos` (1 = tout en bas).</summary>
        static void ScrollPageDown(MainMenu menu, MainMenu.Tab tab, float pos = 1f)
        {
            var pages = Field<RectTransform[]>(menu, "_pages");
            if (pages == null) return;
            foreach (var sr in pages[(int)tab].GetComponentsInChildren<ScrollRect>(true))
            {
                sr.verticalNormalizedPosition = pos;
                if (sr.content == null || sr.viewport == null) continue;
                // Position forcée (le défilement normalisé ne prend pas toujours avant la mise en page) : haut du contenu décalé.
                var c = sr.content;
                c.anchoredPosition = new Vector2(c.anchoredPosition.x, pos * Mathf.Max(0f, c.rect.height - sr.viewport.rect.height));
            }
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
