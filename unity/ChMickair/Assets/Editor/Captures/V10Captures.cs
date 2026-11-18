using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.Glider;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SN = System.Numerics;

// Captures v10 (retours client : oreilles, pilote couché, remise de la voile, voile posée). Le parapente est
// piloté par la SIMULATION (commandes, crash, posé, voile retournée), la vue suit : aucune pose forcée.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V10Captures.Glider -captureDir <dossier>
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V10Captures.Hud -captureDir <dossier>
// (sans --nographics : il faut le GPU pour rendre). Images 1600×900.
namespace ChMickair.EditorTools
{
    public static class V10Captures
    {
        const int W = 1600, H = 900;
        const float SimDt = 1f / 120f;
        const float FrameDt = 1f / 60f;

        // Cadrages (décalages depuis la racine du pilote, comme ParagliderCaptures).
        static readonly Vector3 CamWing3q = new Vector3(-8.5f, 1.2f, 11.5f), LookWing = new Vector3(0f, 4.4f, 0.4f);
        static readonly Vector3 CamFront = new Vector3(0.6f, 2.6f, 13.5f), LookFront = new Vector3(0f, 4.2f, 0.2f);
        static readonly Vector3 CamPilot3q = new Vector3(-1.5f, 0.75f, 2.2f), LookPilot = new Vector3(0f, 0.28f, 0.12f);
        static readonly Vector3 CamGround3q = new Vector3(-6.5f, 4.5f, 9.5f), LookGround = new Vector3(0f, 0f, 0.8f);
        static readonly Vector3 CamTop = new Vector3(0f, 12f, 4f), LookTop = new Vector3(0f, 0f, 0.5f);

        public static void Glider()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v10";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float oldShadow = urp != null ? urp.shadowDistance : 0f;
            int oldCascades = urp != null ? urp.shadowCascadeCount : 0;
            try
            {
                if (urp != null)
                {
                    urp.shadowDistance = 30f;   // ombres nettes sur le pilote (réglage de rendu temporaire)
                    urp.shadowCascadeCount = 2;
                }
                ParagliderCaptures.SetupWorld();
                var rig = new Rig(dir);

                // 1. Vol de contrôle, puis oreilles tirées (commande de la simulation).
                rig.NewGlider();
                rig.Sim.StartInFlight(new SN.Vector3(0f, 40f, 0f), 0f);
                rig.Advance(6f);
                rig.Shot("v10_vol_3q", CamWing3q, LookWing, 50f);
                rig.Shot("v10_vol_face", CamFront, LookFront, 46f);
                rig.Sim.BigEars = true;
                rig.Advance(4f);
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v10 oreilles : part d'envergure repliée {0:P1}, repli par panneau max {1:F2}, voile {2:P0} gonflée, état {3}",
                    rig.Sim.EarsSpanShare, Max(rig.Sim.PanelEarsFold), rig.Sim.CollapsedFraction, rig.Sim.CurrentState));
                rig.Shot("v10_oreilles_3q", CamWing3q, LookWing, 50f);
                rig.Shot("v10_oreilles_face", CamFront, LookFront, 46f);
                rig.Shot("v10_oreilles_pilote_3q", CamPilot3q, LookPilot, 40f);
                rig.Fps("v10_oreilles_1re_personne", 0f, 62f);
                rig.Sim.BigEars = false;
                rig.Advance(3f);

