using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.Glider;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Captures v11 (retours client : bras levés et freins vers le bas le long du corps, suspentes qui ne traversent pas le
// corps, bâtons et crampons selon l'inventaire et le terrain). Le pilote de la voile est posé par la commande (Pose),
// le randonneur par HikerView.Sync ; équipement et pente lus par HikerView.Current.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V11PilotCaptures.Run -captureDir <dossier>
// (sans --nographics : il faut le GPU pour rendre). Images 1600×900.
namespace ChMickair.EditorTools
{
    public static class V11PilotCaptures
    {
        const int W = 1600, H = 900;
        const float FrameDt = 1f / 60f;

        // Cadrages, décalages depuis la racine du pilote (parapente en vol : racine à 40 m).
        static readonly Vector3 CamWing3q = new Vector3(-8.5f, 1.2f, 11.5f), LookWing = new Vector3(0f, 4.4f, 0.4f);
        static readonly Vector3 CamPilot3q = new Vector3(-1.5f, 0.75f, 2.2f), LookPilot = new Vector3(0f, 0.28f, 0.12f);
        static readonly Vector3 CamFace = new Vector3(0.1f, 0.9f, 2.5f), LookFace = new Vector3(0f, 0.45f, 0.1f);
        static readonly Vector3 CamStand3q = new Vector3(-2.2f, 1.2f, 3.2f), LookStand = new Vector3(0f, 0.45f, 0.1f);
        static readonly Vector3 CamGround3q = new Vector3(-6.5f, 4.5f, 9.5f), LookGround = new Vector3(0f, 0f, 0.8f);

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
                    urp.shadowDistance = 30f;   // ombres nettes sur le pilote (réglage de rendu temporaire)
                    urp.shadowCascadeCount = 2;
                }
                ParagliderCaptures.SetupWorld();
                Glider(dir);
                Hiker(dir);
                Debug.Log("[Ch'Mickair] Captures v11 du pilote écrites dans " + Path.GetFullPath(dir));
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

        // ------------------------------------------------------------------
        // Parapente : pilote en vol, freins, virage, oreilles, accélérateur, sol, étalage, gonflage
        // ------------------------------------------------------------------

        static void Glider(string dir)
        {
            var camGo = new GameObject("CaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 5000f;
            var d = camGo.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = true;
            d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var fpGo = new GameObject("FirstPersonCam");
            var fcam = fpGo.AddComponent<Camera>();
            fcam.farClipPlane = 5000f;
            var fd = fpGo.AddComponent<UniversalAdditionalCameraData>();
            fd.renderPostProcessing = true;
            fd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;
            fcam.enabled = false;
            var fp = fpGo.AddComponent<FirstPersonView>();

            var sim = GliderSimAdapter.CreateDisplayGlider();
            var root = new GameObject("TestRoot").transform;
            var view = ParagliderView.Create(root, sim);
            view.transform.position = new Vector3(0f, 40f, 0f);
            fp.Target = view;

            // 1. Freins 0, 50, 100 % (symétriques) : pilote de près, de face, 1re personne.
            foreach (int pct in new[] { 0, 50, 100 })
            {
                float b = pct / 100f;
                Set(view, new GliderPose { BrakeLeft = b, BrakeRight = b });
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[Ch'Mickair] v11 frein {0} % : main gauche (x {1:F2}, y {2:F2}, z {3:F2}), main droite (x {4:F2}, y {5:F2}, z {6:F2})",
                    pct, view.Pilot.GripLeft.x, view.Pilot.GripLeft.y, view.Pilot.GripLeft.z,
                    view.Pilot.GripRight.x, view.Pilot.GripRight.y, view.Pilot.GripRight.z));
                ParagliderCaptures.Shot(cam, view, dir, $"v11_pilote_frein{pct}_pilote_3q", CamPilot3q, LookPilot, 40f);
                ParagliderCaptures.Shot(cam, view, dir, $"v11_pilote_frein{pct}_face", CamFace, LookFace, 42f);
                ParagliderCaptures.FirstPerson(fcam, fp, view, dir, $"v11_pilote_frein{pct}_1re_personne", 0f, -3f);
            }
            Set(view, new GliderPose { BrakeLeft = 0.5f, BrakeRight = 0.5f });
            ParagliderCaptures.Shot(cam, view, dir, "v11_pilote_frein50_voile_3q", CamWing3q, LookWing, 50f);

            // 2. Virage à la sellette (frein gauche 50 %, sellette à gauche).
            Set(view, new GliderPose { BrakeLeft = 0.5f, WeightShift = -1f });
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[Ch'Mickair] v11 virage : main gauche (x {0:F2}, y {1:F2}, z {2:F2}), carabine gauche (x {3:F2}, y {4:F2}, z {5:F2}), main droite (x {6:F2}, y {7:F2}, z {8:F2})",
                view.Pilot.GripLeft.x, view.Pilot.GripLeft.y, view.Pilot.GripLeft.z,
                view.Pilot.CarabinerLeft.x, view.Pilot.CarabinerLeft.y, view.Pilot.CarabinerLeft.z,
                view.Pilot.GripRight.x, view.Pilot.GripRight.y, view.Pilot.GripRight.z));
            ParagliderCaptures.Shot(cam, view, dir, "v11_pilote_virage_sellette_pilote_3q", CamPilot3q, LookPilot, 40f);
            ParagliderCaptures.Shot(cam, view, dir, "v11_pilote_virage_sellette_voile_3q", CamWing3q, LookWing, 50f);
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, "v11_pilote_virage_sellette_1re_personne", 0f, -3f);

            // 3. Grandes oreilles : mains sur les A extérieures.
            Set(view, new GliderPose { BigEars = 1f });
            ParagliderCaptures.Shot(cam, view, dir, "v11_pilote_oreilles_pilote_3q", CamPilot3q, LookPilot, 40f);
            ParagliderCaptures.Shot(cam, view, dir, "v11_pilote_oreilles_face", CamFace, LookFace, 42f);
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, "v11_pilote_oreilles_1re_personne", 0f, -3f);

            // 4. Accélérateur à fond (jambes tendues, drisse).
            Set(view, new GliderPose { Speedbar = 1f });
            ParagliderCaptures.Shot(cam, view, dir, "v11_pilote_accelere_pilote_3q", CamPilot3q, LookPilot, 40f);
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, "v11_pilote_accelere_1re_personne", 0f, -6f);

            // 5. Au sol, debout, voile étalée.
            view.transform.position = new Vector3(0f, -view.Shape.FeetLocal.y, 0f);
            Set(view, new GliderPose { Standing = true, WingLaidOut = true });
            ParagliderCaptures.Shot(cam, view, dir, "v11_pilote_sol_debout_pilote_3q", CamStand3q, LookStand, 42f);
            ParagliderCaptures.Shot(cam, view, dir, "v11_pilote_sol_debout_voile_3q", CamGround3q, LookGround, 52f);
            ParagliderCaptures.FirstPerson(fcam, fp, view, dir, "v11_pilote_sol_debout_1re_personne", 0f, -12f);

            // 6. Gonflage : debout, les deux mains tiennent les élévateurs A.
            Set(view, new GliderPose { Standing = true, HoldRisers = true });
            ParagliderCaptures.Shot(cam, view, dir, "v11_pilote_gonflage_pilote_3q", CamStand3q, LookStand, 42f);

            // 7. Étalage et pliage : pilote agenouillé face à la voile (la simulation donne l'avancement).
            view.transform.position = new Vector3(0f, 40f, 0f);
            foreach (float fold in new[] { 0.4f, 0.75f })
            {
                view.Sim.Stowage = Paraglider.WingStowage.Folding;
                view.Sim.FoldProgress = fold;
                view.GroundAnchored = true;
                view.GroundPosition = new Vector3(0f, 0.95f, 0f);
                view.GroundYawDeg = 0f;
                view.SyncFromSim();
                view.Refresh();
                int pct = Mathf.RoundToInt(fold * 100f);
                ParagliderCaptures.Shot(cam, view, dir, $"v11_pilote_pliage_{pct}_pilote_3q", new Vector3(-2.4f, 0.5f, 2.9f), new Vector3(0f, -0.2f, -0.8f), 42f);
                ParagliderCaptures.Shot(cam, view, dir, $"v11_pilote_pliage_{pct}_voile_3q", new Vector3(4.6f, 2.6f, 6.0f), new Vector3(0f, -0.8f, -3.4f), 54f);
            }
            view.GroundAnchored = false;
            view.Sim.Stowage = Paraglider.WingStowage.Spread;
            view.Sim.FoldProgress = 0f;
            view.gameObject.SetActive(false);   // le parapente ne doit pas masquer le randonneur des captures suivantes
        }

        static void Set(ParagliderView v, GliderPose p)
        {
            v.Pose = p;
            v.Refresh();
        }

        // ------------------------------------------------------------------
        // Randonneur : bâtons et crampons selon l'inventaire, la pente et la neige
        // ------------------------------------------------------------------

        static void Hiker(string dir)
        {
            var camGo = new GameObject("HikerCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 800f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;

            var hiker = HikerView.Create();
            var sol = GameObject.Find("Sol");
            float k = Mathf.Tan(20f * Mathf.Deg2Rad);
            float Slope(float x, float z) => k * z;   // pente de 20° qui monte vers +z (cap 0 = +z)

            // 1. Sur le plat, arrêté : bâtons et crampons possédés, rangés sur le sac.
            hiker.HasPoles = true;
            hiker.HasCrampons = true;
            hiker.GroundY = null;
            for (int i = 0; i < 30; i++) hiker.Sync(Vector3.zero, 0f, 0f, FrameDt);
            Debug.Log(string.Format("[Ch'Mickair] v11 plat, arrêté : crampons aux pieds {0}, crampons sur le sac {1}, bâtons en main {2}, bâtons sur le sac {3}",
                ActiveAt(hiker, "FootL/CramponsL") || ActiveAt(hiker, "FootR/CramponsR"),
                ActiveAt(hiker, "SacADos/CramponsSac"),
                ActiveAt(hiker, "HandL/BatonL") || ActiveAt(hiker, "HandR/BatonR"),
                ActiveAt(hiker, "SacADos/BatonSacL") || ActiveAt(hiker, "SacADos/BatonSacR")));
            HikerShot(cam, dir, "v11_pilote_randonneur_plat_arrete_3q", Vector3.zero, new Vector3(-1.9f, 2.0f, -3.4f), new Vector3(0f, 1.1f, 0f), 40f);
            HikerShot(cam, dir, "v11_pilote_randonneur_plat_sac_pres", Vector3.zero, new Vector3(-0.9f, 1.2f, -2.0f), new Vector3(0f, 0.8f, -0.2f), 36f);
            // En marche sur le plat : bâtons et crampons restent sur le sac.
            for (int i = 0; i < 40; i++) hiker.Sync(Vector3.zero, 0f, 0.8f, FrameDt);
            HikerShot(cam, dir, "v11_pilote_randonneur_plat_marche_3q", Vector3.zero, new Vector3(-2.6f, 1.6f, -3.6f), new Vector3(0f, 1.0f, 0f), 42f);

            // 2. Montée raide (20°) avec bâtons possédés : bâtons dans les mains, crampons absents (non achetés).
            if (sol != null) sol.SetActive(false);
            var slope = MakeSlope(Slope, new Color(0.45f, 0.52f, 0.30f));
            hiker.GroundY = Slope;
            hiker.HasPoles = true;
            hiker.HasCrampons = false;
            for (int i = 0; i < 60; i++) hiker.Sync(Vector3.zero, 0f, 0.8f, FrameDt);
            HikerShot(cam, dir, "v11_pilote_randonneur_montee_batons_3q", Vector3.zero, new Vector3(-2.6f, 1.6f, -3.6f), new Vector3(0f, 1.0f, 0f), 42f);
            HikerShot(cam, dir, "v11_pilote_randonneur_montee_batons_mains", Vector3.zero, new Vector3(-1.5f, 1.5f, -1.6f), new Vector3(0.1f, 1.0f, 0f), 38f);

            // 3. Même montée sans bâtons achetés : aucun bâton, sac seul.
            hiker.HasPoles = false;
            for (int i = 0; i < 30; i++) hiker.Sync(Vector3.zero, 0f, 0.8f, FrameDt);
            HikerShot(cam, dir, "v11_pilote_randonneur_montee_sans_batons_3q", Vector3.zero, new Vector3(-2.6f, 1.6f, -3.6f), new Vector3(0f, 1.0f, 0f), 42f);
            UnityEngine.Object.DestroyImmediate(slope);

            // 4. Neige, crampons possédés : crampons aux chaussures ; bâtons rangés sur le sac.
            var snowY = 2750f;
            var snow = MakeFlat(new Vector3(0f, snowY, 0f), new Color(0.92f, 0.94f, 0.97f));
            hiker.GroundY = (x, z) => snowY;
            hiker.HasPoles = true;
            hiker.HasCrampons = true;
            var snowRoot = new Vector3(0f, snowY, 0f);
            for (int i = 0; i < 40; i++) hiker.Sync(snowRoot, 0f, 0.5f, FrameDt);
            HikerShot(cam, dir, "v11_pilote_randonneur_neige_crampons_3q", snowRoot, new Vector3(-2.2f, 1.6f, -3.2f), new Vector3(0f, 1.0f, 0f), 42f);
            HikerShot(cam, dir, "v11_pilote_randonneur_neige_crampons_bottes", snowRoot, new Vector3(-1.1f, 0.45f, -1.6f), new Vector3(0f, 0.15f, 0.1f), 38f);
            // Neige sans crampons achetés : aucun crampon.
            hiker.HasCrampons = false;
            for (int i = 0; i < 20; i++) hiker.Sync(snowRoot, 0f, 0.5f, FrameDt);
            HikerShot(cam, dir, "v11_pilote_randonneur_neige_sans_crampons_3q", snowRoot, new Vector3(-1.1f, 0.45f, -1.6f), new Vector3(0f, 0.15f, 0.1f), 38f);
            UnityEngine.Object.DestroyImmediate(snow);

            if (sol != null) sol.SetActive(true);
            UnityEngine.Object.DestroyImmediate(hiker.gameObject);
        }

        static bool ActiveAt(HikerView h, string path)
        {
            var t = h.transform.Find(path);
            return t != null && t.gameObject.activeSelf;
        }

        static void HikerShot(Camera cam, string dir, string name, Vector3 root, Vector3 camOffset, Vector3 lookOffset, float fov)
        {
            cam.transform.position = root + camOffset;
            cam.transform.rotation = Quaternion.LookRotation(root + lookOffset - cam.transform.position, Vector3.up);
            cam.fieldOfView = fov;
            ParagliderCaptures.Render(cam, dir, name);
        }

        /// <summary>Sol incliné : grille de 160 m, hauteur donnée par la fonction (repère Unity).</summary>
        static GameObject MakeSlope(Func<float, float, float> h, Color color)
        {
            var go = new GameObject("PenteRandonneur");
            var mesh = new Mesh { name = "PenteRandonneur" };
            const int n = 40;
            const float span = 80f;
            var verts = new Vector3[(n + 1) * (n + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[n * n * 6];
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float x = -span + 2f * span * i / n, z = -span + 2f * span * j / n;
                    verts[j * (n + 1) + i] = new Vector3(x, h(x, z), z);
                    uvs[j * (n + 1) + i] = new Vector2(x * 0.5f, z * 0.5f);
                }
            int t = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + 1, c = a + (n + 1), e = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = e;
                }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.05f);
            mat.SetFloat("_Cull", 0f);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Plan horizontal blanc (neige), 200 m de côté, à la hauteur donnée.</summary>
        static GameObject MakeFlat(Vector3 at, Color color)
        {
            var go = new GameObject("NeigeRandonneur");
            var mesh = new Mesh { name = "NeigeRandonneur" };
            const float s = 100f;
            mesh.vertices = new[] { new Vector3(-s, 0f, -s), new Vector3(s, 0f, -s), new Vector3(s, 0f, s), new Vector3(-s, 0f, s) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.3f);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.transform.position = at;
            return go;
        }
    }
}
