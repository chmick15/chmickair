using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v25.5 (français) : la remise en place au point de départ de la leçon.
//  1. Fin de leçon « Thermique » en vol, voile étalée (non rangée) : Julien propose « Premier grand vol ».
//  2. « Oui, on y va » : le pilote est déposé à la pente-école, voile étalée, sans rangement ni marche.
//  3. « Recommencer la leçon » (touche L, passée par ValleyBootstrap.Frame) en plein vol : retour au décollage des Alpages,
//     voile étalée ; l'aide affiche la touche. Puis l'onglet Défis avec le bouton « Recommencer la leçon ».
// Les états de fin de leçon sont imposés (statut de la tâche, puis Settle) : la logique testée (remise en place, fenêtre du
// moniteur, aide, menu) est celle du jeu. Progression d'essai : rien n'est écrit dans la sauvegarde du joueur.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25_5Captures.Run -captureDir <dossier absolu>
namespace ChMickair.EditorTools
{
    public static class V25_5Captures
    {
        const BindingFlags All = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            int w = 1600, h = 900;
            string dir = SchoolCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/missions"));
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(0);
            var inv = new Inventory { PilotName = "Zoé" };
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            foreach (var id in new[] { "prevol", "gonflage", "decollage", "virages", "sellette", "oreilles" }) progress.PassLesson(id);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var hud = boot.Hud;
            var mc = boot.Missions;
            var all = LessonCatalog.All();
            int oldView = GameSettings.ViewMode(true);
            GameSettings.SetViewMode(true, 1);   // vue de poursuite, comme les autres captures en vol

            // 1. Thermique en vol (décollage des Alpages, 300 m) : objectifs remplis, voile étalée et non rangée. Julien s'ouvre seul.
            mc.StartLesson(all[6]);
            boot.StartFlightForBench(300f, 0f);
            SchoolCaptures.Frames(boot, 1.5f);
            var thermal = (LessonTask)mc.Task;
            SetBacking(thermal, "Index", thermal.Count);
            SetBacking(thermal, "Status", TaskStatus.Succeeded);
            Invoke(mc, "Settle");
            SchoolCaptures.Frames(boot, 3.5f);
            Debug.Log("[Ch'Mickair] v25.5 fin de leçon en vol : fenêtre = " + game.Modal + ", pilote = " + boot.Parapente.CurrentState
                      + ", voile = " + boot.Parapente.Stowage);
            SchoolCaptures.Shot(cam, dir, "v25_5_fin_lecon_voile_etalee_fr", w, h);

            // 2. « Oui, on y va » : le pilote est déposé à la pente-école (Premier grand vol), voile étalée, sans rangement ni marche.
            game.StartSchoolLesson(all[7]);
            SchoolCaptures.Frames(boot, 0.3f);
            var site = LessonCatalog.SiteOf(all[7], boot.Region);
            Debug.Log("[Ch'Mickair] v25.5 leçon suivante acceptée en vol : mode = " + boot.CurrentMode + ", voile = " + boot.Parapente.Stowage
                      + ", leçon = " + (mc.Lesson != null ? mc.Lesson.Id : "aucune") + ", distance au départ = " + Dist(boot.Walker.Position, site) + " m");
            SchoolCaptures.Frames(boot, 9f);   // l'étalage se termine
            Debug.Log("[Ch'Mickair] v25.5 après étalage : voile = " + boot.Parapente.Stowage + ", état = " + boot.Parapente.CurrentState
                      + ", distance au départ = " + Dist(boot.Walker.Position, site) + " m");
            SchoolCaptures.Shot(cam, dir, "v25_5_lecon_suivante_depart_fr", w, h);

            // 3. Recommencer en plein vol : le pilote reprend la leçon « Thermique » (touche L, comme au clavier).
            mc.StartLesson(all[6]);
            boot.StartFlightForBench(300f, 0f);
            SchoolCaptures.Frames(boot, 6f);
            var launch = LessonCatalog.SiteOf(all[6], boot.Region);
            Debug.Log("[Ch'Mickair] v25.5 avant L : mode = " + boot.CurrentMode + ", pilote = " + boot.Parapente.CurrentState
                      + ", distance au décollage = " + Dist(boot.Walker.Position, launch) + " m (pilote en l'air)");
            SchoolCaptures.Shot(cam, dir, "v25_5_en_vol_avant_recommencer_fr", w, h);
            boot.Frame(Dt, new PlayInput { RestartLessonPressed = true });
            SchoolCaptures.Frames(boot, 9f);
            Debug.Log("[Ch'Mickair] v25.5 après L : mode = " + boot.CurrentMode + ", voile = " + boot.Parapente.Stowage
                      + ", leçon = " + (mc.Lesson != null ? mc.Lesson.Id : "aucune") + ", distance au décollage = " + Dist(boot.Walker.Position, launch) + " m");
            SchoolCaptures.Shot(cam, dir, "v25_5_recommencer_en_vol_fr", w, h);

            // 4. L'onglet Défis pendant la leçon : « Recommencer la leçon » sous l'information.
            hud.OpenMenu(MainMenu.Tab.Missions);
            SchoolCaptures.Frames(boot, 0.6f);
            var menu = SchoolCaptures.Field<MainMenu>(hud, "_menu");
            SchoolCaptures.Select(menu.Missions, all[6]);
            SchoolCaptures.Frames(boot, 0.4f);
            SchoolCaptures.Shot(cam, dir, "v25_5_defis_recommencer_fr", w, h);
            hud.CloseOverlays();

            game.CloseWindow();
            GameSettings.SetViewMode(true, oldView);
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures v25.5 terminées : " + dir);
        }

        static float Dist(SN.Vector3 p, ChMickair.Sim.Poi s)
        {
            float dx = p.X - s.X, dz = p.Z - s.Z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static void Invoke(object o, string method, params object[] args)
        {
            o.GetType().GetMethod(method, All)?.Invoke(o, args);
        }

        /// <summary>Champ d'une propriété automatique (état de la tâche, étape courante) : pour imposer l'état de fin de leçon.</summary>
        static void SetBacking(object o, string prop, object value)
        {
            o.GetType().GetField("<" + prop + ">k__BackingField", All)?.SetValue(o, value);
        }
    }
}
