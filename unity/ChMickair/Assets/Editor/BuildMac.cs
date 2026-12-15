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
            if (s.result == BuildResult.Succeeded) CopyPhotonAppId(options.locationPathName);
            Debug.Log($"[Ch'Mickair] Build Mac : {s.result}, {s.totalErrors} erreur(s), {s.totalWarnings} avertissement(s), {s.totalSize} octets → {options.locationPathName}");
            // Avertissements détaillés (un par ligne) : pour les retrouver dans le journal.
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Warning) Debug.Log("[Ch'Mickair] avertissement de build : " + m.content);
            if (s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>L'AppId Photon (gitignoré, jamais versionné) est lu au runtime dans `<données du jeu>/PhotonAppId.txt` : on le copie
        /// à côté des données du build Mac (`ChMickair.app/Contents/`). Sans fichier source, le build sort sans service en ligne. L'AppId
        /// n'est ni lu ni affiché ici.</summary>
        static void CopyPhotonAppId(string appPath)
        {
            string src = Path.Combine(Application.dataPath, "PhotonAppId.txt");
            if (!File.Exists(src)) { Debug.Log("[Ch'Mickair] Build Mac : pas de PhotonAppId.txt, le build n'aura pas de service en ligne."); return; }
            File.Copy(src, Path.Combine(appPath, "Contents", "PhotonAppId.txt"), true);
            Debug.Log("[Ch'Mickair] Build Mac : PhotonAppId.txt copié dans le .app.");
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
            // v34 : comme le Mac, l'AppId Photon (gitignoré) est copié là où le jeu le lit (Application.dataPath = ChMickair_Data).
            string src = Path.Combine(Application.dataPath, "PhotonAppId.txt");
            if (File.Exists(src))
            {
                File.Copy(src, Path.Combine(outDir, "ChMickair_Data", "PhotonAppId.txt"), true);
                Debug.Log("[Ch'Mickair] Build Windows : PhotonAppId.txt copié dans ChMickair_Data.");
            }
            else Debug.Log("[Ch'Mickair] Build Windows : pas de PhotonAppId.txt, le build n'aura pas de service en ligne.");
        }

        /// <summary>Build WebGL dans Builds/WebGL (module « WebGL Build Support » requis). L'AppId Photon (gitignoré) est copié dans
        /// `StreamingAssets/PhotonAppId.txt` pour la durée du build seulement : le fichier et son .meta sont retirés après, même en cas d'échec,
        /// pour ne jamais rester dans le dépôt. L'AppId n'est ni lu ni affiché ici. NON éprouvé dans un navigateur.
        ///   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BuildMac.BuildWebGL</summary>
        public static void BuildWebGL()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outDir = ArgValue("-buildDir") ?? Path.Combine(root, "Builds", "WebGL");
            Directory.CreateDirectory(outDir);
            string src = Path.Combine(Application.dataPath, "PhotonAppId.txt");
            string dst = Path.Combine(Application.dataPath, "StreamingAssets", "PhotonAppId.txt");
            bool copied = false;
            BuildReport report;
            try
            {
                if (File.Exists(src)) { Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.Copy(src, dst, true); copied = true; AssetDatabase.Refresh(); }
                else Debug.Log("[Ch'Mickair] Build WebGL : pas de PhotonAppId.txt, le build n'aura pas de service en ligne.");
                EnsureRuntimeShaders();
                WriteStamp();
                var options = new BuildPlayerOptions { scenes = Scenes, locationPathName = outDir, target = BuildTarget.WebGL, options = BuildOptions.None };
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                RemoveStamp();
                if (copied)
                {
                    if (File.Exists(dst)) File.Delete(dst);
                    if (File.Exists(dst + ".meta")) File.Delete(dst + ".meta");
                    AssetDatabase.Refresh();
                }
            }
            Debug.Log($"[Ch'Mickair] Build WebGL : {report.summary.result}, {report.summary.totalErrors} erreur(s) → {outDir}" + (copied ? " (AppId copié puis retiré de StreamingAssets)" : ""));
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Vérifie que tout le code du jeu (Fusion compris) COMPILE pour WebGL, sans changer de plateforme active ni construire (le
        /// module « WebGL Build Support » est requis). Écrit les assemblages dans un dossier temporaire.
        ///   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BuildMac.CompileWebGL</summary>
        public static void CompileWebGL()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "chm_webgl_scripts");
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            var settings = new UnityEditor.Build.Player.ScriptCompilationSettings
            {
                group = BuildTargetGroup.WebGL,
                target = BuildTarget.WebGL,
                options = UnityEditor.Build.Player.ScriptCompilationOptions.None,
            };
            // Une erreur de compilation lève une exception (journalisée « error CS… » par Unity) : le code de sortie est alors 1.
            var result = UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings, tmp);
            Debug.Log($"[Ch'Mickair] Compilation WebGL : {result.assemblies.Count} assemblage(s), 0 erreur");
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
