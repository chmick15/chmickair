using UnityEditor;
using UnityEngine;

// Réglages d'import reproductibles des corps FBX du pilote (Assets/Art/Pilot, décision client du 2026-12-14).
// Rig générique (les os sont pilotés à la main par PilotRig/PilotBodyFbx, pas d'Animator), aucune animation, aucun matériau
// importé (matériaux URP Lit créés par le jeu), pas de caméras, lumières ni blendshapes. Textures : 1024 max, compressées.
namespace ChMickair.EditorTools
{
    public sealed class PilotBodyImport : AssetPostprocessor
    {
        const string Folder = "/Art/Pilot/";

        /// <summary>À augmenter quand les réglages changent : Unity réimporte alors les corps.</summary>
        public override uint GetVersion() => 3;

        void OnPreprocessModel()
        {
            if (!assetPath.Contains(Folder)) return;
            var mi = (ModelImporter)assetImporter;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.optimizeGameObjects = false;          // on garde tous les os (accès par nom)
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importVisibility = false;
            mi.useFileScale = true;
            mi.globalScale = 1f;
            mi.bakeAxisConversion = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = true;                    // le maillage est scindé (corps / tête, sans les mains) au premier chargement
            mi.generateSecondaryUV = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.skinWeights = ModelImporterSkinWeights.Standard;   // 4 os par sommet
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.Uncompressed;   // atlas 256² (256 Ko) : lu et recoloré par PilotAtlas (tenue)
            ti.isReadable = true;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.alphaSource = TextureImporterAlphaSource.None;
        }
    }
}
