using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.World;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// v23 (retours client, menus) : captures des Défis (volet « Comment gagner des pièces » ouvert, fiche de compétition)
// en français, anglais et espagnol, et du menu « Au sol » au focus clavier (français et espagnol).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.MenuV23Captures.Run -captureDir <dossier>
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.MenuV23Captures.RunGround -captureDir <dossier>
// Sans --nographics (le rendu doit tourner). Sortie : -captureDir (défaut docs/captures/menu).
namespace ChMickair.EditorTools
{
    public static class MenuV23Captures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            int w = ArgInt("-captureW", 1600), h = ArgInt("-captureH", 900);
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            string tag = w == 1600 && h == 900 ? "" : "_" + w + "x" + h;
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            int lang = Loc.LangIndex;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Debug.Log("[Ch'Mickair] Captures v23 (Défis) → " + dir + " (" + w + "×" + h + ")");

            Lang(boot, hud, cam, dir, tag, w, h, 0, "fr");
            Lang(boot, hud, cam, dir, tag, w, h, 1, "en");
            Lang(boot, hud, cam, dir, tag, w, h, 2, "es");

            GameSettings.SetLanguage(lang);
            hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] Captures v23 (Défis) terminées.");
        }

        /// <summary>Menu « Au sol » au focus clavier (ligne choisie dorée) : français et espagnol, dans -captureDir/fr et /es.</summary>
        public static void RunGround()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            int lang = Loc.LangIndex;
            foreach (var pair in new[] { new { L = 0, D = "fr" }, new { L = 2, D = "es" } })
            {
                string sub = Path.Combine(dir, pair.D);
                Directory.CreateDirectory(sub);
                GameSettings.SetLanguage(pair.L);
                UiKit.KeyboardNav = true;
                GroundCaptures.RescueMenu(sub);   // écrit v20_menu_sol_secours_deploye.png, ligne de focus : la première possible
                // Focus sur « Fermer » (deux ↓ : Redresser, puis Fermer ; les lignes grisées sont sautées).
                string close = Path.Combine(sub, "fermer");
                Directory.CreateDirectory(close);
                GroundCaptures.RescueMenu(close, 2);
                UiKit.KeyboardNav = false;
            }
            GameSettings.SetLanguage(lang);
        }

        /// <summary>Écran titre au focus clavier (« Nouvelle partie » doré), en français et en espagnol : -captureDir/titre.</summary>
        public static void RunTitle()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(dir);
            int lang = Loc.LangIndex;
            EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
            var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (ts == null || cam == null) { Debug.LogError("[Ch'Mickair] Pas d'écran titre dans la scène Titre."); return; }
            foreach (var pair in new[] { new { L = 0, D = "fr" }, new { L = 2, D = "es" } })
            {
                GameSettings.SetLanguage(pair.L);
                ts.Build();
                for (int i = 0; i < 72; i++) ts.Frame(Dt);
                var newGame = typeof(TitleScreen).GetField("_newGame", Priv)?.GetValue(ts) as Button;
                UiKit.KeyboardNav = true;
                if (newGame != null)
                {
                    UiKit.Events.SetSelectedGameObject(newGame.gameObject);
                    newGame.targetGraphic.color = UiKit.FocusFill;   // l'EventSystem ne fond pas les couleurs en capture
                }
                for (int i = 0; i < 12; i++) ts.Frame(Dt);
                Shot(cam, dir, "v23_titre_focus_" + pair.D, 1600, 900);
                UiKit.KeyboardNav = false;
            }
            GameSettings.SetLanguage(lang);
        }

        /// <summary>Fenêtres de Hike & Fly au focus clavier : dialogue de Lucie, boutique (liste puis fiche), sac.
        /// Navigation simulée par les flèches (Selectable.OnMove, même logique que l'EventSystem) ; journal « [v23 nav] ».
        /// -captureLang 0 | 1 | 2 (fr, en, es) ; sortie -captureDir/hike_{fr,en,es}_*.png.</summary>
        public static void RunHike()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(dir);
            int lang = ArgInt("-captureLang", 0);
            string code = lang == 0 ? "fr" : lang == 1 ? "en" : "es";
            PlayerInventory.UseForTests(new ChMickair.Sim.Inventory());
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            GameSettings.SetLanguage(lang);
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var inv = game.Inv;
            inv.Add("coin", 60);
            inv.Add("water", 2);
            inv.Add("bar", 1);
            inv.Add("poles");
            UiKit.KeyboardNav = true;
            var windowType = typeof(HikeFlyGame).GetNestedType("Window", Priv);
            var openWindow = typeof(HikeFlyGame).GetMethod("OpenWindow", Priv);
            Frames(boot, 0.3f);

            // 1. Dialogue de Lucie : focus sur la première option, puis une option plus bas.
            game.DialogWindow.Open("lucie");
            openWindow.Invoke(game, new[] { Enum.Parse(windowType, "Dialog") });
            Frames(boot, 0.4f);
            Shot(cam, dir, "hike_" + code + "_dialogue_focus");
            Nav(boot, UiKit.Events, MoveDirection.Down, "dialogue");
            Nav(boot, UiKit.Events, MoveDirection.Down, "dialogue");
            Frames(boot, 0.3f);
            Shot(cam, dir, "hike_" + code + "_dialogue_focus_2");
            game.CloseWindow();
            Frames(boot, 0.2f);

            // 2. Boutique : liste (bas), puis fiche (droite).
            game.OpenShop();
            Frames(boot, 0.5f);
            Nav(boot, UiKit.Events, MoveDirection.Down, "boutique");
            Nav(boot, UiKit.Events, MoveDirection.Down, "boutique");
            Frames(boot, 0.3f);
            Shot(cam, dir, "hike_" + code + "_boutique_liste_focus");
            Nav(boot, UiKit.Events, MoveDirection.Right, "boutique");
            Frames(boot, 0.3f);
            Shot(cam, dir, "hike_" + code + "_boutique_fiche_focus");
            game.CloseWindow();
            Frames(boot, 0.2f);

            // 3. Sac : liste, puis bas.
            openWindow.Invoke(game, new[] { Enum.Parse(windowType, "Bag") });
            Frames(boot, 0.5f);
            Nav(boot, UiKit.Events, MoveDirection.Down, "sac");
            Frames(boot, 0.3f);
            Shot(cam, dir, "hike_" + code + "_sac_focus");
            game.CloseWindow();
            UiKit.KeyboardNav = false;
        }

        /// <summary>Une flèche : Selectable.OnMove ; l'élément visé devient le focus. Journalise le nom du focus.</summary>
        static void Nav(ValleyBootstrap boot, EventSystem es, MoveDirection dir, string where)
        {
            if (es == null) { Debug.LogError("[v23 nav] pas d'EventSystem"); return; }
            var cur = es.currentSelectedGameObject;
            if (cur == null) { Debug.LogError("[v23 nav] " + where + " : aucun focus avant la flèche " + dir); return; }
            var data = new AxisEventData(es) { moveDir = dir };
            ExecuteEvents.Execute(cur, data, ExecuteEvents.moveHandler);
            if (data.selectedObject != null) es.SetSelectedGameObject(data.selectedObject);
            var now = es.currentSelectedGameObject;
            Debug.Log("[v23 nav] " + where + " " + dir + " : " + (cur.GetComponentInChildren<TMPro.TMP_Text>() != null ? cur.GetComponentInChildren<TMPro.TMP_Text>().text.Split('\n')[0] : cur.name)
                      + " -> " + (now == null ? "AUCUN" : (now.GetComponentInChildren<TMPro.TMP_Text>() != null ? now.GetComponentInChildren<TMPro.TMP_Text>().text.Split('\n')[0] : now.name)));
            Frames(boot, 0.05f);
        }

        static void Lang(ValleyBootstrap boot, PlayHud hud, Camera cam, string dir, string tag, int w, int h, int index, string code)
        {
            hud.CloseOverlays();
            GameSettings.SetLanguage(index);
            var current = typeof(PlayHud).GetField("_canvasGo", Priv)?.GetValue(hud) as GameObject;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.name == "PlayCanvas" && c.gameObject != current) UnityEngine.Object.DestroyImmediate(c.gameObject);

            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.5f);
            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            var missions = typeof(MainMenu).GetField("_missions", Priv)?.GetValue(menu);
            if (missions == null) { Debug.LogError("[Ch'Mickair] Pas de MissionsMenu."); return; }
            var mt = missions.GetType();

            // 1. Volet « Comment gagner des pièces » ouvert (focus sur Fermer).
            UiKit.KeyboardNav = true;
            mt.GetMethod("ToggleTips", Priv).Invoke(missions, null);
            Frames(boot, 0.3f);
            Shot(cam, dir, "v23_defis_pieces_" + code + tag, w, h);

            // 2. Fermé ; fiche de compétition (la première) au focus.
            mt.GetMethod("CloseTips", Priv | BindingFlags.Public).Invoke(missions, null);
            var secType = mt.GetNestedType("Section", Priv);
            mt.GetMethod("SetSection", Priv).Invoke(missions, new[] { Enum.ToObject(secType, 2) });
            Frames(boot, 0.4f);
            var comps = CompetitionCatalog.All();
            if (comps.Count > 0) mt.GetMethod("Select", Priv).Invoke(missions, new object[] { comps[0] });
            Frames(boot, 0.3f);
            Shot(cam, dir, "v23_defis_competition_" + code + tag, w, h);
            UiKit.KeyboardNav = false;
            hud.CloseOverlays();
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name)
        {
            UiKit.FocusFrame.SyncAll();   // les captures n'ont pas d'image de jeu : le cadre se met à jour ici
            Shot(cam, dir, name, 1600, 900);
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static int ArgInt(string name, int fallback)
        {
            string v = Arg(name);
            return int.TryParse(v, out int n) ? n : fallback;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
