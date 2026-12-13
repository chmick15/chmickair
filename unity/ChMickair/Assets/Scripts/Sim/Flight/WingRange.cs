using System;
using System.Collections.Generic;
using System.Numerics;

// Gamme de voiles (boutique) : 4 marques fictives (Niko, Piej, Nanard, Ch'Mick), 3 tailles (S, M, L). 12 modèles en
// v25 (dont 10 d'origine) ; 4 de plus en v28 locale (Prado, Randa, Zéphyr, Cometa) ; 8 de plus venus de la branche
// soufflerie (GitHub « v27 » : Zenith, Duo, Alizé, Borée, Sprint, Épure, Volta, Javelot) : 24 modèles (concordance).
// Coloris : 3 propres à chaque modèle, chacun avec son motif, plus 6 communs à tous (le premier, « origine », est le
// dessin d'origine ; les 6 communs sont les 6 coloris de l'ancienne Bios, pour que la migration garde la couleur).
// Un exemplaire = un modèle × une taille × un coloris : c'est l'article acheté (ShopCatalog).
// La physique de chaque taille vient de la fiche du modèle (WingSpec), mise à l'échelle (WingSpec.Resized).
// Clés stables (sauvegarde) : modèles niko_bio, niko_ecole, niko_tranquila, piej_cross, piej_ruta, piej_vieja,
// nanard_mini, nanard_soar, chmick_acro, chmick_pivot, niko_prado, piej_randa, nanard_zephyr, chmick_cometa,
// niko_zenith, niko_duo, piej_alize, piej_boree, nanard_sprint, chmick_epure, nanard_volta, chmick_javelot ;
// coloris communs origine, vert_sapin, jaune_soleil, bleu_glacier, violet_alpin, gris_anthracite.
namespace ChMickair.Sim
{
    /// <summary>Motif du dessin de la voile (rendu : WingMeshBuilder.DesignTexture, valeur = ordre de l'énumération).</summary>
    public enum WingPattern { Classic = 0, Chevron = 1, Bands = 2, Checker = 3, Fade = 4, Diagonal = 5, Rainbow = 6,
        /// <summary>v30 : petit rat-taupe dessiné sur l'extrados (voile Rufus, personnage spécial, hors gamme).</summary>
        Mole = 7 }

    /// <summary>Un coloris de voile : couleur principale, couleur du motif, motif et son nombre de répétitions.</summary>
    public sealed class WingColour
    {
        /// <summary>Clé stable, unique dans le modèle (ou dans les communs).</summary>
        public string Key = "";
        /// <summary>Couleur principale, RVB 0..1.</summary>
        public Vector3 Main;
        /// <summary>Couleur du motif, RVB 0..1 (sans effet pour le dessin classique).</summary>
        public Vector3 Accent;
        public WingPattern Pattern;
        /// <summary>Répétitions du motif sur la voile (2 à 9).</summary>
        public int Rep;
        /// <summary>Coloris commun à tous les modèles.</summary>
        public bool Common;
        /// <summary>Coloris de code secret (v26) : jamais vendu ; débloqué pour toutes les voiles possédées par un code
        /// (SecretCodes). Visible en boutique, avec la mention « code secret ».</summary>
        public bool Secret;
    }

