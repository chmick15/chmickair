using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Captures v32 (lot JIMENA) : pilote Homme, Femme, Jimena Julez et Homme en sellette de course, à pied et en vol, de face, de
// trois quarts, de profil et de dos. Compte aussi les triangles du pilote (pièces actives) dans le journal.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V32PilotCaptures.Run -captureDir <dossier> -captureTag avant|apres
//   … [-captureOnly homme|femme|nell|race]
// Rendu GPU requis (sans --nographics). Sortie : <tag>_<pilote>_<vue>.png, 1600 × 900.
namespace ChMickair.EditorTools
{
    public static class V32PilotCaptures
    {
        const int W = 1600, H = 900;

        struct Variant
        {
            public string Id;
            public System.Func<Inventory> Make;
        }

        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir")
                         ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v32_nell"));
            string tag = ParagliderCaptures.Arg("-captureTag") ?? "apres";
            string only = ParagliderCaptures.Arg("-captureOnly");
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();

            var camGo = new GameObject("CaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 500f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;

            var sim = GliderSimAdapter.CreateDisplayGlider();
            var root = new GameObject("V32Root").transform;
            var variants = new[]
            {
                new Variant { Id = "homme", Make = () => new Inventory { PilotSex = PilotSex.Man } },
                new Variant { Id = "femme", Make = () => new Inventory { PilotSex = PilotSex.Woman } },
                new Variant { Id = "nell", Make = Jimena },
                new Variant { Id = "race", Make = Race },
            };
            foreach (var v in variants)
            {
                if (only != null && only != v.Id) continue;
                var inv = v.Make();
                GearLook.Apply(inv);
                var view = ParagliderView.Create(root, sim);
                string p = tag + "_" + v.Id + "_";
                Shots(view, cam, dir, p, v.Id);
                Debug.Log("[Ch'Mickair] V32 triangles " + tag + " " + v.Id + " : " + Tris(view.Pilot.transform) + " (pose active)");
                Debug.Log("[Ch'Mickair] V32 triangles LOD loin " + tag + " " + v.Id + " : " + Tris(view.Pilot.transform, true) + " (sans yeux ni mèches)");
                Object.DestroyImmediate(view.gameObject);
            }
            Object.DestroyImmediate(root.gameObject);
            Object.DestroyImmediate(camGo);
            Debug.Log("[Ch'Mickair] Captures v32 → " + dir);
        }

        static Inventory Jimena()
        {
            var inv = new Inventory();
            SpecialPilot.Unlock(inv);
            SpecialPilot.Choose(inv, true);
            return inv;
        }

        static Inventory Race()
        {
            var inv = new Inventory { PilotSex = PilotSex.Man };
            inv.GrantArticle("harness_race_noir");
            inv.Equip("harness_race_noir");
            return inv;
        }

