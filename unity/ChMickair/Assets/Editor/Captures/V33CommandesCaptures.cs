using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Captures v33 (lot V33-COMMANDES) : aides de touches clavier (AZERTY) contre manette, et menu Réglages avec les nouveaux
// curseurs (stick droit, plafonds du frein S et de l'accélérateur).
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.V33CommandesCaptures.Run
// Images : unity/ChMickair/Captures/v33_commandes/<écran>_<périphérique>.png
namespace ChMickair.EditorTools
{
    public static class V33CommandesCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        static string _dir;
        static int _w = 1600, _h = 900;

        public static void Run()
        {
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_commandes"));
            Directory.CreateDirectory(_dir);
            int oldLang = Loc.LangIndex;
            try
            {
                V24DefisCaptures.ClearStaleSubscribers();
                GameSettings.SetLanguage(0);
                Loc.ForceKeyLayout("azerty");   // disposition AZERTY : les lettres affichées sont celles du clavier réel
                Scenario();
            }
            finally
            {
                Loc.ForceKeyLayout(null);
                Loc.SetPadMode(false);
                PlayerPrefs.SetInt("cm.lang", oldLang);
                PlayerPrefs.Save();
            }
        }

        static void Scenario()
        {
            var inv = new Inventory { Coins = 40, PilotName = "Anaïs" };
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] [v33] pas de ValleyBootstrap"); return; }
            boot.EnsureInit();
            HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v33_commandes.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            var hud = boot.Hud;
            hud.CloseOverlays();
            UiKit.KeyboardNav = true;

            foreach (bool pad in new[] { false, true })
            {
                string dev = pad ? "manette" : "clavier";
                Loc.SetPadMode(pad);
                hud.OpenMenu(MainMenu.Tab.Flight);
                var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
                if (menu == null) { Debug.LogError("[Ch'Mickair] [v33] pas de menu"); return; }
                menu.SetTab(MainMenu.Tab.Flight);
                Frames(boot, 0.4f);
                Shot(boot.Cam, "aide_commandes_vol_" + dev);

                hud.CloseOverlays();
                hud.OpenMenu(MainMenu.Tab.Settings);
                menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
                menu.SetTab(MainMenu.Tab.Settings);
                var page = ((RectTransform[])Get(menu, "_pages"))[(int)MainMenu.Tab.Settings];
                var sr = page.GetComponentInChildren<ScrollRect>(true);
                if (sr != null)
                {
                    // Groupe jeu : sensibilité souris, stick droit, plafonds clavier (curseurs v33).
                    sr.verticalNormalizedPosition = 1f;
                    Select(((UiKit.Slider01)Get(menu, "_stickSens")).gameObject);
                    Frames(boot, 0.4f);
                    Shot(boot.Cam, "reglages_stick_" + dev);
                }
                hud.CloseOverlays();
            }
            UiKit.KeyboardNav = false;
            Loc.SetPadMode(false);
        }

        static void Select(GameObject go)
        {
            UiKit.Events.SetSelectedGameObject(go);
        }

        static object Get(object o, string name) => o.GetType().GetField(name, Priv).GetValue(o);

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string name)
        {
            UiKit.FocusFrame.SyncAll();
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] [v33] capture " + name + ".png");
        }
    }
}
