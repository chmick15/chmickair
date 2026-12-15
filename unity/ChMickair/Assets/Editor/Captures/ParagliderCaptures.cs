using System.Collections.Generic;
using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Captures de contrôle du parapente procédural (voile, suspentage, pilote, vue 1re personne) :
//   Unity -batchmode -projectPath unity/ChMickair -executeMethod ChMickair.EditorTools.ParagliderCaptures.Run -captureDir <dossier> -quit
// (ne PAS passer -nographics : il faut le GPU pour rendre). Images 1600×900.
// Scène de test : ciel procédural, sol plat, soleil ; poses : bras hauts, frein 50 % gauche
// + sellette gauche, accélérateur à fond, fermeture asymétrique, au sol voile étalée.
namespace ChMickair.EditorTools
{
    public static class ParagliderCaptures
    {
        const int W = 1600, H = 900;

        [MenuItem("Ch'Mickair/Captures du parapente")]
        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/parapente";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float oldShadow = urp != null ? urp.shadowDistance : 0f;
            int oldCascades = urp != null ? urp.shadowCascadeCount : 0;
            try
            {
                if (urp != null)
                {
                    urp.shadowDistance = 30f;   // ombres nettes sur le pilote (réglage rendu temporaire, non enregistré)
                    urp.shadowCascadeCount = 2;
                }
                SetupWorld();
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

                // 1. Bras hauts (trim)
                Pose(view, new GliderPose());
                Exterior(cam, view, dir, "1_trim");
                FirstPerson(fcam, fp, view, dir, "1_trim_fp", 0f, -3f);
                FirstPerson(fcam, fp, view, dir, "1_trim_fp_voile", 0f, 62f);

                // 2. Frein 50 % à gauche + sellette à gauche
                Pose(view, new GliderPose { BrakeLeft = 0.5f, WeightShift = -1f });
                Exterior(cam, view, dir, "2_virage_gauche");
                FirstPerson(fcam, fp, view, dir, "2_virage_gauche_fp", 0f, -3f);

                // 2 bis. Frein 100 % des deux côtés (mains à la hanche)
                Pose(view, new GliderPose { BrakeLeft = 1f, BrakeRight = 1f });
                Exterior(cam, view, dir, "2b_frein_100");
                FirstPerson(fcam, fp, view, dir, "2b_frein_100_fp", 0f, -3f);

                // 3. Accélérateur à fond
                Pose(view, new GliderPose { Speedbar = 1f });
                Exterior(cam, view, dir, "3_accelere");
                FirstPerson(fcam, fp, view, dir, "3_accelere_fp", 0f, -6f);

                // 4. Fermeture asymétrique (côté gauche) — déformation depuis l'état des panneaux
                view.Shape.SetInflation(eta => eta < -0.15f ? 0.15f : 1f);
                Pose(view, new GliderPose { WeightShift = 0.6f });
                Shot(cam, view, dir, "4_fermeture_3q", new Vector3(-9f, 2.0f, 11f), new Vector3(0f, 4.6f, 0.5f), 48f);
                view.Shape.SetInflation(eta => 1f);

                // 5. Au sol, voile étalée
                view.transform.position = new Vector3(0f, -view.Shape.FeetLocal.y, 0f);
                Pose(view, new GliderPose { Standing = true, WingLaidOut = true });
                Shot(cam, view, dir, "5_sol_large", new Vector3(5.5f, 3.2f, 5.0f), new Vector3(0f, -0.2f, -4.0f), 55f);
                Shot(cam, view, dir, "5_sol_pilote", new Vector3(-1.4f, 0.55f, 2.3f), new Vector3(0f, 0.1f, 0.05f), 42f);
                FirstPerson(fcam, fp, view, dir, "5_sol_fp", 150f, -15f);
                // 6. Gonflage : voile qui se lève, pilote debout tenant les élévateurs A
                Pose(view, new GliderPose { Standing = true, HoldRisers = true });
                Shot(cam, view, dir, "6_gonflage_pilote_3q", new Vector3(-1.5f, 0.75f, 2.2f), new Vector3(0f, 0.28f, 0.12f), 40f);

                // 7. Vue d'en bas, à contre-jour : intrados translucide, suspentes fines
                view.transform.position = new Vector3(0f, 40f, 0f);
                view.GroundAnchored = false;
                view.Sim.Stowage = Paraglider.WingStowage.Spread;
                Pose(view, new GliderPose());
                Shot(cam, view, dir, "7_dessous_contre_jour", new Vector3(-3.2f, 0.4f, 6.8f), new Vector3(0f, 5.0f, -0.6f), 56f);
                Shot(cam, view, dir, "7b_dessous_face", new Vector3(-9.5f, -1.0f, 4.0f), new Vector3(0f, 4.4f, -0.8f), 62f);

                // 8. Étalage (la voile sort du sac et s'étale en arc) et rangement (accordéon, paquet, sac) : 4 étapes chacun
                float[] spread = { 0.85f, 0.60f, 0.35f, 0.10f };
                float[] fold = { 0.12f, 0.40f, 0.65f, 0.92f };
                for (int k = 0; k < 4; k++)
                    StowStep(cam, view, dir, "8_etalage_" + (k + 1), Paraglider.WingStowage.Spreading, spread[k]);
                for (int k = 0; k < 4; k++)
                    StowStep(cam, view, dir, "8_rangement_" + (k + 1), Paraglider.WingStowage.Folding, fold[k]);
                StowStep(cam, view, dir, "8_rangement_pilote_3q", Paraglider.WingStowage.Folding, 0.40f, true);

                // 9. Voile étalée sur une pente (14°, montant vers +x) : la voile suit le relief, suspentes détendues.
                SlopeShots(cam, view, dir);

                Debug.Log("[Ch'Mickair] Captures du parapente écrites dans " + Path.GetFullPath(dir));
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

        /// <summary>Pente de test : le sol monte de 14° vers +x (remplace le sol plat), le pilote et la voile étalée
        /// sont posés sur son relief (<see cref="ParagliderView.GroundHeight"/>).</summary>
        static void SlopeShots(Camera cam, ParagliderView v, string dir)
        {
            var flat = GameObject.Find("Sol");
            if (flat != null) flat.SetActive(false);
            float k = Mathf.Tan(14f * Mathf.Deg2Rad);
            float Slope(float x, float z) => k * x;
            var pente = new GameObject("Pente");
            var mesh = new Mesh { name = "Pente" };
            mesh.vertices = new[]
            {
                new Vector3(-80f, Slope(-80f, -80f), -80f), new Vector3(80f, Slope(80f, -80f), -80f),
                new Vector3(80f, Slope(80f, 80f), 80f), new Vector3(-80f, Slope(-80f, 80f), 80f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(160f, 0f), new Vector2(160f, 160f), new Vector2(0f, 160f) };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            pente.AddComponent<MeshFilter>().sharedMesh = mesh;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            gm.SetTexture("_BaseMap", GliderMaterials.GroundAlbedo());
            gm.SetFloat("_Smoothness", 0.05f);
            gm.SetFloat("_Cull", 0f);
            pente.AddComponent<MeshRenderer>().sharedMaterial = gm;

            v.GroundHeight = Slope;
            v.transform.position = new Vector3(0f, Slope(0f, 0f) + 0.95f, 0f);
            v.transform.rotation = Quaternion.identity;
            v.GroundAnchored = false;
            v.Pose = new GliderPose { Standing = true, WingLaidOut = true };
            v.Refresh();
            // Contrôle numérique : hauteur de chaque sommet de la voile au-dessus du sol de la pente (m).
            var verts = v.Wing.GetComponent<MeshFilter>().sharedMesh.vertices;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in verts)
            {
                var w = v.Wing.transform.TransformPoint(p);
                float h = w.y - Slope(w.x, w.z);
                lo = Mathf.Min(lo, h);
                hi = Mathf.Max(hi, h);
            }
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[Ch'Mickair] Voile étalée sur la pente : hauteur au-dessus du sol de {0:F3} m à {1:F3} m (sommets)", lo, hi));
            Shot(cam, v, dir, "9_pente_profil", new Vector3(0f, 3.5f, 26f), new Vector3(0f, -0.6f, -3f), 42f);
            Shot(cam, v, dir, "9_pente_3q", new Vector3(-9f, 3.5f, 12f), new Vector3(0f, 0f, -3f), 50f);
            Shot(cam, v, dir, "9_pente_pilote", new Vector3(-1.8f, 0.7f, 2.4f), new Vector3(0f, -0.2f, 0f), 40f);
            v.GroundHeight = null;
        }

        /// <summary>Étape d'étalage / rangement : la simulation donne l'avancement (FoldProgress), la vue
        /// suit ; le pilote est au sol, face à la voile, à l'origine de la scène.</summary>
        static void StowStep(Camera cam, ParagliderView v, string dir, string name, Paraglider.WingStowage stowage, float progress, bool close = false)
        {
            v.Sim.Stowage = stowage;
            v.Sim.FoldProgress = progress;
            v.GroundAnchored = true;
            v.GroundPosition = new Vector3(0f, 0.95f, 0f);
            v.GroundYawDeg = 0f;
            v.SyncFromSim();
            v.Refresh();
            if (close)
                Shot(cam, v, dir, name, new Vector3(-2.4f, 0.5f, 2.9f), new Vector3(0f, -0.2f, -0.8f), 42f);
            else
                Shot(cam, v, dir, name, new Vector3(4.6f, 2.6f, 6.0f), new Vector3(0f, -0.8f, -3.4f), 54f);
            v.GroundAnchored = false;
            v.Sim.Stowage = Paraglider.WingStowage.Spread;
            v.Sim.FoldProgress = 0f;
        }

        /// <summary>Étalage et rangement vus en 1re personne et en poursuite (retour client v5) : 10, 30, 60 et 100 %,
        /// voile étalée, gonflage au sol, rangement ; vol 1re personne en contrôle (doit rester identique).
        /// Usage : unity_batch.sh -executeMethod ChMickair.EditorTools.ParagliderCaptures.Spread -captureDir <dossier></summary>
        public static void Spread()
        {
            string dir = Arg("-captureDir") ?? "Captures/etalage";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupWorld();
            var sim = GliderSimAdapter.CreateDisplayGlider();
            var root = new GameObject("TestRoot").transform;
            var view = ParagliderView.Create(root, sim);
            var camGo = new GameObject("CaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 5000f;
            var d1 = camGo.AddComponent<UniversalAdditionalCameraData>();
            d1.renderPostProcessing = true;
            d1.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var fpCam = new GameObject("FirstPersonCam");
            var fcam = fpCam.AddComponent<Camera>();
            fcam.farClipPlane = 5000f;
            var d2 = fpCam.AddComponent<UniversalAdditionalCameraData>();
            d2.renderPostProcessing = true;
            d2.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;
            fcam.enabled = false;
            var fp = fpCam.AddComponent<FirstPersonView>();
            fp.Target = view;
            var standAt = new Vector3(0f, 0.95f, 0f);

            // Vol (contrôle) : bras hauts, puis freins et accélérateur, 1re personne.
            view.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.identity);
            view.Pose = new GliderPose();
            view.UseRestCanopy = true;
            view.Refresh();
            FpShot(fcam, fp, view, dir, "vol_trim_1re_personne");
            view.Pose = new GliderPose { BrakeLeft = 0.5f, WeightShift = -1f };
            view.Refresh();
            FpShot(fcam, fp, view, dir, "vol_frein_gauche_1re_personne");
            view.Pose = new GliderPose { Speedbar = 1f };
            view.Refresh();
            FpShot(fcam, fp, view, dir, "vol_accelere_1re_personne");
            view.Pose = new GliderPose();
            view.Refresh();

            // Étalage : 10, 30, 60, 100 % (FoldProgress = 1 − avancement).
            foreach (int pct in new[] { 10, 30, 60, 100 })
            {
                SpreadTo(view, standAt, 1f - pct / 100f);
                FpShot(fcam, fp, view, dir, $"etalage_{pct}_1re_personne");
                Shot(cam, view, dir, $"etalage_{pct}_poursuite", new Vector3(-3.2f, 2.4f, 4.6f), new Vector3(0f, 0.2f, -1.0f), 50f);
            }

            // Voile étalée, prête au gonflage ; pilote debout.
            view.Sim.Stowage = Paraglider.WingStowage.Spread;
            view.Sim.FoldProgress = 0f;
            view.GroundAnchored = true;
            view.GroundPosition = standAt;
            view.GroundYawDeg = 0f;
            view.Pose = new GliderPose { Standing = true, WingLaidOut = true };
            view.Refresh();
            FpShot(fcam, fp, view, dir, "voile_etalee_1re_personne");
            Shot(cam, view, dir, "voile_etalee_poursuite", new Vector3(-3.2f, 2.4f, 4.6f), new Vector3(0f, 0.2f, -1.0f), 50f);

            // Gonflage : la voile se lève, le pilote tient les élévateurs A.
            view.GroundAnchored = false;
            view.UseRestCanopy = true;
            view.transform.SetPositionAndRotation(standAt, Quaternion.identity);
            view.Pose = new GliderPose { Standing = true, HoldRisers = true };
            view.Refresh();
            FpShot(fcam, fp, view, dir, "gonflage_1re_personne");
            Shot(cam, view, dir, "gonflage_poursuite", new Vector3(-3.2f, 2.4f, 4.6f), new Vector3(0f, 0.2f, -1.0f), 50f);

            // Rangement : 10, 30, 60, 90 % (FoldProgress = avancement).
            foreach (int pct in new[] { 10, 30, 60, 90 })
            {
                FoldTo(view, standAt, pct / 100f);
                FpShot(fcam, fp, view, dir, $"rangement_{pct}_1re_personne");
                Shot(cam, view, dir, $"rangement_{pct}_poursuite", new Vector3(-3.2f, 2.4f, 4.6f), new Vector3(0f, 0.2f, -1.0f), 50f);
            }
            view.Sim.Stowage = Paraglider.WingStowage.Spread;
            view.Sim.FoldProgress = 0f;
            view.GroundAnchored = false;
            Debug.Log("[Ch'Mickair] Captures de l'étalage écrites dans " + Path.GetFullPath(dir));
        }

        static void SpreadTo(ParagliderView v, Vector3 at, float fold)
        {
            v.Sim.Stowage = Paraglider.WingStowage.Spreading;
            v.Sim.FoldProgress = fold;
            v.GroundAnchored = true;
            v.GroundPosition = at;
            v.GroundYawDeg = 0f;
            v.SyncFromSim();
            v.Refresh();
        }

        static void FoldTo(ParagliderView v, Vector3 at, float fold)
        {
            v.Sim.Stowage = Paraglider.WingStowage.Folding;
            v.Sim.FoldProgress = fold;
            v.GroundAnchored = true;
            v.GroundPosition = at;
            v.GroundYawDeg = 0f;
            v.SyncFromSim();
            v.Refresh();
        }

        static void FpShot(Camera fcam, FirstPersonView fp, ParagliderView v, string dir, string name)
        {
            fcam.aspect = W / (float)H;
            fp.enabled = true;
            fp.Apply();
            foreach (var r in v.Pilot.HeadRenderers) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            Render(fcam, dir, name);
            foreach (var r in v.Pilot.HeadRenderers) r.shadowCastingMode = ShadowCastingMode.On;
        }

        /// <summary>Mesure du coût CPU de la mise à jour de la voile, des suspentes et du pilote
        /// (SyncFromSim + Refresh, par image). Sortie dans le journal : [Ch'Mickair] Mesure parapente …
        /// Usage : unity_batch.sh -executeMethod ChMickair.EditorTools.ParagliderCaptures.Bench</summary>
        public static void Bench()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sim = GliderSimAdapter.CreateDisplayGlider();
            var view = ParagliderView.Create(null, sim);
            view.transform.position = new Vector3(0f, 40f, 0f);
            const int frames = 1200;
            // Scénario : vol avec freins et accélérateur qui bougent (maillage déformé à chaque image)
            var sw = new System.Diagnostics.Stopwatch();
            double total = 0;
            for (int f = 0; f < frames + 60; f++)
            {
                float t = f * 0.02f;
                view.Pose = new GliderPose
                {
                    BrakeLeft = 0.5f + 0.5f * Mathf.Sin(t),
                    BrakeRight = 0.5f + 0.5f * Mathf.Cos(t * 0.7f),
                    Speedbar = 0.5f + 0.5f * Mathf.Sin(t * 0.3f),
                    WeightShift = Mathf.Sin(t * 0.5f) * 0.6f,
                };
                sw.Restart();
                view.Refresh();
                sw.Stop();
                if (f >= 60) total += sw.Elapsed.TotalMilliseconds;
            }
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[Ch'Mickair] Mesure parapente (vol, freins et accélérateur) : {0:F3} ms par image (Refresh, moyenne sur {1} images, éditeur Unity, CPU)", total / frames, frames));
            // Étalage : voile déformée par le rangement
            total = 0;
            for (int f = 0; f < frames + 60; f++)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(f * 0.05f);
                view.Pose = new GliderPose { WingLaidOut = true, Stowing = true, Stow = p, Kneel = Ramp(0f, 0.12f, p) * (1f - Ramp(0.88f, 1f, p)), Standing = true };
                sw.Restart();
                view.Refresh();
                sw.Stop();
                if (f >= 60) total += sw.Elapsed.TotalMilliseconds;
            }
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[Ch'Mickair] Mesure parapente (étalage et rangement) : {0:F3} ms par image (Refresh, moyenne sur {1} images, éditeur Unity, CPU)", total / frames, frames));
        }

        static float Ramp(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static void Pose(ParagliderView v, GliderPose p)
        {
            v.Pose = p;
            v.Refresh();
        }

        static void Exterior(Camera cam, ParagliderView v, string dir, string name)
        {
            Shot(cam, v, dir, name + "_3q", new Vector3(-8.5f, 1.2f, 11.5f), new Vector3(0f, 4.4f, 0.4f), 50f);
            Shot(cam, v, dir, name + "_pilote_3q", new Vector3(-1.5f, 0.75f, 2.2f), new Vector3(0f, 0.28f, 0.12f), 40f);
            Shot(cam, v, dir, name + "_profil", new Vector3(3.3f, 0.45f, 0.25f), new Vector3(0f, 0.28f, 0.2f), 40f);
        }

        internal static void Shot(Camera cam, ParagliderView v, string dir, string name, Vector3 camOffset, Vector3 lookOffset, float fov)
        {
            var root = v.transform.position;
            cam.transform.position = root + camOffset;
            cam.transform.rotation = Quaternion.LookRotation(root + lookOffset - cam.transform.position, Vector3.up);
            cam.fieldOfView = fov;
            Render(cam, dir, name);
        }

        internal static void FirstPerson(Camera cam, FirstPersonView fp, ParagliderView v, string dir, string name, float yaw, float pitch)
        {
            v.Pose.LookYaw = yaw;
            v.Pose.LookPitch = pitch;
            v.Refresh();
            fp.enabled = true;
            cam.aspect = W / (float)H;
            fp.Apply();
            foreach (var r in v.Pilot.HeadRenderers) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            Render(cam, dir, name);
            foreach (var r in v.Pilot.HeadRenderers) r.shadowCastingMode = ShadowCastingMode.On;
            v.Pose.LookYaw = 0f;
            v.Pose.LookPitch = 0f;
            v.Refresh();
        }

        /// <summary>Hors boucle de jeu, la peau GPU d'un corps FBX n'est pas recalculée entre deux poses : chaque peau visible est figée
        /// (BakeMesh) en maillage statique le temps du rendu, puis rétablie.</summary>
        internal static List<(SkinnedMeshRenderer smr, GameObject go)> BakeSkins()
        {
            var list = new List<(SkinnedMeshRenderer, GameObject)>();
            if (Application.isPlaying) return list;
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, false);
                var go = new GameObject("PeauFigee") { layer = smr.gameObject.layer };
                go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = baked;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = smr.sharedMaterials;
                mr.shadowCastingMode = smr.shadowCastingMode;
                smr.enabled = false;
                list.Add((smr, go));
            }
            return list;
        }

        internal static void UnbakeSkins(List<(SkinnedMeshRenderer smr, GameObject go)> list)
        {
            foreach (var (smr, go) in list)
            {
                if (go != null) { var mf = go.GetComponent<MeshFilter>(); if (mf != null) Object.DestroyImmediate(mf.sharedMesh); Object.DestroyImmediate(go); }
                if (smr != null) smr.enabled = true;
            }
        }

        internal static void Render(Camera cam, string dir, string name)
        {
            var baked = BakeSkins();
            var desc = new RenderTextureDescriptor(W, H, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true };
            var rt = new RenderTexture(desc);
            cam.targetTexture = rt;
            cam.aspect = W / (float)H;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            UnbakeSkins(baked);
        }

        internal static void SetupWorld()
        {
            ChMickair.Game.Glider.PilotBodyFbx.AlwaysSkin = true;   // corps FBX : peau recalculée hors boucle de jeu
            if (Arg("-fbx") == "off") ChMickair.Game.Glider.PilotBodyFbx.Enabled = false;   // « avant » : corps procédural de repli
            if (Arg("-sex") == "woman") ChMickair.Game.Glider.PilotRig.SetSex(ChMickair.Sim.PilotSex.Woman);
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetFloat("_Exposure", 1.2f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.62f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.52f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.25f, 0.20f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.68f, 0.76f, 0.86f);
            RenderSettings.fogDensity = 0.0012f;

            var sun = new GameObject("Soleil").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42f, 150f, 0f);
            sun.color = new Color(1f, 0.96f, 0.90f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            sun.shadowNormalBias = 0.2f;
            sun.shadowBias = 0.02f;
            RenderSettings.sun = sun;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Sol";
            ground.transform.localScale = new Vector3(400f, 1f, 400f);
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            gm.SetTexture("_BaseMap", GliderMaterials.GroundAlbedo());
            gm.SetTextureScale("_BaseMap", new Vector2(600f, 600f));
            gm.SetFloat("_Smoothness", 0.05f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = gm;

            var vol = new GameObject("PostFX").AddComponent<Volume>();
            vol.isGlobal = true;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = prof.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var bloom = prof.Add<Bloom>(true);
            bloom.intensity.Override(0.25f);
            bloom.threshold.Override(1.1f);
            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.35f);
            ca.saturation.Override(8f);
            vol.sharedProfile = prof;
            DynamicGI.UpdateEnvironment();   // reflets du ciel sur le métal (maillons, mousquetons)
        }

        internal static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
