using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v21 : équipement « Pilote entier » avec le secours porté (poignée rouge sur la sellette), fiches boutique (secours,
// sellette, vêtement, voile, accessoire radio possédé) et listes à vignettes (sellettes et secours, vêtements, voiles).
// Une langue, une taille de texte et une résolution par exécution. Sortie : le dossier -captureDir (scratchpad).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V21Captures.Run -captureDir <dossier> -captureLang fr -captureScale 2 -captureW 1600 -captureH 900
// La sauvegarde du joueur n'est jamais écrite (inventaire d'essai, préférences rétablies à la fin).
namespace ChMickair.EditorTools
{
    public static class V21Captures
    {
        const float Dt = 1f / 60f;
        static readonly Vector3 MenuOrigin = new Vector3(600f, -4000f, 0f);
        static readonly Vector3 ShopOrigin = new Vector3(0f, -4000f, 0f);

        public static void Run()
        {
            int w = ArgInt("-captureW", 1600), h = ArgInt("-captureH", 900);
            int scale = ArgInt("-captureScale", 2);
            string lang = Arg("-captureLang") ?? "fr";
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(dir);
            string s = (lang == "fr" ? "" : "_" + lang) + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + w + "x" + h;
            int oldLang = Loc.LangIndex, oldScale = GameSettings.TextScaleIndex;

            GameSettings.SetLanguage(lang == "es" ? 2 : lang == "en" ? 1 : 0);
            GameSettings.SetTextScaleIndex(scale);

            // Inventaire d'essai : sellette légère et veste portées, secours acheté et porté, radio et GPS possédés.
            var inv = new Inventory { Coins = 400, Mode = InventoryMode.Backpack };
            var rescue = ShopCatalog.Of(ShopSlot.Rescue).First(a => a.Id != ShopCatalog.DefaultRescue).Id;
            foreach (var a in new[] { "wing_niko_ecole_m_origine", "wing_piej_cross_m_origine", "harness_light_gris", "jacket_pro_vert",
                                      "helmet_pro_bleu", "gloves_cuir_marron", "pants_rando_vert", "shoes_hike_orange", "acc_radio", "acc_gps", rescue })
                inv.Articles.Add(a);
            foreach (var a in new[] { "harness_light_gris", "jacket_pro_vert", "helmet_pro_bleu", "gloves_cuir_marron", "pants_rando_vert",
                                      "shoes_hike_orange", rescue })
                inv.Equip(a);
            PlayerInventory.UseForTests(inv);

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v21.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            boot.ApplyEquipment(inv);

            // Équipement : « Pilote entier » avec le secours (vue par défaut : pilote de face).
            var hud = boot.Hud;
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Gear);
            var menu = Menu(hud);
            SetCategory(menu, "Harness");
            SelectGear(menu, rescue);
            Frames(boot, 0.8f);
            Shot(boot.Cam, dir, "v21_equipement_pilote_secours" + s, w, h);
            hud.CloseOverlays();

            // Boutique : fiches (secours, sellette, vêtement, voile, radio) et listes à vignettes.
            var shop = game.ShopWindow;
            game.OpenShop();
            Frames(boot, 0.6f);
            shop.SelectGroup(ShopWindow.Group.Harness);
            Frames(boot, 2.5f);
            Shot(boot.Cam, dir, "v21_boutique_liste_sellettes" + s, w, h);
            shop.Select(rescue);
            Frames(boot, 0.6f);
            Shot(boot.Cam, dir, "v21_boutique_fiche_secours" + s, w, h);
            shop.Select("harness_light_gris");
            Frames(boot, 0.6f);
            Shot(boot.Cam, dir, "v21_boutique_fiche_sellette" + s, w, h);
            shop.SelectGroup(ShopWindow.Group.Clothes);
            Frames(boot, 2.5f);
            Shot(boot.Cam, dir, "v21_boutique_liste_vetements" + s, w, h);
            shop.Select("jacket_alpin_rouge");   // fiche d'un vêtement (la veste portée reste verte)
            Frames(boot, 0.6f);
            Shot(boot.Cam, dir, "v21_boutique_fiche_vetement" + s, w, h);
            shop.SelectGroup(ShopWindow.Group.Wing);
            Frames(boot, 2.5f);
            Shot(boot.Cam, dir, "v21_boutique_liste_voiles" + s, w, h);
            shop.Select("wing_piej_cross_m_origine");
            Frames(boot, 0.6f);
            Shot(boot.Cam, dir, "v21_boutique_fiche_voile" + s, w, h);
            shop.SelectGroup(ShopWindow.Group.Accessory);
            shop.Select("acc_radio");
            Frames(boot, 0.8f);
            Shot(boot.Cam, dir, "v21_boutique_accessoire_radio" + s, w, h);
            game.CloseWindow();
            hud.CloseOverlays();
            Frames(boot, 0.3f);

            GameSettings.SetLanguage(oldLang);
            // Écrit directement les préférences : les écrans de la scène s'abonnent à la langue (évite les objets détruits).
            PlayerPrefs.SetInt("cm.lang", oldLang);
            PlayerPrefs.SetInt("cm.textscale", oldScale);
            PlayerPrefs.Save();
            Debug.Log("[Ch'Mickair] Captures v21 terminées → " + dir);
        }

        /// <summary>Menu « Au sol » après un posé sous secours (v21 : raison sous les lignes grisées). Sortie : -captureDir.</summary>
        public static void GroundMenu()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(dir);
            GroundCaptures.RescueMenu(dir);
        }

        static MainMenu Menu(PlayHud hud) => typeof(PlayHud).GetField("_menu", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(hud) as MainMenu;

        static void SetCategory(MainMenu menu, string name)
        {
            var t = typeof(MainMenu);
            var catType = t.GetNestedType("GearCat", BindingFlags.NonPublic);
            var m = t.GetMethod("SetGearCat", BindingFlags.NonPublic | BindingFlags.Instance);
            m.Invoke(menu, new[] { Enum.Parse(catType, name) });
        }

        static void SelectGear(MainMenu menu, string article)
        {
            var m = typeof(MainMenu).GetMethod("SelectGear", BindingFlags.NonPublic | BindingFlags.Instance);
            m.Invoke(menu, new object[] { article });
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++)
            {
                boot.Frame(Dt, new PlayInput());
                GearPreview.Get("menu", MenuOrigin, 512, 463, boot.Cam).Tick(Dt);
                GearPreview.Get("boutique", ShopOrigin, 512, 512, boot.Cam).Tick(Dt);
            }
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
