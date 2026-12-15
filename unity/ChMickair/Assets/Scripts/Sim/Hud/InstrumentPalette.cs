using System.Collections.Generic;

// Charte graphique, bloc 3 (lots 2 et 3, 15/12/2026) : couleurs des composants qui n'étaient pas dans la palette de base
// (dialogues, champs de saisie, jauges, vario LCD, carte). Logique pure, aucun UnityEngine : testée hors Unity (BrandPaletteTests).
// Toute valeur dérive d'une couleur de BrandPalette, sauf l'écran du vario (LCD neutre, exception documentée § 11 de la charte).
namespace ChMickair.Sim.Hud
{
    public static class InstrumentPalette
    {
        // ------------------------------------------------------------------ champ de saisie : contour fin (hairline)

        /// <summary>Contour d'un champ de texte : Brume à 45 %, 1 px autour d'un fond Nuit à 80 %.</summary>
        public static readonly Rgb FieldEdge = BrandPalette.Mist;
        public const double FieldEdgeAlpha = 0.45;
        public static readonly Rgb FieldFill = BrandPalette.Night;
        public const double FieldFillAlpha = 0.80;

        // ------------------------------------------------------------------ jauges du HUD

        /// <summary>Piste d'une jauge : blanc 20 % (décor : la valeur est écrite en chiffres à côté) ; plaque = fond HUD 96 %
        /// (et non plus 50 % : le texte garde le contraste de la charte même sur la neige).</summary>
        public const double GaugeTrackAlpha = 0.20;
        public const double GaugeRingAlpha = 0.55;
        public const double CompassRingAlpha = 0.10, CompassMajorAlpha = 0.90, CompassMinorAlpha = 0.25, CompassInnerAlpha = 0.85;

        // ------------------------------------------------------------------ vario LCD (exception : écran d'instrument réel)

        /// <summary>Verre du LCD : gris-vert pâle (un écran de vario réel), seul neutre hors charte ; l'encre est celle de la charte.</summary>
        public static readonly Rgb LcdScreen = BrandPalette.FromHex("#BDC4B8");
        public static readonly Rgb LcdInk = BrandPalette.Ink;
        public static readonly Rgb LcdSink = BrandPalette.RedDeep;
        public static readonly Rgb LcdCase = BrandPalette.RidgeLow;
        public static readonly Rgb LcdRim = BrandPalette.Night;
        public const double LcdFaintAlpha = 0.22, LcdOffAlpha = 0.35, LcdCaseAlpha = 0.96;

        // ------------------------------------------------------------------ carte (légende et interface ; le terrain reste cartographique)

        /// <summary>Fond de la carte M : Nuit à 97 %.</summary>
        public const double MapBackAlpha = 0.97;
        /// <summary>Halo sombre sous un repère, anneau de sélection (or) et liseré de repère.</summary>
        public const double MapHaloAlpha = 0.60, MapSelectAlpha = 0.55;

        static ContrastPair P(string name, Rgb fg, double fa, Layer[] bg, WcagLevel lvl, Rgb[] scenes = null)
            => new ContrastPair { Name = name, Fg = fg, FgAlpha = fa, Bg = bg, Level = lvl, Scenes = scenes };

        static Layer L(Rgb c, double a = 1.0) => new Layer(c, a);

        /// <summary>Le champ de texte vu de dessus : menu, contour Brume, fond Nuit.</summary>
        public static Layer[] FieldBg => new[] { L(BrandPalette.Scrim, BrandPalette.ScrimAlpha), L(BrandPalette.Night, BrandPalette.PanelAlpha), L(FieldEdge, FieldEdgeAlpha), L(FieldFill, FieldFillAlpha) };

        /// <summary>Fond de la carte M.</summary>
        public static Layer[] MapBg => new[] { L(BrandPalette.Night, MapBackAlpha) };

        /// <summary>Paires ajoutées par les lots 2 et 3 du bloc 3 (même format que BrandPalette.Pairs).</summary>
        public static List<ContrastPair> Pairs()
        {
            var aa = WcagLevel.AA; var aaa = WcagLevel.AAA;
            var card = BrandPalette.CardBg;
            var hud = BrandPalette.HudBg;
            return new List<ContrastPair>
            {
                // dialogues = carte éclairée
                P("Dialogue : texte secondaire / carte", BrandPalette.White, BrandPalette.TextSecondaryAlpha, card, aa),
                P("Dialogue : avertissement / carte", BrandPalette.Warning, 1, card, aa),
                P("Dialogue : danger / carte", BrandPalette.Danger, 1, card, aa),
                P("Dialogue : succès / carte", BrandPalette.Success, 1, card, aa),
                P("Dialogue : brume / carte", BrandPalette.Mist, 1, card, aa),
                // champ de saisie à contour fin
                P("Champ : texte / fond", BrandPalette.White, BrandPalette.TextPrimaryAlpha, FieldBg, aaa),
                P("Champ : indice / fond", BrandPalette.White, BrandPalette.TextMutedAlpha, FieldBg, aa),
                P("Champ : or (saisie) / fond", BrandPalette.Gold, 1, FieldBg, aa),
                // GPS et jauges (plaque HUD 96 %)
                P("HUD : texte secondaire (GPS)", BrandPalette.White, BrandPalette.TextSecondaryAlpha, hud, aaa, BrandPalette.UpToMid),
                P("HUD : texte secondaire (GPS, neige)", BrandPalette.White, BrandPalette.TextSecondaryAlpha, hud, aa, BrandPalette.SnowOnly),
                P("HUD : brume (état du GPS)", BrandPalette.Mist, 1, hud, aaa),
                P("HUD : jauge objectif (niveau, anneau)", BrandPalette.Objective, 1, hud, aaa),
                P("HUD : jauge or (accélérateur)", BrandPalette.Gold, 1, hud, aaa),
                // vario LCD : écran neutre, encre de la charte
                P("Vario LCD : encre / écran", BrandPalette.Ink, 1, new[] { L(LcdScreen) }, aaa),
                P("Vario LCD : descente / écran", LcdSink, 1, new[] { L(LcdScreen) }, aa),
                // carte M (fond Nuit 97 %)
                P("Carte : texte / fond", BrandPalette.White, BrandPalette.TextPrimaryAlpha, MapBg, aaa),
                P("Carte : or (sélection) / fond", BrandPalette.Gold, 1, MapBg, aaa),
                P("Carte : objectif (repère) / fond", BrandPalette.Objective, 1, MapBg, aaa),
                P("Carte : succès (montée) / fond", BrandPalette.Success, 1, MapBg, aaa),
                P("Carte : danger (descente) / fond", BrandPalette.Danger, 1, MapBg, aa),
            };
        }
    }
}
