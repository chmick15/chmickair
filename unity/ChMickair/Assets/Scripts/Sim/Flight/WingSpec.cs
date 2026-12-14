// Fiche technique d'une voile : géométrie RÉELLE (fiche constructeur) +
// paramètres physiques du modèle de vol v2 (voir docs/recherche/physique-reference.md,
// chapitre « Modèle de vol v2 »).
//
// Étiquettes de source (même code que le dossier) :
//   [C] fiche constructeur, [M] mesure publiée, [N] norme EN 926-2,
//   [T] théorie, [E] estimation / étalonnage dans une plage physique connue.
namespace ChMickair.Sim
{
    public sealed class WingSpec
    {
        // --- Identité ---
        public string Brand = "";
        public string Model = "";
        public string Size = "";
        public string Certification = "";   // EN-A … EN-D, CCC
        public int Cells = 49;

        // --- Géométrie [C] Windtech Bios (windtech.es, consultée le 13/11/2026) ---
        public float FlatArea = 25.33f;        // m²
        public float ProjectedArea = 22.02f;   // m² (contrôle de l'arc reconstruit)
        public float FlatSpan = 11.55f;        // m
        public float ProjectedSpan = 9.32f;    // m
        public float RootChord = 2.72f;        // m, « corde max »
        public float LineLength = 6.92f;       // m, mousquetons → intrados au centre
        public float TotalLineLength = 239f;   // m, longueur cumulée des suspentes
        public float CanopyMass = 4.2f;        // kg (élévateurs légers)
        public float PtvMin = 75.0f;           // Poids total volant (kg)
        public float PtvMax = 95.0f;

        // --- Profil et tissu ---
        public float ThicknessRatio = 0.14f;   // t/c [E] (plage 0,12-0,18)
        /// <summary>Courbure du bord de fuite en plan : part du manque de corde des bouts prise au
        /// bord de fuite (0 = bord de fuite droit, 0,5 = forme symétrique). [E] (voiles actuelles ≈ 0,2-0,3)</summary>
        public float TrailingEdgeCurve = 0.25f;
        public float LineDiameter = 0.0011f;   // m, diamètre moyen [C]/[E] (Edelrid 8000 U / 7343)
        public float LineCd = 1.0f;            // Cd d'un cylindre en écoulement transverse [T] (0,9-1,2)

        // --- Aérodynamique de section (par panneau, radians) ---
        /// <summary>Pente de portance de la section souple (par rad). Profil rigide 2π ;
        /// le tissu et l'écoulement 3D la réduisent (Babinsky 1999). [E]</summary>
        public float ClSlope = 3.5f;
        public float AlphaZero = -0.10f;       // α de portance nulle (profil cambré) [E]
        public float AlphaStall = 0.30f;       // début du décrochage, mains hautes (≈ 17°) [E]
        public float StallWidth = 0.035f;      // largeur de la transition décrochée (rad) [E]
        /// <summary>Retard du décollement/recollement, en demi-cordes parcourues
        /// (Beddoes-Leishman : T_f ≈ 3). [M]/[E]</summary>
        public float SeparationLag = 3f;  
        public float Cd0 = 0.012f;             // traînée de profil + frottement + entrées d'air [E] (0,01-0,03)
        /// <summary>Coefficient d'Oswald rapporté à l'allongement À PLAT : k = 1/(π·e·AR).
        /// Une aile en arc a un rendement d'envergure élevé (aile non plane). [T]/[E]</summary>
        public float OswaldE = 1.2f;
        public float Cm0 = -0.01f;             // moment de profil (léger, profil réflexe) [E]
        public float FlatPlateCn = 1.2f;       // Cn d'une plaque plane (α = 90°) [M] (Hoerner)
        /// <summary>Déport du centre de poussée d'une section décrochée : x_cp = ¼ + StallCpShift·|sin α|
        /// (fraction de corde ; 0,46 c à 90°). Plaque plane : 0,50 c à 90° [M] (Hoerner) ; voile décrochée
        /// à nervures et bord de fuite ouvert : le centre de poussée se place plus en avant (0,40-0,50 c,
        /// dossier § 15.10). Réglé dans cette plage : la sortie de décrochage complet (I1) en dépend fortement.</summary>
        public float StallCpShift = 0.21f;
        /// <summary>Inclinaison vers l'avant (vers le bord d'attaque) de la force d'une section décrochée, en rad. Plaque plane :
        /// 0 (force normale à la corde). Profil épais, cambré et réflexe (parakite) : le nez gonflé garde une dépression
        /// résiduelle et la force décrochée penche vers l'avant (composante de corde négative, Hoerner), d'un angle StallForceTilt × σ. Sans elle, la forte
        /// traînée de profil des parakites (Cd0 0,032-0,044) tient la voile dans un parachutal stable (banc E5 : α 45°,
        /// chute 9,5 m/s). 0 = comportement historique, au bit près.</summary>
        public float StallForceTilt = 0f;
        /// <summary>Figures de voltige permises (régimes AcroRegime). None : la voile n'a aucun régime, le vol est celui du modèle seul.</summary>
        public AcroFigures AcroSet = AcroFigures.None;

        // --- Freins (bord de fuite) ---
        public float BrakeFreePlayCm = 10f;    // garde avant que les freins n'agissent [C] (manuel Windtech)
        public float BrakeHandTravelCm = 80f;  // course totale des mains (bras hauts → sous l'assise)
        /// <summary>Course de main (cm) à partir de laquelle la suspente de frein tire la voile
        /// elle-même vers l'arrière (avant : le bord de fuite seul se défléchit). [E]</summary>
        public float BrakeTautCm = 60f;
        // Déflexion du bord de fuite / course utile de main [E], calibré (dossier § 15.13.3) : 0,62 → 0,75.
        // Au-delà, la polaire et la sortie de décrochage cassent (0,8 : I1 ; 0,78 : L1). Le virage à 30 % gagne 6 s.
        public float BrakeTeRatio = 0.75f;
        /// <summary>Efficacité du frein ASYMÉTRIQUE (part d'un frein qui dépasse l'autre) sur la portance et la traînée
        /// du côté freiné. 1 = même effet que le frein symétrique. Représente ce que le modèle à panneaux rigides ne
        /// porte pas : un seul frein tiré fait aussi rentrer et vriller le bout d'aile (perte d'envergure et traînée du
        /// côté freiné). N'agit pas sur l'avance du décrochage (qui suit la course réelle) ni sur le vol à freins égaux
        /// (polaire inchangée). Calibré sur les temps de virage (§ 15.19).</summary>
        public float BrakeAsymGain = 1.8f;
        /// <summary>Saturation (cm de course asymétrique) du surcroît d'effet asymétrique : le bout d'aile ne rentre
        /// pas indéfiniment. Surcroît = (BrakeAsymGain − 1) · cap · tanh(asym / cap).</summary>
        public float BrakeAsymCapCm = 12f;
        /// <summary>Stabilité de route Cnβ (par radian de dérapage), § 15.20.</summary>
        /// <summary>Vrillage aéroélastique : fraction de l'excès d'incidence d'un caisson sur le centre, soulagée par la
        /// souplesse du tissu (0 = panneaux rigides), § 15.21.</summary>
        public float AeroelasticRelief = 0f;
        public float YawStabilityCn = 0f;   // essai § 15.20 : 0,25 trop raide (oscillation numérique), 0,03 sans effet mesurable
        public float FlapChord = 0.30f;        // part de corde défléchie par les freins [E]
        public float FlapLiftEff = 1.0f;       // efficacité du volet souple (dCl/dθ ÷ ClSlope) [E]
        public float FlapCm = -0.10f;          // dCm/dθ du volet (par rad) [T] (théorie des profils minces)
        public float FlapDrag = 1.0f;          // traînée de forme du volet : ΔCd = k·sin²θ [E]
        public float FlapStallShift = 0.12f;   // le décrochage arrive plus tôt freiné : Δα = −k·θ [E]

