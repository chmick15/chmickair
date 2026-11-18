using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Captures de la v9 (retours client) : pilote et voile (1re personne, 3/4, oreilles, fermeture, sol, crash)
// et randonneur sans voile (casquette, bâtons, carte en main). Le préfixe de fichier suit -phase (avant / apres).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V9Captures.Run -captureDir <dossier> -phase avant
// (sans --nographics : il faut le GPU pour rendre). Images 1600×900.
namespace ChMickair.EditorTools
{
    public static class V9Captures
    {
        const int W = 1600, H = 900;

        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v9";
            string p = ParagliderCaptures.Arg("-phase") ?? "avant";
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
                Glider(dir, p);
                Hiker(dir, p);
                Debug.Log("[Ch'Mickair] Captures v9 (" + p + ") écrites dans " + Path.GetFullPath(dir));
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

        static void Glider(string dir, string p)
        {
            var sim = GliderSimAdapter.CreateDisplayGlider();
            var root = new GameObject("TestRoot").transform;
            var view = ParagliderView.Create(root, sim);
            view.transform.position = new Vector3(0f, 40f, 0f);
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

            // 1. Freins : main gauche à mi-course, sellette à gauche (1re personne et 3/4 du pilote)
            Pose(view, new GliderPose { BrakeLeft = 0.5f, WeightShift = -1f });
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, p + "_1re_personne_freins", 0f, -3f);
            ParagliderCaptures.Shot(cam, view, dir, p + "_pilote_3q", new Vector3(-1.5f, 0.75f, 2.2f), new Vector3(0f, 0.28f, 0.12f), 40f);
            ParagliderCaptures.Shot(cam, view, dir, p + "_freins_3q", new Vector3(-8.5f, 1.2f, 11.5f), new Vector3(0f, 4.4f, 0.4f), 50f);

            // 2. Freins à fond des deux côtés (mains à la hanche)
            Pose(view, new GliderPose { BrakeLeft = 1f, BrakeRight = 1f });
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, p + "_1re_personne_frein_fond", 0f, -3f);

