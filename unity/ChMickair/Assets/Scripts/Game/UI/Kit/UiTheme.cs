using ChMickair.Sim.Hud;
using UnityEngine;

// Thème unique de l'interface (refonte UI/UX, phase 1, agent UI-1 ; échelle d'espacement, lot V33) : palette, échelle
// typographique, espacements, rayons et rôles des boutons. Tout écran (menus, HUD, fenêtres) doit y puiser ses couleurs,
// ses tailles et ses espacements ; une valeur écrite en dur est une dette (voir docs/fr/ui-guide.md, « Espacement »).
//
// Repère : pixels de référence du canevas, 1600 × 896 (RefSize). Le format est 16:9 au pixel près comme 1600 × 900 ; la
// hauteur passe à 896 = 8 × 112 pour que le centre et le bas du canevas tombent sur la grille de 8 px (UiGrid).
// À 1920 × 1080 tout est à l'échelle 1,2 ; à 1280 × 720 à l'échelle 0,8. Les tailles passent par UiKit.Fs : le réglage
// « Taille du texte » (100, 125, 150 %) s'applique à tout le kit.
namespace ChMickair.Game.UI.Kit
{
    /// <summary>Cinq tailles de texte, du titre au légende. Pas d'autre taille dans un écran.</summary>
    public enum TextSize { Display, Title, Heading, Body, Caption }

    /// <summary>Rôle d'un bouton : détermine sa couleur au repos, au survol et au clic.</summary>
    public enum Role
    {
        /// <summary>Action courante (sauf mention contraire).</summary>
        Normal,
        /// <summary>Action à retenir (Reprendre, Commencer, Valider) : teal, texte encre (charte graphique).</summary>
        Primary,
        /// <summary>Action qui quitte ou détruit (Quitter, Supprimer) : brique, rouge au survol.</summary>
        Danger,
        /// <summary>Action discrète sans fond (liens, sous-actions, lignes de liste) : fond à peine visible.</summary>
        Ghost,
    }

    /// <summary>Ton d'un message, d'un badge ou d'une jauge. Aligné sur MessageStyles (info, alerte, objectif) et l'état.</summary>
    public enum Tone
    {
        /// <summary>Information neutre (texte doré : le ton de base du jeu).</summary>
        Info,
        /// <summary>Réussite, bon état (vert).</summary>
        Success,
        /// <summary>Alerte, danger, chute (orangé, comme MessageStyle.Alert).</summary>
        Alert,
        /// <summary>Objectif de mission, leçon ou épreuve (cyan, comme MessageStyle.Objective).</summary>
        Objective,
        /// <summary>Sans signification particulière (gris-bleu).</summary>
        Neutral,
    }

    public static class UiTheme
    {
        // ------------------------------------------------------------------ canevas, espacements et rayons (px de référence)

        /// <summary>Largeur du canevas de référence (px).</summary>
        public const float RefW = UiGrid.RefWidth;
        /// <summary>Hauteur du canevas de référence (px) : multiple de 8 (voir UiGrid).</summary>
        public const float RefH = UiGrid.RefHeight;
        /// <summary>Taille du canevas de référence, pour les canevas et les racines d'écran.</summary>
        public static Vector2 RefSize => new Vector2(RefW, RefH);

        /// <summary>Échelle d'espacement : tout écart entre éléments vaut l'une de ces trois valeurs, jamais une autre.</summary>
        public static class Space
        {
            /// <summary>8 : entre un libellé et son champ, entre éléments d'un même groupe.</summary>
            public const float Tight = UiGrid.Tight;
            /// <summary>16 : entre éléments et lignes de groupes voisins, marges internes courantes.</summary>
            public const float Default = UiGrid.Default;
            /// <summary>32 : entre sections.</summary>
            public const float Section = UiGrid.Section;
        }

        /// <summary>Padding interne d'un texte, selon sa taille : 8 pour le corps et la légende, 16 pour un titre de
        /// section, 32 pour un titre ou un affichage.</summary>
        public static float Pad(TextSize s) => UiGrid.PadForTextSize(Size(s));

