using System;
using System.Globalization;
using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Voile souple (retours client v6) : captures et mesures.
//   Captures : tools/unity_batch.sh -executeMethod ChMickair.EditorTools.SoftCanopyCaptures.Run -captureDir <dossier>
//   Mesure   : tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.SoftCanopyCaptures.Profile
// Chaque étape est un Refresh avec un pas de tissu de 1/60 s, comme le jeu à 60 IPS : le tissu se pose, se plie
// et se regonfle par la simulation de pression, pas par une interpolation.
namespace ChMickair.EditorTools
{
    public static class SoftCanopyCaptures
    {
        const float Dt = 1f / 60f;
        static readonly Func<float, float, float> Flat = (x, z) => 0f;

        /// <summary>Scénarios : vol stable, fermeture 50 %, voile qui touche le sol, posée et qui retombe, étalage,
        /// pliage, gonflage en 1re personne, ombre au sol.</summary>
        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v6";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float oldShadow = urp != null ? urp.shadowDistance : 0f;
            int oldCascades = urp != null ? urp.shadowCascadeCount : 0;
            try
            {
                if (urp != null)
                {
                    urp.shadowDistance = 150f;   // ombre de la voile au sol, à 8-10 m au-dessus du pilote (réglage temporaire)
                    urp.shadowCascadeCount = 4;
                }
                ParagliderCaptures.SetupWorld();
                var sim = GliderSimAdapter.CreateDisplayGlider();
                var root = new GameObject("TestRoot").transform;
                var view = ParagliderView.Create(root, sim);
                view.GroundHeight = Flat;
                var cam = MakeCamera("CaptureCam", 50f);
                var fcam = MakeCamera("FirstPersonCam", 60f);
                var fp = fcam.gameObject.AddComponent<FirstPersonView>();
                fp.Target = view;
                cam.enabled = false;
                fcam.enabled = false;
                var trim = new GliderPose();

                // 1. Vol stabilisé : tissu gonflé, forme de la simulation.
                view.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.identity);
                Settle(view, 2f, trim);
                ParagliderCaptures.Shot(cam, view, dir, "v6_vol_stable_3q", new Vector3(-8.5f, 1.2f, 11.5f), new Vector3(0f, 4.4f, 0.4f), 50f);
                ParagliderCaptures.FirstPerson(fcam, fp, view, dir, "v6_vol_stable_fp", 0f, -3f);

                // 2. Fermeture 50 % (symétrique, puis côté gauche seul) : le tissu se replie et se froisse.
                view.Shape.SetInflation(eta => 0.5f);
                Settle(view, 2f, trim);
                ParagliderCaptures.Shot(cam, view, dir, "v6_fermeture50_3q", new Vector3(-8.5f, 1.2f, 11.5f), new Vector3(0f, 4.4f, 0.4f), 50f);
                view.Shape.SetInflation(eta => eta < 0f ? 0.5f : 1f);
                Settle(view, 2f, trim);
                ParagliderCaptures.Shot(cam, view, dir, "v6_fermeture50_gauche_3q", new Vector3(-8.5f, 1.2f, 11.5f), new Vector3(0f, 4.4f, 0.4f), 50f);
                view.Shape.SetInflation(eta => 1f);
                Settle(view, 2f, trim);

                // 3. Voile qui touche le sol : pilote debout, la voile se ferme et retombe sur le relief.
                view.transform.SetPositionAndRotation(new Vector3(0f, 0.95f, 0f), Quaternion.identity);
                var standing = new GliderPose { Standing = true };
                Settle(view, 1f, standing);
                for (int f = 0; f < 180; f++)
                {
                    float p = Mathf.Clamp01(1f - f / 150f);
                    view.Shape.SetInflation(eta => p);
                    view.Pose = standing;
                    view.StepTime = Dt;
                    view.Refresh();
                    if (f == 40) ParagliderCaptures.Shot(cam, view, dir, "v6_touche_sol_1_3q", new Vector3(-9f, 3.0f, 12f), new Vector3(0f, 3f, 0f), 50f);
                    if (f == 70) ParagliderCaptures.Shot(cam, view, dir, "v6_touche_sol_2_3q", new Vector3(-9f, 3.0f, 12f), new Vector3(0f, 2f, 0f), 50f);
                }
                // 4. Posée : au sol, fermée ; une rafale la soulève puis elle retombe.
                ParagliderCaptures.Shot(cam, view, dir, "v6_pose_au_sol_3q", new Vector3(-6f, 3.2f, 9f), new Vector3(0f, 1.2f, 0f), 50f);
                ParagliderCaptures.Shot(cam, view, dir, "v6_pose_au_sol_pilote", new Vector3(-1.8f, 0.9f, 2.6f), new Vector3(0f, 0.6f, 0f), 42f);
                view.Shape.SetInflation(eta => 0.5f);
                Settle(view, 0.8f, standing);
                ParagliderCaptures.Shot(cam, view, dir, "v6_retombe_mi_3q", new Vector3(-6f, 3.2f, 9f), new Vector3(0f, 1.2f, 0f), 50f);
                view.Shape.SetInflation(eta => 0f);
                Settle(view, 1.5f, standing);
                ParagliderCaptures.Shot(cam, view, dir, "v6_retombe_3q", new Vector3(-6f, 3.2f, 9f), new Vector3(0f, 1.2f, 0f), 50f);

