using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v12 (repère de la carte et du GPS, balise 3D, pièces sur la carte, récompense de vol, étapes de remise et
// de relevé de la voile) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.GuideCaptures.Run -captureDir <dossier absolu>
// (avec GPU, sans --nographics). Images 1600×900 : v12_*.png. Inventaire d'essai : la sauvegarde n'est pas touchée.
namespace ChMickair.EditorTools
{
    public static class GuideCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/v12";
            Directory.CreateDirectory(dir);
            PlayerInventory.UseForTests(new Inventory());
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
            var region = boot.Region;
            var inv = PlayerInventory.Shared;
            inv.Add("coin", 12);
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            var saint = region.Poi("saint_aile");
            var alpages = region.Poi("deco_alpages");
            var pic = region.Poi("pic_cumulus");

            // 1. Carte : repère posé sur le décollage des Alpages (clic), fiche avec la ligne du repère.
            Place(boot, new SN.Vector2(saint.X, saint.Z), new SN.Vector2(alpages.X, alpages.Z));
            boot.Target.Set(alpages.X, alpages.Z);
            boot.Hud.ShowMap();
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v12_carte_repere");
            boot.Hud.CloseOverlays();
            Frames(boot, 0.3f, new PlayInput());

            // 2. GPS à pied : repère à 3,5 km, bandeau (flèche, distance, dénivelé), balise au loin.
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v12_gps_pied");

            // 3. Balise 3D à pied, en prairie : à 250 m de Saint-Aile, face au repère (3,2 km).
            var near = Toward(new SN.Vector2(saint.X, saint.Z), new SN.Vector2(alpages.X, alpages.Z), 250f);
            Place(boot, near, new SN.Vector2(alpages.X, alpages.Z));
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v12_balise_pied");

            // 4. Pièces : randonneur sur le sentier, à côté d'une pièce ; repère posé, carte et GPS montrent les pièces proches.
            var from = new SN.Vector2(saint.X, saint.Z);
            var target = Toward(from, new SN.Vector2(alpages.X, alpages.Z), 900f);
            var coin = NearestCoin(game, target);
            Place(boot, new SN.Vector2(coin.Pos.X, coin.Pos.Z) + new SN.Vector2(-3f, -4f), new SN.Vector2(coin.Pos.X, coin.Pos.Z));
            boot.Target.Set(alpages.X, alpages.Z);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v12_pieces_gps");
            boot.Hud.ShowMap();
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v12_pieces_carte");
            boot.Hud.CloseOverlays();
            Frames(boot, 0.3f, new PlayInput());

            // 5. Vol : repère atteignable (finesse requise sous la finesse actuelle, cible plus bas), balise en vol,
            // puis repère trop loin (cible lointaine et plus basse, vol bas).
            var launch = new SN.Vector2(saint.X, saint.Z);
            var atterro = region.Poi("atterro_saint_aile");
            Place(boot, launch, new SN.Vector2(atterro.X, atterro.Z));
            boot.Target.Set(atterro.X, atterro.Z);
            boot.StartFlightForBench(520f, Heading(launch, new SN.Vector2(atterro.X, atterro.Z)));
            Frames(boot, 2.0f, new PlayInput());
            Shot(cam, dir, "v12_gps_vol_atteignable");
            boot.Hud.Message("", 0.1f);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v12_balise_vol");

            var port = region.Poi("port_thermique");
            boot.Target.Set(port.X, port.Z);
            boot.StartFlightForBench(250f, Heading(launch, new SN.Vector2(port.X, port.Z)));
            Frames(boot, 2.0f, new PlayInput());
            Shot(cam, dir, "v12_gps_vol_trop_loin");

            // Récompense de vol : 5 km parcourus (mesure d'essai) → pièce, message.
            boot.Rewards.AddFlightDistanceForTests(5000f);
            Frames(boot, 0.2f, new PlayInput());
            Shot(cam, dir, "v12_recompense_vol");
            Frames(boot, 6.0f, new PlayInput());
            boot.Target.Clear();

            // 6. Étapes de remise et de relevé : crash, voile retournée, remise au frein, relevé, départ ou rangement.
            Frames(boot, 1f, new PlayInput());
            var pg = boot.Parapente;
            var spot = new SN.Vector2(alpages.X, alpages.Z);
            Place(boot, spot, spot + new SN.Vector2(1f, 0f));
            boot.StartFlightForBench(3f, 0f);
            Frames(boot, 0.2f, new PlayInput());
            pg.Pilot.Velocity = new SN.Vector3(0f, -9f, 0f);
            pg.Canopy.Velocity = new SN.Vector3(0f, -9f, 0f);
            RunUntil(boot, () => pg.CurrentState == Paraglider.State.Crashed, 12f);
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "v12_etapes_1_crash");
            RunUntil(boot, () => pg.LyingFraction >= 0.99f && pg.CanopyDown, 10f);
            Frames(boot, 0.5f, new PlayInput());
            TurnAboutCarabiners(pg, SN.Quaternion.CreateFromAxisAngle(SN.Vector3.UnitX, Mathf.PI));
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "v12_etapes_2_voile_envers");
            var brake = new PlayInput { Flight = new FlightInput { BrakeLeftAxis = 0.6f, BrakeRightAxis = 0.6f } };
            RunUntil(boot, () => pg.RightingProgress >= 0.5f, 6f, brake);
            Shot(cam, dir, "v12_etapes_3_remise");
            RunUntil(boot, () => !pg.CanopyNeedsRighting && pg.RightingProgress <= 0f, 8f, brake);
            Frames(boot, 0.4f, new PlayInput());
            Shot(cam, dir, "v12_etapes_4_voile_remise");
            var up = new PlayInput { Flight = new FlightInput { MoveForward = 1f } };
            RunUntil(boot, () => pg.CurrentState == Paraglider.State.Landed, 8f, up);
            Frames(boot, 0.8f, new PlayInput());
            Shot(cam, dir, "v12_etapes_5_debout");
            Debug.Log("[Ch'Mickair] Captures v12 écrites dans " + Path.GetFullPath(dir));
        }

        /// <summary>Point à `dist` m de `from`, en direction de `to` (en sim : x, z).</summary>
        static SN.Vector2 Toward(SN.Vector2 from, SN.Vector2 to, float dist)
        {
            var d = to - from;
            if (d.Length() < 1e-3f) return from;
            return from + SN.Vector2.Normalize(d) * dist;
        }

        /// <summary>La pièce la plus proche de `near` (parmi les pièces de sentier et de lieux).</summary>
        static ItemSpawn NearestCoin(HikeFlyGame game, SN.Vector2 near)
        {
            ItemSpawn best = null;
            float bestD = float.MaxValue;
            foreach (var s in game.Objects.Spawns)
            {
                if (s.Id != "coin") continue;
                float d = SN.Vector2.Distance(new SN.Vector2(s.Pos.X, s.Pos.Z), near);
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        static float Heading(SN.Vector2 from, SN.Vector2 to)
        {
            var d = to - from;
            return Mathf.Atan2(d.X, -d.Y) * Mathf.Rad2Deg;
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

        /// <summary>Retourne la voile autour des mousquetons (dessous dessus), comme une voile posée à l'envers.</summary>
        static void TurnAboutCarabiners(Paraglider sim, SN.Quaternion turn)
        {
            var c = sim.Pilot.ToWorld(new SN.Vector3(0f, 0.42f, 0f));
            var local = SN.Vector3.Transform(c - sim.Canopy.Position, SN.Quaternion.Conjugate(sim.Canopy.Orientation));
            sim.Canopy.Orientation = SN.Quaternion.Normalize(turn * sim.Canopy.Orientation);
            sim.Canopy.Position = c - SN.Vector3.Transform(local, sim.Canopy.Orientation);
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

        /// <summary>Fait avancer le jeu (image par image, entrées constantes) jusqu'à `done`, au plus `maxS` secondes.</summary>
        static void RunUntil(ValleyBootstrap boot, System.Func<bool> done, float maxS, PlayInput? input = null)
        {
            float t = 0f;
            var inp = input ?? new PlayInput();
            while (!done() && t < maxS)
            {
                boot.Frame(Dt, inp);
                t += Dt;
            }
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] capture " + name);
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
