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
using SN = System.Numerics;

// Captures v11 (retours client : suspentes qui s'étirent après chute, étalage impossible après crash ou posé).
// Le parapente est piloté par la SIMULATION : crash, voile retournée (autour des mousquetons), remise au frein tenu,
// relevé du pilote. À chaque image, le rapport max distance attache–pilote / longueur au repos est journalisé.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V11GroundCaptures.Run -captureDir <dossier absolu>
// (avec GPU, sans --nographics). Images 1600×900 : v11_sol_*.png.
namespace ChMickair.EditorTools
{
    public static class V11GroundCaptures
    {
        const float SimDt = 1f / 120f;
        const float FrameDt = 1f / 60f;

        static readonly Vector3 CamGround3q = new Vector3(-6.5f, 4.5f, 9.5f), LookGround = new Vector3(0f, 0f, 0.8f);
        static readonly Vector3 CamCrash3q = new Vector3(4.5f, 2.4f, -4.5f), LookCrash = new Vector3(0f, 0.3f, 0f);
        static readonly Vector3 CamPilot3q = new Vector3(-1.5f, 0.75f, 2.2f), LookPilot = new Vector3(0f, 0.28f, 0.12f);
        static readonly Vector3 CamTop = new Vector3(0f, 12f, 4f), LookTop = new Vector3(0f, 0f, 0.5f);

        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v11";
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
                var rig = new GroundRig(dir);

