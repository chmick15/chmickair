using System.Collections.Generic;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Banc du pilote amélioré (proposition v27 portée) : (1) octets alloués par image dans PilotRig.ApplyPose (zéro attendu),
// (2) partage des maillages entre pilotes de même configuration, (3) variantes morphologie / coiffure / apparence qui se construisent.
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.PilotAllocBench.Run
// Lignes « [Ch'Mickair] PilotBench … » dans le journal.
namespace ChMickair.EditorTools
{
    public static class PilotAllocBench
    {
        public static void Run()
        {
            if (ParagliderCaptures.Arg("-fbx") == "off") PilotBodyFbx.Enabled = false;   // mesure du corps procédural de repli
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("BenchRoot").transform;
            var views = new List<ParagliderView>();
            for (int i = 0; i < 8; i++)
            {
                var v = ParagliderView.Create(root, GliderSimAdapter.CreateDisplayGlider());
                v.transform.position = new Vector3(i * 3f, 40f, 0f);
                views.Add(v);
            }
            // 1. Maillages : filtres de maillage de tous les pilotes, uniques vs total.
            var all = new List<MeshFilter>(); var uniq = new HashSet<Mesh>();
            foreach (var v in views)
                foreach (var mf in v.Pilot.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) { all.Add(mf); uniq.Add(mf.sharedMesh); }
            Debug.Log($"[Ch'Mickair] PilotBench maillages : 8 pilotes identiques, {all.Count} pièces, {uniq.Count} maillages distincts (cache {PilotRig.SharedMeshCount}, accès réussis {PilotRig.SharedMeshHits}, constructions {PilotRig.SharedMeshMisses})");

            // 1 bis. Corps FBX : peaux (deux par pilote : corps + tête), maillages distincts, triangles, nombre d'os.
            {
                var skins = new List<SkinnedMeshRenderer>(); var skinMeshes = new HashSet<Mesh>(); int bones = 0, tris = 0;
                foreach (var v in views)
                    foreach (var smr in v.Pilot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        skins.Add(smr); skinMeshes.Add(smr.sharedMesh);
                        bones = Mathf.Max(bones, smr.bones.Length);
                        tris += smr.sharedMesh != null ? smr.sharedMesh.triangles.Length / 3 : 0;
                    }
                Debug.Log($"[Ch'Mickair] PilotBench corps FBX : {(views[0].Pilot.HasFbxBody ? "actif" : "repli procédural")} ; 8 pilotes → {skins.Count} peaux, {skinMeshes.Count} maillages distincts, {bones} os par peau, {tris} triangles de peau au total ({tris / 8} par pilote)");
            }

            // 2. Allocations par image dans ApplyPose.
            var pilot = views[0].Pilot;
            var rL = new Vector3(-0.1f, 1f, -0.25f).normalized; var rR = new Vector3(0.1f, 1f, -0.25f).normalized;
            Measure("assis (freins, roulis, accélérateur)", pilot, rL, rR, f => new GliderPose
            {
                BrakeLeft = Mathf.Abs(Mathf.Sin(f * 0.01f)), BrakeRight = Mathf.Abs(Mathf.Cos(f * 0.013f)),
                WeightShift = Mathf.Sin(f * 0.02f), Speedbar = f % 300 > 200 ? 0.8f : 0f,
            });
            // Où va le temps : conduite des os FBX coupée, puis corps procédural.
            PilotBodyFbx.BenchSkipDrive = true;
            Measure("assis, conduite des os FBX coupée", pilot, rL, rR, f => new GliderPose { BrakeLeft = Mathf.Abs(Mathf.Sin(f * 0.01f)), BrakeRight = Mathf.Abs(Mathf.Cos(f * 0.013f)), WeightShift = Mathf.Sin(f * 0.02f) });
            PilotBodyFbx.BenchSkipDrive = false;
            PilotRig.SetFbxBody(false);
            var proc = views[0].Pilot;
            Measure("assis, corps procédural (repli)", proc, rL, rR, f => new GliderPose { BrakeLeft = Mathf.Abs(Mathf.Sin(f * 0.01f)), BrakeRight = Mathf.Abs(Mathf.Cos(f * 0.013f)), WeightShift = Mathf.Sin(f * 0.02f) });
            PilotRig.SetFbxBody(true);
            pilot = views[0].Pilot;
            PilotRig.ShiftMemo = false;
            Measure("assis, décalages de main complets à chaque image (avant)", pilot, rL, rR, f => new GliderPose { BrakeLeft = Mathf.Abs(Mathf.Sin(f * 0.01f)), BrakeRight = Mathf.Abs(Mathf.Cos(f * 0.013f)), WeightShift = Mathf.Sin(f * 0.02f), Speedbar = f % 300 > 200 ? 0.8f : 0f });
            PilotRig.ShiftMemo = true;
            PilotRig.ObstacleCull = false;
            Measure("assis SANS tri des obstacles (avant)", pilot, rL, rR, f => new GliderPose
            {
                BrakeLeft = Mathf.Abs(Mathf.Sin(f * 0.01f)), BrakeRight = Mathf.Abs(Mathf.Cos(f * 0.013f)),
                WeightShift = Mathf.Sin(f * 0.02f), Speedbar = f % 300 > 200 ? 0.8f : 0f,
            });
            PilotRig.ObstacleCull = true;
            Measure("gonflage (élévateurs A)", pilot, rL, rR, f => new GliderPose { HoldRisers = true });
            Measure("debout, marche", pilot, rL, rR, f => { pilot.SetGait(f * 0.1f, 1.8f); return new GliderPose { Standing = true }; });
            Measure("grandes oreilles", pilot, rL, rR, f => new GliderPose { BigEars = 1f });

            // 3. Variantes : morphologie, coiffure, apparence (reconstruction sur place, maillages distincts par configuration).
            int before = PilotRig.SharedMeshCount;
            PilotRig.SetMorphology(new PilotMorphology { Build = 1.15f, Limbs = 1.05f });
            Debug.Log($"[Ch'Mickair] PilotBench morphologie 1,15 / 1,05 : cache {before} → {PilotRig.SharedMeshCount} maillages");
            PilotRig.SetMorphology(PilotMorphology.Default);
            foreach (var h in new[] { PilotHair.Long, PilotHair.Mid, PilotHair.Short, PilotHair.FromSex })
            {
                PilotRig.SetHairStyle(h);
                Debug.Log($"[Ch'Mickair] PilotBench coiffure {h} : cache {PilotRig.SharedMeshCount} maillages");
            }
            PilotRig.SetAppearance(new Color(0.55f, 0.38f, 0.28f), new Color(0.1f, 0.08f, 0.06f));
            Debug.Log("[Ch'Mickair] PilotBench apparence : teintes appliquées");
            foreach (var v in views) v.ReleaseAssets();
            Object.DestroyImmediate(root.gameObject);
        }