        /// <summary>Rayon unique des coins (charte : 12 px) : boutons, badges, cartes et panneaux (sprite UiKit.Rounded).</summary>
        public const float Radius = BrandTokens.Radius;
        /// <summary>Rayon des boutons et des badges (= Radius).</summary>
        public const float RadiusControl = Radius;
        /// <summary>Rayon des panneaux (= Radius).</summary>
        public const float RadiusPanel = Radius;
        /// <summary>Hauteur minimale d'une cible de clic ou de manette (px de référence).</summary>
        public const float TargetMin = BrandTokens.TargetMin;
        /// <summary>Largeur de la barre d'accent d'un panneau ou d'une alerte.</summary>
        public const float AccentBar = BrandTokens.AccentBar;   // bordure fine (1 à 4 px) : exception justifiée à la grille, voir ui-guide
        /// <summary>Contour du focus clavier / manette (px).</summary>
        public const float FocusWidth = BrandTokens.FocusWidth;
        /// <summary>Contour d'un message du HUD (px).</summary>
        public const float OutlineWidth = BrandTokens.OutlineWidth;
        /// <summary>Ombre du texte (underlay TMP) : décalage, dilatation.</summary>
        public const float TextShadowOffset = BrandTokens.TextShadowOffset, TextShadowDilate = BrandTokens.TextShadowDilate;
        /// <summary>Ombre portée d'un panneau (pour le bloc 3) : décalage, flou.</summary>
        public const float PanelShadowOffset = BrandTokens.PanelShadowOffset, PanelShadowBlur = BrandTokens.PanelShadowBlur;
        /// <summary>Marges de la plaque sombre d'un texte posé sur la scène (UiKit.Backed).</summary>
        public const float BackingPadX = BrandTokens.BackingPadX, BackingPadY = BrandTokens.BackingPadY;

        // ------------------------------------------------------------------ palette de la charte (docs/fr/charte-graphique.md)
        //
        // Valeurs : ChMickair.Sim.Hud.BrandPalette (hex, testées hors Unity : BrandPaletteTests) — la MÊME source que le logo.
        //   60 % DOMINANTE (nuit)      : fond des panneaux et des pages, voiles d'écran -> Panel, PanelSolid, Scrim, HudFill
        //   30 % SECONDAIRE (crêtes)   : cartes, boutons courants, onglets             -> Card*, Surface*, TabOff*
        //   10 % ACCENT OR             : événements, focus, détails (titres, onglet choisi) -> Accent, Focus, TabOn
        //   ACTION (teal)              : le bouton principal, texte encre               -> Primary*
        //   DESTRUCTIF (brique, rouge) : quitter, supprimer, texte blanc                -> Danger*
        // Plus les couleurs d'état (succès, avertissement, danger, alerte, objectif), réservées aux états, jamais au décor.
        // Une couleur = une ligne de BrandPalette ; ici, seulement l'opacité d'usage.

        static Color C(Rgb c, double a = 1.0) => new Color(c.R, c.G, c.B, (float)a);

        /// <summary>60 % : couleur dominante (fond de panneau).</summary>
        public static Color Dominant => Panel;
        /// <summary>30 % : couleur secondaire (carte, bouton non actif).</summary>
        public static Color Secondary => CardIdle;
        /// <summary>État : succès (texte).</summary>
        public static readonly Color StateSuccess = C(BrandPalette.Success);
        /// <summary>État : avertissement (texte).</summary>
        public static readonly Color StateWarning = C(BrandPalette.Warning);
        /// <summary>État : danger (texte).</summary>
        public static readonly Color StateDanger = C(BrandPalette.Danger);

        /// <summary>Fond de panneau : sombre et translucide, la vallée reste lisible derrière.</summary>
        public static readonly Color Panel = C(BrandPalette.Night, BrandPalette.PanelAlpha);
        /// <summary>Fond opaque d'un volet de menu (menu principal, défis) : l'abysse.</summary>
        public static readonly Color PanelSolid = C(BrandPalette.Abyss);
        /// <summary>Voile plein écran derrière un menu ou un dialogue.</summary>
        public static readonly Color Scrim = C(BrandPalette.Scrim, BrandPalette.ScrimAlpha);
        /// <summary>Fond d'un texte du HUD (message, instrument) : 96 %, AAA jusqu'à une scène gris moyen, AA sur la neige.</summary>
        public static readonly Color HudFill = C(BrandPalette.Night, BrandPalette.HudAlpha);
        /// <summary>Filet autour d'un panneau.</summary>
        public static readonly Color PanelEdge = C(BrandPalette.White, BrandPalette.EdgeAlpha);
        /// <summary>Fond d'une sous-zone (encart, carte de réglage) posée sur un panneau.</summary>
        public static readonly Color Inset = new Color(0f, 0f, 0f, 0.30f);
        /// <summary>Séparateur fin.</summary>
        public static readonly Color Rule = C(BrandPalette.White, BrandPalette.RuleAlpha);
        /// <summary>Ombre de texte légère (UiKit.AddShadow) : rend le texte lisible sur le paysage.</summary>
        public static readonly Color TextShadow = new Color(0f, 0f, 0f, BrandTokens.TextShadowAlpha);
        /// <summary>Plaque sombre derrière un texte posé sur la scène (UiKit.Backed).</summary>
        public static readonly Color Backing = new Color(0f, 0f, 0f, BrandTokens.BackingAlpha);
        /// <summary>Piste d'une jauge ou d'une barre de progression.</summary>
        public static readonly Color Track = new Color(0f, 0f, 0f, 0.5f);

