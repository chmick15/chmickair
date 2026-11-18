using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Construit le jeu pour macOS (Apple silicon et Intel) dans Builds/Mac/ChMickair.app (git-ignoré).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BuildMac.Build
namespace ChMickair.EditorTools
{
    public static class BuildMac
    {
        /// <summary>Scènes du build (Mac et Windows) : « Titre » (v20), « Chargement » (v19), puis « Vallee ».</summary>
        static readonly string[] Scenes = { "Assets/Scenes/Titre.unity", "Assets/Scenes/Chargement.unity", "Assets/Scenes/Vallee.unity" };

        // Date de build lue par l'écran titre (« v1.0 · <date> ») : fichier écrit juste avant le build, retiré après.
        const string StampPath = "Assets/StreamingAssets/build.txt";

        static string ArgValue(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name) return a[i + 1];
            return null;
        }

        static void WriteStamp()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StampPath));
            File.WriteAllText(StampPath, System.DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        }

        static void RemoveStamp()
        {
            if (File.Exists(StampPath)) File.Delete(StampPath);
            if (File.Exists(StampPath + ".meta")) File.Delete(StampPath + ".meta");
        }

        public static void Build()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            // -buildDir <dossier> : sortie ailleurs que Builds/Mac (vérifications sans toucher à une app déjà lancée).
            string outDir = ArgValue("-buildDir") ?? Path.Combine(root, "Builds", "Mac");
            Directory.CreateDirectory(outDir);
            EnsureRuntimeShaders();
            AppIcon.Apply();
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,   // écran titre (v20), chargement (v19), puis la Vallée
                locationPathName = Path.Combine(outDir, "ChMickair.app"),
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.CompressWithLz4HC,   // données compressées : téléchargement ~2× plus léger
            };
            BuildReport report;
            WriteStamp();
            try { report = BuildPipeline.BuildPlayer(options); }
            finally { RemoveStamp(); }
            BuildSummary s = report.summary;
            Debug.Log($"[Ch'Mickair] Build Mac : {s.result}, {s.totalErrors} erreur(s), {s.totalWarnings} avertissement(s), {s.totalSize} octets → {options.locationPathName}");
            // Avertissements détaillés (un par ligne) : pour les retrouver dans le journal.
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Warning) Debug.Log("[Ch'Mickair] avertissement de build : " + m.content);
            if (s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Build Windows 64 bits dans Builds/Windows/ChMickair.exe (module « Windows Build Support (Mono) » requis).
        ///   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BuildMac.BuildWindows</summary>
        public static void BuildWindows()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outDir = Path.Combine(root, "Builds", "Windows");
            Directory.CreateDirectory(outDir);
            EnsureRuntimeShaders();
            AppIcon.Apply();
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,   // écran titre (v20), chargement (v19), puis la Vallée
                locationPathName = Path.Combine(outDir, "ChMickair.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC,
            };
            BuildReport report;
            WriteStamp();
            try { report = BuildPipeline.BuildPlayer(options); }
            finally { RemoveStamp(); }
            Debug.Log($"[Ch'Mickair] Build Windows : {report.summary.result}, {report.summary.totalErrors} erreur(s), {report.summary.totalSize} octets → {options.locationPathName}");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        // Shaders cherchés par nom en jeu (Shader.Find) sans matériau qui les référence : sans cela, le build
        // les retire et Shader.Find renvoie null (menu vide au lancement, v14). On les force dans le build.
        // Liste tirée automatiquement de tous les Shader.Find("…") des scripts du jeu (Assets/Scripts).
        public static string[] RuntimeShaders()
        {
            var names = new System.Collections.Generic.SortedSet<string>();
            var rx = new System.Text.RegularExpressions.Regex("Shader\\.Find\\(\"([^\"]+)\"\\)");
            foreach (var f in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
                foreach (System.Text.RegularExpressions.Match m in rx.Matches(File.ReadAllText(f)))
                    names.Add(m.Groups[1].Value);
            var found = new System.Collections.Generic.List<string>();
            foreach (var n in names) if (Shader.Find(n) != null) found.Add(n);   // replis absents d'URP (Standard…) ignorés
            return found.ToArray();
        }

        public static void EnsureRuntimeShaders()
        {
            var gs = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(gs);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in RuntimeShaders())
            {
                var sh = Shader.Find(name);
                if (sh == null) { Debug.LogError("[Ch'Mickair] Shader introuvable dans l'éditeur : " + name); continue; }
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == sh) { present = true; break; }
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
                Debug.Log("[Ch'Mickair] Shader ajouté au build : " + name);
            }
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
    }
}