        // --- Suspentage (3 rangées A, B, C, sans compter les freins) ---
        public float LineAChord = 0.12f;       // position des attaches sur la corde [E]
        public float LineBChord = 0.42f;
        public float LineCChord = 0.72f;
        /// <summary>Point de suspension : position sur la corde centrale (depuis le bord d'attaque)
        /// à la verticale des mousquetons quand les suspentes sont au repos. [E] (0,25-0,35)</summary>
        public float HangPoint = 0.30f;
        /// <summary>Calage : angle entre la corde et la perpendiculaire à l'axe des suspentes
        /// (rad, − = nez bas). Fixé par le plan de suspentage (non publié). [E]</summary>
        public float Rigging = 0.02f; 

        // --- Accélérateur et élévateurs ---
        public float SpeedbarFootTravelCm = 30f;  // course du pied (mouflage 2:1) [E]
        // Raccourcissement des A à fond : 13 cm. Gain annoncé par Windtech (manuel Bali, même marque,
        // [C] [R2]) : 12-14 km/h ; le modèle donne +12,2 km/h (51,1 contre 38,9 km/h au trim). Prion [R36] : 14-19 cm ; Hook 3 [R5] : 15 cm.
        public float SpeedbarACm = 13f;
        public float RearRiserMaxCm = 20f;        // course utile des élévateurs arrière (C) [E]
        public float BigEarsCm = 45f;             // A' extérieurs tirés [E]
        public float BigEarsSpan = 0.32f;         // part de demi-envergure repliée (chaque bout) [E] ; réduite par fiche pour les voiles à forte charge (M2)
        public float BigEarsDrag = 0.74f;        // Cd des bouts repliés (rabattus sous la voile, dans son sillage) [E] : 0,74 → chute oreilles 2,6 m/s (DHV 2,5-3), frein 30 % : −34° en 10 s, sellette : +47°. Au-delà de ~0,8 la sellette s’inverse.
        public float BStallCm = 18f;              // B tirés pour le décrochage aux B [E]

        // --- Fermetures ---
        public float CollapseAlpha = -0.05f;   // sous cet α local (filtré) : l'intrados se dégonfle [E]
        public float ReinflateAlpha = 0.0f;    // au-dessus : réouverture possible
        public float ReinflateRate = 1.4f;     // vitesse de réouverture (1/s à 10 m/s) [E]
        public float CollapsedDrag = 0.35f;    // Cd du tissu replié [E]
        /// <summary>Au-delà de cette incidence (rad), les entrées d'air ne sont plus face à
        /// l'écoulement : la voile se dégonfle partiellement (fer à cheval). [E]</summary>
        public float DeepStallAlpha = 1.1f;
        public float DeepStallInflation = 0.45f;

        // --- Cibles (critères § 12 du dossier, 1 000 m ISA, PTV 85 kg) ---
        public float TargetTrimKmh = 38.0f;
        public float TargetTopKmh = 50.0f;
        public float TargetMinSink = 1.05f;
        public float TargetGlide = 9.2f;

        /// <summary>Amortissement structurel en rotation de la voile (1/s) : couple −k·I·ω, I = moment moyen du
        /// caisson. Traduit la rigidité de l'assemblage (suspentage, tissu, nervures) : une école amortie
        /// revient seule à plat, une mini-voile souple tourne plus longtemps. Bios : 0 (modèle inchangé). [E]</summary>
        public float AngularDamping = 0f;

        /// <summary>Windtech Bios S : la voile de référence du jeu (PTV 75-95 kg).</summary>
        public static WingSpec BiosS() => Bios("S", 25.33f, 22.02f, 11.55f, 9.32f, 2.72f, 6.92f, 239f, 4.2f, 75f, 95f);
        public static WingSpec BiosXS() => Bios("XS", 23.32f, 20.27f, 11.08f, 8.95f, 2.61f, 6.64f, 229f, 3.9f, 65f, 85f);
        public static WingSpec BiosM() => Bios("M", 27.20f, 23.65f, 11.97f, 9.66f, 2.82f, 7.17f, 248f, 4.5f, 85f, 105f);
        public static WingSpec BiosL() => Bios("L", 29.59f, 25.73f, 12.48f, 10.07f, 2.94f, 7.48f, 263f, 4.8f, 95f, 120f);

        // --- Gamme (boutique) : fiches FICTIVES, marques fictives Niko, Piej, Nanard et Ch'Mick, noms de modèles inventés. Les
        // ordres de grandeur viennent de fiches publiques réelles (docs/recherche/gamme-voiles.md) : EN-A (Arolla 2),
        // EN-C (Lynx 2, GTO 3, Cure 2), acro (162 Session), parakite (Windtech Dune, Niviuk Jester).
        // La Bios (EN-B) reste la fiche réelle ci-dessus.

        /// <summary>École 2 M (EN-A) : très stable, amortie, décrochage tardif, se referme et se rouvre seule.
        /// Calage : trim 37 km/h, accéléré 46, finesse 8,2, chute mini 1,14 m/s (banc, 85 kg, 1 000 m).</summary>
        public static WingSpec Ecole() => new WingSpec
        {
            Brand = "Niko", Model = "École 2", Size = "M", Certification = "EN-A", Cells = 42,
            FlatArea = 25.0f, ProjectedArea = 20.8f, FlatSpan = 11.2f, ProjectedSpan = 9.0f,
            RootChord = 2.6f, LineLength = 6.6f, TotalLineLength = 250f, CanopyMass = 4.8f, PtvMin = 65f, PtvMax = 95f,
            TrailingEdgeCurve = 0.25f,
            ClSlope = 3.5f, AlphaZero = -0.11f, AlphaStall = 0.34f, StallWidth = 0.05f, SeparationLag = 3.5f,
            Cd0 = 0.016f, OswaldE = 1.2f, Cm0 = -0.01f,
            BrakeTeRatio = 0.70f, FlapChord = 0.28f, FlapStallShift = 0.10f,
            SpeedbarACm = 12f,
            CollapseAlpha = -0.07f, ReinflateAlpha = 0.0f, ReinflateRate = 2.2f,
            AngularDamping = 2.5f,
            TargetTrimKmh = 37f, TargetTopKmh = 46f, TargetMinSink = 1.15f, TargetGlide = 8.2f,
        };

