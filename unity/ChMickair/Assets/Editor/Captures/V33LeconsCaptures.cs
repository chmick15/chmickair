using System;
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
using UnityEngine.UI;

// Captures du lot V33-LECONS : liste des leçons du moniteur (parcours compléments, acro, speedfly, en bas de la liste
// défilante), Défis › École (compteur et groupes), une leçon d'acro en cours (wing-overs) et une leçon de speedfly en cours
// (couloir, Cometa prêtée). Une langue par processus :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33LeconsCaptures.Run -captureLang fr
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33LeconsCaptures.Run -captureLang es
// Sortie : unity/ChMickair/Captures/v33_lecons/. Inventaire d'essai (la sauvegarde du joueur n'est pas écrite).
namespace ChMickair.EditorTools
{
    public static class V33LeconsCaptures
    {
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            int w = 1600, h = 900;
            string lang = SchoolCaptures.Arg("-captureLang") ?? "fr";
            string dir = SchoolCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_lecons"));
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(lang == "es" ? 2 : lang == "en" ? 1 : 0);
            var inv = new Inventory { PilotName = "Zoé" };
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            var all = LessonCatalog.All();
            for (int i = 0; i < LessonCatalog.TrackFirstIndex; i++) progress.PassLesson(all[i].Id);   // cursus fini
            foreach (var id in new[] { "pf_arrondi", "acro_roulis", "acro_tangage" }) progress.PassLesson(id);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var hud = boot.Hud;
            var mc = boot.Missions;

            // 1. Liste des leçons du moniteur, défilée jusqu'aux nouveaux parcours.
            game.OpenSchool(false);
            Frames(boot, 0.3f);
            var school = game.GetType().GetField("_school", Priv)?.GetValue(game);
            var viewType = school?.GetType().GetNestedType("View", BindingFlags.NonPublic);
            school?.GetType().GetMethod("Show", Priv)?.Invoke(school, new[] { Enum.ToObject(viewType, 1) });
            Frames(boot, 0.3f);
            var scroll = school?.GetType().GetField("_listScroll", Priv)?.GetValue(school) as ScrollRect;
            if (scroll != null) scroll.verticalNormalizedPosition = 0.12f;
            Frames(boot, 0.2f);
            Shot(cam, dir, "v33_lecons_liste_ecole_" + lang, w, h);
            if (scroll != null) scroll.verticalNormalizedPosition = 0f;
            Frames(boot, 0.2f);
            Shot(cam, dir, "v33_lecons_liste_ecole_bas_" + lang, w, h);
            game.CloseWindow();

            // 2. Défis › École : compteur, groupes des parcours, fiche d'une leçon d'acro (secours prêté).
            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.6f);
            var menu = hud.GetType().GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            if (menu != null)
            {
                SchoolCaptures.Select(menu.Missions, all.Find(d => d.Id == "acro_wingover"));
                Frames(boot, 0.4f);
                Shot(cam, dir, "v33_lecons_defis_ecole_acro_" + lang, w, h);
                SchoolCaptures.Select(menu.Missions, all.Find(d => d.Id == "spf_pente"));
                Frames(boot, 0.4f);
                Shot(cam, dir, "v33_lecons_defis_ecole_speedfly_" + lang, w, h);
            }
            hud.CloseOverlays();

            // 3. Leçon d'acro en cours : wing-overs enchaînés au-dessus du lac (frein + sellette, 2 s par côté).
            mc.StartLesson(all.Find(d => d.Id == "acro_wingover_serie"));
            Frames(boot, 1f);
            for (int k = 0; k < 4; k++)
            {
                bool left = k % 2 == 0;
                Hold(boot, 2f, new FlightInput { BrakeLeftKey = left, BrakeRightKey = !left, ShiftLeft = left ? 1f : 0f, ShiftRight = left ? 0f : 1f });
            }
            Debug.Log("[Ch'Mickair] v33 leçons acro : étape " + (mc.Task as LessonTask)?.Index + ", statut " + mc.Task?.Status
                      + ", inclinaison " + boot.Parapente.LoadLeanDeg.ToString("F0") + ", secours " + boot.Parapente.Rescue.Equipped);
            Shot(cam, dir, "v33_lecons_acro_en_cours_" + lang, w, h);

            // 4. Leçon de speedfly en cours : couloir, Cometa 1 prêtée, course puis vol près de la pente.
            mc.StartLesson(all.Find(d => d.Id == "spf_pente"));
            Frames(boot, 1f);
            Hold(boot, 9f, new FlightInput { MoveForward = 1f });
            Hold(boot, 3f, new FlightInput { BigEarsKey = true });
            Debug.Log("[Ch'Mickair] v33 leçons speedfly : étape " + (mc.Task as LessonTask)?.Index + ", statut " + mc.Task?.Status
                      + ", voile prêtée « " + boot.LentWing + " », état " + boot.Parapente.CurrentState + ", AGL " + boot.Parapente.HeightAboveGround().ToString("F1"));
            Shot(cam, dir, "v33_lecons_speedfly_en_cours_" + lang, w, h);

            mc.Stop(null);
            game.CloseWindow();
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures v33 leçons terminées (" + lang + ") : " + dir);
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Hold(ValleyBootstrap boot, float seconds, FlightInput fi)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput { Flight = fi });
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
