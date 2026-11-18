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

// Captures de la v19 (tests utilisateurs v18, recommandations 13 à 16) : aperçu de voile de dessus, fiches avec effets
// exacts, casque et gants sans promesse, secours (boutique, aperçu, vol ouvert, posé, remballage), compteur de collection,
// « ≈ N vols », check-list pré-vol. GPU requis (sans --nographics). La sauvegarde du joueur n'est jamais écrite.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V19Captures.Run -captureSet shop|menu|vol|lecon|tout
// Sortie : docs/captures/boutique/v19_*.png, docs/captures/jeu/v19_*.png (ou -captureDir).
namespace ChMickair.EditorTools
{
    public static class V19Captures
    {
        const float Dt = 1f / 60f;
        static readonly Vector3 ShopOrigin = new Vector3(0f, -4000f, 0f);
        static readonly Vector3 MenuOrigin = new Vector3(600f, -4000f, 0f);

        public static void Run()
        {
            // v20 : taille de sortie et langue par arguments (1600×900 par défaut ; -captureW/-captureH, -captureLang fr|en|es).
            int w = ArgInt("-captureW", 1600), h = ArgInt("-captureH", 900);
            string set = Arg("-captureSet") ?? "tout";
            string lang = Arg("-captureLang");
            if (lang != null) GameSettings.SetLanguage(lang == "es" ? 2 : lang == "en" ? 1 : 0);
            string shopDir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/boutique"));
            string gameDir = Arg("-captureDirJeu") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(shopDir);
            Directory.CreateDirectory(gameDir);

            if (lang == null) Loc.LangIndex = 0;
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
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v19.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            Debug.Log("[Ch'Mickair] Captures v19 (" + set + ")");

            if (set == "tout" || set == "shop") ShopShots(boot, game, shopDir, w, h);
            if (set == "tout" || set == "menu") MenuShots(boot, inv, shopDir, w, h);
            // La leçon avant le vol : le menu « Au sol » du secours ne doit pas être ouvert pendant la check-list.
            if (set == "tout" || set == "lecon") LessonShots(boot, gameDir, w, h);
            if (set == "tout" || set == "vol") FlightShots(boot, inv, gameDir, w, h);
            Debug.Log("[Ch'Mickair] Captures v19 terminées.");
        }

        // ------------------------------------------------------------------ boutique

