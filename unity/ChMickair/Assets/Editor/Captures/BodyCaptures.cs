using System.Collections.Generic;
using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Banc du corps du pilote (v14) : captures et contrôle de non-pénétration.
//   Unity -batchmode -projectPath unity/ChMickair -executeMethod ChMickair.EditorTools.BodyCaptures.Run -captureDir <dossier> -quit
// (sans -nographics : rendu GPU). Images 1600×900, préfixe v14_corps_.
// Contrôle : pour chaque pose, distance minimale entre les suspentes / élévateurs (segments et sommets du maillage
// réel de LineRig) et les capsules du corps (bras, avant-bras, mains, buste, tête, cuisses, jambes, pieds, sellette).
// Exemptions : zone des mousquetons (attache) et zone de prise des mains (poignée de frein, élévateur A tenu).
// Rapporté : distance entre l'axe de la suspente et la surface de la capsule (rayon de la suspente déduit).
// Hauteur de semelle : sol plat à y = 0 du monde (pilote posé : racine à 0,95 m).
namespace ChMickair.EditorTools
{
    public static class BodyCaptures
    {
        struct Capsule
        {
            public string Name;
            public Vector3 A, B;
            public float R;
            public bool HandPart;
        }

        struct Seg
        {
            public Vector3 A, B;
            public string Kind;
            public int Index;
            public float Ext;   // rayon ajouté au point (ruban d'élévateur : 1,1 cm)
        }

        const float LineR = 0.0015f;
        const float CarabExempt = 0.06f;
        const float GripExempt = 0.12f;
        const int W = 1600, H = 900;

        static readonly List<string> Report = new List<string>();
        /// <summary>Exigence client : aucune suspente à moins de 2 cm du corps, dans toutes les phases.</summary>
        const float MinClearance = 0.02f;
        /// <summary>Exception acceptée par le client (décision de l'orchestrateur, 2026-12-15) : frein 100 % à gauche avec 60 % de roulis, le bras gauche est presque à pleine portée,
        /// main à la hanche : l'avant-bras touche l'élévateur gauche d'environ 1 cm (mesuré −1,0 cm homme, −0,9 cm femme, comme avant la tenue). On accepte ce compromis visuel :
        /// seuil propre à cette phase (−1,5 cm, soit 0,5 cm de marge sur la mesure) ; toutes les autres phases restent exigées à 2 cm. Voir docs/fr/pilote-ameliore-integration.md § 5 ter.</summary>
        const float FullBrakeContactMin = -0.015f;
        static float MinFor(string label) => label == "vol_frein100_gauche" ? FullBrakeContactMin : MinClearance;
        static float Worst = float.MaxValue;
        static readonly List<string> Failed = new List<string>();

