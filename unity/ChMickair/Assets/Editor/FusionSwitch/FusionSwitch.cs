using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Interrupteur « Fusion présent / absent » (chantier 3). `Assets/Photon/` est gitignoré (licence Photon, importé par machine) : le projet
// doit compiler à 0 erreur dans les DEUX cas, sans intervention, et `ProjectSettings.asset` ne doit JAMAIS dépendre de la présence locale
// du SDK (un symbole périmé dans un fichier commité casserait la compilation d'un clone sans Fusion, avant que ce script puisse le
// retirer : un assemblage en erreur empêche tout script d'éditeur de se charger).
//
// Le symbole `CHM_FUSION` (contrainte de l'asmdef `ChMickair.NetFusion`) ne vit donc PAS dans les réglages du projet : il est défini par un
// fichier `csc.rsp` à côté de cet asmdef (`Assets/Scripts/Game/Net/Fusion/csc.rsp`, gitignoré), que ce script écrit quand
// `Assets/Photon/Fusion/Runtime/Fusion.Unity.asmdef` existe et supprime sinon. Clone sans Fusion : pas de `csc.rsp`, l'assemblage n'est
// pas compilé, le menu « En ligne » dit « Fusion absent ». Clone avec Fusion : ce script écrit le fichier au premier chargement (une
// recompilation) et le transport est actif.
// Fusion présent : le script impose aussi `FUSION_LOGLEVEL_WARN` (au lieu de `_INFO`) : sinon Fusion journalise les 8 premiers
// caractères de l'AppId dans la ligne `[StartGame]`.
namespace ChMickair.EditorTools
{
    [InitializeOnLoad]
    public static class FusionSwitch
    {
        const string Marker = "Assets/Photon/Fusion/Runtime/Fusion.Unity.asmdef";
        const string Rsp = "Assets/Scripts/Game/Net/Fusion/csc.rsp";
        const string Line = "-define:CHM_FUSION";

        static FusionSwitch() { Apply(); }

        public static bool FusionPresent => File.Exists(Marker);

        /// <summary>Journalise si le transport Fusion est compilé (`tools/unity_batch.sh -executeMethod ChMickair.EditorTools.FusionSwitch.Report`).</summary>
        public static void Report()
        {
            bool compiled = System.AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "ChMickair.NetFusion");
            Debug.Log($"[Ch'Mickair] Fusion : dossier {(FusionPresent ? "présent" : "absent")}, assemblage ChMickair.NetFusion {(compiled ? "COMPILÉ" : "non compilé")}.");
        }

        [MenuItem("Ch'Mickair/Synchroniser Fusion")]
        public static void Apply()
        {
            bool present = FusionPresent;
            if (present)
            {
                if (!File.Exists(Rsp) || File.ReadAllText(Rsp).Trim() != Line)
                {
                    File.WriteAllText(Rsp, Line + "\n");
                    Debug.Log("[Ch'Mickair] Fusion présent : symbole CHM_FUSION posé (csc.rsp local, gitignoré).");
                    AssetDatabase.ImportAsset(Rsp, ImportAssetOptions.ForceUpdate);
                }
            }
            else if (File.Exists(Rsp))
            {
                File.Delete(Rsp);
                if (File.Exists(Rsp + ".meta")) File.Delete(Rsp + ".meta");
                Debug.Log("[Ch'Mickair] Fusion absent : csc.rsp retiré, ChMickair.NetFusion n'est pas compilé.");
                AssetDatabase.Refresh();
            }
            if (present) EnforceLogLevel();
        }

        // Journalisation de Fusion : WARN et plus (réglage de compilation par plateforme, donc dans ProjectSettings : seulement quand le SDK
        // est là ; un symbole FUSION_* périmé ne gêne pas un clone sans Fusion, aucun code du jeu ne le lit).
        static void EnforceLogLevel()
        {
            foreach (var t in new[] { UnityEditor.Build.NamedBuildTarget.Standalone, UnityEditor.Build.NamedBuildTarget.WebGL, UnityEditor.Build.NamedBuildTarget.iOS, UnityEditor.Build.NamedBuildTarget.Android })
            {
                string cur;
                try { cur = PlayerSettings.GetScriptingDefineSymbols(t); } catch (System.Exception) { continue; }
                var list = cur.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
                if (!list.Contains("FUSION_LOGLEVEL_INFO")) continue;   // déjà réglé (ou Fusion pas encore initialisé : ne rien inventer)
                list.Remove("FUSION_LOGLEVEL_INFO");
                if (!list.Any(s => s.StartsWith("FUSION_LOGLEVEL_"))) list.Add("FUSION_LOGLEVEL_WARN");
                PlayerSettings.SetScriptingDefineSymbols(t, string.Join(";", list));
            }
        }
    }
}