        static void ShopShots(ValleyBootstrap boot, HikeFlyGame game, string dir, int w, int h)
        {
            var cam = boot.Cam;
            var shop = game.ShopWindow;
            game.OpenShop();
            Frames(boot, 0.6f);

            // Voiles : aperçu de dessus (3/4) ; la gamme Piej et son motif de coloris sur les pastilles.
            shop.OpenGamme("Piej");
            shop.Select("wing_piej_cross_m_neon");
            Frames(boot, 0.7f);
            Shot(cam, dir, "v19_boutique_voile_dessus", w, h);

            // Pastilles : coloris d'origine du modèle (motif propre) et coloris communs.
            shop.Select("wing_piej_ruta_m_origine");
            Frames(boot, 0.6f);
            Shot(cam, dir, "v19_boutique_pastilles_motif", w, h);

            // Effets exacts : lunettes, radio, GPS (accessoires).
            shop.SelectGroup(ShopWindow.Group.Accessory);
            shop.Select("acc_glasses");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_boutique_effet_lunettes", w, h);
            shop.Select("acc_radio");
            Frames(boot, 0.4f);
            Shot(cam, dir, "v19_boutique_effet_radio", w, h);
            shop.Select("acc_gps");
            Frames(boot, 0.4f);
            Shot(cam, dir, "v19_boutique_effet_gps", w, h);

            // Casque intégral et gants : sans promesse de vol.
            shop.SelectGroup(ShopWindow.Group.Clothes);
            shop.Select("helmet_pro_bleu");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_boutique_casque_sans_effet", w, h);
            shop.Select("gloves_cuir_marron");
            Frames(boot, 0.4f);
            Shot(cam, dir, "v19_boutique_gants_sans_effet", w, h);

            // Sellettes et secours : le secours (1,6 kg, 90 pièces) et son ≈ N vols.
            shop.SelectGroup(ShopWindow.Group.Harness);
            shop.Select("rescue_std_jaune");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_boutique_secours", w, h);

            // Compteur de collection : en tête de la liste (voiles, puis gammes).
            shop.SelectGroup(ShopWindow.Group.Wing);
            shop.ShowGammes();
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_boutique_collection", w, h);

            // Revente : la règle affichée avant de vendre (accessoire possédé).
            shop.SelectGroup(ShopWindow.Group.Accessory);
            shop.Select("acc_vario");
            Frames(boot, 0.5f);
            Shot(cam, dir, "v19_boutique_revente_regle", w, h);
            game.CloseWindow();
            boot.Hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ menu Équipement

        static void MenuShots(ValleyBootstrap boot, Inventory inv, string dir, int w, int h)
        {
            var hud = boot.Hud;
            var cam = boot.Cam;
            GearLoadout.Equip(inv, "rescue_std_rouge", true);
            GearLoadout.Equip(inv, "wing_piej_cross_m_neon", true);
            boot.ApplyEquipment(inv);
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Gear);
            var menu = Menu(hud);
            SetCategory(menu, "Wing");
            SelectGear(menu, "wing_piej_cross_m_neon");
            Frames(boot, 0.7f);
            Shot(cam, dir, "v19_menu_equipement_voile_dessus", w, h);
            SetCategory(menu, "Harness");
            SelectGear(menu, "rescue_std_rouge");
            Frames(boot, 0.6f);
            Shot(cam, dir, "v19_menu_equipement_secours", w, h);
            hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ vol : secours ouvert, posé, remballage

        static void FlightShots(ValleyBootstrap boot, Inventory inv, string dir, int w, int h)
        {
            var cam = boot.Cam;
            var hud = boot.Hud;
            GameSettings.SetHudMode(GameSettings.HudFull);
            // Vue poursuite : la coupole de secours est au-dessus du pilote, hors du champ de la vue première personne.
            GameSettings.SetViewMode(true, (int)ValleyBootstrap.ViewMode.Chase);
            GearLoadout.Equip(inv, "rescue_std_rouge", true);
            boot.ApplyEquipment(inv);
            boot.StartFlightForBench(150f, 0f);
            Frames(boot, 1.0f);
            Shot(cam, dir, "v19_vol_avant_secours", w, h);

            // R maintenu 1 s : le secours s'ouvre ; la coupole remplace la voile principale.
            var hold = new PlayInput { TravelHeld = true };
            for (int i = 0; i < (int)(1.2f / Dt); i++) boot.Frame(Dt, hold);
            Frames(boot, 2.0f);
            Shot(cam, dir, "v19_vol_secours_ouvert", w, h);

            // Descente jusqu'au posé : la voile principale reste étalée au sol, le menu « Au sol » propose le remballage.
            var pg = boot.Parapente;
            for (int i = 0; i < 120 * 60 && pg.CurrentState == Paraglider.State.Rescue; i++) boot.Frame(Dt, new PlayInput());
            Frames(boot, 1.0f);
            Shot(cam, dir, "v19_sol_secours_pose", w, h);
            hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ leçon 1 : check-list pré-vol

        static void LessonShots(ValleyBootstrap boot, string dir, int w, int h)
        {
            var cam = boot.Cam;
            var def = ChMickair.Sim.LessonCatalog.All().Find(d => d.Id == "prevol");
            boot.Missions.StartLesson(def);
            Frames(boot, 0.5f);
            // La voile est rangée dans le sac : E à pied l'étale (comme le joueur), puis la première case se coche.
            boot.Frame(Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 10.0f);
            Debug.Log("[Ch'Mickair] check-list : étape " + ((ChMickair.Sim.LessonTask)boot.Missions.Task).Index + " / " + ((ChMickair.Sim.LessonTask)boot.Missions.Task).Count);
            Shot(cam, dir, "v19_lecon_checklist_pre_vol", w, h);
            // Une case cochée à la main (Entrée) : la suivante devient « > ».
            boot.Frame(Dt, new PlayInput { SkipPressed = true });
            Frames(boot, 0.4f);
            Debug.Log("[Ch'Mickair] check-list après Entrée : étape " + ((ChMickair.Sim.LessonTask)boot.Missions.Task).Index);
            Shot(cam, dir, "v19_lecon_checklist_case_cochee", w, h);
        }

        // ------------------------------------------------------------------ outils

        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 400, Mode = InventoryMode.Backpack };
            foreach (var a in new[]
            {
                "wing_niko_ecole_m_origine", "wing_piej_cross_m_origine", "wing_piej_cross_m_neon", "wing_piej_ruta_m_origine",
                "jacket_alpin_rouge", "jacket_alpin_vert", "helmet_pro_bleu", "gloves_cuir_marron", "gloves_thermo_orange",
                "harness_light_gris", "rescue_std_rouge", "acc_glasses", "acc_radio", "acc_gps", "acc_vario",
            })
                inv.Articles.Add(a);
            return inv;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++)
            {
                boot.Frame(Dt, new PlayInput());
                GearPreview.Get("menu", MenuOrigin, 512, 463, boot.Cam).Tick(Dt);
            }
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static MainMenu Menu(PlayHud hud) => typeof(PlayHud).GetField("_menu", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(hud) as MainMenu;

        static void SetCategory(MainMenu menu, string name)
        {
            var t = typeof(MainMenu);
            var catType = t.GetNestedType("GearCat", BindingFlags.NonPublic);
            t.GetMethod("SetGearCat", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(menu, new[] { Enum.Parse(catType, name) });
        }

        static void SelectGear(MainMenu menu, string article)
        {
            typeof(MainMenu).GetMethod("SelectGear", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(menu, new object[] { article });
        }

        static int ArgInt(string name, int fallback)
        {
            string v = Arg(name);
            return v != null && int.TryParse(v, out int n) ? n : fallback;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