        [MenuItem("Ch'Mickair/Captures du corps (v14)")]
        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/corps";
            Directory.CreateDirectory(dir);
            Report.Clear();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float oldShadow = urp != null ? urp.shadowDistance : 0f;
            int oldCascades = urp != null ? urp.shadowCascadeCount : 0;
            try
            {
                if (urp != null) { urp.shadowDistance = 30f; urp.shadowCascadeCount = 2; }
                ParagliderCaptures.SetupWorld();
                if (ParagliderCaptures.Arg("-sex") == "woman") PilotRig.SetSex(PilotSex.Woman);
                var sim = GliderSimAdapter.CreateDisplayGlider();
                var root = new GameObject("TestRoot").transform;
                var view = ParagliderView.Create(root, sim);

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
                fp.enabled = false;

                const string p = "v14_corps_";
                var stand = new Vector3(0f, 0.95f, 0f);
                var fly = new Vector3(0f, 40f, 0f);

                // Banc : balayage du décalage des mains à l'accélérateur (rapport seul, puis remise à zéro des compteurs).
                if (ParagliderCaptures.Arg("-sweepSpeedHands") != null)
                {
                    SweepSpeedHands(view, fly);
                    Report.Clear();
                    Failed.Clear();
                    Worst = float.MaxValue;
                }

                // 1. Course avant le décollage : voile posée derrière, mains sur les A ; 4 images du cycle à 3,5 m/s.
                view.transform.SetPositionAndRotation(stand, Quaternion.identity);
                view.UseRestCanopy = true;
                view.Pose = new GliderPose { Standing = true, WingLaidOut = true };
                float[] cycle = { 0f, Mathf.PI / 2f, Mathf.PI, 3f * Mathf.PI / 2f };
                for (int k = 0; k < 4; k++)
                {
                    Gait(view, cycle[k], 3.5f);
                    Measure(view, "course_3_5ms_" + k);
                    ParagliderCaptures.Shot(cam, view, dir, p + "course_" + (k + 1) + "_3q", new Vector3(-2.6f, 0.95f, 3.4f), new Vector3(0f, 0.55f, 0f), 42f);
                }
                Gait(view, 0f, 0f);
                Measure(view, "debout_arret");
                ParagliderCaptures.Shot(cam, view, dir, p + "debout_arret_3q", new Vector3(-2.4f, 0.95f, 3.0f), new Vector3(0f, 0.05f, 0f), 42f);

                // 2. Gonflage : voile qui se lève, les A tenus, bras levés ; puis course avec les A tenus.
                view.Pose = new GliderPose { Standing = true, HoldRisers = true };
                Gait(view, 0f, 0f);
                Measure(view, "gonflage");
                ParagliderCaptures.Shot(cam, view, dir, p + "gonflage_3q", new Vector3(-2.4f, 1.0f, 3.2f), new Vector3(0f, 0.35f, 0f), 42f);
                Gait(view, Mathf.PI / 2f, 2.5f);
                Measure(view, "gonflage_course");
                ParagliderCaptures.Shot(cam, view, dir, p + "gonflage_course_3q", new Vector3(-2.4f, 1.0f, 3.2f), new Vector3(0f, 0.35f, 0f), 42f);
                Gait(view, 0f, 0f);

                // 3. Relevé (couché → debout) : racine posée et tournée comme la simulation, pilote qui se relève.
                view.Pose = new GliderPose { Standing = true, WingLaidOut = true };
                foreach (float lf in new[] { 1f, 0.66f, 0.33f, 0f })
                {
                    view.transform.SetPositionAndRotation(new Vector3(0f, Mathf.Lerp(0.95f, ParagliderView.LyingLift, lf), 0f),
                                                          Quaternion.Slerp(Quaternion.identity, ParagliderView.LyingRotation, lf));
                    view.Pose = new GliderPose { Standing = true, WingLaidOut = true, Lying = lf >= 1f, LyingFraction = lf };
                    view.Refresh();
                    int pct = Mathf.RoundToInt((1f - lf) * 100f);
                    Measure(view, "releve_" + pct + "pct");
                    ParagliderCaptures.Shot(cam, view, dir, p + "releve_" + pct + "pct_3q", new Vector3(-2.6f, 1.2f, 3.2f), new Vector3(0f, 0.35f, 0f), 46f);
                }
                view.transform.SetPositionAndRotation(stand, Quaternion.identity);

                // 4. Vol (voile gonflée : tissu souple qui se pose sur la forme de la simulation, 1 s par pose) : bras hauts,
                // puis frein 30 % à gauche, frein 100 %, oreilles, accélérateur.
                view.transform.SetPositionAndRotation(fly, Quaternion.identity);
                Settle(view, 2f, new GliderPose());
                Measure(view, "vol_bras_hauts");
                ParagliderCaptures.Shot(cam, view, dir, p + "vol_bras_hauts_3q", new Vector3(-2.6f, 0.9f, 2.8f), new Vector3(0f, -0.3f, 0f), 46f);
                ParagliderCaptures.Shot(cam, view, dir, p + "vol_bras_hauts_profil", new Vector3(-3.2f, 0.2f, 0.3f), new Vector3(0f, -0.3f, 0f), 42f);
                ParagliderCaptures.Shot(cam, view, dir, p + "vol_bras_hauts_face", new Vector3(0f, 0.6f, 3.4f), new Vector3(0f, -0.2f, 0f), 42f);

                Settle(view, 1f, new GliderPose { BrakeLeft = 0.3f, WeightShift = -0.6f });
                Measure(view, "vol_frein30_gauche");
                ParagliderCaptures.Shot(cam, view, dir, p + "vol_frein30_gauche_3q", new Vector3(-2.6f, 0.9f, 2.8f), new Vector3(0f, -0.3f, 0f), 46f);
                ParagliderCaptures.Shot(cam, view, dir, p + "vol_frein30_gauche_profil", new Vector3(-3.2f, 0.2f, 0.3f), new Vector3(0f, -0.3f, 0f), 42f);

                Settle(view, 1f, new GliderPose { BrakeLeft = 1f, WeightShift = -0.6f });
                Measure(view, "vol_frein100_gauche");
                ParagliderCaptures.Shot(cam, view, dir, p + "vol_frein100_gauche_3q", new Vector3(-2.6f, 0.9f, 2.8f), new Vector3(0f, -0.3f, 0f), 46f);
                ParagliderCaptures.Shot(cam, view, dir, p + "vol_frein100_gauche_profil", new Vector3(-3.2f, 0.2f, 0.3f), new Vector3(0f, -0.3f, 0f), 42f);
                Settle(view, 1f, new GliderPose { BrakeRight = 0.3f, WeightShift = 0.6f });
                Measure(view, "vol_frein30_droite");
                Settle(view, 1f, new GliderPose { BigEars = 1f });
                Measure(view, "vol_oreilles");
                Settle(view, 1f, new GliderPose { Speedbar = 1f });
                Measure(view, "vol_acceleration");
                ParagliderCaptures.Shot(cam, view, dir, p + "vol_acceleration_profil", new Vector3(-3.2f, 0.2f, 0.3f), new Vector3(0f, -0.3f, 0f), 42f);
                Settle(view, 1f, new GliderPose());

                // 5. 1re personne : vue centrale seule (v14) ; frein 0 %, 30 % et 100 % à gauche.
                if (ParagliderCaptures.Arg("-sweepFpTilt") != null)
                {
                    float saved = fp.ViewTiltDownDeg, savedFov = fp.HorizontalFov;
                    fcam.aspect = W / (float)H;
                    foreach (float fov in new[] { 110f, 120f })
                        foreach (float tilt in new[] { -36f, -40f, -44f, -48f, -52f, -56f })
                        {
                            fp.HorizontalFov = fov;
                            fp.ViewTiltDownDeg = tilt;
                            fp.enabled = true;
                            fp.Apply();
                            WingInFrame(fcam, view, "fov " + fov.ToString("F0") + " inclinaison " + tilt.ToString("F0"));
                            fp.enabled = false;
                        }
                    fp.ViewTiltDownDeg = saved;
                    fp.HorizontalFov = savedFov;
                }
                FpShot(fcam, fp, view, dir, p + "fp_centre", 0f, 0f);
                Settle(view, 1f, new GliderPose { BrakeLeft = 0.3f, WeightShift = -0.6f });
                FpShot(fcam, fp, view, dir, p + "fp_frein30_gauche", 0f, 0f);
                Settle(view, 1f, new GliderPose { BrakeLeft = 1f, WeightShift = -0.6f });
                FpShot(fcam, fp, view, dir, p + "fp_frein100_gauche", 0f, 0f);
                Settle(view, 1f, new GliderPose());

                foreach (var line in Report) Debug.Log("[Ch'Mickair] " + line);
                if (Failed.Count > 0)
                {
                    Debug.LogError("[Ch'Mickair] CORPS ÉCHEC : dégagement sous le seuil (2 cm ; frein 100 % gauche : −1,5 cm) dans " + string.Join(", ", Failed)
                                   + " (pire : " + (Worst * 100f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " cm)");
                    EditorApplication.Exit(1);
                    return;
                }
                Debug.Log("[Ch'Mickair] CORPS OK : toutes les phases à 2 cm ou plus, sauf frein 100 % gauche accepté jusqu'à −1,5 cm (pire " + (Worst * 100f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " cm)");
                Debug.Log("[Ch'Mickair] Captures du corps écrites dans " + Path.GetFullPath(dir));
            }
            finally
            {
                if (urp != null) { urp.shadowDistance = oldShadow; urp.shadowCascadeCount = oldCascades; }
            }
        }

        /// <summary>Laisse le tissu de la voile se poser pendant « seconds » (pas de 1/60 s, pose constante).</summary>
        static void Settle(ParagliderView v, float seconds, GliderPose pose)
        {
            int n = Mathf.RoundToInt(seconds * 60f);
            for (int f = 0; f < n; f++)
            {
                v.Pose = pose;
                v.StepTime = 1f / 60f;
                v.Refresh();
            }
        }

        /// <summary>Cycle de marche figé à une phase et une vitesse (une image, sans avancer le temps).</summary>
        static void Gait(ParagliderView v, float phase, float speed)
        {
            v.GroundSpeed = speed;
            v.Pilot.SetGait(phase, speed);
            v.StepTime = 0f;
            v.Refresh();
        }

        /// <summary>1re personne : vue centrale, regard donné, sans rendre la tête.</summary>
        static void FpShot(Camera fcam, FirstPersonView fp, ParagliderView v, string dir, string name, float yaw, float pitch)
        {
            v.Pose.LookYaw = yaw;
            v.Pose.LookPitch = pitch;
            v.Refresh();
            fcam.aspect = W / (float)H;
            fp.enabled = true;
            fp.Apply();
            WingInFrame(fcam, v, name);
            HandsInFrame(fcam, v, name);
            ParagliderCaptures.Render(fcam, dir, name);
            fp.enabled = false;
            v.Pose.LookYaw = 0f;
            v.Pose.LookPitch = 0f;
            v.Refresh();
        }

        /// <summary>Banc : pour chaque décalage des mains à l'accélérateur, distance minimale corps – suspentes (A tirés à fond).</summary>
        static void SweepSpeedHands(ParagliderView view, Vector3 fly)
        {
            var saved = PilotRig.SpeedHandOffset;
            view.transform.SetPositionAndRotation(fly, Quaternion.identity);
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (float fwd in new[] { 0f, 0.10f, 0.20f })
                foreach (float up in new[] { 0f, -0.05f, -0.10f })
                    foreach (float outK in new[] { -0.05f, 0f, 0.05f, 0.10f })
                    {
                        PilotRig.SpeedHandOffset = new Vector3(outK, up, fwd);
                        Settle(view, 0.25f, new GliderPose { Speedbar = 1f });
                        float d = Measure(view, "balayage");
                        Debug.Log(string.Format(ci, "[Ch'Mickair] BALAYAGE avant {0:F2} haut {1:F2} dehors {2:F2} : {3:F1} cm ; {4}",
                            fwd, up, outK, d * 100f, Report[Report.Count - 1].Split(';')[0]));
                    }
            PilotRig.SpeedHandOffset = saved;
            Settle(view, 0.25f, new GliderPose());
        }

        /// <summary>1re personne : part de la voile visible dans le cadre (sommets du maillage projetés). Rapporté : nombre
        /// de sommets dans le cadre, dont dans le tiers haut, et plage verticale visible (0 = bas, 1 = haut du cadre).</summary>
        static void WingInFrame(Camera fcam, ParagliderView v, string name)
        {
            var mf = v.Wing.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var verts = mf.sharedMesh.vertices;
            var t = v.Wing.transform;
            int inFrame = 0, inTop = 0;
            float yMin = float.MaxValue, yMax = float.MinValue;
            foreach (var lv in verts)
            {
                var vp = fcam.WorldToViewportPoint(t.TransformPoint(lv));
                if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;
                inFrame++;
                if (vp.y >= 2f / 3f) inTop++;
                yMin = Mathf.Min(yMin, vp.y);
                yMax = Mathf.Max(yMax, vp.y);
            }
            string plage = inFrame > 0
                ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:F2}–{1:F2}", yMin, yMax)
                : "absente";
            // Angles des sommets (°) : par rapport à l'axe de la caméra (haut +) et absolus (horizon 0), vus de l'œil.
            float vMin = float.MaxValue, vMax = float.MinValue, aMin = float.MaxValue, aMax = float.MinValue, hMax = 0f;
            var eye = fcam.transform.position;
            foreach (var lv in verts)
            {
                var w = t.TransformPoint(lv);
                var lp = fcam.transform.InverseTransformPoint(w);
                if (lp.z <= 0f) continue;
                float ev = Mathf.Atan2(lp.y, lp.z) * Mathf.Rad2Deg;
                vMin = Mathf.Min(vMin, ev);
                vMax = Mathf.Max(vMax, ev);
                hMax = Mathf.Max(hMax, Mathf.Abs(Mathf.Atan2(lp.x, lp.z)) * Mathf.Rad2Deg);
                var d = w - eye;
                float ea = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
                aMin = Mathf.Min(aMin, ea);
                aMax = Mathf.Max(aMax, ea);
            }
            // Horizon : point lointain à hauteur des yeux, dans l'axe horizontal de la caméra.
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var fwdH = new Vector3(fcam.transform.forward.x, 0f, fcam.transform.forward.z).normalized;
            var hz = fcam.WorldToViewportPoint(eye + fwdH * 1000f);
            string horizon = hz.z > 0f
                ? string.Format(ci, "{0:F2} (0 = bas)", hz.y)
                : "hors cadre";
            Report.Add(string.Format(ci,
                "FP {0} : voile dans le cadre {1}/{2} sommets, dont tiers haut {3} ; plage verticale {4} ; horizon à {5} ; "
                + "angles de la voile vs axe {6:F0}…{7:F0}° (horizontal ±{8:F0}°), absolus {9:F0}…{10:F0}°",
                name, inFrame, verts.Length, inTop, plage, horizon, vMin, vMax, hMax, aMin, aMax));
        }