        /// <summary>Cross 5 M (EN-C) : plus rapide et plus fine que la Bios, plus vive, moins amortie, plus exigeante.
        /// Calage : trim 41 km/h, accéléré 54, finesse 9,4, chute mini 1,08 m/s (banc, 85 kg, 1 000 m).</summary>
        public static WingSpec Cross() => new WingSpec
        {
            Brand = "Piej", Model = "Cross 5", Size = "M", Certification = "EN-C", Cells = 66,
            FlatArea = 23.0f, ProjectedArea = 19.0f, FlatSpan = 12.3f, ProjectedSpan = 9.7f,
            RootChord = 2.5f, LineLength = 7.0f, TotalLineLength = 245f, CanopyMass = 4.6f, PtvMin = 75f, PtvMax = 100f,
            TrailingEdgeCurve = 0.22f,
            ClSlope = 3.6f, AlphaZero = -0.10f, AlphaStall = 0.31f, StallWidth = 0.03f, SeparationLag = 3f,
            Cd0 = 0.008f, OswaldE = 1.2f, Cm0 = -0.01f, HangPoint = 0.34f,
            BrakeTeRatio = 0.80f, FlapChord = 0.32f, FlapStallShift = 0.14f,
            SpeedbarACm = 11f,
            CollapseAlpha = -0.03f, ReinflateAlpha = 0.0f, ReinflateRate = 1.0f,
            AngularDamping = 0.5f,
            TargetTrimKmh = 41f, TargetTopKmh = 54f, TargetMinSink = 1.1f, TargetGlide = 9.4f,
        };

        /// <summary>Acro 17 (voltige, non homologuée, réservée aux pilotes experts) : allongement faible, très
        /// maniable, rapide, peu de finesse. Fiche : 162 Session (15-17 m², allongement à plat 5,46, 48 caissons,
        /// 4,2-4,6 kg), allongement réduit à 5,0 pour la stabilité au profit de la réactivité.</summary>
        public static WingSpec Acro() => new WingSpec
        {
            AcroSet = AcroFigures.All,   // chantier 9 : régimes de voltige (looping, SAT, hélicoptère, infinity), AcroRegime
            BrakeAsymGain = 1f,   // réglée sur ses propres critères de virage (§ 15.19 : surcroît asymétrique réservé aux voiles EN-A à EN-D)
            Brand = "Ch'Mick", Model = "Acro", Size = "M", Certification = "Non homologuée", Cells = 48,
            FlatArea = 17.0f, ProjectedArea = 14.3f, FlatSpan = 9.2f, ProjectedSpan = 7.6f,
            RootChord = 2.3f, LineLength = 5.6f, TotalLineLength = 170f, CanopyMass = 4.2f, PtvMin = 65f, PtvMax = 95f,
            TrailingEdgeCurve = 0.22f,
            ClSlope = 3.4f, AlphaZero = -0.12f, AlphaStall = 0.30f, StallWidth = 0.03f, SeparationLag = 2.5f,
            Cd0 = 0.014f, OswaldE = 1.1f, Cm0 = -0.01f, HangPoint = 0.32f,
            BrakeTeRatio = 0.80f, FlapChord = 0.32f, FlapStallShift = 0.12f,
            SpeedbarACm = 12f,
            CollapseAlpha = -0.04f, ReinflateAlpha = 0.0f, ReinflateRate = 1.2f,
            AngularDamping = 0.3f,
            TargetTrimKmh = 43f, TargetTopKmh = 58f, TargetMinSink = 1.5f, TargetGlide = 7.0f,
        };

        /// <summary>Parakite 14 (type Windtech Dune, load test, hors EN) : petite surface, forte charge alaire,
        /// soaring de pente forte et ground handling ; très peu de finesse, forte chute, très maniable.
        /// Fiches : Dune 14 (14,1 m² à plat, 3,5 kg, 61 caissons), Jester 14 (3,3 kg, 53 caissons, PTV max 115 kg).
        /// Calage : trim 45 km/h, accéléré 56, finesse 5,4, chute mini 2,2 m/s (banc, 85 kg, 1 000 m).</summary>
        public static WingSpec Mini() => new WingSpec
        {
            BrakeAsymGain = 1f,   // réglée sur ses propres critères de virage (§ 15.19 : surcroît asymétrique réservé aux voiles EN-A à EN-D)
            BigEarsSpan = 0.12f,   // M2 : oreilles réduites (0,32 de la gamme = décrochage complet sur cette voile, banc : chute 9-12 m/s) ; la voile freine mais vole (Stalled = false, tailles S/M/L)
            StallForceTilt = 0.10f,   // E5 : force décrochée inclinée de 5,7° vers l'avant (profil épais réflexe) ; sans elle, parachutal stable en lâchant tout (banc : α 45°, chute 9,5 m/s)
            Brand = "Nanard", Model = "Mini", Size = "M", Certification = "Hors EN", Cells = 53,
            FlatArea = 14.1f, ProjectedArea = 12.8f, FlatSpan = 8.2f, ProjectedSpan = 7.0f,
            RootChord = 2.1f, LineLength = 5.0f, TotalLineLength = 150f, CanopyMass = 3.4f, PtvMin = 70f, PtvMax = 110f,
            TrailingEdgeCurve = 0.20f,
            ClSlope = 3.0f, AlphaZero = -0.15f, AlphaStall = 0.28f, StallWidth = 0.025f, SeparationLag = 2f,
            Cd0 = 0.040f, OswaldE = 1.0f, Cm0 = -0.01f,
            BrakeTeRatio = 0.75f, FlapChord = 0.34f, FlapStallShift = 0.14f,
            SpeedbarACm = 14f,
            CollapseAlpha = -0.02f, ReinflateAlpha = 0.0f, ReinflateRate = 0.9f,
            AngularDamping = 0.2f,
            TargetTrimKmh = 45f, TargetTopKmh = 56f, TargetMinSink = 2.1f, TargetGlide = 5.4f,
        };

        // --- Gamme : fiches fictives, ordres de grandeur des fiches publiques (docs/recherche/gamme-voiles.md) ---

        /// <summary>Tranquila 2 (Niko, EN-A) : voile de balade, plus lente et plus douce que l'École.
        /// Allongement 4,7 (la École 5,0), décrochage très tardif, amortissement fort.</summary>
        public static WingSpec Tranquila() => new WingSpec
        {
            Brand = "Niko", Model = "Tranquila 2", Size = "M", Certification = "EN-A", Cells = 48,
            FlatArea = 27.0f, ProjectedArea = 22.6f, FlatSpan = 11.3f, ProjectedSpan = 9.1f,
            RootChord = 2.7f, LineLength = 6.7f, TotalLineLength = 240f, CanopyMass = 5.0f, PtvMin = 65f, PtvMax = 100f,
            TrailingEdgeCurve = 0.25f,
            ClSlope = 3.5f, AlphaZero = -0.11f, AlphaStall = 0.36f, StallWidth = 0.05f, SeparationLag = 3.5f,
            Cd0 = 0.018f, OswaldE = 1.2f, Cm0 = -0.01f, HangPoint = 0.30f,
            BrakeTeRatio = 0.68f, FlapChord = 0.27f, FlapStallShift = 0.10f,
            SpeedbarACm = 12f,
            CollapseAlpha = -0.07f, ReinflateAlpha = 0.0f, ReinflateRate = 2.0f,
            AngularDamping = 2.8f,
            TargetTrimKmh = 35f, TargetTopKmh = 44f, TargetMinSink = 1.2f, TargetGlide = 7.6f,
        };

