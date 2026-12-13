using System;
using System.IO;
using System.Linq;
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

// Captures v26 (carte, écran, messages) : carte entière, zoomée sur un élément et dézoomée ; HUD à pied (anémomètre,
// GPS avec repère), à vélo, en vol. Chaque image journalise « [HUD] contrôle capture WxH : N » (0 attendu).
// FR, EN ou ES ; 1600×900 à 100 % ou 1280×720 à 150 %.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V26Captures.Run -captureLang fr,en,es -captureSets 1600x900x0,1280x720x2
// Sorties : docs/captures/menu/v26_carte_*.png et docs/captures/jeu/v26_hud_*.png (ou -captureDir, pour les deux).
// Progression d'essai (PlayerInventory.UseForTests) : rien n'est écrit dans la sauvegarde.
namespace ChMickair.EditorTools
{
    public static class V26Captures
    {
        const float Dt = 1f / 60f;
        static string _dirMenu, _dirJeu, _tag = "";
        static int _w, _h;

        public static void Run()
        {
            string dir = Arg("-captureDir");
            _dirMenu = dir ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            _dirJeu = dir ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(_dirMenu);
            Directory.CreateDirectory(_dirJeu);
            var langs = (Arg("-captureLang") ?? "fr").Split(',');
            var sets = (Arg("-captureSets") ?? "1600x900x0,1280x720x2").Split(',');
            var scenes = (Arg("-captureScenes") ?? "carte,hud").Split(',');
            int oldLang = Loc.LangIndex, oldScale = GameSettings.TextScaleIndex;
            try
            {
                foreach (var langArg in langs)
                    foreach (var set in sets)
                    {
                        var parts = set.Split('x');
                        _w = int.Parse(parts[0]);
                        _h = int.Parse(parts[1]);
                        int scale = int.Parse(parts[2]);
                        V24DefisCaptures.ClearStaleSubscribers();
                        GameSettings.SetLanguage(langArg == "es" ? 2 : langArg == "en" ? 1 : 0);
                        GameSettings.SetTextScaleIndex(scale);
                        _tag = langArg + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + _w + "x" + _h;
                        Debug.Log("[Ch'Mickair] v26 captures : " + _tag + " (" + string.Join(",", scenes) + ")");
                        if (scenes.Contains("carte")) MapScenario();
                        if (scenes.Contains("hud")) HudScenario();
                    }
            }
            finally
            {
                PlayerPrefs.SetInt("cm.lang", oldLang);
                PlayerPrefs.SetInt("cm.textscale", oldScale);
                PlayerPrefs.Save();
            }
        }

        // ------------------------------------------------------------------ carte

