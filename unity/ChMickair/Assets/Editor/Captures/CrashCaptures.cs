using System;
using System.Globalization;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SN = System.Numerics;

// Banc du crash (retours client v12) : voile après un crash à ~5 g, dans la scène Vallee (vrai relief de la région).
//   (a) plat près de l'atterrissage de Saint-Aile, vent de face 10 km/h ;
//   (b) pente raide enneigée vers le Pic du Cumulus (≈ 35°), vent faible 1 km/h.
// Chaque cas : vol court, crash (chute verticale à 7 m/s au sol), captures toutes les 0,5 s pendant 8 s, remise au
// frein tenu, relevé, puis départ (RelaunchFromLanded) ou rangement (StartFolding). La simulation est pilotée comme
// en jeu (Step à 120 Hz, deux pas par image) ; la vue est synchronisée à chaque image (SyncFromSim + Refresh).
// Contrôles (échec = code de sortie 1) : rapport max des suspentes ≤ 1,01 ; allongement max des arêtes du tissu
// ≤ 1,3 × repos ; la voile est couchée en ≤ 5 s après le crash.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.CrashCaptures.Run -captureDir <dossier absolu>
// Images 1600×900 : v12_crash_*.png.
namespace ChMickair.EditorTools
{
    public static class CrashCaptures
    {
        const float SimDt = 1f / 120f;
        const float FrameDt = 1f / 60f;
        const float LineTolerance = 1.01f;
        const float StretchTolerance = 1.3f;
        const float LieDeadlineS = 5f;

        static readonly Vector3 CamNear3q = new Vector3(-6.5f, 4.0f, 9.0f), LookNear = new Vector3(0f, 0.2f, 0.5f);
        static readonly Vector3 CamWide = new Vector3(-22f, 14f, 26f), LookWide = new Vector3(0f, 0f, 0f);
        static readonly Vector3 CamTop = new Vector3(0f, 14f, 4f), LookTop = new Vector3(0f, 0f, 0.5f);
        static readonly Vector3 CamPilot3q = new Vector3(-1.5f, 0.75f, 2.2f), LookPilot = new Vector3(0f, 0.28f, 0.12f);

        static int _failures;

        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v12";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var region = RegionData.Load(System.IO.Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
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
                var rig = new Rig(region, dir);

                // (a) Plat près de l'atterrissage de Saint-Aile, vent de face 10 km/h (2,8 m/s).
                var land = region.Poi("atterro_saint_aile");
                rig.Case("a_plat", land.X, land.Z, new SN.Vector3(0f, 0f, 2.8f), 0f, "a");

                // (b) Pente raide enneigée du Pic du Cumulus, vent faible 1 km/h.
                var summit = region.Poi("pic_cumulus");
                FindSteep(region, summit.X, summit.Z, out float sx, out float sz, out float slopeDeg, out float headingRad);
                rig.Case("b_pente", sx, sz, new SN.Vector3(0f, 0f, 0.28f), headingRad, "b");

                if (_failures > 0)
                {
                    Debug.LogError($"[Ch'Mickair] ÉCHEC du banc crash : {_failures} contrôle(s) hors tolérance (captures dans {Path.GetFullPath(dir)}).");
                    EditorApplication.Exit(1);
                    return;
                }
                Debug.Log("[Ch'Mickair] Banc crash OK : captures écrites dans " + Path.GetFullPath(dir));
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

