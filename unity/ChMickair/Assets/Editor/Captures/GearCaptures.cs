using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Glider;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v16 : boutique (niveau gammes, niveau modèles d'une gamme, sellettes légère / airbag de face et de dos, vestes
// alpine / pro, pantalons randonnée / technique) et menu Équipement (seulement les coloris possédés, bouton « S'équiper »).
// Une langue et une taille par exécution (le HUD est construit dans la langue demandée) ; GPU requis (sans --nographics) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.GearCaptures.Run -captureLang fr -captureW 1600 -captureH 900
//   … -captureSet menu | shop | tout (défaut) ; -captureLang es / en.
// Sortie : docs/captures/menu/v16_*.png et docs/captures/boutique/v16_*.png (suffixe _WxH hors 1600×900).
// Inventaire d'essai en mode sac limité ; la sauvegarde du joueur n'est jamais écrite.
namespace ChMickair.EditorTools
{
    public static class GearCaptures
    {
        const float Dt = 1f / 60f;
        static readonly Vector3 MenuOrigin = new Vector3(600f, -4000f, 0f);
        static readonly Vector3 ShopOrigin = new Vector3(0f, -4000f, 0f);

        public static void Run()
        {
            int w = ArgInt("-captureW", 1600), h = ArgInt("-captureH", 900);
            string lang = Arg("-captureLang") ?? "fr";
            string set = Arg("-captureSet") ?? "tout";
            string tag = w == 1600 && h == 900 ? "" : "_" + w + "x" + h;
            // v20 : racine des sorties par argument (-captureRoot) ; sans lui, docs/captures (v16).
            string root = Arg("-captureRoot") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures"));
            string menuDir = Path.Combine(root, "menu"), shopDir = Path.Combine(root, "boutique");
            Directory.CreateDirectory(menuDir);
            Directory.CreateDirectory(shopDir);

            Loc.LangIndex = lang == "es" ? 2 : lang == "en" ? 1 : 0;
            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_capture.json"));
            // Le sac limité s'affiche (le réglage du joueur, appliqué à l'installation, est remplacé pour ces captures).
            inv.Mode = InventoryMode.Backpack;
            // Partie commencée (la vallée est quittée) : le menu propose « Reprendre ».
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            Debug.Log("[Ch'Mickair] Captures v16 (" + lang + ", " + w + "×" + h + ")");

            if (set == "tout" || set == "menu") MenuShots(boot, inv, menuDir, lang, tag, w, h);
            if (set == "tout" || set == "shop") ShopShots(boot, game, shopDir, lang, tag, w, h);
            if (set == "sweep") ColourSweep(boot, game, Path.Combine(Application.temporaryCachePath, "sweep"));
            game.CloseWindow();
            boot.Hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] Captures v16 terminées.");
        }

        // ------------------------------------------------------------------ menu

        static void MenuShots(ValleyBootstrap boot, Inventory inv, string dir, string lang, string tag, int w, int h)
        {
            var hud = boot.Hud;
            var cam = boot.Cam;
            string s = lang == "fr" ? "" : "_" + lang;
            // Équipement réel de démonstration : veste alpine rouge, sellette légère grise, casque intégral bleu.
            GearLoadout.Equip(inv, "jacket_alpin_rouge", true);
            GearLoadout.Equip(inv, "harness_light_gris", true);
            GearLoadout.Equip(inv, "helmet_pro_bleu", true);
            boot.ApplyEquipment(inv);

            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Gear);
            var menu = Menu(hud);
            // Veste : la liste ne montre que les coloris possédés ; la veste alpine rouge est sélectionnée (aperçu), pas portée.
            SetCategory(menu, "Jacket");
            SelectGear(menu, "jacket_pro_vert");
            Frames(boot, 0.6f);
            Shot(cam, dir, "v16_menu_equipement_coloris_possedes" + s + tag, w, h);

            // Sellette : la légère est portée ; l'airbag sélectionnée se montre dans l'aperçu avec le bouton « S'équiper ».
            SetCategory(menu, "Harness");
            SelectGear(menu, "harness_airbag_orange");
            Frames(boot, 0.6f);
            Shot(cam, dir, "v16_menu_equipement_s_equiper" + s + tag, w, h);
            hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ boutique

        static void ShopShots(ValleyBootstrap boot, HikeFlyGame game, string dir, string lang, string tag, int w, int h)
        {
            var cam = boot.Cam;
            string s = lang == "fr" ? "" : "_" + lang;
            var shop = game.ShopWindow;
            game.OpenShop();
            Frames(boot, 0.6f);

            // Voiles, niveau 1 : les gammes ; niveau 2 : les modèles de la gamme Piej.
            shop.ShowGammes();
            Frames(boot, 0.5f);
            Shot(cam, dir, "v16_boutique_gammes" + s + tag, w, h);
            shop.OpenGamme("Piej");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v16_boutique_modeles_piej" + s + tag, w, h);

            // Deux sellettes différentes : légère hike & fly, airbag (de face, puis de dos : la bosse dorsale).
            shop.Select("harness_light_gris");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v16_boutique_essai_sellette_legere" + s + tag, w, h);
            shop.Select("harness_airbag_orange");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v16_boutique_essai_sellette_airbag" + s + tag, w, h);
            GearPreviewStage("boutique", ShopOrigin, 512, 512, cam).SetView(180f, 8f, 1f);
            Frames(boot, 0.4f);
            Shot(cam, dir, "v16_boutique_essai_sellette_airbag_dos" + s + tag, w, h);
            GearPreviewStage("boutique", ShopOrigin, 512, 512, cam).SetView(0f, 8f, 1f);

            // Deux vestes différentes : alpine (longue, poches) et pro (deux poches de poitrine).
            shop.Select("jacket_alpin_rouge");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v16_boutique_veste_alpine" + s + tag, w, h);
            shop.Select("jacket_pro_vert");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v16_boutique_veste_pro" + s + tag, w, h);

            // Pantalons : randonnée (poches cargo) et technique (ajusté, panneaux de genou).
            shop.Select("pants_rando_vert");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v16_boutique_pantalon_rando" + s + tag, w, h);
            shop.Select("pants_tech_ardoise");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v16_boutique_pantalon_technique" + s + tag, w, h);

            // Essayer : l'aperçu garde la chaussure de randonnée pendant que la liste montre les gants.
            shop.Select("shoes_hike_orange");
            shop.ToggleTry();
            shop.Select("gloves_cuir_marron");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v16_boutique_essai" + s + tag, w, h);
            shop.ToggleTry();
            game.CloseWindow();
            Frames(boot, 0.3f);
        }

        // ------------------------------------------------------------------ balayage des coloris (contrôle)

        /// <summary>Contrôle des coloris : pour chaque pantalon, veste et chaussure, l'image 512 px de l'aperçu seul (sans
        /// interface) est enregistrée dans un dossier temporaire, pour mesurer la couleur rendue sur le pilote.</summary>
        static void ColourSweep(ValleyBootstrap boot, HikeFlyGame game, string dir)
        {
            Directory.CreateDirectory(dir);
            var shop = game.ShopWindow;
            game.OpenShop();
            Frames(boot, 0.5f);
            var ids = new[]
            {
                "pants_std_kaki", "pants_std_vert", "pants_std_ardoise",
                "pants_rando_kaki", "pants_rando_vert", "pants_rando_ardoise",
                "pants_tech_kaki", "pants_tech_vert", "pants_tech_ardoise",
                "jacket_pro_bleu", "jacket_pro_rouge", "jacket_pro_vert", "jacket_pro_jaune", "jacket_pro_noir",
                "shoes_hike_brun", "shoes_hike_noir", "shoes_hike_orange",
            };
            foreach (var id in ids)
            {
                shop.Select(id);
                Frames(boot, 0.3f);
                SavePreview(GearPreviewStage("boutique", ShopOrigin, 512, 512, boot.Cam), Path.Combine(dir, id + ".png"));
            }
            game.CloseWindow();
        }

        static void SavePreview(GearPreview stage, string path)
        {
            var rt = stage.Texture;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        // ------------------------------------------------------------------ outils


        /// <summary>Inventaire d'essai : voiles de la gamme, plusieurs coloris par vêtement, sans dupliquer le départ.</summary>
        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 400, Mode = InventoryMode.Backpack };
            foreach (var a in new[]
            {
                "wing_niko_ecole_m_origine", "wing_piej_cross_m_origine", "wing_nanard_mini_m_origine",
                "jacket_alpin_rouge", "jacket_alpin_vert", "jacket_pro_vert",
                "helmet_pro_bleu", "gloves_cuir_marron", "gloves_thermo_orange",
                "harness_light_gris", "harness_airbag_orange", "pants_rando_vert", "shoes_hike_orange",
            })
                inv.Articles.Add(a);
            foreach (var a in new[] { "harness_light_gris", "pants_rando_vert", "shoes_hike_orange" }) inv.Equip(a);
            return inv;
        }

        static GearPreview GearPreviewStage(string name, Vector3 origin, int w, int h, Camera cam) => GearPreview.Get(name, origin, w, h, cam);

        static MainMenu Menu(PlayHud hud) => typeof(PlayHud).GetField("_menu", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(hud) as MainMenu;

        /// <summary>Catégorie de l'onglet Équipement (Wing, Harness, Jacket, Helmet, Gloves, Walk, Accessory).</summary>
        static void SetCategory(MainMenu menu, string name)
        {
            var t = typeof(MainMenu);
            var catType = t.GetNestedType("GearCat", BindingFlags.NonPublic);
            var m = t.GetMethod("SetGearCat", BindingFlags.NonPublic | BindingFlags.Instance);
            m.Invoke(menu, new[] { Enum.Parse(catType, name) });
        }

        /// <summary>Sélectionne un article dans l'onglet Équipement (aperçu seul, comme un clic sur la ligne).</summary>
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
                // L'aperçu se rend pendant la boucle de jeu (LateUpdate) : hors jeu, on le fait avancer ici.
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
