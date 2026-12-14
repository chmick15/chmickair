using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SN = System.Numerics;

// Captures v33 (lot V33-SELLETTE-SOL) : la sellette quand on ne vole pas. Pour chaque sellette (école, légère hike & fly,
// course, et quelques combinaisons : Femme + secours + GPS + radio + gourde, Jimena en airbag, cocon), vues de dos et de trois
// quarts dos : à pied voile pliée (marche), assis au télésiège, étalage (genoux), voile étalée debout, gonflage, après le posé,
// pliage (genoux) et fin de pliage. Journal : triangles du randonneur et du pilote (pièces actives).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33SelletteSolCaptures.Run -captureDir <dossier> -captureTag avant|apres
//   … [-captureOnly ecole|legere|course|femme|jimena|cocon]
// Rendu GPU requis (sans --nographics). Sortie : <tag>_<sellette>_<phase>_<vue>.png, 1600 × 900.
namespace ChMickair.EditorTools
{
    public static class V33SelletteSolCaptures
    {
        const float SimDt = 1f / 120f, FrameDt = 1f / 60f;

        struct Variant
        {
            public string Id;
            public System.Func<Inventory> Make;
            public bool Full;   // toutes les phases (sinon : à pied, étalée, posé)
        }

        sealed class SteadyWind : Atmosphere
        {
            readonly SN.Vector3 _w;
            public SteadyWind(SN.Vector3 w) { _w = w; }
            public override SN.Vector3 WindAt(SN.Vector3 p, float t) => _w;
        }

        static Camera _cam;
        static string _dir, _p;

