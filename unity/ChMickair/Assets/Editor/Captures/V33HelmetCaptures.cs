using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Captures v33 (lot V33-CASQUE) : casque intégral NPB Pass Pro sur Homme, Femme et Jimena Julez ; gros plans de la tête
// (face, 3/4, profil, dos, 3/4 arrière, dessus) au sol et en vol, plus deux plans larges en vol. Triangles du casque au journal.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33HelmetCaptures.Run -captureDir <dossier> -captureTag avant|apres
//   … [-captureOnly homme|femme|nell] [-captureColour menthe|noir|blanc|rouge|bleu|jaune|std]
// Rendu GPU requis (sans --nographics). Sortie : <tag>_<pilote>_<vue>.png, 1600 × 900.
namespace ChMickair.EditorTools
{
    public static class V33HelmetCaptures
    {
        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir")
                         ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_casque"));
            string tag = ParagliderCaptures.Arg("-captureTag") ?? "apres";
            string only = ParagliderCaptures.Arg("-captureOnly");
            string colour = ParagliderCaptures.Arg("-captureColour") ?? "menthe";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();

            var camGo = new GameObject("CaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 500f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;

            var sim = GliderSimAdapter.CreateDisplayGlider();
            var root = new GameObject("V33Root").transform;
            foreach (var id in new[] { "homme", "femme", "nell" })
            {
                if (only != null && only != id) continue;
                Inventory inv;
                if (id == "nell")
                {
                    inv = new Inventory();
                    SpecialPilot.Unlock(inv);
                    SpecialPilot.Choose(inv, true);
                }
                else inv = new Inventory { PilotSex = id == "homme" ? PilotSex.Man : PilotSex.Woman };
                string art = "helmet_pro_" + colour;
                if (colour != "std")   // « std » : casque d'origine (contrôle du casque ouvert de Jimena)
                {
                    inv.GrantArticle(art);
                    inv.Equip(art);
                }
                GearLook.Apply(inv);
                var view = ParagliderView.Create(root, sim);
                Shots(view, cam, dir, tag + "_" + id + "_");
                Debug.Log("[Ch'Mickair] V33 triangles " + tag + " " + id + " : " + Tris(view.Pilot.transform));
                Object.DestroyImmediate(view.gameObject);
            }
            Object.DestroyImmediate(root.gameObject);
            Object.DestroyImmediate(camGo);
            Debug.Log("[Ch'Mickair] Captures v33 → " + dir);
        }

        static void Shots(ParagliderView view, Camera cam, string dir, string p)
        {
            var stand = new Vector3(0f, 0.95f, 0f);
            view.transform.SetPositionAndRotation(stand, Quaternion.identity);
            view.UseRestCanopy = true;
            view.Pose = new GliderPose { Standing = true, WingLaidOut = true };
            view.GroundSpeed = 0f;
            view.Pilot.SetGait(0f, 0f);
            view.StepTime = 0f;
            view.Refresh();
            Head(view, cam, dir, p + "face", 0f, 0f);
            Head(view, cam, dir, p + "3q", 40f, 5f);
            Head(view, cam, dir, p + "profil", 90f, 0f);
            Head(view, cam, dir, p + "profil_g", -90f, 0f);
            Head(view, cam, dir, p + "3q_g", -40f, 5f);
            Head(view, cam, dir, p + "3q_dos", 140f, 8f);
            Head(view, cam, dir, p + "dos", 180f, 0f);
            Head(view, cam, dir, p + "dessus", 30f, 62f);
            Head(view, cam, dir, p + "dessous", 25f, -35f);

            var fly = new Vector3(0f, 40f, 0f);
            view.transform.SetPositionAndRotation(fly, Quaternion.identity);
            view.UseRestCanopy = false;
            view.Pose = new GliderPose();
            view.Refresh();
            Head(view, cam, dir, p + "vol_3q", 35f, 5f);
            Head(view, cam, dir, p + "vol_profil", 90f, 0f);
            Head(view, cam, dir, p + "vol_3q_dos", 145f, 10f);
            view.Pilot.EyeWorld(out var eye, out _);
            Frame(cam, eye + new Vector3(-1.5f, 0.1f, 1.9f), eye + new Vector3(0f, -0.35f, 0f), 35f, dir, p + "vol_large");
            Frame(cam, eye + new Vector3(-1.1f, 0.6f, -1.7f), eye + new Vector3(0f, -0.3f, 0f), 35f, dir, p + "vol_large_dos");
        }

        /// <summary>Gros plan de la tête : la caméra tourne autour du centre du crâne (lacet yawDeg, site pitchDeg), à 0,75 m.</summary>
        static void Head(ParagliderView view, Camera cam, string dir, string name, float yawDeg, float pitchDeg)
        {
            view.Pilot.EyeWorld(out var eye, out var rot);
            var fwd = rot * Vector3.forward;
            fwd.y = 0f;
            fwd.Normalize();
            var target = eye + rot * new Vector3(0f, -0.03f, -0.06f);
            var lookDir = Quaternion.AngleAxis(yawDeg, Vector3.up) * fwd;
            var right = Vector3.Cross(Vector3.up, lookDir).normalized;
            lookDir = Quaternion.AngleAxis(-pitchDeg, right) * lookDir;
            cam.transform.position = target + lookDir * 0.75f;
            cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
            cam.fieldOfView = 30f;
            ParagliderCaptures.Render(cam, dir, name);
        }

        static void Frame(Camera cam, Vector3 pos, Vector3 look, float fov, string dir, string name)
        {
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            cam.fieldOfView = fov;
            ParagliderCaptures.Render(cam, dir, name);
        }

        static string Tris(Transform pilot)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var mf in pilot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.name != "Head" && !mf.name.StartsWith("Helmet")) continue;
                var m = mf.sharedMesh;
                if (m == null) continue;
                int part = 0;
                for (int s = 0; s < m.subMeshCount; s++) part += (int)m.GetIndexCount(s) / 3;
                sb.Append(mf.name).Append(mf.gameObject.activeInHierarchy ? "" : "(inactif)").Append('=').Append(part).Append(' ');
            }
            return sb.ToString();
        }
    }
}