                // 5. Étalage et pliage (sim : FoldProgress) : le tissu suit la pose, posé sur le relief.
                view.Shape.SetInflation(eta => 1f);
                foreach (var pr in new[] { 0.85f, 0.35f, 0.10f })
                    StowStep(view, cam, dir, "v6_etalage_" + Pct(1f - pr), Paraglider.WingStowage.Spreading, pr);
                StowStep(view, cam, dir, "v6_etalee", Paraglider.WingStowage.Spreading, 0f);
                foreach (var pr in new[] { 0.40f, 0.92f })
                    StowStep(view, cam, dir, "v6_pliage_" + Pct(pr), Paraglider.WingStowage.Folding, pr);

                // 6. Gonflage, vue 1re personne : la voile se lève au-dessus du pilote, la caméra la cadre.
                view.transform.SetPositionAndRotation(new Vector3(0f, 0.95f, 0f), Quaternion.identity);
                view.Shape.SetInflation(eta => 1f);
                view.Pose = new GliderPose { Standing = true, HoldRisers = true };
                Settle(view, 1f, view.Pose);
                ParagliderCaptures.FirstPerson(fcam, fp, view, dir, "v6_gonflage_1re_personne", 0f, 0f);

                // 7. Ombre de la voile au sol : voile gonflée à 8-10 m au-dessus du pilote, soleil à 42°.
                view.transform.SetPositionAndRotation(new Vector3(0f, 0.95f, 0f), Quaternion.identity);
                Settle(view, 2f, standing);
                ParagliderCaptures.Shot(cam, view, dir, "v6_ombre_sol_3q", new Vector3(-16f, 9f, 20f), new Vector3(0f, 2.5f, -2f), 55f);
                ParagliderCaptures.Shot(cam, view, dir, "v6_ombre_sol_haut", new Vector3(0f, 34f, 4f), new Vector3(0f, 0f, 0f), 55f);
                Debug.Log("[Ch'Mickair] Captures de la voile souple écrites dans " + Path.GetFullPath(dir));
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

        static string Pct(float progress) => Mathf.RoundToInt(progress * 100f).ToString(CultureInfo.InvariantCulture);

        static Camera MakeCamera(string name, float fov)
        {
            var go = new GameObject(name);
            var c = go.AddComponent<Camera>();
            c.nearClipPlane = 0.03f;
            c.farClipPlane = 5000f;
            c.fieldOfView = fov;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return c;
        }

        /// <summary>Laisse le tissu se poser pendant « seconds » (pas de 1/60 s, pose constante).</summary>
        static void Settle(ParagliderView v, float seconds, GliderPose pose)
        {
            int n = Mathf.RoundToInt(seconds * 60f);
            for (int f = 0; f < n; f++)
            {
                v.Pose = pose;
                v.StepTime = Dt;
                v.Refresh();
            }
        }

