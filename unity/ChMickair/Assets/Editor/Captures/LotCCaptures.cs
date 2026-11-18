using System;
using System.IO;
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

// Captures v18 (lot C) : menu Équipement (sélection ≠ portée, vue Tenue, accessoires visibles, voile avec pilote), boutique
// (voile essayée avec le pilote, tenue rapprochée, taille conseillée, accessoires visibles ou non, coloris « origine »
// propre à chaque modèle) et sac (conseil corrigé). GPU requis (sans --nographics), inventaire d'essai, sauvegarde intacte :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.LotCCaptures.Run -captureLang fr -captureDir <dossier>
//   … -captureSet menu | shop | sac | tout (défaut) ; -captureLang es / en.
namespace ChMickair.EditorTools
{
    public static class LotCCaptures
    {
        const float Dt = 1f / 60f;
        static readonly Vector3 MenuOrigin = new Vector3(600f, -4000f, 0f);
        static readonly Vector3 ShopOrigin = new Vector3(0f, -4000f, 0f);

        public static void Run()
        {
            int w = ArgInt("-captureW", 1600), h = ArgInt("-captureH", 900);
            string lang = Arg("-captureLang") ?? "fr";
            string set = Arg("-captureSet") ?? "tout";
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/boutique"));
            Directory.CreateDirectory(dir);
            Loc.LangIndex = lang == "es" ? 2 : lang == "en" ? 1 : 0;

            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_capture_v18.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            Debug.Log("[Ch'Mickair] Captures v18 lot C (" + lang + ", " + w + "×" + h + ") → " + dir);

            if (set == "tout" || set == "menu") MenuShots(boot, inv, dir, lang, w, h);
            if (set == "tout" || set == "shop") ShopShots(boot, game, dir, lang, w, h);
            if (set == "tout" || set == "sac") BagShots(boot, game, dir, lang, w, h);
            game.CloseWindow();
            boot.Hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] Captures v18 lot C terminées.");
        }

        // ------------------------------------------------------------------ menu Équipement

        static void MenuShots(ValleyBootstrap boot, Inventory inv, string dir, string lang, int w, int h)
        {
            var hud = boot.Hud;
            boot.ApplyEquipment(inv);
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Gear);
            var menu = Menu(hud);
            string s = lang == "fr" ? "" : "_" + lang;

            // Sélection ≠ portée : la voile Piej Cross est essayée, la Niko Bio (portée) reste marquée « Équipé ».
            SetCategory(menu, "Wing");
            SelectGear(menu, "wing_piej_cross_m_neon");
            Frames(boot, 0.6f);
            Shot(dir, "v18_menu_equipement_selection" + s, w, h, boot.Cam);

            // Vue Tenue : sellette airbag essayée, rapprochée sur le buste, la sellette, le casque et les gants.
            SetCategory(menu, "Harness");
            SelectGear(menu, "harness_airbag_orange");
            PickGearView(menu, "Outfit");
            Frames(boot, 0.6f);
            Shot(dir, "v18_menu_equipement_vue_tenue" + s, w, h, boot.Cam);

            // Accessoires emportés, visibles sur le pilote (lunettes, vario de poignet, GPS, radio), pilote entier.
            SetCategory(menu, "Accessory");
            Frames(boot, 0.6f);
            Shot(dir, "v18_menu_equipement_accessoires" + s, w, h, boot.Cam);

            // Voile avec le pilote suspendu dessous (vue par défaut de la catégorie voile).
            SetCategory(menu, "Wing");
            Frames(boot, 0.6f);
            Shot(dir, "v18_menu_equipement_voile_pilote" + s, w, h, boot.Cam);
            hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ boutique