        /// <summary>Point de pente la plus proche de 35° autour du sommet (rayon 1 km, altitude 2 900-3 100 m si possible).
        /// Cap : face à la plus grande pente (pilote qui descend la pente).</summary>
        static void FindSteep(RegionData region, float cx, float cz, out float x, out float z, out float slopeDeg, out float headingRad)
        {
            x = cx; z = cz; slopeDeg = 0f; headingRad = 0f;
            float best = float.MaxValue;
            for (float dx = -1000f; dx <= 1000f; dx += 20f)
                for (float dz = -1000f; dz <= 1000f; dz += 20f)
                {
                    float px = cx + dx, pz = cz + dz;
                    float h = region.GroundAt(px, pz);
                    if (h < 2900f || h > 3100f) continue;
                    float gx = (region.GroundAt(px + 5f, pz) - region.GroundAt(px - 5f, pz)) / 10f;
                    float gz = (region.GroundAt(px, pz + 5f) - region.GroundAt(px, pz - 5f)) / 10f;
                    float deg = Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
                    float score = Mathf.Abs(deg - 35f);
                    if (score < best)
                    {
                        best = score;
                        x = px; z = pz; slopeDeg = deg;
                        // Cap : pilote face à la pente descendante (direction −∇h, repère simulation).
                        headingRad = Mathf.Atan2(gx, -gz);
                    }
                }
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[Ch'Mickair] Banc crash : pente retenue ({0:F0}, {1:F0}), altitude {2:F0} m, pente {3:F1}°",
                x, z, region.GroundAt(x, z), slopeDeg));
        }

        /// <summary>Vent uniforme (la simulation lit WindAt à chaque pas).</summary>
        sealed class WindAir : Atmosphere
        {
            public SN.Vector3 Wind;
            public override SN.Vector3 WindAt(SN.Vector3 worldPos, float timeS) => Wind;
        }

        /// <summary>Un cas : simulation, vue, caméras et journal. Une voile neuve par cas (crash puis remise).</summary>
        sealed class Rig
        {
            readonly RegionData _region;
            readonly string _dir;
            readonly Camera _cam;
            readonly Camera _fcam;
            readonly FirstPersonView _fp;
            readonly WindAir _air = new WindAir();
            Paraglider _sim;
            ParagliderView _view;
            string _case = "";
            float _maxRatio, _maxStretch;
            bool _measureLines = true;   // faux pendant le départ : la relance est une phase de gonflage (hors contrôle)
            float _tCrash;

