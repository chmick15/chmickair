using System;
using System.Collections.Generic;

// États des éléments de l'interface (lot V33-LISIBILITE) : un jeu UNIQUE pour tout le jeu (Défis, « Aller à… », boutique,
// sac, carte, réglages). Chaque état a une couleur, une icône ET un libellé : la couleur n'est jamais seule (daltonisme).
// Logique pure, aucun UnityEngine : testée hors Unity (sim-tests, ItemStatusTests). Le kit (UiTheme) lit d'ici ses couleurs.
//
// Couleurs : valeurs sRGB (0-1) écrites telles qu'affichées pour un élément opaque. Les contrastes sont calculés sur le fond
// RÉEL : carte du kit (CardIdle, 96 %) sur panneau (92 %) sur la scène, composés en espace LINÉAIRE comme le fait Unity
// (projet en couleurs linéaires), pour une scène noire et une scène blanche (bornes). Voir docs/fr/ui-guide.md, « États et couleurs ».
// Ordre de lecture d'une liste : à faire (conseillé, nouveau, à retenter, à faire) d'abord, puis en cours, puis verrouillé,
// puis fait (repliable). Le compteur d'une section dit « 3 / 7 faits ».
namespace ChMickair.Sim.Hud
{
    /// <summary>État d'un élément de liste (défi, leçon, lieu, article).</summary>
    public enum ItemStatus
    {
        /// <summary>À faire / disponible : ouvert, pas encore réussi.</summary>
        Todo,
        /// <summary>En cours : la tâche lancée, la quête acceptée.</summary>
        InProgress,
        /// <summary>Réussi / effectué.</summary>
        Done,
        /// <summary>Échoué : déjà tenté sans réussite (« à retenter »).</summary>
        Failed,
        /// <summary>Verrouillé : une condition manque (brevet, niveau, leçon, prix, secret à découvrir).</summary>
        Locked,
        /// <summary>Nouveau : vient de s'ouvrir, jamais vu.</summary>
        New,
        /// <summary>Conseillé : la prochaine étape proposée, ou l'article recommandé pour le vent.</summary>
        Recommended,
        /// <summary>Équipé / porté.</summary>
        Equipped,
        /// <summary>Possédé (dans le sac ou au refuge), non porté.</summary>
        Owned,
    }

    /// <summary>Couleur sRGB (0-1), sans dépendance à UnityEngine.</summary>
    public readonly struct Rgb
    {
        public readonly float R, G, B;
        public Rgb(float r, float g, float b) { R = r; G = g; B = b; }
        public override string ToString() => $"({R:0.00}, {G:0.00}, {B:0.00})";
    }

    /// <summary>Simulation de daltonisme (Machado et al. 2009, sévérité 1).</summary>
    public enum Cvd { None, Protan, Deutan, Tritan }

    /// <summary>Famille d'un état pour le regroupement d'une liste : à faire, en cours, verrouillé, fait.</summary>
    public enum StatusBucket { ToDo = 0, InProgress = 1, Locked = 2, Done = 3 }

    public static class ItemStatuses
    {
        /// <summary>Tous les états, dans l'ordre de l'énumération.</summary>
        public static readonly ItemStatus[] All =
        {
            ItemStatus.Todo, ItemStatus.InProgress, ItemStatus.Done, ItemStatus.Failed, ItemStatus.Locked,
            ItemStatus.New, ItemStatus.Recommended, ItemStatus.Equipped, ItemStatus.Owned,
        };

        // ------------------------------------------------------------------ couleur, icône, libellé

