using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures du secours (retours de vol 14/12) : coupole en gonflage, en descente (de dessus, de côté, de dessous), posée
// affaissée au sol, puis après le remballage (voile principale étalée près du pilote, suspentes normales).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33SecoursCaptures.Run -captureDir <dossier> -captureTag avant|apres
// Rendu GPU requis (sans --nographics). Sortie : <tag>_<phase>_<vue>.png, 1600 × 900.
namespace ChMickair.EditorTools
{
    public static class V33SecoursCaptures
    {
        const float SimDt = 1f / 120f, FrameDt = 1f / 60f;
        static Camera _cam;
        static string _dir, _p;

        public static void Run()
        {
            _dir = ParagliderCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_secours"));
            _p = (ParagliderCaptures.Arg("-captureTag") ?? "apres") + "_";
            Directory.CreateDirectory(_dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();
            var camGo = new GameObject("CaptureCam");
            _cam = camGo.AddComponent<Camera>();
            _cam.nearClipPlane = 0.02f;
            _cam.farClipPlane = 1500f;
            _cam.enabled = false;
            var hf = Heightfield.FromArrays(-2000f, -2000f, 25f, 161, new float[161 * 161]);
            var sim = new Paraglider(WingSpec.BiosS(), hf, new Atmosphere());
            var view = ParagliderView.Create(null, sim);
            view.GroundHeight = (x, z) => 0f;
            // Un point de départ loin de l'origine : c'est là que l'ancienne pose (repère monde) envoyait la voile au loin.
            sim.StartInFlight(new SN.Vector3(1200f, 90f, -800f), 0.6f);
            sim.Rescue.Equipped = true;
            for (int i = 0; i < 60; i++) Tick(sim, view);
            sim.DeployRescue();
            RunFor(sim, view, 1.9f);
            Views("gonflage", 5f);
            RunFor(sim, view, 5f);
            Views("descente", 9f);
            for (int i = 0; i < 120 * 90 && sim.CurrentState == Paraglider.State.Rescue; i++) { sim.Step(SimDt); if (i % 2 == 0) Sync(sim, view); }
            RunFor(sim, view, 3f);
            Views("pose", 6f);
            sim.RepackRescue();
            RunFor(sim, view, 2f);
            Views("remballe", 7f);
            float d = (sim.CanopyWorldPosition() - sim.PilotWorldPosition()).Length();
            Debug.Log("[Ch'Mickair] V33 secours : distance pilote-voile apres remballage = " + d.ToString("0.0") + " m, lignes secours "
                      + (view.RescueDome != null ? view.RescueDome.LineLengthM.ToString("0.0") : "-") + " m");
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(view.gameObject);
        }

        static void Sync(Paraglider sim, ParagliderView v)
        {
            v.SyncFromSim();
            v.StepTime = FrameDt;
            v.Refresh();
        }

        static void Tick(Paraglider sim, ParagliderView v)
        {
            sim.Step(SimDt);
            sim.Step(SimDt);
            Sync(sim, v);
        }

        static void RunFor(Paraglider sim, ParagliderView v, float s)
        {
            for (int i = 0; i < (int)(s / FrameDt); i++) Tick(sim, v);
        }

        static void Views(string phase, float dist)
        {
            var c = ViewCentre;
            Shot(c + new Vector3(0.7f, 0.35f, -0.7f).normalized * dist, c, 40f, phase + "_3q");
            Shot(c + new Vector3(0f, 0.9f, -0.45f).normalized * dist, c, 40f, phase + "_dessus");
            Shot(c + new Vector3(0.1f, -0.25f, -1f).normalized * dist, c, 40f, phase + "_dessous");
        }

        static Vector3 ViewCentre
        {
            get
            {
                var v = Object.FindFirstObjectByType<ParagliderView>();
                var p = v.transform.position;
                return p + Vector3.up * (v.Sim.CurrentState == Paraglider.State.Rescue ? 2.2f : 1f);
            }
        }

        static ParagliderView ParagliderView_Current => Object.FindFirstObjectByType<ParagliderView>();

        static void Shot(Vector3 pos, Vector3 look, float fov, string name)
        {
            _cam.transform.position = pos;
            _cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            _cam.fieldOfView = fov;
            ParagliderCaptures.Render(_cam, _dir, _p + name);
        }
    }
}
