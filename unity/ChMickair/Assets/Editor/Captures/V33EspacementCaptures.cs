using System;
using System.IO;
using System.Linq;
using System.Text;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures du lot V33-ESPACEMENT : chaque menu et écran, avec et sans trame de grille 8 px (V33GridOverlay), et un
// rapport du vérificateur (V33SpacingAudit) à chaque capture. Avec graphismes (pas --nographics) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33EspacementCaptures.Run -captureTag avant
// Sorties : unity/ChMickair/Captures/v33_espacement/<étiquette>_<écran>__<largeur>x<hauteur>.png, et la variante
// « _grille » ; rapport : rapport_<étiquette>.txt dans le même dossier.
namespace ChMickair.EditorTools
{
    public static class V33EspacementCaptures
    {
        const float Dt = 1f / 60f;
        static string _dir, _tag, _size;
        static int _w, _h;
        static StringBuilder _report;

        public static void Run()
        {
            _tag = Arg("-captureTag") ?? "apres";
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../Captures/v33_espacement"));
            Directory.CreateDirectory(_dir);
            _report = new StringBuilder();
            _report.AppendLine("Rapport d'espacement (V33) — étiquette : " + _tag);
            var sets = (Arg("-captureSets") ?? "1280x720,1920x1080").Split(',');
            foreach (var set in sets)
            {
                var parts = set.Split('x');
                _w = int.Parse(parts[0]);
                _h = int.Parse(parts[1]);
                _size = _w + "x" + _h;
                _report.AppendLine();
                _report.AppendLine("== " + _size + " ==");
                GameSettings.SetLanguage(LangIndex());
                TitleScenario();
                HudScenario();
                MenuScenario();
                ScreensScenario();
                BagItemScenario();
            }
            File.WriteAllText(Path.Combine(_dir, "rapport_" + _tag + ".txt"), _report.ToString(), Encoding.UTF8);
            Debug.Log("[Ch'Mickair] captures espacement (" + _tag + ") terminées → " + _dir);
        }

        // ------------------------------------------------------------------ écran titre et ses dialogues

        static void TitleScenario()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
            var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (ts == null || cam == null) { Debug.LogError("[Ch'Mickair] espacement : pas d'écran titre."); return; }
            ts.Build();
            ts.Refresh();
            Step(() => ts.Frame(Dt), 1.2f);
            Shot(cam, "titre", () => ts.Frame(Dt));
            var dialogs = new[]
            {
                (TitleScreen.TitleDialog.Quit, "titre_quitter"),
                (TitleScreen.TitleDialog.Settings, "titre_reglages"),
                (TitleScreen.TitleDialog.Credits, "titre_credits"),
                (TitleScreen.TitleDialog.Restart, "titre_recommencer"),
                (TitleScreen.TitleDialog.Pilot, "titre_pilote"),
            };
            foreach (var (d, name) in dialogs)
            {
                ts.ShowDialog(d);
                Step(() => ts.Frame(Dt), 0.6f);
                Shot(cam, name, () => ts.Frame(Dt));
            }
            ts.ShowDialog(TitleScreen.TitleDialog.None);
        }

        // ------------------------------------------------------------------ HUD à pied, vol, carte, messages

        static ValleyBootstrap Open(Inventory inv, string poi, string tag, out HikeFlyGame game)
        {
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(UnityEngine.Application.temporaryCachePath, "progress_v33e_" + tag + "_" + _size + ".json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi(poi));
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            return boot;
        }

        static void HudScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_anemo");
            var boot = Open(inv, "deco_alpages", "pied", out var game);
            var wp = boot.Region.Pois.FirstOrDefault(p => p.Type == "summit" && !p.Secret) ?? boot.Region.Pois.First();
            boot.Target.Set(wp.X, wp.Z);
            Step(() => boot.Frame(Dt, new PlayInput()), 0.8f);
            Shot(boot.Cam, "hud_pied_gps_repere", () => boot.Frame(Dt, new PlayInput()));
            boot.Hud.Message(Loc.Get("TOAST_WELCOME"), 20f);
            boot.Hud.Pickup(Loc.F("TOAST_FOUND", Loc.Get("ITEM_WATER")), PickupKind.Item, 20f);
            boot.Hud.Advice(Loc.Get("TIP_POLES"), 20f);
            Step(() => boot.Frame(Dt, new PlayInput()), 0.8f);
            Shot(boot.Cam, "hud_pied_messages", () => boot.Frame(Dt, new PlayInput()));
            boot.Hud.ClearMessages();

            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Step(() => boot.Frame(Dt, new PlayInput()), 0.8f);
            Shot(boot.Cam, "sac_ouvert_pied", () => boot.Frame(Dt, new PlayInput()));
            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Step(() => boot.Frame(Dt, new PlayInput()), 0.3f);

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
            Step(() => boot.Frame(Dt, new PlayInput()), 1.2f);
            Shot(boot.Cam, "hud_vol_complet", () => boot.Frame(Dt, new PlayInput()));
            boot.Hud.Pickup("+" + Loc.Get("HUD_COINS") + " 5", PickupKind.Coin, 20f);
            boot.Hud.Message(Loc.Get("TOAST_WELCOME"), 20f);
            Step(() => boot.Frame(Dt, new PlayInput()), 1.2f);
            Shot(boot.Cam, "hud_vol_messages_objectif", () => boot.Frame(Dt, new PlayInput()));
            boot.Hud.CloseOverlays();

            inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            boot = Open(inv, "deco_alpages", "carte", out game);
            boot.Hud.ShowMap();
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "carte", () => boot.Frame(Dt, new PlayInput()));
            boot.Hud.CloseOverlays();

            inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_vario");
            boot = Open(inv, "deco_alpages", "competition", out game);
            var course = CompetitionCatalog.Find("course_alpages");
            new MissionProgress(PlayerInventory.Shared.Flags).GrantLicence(course.Licence);
            new CompetitionProgress(PlayerInventory.Shared.Flags).Register(course.Id);
            boot.Competitions.Start(course, AiLevel.Expert);
            boot.StartFlightForBench(200f, 0f);
            boot.ApplyEquipment(inv);
            Step(() => boot.Frame(Dt, new PlayInput()), 9.0f);
            Shot(boot.Cam, "competition_en_vol", () => boot.Frame(Dt, new PlayInput()));
            boot.Competitions.Stop(null);
            boot.Hud.CloseOverlays();

            LoadingVeil.Show(MissionText.F("LOAD_EPREUVE", Loc.Get(CompetitionCatalog.Find("course_alpages").NameKey)));
            Step(() => boot.Frame(Dt, new PlayInput()), 0.4f);
            Shot(boot.Cam, "chargement_epreuve", () => boot.Frame(Dt, new PlayInput()));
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
                Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
                Shot(boot.Cam, "menu_" + t.ToString().ToLowerInvariant(), () => boot.Frame(Dt, new PlayInput()));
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
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "boutique", () => boot.Frame(Dt, new PlayInput()));
            game.CloseWindow();

            game.OpenSchool(false);
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "ecole_liste", () => boot.Frame(Dt, new PlayInput()));
            game.CloseWindow();

            game.OpenShuttleAt("saint_aile");
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "navette_arret", () => boot.Frame(Dt, new PlayInput()));
            game.CloseWindow();

            boot.Hud.ShowBulletin();
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "bulletin_meteo", () => boot.Frame(Dt, new PlayInput()));
            boot.Hud.CloseOverlays();
        }

        // Sac : la fiche d'un objet choisi, à côté du sac.
        static void BagItemScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_anemo");
            inv.Articles.Add("acc_vario");
            inv.Add("water");
            var boot = Open(inv, "deco_alpages", "sac", out var game);
            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            var bag = typeof(HikeFlyGame).GetField("_bag", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(game);
            typeof(HikeFlyBag).GetMethod("SelectItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(bag, new object[] { "water" });
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "sac_fiche_objet", () => boot.Frame(Dt, new PlayInput()));
            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Step(() => boot.Frame(Dt, new PlayInput()), 0.3f);
        }

        // ------------------------------------------------------------------ utilitaires

        static void Step(Action tick, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) tick();
        }

        /// <summary>Une capture nue et une capture avec la trame de grille (même instant, une image de plus pour la trame).</summary>
        static void Shot(Camera cam, string name, Action tick)
        {
            Audit(name);
            Write(cam, name, "");
            V33GridOverlay.Set(true);
            tick();
            Write(cam, name, "_grille");
            V33GridOverlay.Set(false);
            tick();
        }

        static void Audit(string name)
        {
            var res = V33SpacingAudit.AuditAll();
            _report.AppendLine($"{_tag} {_size} {name} : {res}");
            _report.Append(res.Lines.ToString());
        }

        static void Write(Camera cam, string name, string suffix)
        {
            Canvas.ForceUpdateCanvases();
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, _tag + "_" + name + suffix + "__" + _size + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>Langue des captures : -captureLang fr (défaut), en ou es (index de GameSettings.SetLanguage).</summary>
        static int LangIndex()
        {
            switch (Arg("-captureLang") ?? "fr")
            {
                case "en": return 1;
                case "es": return 2;
                default: return 0;
            }
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