        static void ShopShots(ValleyBootstrap boot, HikeFlyGame game, string dir, string lang, int w, int h)
        {
            var cam = boot.Cam;
            string s = lang == "fr" ? "" : "_" + lang;
            var shop = game.ShopWindow;
            game.OpenShop();
            Frames(boot, 0.6f);

            // Essayer une voile : le pilote suspendu dessous, à l'échelle, vue de trois quarts.
            shop.OpenGamme("Piej");
            shop.Select("wing_piej_cross_m_neon");
            Frames(boot, 0.6f);
            Shot(dir, "v18_boutique_voile_pilote" + s, w, h, cam);

            // Tenue rapprochée d'une veste (buste, sellette, casque, gants) : la bascule de vue « Tenue ».
            shop.Select("jacket_alpin_rouge");
            ShopView(shop, "Outfit");
            Frames(boot, 0.6f);
            Shot(dir, "v18_boutique_tenue_rapprochee" + s, w, h, cam);

            // Taille : ce qu'elle change et la taille qui convient au pilote (fiche).
            shop.OpenGamme("Niko");
            shop.Select("wing_niko_bio_m_origine");
            ShopView(shop, "Wing");
            Frames(boot, 0.6f);
            Shot(dir, "v18_boutique_taille_pour_toi" + s, w, h, cam);

            // Accessoires : un visuel (GPS) et un sans visuel (anémomètre), dit sur la fiche.
            shop.Select("acc_gps");
            Frames(boot, 0.5f);
            Shot(dir, "v18_boutique_accessoire_visible" + s, w, h, cam);
            shop.Select("acc_anemo");
            Frames(boot, 0.5f);
            Shot(dir, "v18_boutique_accessoire_sans_visuel" + s, w, h, cam);

            // Coloris « origine » : un dessin propre à chaque modèle.
            shop.OpenGamme("Ch'Mick");
            shop.Select("wing_chmick_pivot_m_origine");
            Frames(boot, 0.6f);
            Shot(dir, "v18_boutique_origine_pivot" + s, w, h, cam);
            shop.OpenGamme("Nanard");
            shop.Select("wing_nanard_soar_m_origine");
            Frames(boot, 0.6f);
            Shot(dir, "v18_boutique_origine_soar" + s, w, h, cam);
            game.CloseWindow();
            Frames(boot, 0.3f);
        }

        // ------------------------------------------------------------------ sac

        static void BagShots(ValleyBootstrap boot, HikeFlyGame game, string dir, string lang, int w, int h)
        {
            string s = lang == "fr" ? "" : "_" + lang;
            var m = typeof(HikeFlyGame).GetMethod("OpenWindow", BindingFlags.NonPublic | BindingFlags.Instance);
            var windowType = typeof(HikeFlyGame).GetNestedType("Window", BindingFlags.NonPublic);
            m.Invoke(game, new[] { Enum.Parse(windowType, "Bag") });
            Frames(boot, 0.6f);
            Shot(dir, "v18_sac_conseil_corrige" + s, w, h, boot.Cam);
            game.CloseWindow();
            Frames(boot, 0.3f);
        }

        // ------------------------------------------------------------------ outils

        /// <summary>Inventaire d'essai : voiles des gammes (dont une taille S et M), vêtements, accessoires visibles et un sans visuel.</summary>
        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 400, Mode = InventoryMode.Backpack };
            foreach (var a in new[]
            {
                "wing_piej_cross_m_neon", "wing_niko_bio_m_origine", "wing_nanard_soar_m_origine", "wing_chmick_pivot_m_origine",
                "wing_niko_bio_s_origine", "jacket_alpin_rouge", "helmet_pro_bleu", "gloves_cuir_marron", "harness_airbag_orange",
                "acc_glasses", "acc_vario", "acc_gps", "acc_radio", "acc_anemo",
            })
                inv.Articles.Add(a);
            inv.Equip("harness_std_gris");
            return inv;
        }

        static void SetCategory(MainMenu menu, string name)
        {
            var t = typeof(MainMenu);
            var catType = t.GetNestedType("GearCat", BindingFlags.NonPublic);
            t.GetMethod("SetGearCat", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(menu, new[] { Enum.Parse(catType, name) });
        }

        static void SelectGear(MainMenu menu, string article)
            => typeof(MainMenu).GetMethod("SelectGear", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(menu, new object[] { article });

        static void PickGearView(MainMenu menu, string view)
            => typeof(MainMenu).GetMethod("PickGearView", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(menu, new object[] { Enum.Parse(typeof(GearShot), view) });

        static void ShopView(ShopWindow shop, string view)
            => typeof(ShopWindow).GetMethod("PickView", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(shop, new object[] { Enum.Parse(typeof(GearShot), view) });

        static MainMenu Menu(PlayHud hud) => typeof(PlayHud).GetField("_menu", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(hud) as MainMenu;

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

        static void Shot(string dir, string name, int w, int h, Camera cam)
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