        /// <summary>Étape d'étalage ou de pliage : le pilote s'agenouille, le tissu se pose (2,5 s) puis capture.</summary>
        static void StowStep(ParagliderView v, Camera cam, string dir, string name, Paraglider.WingStowage stowage, float progress)
        {
            v.Sim.Stowage = stowage;
            v.Sim.FoldProgress = progress;
            v.GroundAnchored = true;
            v.GroundPosition = new Vector3(0f, 0.95f, 0f);
            v.GroundYawDeg = 0f;
            for (int f = 0; f < 150; f++)   // 2,5 s : la voile tombe du haut (fermée) puis se pose
            {
                v.SyncFromSim();
                v.StepTime = Dt;
                v.Refresh();
            }
            ParagliderCaptures.Shot(cam, v, dir, name, new Vector3(4.6f, 2.6f, 6.0f), new Vector3(0f, -0.8f, -3.4f), 54f);
            v.GroundAnchored = false;
            v.Sim.Stowage = Paraglider.WingStowage.Spread;
            v.Sim.FoldProgress = 0f;
        }

        /// <summary>Mesure de la mise à jour d'une image (Refresh complet, pas de tissu de 1/60 s), en vol et pendant l'étalage.</summary>
        public static void Profile()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sim = GliderSimAdapter.CreateDisplayGlider();
            var view = ParagliderView.Create(null, sim);
            view.transform.position = new Vector3(0f, 40f, 0f);
            view.GroundHeight = Flat;   // relief plat sous le pilote : le contact du tissu est compté
            const int frames = 1200, warm = 60;
            var sw = new System.Diagnostics.Stopwatch();
            double tAll = 0;
            for (int f = 0; f < frames + warm; f++)
            {
                float t = f * 0.02f;
                view.Pose = new GliderPose
                {
                    BrakeLeft = 0.5f + 0.5f * Mathf.Sin(t),
                    BrakeRight = 0.5f + 0.5f * Mathf.Cos(t * 0.7f),
                    Speedbar = 0.5f + 0.5f * Mathf.Sin(t * 0.3f),
                    WeightShift = Mathf.Sin(t * 0.5f) * 0.6f,
                };
                view.StepTime = Dt;
                sw.Restart();
                view.Refresh();
                sw.Stop();
                if (f < warm) continue;
                tAll += sw.Elapsed.TotalMilliseconds;
            }
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[Ch'Mickair] Profil parapente (vol, tissu souple, pas 1/60 s) : {0:F3} ms par image (Refresh complet, moyenne sur {1} images, éditeur, CPU)", tAll / frames, frames));

            // Étalage / rangement : voile posée, tissu qui se couche et se relève.
            tAll = 0;
            for (int f = 0; f < frames + warm; f++)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(f * 0.05f);
                view.Pose = new GliderPose { WingLaidOut = true, Stowing = true, Stow = p, Kneel = Ramp(0f, 0.12f, p) * (1f - Ramp(0.88f, 1f, p)), Standing = true };
                view.GroundAnchored = false;
                view.StepTime = Dt;
                sw.Restart();
                view.Refresh();
                sw.Stop();
                if (f < warm) continue;
                tAll += sw.Elapsed.TotalMilliseconds;
            }
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[Ch'Mickair] Profil parapente (étalage et rangement, tissu souple) : {0:F3} ms par image (Refresh complet, moyenne sur {1} images, éditeur, CPU)", tAll / frames, frames));
        }

        /// <summary>Fermeture 50 % provoquée par la SIMULATION (ProvokeCollapse, tenue puis relâchée) : vol trimé en monde plat,
        /// la moitié gauche de la voile se replie (bord d'attaque sous l'aile, bout qui pend, suspentes détendues), puis se rouvre.
        /// Usage : unity_batch.sh -executeMethod ChMickair.EditorTools.SoftCanopyCaptures.Closure -captureDir <dossier></summary>
        public static void Closure()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v7";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();
            var pg = FlightBench.Make(WingSpec.Default(), 300f);
            var root = new GameObject("TestRoot").transform;
            var view = ParagliderView.Create(root, pg);
            view.GroundHeight = Flat;
            var cam = MakeCamera("CaptureCam", 50f);
            cam.enabled = false;
            // Le pilote vole : chaque image = deux pas de la simulation (120 Hz) puis un Refresh (tissu à 1/60 s).
            void Frame(int subSteps = 2)
            {
                for (int k = 0; k < subSteps; k++) pg.Step(FlightBench.Dt);
                view.SyncFromSim();
                view.StepTime = Dt;
                view.Refresh();
            }
            void Run(float seconds) { int n = Mathf.RoundToInt(seconds * 60f); for (int f = 0; f < n; f++) Frame(); }
            var look = new Vector3(0f, 4.4f, 0.4f);
            var camPos = new Vector3(-8.5f, 1.2f, 11.5f);
            Run(20f);
            ParagliderCaptures.Shot(cam, view, dir, "v7_fermeture_avant_3q", camPos, look, 50f);
            pg.ProvokeCollapse(-1, 0.5f, hold: true);
            Frame();
            Run(1.2f);
            ParagliderCaptures.Shot(cam, view, dir, "v7_fermeture_repli_1_3q", camPos, look, 50f);
            Run(2.5f);
            ParagliderCaptures.Shot(cam, view, dir, "v7_fermeture_repli_2_3q", camPos, look, 50f);
            pg.ReleaseCollapse();
            Run(1.0f);
            ParagliderCaptures.Shot(cam, view, dir, "v7_fermeture_rouvre_1_3q", camPos, look, 50f);
            Run(3.0f);
            ParagliderCaptures.Shot(cam, view, dir, "v7_fermeture_rouvre_2_3q", camPos, look, 50f);
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[Ch'Mickair] Fermeture : état {0}, fermeture collapsed {1:F2}", pg.CurrentState, pg.CollapsedFraction));
        }

