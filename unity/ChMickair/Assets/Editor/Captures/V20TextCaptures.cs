using System.IO;
using System.Linq;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;

// Captures des textes v20 (recommandations 1 à 5 des analyses v19) : onglet Pilotage complet (commandes, « R maintenu :
// secours »), GPS en km/h puis en m/s, dialogue « Quitter le jeu ? » en vol (perte du vol), refus de E loin d'un décollage
// (invite « Échap : Aller à… »). Sortie : docs/captures/menu/v20_textes_*.png (ou -captureDir).
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.V20TextCaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V20TextCaptures
    {
        const float Dt = 1f / 60f;

        public static void Run()
        {
            int w = 1600, h = 900;
            string dir = ParagliderCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            // Inventaire d'essai avec le GPS (écran GPS en vol) ; la sauvegarde du joueur n'est pas écrite.
            var inv = new Inventory();
            inv.Articles.Add("acc_gps");
            PlayerInventory.UseForTests(inv);
            GameSettings.SetLanguage(0);
            bool kmh = GameSettings.WindKmh;
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;

            // 1. À pied : E refusé sur l'eau (hors décollage) : l'invite, puis le message avec « Échap : Aller à… ».
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            var water = FindWater(boot);
            boot.Walker.Teleport(water);
            Frames(boot, 6f);   // le message d'arrivée (5 s) passe avant l'invite et le refus
            Debug.Log("[Ch'Mickair] Invite sur l'eau : " + boot.PromptText());
            Shot(cam, dir, "v20_textes_refus_E_invite", w, h);
            InvokePrivate(boot, "TryLaunch");
            Frames(boot, 0.4f);
            Shot(cam, dir, "v20_textes_refus_E_message", w, h);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.3f);

            // 2. En vol : GPS en km/h puis en m/s (vitesses de sol et de vent dans l'unité du réglage).
            boot.StartFlightForBench(250f, 0f);
            Frames(boot, 2.5f);
            hud.CloseOverlays();
            hud.CycleGps();
            GameSettings.SetWindKmh(true);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v20_textes_gps_kmh", w, h);
            GameSettings.SetWindKmh(false);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v20_textes_gps_ms", w, h);
            GameSettings.SetWindKmh(kmh);

            // 3. Onglet Pilotage complet (commandes par contexte, R = secours, réglages du vol) : haut puis bas de la zone.
            hud.OpenMenu(MainMenu.Tab.Flight);
            Frames(boot, 0.6f);
            Shot(cam, dir, "v20_textes_pilotage", w, h);
            foreach (var sr in Object.FindObjectsByType<UnityEngine.UI.ScrollRect>(FindObjectsSortMode.None))
                if (sr.name == "Zone commandes" || sr.content != null && sr.content.name == "Contenu commandes")
                    sr.verticalNormalizedPosition = 0.35f;
            Frames(boot, 0.4f);
            Shot(cam, dir, "v20_textes_pilotage_commandes_bas", w, h);
            hud.CloseOverlays();

            // 4. Quitter en vol : le dialogue prévient que le vol et la manche seront perdus.
            hud.OpenMenu(MainMenu.Tab.Flight);
            Frames(boot, 0.3f);
            var menu = (MainMenu)typeof(PlayHud).GetField("_menu", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud);
            InvokePrivate(menu, "ShowQuitConfirm");
            Frames(boot, 0.4f);
            Shot(cam, dir, "v20_textes_quitter_en_vol", w, h);
            InvokePrivate(menu, "HideQuitConfirm", false);
            hud.CloseOverlays();
            Frames(boot, 0.2f);
            Debug.Log("[Ch'Mickair] Captures des textes v20 terminées → " + dir);
        }

        /// <summary>Point d'eau (lac) loin des sentiers : le marcheur y est sur l'eau, hors de tout décollage.</summary>
        static System.Numerics.Vector2 FindWater(ValleyBootstrap boot)
        {
            var hf = boot.Region.Hf;
            for (float x = hf.OriginX + 300f; x < hf.OriginX + hf.SizeM - 300f; x += 25f)
                for (float z = hf.OriginZ + 300f; z < hf.OriginZ + hf.SizeM - 300f; z += 25f)
                    if (hf.HeightAt(x, z) < boot.Region.LakeLevel - 1.5f) return new System.Numerics.Vector2(x, z);
            return System.Numerics.Vector2.Zero;
        }

        static void InvokePrivate(object target, string name, params object[] args)
        {
            var m = target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (m == null) { Debug.LogError("[Ch'Mickair] méthode absente : " + name); return; }
            m.Invoke(target, args.Length == 0 ? null : args);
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
    }
}