        /// <summary>Couleur d'un état (texte, icône, barre de carte). Choix : axe jaune / bleu (sûr en protanopie et
        /// deutéranopie) et luminances distinctes (sûr en tritanopie) ; pas de vert / rouge opposés.</summary>
        public static Rgb Color(ItemStatus s)
        {
            switch (s)
            {
                case ItemStatus.Todo: return new Rgb(1.00f, 0.82f, 0.34f);        // ambre
                case ItemStatus.InProgress: return new Rgb(0.42f, 0.74f, 1.00f);  // bleu ciel
                case ItemStatus.Done: return new Rgb(0.62f, 0.95f, 0.72f);        // menthe claire
                case ItemStatus.Failed: return new Rgb(1.00f, 0.64f, 0.46f);      // corail clair (lisible en protanopie)
                case ItemStatus.Locked: return new Rgb(0.66f, 0.68f, 0.71f);      // gris
                case ItemStatus.New: return new Rgb(1.00f, 0.60f, 0.88f);         // rose
                case ItemStatus.Recommended: return new Rgb(0.30f, 0.90f, 0.86f); // turquoise
                case ItemStatus.Equipped: return BrandPalette.Gold;                // or (l'accent du kit) : pastille PLEINE, texte encre
                default: return new Rgb(0.90f, 0.92f, 0.95f);                     // possédé : blanc cassé
            }
        }

        /// <summary>Nom de l'icône du kit (IconKind) d'un état : toutes différentes.</summary>
        public static string IconName(ItemStatus s)
        {
            switch (s)
            {
                case ItemStatus.Todo: return "Todo";            // cercle vide
                case ItemStatus.InProgress: return "Play";      // triangle « lecture »
                case ItemStatus.Done: return "Check";           // coche
                case ItemStatus.Failed: return "Retry";         // flèche circulaire « à retenter »
                case ItemStatus.Locked: return "Padlock";       // cadenas
                case ItemStatus.New: return "Star";             // étoile
                case ItemStatus.Recommended: return "Flag";     // fanion
                case ItemStatus.Equipped: return "Clothing";    // porté sur soi
                default: return "Bag";                          // dans le sac
            }
        }

        /// <summary>Clé strings.csv du libellé d'un état (V33L_ST_*).</summary>
        public static string LabelKey(ItemStatus s) => "V33L_ST_" + s.ToString().ToUpperInvariant();

        /// <summary>Vrai si la pastille de l'état est pleine (fond de la couleur, texte encre) : seul « équipé ».</summary>
        public static bool Filled(ItemStatus s) => s == ItemStatus.Equipped;

        // ------------------------------------------------------------------ règles d'état

        /// <summary>État d'un défi, d'une leçon ou d'une mission : en cours d'abord, puis réussi, verrouillé, échoué
        /// (essais sans réussite), conseillé (la prochaine étape), sinon à faire.</summary>
        public static ItemStatus Of(bool done, bool unlocked, bool active = false, int failedTries = 0, bool recommended = false)
        {
            if (active) return ItemStatus.InProgress;
            if (done) return ItemStatus.Done;
            if (!unlocked) return ItemStatus.Locked;
            if (failedTries > 0) return ItemStatus.Failed;
            return recommended ? ItemStatus.Recommended : ItemStatus.Todo;
        }

        /// <summary>État d'une quête de personnage d'après son drapeau : "" à faire (ou verrouillée si la condition manque),
        /// "active" / "carry" en cours, "done" faite.</summary>
        public static ItemStatus OfQuestFlag(string flag, bool unlocked = true)
        {
            if (flag == "done") return ItemStatus.Done;
            if (flag == "active" || flag == "carry") return ItemStatus.InProgress;
            return unlocked ? ItemStatus.Todo : ItemStatus.Locked;
        }

        /// <summary>État d'un article (boutique, sac) : porté, possédé, verrouillé (niveau ou prix), conseillé, nouveau, disponible.</summary>
        public static ItemStatus OfArticle(bool worn, bool owned, bool levelOk, bool affordable, bool recommended = false, bool isNew = false)
        {
            if (worn) return ItemStatus.Equipped;
            if (owned) return ItemStatus.Owned;
            if (!levelOk || !affordable) return ItemStatus.Locked;
            if (recommended) return ItemStatus.Recommended;
            return isNew ? ItemStatus.New : ItemStatus.Todo;
        }

        // ------------------------------------------------------------------ tri, regroupement, compteurs

