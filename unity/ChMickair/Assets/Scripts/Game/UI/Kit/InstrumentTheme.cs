using ChMickair.Sim.Hud;
using UnityEngine;

// Couleurs des composants du bloc 3 (lots 2 et 3) : champ de saisie, jauges, vario LCD, carte. Valeurs dans
// Sim/Hud/InstrumentPalette.cs (testées : BrandPaletteTests) ; ici, seulement la conversion en Color. Une couleur d'écran
// n'est plus écrite en dur : elle vient d'ici ou de UiTheme (docs/fr/charte-graphique.md § 11).
namespace ChMickair.Game.UI.Kit
{
    public static class InstrumentTheme
    {
        static Color C(Rgb c, double a = 1.0) => new Color(c.R, c.G, c.B, (float)a);

        // ------------------------------------------------------------------ champ de saisie
        public static readonly Color FieldEdge = C(InstrumentPalette.FieldEdge, InstrumentPalette.FieldEdgeAlpha);
        public static readonly Color FieldFill = C(InstrumentPalette.FieldFill, InstrumentPalette.FieldFillAlpha);

        // ------------------------------------------------------------------ jauges du HUD
        /// <summary>Plaque d'une jauge : fond HUD 96 % (le texte y garde son contraste, neige comprise).</summary>
        public static Color GaugePlate => UiTheme.HudFill;
        public static readonly Color GaugeTrack = C(BrandPalette.White, InstrumentPalette.GaugeTrackAlpha);
        public static readonly Color GaugeLevel = C(BrandPalette.Objective);
        public static readonly Color GaugeRing = C(BrandPalette.Objective, InstrumentPalette.GaugeRingAlpha);
        public static readonly Color GaugeAccent = C(BrandPalette.Gold);
        public static readonly Color CompassRing = C(BrandPalette.White, InstrumentPalette.CompassRingAlpha);
        public static readonly Color CompassMajor = C(BrandPalette.White, InstrumentPalette.CompassMajorAlpha);
        public static readonly Color CompassMinor = C(BrandPalette.White, InstrumentPalette.CompassMinorAlpha);
        public static readonly Color CompassInner = C(BrandPalette.Night, InstrumentPalette.CompassInnerAlpha);

        // ------------------------------------------------------------------ vario LCD
        public static readonly Color LcdScreen = C(InstrumentPalette.LcdScreen);
        public static readonly Color LcdInk = C(InstrumentPalette.LcdInk);
        public static readonly Color LcdFaint = C(InstrumentPalette.LcdInk, InstrumentPalette.LcdFaintAlpha);
        public static readonly Color LcdOff = C(InstrumentPalette.LcdInk, InstrumentPalette.LcdOffAlpha);
        public static readonly Color LcdSink = C(InstrumentPalette.LcdSink);
        public static readonly Color LcdCase = C(InstrumentPalette.LcdCase, InstrumentPalette.LcdCaseAlpha);
        public static readonly Color LcdRim = C(InstrumentPalette.LcdRim);

        // ------------------------------------------------------------------ carte M
        public static readonly Color MapBack = C(BrandPalette.Night, InstrumentPalette.MapBackAlpha);
        public static readonly Color MapHalo = C(BrandPalette.Night, InstrumentPalette.MapHaloAlpha);
        public static readonly Color MapSelect = C(BrandPalette.Gold, InstrumentPalette.MapSelectAlpha);
        public static readonly Color MapMark = C(BrandPalette.White);
        public static readonly Color MapInk = C(BrandPalette.Night);
        public static readonly Color MapWaypoint = C(BrandPalette.Objective);
        public static readonly Color MapClimb = C(BrandPalette.Success);
        public static readonly Color MapSink = C(BrandPalette.Danger);
        public static readonly Color MapGlide = C(BrandPalette.Mist, 0.7);
        public static readonly Color MapCable = C(BrandPalette.Red);
        public static readonly Color MapEmphasis = C(BrandPalette.Mist);
    }
}