            public Rig(RegionData region, string dir)
            {
                _region = region;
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

            /// <summary>Hauteur du relief (monde Unity) : comme ValleyBootstrap.GroundHeightAt.</summary>
            float GroundUnity(float x, float z) => _region.GroundAt(x, -z);

            public void Case(string name, float x, float z, SN.Vector3 wind, float headingRad, string tag)
            {
                _air.Wind = wind;
                _case = name;
                float ground = _region.GroundAt(x, z);
                if (_view != null) UnityEngine.Object.DestroyImmediate(_view.gameObject);
                _sim = new Paraglider(WingSpec.BiosS(), _region.Hf, _air) { LakeLevel = _region.LakeLevel };
                _view = ParagliderView.Create(null, _sim);
                _view.GroundHeight = GroundUnity;
                _fp.Target = _view;
                _maxRatio = 0f;
                _maxStretch = 1f;
                _measureLines = true;

                // Vol court à 30 m (face au vent), puis crash : chute verticale à 7 m/s, pilote posé à 1,5 m du sol.
                _sim.StartInFlight(new SN.Vector3(x, ground + 30f, z), headingRad);
                Advance(2f);
                var pilot = _sim.PilotWorldPosition();
                float dy = (_region.GroundAt(pilot.X, pilot.Z) + 1.5f) - pilot.Y;
                _sim.Pilot.Position += new SN.Vector3(0f, dy, 0f);
                _sim.Canopy.Position += new SN.Vector3(0f, dy, 0f);
                _sim.Pilot.Velocity = new SN.Vector3(0f, -7f, 0f);
                _sim.Canopy.Velocity = _sim.Pilot.Velocity;
                _sim.CmdBrakeLeft = _sim.CmdBrakeRight = 0f;
                RunUntil(() => _sim.CurrentState == Paraglider.State.Crashed, 6f);
                _tCrash = (float)_sim.TimeS;
                Check(tag + "-crash", _sim.CurrentState == Paraglider.State.Crashed, "chute : crash du pilote");
                Log("crash");
                Shot(name + "_00_crash_t0", CamPilot3q, LookPilot, 40f);

                // Après le crash : 8 s de capture toutes les 0,5 s (voile qui retombe, pilote couché).
                float tDown = -1f;
                for (int k = 1; k <= 16; k++)
                {
                    Advance(0.5f);
                    if (tDown < 0f && _sim.CanopyDown) tDown = (float)_sim.TimeS - _tCrash;
                    Log($"t+{k * 0.5f:F1}");
                    Shot($"{name}_{k:D2}_crash_t{k * 0.5f:F1}".Replace('.', '_'), CamNear3q, LookNear, 52f);
                    if (k == 4) Shot($"{name}_{k:D2}_crash_dessus", CamTop, LookPilot, 50f);
                    if (k == 8) Shot($"{name}_{k:D2}_crash_large", CamWide, LookWide, 55f);
                }
                Check(tag + "-couchee", tDown >= 0f && tDown <= LieDeadlineS,
                    $"voile couchée {(tDown >= 0f ? tDown.ToString("F2", CultureInfo.InvariantCulture) : "jamais")} s après le crash (≤ {LieDeadlineS} s)");

                // Remise : voile à l'envers → à l'endroit, frein tenu. Captures pendant la rotation.
                RunUntilCond(() => !_sim.CanopyNeedsRighting && _sim.RightingProgress <= 0f, 25f, () => _sim.CanopyNeedsRighting || _sim.RightingProgress > 0f,
                    () => _sim.CmdBrakeLeft = _sim.CmdBrakeRight = 0.6f, name + "_remise", 30f);
                _sim.CmdBrakeLeft = _sim.CmdBrakeRight = 0f;
                Advance(0.5f);
                Log("remise");
                Shot(name + "_remise_fin", CamNear3q, LookNear, 52f);

                // Relevé : pilote debout, voile immobile ; puis état posé.
                // Le relevé est proposé dès que le pilote est au repos et la voile couchée (on attend au plus 6 s).
                RunUntil(() => _sim.CanStandUp, 6f);
                Log("avant relevé");
                _sim.StandUp();
                RunUntil(() => _sim.CurrentState == Paraglider.State.Landed, 6f);
                Advance(0.5f);
                Log("releve");
                Shot(name + "_releve_debout", CamPilot3q, LookPilot, 40f);
                Check(tag + "-releve", _sim.CurrentState == Paraglider.State.Landed && _sim.LyingFraction <= 0f,
                    "relevé : pilote debout, état posé");

                // Départ (relance du sol) ou rangement : les deux sont proposés après le relevé.
                if (tag == "a")
                {
                    _measureLines = false;
                    bool ok = _sim.CanRelaunchFromLanded && _sim.RelaunchFromLanded(_sim.PilotWorldPosition() - new SN.Vector3(0f, 0.95f, 0f), _sim.HeadingDeg * Mathf.Deg2Rad);
                    Check(tag + "-depart", ok && _sim.CurrentState == Paraglider.State.Inflating, "départ possible après le relevé");
                    RunUntil(() => _sim.CurrentState != Paraglider.State.Inflating || _sim.InflationAngle > 1.2f, 4f);
                    Log("depart");
                    Shot(name + "_depart", CamNear3q, LookNear, 52f);
                }
                else
                {
                    // Rangement : pliage accéléré (ancrage au sol, comme TryFold), puis rangée.
                    var at = _sim.PilotWorldPosition();
                    bool ok = _sim.CanFold && _sim.StartFolding();
                    Check(tag + "-pliage", ok, "pliage autorisé et démarré après le relevé");
                    _view.GroundAnchored = true;
                    _view.GroundPosition = Conv.ToUnity(at);
                    _view.GroundYawDeg = _sim.HeadingDeg;
                    _sim.FoldFast = true;
                    int n = 0;
                    while (_sim.Stowage != Paraglider.WingStowage.Packed && n++ < 60 * 120) Step();
                    _sim.FoldFast = false;
                    Check(tag + "-range", _sim.Stowage == Paraglider.WingStowage.Packed, "voile rangée");
                    Log("range");
                    _view.GroundAnchored = false;
                }
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v12 {0} : rapport max suspentes {1:F3} (≤ {2}), allongement max tissu {3:F3} (≤ {4})",
                    name, _maxRatio, LineTolerance, _maxStretch, StretchTolerance));
                Check(tag + "-suspentes", _maxRatio <= LineTolerance, $"rapport max des suspentes {_maxRatio:F3}");
                Check(tag + "-tissu", _maxStretch <= StretchTolerance, $"allongement max du tissu {_maxStretch:F3}");
            }

