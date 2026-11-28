using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v25.4 (français) : fin de leçon au cours d'un vol, puis le bandeau d'échec lisible (titre, cause, consigne, alerte de
// chute dessous sans recouvrement), le redémarrage qui le fait disparaître tout de suite, et la fin de leçon réussie avec la
// proposition de Julien alors que la voile est posée au sol et non rangée.
// Les états d'échec et de réussite sont imposés (statut de la tâche, puis Settle) : un vol jusqu'aux objectifs ne se script pas
// en lot. La logique testée (menu « Au sol », fenêtre du moniteur, bandeau, redémarrage) est, elle, celle du jeu.
// Progression d'essai : rien n'est écrit dans la sauvegarde du joueur.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25_4Captures.Run -captureDir <dossier absolu>
namespace ChMickair.EditorTools
{
    public static class V25_4Captures
    {
        const BindingFlags All = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

        public static void Run()
        {
            int w = 1600, h = 900;
            string dir = SchoolCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/missions"));
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(0);
            var inv = new Inventory { PilotName = "Zoé" };
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            progress.PassLesson("prevol");
            progress.PassLesson("gonflage");
            progress.PassLesson("decollage");
            progress.PassLesson("virages");
            progress.PassLesson("sellette");
            progress.PassLesson("oreilles");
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
            int oldView = GameSettings.ViewMode(true);
            GameSettings.SetViewMode(true, 1);   // vue de poursuite, comme les autres captures en vol

            // 1. Échec en vol (leçon « Thermique », à 300 m) : le bandeau d'échec, et l'alerte de chute posée dessous.
            mc.StartLesson(LessonCatalog.All()[6]);
            boot.StartFlightForBench(300f, 0f);
            SchoolCaptures.Frames(boot, 1.5f);
            var task = (LessonTask)mc.Task;
            Invoke(task, "Fail", "LS_FAIL_CRASH");
            Invoke(mc, "Settle");
            SchoolCaptures.Frames(boot, 0.25f);   // le bandeau s'affiche ; la fenêtre du moniteur attend son délai de lecture
            boot.Parapente.Vario = -3f;           // chute rapide pour l'alerte (la simulation est figée à l'affichage)
            hud.Refresh(0f);
            Debug.Log("[Ch'Mickair] v25.4 échec : bandeau affiché = " + !float.IsNaN(mc.ResultBottomPx) + ", bord bas = " + mc.ResultBottomPx);
            SchoolCaptures.Shot(cam, dir, "v25_4_echec_bandeau_fr", w, h);

            // 2. Redémarrage : la fenêtre du moniteur s'ouvre, « Recommencer » : le bandeau et le message disparaissent tout de suite.
            SchoolCaptures.Frames(boot, 3.5f);
            Debug.Log("[Ch'Mickair] v25.4 fenêtre du moniteur après l'échec : " + game.Modal);
            game.StartSchoolLesson(LessonCatalog.All()[6]);
            SchoolCaptures.Frames(boot, 0.3f);
            Debug.Log("[Ch'Mickair] v25.4 après redémarrage : bandeau = " + !float.IsNaN(mc.ResultBottomPx) + ", tâche = " + (mc.Task == null ? "aucune" : mc.Task.Status.ToString()));
            SchoolCaptures.Shot(cam, dir, "v25_4_redemarrage_sans_bandeau_fr", w, h);

            // 3. Fin de leçon réussie : « Décollage » en vol ; objectifs remplis, voile posée au sol et non rangée. La proposition
            //    de Julien s'ouvre après le délai de lecture, sans attendre le rangement (le menu « Au sol » se ferme).
            // Le redémarrage en vol est resté en file (voile pas encore rangée) : on l'annule, puis on revient à pied.
            game.GetType().GetField("_queuedLesson", All)?.SetValue(game, null);
            Invoke(boot, "ReturnToWalking");
            SchoolCaptures.Frames(boot, 0.3f);
            mc.StartLesson(LessonCatalog.All()[2]);
            boot.StartFlightForBench(60f, 0f);
            SchoolCaptures.Frames(boot, 1f);
            var ok = (LessonTask)mc.Task;
            SetBacking(ok, "Index", ok.Count);
            SetBacking(ok, "Status", TaskStatus.Succeeded);
            Invoke(mc, "Settle");
            boot.Parapente.CurrentState = Paraglider.State.Landed;
            SchoolCaptures.Frames(boot, 4f);
            Debug.Log("[Ch'Mickair] v25.4 réussite : fenêtre = " + game.Modal + ", menu Au sol ouvert = " + boot.GroundMenuOpen + ", voile rangée = " + (boot.Parapente.Stowage == Paraglider.WingStowage.Packed));
            SchoolCaptures.Shot(cam, dir, "v25_4_fin_lecon_reussie_fr", w, h);

            game.CloseWindow();
            hud.CloseOverlays();
            GameSettings.SetViewMode(true, oldView);
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures v25.4 terminées : " + dir);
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
