using System.IO;
using ChMickair.Game;
using ChMickair.Game.Glider;
using ChMickair.Game.Play;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v15 : site de soaring « Crête du Soaring » (dune E–O, vent de nord, préréglage « soaring »).
// 1. depuis le décollage : vue vers l'atterrissage (manche à air) et vue le long de la crête (est) ;
// 2. en vol le long de la crête : un parapente (Niko Bio S) piloté comme dans le test SoaringTests,
//    3 vues (suivi arrière-latéral) à 20 s, 40 s et 60 s.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V15Captures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V15Captures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/jeu";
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
            var cam = boot.Cam;
            var region = boot.Region;
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            var tk = region.Poi("deco_soaring");
            var ld = region.Poi("atterro_soaring");

            // 1. Depuis le décollage (sur la face nord, cap nord) : vallée et manche à air, puis la crête vers l'est.
            Place(boot, new SN.Vector2(tk.X, tk.Z + 14f), new SN.Vector2(ld.X, ld.Z));
            SetField(boot, "_pitch", -22f);
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v15_soaring_1_decollage_vers_atterrissage");
            Place(boot, new SN.Vector2(tk.X, tk.Z + 14f), new SN.Vector2(tk.X + 300f, tk.Z));
            SetField(boot, "_pitch", -10f);
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v15_soaring_2_decollage_crete_est");

            // 2. En vol : parapente sur la face au vent, trois instants du vol le long de la crête.
            var weather = new ChMickair.Sim.Weather(region, WeatherPreset.ById("soaring"), 1) { Dynamic = false };
            var hf = region.Hf;
            var sim = new Paraglider(WingSpec.BiosS(), hf, weather) { PilotMass = 85f - WingSpec.BiosS().CanopyMass, LakeLevel = region.LakeLevel };
            float x0 = SoaringDune.CenterX - 300f, z0 = SoaringDune.CenterZ - 80f;
            sim.StartInFlight(new SN.Vector3(x0, hf.HeightAt(x0, z0) + 80f, z0), 90f);
            var view = ParagliderView.Create(null, sim);
            view.GroundHeight = (x, z) => hf.HeightAt(x, z);
            int step = 0;
            float[] shotAt = { 20f, 40f, 60f };
            string[] names = { "v15_soaring_3_vol_crete_20s", "v15_soaring_4_vol_crete_40s", "v15_soaring_5_vol_crete_60s" };
            int next = 0;
            float ridgeTargetZ = SoaringDune.CenterZ - 80f;
            float xMin = SoaringDune.CenterX - 450f, xMax = SoaringDune.CenterX + 450f;
            int dir2 = 1;
            while (next < shotAt.Length)
            {
                // Pilote automatique : même loi que SoaringTests.RidgePilot (vitesse air = vitesse sol − vent, freins seuls).
                SN.Vector3 p = sim.PilotWorldPosition();
                if (dir2 > 0 && p.X > xMax) dir2 = -1;
                if (dir2 < 0 && p.X < xMin) dir2 = 1;
                float ez = p.Z - ridgeTargetZ;
                SN.Vector3 wind = weather.WindAt(p);
                float gx = dir2 * 4f, gz = -Mathf.Clamp(0.3f * ez, -3f, 3f);
                float ax = gx - wind.X, az = gz - wind.Z;
                float want = Mathf.Atan2(ax, -az) * Mathf.Rad2Deg;
                float err = Mathf.Repeat(want - sim.CanopyHeadingDeg + 180f, 360f) - 180f;
                float f = Mathf.Clamp01(Mathf.Abs(err) / 30f) * 0.3f;
                sim.CmdBrakeRight = err > 0f ? f : 0f;
                sim.CmdBrakeLeft = err < 0f ? f : 0f;
                for (int k = 0; k < 2; k++) { weather.Step(1f / 120f); sim.Step(1f / 120f); }
                step += 2;
                // Synchronisation comme en jeu (LateUpdate → SyncFromSim) : pilote, voile et suspentes suivent la simulation.
                view.SyncFromSim();
                view.StepTime = 1f / 60f;   // une itération = deux pas de 1/120 s : le tissu de la voile avance comme en jeu
                view.Refresh();
                float t = step / 120f;
                if (t >= shotAt[next])
                {
                    // Caméra au nord-ouest du pilote (repère Unity : z = −z simulation), à 40 m, 13 m au-dessus :
                    // le parapente se détache sur la face au vent, sans que la crête ne masque la vue.
                    Vector3 root = Conv.ToUnity(p);
                    cam.transform.position = root + new Vector3(-22f, 13f, 34f);
                    cam.transform.rotation = Quaternion.LookRotation(root + new Vector3(0f, 4f, 0f) - cam.transform.position, Vector3.up);
                    cam.fieldOfView = 42f;
                    ParagliderCaptures.Render(cam, dir, names[next]);
                    next++;
                }
            }
            Object.DestroyImmediate(view.gameObject);
            Debug.Log("[Ch'Mickair] Captures v15 écrites dans " + Path.GetFullPath(dir));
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