            void Check(string what, bool ok, string detail)
            {
                if (ok) Debug.Log($"[Ch'Mickair] v12 contrôle {what} : OK ({detail})");
                else
                {
                    _failures++;
                    Debug.LogError($"[Ch'Mickair] v12 contrôle {what} : ÉCHEC ({detail})");
                }
            }

            void Step()
            {
                _sim.Step(SimDt);
                _sim.Step(SimDt);
                if (_measureLines) _maxRatio = Mathf.Max(_maxRatio, LineRatio());
                _view.SyncFromSim();
                _view.StepTime = FrameDt;
                _view.Refresh();
                _maxStretch = Mathf.Max(_maxStretch, _view.Wing.Soft != null ? _view.Wing.Soft.MaxStretch : 1f);
            }

            void Advance(float seconds)
            {
                int n = Mathf.RoundToInt(seconds / FrameDt);
                for (int i = 0; i < n; i++) Step();
            }

            void RunUntil(Func<bool> done, float maxS)
            {
                int n = Mathf.RoundToInt(maxS / FrameDt);
                for (int i = 0; i < n && !done(); i++) Step();
            }

            /// <summary>Tient le frein tant que `hold` est vrai ; capture toutes les 0,5 s pendant la remise.</summary>
            void RunUntilCond(Func<bool> done, float maxS, Func<bool> hold, Action press, string shotPrefix, float shotWindowS)
            {
                int n = Mathf.RoundToInt(maxS / FrameDt);
                float shotEvery = 0.5f, nextShot = 0.5f, t = 0f;
                int shots = 0;
                for (int i = 0; i < n && !done(); i++)
                {
                    if (hold()) press();
                    else { _sim.CmdBrakeLeft = _sim.CmdBrakeRight = 0f; }
                    Step();
                    t += FrameDt;
                    if (t >= nextShot && t <= shotWindowS && shots < 8)
                    {
                        shots++;
                        Log($"remise t+{t:F1}");
                        Shot($"{shotPrefix}_{shots:D2}_t{t:F1}".Replace('.', '_'), CamNear3q, LookNear, 52f);
                        nextShot += shotEvery;
                    }
                }
                Log("remise fin");
            }

            /// <summary>Plus grand rapport distance attache–pilote / longueur au repos, sur les 14 suspentes.</summary>
            float LineRatio()
            {
                float m = 0f;
                var shift = new SN.Vector3(-_sim.WeightShiftActual * Paraglider.WeightShiftM, 0f, 0f);
                foreach (var ln in _sim.Lines)
                {
                    float r = SN.Vector3.Distance(_sim.Pilot.ToWorld(ln.PilotPoint + shift), _sim.Canopy.ToWorld(ln.CanopyPoint)) / ln.RestLength;
                    m = Mathf.Max(m, r);
                }
                return m;
            }

            void Log(string when)
            {
                var s = _sim;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v12 {0} {1} : état {2}, rangement {3}, gonflage {4:F2}, couché {5:F2}, voile à plat {6}, " +
                    "à remettre {7}, face au vent {8}, relevé possible {9}, départ possible {10}, rapport suspentes {11:F3}, " +
                    "allongement tissu {12:F3}, t {13:F2} s",
                    _case, when, s.CurrentState, s.Stowage, s.CollapsedFraction, s.LyingFraction, s.CanopyDown,
                    s.CanopyNeedsRighting, s.CanopyFacingWind, s.CanStandUp, s.CanRelaunchFromLanded, LineRatio(),
                    _view.Wing.Soft != null ? _view.Wing.Soft.MaxStretch : 1f, s.TimeS));
            }

            void Shot(string name, Vector3 camOffset, Vector3 lookOffset, float fov)
            {
                var root = _view.transform.position;
                _cam.transform.position = root + camOffset;
                _cam.transform.rotation = Quaternion.LookRotation(root + lookOffset - _cam.transform.position, Vector3.up);
                _cam.fieldOfView = fov;
                ParagliderCaptures.Render(_cam, _dir, "v12_crash_" + name);
            }
        }
    }
}