        static void Shots(ParagliderView view, Camera cam, string dir, string p, string id)
        {
            // Au sol, debout (pieds à 0 m du monde, racine à 0,95 m) : face, trois quarts, profil, dos, marche.
            var stand = new Vector3(0f, 0.95f, 0f);
            view.transform.SetPositionAndRotation(stand, Quaternion.identity);
            view.UseRestCanopy = true;
            view.Pose = new GliderPose { Standing = true, WingLaidOut = true };
            Gait(view, 0f, 0f);
            Debug.Log("[Ch'Mickair] V32 triangles debout " + id + " : " + Tris(view.Pilot.transform));
            Portrait(view, cam, dir, p + "visage_face", 0f);
            Portrait(view, cam, dir, p + "visage_3q", 40f);
            Frame(cam, root: stand, off: new Vector3(0f, 0.1f, 3.0f), look: stand + new Vector3(0f, 0.1f, 0f), fov: 40f, dir, p + "sol_face");
            Frame(cam, root: stand, off: new Vector3(-2.1f, 0.1f, 2.1f), look: stand + new Vector3(0f, 0.1f, 0f), fov: 40f, dir, p + "sol_3q");
            Frame(cam, root: stand, off: new Vector3(-3.0f, 0.1f, 0f), look: stand + new Vector3(0f, 0.1f, 0f), fov: 40f, dir, p + "sol_profil");
            Frame(cam, root: stand, off: new Vector3(-2.1f, 0.1f, -2.1f), look: stand + new Vector3(0f, 0.1f, 0f), fov: 40f, dir, p + "sol_dos");
            Gait(view, Mathf.PI / 2f, 2.0f);
            Frame(cam, root: stand, off: new Vector3(2.4f, 0.1f, 2.6f), look: stand + new Vector3(0f, 0.0f, 0f), fov: 40f, dir, p + "marche_3q");
            Gait(view, 0f, 0f);

            // En vol : pilote à 40 m (voile au-dessus, non posée).
            var fly = new Vector3(0f, 40f, 0f);
            view.transform.SetPositionAndRotation(fly, Quaternion.identity);
            view.UseRestCanopy = false;
            view.Pose = new GliderPose();
            view.Refresh();
            Debug.Log("[Ch'Mickair] V32 triangles vol " + id + " : " + Tris(view.Pilot.transform));
            Portrait(view, cam, dir, p + "vol_visage_face", 0f);
            Frame(cam, root: fly, off: new Vector3(-2.6f, 0.3f, 2.8f), look: fly + new Vector3(0f, 0.25f, 0f), fov: 40f, dir, p + "vol_3q");
            Frame(cam, root: fly, off: new Vector3(-3.2f, 0.2f, 0f), look: fly + new Vector3(0f, 0.25f, 0f), fov: 40f, dir, p + "vol_profil");
            Frame(cam, root: fly, off: new Vector3(-1.6f, 0.2f, -2.8f), look: fly + new Vector3(0f, 0.25f, 0f), fov: 40f, dir, p + "vol_dos");
        }

        static void Gait(ParagliderView view, float phase, float speed)
        {
            view.GroundSpeed = speed;
            view.Pilot.SetGait(phase, speed);
            view.StepTime = 0f;
            view.Refresh();
        }

        /// <summary>Gros plan sur le visage : la caméra regarde la tête (repère des yeux du pilote), à 0,7 m.</summary>
        static void Portrait(ParagliderView view, Camera cam, string dir, string name, float yawDeg)
        {
            view.Pilot.EyeWorld(out var eye, out var rot);
            var fwd = rot * Vector3.forward;
            var target = eye + rot * new Vector3(0f, -0.07f, -0.05f);
            var lookDir = Quaternion.AngleAxis(yawDeg, Vector3.up) * fwd;
            cam.transform.position = target + lookDir * 0.62f + Vector3.up * 0.01f;
            cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
            cam.fieldOfView = 22f;
            ParagliderCaptures.Render(cam, dir, name);
        }

        static void Frame(Camera cam, Vector3 root, Vector3 off, Vector3 look, float fov, string dir, string name)
        {
            cam.transform.position = root + off;
            cam.transform.rotation = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
            cam.fieldOfView = fov;
            ParagliderCaptures.Render(cam, dir, name);
        }

        /// <summary>Triangles des pièces actives du pilote (toutes sous-maillages compris).</summary>
        /// <summary>Détail des triangles par pièce (≥ 400) dans le journal, pour tenir le budget.</summary>
        static bool DetailParts = true;

        static int Tris(Transform pilot, bool skipFine = false)
        {
            int n = 0;
            foreach (var mf in pilot.GetComponentsInChildren<MeshFilter>(false))
            {
                // Niveau de détail à distance : les yeux et les mèches de Jimena ne se comptent pas.
                if (skipFine && (mf.name == "Eyes" || mf.name == "Strands")) continue;
                var m = mf.sharedMesh;
                if (m == null) continue;
                int part = 0;
                for (int s = 0; s < m.subMeshCount; s++) part += (int)m.GetIndexCount(s) / 3;
                n += part;
                if (DetailParts && part >= 400) Debug.Log("[Ch'Mickair] V32 pièce " + mf.name + " : " + part);
            }
            return n;
        }
    }
}