        static void MapScenario()
        {
            var inv = new Inventory { Coins = 40 };
            PlayerInventory.UseForTests(inv);
            var boot = Open(inv, "deco_alpages");
            boot.Hud.ShowMap();
            Frames(boot, 0.5f);
            var map = MapOf(boot);
            map.SetFilter(MapFilter.AllMask);
            Frames(boot, 0.3f);
            Shot(boot.Cam, _dirMenu, "v26_carte_entiere");
            var target = boot.Region.Pois.FirstOrDefault(p => p.Type == "summit" && !p.Secret && boot.Trails.HasRoute(p.Id))
                         ?? boot.Region.Pois.First(p => boot.Trails.HasRoute(p.Id));
            map.Select(target.Id);
            map.FocusView(3f, target.X, target.Z);   // zoom ×3 centré sur l'élément choisi
            Frames(boot, 0.3f);
            Shot(boot.Cam, _dirMenu, "v26_carte_zoom_selection");
            map.FocusView(1f, target.X, target.Z);   // vue entière, élément toujours choisi
            Frames(boot, 0.3f);
            Shot(boot.Cam, _dirMenu, "v26_carte_dezoom_selection");
            boot.Hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ HUD

        static void HudScenario()
        {
            // À pied, avec l'anémomètre (vent et verdict de décollage).
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_anemo");
            PlayerInventory.UseForTests(inv);
            var boot = Open(inv, "deco_alpages");
            Frames(boot, 0.8f);
            Shot(boot.Cam, _dirJeu, "v26_hud_pied_anemometre");

            // À pied, avec le GPS de poignet et un repère posé (guidage, distance, dénivelé).
            inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_anemo");
            PlayerInventory.UseForTests(inv);
            boot = Open(inv, "deco_alpages");
            var wp = boot.Region.Pois.FirstOrDefault(p => p.Type == "summit" && !p.Secret) ?? boot.Region.Pois.First();
            boot.Target.Set(wp.X, wp.Z);
            Frames(boot, 0.8f);
            Shot(boot.Cam, _dirJeu, "v26_hud_pied_gps_repere");

            // Messages à pied : information (haut), toast d'objet (centre-bas), conseil du moniteur (bas), même image.
            inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            PlayerInventory.UseForTests(inv);
            boot = Open(inv, "deco_alpages");
            boot.Hud.Message(Loc.Get("TOAST_WELCOME"), 20f);
            boot.Hud.Pickup(Loc.F("TOAST_FOUND", Loc.Get("ITEM_WATER")), PickupKind.Item, 20f);   // v27 : avec le nom de l'objet (et non « Trouvé : » vide)
            boot.Hud.Advice(Loc.Get("TIP_POLES"), 20f);
            Frames(boot, 0.8f);
            Shot(boot.Cam, _dirJeu, "v26_hud_messages_pied");
            // Toast de pièces seul (icône de pièce), la pièce spéciale ensuite.
            boot.Hud.ClearMessages();
            boot.Hud.Pickup("+" + Loc.Get("HUD_COINS") + " 5", PickupKind.Coin, 20f);
            Frames(boot, 0.5f);
            Shot(boot.Cam, _dirJeu, "v26_hud_toast_pieces");
            boot.Hud.ClearMessages();
            boot.Hud.Pickup(Loc.F("SPECIAL_FOUND", "5"), PickupKind.Special, 20f);
            Frames(boot, 0.5f);
            Shot(boot.Cam, _dirJeu, "v26_hud_toast_speciale");

            // Vélo : invite « K : monter sur le vélo » près du vélo posé.
            inv = new Inventory { Coins = 40, Mode = InventoryMode.Simple };
            inv.UnlockBike();
            inv.Articles.Add("acc_anemo");
            PlayerInventory.UseForTests(inv);
            boot = Open(inv, "deco_alpages");
            boot.Frame(Dt, new PlayInput { BikePressed = true });   // K : le vélo arrive à côté
            Frames(boot, 0.8f);
            Shot(boot.Cam, _dirJeu, "v26_hud_velo_pied_invite");
            boot.Frame(Dt, new PlayInput { BikePressed = true });   // K : monter
            Frames(boot, 0.8f);
            Shot(boot.Cam, _dirJeu, "v26_hud_velo_monte");

            // En vol : interface complète, GPS avec repère, anémomètre à pied non concerné.
            inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_vario");
            inv.Articles.Add("acc_anemo");
            PlayerInventory.UseForTests(inv);
            boot = Open(inv, "deco_alpages");
            var summit = boot.Region.Pois.FirstOrDefault(p => p.Type == "summit" && !p.Secret) ?? boot.Region.Pois.First();
            boot.Target.Set(summit.X, summit.Z);
            // Objectif de mission : il démarre à pied (le décollage de la mission), puis on vole.
            boot.Missions.StartMission(MissionCatalog.Find("precision_saint_aile"));
            boot.StartFlightForBench(200f, 0f);
            boot.ApplyEquipment(inv);
            Frames(boot, 1.2f);
            Shot(boot.Cam, _dirJeu, "v26_hud_vol_complet");
            // Objectif de mission en vol (panneau d'étapes) avec un toast : quatre styles à l'écran.
            boot.Hud.Pickup("+" + Loc.Get("HUD_COINS") + " 5", PickupKind.Coin, 20f);
            Frames(boot, 1.2f);
            Shot(boot.Cam, _dirJeu, "v26_hud_vol_objectif");
            boot.Hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ outils

        static MapScreen MapOf(ValleyBootstrap boot)
        {
            var f = typeof(PlayHud).GetField("_map", BindingFlags.NonPublic | BindingFlags.Instance);
            return (MapScreen)f.GetValue(boot.Hud);
        }

        static ValleyBootstrap Open(Inventory inv, string poi)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v26_" + _tag + ".json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi(poi));
            Frames(boot, 0.6f);
            return boot;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(dir, name + "__" + _tag + ".png"), tex.EncodeToPNG());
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