        /// <summary>Ruta 3 (Piej, EN-C, ancienne génération) : allongement 6,0, plus stable que la Cross, finesse
        /// proche, virage moins vif. Ce qu'on demandait à une EN-C il y a dix ans.</summary>
        public static WingSpec Ruta() => new WingSpec
        {
            Brand = "Piej", Model = "Ruta 3", Size = "M", Certification = "EN-C", Cells = 60,
            FlatArea = 23.5f, ProjectedArea = 19.8f, FlatSpan = 11.9f, ProjectedSpan = 9.5f,
            RootChord = 2.5f, LineLength = 7.0f, TotalLineLength = 235f, CanopyMass = 4.5f, PtvMin = 75f, PtvMax = 100f,
            TrailingEdgeCurve = 0.22f,
            ClSlope = 3.6f, AlphaZero = -0.10f, AlphaStall = 0.31f, StallWidth = 0.03f, SeparationLag = 3.2f,
            Cd0 = 0.0095f, OswaldE = 1.2f, Cm0 = -0.01f, HangPoint = 0.33f,
            BrakeTeRatio = 0.78f, FlapChord = 0.31f, FlapStallShift = 0.13f,
            SpeedbarACm = 11.5f,
            CollapseAlpha = -0.035f, ReinflateAlpha = 0.0f, ReinflateRate = 1.3f,
            AngularDamping = 1.2f,
            TargetTrimKmh = 39f, TargetTopKmh = 52f, TargetMinSink = 1.08f, TargetGlide = 9.0f,
        };

        /// <summary>Vieja 4 (Piej, EN-D, compétition) : allongement 6,6, traînée de profil la plus basse de la gamme,
        /// accéléré élevé, décrochage aux freins proche de la limite de l'EN-D. Finesse EN-D estimée 10,5.</summary>
        public static WingSpec Vieja() => new WingSpec
        {
            Brand = "Piej", Model = "Vieja 4", Size = "M", Certification = "EN-D", Cells = 70,
            FlatArea = 22.5f, ProjectedArea = 18.9f, FlatSpan = 12.2f, ProjectedSpan = 9.9f,
            RootChord = 2.3f, LineLength = 7.2f, TotalLineLength = 250f, CanopyMass = 4.4f, PtvMin = 70f, PtvMax = 100f,
            TrailingEdgeCurve = 0.20f,
            ClSlope = 3.7f, AlphaZero = -0.09f, AlphaStall = 0.29f, StallWidth = 0.025f, SeparationLag = 3.0f,
            Cd0 = 0.0072f, OswaldE = 1.25f, Cm0 = -0.01f, HangPoint = 0.35f,
            BrakeTeRatio = 0.85f, FlapChord = 0.33f, FlapStallShift = 0.15f,
            SpeedbarACm = 11f,
            CollapseAlpha = -0.025f, ReinflateAlpha = 0.0f, ReinflateRate = 0.9f,
            AngularDamping = 0.4f,
            TargetTrimKmh = 42f, TargetTopKmh = 57f, TargetMinSink = 1.0f, TargetGlide = 10.2f,
        };

        /// <summary>Soar 18 (Nanard, parakite grande surface) : soaring de pente et vol lent, charge alaire faible
        /// (4-5 kg/m² à 85 kg). Finesse et chute entre la mini et une EN-A.</summary>
        public static WingSpec Soar() => new WingSpec
        {
            BrakeAsymGain = 1f,   // réglée sur ses propres critères de virage (§ 15.19 : surcroît asymétrique réservé aux voiles EN-A à EN-D)
            BigEarsSpan = 0.12f,   // M2 : oreilles réduites (0,32 de la gamme = décrochage complet sur cette voile, banc : chute 9-12 m/s) ; la voile freine mais vole (Stalled = false, tailles S/M/L)
            StallForceTilt = 0.10f,   // E5 : force décrochée inclinée de 5,7° vers l'avant (profil épais réflexe) ; sans elle, parachutal stable en lâchant tout (banc : α 45°, chute 9,5 m/s)
            Brand = "Nanard", Model = "Soar", Size = "M", Certification = "Hors EN", Cells = 56,
            FlatArea = 18.0f, ProjectedArea = 15.3f, FlatSpan = 9.3f, ProjectedSpan = 7.6f,
            RootChord = 2.2f, LineLength = 5.6f, TotalLineLength = 180f, CanopyMass = 3.9f, PtvMin = 70f, PtvMax = 105f,
            TrailingEdgeCurve = 0.20f,
            ClSlope = 3.0f, AlphaZero = -0.15f, AlphaStall = 0.27f, StallWidth = 0.025f, SeparationLag = 2f,
            Cd0 = 0.034f, OswaldE = 1.0f, Cm0 = -0.01f, HangPoint = 0.30f,
            BrakeTeRatio = 0.75f, FlapChord = 0.34f, FlapStallShift = 0.14f,
            SpeedbarACm = 14f,
            CollapseAlpha = -0.02f, ReinflateAlpha = 0.0f, ReinflateRate = 0.9f,
            AngularDamping = 0.25f,
            TargetTrimKmh = 38f, TargetTopKmh = 49f, TargetMinSink = 1.8f, TargetGlide = 6.5f,
        };

        /// <summary>Pivot 16 (Ch'Mick, voltige compacte) : plus petite et plus chargée que l'Acro, virage le plus vif
        /// de la gamme (360° à 30 % en ~15 s, contre ~17 s pour l'Acro). Aérodynamique de l'Acro ; allongement 5,0.</summary>
        public static WingSpec Pivot() => new WingSpec
        {
            AcroSet = AcroFigures.All,   // chantier 9 : régimes de voltige (looping, SAT, hélicoptère, infinity), AcroRegime
            BrakeAsymGain = 1f,   // réglée sur ses propres critères de virage (§ 15.19 : surcroît asymétrique réservé aux voiles EN-A à EN-D)
            BigEarsSpan = 0.18f,   // M2 : oreilles réduites (0,32 de la gamme = décrochage complet sur cette voile, banc : chute 9-12 m/s) ; la voile freine mais vole (Stalled = false, tailles S/M/L)
            Brand = "Ch'Mick", Model = "Pivot", Size = "M", Certification = "Non homologuée", Cells = 50,
            FlatArea = 16.0f, ProjectedArea = 14.1f, FlatSpan = 8.9f, ProjectedSpan = 7.4f,
            RootChord = 2.1f, LineLength = 5.5f, TotalLineLength = 165f, CanopyMass = 3.8f, PtvMin = 65f, PtvMax = 90f,
            TrailingEdgeCurve = 0.22f,
            ClSlope = 3.4f, AlphaZero = -0.12f, AlphaStall = 0.30f, StallWidth = 0.03f, SeparationLag = 2.5f,
            Cd0 = 0.016f, OswaldE = 1.1f, Cm0 = -0.01f, HangPoint = 0.32f,
            BrakeTeRatio = 0.80f, FlapChord = 0.32f, FlapStallShift = 0.12f,
            SpeedbarACm = 12f,
            CollapseAlpha = -0.04f, ReinflateAlpha = 0.0f, ReinflateRate = 1.2f,
            AngularDamping = 0.3f,
            TargetTrimKmh = 44f, TargetTopKmh = 58f, TargetMinSink = 1.7f, TargetGlide = 7.2f,
        };

        // --- Gamme v25 : quatorze modèles de plus (fiches FICTIVES, ordres de grandeur des classes EN et du tableau
        // de docs/recherche/physique-reference.md § 2.2). Même dessin de fiche que ci-dessus ; la physique n'est pas modifiée.







