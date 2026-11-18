using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Configuration du projet par code (reproductible, lançable en ligne de commande) :
//   Unity -batchmode -projectPath unity/ChMickair -executeMethod ChMickair.EditorTools.ProjectSetup.Run -quit
namespace ChMickair.EditorTools
{
    public static class ProjectSetup
    {
        const string UrpPath = "Assets/Settings/ChMickair_URP.asset";

        [MenuItem("Ch'Mickair/Configurer le projet")]
        public static void Run()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath);
            if (urp == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, "Assets/Settings/ChMickair_Renderer.asset");
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp, UrpPath);
            }
            // La profondeur de la scène doit être copiée APRÈS LES OPAQUES : les nuages (transparents)
            // la lisent pour passer derrière le relief et les bâtiments (copie après les transparents =
            // profondeur vide pendant leur rendu → nuages dessinés par-dessus tout).
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/ChMickair_Renderer.asset");
            if (rd != null) { rd.copyDepthMode = CopyDepthMode.AfterOpaques; EditorUtility.SetDirty(rd); }
            // Valeurs par défaut du préréglage « Haut » (v20, GameSettings.Presets) : ombres à 700 m sur 3 cascades,
            // anticrénelage SMAA (caméra) et pas de MSAA ; les préréglages les changent à l'exécution.
            urp.shadowDistance = 700f;
            urp.shadowCascadeCount = 3;
            urp.mainLightShadowmapResolution = 2048;
            urp.supportsHDR = true;
            urp.msaaSampleCount = 1;
            urp.supportsCameraDepthTexture = true;
            // Copie opaque inutile : aucun shader du projet ne lit _CameraOpaqueTexture (v20, vérifié par grep).
            urp.supportsCameraOpaqueTexture = false;
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "Ch'Mickair";
            PlayerSettings.productName = "Ch'Mickair";
            AssetDatabase.SaveAssets();
            Debug.Log("[Ch'Mickair] Projet configuré : URP, espace linéaire.");
        }
    }
}