        /// <summary>1re personne : position des poings (poignées de frein) et des poignets dans le cadre (x de 0 à 1 à partir de
        /// la gauche, y de 0 en bas à 1 en haut), et distance minimale entre la caméra et les bras (cm) : la caméra ne doit
        /// jamais être dans un bras.</summary>
        static void HandsInFrame(Camera fcam, ParagliderView v, string name)
        {
            var pilot = v.Pilot.transform;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var eye = fcam.transform.position;
            var parts = new List<string>();
            float camArm = float.MaxValue;
            foreach (var s in new[] { "L", "R" })
            {
                var grip = pilot.TransformPoint(s == "L" ? v.Pilot.GripLeft : v.Pilot.GripRight);
                var wrist = pilot.Find("Hand" + s);
                var gp = fcam.WorldToViewportPoint(grip);
                var wp = wrist != null ? fcam.WorldToViewportPoint(wrist.position) : Vector3.zero;
                parts.Add(string.Format(ci, "poing {0} ({1:F2} ; {2:F2}{3}), poignet ({4:F2} ; {5:F2})", s, gp.x, gp.y,
                    gp.z > 0f && gp.x >= 0f && gp.x <= 1f && gp.y >= 0f && gp.y <= 1f ? "" : " hors cadre", wp.x, wp.y));
                var up = pilot.Find("UpperArm" + s);
                var fo = pilot.Find("Forearm" + s);
                if (up != null) camArm = Mathf.Min(camArm, SegPointDist(up.position, up.TransformPoint(new Vector3(0f, 0f, 0.30f)), eye));
                if (fo != null) camArm = Mathf.Min(camArm, SegPointDist(fo.position, fo.TransformPoint(new Vector3(0f, 0f, 0.27f)), eye));
            }
            Report.Add(string.Format(ci, "FP mains {0} : {1} ; caméra–bras au plus près {2:F1} cm", name, string.Join(" ; ", parts), camArm * 100f));
        }