        /// <summary>Famille de lecture : à faire (à faire, à retenter, conseillé, nouveau), en cours, verrouillé, fait
        /// (fait, et pour les articles : équipé, possédé).</summary>
        public static StatusBucket Bucket(ItemStatus s)
        {
            switch (s)
            {
                case ItemStatus.InProgress: return StatusBucket.InProgress;
                case ItemStatus.Locked: return StatusBucket.Locked;
                case ItemStatus.Done:
                case ItemStatus.Equipped:
                case ItemStatus.Owned: return StatusBucket.Done;
                default: return StatusBucket.ToDo;
            }
        }

        /// <summary>Rang de tri (plus petit d'abord) : conseillé, nouveau, à retenter, à faire, en cours, verrouillé, fait.</summary>
        public static int Rank(ItemStatus s)
        {
            switch (s)
            {
                case ItemStatus.Recommended: return 0;
                case ItemStatus.New: return 1;
                case ItemStatus.Failed: return 2;
                case ItemStatus.Todo: return 3;
                case ItemStatus.InProgress: return 4;
                case ItemStatus.Locked: return 5;
                case ItemStatus.Equipped: return 6;
                case ItemStatus.Owned: return 7;
                default: return 8;   // fait
            }
        }

        /// <summary>Indices de `statuses` dans l'ordre de lecture : par famille (à faire, en cours, verrouillé, fait), l'ordre
        /// d'origine gardé dans chaque famille (le parcours de l'école reste dans l'ordre pédagogique). Tri stable.</summary>
        public static List<int> ReadingOrder(IList<ItemStatus> statuses)
        {
            var idx = new List<int>();
            for (int i = 0; i < statuses.Count; i++) idx.Add(i);
            idx.Sort((a, b) =>
            {
                int c = ((int)Bucket(statuses[a])).CompareTo((int)Bucket(statuses[b]));
                return c != 0 ? c : a.CompareTo(b);
            });
            return idx;
        }

        /// <summary>Nombre d'éléments faits (famille « fait ») et total.</summary>
        public static (int Done, int Total) Count(IEnumerable<ItemStatus> statuses)
        {
            int d = 0, n = 0;
            foreach (var s in statuses)
            {
                n++;
                if (Bucket(s) == StatusBucket.Done) d++;
            }
            return (d, n);
        }

        /// <summary>Nombre d'éléments d'une famille.</summary>
        public static int CountIn(IEnumerable<ItemStatus> statuses, StatusBucket bucket)
        {
            int n = 0;
            foreach (var s in statuses) if (Bucket(s) == bucket) n++;
            return n;
        }

        // ------------------------------------------------------------------ couleurs : composition, contraste, daltonisme

        /// <summary>sRGB → linéaire (une composante).</summary>
        public static double ToLinear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

        /// <summary>Linéaire → sRGB (une composante, bornée à 0-1).</summary>
        public static double ToSrgb(double c)
        {
            c = Math.Max(0.0, Math.Min(1.0, c));
            return c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1.0 / 2.4) - 0.055;
        }

        /// <summary>Luminance relative (WCAG 2) d'une couleur sRGB.</summary>
        public static double Luminance(Rgb c) => 0.2126 * ToLinear(c.R) + 0.7152 * ToLinear(c.G) + 0.0722 * ToLinear(c.B);

