using System;
using System.Numerics;

// Personnage spécial « Jimena Julez » (v30) : hommage ORIGINAL (aucun élément protégé repris), débloqué par le code
// « kim_possible » saisi dans Réglages, puis choisi dans la carte « Personnages spéciaux ». Elle vole avec une seule voile,
// « Rufus » (fiche loisir EN-B, sûre et agréable), hors gamme : pas dans la boutique, pas à vendre (prix 0, coloris secret),
// pas revendable, et équipée d'office tant que le personnage est choisi. Pur : aucune référence au moteur.
//
// Sauvegarde (progression, Inventory.Flags) : « code_kim_possible » (vrai une fois le code saisi) et « pilote_special »
// (« jimena_julez » quand le personnage est choisi ; absent pour le pilote normal). La voile Rufus est aussi un article
// possédé (Articles), pour que la sauvegarde la garde telle quelle.
namespace ChMickair.Sim
{
    public static class SpecialPilot
    {
        /// <summary>Code secret (sans casse ni accents, voir SecretCode.Normalize ; l'espace et le tiret bas sont équivalents).</summary>
        public const string Code = "kim_possible";
        /// <summary>Drapeau de déblocage (vrai une fois le code saisi).</summary>
        public const string UnlockFlag = "code_kim_possible";
        /// <summary>Drapeau du choix : valeur « jimena_julez » si le personnage spécial est choisi, absent sinon.</summary>
        public const string ChoiceFlag = "pilote_special";
        /// <summary>Valeur du choix pour le personnage spécial.</summary>
        public const string Jimena = "jimena_julez";
        /// <summary>Ancienne valeur du choix (avant le renommage en Jimena Julez) : toujours reconnue dans les sauvegardes existantes.</summary>
        public const string LegacyNellValue = "nell_varga";
        /// <summary>Identifiant de l'article de la voile Rufus (un seul exemplaire, hors ShopCatalog.All).</summary>
        public const string WingArticle = "wing_rufus_m_rose_beige";
        /// <summary>Clés de texte des répliques (strings.csv), affichées en messages quand le personnage est choisi.</summary>
        public const string LineTakeOff = "SPECIAL_LINE_TAKEOFF";
        public const string LineThermal = "SPECIAL_LINE_THERMAL";
        public const string LineLanding = "SPECIAL_LINE_LANDING";
        public const string LineCrash = "SPECIAL_LINE_CRASH";

        /// <summary>Coloris unique de la voile Rufus : rose et beige, petit rat-taupe dessiné sur l'extrados (WingPattern.Mole).
        /// Secret : jamais vendu.</summary>
        public static readonly WingColour Colour = new WingColour
        {
            Key = "rose_beige", Main = new Vector3(0.914f, 0.639f, 0.659f), Accent = new Vector3(0.86f, 0.42f, 0.53f),
            Pattern = WingPattern.Mole, Rep = 1, Common = false, Secret = true,
        };

        /// <summary>Modèle de la voile Rufus : une seule taille (M), une seule couleur, prix 0 (jamais vendu).</summary>
        public static readonly WingModel Model = new WingModel
        {
            Key = "rufus", Gamme = "Ch'Mick", Tier = 0, Ease = 5, Price = 0,
            WindMinKmh = 5f, WindMaxKmh = 28f,
            Build = size => RufusSpec(),
            Unique = new[] { Colour },
            Colours = new[] { Colour },
        };

        /// <summary>Exemplaire de la voile Rufus (taille M, coloris rose et beige), tel qu'il est indexé par ShopCatalog.</summary>
        public static readonly ShopArticle Article = new ShopArticle
        {
            Id = WingArticle, Slot = ShopSlot.Wing, Price = 0, WeightKg = RufusSpec().CanopyMass,
            Model = Model, WingSize = "M", Colour = Colour, Ease = Model.Ease,
            WindMinKmh = Model.WindMinKmh, WindMaxKmh = Model.WindMaxKmh,
            Colors = new[] { Colour.Main },
        };