        /// <summary>Mesure la distance minimale suspentes / élévateurs – corps pour la pose courante, et la hauteur des
        /// semelles au-dessus du sol.</summary>
        static float Measure(ParagliderView v, string label)
        {
            var pilot = v.Pilot.transform;
            var caps = new List<Capsule>();
            Capsule Cap(string name, Transform a, Vector3 la, Vector3 lb, float r, bool hand = false) => new Capsule
            {
                Name = name, A = a.TransformPoint(la), B = a.TransformPoint(lb), R = r, HandPart = hand,
            };
            var torso = pilot.Find("Torso");
            if (torso != null) caps.Add(Cap("buste", torso, new Vector3(0f, 0.10f, 0f), new Vector3(0f, 0.46f, 0f), 0.14f));
            var head = pilot.Find("Head");
            if (head != null) caps.Add(new Capsule { Name = "tete", A = head.position, B = head.position, R = 0.11f });
            var back = pilot.Find("HarnessBack");
            if (back != null)
            {
                caps.Add(Cap("sellette_assise", back, new Vector3(0f, -0.06f, -0.05f), new Vector3(0f, -0.08f, 0.14f), 0.13f));
                caps.Add(Cap("sellette_dos", back, new Vector3(0f, 0.02f, -0.10f), new Vector3(0f, 0.20f, -0.16f), 0.13f));
            }
            foreach (var s in new[] { "L", "R" })
            {
                var up = pilot.Find("UpperArm" + s);
                var fo = pilot.Find("Forearm" + s);
                var ha = pilot.Find("Hand" + s);
                var th = pilot.Find("Thigh" + s);
                var sh = pilot.Find("Shin" + s);
                var ft = pilot.Find("Foot" + s);
                // Capsules entre articulations (relais de pose) : valables pour le corps procédural comme pour le corps FBX (longueurs du rig).
                if (up != null && fo != null) caps.Add(new Capsule { Name = "bras_haut" + s, A = up.position, B = fo.position, R = 0.052f });
                if (fo != null && ha != null) caps.Add(new Capsule { Name = "avant_bras" + s, A = fo.position, B = ha.position, R = 0.038f });
                if (ha != null) caps.Add(Cap("main" + s, ha, new Vector3(0f, 0f, 0.0f), new Vector3(0f, 0f, 0.08f), 0.032f, true));
                if (th != null && sh != null) caps.Add(new Capsule { Name = "cuisse" + s, A = th.position, B = sh.position, R = 0.075f });
                if (sh != null && ft != null) caps.Add(new Capsule { Name = "jambe" + s, A = sh.position, B = ft.position, R = 0.055f });
                if (ft != null) caps.Add(Cap("pied" + s, ft, Vector3.zero, new Vector3(0f, -0.04f, 0.20f), 0.045f));
            }

            // Suspentes (segments : sommet 4k = attache a, UV1 = attache b) et élévateurs (sommets du maillage).
            var segs = new List<Seg>();
            var lineMf = v.Lines.transform.Find("Suspentes").GetComponent<MeshFilter>().sharedMesh;
            var lv = lineMf.vertices;
            var lb = new List<Vector3>();
            lineMf.GetUVs(1, lb);
            var lc = lineMf.colors;
            for (int i = 0; i + 3 < lv.Length; i += 4)
                segs.Add(new Seg { A = v.transform.TransformPoint(lv[i]), B = v.transform.TransformPoint(lb[i]), Kind = Kind(lc != null && lc.Length > i ? lc[i] : Color.gray), Index = i });
            var risMf = v.Lines.transform.Find("Elevateurs").GetComponent<MeshFilter>().sharedMesh;
            foreach (var q in risMf.vertices)
            {
                var w = v.transform.TransformPoint(q);
                segs.Add(new Seg { A = w, B = w, Kind = "élévateur", Index = -1 });
            }
            // Élévateurs, axe : points tous les 1,5 cm de chaque élévateur (poulie de sellette → maillon, comme le
            // suspentage) ; le ruban (demi-largeur 1,1 cm) est déduit. Les sommets du maillage n'en donnent que trois par élévateur.
            LineRig.RiserDirections(v.Wing, v.Wing.transform, v.Pilot.CarabinerLeft, v.Pilot.CarabinerRight, false, out var dl, out var dr);
            if (v.Pose.WingLaidOut)
            {
                dl = Vector3.Slerp(Vector3.down, dl, 0.55f).normalized;
                dr = Vector3.Slerp(Vector3.down, dr, 0.55f).normalized;
            }
            var fwdRig = v.Pilot.HarnessRotation * Vector3.forward;
            float sbar = v.Pose.Standing ? 0f : Mathf.Clamp01(v.Pose.Speedbar);
            for (int si = 0; si < 2; si++)
            {
                var carab = si == 0 ? v.Pilot.CarabinerLeft : v.Pilot.CarabinerRight;
                var dir = (si == 0 ? dl : dr).normalized;
                for (int row = 0; row < 3; row++)
                {
                    var bot = RiserGeometry.Bottom(carab, dir, fwdRig, row);
                    var top = RiserGeometry.Maillon(carab, dir, fwdRig, row, sbar);
                    int n = Mathf.Max(1, Mathf.CeilToInt((top - bot).magnitude / 0.015f));
                    for (int k = 0; k <= n; k++)
                    {
                        var q = v.transform.TransformPoint(Vector3.Lerp(bot, top, k / (float)n));
                        segs.Add(new Seg { A = q, B = q, Kind = "élévateur (axe)", Index = -1, Ext = 0.011f });
                    }
                }
            }

            // Prise : point de la poignée / de l'élévateur tenu, et poignet (la main tient la suspente à cet endroit).
            var wristL = pilot.Find("HandL");
            var wristR = pilot.Find("HandR");
            var grips = new[]
            {
                pilot.TransformPoint(v.Pilot.GripLeft), pilot.TransformPoint(v.Pilot.GripRight),
                wristL != null ? wristL.position : Vector3.zero, wristR != null ? wristR.position : Vector3.zero,
            };
            var carabs = new[] { pilot.TransformPoint(v.Pilot.CarabinerLeft), pilot.TransformPoint(v.Pilot.CarabinerRight) };

            float best = float.MaxValue;
            string what = "";
            var pieces = new List<(Vector3 a, Vector3 b)>();
            foreach (var c in caps)
                foreach (var s in segs)
                {
                    // Attache (mousqueton) : la suspente part du mousqueton par construction.
                    if (SegPointDist(s.A, s.B, carabs[0]) < CarabExempt || SegPointDist(s.A, s.B, carabs[1]) < CarabExempt) continue;
                    // Prise : seul le tronçon tenu dans la main (à moins de 10 cm d'un point de prise) est exempté, pour le
                    // bras et l'avant-bras de la main (élévateur A tenu, poignée de frein).
                    pieces.Clear();
                    if (c.HandPart || c.Name.StartsWith("avant_bras") || c.Name.StartsWith("bras_haut"))
                        Held(s.A, s.B, grips, GripExempt, pieces);
                    else
                        pieces.Add((s.A, s.B));
                    foreach (var piece in pieces)
                    {
                        float d = SegSeg(piece.a, piece.b, c.A, c.B) - c.R - LineR - s.Ext;
                        if (d < best)
                        {
                            best = d;
                            what = $"{c.Name} / {s.Kind}{(s.Index >= 0 ? " #" + s.Index : "")} "
                                 + $"[{Loc(pilot, piece.a)} → {Loc(pilot, piece.b)}] capsule [{Loc(pilot, c.A)} → {Loc(pilot, c.B)}] r {c.R * 100f:F1}";
                        }
                    }
                }

            // Corps FBX : la peau réelle (BakeMesh) remplace les capsules (qui majorent la silhouette) ; mêmes exemptions (mousqueton, prise).
            string capsuleNote = "";
            var skins = pilot.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skins.Length > 0)
            {
                float capsuleBest = best;
                float meshBest = float.MaxValue;
                string meshWhat = "";
                var segsOk = new List<Seg>();
                foreach (var s in segs)
                    if (SegPointDist(s.A, s.B, carabs[0]) >= CarabExempt && SegPointDist(s.A, s.B, carabs[1]) >= CarabExempt) segsOk.Add(s);
                foreach (var smr in skins)
                {
                    var baked = new Mesh();
                    smr.BakeMesh(baked, false);
                    var bv = baked.vertices;
                    var bt = baked.triangles;
                    var bw = baked.boneWeights.Length == 0 ? smr.sharedMesh.boneWeights : baked.boneWeights;
                    var smrBones = smr.bones;
                    var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    var pts = new Vector3[10];
                    for (int t = 0; t + 2 < bt.Length; t += 3)
                    {
                        string triBone = bw != null && bw.Length > bt[t] ? smrBones[bw[bt[t]].boneIndex0].name : "?";
                        var p0 = m.MultiplyPoint3x4(bv[bt[t]]); var p1 = m.MultiplyPoint3x4(bv[bt[t + 1]]); var p2 = m.MultiplyPoint3x4(bv[bt[t + 2]]);
                        pts[0] = p0; pts[1] = p1; pts[2] = p2; pts[3] = (p0 + p1) * 0.5f; pts[4] = (p1 + p2) * 0.5f; pts[5] = (p2 + p0) * 0.5f;
                        pts[6] = (p0 + p1 + p2) / 3f;
                        pts[7] = (pts[6] + p0) * 0.5f; pts[8] = (pts[6] + p1) * 0.5f; pts[9] = (pts[6] + p2) * 0.5f;
                        foreach (var q in pts)
                        {
                            bool nearGrip = false;
                            foreach (var g in grips) if ((q - g).sqrMagnitude < GripExempt * GripExempt) { nearGrip = true; break; }
                            foreach (var s in segsOk)
                            {
                                if (nearGrip && SegPointDist(s.A, s.B, q) < GripExempt) continue;   // tronçon tenu dans la main
                                float d = SegPointDist(s.A, s.B, q) - LineR - s.Ext;
                                if (d < meshBest) { meshBest = d; meshWhat = $"{smr.name} os {triBone} / {s.Kind}{(s.Index >= 0 ? " #" + s.Index : "")} peau [{Loc(pilot, q)}] ligne [{Loc(pilot, s.A)}]"; }
                            }
                        }
                    }
                    Object.DestroyImmediate(baked);
                }
                // Bottes et manchons de pantalon du jeu (pièces procédurales, pas des peaux) : sommets du maillage.
                foreach (var mf in pilot.GetComponentsInChildren<MeshFilter>())
                {
                    if (!(mf.name.StartsWith("Foot") || mf.name == "Manchon") || mf.sharedMesh == null) continue;
                    var mm = mf.transform.localToWorldMatrix;
                    foreach (var q0 in mf.sharedMesh.vertices)
                    {
                        var q = mm.MultiplyPoint3x4(q0);
                        foreach (var s in segsOk)
                        {
                            float d = SegPointDist(s.A, s.B, q) - LineR - s.Ext;
                            if (d < meshBest) { meshBest = d; meshWhat = $"{mf.name} (pièce du jeu) / {s.Kind}{(s.Index >= 0 ? " #" + s.Index : "")} [{Loc(pilot, q)}] ligne [{Loc(pilot, s.A)}]"; }
                        }
                    }
                }
                capsuleNote = string.Format(System.Globalization.CultureInfo.InvariantCulture, " (capsules : {0:F1} cm)", capsuleBest * 100f);
                best = meshBest;
                what = "peau FBX " + meshWhat;
            }

            // Semelles : point le plus bas de la semelle (pied au sol à y = 0 du monde).
            float lowest = float.MaxValue;
            foreach (var s in new[] { "L", "R" })
            {
                var ft = pilot.Find("Foot" + s);
                if (ft != null) lowest = Mathf.Min(lowest, ft.TransformPoint(new Vector3(0f, -AnkleOf(v), 0f)).y);
            }
            Report.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "CORPS {0} : distance minimale suspentes–corps {1:F1} cm ({2}) ; semelle la plus basse à {3:F1} cm du sol",
                label, best * 100f, what + capsuleNote, lowest * 100f));
            Worst = Mathf.Min(Worst, best);
            if (best < MinFor(label)) Failed.Add(label);
            return best;
        }