        public static void Run()
        {
            _dir = ParagliderCaptures.Arg("-captureDir")
                   ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_sellette_sol"));
            string tag = ParagliderCaptures.Arg("-captureTag") ?? "apres";
            string only = ParagliderCaptures.Arg("-captureOnly");
            Directory.CreateDirectory(_dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float oldShadow = urp != null ? urp.shadowDistance : 0f;
            if (urp != null) urp.shadowDistance = 30f;
            try
            {
                ParagliderCaptures.SetupWorld();
                var camGo = new GameObject("CaptureCam");
                _cam = camGo.AddComponent<Camera>();
                _cam.nearClipPlane = 0.02f;
                _cam.farClipPlane = 800f;
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                _cam.enabled = false;
                var variants = new[]
                {
                    new Variant { Id = "ecole", Make = () => Harness("harness_std", "gris", PilotSex.Man), Full = true },
                    new Variant { Id = "legere", Make = () => Harness("harness_light", "orange", PilotSex.Man), Full = true },
                    new Variant { Id = "course", Make = () => Harness("harness_race", "bleu", PilotSex.Man), Full = true },
                    new Variant { Id = "femme", Make = FemmeAcc },
                    new Variant { Id = "jimena", Make = JimenaAirbag },
                    new Variant { Id = "cocon", Make = () => Harness("harness_cocoon", "noir", PilotSex.Man) },
                };
                foreach (var v in variants)
                {
                    if (only != null && only != v.Id) continue;
                    GearLook.Apply(v.Make());
                    _p = tag + "_" + v.Id + "_";
                    Hiker(v.Id, v.Full);
                    Ground(v.Id, v.Full);
                }
                Object.DestroyImmediate(camGo);
            }
            finally
            {
                if (urp != null) urp.shadowDistance = oldShadow;
            }
            Debug.Log("[Ch'Mickair] Captures v33 sellette au sol → " + _dir);
        }

        static Inventory Harness(string model, string colour, PilotSex sex)
        {
            var inv = new Inventory { PilotSex = sex };
            string id = ShopCatalog.ArticleId(model, colour);
            inv.GrantArticle(id);
            inv.Equip(id);
            return inv;
        }

        static Inventory FemmeAcc()
        {
            var inv = Harness("harness_std", "bleu", PilotSex.Woman);
            string r = ShopCatalog.ArticleId("rescue_std", ClothingRange.Find("rescue_std").Colours[0].Key);
            inv.GrantArticle(r);
            inv.Equip(r);
            foreach (var a in new[] { "acc_gps", "acc_radio", "acc_flask", "acc_vario" }) inv.GrantArticle(a);
            return inv;
        }

        static Inventory JimenaAirbag()
        {
            var inv = Harness("harness_airbag", "orange", PilotSex.Woman);
            SpecialPilot.Unlock(inv);
            SpecialPilot.Choose(inv, true);
            foreach (var a in new[] { "acc_gps", "acc_radio", "acc_flask" }) inv.GrantArticle(a);
            return inv;
        }

        // ------------------------------------------------------------------ à pied

        static void Hiker(string id, bool full)
        {
            var h = HikerView.Create();
            h.HasPoles = true;
            h.HasCrampons = true;
            var g = Vector3.zero;
            // Marche (quelques images pour l'amplitude), cap 0 : face à +Z.
            for (int i = 0; i < 40; i++) h.Sync(g, 0f, 1.1f, FrameDt);
            Debug.Log("[Ch'Mickair] V33S triangles a_pied " + id + " : " + Tris(h.transform));
            var c = g + Vector3.up * 1.1f;
            Back(c, Vector3.forward, "a_pied", 3.2f);
            Shot(c + new Vector3(2.6f, 0.2f, 1.6f), c, 40f, "a_pied_3q_face");
            if (full)
            {
                // Télésiège (assis, sac sur les genoux) : un siège nu à 0,47 m du sol.
                var seat = new GameObject("Siege").transform;
                seat.position = new Vector3(0f, 0.47f, 0f);
                h.Seat = seat;
                h.SeatK = 1f;
                for (int i = 0; i < 4; i++) h.Sync(g, 0f, 0f, FrameDt);
                Shot(new Vector3(-1.6f, 1.3f, 2.0f), new Vector3(0f, 0.8f, 0.1f), 40f, "telesiege_3q");
                Shot(new Vector3(-2.2f, 1.2f, -1.4f), new Vector3(0f, 0.8f, 0.1f), 40f, "telesiege_dos");
                h.Seat = null;
                h.SeatK = 0f;
                Object.DestroyImmediate(seat.gameObject);
            }
            Object.DestroyImmediate(h.gameObject);
        }

        // ------------------------------------------------------------------ voile sortie

        static void Ground(string id, bool full)
        {
            // Étalage et pliage (vue seule, pose réglée comme le fait la simulation), voile étalée debout.
            var view = ParagliderView.Create(null, GliderSimAdapter.CreateDisplayGlider());
            view.GroundHeight = (x, z) => 0f;
            var root = new Vector3(0f, 0.95f, 0f);
            if (full)
            {
                Stow(view, root, 0.97f, true);
                Back(root + Vector3.up * 0.1f, view.transform.forward, "etalage_debut", 3.0f);
                Stow(view, root, 0.5f, true);
                Back(root + Vector3.down * 0.2f, view.transform.forward, "etalage_genoux", 3.0f);
                Shot(root + new Vector3(3.2f, 1.4f, 2.6f), root + new Vector3(0.3f, -0.4f, 0f), 45f, "etalage_genoux_large");
            }
            Stow(view, root, 0f, false);
            Debug.Log("[Ch'Mickair] V33S triangles etalee " + id + " : " + Tris(view.Pilot.transform));
            Back(root + Vector3.up * 0.1f, view.transform.forward, "etalee", 3.0f);
            Shot(root + new Vector3(1.9f, 0.3f, 2.3f), root + new Vector3(0f, -0.1f, 0f), 38f, "etalee_3q_face");
            Shot(root + new Vector3(2.8f, 0.2f, -0.2f), root + new Vector3(0f, -0.1f, -0.1f), 38f, "etalee_profil");
            if (full)
            {
                Stow(view, root, 0.5f, true);
                Back(root + Vector3.down * 0.2f, view.transform.forward, "pliage_genoux", 3.0f);
                Stow(view, root, 0.95f, true);
                Back(root + Vector3.up * 0.1f, view.transform.forward, "pliage_fin", 3.0f);
            }
            Object.DestroyImmediate(view.gameObject);

            // Gonflage et posé : simulation réelle (sol plat à 0 m).
            var hf = Heightfield.FromArrays(-2000f, -2000f, 25f, 161, new float[161 * 161]);
            if (full)
            {
                var sim = new Paraglider(WingSpec.BiosS(), hf, new SteadyWind(new SN.Vector3(0f, 0f, 15f / 3.6f)));
                var gv = ParagliderView.Create(null, sim);
                gv.GroundHeight = (x, z) => 0f;
                sim.PrepareLaunch(SN.Vector3.Zero, 0f);
                for (int i = 0; i < 360 && sim.InflationAngle < 1.2f && sim.CurrentState == Paraglider.State.Inflating; i++)
                {
                    sim.RunInput = 0.3f;
                    sim.RaiseInput = 1f;
                    sim.CmdBrakeLeft = sim.CmdBrakeRight = sim.InflationRate > 1f ? 0.5f : 0f;
                    Tick(sim, gv);
                }
                var pr = gv.transform.position;
                Back(pr + Vector3.up * 0.1f, Flat(gv.transform.forward), "gonflage", 3.4f);
                Object.DestroyImmediate(gv.gameObject);
            }
            var fs = new Paraglider(WingSpec.BiosS(), hf, new SteadyWind(new SN.Vector3(0f, 0f, 3f)));
            var fv = ParagliderView.Create(null, fs);
            fv.GroundHeight = (x, z) => 0f;
            fs.StartInFlight(new SN.Vector3(0f, 40f, 0f), 0f);
            for (int i = 0; i < 90 * 60 && fs.CurrentState != Paraglider.State.Landed && fs.CurrentState != Paraglider.State.Crashed; i++)
            {
                float b = Mathf.Clamp01((3f - fs.HeightAboveGround()) / 2.6f);
                fs.CmdBrakeLeft = fs.CmdBrakeRight = b;
                Tick(fs, fv);
            }
            for (int i = 0; i < 90; i++) Tick(fs, fv);
            var pl = fv.transform.position;
            Back(pl + Vector3.up * 0.1f, Flat(fv.transform.forward), "pose", 3.2f);
            Object.DestroyImmediate(fv.gameObject);
        }

        static Vector3 Flat(Vector3 f)
        {
            f.y = 0f;
            return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
        }

        static void Tick(Paraglider sim, ParagliderView v)
        {
            sim.Step(SimDt);
            sim.Step(SimDt);
            v.SyncFromSim();
            v.StepTime = FrameDt;
            v.Refresh();
        }

        static float Ramp(float a, float b, float x) => Mathf.Clamp01((x - a) / (b - a));

        /// <summary>Pose d'étalage / de pliage comme GliderSimAdapter.ReadPose (Stowing, Kneel, Stow), racine ancrée au sol.</summary>
        static void Stow(ParagliderView view, Vector3 root, float stow, bool stowing)
        {
            float kneel = stowing ? Ramp(0f, 0.12f, stow) * (1f - Ramp(0.88f, 1f, stow)) : 0f;
            view.Pose = new GliderPose { Standing = true, WingLaidOut = true, Stowing = stowing, Stow = stow, Kneel = kneel };
            view.UseRestCanopy = true;
            view.transform.SetPositionAndRotation(root, Quaternion.Euler(0f, 180f * kneel, 0f));
            for (int i = 0; i < 30; i++)
            {
                view.StepTime = FrameDt;
                view.Refresh();
            }
        }

        /// <summary>Vue de dos et de trois quarts dos : `fwd` = l'avant du personnage (la caméra est derrière).</summary>
        static void Back(Vector3 c, Vector3 fwd, string phase, float dist)
        {
            fwd = Flat(fwd);
            var right = Vector3.Cross(Vector3.up, fwd);
            Shot(c - fwd * dist + Vector3.up * 0.35f, c, 38f, phase + "_dos");
            Shot(c - fwd * dist * 0.72f + right * dist * 0.72f + Vector3.up * 0.35f, c, 38f, phase + "_3q_dos");
        }

        static void Shot(Vector3 pos, Vector3 look, float fov, string name)
        {
            _cam.transform.position = pos;
            _cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            _cam.fieldOfView = fov;
            ParagliderCaptures.Render(_cam, _dir, _p + name);
        }

        static int Tris(Transform t)
        {
            int n = 0;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(false))
            {
                var m = mf.sharedMesh;
                if (m == null) continue;
                for (int s = 0; s < m.subMeshCount; s++) n += (int)m.GetIndexCount(s) / 3;
            }
            return n;
        }
    }
}
