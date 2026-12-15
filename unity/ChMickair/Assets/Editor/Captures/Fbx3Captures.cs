using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Agent 3/3 du pilote FBX (2026-12-15) : cheveux sous le casque, couvre-chefs et tour de cou, tenue de Jimena.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.Fbx3Captures.Run -captureDir <dossier> [-mode heads|acc|jimena|all]
// Rendu GPU requis (sans --nographics). Sortie : <dossier>/<vue>.png (1600 × 900).
namespace ChMickair.EditorTools
{
    public static class Fbx3Captures
    {
        static ParagliderView _view;
        static Camera _cam;
        static string _dir;

        [MenuItem("Ch'Mickair/Captures pilote FBX 3 (cheveux, accessoires, Jimena)")]
        public static void Run()
        {
            _dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/fbx3";
            string mode = ParagliderCaptures.Arg("-mode") ?? "all";
            Directory.CreateDirectory(_dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();
            var camGo = new GameObject("CaptureCam");
            _cam = camGo.AddComponent<Camera>();
            _cam.nearClipPlane = 0.02f; _cam.farClipPlane = 500f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            _cam.enabled = false;
            GearLook.Apply(new Inventory { PilotSex = PilotSex.Man });
            _view = ParagliderView.Create(new GameObject("Root").transform, GliderSimAdapter.CreateDisplayGlider());
            if (mode == "heads" || mode == "all") Heads();
            if (mode == "acc" || mode == "all") Accessories();
            if (mode == "hiker" || mode == "all") Hikers();
            if (mode == "jimena" || mode == "all") Jimena();
            Debug.Log("[Ch'Mickair] Captures fbx3 → " + _dir);
        }

        static Inventory Kit(PilotSex sex, params string[] articles)
        {
            var inv = new Inventory { PilotSex = sex };
            inv.Coins = 1000;
            foreach (var a in articles) { inv.GrantArticle(a); inv.Equip(a); }
            return inv;
        }

        static readonly Vector3 Stand = new Vector3(0f, 0.95f, 0f);

        static void Ground()
        {
            _view.transform.SetPositionAndRotation(Stand, Quaternion.identity);
            _view.UseRestCanopy = true;
            Settle(new GliderPose { Standing = true, WingLaidOut = true });
        }

        static void Fly(float brake = 0f)
        {
            var fly = new Vector3(0f, 40f, 0f);
            _view.transform.SetPositionAndRotation(fly, Quaternion.identity);
            _view.UseRestCanopy = false;
            Settle(new GliderPose { BrakeLeft = brake, BrakeRight = brake });
        }

        static void Settle(GliderPose pose)
        {
            for (int f = 0; f < 3; f++) { _view.Pose = pose; _view.StepTime = 1f / 60f; _view.Refresh(); }
        }

        /// <summary>Gros plan de la tête : yaw (° autour de la verticale, 0 = de face), pitch (° au-dessus de l'horizon), distance (m), cible décalée.</summary>
        static void Head(string name, float yaw, float pitch, float dist = 0.7f, float fov = 24f, float lift = 0.03f)
        {
            _view.Pilot.EyeWorld(out var eye, out var rot);
            var target = eye + rot * new Vector3(0f, lift, -0.04f);
            var dir = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(-pitch, Vector3.right) * (rot * Vector3.forward);
            _cam.transform.position = target + dir * dist;
            _cam.transform.rotation = Quaternion.LookRotation(target - _cam.transform.position, Vector3.up);
            _cam.fieldOfView = fov;
            ParagliderCaptures.Render(_cam, _dir, name);
        }

        static void Full(string name, float yaw = 35f, float dist = 3.0f, float fov = 40f, float lookY = 0.1f)
        {
            var root = _view.transform.position;
            var off = Quaternion.AngleAxis(-yaw, Vector3.up) * new Vector3(0f, 0.1f, dist);
            _cam.transform.position = root + off;
            _cam.transform.rotation = Quaternion.LookRotation(root + new Vector3(0f, lookY, 0f) - _cam.transform.position, Vector3.up);
            _cam.fieldOfView = fov;
            ParagliderCaptures.Render(_cam, _dir, name);
        }

        // ------------------------------------------------------------------ cheveux sous le casque

        static void Heads()
        {
            foreach (var sex in new[] { PilotSex.Man, PilotSex.Woman })
            {
                string sx = sex == PilotSex.Woman ? "femme" : "homme";
                var helmets = new[] { ("bol", "helmet_std_blanc"), ("integral", "helmet_pro_noir") };
                foreach (var (hn, art) in helmets)
                {
                    GearLook.Apply(Kit(sex, art));
                    Ground();
                    Head("tete_" + sx + "_" + hn + "_face3q", 35f, 8f);
                    Head("tete_" + sx + "_" + hn + "_dessus", 20f, 55f, 0.8f);
                    Head("tete_" + sx + "_" + hn + "_dos", 160f, 12f);
                    Head("tete_" + sx + "_" + hn + "_profil", 90f, 5f);
                }
                Fly(0f);
                GearLook.Apply(Kit(sex, "helmet_std_blanc"));
                Fly(0f);
                Full("vol_" + sx + "_bol", 35f, 2.7f, 40f, 0.25f);
            }
            // Jimena : casque ouvert (bol de la sauvegarde + CharacterLook) et intégral.
            foreach (var art in new[] { "helmet_std_blanc", "helmet_pro_noir" })
            {
                var inv = Kit(PilotSex.Woman, art);
                SpecialPilot.Unlock(inv); SpecialPilot.Choose(inv, true);
                GearLook.Apply(inv);
                Ground();
                string hn = art.Contains("pro") ? "integral" : "ouvert";
                Head("tete_jimena_" + hn + "_face3q", 35f, 8f);
                Head("tete_jimena_" + hn + "_dessus", 20f, 55f, 0.8f);
                Head("tete_jimena_" + hn + "_dos", 160f, 12f);
            }
        }

        // ------------------------------------------------------------------ couvre-chefs et tour de cou

        static void Accessories()
        {
            foreach (var sex in new[] { PilotSex.Man, PilotSex.Woman })
            {
                string sx = sex == PilotSex.Woman ? "femme" : "homme";
                var sets = new (string, string, string)[]
                {
                    ("casquette_rouge", "cap_std_rouge", null),
                    ("casquette_kaki", "cap_std_kaki", null),
                    ("bonnet_nuit", "beanie_std_nuit", null),
                    ("pompon_orange", "beanie_pompon_orange", null),
                    ("tourdecou_bleu", null, "neck_gaiter_bleu"),
                    ("polaire_olive", null, "neck_fleece_olive"),
                };
                foreach (var (name, head, neck) in sets)
                {
                    var arts = new System.Collections.Generic.List<string>();
                    if (head != null) arts.Add(head);
                    if (neck != null) arts.Add(neck);
                    var inv = Kit(sex, arts.ToArray());
                    GearLook.Apply(inv);
                    // Couvre-chef : à pied (randonneur) ou essayé dans la boutique : il remplace le casque (aperçu). Tour de cou : sous le casque.
                    PilotRig.SetHeadwearInstead(head != null);
                    Ground();
                    Head("acc_" + sx + "_" + name + "_3q", 35f, 8f, 0.75f);
                    Head("acc_" + sx + "_" + name + "_profil", 95f, 6f, 0.75f);
                    if (head != null) Head("acc_" + sx + "_" + name + "_dos", 160f, 12f, 0.75f);
                    if (head == null) { Full("acc_" + sx + "_" + name + "_buste", 25f, 1.5f, 34f, 0.45f); }
                    PilotRig.SetHeadwearInstead(false);
                    if (head != null) { Fly(0.2f); Full("acc_" + sx + "_" + name + "_vol_casque", 35f, 2.7f, 40f, 0.25f); }
                    else { Fly(0.2f); Full("acc_" + sx + "_" + name + "_vol", 35f, 2.7f, 40f, 0.25f); }
                }
            }
            GearLook.Apply(new Inventory { PilotSex = PilotSex.Man });
        }

        // ------------------------------------------------------------------ randonneur à pied (couvre-chef acheté, sinon casquette de départ)

        static void Hikers()
        {
            _view.gameObject.SetActive(false);
            foreach (var sex in new[] { PilotSex.Man, PilotSex.Woman })
            {
                string sx = sex == PilotSex.Woman ? "femme" : "homme";
                foreach (var (name, arts) in new (string, string[])[]
                {
                    ("depart", new string[0]), ("casquette_kaki", new[] { "cap_std_kaki" }), ("bonnet_pompon", new[] { "beanie_pompon_orange" }),
                    ("bonnet_tourdecou", new[] { "beanie_std_noir", "neck_fleece_orange" }),
                })
                {
                    GearLook.Apply(Kit(sex, arts));
                    var h = HikerView.Create();
                    h.transform.position = new Vector3(0f, 0f, 20f);
                    h.Sync(new Vector3(0f, 0f, 20f), 0f, 0f, 0.016f);
                    h.Sync(new Vector3(0f, 0f, 20f), 0f, 0f, 0.016f);
                    h.Eye(out var eye, out var rot);
                    var target = eye + rot * new Vector3(0f, 0.0f, -0.04f);
                    var dir = Quaternion.AngleAxis(35f, Vector3.up) * (rot * Vector3.forward);
                    _cam.transform.position = target + dir * 0.8f;
                    _cam.transform.rotation = Quaternion.LookRotation(target - _cam.transform.position, Vector3.up);
                    _cam.fieldOfView = 24f;
                    ParagliderCaptures.Render(_cam, _dir, "rando_" + sx + "_" + name + "_tete");
                    var root = new Vector3(0f, 0.95f, 20f);
                    _cam.transform.position = root + Quaternion.AngleAxis(-35f, Vector3.up) * new Vector3(0f, 0.1f, 3.2f);
                    _cam.transform.rotation = Quaternion.LookRotation(root - _cam.transform.position, Vector3.up);
                    _cam.fieldOfView = 40f;
                    ParagliderCaptures.Render(_cam, _dir, "rando_" + sx + "_" + name + "_corps");
                    Object.DestroyImmediate(h.gameObject);
                }
            }
            _view.gameObject.SetActive(true);
            GearLook.Apply(new Inventory { PilotSex = PilotSex.Man });
        }

        // ------------------------------------------------------------------ Jimena

        static void Jimena()
        {
            // Femme de base (tenue de vol de base), puis Jimena débloquée et choisie.
            GearLook.Apply(Kit(PilotSex.Woman));
            Ground();
            Full("jimena_avant_sol_face", 0f); Full("jimena_avant_sol_3q", 35f);
            Fly(0.2f); Full("jimena_avant_vol_3q", 35f, 2.7f, 40f, 0.25f);
            var inv = Kit(PilotSex.Woman);
            SecretCodes.Redeem(inv, "kim_possible");
            SpecialPilot.Choose(inv, true);
            GearLook.Apply(inv);
            Ground();
            foreach (var t in _view.Pilot.GetComponentsInChildren<Transform>(true))
                if (t.name == "CeintureModelee")
                {
                    var mf = t.GetComponent<MeshFilter>(); var mr = t.GetComponent<MeshRenderer>();
                    Debug.Log("[Ch'Mickair] Ceinture : sommets " + mf.sharedMesh.vertexCount + " bornes " + mr.bounds + " actif " + t.gameObject.activeInHierarchy + " rendu " + mr.enabled + " pilote " + _view.Pilot.transform.position + " pos " + t.position);
                }
            Full("jimena_sol_face", 0f); Full("jimena_sol_3q", 35f); Full("jimena_sol_profil", 90f); Full("jimena_sol_dos", 180f);
            _view.Pilot.EyeWorld(out _, out _);
            // Buste et jambes en gros plan (ceinture, poches, col roulé, gants).
            var root = _view.transform.position;
            foreach (var (name, off, look, fov) in new[]
            {
                ("jimena_buste", new Vector3(0.7f, 0.55f, 1.3f), new Vector3(0f, 0.45f, 0f), 30f),
                ("jimena_ceinture", new Vector3(0.5f, 0.15f, 1.0f), new Vector3(0f, 0.12f, 0f), 30f),
                ("jimena_jambes", new Vector3(-1.0f, -0.4f, 1.5f), new Vector3(0f, -0.4f, 0f), 34f),
                ("jimena_pieds", new Vector3(-0.8f, -0.8f, 1.0f), new Vector3(0f, -0.85f, 0f), 30f),
            })
            {
                _cam.transform.position = root + off;
                _cam.transform.rotation = Quaternion.LookRotation(root + look - _cam.transform.position, Vector3.up);
                _cam.fieldOfView = fov;
                ParagliderCaptures.Render(_cam, _dir, name);
            }
            Head("jimena_visage", 25f, 6f, 0.75f);
            Head("jimena_visage_dos", 165f, 10f, 0.8f);
            Fly(0f); Full("jimena_vol_3q", 35f, 2.7f, 40f, 0.25f);
            Fly(0.6f); Full("jimena_vol_frein60", 35f, 2.7f, 40f, 0.25f);
            GearLook.Apply(Kit(PilotSex.Man));
        }
    }
}
