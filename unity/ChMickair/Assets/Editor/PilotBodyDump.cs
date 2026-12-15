using System.IO;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChMickair.EditorTools
{
    /// <summary>Aperçu brut des deux corps FBX au repos (face, profil, tête), pour contrôler l'import.
    /// tools/unity_batch.sh -executeMethod ChMickair.EditorTools.PilotBodyDump.Run -captureDir &lt;dossier&gt;</summary>
    public static class PilotBodyDump
    {
        /// <summary>Sonde : positions des relais de pose et des os FBX d'un pilote en vol (diagnostic).</summary>
        public static void Probe()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (ParagliderCaptures.Arg("-sex") == "woman") PilotRig.SetSex(PilotSex.Woman);
            var root = new GameObject("R").transform;
            var view = ParagliderView.Create(root, GliderSimAdapter.CreateDisplayGlider());
            view.transform.position = new Vector3(0, 40, 0);
            view.Pose = new GliderPose();
            view.Refresh();
            var rig = view.Pilot.transform;
            foreach (var n in new[] { "ThighL", "ShinL", "FootL", "UpperArmL", "ForearmL", "HandL" })
            {
                var t = rig.Find(n);
                Debug.Log("[Ch'Mickair] PROBE relais " + n + " " + (t != null ? t.localPosition.ToString("F3") : "-"));
            }
            foreach (var n in new[] { "male_casual", "female_secretary" })
            {
                var prefab = Resources.Load<GameObject>("PilotBodies/" + n);
                var smr0 = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
                var bw = smr0.sharedMesh.boneWeights;
                var vs = smr0.sharedMesh.vertices;
                var hist = new System.Collections.Generic.SortedDictionary<string, string>();
                var cnt = new System.Collections.Generic.Dictionary<string, int>();
                var ymin = new System.Collections.Generic.Dictionary<string, float>();
                var ymax = new System.Collections.Generic.Dictionary<string, float>();
                var mm = smr0.transform.localToWorldMatrix;
                for (int i = 0; i < bw.Length; i++)
                {
                    string bn = smr0.bones[bw[i].boneIndex0].name;
                    cnt.TryGetValue(bn, out int c); cnt[bn] = c + 1;
                    float y = mm.MultiplyPoint3x4(vs[i]).y;
                    ymin[bn] = ymin.TryGetValue(bn, out float a) ? Mathf.Min(a, y) : y;
                    ymax[bn] = ymax.TryGetValue(bn, out float b2) ? Mathf.Max(b2, y) : y;
                }
                var sb2 = new System.Text.StringBuilder("[Ch'Mickair] PROBE poids " + n + " (" + bw.Length + " sommets):");
                foreach (var kv in cnt) sb2.Append(" " + kv.Key + "=" + kv.Value + "[" + ymin[kv.Key].ToString("F2") + ".." + ymax[kv.Key].ToString("F2") + "]");
                Debug.Log(sb2.ToString());
            }
            foreach (var smr in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var sb = new System.Text.StringBuilder("[Ch'Mickair] PROBE smr " + smr.name + " bones:");
                foreach (var b in smr.bones) sb.Append(" " + (b != null ? b.name + "@" + rig.InverseTransformPoint(b.position).ToString("F2") : "NULL"));
                sb.Append(" root=" + smr.rootBone.name + " bounds=" + smr.bounds);
                Debug.Log(sb.ToString());
            }
            foreach (var smr in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var vs = baked.vertices;
                Vector3 mn = Vector3.one * 99f, mx = -Vector3.one * 99f;
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                foreach (var v0 in vs) { var w = rig.InverseTransformPoint(m.MultiplyPoint3x4(v0)); mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w); }
                var baked2 = new Mesh();
                smr.BakeMesh(baked2, false);
                Vector3 mn2 = Vector3.one * 99f, mx2 = -Vector3.one * 99f;
                var m2 = smr.transform.localToWorldMatrix;
                foreach (var v0 in baked2.vertices) { var w = rig.InverseTransformPoint(m2.MultiplyPoint3x4(v0)); mn2 = Vector3.Min(mn2, w); mx2 = Vector3.Max(mx2, w); }
                Debug.Log("[Ch'Mickair] PROBE baked(false) " + smr.name + " min " + mn2.ToString("F2") + " max " + mx2.ToString("F2") + " lossy " + smr.transform.lossyScale.ToString("F3"));
                Debug.Log("[Ch'Mickair] PROBE baked " + smr.name + " min " + mn.ToString("F2") + " max " + mx.ToString("F2") + " animator=" + (smr.GetComponentInParent<Animator>() != null));
            }
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
                if (t.name == "thigh_left" || t.name == "shin.L" || t.name == "foot_left" || t.name == "pelvis" || t.name == "upper_arm_left" || t.name == "forearm_left" || t.name == "hand_left" || t.name == "head")
                    Debug.Log("[Ch'Mickair] PROBE os " + t.name + " " + rig.InverseTransformPoint(t.position).ToString("F3"));
        }

        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/fbx_raw";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ParagliderCaptures.SetupWorld();
            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f; cam.farClipPlane = 100f; cam.fieldOfView = 30f;
            cam.enabled = false;
            string[] names = { "male_casual", "female_secretary" };
            string[] texs = { "man_tex", "secretary_tex" };
            for (int n = 0; n < 2; n++)
            {
                var prefab = Resources.Load<GameObject>("PilotBodies/" + names[n]);
                var tex = Resources.Load<Texture2D>("PilotBodies/" + texs[n]);
                var inst = Object.Instantiate(prefab);
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetTexture("_BaseMap", tex);
                mat.SetFloat("_Smoothness", 0.1f);
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.sharedMaterial = mat;
                    smr.updateWhenOffscreen = true;
                    Debug.Log("[Ch'Mickair] FBXRAW " + names[n] + " smr bounds " + smr.bounds + " localBounds " + smr.localBounds + " mesh " + smr.sharedMesh.bounds);
                }
                inst.transform.position = new Vector3(0, 0, 0);
                Look(cam, new Vector3(0, 0.85f, 4.5f), new Vector3(0, 0.85f, 0), dir, names[n] + "_face");
                Look(cam, new Vector3(-4.5f, 0.85f, 0), new Vector3(0, 0.85f, 0), dir, names[n] + "_gauche");
                Look(cam, new Vector3(0, 0.85f, -4.5f), new Vector3(0, 0.85f, 0), dir, names[n] + "_dos");
                cam.fieldOfView = 8f;
                Look(cam, new Vector3(0, 1.55f, 3.2f), new Vector3(0, 1.55f, 0), dir, names[n] + "_tete_face");
                Look(cam, new Vector3(-3.2f, 1.55f, 0), new Vector3(0, 1.55f, 0), dir, names[n] + "_tete_profil");
                Look(cam, new Vector3(0, 0.1f, 3.2f), new Vector3(0, 0.1f, 0), dir, names[n] + "_pieds");
                cam.fieldOfView = 30f;
                Object.DestroyImmediate(inst);
            }
        }

        static void Look(Camera cam, Vector3 pos, Vector3 target, string dir, string name)
        {
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(target - pos, Vector3.up);
            ParagliderCaptures.Render(cam, dir, name);
        }
    }
}