                // 2. Crash : le pilote glisse, s'arrête et se couche ; la voile s'affale à côté.
                rig.NewGlider();
                rig.Sim.StartInFlight(new SN.Vector3(0f, 1.5f, 0f), 0f);
                rig.Sim.Pilot.Velocity = new SN.Vector3(0f, -9f, 0f);
                rig.Sim.Canopy.Velocity = new SN.Vector3(0f, -9f, 0f);
                rig.RunUntil(() => rig.Sim.CurrentState == Paraglider.State.Crashed, 10f);
                rig.Advance(0.25f);
                rig.Shot("v10_crash_glissade_3q", CamPilot3q, LookPilot, 40f);
                rig.RunUntil(() => rig.Sim.LyingFraction >= 0.99f, 4f);
                rig.Shot("v10_crash_couche_3q", new Vector3(4.5f, 2.4f, -4.5f), new Vector3(0f, 0.3f, 0f), 50f);
                rig.Shot("v10_crash_couche_pres", new Vector3(3.2f, 1.2f, -2.6f), new Vector3(0f, 0.25f, 0f), 42f);
                rig.RunUntil(() => rig.Sim.CanopyDown, 8f);
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v10 crash : couché {0:F2}, corps au repos {1}, voile à plat {2}, état {3}",
                    rig.Sim.LyingFraction, rig.Sim.PilotAtRest, rig.Sim.CanopyDown, rig.Sim.CurrentState));
                rig.Shot("v10_crash_voile_affalee_3q", new Vector3(-10f, 5.5f, 14f), new Vector3(0f, 0.6f, -1.0f), 50f);
                rig.Fps("v10_crash_1re_personne", 0f, -25f);

                // 3. Posé : la voile s'affale à plat (pas de cellule dressée).
                rig.NewGlider();
                rig.Sim.StartInFlight(new SN.Vector3(0f, 40f, 0f), 0f);
                rig.RunUntil(() => rig.Sim.CurrentState == Paraglider.State.Settling || rig.Sim.CurrentState == Paraglider.State.Crashed
                                   || rig.Sim.CurrentState == Paraglider.State.Landed, 90f,
                             () => rig.Sim.CmdBrakeLeft = rig.Sim.CmdBrakeRight = Mathf.Clamp01((3f - rig.Sim.HeightAboveGround()) / 2.6f));
                rig.Sim.CmdBrakeLeft = rig.Sim.CmdBrakeRight = 0f;
                rig.Advance(1.2f);
                rig.Shot("v10_posee_affalement_1s", CamWing3q, LookWing, 50f);
                rig.RunUntil(() => rig.Sim.CurrentState == Paraglider.State.Landed && rig.Sim.CanopyDown, 30f);
                rig.Advance(0.5f);
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v10 posé : état {0}, voile à plat {1}, normale verticale {2:F2}",
                    rig.Sim.CurrentState, rig.Sim.CanopyDown, rig.Sim.Canopy.AxisY.Y));
                rig.Shot("v10_posee_a_plat_3q", CamGround3q, LookGround, 52f);
                rig.Shot("v10_posee_a_plat_dessus", CamTop, LookTop, 50f);
                rig.Shot("v10_posee_pilote_3q", CamPilot3q, LookPilot, 40f);

                // 4. Remise : voile retournée (dessous dessus), frein tenu des deux mains ; le pilote tire, la voile tourne.
                rig.Sim.Canopy.Orientation = SN.Quaternion.CreateFromAxisAngle(SN.Vector3.UnitX, MathF.PI) * rig.Sim.Canopy.Orientation;
                rig.Advance(1f);
                rig.Shot("v10_remise_0_renversee_3q", CamGround3q, LookGround, 52f);
                rig.Shot("v10_remise_0_pilote_3q", CamPilot3q, LookPilot, 40f);
                rig.Sim.CmdBrakeLeft = rig.Sim.CmdBrakeRight = 0.9f;
                rig.RunUntil(() => rig.Sim.RightingProgress >= 0.3f, 6f);
                rig.Shot("v10_remise_30_3q", CamGround3q, LookGround, 52f);
                rig.Shot("v10_remise_30_pilote_3q", CamPilot3q, LookPilot, 40f);
                rig.RunUntil(() => rig.Sim.RightingProgress >= 0.7f, 6f);
                rig.Shot("v10_remise_70_3q", CamGround3q, LookGround, 52f);
                rig.Shot("v10_remise_70_pilote_3q", CamPilot3q, LookPilot, 40f);
                rig.RunUntil(() => !rig.Sim.CanopyNeedsRighting && rig.Sim.RightingProgress <= 0f, 8f);
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v10 remise : normale {0:F2}, face au vent {1}, à remettre {2}",
                    rig.Sim.Canopy.AxisY.Y, rig.Sim.CanopyFacingWind, rig.Sim.CanopyNeedsRighting));
                rig.Sim.CmdBrakeLeft = rig.Sim.CmdBrakeRight = 0f;
                rig.Advance(0.5f);
                rig.Shot("v10_remise_fini_3q", CamGround3q, LookGround, 52f);
                rig.Shot("v10_remise_fini_pilote_3q", CamPilot3q, LookPilot, 40f);
                Debug.Log("[Ch'Mickair] Captures v10 du parapente écrites dans " + Path.GetFullPath(dir));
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

        /// <summary>HUD : la remise de la voile dans le jeu (« Remise de la voile… N % »), sur le vrai relief de la vallée.
        /// La voile posée est retournée, le frein tenu des deux côtés : la barre de progression s'affiche.</summary>
        public static void Hud()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v10";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var cam = boot.Cam;
            GameSettings.SetViewMode(true, 2);   // 3e personne : pilote et voile visibles
            boot.StartFlightForBench(6f, 0f);
            var pg = boot.Parapente;

            // Atterrissage : freins des deux mains près du sol (automatique).
            float t = 0f;
            while (pg.CurrentState != Paraglider.State.Landed && pg.CurrentState != Paraglider.State.Crashed
                   && pg.CurrentState != Paraglider.State.InTree && t < 90f)
            {
                bool flare = pg.HeightAboveGround() < 3f;
                boot.Frame(FrameDt, new PlayInput { Flight = new FlightInput { BrakeLeftKey = flare, BrakeRightKey = flare } });
                t += FrameDt;
            }
            Debug.Log($"[Ch'Mickair] v10 HUD : état après l'approche {pg.CurrentState}, t = {t:0.0} s");
            if (pg.CurrentState != Paraglider.State.Landed) return;
            for (int i = 0; i < (int)(8f / FrameDt); i++) boot.Frame(FrameDt, new PlayInput());

            // Voile retournée, remise par frein tenu des deux côtés.
            pg.Canopy.Orientation = SN.Quaternion.CreateFromAxisAngle(SN.Vector3.UnitX, MathF.PI) * pg.Canopy.Orientation;
            var hold = new PlayInput { Flight = new FlightInput { BrakeLeftKey = true, BrakeRightKey = true } };
            bool shot50 = false;
            for (int i = 0; i < (int)(8f / FrameDt) && (pg.CanopyNeedsRighting || pg.RightingProgress > 0f); i++)
            {
                boot.Frame(FrameDt, hold);
                if (!shot50 && pg.RightingProgress >= 0.5f)
                {
                    shot50 = true;
                    Shot(cam, dir, "v10_hud_remise_50");
                }
            }
            Debug.Log($"[Ch'Mickair] v10 HUD : fin de la remise après 8 s, à remettre {pg.CanopyNeedsRighting}, face au vent {pg.CanopyFacingWind}");
            Shot(cam, dir, "v10_hud_remise_fini");
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static float Max(float[] v)
        {
            float m = float.MinValue;
            foreach (var x in v) m = Mathf.Max(m, x);
            return m;
        }

        /// <summary>Caméras (extérieure et 1re personne) et pas de simulation : chaque pas avance la sim de deux
        /// sous-pas (120 Hz) puis la vue, comme LateUpdate en jeu.</summary>
        sealed class Rig
        {
            readonly string _dir;
            readonly Camera _cam, _fcam;
            readonly FirstPersonView _fp;
            public Paraglider Sim { get; private set; }
            ParagliderView _view;

            public Rig(string dir)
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
            public void NewGlider(Atmosphere atmosphere = null)
            {
                if (_view != null) UnityEngine.Object.DestroyImmediate(_view.gameObject);
                var hf = Heightfield.FromArrays(-2000f, -2000f, 25f, 161, new float[161 * 161]);
                Sim = new Paraglider(WingSpec.BiosS(), hf, atmosphere ?? new Atmosphere());
                _view = ParagliderView.Create(null, Sim);
                _view.GroundHeight = (x, z) => 0f;
                _view.transform.position = new Vector3(0f, 40f, 0f);
                _fp.Target = _view;
            }

            void Tick(Action beforeStep = null)
            {
                beforeStep?.Invoke();
                Sim.Step(SimDt);
                Sim.Step(SimDt);
                _view.SyncFromSim();
                _view.StepTime = FrameDt;
                _view.Refresh();
            }

            public void Advance(float seconds)
            {
                int n = Mathf.RoundToInt(seconds / FrameDt);
                for (int i = 0; i < n; i++) Tick();
            }

            /// <summary>Avance jusqu'à la condition (au plus `maxS` secondes simulées).</summary>
            public void RunUntil(Func<bool> done, float maxS, Action beforeStep = null)
            {
                int n = Mathf.RoundToInt(maxS / FrameDt);
                for (int i = 0; i < n && !done(); i++) Tick(beforeStep);
            }

            public void Shot(string name, Vector3 camOffset, Vector3 lookOffset, float fov)
                => ParagliderCaptures.Shot(_cam, _view, _dir, name, camOffset, lookOffset, fov);

            public void Fps(string name, float yaw, float pitch)
                => ParagliderCaptures.FirstPerson(_fcam, _fp, _view, _dir, name, yaw, pitch);
        }
    }
}