    /// <summary>Un modèle de la gamme : marque, classe (via la fiche), niveau, facilité, prix et plage de vent des
    /// tailles (la plage est celle de la taille M), coloris propres et communs, fiche de chaque taille.</summary>
    public sealed class WingModel
    {
        /// <summary>Clé stable du modèle (sauvegarde, clés de texte).</summary>
        public string Key = "";
        /// <summary>Marque (gamme) : Niko, Piej, Nanard, Ch'Mick.</summary>
        public string Gamme = "";
        /// <summary>Niveau de conseil du vendeur (0 débutant … 3 expert) : voir ShopCatalog.Level.</summary>
        public int Tier;
        /// <summary>Facilité affichée (1 très exigeante … 5 très facile).</summary>
        public int Ease;
        /// <summary>Prix suggéré d'un exemplaire (pièces), tous coloris et tailles. Le départ (Niko Bio S origine) est gratuit.</summary>
        public int Price;
        /// <summary>Plage de vent (km/h, vent moyen) de la voile.</summary>
        public float WindMinKmh, WindMaxKmh;
        /// <summary>Dessin propre du coloris « origine » de ce modèle (sauf la Niko Bio, dessin d'origine) : motif, répétitions
        /// et couleur du motif, posés sur le rouge central (WingRange.OriginLooks).</summary>
        public WingPattern OriginPattern = WingPattern.Classic;
        public int OriginRep = 1;
        public Vector3 OriginAccent = new Vector3(1f, 1f, 1f);
        /// <summary>Coloris propres au modèle (3).</summary>
        public WingColour[] Unique = Array.Empty<WingColour>();
        /// <summary>Coloris proposés : les propres, puis les communs.</summary>
        public WingColour[] Colours = Array.Empty<WingColour>();
        /// <summary>Fiche d'une taille (« S », « M », « L ») : une instance neuve à chaque appel.</summary>
        public Func<string, WingSpec> Build = s => WingSpec.BiosS();

        public string NameKey => "SHOP_WING_" + Key.ToUpperInvariant();
        public string DescKey => NameKey + "_DESC";

        public WingSpec Spec(string size) => Build(size);
    }

    public static class WingRange
    {
        /// <summary>Tailles proposées pour chaque modèle, de la plus petite à la plus grande.</summary>
        public static readonly string[] Sizes = { "S", "M", "L" };

        /// <summary>Coloris communs à tous les modèles ; le premier est le dessin d'origine.</summary>
        public static readonly WingColour[] Common =
        {
            Col("origine", 0.90f, 0.14f, 0.10f, 0f, 0f, 0f, WingPattern.Classic, 1, true),         // rouge central (dessin d'origine)
            Col("vert_sapin", 0.12f, 0.42f, 0.22f, 0f, 0f, 0f, WingPattern.Classic, 1, true),
            Col("jaune_soleil", 0.98f, 0.82f, 0.12f, 0f, 0f, 0f, WingPattern.Classic, 1, true),
            Col("bleu_glacier", 0.20f, 0.55f, 0.88f, 0f, 0f, 0f, WingPattern.Classic, 1, true),
            Col("violet_alpin", 0.46f, 0.22f, 0.66f, 0f, 0f, 0f, WingPattern.Classic, 1, true),
            Col("gris_anthracite", 0.30f, 0.32f, 0.35f, 0f, 0f, 0f, WingPattern.Classic, 1, true),
        };

        /// <summary>Coloris de code secret (v26), ajouté à la fin de chaque modèle : jamais vendu, débloqué pour toutes les
        /// voiles possédées par le code « arcoiris » (SecretCodes). Bandes multicolores (WingPattern.Rainbow).</summary>
        public static readonly WingColour[] SecretColours =
        {
            SecretCol(Col("arc_en_ciel", 0.92f, 0.20f, 0.20f, 0.98f, 0.85f, 0.10f, WingPattern.Rainbow, 6)),
        };

        /// <summary>Clé du coloris arc-en-ciel (code secret « arcoiris », SecretCodes).</summary>
        public const string RainbowKey = "arc_en_ciel";

        static WingColour SecretCol(WingColour c)
        {
            c.Secret = true;
            return c;
        }

        /// <summary>Le modèle au dessin d'origine : coloris de départ (sans motif).</summary>
        public const string DefaultModel = "niko_bio";