        /// <summary>Brisa 16 (Nanard, parakite de pente) : soaring de pente en vent modéré, grande surface pour une mini,
        /// charge modeste. Finesse et chute entre la Soar et la Zéphyr. Calage : trim 40, accéléré 52, finesse 6,2, chute 1,9.</summary>
        public static WingSpec Brisa() => new WingSpec
        {
            BrakeAsymGain = 1f,   // réglée sur ses propres critères (voir Acro)
            BigEarsSpan = 0.12f,   // M2 : oreilles réduites (0,32 de la gamme = décrochage complet sur cette voile, banc : chute 9-12 m/s) ; la voile freine mais vole (Stalled = false, tailles S/M/L)
            StallForceTilt = 0.10f,   // E5 : force décrochée inclinée de 5,7° vers l'avant (profil épais réflexe) ; sans elle, parachutal stable en lâchant tout (banc : α 45°, chute 9,5 m/s)
            Brand = "Nanard", Model = "Brisa 16", Size = "M", Certification = "Hors EN", Cells = 54,
            FlatArea = 16.5f, ProjectedArea = 14.0f, FlatSpan = 8.9f, ProjectedSpan = 7.3f,
            RootChord = 2.2f, LineLength = 5.4f, TotalLineLength = 165f, CanopyMass = 3.6f, PtvMin = 65f, PtvMax = 100f,
            TrailingEdgeCurve = 0.20f,
            ClSlope = 3.0f, AlphaZero = -0.18f, AlphaStall = 0.28f, StallWidth = 0.025f, SeparationLag = 2f,
            Cd0 = 0.032f, OswaldE = 1.0f, Cm0 = -0.01f, HangPoint = 0.30f,
            BrakeTeRatio = 0.75f, FlapChord = 0.34f, FlapStallShift = 0.14f,
            SpeedbarACm = 14f,
            CollapseAlpha = -0.02f, ReinflateAlpha = 0.0f, ReinflateRate = 0.9f,
            AngularDamping = 0.3f,
            TargetTrimKmh = 40f, TargetTopKmh = 49f, TargetMinSink = 1.9f, TargetGlide = 6.2f,   // v25 : accéléré aligné sur le banc (48,4 km/h)
        };




        /// <summary>Prado 2 (Niko, EN-B de loisir, v28) : la suite de l'école, plus vive que l'École, plus douce que la Bios
        /// et plus grande. Allongement 5,2, amortissement moyen (la Tranquila amortit davantage). Calage : banc, 85 kg, 1 000 m.</summary>
        public static WingSpec Prado() => new WingSpec
        {
            Brand = "Niko", Model = "Prado 2", Size = "M", Certification = "EN-B", Cells = 49,
            FlatArea = 27.0f, ProjectedArea = 22.8f, FlatSpan = 11.9f, ProjectedSpan = 9.6f,
            RootChord = 2.7f, LineLength = 6.8f, TotalLineLength = 240f, CanopyMass = 4.6f, PtvMin = 70f, PtvMax = 100f,
            TrailingEdgeCurve = 0.25f,
            ClSlope = 3.5f, AlphaZero = -0.10f, AlphaStall = 0.31f, StallWidth = 0.04f, SeparationLag = 3.2f,
            Cd0 = 0.0120f, OswaldE = 1.2f, Cm0 = -0.01f, HangPoint = 0.30f,
            BrakeTeRatio = 0.74f, FlapChord = 0.30f, FlapStallShift = 0.12f,
            SpeedbarACm = 12f,
            CollapseAlpha = -0.05f, ReinflateAlpha = 0.0f, ReinflateRate = 1.8f,
            AngularDamping = 1.6f,
            TargetTrimKmh = 37f, TargetTopKmh = 49f, TargetMinSink = 1.10f, TargetGlide = 8.9f,
        };

        /// <summary>Randa 2 (Piej, EN-B légère, v28) : la voile de la randonnée et du Hike &amp; Fly qui va loin. Petite et
        /// légère (3,5 kg à la taille M, la plus légère du cursus EN-B) : elle se porte bien dans le sac et vole vif pour sa
        /// classe (trim 40, accéléré 51 : entre une Bios et une Cross, la traînée de profil EN-B la garde sous la Cross).
        /// Allongement 5,4. Calage : banc, 85 kg, 1 000 m.</summary>
        public static WingSpec Randa() => new WingSpec
        {
            Brand = "Piej", Model = "Randa 2", Size = "M", Certification = "EN-B", Cells = 52,
            FlatArea = 22.2f, ProjectedArea = 18.6f, FlatSpan = 11.0f, ProjectedSpan = 8.8f,
            RootChord = 2.4f, LineLength = 6.0f, TotalLineLength = 210f, CanopyMass = 3.5f, PtvMin = 65f, PtvMax = 90f,
            TrailingEdgeCurve = 0.23f,
            ClSlope = 3.5f, AlphaZero = -0.10f, AlphaStall = 0.31f, StallWidth = 0.035f, SeparationLag = 3f,
            Cd0 = 0.0160f, OswaldE = 1.15f, Cm0 = -0.01f, HangPoint = 0.31f,
            BrakeTeRatio = 0.76f, FlapChord = 0.31f, FlapStallShift = 0.12f,
            SpeedbarACm = 11.5f,
            CollapseAlpha = -0.04f, ReinflateAlpha = 0.0f, ReinflateRate = 1.3f,
            AngularDamping = 1.0f,
            TargetTrimKmh = 40f, TargetTopKmh = 51f, TargetMinSink = 1.39f, TargetGlide = 8.0f,
        };

        /// <summary>Zéphyr 22 (Nanard, parakite de vent faible, hors EN, v28) : la plus grande voile de la gamme Nanard, pour la
        /// pente en brise légère. Charge alaire la plus basse (décolle par peu de vent), vol le plus lent de la gamme, chute
        /// et finesse modestes (traînée de parakite). Calage : banc, 85 kg, 1 000 m.</summary>
        public static WingSpec Zephyr() => new WingSpec
        {
            BrakeAsymGain = 1f,   // réglée sur ses propres critères (voir Acro)
            BigEarsSpan = 0.12f,   // M2 : oreilles réduites (0,32 de la gamme = décrochage complet sur cette voile, banc : chute 9-12 m/s) ; la voile freine mais vole (Stalled = false, tailles S/M/L)
            StallForceTilt = 0.10f,   // E5 : force décrochée inclinée de 5,7° vers l'avant (profil épais réflexe) ; sans elle, parachutal stable en lâchant tout (banc : α 45°, chute 9,5 m/s)
            Brand = "Nanard", Model = "Zéphyr 22", Size = "M", Certification = "Hors EN", Cells = 56,
            FlatArea = 22.0f, ProjectedArea = 18.6f, FlatSpan = 10.5f, ProjectedSpan = 8.6f,
            RootChord = 2.4f, LineLength = 5.8f, TotalLineLength = 195f, CanopyMass = 4.1f, PtvMin = 60f, PtvMax = 95f,
            TrailingEdgeCurve = 0.20f,
            ClSlope = 3.0f, AlphaZero = -0.16f, AlphaStall = 0.27f, StallWidth = 0.025f, SeparationLag = 2f,
            Cd0 = 0.036f, OswaldE = 1.0f, Cm0 = -0.01f, HangPoint = 0.30f,
            BrakeTeRatio = 0.75f, FlapChord = 0.34f, FlapStallShift = 0.14f,
            SpeedbarACm = 14f,
            CollapseAlpha = -0.02f, ReinflateAlpha = 0.0f, ReinflateRate = 0.9f,
            AngularDamping = 0.35f,
            TargetTrimKmh = 35f, TargetTopKmh = 45f, TargetMinSink = 2.0f, TargetGlide = 6.0f,
        };

