using System;
using System.IO;
using System.Linq;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v29 (navette à la demande, caméra des véhicules, téléphérique) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V29Captures.Run -captureDir <dossier>
// Navette : arrêt de Saint-Aile, départ (minibus garé à l'arrêt), trajet en route (caméra qui suit le minibus), arrivée.
// Téléphérique : embarquement à la gare aval, cabine en montée (caméra extérieure qui suit la cabine).
namespace ChMickair.EditorTools
{
    public static class V29Captures
    {
        const float Dt = 1f / 60f;
        static string _dir;
        static int _w, _h;

        public static void Run()
        {
            _w = ArgInt("-captureW", 1280);
            _h = ArgInt("-captureH", 720);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../scratchpad/v29"));
            Directory.CreateDirectory(_dir);

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v29.json"));
            boot.ApplyEquipment(inv);
            var cam = boot.Cam;
            // (la carte et les réglages n'interviennent pas ici)

            var stop = boot.Shuttle.Stops["saint_aile"].Pos;
            boot.Walker.Teleport(SimMath.XZ(stop));
            Frames(boot, 1.0f);
            Shot(cam, "v29_arret_saint_aile");

            // Navette : le minibus est garé à Saint-Aile, le premier trajet est offert ; on le voit rouler.
            game.DepartShuttle("saint_aile", "port_thermique");
            Frames(boot, 2.0f);
            Shot(cam, "v29_navette_1_depart");
            Frames(boot, 12.0f);
            Shot(cam, "v29_navette_2_route");
            Frames(boot, 12.0f);
            Shot(cam, "v29_navette_3_route");
            Debug.Log("[Ch'Mickair] v29 navette : walker " + boot.Walker.Position + " suit " + boot.Walker.IsFollowing);

            // Téléphérique : forfait, gare aval, embarquement, cabine en montée.
            inv.Add("cable_pass");
            var bottom = boot.Cable.Bottom;
            boot.Walker.Teleport(new SN.Vector2(bottom.X, bottom.Z) + new SN.Vector2(3f, 3f));
            Frames(boot, 0.5f);
            boot.Cable.Board(true);
            float guard = 0f;
            while (!boot.Cable.Riding && guard < 90f) { Frames(boot, 0.5f); guard += 0.5f; }
            Frames(boot, 2.0f);
            Shot(cam, "v29_cabine_1");
            Frames(boot, 10.0f);
            Shot(cam, "v29_cabine_2");
            Debug.Log("[Ch'Mickair] v29 cabine : riding " + boot.Cable.Riding + ", reste " + boot.Cable.RideRemainingS + " s");

            // La cabine va à l'arrivée (Entrée) : le scénario de navette commence à pied.
            Frames(boot, Dt, new PlayInput { SkipPressed = true });
            float g2 = 0f;
            while (boot.Cable.Busy && g2 < 60f) { Frames(boot, 0.5f); g2 += 0.5f; }
            Frames(boot, 0.5f);
            // Navette à la demande : le minibus est en Saint-Aile ; un joueur au hameau des Granges l'attend.
            var granges = boot.Shuttle.Stops["granges"].Pos;
            boot.Walker.Teleport(SimMath.XZ(granges));
            Frames(boot, 0.5f);
            Debug.Log("[Ch'Mickair] v29 statut Granges : " + game.ShuttleStatusText("granges"));
            bool asked = game.DepartShuttle("granges", "saint_aile");
            Frames(boot, 0.5f);
            Debug.Log("[Ch'Mickair] v29 attente : demandé " + asked + ", travelling " + game.Travelling + ", invite « " + game.Prompt() + " »");
            Shot(cam, "v29_attente_granges");
            // Accélération R ×16 (deux appuis), jusqu'à la montée (le minibus arrive, le trajet commence).
            Frames(boot, Dt, new PlayInput { TravelPressed = true });
            Frames(boot, Dt, new PlayInput { TravelPressed = true });
            float wait = 0f;
            while (!boot.Walker.IsFollowing && wait < 600f) { Frames(boot, 0.5f); wait += 0.5f; }
            Debug.Log("[Ch'Mickair] v29 montée après " + wait + " s : suit " + boot.Walker.IsFollowing + ", vitesse véhicule " + boot.Walker.VehicleSpeed);
            Frames(boot, 8.0f);
            Shot(cam, "v29_navette_granges_route");
            Debug.Log("[Ch'Mickair] v29 invite en route : « " + game.Prompt() + " » ; ligne : " + boot.Walker.VehicleRemainingS + " s restantes");
            // Entrée : arrivée tout de suite, le minibus est garé à l'arrêt d'arrivée.
            Frames(boot, Dt, new PlayInput { SkipPressed = true });
            Frames(boot, 0.5f);
            Debug.Log("[Ch'Mickair] v29 arrivée : travelling " + game.Travelling + ", statut Saint-Aile : " + game.ShuttleStatusText("saint_aile"));
            Debug.Log("[Ch'Mickair] Captures v29 terminées → " + _dir);
        }

        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Backpack };
            var rescue = ShopCatalog.Of(ShopSlot.Rescue).First(a => a.Id != ShopCatalog.DefaultRescue).Id;
            string[] items = { "wing_niko_ecole_m_origine", "harness_light_gris", "jacket_alpin_rouge", "helmet_pro_bleu", "gloves_cuir_noir", rescue };
            foreach (var id in items) inv.Articles.Add(id);
            inv.Equip("wing_niko_ecole_m_origine");
            inv.Equip("harness_light_gris");
            inv.Equip("jacket_alpin_rouge");
            inv.Equip("helmet_pro_bleu");
            inv.Equip(rescue);
            return inv;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        /// <summary>Une image avec une entrée donnée (R, Entrée…).</summary>
        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, i == 0 ? input : new PlayInput());
        }

        static void Shot(Camera cam, string name)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            string path = Path.Combine(_dir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] Capture " + path);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        static int ArgInt(string name, int fallback)
        {
            var v = Arg(name);
            return v != null && int.TryParse(v, out var n) ? n : fallback;
        }
    }
}
