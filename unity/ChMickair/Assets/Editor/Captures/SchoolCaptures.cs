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
using SN = System.Numerics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures de l'école (v16) : le moniteur devant l'école (à pied), son menu, ses leçons, la proposition de la leçon
// suivante au sol après une réussite, « Mes diplômes » (chez le moniteur et dans l'onglet Missions), l'onglet Missions
// (la leçon et la mention du moniteur) et la carte avec l'école. Progression d'essai : rien n'est écrit dans la
// sauvegarde du joueur.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.SchoolCaptures.Run -captureDir <dossier absolu>
// (avec GPU, sans --nographics). Images 1600×900 : v16_ecole_*.png.
namespace ChMickair.EditorTools
{
    public static class SchoolCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            int w = 1600, h = 900;
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/ecole"));
            Directory.CreateDirectory(dir);
            var inv = new Inventory();
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            progress.PassLesson("gonflage");
            progress.PassLesson("decollage");
            progress.PassLesson("virages");
            progress.GrantLicence("decollage", "2026-11-16");
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var hud = boot.Hud;
            int lang = Loc.LangIndex;
            Debug.Log("[Ch'Mickair] Captures de l'école → " + dir + " (" + w + "×" + h + ")");

            // 1. Le moniteur devant l'école, à pied : la façade, le moniteur et l'enseigne.
            var hut = boot.Layout.Buildings.Find(b => b.Group == School.MonitorId);
            var npc = boot.Npcs.Positions[School.MonitorId];
            // Le joueur est à 3,5 m sur le côté du moniteur, face à lui : il ne masque ni le moniteur ni l'enseigne.
            float ux = hut.Pos.X - npc.X, uz = hut.Pos.Z - npc.Z;
            float ul = Mathf.Sqrt(ux * ux + uz * uz);
            ux /= ul;
            uz /= ul;
            var side = new SN.Vector2(-uz, ux) * 3.5f;
            var at = new SN.Vector2(npc.X, npc.Z) + side;
            boot.Walker.Teleport(at, Mathf.Atan2(uz, ux));   // cap vers le moniteur : (sin, −cos) = −side
            boot.Walker.StopRoute();
            Frames(boot, 0.8f);
            SetCamAtSchool(boot, hut.Pos, npc);
            Shot(cam, dir, "v16_ecole_moniteur", w, h);

            // 2. Menu du moniteur (E devant lui) : proposition, leçons, diplômes, au revoir.
            hud.CloseOverlays();
            game.OpenSchool(false);
            Frames(boot, 0.4f);
            SetCamAtSchool(boot, hut.Pos, npc);
            Shot(cam, dir, "v16_ecole_menu_moniteur", w, h);

            // 3. Liste des leçons, chez le moniteur (verrouillées, à faire, réussies).
            ShowSchool(game, 1);
            Frames(boot, 0.3f);
            SetCamAtSchool(boot, hut.Pos, npc);
            Shot(cam, dir, "v16_ecole_lecons_moniteur", w, h);

            // 4. Mes diplômes, chez le moniteur : un obtenu avec sa date, deux à obtenir.
            ShowSchool(game, 2);
            Frames(boot, 0.3f);
            SetCamAtSchool(boot, hut.Pos, npc);
            Shot(cam, dir, "v16_ecole_mes_diplomes", w, h);
            game.CloseWindow();

            // 5. Proposition au sol après une réussite : le moniteur propose la leçon suivante (une seule fois).
            progress.SetOffer(new SchoolOffer { Kind = SchoolOffer.Next, LessonId = "sellette" });
            game.CloseWindow();
            game.OpenSchool(true);
            Frames(boot, 0.3f);
            SetCamAtSchool(boot, hut.Pos, npc);
            Shot(cam, dir, "v16_ecole_proposition", w, h);
            game.CloseWindow();
            progress.SetOffer(null);

