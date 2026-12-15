using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Corps FBX du pilote (décision client du 2026-12-14) : sol debout, marche, vol assis (freins 0 / 60 / 100 %), approche jambes
// sorties, dorsal, chute (couché), gros plan du visage. Comparable avant (corps procédural : « -fbx off ») / après.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.FbxPilotCaptures.Run -captureDir <dossier> -captureTag avant|apres [-sex woman] [-fbx off]
// Rendu GPU requis (sans --nographics). Sortie : <tag>_<homme|femme>_<vue>.png (1600 × 900).
namespace ChMickair.EditorTools
{
    public static class FbxPilotCaptures
    {
        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/fbx";
            string tag = ParagliderCaptures.Arg("-captureTag") ?? "apres";
            bool woman = ParagliderCaptures.Arg("-sex") == "woman";
            string p = tag + "_" + (woman ? "femme" : "homme") + "_";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();
            var camGo = new GameObject("CaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f; cam.farClipPlane = 500f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.enabled = false;
            GearLook.Apply(new Inventory { PilotSex = woman ? PilotSex.Woman : PilotSex.Man });
            var view = ParagliderView.Create(new GameObject("Root").transform, GliderSimAdapter.CreateDisplayGlider());

            // Sol, debout.
            var stand = new Vector3(0f, 0.95f, 0f);
            view.transform.SetPositionAndRotation(stand, Quaternion.identity);
            view.UseRestCanopy = true;
            Settle(view, new GliderPose { Standing = true, WingLaidOut = true });
            Frame(cam, stand, new Vector3(0f, 0.1f, 3.0f), stand + new Vector3(0f, 0.1f, 0f), 40f, dir, p + "sol_face");
            Frame(cam, stand, new Vector3(-2.1f, 0.1f, 2.1f), stand + new Vector3(0f, 0.1f, 0f), 40f, dir, p + "sol_3q");
            Frame(cam, stand, new Vector3(-3.0f, 0.1f, 0f), stand + new Vector3(0f, 0.1f, 0f), 40f, dir, p + "sol_profil");
            Frame(cam, stand, new Vector3(-2.1f, 0.1f, -2.1f), stand + new Vector3(0f, 0.1f, 0f), 40f, dir, p + "sol_dos");
            Frame(cam, stand, new Vector3(-0.9f, -0.55f, 1.0f), stand + new Vector3(0f, -0.62f, 0f), 30f, dir, p + "sol_jambes");
            view.Pilot.SetGait(Mathf.PI / 2f, 2.0f); view.GroundSpeed = 2.0f;
            Settle(view, new GliderPose { Standing = true, WingLaidOut = true });
            Frame(cam, stand, new Vector3(2.4f, 0.1f, 2.6f), stand, 40f, dir, p + "marche_3q");
            view.Pilot.SetGait(0f, 0f); view.GroundSpeed = 0f;

            // Chute : couché sur le dos (rotation du corps, pose debout).
            view.UseRestCanopy = true;
            var lieRoot = new Vector3(0f, ParagliderView.LyingLift, 0f);
            view.PlaceLying(lieRoot, 0f);
            Settle(view, new GliderPose { Standing = true, Lying = true, LyingFraction = 1f, WingLaidOut = true });
            Frame(cam, lieRoot, new Vector3(-2.6f, 1.2f, 2.6f), lieRoot, 40f, dir, p + "chute_3q");
            Frame(cam, lieRoot, new Vector3(-3.4f, 0.5f, 0f), lieRoot, 40f, dir, p + "chute_profil");

            // Vol : freins 0 / 60 / 100 %, accélérateur, approche (debout en vol), dorsal.
            var fly = new Vector3(0f, 40f, 0f);
            view.transform.SetPositionAndRotation(fly, Quaternion.identity);
            view.UseRestCanopy = false;
            foreach (float b in new[] { 0f, 0.6f, 1f })
            {
                Settle(view, new GliderPose { BrakeLeft = b, BrakeRight = b });
                int pc = Mathf.RoundToInt(b * 100f);
                Frame(cam, fly, new Vector3(-2.6f, 0.3f, 2.8f), fly + new Vector3(0f, 0.25f, 0f), 40f, dir, p + "vol_frein" + pc + "_3q");
                if (pc == 0) Frame(cam, fly, new Vector3(-3.2f, 0.2f, 0f), fly + new Vector3(0f, 0.25f, 0f), 40f, dir, p + "vol_frein0_profil");
            }
            Settle(view, new GliderPose { BrakeLeft = 0.8f, WeightShift = -0.6f });
            Frame(cam, fly, new Vector3(-2.6f, 0.3f, 2.8f), fly + new Vector3(0f, 0.25f, 0f), 40f, dir, p + "vol_virage_3q");
            Settle(view, new GliderPose { Speedbar = 1f });
            Frame(cam, fly, new Vector3(-3.2f, 0.2f, 0f), fly + new Vector3(0f, 0.25f, 0f), 40f, dir, p + "vol_accel_profil");
            Settle(view, new GliderPose { Standing = true });
            Frame(cam, fly, new Vector3(-2.6f, 0.3f, 2.8f), fly + new Vector3(0f, 0.15f, 0f), 40f, dir, p + "approche_3q");
            view.transform.SetPositionAndRotation(fly, Quaternion.Euler(-100f, 0f, 0f));
            Settle(view, new GliderPose { BrakeLeft = 0.2f, BrakeRight = 0.2f });
            Frame(cam, fly, new Vector3(-3.2f, 0.4f, 0.3f), fly + new Vector3(0f, -0.1f, 0f), 42f, dir, p + "dorsal_profil");
            view.transform.SetPositionAndRotation(fly, Quaternion.identity);
            Settle(view, new GliderPose());
            view.Pilot.EyeWorld(out var eye, out var rot);
            var target = eye + rot * new Vector3(0f, -0.07f, -0.05f);
            cam.transform.position = target + (rot * Vector3.forward) * 0.62f + Vector3.up * 0.01f;
            cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
            cam.fieldOfView = 22f;
            ParagliderCaptures.Render(cam, dir, p + "vol_visage");
            Debug.Log("[Ch'Mickair] Captures corps FBX → " + dir + " (corps FBX : " + view.Pilot.HasFbxBody + ")");
            if (ParagliderCaptures.Arg("-combos") != null) Combos(view, cam, dir, p, stand, fly);
            if (ParagliderCaptures.Arg("-outfits") != null) Outfits(view, cam, dir, p, stand, fly);
        }

