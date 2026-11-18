using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v22 (finitions) : menu Échap avec « Sauvegarder » et sa confirmation, dialogue « Sauvegarde et progression »,
// boussole avec le vent à pied et en vol (complète, réduite, immersion), fiches de compétition (brevet propre, Départ visible).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V22FinishCaptures.Run -captureDir <dossier> -captureW 1600 -captureH 900
// La sauvegarde n'est jamais écrite (inventaire d'essai) : la confirmation est affichée telle qu'elle sortirait d'une vraie écriture.
namespace ChMickair.EditorTools
{
    public static class V22FinishCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
        static string _dir;
        static int _w, _h;

        public static void Run()
        {
            _w = ArgInt("-captureW", 1600);
            _h = ArgInt("-captureH", 900);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures"));
            Directory.CreateDirectory(_dir);
            GameSettings.SetLanguage(0);
            GameSettings.SetTextScaleIndex(0);

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            var inv = new Inventory { Coins = 120, Mode = InventoryMode.Backpack };
            foreach (var id in new[] { "wing_niko_ecole_m_origine", "harness_light_gris", "jacket_alpin_rouge", "helmet_pro_bleu", "acc_anemo", "acc_gps" })
                inv.Articles.Add(id);
            inv.Equip("wing_niko_ecole_m_origine");
            inv.Equip("harness_light_gris");
            inv.Equip("jacket_alpin_rouge");
            inv.Equip("helmet_pro_bleu");
            PlayerInventory.UseForTests(inv);   // jamais écrit dans la sauvegarde du joueur
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v22_finish.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.ApplyEquipment(inv);
            var cam = boot.Cam;
            var hud = boot.Hud;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.8f);

            // 1. Menu Échap : onglet Sites, pied avec « Sauvegarder » à gauche de « Retour au titre ».
            hud.OpenMenu(MainMenu.Tab.Sites);
            Frames(boot, 0.6f);
            var menu = Field<MainMenu>(hud, "_menu");
            Shot(cam, "menu_echap_sauvegarder");

            // 2. Sauvegarde manuelle : confirmation « Partie sauvegardée à HH:MM » (indicateur) et dans le dialogue.
            string stamp = DateTime.Now.ToString("HH:mm");
            SaveFlash.ShowMessage(Loc.F("SAVE_MANUAL_DONE", stamp), 4f);
            Frames(boot, 0.3f);
            Shot(cam, "menu_echap_sauvegarde_confirmee");
            Invoke(menu, "OpenSave");
            Frames(boot, 0.5f);
            Invoke(menu, "SaveStatus", Loc.F("SAVE_MANUAL_DONE", stamp) + "  ·  " + Loc.Get("SAVE_MANUAL_FLIGHT"), UiKit.Soft);
            Frames(boot, 0.3f);
            Shot(cam, "reglages_sauvegarde_dialogue");
            Invoke(menu, "HideSave", true);
            hud.CloseOverlays();
            Frames(boot, 0.3f);

            // 3. Compétitions à pied : fiche de la course longue (brevet 12) et de la précision (brevet 8).
            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.5f);
            var missions = menu.Missions;
            SetSection(missions, 2);
            Select(missions, CompetitionCatalog.Find("course_longue"));
            Frames(boot, 0.5f);
            Shot(cam, "competition_fiche_longue_brevet12");
            Select(missions, CompetitionCatalog.Find("precision_soaring"));
            Frames(boot, 0.5f);
            Shot(cam, "competition_fiche_precision_brevet8");
            hud.CloseOverlays();
            Frames(boot, 0.3f);

            // 4. Boussole à pied, avant le décollage.
            Frames(boot, 0.6f);
            Shot(cam, "boussole_vent_pied");

            // 5. En vol : complète, réduite, immersion.
            boot.StartFlightForBench(250f, 0f);
            Frames(boot, 2.5f);
            hud.CloseOverlays();
            GameSettings.SetHudMode(GameSettings.HudFull);
            Frames(boot, 0.4f);
            Shot(cam, "boussole_vent_vol_complete");
            GameSettings.SetHudMode(GameSettings.HudReduced);
            Frames(boot, 0.4f);
            Shot(cam, "boussole_vent_vol_reduite");
            GameSettings.SetHudMode(GameSettings.HudImmersion);
            Frames(boot, 0.4f);
            Shot(cam, "boussole_vent_vol_immersion");
            GameSettings.SetHudMode(GameSettings.HudFull);
            Frames(boot, 0.2f);
            Debug.Log("[Ch'Mickair] Captures v22 (finitions) terminées → " + _dir);
        }

        static void SetSection(MissionsMenu missions, int index)
        {
            var method = missions.GetType().GetMethod("SetSection", Priv);
            var secType = missions.GetType().GetNestedType("Section", BindingFlags.NonPublic);
            if (method == null || secType == null) return;
            method.Invoke(missions, new object[] { Enum.ToObject(secType, index) });
        }

        static void Select(MissionsMenu menu, object item)
            => menu.GetType().GetMethod("Select", Priv)?.Invoke(menu, new[] { item });

        static void Invoke(object target, string name, params object[] args)
        {
            if (target == null) return;
            var m = target.GetType().GetMethod(name, Priv);
            if (m == null) Debug.LogWarning("[Ch'Mickair] méthode absente : " + name);
            m?.Invoke(target, args);
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string screen)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, "v22_" + screen + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static T Field<T>(object o, string name) where T : class
            => o?.GetType().GetField(name, Priv)?.GetValue(o) as T;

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