        /// <summary>Rapport de contraste WCAG entre deux couleurs (1 à 21).</summary>
        public static double Contrast(Rgb a, Rgb b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        /// <summary>Calque `top` d'opacité `alpha` posé sur `under`, composé en espace LINÉAIRE (comme Unity en couleurs linéaires).</summary>
        public static Rgb Over(Rgb top, double alpha, Rgb under)
        {
            float Mix(float t, float u) => (float)ToSrgb(alpha * ToLinear(t) + (1 - alpha) * ToLinear(u));
            return new Rgb(Mix(top.R, under.R), Mix(top.G, under.G), Mix(top.B, under.B));
        }

        /// <summary>Fond de panneau du kit (UiTheme.Panel) et d'une carte de liste (UiTheme.CardIdle), avec leur opacité.</summary>
        public static readonly Rgb PanelRgb = BrandPalette.Night;   // charte : BrandPalette (source unique)
        public const double PanelAlpha = BrandPalette.PanelAlpha;
        public static readonly Rgb CardRgb = BrandPalette.Ridge;
        public const double CardAlpha = BrandPalette.CardAlpha;
        /// <summary>Fond de la pastille d'état (sombre, lisible sur une carte choisie dorée).</summary>
        public static readonly Rgb ChipRgb = new Rgb(0.04f, 0.05f, 0.06f);
        public const double ChipAlpha = 0.90;
        /// <summary>Encre du kit (texte sur fond doré).</summary>
        public static readonly Rgb Ink = BrandPalette.Ink;

        /// <summary>Fond réel d'une carte de liste : carte sur panneau sur la scène `scene`.</summary>
        public static Rgb CardOver(Rgb scene) => Over(CardRgb, CardAlpha, Over(PanelRgb, PanelAlpha, scene));

        /// <summary>Contraste le plus faible du texte d'un état sur une carte, scène noire ou blanche (bornes), avec ou sans
        /// simulation de daltonisme. Pour « équipé » (pastille pleine), c'est l'encre sur la couleur.</summary>
        public static double WorstContrastOnCard(ItemStatus s, Cvd cvd = Cvd.None)
        {
            double worst = double.MaxValue;
            foreach (var scene in new[] { new Rgb(0f, 0f, 0f), new Rgb(1f, 1f, 1f) })
            {
                Rgb fg = Filled(s) ? Ink : Color(s);
                Rgb bg = Filled(s) ? Color(s) : CardOver(scene);
                worst = Math.Min(worst, Contrast(Simulate(fg, cvd), Simulate(bg, cvd)));
            }
            return worst;
        }

        static readonly double[][,] Machado =
        {
            null,
            new double[,] { { 0.152286, 1.052583, -0.204868 }, { 0.114503, 0.786281, 0.099216 }, { -0.003882, -0.048116, 1.051998 } },
            new double[,] { { 0.367322, 0.860646, -0.227968 }, { 0.280085, 0.672501, 0.047413 }, { -0.011820, 0.042940, 0.968881 } },
            new double[,] { { 1.255528, -0.076749, -0.178779 }, { -0.078411, 0.930809, 0.147602 }, { 0.004733, 0.691367, 0.303900 } },
        };

        /// <summary>Couleur vue par un daltonien (Machado 2009, sévérité 1, appliquée en linéaire). Même matrice que
        /// tools/cvd_simulate.py (post-traitement des captures).</summary>
        public static Rgb Simulate(Rgb c, Cvd cvd)
        {
            if (cvd == Cvd.None) return c;
            var m = Machado[(int)cvd];
            double r = ToLinear(c.R), g = ToLinear(c.G), b = ToLinear(c.B);
            return new Rgb((float)ToSrgb(m[0, 0] * r + m[0, 1] * g + m[0, 2] * b),
                           (float)ToSrgb(m[1, 0] * r + m[1, 1] * g + m[1, 2] * b),
                           (float)ToSrgb(m[2, 0] * r + m[2, 1] * g + m[2, 2] * b));
        }

        /// <summary>Écart de couleur CIE76 (ΔE*ab) entre deux couleurs sRGB.</summary>
        public static double DeltaE(Rgb a, Rgb b)
        {
            var la = Lab(a);
            var lb = Lab(b);
            double dl = la.L - lb.L, da = la.A - lb.A, db = la.B - lb.B;
            return Math.Sqrt(dl * dl + da * da + db * db);
        }

        static (double L, double A, double B) Lab(Rgb c)
        {
            double r = ToLinear(c.R), g = ToLinear(c.G), b = ToLinear(c.B);
            double x = (0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047;
            double y = 0.2126 * r + 0.7152 * g + 0.0722 * b;
            double z = (0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883;
            double F(double t) => t > 0.008856 ? Math.Pow(t, 1.0 / 3.0) : 7.787 * t + 16.0 / 116.0;
            return (116 * F(y) - 16, 500 * (F(x) - F(y)), 200 * (F(y) - F(z)));
        }
    }
}
