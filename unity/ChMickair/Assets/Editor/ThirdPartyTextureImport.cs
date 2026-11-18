using UnityEditor;

// Réglages d'import automatiques des textures CC0 (Poly Haven, ambientCG) :
// normales au format OpenGL → « Normal map » ; rugosité, AO, hauteur → données
// linéaires (pas de correction sRGB) ; tout en 2K, compression haute qualité.
namespace ChMickair.EditorTools
{
    public sealed class ThirdPartyTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/ThirdParty/")) return;
            var ti = (TextureImporter)assetImporter;
            string p = assetPath.ToLowerInvariant();
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            if (p.Contains("nor_gl") || p.Contains("normalgl"))
                ti.textureType = TextureImporterType.NormalMap;
            else if (p.Contains("_rough") || p.Contains("roughness") || p.Contains("_ao") || p.Contains("ambientocclusion")
                     || p.Contains("_disp") || p.Contains("displacement") || p.Contains("_arm"))
                ti.sRGBTexture = false;
        }
    }
}
