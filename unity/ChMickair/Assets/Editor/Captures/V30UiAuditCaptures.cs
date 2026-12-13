using System;
using System.IO;
using System.Reflection;
using System.Linq;
using ChMickair.Game;
using ChMickair.Game.Competition;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Audit UI (phase 1 de la refonte UI/UX, agent UI-1) : une capture de chaque écran et panneau, avant refonte.
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.V30UiAuditCaptures.Run -captureDir <dossier>
// Tailles : -captureSets "1280x720,1920x1080" (défaut). Sans -captureDir : unity/ChMickair/Captures/ui_avant.
// Les écrans non couverts (fin de manche, chargement de sauvegarde) sont signalés dans le journal.
namespace ChMickair.EditorTools
{
    public static class V30UiAuditCaptures
    {
        const float Dt = 1f / 60f;
        static string _dir;
        static int _w, _h;
        static string _tag;

        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/ui_avant"));
            Directory.CreateDirectory(_dir);
            var sets = (Arg("-captureSets") ?? "1280x720,1920x1080").Split(',');
            foreach (var set in sets)
            {
                var parts = set.Split('x');
                _w = int.Parse(parts[0]);
                _h = int.Parse(parts[1]);
                _tag = _w + "x" + _h;
                Debug.Log("[Ch'Mickair] audit UI " + _tag + " → " + _dir);
                GameSettings.SetLanguage(0);
                TitleScenario();
                HudScenario();
                MenuScenario();
                ScreensScenario();
                BagItemScenario();
            }
            Debug.Log("[Ch'Mickair] Captures audit UI terminées → " + _dir);
        }

