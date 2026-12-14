using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Pilote amélioré (proposition v27 portée) : morphologie (carrure 0,88 / 1,0 / 1,18), coiffure indépendante du sexe (courte / mi-longue /
// longue sur un homme), teintes (SetAppearance), yeux de près. Nouvelle API : pas de version « avant ».
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.PilotLookCaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class PilotLookCaptures
    {
        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/pilote_look";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();
            var camGo = new GameObject("CaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f; cam.farClipPlane = 500f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;
            GearLook.Apply(new Inventory { PilotSex = PilotSex.Man });
            var view = ParagliderView.Create(new GameObject("Root").transform, GliderSimAdapter.CreateDisplayGlider());
            var fly = new Vector3(0f, 40f, 0f);
            view.transform.SetPositionAndRotation(fly, Quaternion.identity);
            view.UseRestCanopy = false;
            Settle(view, new GliderPose { BrakeLeft = 0.3f, BrakeRight = 0.3f });

            foreach (float build in new[] { 0.88f, 1f, 1.18f })
            {
                PilotRig.SetMorphology(new PilotMorphology { Build = build, Limbs = build > 1f ? 1.05f : build < 1f ? 0.95f : 1f });
                Settle(view, new GliderPose { BrakeLeft = 0.3f, BrakeRight = 0.3f });
                Look(cam, Loc(view, -2.0f, 0.9f, 2.2f), Loc(view, 0f, 0.4f, 0f), 34f);
                ParagliderCaptures.Render(cam, dir, "pa_morpho_" + Mathf.RoundToInt(build * 100f));
            }
            PilotRig.SetMorphology(PilotMorphology.Default);
            foreach (var h in new[] { PilotHair.Short, PilotHair.Mid, PilotHair.Long })
            {
                PilotRig.SetHairStyle(h);
                Settle(view, new GliderPose());
                view.Pilot.EyeWorld(out var eye, out var rot);
                var target = eye + rot * new Vector3(0f, -0.12f, -0.08f);
                cam.transform.position = target + Quaternion.AngleAxis(150f, Vector3.up) * (rot * Vector3.forward) * 0.9f;
                cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
                cam.fieldOfView = 26f;
                ParagliderCaptures.Render(cam, dir, "pa_coiffure_homme_" + h.ToString().ToLowerInvariant() + "_dos3q");
                Look(cam, Loc(view, -0.9f, 1.25f, 1.1f), Loc(view, 0f, 1.12f, 0f), 24f);
                ParagliderCaptures.Render(cam, dir, "pa_coiffure_homme_" + h.ToString().ToLowerInvariant() + "_3q");
            }
            PilotRig.SetHairStyle(PilotHair.FromSex);
            PilotRig.SetAppearance(new Color(0.50f, 0.34f, 0.24f), new Color(0.07f, 0.055f, 0.045f));
            Settle(view, new GliderPose());
            view.Pilot.EyeWorld(out var e2, out var r2);
            var t2 = e2 + r2 * new Vector3(0f, -0.04f, 0f);
            cam.transform.position = t2 + r2 * Vector3.forward * 0.55f;
            cam.transform.rotation = Quaternion.LookRotation(t2 - cam.transform.position, Vector3.up);
            cam.fieldOfView = 20f;
            ParagliderCaptures.Render(cam, dir, "pa_teintes_yeux");
            Debug.Log("[Ch'Mickair] Captures look → " + dir);
        }

        static Vector3 Loc(ParagliderView v, float x, float y, float z)
        {
            // Repère du regard du pilote (EyeWorld : +z = devant lui, valable quelle que soit l'orientation de la vue).
            v.Pilot.EyeWorld(out var eye, out var rot);
            return eye + rot * new Vector3(x, y - 1.17f, z + 0.32f);
        }

        static void Settle(ParagliderView v, GliderPose pose)
        {
            for (int f = 0; f < 90; f++) { v.Pose = pose; v.StepTime = 1f / 60f; v.Refresh(); }
        }

        static void Look(Camera cam, Vector3 pos, Vector3 target, float fov)
        {
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(target - pos, Vector3.up);
            cam.fieldOfView = fov;
        }
    }
}