        /// <summary>Cometa 1 (Ch'Mick, voile de speedfly, non homologuée, v28 ; recalée en vraie speedwing au lot V33-SPEEDWING) :
        /// petite voile chargée (11,5 m² à plat), la plus rapide de la gamme. Finesse courte (4,4 au trim) comme une vraie voile
        /// de speed : profil épais et peu porteur (ClSlope 3,0), traînée de profil forte (Cd0 0,050 : entrées d'air larges,
        /// tissu et renforts lourds), calage piqué (−0,03 rad : trim rapide, réflexe), accélérateur long (18 cm de A).
        /// Avant (v28) : 12,7 m², trim 49, accéléré 68, finesse 6,3, chute mini 1,9 : un petit parapente, pas une speedwing.
        /// Course de frein courte (bord de fuite 0,45, inchangée) : sans elle, 30 % de frein part en spirale. Sous 11,5 m² à
        /// 85 kg, le virage à 30 % diverge en spirale dans le modèle (même marge que l'ancienne fiche). Calage : banc, 85 kg, 1 000 m.</summary>
        public static WingSpec Cometa() => new WingSpec
        {
            BrakeAsymGain = 1f,   // réglée sur ses propres critères (voir Acro)
            Brand = "Ch'Mick", Model = "Cometa 1", Size = "M", Certification = "Non homologuée", Cells = 44,
            // V33-SPEEDWING : 12,7 → 11,5 m² à plat (même allongement 4,98, longueurs à √k), ClSlope 3,3 → 3,0, Cd0 0,020 → 0,050,
            // calage 0,02 → −0,03 rad, accélérateur 14 → 18 cm. Frein (BrakeTeRatio 0,45) inchangé.
            FlatArea = 11.5f, ProjectedArea = 9.96f, FlatSpan = 7.57f, ProjectedSpan = 6.25f,
            RootChord = 1.87f, LineLength = 4.66f, TotalLineLength = 136f, CanopyMass = 3.2f, PtvMin = 60f, PtvMax = 85f,
            TrailingEdgeCurve = 0.22f,
            ClSlope = 3.0f, AlphaZero = -0.12f, AlphaStall = 0.31f, StallWidth = 0.03f, SeparationLag = 2.5f,
            Cd0 = 0.050f, OswaldE = 1.05f, Cm0 = -0.01f, HangPoint = 0.32f, Rigging = -0.03f,
            BrakeTeRatio = 0.45f, FlapChord = 0.32f, FlapStallShift = 0.12f,
            SpeedbarACm = 18f,
            CollapseAlpha = -0.04f, ReinflateAlpha = 0.0f, ReinflateRate = 1.0f,
            AngularDamping = 0.6f,
            TargetTrimKmh = 54f, TargetTopKmh = 73f, TargetMinSink = 2.7f, TargetGlide = 4.4f,
        };

        /// <summary>Vortex 3 (Ch'Mick, voltige d'initiation, non homologuée) : plus stable et plus porteuse que l'Acro,
        /// pour apprendre les figures simples. Calage : trim 40, accéléré 52, finesse 7,5, chute mini 1,4 m/s.</summary>
        public static WingSpec Vortex() => new WingSpec
        {
            AcroSet = AcroFigures.All,   // chantier 9 : régimes de voltige (looping, SAT, hélicoptère, infinity), AcroRegime
            BrakeAsymGain = 1f,   // réglée sur ses propres critères (voir Acro)
            BigEarsSpan = 0.18f,   // M2 : oreilles réduites (0,32 de la gamme = décrochage complet sur cette voile, banc : chute 9-12 m/s) ; la voile freine mais vole (Stalled = false, tailles S/M/L)
            Brand = "Ch'Mick", Model = "Vortex 3", Size = "M", Certification = "Non homologuée", Cells = 46,
            FlatArea = 21.0f, ProjectedArea = 18.0f, FlatSpan = 10.3f, ProjectedSpan = 8.4f,
            RootChord = 2.3f, LineLength = 6.0f, TotalLineLength = 200f, CanopyMass = 4.0f, PtvMin = 60f, PtvMax = 95f,
            TrailingEdgeCurve = 0.22f,
            ClSlope = 3.4f, AlphaZero = -0.114f, AlphaStall = 0.30f, StallWidth = 0.03f, SeparationLag = 2.5f,
            Cd0 = 0.0135f, OswaldE = 1.1f, Cm0 = -0.01f, HangPoint = 0.32f,
            BrakeTeRatio = 0.80f, FlapChord = 0.32f, FlapStallShift = 0.12f,
            SpeedbarACm = 12f,
            CollapseAlpha = -0.04f, ReinflateAlpha = 0.0f, ReinflateRate = 1.3f,
            AngularDamping = 0.8f,
            TargetTrimKmh = 40f, TargetTopKmh = 52f, TargetMinSink = 1.4f, TargetGlide = 7.5f,
        };



        // --- Gamme v27 : six nouveaux modèles (styles et physiques contrastés, calibrés en soufflerie, tests
        // sim-tests/SoufflerieTests.cs). Fiches FICTIVES, ordres de grandeur des classes EN et des parakites.

        /// <summary>Zenith 2 (Niko, EN-B sportive de progression) : la marche au-dessus de la Bio — plus fine et plus
        /// rapide, encore pardonnable. Entre la Bio et la Cross. Calage (soufflerie, 85 kg) : trim 39, accéléré 51,5, finesse 9,1, chute mini 1,08.</summary>
        public static WingSpec Zenith() => new WingSpec
        {
            Brand = "Niko", Model = "Zenith 2", Size = "M", Certification = "EN-B", Cells = 57,
            FlatArea = 24.5f, ProjectedArea = 20.3f, FlatSpan = 11.9f, ProjectedSpan = 9.5f,
            RootChord = 2.55f, LineLength = 6.9f, TotalLineLength = 240f, CanopyMass = 4.4f, PtvMin = 70f, PtvMax = 100f,
            TrailingEdgeCurve = 0.22f,
            ClSlope = 3.55f, AlphaZero = -0.10f, AlphaStall = 0.32f, StallWidth = 0.03f, SeparationLag = 3f,
            Cd0 = 0.011f, OswaldE = 1.2f, Cm0 = -0.01f, HangPoint = 0.32f,
            BrakeTeRatio = 0.76f, FlapChord = 0.31f, FlapStallShift = 0.13f,
            SpeedbarACm = 12.5f,
            CollapseAlpha = -0.05f, ReinflateAlpha = 0.0f, ReinflateRate = 1.6f,
            AngularDamping = 1.4f,
            TargetTrimKmh = 39f, TargetTopKmh = 51.5f, TargetMinSink = 1.08f, TargetGlide = 9.1f,
        };

