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

// v24 (révision des menus et de leurs fonctionnalités, périmètre « Défis, PNJ, navette, téléphérique, carte, GPS ») :
// une passe = une langue, une résolution, des tailles de texte. Lance les bancs existants (missions, école, compétitions,
// au sol) puis ses propres captures (dialogues de tous les PNJ, moniteur Julien, navette, invites de la navette et du
// téléphérique, carte et « Aller à… », check-list, GPS, brevets, volet « Comment gagner des pièces », niveau des IA).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V24DefisCaptures.Run -captureDir <racine> -captureLang fr|en|es
//     -captureW 1600 -captureH 900 -captureScales 0,2
// Sortie : <racine>/<langue>_<100|125|150>_<L>x<H>/*.png (les bancs écrivent d'abord dans la racine, rangés ensuite).
// Sans --nographics (le rendu doit tourner). Les réglages (langue, taille du texte) sont rétablis à la fin.
namespace ChMickair.EditorTools
{
    public static class V24DefisCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
        public static int _w, _h;

        public static void Run()
        {
            _w = ArgInt("-captureW", 1600);
            _h = ArgInt("-captureH", 900);
            string root = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../scratch/v24defis"));
            Directory.CreateDirectory(root);
            string langArg = Arg("-captureLang") ?? "fr";
            int lang = langArg == "es" ? 2 : langArg == "en" ? 1 : 0;
            string scalesArg = Arg("-captureScales") ?? "0,2";
            int oldLang = Loc.LangIndex;
            int oldScale = GameSettings.TextScaleIndex;
            GameSettings.SetLanguage(lang);
            foreach (var s in scalesArg.Split(','))
            {
                int scale = int.Parse(s);
                GameSettings.SetTextScaleIndex(scale);
                string tag = langArg + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + _w + "x" + _h;
                string sub = Path.Combine(root, tag);
                Directory.CreateDirectory(sub);
                Debug.Log("[Ch'Mickair] v24 : passe " + tag + " → " + sub);
                Pass(sub);
                // Les bancs existants écrivent dans -captureDir (la racine) : leurs images sont rangées dans la passe.
                foreach (var f in Directory.GetFiles(root, "*.png"))
                    File.Move(f, Path.Combine(sub, Path.GetFileName(f)));
            }
            PlayerPrefs.SetInt("cm.lang", oldLang);
            PlayerPrefs.SetInt("cm.textscale", oldScale);
            PlayerPrefs.Save();
            Debug.Log("[Ch'Mickair] v24 terminé : " + langArg + " " + _w + "×" + _h + " → " + root);
        }

        static void Pass(string sub)
        {
            ClearStaleSubscribers();
            // Bancs existants (même langue, taille et résolution : leur -captureDir est la racine).
            MissionCaptures.Run();
            SchoolCaptures.Run();
            CompetitionCaptures.Run();

            OwnShots(sub);

            // En dernier : le menu « Au sol » ouvre une scène vide.
            GroundCaptures.RescueMenu(sub);
        }

        /// <summary>Une passe précédente laisse ses fenêtres abonnées aux événements de langue et de réglages (objets
        /// détruits à l'ouverture de la scène suivante) : on les retire avant chaque passe (captures seulement).</summary>
        public static void ClearStaleSubscribers()
        {
            var fields = new[] {
                typeof(Loc).GetField("LanguageChanged", BindingFlags.Static | BindingFlags.NonPublic),
                typeof(GameSettings).GetField("Changed", BindingFlags.Static | BindingFlags.NonPublic),
                typeof(PlayerInventory).GetField("Saved", BindingFlags.Static | BindingFlags.NonPublic),
                typeof(PlayerInventory).GetField("SaveFailed", BindingFlags.Static | BindingFlags.NonPublic),
            };
            foreach (var f in fields)
                if (f != null) f.SetValue(null, null);
                else Debug.LogWarning("[Ch'Mickair] v24 : événement introuvable (nettoyage ignoré)");
        }

