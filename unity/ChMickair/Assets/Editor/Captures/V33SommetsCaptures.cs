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

// Captures v33 « sommets » (révisé) : le parking de chaque défi sommet, vu de loin (piste ou sentier d'accès) et de près (dalle, panneau) (avec graphismes) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33SommetsCaptures.Run -captureDir <dossier>
// Même scénario que V32ContenuCaptures : état de départ propre, sans sauvegarde.
namespace ChMickair.EditorTools
{
    public static class V33SommetsCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/v33_sommets";
            Directory.CreateDirectory(dir);
            PlayerInventory.UseForTests(new ChMickair.Sim.Inventory());
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var region = boot.Region;
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            // Par parking : « loin » — la piste ou le sentier d'accès et le parking au bout, vus de 30 m derrière l'accès ;
            // « près » — la dalle et le panneau de départ, vus de 6 m.
            foreach (var c in SummitChallenges.All())
            {
                var park = new SN.Vector2(c.StartX, c.StartZ);
                var near = NearestTrailPoint(region, park);
                var away = SN.Vector2.Normalize(near - park);
                var beyond = near + away * 30f;
                Place(boot, beyond, park);
                Frames(boot, 1.5f, new PlayInput());
                Shot(cam, dir, "v33_parking_" + c.Id + "_loin");
                var close = park - away * 6f;
                Place(boot, close, park);
                Frames(boot, 1.5f, new PlayInput());
                Shot(cam, dir, "v33_parking_" + c.Id + "_pres");
            }
            Debug.Log("[Ch'Mickair] v33 captures sommets : " + dir);
        }

        /// <summary>Point du tracé le plus proche de `p` (un sentier, une piste ou une route de la région).</summary>
        static SN.Vector2 NearestTrailPoint(RegionData region, SN.Vector2 p)
        {
            var best = p; float bd = float.MaxValue;
            foreach (var t in region.Trails)
                foreach (var q in t.Points)
                {
                    float d = SN.Vector2.Distance(q, p);
                    if (d > 0.5f && d < bd) { bd = d; best = q; }
                }
            return best;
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

        /// <summary>Image du jeu composée avec l'interface (même méthode que les autres captures du Hike &amp; Fly).</summary>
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
