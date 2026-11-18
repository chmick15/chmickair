using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures de la v19 (lot P1a, tests v18 recommandations 7 à 12) : écran de chargement, accueil avec le but du jeu,
// onglet « Défis » (École, Missions, Compétitions), glossaire, un écran en espagnol avec virgule décimale (vent en m/s).
// Sortie : -captureDir (défaut docs/captures/menu), noms v19_*.png (préfixe menu : v19_chargement, v19_menu_accueil,
// v19_defis_ecole/_missions/_competitions, v19_glossaire, v19_defis_competitions_es, v19_meteo_es_virgule).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V19MenuCaptures.Run -captureDir <dossier>
// Avec GPU (sans --nographics) : le rendu de l'interface passe par la caméra d'interface (HudCapture).
namespace ChMickair.EditorTools
{
    public static class V19MenuCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            int w = 1280, h = 720;
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            int lang = Loc.LangIndex;
            bool windKmh = GameSettings.WindKmh;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Debug.Log("[Ch'Mickair] Captures menu v19 → " + dir + " (" + w + "×" + h + ")");

            // 1. Écran de chargement (français), barre à 60 %.
            LoadingVeil.Show();
            LoadingVeil.SetProgress(0.6f);
            Frames(boot, 0.2f);
            Shot(cam, dir, "v19_chargement", w, h);
            LoadingVeil.Discard();

            // 2. Accueil (première partie : carte d'accueil, avec le but du jeu), puis « Aller à… » sans la carte.
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Sites);
            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_menu_accueil", w, h);
            DismissWelcome(menu);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_menu_aller", w, h);
            hud.OpenMenu(MainMenu.Tab.Missions);
            var missions = menu != null ? menu.Missions : null;
            string[] sections = { "v19_defis_ecole", "v19_defis_missions", "v19_defis_competitions" };
            for (int i = 0; i < sections.Length; i++)
            {
                SetSection(missions, i);
                Frames(boot, 0.5f);
                Shot(cam, dir, sections[i], w, h);
            }

            // 3. Glossaire (français).
            SetSection(missions, 0);
            hud.OpenMenu(MainMenu.Tab.Sites);
            Invoke(menu, "ShowGlossary", true);
            Frames(boot, 0.4f);
            Shot(cam, dir, "v19_glossaire", w, h);
            Invoke(menu, "ShowGlossary", false);

            // 4. Espagnol : Défis (compétitions, « Dispersión », « Queda por ganar ») et météo avec le vent en m/s (virgule).
            GameSettings.SetLanguage(2);
            GameSettings.SetWindKmh(false);
            // La langue reconstruit le canevas du HUD : l'ancien (détruit en fin d'image) ne doit pas figurer dans la capture.
            RemoveOldCanvas(hud);
            menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            missions = menu != null ? menu.Missions : null;
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Missions);
            SetSection(missions, 2);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_defis_competitions_es", w, h);
            hud.OpenMenu(MainMenu.Tab.Weather);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_meteo_es_virgule", w, h);

            // Retour aux réglages du joueur.
            GameSettings.SetWindKmh(windKmh);
            GameSettings.SetLanguage(lang);
            RemoveOldCanvas(hud);
            hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] Captures menu v19 terminées.");
        }

        /// <summary>Carte d'accueil de première partie : fermée (comme après « Voir toutes les destinations »).</summary>
        static void DismissWelcome(MainMenu menu)
        {
            if (menu == null) return;
            typeof(MainMenu).GetField("_welcomeOpen", Priv)?.SetValue(menu, false);
            typeof(MainMenu).GetMethod("RefreshWelcome", Priv)?.Invoke(menu, null);
        }

        static void RemoveOldCanvas(PlayHud hud)
        {
            var current = typeof(PlayHud).GetField("_canvasGo", Priv)?.GetValue(hud) as GameObject;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.name == "PlayCanvas" && c.gameObject != current) UnityEngine.Object.DestroyImmediate(c.gameObject);
        }

        static void SetSection(MissionsMenu missions, int index)
        {
            if (missions == null) return;
            var method = missions.GetType().GetMethod("SetSection", Priv);
            var secType = missions.GetType().GetNestedType("Section", BindingFlags.NonPublic);
            if (method == null || secType == null) return;
            method.Invoke(missions, new object[] { Enum.ToObject(secType, index) });
        }

        static void Invoke(object target, string name, bool arg)
        {
            if (target == null) return;
            target.GetType().GetMethod(name, Priv)?.Invoke(target, new object[] { arg });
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
            UnityEngine.Object.DestroyImmediate(tex);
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
