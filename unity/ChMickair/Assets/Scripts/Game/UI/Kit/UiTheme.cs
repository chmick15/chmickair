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
        /// <summary>Action à retenir (Reprendre, Commencer, Valider) : vert de montagne.</summary>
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

        /// <summary>Rayon des boutons et des badges (sprite arrondi de UiKit).</summary>
        public const float RadiusControl = 8f;
        /// <summary>Rayon des panneaux.</summary>
        public const float RadiusPanel = 16f;
        /// <summary>Hauteur minimale d'une cible de clic ou de manette (px de référence).</summary>
        public const float TargetMin = 40f;
        /// <summary>Largeur de la barre d'accent d'un panneau ou d'une alerte.</summary>
        public const float AccentBar = 4f;   // bordure fine (1 à 4 px) : exception justifiée à la grille, voir ui-guide

        // ------------------------------------------------------------------ palette 60 / 30 / 10 (retour client du 14/12/2026)
        //
        // Règle des couleurs des menus (valeurs : ChMickair.Sim.Hud.MenuPalette, testées hors Unity) :
        //   60 % DOMINANTE neutre  : fond des panneaux et des pages          -> Panel (= Dominant)
        //   30 % SECONDAIRE        : cartes, boutons non actifs, onglets     -> CardIdle / SurfaceIdle / TabOff (= Secondary)
        //   10 % ACCENT, UNE seule : sélection, bouton principal, prix, focus -> Accent (or), TabOn (or sourd), Primary (or)
        // Plus trois couleurs d'état, réservées aux états (jamais au décor) : succès, avertissement, danger.
        // Plus de vert de montagne ni de cyan dans les menus : le bouton principal est or, la sélection est or.

        /// <summary>60 % : couleur dominante (fond de panneau).</summary>
        public static Color Dominant => Panel;
        /// <summary>30 % : couleur secondaire (carte, bouton non actif).</summary>
        public static Color Secondary => CardIdle;
        /// <summary>État : succès (texte).</summary>
        public static readonly Color StateSuccess = new Color(0.60f, 1.00f, 0.70f, 1f);
        /// <summary>État : avertissement (texte).</summary>
        public static readonly Color StateWarning = new Color(1.00f, 0.75f, 0.45f, 1f);
        /// <summary>État : danger (texte).</summary>
        public static readonly Color StateDanger = new Color(1.00f, 0.55f, 0.50f, 1f);

        /// <summary>Fond de panneau : sombre et translucide, la vallée reste lisible derrière.</summary>
        public static readonly Color Panel = new Color(0.02f, 0.03f, 0.045f, 0.92f);
        /// <summary>Filet autour d'un panneau.</summary>
        public static readonly Color PanelEdge = new Color(1f, 1f, 1f, 0.14f);
        /// <summary>Fond d'une sous-zone (encart, carte de réglage) posée sur un panneau.</summary>
        public static readonly Color Inset = new Color(0f, 0f, 0f, 0.30f);
        /// <summary>Séparateur fin.</summary>
        public static readonly Color Rule = new Color(1f, 1f, 1f, 0.12f);
        /// <summary>Ombre de texte légère (UiKit.AddShadow) : rend le texte lisible sur le paysage.</summary>
        public static readonly Color TextShadow = new Color(0f, 0f, 0f, 0.75f);

        /// <summary>Texte principal (sur fond sombre) : contraste élevé.</summary>
        public static readonly Color TextPrimary = new Color(1f, 1f, 1f, 0.95f);
        /// <summary>Texte secondaire : libellés, sous-titres.</summary>
        public static readonly Color TextSecondary = new Color(1f, 1f, 1f, 0.80f);
        /// <summary>Texte atténué : aides, pieds de page. Jamais plus bas que 0,66 (contraste minimal).</summary>
        public static readonly Color TextMuted = new Color(1f, 1f, 1f, 0.68f);
        /// <summary>Texte sombre, sur fond clair (focus, boutons dorés).</summary>
        public static readonly Color Ink = new Color(0.07f, 0.08f, 0.07f, 1f);

        /// <summary>Couleur d'accent unique : titres de section, onglet actif, focus. Doré, comme le reste du jeu.</summary>
        public static readonly Color Accent = new Color(1f, 0.86f, 0.45f, 1f);
        /// <summary>Accent fort (focus clavier et manette : fond doré, texte sombre).</summary>
        public static readonly Color Focus = new Color(1f, 0.86f, 0.45f, 1f);

        // Couleurs d'état (ton) : mêmes valeurs que MessageStyles et PlayHud.
        public static readonly Color ToneInfo = new Color(1f, 0.86f, 0.45f, 1f);
        public static readonly Color ToneSuccess = new Color(0.60f, 1f, 0.70f, 1f);
        public static readonly Color ToneAlert = new Color(1f, 0.55f, 0.38f, 1f);
        public static readonly Color ToneObjective = new Color(0.55f, 0.90f, 1f, 1f);
        public static readonly Color ToneNeutral = new Color(0.78f, 0.84f, 0.88f, 1f);

        /// <summary>Fond d'une alerte (message rouge-brun, comme PlayHud.AlertFill).</summary>
        public static readonly Color AlertFill = new Color(0.26f, 0.08f, 0.05f, 0.86f);
        /// <summary>Fond d'un message d'objectif (bleu nuit, comme PlayHud.ObjectiveFill).</summary>
        public static readonly Color ObjectiveFill = new Color(0.05f, 0.17f, 0.22f, 0.86f);

        // Boutons : fond ardoise lisible (ni noir ni vert saturé), une couleur par rôle et par état.
        public static readonly Color SurfaceIdle = new Color(0.55f, 0.63f, 0.67f, 0.98f);
        public static readonly Color SurfaceHigh = new Color(0.68f, 0.75f, 0.78f, 1f);
        public static readonly Color SurfacePress = new Color(0.30f, 0.36f, 0.39f, 1f);

        /// <summary>Carte de liste au repos (lot V33 ; V33-LISIBILITE : un peu plus claire que le panneau, pour qu'on voie la
        /// carte) : le texte atténué (légende) et chaque couleur d'état y gardent 4,5:1 (ItemStatusTests). Valeur À L'ÉCRAN :
        /// pour un bouton, passer par ForTint (voir ce piège ci-dessous).</summary>
        public static readonly Color CardIdle = new Color(0.20f, 0.25f, 0.29f, 0.96f);
        public static readonly Color CardHigh = new Color(0.28f, 0.34f, 0.38f, 1f);
        public static readonly Color CardPress = new Color(0.12f, 0.15f, 0.17f, 1f);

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
        public static readonly Color KeyCap = new Color(0.86f, 0.88f, 0.89f, 0.96f);

        /// <summary>Bouton principal : l'accent or (10 %), texte encre. Valeurs À L'ÉCRAN (passer par ForTint pour un bouton).</summary>
        public static readonly Color PrimaryIdle = new Color(0.90f, 0.72f, 0.26f, 1f);
        public static readonly Color PrimaryHigh = new Color(1.00f, 0.86f, 0.45f, 1f);
        public static readonly Color PrimaryPress = new Color(0.66f, 0.50f, 0.14f, 1f);

        public static readonly Color DangerIdle = new Color(0.62f, 0.30f, 0.28f, 0.97f);
        public static readonly Color DangerHigh = new Color(0.78f, 0.20f, 0.18f, 1f);
        public static readonly Color DangerPress = new Color(0.45f, 0.10f, 0.10f, 1f);

        public static readonly Color GhostIdle = new Color(1f, 1f, 1f, 0.04f);
        public static readonly Color GhostHigh = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color GhostPress = new Color(0f, 0f, 0f, 0.30f);

        /// <summary>Onglet ou ligne choisi : accent doré sourd (fond) et soulignement doré.</summary>
        public static readonly Color TabOn = new Color(0.62f, 0.48f, 0.14f, 1f);
        public static readonly Color TabOnHigh = new Color(0.72f, 0.58f, 0.22f, 1f);
        /// <summary>Onglet non choisi : fond ardoise discret mais visible (le texte reste lisible sur le panneau).</summary>
        public static readonly Color TabOff = new Color(0.42f, 0.50f, 0.54f, 0.95f);
        public static readonly Color TabOffHigh = new Color(0.52f, 0.60f, 0.64f, 1f);
        public static readonly Color TabOffPress = new Color(0.28f, 0.33f, 0.36f, 1f);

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
