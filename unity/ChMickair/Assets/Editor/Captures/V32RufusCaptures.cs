using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Captures v32 de la voile Rufus (personnage spécial) : extrados vu de dessus, vu du sol en vol, de l'arrière, intrados
// vu du pilote. Une exécution par état (avant / après une modification du dessin) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V32RufusCaptures.Run -captureDir <dossier>
// (GPU requis : ne pas passer --nographics). Images 1600×900 (ParagliderCaptures.Render).
namespace ChMickair.EditorTools
{
    public static class V32RufusCaptures
    {
        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v32_rufus";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float oldShadow = urp != null ? urp.shadowDistance : 0f;
            int oldCascades = urp != null ? urp.shadowCascadeCount : 0;
            try
            {
                if (urp != null)
                {
                    urp.shadowDistance = 30f;
                    urp.shadowCascadeCount = 2;
                }
                ParagliderCaptures.SetupWorld();
                // La voile Rufus : sa fiche de vol (SpecialPilot.RufusSpec) et son dessin (GearLook.DesignOf).
                var design = GearLook.DesignOf(SpecialPilot.WingArticle);
                var sim = new Paraglider(SpecialPilot.RufusSpec(), null, null);
                var root = new GameObject("TestRoot").transform;
                var view = ParagliderView.Create(root, sim, design);
                view.transform.position = new Vector3(0f, 40f, 0f);
                view.Pose = new GliderPose();
                view.Refresh();

                var camGo = new GameObject("CaptureCam");
                var cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = 0.03f;
                cam.farClipPlane = 5000f;
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                var fpCam = new GameObject("FirstPersonCam");
                var fcam = fpCam.AddComponent<Camera>();
                fcam.farClipPlane = 5000f;
                var fdata = fpCam.AddComponent<UniversalAdditionalCameraData>();
                fdata.renderPostProcessing = true;
                fdata.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                fcam.enabled = false;
                cam.enabled = false;
                var fp = fpCam.AddComponent<FirstPersonView>();
                fp.Target = view;

                // 1. Extrados vu de dessus (caméra au-dessus de la voile, légèrement décalée pour une verticale stable).
                ParagliderCaptures.Shot(cam, view, dir, "1_extrados_dessus", new Vector3(0f, 13f, 0.6f), new Vector3(0f, 4.4f, 0f), 45f);
                ParagliderCaptures.Shot(cam, view, dir, "1b_extrados_dessus_3q", new Vector3(-6f, 11f, 6f), new Vector3(0f, 4.4f, 0f), 45f);

                // 2. Vu du sol en vol : la voile au-dessus du sol, regardée depuis le sol (contre-plongée).
                view.transform.position = new Vector3(0f, 25f, 0f);
                view.Refresh();
                ParagliderCaptures.Shot(cam, view, dir, "2_vu_du_sol_en_vol", new Vector3(-30f, -21f, 52f), new Vector3(0f, 4.4f, 0f), 35f);   // ≈ 60 m
                ParagliderCaptures.Shot(cam, view, dir, "2b_vu_du_sol_en_vol_face", new Vector3(12f, -21f, 58f), new Vector3(0f, 4.4f, 0f), 35f);   // ≈ 60 m

                // 3. Vu de l'arrière (poursuite, légèrement au-dessus de la voile).
                view.transform.position = new Vector3(0f, 40f, 0f);
                view.Refresh();
                ParagliderCaptures.Shot(cam, view, dir, "3_arriere", new Vector3(0f, 3.5f, -15f), new Vector3(0f, 4.6f, 0f), 45f);
                ParagliderCaptures.Shot(cam, view, dir, "3b_arriere_3q", new Vector3(-9f, 6f, -12f), new Vector3(0f, 4.6f, 0f), 45f);
                // 3 bis. Stabilos vus de côté, de l'extérieur de chaque tip (caméra à l'altitude de la voile, sur l'envergure)
                ParagliderCaptures.Shot(cam, view, dir, "6_stabilo_gauche_cote", new Vector3(-12.5f, 1.2f, 3f), new Vector3(-5.2f, 4.6f, 0f), 30f);
                ParagliderCaptures.Shot(cam, view, dir, "6b_stabilo_droit_cote", new Vector3(12.5f, 1.2f, 3f), new Vector3(5.2f, 4.6f, 0f), 30f);

                // 4. Intrados vu du pilote (1re personne, regard vers la voile).
                ParagliderCaptures.FirstPerson(fcam, fp, view, dir, "4_intrados_pilote", 0f, 62f);
                ParagliderCaptures.FirstPerson(fcam, fp, view, dir, "4b_intrados_pilote_recul", 0f, 40f);

                // 5. Extrados vu du pilote : pendant le vol, la voile au-dessus de la tête, sans frein.
                ParagliderCaptures.Shot(cam, view, dir, "5_pilote_3q", new Vector3(-1.5f, 0.75f, 2.2f), new Vector3(0f, 0.28f, 0.12f), 40f);

                Debug.Log("[Ch'Mickair] Captures v32 Rufus écrites dans " + Path.GetFullPath(dir));
            }
            finally
            {
                if (urp != null)
                {
                    urp.shadowDistance = oldShadow;
                    urp.shadowCascadeCount = oldCascades;
                }
            }
        }
    }
}