        /// <summary>Texte principal (sur fond sombre) : contraste élevé.</summary>
        public static readonly Color TextPrimary = C(BrandPalette.White, BrandPalette.TextPrimaryAlpha);
        /// <summary>Texte secondaire : libellés, sous-titres.</summary>
        public static readonly Color TextSecondary = C(BrandPalette.White, BrandPalette.TextSecondaryAlpha);
        /// <summary>Texte atténué : aides, pieds de page. Jamais plus bas que 0,66 (contraste minimal).</summary>
        public static readonly Color TextMuted = C(BrandPalette.White, BrandPalette.TextMutedAlpha);
        /// <summary>Texte désactivé (hors exigence WCAG, mais lisible) : ne porte jamais seul une information.</summary>
        public static readonly Color TextDisabled = C(BrandPalette.White, BrandPalette.TextDisabledAlpha);
        /// <summary>Texte sombre, sur fond clair (focus, boutons or et teal).</summary>
        public static readonly Color Ink = C(BrandPalette.Ink);

        /// <summary>Accent or (10 %) : événements, titres de section, onglet actif, focus. Jamais une action.</summary>
        public static readonly Color Accent = C(BrandPalette.Gold);
        /// <summary>Or profond : interrupteur allumé, aplat doré.</summary>
        public static readonly Color AccentDeep = C(BrandPalette.GoldDeep);
        /// <summary>Accent fort (focus clavier et manette : fond doré, texte sombre).</summary>
        public static readonly Color Focus = C(BrandPalette.Gold);
        /// <summary>Action (teal) : texte ou icône d'une action sur fond sombre.</summary>
        public static readonly Color Action = C(BrandPalette.Teal);

        // Couleurs d'état (ton) : mêmes valeurs que MessageStyles et PlayHud.
        public static readonly Color ToneInfo = C(BrandPalette.Gold);
        public static readonly Color ToneSuccess = C(BrandPalette.Success);
        public static readonly Color ToneAlert = C(BrandPalette.Alert);
        public static readonly Color ToneObjective = C(BrandPalette.Objective);
        public static readonly Color ToneNeutral = C(BrandPalette.Mist);

        /// <summary>Fond d'une alerte (message rouge-brun du HUD, 96 %).</summary>
        public static readonly Color AlertFill = C(BrandPalette.AlertFill, BrandPalette.HudAlpha);
        /// <summary>Fond d'un message d'objectif (bleu nuit du HUD, 96 %).</summary>
        public static readonly Color ObjectiveFill = C(BrandPalette.ObjectiveFill, BrandPalette.HudAlpha);

        // Boutons : fond ardoise lisible (ni noir ni vert saturé), une couleur par rôle et par état.
        public static readonly Color SurfaceIdle = C(BrandPalette.Slate, 0.98);
        public static readonly Color SurfaceHigh = C(BrandPalette.SlateHigh);
        public static readonly Color SurfacePress = C(BrandPalette.SlatePress);

        /// <summary>Carte de liste au repos (lot V33 ; V33-LISIBILITE : un peu plus claire que le panneau, pour qu'on voie la
        /// carte) : le texte atténué (légende) et chaque couleur d'état y gardent 4,5:1 (ItemStatusTests). Valeur À L'ÉCRAN :
        /// pour un bouton, passer par ForTint (voir ce piège ci-dessous).</summary>
        public static readonly Color CardIdle = C(BrandPalette.Ridge, BrandPalette.CardAlpha);
        public static readonly Color CardHigh = C(BrandPalette.RidgeHigh);
        public static readonly Color CardPress = C(BrandPalette.RidgeLow);

