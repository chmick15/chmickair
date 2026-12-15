using System;
using System.Collections.Generic;
using System.Globalization;

// Charte graphique Ch'Mickair (identité visuelle, bloc 1, 15/12/2026) : LA source de vérité des couleurs du jeu ET du logo.
// Logique pure, aucun UnityEngine : testée hors Unity (sim-tests, BrandPaletteTests). Le kit (UiTheme) et MenuPalette lisent
// d'ici leurs couleurs ; le logo (bloc 2) reprend les mêmes hex. Doc : docs/fr/charte-graphique.md (tableau, ratios, interdits).
//
// Règle 60 / 30 / 10 :
//   60 % DOMINANTE  : nuit bleutée (fonds, masses, panneaux)                 -> Night, Abyss, Scrim
//   30 % SECONDAIRE : ardoise des crêtes (voile, crêtes, cartes, boutons)    -> Ridge*, Slate*, Mist
//   10 % ACCENT OR  : événements, focus, détails (jamais une action)         -> Gold*
// Plus : TEAL = action (bouton principal), BRIQUE/ROUGE = destructif, couleurs d'ÉTAT (réservées aux états).
// Contraste : WCAG AA (4,5:1) sur tout texte ; AAA (7:1) sur le HUD, les valeurs et les messages.
// Fonds translucides : le contraste est mesuré sur le fond RÉEL, composé en espace linéaire (comme Unity) sur des scènes
// bornes : noire, gris moyen (vallée ensoleillée, luminance 0,22) et blanche (neige plein cadre).
namespace ChMickair.Sim.Hud
{
    /// <summary>Famille d'une couleur de la charte (sa part dans la règle 60 / 30 / 10, ou son rôle réservé).</summary>
    public enum PaletteGroup { Dominant, Secondary, Accent, Action, Destructive, Neutral, State, Light }

    /// <summary>Niveau WCAG exigé pour une paire texte / fond.</summary>
    public enum WcagLevel { AA, AAA }

    /// <summary>Une couleur nommée de la charte.</summary>
    public readonly struct Swatch
    {
        public readonly string Name, Hex, Usage;
        public readonly PaletteGroup Group;
        public readonly Rgb Rgb;
        public Swatch(string name, string hex, PaletteGroup group, string usage)
        {
            Name = name; Hex = hex; Group = group; Usage = usage; Rgb = BrandPalette.FromHex(hex);
        }
    }

    /// <summary>Calque d'un fond : couleur et opacité (posé sur ce qui est dessous).</summary>
    public readonly struct Layer
    {
        public readonly Rgb Color;
        public readonly double Alpha;
        public Layer(Rgb c, double a) { Color = c; Alpha = a; }
    }

    /// <summary>Paire texte / fond à prouver. Le fond est une pile de calques posée sur la scène (du bas vers le haut).</summary>
    public sealed class ContrastPair
    {
        public string Name;
        public Rgb Fg;
        public double FgAlpha = 1.0;
        public Layer[] Bg;
        public WcagLevel Level;
        /// <summary>Scènes sur lesquelles le niveau est exigé (fonds translucides) ; fond opaque : sans effet.</summary>
        public Rgb[] Scenes;
        /// <summary>Thème : « sombre » ou « clair ».</summary>
        public bool Light;

        /// <summary>Ratio le plus faible sur les scènes exigées.</summary>
        public double Worst()
        {
            double w = double.MaxValue;
            foreach (var s in Scenes ?? BrandPalette.AllScenes)
            {
                Rgb bg = s;
                foreach (var l in Bg) bg = ItemStatuses.Over(l.Color, l.Alpha, bg);
                Rgb fg = ItemStatuses.Over(Fg, FgAlpha, bg);
                w = Math.Min(w, ItemStatuses.Contrast(fg, bg));
            }
            return w;
        }

        public double Required => Level == WcagLevel.AAA ? BrandPalette.AAA : BrandPalette.AA;
    }

    /// <summary>Dégradé doux autorisé : deux arrêts de la même famille ; le texte posé dessus doit passer sur les deux.</summary>
    public readonly struct SoftGradient
    {
        public readonly string Name;
        public readonly Rgb From, To, Text;
        public readonly WcagLevel Level;
        public SoftGradient(string name, Rgb from, Rgb to, Rgb text, WcagLevel level) { Name = name; From = from; To = to; Text = text; Level = level; }
    }

