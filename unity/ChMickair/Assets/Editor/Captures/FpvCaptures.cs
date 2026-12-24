using System.Collections.Generic;
using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Chantier 10 (FPV, corps adapté à la sellette) : preuves F5.
//   Unity -batchmode -projectPath unity/ChMickair -executeMethod ChMickair.EditorTools.FpvCaptures.Run -captureDir <dossier> -quit
// (sans -nographics). Images 1600×900, préfixe fpv_ : debout, assis (frein neutre / 30 % gauche / 100 % deux mains / Maj plein),
// approche, dorsal (figure : pilote sur le dos), FOV 75° et 120°. Rapport : poings dans le cadre, distance œil – corps (sommets du maillage),
// hauteur de l'œil au-dessus du cocon.
namespace ChMickair.EditorTools
{
    public static class FpvCaptures
    {
        const int W = 1600, H = 900;
        static readonly List<string> Report = new List<string>();
        static readonly System.Globalization.CultureInfo Ci = System.Globalization.CultureInfo.InvariantCulture;

        [MenuItem("Ch'Mickair/Captures FPV corps (chantier 10)")]
        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/fpv";
            Directory.CreateDirectory(dir);
            Report.Clear();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float oldShadow = urp != null ? urp.shadowDistance : 0f;
            int oldCascades = urp != null ? urp.shadowCascadeCount : 0;
            float oldFov = ChMickair.Game.UI.GameSettings.FirstPersonFov;
            try
            {
                if (urp != null) { urp.shadowDistance = 30f; urp.shadowCascadeCount = 2; }
                ParagliderCaptures.SetupWorld();
                if (ParagliderCaptures.Arg("-jimena") != null)
                {
                    var inv = new Inventory();
                    SpecialPilot.Unlock(inv);
                    SpecialPilot.Choose(inv, true);
                    GearLook.Apply(inv);
                }
                if (ParagliderCaptures.Arg("-sex") == "woman") PilotRig.SetSex(PilotSex.Woman);
                var sim = GliderSimAdapter.CreateDisplayGlider();
                var root = new GameObject("TestRoot").transform;
                var view = ParagliderView.Create(root, sim);
                var camGo = new GameObject("FirstPersonCam");
                var cam = camGo.AddComponent<Camera>();
                cam.farClipPlane = 5000f;
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cam.enabled = false;
                var fp = camGo.AddComponent<FirstPersonView>();
                fp.Target = view;
                fp.enabled = false;
                string tiltArg = ParagliderCaptures.Arg("-tilt");
                if (tiltArg != null) fp.ViewTiltDownDeg = float.Parse(tiltArg, Ci);
                var fly = new Vector3(0f, 40f, 0f);
                var stand = new Vector3(0f, 0.95f, 0f);
                const string p = "fpv_";
                ChMickair.Game.UI.GameSettings.SetFirstPersonFov(PilotPosture.DefaultFovDeg);

                // Debout : marche (voile au repos derrière, pas de voile étalée : la vue reste devant le pilote).
                view.transform.SetPositionAndRotation(stand, Quaternion.identity);
                view.UseRestCanopy = true;
                view.Pose = new GliderPose { Standing = true };
                view.GroundSpeed = 0f; view.Pilot.SetGait(0f, 0f); view.StepTime = 0f; view.Refresh();
                Shot(cam, fp, view, dir, p + "debout", BodyPosture.Standing);
                view.GroundSpeed = 1.6f; view.Pilot.SetGait(0.6f, 1.6f); view.Refresh();
                Shot(cam, fp, view, dir, p + "debout_marche", BodyPosture.Standing);
                view.Pilot.SetGait(0f, 0f); view.GroundSpeed = 0f;

                // Assis, en vol.
                view.transform.SetPositionAndRotation(fly, Quaternion.identity);
                Settle(view, 2f, new GliderPose());
                Shot(cam, fp, view, dir, p + "assis_neutre", BodyPosture.Seated);
                Settle(view, 1f, new GliderPose { BrakeLeft = 0.3f, WeightShift = -0.4f });
                Shot(cam, fp, view, dir, p + "assis_frein30_gauche", BodyPosture.Seated);
                Settle(view, 1f, new GliderPose { BrakeLeft = 0.6f, BrakeRight = 0.6f });
                Shot(cam, fp, view, dir, p + "assis_frein60_deux", BodyPosture.Seated);
                Settle(view, 1f, new GliderPose { BrakeLeft = 1f, BrakeRight = 1f });
                Shot(cam, fp, view, dir, p + "assis_frein100_deux", BodyPosture.Seated);
                Settle(view, 1f, new GliderPose { Speedbar = 1f });
                Shot(cam, fp, view, dir, p + "assis_accelerateur", BodyPosture.Seated);
                // Approche : redressé, jambes sorties (seule posture « debout » en l'air).
                Settle(view, 1f, new GliderPose { Standing = true });
                Shot(cam, fp, view, dir, p + "approche", BodyPosture.Approach);
                Settle(view, 1f, new GliderPose { Standing = true, BrakeLeft = 0.7f, BrakeRight = 0.7f });
                Shot(cam, fp, view, dir, p + "approche_arrondi", BodyPosture.Approach);
                Settle(view, 1f, new GliderPose());

                // FOV aux deux extrêmes.
                foreach (float fov in new[] { 75f, 120f })
                {
                    ChMickair.Game.UI.GameSettings.SetFirstPersonFov(fov);
                    Shot(cam, fp, view, dir, p + "assis_fov" + fov.ToString("F0"), BodyPosture.Seated);
                }
                ChMickair.Game.UI.GameSettings.SetFirstPersonFov(PilotPosture.DefaultFovDeg);

                // Dorsal : pilote sur le dos (looping, passage au zénith), puis tête en bas.
                foreach (float pitch in new[] { -60f, -100f, -150f })
                {
                    view.transform.SetPositionAndRotation(fly, Quaternion.Euler(pitch, 0f, 0f));
                    Settle(view, 1f, new GliderPose { BrakeLeft = 0.2f, BrakeRight = 0.2f });
                    Shot(cam, fp, view, dir, p + "dorsal_" + Mathf.Abs(pitch).ToString("F0"), BodyPosture.Supine);
                }
                // Vue extérieure du dorsal et de l'assis (même pose) : le corps vu de côté, pour contrôler la posture.
                var ext = new GameObject("ExtCam").AddComponent<Camera>();
                ext.farClipPlane = 5000f;
                ext.fieldOfView = 42f;
                foreach (float pitch in new[] { 0f, -100f })
                {
                    view.transform.SetPositionAndRotation(fly, Quaternion.Euler(pitch, 0f, 0f));
                    Settle(view, 1f, new GliderPose { BrakeLeft = 0.2f, BrakeRight = 0.2f });
                    ext.transform.position = fly + new Vector3(-3.2f, 0.4f, 0.3f);
                    ext.transform.rotation = Quaternion.LookRotation(fly + new Vector3(0f, -0.1f, 0f) - ext.transform.position, Vector3.up);
                    ParagliderCaptures.Render(ext, dir, p + "ext_" + (pitch == 0f ? "assis" : "dorsal"));
                }
                foreach (var line in Report) Debug.Log("[Ch'Mickair] " + line);
                Debug.Log("[Ch'Mickair] FPV captures écrites dans " + Path.GetFullPath(dir));
            }
            finally
            {
                ChMickair.Game.UI.GameSettings.SetFirstPersonFov(oldFov);
                if (urp != null) { urp.shadowDistance = oldShadow; urp.shadowCascadeCount = oldCascades; }
            }
        }