        /// <summary>Tenues de la boutique (articles réels du catalogue : modèle × coloris) sur le corps FBX : sol 3/4, buste, jambes, vol.</summary>
        static void Outfits(ParagliderView view, Camera cam, string dir, string p, Vector3 stand, Vector3 fly)
        {
            var sets = new[]
            {
                new[] { "jacket_pull_lilas", "pants_pantacourt_sable", "shoes_bottine_gris", "softshell_none_aucun" },
                new[] { "jacket_tee_rouge", "pants_short_ardoise", "shoes_basses_noir", "softshell_none_aucun" },
                new[] { "jacket_pro_vert", "pants_tech_noir", "shoes_hike_brun", "softshell_none_aucun" },
                new[] { "jacket_alpin_jaune", "pants_rando_kaki", "shoes_std_orange", "softshell_coupevent_olive" },
            };
            int n = 0;
            foreach (var ids in sets)
            {
                n++;
                var j = ShopCatalog.Get(ids[0]); var pa = ShopCatalog.Get(ids[1]); var sh = ShopCatalog.Get(ids[2]); var so = ShopCatalog.Get(ids[3]);
                PilotRig.SetGearStyles(new OutfitStyles(ClothingStyle.HarnessStd, j.Style, ClothingStyle.HelmetBowl, ClothingStyle.GlovesFine, pa.Style, sh.Style, so.Style));
                PilotRig.SetGearColors(GearLook.ToColor(j.Colors[0]), new Color(0.05f, 0.05f, 0.055f), new Color(0.92f, 0.92f, 0.89f));
                PilotRig.SetWearColors(GearLook.ToColor(pa.Colors[0]), GearLook.ToColor(sh.Colors[0]), GearLook.ToColor(so.Colors[0]));
                view.transform.SetPositionAndRotation(stand, Quaternion.identity);
                view.UseRestCanopy = true;
                Settle(view, new GliderPose { Standing = true, WingLaidOut = true });
                Frame(cam, stand, new Vector3(-2.1f, 0.1f, 2.1f), stand + new Vector3(0f, 0.1f, 0f), 40f, dir, p + "tenue" + n + "_sol");
                Frame(cam, stand, new Vector3(0.9f, 0.55f, 1.2f), stand + new Vector3(0f, 0.5f, 0f), 30f, dir, p + "tenue" + n + "_buste");
                Frame(cam, stand, new Vector3(-0.9f, -0.5f, 1.4f), stand + new Vector3(0f, -0.5f, 0f), 34f, dir, p + "tenue" + n + "_jambes");
                view.transform.SetPositionAndRotation(fly, Quaternion.identity);
                view.UseRestCanopy = false;
                Settle(view, new GliderPose { BrakeLeft = 0.3f, BrakeRight = 0.3f });
                Frame(cam, fly, new Vector3(-2.6f, 0.3f, 2.8f), fly + new Vector3(0f, 0.25f, 0f), 40f, dir, p + "tenue" + n + "_vol");
            }
            Debug.Log("[Ch'Mickair] Tenues boutique : cuissons " + PilotBodyFbx.LookBakes + ", en cache " + PilotBodyFbx.LookCount);
        }