                // 1. Crash : glissade, pilote couché, voile qui s'affale.
                rig.NewGlider();
                rig.Sim.StartInFlight(new SN.Vector3(0f, 1.5f, 0f), 0f);
                rig.Sim.Pilot.Velocity = new SN.Vector3(0f, -9f, 0f);
                rig.Sim.Canopy.Velocity = new SN.Vector3(0f, -9f, 0f);
                rig.RunUntil(() => rig.Sim.CurrentState == Paraglider.State.Crashed, 10f);
                rig.Advance(0.25f);
                rig.Shot("v11_sol_1_crash_glissade", CamPilot3q, LookPilot, 40f);
                rig.RunUntil(() => rig.Sim.LyingFraction >= 0.99f, 4f);
                rig.RunUntil(() => rig.Sim.CanopyDown, 8f);
                rig.Advance(0.5f);
                rig.Shot("v11_sol_2_crash_voile_posee", CamGround3q, LookGround, 52f);
                rig.Shot("v11_sol_2_crash_dessus", CamTop, LookTop, 50f);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v11 crash : couché {0:F2}, voile à plat {1}, état {2}, rapport max suspentes {3:F3}",
                    rig.Sim.LyingFraction, rig.Sim.CanopyDown, rig.Sim.CurrentState, rig.MaxRatio));

                // 2. Voile retournée (dessous dessus) autour des mousquetons ; frein tenu : remise.
                rig.TurnAboutCarabiners(SN.Quaternion.CreateFromAxisAngle(SN.Vector3.UnitX, MathF.PI));
                rig.Advance(0.25f);
                rig.Shot("v11_sol_3_retournee", CamGround3q, LookGround, 52f);
                rig.Sim.CmdBrakeLeft = rig.Sim.CmdBrakeRight = 0.6f;
                rig.RunUntil(() => rig.Sim.RightingProgress >= 0.3f, 6f);
                rig.Shot("v11_sol_4_remise_30", CamGround3q, LookGround, 52f);
                rig.RunUntil(() => rig.Sim.RightingProgress >= 0.7f, 6f);
                rig.Shot("v11_sol_5_remise_70", CamGround3q, LookGround, 52f);
                rig.RunUntil(() => !rig.Sim.CanopyNeedsRighting && rig.Sim.RightingProgress <= 0f, 8f);
                rig.Sim.CmdBrakeLeft = rig.Sim.CmdBrakeRight = 0f;
                rig.Advance(0.5f);
                rig.Shot("v11_sol_6_remise_fini", CamGround3q, LookGround, 52f);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v11 remise : normale {0:F2}, face au vent {1}, à remettre {2}, rapport max suspentes {3:F3}",
                    rig.Sim.Canopy.AxisY.Y, rig.Sim.CanopyFacingWind, rig.Sim.CanopyNeedsRighting, rig.MaxRatio));

                // 3. Relevé : le pilote se remet debout (voile immobile), puis départ possible.
                rig.RunUntil(() => rig.Sim.CanStandUp, 5f);
                rig.Sim.StandUp();
                rig.RunUntil(() => rig.Sim.StandingUp && rig.Sim.LyingFraction <= 0.5f, 3f);
                rig.Shot("v11_sol_7_releve_mi", CamPilot3q, LookPilot, 40f);
                rig.RunUntil(() => rig.Sim.CurrentState == Paraglider.State.Landed, 3f);
                rig.Advance(0.5f);
                rig.Shot("v11_sol_8_debout", CamPilot3q, LookPilot, 40f);
                rig.Shot("v11_sol_9_debout_vue_ensemble", CamGround3q, LookGround, 52f);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v11 relevé : état {0}, départ possible {1}, rapport max suspentes {2:F3} (tolérance 1,01)",
                    rig.Sim.CurrentState, rig.Sim.CanRelaunchFromLanded, rig.MaxRatio));
                Debug.Log("[Ch'Mickair] Captures v11 du sol écrites dans " + Path.GetFullPath(dir));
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

        /// <summary>Simulation et vue pour les captures au sol ; mesure du rapport max des suspentes à chaque pas.</summary>
        sealed class GroundRig
        {
            readonly string _dir;
            readonly Camera _cam, _fcam;
            readonly FirstPersonView _fp;
            ParagliderView _view;
            public Paraglider Sim { get; private set; }
            public float MaxRatio { get; private set; }

            public GroundRig(string dir)
            {
                _dir = dir;
                var camGo = new GameObject("CaptureCam");
                _cam = camGo.AddComponent<Camera>();
                _cam.nearClipPlane = 0.03f;
                _cam.farClipPlane = 5000f;
                var d = camGo.AddComponent<UniversalAdditionalCameraData>();
                d.renderPostProcessing = true;
                d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                var fpGo = new GameObject("FirstPersonCam");
                _fcam = fpGo.AddComponent<Camera>();
                _fcam.farClipPlane = 5000f;
                var fd = fpGo.AddComponent<UniversalAdditionalCameraData>();
                fd.renderPostProcessing = true;
                fd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                _cam.enabled = false;
                _fcam.enabled = false;
                _fp = fpGo.AddComponent<FirstPersonView>();
            }

            /// <summary>Nouvelle simulation (sol plat à 0 m) et sa vue ; la précédente est retirée.</summary>
            public void NewGlider()
            {
                if (_view != null) UnityEngine.Object.DestroyImmediate(_view.gameObject);
                var hf = Heightfield.FromArrays(-2000f, -2000f, 25f, 161, new float[161 * 161]);
                Sim = new Paraglider(WingSpec.BiosS(), hf, new Atmosphere());
                _view = ParagliderView.Create(null, Sim);
                _view.GroundHeight = (x, z) => 0f;
                _view.transform.position = new Vector3(0f, 40f, 0f);
                _fp.Target = _view;
                MaxRatio = 0f;
            }

            /// <summary>Tourne la voile autour des mousquetons (suspentes conservées), comme une voile menée par ses lignes.</summary>
            public void TurnAboutCarabiners(SN.Quaternion turn)
            {
                var c = Sim.Pilot.ToWorld(new SN.Vector3(0f, 0.42f, 0f));
                var local = SN.Vector3.Transform(c - Sim.Canopy.Position, SN.Quaternion.Conjugate(Sim.Canopy.Orientation));
                Sim.Canopy.Orientation = SN.Quaternion.Normalize(turn * Sim.Canopy.Orientation);
                Sim.Canopy.Position = c - SN.Vector3.Transform(local, Sim.Canopy.Orientation);
            }

            /// <summary>Plus grand rapport distance attache–pilote / longueur au repos (14 suspentes).</summary>
            float LineRatio()
            {
                float m = 0f;
                var shift = new SN.Vector3(-Sim.WeightShiftActual * Paraglider.WeightShiftM, 0f, 0f);
                foreach (var ln in Sim.Lines)
                {
                    float r = SN.Vector3.Distance(Sim.Pilot.ToWorld(ln.PilotPoint + shift), Sim.Canopy.ToWorld(ln.CanopyPoint)) / ln.RestLength;
                    m = Mathf.Max(m, r);
                }
                return m;
            }

            void Tick()
            {
                Sim.Step(SimDt);
                Sim.Step(SimDt);
                MaxRatio = Mathf.Max(MaxRatio, LineRatio());
                _view.SyncFromSim();
                _view.StepTime = FrameDt;
                _view.Refresh();
            }

            public void Advance(float seconds)
            {
                int n = Mathf.RoundToInt(seconds / FrameDt);
                for (int i = 0; i < n; i++) Tick();
            }

            /// <summary>Avance jusqu'à la condition (au plus `maxS` secondes simulées). Le frein est tenu par l'appelant.</summary>
            public void RunUntil(Func<bool> done, float maxS)
            {
                int n = Mathf.RoundToInt(maxS / FrameDt);
                for (int i = 0; i < n && !done(); i++) Tick();
            }

            public void Shot(string name, Vector3 camOffset, Vector3 lookOffset, float fov)
                => ParagliderCaptures.Shot(_cam, _view, _dir, name, camOffset, lookOffset, fov);
        }
    }
}