        static void Settle(ParagliderView v, float seconds, GliderPose pose)
        {
            int n = Mathf.RoundToInt(seconds * 60f);
            for (int f = 0; f < n; f++) { v.Pose = pose; v.StepTime = 1f / 60f; v.Refresh(); }
        }

        static void Shot(Camera cam, FirstPersonView fp, ParagliderView v, string dir, string name, BodyPosture posture)
        {
            v.Refresh();
            cam.aspect = W / (float)H;
            fp.PostureOverride = posture;
            fp.enabled = true;
            fp.SnapRig();
            fp.Apply();
            Measure(cam, v, name, posture);
            ParagliderCaptures.Render(cam, dir, name);
            fp.enabled = false;
        }

        static void Measure(Camera cam, ParagliderView v, string name, BodyPosture posture)
        {
            var pilot = v.Pilot.transform;
            var eye = cam.transform.position;
            var parts = new List<string>();
            foreach (var s in new[] { "L", "R" })
            {
                var grip = pilot.TransformPoint(s == "L" ? v.Pilot.GripLeft : v.Pilot.GripRight);
                var gp = cam.WorldToViewportPoint(grip);
                bool inFrame = gp.z > 0f && gp.x >= 0f && gp.x <= 1f && gp.y >= 0f && gp.y <= 1f;
                parts.Add(string.Format(Ci, "poing {0} ({1:F2} ; {2:F2}){3}", s, gp.x, gp.y, inFrame ? "" : " HORS CADRE"));
            }
            // Distance caméra – corps : sommets de tous les maillages du pilote hors tête (la caméra ne doit pas traverser le corps).
            float dmin = float.MaxValue; string who = "";
            var head = new HashSet<Renderer>(v.Pilot.HeadRenderers);
            var tmp = new List<Vector3>();
            foreach (var mf in pilot.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>();
                if (r == null || head.Contains(r) || mf.sharedMesh == null) continue;
                mf.sharedMesh.GetVertices(tmp);
                foreach (var vt in tmp)
                {
                    float d = Vector3.Distance(mf.transform.TransformPoint(vt), eye);
                    if (d < dmin) { dmin = d; who = mf.name; }
                }
            }
            // Corps FBX : peau réelle du corps (hors tête), sommets des triangles conservés, après BakeMesh.
            foreach (var smr in pilot.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (head.Contains(smr) || smr.sharedMesh == null) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, false);
                var bv = baked.vertices;
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                foreach (int ti in baked.triangles)
                {
                    float d = Vector3.Distance(m.MultiplyPoint3x4(bv[ti]), eye);
                    if (d < dmin) { dmin = d; who = smr.name; }
                }
                Object.DestroyImmediate(baked);
            }
            if (dmin < 0.12f) { Debug.LogError("[Ch'Mickair] FPV ÉCHEC : caméra à " + (dmin * 100f).ToString("F1", Ci) + " cm du corps (" + who + ") dans " + name); }
            Report.Add(string.Format(Ci, "FPV {0} [{1}] : {2} ; œil–corps au plus près {3:F1} cm ({4}) ; œil local ({5:F2} ; {6:F2} ; {7:F2})",
                name, posture, string.Join(" ; ", parts), dmin * 100f, who, pilot.InverseTransformPoint(eye).x, pilot.InverseTransformPoint(eye).y, pilot.InverseTransformPoint(eye).z));
        }
    }
}