    public static class BrandPalette
    {
        public const double AA = 4.5, AAA = 7.0;

        public static Rgb FromHex(string hex)
        {
            string h = hex.TrimStart('#');
            int V(int i) => int.Parse(h.Substring(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new Rgb(V(0) / 255f, V(2) / 255f, V(4) / 255f);
        }

        public static string ToHex(Rgb c)
        {
            int B(float v) => (int)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 255f, MidpointRounding.AwayFromZero);
            return "#" + B(c.R).ToString("X2") + B(c.G).ToString("X2") + B(c.B).ToString("X2");
        }

        // ------------------------------------------------------------------ 60 % dominante : la nuit bleutée

        /// <summary>Fond de panneau (menus, HUD), translucide (PanelAlpha / HudAlpha).</summary>
        public static readonly Rgb Night = FromHex("#05080B");
        /// <summary>Fond opaque d'un volet (menu principal, défis) et dégradé de fond.</summary>
        public static readonly Rgb Abyss = FromHex("#0E131A");
        /// <summary>Voile plein écran derrière un menu ou un dialogue (ScrimAlpha).</summary>
        public static readonly Rgb Scrim = FromHex("#05080A");

        // ------------------------------------------------------------------ 30 % secondaire : l'ardoise des crêtes (voile, cartes)

        /// <summary>Carte de liste au repos, crête sombre.</summary>
        public static readonly Rgb Ridge = FromHex("#33404A");
        public static readonly Rgb RidgeHigh = FromHex("#475761");
        public static readonly Rgb RidgeLow = FromHex("#1F262B");
        /// <summary>Surface d'un bouton courant (valeur de teinte : affiché plus sombre, voir Shown).</summary>
        public static readonly Rgb Slate = FromHex("#8CA1AB");
        public static readonly Rgb SlateHigh = FromHex("#ADBFC7");
        public static readonly Rgb SlatePress = FromHex("#4C5C63");
        /// <summary>Onglet non choisi (valeur de teinte).</summary>
        public static readonly Rgb Tab = FromHex("#6B808A");
        public static readonly Rgb TabHigh = FromHex("#8599A3");
        public static readonly Rgb TabPress = FromHex("#475459");
        /// <summary>Ardoise claire : voile du logo sur fond sombre, ton neutre, crêtes lointaines.</summary>
        public static readonly Rgb Mist = FromHex("#C7D6E0");

        // ------------------------------------------------------------------ 10 % accent : l'or (événements, focus, détails)

        /// <summary>Or : événement (pièce, réussite, record), titre de section, focus.</summary>
        public static readonly Rgb Gold = FromHex("#FFDB73");
        /// <summary>Or profond : interrupteur allumé, aplat doré, voile du logo en accent.</summary>
        public static readonly Rgb GoldDeep = FromHex("#E6B842");
        /// <summary>Or sourd : onglet ou ligne choisis (fond, texte encre).</summary>
        public static readonly Rgb GoldMuted = FromHex("#9E7A24");
        public static readonly Rgb GoldMutedHigh = FromHex("#B89438");
        /// <summary>Or pour un TEXTE sur fond clair (logo clair, documents).</summary>
        public static readonly Rgb GoldOnLight = FromHex("#7A5A0E");

        // ------------------------------------------------------------------ action : teal (bouton principal)

        /// <summary>Bouton principal (Commencer, Valider, Y aller) : fond teal, texte encre. Valeurs À L'ÉCRAN.</summary>
        /// <summary>Bouton désactivé (bloc 3) : fond ardoise éteinte, opaque ; son libellé passe en Brume à 85 % (lisible, AA).</summary>
        public static readonly Rgb DisabledFill = FromHex("#38434B");
        public const double DisabledTextAlpha = 0.85;
        /// <summary>Piste d'un interrupteur éteint (bloc 3).</summary>
        public static readonly Rgb SwitchOff = FromHex("#566872");
        /// <summary>Dégradé doux d'un fond sombre (bloc 3) : le bas est multiplié par ce facteur (le haut reste la valeur de la charte :
        /// les contrastes prouvés valent au plus clair, le bas n'est que plus sombre).</summary>
        public const double GradientBottom = 0.84;
        public static readonly Rgb Teal = FromHex("#2BB8A8");
        public static readonly Rgb TealHigh = FromHex("#5FD6C8");
        public static readonly Rgb TealPress = FromHex("#1E9A8C");
        /// <summary>Teal pour un TEXTE ou un aplat sur fond clair (logo clair, liens sur clair).</summary>
        public static readonly Rgb TealDeep = FromHex("#0B6E64");

        // ------------------------------------------------------------------ destructif : brique et rouge

        /// <summary>Bouton destructif (Quitter, Supprimer) : brique au repos, rouge au survol, texte blanc (valeurs de teinte).</summary>
        public static readonly Rgb Brick = FromHex("#9E4D47");
        public static readonly Rgb Red = FromHex("#C7332E");
        public static readonly Rgb RedDeep = FromHex("#731A1A");
        /// <summary>Rouge pour un TEXTE sur fond clair.</summary>
        public static readonly Rgb RedOnLight = FromHex("#B3261E");

        // ------------------------------------------------------------------ neutres

        /// <summary>Blanc du texte (opacités : principal 0,95, secondaire 0,80, atténué 0,68, désactivé 0,45).</summary>
        public static readonly Rgb White = FromHex("#FFFFFF");
        /// <summary>Encre : texte sur fond clair, doré ou teal.</summary>
        public static readonly Rgb Ink = FromHex("#121412");
        /// <summary>Encre douce : texte secondaire sur fond clair.</summary>
        public static readonly Rgb InkSoft = FromHex("#46525C");
        public static readonly Rgb Black = FromHex("#000000");
        public const double TextPrimaryAlpha = 0.95, TextSecondaryAlpha = 0.80, TextMutedAlpha = 0.68, TextDisabledAlpha = 0.45;
        public const double RuleAlpha = 0.12, EdgeAlpha = 0.14;

        // ------------------------------------------------------------------ fond clair

        /// <summary>Neige : fond clair (logo clair, documents, planches).</summary>
        public static readonly Rgb Snow = FromHex("#F2F4F5");
        /// <summary>Touche du clavier (infobulle) : fond clair, texte encre.</summary>
        public static readonly Rgb KeyCap = FromHex("#DBE0E3");

        // ------------------------------------------------------------------ états (réservés aux états et messages, jamais au décor)

        public static readonly Rgb Success = FromHex("#99FFB3");
        public static readonly Rgb Warning = FromHex("#FFBF73");
        public static readonly Rgb Danger = FromHex("#FF8C80");
        /// <summary>Alerte du HUD (chute, danger en vol).</summary>
        public static readonly Rgb Alert = FromHex("#FF8C61");
        /// <summary>Objectif de mission, leçon, épreuve.</summary>
        public static readonly Rgb Objective = FromHex("#8CE5FF");
        /// <summary>Fond d'un message d'alerte (HUD) et d'un message d'objectif.</summary>
        public static readonly Rgb AlertFill = FromHex("#260A07");
        public static readonly Rgb ObjectiveFill = FromHex("#08202A");

        // ------------------------------------------------------------------ opacités des fonds

        /// <summary>Panneau de menu (posé sur le voile ScrimAlpha).</summary>
        public const double PanelAlpha = 0.92;
        /// <summary>Fond d'un texte du HUD (instrument, message) : 0,96 garde l'AAA jusqu'à une scène gris moyen et l'AA sur la neige.</summary>
        public const double HudAlpha = 0.96;
        public const double ScrimAlpha = 0.88;
        public const double CardAlpha = 0.96;

        // ------------------------------------------------------------------ scènes bornes

        /// <summary>Gris moyen sRGB 0,5 (luminance 0,21) : une vallée ensoleillée, borne haute « courante » du décor.</summary>
        public static readonly Rgb SceneMid = FromHex("#808080");
        public static readonly Rgb[] AllScenes = { Black, SceneMid, White };
        public static readonly Rgb[] UpToMid = { Black, SceneMid };
        public static readonly Rgb[] SnowOnly = { White };

        /// <summary>Couleur affichée d'un bouton UGUI : l'image (teinte `img`) MULTIPLIÉE par la teinte d'état (`tint`), en
        /// linéaire. UiKit.Tint met la même teinte sur l'image et sur l'état « repos » : au repos, une couleur s'affiche « au carré »
        /// (plus sombre), sauf si elle passe par UiTheme.ForTint (racine carrée : affichée telle quelle).</summary>
        public static Rgb Shown(Rgb img, Rgb tint)
        {
            float M(float a, float b) => (float)ItemStatuses.ToSrgb(ItemStatuses.ToLinear(a) * ItemStatuses.ToLinear(b));
            return new Rgb(M(img.R, tint.R), M(img.G, tint.G), M(img.B, tint.B));
        }

        /// <summary>Teinte à donner pour qu'un bouton s'affiche à `onScreen` (même calcul que UiTheme.ForTint).</summary>
        public static Rgb ForTint(Rgb onScreen)
        {
            float F(float c) => (float)ItemStatuses.ToSrgb(Math.Sqrt(ItemStatuses.ToLinear(c)));
            return new Rgb(F(onScreen.R), F(onScreen.G), F(onScreen.B));
        }

        // ------------------------------------------------------------------ la palette nommée (tableau de la charte)

        public static readonly Swatch[] Swatches =
        {
            new Swatch("Nuit", "#05080B", PaletteGroup.Dominant, "fond des panneaux (92 %) et du HUD (96 %)"),
            new Swatch("Abysse", "#0E131A", PaletteGroup.Dominant, "volet opaque, bas des dégradés de fond"),
            new Swatch("Voile d'écran", "#05080A", PaletteGroup.Dominant, "voile plein écran derrière menu et dialogue (88 %)"),
            new Swatch("Crête", "#33404A", PaletteGroup.Secondary, "carte au repos, masse secondaire"),
            new Swatch("Crête claire", "#475761", PaletteGroup.Secondary, "carte survolée"),
            new Swatch("Crête sombre", "#1F262B", PaletteGroup.Secondary, "carte pressée, piste"),
            new Swatch("Ardoise", "#8CA1AB", PaletteGroup.Secondary, "bouton courant (teinte)"),
            new Swatch("Ardoise claire", "#ADBFC7", PaletteGroup.Secondary, "bouton courant survolé (teinte)"),
            new Swatch("Ardoise pressée", "#4C5C63", PaletteGroup.Secondary, "bouton courant pressé (teinte)"),
            new Swatch("Onglet", "#6B808A", PaletteGroup.Secondary, "onglet non choisi (teinte)"),
            new Swatch("Brume", "#C7D6E0", PaletteGroup.Secondary, "voile du logo sur sombre, ton neutre"),
            new Swatch("Or", "#FFDB73", PaletteGroup.Accent, "événement, titre de section, focus"),
            new Swatch("Or profond", "#E6B842", PaletteGroup.Accent, "interrupteur allumé, aplat doré"),
            new Swatch("Or sourd", "#9E7A24", PaletteGroup.Accent, "onglet ou ligne choisis (texte encre)"),
            new Swatch("Or sourd clair", "#B89438", PaletteGroup.Accent, "onglet choisi survolé"),
            new Swatch("Or sur clair", "#7A5A0E", PaletteGroup.Accent, "texte doré sur fond clair"),
            new Swatch("Teal", "#2BB8A8", PaletteGroup.Action, "bouton principal (texte encre)"),
            new Swatch("Teal clair", "#5FD6C8", PaletteGroup.Action, "bouton principal survolé"),
            new Swatch("Teal pressé", "#1E9A8C", PaletteGroup.Action, "bouton principal pressé"),
            new Swatch("Teal profond", "#0B6E64", PaletteGroup.Action, "action ou logo sur fond clair"),
            new Swatch("Brique", "#9E4D47", PaletteGroup.Destructive, "bouton destructif au repos (teinte)"),
            new Swatch("Rouge", "#C7332E", PaletteGroup.Destructive, "bouton destructif survolé"),
            new Swatch("Rouge profond", "#731A1A", PaletteGroup.Destructive, "bouton destructif pressé"),
            new Swatch("Rouge sur clair", "#B3261E", PaletteGroup.Destructive, "texte destructif sur fond clair"),
            new Swatch("Blanc", "#FFFFFF", PaletteGroup.Neutral, "texte : 95 % principal, 80 % secondaire, 68 % atténué, 45 % désactivé ; filets 12-14 %"),
            new Swatch("Encre", "#121412", PaletteGroup.Neutral, "texte sur or, teal et fonds clairs"),
            new Swatch("Encre douce", "#46525C", PaletteGroup.Neutral, "texte secondaire sur fond clair"),
            new Swatch("Neige", "#F2F4F5", PaletteGroup.Light, "fond clair (logo clair, documents)"),
            new Swatch("Touche", "#DBE0E3", PaletteGroup.Light, "touche de clavier, infobulle claire"),
            new Swatch("Succès", "#99FFB3", PaletteGroup.State, "réussite, bon état, diagnostic"),
            new Swatch("Avertissement", "#FFBF73", PaletteGroup.State, "attention, rappel"),
            new Swatch("Danger", "#FF8C80", PaletteGroup.State, "échec, danger"),
            new Swatch("Alerte", "#FF8C61", PaletteGroup.State, "alerte du HUD (chute, vent fort)"),
            new Swatch("Objectif", "#8CE5FF", PaletteGroup.State, "objectif de mission, leçon"),
            new Swatch("Fond d'alerte", "#260A07", PaletteGroup.State, "fond d'un message d'alerte (96 %)"),
            new Swatch("Fond d'objectif", "#08202A", PaletteGroup.State, "fond d'un message d'objectif (96 %)"),
        };

        /// <summary>Teinte d'une famille, pour les vérifications (un nom par couleur).</summary>
        public static IEnumerable<Swatch> InGroup(PaletteGroup g)
        {
            foreach (var s in Swatches) if (s.Group == g) yield return s;
        }

        // ------------------------------------------------------------------ fonds réels

        static Layer L(Rgb c, double a = 1.0) => new Layer(c, a);
        /// <summary>Menu : voile d'écran, puis panneau.</summary>
        public static Layer[] MenuBg => new[] { L(Scrim, ScrimAlpha), L(Night, PanelAlpha) };
        /// <summary>Carte posée sur un panneau de menu.</summary>
        public static Layer[] CardBg => new[] { L(Scrim, ScrimAlpha), L(Night, PanelAlpha), L(Ridge, CardAlpha) };
        /// <summary>Texte du HUD : fond nuit à 96 % sur la scène.</summary>
        public static Layer[] HudBg => new[] { L(Night, HudAlpha) };
        public static Layer[] Opaque(Rgb c) => new[] { L(c) };

        static ContrastPair P(string name, Rgb fg, double fa, Layer[] bg, WcagLevel lvl, Rgb[] scenes = null, bool light = false)
            => new ContrastPair { Name = name, Fg = fg, FgAlpha = fa, Bg = bg, Level = lvl, Scenes = scenes, Light = light };

        /// <summary>Toutes les paires texte / fond de la charte, avec leur niveau exigé.</summary>
        public static List<ContrastPair> Pairs()
        {
            var aa = WcagLevel.AA; var aaa = WcagLevel.AAA;
            var focusShown = Shown(Gold, Gold);   // focus : FocusFill sur l'image ET en teinte d'état « sélectionné »
            return new List<ContrastPair>
            {
                // --- menus (fond sombre : voile + panneau, sur scène noire, grise ou blanche)
                P("Texte principal / menu", White, TextPrimaryAlpha, MenuBg, aaa),
                P("Texte secondaire / menu", White, TextSecondaryAlpha, MenuBg, aaa),
                P("Texte atténué / menu", White, TextMutedAlpha, MenuBg, aa),
                P("Or (titre, valeur) / menu", Gold, 1, MenuBg, aaa),
                P("Teal (lien d'action) / menu", Teal, 1, MenuBg, aa),
                P("Brume / menu", Mist, 1, MenuBg, aaa),
                P("Succès / menu", Success, 1, MenuBg, aaa),
                P("Avertissement / menu", Warning, 1, MenuBg, aaa),
                P("Danger / menu", Danger, 1, MenuBg, aaa),
                P("Texte principal / carte", White, TextPrimaryAlpha, CardBg, aa),
                P("Texte atténué / carte", White, TextMutedAlpha, CardBg, aa),
                P("Or / carte", Gold, 1, CardBg, aa),
                // --- boutons (couleurs affichées : image × teinte d'état)
                P("Encre / bouton principal (repos)", Ink, 1, Opaque(Teal), aaa),
                P("Encre / bouton principal (survol)", Ink, 1, Opaque(Shown(ForTint(Teal), ForTint(TealHigh))), aaa),
                P("Encre / bouton principal (pressé)", Ink, 1, Opaque(Shown(ForTint(Teal), ForTint(TealPress))), aa),
                P("Encre / focus or", Ink, 1, Opaque(focusShown), aaa),
                P("Encre / onglet choisi", Ink, 1, Opaque(GoldMuted), aa),
                P("Encre / onglet choisi (survol)", Ink, 1, Opaque(Shown(ForTint(GoldMuted), ForTint(GoldMutedHigh))), aa),
                P("Texte principal / bouton courant (repos)", White, TextPrimaryAlpha, Opaque(Shown(Slate, Slate)), aa),
                P("Texte principal / bouton courant (survol)", White, TextPrimaryAlpha, Opaque(Shown(Slate, SlateHigh)), aa),
                P("Texte principal / onglet (repos)", White, TextPrimaryAlpha, Opaque(Shown(Tab, Tab)), aa),
                P("Texte principal / onglet (survol)", White, TextPrimaryAlpha, Opaque(Shown(Tab, TabHigh)), aa),
                P("Texte désactivé / bouton désactivé", Mist, DisabledTextAlpha, Opaque(DisabledFill), aa),
                P("Texte désactivé / carte", Mist, DisabledTextAlpha, new[] { L(DisabledFill) }, aa),
                P("Oui / Non / interrupteur éteint (carte)", White, TextPrimaryAlpha, CardBg, aa),
                P("Texte principal / destructif (repos)", White, TextPrimaryAlpha, Opaque(Shown(Brick, Brick)), aa),
                P("Texte principal / destructif (survol)", White, TextPrimaryAlpha, Opaque(Shown(Brick, Red)), aa),
                // --- HUD, valeurs, messages : AAA jusqu'à une scène gris moyen, AA sur la neige (borne blanche)
                P("HUD : valeur blanche", White, TextPrimaryAlpha, HudBg, aaa),
                P("HUD : or (événement)", Gold, 1, HudBg, aaa),
                P("HUD : succès (diagnostic)", Success, 1, HudBg, aaa),
                P("HUD : avertissement", Warning, 1, HudBg, aaa, UpToMid),
                P("HUD : avertissement (neige)", Warning, 1, HudBg, aa, SnowOnly),
                P("HUD : objectif", Objective, 1, HudBg, aaa),
                P("HUD : danger", Danger, 1, HudBg, aaa, UpToMid),
                P("HUD : danger (neige)", Danger, 1, HudBg, aa, SnowOnly),
                P("HUD : texte atténué", White, TextMutedAlpha, HudBg, aaa, UpToMid),
                P("HUD : texte atténué (neige)", White, TextMutedAlpha, HudBg, aa, SnowOnly),
                P("Message d'alerte", Alert, 1, new[] { L(AlertFill, HudAlpha) }, aaa, UpToMid),
                P("Message d'alerte (neige)", Alert, 1, new[] { L(AlertFill, HudAlpha) }, aa, SnowOnly),
                P("Message d'alerte : texte blanc", White, TextPrimaryAlpha, new[] { L(AlertFill, HudAlpha) }, aaa),
                P("Message d'objectif", Objective, 1, new[] { L(ObjectiveFill, HudAlpha) }, aaa),
                P("Message d'objectif : texte blanc", White, TextPrimaryAlpha, new[] { L(ObjectiveFill, HudAlpha) }, aaa),
                // --- fond clair (logo clair, touches, documents)
                P("Encre / neige", Ink, 1, Opaque(Snow), aaa, null, true),
                P("Encre douce / neige", InkSoft, 1, Opaque(Snow), aaa, null, true),
                P("Crête / neige", Ridge, 1, Opaque(Snow), aaa, null, true),
                P("Teal profond / neige", TealDeep, 1, Opaque(Snow), aa, null, true),
                P("Or sur clair / neige", GoldOnLight, 1, Opaque(Snow), aa, null, true),
                P("Rouge sur clair / neige", RedOnLight, 1, Opaque(Snow), aa, null, true),
                P("Encre / touche", Ink, 1, Opaque(KeyCap), aaa, null, true),
                P("Encre / brume", Ink, 1, Opaque(Mist), aaa, null, true),
                P("Encre / or", Ink, 1, Opaque(Gold), aaa, null, true),
                P("Encre / or profond", Ink, 1, Opaque(GoldDeep), aa, null, true),
                P("Encre / teal", Ink, 1, Opaque(Teal), aaa, null, true),
                P("Blanc / teal profond", White, 1, Opaque(TealDeep), aa, null, true),
            };
        }

        /// <summary>Dégradés doux autorisés (deux arrêts proches d'une même famille, du haut vers le bas).</summary>
        public static readonly SoftGradient[] Gradients =
        {
            new SoftGradient("Nuit (fond de menu)", Abyss, Night, White, WcagLevel.AAA),
            new SoftGradient("Crête (carte éclairée)", RidgeHigh, Ridge, White, WcagLevel.AA),
            new SoftGradient("Or (événement)", Gold, GoldDeep, Ink, WcagLevel.AA),
            new SoftGradient("Teal (bouton principal)", TealHigh, Teal, Ink, WcagLevel.AAA),
            new SoftGradient("Neige (fond clair)", Snow, KeyCap, Ink, WcagLevel.AAA),
        };

        /// <summary>Écart de luminance relative (WCAG) entre les deux arrêts d'un dégradé : « doux » si ≤ 0,25.</summary>
        public static double GradientSpread(SoftGradient g) => Math.Abs(ItemStatuses.Luminance(g.From) - ItemStatuses.Luminance(g.To));
        public const double MaxGradientSpread = 0.25;
    }

