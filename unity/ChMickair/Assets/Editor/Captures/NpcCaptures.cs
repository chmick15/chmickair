using System.Collections.Generic;
using System.IO;
using System.Text;
using ChMickair.Game.Glider;
using ChMickair.Game.HikeFly;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Personnages de la vallée : galerie (corps de face, trois quarts) et portraits, sur fond neutre.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.NpcCaptures.Run -captureDir <dossier> [-only id,id] [-dump oui]
namespace ChMickair.EditorTools
{
    public static class NpcCaptures
    {
        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/pnj";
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
            PilotBodyFbx.AlwaysSkin = true;
            string only = ParagliderCaptures.Arg("-only");
            var ids = new List<string>();
            foreach (var id in Ids) if (only == null || ("," + only + ",").Contains("," + id + ",")) ids.Add(id);
            // Le joueur de départ, en tête de galerie, pour comparer.
            float t0 = Time.realtimeSinceStartup;
            var figs = new List<(string, NpcFigure, Transform)>();
            for (int i = 0; i < ids.Count; i++)
            {
                var go = new GameObject(ids[i]);
                go.transform.SetPositionAndRotation(new Vector3(i * 1.15f, 0f, 0f), Quaternion.identity);
                go.AddComponent<NpcAnchor>().Id = ids[i];
                figs.Add((ids[i], NpcFigure.Build(go.GetComponent<NpcAnchor>()), go.transform));
            }
            float t1 = Time.realtimeSinceStartup;
            foreach (var f in figs) f.Item2.FinishPainting(true);
            Debug.Log("[Ch'Mickair] Peinture terminée " + ((Time.realtimeSinceStartup - t1) * 1000f).ToString("F0") + " ms plus tard");
            Debug.Log("[Ch'Mickair] Galerie : " + ids.Count + " personnages en " + ((t1 - t0) * 1000f).ToString("F0") + " ms");
            int per = 6;
            for (int i = 0; i < ids.Count; i += per)
            {
                float cx = (i + (Mathf.Min(per, ids.Count - i) - 1) * 0.5f) * 1.15f;
                cam.fieldOfView = 26f;
                cam.transform.position = new Vector3(cx, 1.15f, 8.6f);
                cam.transform.LookAt(new Vector3(cx, 0.95f, 0f));
                ParagliderCaptures.Render(cam, dir, "galerie_" + (i / per + 1));
            }
            foreach (var (id, f, tr) in figs)
            {
                var eye = tr.position + Vector3.up * 1.66f;
                cam.fieldOfView = 20f;
                cam.transform.position = eye + new Vector3(0.55f, 0.04f, 1.5f);
                cam.transform.LookAt(eye);
                ParagliderCaptures.Render(cam, dir, "portrait_" + id);
            }
        }

        static readonly string[] Ids =
        {
            "lucie", "marcel", "anna", "vendeur", "moniteur", "organisateur", "mathilde", "ramon", "gaspard", "elena", "bruno",
            "chus", "nieves", "odile", "chusin", "elias", "adan", "julia", "flavie", "lima", "gardien", "aubin",
        };
    }
}
