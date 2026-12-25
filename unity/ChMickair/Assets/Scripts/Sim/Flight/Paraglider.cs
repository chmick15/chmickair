using System;
using System.Numerics;

// Modèle de vol du parapente, v2 (simulation pure, pas fixe, déterministe).
// Dossier de référence : docs/recherche/physique-reference.md, chapitre 15
// « Modèle de vol v2 » (équations, constantes et sources).
//
// DEUX CORPS RIGIDES reliés par le suspentage :
//   - la VOILE : 16 panneaux répartis sur l'arc (49 caissons de la Bios) ;
//     chacun calcule son incidence au ¾ de corde (règle de Pistolesi :
//     amortissement de tangage) avec la vitesse locale (translation +
//     rotation + vent), et reçoit sa force au ¼ de corde ;
//     masse apparente ANISOTROPE (Lissaman & Brown 1993) ;
//   - le PILOTE dans sa sellette : poids, traînée, déplacement latéral (sellette).
// Le SUSPENTAGE = 12 contraintes de distance UNILATÉRALES (rangées A, B, C,
// 2 groupes par demi-aile) + 2 suspentes de frein qui ne prennent la charge
// que freins très enfoncés. Les longueurs sont RÉELLES : l'accélérateur
// raccourcit les A (15 cm) et les B, les élévateurs arrière les C, le
// décrochage aux B les B. Une suspente tire mais ne pousse pas : en fermeture
// frontale, elle se détend et le pilote tombe réellement sous la voile.
//
// Intégration XPBD (Müller et al. 2020), 5 sous-pas par tick de 1/120 s.
// Plus aucun amortissement « forfaitaire » : le balancement est amorti par la
// traînée du pilote et des suspentes et par l'incidence au ¾ de corde.
//
// Repère : x droite, y haut, −z avant. Cap 0 = nord (−z).
namespace ChMickair.Sim
{
    public sealed class Paraglider
    {
        public const int Substeps = 5;
        /// <summary>Régime de voltige (looping, SAT, hélicoptère, infinity) : inactif hors des voiles de voltige (WingSpec.Acro).</summary>
        public readonly AcroRegime Acro = new AcroRegime();
        /// <summary>Détection des figures (wing over, looping, spirale, SAT, hélicoptère, infinity), G lissé, pics : pure mesure.</summary>
        public readonly AcroDetect AcroDetect = new AcroDetect();
        public const int Panels = 16;
        public const float G = 9.81f;
        public const float OriginRecenter = 0.5f;   // Recentrage de l'origine flottante (m)
        /// <summary>Déplacement latéral maximal des mousquetons par la sellette (m) [E] (Heatwole 0,15 ; 0,15-0,20).</summary>
        public const float WeightShiftM = 0.20f;
        public const float BrakeRate = 2.5f;          // courses de frein par seconde (main : ~0,4 s)
        public const float SpeedbarRate = 1.0f;       // course d'accélérateur par seconde en poussant (~1 s)
        public const float SpeedbarReleaseRate = 3.4f; // en relâchant (~0,3 s)
        public const float RiserRate = 1.5f;          // élévateurs arrière (courses/s)
        public const float ShiftRate = 1.6f;          // sellette : bascule complète d'un côté en ~0,6 s
        public const float EarsRate = 1.0f;           // oreilles : ~1 s pour tirer les A'
        public const float BStallRate = 0.8f;         // B : ~1,2 s pour tirer, relâché rapide
        public const float FoldDurationS = 15f;       // pliage de la voile (accélérable)
        public const float SpreadDurationS = 8f;      // étalage de la voile
        public const float FoldFastFactor = 2.5f;
        public const float PilotSphereRadius = 0.45f; // capsule pilote (m)
        public const float CanopySphereRadius = 0.25f;
        /// <summary>Angle de gonflage (rad) à partir duquel la voile passe en physique complète (≈ 80°, au-dessus de la tête).</summary>
        public const float OverheadAngle = 1.40f;
        /// <summary>Accélération (rad/s²) de la traction des A, à pleine course et sans vent.</summary>
        public const float PullAcc = 1.6f;
        // Toucher, redécollage, posé (§ 15.14) :
        /// <summary>Vitesse air (m/s) minimale, au toucher des pieds, pour courir et redécoller (voile encore portante).</summary>
        public const float RelaunchMinAirspeed = 6f;
        /// <summary>Pente minimale (tangente) pour un redécollage sans vent : ~4,6°.</summary>
        public const float RelaunchSlope = 0.08f;
        /// <summary>Vent horizontal minimal (m/s) au centre de la voile pour un redécollage sans pente.</summary>
        public const float RelaunchWind = 2f;
        /// <summary>Vitesse air (m/s) sous laquelle, au sol sans course, la voile n'est plus portée.</summary>
        public const float SlackAirspeed = 3f;
        /// <summary>Délai (s) au sol sans course ni portance avant que la voile retombe.</summary>
        public const float SlackTimeS = 1.5f;
        /// <summary>Vitesse d'affaissement des caissons (1/s) : l'air sort en ~0,7 s (calage 2-4 s, § 15.14).</summary>
        public const float DeflateRate = 1.5f;
        /// <summary>Traînée du tissu replié pendant l'affaissement (× CollapsedDrag) : bouts rabattus le long des suspentes.</summary>
        public const float SettleFoldDrag = 2f;
        /// <summary>Part fermée à partir de laquelle la voile est couchée…</summary>
        public const float CanopyDownFraction = 0.85f;
        /// <summary>…et sa vitesse (m/s) sous laquelle elle est immobile.</summary>
        public const float CanopyDownSpeed = 0.5f;
        /// <summary>Délai de sécurité (s) de l'affaissement : au-delà, la voile est réputée couchée.</summary>
        public const float SettleMaxS = 6f;
        /// <summary>Voile couchée et immobile pendant ce délai (s) : le posé est acquis (pas au premier choc).</summary>
        public const float CouchedHoldS = 0.3f;
        /// <summary>Glissade violente des pieds (m/s horizontal, au toucher) : crash du pilote.</summary>
        public const float ViolentHorizontal = 12f;
        /// <summary>|normale · vertical| à partir de laquelle la voile est couchée (≈ 60°). En dessous, elle est debout.</summary>
        public const float LyingMinUp = 0.5f;
        /// <summary>Constante de temps (s) du couchage de la voile tombée sur le sol (rendu cinématique après fermeture).</summary>
        public const float LayTimeS = 0.25f;
        /// <summary>Remise de la voile au sol : durée (s) de traction d'un frein pour la tourner dans le bon sens.</summary>
        public const float RightingS = 3f;
        /// <summary>v27 : frein relâché en pleine remise, la progression redescend à 0 en RightingDecayS (s) au lieu de revenir
        /// d'un coup ; reprendre le frein la fait remonter à partir de là (affichage de progression, PlayHud).</summary>
        public const float RightingDecayS = 4f;
        /// <summary>Vent horizontal (m/s) en dessous duquel le sens de la voile au sol n'a pas de référence.</summary>
        public const float RightingWindMin = 1f;
        /// <summary>Pilote tombé au sol : décélération de la glissade (m/s²), roulé-boulé freiné.</summary>
        public const float CrashDecel = 7f;
        /// <summary>Pilote tombé : passage debout → couché au sol (s).</summary>
        public const float CrashLieS = 1f;
        /// <summary>Pilote tombé : vitesse (m/s) sous laquelle il est immobile.</summary>
        public const float AtRestSpeed = 0.05f;
        /// <summary>v26 : après un crash, le pilote immobile et la voile affalée se relèvent seuls au bout de ce délai (s),
        /// sans étape à valider (le menu « Au sol » ne propose plus « Se relever »).</summary>
        public const float CrashAutoStandS = 1f;
        /// <summary>Amortissement de rotation de la voile au sol (1/s) : frottement du tissu sur le relief (ApplyForces).</summary>
        public const float GroundSpinDamping = 12f;
        public const float GroundFriction = 0.6f;          // μ du frottement des pieds (course, latéral)
        /// <summary>Tolérance (m) du contact des pieds : la semelle reste au sol quand le pilote se cabre ou se penche
        /// (sous l'effet des suspentes tirées vers l'arrière, ~8°). Avec 2 cm, un léger cabré décollait les pieds, la
        /// course (poussée des pieds) s'arrêtait et le pilote était tiré en arrière au décollage.</summary>
        public const float FootContactM = 0.06f;
        public const float LateralGroundDamping = 30f;     // 1/s : pente du frottement avant le plafond μ·m·g

        /// <summary>Retire de la force `f` sa composante contre le vent relatif `w` (f·ŵ &lt; 0) : une force ne pousse pas
        /// le tissu contre l'air qui le traverse.</summary>
        static Vector3 NoInjection(Vector3 f, Vector3 w)
        {
            float wl = w.Length();
            if (wl < 1e-3f) return f;
            var u = w / wl;
            float fu = Vector3.Dot(f, u);
            return fu < 0f ? f - u * fu : f;
        }
        float FlareHeight() => HeightAboveGround();
        /// <summary>Hauteur (m) du pilote au-dessus du sol sous laquelle l'arrondi freine la voile.</summary>
        public const float FlareHeightM = 2.5f;
        /// <summary>Surface de traînée de l'arrondi à plein frein (m²), traînée ∝ commande² (§ 15.19).</summary>
        public const float FlareCdA = 4f;
        /// <summary>Surcroît de coefficient de portance à plein frein pendant l'arrondi (§ 15.19).</summary>
        public const float FlareDeltaCl = 0.8f;
        /// <summary>Amortissement du balancement pilote–voile à l'arrondi (N/(m/s), perpendiculaire aux suspentes), sous FlareHeightM.</summary>
        public const float FlarePendulumDamping = 225f;
        // Posé (retour client v14, v26 « posé dur = réussi ») : bon posé = pieds au sol, vitesse verticale ≤ FallVz, dérive
        // latérale ≤ FallLateral, vitesse sol alignée ≤ FallAlignedSpeed, face au vent. Au-delà de ces seuils, le posé est
        // dur mais réussi (BeginSettling, conseil EVENT_HARD_LANDING), sauf au-delà de ViolentVz (5 m/s vertical) ou de
        // ViolentHorizontal (12 m/s de glissade) : crash, le pilote tombe (EVENT_CRASH).
        /// <summary>Vitesse verticale (m/s) au toucher au-delà de laquelle le pilote tombe.</summary>
        public const float FallVz = 2.5f;
        /// <summary>Dérive latérale (m/s, perpendiculaire au cap du pilote) au toucher au-delà de laquelle il tombe.</summary>
        public const float FallLateral = 2f;
        /// <summary>Vitesse sol alignée sur le cap (m/s) au toucher au-delà de laquelle le pilote tombe (≤ 6 m/s avec course : debout).</summary>
        public const float FallAlignedSpeed = 7f;
        /// <summary>v26 (choix client « posé dur = réussi ») : seul un impact vraiment violent est un écrasement. Au toucher,
        /// vitesse verticale au-delà de cette valeur (m/s) : le pilote s'écrase. Entre FallVz et cette valeur : posé un peu dur, réussi.</summary>
        public const float ViolentVz = 5f;
        // Approche finale (retour client v14, posé / crash) : sous ApproachHeightM, voile ouverte (CollapsedFraction <
        // ApproachMaxClosed), le pilote se redresse (jambes sorties) et l'approche est « détectée » si la descente, la
        // dérive et la vitesse sol sont dans les limites du bon posé. Un toucher sans approche détectée n'est plus un crash
        // (v26) : posé réussi avec le conseil ; seul le toucher violent (ViolentVz) écrase le pilote.
        /// <summary>Hauteur (m) sous laquelle l'approche finale est évaluée et le pilote se redresse.</summary>
        public const float ApproachHeightM = 3f;
        /// <summary>Au-dessus de cette hauteur (m), l'approche précédente est oubliée.</summary>
        public const float ApproachLeaveM = 4f;
        /// <summary>Part fermée (0..1) à partir de laquelle la voile n'est plus ouverte : l'approche est refusée.</summary>
        public const float ApproachMaxClosed = 0.25f;
        // Décollage (retour client v14) : gonflage, course et premiers mètres (vol sous TakeoffClimbM depuis moins de
        // TakeoffClimbS) forment la phase de décollage : pas de fermeture spontanée (turbulence), pas de message de fermeture.
        /// <summary>Hauteur (m) jusqu'à laquelle le décollage dure (vol depuis le décollage).</summary>
        public const float TakeoffClimbM = 5f;
        /// <summary>Durée (s) du décollage en vol, depuis le passage à l'état de vol.</summary>
        public const float TakeoffClimbS = 6f;
        /// <summary>Course équivalente (s, à pleine course) sous laquelle un décollage raté conseille de courir plus longtemps.</summary>
        public const float LaunchRunS = 3f;
        /// <summary>Vent de face (m/s) au-delà duquel un décollage raté dit que le vent est trop fort.</summary>
        public const float LaunchStrongHeadMs = 10f;
        /// <summary>Dérive de la voile (°) au-delà de laquelle un décollage raté conseille de se mettre face au vent.</summary>
        public const float LaunchFaceDeg = 30f;
        /// <summary>Vent de face (m/s) sous lequel un décollage raté sur terrain plat dit que le vent est trop faible : le seuil
        /// unique du décollage libre (LaunchSite.FlatWindMs), pour que le conseil et le verdict du sol disent la même chose.</summary>
        public const float LaunchWeakHeadMs = LaunchSite.FlatWindMs;
        // Gonflage (retour client v14) : la voile passe au-dessus de la tête (OverheadAngle) seulement si elle ne monte
        // plus vite que InflationZenithRate (sinon le pilote doit tempérer aux freins) ; au-delà de InflationFrontAngle,
        // elle est passée devant et s'effondre sur le sol.
        /// <summary>Vitesse angulaire (rad/s) maximale au zénith pour que la voile soit reprise par le pilote.</summary>
        public const float InflationZenithRate = 1.2f;
        /// <summary>Angle (rad, ≈ 110°) à partir duquel la voile est passée devant (fermeture frontale au sol).</summary>
        public const float InflationFrontAngle = 1.9f;
        /// <summary>Vitesse air (m/s) à laquelle la pression de la voile est pleine (gonflage, puis affaissement).</summary>
        public const float PressureFullSpeed = 4f;
        /// <summary>Temps (s) de remplissage et de vidange des caissons pendant le gonflage (inertie de l'air).</summary>
        public const float PressureRiseS = 0.25f, PressureFallS = 0.5f;

        /// <summary>États du parapente. Settling : pieds au sol, voile qui retombe après le toucher (physique active,
        /// rangement refusé) ; Landed : posé, voile couchée, rangement permis (physique figée).</summary>
        /// <summary>État du parapente. Rescue (v19) : secours ouvert, voile principale neutralisée (RescueChute).</summary>
        public enum State { Inflating, Ground, Flying, Landed, Crashed, Aborted, InTree, Settling, Rescue }
        public enum WingStowage { Spread, Folding, Packed, Spreading }
        public enum LineRow { A, B, C, Brake }
        public enum HandsTask { Brakes, BigEars, BStall, RearRisers }
        /// <summary>Technique de décollage : dos voile (le pilote avance, la voile se lève derrière
        /// lui) ou face voile (il recule, la voile se lève devant lui).</summary>
        public enum LaunchStyle { Back, Face }

        /// <summary>Pose rigide (rotation + origine).</summary>
        public readonly struct Pose
        {
            public readonly Quaternion Rotation;
            public readonly Vector3 Origin;
            public Pose(Quaternion rotation, Vector3 origin) { Rotation = rotation; Origin = origin; }
            public Vector3 Apply(Vector3 p) => Vector3.Transform(p, Rotation) + Origin;
        }

        /// <summary>Suspente (groupe de suspentes d'une rangée) : point pilote (local),
        /// point voile (local), longueur de repos, rangée, côté (−1 gauche, +1 droite).</summary>
        public sealed class Line
        {
            public Vector3 PilotPoint;
            public Vector3 CanopyPoint;
            public float RestLength;
            public LineRow Row;
            public int Side;
            public float Tension;          // N (dernier sous-pas)
            public bool IsA => Row == LineRow.A;
        }

        /// <summary>État du pilote pour l'animation (lecture seule, mis à jour à chaque tick).</summary>
        public struct PilotPose
        {
            public float HarnessShift;      // −1 gauche … +1 droite (position réelle)
            public float HipShiftM;         // déport latéral des mousquetons (m)
            public float TorsoLeanDeg;      // buste par rapport à la sellette (+ = vers la droite)
            public float HandLeftCm;        // course de la main gauche depuis « bras hauts » (cm)
            public float HandRightCm;
            public HandsTask Hands;         // ce que tiennent les mains
            public float LegExtension;      // 0 = jambes pliées (~90°) … 1 = tendues (accélérateur à fond)
            public float FootTravelCm;      // course du pied sur le barreau (cm)
            public float KneeAngleDeg;      // angle du genou (90 plié → 175 tendu)
            public float HarnessRollDeg;    // inclinaison de la sellette (monde, + = droite basse)
            public float HarnessPitchDeg;   // tangage de la sellette (monde, + = cabré / couché)
            public float LoadFactor;        // accéléromètre au pilote (G)
            public float BrakeForceLeftN;   // effort dans la suspente de frein (si tendue)
            public float BrakeForceRightN;
            public bool Standing;           // au sol, debout
            public bool Lying;              // crash : pilote couché au sol
            public float LyingFraction;     // 0 debout … 1 couché (passage en CrashLieS)
        }

        public event Action<State> StateChanged;

        public readonly WingSpec Spec;
        public Atmosphere Atmosphere;
        public Heightfield Hf;
        public float LakeLevel = -1000f;
        /// <summary>Obstacles du monde (maisons, arbres, câbles…), partagés avec la marche.</summary>
        public IObstacles Obstacles = NoObstacles.Instance;

        // --- Commandes, posées par le contrôleur avant chaque tick ---
        // Positions DEMANDÉES (fractions 0..1 de la course réelle). Les positions
        // réelles les suivent à vitesse limitée (main ~0,4 s, pied ~1 s / 0,3 s).
        public float CmdBrakeLeft;      // fraction de Spec.BrakeHandTravelCm
        public float CmdBrakeRight;
        public float CmdSpeedbar;       // fraction de Spec.SpeedbarFootTravelCm
        public float CmdRearRiserLeft;  // fraction de Spec.RearRiserMaxCm
        public float CmdRearRiserRight;
        public float BrakeLeft;
        public float BrakeRight;
        public float Speedbar;
        public float RearRiserLeft;
        public float RearRiserRight;
        public float WeightShift;       // commande −1 gauche … +1 droite
        public float WeightShiftActual; // position réelle de la sellette
        public float RunInput;          // course au sol (décollage), 0..1
        /// <summary>Énergie du pilote (0..1, v29), posée par le contrôleur avant chaque pas (Walker.Energy). 1 = frais, sans effet.
        /// Sous EnergyRules.LowLevel : commandes un peu retardées, freins moins forts.</summary>
        public double PilotEnergy = 1.0;
        public float SteerInput;        // rotation au sol pendant le gonflage
        public bool BigEars;
        public bool BStall;
        public bool FoldFast;           // pliage / étalage accéléré
        public float EarsPull;          // 0..1 (réel)
        /// <summary>Traction des A au sol (0..1), donnée par FlightControls (touche avancer). Monte la voile.</summary>
        public float RaiseInput;
        /// <summary>Technique de décollage (choix du joueur ; à régler avant PrepareLaunch).</summary>
        public LaunchStyle Style = LaunchStyle.Back;
        /// <summary>Écart latéral de la voile au gonflage (°, + = voile à droite du cap du pilote).
        /// PrepareLaunch le remet à 0 ; une valeur non nulle ensuite simule une voile qui part de côté.
        /// Les freins la corrigent (frein droit = la voile va à droite).</summary>
        public float CanopyDriftDeg;
        public float BPull;             // 0..1 (réel)

        // --- Réglages ---
        public bool IncidentsEnabled = true;
        public bool LaunchAssist = true;
        /// <summary>Pilote + sellette + équipement (hors voile). 80,8 kg → PTV 85 kg avec la Bios S.</summary>
        public float PilotMass = 80.8f;
        /// <summary>Surface de traînée du pilote en sellette (m²) : 0,55 m² × Cd 0,8 [E] (Heatwole 2022).</summary>
        public float PilotCdA = 0.44f;
        /// <summary>Sellette portée (v30) : sensibilité à la bascule, amortissement de roulis, protection à l'impact. La
        /// traînée de la sellette passe par WingSpec.Cd0 (ShopCatalog.SimulatedWing). Référence par défaut : sans effet.</summary>
        public HarnessSpec Harness = HarnessSpec.Reference;
        /// <summary>Bascule de sellette effective (m) : WeightShiftM × sensibilité de la sellette (Harness.ShiftGain).</summary>
        public float ShiftM => WeightShiftM * Harness.ShiftGain;

        // --- État ---
        /// <summary>Parachute de secours (v19) : état isolé de la voile principale ; Step ne simule la voile que hors secours ouvert.</summary>
        public readonly RescueChute Rescue = new RescueChute();
        public State CurrentState = State.Inflating;
        public WingStowage Stowage = WingStowage.Spread;
        /// <summary>0 = voile étalée … 1 = voile pliée dans le sac.</summary>
        public float FoldProgress;
        public readonly SimRigidBody Canopy = new SimRigidBody();
        public readonly SimRigidBody Pilot = new SimRigidBody();
        public double OriginX, OriginY, OriginZ;   // Origine flottante (flottants 64 bits)
        public double TimeS;
        public float InflationAngle;
        public float InflationRate;
        public float InflationHeading;

        // --- Décollage en cobra (v29, CobraLaunch) ---
        // Choisi au sol avant l'étalage (CobraChosen) : la voile est étalée DEVANT le pilote (Style Face), le vent vient de son dos.
        // Pendant le cobra (_cobraOn), CobraLaunch commande la levée, le recentrage et le demi-tour ; le gonflage à 1 ddl ne tourne pas.
        readonly CobraLaunch _cobra = new CobraLaunch();
        bool _cobraOn, _cobraRetry;
        /// <summary>Côté de la voile au gonflage (−1 devant, +1 derrière) : bascule pendant le demi-tour du cobra.</summary>
        float _cobraSide = -1f;
        /// <summary>Inclinaison de l'aile levée d'un côté (rad) pendant le cobra ; 0 hors cobra.</summary>
        float _cobraRoll;
        /// <summary>Vitesse (m/s) du pilote à la sortie du demi-tour, au début de la course sous la voile (cobra).</summary>
        public const float CobraExitMs = 2.5f;
        /// <summary>Cap du pilote au début du demi-tour (rad).</summary>
        float _cobraH0;
        /// <summary>Cobra choisi au sol, avant l'étalage (touche P / Select + stick gauche) : la prochaine étalage le prépare.</summary>
        public bool CobraChosen { get; private set; }
        /// <summary>Cobra en cours (voile étalée devant le pilote, levée, recentrage ou demi-tour).</summary>
        public bool CobraOn => _cobraOn;
        /// <summary>État du cobra (lecture seule) : phase, côté, levée, motif d'échec.</summary>
        public CobraLaunch Cobra => _cobra;

        // --- Géométrie (repère de la voile : x droite, y haut, −z avant) ---
        public readonly Vector3[] PanelPos = new Vector3[Panels];      // ¼ de corde (application des forces)
        public readonly Vector3[] PanelPos34 = new Vector3[Panels];    // ¾ de corde (calcul de l'incidence)
        public readonly Vector3[] PanelNormal = new Vector3[Panels];
        public readonly Vector3[] PanelSpan = new Vector3[Panels];
        public readonly Vector3[] LeadingEdge = new Vector3[Panels];   // points de collision
        public readonly Vector3[] TrailingEdge = new Vector3[Panels];
        public readonly float[] PanelArea = new float[Panels];
        public readonly float[] PanelChord = new float[Panels];
        public readonly float[] PanelEta = new float[Panels];          // −1 (bout gauche) … +1 (bout droit)
        public readonly float[] PanelInflation = new float[Panels];    // 1 = gonflé, ~0 = fermé
        public readonly float[] PanelAlpha = new float[Panels];        // incidence locale (rad)
        public readonly float[] PanelAlphaLp = new float[Panels];      // incidence filtrée (~0,15 s)
        public readonly float[] PanelFlap = new float[Panels];         // braquage du bord de fuite (rad), effet aérodynamique
        public readonly float[] PanelFlapStall = new float[Panels];    // braquage réel (rad) : avance du décrochage
        public readonly float[] PanelStall = new float[Panels];        // 0 attaché … 1 décroché
        public readonly Vector3[] PanelForce = new Vector3[Panels];
        public float ArcRadius = 5f;
        public float ArcHalfAngle = 1.1f;
        public Vector3 ArcCenter;
        // v25 (remise au sol) : géométrie « à plat » de la voile étalée au sol. L'arc de référence est gardé ; la voile
        // posée et remise est déroulée (Unroll) : les points, les normales et les attaches changent, les longueurs de
        // suspentes (RestLength) ne changent pas. Relancer (PrepareLaunch, StartInFlight) rétablit l'arc.
        Vector3[] _arcLE, _arcTE, _arcPos, _arcPos34, _arcNormal, _arcSpan;
        Vector3[] _arcLinePts;
        bool _laid;
        /// <summary>Pose de la voile étalée (v25) : orientation, centre d'attaches (repère voile) et point de pose (repère monde
        /// absolu, pour survivre au recentrage de l'origine). Tenue par HoldLaid tant qu'elle est au sol.</summary>
        Quaternion _laidQ;
        Vector3 _laidC, _laidAbs;
        /// <summary>Épaisseur relative de la voile étalée (caissons refermés) : 0,2 de l'épaisseur de l'arc.</summary>
        public const float LaidFlatness = 0.2f;
        /// <summary>Voile étalée à plat au sol (remise v25) : vrai tant qu'elle n'est pas relancée.</summary>
        public bool CanopyLaidFlat => _laid;
        /// <summary>Distance (m) du centre d'attaches de la voile étalée au pilote (remise v25), 0 hors étalage.</summary>
        public float LaidDistance { get; private set; }
        /// <summary>Surface projetée de l'arc reconstruit (m²), à comparer à Spec.ProjectedArea.</summary>
        public float ModelProjectedArea;
        /// <summary>Masse apparente au niveau de la mer (kg) selon corde, envergure, normale (Lissaman & Brown).</summary>
        public float AppMassChord, AppMassSpan, AppMassNormal;
        /// <summary>Inertie apparente au niveau de la mer (kg·m²) en roulis, tangage, lacet.</summary>
        public float AppInertiaRoll, AppInertiaPitch, AppInertiaYaw;
        public float EnclosedAirVolume;