        /// <summary>Fiche de vol de la voile Rufus (classe loisir EN-B) : géométrie et paramètres de vol prudents, sans
        /// décrochage brusque ni vitesse élevée ; amortissement en roulis franc, pardon large. Calage : estimé d'après la
        /// classe EN-B (à caler au banc de la simulation avant toute publication des chiffres).</summary>
        public static WingSpec RufusSpec() => new WingSpec
        {
            Brand = "Ch'Mick", Model = "Rufus", Size = "M", Certification = "EN-B", Cells = 49,
            FlatArea = 25.0f, ProjectedArea = 21.0f, FlatSpan = 11.5f, ProjectedSpan = 9.2f,
            RootChord = 2.6f, LineLength = 6.6f, TotalLineLength = 230f, CanopyMass = 4.4f, PtvMin = 70f, PtvMax = 100f,
            TrailingEdgeCurve = 0.25f,
            ClSlope = 3.9f, AlphaZero = -0.10f, AlphaStall = 0.32f, StallWidth = 0.05f, SeparationLag = 3.6f,
            Cd0 = 0.0168f, OswaldE = 1.2f, Cm0 = -0.01f, HangPoint = 0.30f,
            BrakeTeRatio = 0.74f, FlapChord = 0.30f, FlapStallShift = 0.12f,
            SpeedbarACm = 12f,
            CollapseAlpha = -0.05f, ReinflateAlpha = 0.0f, ReinflateRate = 1.8f,
            AngularDamping = 2.0f,
            TargetTrimKmh = 36f, TargetTopKmh = 46f, TargetMinSink = 1.15f, TargetGlide = 8.5f,
        };

        // Tenue de Jimena Julez sur le corps FBX femme (agent 3/3, 2026-12-15) : haut noir à col roulé et manches longues, pantalon cargo
        // kaki/beige, gants noirs sans doigts, baskets sombres, ceinture à poches et émetteur (PilotRig, CharacterLook), cheveux roux
        // (teinte de la coiffure du modèle : sa longueur reste celle du modèle). Couleurs et formes FIXES, sans coût ; le casque, la sellette et
        // les accessoires restent ceux de la sauvegarde. Hommage ORIGINAL : aucun élément protégé repris.
        public static readonly Vector3 TopColour = new Vector3(0.08f, 0.08f, 0.09f);
        public static readonly Vector3 GlovesColour = new Vector3(0.05f, 0.05f, 0.06f);
        public static readonly Vector3 PantsColour = new Vector3(0.56f, 0.50f, 0.33f);
        public static readonly Vector3 ShoesColour = new Vector3(0.07f, 0.07f, 0.08f);
        public static readonly Vector3 HairColour = new Vector3(0.62f, 0.25f, 0.11f);

        /// <summary>Formes portées par le personnage spécial : celles de la tenue réelle pour la sellette, le casque et les accessoires ; col roulé à manches
        /// longues, pantalon cargo, gants fins, baskets basses, aucune veste de marche, aucun couvre-chef ni tour de cou (le col roulé couvre le cou).</summary>
        public static OutfitStyles StylesFor(OutfitStyles worn) => new OutfitStyles(worn.Harness, ClothingStyle.JacketPull, worn.Helmet,
            ClothingStyle.GlovesFine, ClothingStyle.PantsCargo, ClothingStyle.ShoesLow, ClothingStyle.SoftNone);

        /// <summary>Formes à afficher : la tenue du personnage si Jimena est CHOISIE (donc débloquée par le code), sinon la tenue réelle inchangée.</summary>
        public static OutfitStyles StylesFor(Inventory inv, OutfitStyles worn) => Active(inv) ? StylesFor(worn) : worn;

        /// <summary>L'option « Jimena Julez » apparaît-elle dans le choix du pilote ? Seulement une fois le code saisi ; avant, rien n'est affiché
        /// (l'énigme d'Aubin donne l'indice, voir docs/fr/solutions-enigmes.md).</summary>
        public static bool OptionVisible(Inventory inv) => Unlocked(inv);

        /// <summary>Le code a-t-il débloqué le personnage ?</summary>
        public static bool Unlocked(Inventory inv) => inv != null && inv.Flags.TryGetValue(UnlockFlag, out var v) && v is bool b && b;

        /// <summary>Le personnage spécial est-il choisi (et débloqué) ? Sinon, le pilote normal.</summary>
        public static bool Active(Inventory inv) => Unlocked(inv) && (inv.FlagString(ChoiceFlag) == Jimena || inv.FlagString(ChoiceFlag) == LegacyNellValue);

        /// <summary>Débloque le personnage (code « kim_possible » accepté une seule fois) : le drapeau et la voile Rufus.</summary>
        public static void Unlock(Inventory inv)
        {
            if (inv == null) throw new ArgumentNullException(nameof(inv));
            inv.Flags[UnlockFlag] = true;
            inv.GrantArticle(WingArticle);
        }

        /// <summary>Choisit le personnage spécial (special = vrai) ou le pilote normal (faux). Refusé (faux) tant que le code
        /// n'a pas été saisi. Le choix ne touche pas à l'équipement enregistré : la voile normale revient au retour.</summary>
        public static bool Choose(Inventory inv, bool special)
        {
            if (!Unlocked(inv)) return false;
            if (special) inv.Flags[ChoiceFlag] = Jimena;
            else inv.Flags.Remove(ChoiceFlag);
            return true;
        }
    }
}
