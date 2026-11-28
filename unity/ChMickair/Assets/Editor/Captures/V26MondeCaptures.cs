using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v26 « monde » : nouveaux sites de vol, hameaux (place, bancs, fontaine), personnages (scène et dialogue),
// menu « Aller à… » et carte complète. Une langue par passe : -lang fr (défaut) ou es ; sortie : docs/captures/jeu/v26_monde_*.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V26MondeCaptures.Run -lang es
namespace ChMickair.EditorTools
{
    public static class V26MondeCaptures
    {
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
        static string _sfx = "fr";
        static string _dir;

        public static void Run()
        {
            int w = 1600, h = 900;
            string lang = SchoolCaptures.Arg("-lang") ?? "fr";
            int li = lang == "es" ? 2 : lang == "en" ? 1 : 0;
            _sfx = lang == "es" ? "es" : lang == "en" ? "en" : "fr";
            _dir = SchoolCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(_dir);
            GameSettings.SetLanguage(li);
            var inv = new Inventory { PilotName = "Zoé", Coins = 30 };
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "v26monde_progress.json"));
            var cam = boot.Cam;
            var hud = boot.Hud;
            var windowType = typeof(HikeFlyGame).GetNestedType("Window", Priv);
            var openWindow = typeof(HikeFlyGame).GetMethod("OpenWindow", Priv);
            bool full = lang == "fr";

            // 1. Sites de vol : décollages et atterrissages (manche à air, panneau, sentier).
            var sites = full
                ? new[] { "deco_crete_lac", "atterro_crete_lac", "deco_cross", "atterro_cross", "deco_ecole", "deco_speedfly", "deco_acro", "atterro_acro" }
                : new[] { "deco_crete_lac" };
            foreach (var id in sites)
            {
                var p = boot.Region.Poi(id);
                boot.TeleportTo(p);
                SchoolCaptures.Frames(boot, 0.8f);
                Debug.Log("[Ch'Mickair] v26 site " + id + " : pente " + p.SlopeDeg + " °, cap " + p.HeadingDeg + " °");
                SchoolCaptures.Shot(cam, _dir, "v26_monde_site_" + id + "_" + _sfx, w, h);
            }

