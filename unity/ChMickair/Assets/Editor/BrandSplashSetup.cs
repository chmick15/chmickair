using UnityEditor;
using UnityEngine;

// Splash Unity (bloc 4) : le symbole compact du jeu (Assets/Branding/splash-symbole.png, issu de branding/icone-512.png) s'affiche
// avant le logo Unity, qui reste obligatoire en licence Personal. Fond du splash : Abysse de la charte.
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.BrandSplashSetup.Apply
namespace ChMickair.EditorTools
{
    public static class BrandSplashSetup
    {
        const string SymbolPath = "Assets/Branding/splash-symbole.png";

        public static void Apply()
        {
            AssetDatabase.ImportAsset(SymbolPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(SymbolPath) is TextureImporter ti && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SymbolPath);
            if (sprite == null) { Debug.LogError("[Ch'Mickair] Splash : symbole introuvable " + SymbolPath); return; }
            PlayerSettings.SplashScreen.logos = new[]
            {
                PlayerSettings.SplashScreenLogo.Create(2f, sprite),
                PlayerSettings.SplashScreenLogo.CreateWithUnityLogo(1.5f),
            };
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = true;
            PlayerSettings.SplashScreen.backgroundColor = new Color32(0x0E, 0x13, 0x1A, 255);
            AssetDatabase.SaveAssets();
            Debug.Log("[Ch'Mickair] Splash : symbole du jeu + logo Unity.");
        }
    }
}
