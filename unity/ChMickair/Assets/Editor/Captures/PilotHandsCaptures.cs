using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Pilote amélioré (proposition v27 portée) : gros plans des mains (frein 0 / 30 / 60 / 100 %), jambes au repos et en virage,
// pilote entier en vol. API publique seulement (comparable avant / après le portage).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.PilotHandsCaptures.Run -captureDir <dossier> -captureTag avant|apres [-sex woman] [-fbx off]
// Rendu GPU requis (sans --nographics). Sortie : <tag>_main_frein<NN>.png, <tag>_jambes_*.png, <tag>_vol_3q.png (1600 × 900).
namespace ChMickair.EditorTools
{
    public static class PilotHandsCaptures
    {
        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/pilote_mains";
            string tag = ParagliderCaptures.Arg("-captureTag") ?? "apres";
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
            GearLook.Apply(new Inventory { PilotSex = ParagliderCaptures.Arg("-sex") == "woman" ? PilotSex.Woman : PilotSex.Man });
            var view = ParagliderView.Create(new GameObject("Root").transform, GliderSimAdapter.CreateDisplayGlider());
            var fly = new Vector3(0f, 40f, 0f);
            view.transform.SetPositionAndRotation(fly, Quaternion.identity);
            view.UseRestCanopy = false;

            foreach (float b in new[] { 0f, 0.3f, 0.6f, 1f })
            {
                Settle(view, new GliderPose { BrakeLeft = b, BrakeRight = b });
                var hand = view.Pilot.transform.TransformPoint(view.Pilot.GripRight);
                var pt = view.Pilot.transform;
                Look(cam, pt.TransformPoint(view.Pilot.GripRight + new Vector3(0.45f, 0.10f, 0.55f)), hand, 22f);
                ParagliderCaptures.Render(cam, dir, tag + "_main_frein" + Mathf.RoundToInt(b * 100f).ToString("D3"));
                Debug.Log("[Ch'Mickair] PilotMains frein " + b + " : poing droit à (" + view.Pilot.GripRight.x.ToString("F3") + " ; "
                          + view.Pilot.GripRight.y.ToString("F3") + " ; " + view.Pilot.GripRight.z.ToString("F3") + ") dans le repère du pilote");
            }
            // Jambes : repos (profil bas) et virage à gauche appuyé (frein gauche 0,8) en trois quarts.
            Settle(view, new GliderPose());
            Legs(cam, view, -1f);
            ParagliderCaptures.Render(cam, dir, tag + "_jambes_repos");
            Settle(view, new GliderPose { BrakeLeft = 0.8f, WeightShift = -0.6f });
            Legs(cam, view, -1f);
            ParagliderCaptures.Render(cam, dir, tag + "_jambes_virage_gauche");
            Settle(view, new GliderPose { BrakeRight = 0.8f, WeightShift = 0.6f });
            Legs(cam, view, 1f);
            ParagliderCaptures.Render(cam, dir, tag + "_jambes_virage_droite");
            Settle(view, new GliderPose { BrakeLeft = 0.4f, BrakeRight = 0.4f });
            Look(cam, Loc(view, -2.6f, 0.3f, 2.8f), Loc(view, 0f, 0.25f, 0f), 40f);
            ParagliderCaptures.Render(cam, dir, tag + "_vol_3q");
            Debug.Log("[Ch'Mickair] Captures mains/jambes → " + dir);
        }

        /// <summary>Point dans le repère du pilote (+z = devant lui) : les vues restent de face quelle que soit l'orientation du pilote.</summary>
        static Vector3 Loc(ParagliderView v, float x, float y, float z)
        {
            // Repère du regard du pilote (EyeWorld : +z = devant lui, valable quelle que soit l'orientation de la vue) ; y et z relatifs au corps.
            v.Pilot.EyeWorld(out var eye, out var rot);
            return eye + rot * new Vector3(x, y - 1.17f, z + 0.32f);
        }

        /// <summary>Vue de face et de côté sur les jambes : cible = milieu des deux pieds, relevé sur le rig (suit le roulis).</summary>
        static void Legs(Camera cam, ParagliderView v, float side)
        {
            var pt = v.Pilot.transform;
            var mid = (pt.Find("FootL").position + pt.Find("FootR").position) * 0.5f + pt.up * 0.3f;
            Look(cam, mid + pt.TransformDirection(new Vector3(side * 1.2f, 0.1f, 1.5f)), mid, 30f);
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