            // 2. Hameaux : la place, la fontaine et les bancs.
            var hamlets = full ? new[] { "hameau_crete", "hameau_pres", "hameau_cross" } : new[] { "hameau_crete" };
            foreach (var id in hamlets)
            {
                var fountain = boot.Layout.Buildings.Find(b => b.Id == "fountain:" + id);
                if (fountain == null) continue;
                var at = new SN.Vector2(fountain.Pos.X + 3f, fountain.Pos.Z + 4f);
                var toward = new SN.Vector2(fountain.Pos.X - at.X, fountain.Pos.Z - at.Y);
                boot.Walker.Teleport(at, MathF.Atan2(toward.X, -toward.Y));
                SchoolCaptures.Frames(boot, 0.8f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_hameau_" + id.Replace("hameau_", "") + "_" + _sfx, w, h);
            }

            // 3. Personnages : une scène par personnage (figure), puis leur fenêtre de dialogue.
            var npcs = full ? new[] { "mathilde", "ramon", "gaspard", "elena", "bruno" } : new[] { "ramon" };
            foreach (var id in npcs)
            {
                var n = boot.Npcs.Positions[id];
                var at = new SN.Vector2(n.X + 3.5f, n.Z - 3.5f);
                var face = new SN.Vector2(n.X - at.X, n.Z - at.Y);
                boot.Walker.Teleport(at, MathF.Atan2(face.X, -face.Y));
                SchoolCaptures.Frames(boot, 0.8f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_pnj_" + id + "_" + _sfx, w, h);
            }
            // Dialogues (un par type : mission, conseil, service) ; quelques réponses pour montrer le déroulé.
            game.DialogWindow.Open("mathilde");
            Open(game, openWindow, windowType);
            SchoolCaptures.Frames(boot, 0.4f);
            SchoolCaptures.Shot(cam, _dir, "v26_monde_mission_livraison_" + _sfx, w, h);
            if (full)
            {
                game.DialogWindow.Perform("parcel_take");
                SchoolCaptures.Frames(boot, 0.3f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_mission_colis_pris_" + _sfx, w, h);
                game.CloseWindow();
                SchoolCaptures.Frames(boot, 0.2f);

                // Conseil de vent et livraison : Ramón (décollage de la Crête du Lac).
                game.DialogWindow.Open("ramon");
                Open(game, openWindow, windowType);
                SchoolCaptures.Frames(boot, 0.3f);
                game.DialogWindow.Perform("advice_wind");
                SchoolCaptures.Frames(boot, 0.3f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_conseil_vent_" + _sfx, w, h);
                game.DialogWindow.Perform("advice_traps");
                SchoolCaptures.Frames(boot, 0.3f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_conseil_pieges_" + _sfx, w, h);
                game.DialogWindow.Open("ramon");
                SchoolCaptures.Frames(boot, 0.3f);
                game.DialogWindow.Perform("parcel_give");
                SchoolCaptures.Frames(boot, 0.3f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_livraison_remise_" + _sfx, w, h);
                game.CloseWindow();
                SchoolCaptures.Frames(boot, 0.2f);

                // Mission photo : Elena ; mission objet perdu : Gaspard ; location : Bruno.
                game.DialogWindow.Open("elena");
                Open(game, openWindow, windowType);
                SchoolCaptures.Frames(boot, 0.3f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_mission_photo_" + _sfx, w, h);
                game.CloseWindow();
                SchoolCaptures.Frames(boot, 0.2f);
                game.DialogWindow.Open("gaspard");
                Open(game, openWindow, windowType);
                game.DialogWindow.Perform("glove_accept");
                SchoolCaptures.Frames(boot, 0.3f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_mission_gant_" + _sfx, w, h);
                game.CloseWindow();
                SchoolCaptures.Frames(boot, 0.2f);
                game.DialogWindow.Open("bruno");
                Open(game, openWindow, windowType);
                SchoolCaptures.Frames(boot, 0.3f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_service_location_" + _sfx, w, h);
                game.CloseWindow();
                SchoolCaptures.Frames(boot, 0.2f);
            }
            else
            {
                game.DialogWindow.Open("ramon");
                Open(game, openWindow, windowType);
                SchoolCaptures.Frames(boot, 0.3f);
                game.DialogWindow.Perform("advice_wind");
                SchoolCaptures.Frames(boot, 0.3f);
                SchoolCaptures.Shot(cam, _dir, "v26_monde_conseil_vent_" + _sfx, w, h);
                game.CloseWindow();
                SchoolCaptures.Frames(boot, 0.2f);
            }

            // 4. Menu « Aller à… » (sites et atterrissages), puis carte complète avec les nouveaux lieux.
            game.CloseWindow();
            hud.OpenMenu(MainMenu.Tab.Sites);
            SchoolCaptures.Frames(boot, 0.6f);
            SchoolCaptures.Shot(cam, _dir, "v26_monde_aller_a_" + _sfx, w, h);
            hud.CloseOverlays();
            hud.ShowMap();
            SchoolCaptures.Frames(boot, 0.8f);
            SchoolCaptures.Shot(cam, _dir, "v26_monde_carte_complete_" + _sfx, w, h);
            hud.CloseOverlays();
            SchoolCaptures.Frames(boot, 0.2f);
            UiKit.KeyboardNav = false;
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] v26 captures « monde » (" + _sfx + ") écrites dans " + _dir);
        }

        static void Open(HikeFlyGame game, MethodInfo openWindow, Type windowType)
        {
            openWindow.Invoke(game, new[] { Enum.Parse(windowType, "Dialog") });
        }
    }
}