        /// <summary>Dessin du coloris « origine » de chaque modèle (sauf la Niko Bio) : motif, répétitions, couleur du motif.
        /// Chaque modèle a le sien, pour que le rouge d'origine ne soit pas identique partout (v18).</summary>
        static readonly Dictionary<string, (WingPattern Pattern, int Rep, Vector3 Accent)> OriginLooks =
            new Dictionary<string, (WingPattern, int, Vector3)>
            {
                ["niko_ecole"] = (WingPattern.Bands, 2, new Vector3(0.98f, 0.98f, 0.96f)),
                ["niko_tranquila"] = (WingPattern.Diagonal, 4, new Vector3(0.98f, 0.92f, 0.80f)),
                ["piej_cross"] = (WingPattern.Chevron, 6, new Vector3(0.08f, 0.08f, 0.10f)),
                ["piej_ruta"] = (WingPattern.Checker, 5, new Vector3(0.98f, 0.98f, 0.96f)),
                ["piej_vieja"] = (WingPattern.Fade, 1, new Vector3(0.10f, 0.10f, 0.12f)),
                ["nanard_mini"] = (WingPattern.Bands, 3, new Vector3(0.98f, 0.85f, 0.20f)),
                ["nanard_soar"] = (WingPattern.Diagonal, 3, new Vector3(0.08f, 0.08f, 0.10f)),
                ["chmick_acro"] = (WingPattern.Chevron, 2, new Vector3(0.98f, 0.85f, 0.20f)),
                ["chmick_pivot"] = (WingPattern.Checker, 6, new Vector3(0.98f, 0.98f, 0.96f)),
                ["nanard_brisa"] = (WingPattern.Checker, 2, new Vector3(0.98f, 0.85f, 0.20f)),
                ["chmick_vortex"] = (WingPattern.Diagonal, 1, new Vector3(0.98f, 0.98f, 0.96f)),
                ["niko_prado"] = (WingPattern.Chevron, 3, new Vector3(0.96f, 0.94f, 0.85f)),
                ["piej_randa"] = (WingPattern.Checker, 4, new Vector3(0.98f, 0.98f, 0.96f)),
                ["nanard_zephyr"] = (WingPattern.Bands, 4, new Vector3(0.98f, 0.85f, 0.20f)),
                ["chmick_cometa"] = (WingPattern.Diagonal, 5, new Vector3(0.98f, 0.98f, 0.96f)),
                ["niko_zenith"] = (WingPattern.Chevron, 3, new Vector3(0.98f, 0.98f, 0.96f)),
                ["niko_duo"] = (WingPattern.Bands, 4, new Vector3(0.98f, 0.92f, 0.80f)),
                ["piej_alize"] = (WingPattern.Diagonal, 2, new Vector3(0.10f, 0.10f, 0.12f)),
                ["piej_boree"] = (WingPattern.Fade, 2, new Vector3(0.98f, 0.98f, 0.96f)),
                ["nanard_sprint"] = (WingPattern.Chevron, 4, new Vector3(0.10f, 0.10f, 0.40f)),
                ["chmick_epure"] = (WingPattern.Bands, 5, new Vector3(0.10f, 0.10f, 0.40f)),
                ["nanard_volta"] = (WingPattern.Checker, 3, new Vector3(0.98f, 0.85f, 0.20f)),
                ["chmick_javelot"] = (WingPattern.Fade, 3, new Vector3(0.98f, 0.98f, 0.96f)),
            };