        /// <summary>Duo 40 (Niko, EN-B biplace) : grande surface, charge alaire faible même à deux, lente et très
        /// amortie. Vol sérène à deux : la plus lente et la plus douce de la gamme. Calage (PTV 85, seul au banc) :
        /// trim 29, accéléré 34, finesse 8,8, chute mini 0,90 (soufflerie, 85 kg).</summary>
        public static WingSpec Duo() => new WingSpec
        {
            Brand = "Niko", Model = "Duo 40", Size = "M", Certification = "EN-B", Cells = 62,
            FlatArea = 39.5f, ProjectedArea = 32.8f, FlatSpan = 13.6f, ProjectedSpan = 10.9f,
            RootChord = 3.30f, LineLength = 7.6f, TotalLineLength = 300f, CanopyMass = 5.3f, PtvMin = 120f, PtvMax = 220f,
            TrailingEdgeCurve = 0.26f,
            ClSlope = 3.5f, AlphaZero = -0.11f, AlphaStall = 0.34f, StallWidth = 0.05f, SeparationLag = 3.5f,
            Cd0 = 0.020f, OswaldE = 1.2f, Cm0 = -0.01f, HangPoint = 0.30f,
            BrakeTeRatio = 0.70f, FlapChord = 0.28f, FlapStallShift = 0.10f,
            SpeedbarACm = 12f,
            CollapseAlpha = -0.07f, ReinflateAlpha = 0.0f, ReinflateRate = 2.0f,
            AngularDamping = 2.4f,
            TargetTrimKmh = 29f, TargetTopKmh = 34f, TargetMinSink = 0.90f, TargetGlide = 8.8f,
        };

        /// <summary>Alizé 4 (Piej, EN-B légère de randonnée) : Hike & Fly — 3,5 kg, se gonfle au moindre souffle,
        /// plus fine que la Bio sans la vivacité d'une EN-C. Calage (soufflerie, 85 kg) : trim 40,5, accéléré 53, finesse 9,0, chute mini 1,10.</summary>
        public static WingSpec Alize() => new WingSpec
        {
            Brand = "Piej", Model = "Alizé 4", Size = "M", Certification = "EN-B", Cells = 58,
            FlatArea = 23.5f, ProjectedArea = 19.4f, FlatSpan = 11.9f, ProjectedSpan = 9.4f,
            RootChord = 2.45f, LineLength = 6.9f, TotalLineLength = 235f, CanopyMass = 3.5f, PtvMin = 65f, PtvMax = 95f,
            TrailingEdgeCurve = 0.22f,
            ClSlope = 3.55f, AlphaZero = -0.10f, AlphaStall = 0.32f, StallWidth = 0.035f, SeparationLag = 3f,
            Cd0 = 0.0105f, OswaldE = 1.2f, Cm0 = -0.01f, HangPoint = 0.32f,
            BrakeTeRatio = 0.76f, FlapChord = 0.30f, FlapStallShift = 0.12f,
            SpeedbarACm = 12f,
            CollapseAlpha = -0.05f, ReinflateAlpha = 0.0f, ReinflateRate = 1.5f,
            AngularDamping = 1.6f,
            TargetTrimKmh = 40.5f, TargetTopKmh = 53f, TargetMinSink = 1.10f, TargetGlide = 9.0f,
        };

        /// <summary>Borée 2 (Piej, EN-D bi-lignes de compétition) : allongement 7,4, deux rangées de suspentes,
        /// traînée de profil la plus basse de la gamme, accéléré le plus élevé. La plus fine et la plus exigeante.
        /// Calage (soufflerie, 85 kg) : trim 42,5, accéléré 59,5, finesse 10,0, chute mini 1,00.</summary>
        public static WingSpec Boree() => new WingSpec
        {
            Brand = "Piej", Model = "Borée 2", Size = "M", Certification = "EN-D", Cells = 78,
            FlatArea = 22.0f, ProjectedArea = 18.4f, FlatSpan = 12.8f, ProjectedSpan = 10.3f,
            RootChord = 2.25f, LineLength = 7.3f, TotalLineLength = 235f, CanopyMass = 4.3f, PtvMin = 70f, PtvMax = 100f,
            TrailingEdgeCurve = 0.18f,
            ClSlope = 3.75f, AlphaZero = -0.09f, AlphaStall = 0.29f, StallWidth = 0.025f, SeparationLag = 3.0f,
            Cd0 = 0.0060f, OswaldE = 1.3f, Cm0 = -0.01f, HangPoint = 0.36f,
            BrakeTeRatio = 0.85f, FlapChord = 0.33f, FlapStallShift = 0.15f,
            SpeedbarACm = 11f,
            CollapseAlpha = -0.04f, ReinflateAlpha = 0.0f, ReinflateRate = 0.8f,
            AngularDamping = 0.3f,
            TargetTrimKmh = 42.5f, TargetTopKmh = 59.5f, TargetMinSink = 1.00f, TargetGlide = 10.0f,
        };

        /// <summary>Sprint 11 (Nanard, parakite de vitesse) : 11 m², la plus rapide et la plus chargée de la gamme,
        /// décollage de pente fort uniquement ; chute forte, virage vif mais freins doux (couplage bord de fuite
        /// réduit : à 30 % elle tourne sans partir en spirale). Calage : trim 48, accéléré 61,
        /// finesse 5,0, chute mini 2,4 (soufflerie, 85 kg).</summary>
        public static WingSpec Sprint() => new WingSpec
        {
            BrakeAsymGain = 1f,   // réglée sur ses propres critères (voir Acro)
            BigEarsSpan = 0.12f,   // M2 : oreilles réduites (0,32 de la gamme = décrochage complet sur cette voile, banc : chute 9-12 m/s) ; la voile freine mais vole (Stalled = false, tailles S/M/L)
            StallForceTilt = 0.10f,   // E5 : force décrochée inclinée de 5,7° vers l'avant (profil épais réflexe) ; sans elle, parachutal stable en lâchant tout (banc : α 45°, chute 9,5 m/s)
            Brand = "Nanard", Model = "Sprint 11", Size = "M", Certification = "Hors EN", Cells = 46,
            FlatArea = 11.0f, ProjectedArea = 10.0f, FlatSpan = 6.9f, ProjectedSpan = 5.9f,
            RootChord = 1.9f, LineLength = 4.4f, TotalLineLength = 120f, CanopyMass = 2.9f, PtvMin = 65f, PtvMax = 95f,
            TrailingEdgeCurve = 0.20f,
            ClSlope = 3.0f, AlphaZero = -0.15f, AlphaStall = 0.28f, StallWidth = 0.025f, SeparationLag = 2f,
            Cd0 = 0.044f, OswaldE = 1.0f, Cm0 = -0.01f,
            BrakeTeRatio = 0.50f, FlapChord = 0.34f, FlapStallShift = 0.14f,
            SpeedbarACm = 14f,
            CollapseAlpha = -0.02f, ReinflateAlpha = 0.0f, ReinflateRate = 0.9f,
            AngularDamping = 0.2f,
            TargetTrimKmh = 48f, TargetTopKmh = 61f, TargetMinSink = 2.40f, TargetGlide = 5.0f,
        };