        /// <summary>Hauteur de la cheville au-dessus de la semelle : 9 cm (botte procédurale) ou celle du corps FBX (lue sur la peau).</summary>
        static float AnkleOf(ParagliderView v) => v.Pilot.GetComponentInChildren<SkinnedMeshRenderer>() != null ? v.Pilot.FbxAnkleHeight : 0.09f;

        static string Loc(Transform pilot, Vector3 w)
        {
            var p = pilot.InverseTransformPoint(w) * 100f;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "({0:F0};{1:F0};{2:F0})", p.x, p.y, p.z);
        }

        /// <summary>Morceaux de a–b hors des sphères de rayon r autour des points de prise (le reste est tenu dans la main).</summary>
        static void Held(Vector3 a, Vector3 b, Vector3[] holds, float r, List<(Vector3 a, Vector3 b)> outPieces)
        {
            var d = b - a;
            float len2 = d.sqrMagnitude;
            var ex = new List<(float s, float e)>();
            foreach (var g in holds)
            {
                var f = a - g;
                float c = f.sqrMagnitude - r * r;
                if (len2 < 1e-12f)
                {
                    if (c < 0f) ex.Add((0f, 1f));
                    continue;
                }
                float bq = 2f * Vector3.Dot(f, d);
                float disc = bq * bq - 4f * len2 * c;
                if (disc <= 0f) continue;
                float sq = Mathf.Sqrt(disc);
                float t1 = Mathf.Clamp01((-bq - sq) / (2f * len2)), t2 = Mathf.Clamp01((-bq + sq) / (2f * len2));
                if (t2 > t1) ex.Add((t1, t2));
            }
            ex.Sort((p, q) => p.s.CompareTo(q.s));
            float cur = 0f;
            foreach (var (s, e) in ex)
            {
                if (s > cur) outPieces.Add((a + d * cur, a + d * s));
                cur = Mathf.Max(cur, e);
            }
            if (cur < 1f) outPieces.Add((a + d * cur, b));
        }

        /// <summary>Distance du point q au segment a–b.</summary>
        static float SegPointDist(Vector3 a, Vector3 b, Vector3 q)
        {
            var d = b - a;
            float l2 = d.sqrMagnitude;
            float t = l2 > 1e-12f ? Mathf.Clamp01(Vector3.Dot(q - a, d) / l2) : 0f;
            return Vector3.Distance(a + d * t, q);
        }

        static string Kind(Color c)
        {
            if (c.r > 0.6f && c.g > 0.5f && c.b < 0.5f && c.g > c.b + 0.2f) return "suspente jaune (B)";
            if (c.r > 0.6f && c.g < 0.5f && c.b < 0.5f) return "suspente rouge (C)";
            if (c.b > 0.4f && c.r < 0.25f) return "suspente bleue (A)";
            if (c.r < 0.1f && c.g < 0.1f && c.b < 0.1f) return "drisse / sangle";
            return "frein ou haut";
        }

        /// <summary>Distance minimale entre deux segments (Ericson, « Real-Time Collision Detection »).</summary>
        static float SegSeg(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            const float eps = 1e-9f;
            if (a <= eps && e <= eps) return Vector3.Distance(p1, p2);
            if (a <= eps)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= eps)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > eps ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
        }
    }
}