        /// <summary>Couleur à donner à un BOUTON pour qu'il s'affiche à la couleur `onScreen` (V33-LISIBILITE). UiKit.Tint met
        /// la même couleur sur l'image (Graphic.color) et sur la teinte de l'état (ColorBlock) : Unity les MULTIPLIE, en
        /// espace linéaire. Une carte CardIdle (0,16) sortait donc presque noire (mesuré : 0, 1, 1) et une carte choisie
        /// TabOn sortait brune (encre illisible, 2:1). On passe la racine carrée, en linéaire : le produit retombe sur la valeur
        /// voulue. Pour les autres boutons du jeu, le rendu actuel reste celui mesuré dans les captures.</summary>
        public static Color ForTint(Color onScreen)
        {
            float F(float c) => Mathf.LinearToGammaSpace(Mathf.Sqrt(Mathf.GammaToLinearSpace(c)));
            return new Color(F(onScreen.r), F(onScreen.g), F(onScreen.b), Mathf.Sqrt(onScreen.a));
        }

        /// <summary>Touche du clavier (infobulle) : clair, texte sombre, comme une touche réelle.</summary>
        public static readonly Color KeyCap = C(BrandPalette.KeyCap, 0.96);

        /// <summary>Bouton principal : l'action teal, texte encre (≥ 7:1). Valeurs À L'ÉCRAN (passer par ForTint pour un bouton).</summary>
        public static readonly Color PrimaryIdle = C(BrandPalette.Teal);
        public static readonly Color PrimaryHigh = C(BrandPalette.TealHigh);
        public static readonly Color PrimaryPress = C(BrandPalette.TealPress);

        /// <summary>Bouton destructif : brique au repos, rouge au survol, texte blanc (valeurs de teinte).</summary>
        public static readonly Color DangerIdle = C(BrandPalette.Brick, 0.97);
        public static readonly Color DangerHigh = C(BrandPalette.Red);
        public static readonly Color DangerPress = C(BrandPalette.RedDeep);

        /// <summary>Bouton désactivé (bloc 3) : fond opaque et libellé clair, posés tels quels par UiKit.DisabledStyle.</summary>
        public static readonly Color DisabledFill = C(BrandPalette.DisabledFill);
        public static readonly Color DisabledText = C(BrandPalette.Mist, BrandPalette.DisabledTextAlpha);
        public static readonly Color SwitchOff = C(BrandPalette.SwitchOff);
        public static readonly Color ScrollTrack = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color ScrollHandle = C(BrandPalette.Mist, 0.75);

        /// <summary>Couleur affichée de deux teintes multipliées en espace linéaire (image × teinte d'état d'un bouton).</summary>
        public static Color Shown(Color img, Color tint)
        {
            float M(float a, float b) => Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(a) * Mathf.GammaToLinearSpace(b));
            return new Color(M(img.r, tint.r), M(img.g, tint.g), M(img.b, tint.b), img.a * tint.a);
        }

        public static readonly Color GhostIdle = new Color(1f, 1f, 1f, 0.04f);
        public static readonly Color GhostHigh = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color GhostPress = new Color(0f, 0f, 0f, 0.30f);

        /// <summary>Onglet ou ligne choisi : accent doré sourd (fond) et soulignement doré.</summary>
        public static readonly Color TabOn = C(BrandPalette.GoldMuted);
        public static readonly Color TabOnHigh = C(BrandPalette.GoldMutedHigh);
        /// <summary>Onglet non choisi : fond ardoise discret mais visible (le texte reste lisible sur le panneau).</summary>
        public static readonly Color TabOff = C(BrandPalette.Tab, 0.95);
        public static readonly Color TabOffHigh = C(BrandPalette.TabHigh);
        public static readonly Color TabOffPress = C(BrandPalette.TabPress);

        // ------------------------------------------------------------------ états (lot V33-LISIBILITE)

        /// <summary>Couleur d'un état (à faire, en cours, réussi, échoué, verrouillé, nouveau, conseillé, équipé, possédé).
        /// Valeurs et contrastes : ChMickair.Sim.Hud.ItemStatuses (testés hors Unity). Jamais seule : toujours avec
        /// StatusIcon et StatusLabel (Widgets.StatusChip, Widgets.StatusCard).</summary>
        public static Color Status(ItemStatus s)
        {
            var c = ItemStatuses.Color(s);
            return new Color(c.R, c.G, c.B, 1f);
        }