        public readonly Line[] Lines = new Line[14];
        public readonly Vector3[] CarabinerLocal = { new Vector3(-0.21f, 0.42f, 0f), new Vector3(0.21f, 0.42f, 0f) };
        public readonly Vector3[] BrakePulleyLocal = { new Vector3(-0.21f, 0.82f, 0.05f), new Vector3(0.21f, 0.82f, 0.05f) };
        public Vector3 FeetLocal = new Vector3(0f, -0.95f, -0.15f);

        // --- Télémétrie ---
        public float Airspeed;          // m/s, au centre de la voile (TAS)
        public float PilotAirspeed;     // m/s, au pilote
        public float Vario;             // m/s, vitesse verticale du pilote
        public float GroundSpeed;
        /// <summary>Facteur de charge = accéléromètre au pilote |a − g|/g (G).</summary>
        public float GLoad = 1f;
        /// <summary>Inclinaison (°) de l'axe pilote → voile, + = virage à droite.</summary>
        public float BankDeg;
        /// <summary>Inclinaison de CHARGE (°) : direction de la résultante des tensions des suspentes
        /// (la force que la voile transmet au pilote), même signe que BankDeg. C'est elle qui
        /// équilibre le virage (ω = g·tanφ/V) et elle qui fixe le facteur de charge (n = 1/cos φ) ;
        /// l'axe mi-mousquetons → centre de voile la sous-estime quand les deux mousquetons portent
        /// des charges inégales (ce qui est le cas en virage). Voir chapitre 15 du dossier.</summary>
        public float LoadLeanDeg;
        /// <summary>Assiette de la voile (corde) (°), + = cabré.</summary>
        public float PitchDeg;
        /// <summary>Angle (°) de l'axe pilote → voile vers l'avant de la verticale (+ = voile devant : abattée).</summary>
        public float LinePitchDeg;
        /// <summary>Cap du pilote (direction du regard, °).</summary>
        public float HeadingDeg;
        /// <summary>Cap de la voile (°) : c'est lui qui définit le virage (le pilote peut vriller).</summary>
        public float CanopyHeadingDeg;
        public float TurnRateDeg;       // vitesse de rotation du cap de la voile (°/s)
        public float AngleOfAttackDeg;
        public float TouchdownVz;
        public float TouchdownSpeed;
        /// <summary>Dérive latérale maximale (m/s, perpendiculaire au cap du pilote) au toucher.</summary>
        public float TouchdownLateral;
        /// <summary>Vitesse sol maximale alignée sur le cap du pilote (m/s, valeur absolue) au toucher.</summary>
        public float TouchdownAligned;
        /// <summary>v26 : la voile était décrochée au premier contact des pieds (décrochage près du sol : écrasement).</summary>
        public bool TouchdownStalled;
        public bool FeetOnGround;
        public float CollapsedFraction;
        public bool Stalled;
        public float LineTension;       // somme des tensions (N)
        /// <summary>Puissance des forces aérodynamiques (W, &lt; 0 : énergie dissipée).</summary>
        public float AeroPower;
        public PilotPose PilotState;
        /// <summary>Dernier événement (clé i18n : EVENT_COLLAPSE, EVENT_CRASH…), "" sinon.</summary>
        public string EventText = "";
        public Contact LastContact;
        public float LastImpactSpeed;
        /// <summary>Pénétration maximale (m) d'une sphère de collision constatée au dernier tick, après correction.</summary>
        public float MaxPenetration;

        /// <summary>Position monde (¼ de corde) de chaque panneau, à chaque pas : pour le rendu de la voile posée.</summary>
        public readonly Vector3[] PanelWorldPos = new Vector3[Panels];
        /// <summary>Panneau dont le bord d'attaque ou de fuite touche le sol (ou un obstacle) à ce pas.</summary>
        public readonly bool[] PanelTouching = new bool[Panels];
        /// <summary>Secondes écoulées depuis le début de l'affaissement (état Settling).</summary>
        public float SettleTimeS;
        /// <summary>Voile couchée : ≥ 85 % fermée, immobile, et à plat sur le sol (normale proche de celle du terrain).
        /// Une voile debout, même fermée, n'est pas couchée. Le rangement n'est permis qu'une fois posé.</summary>
        public bool CanopyDown => CollapsedFraction >= CanopyDownFraction && Canopy.Velocity.Length() < CanopyDownSpeed
                                  && MathF.Abs(CanopyUpDot()) >= LyingMinUp;
        /// <summary>Oreilles : part de l'envergure TOTALE repliée (0 … BigEarsSpan·2/2 à pleine traction). Les bouts
        /// repliés ne comptent PAS dans CollapsedFraction (repli voulu, pas une fermeture).</summary>
        public float EarsSpanShare;
        /// <summary>Oreilles, par caisson (0..1) : part du caisson repliée à cet instant (rendu : bouts repliés).</summary>
        public readonly float[] PanelEarsFold = new float[Panels];
        /// <summary>Remise de la voile au sol, 0..1 (frein tenu) ; 0 hors remise.</summary>
        public float RightingProgress;
        /// <summary>Crash : secondes depuis l'impact (0 hors crash).</summary>
        public float CrashTimeS;
        /// <summary>Crash : pilote couché au sol, 0 debout … 1 couché.</summary>
        public float LyingFraction;
        /// <summary>Délai (s) au-delà duquel une voile fermée et portée par le vent, pilote au repos, est ramenée au sol
        /// par le pilote (ramassage) : sans cela elle flotte au bout des suspentes et ne se plie ni ne se relève jamais.</summary>
        public const float GatherDelayS = 3f;
        /// <summary>Crash : pilote au sol et immobile (vitesse &lt; AtRestSpeed).</summary>
        public bool PilotAtRest;
        /// <summary>Voile au sol dans le bon sens : à plat, bon côté vers le haut et bord d'attaque face au vent
        /// (sans vent notable, seule la pose à plat compte).</summary>
        public bool CanopyFacingWind
        {
            get
            {
                var w = Atmosphere.WindAt(ToWorld(Canopy.Position), (float)TimeS);
                var wh = new Vector3(w.X, 0f, w.Z);
                if (wh.Length() < RightingWindMin) return true;
                var f = Canopy.DirToWorld(new Vector3(0f, 0f, -1f));
                f.Y = 0f;
                if (f.LengthSquared() < 1e-6f) return false;
                // Le bord d'attaque (−z) regarde d'où vient le vent : il est opposé au sens de l'air.
                return Vector3.Dot(Vector3.Normalize(f), -Vector3.Normalize(wh)) >= 0.7f;
            }
        }
        /// <summary>Voile au sol à l'endroit (normale vers le haut du terrain, côté dessus dessus). Sur pente, la
        /// voile couchée a pour normale celle du sol : la verticale ne sert plus de référence.</summary>
        public bool CanopyUpright => CanopyUpDot() >= LyingMinUp;
        /// <summary>Produit scalaire de l'axe normal de la voile et de la normale du terrain sous elle
        /// (+1 : dessus dessus, à plat sur le sol ; −1 : dessous dessus). Sans relief : composante verticale.</summary>
        public float CanopyUpDot() => Hf == null ? Canopy.AxisY.Y : Vector3.Dot(Canopy.AxisY, GroundNormal(Canopy.Position));
        /// <summary>Posé (ou crashé, voile au sol) et voile déployée, mais mal placée (à l'envers, debout ou en travers
        /// du vent) : il faut la remettre (tenir un frein, RightingS) avant de la gonfler ou de relever le pilote.
        /// Une voile rangée (pliée) n'est pas concernée.</summary>
        /// <summary>Voile posée sur le sol (crash ou posé) : fermée (CanopyDownFraction) et immobile, quelle que soit son
        /// orientation (à l'endroit, à l'envers ou de travers).</summary>
        public bool CanopyRestingOnGround => CollapsedFraction >= CanopyDownFraction && Canopy.Velocity.Length() < CanopyDownSpeed;
        public bool CanopyNeedsRighting => (CurrentState == State.Landed || (CurrentState == State.Crashed && CanopyRestingOnGround))
                                           && Stowage == WingStowage.Spread && !(CanopyUpright && CanopyFacingWind);
        /// <summary>Repartir du sol : voile étalée, posée et bien placée, et de quoi la gonfler (pente ou vent de face d'au
        /// moins RelaunchWind au centre de la voile). Sans pente ni vent, la voile posée ne se gonfle pas.</summary>
        public bool CanRelaunchFromLanded => CurrentState == State.Landed && Stowage == WingStowage.Spread
                                             && !CanopyNeedsRighting && RightingProgress <= 0f && LaunchAidAvailable && !Rescue.Used;

        /// <summary>Secours posé à remballer (menu « Au sol ») : seul moyen de repartir après un posé sous secours.</summary>
        public bool CanRepackRescue => CurrentState == State.Landed && Rescue.CanRepack;

        /// <summary>Verdict de « Repartir » depuis le sol (posé) : mêmes seuils que le décollage libre (LaunchSite.Relaunch).
        /// Pente d'au moins 12° (vent de dos refusé) ou vent de face d'au moins 7 m/s sur le plat. Le menu et l'aide le lisent.</summary>
        public LaunchVerdict RelaunchVerdict
        {
            get
            {
                var nrm = GroundNormal(Pilot.Position);
                // Gradient du sol (dh/dx, dh/dz) : la normale est (−dh/dx, 1, −dh/dz).
                var grad = new Vector2(-nrm.X / MathF.Max(nrm.Y, 1e-3f), -nrm.Z / MathF.Max(nrm.Y, 1e-3f));
                var w = Atmosphere.WindAt(ToWorld(Canopy.Position), (float)TimeS);
                return LaunchSite.Relaunch(grad, new Vector2(w.X, w.Z));
            }
        }

        /// <summary>Pente ou vent suffisant pour gonfler la voile posée (verdict de décollage, LaunchSite).</summary>
        public bool LaunchAidAvailable => RelaunchVerdict == LaunchVerdict.Ok;

        /// <summary>Vitesse verticale descendante (m/s, positive en descente) : lecture pour l'indicateur d'approche.</summary>
        public float PilotDescentMs => -Pilot.Velocity.Y;
        /// <summary>Dérive latérale du pilote (m/s) : lecture pour l'indicateur d'approche.</summary>
        public float PilotLateralMs => LateralSpeed();
        /// <summary>Vitesse sol du pilote dans l'axe de son cap (m/s) : lecture pour l'indicateur d'approche.</summary>
        public float PilotAlignedMs => AlignedSpeed();

        /// <summary>Pilote couché après le crash : il peut se relever dès qu'il est immobile au sol et la voile affalée
        /// (étape 1 : se relever, puis remettre la voile, puis repartir ou ranger). Le relevé mène à l'état posé.
        /// v28 : pas de relevé pendant une remise demandée (la voile est remise d'abord, le relevé ensuite).</summary>
        public bool CanStandUp => CurrentState == State.Crashed && Stowage == WingStowage.Spread && !_standingUp
                                  && CrashTimeS >= CrashMinDownS && PilotAtRest && CollapsedFraction >= CanopyDownFraction && RightingProgress <= 0f && !_rightingRequest;

        /// <summary>Phase de décollage : gonflage, course au sol, et premiers mètres (vol sous TakeoffClimbM depuis moins de
        /// TakeoffClimbS). Pendant ce temps, pas de fermeture spontanée (turbulence) et pas de message de fermeture.</summary>
        public bool InTakeoff => CurrentState == State.Inflating || CurrentState == State.Ground
                                 || (CurrentState == State.Flying && _flightTime < TakeoffClimbS && HeightAboveGround() < TakeoffClimbM);

        /// <summary>Approche finale : pilote debout, jambes sorties (vol sous ApproachHeightM, voile ouverte).</summary>
        public bool ApproachPosture { get; private set; }
        /// <summary>Approche détectée à cet instant : dans les limites du bon posé sous ApproachHeightM, voile ouverte.</summary>
        public bool ApproachDetected { get; private set; }
        /// <summary>Clé du dernier refus d'approche (EVENT_FALL_FAST, EVENT_FALL_VERTICAL…), "" si l'approche est bonne.</summary>
        public string ApproachFailKey { get; private set; } = "";
        /// <summary>Course équivalente (s à pleine course) depuis le début du gonflage ou de la course au sol.</summary>
        float _runS;
        /// <summary>Plus grande ouverture (rad) atteinte pendant le gonflage en cours.</summary>
        float _inflPeak;
        /// <summary>Un conseil de décollage raté a déjà été donné pour cette tentative.</summary>
        bool _hintRaised;
        /// <summary>Toucher des pieds en vol suivi d'une course (toucher-redécoller) : la voile est posée, pas un décollage raté.</summary>
        bool _touchedDown;
        /// <summary>Relevé en cours (pilote couché qui se remet debout, voile immobile).</summary>
        public bool StandingUp => _standingUp;

        float _slackTimer;
        float _couchedS;
        float _gatherS;
        bool _gathered;
        Quaternion _rightFrom, _rightTo;
        Vector3 _rightFromPos, _rightPivot, _rightPivotLocal, _rightAxis;
        Quaternion _rightMid;
        float _rightAngle;
        bool _rightLong;
        bool _standingUp;
        /// <summary>Remise demandée par le menu (Au sol) : la voile se remet seule sur RightingS, sans frein tenu.</summary>
        bool _rightingRequest;
        /// <summary>Pression des caissons pendant le gonflage (0..1) : suit la vitesse air de la voile, avec inertie.</summary>
        float _pressure;
        /// <summary>Longueurs au repos des 12 suspentes de voile, pose étalée sans commande (gonflage).</summary>
        readonly float[] _inflRest = new float[12];
        float _flightTime;
        float _assistBrake;
        int _eventPriority;
        readonly Vector3[] _wind = new Vector3[Panels + 2];
        Vector3 _windCenterPrev;
        Vector3 _gustAccel;
        bool _windSampled, _windPrevValid;
        float _airTimer;
        float _rho = 1.225f, _rhoPilot = 1.225f, _rhoMass = -1f;
        float _kInduced;
        readonly float[] _twist = new float[Panels];
        readonly bool[] _heldCollapse = new bool[Panels];
        readonly bool[] _earsFold = new bool[Panels];
        float _broken;
        float _lastPitch = float.NaN, _lastDrop = float.NaN, _lastB = float.NaN;
        float _dzAC;
        float _kShape = 0.8f, _chordScale = 2.7f;
        float _brakeGeomL, _brakeGeomR;
        Vector3 _pilotVelPrev;
        bool _pilotVelValid;
        bool _obstaclesNear;
        readonly bool[] _groundNear = new bool[2 * Panels];
        readonly bool[] _contactPrev = new bool[2 * Panels + 1];
        readonly bool[] _contactNow = new bool[2 * Panels + 1];
        Vector3 _spreadPos;
        float _spreadHeading;
        double _aeroEnergy;

        public Paraglider(WingSpec spec, Heightfield hf, Atmosphere atmosphere)
        {
            Spec = spec;
            Hf = hf;
            Atmosphere = atmosphere;
            BuildGeometry();
        }

        public float BrakeLeftCm => BrakeLeft * Spec.BrakeHandTravelCm;
        public float BrakeRightCm => BrakeRight * Spec.BrakeHandTravelCm;
        public float SpeedbarCm => Speedbar * Spec.SpeedbarFootTravelCm;
        /// <summary>Raccourcissement réel des élévateurs A par l'accélérateur (cm).</summary>
        public float RiserAShortCm => Speedbar * Spec.SpeedbarACm;

        /// <summary>Freins exprimés en cm de course de main (0 = bras hauts).</summary>
        public void SetBrakesCm(float leftCm, float rightCm)
        {
            CmdBrakeLeft = SimMath.Clamp(leftCm / Spec.BrakeHandTravelCm, 0f, 1f);
            CmdBrakeRight = SimMath.Clamp(rightCm / Spec.BrakeHandTravelCm, 0f, 1f);
        }

        /// <summary>Accélérateur exprimé en cm de raccourcissement des A (0-15 cm sur la Bios).</summary>
        public void SetSpeedbarACm(float aCm) => CmdSpeedbar = SimMath.Clamp(aCm / Spec.SpeedbarACm, 0f, 1f);

        /// <summary>Élévateurs arrière exprimés en cm.</summary>
        public void SetRearRisersCm(float leftCm, float rightCm)
        {
            CmdRearRiserLeft = SimMath.Clamp(leftCm / Spec.RearRiserMaxCm, 0f, 1f);
            CmdRearRiserRight = SimMath.Clamp(rightCm / Spec.RearRiserMaxCm, 0f, 1f);
        }

        // =====================================================================
        // Géométrie
        // =====================================================================

        static float ChordShape(float eta, float k) => MathF.Sqrt(MathF.Max(1f - k * eta * eta, 0.04f));

        void BuildGeometry()
        {
            // Arc de cercle de longueur FlatSpan dont la corde vaut ProjectedSpan :
            // sin(φ)/φ = portée projetée / portée à plat (Newton).
            double ratio = (double)Spec.ProjectedSpan / Spec.FlatSpan;
            double phi = 1.0;
            for (int i = 0; i < 30; i++)
            {
                double f = Math.Sin(phi) / phi - ratio;
                double df = (phi * Math.Cos(phi) - Math.Sin(phi)) / (phi * phi);
                phi -= f / df;
            }
            ArcHalfAngle = (float)phi;
            ArcRadius = (float)(Spec.FlatSpan / (2.0 * phi));
            // Forme de corde c(η) = c0·√(1 − k·η²) : k choisi pour que la corde
            // centrale soit la « corde max » constructeur et la surface la surface à plat.
            float meanRatio = Spec.MeanChord() / Spec.RootChord;
            float lo = 0f, hi = 0.99f;
            for (int it = 0; it < 40; it++)
            {
                float mid = 0.5f * (lo + hi);
                float avg = 0f;
                for (int j = 0; j < 200; j++) avg += ChordShape((j + 0.5f) / 200f, mid);
                avg /= 200f;
                if (avg > meanRatio) lo = mid; else hi = mid;
            }
            float kShape = 0.5f * (lo + hi);
            _kShape = kShape;
            var raw = new float[Panels];
            float rawSum = 0f;
            for (int i = 0; i < Panels; i++)
            {
                float eta = -1f + (i + 0.5f) * 2f / Panels;
                raw[i] = ChordShape(eta, kShape);
                rawSum += raw[i];
            }
            float seg = Spec.FlatSpan / Panels;
            float scale = Spec.FlatArea / (rawSum * seg);
            _chordScale = scale;
            var weighted = Vector3.Zero;
            float totalArea = 0f;
            ModelProjectedArea = 0f;
            EnclosedAirVolume = 0f;
            for (int i = 0; i < Panels; i++)
            {
                float eta = -1f + (i + 0.5f) * 2f / Panels;
                float a = eta * ArcHalfAngle;
                float chord = raw[i] * scale;
                float area = chord * seg;
                float sa = MathF.Sin(a), ca = MathF.Cos(a);
                var mid = new Vector3(ArcRadius * sa, ArcRadius * ca, PlanformMidZ(chord));   // milieu de corde
                PanelPos[i] = mid + new Vector3(0f, 0f, -chord * 0.25f);
                PanelPos34[i] = mid + new Vector3(0f, 0f, chord * 0.25f);
                LeadingEdge[i] = mid + new Vector3(0f, 0f, -chord * 0.5f);
                TrailingEdge[i] = mid + new Vector3(0f, 0f, chord * 0.5f);
                PanelNormal[i] = new Vector3(sa, ca, 0f);
                PanelSpan[i] = new Vector3(ca, -sa, 0f);
                PanelArea[i] = area;
                PanelChord[i] = chord;
                PanelEta[i] = eta;
                PanelInflation[i] = 1f;
                PanelAlpha[i] = 0f;
                PanelAlphaLp[i] = 0.1f;
                PanelForce[i] = Vector3.Zero;
                weighted += mid * area;
                totalArea += area;
                ModelProjectedArea += area * ca;
                // Section d'un profil épais ≈ 0,68·t·c (aire d'un profil NACA).
                EnclosedAirVolume += 0.68f * Spec.ThicknessRatio * chord * chord * seg;
            }
            var cg = weighted / totalArea;
            ArcCenter = -cg;
            for (int i = 0; i < Panels; i++)
            {
                PanelPos[i] -= cg;
                PanelPos34[i] -= cg;
                LeadingEdge[i] -= cg;
                TrailingEdge[i] -= cg;
            }
            // v25 : copie de l'arc de référence (géométrie à plat, voir SetLaidFlat).
            _arcLE = (Vector3[])LeadingEdge.Clone();
            _arcTE = (Vector3[])TrailingEdge.Clone();
            _arcPos = (Vector3[])PanelPos.Clone();
            _arcPos34 = (Vector3[])PanelPos34.Clone();
            _arcNormal = (Vector3[])PanelNormal.Clone();
            _arcSpan = (Vector3[])PanelSpan.Clone();
            // --- Masse apparente (Lissaman & Brown 1993, repris par Toglia & Vendittelli 2010) ---
            // Valeurs par unité de masse volumique (multipliées par ρ à chaque tick).
            float b = Spec.ProjectedSpan;
            float c = Spec.MeanChord();
            float tStar = Spec.ThicknessRatio;
            float t = tStar * c;
            float arcRise = ArcRadius * (1f - MathF.Cos(ArcHalfAngle));
            float aStar = arcRise / b;
            float ar = b / c;
            float arf = ar / (1f + ar);
            AppMassChord = 0.666f * (1f + 8f / 3f * aStar * aStar) * t * t * b;
            AppMassSpan = 0.267f * (t * t + 2f * arcRise * arcRise * (1f - tStar * tStar)) * c;
            AppMassNormal = 0.785f * MathF.Sqrt(1f + 2f * aStar * aStar * (1f - tStar * tStar)) * arf * c * c * b;
            AppInertiaRoll = 0.055f * arf * c * c * b * b * b;
            AppInertiaPitch = 0.0308f * arf * (1f + MathF.PI / 6f * (1f + ar) * ar * aStar * aStar * tStar * tStar) * c * c * c * c * b;
            AppInertiaYaw = 0.0555f * (1f + 8f * aStar * aStar) * t * t * b * b * b;
            _kInduced = Spec.InducedK();
            // Distance (selon la corde, au centre) entre les attaches A et C.
            _dzAC = (Spec.LineCChord - Spec.LineAChord) * Spec.RootChord;
            ApplyMasses(1.225f);
        }

        /// <summary>Affaissement : l'air enfermé sort de la voile au fur et à mesure de la fermeture, et la masse
        /// apparente (air mis en mouvement autour du tissu) diminue avec la surface gonflée : la masse
        /// inertielle suit la pression moyenne. Une voile vide tombe ainsi comme un tissu, non comme une plaque.</summary>
        void DeflateMasses()
        {
            float mean = 0f;
            for (int i = 0; i < Panels; i++) mean += PanelInflation[i];
            mean /= Panels;
            Canopy.Mass = Spec.CanopyMass + _rho * EnclosedAirVolume * mean;
            Canopy.AddedMass = _rho * new Vector3(AppMassSpan, AppMassNormal, AppMassChord) * mean;
            Canopy.UpdateMassCache();
        }

        /// <summary>Masses et inerties : matière + air enfermé (isotrope) + masse apparente (ρ).</summary>
        void ApplyMasses(float rho)
        {
            _rhoMass = rho;
            Canopy.GravityMass = Spec.CanopyMass;
            Canopy.Mass = Spec.CanopyMass + rho * EnclosedAirVolume;
            var inertia = Vector3.Zero;
            float totalArea = 0f;
            for (int i = 0; i < Panels; i++) totalArea += PanelArea[i];
            for (int i = 0; i < Panels; i++)
            {
                float m = Canopy.Mass * PanelArea[i] / totalArea;
                var p = PanelPos[i] + new Vector3(0f, 0f, PanelChord[i] * 0.25f);
                float c2 = PanelChord[i] * PanelChord[i] / 12f;
                inertia += m * new Vector3(p.Y * p.Y + p.Z * p.Z + c2, p.X * p.X + p.Z * p.Z + c2, p.X * p.X + p.Y * p.Y);
            }
            Canopy.Inertia = inertia;
            // Axes du corps : x = envergure, y = normale, z = corde.
            Canopy.AddedMass = rho * new Vector3(AppMassSpan, AppMassNormal, AppMassChord);
            Canopy.AddedInertia = rho * new Vector3(AppInertiaPitch, AppInertiaYaw, AppInertiaRoll);
            Canopy.UpdateMassCache();
            Pilot.Mass = PilotMass;
            Pilot.GravityMass = PilotMass;
            // Pilote en sellette ≈ ellipsoïde 81 kg (Virgílio 2004, cité par Heatwole).
            float k = PilotMass / 81f;
            Pilot.Inertia = new Vector3(11f, 9f, 8f) * k;
            Pilot.AddedMass = Vector3.Zero;
            Pilot.AddedInertia = Vector3.Zero;
            Pilot.UpdateMassCache();
        }

