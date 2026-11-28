using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v25.2 (leçon 1, français) : le moniteur propose « Pré-vol et vent » au nom du pilote (« Zoé », sans jeton
// « {pilote} »), puis l'onglet Missions avec la consigne « freins à fond (Maj) » pour affaler la voile.
// Progression d'essai : rien n'est écrit dans la sauvegarde du joueur.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25Lecon1Captures.Run -captureDir <dossier absolu>
namespace ChMickair.EditorTools
{
    public static class V25Lecon1Captures
    {
        public static void Run()
        {
            int w = 1600, h = 900;
            string dir = SchoolCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v25_lecon1"));
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(0);
            var inv = new Inventory { PilotName = "Zoé" };
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            progress.SetOffer(new SchoolOffer { Kind = SchoolOffer.Next, LessonId = LessonCatalog.FirstId });
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var hud = boot.Hud;
            var cam = boot.Cam;
            var hut = boot.Layout.Buildings.Find(b => b.Group == School.MonitorId);
            var npc = boot.Npcs.Positions[School.MonitorId];

            // 1. Menu du moniteur : la proposition de la leçon 1, au nom du pilote.
            game.OpenSchool(false);
            SchoolCaptures.Frames(boot, 0.4f);
            SchoolCaptures.SetCamAtSchool(boot, hut.Pos, npc);
            SchoolCaptures.Shot(cam, dir, "v25_lecon1_menu_moniteur_fr", w, h);
            game.CloseWindow();
            hud.CloseOverlays();

            // 2. Onglet Missions : la leçon 1 et sa consigne « freins à fond (Maj) » pour affaler la voile.
            hud.OpenMenu(MainMenu.Tab.Missions);
            SchoolCaptures.Frames(boot, 0.6f);
            var menu = SchoolCaptures.Field<MainMenu>(hud, "_menu");
            SchoolCaptures.Select(menu.Missions, LessonCatalog.All()[0]);
            SchoolCaptures.Frames(boot, 0.4f);
            SchoolCaptures.Shot(cam, dir, "v25_lecon1_onglet_missions_fr", w, h);
            hud.CloseOverlays();

            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures v25.2 leçon 1 terminées : " + dir);
        }
    }
}
