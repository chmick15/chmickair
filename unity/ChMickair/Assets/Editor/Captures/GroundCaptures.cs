using System;
using System.Globalization;
using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SN = System.Numerics;

// Captures v14 (retours client : gonflage temporisé, arrêt de course, bon posé debout, posé raté, menu « Au sol », crash
// sans rebond). Le parapente est piloté par la SIMULATION ; à chaque pas, le rapport max distance attache–pilote /
// longueur au repos et la vitesse verticale du pilote au sol sont journalisés.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.GroundCaptures.Run -captureDir <dossier absolu>
// (avec GPU, sans --nographics). Images 1600×900 : v14_sol_*.png.
namespace ChMickair.EditorTools
{
    public static class GroundCaptures
    {
        const float SimDt = 1f / 120f;
        const float FrameDt = 1f / 60f;
        const int W = 1600, H = 900;

        static readonly Vector3 CamGround3q = new Vector3(-6.5f, 4.5f, 9.5f), LookGround = new Vector3(0f, 0f, 0.8f);
        static readonly Vector3 CamPilot3q = new Vector3(-1.5f, 0.75f, 2.2f), LookPilot = new Vector3(0f, 0.28f, 0.12f);
        static readonly Vector3 CamSide = new Vector3(-12f, 4f, 0.5f), LookSide = new Vector3(0f, 4.2f, 0f);

        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v14";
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