        /// <summary>Forme en plan : le bord de fuite est presque droit, le bord d'attaque recule
        /// vers les bouts (flèche des bouts d'aile, stabilité de route). z du milieu de corde.</summary>
        float PlanformMidZ(float chord)
            => 0.5f * Spec.RootChord - Spec.TrailingEdgeCurve * (Spec.RootChord - chord) - 0.5f * chord;

        Vector3 IntradosPoint(float eta, float chordFrac)
        {
            float a = eta * ArcHalfAngle;
            float chord = ChordShape(eta, _kShape) * _chordScale;
            float ri = ArcRadius - 0.5f * Spec.ThicknessRatio * chord;
            return ArcCenter + new Vector3(ri * MathF.Sin(a), ri * MathF.Cos(a), PlanformMidZ(chord) - chord * 0.5f + chord * chordFrac);
        }

        /// <summary>Points d'attache des suspentes (2 groupes × 3 rangées par demi-aile + freins).</summary>
        void BuildLines()
        {
            SetLaidFlat(false);   // les attaches se calent sur l'arc de référence (v25)
            float[] grpEta = { 0.30f, 0.78f };
            LineRow[] rows = { LineRow.A, LineRow.B, LineRow.C };
            float[] rowChord = { Spec.LineAChord, Spec.LineBChord, Spec.LineCChord };
            int k = 0;
            foreach (int side in new[] { -1, 1 })
            {
                var carab = CarabinerLocal[side < 0 ? 0 : 1];
                for (int gI = 0; gI < 2; gI++)
                    for (int r = 0; r < 3; r++)
                        Lines[k++] = new Line { PilotPoint = carab, CanopyPoint = IntradosPoint(grpEta[gI] * side, rowChord[r]), Row = rows[r], Side = side };
            }
            Lines[12] = new Line { PilotPoint = BrakePulleyLocal[0], CanopyPoint = IntradosPoint(-0.72f, 0.97f), Row = LineRow.Brake, Side = -1 };
            Lines[13] = new Line { PilotPoint = BrakePulleyLocal[1], CanopyPoint = IntradosPoint(0.72f, 0.97f), Row = LineRow.Brake, Side = 1 };
            _arcLinePts = new Vector3[Lines.Length];
            for (int q = 0; q < Lines.Length; q++) _arcLinePts[q] = Lines[q].CanopyPoint;
            var rest = RestCanopyTransform();
            _brakeGeomL = Vector3.Distance(rest.Apply(Lines[12].CanopyPoint), Lines[12].PilotPoint);
            _brakeGeomR = Vector3.Distance(rest.Apply(Lines[13].CanopyPoint), Lines[13].PilotPoint);
            _lastPitch = float.NaN;
            UpdateLineLengths();
        }

        /// <summary>Voile étalée à plat (v25) ou rétablie en arc : points de bord, de caisson, normales et attaches. Les
        /// suspentes gardent leur longueur (RestLength) : seule la forme de la voile change.</summary>
        void SetLaidFlat(bool on)
        {
            if (_arcLE == null || _arcLinePts == null || _laid == on) return;
            for (int i = 0; i < Panels; i++)
            {
                LeadingEdge[i] = on ? Unroll(_arcLE[i]) : _arcLE[i];
                TrailingEdge[i] = on ? Unroll(_arcTE[i]) : _arcTE[i];
                PanelPos[i] = on ? Unroll(_arcPos[i]) : _arcPos[i];
                PanelPos34[i] = on ? Unroll(_arcPos34[i]) : _arcPos34[i];
                PanelNormal[i] = on ? Vector3.UnitY : _arcNormal[i];
                PanelSpan[i] = on ? Vector3.UnitX : _arcSpan[i];
            }
            for (int k = 0; k < Lines.Length; k++)
                if (Lines[k] != null) Lines[k].CanopyPoint = on ? Unroll(_arcLinePts[k]) : _arcLinePts[k];
            _laid = on;
        }

        /// <summary>Point de l'arc (repère voile) déroulé à plat : envergure = longueur d'arc, hauteur = écart radial ×
        /// LaidFlatness (plus une demi-épaisseur de caisson, pour que l'intrados repose sur le sol). Corde (z) inchangée.</summary>
        Vector3 Unroll(Vector3 p)
        {
            var rel = p - ArcCenter;
            float r = MathF.Sqrt(rel.X * rel.X + rel.Y * rel.Y);
            float a = MathF.Atan2(rel.X, rel.Y);
            float lift = LaidFlatness * 0.5f * Spec.ThicknessRatio * Spec.MeanChord();
            return new Vector3(ArcRadius * a, LaidFlatness * (r - ArcRadius) + lift, p.Z);
        }

        /// <summary>Longueurs des suspentes. Les élévateurs (accélérateur → A et B, élévateurs
        /// arrière → C) changent RÉELLEMENT les longueurs : on calcule la pose rigide de la
        /// voile qui raccourcit les A de ΔA et les C de ΔC (rotation autour des attaches C
        /// puis descente de ΔC), et on en déduit la longueur exacte de chaque rangée.</summary>
        void UpdateLineLengths()
        {
            float dA = Speedbar * Spec.SpeedbarACm * 0.01f;
            float dC = 0.5f * (RearRiserLeft + RearRiserRight) * Spec.RearRiserMaxCm * 0.01f;
            float pitch = -(dA - dC) / _dzAC;
            float drop = dC;
            float dB = BPull * Spec.BStallCm * 0.01f;
            if (!(MathF.Abs(pitch - _lastPitch) < 1e-6f && MathF.Abs(drop - _lastDrop) < 1e-6f && MathF.Abs(dB - _lastB) < 1e-6f))
            {
                _lastPitch = pitch; _lastDrop = drop; _lastB = dB;
                var rest = RestCanopyTransform(pitch, drop);
                for (int k = 0; k < 12; k++)
                {
                    var ln = Lines[k];
                    // Longueurs de repos sur l'arc de référence (la voile étalée à plat ne change pas les suspentes).
                    float len = Vector3.Distance(rest.Apply(_arcLinePts[k]), ln.PilotPoint);
                    // Décrochage aux B : les B sont tirées AU-DELÀ de la pose rigide ; A et C se détendent.
                    if (ln.Row == LineRow.B) len -= dB;
                    ln.RestLength = len;
                }
            }
            // Freins : la suspente ne prend la charge qu'au-delà de BrakeTautCm de course
            // (avant, la main ne fait que défléchir le bord de fuite, qui est souple).
            Lines[12].RestLength = _brakeGeomL + (Spec.BrakeTautCm - BrakeLeftCm) * 0.01f;
            Lines[13].RestLength = _brakeGeomR + (Spec.BrakeTautCm - BrakeRightCm) * 0.01f;
        }

        /// <summary>Pose de repos de la voile dans le repère du pilote (calage = Spec.Rigging).
        /// extraPitch : rotation (rad, + = cabré) autour des attaches C ; drop : descente (m).</summary>
        public Pose RestCanopyTransform(float extraPitch = 0f, float drop = 0f)
        {
            var basis = Quaternion.CreateFromAxisAngle(Vector3.UnitX, Spec.Rigging);
            var mid = new Vector3(0f, 0.42f, 0f);
            // Point de suspension : sur l'intrados central, à HangPoint de la corde depuis le bord d'attaque.
            var centerLower = ArcCenter + new Vector3(0f, ArcRadius - Spec.RootChord * Spec.ThicknessRatio * 0.5f, Spec.RootChord * (Spec.HangPoint - 0.5f));
            var pos = mid + new Vector3(0f, Spec.LineLength, 0f) - Vector3.Transform(centerLower, basis);
            if (extraPitch != 0f)
            {
                var cLocal = new Vector3(0f, centerLower.Y, -Spec.RootChord * 0.5f + Spec.RootChord * Spec.LineCChord);
                var pc = Vector3.Transform(cLocal, basis) + pos;
                var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, extraPitch);
                basis = q * basis;
                pos = pc + Vector3.Transform(pos - pc, q);
            }
            pos.Y -= drop;
            return new Pose(basis, pos);
        }

        // =====================================================================
        // Mises en situation
        // =====================================================================