        /// <summary>Épure 2 (Ch'Mick, EN-C Hike & Fly) : 2,8 kg — la plus légère de la gamme ; monte à pied
        /// partout et reste précise en thermique. Finesse proche de la Cross, un cran plus vive. Calage (soufflerie, 85 kg) : trim 41,5,
        /// accéléré 55, finesse 9,2, chute mini 1,14.</summary>
        public static WingSpec Epure() => new WingSpec
        {
            Brand = "Ch'Mick", Model = "Épure 2", Size = "M", Certification = "EN-C", Cells = 64,
            FlatArea = 21.5f, ProjectedArea = 17.8f, FlatSpan = 11.6f, ProjectedSpan = 9.2f,
            RootChord = 2.35f, LineLength = 7.0f, TotalLineLength = 225f, CanopyMass = 2.8f, PtvMin = 65f, PtvMax = 95f,
            TrailingEdgeCurve = 0.20f,
            ClSlope = 3.6f, AlphaZero = -0.10f, AlphaStall = 0.31f, StallWidth = 0.03f, SeparationLag = 3f,
            Cd0 = 0.0090f, OswaldE = 1.2f, Cm0 = -0.01f, HangPoint = 0.34f,
            BrakeTeRatio = 0.80f, FlapChord = 0.32f, FlapStallShift = 0.14f,
            SpeedbarACm = 11.5f,
            CollapseAlpha = -0.03f, ReinflateAlpha = 0.0f, ReinflateRate = 1.0f,
            BrakeAsymGain = 1f,   // réglée sur ses propres critères (voir Acro)
            AngularDamping = 0.6f,
            TargetTrimKmh = 41.5f, TargetTopKmh = 55f, TargetMinSink = 1.14f, TargetGlide = 9.2f,
        };

        /// <summary>Volta 13 (Nanard, parakite de précision, hors EN) : le pendant agile du Sprint — moins rapide,
        /// moins chargée, mais le virage le plus court des parakites et une course de frein franche : slalom entre les
        /// reliefs et pose au mètre. Fiche : Jester 13 / Dune 14 (ordre de grandeur). Calage (soufflerie, 85 kg) :
        /// trim 43,5, accéléré 53,5, finesse 5,6, chute mini 2,0.</summary>
        public static WingSpec Volta() => new WingSpec
        {
            BrakeAsymGain = 1f,   // réglée sur ses propres critères (voir Acro)
            BigEarsSpan = 0.12f,   // M2 : oreilles réduites (0,32 de la gamme = décrochage complet sur cette voile, banc : chute 9-12 m/s) ; la voile freine mais vole (Stalled = false, tailles S/M/L)
            StallForceTilt = 0.10f,   // E5 : force décrochée inclinée de 5,7° vers l'avant (profil épais réflexe) ; sans elle, parachutal stable en lâchant tout (banc : α 45°, chute 9,5 m/s)
            Brand = "Nanard", Model = "Volta 13", Size = "M", Certification = "Hors EN", Cells = 48,
            FlatArea = 13.0f, ProjectedArea = 11.7f, FlatSpan = 7.55f, ProjectedSpan = 6.4f,
            RootChord = 2.0f, LineLength = 4.7f, TotalLineLength = 135f, CanopyMass = 3.1f, PtvMin = 65f, PtvMax = 100f,
            TrailingEdgeCurve = 0.20f,
            ClSlope = 3.0f, AlphaZero = -0.17f, AlphaStall = 0.27f, StallWidth = 0.025f, SeparationLag = 2f,
            Cd0 = 0.036f, OswaldE = 1.0f, Cm0 = -0.01f, HangPoint = 0.30f,
            BrakeTeRatio = 0.75f, FlapChord = 0.34f, FlapStallShift = 0.14f,
            SpeedbarACm = 12.5f,
            CollapseAlpha = -0.02f, ReinflateAlpha = 0.0f, ReinflateRate = 0.9f,
            AngularDamping = 0.25f,
            TargetTrimKmh = 43.5f, TargetTopKmh = 53.5f, TargetMinSink = 2.0f, TargetGlide = 5.6f,
        };

        /// <summary>Javelot 2 (Ch'Mick, EN-D bi-lignes de compétition) : la première voile de la gamme à voler avec un
        /// relief aéroélastique (AeroelasticRelief 0,35, § 15.21) — les caissons extérieurs se tordent et rendent
        /// l'excès d'incidence au centre, la voile encaisse mieux l'accélérateur et les ascendingents irréguliers.
        /// Allongement 7,5, profil le plus fin de la gamme. Calage (soufflerie, 85 kg) : trim 42,5, accéléré 58,
        /// finesse 10,4, chute mini 0,97.</summary>
        public static WingSpec Javelot() => new WingSpec
        {
            Brand = "Ch'Mick", Model = "Javelot 2", Size = "M", Certification = "EN-D", Cells = 80,
            FlatArea = 21.0f, ProjectedArea = 17.6f, FlatSpan = 12.55f, ProjectedSpan = 10.1f,
            RootChord = 2.2f, LineLength = 7.25f, TotalLineLength = 230f, CanopyMass = 4.0f, PtvMin = 70f, PtvMax = 100f,
            TrailingEdgeCurve = 0.18f,
            ClSlope = 3.8f, AlphaZero = -0.098f, AlphaStall = 0.285f, StallWidth = 0.025f, SeparationLag = 3.0f,
            Cd0 = 0.0050f, OswaldE = 1.40f, Cm0 = -0.01f, HangPoint = 0.36f,
            BrakeTeRatio = 0.85f, FlapChord = 0.33f, FlapStallShift = 0.15f,
            SpeedbarACm = 10f,
            CollapseAlpha = -0.04f, ReinflateAlpha = 0.0f, ReinflateRate = 0.8f,
            AeroelasticRelief = 0.35f,
            BrakeAsymGain = 1f,   // réglée sur ses propres critères (voir Acro)
            AngularDamping = 0.3f,
            TargetTrimKmh = 42.5f, TargetTopKmh = 58f, TargetMinSink = 0.97f, TargetGlide = 10.4f,
        };


        /// <summary>Copie à une autre taille : surface et masse proportionnelles au facteur k, longueurs à √k (même
        /// allongement, même profil), PTV proportionnel à la surface. La simulation la modifie : une copie neuve.</summary>
        public WingSpec Resized(string size, float k)
        {
            var s = (WingSpec)MemberwiseClone();
            float r = System.MathF.Sqrt(k);
            s.Size = size;
            s.FlatArea *= k; s.ProjectedArea *= k;
            s.FlatSpan *= r; s.ProjectedSpan *= r; s.RootChord *= r; s.LineLength *= r;
            s.TotalLineLength *= k * r; s.CanopyMass *= k;
            s.PtvMin *= k; s.PtvMax *= k;
            return s;
        }

        /// <summary>Voile par défaut (la Niko Bio S, PTV 85 kg au milieu de sa plage).</summary>
        public static WingSpec Default() => BiosS();

        static WingSpec Bios(string size, float flat, float proj, float span, float projSpan,
                             float chord, float lines, float totalLines, float mass, float ptvMin, float ptvMax)
        {
            return new WingSpec
            {
                Brand = "Niko", Model = "Bio", Size = size, Certification = "EN-B", Cells = 49,
                FlatArea = flat, ProjectedArea = proj, FlatSpan = span, ProjectedSpan = projSpan,
                RootChord = chord, LineLength = lines, TotalLineLength = totalLines, CanopyMass = mass,
                PtvMin = ptvMin, PtvMax = ptvMax,
            };
        }

        public string DisplayName() => $"{Brand} {Model} {Size}";

        public float MeanChord() => FlatArea / FlatSpan;

        public float FlatAspectRatio() => FlatSpan * FlatSpan / FlatArea;

        /// <summary>Coefficient de traînée induite k (Cd_i = k·Cl²).</summary>
        public float InducedK() => 1f / (System.MathF.PI * OswaldE * FlatAspectRatio());

        /// <summary>Course de main (cm) au décrochage symétrique, mesurée par le banc
        /// (critère P13) ; valeur indicative pour l'interface.</summary>
        public float PtvMid() => 0.5f * (PtvMin + PtvMax);
    }
}
