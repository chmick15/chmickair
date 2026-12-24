using System;

// Palette 60 / 30 / 10 et tailles des menus (retour client du 14/12/2026 : menus plus grands, plus lisibles, couleurs
// ordonnées). Logique pure, aucun UnityEngine : testée hors Unity (sim-tests, MenuRedesignTests). Le kit (UiTheme) lit
// ces valeurs ; docs/fr/ui-guide.md, « Palette 60 / 30 / 10 ».
//   60 % dominante neutre : fonds de panneaux et de pages (Dominant).
//   30 % secondaire       : cartes, boutons non actifs, onglets, en-têtes (Secondary).
//   10 % accent           : UNE couleur d'action (Accent) : sélection, bouton principal, prix et valeurs importantes, focus.
// Plus trois couleurs d'état, réservées aux états (succès, avertissement, danger) ; jamais de décor.
namespace ChMickair.Sim.Hud
{
    public static class MenuPalette
    {
        /// <summary>60 % : fond de panneau (sombre, neutre, légèrement bleuté).</summary>
        public static readonly Rgb Dominant = ItemStatuses.PanelRgb;
        /// <summary>30 % : carte, bouton non actif, onglet non choisi, en-tête (ardoise).</summary>
        public static readonly Rgb Secondary = ItemStatuses.CardRgb;
        /// <summary>10 % : l'accent or (événements, focus, détails ; l'action est teal : BrandPalette.Teal).</summary>
        public static readonly Rgb Accent = BrandPalette.Gold;
        /// <summary>Texte sur l'accent.</summary>
        public static readonly Rgb Ink = ItemStatuses.Ink;
        /// <summary>Texte principal (blanc) sur fond sombre.</summary>
        public static readonly Rgb Text = new Rgb(1f, 1f, 1f);

        /// <summary>États (réservés aux états, jamais au décor).</summary>
        public static readonly Rgb Success = BrandPalette.Success;
        public static readonly Rgb Warning = BrandPalette.Warning;
        public static readonly Rgb Danger = BrandPalette.Danger;

        /// <summary>Parts visées de la surface d'un menu.</summary>
        public const double ShareDominant = 0.60, ShareSecondary = 0.30, ShareAccent = 0.10;

        /// <summary>Contraste du texte blanc sur la carte (secondaire) réelle, scène noire ou blanche (bornes).</summary>
        public static double WorstTextOnSecondary()
        {
            double worst = double.MaxValue;
            foreach (var scene in new[] { new Rgb(0f, 0f, 0f), new Rgb(1f, 1f, 1f) })
                worst = Math.Min(worst, ItemStatuses.Contrast(new Rgb(1f, 1f, 1f), ItemStatuses.CardOver(scene)));
            return worst;
        }
    }

    /// <summary>Tailles des menus. Les menus (Échap, boutique) sont dessinés dans un repère logique puis agrandis d'un facteur
    /// unique : les tailles de texte (18 de référence) valent alors 22,5 px au repère 1600 × 896.</summary>
    public static class MenuMetrics
    {
        /// <summary>Facteur d'agrandissement des panneaux de menu (menu Échap, boutique).</summary>
        public const float Scale = 1.25f;
        /// <summary>Menu principal (logique) : 1200 × 672, soit 1500 × 840 à l'écran (recette du 23/12/2026 : « trop à défiler »).</summary>
        public const float MainW = 1200f, MainH = 672f;
        /// <summary>Boutique (logique) : 1200 × 640, soit 1500 × 800 à l'écran.</summary>
        public const float ShopW = 1200f, ShopH = 640f;
        /// <summary>Hauteur du repère de référence (UiGrid.RefHeight).</summary>
        public const float RefHeight = 896f;

        /// <summary>Taille réelle (repère 1600 × 896) d'un texte de taille logique `size`.</summary>
        public static float Effective(float size) => size * Scale;

        /// <summary>Part de la hauteur de l'écran occupée par un panneau de hauteur logique `h`.</summary>
        public static float HeightShare(float h) => h * Scale / RefHeight;

        /// <summary>Part de la largeur de l'écran occupée par un panneau de largeur logique `w`.</summary>
        public static float WidthShare(float w) => w * Scale / UiGrid.RefWidth;
    }
}
