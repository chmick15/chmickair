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

// Captures v26 « École » : leçons au sol (gonflage, tuer la voile), repère d'atterrissage, échec puis « Repetir » (voile
// prête au départ), leçon 10 (examen depuis la Crête du Soaring), et chaque nouvelle leçon au départ (12 à 17).
// FR par défaut ; `-captureLang es` ne fait que deux images (gonflage, pente) : une langue par processus.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V26EcoleCaptures.Run -captureLang fr
// Sortie : docs/captures/missions/v26_ecole_*.png. Les états de fin de leçon sont imposés (statut, puis Settle) ; la
// sauvegarde du joueur n'est pas écrite (inventaire d'essai).
namespace ChMickair.EditorTools
{
    public static class V26EcoleCaptures
    {
        const BindingFlags All = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            int w = 1600, h = 900;
            string lang = SchoolCaptures.Arg("-captureLang") ?? "fr";
            string dir = SchoolCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/missions"));
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(lang == "es" ? 2 : lang == "en" ? 1 : 0);
            var inv = new Inventory { PilotName = "Zoé" };
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            foreach (var id in new[] { "prevol", "gonflage", "decollage", "virages", "sellette", "oreilles", "thermique", "premier_vol", "approche", "brevet_pilote", "siv_asym", "siv_frontale" })
                progress.PassLesson(id);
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
            GameSettings.SetViewMode(true, 1);

            if (lang == "fr")
            {
                // 1. Gonflage au sol : la voile est étalée au départ, prête ; on gonfle (course et bras hauts), puis on la tue.
                mc.StartLesson(all[1]);
                Frames(boot, 1.2f);
                Shot(cam, dir, "v26_ecole_gonflage_depart_fr", w, h);
                Hold(boot, 6f, new FlightInput { MoveForward = 1f });
                Shot(cam, dir, "v26_ecole_gonflage_voile_haute_fr", w, h);
                Hold(boot, 3f, new FlightInput { BrakeFullKey = true });
                Debug.Log("[Ch'Mickair] v26 tuer la voile : étape = " + ((LessonTask)mc.Task).Index + ", pilote = " + boot.Parapente.CurrentState
                          + ", affaissement = " + boot.Parapente.CollapsedFraction);
                Shot(cam, dir, "v26_ecole_tuer_voile_fr", w, h);

                // 2. Repère d'atterrissage : premier vol (cercle au sol du posé, flèche de guidage, repère GPS et carte).
                mc.StartLesson(all[7]);
                Frames(boot, 2f);
                Shot(cam, dir, "v26_ecole_repere_atterrissage_fr", w, h);

                // 3. Échec puis « Repetir » : Julien propose de reprendre ; la voile est prête au départ (étalée, sans attente).
                mc.StartLesson(all[3]);
                Frames(boot, 1f);
                SetBacking(mc.Task, "Status", TaskStatus.Failed);
                SetBacking(mc.Task, "FailKey", "LS_FAIL_CRASH");
                Invoke(mc, "Settle");
                Frames(boot, 4.5f);
                Shot(cam, dir, "v26_ecole_echec_fr", w, h);
                game.StartSchoolLesson(all[3]);
                Frames(boot, 0.5f);
                Debug.Log("[Ch'Mickair] v26 Repetir : voile = " + boot.Parapente.Stowage + ", pilote = " + boot.Parapente.CurrentState
                          + ", leçon = " + (mc.Lesson != null ? mc.Lesson.Id : "aucune"));
                Shot(cam, dir, "v26_ecole_repetir_depart_fr", w, h);

                // 4. Leçon 10 : l'examen part de la Crête du Soaring, le posé est l'atterrissage du Soaring.
                mc.StartLesson(all[9]);
                Frames(boot, 1.5f);
                Shot(cam, dir, "v26_ecole_lecon10_depart_fr", w, h);

                // 5. Chaque nouvelle leçon au départ (12 à 17).
                foreach (var idx in new[] { 12, 13, 14, 15, 16, 17 })
                {
                    mc.StartLesson(all[idx]);
                    Frames(boot, 1.5f);
                    Shot(cam, dir, "v26_ecole_" + all[idx].Id + "_depart_fr", w, h);
                }
            }
            else
            {
                mc.StartLesson(all[1]);
                Frames(boot, 1.2f);
                Shot(cam, dir, "v26_ecole_gonflage_depart_" + lang, w, h);
                mc.StartLesson(all[12]);
                Frames(boot, 1.5f);
                Shot(cam, dir, "v26_ecole_pente_depart_" + lang, w, h);
            }

            game.CloseWindow();
            GameSettings.SetViewMode(true, oldView);
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures v26 école terminées (" + lang + ") : " + dir);
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        /// <summary>Tient une commande de vol (course, freins à fond…) pendant `seconds`.</summary>
        static void Hold(ValleyBootstrap boot, float seconds, FlightInput fi)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput { Flight = fi });
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static void Invoke(object o, string method, params object[] args)
        {
            o.GetType().GetMethod(method, All)?.Invoke(o, args);
        }

        /// <summary>Champ d'une propriété automatique (statut, raison d'échec) : pour imposer l'état de fin de leçon.</summary>
        static void SetBacking(object o, string prop, object value)
        {
            o.GetType().GetField("<" + prop + ">k__BackingField", All)?.SetValue(o, value);
        }
    }
}