        /// <summary>Les vingt-quatre modèles, par marque (concordance v33 : seize locaux + huit de la soufflerie). Une taille M de référence (fiche) ; S et L à −8 % et +8 % de surface.</summary>
        public static readonly IReadOnlyList<WingModel> Models = WithOriginLooks(new List<WingModel>
        {
            Model("niko_bio", "Niko", 0, 4, 20, 6f, 30f, Bios,
                Col("braise", 0.92f, 0.36f, 0.10f, 0.10f, 0.09f, 0.10f, WingPattern.Chevron, 5),
                Col("lagon", 0.10f, 0.60f, 0.66f, 0.96f, 0.96f, 0.92f, WingPattern.Bands, 4),
                Col("ardoise", 0.24f, 0.27f, 0.34f, 0.98f, 0.82f, 0.18f, WingPattern.Checker, 6)),
            Model("niko_ecole", "Niko", 1, 5, 30, 3f, 24f, Scaled(WingSpec.Ecole),
                Col("cerise", 0.78f, 0.10f, 0.30f, 0.98f, 0.92f, 0.80f, WingPattern.Fade, 1),
                Col("menthe", 0.45f, 0.85f, 0.66f, 0.10f, 0.30f, 0.45f, WingPattern.Diagonal, 3),
                Col("sable", 0.90f, 0.80f, 0.55f, 0.30f, 0.45f, 0.75f, WingPattern.Chevron, 3)),
            Model("niko_tranquila", "Niko", 1, 5, 25, 3f, 26f, Scaled(WingSpec.Tranquila),
                Col("ciel", 0.55f, 0.78f, 0.95f, 0.98f, 0.98f, 0.98f, WingPattern.Bands, 6),
                Col("prune", 0.42f, 0.16f, 0.42f, 0.92f, 0.72f, 0.30f, WingPattern.Diagonal, 5),
                Col("olivier", 0.40f, 0.45f, 0.18f, 0.94f, 0.90f, 0.70f, WingPattern.Checker, 4)),
            Model("niko_prado", "Niko", 1, 4, 26, 5f, 30f, Scaled(WingSpec.Prado),
                Col("sauge", 0.52f, 0.64f, 0.46f, 0.96f, 0.94f, 0.85f, WingPattern.Bands, 4),
                Col("perle", 0.92f, 0.90f, 0.85f, 0.30f, 0.42f, 0.55f, WingPattern.Diagonal, 3),
                Col("moka", 0.45f, 0.30f, 0.20f, 0.96f, 0.85f, 0.60f, WingPattern.Chevron, 3)),
            Model("piej_cross", "Piej", 2, 2, 65, 8f, 36f, Scaled(WingSpec.Cross),
                Col("neon", 0.55f, 0.98f, 0.20f, 0.10f, 0.12f, 0.20f, WingPattern.Chevron, 7),
                Col("nuit", 0.06f, 0.08f, 0.20f, 0.45f, 0.70f, 1.00f, WingPattern.Fade, 1),
                Col("corail", 1.00f, 0.50f, 0.45f, 0.20f, 0.12f, 0.14f, WingPattern.Bands, 8)),
            Model("piej_ruta", "Piej", 2, 3, 50, 7f, 34f, Scaled(WingSpec.Ruta),
                Col("acier", 0.62f, 0.66f, 0.70f, 0.12f, 0.14f, 0.18f, WingPattern.Diagonal, 6),
                Col("cuivre", 0.72f, 0.42f, 0.22f, 0.98f, 0.90f, 0.75f, WingPattern.Checker, 8),
                Col("ambre", 0.95f, 0.62f, 0.18f, 0.25f, 0.12f, 0.05f, WingPattern.Chevron, 9)),
            Model("piej_vieja", "Piej", 2, 1, 90, 10f, 40f, Scaled(WingSpec.Vieja),
                Col("vintage", 0.80f, 0.74f, 0.60f, 0.40f, 0.10f, 0.12f, WingPattern.Bands, 3),
                Col("bordeaux", 0.42f, 0.08f, 0.14f, 0.92f, 0.88f, 0.80f, WingPattern.Checker, 3),
                Col("emeraude", 0.05f, 0.45f, 0.32f, 0.85f, 0.95f, 0.80f, WingPattern.Diagonal, 2)),
            Model("piej_randa", "Piej", 1, 3, 44, 7f, 34f, Scaled(WingSpec.Randa),
                Col("azur", 0.10f, 0.45f, 0.85f, 0.98f, 0.98f, 0.96f, WingPattern.Checker, 5),
                Col("charbon", 0.18f, 0.18f, 0.20f, 0.98f, 0.55f, 0.12f, WingPattern.Diagonal, 4),
                Col("citron", 0.98f, 0.92f, 0.25f, 0.20f, 0.20f, 0.25f, WingPattern.Bands, 6)),
            Model("nanard_mini", "Nanard", 3, 1, 110, 14f, 46f, Scaled(WingSpec.Mini),
                Col("pistache", 0.62f, 0.82f, 0.36f, 0.98f, 0.98f, 0.90f, WingPattern.Bands, 2),
                Col("fuchsia", 0.92f, 0.18f, 0.62f, 0.12f, 0.06f, 0.20f, WingPattern.Chevron, 4),
                Col("volcan", 0.20f, 0.12f, 0.10f, 1.00f, 0.45f, 0.10f, WingPattern.Fade, 1)),
            Model("nanard_soar", "Nanard", 3, 2, 95, 12f, 40f, Scaled(WingSpec.Soar),
                Col("aigle", 0.92f, 0.92f, 0.88f, 0.30f, 0.32f, 0.36f, WingPattern.Diagonal, 4),
                Col("horizon", 0.98f, 0.60f, 0.30f, 0.30f, 0.20f, 0.55f, WingPattern.Checker, 5),
                Col("lavande", 0.72f, 0.62f, 0.92f, 0.98f, 0.98f, 0.94f, WingPattern.Bands, 5)),
            Model("nanard_brisa", "Nanard", 2, 3, 80, 8f, 30f, Scaled(WingSpec.Brisa),
                Col("brume", 0.78f, 0.84f, 0.88f, 0.30f, 0.40f, 0.52f, WingPattern.Diagonal, 2),
                Col("aurore", 0.98f, 0.52f, 0.34f, 0.40f, 0.10f, 0.30f, WingPattern.Fade, 1),
                Col("sel", 0.92f, 0.94f, 0.96f, 0.10f, 0.22f, 0.50f, WingPattern.Chevron, 5)),
            Model("nanard_zephyr", "Nanard", 2, 3, 75, 5f, 20f, Scaled(WingSpec.Zephyr),
                Col("aube", 0.98f, 0.80f, 0.70f, 0.45f, 0.55f, 0.85f, WingPattern.Fade, 1),
                Col("saphir", 0.10f, 0.18f, 0.55f, 0.90f, 0.92f, 0.98f, WingPattern.Bands, 3),
                Col("ocean", 0.05f, 0.40f, 0.50f, 0.98f, 0.98f, 0.96f, WingPattern.Diagonal, 2)),
            Model("chmick_acro", "Ch'Mick", 3, 1, 90, 12f, 40f, Scaled(WingSpec.Acro),
                Col("tonnerre", 0.12f, 0.12f, 0.14f, 0.98f, 0.85f, 0.10f, WingPattern.Chevron, 2),
                Col("flamme", 0.98f, 0.30f, 0.05f, 1.00f, 0.85f, 0.20f, WingPattern.Fade, 1),
                Col("cobalt", 0.05f, 0.20f, 0.85f, 1.00f, 1.00f, 1.00f, WingPattern.Checker, 4)),
            Model("chmick_pivot", "Ch'Mick", 3, 1, 120, 16f, 46f, Scaled(WingSpec.Pivot),
                Col("pixel", 0.10f, 0.90f, 0.85f, 0.10f, 0.10f, 0.40f, WingPattern.Checker, 8),
                Col("givre", 0.90f, 0.96f, 1.00f, 0.20f, 0.45f, 0.70f, WingPattern.Diagonal, 6),
                Col("rubis", 0.60f, 0.05f, 0.10f, 0.95f, 0.75f, 0.25f, WingPattern.Bands, 6)),
            Model("chmick_vortex", "Ch'Mick", 2, 3, 70, 8f, 28f, Scaled(WingSpec.Vortex, 1.04f),   // v25 : grande taille réglée à +4 % (vitesse et finesse dans la classe)
                Col("pop", 1.00f, 0.40f, 0.75f, 0.12f, 0.12f, 0.14f, WingPattern.Chevron, 4),
                Col("menthol", 0.60f, 0.98f, 0.86f, 0.10f, 0.30f, 0.26f, WingPattern.Bands, 5),
                Col("tangerine", 1.00f, 0.56f, 0.12f, 0.20f, 0.20f, 0.24f, WingPattern.Diagonal, 4)),
            Model("chmick_cometa", "Ch'Mick", 3, 1, 100, 14f, 36f, Scaled(WingSpec.Cometa),
                Col("comete", 0.14f, 0.14f, 0.20f, 0.20f, 0.85f, 0.95f, WingPattern.Fade, 1),
                Col("magma", 0.85f, 0.20f, 0.05f, 0.98f, 0.80f, 0.10f, WingPattern.Chevron, 3),
                Col("neige", 0.96f, 0.97f, 1.00f, 0.20f, 0.25f, 0.35f, WingPattern.Checker, 6)),

            // --- v27 : six nouveaux modèles, styles et physiques contrastés, calibrés en soufflerie ---
            Model("niko_zenith", "Niko", 1, 4, 35, 5f, 30f, Scaled(WingSpec.Zenith),
                Col("zephyr", 0.30f, 0.55f, 0.95f, 0.98f, 0.98f, 0.98f, WingPattern.Chevron, 3),
                Col("lave", 0.15f, 0.14f, 0.16f, 1.00f, 0.55f, 0.10f, WingPattern.Checker, 5),
                Col("prairie", 0.25f, 0.65f, 0.30f, 0.95f, 0.90f, 0.55f, WingPattern.Fade, 1)),
            Model("niko_duo", "Niko", 1, 5, 140, 3f, 22f, Scaled(WingSpec.Duo),
                Col("coucher", 0.95f, 0.45f, 0.20f, 0.98f, 0.92f, 0.80f, WingPattern.Bands, 4),
                Col("nuage", 0.92f, 0.94f, 0.96f, 0.45f, 0.60f, 0.85f, WingPattern.Diagonal, 5),
                Col("sapin", 0.10f, 0.35f, 0.20f, 0.85f, 0.75f, 0.30f, WingPattern.Checker, 6)),
            Model("piej_alize", "Piej", 2, 3, 55, 6f, 30f, Scaled(WingSpec.Alize),
                Col("brise", 0.55f, 0.85f, 0.90f, 0.10f, 0.10f, 0.12f, WingPattern.Diagonal, 2),
                Col("sable_dore", 0.95f, 0.80f, 0.45f, 0.75f, 0.45f, 0.15f, WingPattern.Bands, 6),
                Col("lagon2", 0.05f, 0.50f, 0.65f, 0.92f, 0.98f, 0.95f, WingPattern.Fade, 1)),
            Model("piej_boree", "Piej", 3, 1, 130, 10f, 40f, Scaled(WingSpec.Boree),
                Col("nord", 0.08f, 0.10f, 0.18f, 0.98f, 0.98f, 0.98f, WingPattern.Fade, 1),
                Col("verglas", 0.65f, 0.80f, 0.95f, 0.15f, 0.20f, 0.35f, WingPattern.Chevron, 8),
                Col("encre", 0.05f, 0.05f, 0.08f, 0.85f, 0.30f, 0.15f, WingPattern.Checker, 4)),
            Model("nanard_sprint", "Nanard", 3, 1, 105, 18f, 46f, Scaled(WingSpec.Sprint),
                Col("fusee", 0.95f, 0.20f, 0.10f, 0.10f, 0.10f, 0.40f, WingPattern.Chevron, 2),
                Col("graphite", 0.12f, 0.12f, 0.14f, 0.90f, 0.90f, 0.92f, WingPattern.Diagonal, 7),
                Col("guerre", 0.98f, 0.75f, 0.05f, 0.20f, 0.10f, 0.05f, WingPattern.Checker, 3)),
            Model("chmick_epure", "Ch'Mick", 2, 3, 75, 6f, 30f, Scaled(WingSpec.Epure),
                Col("plume", 0.92f, 0.90f, 0.85f, 0.10f, 0.10f, 0.40f, WingPattern.Bands, 2),
                Col("outremer", 0.25f, 0.55f, 0.95f, 0.95f, 0.95f, 0.90f, WingPattern.Diagonal, 4),
                Col("encre2", 0.10f, 0.10f, 0.12f, 0.98f, 0.85f, 0.10f, WingPattern.Chevron, 5)),

            // --- v27 (suite) : deux modèles de plus, physiques inédites, calibrés en soufflerie ---
            Model("nanard_volta", "Nanard", 3, 2, 115, 10f, 36f, Scaled(WingSpec.Volta),
                Col("cible", 0.90f, 0.15f, 0.12f, 0.98f, 0.98f, 0.96f, WingPattern.Chevron, 5),
                Col("melon", 0.98f, 0.55f, 0.10f, 0.12f, 0.10f, 0.14f, WingPattern.Bands, 6),
                Col("cactus", 0.25f, 0.55f, 0.30f, 0.95f, 0.92f, 0.60f, WingPattern.Diagonal, 5)),
            Model("chmick_javelot", "Ch'Mick", 3, 1, 130, 10f, 40f, Scaled(WingSpec.Javelot),
                Col("fulgure", 0.08f, 0.10f, 0.20f, 0.95f, 0.75f, 0.10f, WingPattern.Fade, 1),
                Col("mercure", 0.75f, 0.78f, 0.82f, 0.10f, 0.12f, 0.18f, WingPattern.Chevron, 7),
                Col("abysses", 0.05f, 0.15f, 0.35f, 0.90f, 0.95f, 0.98f, WingPattern.Checker, 4)),
        });