    /// <summary>Tokens de forme de la charte (px du canevas de référence 1600 × 896) : une valeur, une ligne.</summary>
    public static class BrandTokens
    {
        /// <summary>Grille de 8 : serré, courant, section.</summary>
        public const float SpaceTight = 8f, SpaceDefault = 16f, SpaceSection = 32f;
        /// <summary>Rayon unique des coins (boutons, cartes, panneaux, pastilles).</summary>
        public const float Radius = 12f;
        /// <summary>Barre d'accent d'une carte ou d'une alerte.</summary>
        public const float AccentBar = 4f;
        /// <summary>Contour du focus clavier / manette (px) et son opacité (blanc).</summary>
        public const float FocusWidth = 3f;
        public const float FocusAlpha = 0.95f;
        /// <summary>Contour d'un message du HUD (px).</summary>
        public const float OutlineWidth = 2f;
        /// <summary>Filet de séparation (px).</summary>
        public const float RuleWidth = 1f;
        /// <summary>Ombre du texte (underlay TMP) : décalage, dilatation, opacité (noir).</summary>
        public const float TextShadowOffset = 0.6f, TextShadowDilate = 0.4f, TextShadowAlpha = 0.75f;
        /// <summary>Ombre portée d'un panneau (bloc 3) : décalage vertical, flou, opacité (noir).</summary>
        public const float PanelShadowOffset = 8f, PanelShadowBlur = 16f, PanelShadowAlpha = 0.35f;
        /// <summary>Plaque sombre derrière un texte posé sur la scène (UiKit.Backed).</summary>
        public const float BackingAlpha = 0.62f, BackingPadX = 8f, BackingPadY = 4f;
        /// <summary>Cible minimale d'un clic ou d'une manette.</summary>
        public const float TargetMin = 40f;
        /// <summary>Chasse des chiffres tabulaires de Sora (glyphes « .tf », 676 / 1000 em) : balise TMP &lt;mspace&gt;.</summary>
        public const float TabularEm = 0.676f;
    }
}