        static ValleyBootstrap Open(Inventory inv, string poi, string tag, out HikeFlyGame game)
        {
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v30_" + tag + "_" + _tag + ".json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi(poi));
            Frames(boot, 0.6f);
            return boot;
        }

        // ------------------------------------------------------------------ titre

        static void TitleScenario()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
            var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (ts == null || cam == null) { Debug.LogError("[Ch'Mickair] audit : pas d'écran titre."); return; }
            ts.Build();
            ts.Refresh();
            for (int i = 0; i < 72; i++) ts.Frame(Dt);
            Shot(cam, "titre");
        }

        // ------------------------------------------------------------------ HUD à pied et en vol

        static void HudScenario()
        {
            // À pied : GPS de poignet, anémomètre, repère posé, et trois messages (information, toast, conseil).
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_anemo");
            var boot = Open(inv, "deco_alpages", "pied", out var game);
            var wp = boot.Region.Pois.FirstOrDefault(p => p.Type == "summit" && !p.Secret) ?? boot.Region.Pois.First();
            boot.Target.Set(wp.X, wp.Z);
            Frames(boot, 0.8f);
            Shot(boot.Cam, "hud_pied_gps_repere");
            boot.Hud.Message(Loc.Get("TOAST_WELCOME"), 20f);
            boot.Hud.Pickup(Loc.F("TOAST_FOUND", Loc.Get("ITEM_WATER")), PickupKind.Item, 20f);
            boot.Hud.Advice(Loc.Get("TIP_POLES"), 20f);
            Frames(boot, 0.8f);
            Shot(boot.Cam, "hud_pied_messages");
            boot.Hud.ClearMessages();

            // Sac (inventaire) ouvert à pied.
            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Frames(boot, 0.8f);
            Shot(boot.Cam, "sac_ouvert_pied");
            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Frames(boot, 0.3f);

            // Vol complet : vario, GPS, anémomètre, objectif de mission (panneau d'étapes).
            inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_vario");
            inv.Articles.Add("acc_anemo");
            boot = Open(inv, "deco_alpages", "vol", out game);
            var summit = boot.Region.Pois.FirstOrDefault(p => p.Type == "summit" && !p.Secret) ?? boot.Region.Pois.First();
            boot.Target.Set(summit.X, summit.Z);
            boot.Missions.StartMission(MissionCatalog.Find("precision_saint_aile"));
            boot.StartFlightForBench(200f, 0f);
            boot.ApplyEquipment(inv);
            Frames(boot, 1.2f);
            Shot(boot.Cam, "hud_vol_complet");
            boot.Hud.Pickup("+" + Loc.Get("HUD_COINS") + " 5", PickupKind.Coin, 20f);
            boot.Hud.Message(Loc.Get("TOAST_WELCOME"), 20f);
            Frames(boot, 1.2f);
            Shot(boot.Cam, "hud_vol_messages_objectif");
            boot.Hud.CloseOverlays();

            // Carte (fenêtre plein écran) et compétition en cours.
            inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            boot = Open(inv, "deco_alpages", "carte", out game);
            boot.Hud.ShowMap();
            Frames(boot, 0.6f);
            Shot(boot.Cam, "carte");
            boot.Hud.CloseOverlays();

            // Compétition : départ au signal, en vol après le compte à rebours.
            inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_vario");
            boot = Open(inv, "deco_alpages", "competition", out game);
            // Licence et inscription données (le départ les exige) ; le départ se fait au décollage, avant le vol au banc.
            var course = CompetitionCatalog.Find("course_alpages");
            new MissionProgress(PlayerInventory.Shared.Flags).GrantLicence(course.Licence);
            new CompetitionProgress(PlayerInventory.Shared.Flags).Register(course.Id);
            boot.Competitions.Start(course, AiLevel.Expert);
            boot.StartFlightForBench(200f, 0f);
            boot.ApplyEquipment(inv);
            Frames(boot, 9.0f);
            Shot(boot.Cam, "competition_en_vol");
            boot.Competitions.Stop(null);
            boot.Hud.CloseOverlays();

            // Chargement de la compétition (voile du chargement).
            LoadingVeil.Show(MissionText.F("LOAD_EPREUVE", Loc.Get(CompetitionCatalog.Find("course_alpages").NameKey)));
            Frames(boot, 0.4f);
            Shot(boot.Cam, "chargement_epreuve");
            LoadingVeil.Discard();
        }

        // ------------------------------------------------------------------ menu principal (six onglets)

        static void MenuScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_vario");
            var boot = Open(inv, "deco_alpages", "menu", out var game);
            var tabs = new[] { MainMenu.Tab.Sites, MainMenu.Tab.Missions, MainMenu.Tab.Gear, MainMenu.Tab.Weather, MainMenu.Tab.Flight, MainMenu.Tab.Settings };
            foreach (var t in tabs)
            {
                boot.Hud.OpenMenu(t);
                Frames(boot, 0.6f);
                Shot(boot.Cam, "menu_" + t.ToString().ToLowerInvariant());
            }
            boot.Hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ boutique, école, navette, bulletin

        static void ScreensScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            var boot = Open(inv, "deco_alpages", "ecran", out var game);
            game.OpenShop();
            Frames(boot, 0.6f);
            Shot(boot.Cam, "boutique");
            game.CloseWindow();

            game.OpenSchool(false);
            Frames(boot, 0.6f);
            Shot(boot.Cam, "ecole_liste");
            game.CloseWindow();

            game.OpenShuttleAt("saint_aile");
            Frames(boot, 0.6f);
            Shot(boot.Cam, "navette_arret");
            game.CloseWindow();

            boot.Hud.ShowBulletin();
            Frames(boot, 0.6f);
            Shot(boot.Cam, "bulletin_meteo");
            boot.Hud.CloseOverlays();
            Debug.Log("[Ch'Mickair] audit : non capturés (flux spécifiques) : fin de manche (écran de bilan), chargement de sauvegarde.");
        }

        // Sac : la fiche d'un objet choisi (acc_vario), la colonne de fiche apparaît à côté du sac.
        static void BagItemScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_anemo");
            inv.Articles.Add("acc_vario");
            inv.Add("water");
            var boot = Open(inv, "deco_alpages", "sac", out var game);
            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Frames(boot, 0.6f);
            var bag = typeof(HikeFlyGame).GetField("_bag", Priv).GetValue(game);
            typeof(HikeFlyBag).GetMethod("SelectItem", Priv).Invoke(bag, new object[] { "water" });
            Frames(boot, 0.6f);
            Shot(boot.Cam, "sac_fiche_objet");
            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Frames(boot, 0.3f);
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, i == 0 ? input : new PlayInput());
        }

        static void Shot(Camera cam, string name)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, "ui_" + name + "__" + _tag + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