            // 3. Oreilles : A' tirés des deux côtés (mains sur les élévateurs A ou les bretelles)
            Pose(view, new GliderPose { BigEars = 1f });
            ParagliderCaptures.Shot(cam, view, dir, p + "_oreilles_3q", new Vector3(-8.5f, 1.2f, 11.5f), new Vector3(0f, 4.4f, 0.4f), 50f);
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, p + "_1re_personne_oreilles", 0f, 10f);

            // 4. Fermeture asymétrique (côté gauche), vue de face et 1re personne
            view.Shape.SetInflation(eta => eta < -0.15f ? 0.15f : 1f);
            Pose(view, new GliderPose { WeightShift = 0.6f });
            ParagliderCaptures.Shot(cam, view, dir, p + "_fermeture_3q", new Vector3(-9f, 2.0f, 11f), new Vector3(0f, 4.6f, 0.5f), 48f);
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, p + "_1re_personne_fermeture", 0f, 62f);
            view.Shape.SetInflation(eta => 1f);

            // 5. Au sol : voile étalée et affalée (pilote debout, puis au sol pour le crash)
            view.transform.position = new Vector3(0f, -view.Shape.FeetLocal.y, 0f);
            Pose(view, new GliderPose { Standing = true, WingLaidOut = true });
            ParagliderCaptures.Shot(cam, view, dir, p + "_voile_affalee_3q", new Vector3(5.5f, 3.2f, 5.0f), new Vector3(0f, -0.2f, -4.0f), 55f);
            ParagliderCaptures.Shot(cam, view, dir, p + "_voile_affalee_pilote", new Vector3(-1.4f, 0.55f, 2.3f), new Vector3(0f, 0.1f, 0.05f), 42f);

            // 6. Crash : pilote couché sur le relief (dos au sol) et voile fermée affalée près de lui.
            view.Shape.SetInflation(eta => 0.1f);
            view.GroundHeight = (x, z) => 0f;
            Pose(view, new GliderPose { Standing = true, Lying = true });
            view.PlaceLying(new Vector3(0f, ParagliderView.LyingLift, 0f), 0f);
            var inv = Quaternion.Inverse(view.transform.rotation);
            view.CanopyLocalPosition = inv * (new Vector3(-2.2f, 0.12f, 1.2f) - view.transform.position);
            view.CanopyLocalRotation = inv * Quaternion.Euler(0f, 30f, 0f);
            view.UseRestCanopy = false;
            view.Refresh();
            for (int i = 0; i < 30; i++)
            {
                view.StepTime = 1f / 60f;
                view.Refresh();
            }
            ParagliderCaptures.Shot(cam, view, dir, p + "_crash_3q", new Vector3(-7.5f, 3.2f, 7.5f), new Vector3(0f, 0.3f, 0f), 50f);
            ParagliderCaptures.Shot(cam, view, dir, p + "_crash_pres", new Vector3(-3.2f, 1.6f, 4.0f), new Vector3(0f, 0.3f, 0f), 42f);
            view.Shape.SetInflation(eta => 1f);
            view.GroundHeight = null;
        }

        static void Pose(ParagliderView v, GliderPose p)
        {
            v.Pose = p;
            v.Refresh();
        }

        static void Hiker(string dir, string p)
        {
            var hiker = HikerView.Create();
            hiker.transform.SetPositionAndRotation(new Vector3(40f, 0f, 0f), Quaternion.identity);
            var camGo = new GameObject("HikerCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 800f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;
            hiker.HasPoles = p != "avant";

            // Arrêté : casquette, bâtons, sans sellette ni radio.
            for (int i = 0; i < 30; i++) hiker.Sync(new Vector3(40f, 0f, 0f), 0f, 0f, 1f / 60f);
            HikerShot(cam, dir, p + "_randonneur_3q", new Vector3(-1.9f, 2.0f, -3.4f), new Vector3(0f, 1.1f, 0f), 40f);
            HikerShot(cam, dir, p + "_randonneur_face", new Vector3(0.7f, 1.7f, 2.4f), new Vector3(0f, 1.2f, 0f), 34f);
            HikerShot(cam, dir, p + "_randonneur_tete", new Vector3(-0.5f, 1.9f, 1.1f), new Vector3(0f, 1.6f, 0f), 30f);

            // En marche : bâtons en mouvement alterné (deux images, un demi-pas d'écart).
            for (int i = 0; i < 40; i++) hiker.Sync(new Vector3(40f, 0f, 0f), 0f, 0.8f, 1f / 60f);
            HikerShot(cam, dir, p + "_randonneur_marche_3q", new Vector3(-2.6f, 1.6f, -3.6f), new Vector3(0f, 1.0f, 0f), 42f);
            for (int i = 0; i < 12; i++) hiker.Sync(new Vector3(40f, 0f, 0f), 0f, 0.8f, 1f / 60f);
            HikerShot(cam, dir, p + "_randonneur_marche_2", new Vector3(-2.6f, 1.6f, -3.6f), new Vector3(0f, 1.0f, 0f), 42f);

            // Carte (M) ouverte : arrêté, la carte dépliée devant lui.
            hiker.MapOpen = true;
            for (int i = 0; i < 40; i++) hiker.Sync(new Vector3(40f, 0f, 0f), 0f, 0f, 1f / 60f);
            HikerShot(cam, dir, p + "_randonneur_carte_3q", new Vector3(-2.2f, 1.7f, -2.6f), new Vector3(0f, 1.25f, 0.2f), 40f);
            HikerShot(cam, dir, p + "_randonneur_carte_face", new Vector3(0.6f, 1.5f, 1.6f), new Vector3(0f, 1.2f, 0.3f), 36f);
            hiker.MapOpen = false;
            Object.DestroyImmediate(hiker.gameObject);
        }

        static void HikerShot(Camera cam, string dir, string name, Vector3 camOffset, Vector3 lookOffset, float fov)
        {
            var root = new Vector3(40f, 0f, 0f);
            cam.transform.position = root + camOffset;
            cam.transform.rotation = Quaternion.LookRotation(root + lookOffset - cam.transform.position, Vector3.up);
            cam.fieldOfView = fov;
            ParagliderCaptures.Render(cam, dir, name);
        }
    }
}
