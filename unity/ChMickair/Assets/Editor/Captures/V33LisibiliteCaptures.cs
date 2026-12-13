using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Competition;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures du lot V33-LISIBILITE (états et couleurs, lecture des menus) : chaque menu et onglet, avec graphismes, sur une
// SAUVEGARDE DE TEST créée ici (jamais celle du joueur : PlayerInventory.UseForTests + progression dans le cache temporaire)
// qui mélange éléments faits, à faire, en cours, échoués et verrouillés :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33LisibiliteCaptures.Run -captureTag avant|apres [-captureLang fr|en|es]
// Sorties : unity/ChMickair/Captures/v33_lisibilite/<étiquette>_<écran>__<largeur>x<hauteur>.png. Les versions simulées
// daltoniennes sont faites ensuite par tools/cvd_simulate.py (post-traitement des PNG).
// Tout passe par la réflexion pour les membres privés : le même script tourne avant et après le lot.
namespace ChMickair.EditorTools
{
    public static class V33LisibiliteCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        static string _dir, _tag, _size, _lang;
        static int _w, _h;

        public static void Run()
        {
            _tag = Arg("-captureTag") ?? "apres";
            _lang = Arg("-captureLang") ?? "fr";
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_lisibilite"));
            Directory.CreateDirectory(_dir);
            var only = Arg("-captureOnly");
            foreach (var set in (Arg("-captureSets") ?? "1280x720,1920x1080").Split(','))
            {
                var parts = set.Split('x');
                _w = int.Parse(parts[0]);
                _h = int.Parse(parts[1]);
                _size = _w + "x" + _h;
                GameSettings.SetLanguage(_lang == "en" ? 1 : _lang == "es" ? 2 : 0);
                if (only == null || only.Contains("titre")) Safe(TitleScenario);
                if (only == null || only.Contains("menu")) Safe(MenuScenario);
                if (only == null || only.Contains("ecrans")) Safe(ScreensScenario);
                if (only == null || only.Contains("sac")) Safe(BagScenario);
            }
            Debug.Log("[Ch'Mickair] captures lisibilité (" + _tag + ", " + _lang + ") terminées → " + _dir);
        }

        static void Safe(Action a)
        {
            try { a(); }
            catch (Exception e) { Debug.LogError("[Ch'Mickair] lisibilité : " + e); }
        }

        // ------------------------------------------------------------------ sauvegarde de test

