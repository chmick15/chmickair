using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Capture v25 « Aller à… » au clavier : onglet Lieux ouvert, focus sur le premier lieu, puis ↓ répétées (le repère de
// sélection et le défilement suivent). Une langue et une résolution par lancement.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25SitesCaptures.Run -captureDir <dossier> -captureLang fr
namespace ChMickair.EditorTools
{
    public static class V25SitesCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v25_aller"));
            string lang = Arg("-captureLang") ?? "fr";
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(lang == "es" ? 2 : lang == "en" ? 1 : 0);
            GameSettings.SetTextScaleIndex(0);
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Simple, PilotSex = PilotSex.Woman, PilotName = "Anaïs" };
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] [v25 aller] pas de ValleyBootstrap"); return; }
            boot.EnsureInit();
            var hud = boot.Hud;
            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Sites);
            menu?.SetTab(MainMenu.Tab.Sites);   // construit la liste des lieux
            var list = typeof(MainMenu).GetField("_siteButtons", Priv)?.GetValue(menu) as List<Button>;
            if (list == null || list.Count == 0) { Debug.LogError("[Ch'Mickair] [v25 aller] aucun lieu dans la liste"); return; }
            UiKit.KeyboardNav = true;
            Frames(boot, 0.4f);
            for (int i = 0; i < 3; i++) Debug.Log("[Ch'Mickair] [v25 aller] lieu " + i + " : mode " + list[i].navigation.mode + ", bas " + (list[i].navigation.selectOnDown ? list[i].navigation.selectOnDown.name : "aucun") + ", interactif " + list[i].interactable + ", actif " + list[i].isActiveAndEnabled);
            Selectable sel = list[0];
            UiKit.Events.SetSelectedGameObject(sel.gameObject);
            Frames(boot, 0.3f);
            Shot(boot.Cam, dir, "v25_aller_" + lang + "_1_premier");
            for (int k = 1; k <= 5; k++) { sel = Down(sel); Frames(boot, 0.1f); }
            Frames(boot, 0.4f);
            Shot(boot.Cam, dir, "v25_aller_" + lang + "_2_bas5");
            Debug.Log("[Ch'Mickair] [v25 aller] après 5 ↓ : " + sel.name + " (" + Index(list, sel) + " / " + list.Count + ")");
            for (int k = 1; k <= 12; k++) { sel = Down(sel); Frames(boot, 0.1f); }
            Frames(boot, 0.4f);
            Shot(boot.Cam, dir, "v25_aller_" + lang + "_3_bas17");
            Debug.Log("[Ch'Mickair] [v25 aller] après 17 ↓ : " + sel.name + " (" + Index(list, sel) + " / " + list.Count + ")");
            hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] [v25 aller] captures écrites : " + dir);
        }

        static Selectable Down(Selectable s)
        {
            var n = s.FindSelectableOnDown();
            if (n != null) UiKit.Events.SetSelectedGameObject(n.gameObject);
            return n != null ? n : s;
        }

        static int Index(List<Button> l, Selectable s)
        {
            for (int i = 0; i < l.Count; i++) if (l[i] == s) return i;
            return -1;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name)
        {
            UiKit.FocusFrame.SyncAll();   // le cadre de focus suit la sélection (pas de boucle Update pendant la capture)
            var cur = UiKit.Events != null ? UiKit.Events.currentSelectedGameObject : null;
            var fl = cur != null ? cur.GetComponent<UiKit.FocusLabel>() : null;
            var gr = cur != null ? cur.GetComponent<UnityEngine.UI.Selectable>()?.targetGraphic : null;
            Debug.Log("[Ch'Mickair] [v25 aller] sélection : " + (cur != null ? cur.name : "aucune") + ", focus " + (fl != null ? fl.IsOn.ToString() : "sans FocusLabel") + ", fond " + (gr != null ? gr.color.ToString() : "?") + ", KeyboardNav " + UiKit.KeyboardNav);
            var tex = HudCapture.Frame(cam, 1280, 720);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] capture " + name);
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
