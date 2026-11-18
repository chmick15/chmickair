using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v19 de la sauvegarde (recommandations 1 à 6 des tests v18) : réglages avec la carte « Dernière sauvegarde »,
// dialogue « Sauvegarde et progression », confirmation « Recommencer » (Non par défaut), indicateur « Sauvegardé »,
// reprise « Reprendre où tu étais (<lieu>) » dans « Aller à… », et les aides en mode manette.
// Aucune écriture dans la sauvegarde du joueur (PlayerInventory.UseForTests). Sortie : -captureDir, noms v19_*.png.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V19SaveCaptures.Run -captureDir <dossier>
// Compilation seule (sans capture) : -executeMethod ChMickair.EditorTools.V19SaveCaptures.Ping
namespace ChMickair.EditorTools
{
    public static class V19SaveCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>Ne fait rien : vérifie que le projet compile et que la classe se charge.</summary>
        public static void Ping() => Debug.Log("[Ch'Mickair] V19SaveCaptures : compilé.");

        public static void Run()
        {
            int w = 1280, h = 720;
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(dir);

            // Progression d'essai : quelques pièces et un article acheté ; rien n'est écrit dans la sauvegarde réelle.
            var inv = new Inventory { Coins = 37 };
            foreach (var a in ShopCatalog.All) { inv.Articles.Add(a.Id); break; }
            new ChMickair.Sim.MissionProgress(inv.Flags).GrantLicence("decollage", "2026-11-03");
            PlayerInventory.UseForTests(inv, firstLaunch: false);
            PlayerInventory.SetLastSavedForTests(new DateTime(2026, 11, 17, 14, 32, 0));

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            var deco = boot.Region.Poi("deco_alpages");
            if (deco != null) ResumePoint.Record(PlayerInventory.Shared, deco.X, deco.Z, boot.Region.Id, deco.Id);
            boot.TeleportTo(deco);
            Debug.Log("[Ch'Mickair] Captures v19 sauvegarde → " + dir + " (" + w + "×" + h + ")");

            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            var flash = UnityEngine.Object.FindAnyObjectByType<SaveFlash>() ?? SaveFlash.Create();

            // 1. Réglages : la carte « Dernière sauvegarde » à côté de la qualité et du son.
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Settings);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_reglages_sauvegarde", w, h);

            // 2. Dialogue « Sauvegarde et progression ».
            Invoke(menu, "OpenSave");
            Frames(boot, 0.4f);
            Shot(cam, dir, "v19_sauvegarde_dialogue", w, h);

            // 3. Confirmation « Recommencer » : Non par défaut, liste de ce qui sera archivé.
            Invoke(menu, "AskRestart");
            Frames(boot, 0.4f);
            Shot(cam, dir, "v19_recommencer_confirm", w, h);
            Invoke(menu, "HideAsk", true);
            Invoke(menu, "HideSave");

            // 4. Indicateur « Sauvegardé » (1 s) dans le coin bas droit, pendant le vol à pied.
            hud.CloseOverlays();
            if (flash != null) flash.ShowNow();
            Frames(boot, 0.2f);
            Shot(cam, dir, "v19_sauvegarde_indicateur", w, h);

            // 5. Reprise : « Reprendre où tu étais (<lieu>) » en tête de « Aller à… ».
            hud.OpenMenu(MainMenu.Tab.Sites);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_reprise_lieu", w, h);

            // 6. Manette : le dernier périphérique est la manette ; les commandes et l'aide suivent.
            Loc.SetPadMode(true);
            menu?.Refresh();
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Flight);
            menu?.SetTab(MainMenu.Tab.Flight);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_manette_pilotage", w, h);
            hud.OpenMenu(MainMenu.Tab.Sites);
            menu?.SetTab(MainMenu.Tab.Sites);
            Frames(boot, 0.4f);
            Shot(cam, dir, "v19_manette_reprise", w, h);
            hud.CloseOverlays();
            Loc.SetPadMode(false);
            Debug.Log("[Ch'Mickair] Captures v19 sauvegarde terminées.");
        }

        static void Invoke(object target, string method, params object[] args)
        {
            if (target == null) return;
            var m = target.GetType().GetMethod(method, Priv | BindingFlags.Public);
            if (m == null) { Debug.LogWarning("[Ch'Mickair] méthode absente : " + method); return; }
            m.Invoke(target, args);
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
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