            // 6. Carte : l'école (icône violette et nom) près de l'atterrissage du Soaring.
            hud.ShowMap();
            Frames(boot, 0.4f);
            Shot(cam, dir, "v16_ecole_carte", w, h);
            hud.CloseOverlays();

            // 7. Onglet Missions : la leçon « Virages », la mention du moniteur ; puis « Mes diplômes » dans l'onglet.
            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.6f);
            var menu = Field<MainMenu>(hud, "_menu");
            Select(menu.Missions, LessonCatalog.All()[3]);
            Frames(boot, 0.4f);
            Shot(cam, dir, "v16_ecole_onglet_missions", w, h);
            Invoke(menu.Missions, "ToggleDiplomas");
            Frames(boot, 0.3f);
            Shot(cam, dir, "v16_ecole_onglet_diplomes", w, h);
            hud.CloseOverlays();

            // 8. Menu en anglais : le moniteur et son menu (la langue est reconstruite : on rouvre le menu).
            GameSettings.SetLanguage(1);
            hud.CloseOverlays();
            game.OpenSchool(false);
            Frames(boot, 0.4f);
            SetCamAtSchool(boot, hut.Pos, npc);
            Shot(cam, dir, "v16_ecole_menu_moniteur_en", w, h);
            game.CloseWindow();

            GameSettings.SetLanguage(lang);
            hud.CloseOverlays();
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures de l'école terminées.");
        }

        /// <summary>Banc v17 : accueil au premier lancement (message, repère GPS), offre initiale du moniteur, liste des
        /// douze leçons, et repère de mission de distance (carte). Sortie : Captures/ecole_v17 (ou -captureDir).</summary>
        public static void RunV17()
        {
            int w = 1600, h = 900;
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/ecole_v17"));
            Directory.CreateDirectory(dir);
            var inv = new Inventory();
            PlayerInventory.UseForTests(inv, firstLaunch: true);   // aucune sauvegarde : accueil, repère, proposition initiale
            var progress = new MissionProgress(inv.Flags);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var hud = boot.Hud;
            var hut = boot.Layout.Buildings.Find(b => b.Group == School.MonitorId);
            var npc = boot.Npcs.Positions[School.MonitorId];

            // 1. Accueil : le joueur à Saint-Aile, message d'accueil et repère GPS posé sur l'école (carte).
            Frames(boot, 1.2f);
            Shot(cam, dir, "v17_accueil", w, h);
            hud.ShowMap();
            Frames(boot, 0.4f);
            Shot(cam, dir, "v17_accueil_carte_repere", w, h);
            hud.CloseOverlays();

            // 2. Le moniteur : le joueur arrive près de lui (côté rue) : proposition initiale de la leçon 1.
            float ux = hut.Pos.X - npc.X, uz = hut.Pos.Z - npc.Z;
            float ul = Mathf.Sqrt(ux * ux + uz * uz);
            ux /= ul;
            uz /= ul;
            var at = new SN.Vector2(npc.X, npc.Z) + new SN.Vector2(-uz, ux) * 3.5f;
            boot.Walker.Teleport(at, Mathf.Atan2(uz, ux));
            boot.Walker.StopRoute();
            Frames(boot, 0.8f);
            SetCamAtSchool(boot, hut.Pos, npc);
            game.OpenSchool(true);
            Frames(boot, 0.4f);
            SetCamAtSchool(boot, hut.Pos, npc);
            Shot(cam, dir, "v17_moniteur_offre_initiale", w, h);
            game.CloseWindow();

            // 3. Liste des douze leçons (onglet Missions) : la première ouverte, les autres verrouillées.
            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.6f);
            var menu = Field<MainMenu>(hud, "_menu");
            Select(menu.Missions, LessonCatalog.All()[0]);
            Frames(boot, 0.4f);
            Shot(cam, dir, "v17_lecons_liste", w, h);
            hud.CloseOverlays();

            // 4. Mission de distance (3 km depuis les Alpages) : repère du décollage et cercle sur la carte.
            var alpages = boot.Region.Poi("deco_alpages");
            boot.Walker.Teleport(new SN.Vector2(alpages.X, alpages.Z), alpages.HeadingDeg * Mathf.Deg2Rad);
            boot.Missions.StartMission(MissionCatalog.Find("dist_alpages_3"));
            Frames(boot, 0.6f);
            hud.ShowMap();
            Frames(boot, 0.4f);
            Shot(cam, dir, "v17_repere_distance", w, h);
            hud.CloseOverlays();
            boot.Missions.Stop(null);

            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures v17 de l'école terminées → " + dir);
        }

        /// <summary>Banc v24 : la fenêtre du moniteur s'ouvre SEULE au sol après une leçon (pilote posé, voile étalée) : réussite,
        /// brevet obtenu, échec, en français puis en espagnol. Le résultat est remis au contrôleur comme à la fin de la leçon ;
        /// c'est lui qui ouvre la fenêtre, une fois le message lu. À la fin : « Oui, on y va » depuis la fenêtre en vol (la voile
        /// se range, la leçon part à pied). Sortie : Captures/ecole_v24 (ou -captureDir), images 1600×900.
        ///   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.SchoolCaptures.RunV24 -captureDir <dossier absolu>
        /// Progression d'essai : rien n'est écrit dans la sauvegarde du joueur.</summary>
        public static void RunV24()
        {
            int w = 1600, h = 900;
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/ecole_v24"));
            Directory.CreateDirectory(dir);
            var inv = new Inventory();
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            foreach (var id in new[] { "prevol", "gonflage", "decollage", "virages" }) progress.PassLesson(id);
            progress.GrantLicence("decollage", "2026-11-16");
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var all = LessonCatalog.All();
            int lang = Loc.LangIndex;
            Debug.Log("[Ch'Mickair] Captures v24 (fenêtre du moniteur au sol) → " + dir + " (" + w + "×" + h + ")");

            foreach (int code in new[] { 0, 2 })   // 0 : français, 2 : espagnol
            {
                GameSettings.SetLanguage(code);
                string sfx = code == 0 ? "fr" : "es";
                // 1. Réussite : virages réussis, le moniteur propose les virages à la sellette (leçon suivante).
                ResultShot(boot, game, cam, all, all[3], true, "", "", progress, dir, "v24_lecon_suivante_reussite_" + sfx, w, h);
                // 2. Brevet : premier vol réussi, le brevet initial est obtenu, l'approche est proposée.
                progress.PassLesson("premier_vol");
                ResultShot(boot, game, cam, all, all[7], true, "", "decollage", progress, dir, "v24_lecon_suivante_brevet_" + sfx, w, h);
                // 3. Échec : thermique ratée (posé avant la fin), le moniteur propose de reprendre, avec son conseil.
                ResultShot(boot, game, cam, all, all[6], false, "LS_FAIL_LANDED", "", progress, dir, "v24_lecon_suivante_echec_" + sfx, w, h);
            }

            // 4. « Oui, on y va » depuis la fenêtre en vol au sol : la voile se range, la leçon part à pied (sellette).
            game.CloseWindow();
            PilotOnTheGround(boot);
            game.ShowSchoolResult(School.ResultOf(all[3], true, "", "", progress, all));
            Frames(boot, 1f);
            game.StartSchoolLesson(School.Find("sellette", all));
            Frames(boot, 40f);
            Debug.Log("[Ch'Mickair] v24 « Oui, on y va » en vol au sol : à pied = " + (boot.CurrentMode == ValleyBootstrap.PlayMode.Hike)
                      + ", leçon lancée = " + (boot.Missions.Lesson != null ? boot.Missions.Lesson.Id : "aucune"));

            GameSettings.SetLanguage(lang);
            game.CloseWindow();
            boot.Missions.Stop(null);
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures v24 terminées → " + dir);
        }

        /// <summary>Une capture de résultat : le pilote posé (voile étalée), le résultat remis au contrôleur comme à la fin de la
        /// leçon. La fenêtre doit s'ouvrir seule (après 3 s et le message lu) : on le vérifie avant la capture.</summary>
        static void ResultShot(ValleyBootstrap boot, HikeFlyGame game, Camera cam, System.Collections.Generic.List<LessonDef> all,
                               LessonDef d, bool passed, string failKey, string licence, MissionProgress progress,
                               string dir, string name, int w, int h)
        {
            game.CloseWindow();
            PilotOnTheGround(boot);
            var r = School.ResultOf(d, passed, failKey, licence, progress, all);
            SetField(boot.Missions, "_schoolResult", r);
            SetField(boot.Missions, "_resultAgeS", 0f);
            Frames(boot, 2f);
            bool early = WindowOpen(game);
            Frames(boot, 7f);
            Debug.Log("[Ch'Mickair] v24 " + name + " : avant 2 s ouverte = " + early + ", après 9 s ouverte seule = " + WindowOpen(game)
                      + ", pilote « " + boot.Parapente.CurrentState + " », Au sol ouvert = " + boot.GroundMenuOpen);
            Shot(cam, dir, name, w, h);
            game.CloseWindow();
        }

        /// <summary>Pilote posé en vol au sol : mode vol (une fois), voile étalée, état « posé ».</summary>
        static void PilotOnTheGround(ValleyBootstrap boot)
        {
            if (boot.CurrentMode != ValleyBootstrap.PlayMode.Glider) boot.StartFlightForBench(1f, 0f);
            boot.Parapente.CurrentState = Paraglider.State.Landed;
        }

        static bool WindowOpen(HikeFlyGame game)
        {
            var f = game.GetType().GetField("_window", Priv);
            return f != null && f.GetValue(game).ToString() != "None";
        }

        static void SetField(object o, string name, object value)
        {
            o.GetType().GetField(name, Priv)?.SetValue(o, value);
        }

        /// <summary>Caméra à l'opposé de l'école côté rue : la façade, le moniteur devant et l'enseigne visibles.</summary>
        internal static void SetCamAtSchool(ValleyBootstrap boot, SN.Vector3 hut, SN.Vector3 npc)
        {
            float dx = npc.X - hut.X, dz = npc.Z - hut.Z;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            dx /= len;
            dz /= len;
            var target = new SN.Vector3(hut.X, hut.Y + 2.2f, hut.Z);
            var pos = new SN.Vector3(hut.X + dx * 13f, hut.Y + 3.2f, hut.Z + dz * 13f);
            var p = ChMickair.Game.Conv.ToUnity(pos);
            var t = ChMickair.Game.Conv.ToUnity(target);
            boot.Cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(t - p));
        }

        /// <summary>Ouvre une page de la fenêtre du moniteur (0 menu, 1 leçons, 2 diplômes).</summary>
        static void ShowSchool(HikeFlyGame game, int view)
        {
            var school = game.GetType().GetField("_school", Priv)?.GetValue(game);
            if (school == null) return;
            var viewType = school.GetType().GetNestedType("View", BindingFlags.NonPublic);
            school.GetType().GetMethod("Show", Priv)?.Invoke(school, new[] { Enum.ToObject(viewType, view) });
        }

        /// <summary>Avance le jeu en tenant les freins aux deux mains sous 3 m (arrondi), jusqu'à la fin de la tâche.</summary>
        internal static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        internal static void Select(MissionsMenu menu, object item)
        {
            menu.GetType().GetMethod("Select", Priv)?.Invoke(menu, new[] { item });
        }

        static void Invoke(object o, string method)
        {
            o.GetType().GetMethod(method, Priv)?.Invoke(o, null);
        }

        internal static T Field<T>(object o, string name) where T : class
            => o.GetType().GetField(name, Priv)?.GetValue(o) as T;

        internal static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        internal static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