        /// <summary>Trois tenues de la boutique (veste, pantalon, chaussures, peau, cheveux) : sol 3/4 et vol 3/4, pour contrôler la personnalisation sur le corps FBX.</summary>
        static void Combos(ParagliderView view, Camera cam, string dir, string p, Vector3 stand, Vector3 fly)
        {
            var sets = new[]
            {
                new { n = "rouge_noir", top = new Color(0.78f, 0.10f, 0.10f), bot = new Color(0.10f, 0.10f, 0.12f), boot = new Color(0.10f, 0.10f, 0.11f), skin = new Color(0.86f, 0.66f, 0.53f), hair = new Color(0f, 0f, 0f, 0f) },
                new { n = "vert_marine", top = new Color(0.15f, 0.55f, 0.28f), bot = new Color(0.12f, 0.16f, 0.35f), boot = new Color(0.55f, 0.43f, 0.31f), skin = new Color(0.60f, 0.42f, 0.32f), hair = new Color(0.82f, 0.22f, 0.10f, 1f) },
                new { n = "jaune_gris", top = new Color(0.95f, 0.78f, 0.12f), bot = new Color(0.45f, 0.46f, 0.48f), boot = new Color(0.82f, 0.80f, 0.74f), skin = new Color(0.95f, 0.78f, 0.66f), hair = new Color(0.05f, 0.05f, 0.06f, 1f) },
            };
            foreach (var c in sets)
            {
                PilotRig.SetGearColors(c.top, new Color(0.05f, 0.05f, 0.055f), new Color(0.92f, 0.92f, 0.89f));
                PilotRig.SetWearColors(c.bot, c.boot, new Color(0.5f, 0.52f, 0.55f));
                PilotRig.SetAppearance(c.skin, c.hair.a > 0f ? c.hair : new Color(0.30f, 0.19f, 0.11f));
                view.transform.SetPositionAndRotation(stand, Quaternion.identity);
                view.UseRestCanopy = true;
                Settle(view, new GliderPose { Standing = true, WingLaidOut = true });
                Frame(cam, stand, new Vector3(-2.1f, 0.1f, 2.1f), stand + new Vector3(0f, 0.1f, 0f), 40f, dir, p + "combo_" + c.n + "_sol");
                Frame(cam, stand, new Vector3(0.8f, 0.55f, 1.0f), stand + new Vector3(0f, 0.55f, 0f), 30f, dir, p + "combo_" + c.n + "_buste");
                view.transform.SetPositionAndRotation(fly, Quaternion.identity);
                view.UseRestCanopy = false;
                Settle(view, new GliderPose { BrakeLeft = 0.3f, BrakeRight = 0.3f });
                Frame(cam, fly, new Vector3(-2.6f, 0.3f, 2.8f), fly + new Vector3(0f, 0.25f, 0f), 40f, dir, p + "combo_" + c.n + "_vol");
            }
            Debug.Log("[Ch'Mickair] Tenues : cuissons de texture " + PilotBodyFbx.LookBakes + ", combinaisons en cache " + PilotBodyFbx.LookCount);
        }

        static void Settle(ParagliderView v, GliderPose pose)
        {
            for (int f = 0; f < 3; f++) { v.Pose = pose; v.StepTime = 1f / 60f; v.Refresh(); }
        }

        static void Frame(Camera cam, Vector3 root, Vector3 off, Vector3 look, float fov, string dir, string name)
        {
            cam.transform.position = root + off;
            cam.transform.rotation = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
            cam.fieldOfView = fov;
            ParagliderCaptures.Render(cam, dir, name);
        }
    }
}