        static List<WingModel> WithOriginLooks(List<WingModel> list)
        {
            foreach (var m in list)
                if (OriginLooks.TryGetValue(m.Key, out var o))
                {
                    m.OriginPattern = o.Pattern;
                    m.OriginRep = o.Rep;
                    m.OriginAccent = o.Accent;
                }
            return list;
        }

        /// <summary>Modèle de la gamme ; null si la clé n'existe pas.</summary>
        public static WingModel Find(string key)
        {
            foreach (var m in Models) if (m.Key == key) return m;
            return null;
        }

        /// <summary>Fiche d'une taille d'un modèle ; la Niko Bio (taille S) si la clé est inconnue.</summary>
        public static WingSpec SpecOf(string modelKey, string size)
        {
            var m = Find(modelKey);
            return m != null ? m.Spec(size) : WingSpec.BiosS();
        }

        static WingColour Col(string key, float r, float g, float b, float ar, float ag, float ab, WingPattern pattern, int rep, bool common = false)
            => new WingColour
            {
                Key = key, Main = new Vector3(r, g, b), Accent = new Vector3(ar, ag, ab),
                Pattern = pattern, Rep = rep, Common = common,
            };

        static WingModel Model(string key, string gamme, int tier, int ease, int price, float windMin, float windMax,
                               Func<string, WingSpec> build, params WingColour[] unique)
        {
            var colours = new WingColour[unique.Length + Common.Length + SecretColours.Length];
            unique.CopyTo(colours, 0);
            Common.CopyTo(colours, unique.Length);
            SecretColours.CopyTo(colours, unique.Length + Common.Length);
            return new WingModel
            {
                Key = key, Gamme = gamme, Tier = tier, Ease = ease, Price = price,
                WindMinKmh = windMin, WindMaxKmh = windMax, Build = build,
                Unique = unique, Colours = colours,
            };
        }

        /// <summary>Taille d'un modèle à partir de sa fiche de taille M : S et L à −8 % et +8 % de surface.</summary>
        static Func<string, WingSpec> Scaled(Func<WingSpec> medium, float kL = 1.08f) => size =>
        {
            var m = medium();
            return size == "M" ? m : m.Resized(size, size == "S" ? 0.92f : kL);
        };

        /// <summary>Niko Bio : la fiche réelle, trois tailles (la S est la voile de départ).</summary>
        static WingSpec Bios(string size) => size == "S" ? WingSpec.BiosS() : size == "M" ? WingSpec.BiosM() : WingSpec.BiosL();
    }
}
