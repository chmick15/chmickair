using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using SN = System.Numerics;

// Captures du Hike & Fly (pièces, objets, personnages, sac, navette, minibus, téléphérique, carte) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.HikeFlyCaptures.Run -captureDir <dossier>
// Scénario scripté par le même Frame que le jeu ; sans sauvegarde (savePath null) : état de départ propre.
namespace ChMickair.EditorTools
{
    public static class HikeFlyCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/jeu";
            Directory.CreateDirectory(dir);
            // Inventaire d'essai : la sauvegarde du joueur n'est ni lue ni écrite (v12 : même sac que les récompenses de vol).
            PlayerInventory.UseForTests(new ChMickair.Sim.Inventory());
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
            var inv = game.Inv;
            var region = boot.Region;
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            // 1. Pièce sur le sentier (vue à la 3e personne).
            var coin = NearestSpawn(game, "coin", new SN.Vector2(region.Poi("saint_aile").X, region.Poi("saint_aile").Z), 60f);
            Side(boot, coin);
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "hf_piece");

            // 2. Objets : gourde et barre près de Saint-Aile, objet de collection (étoile).
            var util = NearestSpawn(game, "utility", new SN.Vector2(region.Poi("saint_aile").X, region.Poi("saint_aile").Z), 40f);
            Side(boot, util);
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "hf_objets");

            // 3. Invite près de Lucie (Mickair Shop).
            var lucie = boot.Npcs.Positions["lucie"];
            Place(boot, new SN.Vector2(lucie.X, lucie.Z) + new SN.Vector2(0f, -2.2f), new SN.Vector2(lucie.X, lucie.Z));
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "hf_invite_pnj");

            // 4. Dialogue avec Lucie, puis achat de crampons (12 pièces ; Lucie ne vend plus de « boots » depuis v22).
            inv.Add("coin", 10);
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "hf_dialogue_lucie");
            game.DialogWindow.Perform("buy:crampons");
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "hf_achat_lucie");
            Frames(boot, Dt, new PlayInput { MenuPressed = true });

            // 5. Sac (I) : objets, matériel, collection.
            inv.Add("water", 2);
            inv.Add("bar", 1);
            inv.Add("cord", 1);
            inv.Add("edelweiss");
            inv.Add("eagle_feather");
            inv.Add("quartz");
            inv.Add("poles");
            inv.Add("coin", 3);
            Frames(boot, Dt, new PlayInput { InventoryPressed = true });
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "hf_sac");
            Frames(boot, Dt, new PlayInput { InventoryPressed = true });

            // 6. Navette : arrêt de Saint-Aile, menu des destinations.
            var stop = boot.Shuttle.Stops["saint_aile"].Pos;
            Place(boot, new SN.Vector2(stop.X, stop.Z) + new SN.Vector2(1.5f, 1.5f), new SN.Vector2(stop.X, stop.Z));
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "hf_arret_navette");
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "hf_menu_navette");
            // Départ vers le Hameau de la Brise, trajet accéléré (R).
            game.DepartShuttle("saint_aile", "port_thermique");
            Frames(boot, 2.5f, new PlayInput());
            Shot(cam, dir, "hf_minibus");
            Frames(boot, Dt, new PlayInput { TravelPressed = true });
            Frames(boot, 3.0f, new PlayInput());
            Shot(cam, dir, "hf_minibus_x4");
            Frames(boot, Dt, new PlayInput { SkipPressed = true });
            Frames(boot, 0.5f, new PlayInput());

            // 7. Téléphérique : forfait acheté chez Lucie, départ de la gare aval.
            inv.Add("cable_pass");
            var bottom = boot.Cable.Bottom;
            Place(boot, new SN.Vector2(bottom.X, bottom.Z) + new SN.Vector2(3f, 3f), new SN.Vector2(bottom.X, bottom.Z));
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "hf_gare_telepherique");
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 6.0f, new PlayInput());
            Shot(cam, dir, "hf_telepherique");
            Frames(boot, Dt, new PlayInput { SkipPressed = true });
            Frames(boot, 0.5f, new PlayInput());

            // 8. Carte (M) avec les repères, GPS (N).
            boot.Hud.ShowMap();
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "hf_carte");
            boot.Hud.CloseOverlays();
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "hf_gps");
            Debug.Log("[Ch'Mickair] Captures du Hike & Fly terminées → " + dir);
        }

        /// <summary>Position de l'objet le plus proche de `near` (à au moins `minDist` m) d'un type donné.</summary>
        static SN.Vector3 NearestSpawn(HikeFlyGame game, string kind, SN.Vector2 near, float minDist)
        {
            SN.Vector3 best = SN.Vector3.Zero;
            float bestD = float.MaxValue;
            foreach (var s in game.Objects.Spawns)
            {
                var k = ItemCatalog.Kind(s.Id);
                bool match = kind == "coin" ? k == ItemKind.Coin : kind == "utility" ? k == ItemKind.Utility : k == ItemKind.Collection;
                if (!match) continue;
                float d = SN.Vector2.Distance(new SN.Vector2(s.Pos.X, s.Pos.Z), near);
                if (d < minDist || d >= bestD) continue;
                bestD = d;
                best = s.Pos;
            }
            return best;
        }

        /// <summary>Pose le randonneur à 3 m du point, de côté (le randonneur ne masque pas l'objet à la caméra).</summary>
        static void Side(ValleyBootstrap boot, SN.Vector3 p)
        {
            var from = new SN.Vector2(p.X, p.Z) + new SN.Vector2(-3f, -4f);
            Place(boot, from, from + new SN.Vector2(1f, 0f));
        }

        /// <summary>Pose le randonneur en `from`, face à `to` (cap de la marche et de la caméra).</summary>
        static void Place(ValleyBootstrap boot, SN.Vector2 from, SN.Vector2 to)
        {
            var d = SN.Vector2.Normalize(to - from);
            float heading = Mathf.Atan2(d.X, -d.Y);
            boot.Walker.Teleport(from, heading);
            boot.Walker.StopRoute();
            SetField(boot, "_yaw", heading * Mathf.Rad2Deg);
            SetField(boot, "_pitch", -12f);
            SetField(boot, "_prevPos", boot.Walker.Position);
        }

        static void SetField(object o, string name, object value)
        {
            var f = o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null) Debug.LogError("[Ch'Mickair] Champ introuvable : " + name);
            else f.SetValue(o, value);
        }

        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, input);
        }

        /// <summary>Image du jeu (caméra principale, avec les fenêtres sur le canevas du jeu) composée avec
        /// l'interface de jeu (caméra « CameraHUD » rendue seule sur fond transparent, puis mélangée).</summary>
        static void Shot(Camera cam, string dir, string name)
        {
            // Interface et scène composées par HudCapture (caméra d'interface à l'origine : texte exact).
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
