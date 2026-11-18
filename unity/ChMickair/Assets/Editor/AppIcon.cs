using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// Icône du jeu (Mac et Windows) : Assets/Branding/icon.png, image procédurale maison (générée hors projet, sans fichier tiers).
// Appelée par BuildMac.Build et BuildMac.BuildWindows avant la construction : toutes les icônes de la cible Standalone
// (application, barre des tâches, etc.) reçoivent la même image ; Unity en tire les tailles (PlayerIcon.icns sur Mac).
namespace ChMickair.EditorTools
{
    public static class AppIcon
    {
        const string IconPath = "Assets/Branding/icon.png";

        public static void Apply()
        {
            var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("[Ch'Mickair] icône absente : " + IconPath);
                return;
            }
            if (!importer.isReadable || importer.mipmapEnabled || importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                importer.isReadable = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (tex == null)
            {
                Debug.LogError("[Ch'Mickair] icône non chargée : " + IconPath);
                return;
            }
            // Type d'icône par défaut de la cible Standalone (application) ; Unity en tire les tailles du Mac (PlayerIcon.icns).
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, new[] { tex }, default);
            Debug.Log("[Ch'Mickair] icône du lecteur : Standalone (Mac et Windows), " + IconPath);
        }
    }
}