        static Quaternion Yaw(float heading) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, -heading);

        /// <summary>Pilote debout au décollage, voile étalée derrière lui (cap en radians, 0 = nord).
        /// Refusé (false) si la voile n'est pas étalée : il faut d'abord l'étaler (BeginSpreading).</summary>
        public bool PrepareLaunch(Vector3 worldPos, float heading)
        {
            if (Stowage != WingStowage.Spread) return false;
            ApplyMasses(Atmosphere.AirDensity(worldPos.Y));
            SetOrigin(worldPos);
            InflationHeading = heading;
            InflationAngle = 0f;
            InflationRate = 0f;
            Pilot.Position = new Vector3(0f, 0.95f, 0f);
            Pilot.Velocity = Vector3.Zero;
            Pilot.Orientation = Yaw(heading);
            ResetControlsState();
            // Gonflage : suspentes sans commande (accélérateur, élévateurs arrière, oreilles, freins relâchés) : le
            // pilote est debout, mains bras hauts. Les longueurs au repos sont celles de cette pose.
            Speedbar = CmdSpeedbar = 0f;
            RearRiserLeft = RearRiserRight = CmdRearRiserLeft = CmdRearRiserRight = 0f;
            BPull = 0f;
            BuildLines();
            ClearGroundPose(true);   // V33-RETRY-POSE : rien du crash ni du relevé ne survit au départ
            for (int k = 0; k < 12; k++) _inflRest[k] = Lines[k].RestLength;
            for (int i = 0; i < Panels; i++) { PanelInflation[i] = 1f; _heldCollapse[i] = false; PanelAlphaLp[i] = 0.1f; PanelAlpha[i] = 0f; PanelStall[i] = 0f; }
            FoldProgress = 0f;
            CanopyDriftDeg = 0f;
            _standingUp = false;
            _rightingRequest = false;
            RightingProgress = 0f;
            _pressure = 0f;
            _runS = 0f;
            _inflPeak = 0f;
            _hintRaised = false;
            _touchedDown = false;
            ApproachDetected = false;
            ApproachFailKey = "";
            // Cobra (v29) : voile étalée devant le pilote (Style Face), cobra armé en attente d'un frein tiré.
            _cobraOn = CobraChosen;
            _cobraRetry = false;
            if (_cobraOn) Style = LaunchStyle.Face;
            _cobraSide = -1f;
            _cobraRoll = 0f;
            _cobra.Reset();
            SetState(State.Inflating);
            return true;
        }

        // --- Secours (v19) : ouverture, descente isolée, posé ; la voile principale n'est plus simulée pendant ce temps ---

        /// <summary>Ouvre le secours en vol (commande « Lancer le secours »). Refusé sans secours porté, hors vol, trop bas,
        /// ou si le secours est déjà ouvert ou à remballer. La voile principale ne vole plus ensuite.</summary>
        public bool DeployRescue()
        {
            if (!Rescue.CanDeploy(CurrentState == State.Flying, HeightAboveGround())) return false;
            _rescueQ0 = Pilot.Orientation;
            float tilt = MathF.Acos(SimMath.Clamp(Vector3.Transform(Vector3.UnitY, Pilot.Orientation).Y, -1f, 1f));
            Rescue.Deploy(MathF.Max(0f, -Pilot.Velocity.Y), new Vector2(Pilot.Velocity.X, Pilot.Velocity.Z),
                          HeadingDeg * SimMath.Deg2Rad, tilt);
            SetState(State.Rescue);
            EventText = "EVENT_RESCUE_OPEN";
            return true;
        }

        /// <summary>Remballe le secours posé (menu « Au sol »). Vrai si le secours était à remballer.</summary>
        public bool RepackRescue()
        {
            if (!CanRepackRescue) return false;
            Rescue.Repack();
            return true;
        }

        /// <summary>Raison (clé i18n) pour laquelle le secours ne peut pas être remballé maintenant, ou "" s'il le peut.
        /// Le remballage se fait au sol uniquement, après un posé sous secours (retours de vol 10/12, § 3a).</summary>
        public string RepackRescueRefusal()
        {
            if (CanRepackRescue) return "";
            if (Rescue.Open || CurrentState == State.Rescue || CurrentState == State.Flying) return "RESCUE_REPACK_FLYING";
            if (Rescue.State == RescueChute.Phase.Stowed) return "RESCUE_ALREADY_PACKED";
            return "RESCUE_REPACK_GROUND";
        }

        /// <summary>Centre du bord de la coupole du secours (monde) : au-dessus du pilote, dans son axe (elle suit l'oscillation).</summary>
        public Vector3 RescueDomeWorldPosition()
            => PilotWorldPosition() + Vector3.Transform(new Vector3(0f, Rescue.DomeLiftNowM, 0f), Pilot.Orientation);

        Quaternion _rescueQ0 = Quaternion.Identity;

        /// <summary>Un pas de secours ouvert : le pilote descend et dérive selon RescueChute ; la voile principale n'est
        /// pas simulée (elle est repliée au-dessus du pilote, hors image). Posé quand le repère pilote touche le sol.</summary>
        void StepRescue(float dt)
        {
            EventText = "";
            var wind = Atmosphere != null ? Atmosphere.WindAt(PilotWorldPosition(), (float)TimeS) : Vector3.Zero;
            float steer = SimMath.Clamp(CmdBrakeRight - CmdBrakeLeft, -1f, 1f);
            Rescue.Advance(dt, new Vector2(wind.X, wind.Z), steer);
            var v = new Vector3(Rescue.Drift.X, -Rescue.Vz, Rescue.Drift.Y);
            Pilot.PrevPosition = Pilot.Position;
            Pilot.PrevOrientation = Pilot.Orientation;
            Pilot.Position += v * dt;
            Pilot.Velocity = v;
            Pilot.AngularVelocity = Vector3.Zero;
            // Le pilote se redresse sous le secours (plus d'inclinaison héritée de la voile) puis oscille en s'amortissant.
            float sway = Rescue.SwayRad;
            var target = Yaw(Rescue.HeadingRad)
                       * Quaternion.CreateFromAxisAngle(Vector3.UnitX, sway)
                       * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, sway * 0.6f);
            Pilot.Orientation = Quaternion.Normalize(Quaternion.Slerp(_rescueQ0, target, Rescue.Upright));
            // La voile principale se dégonfle : elle retombe derrière le pilote (la vue la montre perdre sa forme puis la masque).
            var rest = RestCanopyTransform(0f, Rescue.MainDeflation * Spec.LineLength * 0.6f);
            Canopy.Position = Pilot.Position + Vector3.Transform(rest.Origin, Pilot.Orientation);
            Canopy.Orientation = Quaternion.Normalize(Pilot.Orientation * rest.Rotation);
            Canopy.Velocity = v;
            Canopy.AngularVelocity = Vector3.Zero;
            UpdateTelemetry(dt);
            Recenter();
            if (HeightAboveGround() <= RescueChute.TouchdownHeightM) RescueTouchdown();
        }

        /// <summary>Posé sous secours : pilote debout au sol, voile principale étalée à côté (pose de l'étalage, prête à
        /// être remballée). Le secours est à remballer avant de repartir.</summary>
        void RescueTouchdown()
        {
            float vz = Rescue.Vz;
            float speed = Rescue.Drift.Length();
            Rescue.Land(vz);
            Vector3 feet = PilotWorldPosition() - new Vector3(0f, RescueChute.TouchdownHeightM, 0f);
            PrepareLaunch(feet, HeadingDeg * SimMath.Deg2Rad);
            // Pose en repère LOCAL (comme Canopy.Position) : InflationCanopyTransform() rend le repère monde, qui posait la voile
            // à des centaines de mètres du pilote (une longue suspente blanche jusqu'au bord de l'écran, caméra tirée vers elle).
            InflationPoseLocal(out var canopyQ, out var canopyOrigin);
            Canopy.Orientation = canopyQ;
            Canopy.Position = canopyOrigin;
            Canopy.PrevPosition = Canopy.Position;
            Canopy.PrevOrientation = Canopy.Orientation;
            Canopy.Velocity = Vector3.Zero;
            Canopy.AngularVelocity = Vector3.Zero;
            Pilot.Velocity = Vector3.Zero;
            Pilot.AngularVelocity = Vector3.Zero;
            FeetOnGround = true;
            PilotState.Standing = true;
            PilotState.Lying = false;
            TouchdownVz = -vz;
            TouchdownSpeed = speed;
            LastImpactSpeed = vz;
            SetState(State.Landed);
            EventText = Rescue.HardLanding ? "EVENT_RESCUE_HARD" : "EVENT_RESCUE_LANDED";
        }

        /// <summary>Voile remise dans le sac, quel que soit l'état (en vol, au sol, posé, crash, étalée) : départ du
        /// jeu, téléportation, retour à pied. Ensuite BeginSpreading est toujours accepté.</summary>
        public void PackAway(Vector3 worldPos)
        {
            Rescue.Reset();   // v20 : un secours posé est remballé avec la voile : au départ suivant, il est prêt (refonte : aussi ouvert)
            Stowage = WingStowage.Spread;
            PrepareLaunch(worldPos, 0f);   // reconstruit les suspentes et remet l'état à zéro (Inflating)
            Stowage = WingStowage.Packed;
            FoldProgress = 1f;
        }

        /// <summary>Directement en vol (tests, menus de sites en l'air) : vitesse de trim.</summary>
        public void StartInFlight(Vector3 worldPos, float heading, float speed = 10.5f)
        {
            Rescue.Reset();   // un secours ouvert ou posé ne survit pas à un nouveau départ en vol (« Recommencer », menus de sites)
            Stowage = WingStowage.Spread;
            FoldProgress = 0f;
            ApplyMasses(Atmosphere.AirDensity(worldPos.Y));
            SetOrigin(worldPos);
            ResetControlsState();
            BuildLines();
            ClearGroundPose(false);   // V33-RETRY-POSE : pas de corps couché ni de voile fermée d'un crash précédent
            var yaw = Yaw(heading);
            var rest = RestCanopyTransform();
            Pilot.Position = Vector3.Zero;
            Pilot.Orientation = yaw;
            Canopy.Orientation = yaw * rest.Rotation;
            Canopy.Position = Vector3.Transform(rest.Origin, yaw);
            var fwd = Vector3.Transform(new Vector3(0f, 0f, -1f), yaw);
            var air = Atmosphere.WindAt(worldPos, (float)TimeS);
            Pilot.Velocity = fwd * speed + new Vector3(0f, -1.2f, 0f) + air;
            Canopy.Velocity = Pilot.Velocity;
            Pilot.AngularVelocity = Vector3.Zero;
            Canopy.AngularVelocity = Vector3.Zero;
            for (int i = 0; i < Panels; i++) { PanelInflation[i] = 1f; _heldCollapse[i] = false; PanelAlphaLp[i] = 0.1f; PanelStall[i] = 0f; }
            // Commandes réelles relâchées : un frein ou une sellette tenus au vol précédent (spirale) déséquilibraient le nouveau départ.
            BrakeLeft = BrakeRight = Speedbar = RearRiserLeft = RearRiserRight = WeightShiftActual = EarsPull = BPull = 0f;
            _touchedDown = false;
            _hintRaised = false;
            ApproachDetected = false;
            ApproachFailKey = "";
            TouchdownVz = TouchdownSpeed = TouchdownLateral = TouchdownAligned = 0f;
            TouchdownStalled = false;
            _restS = 0f;
            SetState(State.Flying);
            _flightTime = 10f;
        }

        /// <summary>V33-RETRY-POSE (fonction de remise à zéro seulement, modèle de vol inchangé) : état du crash et du relevé
        /// remis à zéro à chaque départ (PrepareLaunch : étalage, remise en place, téléportation via PackAway, relance ;
        /// StartInFlight). Avant, la fraction couchée, la pose, la fermeture de la voile et les minuteries du crash survivaient
        /// à « Recommencer » pendant le relevé : la vue couchait encore le corps et y attachait la voile (voile étirée).
        /// `standing` : pose debout (départ au sol) ou assise (départ en vol).</summary>
        void ClearGroundPose(bool standing)
        {
            CrashTimeS = 0f;
            LyingFraction = 0f;
            PilotAtRest = false;
            _standingUp = false;
            _restS = 0f;
            _gatherS = 0f;
            _gathered = false;
            _slackTimer = 0f;
            _couchedS = 0f;
            _airTimer = 0f;
            CollapsedFraction = 0f;
            Stalled = false;
            TouchdownVz = TouchdownSpeed = TouchdownLateral = TouchdownAligned = 0f;
            TouchdownStalled = false;
            LastImpactSpeed = 0f;
            if (standing)
            {
                // Corps et voile immobiles (vitesses du crash ou de la glissade oubliées), sans pas précédent à interpoler.
                Canopy.Velocity = Vector3.Zero;
                Canopy.AngularVelocity = Vector3.Zero;
                Pilot.AngularVelocity = Vector3.Zero;
                Pilot.PrevPosition = Pilot.Position;
                Pilot.PrevOrientation = Pilot.Orientation;
                Canopy.PrevPosition = Canopy.Position;
                Canopy.PrevOrientation = Canopy.Orientation;
                _flightTime = 0f;
            }
            PilotState = new PilotPose { Hands = HandsTask.Brakes, KneeAngleDeg = 90f, LoadFactor = 1f, Standing = standing };
        }

        void ResetControlsState()
        {
            _windSampled = false;
            _windPrevValid = false;
            _pilotVelValid = false;
            _gustAccel = Vector3.Zero;
            GLoad = 1f;
            Acro.Reset();
            AcroDetect.Reset();
            for (int i = 0; i < _contactPrev.Length; i++) _contactPrev[i] = false;
        }

        void SetOrigin(Vector3 worldPos)
        {
            OriginX = worldPos.X;
            OriginY = worldPos.Y;
            OriginZ = worldPos.Z;
        }

        void SetState(State s)
        {
            if (CurrentState != s)
            {
                CurrentState = s;
                StateChanged?.Invoke(s);
            }
        }

        /// <summary>Événement du tick (le plus important l'emporte).</summary>
        void Raise(string key, int priority)
        {
            if (priority >= _eventPriority)
            {
                EventText = key;
                _eventPriority = priority;
            }
        }

        public Vector3 ToWorld(Vector3 local)
            => new Vector3((float)(OriginX + local.X), (float)(OriginY + local.Y), (float)(OriginZ + local.Z));

        public Vector3 PilotWorldPosition() => ToWorld(Pilot.Position);

        public Vector3 CanopyWorldPosition() => ToWorld(Canopy.Position);

        float GroundAtLocal(Vector3 local)
        {
            var w = ToWorld(local);
            float h = Hf.Contains(w.X, w.Z) ? Hf.HeightAt(w.X, w.Z) : 0f;
            return (float)(MathF.Max(h, LakeLevel) - OriginY);
        }

        // =====================================================================
        // Rangement de la voile
        // =====================================================================

        /// <summary>Peut-on plier la voile ? Au sol seulement, voile non gonflée. Après un crash ou un posé raté, le pilote
        /// est couché : il faut d'abord le relever (état Landed) pour ranger la voile. v20 : pas tant que le secours posé
        /// n'est pas remballé (sinon la voile est rangée, le secours reste dehors et indisponible sans explication).</summary>
        public bool CanFold => Stowage == WingStowage.Spread && !Rescue.Used &&
            (CurrentState == State.Landed || CurrentState == State.Aborted ||
             (CurrentState == State.Inflating && InflationAngle < 0.05f));

        /// <summary>Commence le pliage (~15 s, FoldFast pour accélérer).</summary>
        public bool StartFolding()
        {
            if (!CanFold) return false;
            Stowage = WingStowage.Folding;
            return true;
        }

        /// <summary>Étale la voile (pliée ou en cours de pliage) au point et au cap donnés ;
        /// à la fin (~8 s), le pilote est prêt au décollage (état Inflating).</summary>
        public bool BeginSpreading(Vector3 worldPos, float heading)
        {
            if (Stowage == WingStowage.Spread || Stowage == WingStowage.Spreading) return false;
            if (CurrentState == State.Flying || CurrentState == State.Ground) return false;
            if (!PilotUpright) return false;   // § 4 : pas d'étalage ni de gonflage tant que le pilote est couché ou se relève
            Stowage = WingStowage.Spreading;
            _spreadPos = worldPos;
            _spreadHeading = heading;
            // Cobra (v29) : la voile s'étale devant le pilote (dès l'animation, pour ne pas sauter à la fin).
            if (CobraChosen) Style = LaunchStyle.Face;
            return true;
        }

        /// <summary>Choisit (ou annule) le cobra avant l'étalage. Refusé hors sac : le cobra se choisit au sol, voile rangée.</summary>
        public bool SetCobraChosen(bool on)
        {
            if (on && Stowage != WingStowage.Packed) return false;
            CobraChosen = on;
            return true;
        }

        /// <summary>Verdict du cobra pour un étalage au point `worldPos`, cap `heading` (rad) : le pilote fait face à la voile,
        /// donc le vent doit venir de son dos (direction du regard = fwd(heading)).</summary>
        public CobraVerdict CobraVerdictAt(Vector3 worldPos, float heading, out float headMs)
        {
            var w = Atmosphere.WindAt(worldPos + new Vector3(0f, CobraLaunch.WindHeightM, 0f), (float)TimeS);
            var back = new Vector3(MathF.Sin(heading), 0f, -MathF.Cos(heading));
            return CobraLaunch.Evaluate(w, back, out headMs, out _);
        }

        /// <summary>Étalage immédiat (v26, remise en place d'une leçon) : la voile, au sac, est posée étalée au point et au cap
        /// donnés, prête au décollage (état Inflating), sans l'animation d'étalage de BeginSpreading. Refusé si la voile n'est
        /// pas au sac (après PackAway, elle l'est toujours).</summary>
        public bool SpreadNow(Vector3 worldPos, float heading)
        {
            if (Stowage != WingStowage.Packed) return false;
            Stowage = WingStowage.Spread;
            FoldProgress = 0f;
            return PrepareLaunch(worldPos, heading);
        }

        void StepStowage(float dt)
        {
            float k = FoldFast ? FoldFastFactor : 1f;
            if (Stowage == WingStowage.Folding)
            {
                FoldProgress = MathF.Min(1f, FoldProgress + dt * k / FoldDurationS);
                if (FoldProgress >= 1f)
                {
                    Stowage = WingStowage.Packed;
                    // Rangée : état propre (le cobra se rechoisit, la voile reprend le dos voile).
                    CobraChosen = false;
                    _cobraOn = false;
                    Style = LaunchStyle.Back;
                    Raise("EVENT_WING_PACKED", 1);
                }
            }
            else if (Stowage == WingStowage.Spreading)
            {
                FoldProgress = MathF.Max(0f, FoldProgress - dt * k / SpreadDurationS);
                if (FoldProgress <= 0f)
                {
                    Stowage = WingStowage.Spread;
                    PrepareLaunch(_spreadPos, _spreadHeading);
                    Raise("EVENT_WING_SPREAD", 1);
                }
            }
        }

        // =====================================================================
        // Pas de simulation
        // =====================================================================

        public void Step(float dt)
        {
            TimeS += dt;
            if (Rescue.Open && CurrentState != State.Rescue) Rescue.Reset();   // secours resté ouvert sans l'état : remis au repos
            if (Rescue.Open) { StepRescue(dt); return; }   // secours ouvert : la voile principale ne vole plus (v19)
            EventText = "";
            _eventPriority = 0;
            MaxPenetration = 0f;
            if (CurrentState != State.Ground) _assistBrake = 0f;
            UpdateControls(dt);
            StepStowage(dt);
            // Course au sol (gonflage, décollage) : sa durée à pleine course conseille le décollage raté (LaunchFailKey).
            if ((CurrentState == State.Inflating || CurrentState == State.Ground) && RunInput > 0.05f) _runS += dt * RunInput;
            switch (CurrentState)
            {
                case State.Inflating:
                    if (Stowage == WingStowage.Spread) StepInflation(dt);
                    break;
                case State.Ground:
                case State.Flying:
                case State.Settling:
                case State.Crashed:
                    SampleWind(dt);
                    if (CurrentState == State.Ground)
                    {
                        InflationHeading += SteerInput * dt * 0.8f;
                        if (LaunchAssist) AssistGroundHandling();
                    }
                    PrepareTick();
                    Acro.Tick(this, dt);
                    float h = dt / Substeps;
                    _aeroEnergy = 0.0;
                    for (int s = 0; s < Substeps; s++) { Substep(h); GuardFinite(); }
                    AeroPower = (float)(_aeroEnergy / dt);
                    UpdateInflationStates(dt);
                    if (Collapsing) LayCanopy(dt);
                    // Au sol (voile qui retombe ou tombée) : les suspentes restent à leur longueur au pas près, le solveur
                    // souple laissant parfois 1 % d'allongement sous le contact du relief.
                    if (Collapsing || CurrentState == State.Ground) ProjectLinesOnly(3);
                    UpdateState(dt);
                    if (CurrentState == State.Crashed) UpdateCrash(dt);
                    Recenter();
                    break;
            }
            GuardFinite();
            if (CurrentState == State.Landed || CurrentState == State.Crashed) UpdateRighting(dt);
            UpdateTelemetry(dt);
            AcroDetect.Update(this, dt);
            UpdatePilotPhase();
            UpdateWater(dt);
        }

        // =====================================================================
        // Machine à états du pilote au sol (retours de vol 10/12, § 4)
        // =====================================================================

        /// <summary>Phase du pilote : en l'air (vol, secours, arbre), couché après une chute (Down), en train de se relever
        /// (Recovering), debout et prêt à gonfler (Ready). Aucun gonflage ni décollage hors de Ready.</summary>
        public enum PilotPhase { Airborne, Down, Recovering, Ready }

        /// <summary>Événements de la machine : PilotDown (chute), PilotRecover (début du relevé), PilotReady (debout, prêt).</summary>
        public enum PilotEvent { PilotDown, PilotRecover, PilotReady }

        /// <summary>Une transition de la machine à états du pilote vient d'avoir lieu.</summary>
        public event Action<PilotEvent> PilotEventRaised;

        /// <summary>Durée minimale (s) pendant laquelle le pilote reste couché après une chute, même s'il est immobile tout de
        /// suite : on ne se relève pas instantanément (couché réaliste ; le relevé dure ensuite CrashLieS).</summary>
        public const float CrashMinDownS = 2.5f;

        public PilotPhase PilotPhaseNow
        {
            get
            {
                switch (CurrentState)
                {
                    case State.Crashed: return _standingUp ? PilotPhase.Recovering : PilotPhase.Down;
                    case State.Flying:
                    case State.Rescue:
                    case State.InTree: return PilotPhase.Airborne;
                    default: return PilotPhase.Ready;
                }
            }
        }

        /// <summary>Le pilote est debout (ni couché ni en train de se relever) : seul cas où gonfler et décoller sont permis.</summary>
        public bool PilotUpright => PilotPhaseNow != PilotPhase.Down && PilotPhaseNow != PilotPhase.Recovering;

        PilotPhase _prevPhase = PilotPhase.Ready;

        void UpdatePilotPhase()
        {
            var now = PilotPhaseNow;
            if (now == _prevPhase) return;
            var was = _prevPhase;
            _prevPhase = now;
            if (now == PilotPhase.Down) PilotEventRaised?.Invoke(PilotEvent.PilotDown);
            else if (now == PilotPhase.Recovering) PilotEventRaised?.Invoke(PilotEvent.PilotRecover);
            else if (now == PilotPhase.Ready && (was == PilotPhase.Down || was == PilotPhase.Recovering)) PilotEventRaised?.Invoke(PilotEvent.PilotReady);
        }

        // =====================================================================
        // Amerrissage dans le lac : récupération rapide (décision client 2026-12-10), pas de nage
        // =====================================================================

        /// <summary>Temps (s) passé au sol sur l'eau avant que le pilote soit remis sur la berge.</summary>
        public const float WaterRecoverS = 3f;
        /// <summary>Distance maximale (m) de recherche de la berge.</summary>
        public const float ShoreSearchMaxM = 1500f;
        /// <summary>Marge (m) au-dessus du niveau du lac pour que le point soit une berge (au sec).</summary>
        public const float ShoreDryM = 1.0f;

        /// <summary>Temps passé posé sur l'eau (s).</summary>
        public float WaterS { get; private set; }
        /// <summary>Nombre de récupérations sur la berge depuis le début de la session.</summary>
        public int WaterRecoveries { get; private set; }

        /// <summary>Le pilote est posé (ou tombé) sur le lac.</summary>
        public bool OnWater => LakeLevel > -1000f && Hf != null && FeetOnGround
                               && (CurrentState == State.Landed || CurrentState == State.Crashed || CurrentState == State.Settling)
                               && TerrainUnderPilot() < LakeLevel + 0.3f;

        float TerrainUnderPilot()
        {
            var w = PilotWorldPosition();
            return Hf.Contains(w.X, w.Z) ? Hf.HeightAt(w.X, w.Z) : float.MaxValue;
        }

        void UpdateWater(float dt)
        {
            if (!OnWater) { WaterS = 0f; return; }
            if (WaterS <= 0f) Raise("EVENT_WATER_LANDING", 9);
            WaterS += dt;
            if (WaterS >= WaterRecoverS) RecoverToShore();
        }

        /// <summary>Berge sèche la plus proche d'un point (monde) : recherche en anneaux, au sec (ShoreDryM) et sans pente
        /// forte. Faux si aucune berge dans ShoreSearchMaxM. Pure, testée.</summary>
        public static bool FindShore(Heightfield hf, float lakeLevel, float x, float z, out Vector3 shore)
        {
            shore = Vector3.Zero;
            if (hf == null) return false;
            for (float r = 4f; r <= ShoreSearchMaxM; r += 4f)
            {
                int n = Math.Max(12, (int)(r * 0.5f));
                if (n > 96) n = 96;
                float bestH = float.MaxValue;
                bool found = false;
                for (int i = 0; i < n; i++)
                {
                    float a = i * (2f * MathF.PI / n);
                    float qx = x + MathF.Cos(a) * r, qz = z + MathF.Sin(a) * r;
                    if (!hf.Contains(qx, qz, 8f)) continue;
                    float h = hf.HeightAt(qx, qz);
                    if (h < lakeLevel + ShoreDryM) continue;
                    // pas de pente forte ni de berge mouillée à côté : on prend la plus basse (au plus près de l'eau)
                    if (MathF.Abs(hf.HeightAt(qx + 2f, qz) - h) > 1.2f || MathF.Abs(hf.HeightAt(qx, qz + 2f) - h) > 1.2f) continue;
                    if (hf.HeightAt(qx - 2f, qz - 2f) < lakeLevel + 0.3f) continue;
                    if (h < bestH) { bestH = h; shore = new Vector3(qx, h, qz); found = true; }
                }
                if (found) return true;
            }
            return false;
        }

        /// <summary>Remet le pilote debout sur la berge la plus proche, voile étalée à côté (à re-ranger), secours rangé :
        /// pas de nage. Le pilote est face à l'intérieur des terres. Faux si aucune berge n'est trouvée.</summary>
        public bool RecoverToShore()
        {
            var w = PilotWorldPosition();
            if (!FindShore(Hf, LakeLevel, w.X, w.Z, out var shore)) return false;
            float heading = MathF.Atan2(shore.X - w.X, -(shore.Z - w.Z));   // du lac vers la berge, comme le cap (0 = nord)
            Rescue.Reset();
            Stowage = WingStowage.Spread;
            PrepareLaunch(shore, heading);
            WaterS = 0f;
            WaterRecoveries++;
            Raise("EVENT_WATER_RECOVERED", 10);
            return true;
        }

        /// <summary>Garde-fou : aucun NaN ni infini ne sort de la simulation. Un corps dont la pose ou la vitesse n'est plus finie
        /// (divergence numérique, par exemple une voile retournée hors de sa pose au sol) revient à sa pose de repos au
        /// pilote, sans vitesse ; la voile est reprise par ses suspentes au pas suivant. Hors ce cas, rien ne change.</summary>
        void GuardFinite()
        {
            if (!FiniteVec(Pilot.Position) || !FiniteVec(Pilot.Velocity) || !FiniteVec(Pilot.AngularVelocity) || !FiniteQuat(Pilot.Orientation))
            {
                Pilot.Position = FiniteVec(Pilot.PrevPosition) ? Pilot.PrevPosition : new Vector3(0f, 0.95f, 0f);
                Pilot.PrevPosition = Pilot.Position;
                Pilot.Velocity = Vector3.Zero;
                Pilot.AngularVelocity = Vector3.Zero;
                if (!FiniteQuat(Pilot.Orientation)) Pilot.Orientation = Quaternion.Identity;
                Pilot.UpdateMassCache();
            }
            for (int k = 0; k < Panels; k++)
                if (!FiniteVec(PanelForce[k])) PanelForce[k] = Vector3.Zero;
            if (!FiniteVec(Canopy.Position) || !FiniteVec(Canopy.Velocity) || !FiniteVec(Canopy.AngularVelocity) || !FiniteQuat(Canopy.Orientation))
            {
                var rest = RestCanopyTransform();
                Canopy.Orientation = Quaternion.Normalize(Pilot.Orientation * rest.Rotation);
                Canopy.Position = Pilot.Position + Vector3.Transform(rest.Origin, Pilot.Orientation);
                Canopy.PrevPosition = Canopy.Position;
                Canopy.PrevOrientation = Canopy.Orientation;
                Canopy.Velocity = Vector3.Zero;
                Canopy.AngularVelocity = Vector3.Zero;
                Canopy.UpdateMassCache();
                _lastPitch = float.NaN;   // suspentes recalculées au prochain pas
            }
        }

        static bool FiniteVec(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
        static bool FiniteQuat(Quaternion q) => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W);

        /// <summary>Activité des commandes du pilote (0..1, v29) : tenir les freins, l'accélérateur, la sellette ou les élévateurs.
        /// Le vol est calme (récupération d'énergie) quand elle reste sous EnergyRules.CalmActivity.</summary>
        public float CommandActivity()
            => EnergyRules.Activity(CmdBrakeLeft, CmdBrakeRight, CmdSpeedbar, WeightShift, BigEars, CmdRearRiserLeft, CmdRearRiserRight);

        void UpdateControls(float dt)
        {
            // Fatigue (v29) : freins un peu moins forts, réactions un peu retardées sous le seuil d'énergie.
            float brakeMul = (float)EnergyRules.BrakeFactor(PilotEnergy);
            float lag = (float)EnergyRules.ControlRateFactor(PilotEnergy);
            float bl = SimMath.Clamp(MathF.Max(CmdBrakeLeft * brakeMul, _assistBrake), 0f, 1f);
            float br = SimMath.Clamp(MathF.Max(CmdBrakeRight * brakeMul, _assistBrake), 0f, 1f);
            // Mains sur les B : elles ne freinent plus (poignées en main, bras hauts). Les oreilles (A') ne
            // bloquent PAS les freins : on peut freiner d'un côté ou des deux pendant les oreilles.
            if (BStall) { bl = 0f; br = 0f; }
            BrakeLeft = SimMath.MoveToward(BrakeLeft, bl, dt * BrakeRate * lag);
            BrakeRight = SimMath.MoveToward(BrakeRight, br, dt * BrakeRate * lag);
            float bar = SimMath.Clamp(CmdSpeedbar, 0f, 1f);
            Speedbar = SimMath.MoveToward(Speedbar, bar, dt * (bar > Speedbar ? SpeedbarRate : SpeedbarReleaseRate) * lag);
            RearRiserLeft = SimMath.MoveToward(RearRiserLeft, SimMath.Clamp(CmdRearRiserLeft, 0f, 1f), dt * RiserRate * lag);
            RearRiserRight = SimMath.MoveToward(RearRiserRight, SimMath.Clamp(CmdRearRiserRight, 0f, 1f), dt * RiserRate * lag);
            WeightShiftActual = SimMath.MoveToward(WeightShiftActual, SimMath.Clamp(WeightShift, -1f, 1f), dt * ShiftRate * 2f * lag);
            bool air = CurrentState == State.Flying;
            EarsPull = SimMath.MoveToward(EarsPull, BigEars && air ? 1f : 0f, dt * EarsRate * (BigEars ? 1f : 2f));
            BPull = SimMath.MoveToward(BPull, BStall && air ? 1f : 0f, dt * (BStall ? BStallRate : 2.5f));
        }

        void SampleWind(float dt)
        {
            float t = (float)TimeS;
            for (int i = 0; i < Panels; i++)
                _wind[i] = Atmosphere.WindAt(ToWorld(Canopy.ToWorld(PanelPos[i])), t);
            _wind[Panels] = Atmosphere.WindAt(ToWorld(Canopy.Position), t);
            _wind[Panels + 1] = Atmosphere.WindAt(ToWorld(Pilot.Position), t);
            // Accélération de l'air au centre de la voile : une rafale met en mouvement
            // la masse apparente (force M_a·dw/dt, Lissaman & Brown).
            var gust = _windPrevValid ? (_wind[Panels] - _windCenterPrev) / dt : Vector3.Zero;
            float gl = gust.Length();
            if (gl > 30f) gust *= 30f / gl;
            _gustAccel = gust;
            _windCenterPrev = _wind[Panels];
            _windPrevValid = true;
            _windSampled = true;
        }

        /// <summary>Grandeurs constantes pendant le tick : densité, masses, suspentes, volets,
        /// vrillage, détection large des contacts.</summary>
        void PrepareTick()
        {
            _rho = Atmosphere.AirDensity((float)(OriginY + Canopy.Position.Y));
            _rhoPilot = Atmosphere.AirDensity((float)(OriginY + Pilot.Position.Y));
            if (MathF.Abs(_rho - _rhoMass) > 2e-4f) ApplyMasses(_rho);
            if (Collapsing) DeflateMasses();
            UpdateLineLengths();
            _broken = SimMath.Smoothstep(0.35f, 0.8f, BPull);
            float dCasym = 0.5f * (RearRiserLeft - RearRiserRight) * Spec.RearRiserMaxCm * 0.01f;
            for (int i = 0; i < Panels; i++)
            {
                float eta = PanelEta[i];
                float travel = MathF.Max((eta < 0f ? BrakeLeftCm : BrakeRightCm) - Spec.BrakeFreePlayCm, 0f);
                float other = MathF.Max((eta < 0f ? BrakeRightCm : BrakeLeftCm) - Spec.BrakeFreePlayCm, 0f);
                float sym = MathF.Min(travel, other);
                float asym = travel - sym;
                float cap = Spec.BrakeAsymCapCm;
                // Surcroît asymétrique saturé (§ 15.19), seulement sur un caisson en écoulement attaché : un panneau
                // décroché n'a plus de bout d'aile qui « rentre » (σ du tick précédent).
                float aero = travel + (Spec.BrakeAsymGain - 1f) * cap * MathF.Tanh(asym / cap) * (1f - PanelStall[i]);
                float te = aero * 0.01f * Spec.BrakeTeRatio * BrakeSpanWeight(eta);
                float teReal = travel * 0.01f * Spec.BrakeTeRatio * BrakeSpanWeight(eta);
                PanelFlap[i] = MathF.Atan(te / (Spec.FlapChord * PanelChord[i]));
                PanelFlapStall[i] = MathF.Atan(teReal / (Spec.FlapChord * PanelChord[i]));
                // Élévateur arrière tiré d'un seul côté : la voile se vrille (+ = cabré de ce côté).
                float side = eta < 0f ? dCasym : -dCasym;
                _twist[i] = side / _dzAC * SimMath.Smoothstep(0.05f, 0.6f, MathF.Abs(eta));
            }
            // Détection large : un obstacle à portée de la voile ou du pilote pendant ce tick ?
            var pc = Canopy.Position;
            var pp = Pilot.Position;
            float speed = MathF.Max(Canopy.Velocity.Length(), Pilot.Velocity.Length());
            float reach = 0.5f * Vector3.Distance(pc, pp) + 0.5f * Spec.FlatSpan + 1.5f + speed * 0.02f;
            _obstaclesNear = !(Obstacles is NoObstacles) && Obstacles.Overlap(ToWorld(0.5f * (pc + pp)), reach, out _);
            float margin = 1.5f + speed * 0.02f;
            for (int k = 0; k < Panels; k++)
            {
                var le = Canopy.ToWorld(LeadingEdge[k]);
                var te = Canopy.ToWorld(TrailingEdge[k]);
                _groundNear[2 * k] = le.Y - GroundAtLocal(le) < margin;
                _groundNear[2 * k + 1] = te.Y - GroundAtLocal(te) < margin;
            }
            for (int i = 0; i < _contactNow.Length; i++) _contactNow[i] = false;
        }

        /// <summary>Répartition du braquage des freins en envergure : nul au centre, maximal
        /// vers les ¾ de la demi-envergure, un peu moindre au bout (cascade des freins). [E]</summary>
        static float BrakeSpanWeight(float eta)
        {
            float a = MathF.Abs(eta);
            return SimMath.Smoothstep(0.05f, 0.75f, a) * (1f - 0.2f * SimMath.Smoothstep(0.85f, 1f, a));
        }

        void Substep(float h)
        {
            ApplyForces(h);
            Canopy.Integrate(h);
            Pilot.Integrate(h);
            SolveLines(h);
            SolveGround(h);
            SolveContacts(h);
            // Pilote tombé, pieds au sol : le contact est inélastique. Une traction ascendante (la voile qui freine en
            // tombant, suspentes tendues) ne le fait pas rebondir : pas de vitesse verticale positive après le contact.
            if (CurrentState == State.Crashed && FeetOnGround && Pilot.Position.Y > Pilot.PrevPosition.Y)
                Pilot.PrevPosition = new Vector3(Pilot.PrevPosition.X, Pilot.Position.Y, Pilot.PrevPosition.Z);
            Canopy.UpdateVelocities(h);
            Pilot.UpdateVelocities(h);
        }

        void ApplyForces(float h)
        {
            float rho = _rho;
            Canopy.Force += new Vector3(0f, -G * Canopy.GravityMass, 0f);
            Pilot.Force += new Vector3(0f, -G * Pilot.GravityMass, 0f);
            // Rafale : la masse apparente et l'air enfermé suivent l'accélération de l'air.
            if (_gustAccel != Vector3.Zero)
                Canopy.Force += Canopy.AddedMassWorld(_gustAccel) + (Canopy.Mass - Canopy.GravityMass) * _gustAccel;
            double power = 0.0;
            int stalledCount = 0;
            var f = Canopy.DirToWorld(new Vector3(0f, 0f, -1f));
            var omega = Canopy.AngularVelocity;
            for (int i = 0; i < Panels; i++)
            {
                var p14 = Canopy.ToWorld(PanelPos[i]);
                var p34 = Canopy.ToWorld(PanelPos34[i]);
                var n = Canopy.DirToWorld(PanelNormal[i]);
                var s = Canopy.DirToWorld(PanelSpan[i]);
                var w = _wind[i] - Canopy.PointVelocity(p34);
                var wp = w - s * Vector3.Dot(w, s);
                float v = wp.Length();
                if (v < 0.05f)
                {
                    PanelForce[i] = Vector3.Zero;
                    continue;
                }
                var wHat = wp / v;
                float alpha = MathF.Atan2(Vector3.Dot(wp, n), -Vector3.Dot(wp, f)) + _twist[i];
                // Vrillage aéroélastique (§ 15.21) : hors du centre, un caisson dont l'incidence dépasse celle du centre se
                // vrille (le tissu cède) et soulage une fraction de l'écart. Une voile souple n'a pas de demi-aile rigide.
                if (Spec.AeroelasticRelief > 0f)
                {
                    float centre = 0.5f * (PanelAlphaLp[Panels / 2 - 1] + PanelAlphaLp[Panels / 2]);
                    float excess = alpha - centre;
                    if (excess > 0f) alpha -= Spec.AeroelasticRelief * SimMath.Smoothstep(0.2f, 0.6f, MathF.Abs(PanelEta[i])) * excess;
                }
                PanelAlpha[i] = alpha;
                // Décollement DYNAMIQUE (Beddoes-Leishman simplifié) : la part décollée σ suit sa
                // valeur statique avec un retard de T_f demi-cordes parcourues ; un profil qui
                // pivote vite décroche plus tard et se recolle plus tard.
                float sigStatic = StaticSeparation(alpha, PanelFlapStall[i], _broken);
                float tau = Spec.SeparationLag * 0.5f * PanelChord[i] / MathF.Max(v, 3f);
                float sigma = PanelStall[i] + (sigStatic - PanelStall[i]) * MathF.Min(1f, h / tau);
                PanelStall[i] = sigma;
                Coefficients(alpha, PanelFlap[i], sigma, out float cl, out float cd, out float cm);
                if (sigma > 0.5f) stalledCount++;
                // Caisson partiellement fermé : la partie gonflée garde ses coefficients
                // (portance ∝ infl^1,5 : la corde utile ET la cambrure diminuent), le tissu
                // replié n'est plus qu'une traînée, appliquée au milieu de la corde.
                float infl = PanelInflation[i];
                float inflLift = infl * MathF.Sqrt(infl);
                cl *= inflLift;
                cm *= inflLift + (1f - inflLift) * sigma;   // décroché : le tissu reste une plaque
                // Affaissement : un tissu replié n'offre plus de surface au vent (traînée ∝ pression).
                cd *= Collapsing ? infl : 0.4f + 0.6f * infl;
                float cdFold = (1f - infl) * (_earsFold[i] ? Spec.BigEarsDrag : Spec.CollapsedDrag);
                var liftDir = Vector3.Cross(wHat, s);
                float q = 0.5f * rho * v * v;
                float qs = q * PanelArea[i];
                var force = (liftDir * cl + wHat * cd) * qs;
                if (Collapsing) cdFold *= SettleFoldDrag;
                var fold = wHat * (cdFold * qs);
                var moment = s * (cm * qs * PanelChord[i]);
                var pMid = Canopy.ToWorld(0.5f * (PanelPos[i] + PanelPos34[i]));
                // Énergie (§ 15.16) : l'incidence et la portance sont prises aux ¾ de corde (effet de tangage), mais la
                // force est appliquée au ¼. Hors du vent relatif au point d'application, la portance peut pousser contre
                // l'air : la puissance fournie au tissu dépasse alors ce que le vent peut fournir (ω² · portance, sans
                // limite, au-delà de l'amortissement linéaire). On retire cette composante contre le vent relatif local.
                force = NoInjection(force, _wind[i] - Canopy.PointVelocity(p14));
                fold = NoInjection(fold, _wind[i] - Canopy.PointVelocity(pMid));
                PanelForce[i] = force + fold;
                Canopy.AddForceAt(force, p14);
                Canopy.AddForceAt(fold, pMid);
                Canopy.Torque += moment;
                power += Vector3.Dot(force, Canopy.PointVelocity(p14) - _wind[i]) + Vector3.Dot(fold, Canopy.PointVelocity(pMid) - _wind[i]) + Vector3.Dot(moment, omega);
            }
            Stalled = stalledCount >= Panels / 2;
            Acro.Substep(this, h);
            if ((Recovering && _handsUpS > ReleaseDelayS || _releaseCalm > 0f) && !Acro.Settling)
            {
                // Reprise mains hautes : lacet et roulis résiduels s'éteignent (le tangage, lui, fait l'abattée et reste libre).
                var ir = Canopy.InertiaTotal;
                var wr = Vector3.Transform(Canopy.AngularVelocity, Quaternion.Conjugate(Canopy.Orientation));
                var tr = new Vector3(-ReleasePitchDamping * ir.X * wr.X, -ReleaseSpinDamping * ir.Y * wr.Y, -ReleaseSpinDamping * ir.Z * wr.Z);
                Canopy.Torque += Vector3.Transform(tr, Canopy.Orientation);
                // Reprise qui traîne : le poids du pilote, sous la voile, la ramène au-dessus de lui (pendule), légèrement piquée.
                if (_releaseCalm > 0f) Recentre(_releaseCalm);
            }
            // Amortissement structurel de la voile (WingSpec.AngularDamping) : couple −k·I·ω sur le roulis (axe
            // de corde, z) et le tangage (axe d'envergure, x) seulement ; le lacet (axe y) reste libre pour le virage.
            // Amortissement de roulis transmis par la sellette (v30, Harness.RollDamping) : couple −k·Iz·ω sur l'axe de corde.
            if (Spec.AngularDamping != 0f || Harness.RollDamping != 0f)
            {
                var iv = Canopy.InertiaTotal;
                var wb = Vector3.Transform(Canopy.AngularVelocity, Quaternion.Conjugate(Canopy.Orientation));
                wb.Y = 0f;
                var tb = wb * (-Spec.AngularDamping * (iv.X + iv.Y + iv.Z) / 3f);
                tb.Z -= Harness.RollDamping * iv.Z * wb.Z;
                Canopy.Torque += Vector3.Transform(tb, Canopy.Orientation);
            }
            // Stabilité de route (§ 15.20) : la voile se remet face à son vent relatif (stabilos, arc, pilote en dessous). Couple
            // de lacet −Cnβ · q · S · b · β autour de la normale de la voile ; β = dérapage au centre de la voile.
            if (Spec.YawStabilityCn != 0f && (CurrentState == State.Flying))
            {
                var wc = _wind[Panels] - Canopy.Velocity;
                var cfw = Vector3.Transform(-Vector3.UnitZ, Canopy.Orientation);
                var csw = Vector3.Transform(Vector3.UnitX, Canopy.Orientation);
                var cnw = Vector3.Transform(Vector3.UnitY, Canopy.Orientation);
                float vf = -Vector3.Dot(wc, cfw), vs = -Vector3.Dot(wc, csw);
                if (vf > 2f)
                {
                    float beta = MathF.Atan2(vs, vf);
                    float qv = 0.5f * _rho * (vf * vf + vs * vs);
                    Canopy.Torque += cnw * (-Spec.YawStabilityCn * qv * Spec.ProjectedArea * Spec.ProjectedSpan * beta);
                }
            }
            // Arrondi (§ 15.16) : près du sol, le freinage (frein appuyé à fond) fait traîner la voile et convertit sa vitesse
            // air : traînée de freinage ∝ commande², pendule pilote–voile par les suspentes. Hors arrondi, rien ne change.
            if ((CurrentState == State.Flying || CurrentState == State.Ground) && FlareHeight() < FlareHeightM)
            {
                float bAvg = 0.5f * (BrakeLeft + BrakeRight);
                var wRel = _wind[Panels] - Canopy.Velocity;
                float vRel = wRel.Length();
                if (bAvg > 0.02f && vRel > 1e-3f)
                {
                    // § 15.19 : l'arrondi est d'abord une PORTANCE (la voile monte vers son Cl max, le pilote passe devant),
                    // puis une traînée qui consomme la vitesse. Portance ⟂ vent relatif dans le plan de symétrie : elle ne
                    // fournit pas d'énergie, elle convertit la vitesse en freinage de la descente.
                    var wHat = wRel / vRel;
                    var span = Vector3.Transform(Vector3.UnitX, Canopy.Orientation);
                    var up = Vector3.Cross(wHat, span);
                    float ul = up.Length();
                    // Au sol (gonflage, course) : seulement un freinage franc (coup de frein à l'envol), pas la retenue
                    // légère de la temporisation.
                    float gate = CurrentState == State.Flying ? 1f : SimMath.Smoothstep(0.15f, 0.35f, bAvg);
                    if (ul > 1e-3f && gate > 0f)
                    {
                        up /= ul;
                        if (up.Y < 0f) up = -up;
                        float q = 0.5f * _rho * vRel * vRel * Spec.ProjectedArea;
                        Canopy.Force += up * (q * FlareDeltaCl * bAvg * gate);
                    }
                    Canopy.Force += wHat * (0.5f * _rho * vRel * vRel * FlareCdA * bAvg * bAvg);
                }
            }
            // Voile au sol (posée, en contact ou qui s'affaisse) : amortissement de rotation par frottement du tissu. Sans
            // lui, un contact du relief fait tourner la voile (9 à 30 rad/s), la portance des panneaux, décalée du point où
            // le vent est mesuré, injecte de l'énergie : la voile s'emballe (air relatif jusqu'à 93 m/s, pilote projeté).
            if (CurrentState == State.Ground || Collapsing)
            {
                // Seulement quand le tissu touche le relief (un bord au sol au pas précédent) : une voile en l'air ne freine pas.
                bool touching = false;
                for (int i = 0; i < Panels; i++) touching |= PanelTouching[i];
                if (touching || Collapsing)
                {
                var iv = Canopy.InertiaTotal;
                Canopy.Torque += -Canopy.AngularVelocity * (GroundSpinDamping * (iv.X + iv.Y + iv.Z) / 3f);
                }
            }
            // --- Pilote : traînée (pilote + sellette) ---
            var pw = _wind[Panels + 1] - Pilot.Velocity;
            float pv = pw.Length();
            // La sellette agit ici (v30) : traînée du corps et de la sellette × Harness.DragFactor.
            var pDrag = pw * (0.5f * _rhoPilot * pv * PilotCdA * Harness.DragFactor);
            Pilot.Force += pDrag;
            power += Vector3.Dot(pDrag, -pw);
            // --- Suspentes : traînée transverse (Cd ≈ 1 d'un cylindre), répartie aux deux bouts ---
            var shift = new Vector3(-WeightShiftActual * ShiftM, 0f, 0f);
            float lineCdA = Spec.LineCd * Spec.LineDiameter * Spec.TotalLineLength / 12f;
            var windMid = 0.5f * (_wind[Panels] + _wind[Panels + 1]);
            for (int k = 0; k < 12; k++)
            {
                var ln = Lines[k];
                var pa = Pilot.ToWorld(ln.PilotPoint + shift);
                var pb = Canopy.ToWorld(ln.CanopyPoint);
                var axis = SimMath.SafeNormalize(pb - pa);
                var vm = 0.5f * (Pilot.PointVelocity(pa) + Canopy.PointVelocity(pb));
                var rel = windMid - vm;
                var perp = rel - axis * Vector3.Dot(rel, axis);
                float pl = perp.Length();
                if (pl < 1e-3f) continue;
                var fd = perp * (0.5f * rho * pl * lineCdA);
                Pilot.AddForceAt(0.5f * fd, pa);
                Canopy.AddForceAt(0.5f * fd, pb);
                power += Vector3.Dot(fd, -perp);
            }
            _aeroEnergy += power * h;
            if (CurrentState == State.Ground)
            {
                // Au sol, le pilote TIENT sa voile (bras, freins, élévateurs) : c'est une
                // action du pilote, pas de l'aérodynamique. Amortisseur voile/pilote.
                var link = Canopy.Position - Pilot.Position;
                var lax = SimMath.SafeNormalize(link);
                var vrel = Canopy.Velocity - Pilot.Velocity;
                var vperp = vrel - lax * Vector3.Dot(vrel, lax);
                var damper = -vperp * 225f;
                Canopy.Force += damper;
                Pilot.Force -= damper;
            }
            else if (CurrentState == State.Flying && FlareHeight() < FlareHeightM)
            {
                // v28 (QA, vitesse sol au toucher non monotone) : à l'arrondi, le pilote garde sa vitesse en avant quand la
                // voile ralentit ; le balancement pilote–voile est alors non amorti et la vitesse sol au toucher dépend de sa
                // phase. Même amortisseur que sur le sol, seulement près du sol.
                var link = Canopy.Position - Pilot.Position;
                var lax = SimMath.SafeNormalize(link);
                var vrel = Canopy.Velocity - Pilot.Velocity;
                var vperp = vrel - lax * Vector3.Dot(vrel, lax);
                var damper = -vperp * FlarePendulumDamping;
                Canopy.Force += damper;
                Pilot.Force -= damper;
            }
            if (CurrentState == State.Crashed && FeetOnGround)
            {
                // Pilote tombé au sol : glissade freinée (roulé-boulé), sans rebond.
                var vh = new Vector3(Pilot.Velocity.X, 0f, Pilot.Velocity.Z);
                float sp = vh.Length();
                if (sp > 1e-4f) Pilot.Force -= vh * (MathF.Min(CrashDecel * h / sp, 1f) * Pilot.Mass / h);
                if (Pilot.Velocity.Y > 0f) Pilot.Force.Y -= Pilot.Velocity.Y * Pilot.Mass / h;
            }
            // Pieds au sol en course : le frottement (μ = 0,6, comme les contacts) retient le pilote de côté. Sans lui, la
            // voile portante au vent le traîne à 9 à 11 m/s (§ 15.16). Le frottement est plafonné à μ·m·g (glissement réel).
            if (FeetOnGround && RunInput > 0f && !Collapsing)
            {
                var vlat = Pilot.Velocity;
                vlat.Y = 0f;
                var fl = Pilot.DirToWorld(new Vector3(0f, 0f, -1f));
                fl.Y = 0f;
                fl = SimMath.SafeNormalize(fl);
                var lat = vlat - fl * Vector3.Dot(vlat, fl);
                float latSp = lat.Length();
                if (latSp > 1e-4f)
                {
                    float fmag = MathF.Min(LateralGroundDamping * latSp * Pilot.Mass, GroundFriction * Pilot.GravityMass * G);
                    Pilot.Force -= lat / latSp * fmag;
                }
            }
            if (FeetOnGround && RunInput > 0f && !Collapsing)
            {
                var fwd = Pilot.DirToWorld(new Vector3(0f, 0f, -1f));
                fwd.Y = 0f;
                fwd = SimMath.SafeNormalize(fwd);
                float vf = Vector3.Dot(Pilot.Velocity, fwd);
                float weight = (Pilot.GravityMass + Canopy.GravityMass) * G;
                float unloading = SimMath.Clamp(LineTension / weight, 0f, 1f);
                float target = (4.6f + 4.0f * unloading) * RunInput;
                Pilot.Force += fwd * SimMath.Clamp((target - vf) * Pilot.Mass * 2.5f, 0f, 450f);
            }
            if (FeetOnGround)
            {
                var up = Pilot.DirToWorld(Vector3.UnitY);
                Pilot.Torque += Vector3.Cross(up, Vector3.UnitY) * 900f - Pilot.AngularVelocity * 120f;
                var fwdNow = Pilot.DirToWorld(new Vector3(0f, 0f, -1f));
                var want = new Vector3(MathF.Sin(InflationHeading), 0f, -MathF.Cos(InflationHeading));
                float yawErr = MathF.Atan2(Vector3.Cross(fwdNow, want).Y, Vector3.Dot(fwdNow, want));
                Pilot.Torque += Vector3.UnitY * (yawErr * 400f);
            }
        }

        /// <summary>Coefficients de section (Cl, Cd, Cm au ¼ de corde, part décrochée σ).
        /// Écoulement attaché : Cl = a·(α − α0 + η_f·θ), Cd = Cd0 + k·Cl² + k_f·sin²θ,
        /// Cm = Cm0 + Cm_θ·θ. Décroché : plaque plane Cn = Cn90·sin α (Hoerner), centre de
        /// poussée qui recule de ¼ à ~½ corde. Raccord continu par une sigmoïde centrée sur
        /// l'incidence de décrochage (qui baisse avec le volet et le profil cassé).</summary>
        /// <summary>Part décollée statique σ (0 attaché … 1 décroché) : sigmoïde centrée sur
        /// l'incidence de décrochage (qui baisse avec le volet et le profil cassé), et décollement
        /// symétrique aux fortes incidences négatives.</summary>
        public float StaticSeparation(float alpha, float flap, float broken)
        {
            float aStall = Spec.AlphaStall - Spec.FlapStallShift * flap - 0.45f * broken;
            float sPos = 1f / (1f + MathF.Exp(-(alpha - aStall) / Spec.StallWidth));
            float sNeg = 1f / (1f + MathF.Exp((alpha + 0.35f) / 0.05f));
            return MathF.Max(sPos, sNeg);
        }

        public void Coefficients(float alpha, float flap, float sigma, out float cl, out float cd, out float cm)
        {
            float clAtt = Spec.ClSlope * (alpha - Spec.AlphaZero + Spec.FlapLiftEff * flap);
            float sf = MathF.Sin(flap);
            float cdAtt = Spec.Cd0 + _kInduced * clAtt * clAtt + Spec.FlapDrag * sf * sf;
            float cmAtt = Spec.Cm0 + Spec.FlapCm * flap;
            float sa = MathF.Sin(alpha), ca = MathF.Cos(alpha);
            float cn = Spec.FlatPlateCn * sa;
            float clFp = cn * ca;
            float cdFp = MathF.Abs(cn * sa) + Spec.Cd0 + 0.5f * Spec.FlapDrag * sf * sf;
            if (Spec.StallForceTilt != 0f || _releaseTilt > 0f)
            {
                // Force décrochée inclinée vers le bord d'attaque (WingSpec.StallForceTilt, parakites) : composante de corde
                // ct = |cn|·sin δ dirigée vers l'avant ; la traînée de pression reste positive ou nulle (pas de poussée nette).
                // δ = StallForceTilt·σ : l'inclinaison naît du décollement établi ; au début du décrochage (σ ≈ 0,5) elle ne
                // déplace presque pas le frein de décrochage (course courte du parakite conservée).
                float tilt = MathF.Max(Spec.StallForceTilt, _releaseTilt) * sigma;
                float ct = MathF.Abs(cn) * MathF.Sin(tilt);
                float cnT = cn * MathF.Cos(tilt);
                clFp = cnT * ca + ct * sa;
                cdFp = MathF.Max(MathF.Abs(cnT * sa) - ct * ca, 0f) + Spec.Cd0 + 0.5f * Spec.FlapDrag * sf * sf;
            }
            float xcp = 0.25f + Spec.StallCpShift * MathF.Abs(sa);
            float cmFp = -cn * (xcp - 0.25f);
            cl = clAtt + (clFp - clAtt) * sigma;
            cd = cdAtt + (cdFp - cdAtt) * sigma;
            cm = cmAtt + (cmFp - cmAtt) * sigma;
        }

        /// <summary>Suspentes : contraintes de distance unilatérales (XPBD, quasi inextensibles).</summary>
        void SolveLines(float h)
        {
            var shift = new Vector3(-WeightShiftActual * ShiftM, 0f, 0f);
            float tension = 0f;
            float compliance = 2e-7f / (h * h);   // ~0,2 mm d'allongement par 1 000 N
            for (int k = 0; k < Lines.Length; k++)
            {
                var ln = Lines[k];
                ln.Tension = 0f;
                var pa = Pilot.ToWorld(ln.PilotPoint + shift);
                var pb = Canopy.ToWorld(ln.CanopyPoint);
                var d = pb - pa;
                float dist = d.Length();
                float c = dist - ln.RestLength;
                if (c <= 0f) continue;
                var n = d / dist;
                var ra = pa - Pilot.Position;
                var rb = pb - Canopy.Position;
                float w = Pilot.GeneralizedInvMass(ra, n) + Canopy.GeneralizedInvMass(rb, n);
                float dl = -c / (w + compliance);
                var p = n * dl;
                Pilot.ApplyCorrection(p, ra, -1f);
                Canopy.ApplyCorrection(p, rb, 1f);
                ln.Tension = -dl / (h * h);
                tension += ln.Tension;
            }
            LineTension = tension;
        }

        /// <summary>Contact des pieds avec le sol (et l'eau : on « atterrit » dedans).</summary>
        void SolveGround(float h)
        {
            var feet = Pilot.ToWorld(FeetLocal);
            float ground = GroundAtLocal(feet);
            FeetOnGround = feet.Y <= ground + FootContactM;
            if (CurrentState == State.Flying && FeetOnGround)
            {
                // Impact : vitesses au premier contact, avant correction (la tolérance de 2 cm compte).
                TouchdownVz = MathF.Max(TouchdownVz, -Pilot.Velocity.Y);
                TouchdownSpeed = MathF.Max(TouchdownSpeed, new Vector2(Pilot.Velocity.X, Pilot.Velocity.Z).Length());
                TouchdownLateral = MathF.Max(TouchdownLateral, LateralSpeed());
                TouchdownAligned = MathF.Max(TouchdownAligned, AlignedSpeed());
                TouchdownStalled |= Stalled;
            }
            if (feet.Y >= ground) return;
            // Contact selon la normale du sol au pied (et non la verticale) : sur pente forte, une
            // correction verticale d'un pied décalé de 15 cm projetait le pilote à plus de 100 m/s.
            var n = Vector3.UnitY;
            float c = feet.Y - ground;
            Pilot.Position -= n * c;
            var moved = Pilot.Position - Pilot.PrevPosition;
            moved.Y = 0f;
            // Pieds posés sans course : le sol retient le pilote (l'affaissement ne le fait pas glisser).
            if (RunInput <= 0.05f || Collapsing)
            {
                float keep = CurrentState == State.Flying ? 0.35f : 0.6f;
                Pilot.Position -= moved * keep;
            }
        }

        // =====================================================================
        // Collisions (relief + obstacles du monde)
        // =====================================================================

        /// <summary>Projection XPBD d'un point d'un corps hors d'un obstacle (normale n,
        /// pénétration depth) avec frottement de Coulomb (μ = 0,6).</summary>
        static void ProjectContact(SimRigidBody body, Vector3 worldPoint, Vector3 localPoint, Vector3 n, float depth)
        {
            var r = worldPoint - body.Position;
            float w = body.GeneralizedInvMass(r, n);
            if (w <= 0f) return;
            body.ApplyCorrection(n * (depth / w), r, 1f);
            // Frottement : déplacement tangent du point pendant le sous-pas.
            var prev = body.PrevPosition + Vector3.Transform(localPoint, body.PrevOrientation);
            var now = body.ToWorld(localPoint);
            var dx = now - prev;
            var dt = dx - n * Vector3.Dot(dx, n);
            float lt = dt.Length();
            if (lt < 1e-6f) return;
            var tn = dt / lt;
            float wt = body.GeneralizedInvMass(now - body.Position, tn);
            float corr = MathF.Min(lt, 0.6f * depth);
            body.ApplyCorrection(-tn * (corr / wt), now - body.Position, 1f);
        }

        void SolveContacts(float h)
        {
            bool live = CurrentState == State.Flying || CurrentState == State.Ground;
            // --- Voile contre le relief (bord d'attaque, bord de fuite) ---
            for (int k = 0; k < 2 * Panels; k++)
            {
                if (!_groundNear[k]) continue;
                var local = (k & 1) == 0 ? LeadingEdge[k >> 1] : TrailingEdge[k >> 1];
                var p = Canopy.ToWorld(local);
                float g = GroundAtLocal(p);
                float depth = g + CanopySphereRadius * 0.4f - p.Y;
                if (depth <= 0f) continue;
                var n = GroundNormal(p);
                float vn = -Vector3.Dot(Canopy.PointVelocity(p), n);
                ProjectContact(Canopy, p, local, n, depth);
                _contactNow[k] = true;
                if (live && !_contactPrev[k]) OnCanopyHit(k >> 1, ObstacleKind.Rock, vn, n, "terrain", true);
            }
            if (!_obstaclesNear) return;
            // --- Pilote contre les obstacles ---
            var pc = Pilot.ToWorld(new Vector3(0f, -0.1f, 0f));
            if (Obstacles.Overlap(ToWorld(pc), PilotSphereRadius, out var ct) && ct.Depth > 0f)
            {
                float vn = -Vector3.Dot(Pilot.Velocity, ct.Normal);
                ProjectContact(Pilot, pc, new Vector3(0f, -0.1f, 0f), ct.Normal, ct.Depth);
                _contactNow[2 * Panels] = true;
                if (live) OnPilotHit(ct, vn, !_contactPrev[2 * Panels]);
            }
            // --- Voile contre les obstacles ---
            for (int k = 0; k < 2 * Panels; k++)
            {
                var local = (k & 1) == 0 ? LeadingEdge[k >> 1] : TrailingEdge[k >> 1];
                var p = Canopy.ToWorld(local);
                if (!Obstacles.Overlap(ToWorld(p), CanopySphereRadius, out var cc) || cc.Depth <= 0f) continue;
                float vn = -Vector3.Dot(Canopy.PointVelocity(p), cc.Normal);
                ProjectContact(Canopy, p, local, cc.Normal, cc.Depth);
                _contactNow[k] = true;
                if (live && !_contactPrev[k]) OnCanopyHit(k >> 1, cc.Kind, vn, cc.Normal, cc.Id, false);
            }
        }

        Vector3 GroundNormal(Vector3 local)
        {
            const float e = 0.5f;
            float hx0 = GroundAtLocal(local - new Vector3(e, 0f, 0f));
            float hx1 = GroundAtLocal(local + new Vector3(e, 0f, 0f));
            float hz0 = GroundAtLocal(local - new Vector3(0f, 0f, e));
            float hz1 = GroundAtLocal(local + new Vector3(0f, 0f, e));
            return SimMath.SafeNormalize(new Vector3(-(hx1 - hx0) / (2f * e), 1f, -(hz1 - hz0) / (2f * e)));
        }

        void OnPilotHit(in Contact ct, float vn, bool fresh)
        {
            LastContact = ct;
            LastImpactSpeed = MathF.Max(vn, 0f);
            switch (ct.Kind)
            {
                case ObstacleKind.Tree:
                    // Arbre : on reste accroché dans les branches, sauf choc très violent (plongée).
                    if (vn > 20f) Crash();
                    else EnterTree();
                    return;
                case ObstacleKind.Cable:
                    if (fresh) Raise("EVENT_CABLE", 3);
                    if (vn > 5.5f) Crash();
                    return;
                default:
                    if (ct.Normal.Y > 0.7f)
                    {
                        // Toit, dessus de rocher : on s'y pose comme au sol.
                        FeetOnGround = true;
                        if (CurrentState == State.Flying)
                        {
                            TouchdownVz = MathF.Max(TouchdownVz, vn);
                            TouchdownSpeed = MathF.Max(TouchdownSpeed, new Vector2(Pilot.Velocity.X, Pilot.Velocity.Z).Length());
                        }
                        return;
                    }
                    // Bâtiment / rocher : crash au-delà de ViolentVz (la même limite que le sol, v27), atterrissage dur entre 3 et ViolentVz.
                    if (vn > Harness.ImpactLimit(ViolentVz)) Crash();   // seuil corrigé par la sellette (v30)
                    else if (fresh && vn > 3f) Raise("EVENT_HARD_LANDING", 5);
                    else if (fresh && vn > 1f) Raise("EVENT_OBSTACLE_HIT", 2);
                    return;
            }
        }

        void OnCanopyHit(int panel, ObstacleKind kind, float vn, Vector3 n, string id, bool terrain)
        {
            if (!terrain) LastContact = new Contact { Kind = kind, Normal = n, Depth = 0f, Id = id };
            LastImpactSpeed = MathF.Max(vn, 0f);
            if (kind == ObstacleKind.Tree && !terrain)
            {
                EnterTree();
                return;
            }
            // Voile contre le sol ou un obstacle bas : jamais un crash (retour client). Elle s'arrête ou glisse,
            // ses caissons voisins perdent leur pression ; seul le pilote peut crasher (SolveContacts, UpdateState).
            // La voile touche : les caissons concernés se ferment (le tissu s'enroule, l'air sort).
            if (IncidentsEnabled)
                for (int j = Math.Max(0, panel - 1); j <= Math.Min(Panels - 1, panel + 1); j++)
                    PanelInflation[j] = MathF.Min(PanelInflation[j], 0.15f);
            // Le relief sous la voile (bord posé au décollage ou à l'atterrissage) n'est pas un incident : pas de message.
            if (!terrain)
                Raise(kind == ObstacleKind.Cable ? "EVENT_CABLE" : "EVENT_WING_STRIKE", kind == ObstacleKind.Cable ? 3 : 2);
        }

        /// <summary>Le pilote tombe (crash violent, voile décrochée près du sol, obstacle violent) : état Crashed, corps couché,
        /// voile qui s'affale. `ev` : message (EVENT_CRASH par défaut, ou EVENT_CRASH_STALL).</summary>
        void Crash(string ev = "EVENT_CRASH")
        {
            if (CurrentState == State.Crashed) return;
            // Contact inélastique : au premier impact, le pilote ne repart pas vers le haut (pas de rebond).
            if (Pilot.Velocity.Y > 0f) Pilot.Velocity = new Vector3(Pilot.Velocity.X, 0f, Pilot.Velocity.Z);
            SetState(State.Crashed);
            CrashTimeS = 0f;
            _gatherS = 0f;
            _gathered = false;
            LyingFraction = 0f;
            PilotAtRest = false;
            _standingUp = false;
            Raise(ev, 9);
        }

        /// <summary>Posé raté : vitesse verticale, dérive latérale ou vitesse sol au toucher hors des seuils du bon posé.</summary>
        bool BadLanding => TouchdownVz > FallVz || TouchdownLateral > FallLateral || TouchdownAligned > FallAlignedSpeed;

        /// <summary>Approche finale (vol sous ApproachHeightM) : la voile doit rester ouverte et la descente, la dérive et la
        /// vitesse sol alignée dans les limites du bon posé. Le dernier passage sous la hauteur décide : un refus (trop vite,
        /// trop vertical, de travers, voile fermée) remplace la détection et donne la raison d'un éventuel crash.</summary>
        void UpdateApproach()
        {
            float h = HeightAboveGround();
            if (h >= ApproachHeightM)
            {
                if (h > ApproachLeaveM) { ApproachDetected = false; ApproachFailKey = ""; }
                return;
            }
            if (CollapsedFraction >= ApproachMaxClosed) RefuseApproach("EVENT_FALL_CLOSED");
            else if (-Pilot.Velocity.Y > FallVz) RefuseApproach("EVENT_FALL_VERTICAL");
            else if (LateralSpeed() > FallLateral) RefuseApproach("EVENT_FALL_SIDE");
            else if (AlignedSpeed() > FallAlignedSpeed) RefuseApproach("EVENT_FALL_FAST");
            else { ApproachDetected = true; ApproachFailKey = ""; }
        }

        void RefuseApproach(string key)
        {
            ApproachDetected = false;
            ApproachFailKey = key;
        }

        /// <summary>Vitesse horizontale du pilote dans l'axe de son cap (m/s, valeur absolue).</summary>
        float AlignedSpeed()
        {
            var fwd = Pilot.DirToWorld(new Vector3(0f, 0f, -1f));
            fwd.Y = 0f;
            fwd = SimMath.SafeNormalize(fwd);
            return MathF.Abs(Vector3.Dot(new Vector3(Pilot.Velocity.X, 0f, Pilot.Velocity.Z), fwd));
        }

        /// <summary>Vitesse horizontale du pilote perpendiculaire à son cap (dérive latérale, m/s).</summary>
        float LateralSpeed()
        {
            var right = Pilot.DirToWorld(new Vector3(1f, 0f, 0f));
            right.Y = 0f;
            right = SimMath.SafeNormalize(right);
            var vh = new Vector3(Pilot.Velocity.X, 0f, Pilot.Velocity.Z);
            return MathF.Abs(Vector3.Dot(vh, right));
        }

        void EnterTree()
        {
            if (CurrentState == State.InTree || CurrentState == State.Crashed) return;
            SetState(State.InTree);
            Raise("EVENT_TREE", 8);
        }

        // =====================================================================
        // Fermetures, réouvertures, incidents
        // =====================================================================

        // Mains hautes après un décrochage (24/12/2026) : la voile libérée se remet à voler d'elle-même, comme toute voile réelle. Le modèle seul trouvait un équilibre
        // parachutal stable (incidence 45-50°, chute 8 m/s) dont le pilote ne sortait jamais ; mesuré sur 13 des 24 voiles.
        /// <summary>Frein (0..1) sous lequel les mains sont considérées hautes.</summary>
        public const float HandsUpBrake = 0.15f;
        /// <summary>Inclinaison vers l'avant (rad) de la force décrochée, mains hautes : le bord de fuite libéré, le profil repique du nez (abattée).</summary>
        public const float ReleaseTiltRad = 0.11f;
        /// <summary>Amortissement (1/s) de la rotation de la voile pendant la reprise : la vrille s'arrête.</summary>
        public const float ReleaseSpinDamping = 1.6f;
        public const float ReleasePitchDamping = 1.0f;
        /// <summary>Amortissement (1/s) du balancier entre la voile et le pilote pendant la reprise.</summary>
        public const float ReleaseSwingDamping = 6f;
        float _handsUpS, _releaseTilt;
        /// <summary>Gonflage minimal des caissons pendant la reprise.</summary>
        public const float ReleaseFloor = 0.75f;
        /// <summary>Durée mains hautes (s) avant que la reprise n'agisse : la voile repart d'abord seule (abattée d'origine) ; plus longue sur les voiles acro,
        /// dont les figures passent par un décrochage relâché un instant.</summary>
        float ReleaseDelayS => Spec.AcroSet != AcroFigures.None ? 2.5f : 1.6f;
        /// <summary>Reprise en cours : mains hautes, voile encore décrochée ou en partie fermée (affichage, leçons).</summary>
        public bool Recovering { get; private set; }

        /// <summary>0 au début de la reprise, 1 quand elle traîne  ; s'efface en 3 s une fois le vol repris (sinon la voile repart en balancier).</summary>
        float _releaseCalm;

        void Recentre(float k)
        {
            var d = Canopy.Position - Pilot.Position;
            if (d.LengthSquared() < 1e-4f) return;
            var y = Vector3.Normalize(d);
            var y0 = y;
            var fwd = Pilot.DirToWorld(new Vector3(0f, 0f, -1f));
            fwd -= y * Vector3.Dot(fwd, y);
            if (fwd.LengthSquared() < 1e-4f) return;
            fwd = Vector3.Normalize(fwd);
            const float nose = 5f * SimMath.Deg2Rad;
            y = Vector3.Normalize(y * MathF.Cos(nose) + fwd * MathF.Sin(nose));
            fwd = Vector3.Normalize(fwd - y * Vector3.Dot(fwd, y));
            var z = -fwd;
            var x = Vector3.Cross(y, z);
            var err = 0.5f * (Vector3.Cross(Canopy.AxisX, x) + Vector3.Cross(Canopy.AxisY, y) + Vector3.Cross(Canopy.AxisZ, z));
            var inv = Quaternion.Conjugate(Canopy.Orientation);
            var tau = (Vector3.Transform(err, inv) * 14f - Vector3.Transform(Canopy.AngularVelocity, inv) * 5f) * Canopy.InertiaTotal * k;
            Canopy.Torque += Vector3.Transform(tau, Canopy.Orientation);
            // Balancier voile-pilote amorti (forces opposées : rien n'est ajouté au système) : une seule abattée, pas de nouveau décrochage au retour.
            var vr = Canopy.Velocity - Pilot.Velocity;
            vr -= y0 * Vector3.Dot(vr, y0);
            float mu = Canopy.Mass * Pilot.Mass / (Canopy.Mass + Pilot.Mass);
            var f = vr * (-ReleaseSwingDamping * mu * k);
            Canopy.Force += f;
            Pilot.Force -= f;
        }

        void UpdateRelease(float dt)
        {
            bool free = CurrentState == State.Flying && IncidentsEnabled && !Acro.Active && MathF.Max(BrakeLeft, BrakeRight) < HandsUpBrake
                        && MathF.Max(RearRiserLeft, RearRiserRight) < 0.05f && BPull <= 0f && EarsPull <= 0f;
            for (int i = 0; i < Panels && free; i++) free = !_heldCollapse[i];
            _handsUpS = free ? _handsUpS + dt : 0f;
            float sep = 0f;
            for (int i = 0; i < Panels; i++) sep += PanelStall[i];
            sep /= Panels;
            Recovering = free && (sep > 0.35f || CollapsedFraction > 0.10f) && !InTakeoff;
            bool late = Recovering && _handsUpS > ReleaseDelayS + 0.75f;
            _releaseCalm = SimMath.MoveToward(_releaseCalm, late ? 1f : 0f, dt / (late ? 1.5f : free ? 3f : 0.4f));
            float k = Recovering && sep > 0.25f ? SimMath.Clamp((_handsUpS - ReleaseDelayS) / 0.9f, 0f, 1f) : 0f;
            _releaseTilt = SimMath.MoveToward(_releaseTilt, ReleaseTiltRad * k, dt * 0.5f);
        }

        void UpdateInflationStates(float dt)
        {
            UpdateRelease(dt);
            float closed = 0f;
            float kLp = SimMath.Clamp(dt / 0.15f, 0f, 1f);
            float hinge = 1f - Spec.BigEarsSpan;   // η (demi-envergure) où commence le repli
            float earsWidth = 2f / Panels;
            float earsShare = 0f;
            // Décollage (gonflage, course, premiers mètres) : pas de fermeture spontanée due à l'incidence (turbulence, rafale).
            bool takeoff = InTakeoff;
            for (int i = 0; i < Panels; i++)
            {
                PanelAlphaLp[i] = SimMath.Lerp(PanelAlphaLp[i], PanelAlpha[i], kLp);
                float aLp = PanelAlphaLp[i];
                float aClose = Spec.CollapseAlpha - 0.03f * MathF.Abs(PanelEta[i]);
                float infl = PanelInflation[i];
                float forced = 1f;
                // Oreilles : le caisson replié est la part de sa largeur située au-delà du repli (fractionnaire,
                // pour que la part d'envergure repliée soit exacte : 32 % à pleine traction avec BigEarsSpan 0,32).
                float lo_eta = MathF.Abs(PanelEta[i]) - 0.5f * earsWidth;
                float hi_eta = MathF.Abs(PanelEta[i]) + 0.5f * earsWidth;
                float overlap = SimMath.Clamp((hi_eta - hinge) / earsWidth, 0f, 1f);
                PanelEarsFold[i] = overlap * EarsPull;
                earsShare += PanelEarsFold[i];
                _earsFold[i] = PanelEarsFold[i] > 0f;
                if (_earsFold[i])
                    forced = 1f - 0.8f * PanelEarsFold[i];   // oreilles : bouts repliés volontairement
                if (Collapsing)
                {
                    // Pilote posé : plus d'air qui entre, les caissons se referment en ~1 s.
                    infl = SimMath.MoveToward(infl, 0f, dt * DeflateRate);
                }
                else if (CurrentState == State.Flying && IncidentsEnabled)
                {
                    float v = Airspeed;
                    if (_heldCollapse[i])
                        infl = 0.1f;                 // le pilote tient les A
                    else if (Recovering && _handsUpS > ReleaseDelayS + 1.25f && aLp > aClose - 0.05f && aLp < 1.9f)
                        infl += dt * MathF.Max(0.6f, Spec.ReinflateRate);   // mains hautes : la pression revient de proche en proche, les bouts se rouvrent
                    else if (aLp < aClose && v > 4f && !takeoff)
                        infl = (Recovering && _handsUpS > ReleaseDelayS + 0.75f) || _releaseCalm > 0f
                            ? MathF.Max(MathF.Min(infl + dt * 0.5f * _releaseCalm, SimMath.Lerp(ReleaseFloor, 1f, _releaseCalm)), infl - dt * 2.5f)   // abattée de reprise, mains hautes : la voile se plisse sans se refermer en boucle
                            : infl - dt * 7f;        // l'intrados n'est plus sous pression (hors décollage)
                    else if (aLp > Spec.DeepStallAlpha && (DeepBrake(PanelEta[i]) > 0f || aLp > 1.9f))
                        // Décrochage complet freins enfoncés : les freins tirent le bord de fuite
                        // sous la voile, qui se creuse en « fer à cheval » et perd une partie de sa
                        // pression ; écoulement venant de l'arrière (α > 110°) : les entrées d'air
                        // ne sont plus alimentées.
                        infl = SimMath.MoveToward(infl, SimMath.Lerp(1f, Spec.DeepStallInflation, MathF.Max(DeepBrake(PanelEta[i]), aLp > 1.9f ? 1f : 0f)), dt * 1.5f);
                    else if (aLp > Spec.ReinflateAlpha)
                        infl += dt * Spec.ReinflateRate * SimMath.Clamp(v / 10f, 0.2f, 1.5f) * (1f + 1.2f * PanelFlap[i]);
                }
                else if (CurrentState == State.Ground)
                {
                    // Au sol, freins tenus à fond : la voile se referme (on la pose en freinant, même au vent). Sans frein
                    // à fond, elle reste gonflée : c'était l'état bloqué d'un atterrissage au vent (plus de pliage ni de posé).
                    float pb = PanelEta[i] < 0f ? BrakeLeft : BrakeRight;
                    infl = pb > 0.8f ? SimMath.MoveToward(infl, 0.1f, dt * 3f) : infl + dt * 2f;
                }
                else if (CurrentState == State.Crashed || CurrentState == State.Settling || CurrentState == State.Landed)
                {
                    // v26 : au sol (crash, posé), la voile s'affale d'elle-même, caissons vidés : elle reste à plat là où elle
                    // est tombée, sans tenir les freins et sans se regonfler en tente. Elle peut être relevée, pliée ou rangée.
                    infl = SimMath.MoveToward(infl, 0.1f, dt * 3f);
                }
                else
                {
                    infl += dt * 2f;
                }
                // Voile qui s'affaisse : les caissons se referment tout à fait (plus de portance résiduelle au sol).
                infl = SimMath.Clamp(infl, Collapsing ? 0f : 0.08f, 1f);
                infl = MathF.Min(infl, forced);
                PanelInflation[i] = infl;
            }
            // Une fermeture se propage aux caissons voisins (le tissu est continu). Le repli des oreilles, lui,
            // ne se propage pas et n'est pas compté comme fermeture.
            for (int i = 0; i < Panels; i++)
            {
                float lo = PanelInflation[i];
                if (i > 0 && !_earsFold[i - 1]) lo = MathF.Min(lo, PanelInflation[i - 1] + 0.25f);
                if (i < Panels - 1 && !_earsFold[i + 1]) lo = MathF.Min(lo, PanelInflation[i + 1] + 0.25f);
                PanelInflation[i] = lo;
                if (!_earsFold[i]) closed += 1f - lo;
            }
            EarsSpanShare = earsShare / Panels;
            float was = CollapsedFraction;
            CollapsedFraction = closed / Panels;
            // Message de fermeture en vol seulement : pas pendant le décollage, ni au sol (posé, crash, voile qui s'affaisse).
            // Ni pendant un décrochage (freins tenus ou reprise) : « contre-braque » y serait un mauvais conseil, il faut relâcher.
            bool stalling = Stalled || _releaseTilt > 0f || MathF.Min(BrakeLeft, BrakeRight) > 0.6f;
            if (CurrentState == State.Flying && !takeoff && EarsPull <= 0f && !stalling && CollapsedFraction > 0.15f && was <= 0.15f)
                Raise("EVENT_COLLAPSE", 4);
        }

        /// <summary>Part (0..1) du frein qui tire la voile elle-même (au-delà de BrakeTautCm).</summary>
        float DeepBrake(float eta)
            => SimMath.Clamp(((eta < 0f ? BrakeLeftCm : BrakeRightCm) - Spec.BrakeTautCm) / 10f, 0f, 1f);

        /// <summary>Fermeture asymétrique provoquée (entraînement SIV) : on tire les A d'un côté
        /// (side = −1 gauche, +1 droite) ; amount = part de l'envergure TOTALE (0,5 = 50 %).
        /// hold = le pilote garde les A tirées (fermeture tenue) jusqu'à ReleaseCollapse().</summary>
        public void ProvokeCollapse(int side, float amount = 0.5f, bool hold = false)
        {
            if (!IncidentsEnabled || CurrentState != State.Flying) return;
            for (int i = 0; i < Panels; i++)
            {
                float eta = PanelEta[i] * side;
                if (eta > 1f - amount * 2f)
                {
                    PanelInflation[i] = 0.1f;
                    PanelAlphaLp[i] = Spec.CollapseAlpha - 0.1f;
                    _heldCollapse[i] = hold;
                }
            }
            Raise("EVENT_COLLAPSE", 4);
        }

        /// <summary>Fermeture frontale provoquée (A tirées des deux côtés) : amount = part de corde.</summary>
        public void ProvokeFrontalCollapse(float amount = 0.5f)
        {
            if (!IncidentsEnabled || CurrentState != State.Flying) return;
            for (int i = 0; i < Panels; i++)
            {
                float a = MathF.Abs(PanelEta[i]);
                PanelInflation[i] = SimMath.Clamp(1f - amount * (1.6f - 0.6f * a), 0.1f, 1f);
                PanelAlphaLp[i] = Spec.CollapseAlpha - 0.05f;
            }
            Raise("EVENT_COLLAPSE", 4);
        }

        /// <summary>Le pilote lâche les A tenues : la voile peut se rouvrir.</summary>
        public void ReleaseCollapse()
        {
            for (int i = 0; i < Panels; i++) _heldCollapse[i] = false;
        }

        /// <summary>Vrai si, pieds posés, la voile est encore portante et il y a de quoi courir et redécoller :
        /// vitesse air suffisante, voile à peu près gonflée, et une pente ou un vent au centre de la voile.</summary>
        bool CanRelaunch()
        {
            if (Airspeed < RelaunchMinAirspeed || CollapsedFraction > 0.25f) return false;
            var nrm = GroundNormal(Pilot.Position);
            float slope = MathF.Sqrt(nrm.X * nrm.X + nrm.Z * nrm.Z) / MathF.Max(nrm.Y, 1e-3f);
            float wind = new Vector2(_wind[Panels].X, _wind[Panels].Z).Length();
            return slope >= RelaunchSlope || wind >= RelaunchWind;
        }

        /// <summary>Voile encore portante au toucher : le pilote passe dans l'état de course du décollage (posture
        /// de gonflage au-dessus de la tête, cap et écart de la voile courants) et peut courir (Z/Haut) pour redécoller.
        /// La vitesse air de la voile est conservée : la portance suit V², la course la fait décoller comme au départ.
        /// Pas un posé : sans course ou si la vitesse chute, la voile retombe (Ground → Settling → Landed).</summary>
        void TouchAndGo()
        {
            _slackTimer = 0f;
            _touchedDown = true;
            InflationHeading = HeadingDeg * SimMath.Deg2Rad;
            CanopyDriftDeg = PosMod(CanopyHeadingDeg - HeadingDeg + 180f, 360f) - 180f;
            InflationAngle = OverheadAngle;
            var vCanopy = Canopy.Velocity;
            EnterGroundPhysics();
            Canopy.Velocity = vCanopy;   // vitesse air courante conservée (la portance suit V²)
        }

        /// <summary>Voile non portée : elle retombe (Settling). Au toucher d'un vol, le posé est annoncé
        /// (EVENT_LANDED / EVENT_HARD_LANDING, une seule fois) ; sinon le passage au sol n'est pas un atterrissage.</summary>
        void BeginSettling(bool fromFlight)
        {
            ReleaseCollapse();   // les A tenues en vol ne tiennent plus la voile au sol
            _slackTimer = 0f;
            _couchedS = 0f;
            SettleTimeS = 0f;
            bool wasGround = CurrentState == State.Ground;
            SetState(State.Settling);
            if (fromFlight)
            {
                bool hard = TouchdownVz > 3f || TouchdownSpeed > 7.5f || BadLanding || !ApproachDetected;
                Raise(hard ? "EVENT_HARD_LANDING" : "EVENT_LANDED", 5);
            }
            else if (wasGround)
            {
                // Course arrêtée sans envol : après un toucher-redécoller, c'est un posé réussi ; sinon, le décollage a raté
                // et le message dit ce qui marcherait mieux (LaunchFailKey).
                if (_touchedDown) Raise("EVENT_LANDED", 5);
                else RaiseLaunchHint();
            }
        }

        /// <summary>Décollage raté : un seul conseil par tentative (LaunchFailKey).</summary>
        void RaiseLaunchHint()
        {
            if (_hintRaised) return;
            _hintRaised = true;
            Raise(LaunchFailKey(), 5);
        }

        /// <summary>Conseil après un décollage raté, selon les conditions de la tentative : dérive de la voile (face au vent),
        /// vent de face trop fort, course trop courte, vent de face trop faible. Le décollage n'est jamais rendu impossible.</summary>
        string LaunchFailKey()
        {
            float side = Style == LaunchStyle.Face ? -1f : 1f;
            var fwd = new Vector3(MathF.Sin(InflationHeading), 0f, -MathF.Cos(InflationHeading)) * side;
            var w = Atmosphere.WindAt(ToWorld(Pilot.Position), (float)TimeS);
            float head = -Vector3.Dot(w, fwd);   // vent de face (m/s) : l'air vient vers le pilote
            if (MathF.Abs(CanopyDriftDeg) > LaunchFaceDeg) return "LAUNCH_FAIL_FACE";
            if (head > LaunchStrongHeadMs) return "LAUNCH_FAIL_WIND_STRONG";
            if (_runS < LaunchRunS) return "LAUNCH_FAIL_RUN";
            // Sur le plat, le vent de face doit atteindre le seuil du décollage libre (LaunchSite.FlatWindMs) ; sur une
            // pente (≥ SlopeLaunchMinDeg), le vent ne manque pas : le conseil est la course.
            var nrm = GroundNormal(Pilot.Position);
            float slope = MathF.Sqrt(nrm.X * nrm.X + nrm.Z * nrm.Z) / MathF.Max(nrm.Y, 1e-3f);
            bool onSlope = slope >= MathF.Tan(LaunchSite.SlopeLaunchMinDeg * MathF.PI / 180f);
            if (!onSlope && head < LaunchWeakHeadMs) return "LAUNCH_FAIL_WIND_WEAK";
            return "LAUNCH_FAIL_RUN";
        }

        /// <summary>Voile qui s'affaisse : après le posé (Settling) ou après le crash (Crashed). Physique active.</summary>
        bool Collapsing => CurrentState == State.Settling || CurrentState == State.Crashed;

        /// <summary>Pose « à plat » de la voile sur le terrain : normale du sol au centre (côté `upSign`),
        /// bord d'attaque (−z) dans la direction `fwdWorld` projetée sur le sol.</summary>
        Quaternion LyingPose(Vector3 fwdWorld, float upSign)
        {
            var nT = GroundNormal(Canopy.Position);
            var f = fwdWorld - nT * Vector3.Dot(fwdWorld, nT);
            if (f.LengthSquared() < 1e-6f) f = Vector3.Cross(nT, MathF.Abs(nT.X) < 0.9f ? Vector3.UnitX : Vector3.UnitZ);
            f = SimMath.SafeNormalize(f);
            var y = nT * upSign;
            var z = -f;
            var x = Vector3.Cross(y, z);
            // System.Numerics : vecteurs-lignes, les axes du repère sont les LIGNES de la matrice.
            var m = new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
            return Quaternion.CreateFromRotationMatrix(m);
        }

        /// <summary>Tourne la voile autour du point moyen de ses attaches de suspentes, qui reste en place : les
        /// suspentes ne s'étirent donc pas et ne tirent pas le pilote (un pivotement autour du centre le faisait décoller).</summary>
        void TurnCanopyAbout(Quaternion q)
        {
            if (Lines[0] == null)
            {
                Canopy.Orientation = q;
                return;
            }
            var pivot = Vector3.Zero;
            for (int k = 0; k < 12; k++) pivot += Lines[k].CanopyPoint;
            pivot /= 12f;
            var pw = Canopy.ToWorld(pivot);
            Canopy.Orientation = q;
            Canopy.Position = pw - Vector3.Transform(pivot, q);
        }

        /// <summary>Couchage de la voile fermée qui touche le sol : elle se met à plat (dessus ou dessous, selon le
        /// côté où elle est), en gardant son cap, en LayTimeS. Remplace la voile « debout sur un bord ».</summary>
        void LayCanopy(float dt)
        {
            if (CollapsedFraction < CanopyDownFraction) return;
            // Pivot sur les attaches : la voile tourne à plat sans étirer les suspentes ni relever le pilote.
            var nT = GroundNormal(Canopy.Position);
            float side = Vector3.Dot(Canopy.AxisY, nT) < 0f ? -1f : 1f;
            var target = LyingPose(Canopy.DirToWorld(new Vector3(0f, 0f, -1f)), side);
            float damp = MathF.Exp(-dt / LayTimeS);
            TurnCanopyAbout(Quaternion.Normalize(Quaternion.Slerp(Canopy.Orientation, target, 1f - damp)));
            Canopy.AngularVelocity *= damp;
            // Chute verticale libre (la voile retombe sur le sol) ; seule la dérive horizontale est amortie.
            Canopy.Velocity = new Vector3(Canopy.Velocity.X * damp, Canopy.Velocity.Y, Canopy.Velocity.Z * damp);
        }

        /// <summary>Remise, étape 1 : voile à l'envers → à l'endroit, en la retournant autour de son envergure (axe
        /// horizontal, passant par les mousquetons), et non autour de sa corde : une voile large roulée sur sa corde
        /// traverserait le sol par ses bouts. Étape 2 : la voile à plat pivote autour de l'axe vertical des mousquetons
        /// pour présenter son bord d'attaque face au vent (sans vent notable : son cap est gardé). Toutes les rotations
        /// autour des mousquetons ne changent pas la longueur des suspentes (aux 20 cm d'écart des mousquetons près).</summary>
        void ComputeRightingTargets(out Quaternion mid, out Quaternion fin)
        {
            var leNow = Canopy.DirToWorld(new Vector3(0f, 0f, -1f));
            leNow.Y = 0f;
            if (leNow.LengthSquared() < 1e-6f) leNow = new Vector3(0f, 0f, -1f);   // voile à plat sur sa corde : cap du monde
            leNow = SimMath.SafeNormalize(leNow);
            // Voile à l'envers : on la retourne en gardant l'axe d'envergure (le bord d'attaque va à l'opposé).
            var lePlane = CanopyUpDot() < 0f ? -leNow : leNow;
            mid = LyingPose(lePlane, 1f);
            var w = Atmosphere.WindAt(ToWorld(Canopy.Position), (float)TimeS);
            var wh = new Vector3(w.X, 0f, w.Z);
            fin = wh.Length() >= RightingWindMin ? LyingPose(-wh, 1f) : mid;
        }

        /// <summary>Remise : progression (0..1) de la rotation de la voile. Première moitié : retournement (rotation
        /// autour de l'axe d'envergure) ; seconde : pivotement à plat face au vent.</summary>
        /// <summary>Remise demandée (menu Au sol, « Remettre la voile ») : la voile se retourne seule en RightingS, sans
        /// frein tenu, et va au bout (elle ne s'annule pas au relâché). Sans effet si la voile n'est pas à remettre.</summary>
        public void RequestRighting()
        {
            if (CanopyNeedsRighting && RightingProgress <= 0f)
            {
                _rightingRequest = true;
                _standingUp = false;   // v28 : un relevé déjà lancé attend la remise (le pilote reste couché jusqu'à la remise)
            }
        }

        /// <summary>Remise en cours (0 hors remise), pour l'affichage du menu et de l'étape 1.</summary>
        void UpdateRighting(float dt)
        {
            bool pull = CmdBrakeLeft > 0.5f || CmdBrakeRight > 0.5f || _rightingRequest;
            if (!CanopyNeedsRighting && RightingProgress <= 0f) _rightingRequest = false;
            bool stop = _standingUp || Stowage != WingStowage.Spread || (RightingProgress <= 0f && !CanopyNeedsRighting);
            // v27 : frein relâché en pleine remise, la progression redescend en RightingDecayS (la voile suit cette pose) au
            // lieu de revenir à 0 d'un coup. Reprendre le frein, et la remise repart de cette progression.
            if (!stop && !pull && RightingProgress > 0f)
            {
                RightingProgress = MathF.Max(0f, RightingProgress - dt / RightingDecayS);
                if (RightingProgress > 0f)
                {
                    Canopy.Velocity = Vector3.Zero;
                    Canopy.AngularVelocity = Vector3.Zero;
                    SetCanopyAbout(RightingPose(RightingProgress), _rightPivot, _rightPivotLocal);
                    HoldLines();
                    return;
                }
                // Tombée à 0 : la voile revient dans sa pose d'origine (bloc ci-dessous).
                Canopy.Orientation = _rightFrom;
                Canopy.Position = _rightFromPos;
                HoldLines();
                stop = true;
            }
            if (stop || !pull)
            {
                if (RightingProgress > 0f)
                {
                    Canopy.Orientation = _rightFrom;
                    Canopy.Position = _rightFromPos;
                    HoldLines();
                }
                RightingProgress = 0f;
                // Posée (état figé) : la voile descend sur le sol si les suspentes le permettent. Après un crash, la
                // physique du pas la pose déjà ; un déplacement ici ferait sauter le contact.
                if (Stowage == WingStowage.Spread && _laid && RightingProgress <= 0f && (CurrentState == State.Landed || CurrentState == State.Crashed)) HoldLaid();
                else if (Stowage == WingStowage.Spread && CurrentState == State.Landed) SettleOnGround();
                return;
            }
            if (RightingProgress <= 0f)
            {
                _rightFrom = Canopy.Orientation;
                _rightFromPos = Canopy.Position;
                ComputeRightingTargets(out _rightMid, out _rightTo);
                // Pivot = mousquetons (extrémité des suspentes côté pilote) : chaque suspente reste à sa longueur.
                // Le point moyen des attaches de voile, lui, est loin du pilote : le faire pivoter les étirait (§ 15.16).
                _rightPivot = Pilot.ToWorld(CarabinerMid());
                _rightPivotLocal = Vector3.Transform(_rightPivot - Canopy.Position, Quaternion.Conjugate(_rightFrom));
                ChooseRightingRoute();
            }
            // La voile est tenue par le pilote pendant la remise : pas de vitesse propre (pose cinématique).
            Canopy.Velocity = Vector3.Zero;
            Canopy.AngularVelocity = Vector3.Zero;
            RightingProgress = MathF.Min(1f, RightingProgress + dt / RightingS);
            if (RightingProgress >= 1f)
            {
                // v25 (« Vela a recolocar ») : la voile est posée à plat sur le sol devant le pilote (face au vent), et non
                // plus pivotée autour des mousquetons (elle restait en tas, à hauteur des mousquetons). Le message de remise
                // ne sort que si la voile est réellement à l'endroit et face au vent.
                PlaceLaidOnGround(_rightTo);
                RightingProgress = 0f;
                _rightingRequest = false;
                Canopy.Velocity = Vector3.Zero;
                Canopy.AngularVelocity = Vector3.Zero;
                HoldLines();
                SettleOnGround();
                if (CanopyUpright && CanopyFacingWind && _laid) Raise("EVENT_CANOPY_RIGHTED", 3);
                else Raise("EVENT_CANOPY_WRONG_WAY", 3);
                return;
            }
            SetCanopyAbout(RightingPose(RightingProgress), _rightPivot, _rightPivotLocal);
            HoldLines();
        }

        /// <summary>Orientation de la voile à la progression p (0..1) de la remise.</summary>
        Quaternion RightingPose(float p)
        {
            if (p <= 0.5f) return ArcPose(_rightFrom, _rightMid, SimMath.Smoothstep(0f, 1f, 2f * p), _rightLong, _rightAxis, _rightAngle);
            return Quaternion.Normalize(Quaternion.Slerp(_rightMid, _rightTo, SimMath.Smoothstep(0f, 1f, 2f * p - 1f)));
        }

        /// <summary>Rotation de `from` vers `to` à la fraction f. Par le chemin court (sens de la rotation la plus courte)
        /// ou le chemin long (rotation dans l'autre sens) selon `lng` ; axe et angle de la rotation relative.</summary>
        static Quaternion ArcPose(Quaternion from, Quaternion to, float f, bool lng, Vector3 axis, float angle)
        {
            if (!lng) return Quaternion.Normalize(Quaternion.Slerp(from, to, f));
            float a = (2f * MathF.PI - angle) * f;
            return Quaternion.Normalize(Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(-axis, a), from));
        }

        /// <summary>Choisit le sens de l'étape 1 (retournement) : le chemin court ou long dont le point le plus bas reste le
        /// plus haut au-dessus du sol. Calcul hors pas réel : la pose de la voile est rétablie après.</summary>
        void ChooseRightingRoute()
        {
            var rel = Quaternion.Normalize(_rightMid * Quaternion.Conjugate(_rightFrom));
            if (rel.W < 0f) rel = new Quaternion(-rel.X, -rel.Y, -rel.Z, -rel.W);
            _rightAngle = 2f * MathF.Acos(SimMath.Clamp(rel.W, -1f, 1f));
            float sn = MathF.Sqrt(MathF.Max(1f - rel.W * rel.W, 1e-12f));
            _rightAxis = sn < 1e-4f ? Vector3.UnitX : new Vector3(rel.X, rel.Y, rel.Z) / sn;
            var savePos = Canopy.Position;
            var saveQ = Canopy.Orientation;
            float best = float.MinValue;
            bool bestLong = false;
            foreach (bool lng in new[] { false, true })
            {
                float low = float.MaxValue;
                for (int i = 1; i < 16; i++)
                {
                    var q = ArcPose(_rightFrom, _rightMid, i / 16f, lng, _rightAxis, _rightAngle);
                    SetCanopyAbout(q, _rightPivot, _rightPivotLocal);
                    low = MathF.Min(low, GroundClearance());
                }
                if (low > best) { best = low; bestLong = lng; }
            }
            _rightLong = bestLong;
            Canopy.Position = savePos;
            Canopy.Orientation = saveQ;
        }

        /// <summary>Milieu des mousquetons (repère pilote, suspentes non décalées) : point d'attache des suspentes côté pilote.</summary>
        Vector3 CarabinerMid() => new Vector3(0f, 0.5f * (CarabinerLocal[0].Y + CarabinerLocal[1].Y), 0f);

        /// <summary>Pose la voile avec la rotation q autour du point monde `pivotWorld` (les mousquetons), dont la position
        /// dans le repère de la voile est `pivotLocal` (fixe pendant la rotation).</summary>
        void SetCanopyAbout(Quaternion q, Vector3 pivotWorld, Vector3 pivotLocal)
        {
            Canopy.Orientation = q;
            Canopy.Position = pivotWorld - Vector3.Transform(pivotLocal, q);
        }

        /// <summary>Remise, étape 2 (v25) : la voile est étalée à plat sur le sol, DERRIÈRE le pilote (départ dos à la voile :
        /// le pilote fait face au cap de départ, LaunchHeadingRad, et son bord d'attaque regarde vers lui, face au vent ; sans
        /// vent, dans la pente). Son centre d'attaches est reculé jusqu'à ce que toutes les suspentes tiennent quand le pilote
        /// est DEBOUT (le relevé ne tend donc pas la voile). Les suspentes sont ramenées à leur longueur par HoldLines ensuite.</summary>
        void PlaceLaidOnGround(Quaternion unused)
        {
            SetLaidFlat(true);
            float h = LaunchHeadingRad();
            var fwd = new Vector3(MathF.Sin(h), 0f, -MathF.Cos(h));
            // Bord d'attaque face au vent (vent notable) ; sans vent, dans l'axe du pilote (la pente, sur pente).
            var wv = Atmosphere.WindAt(ToWorld(Pilot.Position), (float)TimeS);
            var wh = new Vector3(wv.X, 0f, wv.Z);
            var le = wh.Length() >= RightingWindMin ? -SimMath.SafeNormalize(wh) : fwd;
            var q = LyingPose(le, 1f);
            var c = Vector3.Zero;
            int n = 0;
            foreach (var ln in Lines) { if (ln == null) continue; c += ln.CanopyPoint; n++; }
            if (n > 0) c /= n;
            LaidDistance = 0f;
            for (int s = 0; s <= LaidSearchSteps; s++)
            {
                float d = LaidReach * Spec.LineLength * (1f - s / (float)LaidSearchSteps);
                var g = new Vector3(Pilot.Position.X - fwd.X * d, 0f, Pilot.Position.Z - fwd.Z * d);
                g.Y = GroundAtLocal(g);
                Canopy.Orientation = q;
                Canopy.Position = g - Vector3.Transform(c, q);
                LaidDistance = d;
                if (LinesFitStanding(h, StandingOrigin(h))) break;   // le plus près du pilote qui tient le pilote debout
            }
            _laidQ = Canopy.Orientation;
            _laidC = c;
            _laidAbs = ToWorld(Canopy.Position + Vector3.Transform(c, _laidQ));
        }

        /// <summary>Voile étalée à plat (v25) : tenue à son point de pose, orientation fixe, sans glisser sur la pente ni se
        /// soulever ; les suspentes la ramènent au pilote si besoin (HoldLines). Au sol seulement (posé ou crashé, remise faite).</summary>
        void HoldLaid()
        {
            var g = new Vector3((float)(_laidAbs.X - OriginX), (float)(_laidAbs.Y - OriginY), (float)(_laidAbs.Z - OriginZ));
            Canopy.Orientation = _laidQ;
            Canopy.Position = g - Vector3.Transform(_laidC, _laidQ);
            Canopy.Velocity = Vector3.Zero;
            Canopy.AngularVelocity = Vector3.Zero;
            HoldLines();
        }

        /// <summary>Nombre de cas essayés pour reculer la voile étalée (du centre à 0,9 L jusqu'à 0).</summary>
        const int LaidSearchSteps = 18;
        /// <summary>Tolérance (m) sur la longueur des suspentes pour la pose étalée.</summary>
        const float LaidLineTolerance = 0.02f;

        /// <summary>Cap de départ au sol (rad, repère du pilote) : face au vent d'où il vient (vent notable) ; sans vent, face à
        /// la pente (ligne de plus grande pente, la course descend) à partir de LaunchSite.SlopeLaunchMinDeg ; sur le plat, le cap
        /// du pilote. Le pilote debout et la voile étalée derrière lui suivent ce cap.</summary>
        public float LaunchHeadingRad()
        {
            var nrm = GroundNormal(Pilot.Position);
            float ny = MathF.Max(nrm.Y, 1e-3f);
            var down = new Vector2(nrm.X / ny, nrm.Z / ny);   // pente vers le bas (dh/dx, dh/dz opposés)
            if (down.Length() >= MathF.Tan(LaunchSite.SlopeLaunchMinDeg * MathF.PI / 180f)) return MathF.Atan2(down.X, -down.Y);   // pente : la ligne de plus grande pente, comme LaunchSite
            var w = Atmosphere.WindAt(ToWorld(Pilot.Position), (float)TimeS);
            var wh = new Vector3(w.X, 0f, w.Z);
            if (wh.Length() >= RightingWindMin) return MathF.Atan2(-wh.X, wh.Z);
            return HeadingDeg * SimMath.Deg2Rad;
        }

        /// <summary>Origine du pilote debout (repère sim) au cap h : pieds posés sur le relief à son point actuel.</summary>
        Vector3 StandingOrigin(float h)
        {
            var feet = Vector3.Transform(FeetLocal, Yaw(h));
            var o = new Vector3(Pilot.Position.X, 0f, Pilot.Position.Z);
            o.Y = GroundAtLocal(o + feet) - feet.Y;
            return o;
        }

        /// <summary>Vrai si, le pilote debout (origine `origin`, cap h), chaque suspente tient dans sa longueur (v25).</summary>
        bool LinesFitStanding(float h, Vector3 origin)
        {
            var yaw = Yaw(h);
            var shift = new Vector3(-WeightShiftActual * ShiftM, 0f, 0f);
            for (int k = 0; k < Lines.Length; k++)
            {
                var ln = Lines[k];
                if (ln == null) continue;
                var pa = origin + Vector3.Transform(ln.PilotPoint + shift, yaw);
                if (Vector3.Distance(pa, Canopy.ToWorld(ln.CanopyPoint)) > ln.RestLength + LaidLineTolerance) return false;
            }
            return true;
        }

        /// <summary>Distance du centre d'attaches de la voile posée, en part de la longueur de suspente (remise, v25).</summary>
        public const float LaidReach = 0.9f;

        /// <summary>Suspentes inextensibles (dossier § 15.16) : contrainte des mouvements de la voile au sol (remise,
        /// relevé). Les suspentes ne s'étirent jamais : chaque suspente est ramenée à sa longueur en rapprochant la voile
        /// du pilote (il tient ses suspentes). La voile tenue par ses suspentes peut être soulevée du sol (un bord
        /// rentre dans le sol → on la lève), mais elle ne s'enfonce pas. Les deux étapes sont alternées jusqu'à
        /// convergence. Le pilote ne bouge pas ici.</summary>
        void HoldLines(int maxIterations = 40)
        {
            UpdateLineLengths();   // les freins tenus raccourcissent les suspentes de frein (état posé : pas de pas physique)
            var shift = new Vector3(-WeightShiftActual * ShiftM, 0f, 0f);
            float worst, lift = 0f;
            for (int it = 0; it < maxIterations; it++)
            {
                worst = 0f;
                for (int k = 0; k < Lines.Length; k++)
                {
                    var ln = Lines[k];
                    var pa = Pilot.ToWorld(ln.PilotPoint + shift);
                    var pb = Canopy.ToWorld(ln.CanopyPoint);
                    var d = pb - pa;
                    float dist = d.Length();
                    float c = dist - ln.RestLength;
                    if (c <= 0f || dist < 1e-6f) continue;
                    Canopy.Position -= d * (c / dist);
                    worst = MathF.Max(worst, c);
                }
                lift = LiftOffGround();
                if (worst < 1e-4f && lift < 1e-4f) break;
            }
        }

        /// <summary>Ramène chaque suspente à sa longueur en rapprochant la voile du pilote (sans la lever ni la poser) :
        /// correction de fin de pas, quelques itérations.</summary>
        void ProjectLinesOnly(int iterations)
        {
            var shift = new Vector3(-WeightShiftActual * ShiftM, 0f, 0f);
            for (int it = 0; it < iterations; it++)
            {
                bool any = false;
                for (int k = 0; k < Lines.Length; k++)
                {
                    var ln = Lines[k];
                    var d = Canopy.ToWorld(ln.CanopyPoint) - Pilot.ToWorld(ln.PilotPoint + shift);
                    float dist = d.Length();
                    float c = dist - ln.RestLength;
                    if (c <= 0f || dist < 1e-6f) continue;
                    Canopy.Position -= d * (c / dist);
                    any = true;
                }
                if (!any) break;
            }
        }

        /// <summary>Plus petit dégagement (m) entre les bords de la voile et le relief sous eux (≤ 0 : un bord touche ou
        /// rentre dans le sol).</summary>
        float GroundClearance()
        {
            float clear = float.MaxValue;
            for (int k = 0; k < Panels; k++)
            {
                for (int e = 0; e < 2; e++)
                {
                    var p = Canopy.ToWorld(e == 0 ? LeadingEdge[k] : TrailingEdge[k]);
                    clear = MathF.Min(clear, p.Y - GroundAtLocal(p));
                }
            }
            return clear;
        }

        /// <summary>Lève la voile si un bord rentre dans le sol (jamais de descente). Renvoie la hauteur levée (m).</summary>
        float LiftOffGround()
        {
            float lift = -GroundClearance();
            if (lift <= 0f) return 0f;
            Canopy.Position += new Vector3(0f, lift, 0f);
            return lift;
        }

        /// <summary>Pose la voile sur le relief quand elle ne tient plus : elle descend tant que chaque suspente reste
        /// dans sa longueur (sinon elle descend moins, ou pas). Sans effet si un bord est déjà au sol.</summary>
        void SettleOnGround()
        {
            UpdateLineLengths();
            float clear = GroundClearance();
            if (!(clear > 1e-4f)) return;
            var save = Canopy.Position;
            float drop = clear;
            for (int i = 0; i < 6; i++, drop *= 0.5f)
            {
                Canopy.Position = save - new Vector3(0f, drop, 0f);
                if (LinesWithin()) return;
            }
            Canopy.Position = save;
        }

        /// <summary>Vrai si toutes les suspentes sont à leur longueur au plus (tolérance 1 mm).</summary>
        bool LinesWithin()
        {
            var shift = new Vector3(-WeightShiftActual * ShiftM, 0f, 0f);
            for (int k = 0; k < Lines.Length; k++)
            {
                var ln = Lines[k];
                if (Vector3.Distance(Pilot.ToWorld(ln.PilotPoint + shift), Canopy.ToWorld(ln.CanopyPoint)) - ln.RestLength > 1e-3f)
                    return false;
            }
            return true;
        }


        /// <summary>Repartir du sol (posé, voile déployée et bien placée) : le pilote est placé au point donné
        /// (sol, pas le centre du pilote) et la voile se gonfle comme au départ. Refusé si la voile est à remettre.</summary>
        public bool RelaunchFromLanded(Vector3 groundWorldPos, float heading)
        {
            if (!CanRelaunchFromLanded || !PilotUpright) return false;
            return PrepareLaunch(groundWorldPos, heading);
        }

        /// <summary>Pilote tombé (crash) : glissade freinée (CrashDecel), couchage progressif du corps (CrashLieS),
        /// pilote au repos quand il est au sol et immobile.</summary>
        void UpdateCrash(float dt)
        {
            CrashTimeS += dt;
            if (_standingUp)
            {
                // Relevé : le corps se redresse sur place (pieds au sol, sans glisser) ; voile immobile.
                Pilot.Velocity = Vector3.Zero;
                Pilot.AngularVelocity = Vector3.Zero;
                LyingFraction = SimMath.MoveToward(LyingFraction, 0f, dt / CrashLieS);
                if (LyingFraction <= 0f) FinishStandUp();
                return;
            }
            if (FeetOnGround) LyingFraction = SimMath.MoveToward(LyingFraction, 1f, dt / CrashLieS);
            PilotAtRest = FeetOnGround && Pilot.Velocity.Length() < AtRestSpeed;
            // Voile fermée que le vent traîne ou fait flotter : au bout de GatherDelayS, le pilote la ramasse et la tient
            // au sol (vitesse annulée, posée là où les suspentes le permettent) jusqu'à la remise ou le relevé.
            if (CollapsedFraction >= CanopyDownFraction && !CanopyDown) _gatherS += dt;
            else _gatherS = 0f;
            if (_gatherS > GatherDelayS) _gathered = true;
            if (_gathered)
            {
                Canopy.Velocity = Vector3.Zero;
                Canopy.AngularVelocity = Vector3.Zero;
                SettleOnGround();
            }
            // v26 : relevé automatique (pilote immobile, voile affalée à plat) ; la voile à remettre se propose ensuite au menu.
            _restS = CanStandUp ? _restS + dt : 0f;
            if (_restS >= CrashAutoStandS)
            {
                _restS = 0f;
                StandUp();
            }
        }
        float _restS;

        /// <summary>Lance le relevé du pilote couché (voile remise, à plat, pilote au repos : CanStandUp).</summary>
        public bool StandUp()
        {
            if (!CanStandUp) return false;
            _standingUp = true;
            return true;
        }

        /// <summary>Fin du relevé : pilote debout, pieds sur le sol, face au vent (ou à son cap s'il n'y a pas de vent
        /// notable) ; les suspentes sont tenues ; état posé, départ possible.</summary>
        void FinishStandUp()
        {
            _standingUp = false;
            float h = StandHeading();
            Pilot.Orientation = Yaw(h);
            Pilot.Velocity = Vector3.Zero;
            Pilot.AngularVelocity = Vector3.Zero;
            var feet = Pilot.ToWorld(FeetLocal);
            Pilot.Position += new Vector3(0f, GroundAtLocal(feet) - feet.Y, 0f);
            LyingFraction = 0f;
            PilotAtRest = true;
            HoldLines();
            Canopy.Velocity = Vector3.Zero;
            Canopy.AngularVelocity = Vector3.Zero;
            SetState(State.Landed);
        }

        /// <summary>Cap du pilote debout : face au vent (d'où il vient), comme au décollage ; sans vent notable, cap actuel.</summary>
        float StandHeading() => LaunchHeadingRad();

        void UpdateState(float dt)
        {
            bool wing = CurrentState == State.Flying || CurrentState == State.Ground || CurrentState == State.Settling;
            if (!wing) return;
            if (CurrentState == State.Flying) _flightTime += dt;
            if (CurrentState == State.Settling) SettleTimeS += dt;
            if (CurrentState == State.Flying && !FeetOnGround) UpdateApproach();
            if (FeetOnGround)
            {
                _airTimer = 0f;
                if (CurrentState == State.Flying)
                {
                    if (_flightTime < 4f && TouchdownVz < 3f)
                        SetState(State.Ground);   // rebond juste après l'envol : on reprend la course
                    else if (TouchdownVz > Harness.ImpactLimit(ViolentVz) || TouchdownSpeed > Harness.ImpactLimit(ViolentHorizontal))
                        Crash();                  // écrasé : impact violent du PILOTE (vertical > 5 m/s, ou glissade très rapide)
                    else if (TouchdownStalled)
                        Crash("EVENT_CRASH_STALL");   // voile décrochée près du sol : le pilote tombe
                    else if (BadLanding || !ApproachDetected)
                        BeginSettling(true);      // posé un peu dur (v26) : réussi, avec le conseil (EVENT_HARD_LANDING)
                    else if (CanRelaunch())
                        TouchAndGo();             // toucher-redécoller : pieds au sol, voile encore portante
                    else
                        BeginSettling(true);      // posé dans les limites : la voile retombe, le pilote reste debout
                }
                else if (CurrentState == State.Ground)
                {
                    // Au sol sans course ni vent, la voile n'est plus portée : elle retombe.
                    // Portée : course, ou voile encore gonflée dans l'air qui passe (une voile fermée posée n'est plus portée,
                    // même au vent : sa vitesse air n'est que celle du vent, § 15.16).
                    bool carrying = RunInput > 0.05f || (Airspeed >= SlackAirspeed && CollapsedFraction < CanopyDownFraction);
                    _slackTimer = carrying ? 0f : _slackTimer + dt;
                    if (_slackTimer > SlackTimeS) BeginSettling(false);
                }
            }
            else
            {
                _airTimer += dt;
                // Décollé : pieds au-dessus du sol depuis 0,4 s et à plus de 1,5 m, avec de la vitesse air ; ou soulevé par le vent
                // à plus de 3 m (la voile porte le pilote sans course : il est en vol, même à vitesse air plus faible).
                if ((CurrentState == State.Ground || CurrentState == State.Settling) && _airTimer > 0.4f
                    && ((HeightAboveGround() > 1.5f && Airspeed > 7f) || HeightAboveGround() > 3f))
                {
                    SetState(State.Flying);
                    _flightTime = 0f;
                    TouchdownVz = 0f;
                    TouchdownLateral = 0f;
                    TouchdownAligned = 0f;
                    TouchdownStalled = false;
                    _touchedDown = false;
                    _hintRaised = false;
                    ApproachDetected = false;
                    ApproachFailKey = "";
                    Raise("EVENT_TAKEOFF", 5);
                }
            }
            // Posé : pieds au sol et voile couchée (ou délai de sécurité). Ensuite la voile est rangeable.
            if (CurrentState == State.Settling)
            {
                _couchedS = CanopyDown ? _couchedS + dt : 0f;
                if (FeetOnGround && (_couchedS >= CouchedHoldS || SettleTimeS > SettleMaxS))
                {
                    SetState(State.Landed);
                    if (CanopyNeedsRighting) Raise("EVENT_CANOPY_WRONG_WAY", 3);
                }
            }
            if (CurrentState == State.Flying && !FeetOnGround && HeightAboveGround() > 2f)
            {
                TouchdownVz = 0f;
                TouchdownSpeed = 0f;
                TouchdownLateral = 0f;
                TouchdownAligned = 0f;
                TouchdownStalled = false;
            }
            for (int i = 0; i < _contactNow.Length; i++) _contactPrev[i] = _contactNow[i];
            // Contrôle « jamais de traversée » : pénétration résiduelle après correction.
            if (_obstaclesNear)
            {
                if (Obstacles.Overlap(ToWorld(Pilot.ToWorld(new Vector3(0f, -0.1f, 0f))), PilotSphereRadius, out var c0))
                    MaxPenetration = MathF.Max(MaxPenetration, c0.Depth);
                for (int k = 0; k < Panels; k++)
                {
                    if (Obstacles.Overlap(ToWorld(Canopy.ToWorld(LeadingEdge[k])), CanopySphereRadius, out var c1))
                        MaxPenetration = MathF.Max(MaxPenetration, c1.Depth);
                    if (Obstacles.Overlap(ToWorld(Canopy.ToWorld(TrailingEdge[k])), CanopySphereRadius, out var c2))
                        MaxPenetration = MathF.Max(MaxPenetration, c2.Depth);
                }
            }
        }

        // =====================================================================
        // Gonflage (départ classique « dos voile ») : modèle à 1 degré de liberté,
        // assumé non physique (dossier § 10.2 point 13), puis relais au modèle complet.
        // =====================================================================

        void StepInflation(float dt)
        {
            // Cobra (v29) : sa propre séquence (StepCobra) ; après un échec, la voile tombe devant puis le cobra se réarme.
            if (_cobraOn) { StepCobra(dt); return; }
            if (_cobraRetry)
            {
                FallAfterCobra(dt);
                return;
            }
            if (_cobraRoll != 0f) _cobraRoll = SimMath.MoveToward(_cobraRoll, 0f, dt * 0.5f);
            var fwd = new Vector3(MathF.Sin(InflationHeading), 0f, -MathF.Cos(InflationHeading));
            var right = new Vector3(MathF.Cos(InflationHeading), 0f, MathF.Sin(InflationHeading));
            // Dos voile : le pilote avance vers l'aval, la voile se lève derrière lui.
            // Face voile : il recule (la voile est devant lui) ; sa vitesse relative à l'air suit la même loi.
            float side = Style == LaunchStyle.Face ? -1f : 1f;
            var runDir = fwd * side;
            // Le pilote tourne vers sa voile (sellette, Q/E) : la voile garde son cap (inertie), donc son écart au cap du
            // pilote diminue d'autant. C'est « se déplacer sous elle » : la voile partie de côté revient dans l'axe.
            float steer = SteerInput * dt * 0.9f;
            InflationHeading += steer;
            float v = Vector3.Dot(Pilot.Velocity, runDir);
            float vmax = SimMath.Lerp(2.2f, 4.6f, SimMath.Clamp(InflationAngle / 1.2f, 0f, 1f)) * RunInput;
            v = SimMath.MoveToward(v, vmax, dt * (vmax > v ? 3f : 4f));
            var wind = Atmosphere.WindAt(ToWorld(Pilot.Position), (float)TimeS);
            // Vitesse relative de l'air sur la voile : la course du pilote et le vent de face s'ajoutent.
            float rel = v - Vector3.Dot(wind, runDir);
            // Pression des caissons : suit la vitesse air avec inertie (remplissage ~0,25 s, vidange ~0,5 s). Une voile
            // qui ne reçoit plus d'air (pilote arrêté) se vide : elle s'affaisse en retombant.
            float pTarget = SimMath.Clamp(rel / PressureFullSpeed, 0f, 1f);
            _pressure = SimMath.MoveToward(_pressure, pTarget, dt / (pTarget > _pressure ? PressureRiseS : PressureFallS));
            float panels = InflationAngle < 0.05f ? 1f : SimMath.Clamp(_pressure, 0.08f, 1f);
            for (int i = 0; i < Panels; i++) PanelInflation[i] = panels;
            float drift = CanopyDriftDeg * SimMath.Deg2Rad - steer;
            // Une voile de travers porte moins (composante utile cos φ).
            float relEff = rel * MathF.Cos(drift);
            float q = relEff * relEff / 25f;
            float brake = (BrakeLeft + BrakeRight) * 0.5f;
            float th = InflationAngle;
            // Écart latéral : le vent de travers fait lofer la voile (relaxation lente, 3 s) ;
            // un frein tire la voile de son côté (0,45 rad/s à pleine course). Relâché, l'écart
            // ne revient que lentement vers 0 : le pilote doit corriger s'il ne veut pas que la voile parte.
            float crossWind = Vector3.Dot(wind, right);
            float target = 0.5f * MathF.Atan(crossWind / MathF.Max(MathF.Abs(rel), 2f));
            float dDrift = (target - drift) / 3f + 0.45f * (BrakeRight - BrakeLeft);
            drift = SimMath.Clamp(drift + dDrift * dt, -1.5f, 1.5f);
            CanopyDriftDeg = drift * SimMath.Rad2Deg;
            // Voile de travers au-delà de ~50° : l'intrados ne se gonfle plus, elle retombe.
            float fall = MathF.Max(MathF.Abs(drift) - 0.9f, 0f) * 3f;
            // Traction des A (le pilote tire) moins la pesanteur et la traînée du gonflage.
            float acc = 1.8f * q * (1.45f - th / 1.6f) - 1.25f * MathF.Cos(th) - 1.6f * InflationRate
                        - 3.5f * brake * MathF.Max(InflationRate, 0f) - 1.0f * brake
                        + PullAcc * RaiseInput * (1f - 0.5f * th) - fall;
            InflationRate += acc * dt;
            InflationAngle = MathF.Max(InflationAngle + InflationRate * dt, 0f);
            if (InflationAngle == 0f) InflationRate = MathF.Max(InflationRate, 0f);
            // La voile montée puis retombée au sol (course trop courte, vent faible, pilote arrêté) : décollage raté.
            _inflPeak = MathF.Max(_inflPeak, InflationAngle);
            if (_inflPeak >= 0.4f && InflationAngle < 0.15f) RaiseLaunchHint();
            var next = Pilot.Position + runDir * v * dt;
            // Pieds sur le sol (et non le centre) : sur pente, le décalage des pieds compte.
            next.Y = GroundAtLocal(next + Vector3.Transform(FeetLocal, Yaw(InflationHeading))) - FeetLocal.Y;
            Pilot.Velocity = (next - Pilot.Position) / dt;
            Pilot.Position = next;
            Pilot.Orientation = Yaw(InflationHeading);
            // Au zénith, la voile est reprise par le pilote seulement si elle ne monte plus vite que InflationZenithRate :
            // sinon elle passe au-dessus et continue (tempérer aux freins). Passée devant, elle s'effondre sur le sol.
            if (InflationAngle >= InflationFrontAngle) PassInFront();
            else if (InflationAngle >= OverheadAngle && InflationRate <= InflationZenithRate) EnterGroundPhysics();
        }

        /// <summary>Décollage en cobra (v29) : CobraLaunch commande la levée de la voile (θ, inclinaison), le recentrage et le
        /// demi-tour. Le pilote reste sur place, pieds au sol ; au demi-tour il pivote sous la voile, dont le côté bascule de
        /// l'avant vers l'arrière (la posture de course du gonflage classique). Au-dessus de la tête et centrée, la voile passe à
        /// l'état au sol (EnterGroundPhysics) : le pilote court (Z) et décolle. Un échec fait tomber la voile (FallAfterCobra).</summary>
        void StepCobra(float dt)
        {
            var fwd = new Vector3(MathF.Sin(InflationHeading), 0f, -MathF.Cos(InflationHeading));
            var wind = Atmosphere.WindAt(ToWorld(Pilot.Position) + new Vector3(0f, CobraLaunch.WindHeightM, 0f), (float)TimeS);
            float head = Vector3.Dot(wind, fwd);   // vent de dos (m/s) : il arrive sur la voile, devant le pilote
            var before = _cobra.Phase;
            _cobra.Step(dt, BrakeLeft, BrakeRight, head, RunInput > 0.5f);
            var ph = _cobra.Phase;
            if (ph != before)
            {
                if (ph == CobraPhase.Arc) Raise("COBRA_LIFT", 5);
                else if (ph == CobraPhase.Centre) Raise("COBRA_CENTRE", 5);
                else if (ph == CobraPhase.Turn) Raise("COBRA_TURN", 5);
            }
            if (ph == CobraPhase.Failed)
            {
                _cobraOn = false;
                _cobraRetry = true;
                _hintRaised = true;   // un seul message : celui du cobra
                Raise(CobraFailKey(_cobra.Fail), 5);
                return;
            }
            if (ph == CobraPhase.Done)
            {
                // Demi-tour fini : la voile est au-dessus du pilote, dos voile ; le gonflage normal est terminé.
                _cobraOn = false;
                CobraChosen = false;
                Style = LaunchStyle.Back;
                _cobraSide = 1f;
                _cobraRoll = 0f;
                InflationHeading = _cobraH0 + MathF.PI;
                InflationAngle = OverheadAngle;
                InflationRate = 0f;
                CanopyDriftDeg = 0f;
                HoldPilotAtLaunch();
                // Le pilote enchaîne sa course sous la voile : petite vitesse de sortie (pilote et voile ensemble).
                Pilot.Velocity = new Vector3(MathF.Sin(InflationHeading), 0f, -MathF.Cos(InflationHeading)) * CobraExitMs;
                EnterGroundPhysics();
                return;
            }
            float prevTheta = InflationAngle;
            if (ph == CobraPhase.Turn)
            {
                // Pivot sous la voile : cap du pilote en 1,2 s ; le côté de la voile passe de devant (−1) à derrière (+1).
                float s = _cobra.Turn * _cobra.Turn * (3f - 2f * _cobra.Turn);   // ease in-out
                InflationHeading = _cobraH0 + MathF.PI * s;
                _cobraSide = SimMath.Lerp(-1f, 1f, s);
            }
            else
            {
                if (_cobra.Phase == CobraPhase.Ready || _cobra.Phase == CobraPhase.Arc || _cobra.Phase == CobraPhase.Centre)
                    _cobraH0 = InflationHeading;
                _cobraSide = -1f;
            }
            InflationAngle = _cobra.Lift * OverheadAngle;
            _cobraRoll = _cobra.Roll;
            InflationRate = dt > 0f ? (InflationAngle - prevTheta) / dt : 0f;
            for (int i = 0; i < Panels; i++) PanelInflation[i] = 1f;
            HoldPilotAtLaunch();
        }

        /// <summary>Pilote posé sur place, face à sa voile (cap InflationHeading) : pieds sur le sol, sans vitesse.</summary>
        void HoldPilotAtLaunch()
        {
            Pilot.Velocity = Vector3.Zero;
            Pilot.AngularVelocity = Vector3.Zero;
            var next = Pilot.Position;
            next.Y = GroundAtLocal(next + Vector3.Transform(FeetLocal, Yaw(InflationHeading))) - FeetLocal.Y;
            Pilot.Position = next;
            Pilot.Orientation = Yaw(InflationHeading);
        }

        /// <summary>Après un échec du cobra, la voile retombe devant le pilote (θ → 0) ; une fois posée, le cobra se réarme
        /// (même pilote, même voile : on peut retenter en tenant un frein).</summary>
        void FallAfterCobra(float dt)
        {
            float prev = InflationAngle;
            InflationAngle = MathF.Max(InflationAngle - dt * 0.9f, 0f);
            InflationRate = dt > 0f ? (InflationAngle - prev) / dt : 0f;
            _cobraRoll = SimMath.MoveToward(_cobraRoll, 0f, dt * 0.5f);
            for (int i = 0; i < Panels; i++) PanelInflation[i] = 1f;
            HoldPilotAtLaunch();
            if (InflationAngle <= 0f)
            {
                _cobraRetry = false;
                _cobraOn = true;
                _cobra.Reset();
                _cobraSide = -1f;
                _cobraRoll = 0f;
            }
        }

        static string CobraFailKey(CobraFail f)
        {
            switch (f)
            {
                case CobraFail.ArcTooShort: return "COBRA_FAIL_ARC";
                case CobraFail.Overshoot: return "COBRA_FAIL_OVERSHOOT";
                case CobraFail.Early: return "COBRA_FAIL_EARLY";
                case CobraFail.Uncentred: return "COBRA_FAIL_CENTRE";
                case CobraFail.WindLost: return "COBRA_FAIL_WIND";
                default: return "COBRA_FAIL_ARC";
            }
        }

        /// <summary>La voile est passée devant le pilote (gonflage trop rapide, freins non tenus) : elle tombe sur le sol
        /// en avant, s'effondre (état Settling, pilote debout). Le posé et la remise suivent comme après un atterrissage.</summary>
        void PassInFront()
        {
            InflationPoseLocal(out var q, out var p);
            Canopy.Orientation = q;
            Canopy.Position = p;
            Canopy.Velocity = Pilot.Velocity;
            Canopy.AngularVelocity = Vector3.Zero;
            _windPrevValid = false;
            BeginSettling(false);
            Raise("EVENT_OVERSHOOT", 5);
        }

        /// <summary>Pose de la voile pendant le gonflage, en repère local du pilote (origine flottante non appliquée) :
        /// rotation autour des mousquetons (l'arc de montée), écart de cap, puis translation qui ramène chaque suspente à
        /// sa longueur au repos : les suspentes ne s'étirent pas pendant le gonflage (≤ 1,01 ; sans cela, une voile de
        /// travers étirait ses suspentes de 2 à 3 %).</summary>
        void InflationPoseLocal(out Quaternion q, out Vector3 origin)
        {
            var yawC = Yaw(InflationHeading + CanopyDriftDeg * SimMath.Deg2Rad);
            var rest = RestCanopyTransform();
            var back = Quaternion.CreateFromAxisAngle(Vector3.UnitX, StyleSide() * (MathF.PI * 0.5f - InflationAngle));
            var pivot = new Vector3(0f, 0.42f, 0f);
            origin = Pilot.Position + Vector3.Transform(pivot + Vector3.Transform(rest.Origin - pivot, back), yawC);
            // Cobra (v29) : l'aile levée d'un côté (inclinaison autour de son axe, avant l'arc de repos).
            var roll = _cobraRoll != 0f ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, _cobraRoll) : Quaternion.Identity;
            q = yawC * back * rest.Rotation * roll;
            if (Lines[0] == null) return;   // pas de suspentes (voile jamais préparée) : pose cinématique seule
            var shift = new Vector3(-WeightShiftActual * ShiftM, 0f, 0f);
            for (int it = 0; it < 40; it++)
            {
                float worst = 0f;
                for (int k = 0; k < Lines.Length; k++)
                {
                    var ln = Lines[k];
                    var pa = Pilot.ToWorld(ln.PilotPoint + shift);
                    var d = origin + Vector3.Transform(ln.CanopyPoint, q) - pa;
                    float dist = d.Length();
                    float c = dist - InflationLineRest(k);
                    if (c <= 0f || dist < 1e-6f) continue;
                    origin -= d * (c / dist);
                    worst = MathF.Max(worst, c);
                }
                if (worst < 1e-5f) break;
            }
        }

        /// <summary>Longueur au repos d'une suspente pendant le gonflage : les A, B, C à leur pose étalée, les freins selon
        /// leur course (même formule que UpdateLineLengths).</summary>
        float InflationLineRest(int k)
        {
            if (k < 12) return _inflRest[k];
            return k == 12 ? _brakeGeomL + (Spec.BrakeTautCm - BrakeLeftCm) * 0.01f
                           : _brakeGeomR + (Spec.BrakeTautCm - BrakeRightCm) * 0.01f;
        }

        void AssistGroundHandling()
        {
            var rel = Vector3.Transform(Canopy.Position - Pilot.Position, Quaternion.Conjugate(Pilot.Orientation));
            var v = Pilot.Velocity;
            float path = v.Length() > 0.5f ? MathF.Atan2(v.Y, new Vector2(v.X, v.Z).Length()) : 0f;
            float normalAhead = Spec.LineLength * MathF.Sin(SimMath.Clamp(-(0.16f + path - Spec.Rigging), 0f, 0.6f));
            _assistBrake = SimMath.Clamp((-rel.Z - normalAhead - 0.8f) / 2f, 0f, 0.55f);
        }

        void EnterGroundPhysics()
        {
            var yaw = Yaw(InflationHeading);
            var yawC = Yaw(InflationHeading + CanopyDriftDeg * SimMath.Deg2Rad);
            var rest = RestCanopyTransform();
            var vRun = Pilot.Velocity;
            float path = vRun.Length() > 0.5f ? MathF.Atan2(vRun.Y, new Vector2(vRun.X, vRun.Z).Length()) : 0f;
            float tilt = SimMath.Clamp(0.16f + path - Spec.Rigging, -0.6f, MathF.PI * 0.5f - OverheadAngle);
            var back = Quaternion.CreateFromAxisAngle(Vector3.UnitX, StyleSide() * tilt);
            var v = Pilot.Velocity;
            Pilot.Orientation = yaw;
            var pivot = new Vector3(0f, 0.42f, 0f);
            Canopy.Orientation = yawC * back * rest.Rotation;
            Canopy.Position = Pilot.Position + Vector3.Transform(pivot + Vector3.Transform(rest.Origin - pivot, back), yawC);
            var axis = Vector3.Transform(Vector3.UnitX, yawC);
            var omega = axis * -SimMath.Clamp(InflationRate, 0f, 0.3f);
            Canopy.Velocity = v + Vector3.Cross(omega, Canopy.Position - Pilot.Position);
            Canopy.AngularVelocity = omega;
            Pilot.AngularVelocity = Vector3.Zero;
            for (int i = 0; i < Panels; i++) PanelAlphaLp[i] = 0.15f;
            _airTimer = 0f;
            _windPrevValid = false;
            SetState(State.Ground);
            Raise("EVENT_WING_UP", 5);
        }

        /// <summary>Sens de l'arc de la voile au gonflage : +1 dos voile (voile derrière), −1 face voile.</summary>
        float StyleSide() => _cobraOn ? _cobraSide : (Style == LaunchStyle.Face ? -1f : 1f);

        /// <summary>Pose de la voile pendant le gonflage (repère MONDE).</summary>
        public Pose InflationCanopyTransform()
        {
            InflationPoseLocal(out var q, out var origin);
            return new Pose(q, ToWorld(origin));
        }

        // =====================================================================
        // Divers
        // =====================================================================

        void Recenter()
        {
            var p = Pilot.Position;
            if (MathF.Abs(p.X) < OriginRecenter && MathF.Abs(p.Y) < OriginRecenter && MathF.Abs(p.Z) < OriginRecenter)
                return;
            OriginX += p.X;
            OriginY += p.Y;
            OriginZ += p.Z;
            Pilot.ShiftOrigin(p);
            Canopy.ShiftOrigin(p);
        }

        /// <summary>Axe pilote → voile : du milieu des mousquetons au centre de la voile.</summary>
        public Vector3 LineAxis()
        {
            var mid = Pilot.ToWorld(new Vector3(-WeightShiftActual * ShiftM, 0.42f, 0f));
            return SimMath.SafeNormalize(Canopy.Position - mid);
        }

        void UpdateTelemetry(float dt)
        {
            bool flying = CurrentState == State.Flying || CurrentState == State.Ground || CurrentState == State.Settling;
            var wind = _windSampled ? _wind[Panels] : Vector3.Zero;
            var windP = _windSampled ? _wind[Panels + 1] : Vector3.Zero;
            Airspeed = flying ? (Canopy.Velocity - wind).Length() : Pilot.Velocity.Length();
            PilotAirspeed = flying ? (Pilot.Velocity - windP).Length() : Pilot.Velocity.Length();
            Vario = Pilot.Velocity.Y;
            GroundSpeed = new Vector2(Pilot.Velocity.X, Pilot.Velocity.Z).Length();
            // Panneaux : position monde (pour le rendu, y compris voile couchée) et contacts au sol.
            // Posée (Landed, figée) : on garde les derniers contacts calculés, ceux de l'atterrissage.
            bool contacts = flying || CurrentState == State.Landed;
            for (int i = 0; i < Panels; i++)
            {
                PanelWorldPos[i] = ToWorld(Canopy.ToWorld(PanelPos[i]));
                if (contacts) PanelTouching[i] = _contactNow[2 * i] || _contactNow[2 * i + 1];
            }
            var fwd = -Pilot.AxisZ;
            HeadingDeg = PosMod(MathF.Atan2(fwd.X, -fwd.Z) * SimMath.Rad2Deg, 360f);
            float prevHeading = CanopyHeadingDeg;
            var cf = -Canopy.AxisZ;
            var cu = Canopy.AxisY;
            // Cap de la voile : direction de la corde ; si la voile est très inclinée, on prend
            // la projection horizontale de (corde + normale) pour rester défini.
            var ch = new Vector3(cf.X, 0f, cf.Z);
            if (ch.LengthSquared() < 0.04f) ch += new Vector3(cu.X, 0f, cu.Z) * MathF.Sign(-cf.Y);
            CanopyHeadingDeg = PosMod(MathF.Atan2(ch.X, -ch.Z) * SimMath.Rad2Deg, 360f);
            float dh = CanopyHeadingDeg - prevHeading;
            if (dh > 180f) dh -= 360f; else if (dh < -180f) dh += 360f;
            TurnRateDeg = dh / dt;
            // Inclinaison et abattée : axe des suspentes dans le repère du cap DE LA VOILE
            // (le pilote peut vriller sous ses élévateurs).
            var axis = LineAxis();
            var fh = SimMath.SafeNormalize(ch);
            var right = new Vector3(-fh.Z, 0f, fh.X);
            BankDeg = MathF.Atan2(Vector3.Dot(axis, right), axis.Y) * SimMath.Rad2Deg;
            var load = Vector3.Zero;
            var loadShift = new Vector3(-WeightShiftActual * ShiftM, 0f, 0f);
            for (int k = 0; k < Lines.Length; k++)
            {
                var ln = Lines[k];
                if (ln.Tension <= 0f) continue;
                var pa = Pilot.ToWorld(ln.PilotPoint + loadShift);
                load += SimMath.SafeNormalize(Canopy.ToWorld(ln.CanopyPoint) - pa) * ln.Tension;
            }
            LoadLeanDeg = MathF.Atan2(Vector3.Dot(load, right), load.Y) * SimMath.Rad2Deg;
            LinePitchDeg = MathF.Atan2(Vector3.Dot(axis, fh), axis.Y) * SimMath.Rad2Deg;
            PitchDeg = MathF.Asin(SimMath.Clamp(-Canopy.AxisZ.Y, -1f, 1f)) * SimMath.Rad2Deg;
            AngleOfAttackDeg = (PanelAlpha[Panels / 2 - 1] + PanelAlpha[Panels / 2]) * 0.5f * SimMath.Rad2Deg;
            // Accéléromètre au pilote : force spécifique (a − g), filtrée sur ~0,1 s.
            float gTarget = 1f;
            if (CurrentState == State.Flying && _pilotVelValid)
            {
                var a = (Pilot.Velocity - _pilotVelPrev) / dt;
                gTarget = (a + new Vector3(0f, G, 0f)).Length() / G;
            }
            _pilotVelPrev = Pilot.Velocity;
            _pilotVelValid = flying;
            GLoad = CurrentState == State.Flying ? SimMath.Lerp(GLoad, gTarget, SimMath.Clamp(dt / 0.1f, 0f, 1f)) : 1f;
            // --- Pose du pilote (animation) ---
            bool lying = CurrentState == State.Crashed && LyingFraction >= 0.5f;
            var hands = BStall || BPull > 0.05f ? HandsTask.BStall
                      : BigEars || EarsPull > 0.05f ? HandsTask.BigEars
                      : (RearRiserLeft + RearRiserRight) > 0.02f ? HandsTask.RearRisers
                      : HandsTask.Brakes;
            // Approche finale : le pilote se redresse dans la sellette, jambes sorties (ApproachPosture).
            ApproachPosture = CurrentState == State.Flying && CollapsedFraction < ApproachMaxClosed && HeightAboveGround() < ApproachHeightM;
            float legs = ApproachPosture ? 1f : Speedbar;
            PilotState = new PilotPose
            {
                HarnessShift = WeightShiftActual,
                HipShiftM = WeightShiftActual * ShiftM,
                TorsoLeanDeg = WeightShiftActual * 25f,
                HandLeftCm = hands == HandsTask.Brakes ? BrakeLeftCm : hands == HandsTask.RearRisers ? RearRiserLeft * Spec.RearRiserMaxCm : 0f,
                HandRightCm = hands == HandsTask.Brakes ? BrakeRightCm : hands == HandsTask.RearRisers ? RearRiserRight * Spec.RearRiserMaxCm : 0f,
                Hands = hands,
                LegExtension = legs,
                FootTravelCm = SpeedbarCm,
                KneeAngleDeg = 90f + 85f * legs,
                HarnessRollDeg = MathF.Asin(SimMath.Clamp(-Pilot.AxisX.Y, -1f, 1f)) * SimMath.Rad2Deg,
                HarnessPitchDeg = MathF.Asin(SimMath.Clamp(fwd.Y, -1f, 1f)) * SimMath.Rad2Deg,
                LoadFactor = GLoad,
                BrakeForceLeftN = Lines[12] != null ? Lines[12].Tension : 0f,
                BrakeForceRightN = Lines[13] != null ? Lines[13].Tension : 0f,
                Standing = (CurrentState != State.Flying || ApproachPosture) && CurrentState != State.InTree && !lying,
                Lying = lying,
                LyingFraction = LyingFraction,
            };
        }

        internal static float PosMod(float x, float m)
        {
            float r = x % m;
            if ((r < 0f && m > 0f) || (r > 0f && m < 0f)) r += m;
            return r;
        }

        public double Altitude() => OriginY + Pilot.Position.Y;

        /// <summary>Hauteur au-dessus de la surface (sol, ou eau du lac) : ce qu'affichent les instruments et le conseil d'approche.
        /// HeightAboveGround compte depuis le fond du lac (28 m affichés, posé sur l'eau).</summary>
        public float HeightAboveSurface()
        {
            float h = HeightAboveGround();
            return Math.Min(h, PilotWorldPosition().Y - LakeLevel);
        }

        public float HeightAboveGround()
        {
            var w = PilotWorldPosition();
            return w.Y - (Hf.Contains(w.X, w.Z) ? Hf.HeightAt(w.X, w.Z) : 0f);
        }

        /// <summary>Empreinte déterministe de l'état (tests de déterminisme) : FNV-1a 64 bits.</summary>
        public ulong StateHash()
        {
            ulong hsh = 14695981039346656037UL;
            void D(double x) { ulong b = (ulong)BitConverter.DoubleToInt64Bits(x); for (int k = 0; k < 8; k++) { hsh ^= (b >> (8 * k)) & 0xFF; hsh *= 1099511628211UL; } }
            void F(float x) { uint b = (uint)BitConverter.SingleToInt32Bits(x); for (int k = 0; k < 4; k++) { hsh ^= (b >> (8 * k)) & 0xFF; hsh *= 1099511628211UL; } }
            void V(Vector3 v) { F(v.X); F(v.Y); F(v.Z); }
            D(OriginX); D(OriginY); D(OriginZ);
            V(Pilot.Position); V(Canopy.Position); V(Pilot.Velocity);
            var q = Canopy.Orientation; F(q.X); F(q.Y); F(q.Z); F(q.W);
            return hsh;
        }
    }
}
