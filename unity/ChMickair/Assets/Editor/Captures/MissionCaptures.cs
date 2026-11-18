using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Missions;
using ChMickair.Game.World;
using ChMickair.Sim;
using SN = System.Numerics;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures de l'école et des missions (jalon 6) : l'onglet « Missions » (écoles et missions, états verrouillée / à faire /
// réussie), une mission de balises en vol (cylindres, panneau, carte), un posé de précision (disque de la cible), une leçon
// en vol (consigne et étapes), une leçon à pied, et le résultat (leçon réussie, posé de précision). Progression d'essai
// (PlayerInventory.UseForTests : rien n'est écrit dans la sauvegarde du joueur).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.MissionCaptures.Run -captureDir <dossier absolu>
// (avec GPU, sans --nographics). Images 1600×900 par défaut : missions_*.png, en français (et l'onglet en anglais).
namespace ChMickair.EditorTools
{
    public static class MissionCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            int w = ArgInt("-captureW", 1600), h = ArgInt("-captureH", 900);
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/missions"));
            Directory.CreateDirectory(dir);
            // v20 : langue par argument (-captureLang fr|en|es ; français par défaut).
            string capLang = Arg("-captureLang");
            if (capLang != null) GameSettings.SetLanguage(capLang == "es" ? 2 : capLang == "en" ? 1 : 0);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            var inv = new Inventory();
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            progress.PassLesson("gonflage");
            progress.PassLesson("decollage");
            progress.PassLesson("virages");
            progress.GrantLicence("decollage");
            progress.Record(MissionCatalog.Find("dist_alpages_3"), true, 3200, out _);
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            var mc = boot.Missions;
            int lang = Loc.LangIndex;
            int oldView = GameSettings.ViewMode(true);   // vue de poursuite pour les captures en vol (rétablie à la fin)
            GameSettings.SetViewMode(true, 1);
            Debug.Log("[Ch'Mickair] Captures des missions → " + dir + " (" + w + "×" + h + ")");

            // 1. Menu, onglet Missions : l'école (trois leçons réussies, la suivante ouverte, les autres verrouillées).
            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.6f);
            var menu = Field<MainMenu>(hud, "_menu");
            var missions = menu.Missions;
            Select(missions, LessonCatalog.All()[3]);
            Frames(boot, 0.4f);
            Shot(cam, dir, "missions_menu_ecole", w, h);

            // 2. Missions : une mission ouverte (précision à Saint-Aile, licence Décollage), la fiche et « Commencer ».
            Select(missions, MissionCatalog.Find("precision_saint_aile"));
            Frames(boot, 0.4f);
            Shot(cam, dir, "missions_menu_mission", w, h);
            hud.CloseOverlays();

            // 3. Balises en vol (licence Cross) : cylindres, balise suivante en cyan, panneau de mission, puis la carte.
            progress.GrantLicence("cross");
            mc.StartMission(MissionCatalog.Find("gates_cumulus"));
            var gates = MissionCatalog.Find("gates_cumulus");
            var launch = boot.Region.Poi(gates.Launch);
            var first = boot.Region.Poi(gates.GatePois[0]);
            // Cap vers la première balise : les cylindres sont devant le pilote, à 2,8 km.
            float toGate = Mathf.Atan2(first.X - launch.X, -(first.Z - launch.Z)) * Mathf.Rad2Deg;
            boot.StartFlightForBench(260f, toGate);
            ResetRewardTrack(boot);
            Frames(boot, 4f);
            // Vue de l'approche : la caméra est à 900 m de la première balise, côté décollage, et regarde son centre
            // (la balise fait 320 m de haut : depuis le planeur, elle sortirait du cadre).
            LookAt(boot, boot.Region.Poi(gates.GatePois[0]), boot.Region.Poi(gates.Launch), 900f, 150f);
            Shot(cam, dir, "missions_balises_vol", w, h);
            hud.ShowMap();
            Frames(boot, 0.4f);
            Shot(cam, dir, "missions_carte_balises", w, h);
            hud.CloseOverlays();
            mc.Stop(null);

            // 4. Posé de précision : la cible (disque doré de 35 m) et le panneau, à 90 m au-dessus.
            var target = boot.Region.Poi("atterro_saint_aile");
            mc.StartMission(MissionCatalog.Find("precision_saint_aile"));
            boot.Walker.Teleport(new SN.Vector2(target.X, target.Z));   // déplacement du banc : la mission reste en cours
            boot.StartFlightForBench(45f, 0f);
            ResetRewardTrack(boot);
            Frames(boot, 2f);
            // Vue au-dessus de la cible : disque doré de 35 m, à 130 m et 90 m de haut.
            var tgt = boot.Region.Poi("atterro_saint_aile");
            var cp = new Vector3(tgt.X, boot.Region.GroundAt(tgt.X, tgt.Z) + 90f, -tgt.Z - 130f);
            cam.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(new Vector3(tgt.X, boot.Region.GroundAt(tgt.X, tgt.Z), -tgt.Z) - cp));
            Shot(cam, dir, "missions_pose_cible", w, h);
            mc.Stop(null);

            // 5. Leçon en vol : « virages aux freins » (le décollage est fait, la consigne suivante est affichée).
            mc.StartLesson(LessonCatalog.All()[2]);
            boot.StartFlightForBench(60f, 0f);
            ResetRewardTrack(boot);
            Frames(boot, 1.5f);
            Shot(cam, dir, "missions_lecon_virages", w, h);
            mc.Stop(null);

            // 6. Leçon à pied : « gonflage et temporisation », étape 1 (étaler la voile).
            mc.StartLesson(LessonCatalog.All()[0]);
            Frames(boot, 0.5f);
            Shot(cam, dir, "missions_lecon_gonflage", w, h);
            mc.Stop(null);

            // 7. Résultats : une leçon d'approche réussie (posé debout), puis un posé de précision.
            mc.StartLesson(LessonCatalog.All()[6]);
            FlyUntilDone(boot, mc, 150f);
            Frames(boot, 0.5f);
            Shot(cam, dir, "missions_resultat_lecon", w, h);
            mc.Stop(null);

            mc.StartMission(MissionCatalog.Find("precision_port"));
            boot.Walker.Teleport(new SN.Vector2(boot.Region.Poi("atterro_port").X, boot.Region.Poi("atterro_port").Z));
            boot.StartFlightForBench(60f, 0f);
            ResetRewardTrack(boot);
            FlyUntilDone(boot, mc, 150f);
            Frames(boot, 0.5f);
            Shot(cam, dir, "missions_resultat_pose", w, h);
            mc.Stop(null);

            // 8. Menu en anglais : onglet Missions (la langue est reconstruite : on relit le menu). Retour à pied d'abord.
            hud.CloseOverlays();
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.3f);
            hud.CloseOverlays();
            GameSettings.SetLanguage(1);
            // Le canevas du jeu est reconstruit : l'ancien, détruit en fin d'image, ne doit pas apparaître dans la capture.
            var current = typeof(PlayHud).GetField("_canvasGo", Priv)?.GetValue(hud) as GameObject;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.name == "PlayCanvas" && c.gameObject != current) Object.DestroyImmediate(c.gameObject);
            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.6f);
            menu = Field<MainMenu>(hud, "_menu");
            Select(menu.Missions, LessonCatalog.All()[3]);
            Frames(boot, 0.4f);
            Shot(cam, dir, "missions_menu_ecole_en", w, h);

            GameSettings.SetLanguage(lang);
            GameSettings.SetViewMode(true, oldView);
            hud.CloseOverlays();
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures des missions terminées.");
        }

        /// <summary>v18 (lot B) : leçon verrouillée avec sa progression (« Brevet : 3 vols (2/3) »), onglet Missions avec le
        /// prochain objectif et les idées de pièces, compétition au niveau Expert puis Débutant (records, pièces, dispersion),
        /// et renouvellement d'inscription depuis l'onglet Missions. Progression d'essai (rien n'est écrit dans la sauvegarde).
        ///   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.MissionCaptures.RunV18 -captureDir <dossier absolu>
        /// Préfixe des images : v18_*.png.
        public static void RunV18()
        {
            int w = ArgInt("-captureW", 1600), h = ArgInt("-captureH", 900);
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/missions"));
            Directory.CreateDirectory(dir);
            // v20 : langue par argument (-captureLang fr|en|es ; français par défaut).
            string capLang = Arg("-captureLang");
            if (capLang != null) GameSettings.SetLanguage(capLang == "es" ? 2 : capLang == "en" ? 1 : 0);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            var inv = new Inventory();
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            foreach (var id in new[] { "prevol", "gonflage", "decollage", "virages", "sellette", "oreilles", "thermique", "premier_vol", "approche" })
                progress.PassLesson(id);
            progress.GrantLicence("decollage", "2026-11-17");
            progress.GrantLicence("cross", "2026-11-17");
            progress.AddFlight();
            progress.AddFlight();   // le brevet de pilote demande trois vols : « Brevet : 3 vols (2/3) »
            var cprog = new CompetitionProgress(inv.Flags);
            cprog.Register("precision_soaring");
            cprog.NextAttempt("precision_soaring");
            cprog.MarkMet();
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            Debug.Log("[Ch'Mickair] Captures v18 → " + dir + " (" + w + "×" + h + ")");

            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.6f);
            var menu = Field<MainMenu>(hud, "_menu");
            var missions = menu.Missions;
            var priv = missions.GetType();
            Select(missions, LessonCatalog.All()[9]);   // le brevet de pilote : verrouillé, avec sa progression
            Frames(boot, 0.4f);
            Shot(cam, dir, "v18_lecon_verrouillee", w, h);

            Select(missions, MissionCatalog.Find("dist_alpages_3"));   // onglet Missions : prochain objectif, idées de pièces
            Frames(boot, 0.4f);
            Shot(cam, dir, "v18_onglet_missions_objectif", w, h);

            Select(missions, CompetitionCatalog.Find("precision_soaring"));   // inscrit (3 essais), niveau Expert
            priv.GetField("_level", Priv)?.SetValue(missions, AiLevel.Expert);
            Select(missions, CompetitionCatalog.Find("precision_soaring"));
            Frames(boot, 0.4f);
            Shot(cam, dir, "v18_competition_expert", w, h);

            priv.GetField("_level", Priv)?.SetValue(missions, AiLevel.Beginner);
            Select(missions, CompetitionCatalog.Find("precision_soaring"));
            Frames(boot, 0.4f);
            Shot(cam, dir, "v18_competition_debutant", w, h);

            Select(missions, CompetitionCatalog.Find("precision_serie"));   // non inscrit, organisatrice rencontrée : renouvellement
            Frames(boot, 0.4f);
            Shot(cam, dir, "v18_competition_renouvellement", w, h);

            hud.CloseOverlays();
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures v18 terminées.");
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

        /// <summary>Caméra du banc : à `backM` mètres de `at` côté `from`, `heightM` au-dessus du sol, regard vers `at`
        /// (hauteur de la balise). Appelée juste après une image de jeu : la capture suivante est prise de ce point.</summary>
        static void LookAt(ValleyBootstrap boot, Poi at, Poi from, float backM, float heightM)
        {
            var d = new Vector2(from.X - at.X, from.Z - at.Z).normalized;
            float x = at.X + d.x * backM, z = at.Z + d.y * backM;
            var cam = boot.Cam;
            var pos = new Vector3(x, boot.Region.GroundAt(x, z) + heightM, -z);
            var look = new Vector3(at.X, boot.Region.GroundAt(at.X, at.Z) + 160f, -at.Z);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
        }

        /// <summary>Le banc téléporte le pilote : la base de mesure des pièces de vol repart à zéro (sinon un saut de
        /// plusieurs kilomètres serait compté comme distance parcourue).</summary>
        static void ResetRewardTrack(ValleyBootstrap boot)
        {
            var f = typeof(RegionRewards).GetField("_hasPrev", Priv);
            f?.SetValue(boot.Rewards, false);
        }

        static void Select(MissionsMenu menu, object item)
        {
            var m = typeof(MissionsMenu).GetMethod("Select", Priv);
            m?.Invoke(menu, new[] { item });
        }

        static T Field<T>(object o, string name) where T : class
            => o.GetType().GetField(name, Priv)?.GetValue(o) as T;

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static int ArgInt(string name, int fallback)
        {
            string v = Arg(name);
            return int.TryParse(v, out int n) ? n : fallback;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