        /// <summary>Icône d'un état : une par état (cercle vide, lecture, coche, flèche circulaire, cadenas, étoile, fanion,
        /// vêtement porté, sac).</summary>
        public static IconKind StatusIcon(ItemStatus s)
        {
            switch (s)
            {
                case ItemStatus.Todo: return IconKind.Todo;
                case ItemStatus.InProgress: return IconKind.Play;
                case ItemStatus.Done: return IconKind.Check;
                case ItemStatus.Failed: return IconKind.Retry;
                case ItemStatus.Locked: return IconKind.Padlock;
                case ItemStatus.New: return IconKind.Star;
                case ItemStatus.Recommended: return IconKind.Flag;
                case ItemStatus.Equipped: return IconKind.Clothing;
                default: return IconKind.Bag;
            }
        }

        /// <summary>Libellé court d'un état (« À faire », « En cours », « Réussi »…), dans la langue choisie.</summary>
        public static string StatusLabel(ItemStatus s) => Loc.Get(ItemStatuses.LabelKey(s));

        /// <summary>Fond de la pastille d'état (sombre : lisible sur une carte au repos comme sur une carte choisie dorée).</summary>
        public static readonly Color StatusChipFill = new Color(ItemStatuses.ChipRgb.R, ItemStatuses.ChipRgb.G, ItemStatuses.ChipRgb.B, (float)ItemStatuses.ChipAlpha);

        /// <summary>Couleur d'un ton (texte, filet, pastille).</summary>
        public static Color ToneColor(Tone t)
        {
            switch (t)
            {
                case Tone.Success: return ToneSuccess;
                case Tone.Alert: return ToneAlert;
                case Tone.Objective: return ToneObjective;
                case Tone.Neutral: return ToneNeutral;
                default: return ToneInfo;
            }
        }

        /// <summary>Fond d'un ton (alerte et objectif : teinte sombre ; les autres : panneau).</summary>
        public static Color ToneFill(Tone t)
        {
            switch (t)
            {
                case Tone.Alert: return AlertFill;
                case Tone.Objective: return ObjectiveFill;
                default: return Panel;
            }
        }

        /// <summary>Couleurs (repos, survol, clic) d'un rôle de bouton.</summary>
        public static void RoleColors(Role r, out Color idle, out Color high, out Color press)
        {
            switch (r)
            {
                case Role.Primary: idle = ForTint(PrimaryIdle); high = ForTint(PrimaryHigh); press = ForTint(PrimaryPress); return;
                case Role.Danger: idle = DangerIdle; high = DangerHigh; press = DangerPress; return;
                case Role.Ghost: idle = GhostIdle; high = GhostHigh; press = GhostPress; return;
                default: idle = SurfaceIdle; high = SurfaceHigh; press = SurfacePress; return;
            }
        }

        // ------------------------------------------------------------------ typographie

        /// <summary>Taille de référence (px) : Display 34, Titre 26, Titre de section 21, Texte 18, Légende 18.
        /// La légende a la taille du texte (18) : à 1280 × 720 elle fait 14,4 px réels, au moins 14 (V33).</summary>
        public static float Size(TextSize s)
        {
            switch (s)
            {
                case TextSize.Display: return 34f;
                case TextSize.Title: return 26f;
                case TextSize.Heading: return 21f;
                case TextSize.Caption: return 18f;
                default: return 18f;
            }
        }

        /// <summary>Facteur d'agrandissement des panneaux de menu (menu Échap, boutique) : MenuMetrics.Scale. Une taille de
        /// texte du kit (18) y vaut 22,5 px au repère 1600 × 896 ; le padding suit la taille du texte (Pad).</summary>
        public const float MenuScale = ChMickair.Sim.Hud.MenuMetrics.Scale;

        /// <summary>Taille réelle à l'écran : la référence multipliée par le réglage « Taille du texte ».</summary>
        public static float Fs(TextSize s) => UiKit.Fs(Size(s));

        /// <summary>Couleur de texte par rôle : principal, secondaire, atténué, accent.</summary>
        public static Color TextFor(TextSize s)
        {
            switch (s)
            {
                case TextSize.Display:
                case TextSize.Title:
                    return TextPrimary;
                case TextSize.Heading: return Accent;
                case TextSize.Caption: return TextMuted;
                default: return TextSecondary;
            }
        }
    }
}
