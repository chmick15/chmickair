using System.Collections.Generic;
using ChMickair.Sim;
using UnityEngine;

namespace ChMickair.Game.UI
{
    /// <summary>Imagerie de marque des écrans de base (bloc 4) : logo horizontal transparent et montage pilote + voile + vallée
    /// (Assets/Branding/Resources/Branding/, générés par tools/branding/generate_branding.py et BrandMontageCaptures), et mémoire
    /// des astuces de chargement déjà vues.</summary>
    public static class BrandArt
    {
        /// <summary>Rapport largeur / hauteur du logo horizontal (800 × 290).</summary>
        public const float LogoAspect = 800f / 290f;
        const string TipKey = "loading.tips.recent";

        /// <summary>Logo horizontal (symbole, nom, slogan) sans fond, pour poser sur un voile Nuit ; null s'il manque.</summary>
        public static Texture2D Logo => Resources.Load<Texture2D>("Branding/logo-horizontal");

        /// <summary>Montage selon l'écran : 21:9 au-delà d'un rapport de 2, sinon 16:9 ; null s'il manque.</summary>
        public static Texture2D Montage(float screenAspect) =>
            Resources.Load<Texture2D>(screenAspect > 2f ? "Branding/montage-21x9" : "Branding/montage-16x9");

        /// <summary>Astuce du prochain chargement (1…count), différente des dernières ; elle est mémorisée.</summary>
        public static int NextTip(int count)
        {
            List<int> hist = TipRotation.Parse(PlayerPrefs.GetString(TipKey, ""));
            int tip = TipRotation.Pick(count, hist, n => Random.Range(0, n));
            PlayerPrefs.SetString(TipKey, TipRotation.Serialize(TipRotation.Push(count, hist, tip)));
            return tip;
        }
    }
}
