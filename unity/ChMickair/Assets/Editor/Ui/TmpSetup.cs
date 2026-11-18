using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

// Importe les ressources essentielles de TextMesh Pro (police LiberationSans SDF incluse dans le
// paquet officiel, aucun téléchargement) dans le projet. À lancer une fois, ou après une mise à jour du paquet :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.TmpSetup.ImportEssentials
namespace ChMickair.EditorTools
{
    public static class TmpSetup
    {
        public static void ImportEssentials()
        {
            string cache = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "PackageCache"));
            string ugui = Directory.GetDirectories(cache, "com.unity.ugui*").FirstOrDefault();
            if (ugui == null) { Debug.LogError("[Ch'Mickair] Paquet com.unity.ugui introuvable."); return; }
            string pkg = Path.Combine(ugui, "Package Resources", "TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(pkg, false);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            Debug.Log("[Ch'Mickair] Ressources TMP essentielles : " + (settings != null ? "importées" : "ABSENTES"));
        }

        /// <summary>Crée la police d'interface (LiberationSans, SDF, taille d'échantillonnage 90, marge 9, atlas 2048).
        /// Les lettres manquantes des captures venaient de la précision de la caméra, non de la police.
        ///   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.TmpSetup.CreateUiFont</summary>
        public static void CreateUiFont()
        {
            var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
            if (ttf == null) { Debug.LogError("[Ch'Mickair] LiberationSans.ttf introuvable."); return; }
            const string dest = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans UI SDF.asset";
            if (AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(dest) != null) AssetDatabase.DeleteAsset(dest);
            var fa = TMPro.TMP_FontAsset.CreateFontAsset(ttf, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048,
                                                         TMPro.AtlasPopulationMode.Dynamic);
            if (fa == null) { Debug.LogError("[Ch'Mickair] Création de la police TMP impossible."); return; }
            var set = new System.Collections.Generic.SortedSet<uint>();
            for (uint c = 32; c < 127; c++) set.Add(c);
            foreach (char c in File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets/i18n/strings.csv"))) set.Add(c);
            foreach (var f in Directory.GetFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories))
                foreach (char c in File.ReadAllText(f)) if (c > 127) set.Add(c);
            var uni = new uint[set.Count];
            set.CopyTo(uni);
            fa.TryAddCharacters(uni, out uint[] missing);
            AssetDatabase.CreateAsset(fa, dest);
            foreach (var t in fa.atlasTextures) if (t != null && !AssetDatabase.IsSubAsset(t)) AssetDatabase.AddObjectToAsset(t, fa);
            if (fa.material != null && !AssetDatabase.IsSubAsset(fa.material)) AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Debug.Log("[Ch'Mickair] Police UI créée : " + dest + " (" + uni.Length + " caractères, " + (missing == null ? 0 : missing.Length) + " absents, " +
                      fa.atlasTextures.Length + " atlas).");
        }

        /// <summary>Police de l'interface en atlas dynamique : les glyphes absents de l'atlas statique (œ, ≈, ↔, −,
        /// ▲ ▼ ●, →…) sont générés à la demande depuis LiberationSans, au lieu de manquer dans le texte.
        ///   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.TmpSetup.EnableDynamicAtlas</summary>
        public static void EnableDynamicAtlas()
        {
            const string path = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
            var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(path);
            if (font == null) { Debug.LogError("[Ch'Mickair] Police TMP introuvable : " + path); return; }
            font.atlasPopulationMode = TMPro.AtlasPopulationMode.Dynamic;
            // Tous les caractères de l'interface (strings.csv, littéraux C#, ASCII) sont ajoutés d'avance à l'atlas :
            // un glyphe ajouté pendant une image pouvait rester invisible (lettres manquantes dans les captures).
            var set = new System.Collections.Generic.SortedSet<uint>();
            for (uint c = 32; c < 127; c++) set.Add(c);
            foreach (char c in File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets/i18n/strings.csv"))) set.Add(c);
            foreach (var f in Directory.GetFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories))
                foreach (char c in File.ReadAllText(f)) if (c > 127) set.Add(c);
            var uni = new uint[set.Count];
            set.CopyTo(uni);
            bool ok = font.TryAddCharacters(uni, out uint[] missing);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            Debug.Log("[Ch'Mickair] Police TMP en atlas dynamique (" + font.name + ") : " + uni.Length + " caractères, " +
                      (missing == null ? 0 : missing.Length) + " absents de LiberationSans" + (ok ? "" : " (ajout incomplet)") + ".");
        }
    }
}
