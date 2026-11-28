using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v26 (sol, voile, pilote) : posé dur réussi, chute puis redressement, décrochage,
// accélérateur (bras et vario, gros plan), caméra tournée puis recentrée. Journal [v26] : état, événement, vitesses,
// décrochage, vario, vélo (monté, poussé).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V26SolCaptures.Run -captureDir <dossier absolu>
namespace ChMickair.EditorTools
{
    public static class V26SolCaptures
    {
        const float Dt = 1f / 60f;
        const int W = 1600, H = 900;
        const BindingFlags All = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(0);
            GameSettings.SetTextScaleIndex(0);
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Simple, PilotSex = PilotSex.Woman, PilotName = "Anaïs" };
            inv.UnlockBike();
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            HikeFlyGame.Install(boot, null);
            boot.ApplyEquipment(inv);
            int oldGlider = GameSettings.ViewMode(true);
            int oldHike = GameSettings.ViewMode(false);
            try { Posed(boot, dir); } catch (Exception e) { Debug.LogError("[v26] posé : " + e); }
            try { Crash(boot, dir); } catch (Exception e) { Debug.LogError("[v26] chute : " + e); }
            try { Stall(boot, dir); } catch (Exception e) { Debug.LogError("[v26] décrochage : " + e); }
            try { Accelerator(boot, dir); } catch (Exception e) { Debug.LogError("[v26] accélérateur : " + e); }
            try { Camera(boot, dir); } catch (Exception e) { Debug.LogError("[v26] caméra : " + e); }
            GameSettings.SetViewMode(true, oldGlider);
            GameSettings.SetViewMode(false, oldHike);
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] captures v26 écrites : " + dir);
        }

        // 2. Posé dur : arrivée à 1,5 m, 3 m/s vertical, sans arrondi : posé un peu dur, réussi.
        static void Posed(ValleyBootstrap boot, string dir)
        {
            boot.StartFlightForBench(1.5f, 0f);
            var pg = boot.Parapente;
            pg.Pilot.Velocity = new System.Numerics.Vector3(0f, -3f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < 10 * 60 && pg.CurrentState != Paraglider.State.Landed && pg.CurrentState != Paraglider.State.Crashed; i++)
                boot.Frame(Dt, new PlayInput());
            Frames(boot, 1.5f);
            Log("posé dur", pg);
            Shot(boot.Cam, dir, "v26_sol_pose_dur_reussi");
        }

        // 3. Chute : arrivée à 1,6 m, 7 m/s vertical : écrasé, la voile s'affale, le pilote se relève seul, puis « redresser ».
        static void Crash(ValleyBootstrap boot, string dir)
        {
            boot.StartFlightForBench(1.6f, 0f);
            var pg = boot.Parapente;
            pg.Pilot.Velocity = new System.Numerics.Vector3(0f, -7f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < 6 * 60 && pg.CurrentState != Paraglider.State.Crashed; i++) boot.Frame(Dt, new PlayInput());
            Frames(boot, 2.5f);
            Log("chute couché", pg);
            Shot(boot.Cam, dir, "v26_sol_chute_couche");
            Frames(boot, 4f);
            Log("après le relevé automatique", pg);
            Shot(boot.Cam, dir, "v26_sol_chute_releve");
            // Menu « Au sol » : « Redresser la voile » (une seule action). Vent de face 8 m/s pour pouvoir repartir ensuite.
            var oldAtmosphere = pg.Atmosphere;
            pg.Atmosphere = new HeadWind(new System.Numerics.Vector3(0f, 0f, 8f));
            LogRight(pg, "avant redressement");
            Invoke(boot, "DoGroundAction", GroundAction.Righting);
            Frames(boot, 1f);
            LogRight(pg, "1 s après « redresser »");
            Frames(boot, 3f);
            LogRight(pg, "4 s après « redresser »");
            Shot(boot.Cam, dir, "v26_sol_redressement");
            // Repartir : une seule action du menu (vent de face suffisant).
            Log("avant repartir", pg);
            Invoke(boot, "DoGroundAction", GroundAction.Relaunch);
            Frames(boot, 1.5f);
            Log("après repartir", pg);
            Shot(boot.Cam, dir, "v26_sol_repartir");
            pg.Atmosphere = oldAtmosphere;
        }

        // 4. Décrochage : frein à fond en vol, voile qui recule et se déforme.
        static void Stall(ValleyBootstrap boot, string dir)
        {
            boot.StartFlightForBench(120f, 0f);
            var pg = boot.Parapente;
            Frames(boot, 2f);
            for (int i = 0; i < 4 * 60; i++)
                boot.Frame(Dt, new PlayInput { Flight = new ChMickair.Sim.FlightInput { BrakesBothKey = true, BrakeFullKey = true } });
            Log("décrochage", pg);
            Shot(boot.Cam, dir, "v26_sol_decrochage");
            Frames(boot, 1f);
        }

        // 5. Accélérateur : bras sur les commandes (gros plan avant et pendant), vario de sellette à jour.
        static void Accelerator(ValleyBootstrap boot, string dir)
        {
            boot.StartFlightForBench(120f, 0f);
            var pg = boot.Parapente;
            Frames(boot, 2f);
            CloseUp(boot, dir, "v26_sol_accelerateur_repos", 3.2f, 70f);
            for (int i = 0; i < 2 * 60; i++)
                boot.Frame(Dt, new PlayInput { Flight = new ChMickair.Sim.FlightInput { SpeedbarKey = true } });
            Log("accélérateur à fond", pg);
            Shot(boot.Cam, dir, "v26_sol_accelerateur");
            CloseUp(boot, dir, "v26_sol_accelerateur_gros_plan", 3.2f, 70f);
            Frames(boot, 1f);
        }

        // 6. Caméra : clic droit et glisser (souris) tournent la caméra de poursuite autour du pilote ; F la recentre.
        static void Camera(ValleyBootstrap boot, string dir)
        {
            boot.StartFlightForBench(120f, 0f);
            Frames(boot, 1f);
            for (int i = 0; i < 20; i++)
                boot.Frame(Dt, new PlayInput { Look = true, MouseDelta = new Vector2(-45f, 8f) });
            Frames(boot, 0.2f);
            Log("caméra tournée (en vol)", boot.Parapente);
            Shot(boot.Cam, dir, "v26_sol_camera_tournee");
            boot.Frame(Dt, new PlayInput { RecentrePressed = true });
            Frames(boot, 1.5f);
            Shot(boot.Cam, dir, "v26_sol_camera_recentree");
        }

        // Gros plan : caméra d'orbite à `dist` m du pilote, à `yawOffsetDeg` de son cap, un peu au-dessus.
        static void CloseUp(ValleyBootstrap boot, string dir, string name, float dist, float yawOffsetDeg)
        {
            GameSettings.SetViewMode(true, 2);
            float heading = boot.Parapente.HeadingDeg;
            SetField(boot, "_gDist", dist);
            SetField(boot, "_gYaw", heading + yawOffsetDeg);
            SetField(boot, "_gPitch", -8f);
            Frames(boot, 0.15f);
            Shot(boot.Cam, dir, name);
            GameSettings.SetViewMode(true, 1);
        }

        /// <summary>Vent uniforme (capture seulement).</summary>
        sealed class HeadWind : Atmosphere
        {
            readonly System.Numerics.Vector3 _wind;
            public HeadWind(System.Numerics.Vector3 wind) { _wind = wind; }
            public override System.Numerics.Vector3 WindAt(System.Numerics.Vector3 worldPos, float timeS) => _wind;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Log(string what, Paraglider pg)
        {
            Debug.Log("[v26] " + what + " : état " + pg.CurrentState + ", événement « " + pg.EventText + " », toucher "
                      + pg.TouchdownVz.ToString("0.00") + " m/s vertical, " + pg.TouchdownSpeed.ToString("0.00") + " m/s sol, décroché "
                      + pg.Stalled + ", vario " + pg.Vario.ToString("0.0") + " m/s, accélérateur " + pg.Speedbar.ToString("0.00"));
        }

        static void LogRight(Paraglider pg, string what)
        {
            Debug.Log("[v26] " + what + " : état " + pg.CurrentState + ", remise à faire " + pg.CanopyNeedsRighting + ", à l'endroit "
                      + pg.CanopyUpright + ", face au vent " + pg.CanopyFacingWind + ", remise en cours " + pg.RightingProgress.ToString("0.00")
                      + ", voile au sol " + pg.CanopyDown + ", affaissement " + pg.CollapsedFraction.ToString("0.00") + ", rangement "
                      + pg.Stowage + ", vent " + pg.Atmosphere.WindAt(pg.ToWorld(pg.Canopy.Position), (float)pg.TimeS).ToString() + ", menu " );
        }

        static void Log(string what, ChMickair.Sim.Walker w)
        {
            Debug.Log("[v26] " + what + " : vélo monté " + w.Riding + ", poussé " + w.Pushing + ", vitesse " + w.Speed.ToString("0.00") + " m/s");
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void Invoke(object o, string method, params object[] args)
        {
            o.GetType().GetMethod(method, All)?.Invoke(o, args);
        }

        static void SetField(object o, string field, object value)
        {
            o.GetType().GetField(field, All)?.SetValue(o, value);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