                // 1. Gonflage temporisé : vent de face 15 km/h, la voile monte vite ; le pilote tient les freins au-delà
                // de 1 rad/s pour qu'elle n'aille pas devant. Image : voile tenue au-dessus de la tête, freins à mi-course.
                rig.NewInflation(new SN.Vector3(0f, 0f, 15f / 3.6f));
                rig.RunInflation(angleGoal: 1.25f, maxS: 6f, temper: true);
                rig.Shot("v14_sol_1_gonflage_temporise", CamSide, LookSide, 60f);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v14 suspentes au gonflage : rapport dessiné max {0:F4} (≤ 1,01), avant contrainte {1:F4}", rig.MaxRenderDrawn, rig.MaxRenderRaw));
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v14 gonflage temporisé : angle {0:F2} rad, vitesse angulaire {1:F2} rad/s, état {2}, pression {3:F2}, rapport max suspentes {4:F4}",
                    rig.Sim.InflationAngle, rig.Sim.InflationRate, rig.Sim.CurrentState, rig.Sim.PanelInflation[Paraglider.Panels / 2], rig.MaxRatio));

                // 2. Arrêt de course : pilote qui s'arrête de courir (calme), la voile recule et s'affaisse.
                rig.NewInflation(SN.Vector3.Zero);
                rig.RunInflation(angleGoal: 0.9f, maxS: 8f, temper: false);
                rig.Stop(4.5f);
                rig.Shot("v14_sol_2_arret_course", CamSide, LookSide, 60f);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v14 arrêt de course : angle {0:F2} rad après 4,5 s sans course, pression {1:F2}, état {2}, rapport max suspentes {3:F4}",
                    rig.Sim.InflationAngle, rig.Sim.PanelInflation[Paraglider.Panels / 2], rig.Sim.CurrentState, rig.MaxRatio));

                // 3. Bon posé : vent de face 3 m/s, arrondi ; le pilote reste debout, la voile se couche derrière lui.
                rig.NewFlight(new SN.Vector3(0f, 0f, 3f));
                rig.RunUntil(() => rig.Sim.CurrentState == Paraglider.State.Landed || rig.Sim.CurrentState == Paraglider.State.Crashed, 90f, flare: true);
                rig.Advance(0.6f);
                rig.Shot("v14_sol_3_bon_pose_debout", CamPilot3q, LookPilot, 40f);
                rig.Shot("v14_sol_3_bon_pose_vue_ensemble", CamGround3q, LookGround, 52f);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v14 bon posé : état {0}, debout {1}, vitesse verticale {2:F2} m/s, vitesse sol {3:F2} m/s, voile à plat {4}",
                    rig.Sim.CurrentState, rig.Sim.PilotState.Standing, rig.Sim.TouchdownVz, rig.Sim.TouchdownSpeed, rig.Sim.CanopyDown));

                // 4. Posé raté : air calme, sans arrondi (freins relâchés) : ≈ 10 m/s alignés au toucher, le pilote tombe.
                rig.NewFlight(SN.Vector3.Zero);
                rig.RunUntil(() => rig.Sim.CurrentState == Paraglider.State.Landed || rig.Sim.CurrentState == Paraglider.State.Crashed, 90f, flare: false);
                rig.Advance(0.8f);
                rig.Shot("v14_sol_4_pose_rate", CamGround3q, LookGround, 52f);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v14 posé raté : état {0}, vitesse sol au toucher {1:F2} m/s, vitesse verticale {2:F2} m/s, événement {3}",
                    rig.Sim.CurrentState, rig.Sim.TouchdownSpeed, rig.Sim.TouchdownVz, rig.Sim.EventText));

                // 5. Menu « Au sol » : s'ouvre seul après le posé raté (ici ouvert comme il l'est en jeu).
                var menu = new GroundActions(_ => { });
                rig.RunUntil(() => rig.Sim.CanopyDown, 8f);
                rig.Advance(0.5f);
                menu.Open(rig.Sim);
                rig.ShotWithUi(menu, "v14_sol_5_menu_actions");
                menu.Close();

                // 6. Crash sans rebond : chute verticale à 9 m/s ; après le contact, le pilote ne remonte pas.
                rig.NewFlight(SN.Vector3.Zero, crashVz: 9f);
                rig.RunUntil(() => rig.Sim.CurrentState == Paraglider.State.Crashed, 10f);
                rig.Advance(0.2f);
                rig.Shot("v14_sol_6_crash_sans_rebond_0", CamPilot3q, LookPilot, 40f);
                rig.Advance(1.5f);
                rig.Shot("v14_sol_6_crash_sans_rebond_1", CamGround3q, LookGround, 52f);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v14 crash : vitesse verticale max après contact {0:F4} m/s (sans rebond si ≤ 0), couché {1:F2}, voile à plat {2}",
                    rig.MaxRisingVy, rig.Sim.LyingFraction, rig.Sim.CanopyDown));
                // 7. Vol : suspentes dessinées ≤ 1,01 à chaque image (contrôle dans Tick ; le batch échoue sinon).
                rig.NewFlight(new SN.Vector3(0f, 0f, 3f));
                rig.Advance(12f);
                rig.Shot("v14_sol_7_vol_suspentes", CamSide, LookSide, 60f);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v14 suspentes en vol : rapport dessiné max {0:F4} (≤ 1,01), écart suspente–tissu max {1:F4} m (≤ 0,01), décalage corrigé max {2:F4} m, état {3}",
                    rig.MaxRenderDrawn, rig.MaxAttachGap, rig.MaxAttachCorrection, rig.Sim.CurrentState));
                Debug.Log("[Ch'Mickair] Captures v14 du sol écrites dans " + Path.GetFullPath(dir));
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

        /// <summary>Vent uniforme constant (captures) : la même atmosphère que les tests de la simulation.</summary>
        sealed class SteadyWind : Atmosphere
        {
            readonly SN.Vector3 _wind;
            public SteadyWind(SN.Vector3 wind) { _wind = wind; }
            public override SN.Vector3 WindAt(SN.Vector3 worldPos, float timeS) => _wind;
        }

        /// <summary>Simulation et vue pour les captures au sol ; journal du rapport max des suspentes et de la remontée du pilote au sol.</summary>
        /// <summary>Menu « Au sol » après un posé sous secours (v20) : le secours posé se remballe en première ligne, la
        /// voile et le départ sont grisés, avec la raison à l'écran.</summary>
        public static void RescueMenu(string dir, int downPresses = 0)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();
            var rig = new GroundRig(dir);
            rig.NewFlight(SN.Vector3.Zero);
            rig.Sim.Rescue.Equipped = true;
            Debug.Assert(rig.Sim.DeployRescue(), "secours refusé");
            rig.RunUntil(() => rig.Sim.CurrentState == Paraglider.State.Landed, 120f);
            rig.Advance(0.5f);
            var menu = new GroundActions(_ => { });
            menu.Open(rig.Sim);
            // v23 : ↓ répété (flèches) : le focus descend jusqu'à « Fermer » (cycle ↑↓).
            for (int i = 0; i < downPresses; i++) menu.Handle(new PlayInput { MenuDownPressed = true });
            rig.ShotWithUi(menu, "v20_menu_sol_secours_deploye");
            menu.Close();
            Debug.Log("[Ch'Mickair] v20 menu Au sol : état " + rig.Sim.CurrentState + ", secours posé " + rig.Sim.Rescue.Used +
                      ", voile pliable " + rig.Sim.CanFold);
        }

        sealed class GroundRig
        {
            readonly string _dir;
            readonly Camera _cam;
            readonly FirstPersonView _fp;
            ParagliderView _view;
            public Paraglider Sim { get; private set; }
            public float MaxRatio { get; private set; }
            /// <summary>Plus grande vitesse verticale positive du pilote, une fois les pieds au sol (crash).</summary>
            public float MaxRisingVy { get; private set; }
            /// <summary>Rendu : plus grand rapport attache–maillon avant contrainte (ce que le tissu tendrait) et après (dessiné).</summary>
            public float MaxRenderRaw { get; private set; }
            public float MaxRenderDrawn { get; private set; }
            /// <summary>Écart max (m) entre une suspente dessinée et le point du tissu qu'elle représente (contrôle ≤ 1 cm).</summary>
            public float MaxAttachGap { get; private set; }
            /// <summary>Décalage max corrigé (m) de l'ancienne attache rigide par rapport au tissu affiché.</summary>
            public float MaxAttachCorrection { get; private set; }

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
                var fcam = fpGo.AddComponent<Camera>();
                fcam.farClipPlane = 5000f;
                var fd = fpGo.AddComponent<UniversalAdditionalCameraData>();
                fd.renderPostProcessing = true;
                fd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                _cam.enabled = false;
                fcam.enabled = false;
                _fp = fpGo.AddComponent<FirstPersonView>();
            }

            /// <summary>Nouvelle simulation (sol plat à 0 m) et sa vue ; la précédente est retirée.</summary>
            void NewView(WingSpec spec, SN.Vector3 wind)
            {
                if (_view != null) UnityEngine.Object.DestroyImmediate(_view.gameObject);
                var hf = Heightfield.FromArrays(-2000f, -2000f, 25f, 161, new float[161 * 161]);
                Sim = new Paraglider(spec, hf, new SteadyWind(wind));
                _view = ParagliderView.Create(null, Sim);
                _view.GroundHeight = (x, z) => 0f;
                _view.transform.position = new Vector3(0f, 40f, 0f);
                _fp.Target = _view;
                MaxRatio = 0f;
                MaxRisingVy = float.NegativeInfinity;
                MaxRenderRaw = 0f;
                MaxRenderDrawn = 0f;
                MaxAttachGap = 0f;
                MaxAttachCorrection = 0f;
            }

            /// <summary>Voile étalée au point d'origine, pilote debout, prête à gonfler (vent `wind`, m/s).</summary>
            public void NewInflation(SN.Vector3 wind)
            {
                NewView(WingSpec.BiosS(), wind);
                Sim.PrepareLaunch(SN.Vector3.Zero, 0f);
            }

            /// <summary>Vol de 40 m (chute verticale à `crashVz` si > 0), vent `wind`, puis arrondi ou non (`RunUntil`).</summary>
            public void NewFlight(SN.Vector3 wind, float crashVz = 0f)
            {
                NewView(WingSpec.BiosS(), wind);
                if (crashVz > 0f)
                {
                    Sim.StartInFlight(new SN.Vector3(0f, 1.5f, 0f), 0f);
                    Sim.Pilot.Velocity = new SN.Vector3(0f, -crashVz, 0f);
                    Sim.Canopy.Velocity = Sim.Pilot.Velocity;
                }
                else Sim.StartInFlight(new SN.Vector3(0f, 40f, 0f), 0f);
            }

            /// <summary>Gonflage jusqu'à `angleGoal` (rad) ou `maxS` : pas de course et tirage des A ; `temper` : les freins
            /// tenus à mi-course dès que la voile monte à plus de 1 rad/s (le pilote tempère).</summary>
            public void RunInflation(float angleGoal, float maxS, bool temper)
            {
                int n = Mathf.RoundToInt(maxS / FrameDt);
                for (int i = 0; i < n && Sim.InflationAngle < angleGoal; i++)
                {
                    Sim.RunInput = 1f;
                    Sim.RaiseInput = 1f;
                    float b = temper && Sim.InflationRate > 1f ? 0.5f : 0f;
                    Sim.CmdBrakeLeft = Sim.CmdBrakeRight = b;
                    Tick();
                    if (Sim.CurrentState != Paraglider.State.Inflating) break;
                }
                // Les freins tenus à mi-course pendant la pause : le pilote tempère (la voile reste au zénith).
                if (temper) Sim.CmdBrakeLeft = Sim.CmdBrakeRight = 0.5f;
                Advance(0.2f);
            }

            /// <summary>Arrêt de course (pilote immobile, bras hauts) pendant `seconds` : la voile retombe.</summary>
            public void Stop(float seconds)
            {
                Sim.RunInput = 0f;
                Sim.RaiseInput = 0f;
                Sim.CmdBrakeLeft = Sim.CmdBrakeRight = 0f;
                Advance(seconds);
            }

            /// <summary>Plus grand rapport distance attache–pilote / longueur au repos (14 suspentes), voile au gonflage
            /// (pose cinématique) ou posée / crashée (pose de la simulation).</summary>
            float LineRatio()
            {
                float m = 0f;
                var shift = new SN.Vector3(-Sim.WeightShiftActual * Paraglider.WeightShiftM, 0f, 0f);
                if (Sim.CurrentState == Paraglider.State.Inflating)
                {
                    var p = Sim.InflationCanopyTransform();
                    foreach (var ln in Sim.Lines)
                        m = Mathf.Max(m, SN.Vector3.Distance(p.Apply(ln.CanopyPoint), Sim.ToWorld(Sim.Pilot.ToWorld(ln.PilotPoint + shift))) / ln.RestLength);
                    return m;
                }
                foreach (var ln in Sim.Lines)
                    m = Mathf.Max(m, SN.Vector3.Distance(Sim.Pilot.ToWorld(ln.PilotPoint + shift), Sim.Canopy.ToWorld(ln.CanopyPoint)) / ln.RestLength);
                return m;
            }

            void Tick()
            {
                Sim.Step(SimDt);
                Sim.Step(SimDt);
                MaxRatio = Mathf.Max(MaxRatio, LineRatio());
                if (Sim.FeetOnGround && (Sim.CurrentState == Paraglider.State.Crashed || Sim.CurrentState == Paraglider.State.Settling))
                    MaxRisingVy = Mathf.Max(MaxRisingVy, Sim.Pilot.Velocity.Y);
                _view.SyncFromSim();
                _view.StepTime = FrameDt;
                _view.Refresh();
                // Rendu : les suspentes dessinées ne dépassent jamais leur longueur au repos (1,01). Sinon, le batch échoue.
                var lines = _view.Lines;
                MaxRenderRaw = Mathf.Max(MaxRenderRaw, lines.LastStretchRaw);
                MaxRenderDrawn = Mathf.Max(MaxRenderDrawn, lines.LastDrawnRatio);
                if (lines.LastDrawnRatio > 1.01f)
                    throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                        "[Ch'Mickair] suspentes dessinées étirées : rapport {0:F4} (> 1,01) à l'état {1}", lines.LastDrawnRatio, Sim.CurrentState));
                // Suspente dessinée contre point du tissu : ≤ 1 cm, sinon le batch échoue.
                float gap = _view.Wing.DrawnGap();
                MaxAttachGap = Mathf.Max(MaxAttachGap, gap);
                MaxAttachCorrection = Mathf.Max(MaxAttachCorrection, _view.Wing.MaxAttachCorrection);
                if (gap > 0.01f)
                    throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                        "[Ch'Mickair] suspente dessinée à {0:F4} m du tissu (> 0,01) à l'état {1}", gap, Sim.CurrentState));
            }

            public void Advance(float seconds)
            {
                int n = Mathf.RoundToInt(seconds / FrameDt);
                for (int i = 0; i < n; i++) Tick();
            }

            /// <summary>Avance jusqu'à la condition (au plus `maxS` secondes simulées). `flare` : freinage progressif près du sol.</summary>
            public void RunUntil(Func<bool> done, float maxS, bool flare = false)
            {
                int n = Mathf.RoundToInt(maxS / FrameDt);
                for (int i = 0; i < n && !done(); i++)
                {
                    if (flare)
                    {
                        float b = Mathf.Clamp01((3f - Sim.HeightAboveGround()) / 2.6f);
                        Sim.CmdBrakeLeft = Sim.CmdBrakeRight = b;
                    }
                    Tick();
                }
            }

            public void Shot(string name, Vector3 camOffset, Vector3 lookOffset, float fov)
                => ParagliderCaptures.Shot(_cam, _view, _dir, name, camOffset, lookOffset, fov);

            /// <summary>Capture avec l'interface de jeu (menu « Au sol ») superposée, comme à l'écran.</summary>
            public void ShotWithUi(GroundActions menu, string name)
            {
                var root = _view.transform.position;
                _cam.transform.position = root + CamGround3q;
                _cam.transform.rotation = Quaternion.LookRotation(root + LookGround - _cam.transform.position, Vector3.up);
                _cam.fieldOfView = 52f;
                var tex = HudCapture.Frame(_cam, W, H);
                File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}
