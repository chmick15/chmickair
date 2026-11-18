using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures de la boutique de vol libre (Saint-Aile) et de l'équipement :
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.ShopCaptures.Run -captureDir <dossier>
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.ShopCaptures.Flights -captureDir <dossier>
// Run : boutique extérieure, vendeur, dialogue, fenêtre (chaque catégorie), coloris, pilote à pied avec le nouvel
// équipement. Flights : chaque voile en vol (poursuite, virage). Inventaire d'essai, sauvegarde temporaire :
// la sauvegarde du joueur n'est jamais écrite.
namespace ChMickair.EditorTools
{
    public static class ShopCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        /// <summary>Inventaire d'essai : 150 pièces, école et veste alpine possédées, gants cuir possédés.</summary>
        static Inventory TestInventory(string worn = null)
        {
            var inv = new Inventory { Coins = 150 };
            inv.Articles.Add("wing_niko_ecole_m_origine");
            inv.Articles.Add("jacket_alpin_rouge");
            inv.Articles.Add("gloves_cuir_noir");
            if (worn != null)
            {
                inv.Articles.Add(worn);
                inv.Equip(worn);
            }
            return inv;
        }

        static string SaveTemp() => Path.Combine(Application.temporaryCachePath, "progress_capture.json");

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/boutique";
            Directory.CreateDirectory(dir);
            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, SaveTemp());
            var cam = boot.Cam;
            var region = boot.Region;
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            // Théo et sa boutique (abri des personnages, enseigne).
            var hut = boot.Layout.Buildings.Find(b => b.Group == "vendeur");
            var front = Front(hut, 8f);
            var centre = new SN.Vector2(hut.Pos.X, hut.Pos.Z);
            Place(boot, front, centre);
            Frames(boot, 1.2f, new PlayInput());
            Shot(cam, dir, "boutique_01_exterieur");

            // Invite près de Théo, puis dialogue (E) : « Voir la boutique ».
            var theo = boot.Npcs.Positions["vendeur"];
            Place(boot, new SN.Vector2(theo.X, theo.Z) + new SN.Vector2(0f, -2.2f), new SN.Vector2(theo.X, theo.Z));
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "boutique_02_vendeur_invite");
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "boutique_03_dialogue");

            // Boutique : voiles (école, puis cross), vestes, casques, gants.
            game.OpenShop();
            Frames(boot, 0.5f, new PlayInput());
            game.ShopWindow.Select("wing_niko_ecole_m_origine");
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "boutique_04_voiles_ecole");
            game.ShopWindow.Select("wing_piej_cross_m_origine");
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "boutique_05_voiles_cross");
            game.ShopWindow.SelectSlot(ShopSlot.Jacket);
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "boutique_06_vestes");
            game.ShopWindow.SelectSlot(ShopSlot.Helmet);
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "boutique_07_casques");
            game.ShopWindow.SelectSlot(ShopSlot.Gloves);
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "boutique_08_gants");

            // Choix de couleur : la veste alpine, coloris rouge (aperçu sur le randonneur, fiche à jour).
            game.ShopWindow.SelectSlot(ShopSlot.Jacket);
            game.ShopWindow.Select("jacket_alpin_rouge");
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "boutique_09_coloris");

            // Achat (veste de vol imperméable, 28 pièces), équipement : veste, casque et gants nouveaux, voile mini.
            game.ShopWindow.Select("jacket_pro_bleu");
            game.ShopWindow.Buy();
            game.ShopWindow.Select("helmet_pro_bleu");
            game.ShopWindow.Buy();
            game.ShopWindow.Equip();
            game.ShopWindow.Select("gloves_thermo_noir");
            game.ShopWindow.Buy();
            game.ShopWindow.Equip();
            game.ShopWindow.Select("jacket_alpin_rouge");
            game.ShopWindow.Equip();
            Frames(boot, 0.3f, new PlayInput());
            Debug.Log("[Ch'Mickair] équipement (veste, casque, gants) : voile simulée " + boot.Parapente.Spec.Model + ", voile équipée " + inv.Worn(ShopSlot.Wing));

            // Changement de voile à pied (voile rangée) : la voile simulée prend la géométrie de la mini-voile.
            inv.Coins += 200;
            game.ShopWindow.Select("wing_nanard_mini_m_origine");
            game.ShopWindow.Buy();
            game.ShopWindow.Equip();
            Frames(boot, 0.3f, new PlayInput());
            Debug.Log("[Ch'Mickair] après équipement de la mini : voile simulée " + boot.Parapente.Spec.Model + " (" + boot.Parapente.Spec.Size + "), " +
                      "surface " + boot.Parapente.Spec.FlatArea.ToString("F1") + " m², voile équipée " + inv.Worn(ShopSlot.Wing) + ", rangée " + (boot.Parapente.Stowage == ChMickair.Sim.Paraglider.WingStowage.Packed));
            game.CloseWindow();
            Frames(boot, 0.5f, new PlayInput());

            // Pilote à pied avec l'équipement choisi (3e personne, près de Saint-Aile).
            var pilot = new SN.Vector2(region.Poi("saint_aile").X, region.Poi("saint_aile").Z);
            Place(boot, pilot + new SN.Vector2(-3.2f, -2.4f), pilot + new SN.Vector2(0f, 0.4f));
            Frames(boot, 1.2f, new PlayInput());
            Shot(cam, dir, "boutique_10_pilote_equipement");
            Debug.Log("[Ch'Mickair] Captures de la boutique terminées → " + dir);
        }

        /// <summary>Vols : une voile par passage (scène rechargée, voile équipée), poursuite puis virage à 30 %.</summary>
        public static void Flights()
        {
            string dir = Arg("-captureDir") ?? "Captures/boutique";
            Directory.CreateDirectory(dir);
            string[] wings = { "wing_niko_bio_s_origine", "wing_niko_ecole_m_origine", "wing_piej_cross_m_origine", "wing_nanard_mini_m_origine" };
            foreach (var w in wings)
            {
                var inv = TestInventory(w);
                PlayerInventory.UseForTests(inv);
                EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
                var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
                boot.EnsureInit();
                var cam = boot.Cam;
                GameSettings.SetViewMode(true, 1);   // poursuite
                boot.StartFlightForBench(60f, 0f);
                Frames(boot, 6f, new PlayInput());
                Shot(cam, dir, "vol_" + w.Substring(5) + "_poursuite");
                Frames(boot, 3f, new PlayInput { Flight = new FlightInput { BrakeRightAxis = 0.3f } });
                Shot(cam, dir, "vol_" + w.Substring(5) + "_virage_30");
                Debug.Log($"[Ch'Mickair] vol {w} : vitesse {boot.Parapente.Airspeed * 3.6f:F1} km/h, chute {-boot.Parapente.Vario:F2} m/s");
            }
            Debug.Log("[Ch'Mickair] Captures des vols terminées → " + dir);
        }

        /// <summary>Point du sol devant la façade de l'abri (repère de la simulation : −z local = façade).</summary>
        static SN.Vector2 Front(Building b, float dist)
        {
            var dir = new SN.Vector2(-Mathf.Sin(b.Yaw), -Mathf.Cos(b.Yaw));
            return new SN.Vector2(b.Pos.X, b.Pos.Z) + dir * dist;
        }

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
            var f = o.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f == null) Debug.LogError("[Ch'Mickair] Champ introuvable : " + name);
            else f.SetValue(o, value);
        }

        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, input);
        }

        static void Shot(Camera cam, string dir, string name)
        {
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