        /// <summary>Inventaire d'essai : pièces, accessoires, objets, voiles et sellettes possédées, Rufus et sellette de course.</summary>
        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 37 };
            foreach (var a in new[] { "acc_gps", "acc_vario", "acc_anemo", "acc_radio" }) inv.Articles.Add(a);
            inv.Add("water");
            inv.Add("water");
            foreach (var id in ItemCatalog.All.Where(d => d.Kind == ItemKind.Utility).Select(d => d.Id).Take(5)) inv.Add(id);
            // Voile Rufus (personnage spécial) et sellette de course possédées ; la sellette de course est portée.
            inv.Articles.Add(SpecialPilot.WingArticle);
            var race = ShopCatalog.ArticleId("harness_race", ClothingRange.Find("harness_race").Colours[0].Key);
            inv.Articles.Add(race);
            var cocoon = ShopCatalog.ArticleId("harness_cocoon", ClothingRange.Find("harness_cocoon").Colours[0].Key);
            inv.Articles.Add(cocoon);
            GearLoadout.Equip(inv, race, true);
            GearLoadout.Equip(inv, SpecialPilot.WingArticle, true);
            Seed(inv);
            return inv;
        }

        /// <summary>Progression mêlée : leçons réussies, à faire, verrouillées ; missions réussies, échouées (essais sans
        /// réussite), verrouillées ; défis sommet et photo en partie faits ; stages ; compétitions ; quêtes des personnages.</summary>
        static void Seed(Inventory inv)
        {
            var p = new MissionProgress(inv.Flags);
            var lessons = LessonCatalog.All();
            for (int i = 0; i < Math.Min(5, lessons.Count); i++) p.PassLesson(lessons[i].Id);
            p.GrantLicence("decollage", "2026-11-17");
            var missions = MissionCatalog.All();
            int done = 0, failed = 0;
            foreach (var m in missions)
            {
                if (!p.MissionUnlocked(m)) continue;
                if (done < 2) { p.Record(m, true, m.LowerIsBetter ? 120 : 300, out _); done++; }
                else if (failed < 2) { p.Record(m, false, 0, out _); p.Record(m, false, 0, out _); failed++; }
            }
            var ch = new ChallengeProgress(inv.Flags);
            var summits = SummitChallenges.All();
            for (int i = 0; i < summits.Count; i += 2) ch.RecordSummit(summits[i].Id);
            var photos = PhotoChallenges.All();
            if (photos.Count > 0) ch.RecordPhoto(photos[0].Id);
            var sp = new StageProgress(inv.Flags);
            var levels = StageCatalog.All();
            if (levels.Count > 0) sp.Pass(levels[0].Id, out _);
            if (levels.Count > 1) sp.Pass(levels[1].Id, out _);
            var cp = new CompetitionProgress(inv.Flags);
            var comps = CompetitionCatalog.All();
            if (comps.Count > 0) { cp.Register(comps[0].Id); cp.Record(comps[0].Id, 2); }
            cp.MarkMet();
            inv.Flags["bell_quest"] = "done";
            inv.Flags["parcel_quest"] = "carry";
            inv.Flags["glove_quest"] = "active";
            inv.Flags["photo_quest"] = "done";
            inv.Flags["basket_quest"] = "done";
            inv.Flags["elias_quest"] = "active";
        }

        // ------------------------------------------------------------------ écran titre

        static void TitleScenario()
        {
            V24DefisCaptures.ClearStaleSubscribers();
            EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
            var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (ts == null || cam == null) return;
            ts.Build();
            ts.Refresh();
            Step(() => ts.Frame(Dt), 1.2f);
            Shot(cam, "titre", () => ts.Frame(Dt));
            ts.ShowDialog(TitleScreen.TitleDialog.Settings);
            Step(() => ts.Frame(Dt), 0.6f);
            Shot(cam, "titre_reglages", () => ts.Frame(Dt));
            ts.ShowDialog(TitleScreen.TitleDialog.None);
        }

        // ------------------------------------------------------------------ menu (tous les onglets et sous-onglets)

        static ValleyBootstrap Open(string tag, out HikeFlyGame game)
        {
            V24DefisCaptures.ClearStaleSubscribers();
            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v33l_" + tag + "_" + _size + ".json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            // Un secret découvert (les autres restent verrouillés).
            foreach (var s in boot.Region.Pois.Where(q => q.Secret).Take(1)) boot.Hud.Discovered.Add(s.Id);
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            return boot;
        }

        static void MenuScenario()
        {
            var boot = Open("menu", out var game);
            UiKit.KeyboardNav = false;
            // Une mission en cours (« en cours ») : la première mission ouverte et non réussie.
            var p = boot.Missions.Progress;
            var current = MissionCatalog.All().FirstOrDefault(m => p.MissionUnlocked(m) && !p.MissionDone(m.Id) && p.Tries(m.Id) == 0);
            if (current != null) boot.Missions.StartMission(current);
            Step(() => boot.Frame(Dt, new PlayInput()), 0.4f);

            foreach (var t in new[] { MainMenu.Tab.Sites, MainMenu.Tab.Gear, MainMenu.Tab.Weather, MainMenu.Tab.Flight, MainMenu.Tab.Settings })
            {
                boot.Hud.OpenMenu(t);
                Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
                Shot(boot.Cam, "menu_" + t.ToString().ToLowerInvariant(), () => boot.Frame(Dt, new PlayInput()));
                if (t == MainMenu.Tab.Sites)
                {
                    ScrollAll(boot, 0.62f);
                    Step(() => boot.Frame(Dt, new PlayInput()), 0.2f);
                    Shot(boot.Cam, "menu_sites_milieu", () => boot.Frame(Dt, new PlayInput()));
                }
                if (t == MainMenu.Tab.Sites || t == MainMenu.Tab.Settings)
                {
                    ScrollAll(boot, 0f);
                    Step(() => boot.Frame(Dt, new PlayInput()), 0.2f);
                    Shot(boot.Cam, "menu_" + t.ToString().ToLowerInvariant() + "_bas", () => boot.Frame(Dt, new PlayInput()));
                }
            }

            boot.Hud.OpenMenu(MainMenu.Tab.Missions);
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            var menu = Field(boot.Hud, "_menu") as MainMenu;
            var missions = menu.Missions;
            string[] names = { "ecole", "missions", "competitions", "stages" };
            for (int s = 0; s < 4; s++)
            {
                Call(missions, "SetSection", Sec(missions, s));
                Step(() => boot.Frame(Dt, new PlayInput()), 0.4f);
                Shot(boot.Cam, "defis_" + names[s], () => boot.Frame(Dt, new PlayInput()));
                // Bas de la liste (défis sommets et photos, faits repliés).
                var scroll = Field(missions, "_scroll") as UnityEngine.UI.ScrollRect;
                if (scroll != null)
                {
                    scroll.verticalNormalizedPosition = 0f;
                    Step(() => boot.Frame(Dt, new PlayInput()), 0.2f);
                    Shot(boot.Cam, "defis_" + names[s] + "_bas", () => boot.Frame(Dt, new PlayInput()));
                }
            }
            // Ouvre les faits repliés de la section Missions (après le lot ; sans effet avant).
            Call(missions, "SetSection", Sec(missions, 1));
            if (missions.GetType().GetMethod("ExpandAllForCaptures", Priv) != null)
            {
                Call(missions, "ExpandAllForCaptures");
                Step(() => boot.Frame(Dt, new PlayInput()), 0.3f);
                Shot(boot.Cam, "defis_missions_deplies", () => boot.Frame(Dt, new PlayInput()));
            }
            boot.Hud.CloseOverlays();
        }

        /// <summary>Met chaque liste défilante visible au bas (ou en haut : 1).</summary>
        static void ScrollAll(ValleyBootstrap boot, float pos)
        {
            foreach (var sr in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.ScrollRect>(FindObjectsSortMode.None))
                if (sr.isActiveAndEnabled) sr.verticalNormalizedPosition = pos;
        }

        // ------------------------------------------------------------------ boutique, carte, bulletin, école

        static void ScreensScenario()
        {
            var boot = Open("ecran", out var game);
            game.OpenShop();
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "boutique_voiles", () => boot.Frame(Dt, new PlayInput()));
            var shop = game.ShopWindow;
            shop.SelectGroup(ShopWindow.Group.Harness);
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "boutique_sellettes", () => boot.Frame(Dt, new PlayInput()));
            shop.SelectGroup(ShopWindow.Group.Accessory);
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "boutique_accessoires", () => boot.Frame(Dt, new PlayInput()));
            game.CloseWindow();

            game.OpenSchool(false);
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "ecole_moniteur", () => boot.Frame(Dt, new PlayInput()));
            game.CloseWindow();

            boot.Hud.ShowMap();
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "carte", () => boot.Frame(Dt, new PlayInput()));
            boot.Hud.CloseOverlays();

            boot.Hud.ShowBulletin();
            Step(() => boot.Frame(Dt, new PlayInput()), 0.6f);
            Shot(boot.Cam, "bulletin", () => boot.Frame(Dt, new PlayInput()));
            boot.Hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ sac (catégories, Rufus, sellette de course)

        static void BagScenario()
        {
            var boot = Open("sac", out var game);
            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Step(() => boot.Frame(Dt, new PlayInput()), 0.8f);
            Shot(boot.Cam, "sac", () => boot.Frame(Dt, new PlayInput()));
            var bag = Field(game, "_bag");
            // Après le lot : catégories et aperçu (méthodes absentes avant : sans effet).
            var race = ShopCatalog.ArticleId("harness_race", ClothingRange.Find("harness_race").Colours[0].Key);
            var cocoon = ShopCatalog.ArticleId("harness_cocoon", ClothingRange.Find("harness_cocoon").Colours[0].Key);
            var shots = new (string cat, string article, string name)[]
            {
                ("Wing", SpecialPilot.WingArticle, "sac_voile_rufus"),
                ("Harness", race, "sac_sellette_course"),
                ("Harness", cocoon, "sac_sellette_cocon_comparee"),
                ("Accessory", "acc_gps", "sac_accessoires"),
                ("Consumable", "water", "sac_consommables"),
                ("Clothing", null, "sac_vetements"),
            };
            foreach (var (cat, article, name) in shots)
            {
                if (bag.GetType().GetMethod("SelectCategoryNamed", Priv) != null) Call(bag, "SelectCategoryNamed", cat);
                if (article != null)
                {
                    if (article.StartsWith("water")) Call(bag, "SelectItem", article);
                    else if (bag.GetType().GetMethod("SelectArticle", Priv) != null) Call(bag, "SelectArticle", article);
                }
                Step(() => boot.Frame(Dt, new PlayInput()), 0.8f);
                Shot(boot.Cam, name, () => boot.Frame(Dt, new PlayInput()));
            }
            boot.Frame(Dt, new PlayInput { InventoryPressed = true });
            Step(() => boot.Frame(Dt, new PlayInput()), 0.3f);
        }

        // ------------------------------------------------------------------ utilitaires

        static void Step(Action tick, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) tick();
        }

        static void Shot(Camera cam, string name, Action tick)
        {
            tick();
            Canvas.ForceUpdateCanvases();
            var tex = HudCapture.Frame(cam, _w, _h);
            string lang = _lang == "fr" ? "" : "_" + _lang;
            File.WriteAllBytes(Path.Combine(_dir, _tag + "_" + name + lang + "__" + _size + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static object Field(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Priv);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }

        static void Call(object target, string name, params object[] args)
        {
            if (target == null) return;
            var m = target.GetType().GetMethod(name, Priv);
            if (m == null) { Debug.LogWarning("[Ch'Mickair] lisibilité : méthode absente : " + name); return; }
            m.Invoke(target, args.Length == 0 ? null : args);
        }

        static object Sec(object menu, int index) => Enum.ToObject(menu.GetType().GetNestedType("Section", Priv), index);

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