        static long BytesPerPass;
        static byte[] _sink;

        static void Calibrate()
        {
            System.GC.Collect();
            int c0 = System.GC.CollectionCount(0);
            long n = 0; int seen = 0;
            while (seen < 5) { _sink = new byte[1024]; n += 1024; seen = System.GC.CollectionCount(0) - c0; }
            BytesPerPass = n / 5;
            Debug.Log($"[Ch'Mickair] PilotBench étalonnage : un passage du ramasse-miettes tous les {BytesPerPass / 1024} Ko alloués");
        }

        static void Measure(string label, PilotRig pilot, Vector3 rL, Vector3 rR, System.Func<int, GliderPose> pose)
        {
            for (int f = 0; f < 60; f++) pilot.ApplyPose(pose(f), rL, rR);   // échauffement (JIT, caches)
            // Mono (éditeur) : pas de compteur d'octets exact (GetAllocatedBytesForCurrentThread = 0, ProfilerRecorder muet en batch). On
            // compte les passages du ramasse-miettes pendant N images ; l'étalonnage donne les octets alloués entre deux passages
            // (tableaux de 1 Ko, tas échauffé) : octets/image ≈ passages × octets-par-passage / N ; zéro passage = moins de
            // (octets-par-passage / N). Même méthode avant et après.
            const int N = 30000;
            for (int f = 0; f < 3000; f++) pilot.ApplyPose(pose(f), rL, rR);   // échauffement
            Calibrate();
            System.GC.Collect();
            int c0 = System.GC.CollectionCount(0);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int f = 0; f < N; f++) pilot.ApplyPose(pose(f), rL, rR);
            sw.Stop();
            int passes = System.GC.CollectionCount(0) - c0;
            Debug.Log($"[Ch'Mickair] PilotBench ApplyPose {label} : {sw.Elapsed.TotalMilliseconds / N:F3} ms / image ({(pilot.HasFbxBody ? "corps FBX" : "procédural")}) ; {passes} passage(s) du ramasse-miettes en {N} images"
                      + (passes == 0 ? $" (donc moins de {BytesPerPass / (float)N:F0} octets / image)" : $" ≈ {passes * BytesPerPass / (float)N:F0} octets / image"));
        }
    }
}