        /// <summary>Vol stabilisé : vue 1re personne et 3/4 du pilote (mains, poulies, élévateurs).
        /// Usage : unity_batch.sh -executeMethod ChMickair.EditorTools.SoftCanopyCaptures.Hands -captureDir <dossier> ; préfixe -prefix.</summary>
        public static void Hands()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v7";
            string pre = ParagliderCaptures.Arg("-prefix") ?? "v7";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();
            var sim = GliderSimAdapter.CreateDisplayGlider();
            var root = new GameObject("TestRoot").transform;
            var view = ParagliderView.Create(root, sim);
            view.GroundHeight = Flat;
            var cam = MakeCamera("CaptureCam", 50f);
            var fcam = MakeCamera("FirstPersonCam", 60f);
            var fp = fcam.gameObject.AddComponent<FirstPersonView>();
            fp.Target = view;
            cam.enabled = false;
            fcam.enabled = false;
            view.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.identity);
            Settle(view, 1f, new GliderPose());
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, pre + "_vol_mains_1re_personne", 0f, 0f);
            ParagliderCaptures.Shot(cam, view, dir, pre + "_vol_mains_3q", new Vector3(-2.6f, 1.6f, 3.2f), new Vector3(0f, 0.6f, 0f), 42f);
            ParagliderCaptures.Shot(cam, view, dir, pre + "_vol_mains_pilote_3q", new Vector3(-1.5f, 0.75f, 2.2f), new Vector3(0f, 0.28f, 0.12f), 40f);
            // Freins à 50 % : les poignées descendent, la ligne de frein part de la poulie.
            Settle(view, 1f, new GliderPose { BrakeLeft = 0.5f, BrakeRight = 0.5f });
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, pre + "_frein50_1re_personne", 0f, 0f);
            ParagliderCaptures.Shot(cam, view, dir, pre + "_frein50_mains_3q", new Vector3(-2.6f, 1.6f, 3.2f), new Vector3(0f, 0.6f, 0f), 42f);
            Debug.Log("[Ch'Mickair] Captures des mains écrites dans " + Path.GetFullPath(dir));
        }

        /// <summary>Diagnostic : positions des mains, des poulies et des yeux dans le repère pilote (vol, bras hauts).</summary>
        public static void DiagHands()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sim = GliderSimAdapter.CreateDisplayGlider();
            var view = ParagliderView.Create(null, sim);
            view.transform.position = new Vector3(0f, 40f, 0f);
            view.Pose = new GliderPose();
            view.StepTime = Dt;
            view.Refresh();
            var p = view.Pilot;
            LineRig.RiserDirections(view.Wing, view.Wing.transform, view.Pilot.CarabinerLeft, view.Pilot.CarabinerRight, false, out var dl, out var dr);
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[Ch'Mickair] DiagMains oeil {0} · carab G {1} · rdir G {2} · poulie G {3} · poignee G {4} · main G {5} · epaule G {6}",
                p.EyeLocal, p.CarabinerLeft, dl, RiserGeometry.BrakePulley(p.CarabinerLeft, dl.normalized, p.HarnessRotation * Vector3.forward), p.GripLeft, p.GripLeft, Vector3.zero));
        }

        static float Ramp(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