        public static void OwnShots(string dir)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }

            // Progression d'essai : leçons passées, brevets, deux vols, une compétition inscrite et rencontrée.
            var inv = new Inventory { Coins = 80 };
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            foreach (var id in new[] { "prevol", "gonflage", "decollage", "virages", "sellette", "oreilles", "thermique", "premier_vol", "approche" })
                progress.PassLesson(id);
            progress.GrantLicence("decollage", "2026-11-17");
            progress.GrantLicence("cross", "2026-11-17");
            progress.AddFlight();
            progress.AddFlight();
            var cprog = new CompetitionProgress(inv.Flags);
            cprog.Register("precision_soaring");
            cprog.NextAttempt("precision_soaring");
            cprog.MarkMet();
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            UiKit.KeyboardNav = true;

            // 1. Onglet Défis : écoles, missions, compétitions, volet des pièces, brevets, niveau des IA.
            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.6f);
            var menu = Field<MainMenu>(hud, "_menu");
            var missions = menu.Missions;
            Call(missions, "SetSection", Sec(missions, 0));
            Call(missions, "Select", LessonCatalog.All()[3]);
            Frames(boot, 0.4f);
            Shot(cam, dir, "defis_ecole");
            Call(missions, "Select", LessonCatalog.All()[9]);   // brevet verrouillé, avec sa progression
            Frames(boot, 0.4f);
            Shot(cam, dir, "defis_ecole_verrouillee");

            Call(missions, "SetSection", Sec(missions, 1));
            Call(missions, "Select", MissionCatalog.Find("precision_saint_aile"));
            Frames(boot, 0.4f);
            Shot(cam, dir, "defis_missions_fiche");
            Call(missions, "Select", MissionCatalog.Find("dist_alpages_3"));
            Frames(boot, 0.4f);
            Shot(cam, dir, "defis_missions_objectif");

            Call(missions, "ToggleTips");
            Frames(boot, 0.3f);
            Shot(cam, dir, "defis_pieces");
            Call(missions, "CloseTips");

            Call(missions, "ToggleDiplomas");
            Frames(boot, 0.3f);
            Shot(cam, dir, "defis_brevets");
            Call(missions, "BackFromDiplomas");
            Frames(boot, 0.2f);

            Call(missions, "SetSection", Sec(missions, 2));
            Call(missions, "Select", CompetitionCatalog.Find("precision_soaring"));
            Frames(boot, 0.4f);
            Shot(cam, dir, "defis_competition");
            missions.GetType().GetField("_level", Priv)?.SetValue(missions, AiLevel.Expert);
            Call(missions, "Select", CompetitionCatalog.Find("precision_soaring"));
            Frames(boot, 0.4f);
            Shot(cam, dir, "defis_competition_expert");
            missions.GetType().GetField("_level", Priv)?.SetValue(missions, AiLevel.Beginner);
            Call(missions, "Select", CompetitionCatalog.Find("precision_soaring"));
            Frames(boot, 0.4f);
            Shot(cam, dir, "defis_competition_debutant");
            Call(missions, "Select", CompetitionCatalog.Find("precision_serie"));   // non inscrite : renouvellement
            Frames(boot, 0.4f);
            Shot(cam, dir, "defis_competition_renouvellement");
            hud.CloseOverlays();
            Frames(boot, 0.2f);

            // 2. Fenêtres de Hike & Fly : dialogues de tous les PNJ, moniteur Julien, navette.
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "v24defis_progress.json"));
            var windowType = typeof(HikeFlyGame).GetNestedType("Window", Priv);
            var openWindow = typeof(HikeFlyGame).GetMethod("OpenWindow", Priv);
            foreach (var npc in new[] { "lucie", "marcel", "anna", "vendeur", "organisateur" })
            {
                game.DialogWindow.Open(npc);
                openWindow.Invoke(game, new[] { Enum.Parse(windowType, "Dialog") });
                Frames(boot, 0.4f);
                Shot(cam, dir, "pnj_" + npc);
                if (npc == "organisateur")
                {
                    game.DialogWindow.Perform("comp_list");   // liste des compétitions (texte construit côté jeu)
                    Frames(boot, 0.3f);
                    Shot(cam, dir, "pnj_organisateur_liste");
                }
                game.CloseWindow();
                Frames(boot, 0.2f);
            }
            game.OpenSchool(false);
            Frames(boot, 0.4f);
            Shot(cam, dir, "pnj_julien_moniteur");
            game.CloseWindow();
            Frames(boot, 0.2f);

            game.OpenShuttleAt("saint_aile");
            Frames(boot, 0.4f);
            Shot(cam, dir, "navette_saint_aile");
            game.CloseWindow();
            game.OpenShuttleAt("port_thermique");
            Frames(boot, 0.4f);
            Shot(cam, dir, "navette_port_thermique");
            game.CloseWindow();
            Frames(boot, 0.2f);

            // 3. Invites à pied : près de la gare du téléphérique, puis à l'arrêt de la navette.
            var stations = CableCar.StationSites(boot.Region);
            boot.Walker.Teleport(stations.Bottom);
            Frames(boot, 0.6f);
            Shot(cam, dir, "invite_telepherique");
            boot.TeleportTo(boot.Region.Poi("saint_aile"));
            Frames(boot, 0.6f);
            Shot(cam, dir, "invite_navette");

            // 4. Carte (M) : fiche d'un lieu ; « Aller à… ».
            game.CloseWindow();
            hud.OpenMenu(MainMenu.Tab.Sites);
            Frames(boot, 0.5f);
            Shot(cam, dir, "menu_aller");
            hud.CloseOverlays();
            hud.ShowMap();
            Frames(boot, 0.6f);
            var map = Field<MapScreen>(hud, "_map");
            if (map != null) map.Select("deco_alpages");
            Frames(boot, 0.4f);
            Shot(cam, dir, "carte_fiche_lieu");
            if (map != null) map.Select("saint_aile");
            Frames(boot, 0.4f);
            Shot(cam, dir, "carte_fiche_saint_aile");
            hud.CloseOverlays();
            Frames(boot, 0.2f);

            // 5. GPS : repère posé (plein écran, puis réduit).
            boot.TeleportTo(boot.Region.Poi("saint_aile"));
            Frames(boot, 0.3f);
            var target = boot.Region.Poi("deco_alpages");
            boot.Target.Set(target.X, target.Z);
            Frames(boot, 0.5f);
            Shot(cam, dir, "gps_repere_plein");
            hud.CycleGps();
            Frames(boot, 0.3f);
            Shot(cam, dir, "gps_repere_reduit");

            // 6. Check-list à pied (gonflage) et en vol (virages).
            var mc = boot.Missions;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.3f);
            mc.StartLesson(LessonCatalog.All()[0]);
            Frames(boot, 0.6f);
            Shot(cam, dir, "lecon_pied_consigne");
            mc.Stop(null);
            Frames(boot, 0.2f);
            // Consigne d'une leçon en vol (virages) : démarrée à pied (la téléportation est refusée en vol), puis le vol.
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.3f);
            mc.StartLesson(LessonCatalog.All()[2]);
            boot.StartFlightForBench(60f, 0f);
            Frames(boot, 1.5f);
            Shot(cam, dir, "lecon_vol_consigne");
            mc.Stop(null);
            Frames(boot, 0.2f);

            hud.CloseOverlays();
            UiKit.KeyboardNav = false;
            PlayerInventory.UseForTests(new Inventory());
        }

        /// <summary>Avance le jeu en tenant les freins aux deux mains sous 3 m (arrondi), jusqu'à la fin de la tâche.</summary>
        static void FlyUntilDone(ValleyBootstrap boot, MissionController mc, float maxS)
        {
            for (float t = 0f; t < maxS && mc.Active && !mc.Finished; t += Dt)
            {
                var input = new PlayInput();
                input.Flight.BrakesBothKey = boot.Parapente.HeightAboveGround() < 3f;
                boot.Frame(Dt, input);
            }
        }

        static void Call(object target, string name, params object[] args)
        {
            if (target == null) return;
            var m = target.GetType().GetMethod(name, Priv);
            if (m == null) { Debug.LogError("[Ch'Mickair] v24 : méthode absente : " + name); return; }
            m.Invoke(target, args.Length == 0 ? null : args);
        }

        static object Sec(object menu, int index)
        {
            var secType = menu.GetType().GetNestedType("Section", Priv);
            return Enum.ToObject(secType, index);
        }

        static T Field<T>(object o, string name) where T : class
            => o?.GetType().GetField(name, Priv)?.GetValue(o) as T;

        public static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        public static void Shot(Camera cam, string dir, string name)
        {
            UiKit.FocusFrame.SyncAll();
            Audit(dir, name);
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>Textes visibles qui débordent leur cadre (hauteur, ou largeur sans retour à la ligne) ou sont tronqués.
        /// Journal : <dossier>/audit.txt (une ligne par texte fautif).</summary>
        static void Audit(string dir, string screen)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
            {
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                t.ForceMeshUpdate();
                var r = t.rectTransform.rect;
                float dh = t.preferredHeight - r.height;
                float dw = t.enableWordWrapping ? 0f : t.preferredWidth - r.width;
                bool trunc = t.isTextTruncated;
                if (dh > 2f || dw > 2f || trunc)
                    File.AppendAllText(Path.Combine(dir, "audit.txt"), screen + " | " + t.gameObject.name + " | " + t.text.Replace("\n", " ")
                        + " | dh=" + dh.ToString("0.0") + " dw=" + dw.ToString("0.0") + (trunc ? " TRONQUE" : "") + "\n");
            }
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
