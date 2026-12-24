using System.Collections.Generic;
using ChMickair.Sim;
using UnityEngine;

// Pilote procédural (~1,75 m) dans sa sellette, articulé par les commandes :
//   - mains : tiennent les poignées de frein sous la poulie C (bras hauts), descendent vers la hanche
//     selon la course réelle des mains (0 → 80 cm, Spec.BrakeHandTravelCm) ; gonflage : élévateurs A ;
//   - buste : penche du côté de la sellette (≈ 20°), sellette qui roule (≈ 8°) ;
//   - jambes : pliées (~90°) → tendues sur le barreau d'accélérateur, pilote plus couché ;
//   - tête : regard libre (lacet / tangage), à moitié stabilisée par rapport au buste.
// Équipement : casque de parapente (coque claire, visière, sangle, autocollants), gants, veste, pantalon,
// chaussures de randonnée montantes ;
// sellette à cocon (dossier, protection arrondie), sangles, mousquetons, cockpit + vario,
// radio sur la sangle de poitrine, barreau d'accélérateur.
// Toutes les positions sont dans le repère du parent (repère pilote Unity : origine au
// centre de masse du pilote de la simulation, +z avant).
namespace ChMickair.Game.Glider
{
    /// <summary>Accessoires emportés, visibles sur le pilote (v18) : lunettes de soleil (sur le casque ou le visage), vario de
    /// poignet (boîtier au poignet gauche), GPS (sur la sellette), radio (sur la bretelle, côté gauche) et secours équipé
    /// (v20 : sac de secours sous la sellette). Un accessoire sans visuel (anémomètre, gourde) n'a pas de champ ici.</summary>
    public struct PilotAccessories
    {
        public bool Glasses, WristVario, Gps, Radio, Rescue;
        /// <summary>v25 : anémomètre (mât à coupelles, bretelle droite) et gourde (sellette, côté droit).</summary>
        public bool Anemometer, Flask;

        public bool Same(PilotAccessories o) => Glasses == o.Glasses && WristVario == o.WristVario && Gps == o.Gps && Radio == o.Radio
                                               && Rescue == o.Rescue && Anemometer == o.Anemometer && Flask == o.Flask;
    }

    public sealed class PilotRig : MonoBehaviour
    {
        [Header("Couleurs")]
        public Color Jacket = new Color(0.16f, 0.36f, 0.78f);
        public Color Pants = new Color(0.22f, 0.24f, 0.27f);
        public Color Skin = new Color(0.86f, 0.66f, 0.53f);
        public Color Hair = new Color(0.30f, 0.19f, 0.11f);
        public Color Lips = new Color(0.58f, 0.32f, 0.29f);
        public Color Glove = new Color(0.05f, 0.05f, 0.055f);
        public Color Boot = new Color(0.55f, 0.43f, 0.31f);
        public Color HarnessColor = new Color(0.25f, 0.27f, 0.30f);
        public Color HarnessAccent = new Color(1.0f, 0.45f, 0.08f);

        [Header("Postures")]
        public float HarnessRollDeg = 8f;      // roulis de la sellette à fond de sellette
        /// <summary>Part de l'inclinaison du buste gardée avec le corps FBX (voir ApplyPose).</summary>
        public const float FbxLeanScale = 1f;
        public float LeanDeg = 12f;            // buste penché en plus, du côté du virage
        public float ReclineDeg = 18f;         // dossier incliné en vol (buste légèrement penché vers l'arrière, réf. 42)
        public float ReclineSpeedbarDeg = 14f; // couché davantage sur l'accélérateur
        public float HeadStabilize = 0.6f;     // part du roulis/tangage du buste compensée par la tête
        public float CameraLeanFactor = 0.1f;  // part du déport latéral du buste suivie par la caméra (sinon la tête part vers l'élévateur intérieur)
        public float CameraHeadStabilize = 0.8f; // part du dossier incliné (tangage) compensée par la tête vue en 1re personne : horizon stable
        public float CameraRollFactor = 0.6f;    // part du roulis sellette + buste suivie par l'horizon en virage

        // Dimensions (m)
        // Portage de la proposition v27 : la longueur des bras suit la morphologie (SetMorphology) ; les jambes gardent la leur
        // (les pieds restent au sol : la hauteur du pilote est fixée par la simulation).
        static float UpperArm = 0.30f, Forearm = 0.27f;
        // Corps FBX : longueurs naturelles du rig (BuildParts) ; procédural : 0,44 m.
        static float Thigh = 0.44f, Shin = 0.44f;
        /// <summary>Carrure courante (largeur du buste, rayon des bras, écart des épaules), recalculée à chaque BuildParts.</summary>
        static float BodyW = 1f;
        // Hanches à 15 cm sous les mousquetons (et non 40) : élévateurs qui partent des hanches,
        // maillons à hauteur des aisselles / yeux en vol comme sur la référence.
        const float HipBelowCarab = 0.15f;
        // Assise : hanches 6 cm sous les mousquetons (mousquetons à hauteur de poitrine, réf. 42).
        const float SeatBelowCarab = 0.06f;
        // Épaules : axes à ±20 cm (les élévateurs passent à l'intérieur des bras, sur les épaules).
        // (axes des épaules dans le repère du dossier, sans le roulis du buste : elles restent au harnais, à l'écart des
        // mousquetons, qui sont à hauteur d'épaule et un peu devant)
        const float ShoulderX = 0.22f, ShoulderY = 0.52f, ShoulderZ = -0.08f;
        // Assis (en vol, au sol assis) : épaules ~27 cm au-dessus des mousquetons et ~10 cm en retrait.
        const float ShoulderYSeat = 0.36f, ShoulderZSeat = -0.10f;
        // Mains aux freins, vol (repère sellette, m : x = côté de la main, y = haut, z = avant) : frein 0 = poings fermés
        // devant le buste, à hauteur du menton, un peu à l'extérieur des élévateurs (référence client) ; 100 % = main
        // le long de la hanche, bras presque tendu vers le bas.
        const float BrakeHandX = 0.24f, BrakeHandY = 0.38f, BrakeHandZ = 0.05f;
        // Chantier 10 : 0,27 → 0,31 et 0,10 m vers l'avant à 100 %, plus un arc (coudes écartés, poing devant) au milieu de la course (la ligne de frein part de la poulie, haut et devant : la main tirée reste devant le buste) : le poing tiré passe le long de la hanche, devant le buste, et reste visible
        // depuis les yeux (avant : caché derrière le buste dès 40 % de frein).
        const float BrakeHipX = 0.31f, BrakeHipZ = 0.10f, BrakeBumpX = 0.10f, BrakeBumpZ = 0.18f;
        // Grandes oreilles : mains sur les A extérieures, au-dessus des épaules.
        const float EarGripAlongM = 0.44f, EarGripOutM = 0.12f, EarGripForwardM = 0.08f;
        // Poulie d'accélérateur, côté sellette (m, depuis l'axe).
        const float SpeedPulleyX = 0.28f, SpeedPulleyZ = 0.02f;
        // Main sur la poignée de frein (repère poignet) : origine du poing, décalée vers la paume.
        static readonly Vector3 HandGrip = new Vector3(0f, -0.036f, 0.070f);
        // Accélérateur (vol) : décalage des mains (repère sellette, m : x = vers l'extérieur du côté de la main, y = haut,
        // z = avant), proportionnel à l'accélérateur. Freins et physique inchangés. Réglable pour le banc.
        // v26 : à l'accélérateur, les mains restent sur les commandes, en dehors du buste (x > 0 : vers l'extérieur). Avec
        // l'ancien décalage (vers le centre et vers le bas), les bras passaient derrière le torse, vus de la poursuite.
        public static Vector3 SpeedHandOffset = new Vector3(0.05f, -0.02f, 0f);
        // Obstacles des bras (m) : rayons du bras haut et de l'avant-bras, fil ; tronçon à moins de HoldRadius d'un point de
        // prise (poignée, poignet) = tenu dans la main, exempté.
        const float LineRadius = 0.0015f, RiserR = 0.011f, HoldRadius = 0.10f;
        // Rayons du bras haut et de l'avant-bras pour le dégagement : les bras des modèles FBX sont plus gros que les capsules du corps procédural.
        static float UpperArmR = 0.052f, ForearmR = 0.038f;
        // Attache au mousqueton : la suspente part du mousqueton, exemptée sur 6 cm (comme au banc).
        const float CarabExempt = 0.06f;
        // Marge visée entre bras et fil (m) : le coude la maximise ; sous cette marge, la main se décale (3 cm).
        const float ClearTarget = 0.03f;
        readonly List<Seg2> _obst = new List<Seg2>();
        // Obstacles à portée du bras en cours de résolution (tri exact : un obstacle à plus de portée + 30 cm ne change aucun score) ; évite ≈ 3/4 des distances segment-segment.
        readonly List<Seg2> _obstArm = new List<Seg2>();
        readonly int[] _shiftBest = { -1, -1 }, _shiftTick = new int[2];
        const float ObstCap = 0.30f;
        /// <summary>Faux : tous les obstacles pour chaque bras (mesure avant / après du banc).</summary>
        public static bool ObstacleCull = true;
        /// <summary>Faux : les six décalages de main à chaque image (mesure avant / après du banc).</summary>
        public static bool ShiftMemo = true;
        // Proposition v27 : tampons réutilisés d'une image à l'autre (zéro allocation par image dans ApplyPose).
        readonly List<(float s, float e)> _ex = new List<(float s, float e)>();
        readonly ArmTarget[] _arms = new ArmTarget[2];
        readonly Vector3[] _holds = new Vector3[4], _carabsBuf = new Vector3[2], _shifts = new Vector3[6];
        /// <summary>Poids de la préférence de coude (m par radian de cos) face à la marge aux obstacles : fixé avant chaque résolution.</summary>
        float _elbowPrefW = 0.002f;

        /// <summary>Cycle de marche / course au sol (pilote debout, voile posée ou gonflée) : phase (rad, 2π = deux pas)
        /// et vitesse sol (m/s), mises à jour par <see cref="AdvanceGait"/> depuis la vitesse de la simulation.</summary>
        public float GaitPhase { get; private set; }
        public float GaitSpeed { get; private set; }
        /// <summary>Temps de pose cumulé (s), avancé par <see cref="AdvanceGait"/> : horloge des micro-mouvements en vol (jambes
        /// pendantes, main vivante), indépendante du cycle de marche (proposition v10).</summary>
        public float PoseTime { get; private set; }

        /// <summary>Avance le cycle de marche : cadence de 0,55 cycle/s à l'arrêt, ≈ 1,5 cycle/s en course.</summary>
        public void AdvanceGait(float speed, float dt)
        {
            GaitSpeed = Mathf.Max(0f, speed);
            float cadence = 0.55f + 0.24f * GaitSpeed;
            GaitPhase = Mathf.Repeat(GaitPhase + 2f * Mathf.PI * cadence * Mathf.Max(0f, dt), 2f * Mathf.PI);
            PoseTime += Mathf.Max(0f, dt);
        }

        /// <summary>Fixe directement la phase et la vitesse (captures : une image par phase du cycle).</summary>
        public void SetGait(float phase, float speed)
        {
            GaitPhase = Mathf.Repeat(phase, 2f * Mathf.PI);
            GaitSpeed = Mathf.Max(0f, speed);
        }

        // --- Sorties (repère parent) ---
        public Vector3 CarabinerLeft { get; private set; }
        public Vector3 CarabinerRight { get; private set; }
        public Quaternion HarnessRotation { get; private set; } = Quaternion.identity;
        public Vector3 GripLeft { get; private set; }
        public Vector3 GripRight { get; private set; }
        public Vector3 BarEndLeft { get; private set; }
        public Vector3 BarEndRight { get; private set; }
        public Vector3 SpeedPulleyLeft { get; private set; }
        public Vector3 SpeedPulleyRight { get; private set; }
        public Vector3 EyeLocal { get; private set; }
        /// <summary>Orientation de la vue sans le regard libre (repère du pilote) : le recul de la caméra 1re personne s'y applique,
        /// si bien que tourner la tête fait pivoter la vue sur place.</summary>
        public Quaternion ViewBaseLocal { get; private set; } = Quaternion.identity;
        /// <summary>Hauteur du sol (x, z du monde) : les pieds du pilote debout se posent sur la pente. Null : sol plat à la racine.</summary>
        public System.Func<float, float, float> GroundAt;
        readonly float[] _footDy = new float[2], _footTilt = new float[2];

        /// <summary>Sol sous une semelle : hauteur à laquelle elle se pose sans s'enfoncer (dévers sur la largeur du pied, semelle inclinée autour de la cheville) et pente (°) vers l'avant.</summary>
        internal static float SoleHeight(System.Func<float, float, float> ground, Vector3 p, Vector3 fwd, out float tiltDeg)
        {
            float toe = ground(p.x + fwd.x * 0.17f, p.z + fwd.z * 0.17f), heel = ground(p.x - fwd.x * 0.08f, p.z - fwd.z * 0.08f), mid = ground(p.x, p.z);
            float side = Mathf.Abs(ground(p.x + fwd.z * 0.05f, p.z - fwd.x * 0.05f) - ground(p.x - fwd.z * 0.05f, p.z + fwd.x * 0.05f)) * 0.5f;
            float slope = Mathf.Clamp((toe - heel) / 0.25f, -0.7f, 0.7f);
            tiltDeg = Mathf.Atan(slope) * Mathf.Rad2Deg;
            float bump = Mathf.Max(0f, mid - Mathf.Lerp(heel, toe, 0.08f / 0.25f));   // bosse sous le milieu du pied
            return Mathf.Lerp(heel, toe, 0.08f / 0.25f) + bump + Mathf.Min(side, 0.04f) + 0.09f * (Mathf.Sqrt(1f + slope * slope) - 1f);
        }

        /// <summary>Écart de hauteur (m) et pente (°) du sol sous chaque pied, par rapport au point d'appui du pilote. Nuls en l'air (redressé avant le posé) et loin du sol.</summary>
        void ReadFeet(bool grounded, float strideL, float strideR)
        {
            for (int i = 0; i < 2; i++)
            {
                _footDy[i] = _footTilt[i] = 0f;
                if (!grounded || GroundAt == null) continue;
                var root = transform.TransformPoint(new Vector3(0f, FeetLocalY, 0f));
                float g0 = GroundAt(root.x, root.z), lift = root.y - g0;
                float near = 1f - Mathf.Clamp01((Mathf.Abs(lift) - 0.12f) / 0.18f);   // le pied quitte le sol en douceur quand le pilote s'envole
                if (near <= 0f) continue;
                var p = transform.TransformPoint(new Vector3(i == 0 ? -0.11f : 0.11f, FeetLocalY, 0.02f + (i == 0 ? strideL : strideR)));
                var f = transform.forward; f.y = 0f; f.Normalize();
                _footDy[i] = near * Mathf.Clamp(SoleHeight(GroundAt, p, f, out float tilt) - root.y, -0.32f, 0.32f);
                _footTilt[i] = near * tilt;
            }
        }

        /// <summary>Vue 1re personne active sur ce pilote : les mains se tiennent un peu plus devant (FpHandOffset), dans le champ des yeux.
        /// En vue extérieure, la pose est inchangée.</summary>
        public bool FirstPersonBody;
        /// <summary>Buste plus allongé en vue 1re personne (°, en plus de ReclineDeg).</summary>
        public static float FpReclineDeg = 40f;
        /// <summary>Vue 1re personne, en vol : épaules reculées derrière les yeux (repère du pilote, m) : on ne voit jamais les siennes en regardant devant soi.</summary>
        public static Vector3 FpShoulderBack = new Vector3(0f, -0.03f, -0.13f);
        /// <summary>Décalage des mains en vue 1re personne (repère sellette, m : x = extérieur, y = haut, z = avant).</summary>
        public static Vector3 FpHandOffset = new Vector3(0.165f, -0.045f, -0.13f);
        public Vector3 CockpitLeft { get; private set; }
        public Vector3 CockpitRight { get; private set; }
        public Quaternion HeadLocalRotation { get; private set; } = Quaternion.identity;
        public IReadOnlyList<Renderer> HeadRenderers => _headRenderers;

        Vector3 _carabL0, _carabR0;
        Transform _backrest, _collar, _torso, _back, _backSides, _harness, _head, _cockpit, _bar, _legs;
        /// <summary>v33 (V33-SELLETTE-SOL) : dos de la sellette (petit sac de la légère, dôme de l'airbag), queue de la sellette de
        /// course, fesses (pantalon) et sac de portage posé au sol pendant l'étalage et le pliage (sellettes classiques).</summary>
        Transform _backDos, _tail, _bassin, _groundBag, _seatAcc;
        readonly Transform[] _upper = new Transform[2], _fore = new Transform[2], _hand = new Transform[2];
        readonly Transform[] _handle = new Transform[2];
        /// <summary>Poignées de frein dans les mains. Faux à pied, voile rangée (randonneur) : aucune poignée en main.</summary>
        public bool ShowBrakeHandles = true;
        /// <summary>Randonneur à pied (voile rangée) : pas de sellette, de cockpit, de radio ni de casque, mais une casquette.
        /// À fixer AVANT Build.</summary>
        public bool Hiker;
        /// <summary>v25 : randonneur qui porte sa sellette : la coque et le dossier se voient à pied (sous le sac). Sans effet
        /// hors randonneur. Lu à chaque ApplyPose.</summary>
        public bool ShowHarnessOnFoot;
        readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _foot = new Transform[2];
        readonly List<Renderer> _headRenderers = new List<Renderer>();
        Material _pantsPatch, _harnSmooth, _rubber, _jacket, _pants, _skin, _hair, _lips, _glasses, _glove, _boot, _sole, _harn, _harnAcc, _web, _metal, _plastic, _screen, _toggle;
        Material _helmetFull, _helmetDark, _helmetLiner;   // v33 : casque intégral (coque mate, aérations, garnissage)
        Material _helmet, _helmetLogo, _cap, _stickRed, _stickYellow, _stickBlue, _sunLens;
        Material _eyeWhite, _iris, _pupil, _gadget;     // v32 : yeux, émetteur de la ceinture de Jimena
        Material _belt;                                  // v32, passe 2 : ceinture brune de Jimena (la sellette garde sa couleur)
        Transform _eyes, _strands;                       // v32 : yeux et mèches en rubans (pièces fines de la tête, LOD)
        Transform _hairVol;                              // v32, passe 2 : coque de la longue chevelure (pliée au vent)
        HeadModel _hm;                                   // v32, passe 2 : forme de la tête (visage par déformation)
        // Chevelure pliée au vent (v32, passe 2) : maillages, sommets et normales au repos, tampons, angle appliqué (°).
        Mesh _volMesh, _strMesh;
        Vector3[] _volRest, _volRestN, _strRest, _strRestN, _bufV, _bufN;
        float _flowT = float.NaN;
        bool _raceShell;                                 // v32 : sellette de course (cockpit enfoncé dans la coque)

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        public void Build(WingShape shape)
        {
            _carabL0 = shape.CarabinerLeft;
            _carabR0 = shape.CarabinerRight;
            if (!Live.Contains(this)) Live.Add(this);
            BuildParts();
        }

        // --- Formes portées (vêtements), partagées par tous les pilotes et randonneurs de la scène, comme les couleurs ---

        /// <summary>Formes portées : le pilote en vol et le randonneur les prennent à leur construction, et y restent
        /// alignés (SetGearStyles). Par défaut : le matériel de départ.</summary>
        public static OutfitStyles Styles = OutfitStyles.Starter;
        /// <summary>Accessoires visibles sur tous les pilotes (boutique, menu, vol, randonneur) : mêmes règles que Styles.</summary>
        public static PilotAccessories Accessories;
        static readonly List<PilotRig> Live = new List<PilotRig>();
        OutfitStyles _built;
        PilotAccessories _builtAcc;
        PilotSex _builtSex;
        Color _builtHair;
        PilotHair _builtHairStyle;
        PilotMorphology _builtMorph;
        bool _builtChar;
        /// <summary>v30 : silhouette du personnage spécial (haut court avec ventre en peau, ceinture modelée). Partagée par
        /// tous les pilotes et randonneurs de la scène, comme la couleur des cheveux.</summary>
        public static bool CharacterLook;

        /// <summary>v30 : change la silhouette du personnage spécial de tous les pilotes construits (un pilote refait sur place).</summary>
        public static void SetCharacterLook(bool on)
        {
            if (CharacterLook == on) return;
            CharacterLook = on;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }

        /// <summary>v30 : tranche d'un profil de buste entre deux hauteurs : bornes interpolées, sections intermédiaires gardées.</summary>
        static float[,] SliceSec(float[,] sec, float y0, float y1)
        {
            var rows = new List<float[]> { Interp(sec, y0) };
            for (int i = 0; i < sec.GetLength(0); i++)
                if (sec[i, 0] > y0 && sec[i, 0] < y1)
                    rows.Add(new[] { sec[i, 0], sec[i, 1], sec[i, 2], sec[i, 3] });
            rows.Add(Interp(sec, y1));
            var o = new float[rows.Count, 4];
            for (int i = 0; i < rows.Count; i++)
                for (int c = 0; c < 4; c++) o[i, c] = rows[i][c];
            return o;
        }

        static float[] Interp(float[,] sec, float y)
        {
            int n = sec.GetLength(0);
            for (int i = 0; i < n - 1; i++)
            {
                float a = sec[i, 0], b = sec[i + 1, 0];
                if (y >= a && y <= b)
                {
                    float t = (y - a) / (b - a);
                    var r = new float[4];
                    for (int c = 0; c < 4; c++) r[c] = sec[i, c] + (sec[i + 1, c] - sec[i, c]) * t;
                    r[0] = y;
                    return r;
                }
            }
            int j = y < sec[0, 0] ? 0 : n - 1;
            return new[] { y, sec[j, 1], sec[j, 2], sec[j, 3] };
        }

        /// <summary>v30 : ceinture modelée (anneau à la taille, quatre petites poches : deux devant, deux sur les côtés).
        /// Repère du buste : origine aux hanches.</summary>
        static MeshKit BeltKit()
        {
            // Sous-maillages : 0 ceinture et poches (cuir brun), 1 émetteur vert (v32), 2 écran de l'émetteur.
            // v32, passe 2 : la ceinture suit la coupe du buste (bande posée sur la taille du pantalon), poches sur sa surface.
            var k = new MeshKit(3);
            TorsoBand(k, 0, BeltY - 0.012f, BeltY + 0.012f, 0.0075f);
            var br = TorsoR(BeltY, out float zo);
            float ax = br.x + 0.0075f, az = br.y + 0.0075f;
            // point de la ceinture à la demi-largeur x (super-ellipse d'exposant 2,6, comme le buste), devant
            float Front(float x) => zo + az * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x) / ax, 2.6f)), 1f / 2.6f);
            k.Sub = 0;
            foreach (float x in new[] { -0.072f, 0.072f })
            {
                float ang = Mathf.Atan2(Front(x + 0.002f) - Front(x - 0.002f), 0.004f) * Mathf.Rad2Deg;
                k.RoundBox(new Vector3(x, BeltY - 0.004f, Front(x) + 0.006f), new Vector3(0.019f, 0.022f, 0.007f), Quaternion.Euler(0f, -ang, 0f), 4f, 10, 6);
            }
            foreach (int side in new[] { -1, 1 })
                k.RoundBox(new Vector3(side * (ax + 0.006f), BeltY - 0.004f, zo - 0.01f), new Vector3(0.007f, 0.022f, 0.020f), Quaternion.identity, 4f, 10, 6);
            // Émetteur de Jimena (v32, original) : petit boîtier vert au centre de la ceinture, antenne et écran.
            float fz = Front(0f);
            k.Sub = 1;
            k.RoundBox(new Vector3(0f, BeltY + 0.004f, fz + 0.010f), new Vector3(0.016f, 0.022f, 0.010f), Quaternion.identity, 4f, 12, 8);
            k.Cylinder(new Vector3(0f, BeltY + 0.028f, fz + 0.008f), new Vector3(0f, BeltY + 0.050f, fz + 0.006f), 0.0021f, 0.0021f, 6);
            k.Sub = 2;
            k.RoundBox(new Vector3(0f, BeltY + 0.008f, fz + 0.0205f), new Vector3(0.011f, 0.0125f, 0.0012f), Quaternion.identity, 3f, 10, 6);
            return k;
        }

        /// <summary>Couvre-chef (casquette, bonnet) : vrai = il REMPLACE le casque du pilote (aperçu de la boutique, qui essaie un couvre-chef) ; faux = règle de jeu :
        /// le casque en sellette (vol, décollage), le couvre-chef pour le randonneur à pied. Partagé par tous les pilotes, comme CharacterLook.</summary>
        public static bool HeadwearInstead;
        bool _builtInstead;

        public static void SetHeadwearInstead(bool on)
        {
            if (HeadwearInstead == on) return;
            HeadwearInstead = on;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }

        /// <summary>Couleurs du couvre-chef et du tour de cou (matériaux partagés « Headwear » et « Neckwear » : valent pour toute la scène).</summary>
        static Color _headwearCol = new Color(0.08f, 0.08f, 0.09f), _neckwearCol = new Color(0.08f, 0.08f, 0.09f);
        public static void SetHeadwearColors(Color headwear, Color neckwear)
        {
            _headwearCol = headwear; _neckwearCol = neckwear;
            GliderMaterials.Lit("Headwear", headwear, 0.12f, 0f, 1, 16f, 0.6f).SetColor("_BaseColor", headwear);
            GliderMaterials.Lit("Neckwear", neckwear, 0.14f, 0f, 1, 14f, 0.6f).SetColor("_BaseColor", neckwear);
        }
        Material _headwear, _neckwear;

        /// <summary>v30 : couleur des cheveux du personnage spécial (Jimena Julez : roux). Alpha 0 = couleur de départ (le champ
        /// Hair). Partagée par tous les pilotes et randonneurs de la scène, comme le sexe.</summary>
        public static Color HairOverride = new Color(0f, 0f, 0f, 0f);

        /// <summary>v30 : change la couleur des cheveux de tous les pilotes construits (alpha 0 : couleur de départ).</summary>
        public static void SetHairOverride(Color hair)
        {
            if (HairOverride == hair) return;
            HairOverride = hair;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }

        /// <summary>Apparence du pilote (v22) : Homme (apparence de départ) ou Femme. Partagée par tous les pilotes et
        /// randonneurs de la scène. Femme : torse plus fin, poitrine, mâchoire plus fine, lèvres un peu plus marquées, cheveux
        /// plus longs (jusqu'au milieu du dos). Un changement refait les pilotes construits.</summary>
        public static PilotSex Sex = PilotSex.Man;
        static bool Woman => Sex == PilotSex.Woman;

        /// <summary>Coiffure (proposition v27, SetHairStyle) : FromSex = comportement d'origine ; sinon la longueur choisie, quel que
        /// soit le sexe (courte : calotte ; mi-longue : épaules ; longue : milieu du dos). Partagée par tous les pilotes.</summary>
        public static PilotHair HairStyle = PilotHair.FromSex;
        static PilotHair HairNow => PilotHairPlan.Resolve(HairStyle, Woman);
        /// <summary>Morphologie courante (carrure, longueur des bras), partagée par toute la scène comme les couleurs.</summary>
        public static PilotMorphology Morph = PilotMorphology.Default;

        /// <summary>Change la morphologie de tous les pilotes construits (valeurs bornées) ; un pilote qui change est refait.</summary>
        public static void SetMorphology(PilotMorphology m)
        {
            m = m.Clamped();
            if (Morph.Same(m)) return;
            Morph = m;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }

        /// <summary>Change la coiffure de tous les pilotes construits ; un pilote qui change est refait sur place.</summary>
        public static void SetHairStyle(PilotHair hair)
        {
            if (HairStyle == hair) return;
            HairStyle = hair;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }

        /// <summary>Teintes de peau et de cheveux (proposition v27) : couleur de départ des pilotes construits ensuite, et matériaux
        /// partagés recolorés sur place (aucune reconstruction) ; les lèvres suivent la peau. Les cheveux passent par
        /// <see cref="HairOverride"/> (personnage spécial : sa couleur reste prioritaire si elle est posée).</summary>
        public static void SetAppearance(Color skin, Color hair)
        {
            var lips = Color.Lerp(skin, new Color(0.62f, 0.22f, 0.22f), 0.5f);
            GliderMaterials.Lit("Skin", skin, 0.38f, 0f, 0).SetColor("_BaseColor", skin);
            GliderMaterials.Lit("Lips", lips, 0.5f, 0f, 0, 1f, 1f).SetColor("_BaseColor", lips);
            GliderMaterials.Lit("HairStreak", hair, 0.48f, 0f, 0).SetColor("_BaseColor", hair);
            AppearanceHair = hair; AppearanceSet = true;
            RefreshFbxLooks();
        }
        static Color AppearanceHair;
        static bool AppearanceSet;

        /// <summary>Change l'apparence de tous les pilotes construits ; un pilote qui change est refait sur place.</summary>
        public static void SetSex(PilotSex sex)
        {
            if (Sex == sex) return;
            Sex = sex;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }
        bool _isBuilt, _backrestOn = true, _sidesOn = true;
        /// <summary>Corps FBX du pilote (décision client du 2026-12-14) ; nul = corps procédural de repli (assets absents ou désactivé).</summary>
        PilotBodyFbx _fbx;
        bool _builtFbx;
        /// <summary>Hauteur de l'os de cheville au-dessus de la semelle : 9 cm pour la botte procédurale, celle du modèle sinon.</summary>
        float AnkleH => _fbx != null ? _fbx.AnkleHeight : 0.09f;
        /// <summary>Cheville au-dessus de la semelle (m) : celle du corps FBX, sinon 9 cm (botte procédurale).</summary>
        public float FbxAnkleHeight => AnkleH;
        /// <summary>Vrai si le pilote porte le corps FBX (sinon : corps procédural de repli).</summary>
        public bool HasFbxBody => _fbx != null;

        /// <summary>Active ou coupe le corps FBX de tous les pilotes (repli procédural : captures « avant », banc). Les pilotes construits sont refaits.</summary>
        public static void SetFbxBody(bool on)
        {
            if (PilotBodyFbx.Enabled == on) return;
            PilotBodyFbx.Enabled = on;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }
        readonly List<GameObject> _owned = new List<GameObject>();
        // Proposition v27 : les maillages de pièces sont PARTAGÉS entre tous les pilotes de même configuration (cache statique) ;
        // seuls ceux qui se déforment par instance (chevelure pliée au vent) restent propres au pilote (v20) et sont détruits avec lui.
        readonly List<Mesh> _meshes = new List<Mesh>();
        static readonly KeyedCache<Mesh> MeshCache = new KeyedCache<Mesh>();
        /// <summary>Statistiques du cache de maillages (mesures, tests) : maillages partagés, accès réussis, constructions.</summary>
        public static int SharedMeshCount => MeshCache.Count;
        public static int SharedMeshHits => MeshCache.Hits;
        public static int SharedMeshMisses => MeshCache.Misses;
        /// <summary>Vide le cache (la scène qui a des pilotes vivants les reconstruira à la demande) et détruit les maillages.</summary>
        public static void ClearMeshCache() => MeshCache.Clear(m => { if (m == null) return; if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); });
        string _meshKey = "";
        readonly Dictionary<string, int> _partSeq = new Dictionary<string, int>();

        /// <summary>Maillage partagé d'une pièce : clé = configuration de BuildParts + nom + rang d'apparition du nom dans ce build.</summary>
        Mesh SharedMesh(string name, MeshKit kit, bool smooth)
        {
            _partSeq.TryGetValue(name, out int n);
            _partSeq[name] = n + 1;
            return MeshCache.Get(_meshKey + "/" + name + "#" + n, () =>
            {
                var m = kit.ToMesh();
                if (smooth) SmoothSeams(m);
                m.name = name;
                return m;
            }, m => m != null);
        }
        Transform _softshell;
        Material _softMat;

        /// <summary>Change les formes portées de tous les pilotes construits (boutique, équipement, randonneur) : un pilote
        /// dont la forme change est refait sur place ; les autres ne bougent pas.</summary>
        public static void SetGearStyles(OutfitStyles styles)
        {
            Styles = styles;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }

        /// <summary>Change les accessoires visibles de tous les pilotes construits ; un pilote qui les voit changer est refait.</summary>
        public static void SetAccessories(PilotAccessories acc)
        {
            if (Accessories.Same(acc)) return;
            Accessories = acc;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }


        /// <summary>Tenue du corps FBX d'après les matériaux partagés (couleurs de la boutique : veste, pantalon ; teintes de peau et de cheveux) :
        /// l'atlas du modèle est repeint par zone (PilotAtlas), une texture par combinaison (cache de PilotBodyFbx).</summary>
        PilotAtlasLook FbxLook()
        {
            var top = _jacket.GetColor("_BaseColor");
            var bottom = _pants.GetColor("_BaseColor");
            var skin = _skin.GetColor("_BaseColor");
            var def = Skin;
            var hair = HairOverride.a > 0f ? HairOverride : AppearanceSet ? AppearanceHair : Hair;
            bool hairOn = HairOverride.a > 0f || (AppearanceSet && !SameColor(AppearanceHair, Hair));
            return new PilotAtlasLook
            {
                TopR = top.r, TopG = top.g, TopB = top.b,
                BottomR = bottom.r, BottomG = bottom.g, BottomB = bottom.b,
                SkinGainR = Gain(skin.r, def.r), SkinGainG = Gain(skin.g, def.g), SkinGainB = Gain(skin.b, def.b),
                HairOn = hairOn, HairR = hair.r, HairG = hair.g, HairB = hair.b,
                SkinR = skin.r, SkinG = skin.g, SkinB = skin.b, Bare = BareOf(Styles),
                VestOn = Styles.Softshell != ClothingStyle.SoftNone && _softMat != null,
                VestR = _softMat != null ? _softMat.GetColor("_BaseColor").r : 0f, VestG = _softMat != null ? _softMat.GetColor("_BaseColor").g : 0f, VestB = _softMat != null ? _softMat.GetColor("_BaseColor").b : 0f,
            };
        }

        /// <summary>Parties nues selon la tenue : tee-shirt (avant-bras), pantacourt (bas des tibias), short (cuisses basses et tibias).</summary>
        static int BareOf(OutfitStyles st)
        {
            int m = st.Jacket == ClothingStyle.JacketTee ? PilotBare.Forearms : 0;
            if (st.Pants == ClothingStyle.PantsShort) m |= PilotBare.Short;
            else if (st.Pants == ClothingStyle.PantsCapri) m |= PilotBare.Capri;
            return m;
        }

        static float Gain(float v, float d) => Mathf.Clamp(v / Mathf.Max(0.05f, d), 0.3f, 1.6f);
        static bool SameColor(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.01f;

        static int _looksStamp;
        int _looksSeen = -1;

        /// <summary>Les couleurs ont changé (boutique, apparence) : chaque pilote au corps FBX reprend la texture cuite de sa nouvelle tenue à sa prochaine pose
        /// (une seule cuisson par combinaison finale, pas une par réglage : veste, pantalon et peau arrivent par trois appels).</summary>
        static void RefreshFbxLooks() => _looksStamp++;

        void Refit()
        {
            if (!_isBuilt || (_built == Styles && _builtAcc.Same(Accessories) && _builtSex == Sex && _builtHair == HairOverride && _builtChar == CharacterLook
                           && _builtHairStyle == HairNow && _builtMorph.Same(Morph) && _builtFbx == PilotBodyFbx.Enabled && _builtInstead == HeadwearInstead)) return;
            foreach (var g in _owned) Discard(g);
            _owned.Clear();
            KillMeshes();
            _headRenderers.Clear();
            BuildParts();
        }

        /// <summary>Libère les pièces du pilote et leurs maillages (v20 : chaque pièce a son propre Mesh, créé par MeshKit ;
        /// ces maillages sont tenus ici, car la destruction d'un GameObject ne détruit pas son Mesh).</summary>
        void OnDestroy()
        {
            Live.Remove(this);
            ReleaseMeshes();
        }

        /// <summary>Détruit les pièces et leurs maillages (v20). Appelé à la destruction et par le banc éditeur.</summary>
        public void ReleaseMeshes()
        {
            foreach (var g in _owned) Discard(g);
            _owned.Clear();
            KillMeshes();
        }

        static void Discard(GameObject g)
        {
            if (g == null) return;
            g.SetActive(false);   // hors du rendu et du cadrage tout de suite : Destroy n'agit qu'en fin d'image
            if (Application.isPlaying) Destroy(g);
            else DestroyImmediate(g);
        }

        /// <summary>Maillage d'une pièce, tenu pour être détruit avec le pilote (v20).</summary>
        Mesh Own(Mesh m)
        {
            _meshes.Add(m);
            return m;
        }

        void KillMeshes()
        {
            foreach (var m in _meshes)
            {
                if (m == null) continue;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            _meshes.Clear();
        }

        void BuildParts()
        {
            _built = Styles;
            _builtInstead = HeadwearInstead;
            _builtAcc = Accessories;
            _builtSex = Sex;
            _builtHair = HairOverride;
            _builtHairStyle = HairNow;
            _builtMorph = Morph;
            // Proposition v27 : dimensions des bras et clé du cache de maillages (tout ce qui change la géométrie des pièces).
            BodyW = Morph.Clamped().Build;
            UpperArm = 0.30f * Morph.Clamped().Limbs;
            Forearm = 0.27f * Morph.Clamped().Limbs;
            _partSeq.Clear();
            // Corps FBX : créé d'abord (les longueurs de segments de l'IK en dépendent) ; nul si absent → procédural.
            _fbx = PilotBodyFbx.Create(transform, Sex, Morph.Clamped().Limbs, gameObject.layer, _owned);
            _builtFbx = PilotBodyFbx.Enabled;
            Thigh = _fbx != null ? _fbx.Thigh : 0.44f;
            Shin = _fbx != null ? _fbx.Shin : 0.44f;
            UpperArmR = _fbx != null ? 0.080f : 0.052f;
            ForearmR = _fbx != null ? 0.064f : 0.038f;
            if (_fbx != null) { UpperArm = _fbx.UpperArm; Forearm = _fbx.Forearm; _headRenderers.Add(_fbx.HeadRenderer); }
            var a0 = Accessories;
            _meshKey = (_fbx != null ? "F" : "") + (Hiker ? "H" : "P") + (ShowHarnessOnFoot ? "f" : "-") + "|" + Styles.Harness + "," + Styles.Jacket + "," + Styles.Helmet + ","
                       + Styles.Gloves + "," + Styles.Pants + "," + Styles.Shoes + "," + Styles.Softshell + "," + Styles.Headwear + "," + Styles.Neck + (HeadwearInstead ? "i" : "") + "|"
                       + (a0.Glasses ? 'g' : '-') + (a0.WristVario ? 'w' : '-') + (a0.Gps ? 'p' : '-') + (a0.Radio ? 'r' : '-') + (a0.Rescue ? 'R' : '-')
                       + (a0.Anemometer ? 'a' : '-') + (a0.Flask ? 'f' : '-') + "|" + Sex + (CharacterLook ? "+N" : "") + "|" + (_fbx != null ? "-" : HairNow.ToString()) + "|" + (_fbx != null ? "-" : Morph.Clamped().Key)
                       + "|" + _carabL0.x.ToString("F3") + "," + _carabL0.y.ToString("F3") + "," + _carabL0.z.ToString("F3")
                       + "," + _carabR0.x.ToString("F3") + "," + _carabR0.y.ToString("F3") + "," + _carabR0.z.ToString("F3");
            _isBuilt = true;
            var st = Styles;
            _jacket = GliderMaterials.Lit("Jacket", Jacket, 0.2f, 0f, 1, 12f, 0.7f);     // veste : tissage toile, coutures
            _pants = GliderMaterials.Lit("Pants", Pants, 0.14f, 0f, 1, 12f, 0.7f);
            _pantsPatch = GliderMaterials.Lit("PantsPatch", Pants * 0.7f, 0.2f, 0f, 1, 30f, 0.6f);
            // v32 : peau sans grain (pas de craquelure), avec un léger dégradé (texture de base, multipliée par la couleur).
            _skin = GliderMaterials.Lit("Skin", Skin, 0.38f, 0f, 0);
            _skin.SetTexture("_BaseMap", SkinGradient());
            _skin.SetTextureScale("_BaseMap", Vector2.one);
            // La couleur des cheveux est fixée à chaque construction : le matériau est partagé et gardé en cache.
            // v32, passe 2 : cheveux striés le long des mèches (texture de base), un peu brillants.
            var hairCol = HairOverride.a > 0f ? HairOverride : AppearanceSet ? AppearanceHair : Hair;
            _hair = GliderMaterials.Lit("HairStreak", hairCol, 0.48f, 0f, 0);
            _hair.SetTexture("_BaseMap", HairStreaks());
            _hair.SetColor("_BaseColor", hairCol);
            _belt = GliderMaterials.Lit("JimenaBelt", new Color(0.42f, 0.26f, 0.13f), 0.32f, 0f, 3, 10f, 0.8f);
            _hm = new HeadModel(Woman);
            _eyeWhite = GliderMaterials.Lit("EyeWhite", new Color(0.92f, 0.90f, 0.87f), 0.85f);
            _iris = GliderMaterials.Lit("Iris", EyeColour, 0.75f);
            _iris.SetColor("_BaseColor", EyeColour);
            _pupil = GliderMaterials.Lit("Pupil", new Color(0.02f, 0.02f, 0.025f), 0.9f);
            _gadget = GliderMaterials.Lit("Gadget", new Color(0.18f, 0.72f, 0.36f), 0.55f);   // émetteur vert de Jimena (v32)
            _lips = GliderMaterials.Lit("Lips", Lips, 0.5f, 0f, 0, 1f, 1f);
            _glasses = GliderMaterials.Lit("Glasses", new Color(0.12f, 0.30f, 0.55f), 0.95f, 0.5f, 0, 1f, 1f, true);   // v29 : visière miroir bleutée
            _helmet = GliderMaterials.Lit("Helmet", new Color(0.92f, 0.92f, 0.89f), 0.7f);
            _helmetLogo = GliderMaterials.Lit("HelmetLogo", new Color(0.95f, 0.95f, 0.93f), 0.5f);   // logo NPB (couleur d'après la coque)
            // v33 : casque intégral : coque satinée (couleur du joueur), inserts d'aération et liseré noirs, garnissage intérieur.
            _helmetFull = GliderMaterials.Lit("HelmetFull", new Color(0.92f, 0.92f, 0.89f), 0.45f);
            _helmetDark = GliderMaterials.Lit("HelmetDark", new Color(0.055f, 0.058f, 0.065f), 0.30f);
            _helmetLiner = GliderMaterials.Lit("HelmetLiner", new Color(0.10f, 0.10f, 0.11f), 0.08f, 0f, 1, 40f, 0.6f);
            _cap = GliderMaterials.Lit("Cap", new Color(0.10f, 0.20f, 0.15f), 0.3f, 0f, 3, 6f, 0.5f);
            _headwear = GliderMaterials.Lit("Headwear", _headwearCol, 0.12f, 0f, 1, 16f, 0.6f);
            _neckwear = GliderMaterials.Lit("Neckwear", _neckwearCol, 0.14f, 0f, 1, 14f, 0.6f);
            _stickRed = GliderMaterials.Lit("StickerRed", new Color(0.85f, 0.14f, 0.10f), 0.5f);
            _stickYellow = GliderMaterials.Lit("StickerYellow", new Color(0.98f, 0.80f, 0.12f), 0.5f);
            _stickBlue = GliderMaterials.Lit("StickerBlue", new Color(0.12f, 0.36f, 0.86f), 0.5f);
            _glove = GliderMaterials.Lit("Glove", Glove, 0.36f, 0f, 3, 10f, 1.4f);       // gant : cuir, relief marqué
            _boot = GliderMaterials.Lit("Boot", Boot, 0.25f, 0f, 3, 5f, 0.8f);
            _sole = GliderMaterials.Lit("Sole", new Color(0.09f, 0.075f, 0.06f), 0.2f);
            _harn = GliderMaterials.Lit("Harness", HarnessColor, 0.22f, 0f, 4, 5f, 0.9f);
            _harnSmooth = GliderMaterials.Lit("HarnessSmooth", HarnessColor * 0.85f, 0.3f, 0f, 1, 30f, 0.5f);
            _harnAcc = GliderMaterials.Lit("HarnessAcc", HarnessAccent, 0.35f);
            _web = GliderMaterials.WebbingMaterial();
            _metal = GliderMaterials.Lit("Metal", new Color(0.78f, 0.79f, 0.81f), 0.82f, 1f);
            _plastic = GliderMaterials.Lit("Plastic", new Color(0.06f, 0.06f, 0.07f), 0.45f);
            _rubber = GliderMaterials.Lit("Rubber", new Color(0.05f, 0.045f, 0.04f), 0.15f, 0f, 3, 4f, 0.6f);
            _toggle = GliderMaterials.Lit("Toggle", new Color(0.12f, 0.12f, 0.13f), 0.4f);
            _screen = GliderMaterials.VarioScreenMaterial(1.2f, 1534, 36, 1.1f);   // v20 : texture créée une seule fois
            _softMat = GliderMaterials.Lit("Softshell", new Color(0.50f, 0.52f, 0.55f), 0.3f, 0f, 1, 12f, 0.6f);
            _sunLens = GliderMaterials.Lit("SunLens", new Color(0.95f, 0.45f, 0.10f), 0.25f);
            if (_fbx != null) { _fbx.SetLook(FbxLook()); _looksSeen = _looksStamp; }

            _harness = BuildHarness(st.Harness);
            // v33 : repère des accessoires fixés à l'assise (GPS, secours, gourde) : celui de la sellette en vol ; debout, il suit
            // l'assise qui pend derrière les fesses (ApplyPose), pour que rien ne flotte devant le ventre.
            var accGo = new GameObject("AccessoiresAssise");
            accGo.transform.SetParent(transform, false);
            accGo.layer = gameObject.layer;
            _owned.Add(accGo);
            _seatAcc = accGo.transform;
            // Accessoires sur la sellette (GPS) et sur la bretelle gauche (radio) : enfants du maillon, donc suivis par la pose.
            if (Accessories.Gps) AddAccessory(_seatAcc, "GPS", GpsKit(), _plastic, _screen);
            // Secours équipé (v20) : le sac se porte sous la sellette, entre les jambes (repère sellette).
            if (Accessories.Rescue) AddAccessory(_seatAcc, "Secours", RescueBagKit(), GliderMaterials.Lit("ReserveBag", new Color(0.82f, 0.22f, 0.16f), 0.4f), _web);
            // v21 : la poignée rouge du secours et sa sangle, sur la sellette devant (visibles de face, dans l'aperçu « Pilote entier »).
            if (Accessories.Rescue) AddAccessory(_harness, "PoigneeSecours", RescueHandleKit(), GliderMaterials.Lit("ReserveHandle", new Color(0.90f, 0.14f, 0.10f), 0.35f), _web);
            _back = BuildBack(st.Harness);
            _backrest = BuildBackrest(st.Harness);
            // v33 : sac de portage vidé, posé au sol pendant l'étalage et le pliage (sellettes classiques ; la légère réversible
            // est elle-même le sac). Pilote de la voile seulement (pas le randonneur, qui le porte : HikerView).
            _groundBag = !Hiker && st.Harness != ClothingStyle.HarnessLight
                ? Part("SacAuSol", CarryBagKit(st.Harness, false), CarryBagMaterials()) : null;
            if (_groundBag != null) _groundBag.gameObject.SetActive(false);
            _backrestOn = st.Harness != ClothingStyle.HarnessLight && st.Harness != ClothingStyle.HarnessRace;   // la queue de course tient lieu de dossier
            // Carénage des jambes : cocon, et course (v32 : carénage prolongé vers l'avant, cockpit intégré).
            _raceShell = st.Harness == ClothingStyle.HarnessRace;
            _legs = st.Harness == ClothingStyle.HarnessCocoon || _raceShell ? BuildLegFairing(_raceShell) : null;
            _collar = _fbx != null ? Proxy("Collar") : BuildCollar();   // corps FBX : le cou et le col sont ceux du modèle
            _torso = BuildTorso(!Hiker, st.Jacket);
            _torsoFp = null;   // reconstruit à la demande (vue 1re personne)
            if (_fbx != null && !Hiker) GliderMaterials.PrewarmFirstPerson();
            _builtChar = CharacterLook;
            if (CharacterLook) AddAccessory(_torso, "CeintureModelee", _fbx != null && _fbx.HasTorso ? FbxBeltKit() : BeltKit(), _belt, _gadget, _screen);   // v30 : ceinture marron à poches ; v32 : émetteur vert
            if (Accessories.Radio) AddAccessory(_torso, "Radio", RadioKit(), _plastic, _toggle);
            // v25 : anémomètre sur la bretelle droite (mât et coupelles) et gourde sur la sellette, côté droit : visibles en vol et dans l'aperçu.
            if (Accessories.Anemometer) AddAccessory(_torso, "Anemometre", AnemometerKit(), _plastic, _screen);
            if (Accessories.Flask) AddAccessory(_seatAcc, "Gourde", FlaskKit(), _plastic, _toggle);
            _softshell = st.Softshell == ClothingStyle.SoftNone || _fbx != null ? null : BuildSoftshell(st.Softshell);   // corps FBX : sur-vêtement repeint sur le buste (atlas), sans coque   // corps FBX : coupe calée sur la surface mesurée du buste
            // Couvre-chef : le randonneur à pied porte sa casquette (celle qu'il a achetée, sinon la casquette de départ) ; le pilote en sellette porte le casque ;
            // l'aperçu de la boutique montre le couvre-chef À LA PLACE du casque quand on l'essaie (HeadwearInstead).
            var headStyle = st.Headwear != ClothingStyle.HeadNone ? st.Headwear : Hiker ? ClothingStyle.HeadCap : ClothingStyle.HeadNone;
            bool helmetOn = !Hiker && !HeadwearInstead;
            _head = BuildHead(helmetOn, st.Helmet == ClothingStyle.HelmetFull, headStyle);
            _fbx?.SetHeadCover(PilotHeadCover.Of(helmetOn, st.Helmet == ClothingStyle.HelmetFull, CharacterLook, headStyle));
            if (_fbx != null && _fbx.HasTorso)
            {
                // Tour de cou porté avec un pull : il prend la place du col roulé, plus épais et plus haut, qui le cachait entièrement.
                bool neckOverRoll = st.Neck != ClothingStyle.NeckNone && !CharacterLook && st.Jacket == ClothingStyle.JacketPull;
                var colKit = neckOverRoll ? null : FbxCollarKit(st.Jacket);
                if (colKit != null) _headRenderers.Add(AddAccessory(_torso, "Col", colKit, _jacket).GetComponent<Renderer>());   // masqué en 1re personne
            }
            if (st.Neck != ClothingStyle.NeckNone && _fbx != null && _fbx.HasTorso && !CharacterLook)
                _headRenderers.Add(AddAccessory(_torso, "TourDeCou", NeckKit(st.Neck), _neckwear).GetComponent<Renderer>());   // sous le casque : toujours visible (le col roulé de Jimena le remplace)
            // v32 : yeux (pièce à part, enfant de la tête). Passe 2 : longue chevelure (femme, Jimena) = coque + mèches en
            // rubans, enfants de la tête, pliées au vent par déformation (BendHair) ; les rubans disparaissent au loin (LOD).
            _eyes = null;
            if (_fbx == null)
            {
                _eyes = PartOn(_head, "Eyes", EyesKit(_hm), _eyeWhite, _iris, _pupil);
                _eyes.gameObject.SetActive(_fineOn);
                _headRenderers.Add(_eyes.GetComponent<Renderer>());
            }
            _strands = null;
            _hairVol = null;
            _volMesh = _strMesh = null;
            _flowT = float.NaN;
            if (_fbx == null && PilotHairPlan.HasDrape(HairStyle, Woman))   // corps FBX : visage et coiffure du modèle   // proposition v27 : la longueur est un réglage indépendant du sexe
            {
                var drape = new HairDrape(_backrestOn && !Hiker, PilotHairPlan.DrapeBottomY(HairStyle, Woman));
                _hairVol = PartOn(_head, "HairVolume", HairVolumeKit(drape, CharacterLook ? 23 : 19, CharacterLook ? 21 : 17), false, _hair);
                _headRenderers.Add(_hairVol.GetComponent<Renderer>());
                _strands = PartOn(_head, "Strands", HairStrandsKit(drape, CharacterLook ? 13 : 5), false, _hair);
                _strands.gameObject.SetActive(_fineOn);
                _headRenderers.Add(_strands.GetComponent<Renderer>());
                _volMesh = _hairVol.GetComponent<MeshFilter>().sharedMesh;
                _strMesh = _strands.GetComponent<MeshFilter>().sharedMesh;
                _volMesh.MarkDynamic();
                _strMesh.MarkDynamic();
                _volRest = _volMesh.vertices; _volRestN = _volMesh.normals;
                _strRest = _strMesh.vertices; _strRestN = _strMesh.normals;
                // bornes larges : la chevelure pliée reste dedans
                var bb = new Bounds(new Vector3(0f, -0.13f, -0.15f), new Vector3(0.36f, 0.56f, 0.50f));
                _volMesh.bounds = bb;
                _strMesh.bounds = bb;
            }
            _cockpit = BuildCockpit();
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                // v32, passe 2 : bouts arrondis (épaule, coude) au lieu de boules d'articulation ; bras plus fins pour la femme.
                float ak = Woman ? 0.90f : 1f;
                // Corps FBX : bras, jambes et pieds sont ceux du modèle ; les relais (Transform vides) portent la pose des articulations.
                _upper[i] = _fbx != null ? Proxy("UpperArm" + Side(i)) : Limb("UpperArm" + Side(i), UpperArm, 0.050f * ak, 0.045f * ak, 0.040f * ak, 0.038f * ak, _jacket, true, true);
                _fore[i] = _fbx != null ? Proxy("Forearm" + Side(i)) : Limb("Forearm" + Side(i), Forearm, 0.039f * ak, 0.036f * ak, 0.030f * ak, 0.027f * ak, _jacket, true, false, true);
                _hand[i] = BuildGlove("Hand" + Side(i), side, st.Gloves, CharacterLook);   // v32 : Jimena, gants sans doigts
                if (i == 0 && Accessories.WristVario) AddAccessory(_hand[i], "VarioPoignet", WristVarioKit(), _plastic, _screen);
                _handle[i] = _hand[i].Find("Poignee");
                _thigh[i] = _fbx != null ? Proxy("Thigh" + Side(i)) : BuildThigh("Thigh" + Side(i), side, st.Pants);
                if (_fbx != null && st.Pants == ClothingStyle.PantsCargo) AddAccessory(_thigh[i], "PocheCargo", CargoPocketKit(side), _pants, _web, _pantsPatch);   // corps FBX : poche cargo sur la cuisse
                _shin[i] = _fbx != null ? Proxy("Shin" + Side(i)) : BuildShin("Shin" + Side(i), st.Pants);
                _foot[i] = BuildBoot("Foot" + Side(i), st.Shoes);   // corps FBX : les chaussures du modèle sont retirées, les bottes du jeu (couleur et forme de la boutique) les remplacent
            }
            _bar = BuildBar();
            ApplyPose(default, Vector3.up, Vector3.up);
        }


        static string Side(int i) => i == 0 ? "L" : "R";

        /// <summary>Relais sans maillage (corps FBX) : porte la position et l'orientation d'une articulation posée par ApplyPose.</summary>
        Transform Proxy(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            _owned.Add(go);
            return go.transform;
        }

        Transform Part(string name, MeshKit kit, params Material[] mats) => PartOn(transform, name, kit, mats);

        /// <summary>Pièce du pilote sous un parent donné (v32 : yeux et mèches, enfants de la tête).</summary>
        Transform PartOn(Transform parent, string name, MeshKit kit, params Material[] mats) => PartOn(parent, name, kit, true, mats);

        /// <summary><paramref name="shared"/> = faux pour un maillage déformé par instance (chevelure pliée au vent).</summary>
        Transform PartOn(Transform parent, string name, MeshKit kit, bool shared, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            // Même couche que le pilote (l'aperçu ne rend que sa couche) : une pièce refaite après coup la garde.
            go.layer = gameObject.layer;
            _owned.Add(go);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            Mesh mesh;
            if (shared) mesh = SharedMesh(name, kit, true);   // v32, passe 2 : pas de couture d'ombrage ; v27 : partagé
            else
            {
                mesh = Own(kit.ToMesh());
                SmoothSeams(mesh);
            }
            foreach (var v in kit.V)
                if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z)) { Debug.LogWarning("[Ch'Mickair] PilotRig : sommet invalide dans " + name); break; }
            if (!shared) mesh.name = name;
            mf.sharedMesh = mesh;
            mr.sharedMaterials = mats;
            return go.transform;
        }

        /// <summary>Segment de membre le long de +Z. v32, passe 2 : bouts arrondis (demi-ellipsoïdes du même rayon que le
        /// membre) au lieu des boules d'articulation : deux segments qui se rejoignent forment une articulation continue.</summary>
        Transform Limb(string name, float len, float r0x, float r0y, float r1x, float r1y, Material mat, bool roundStart, bool roundEnd, bool cuff = false)
        {
            // Proposition v27 : la carrure épaissit les bras (70 % de l'écart), les jambes y sont moins sensibles (30 %).
            float bw = Mathf.Lerp(1f, BodyW, name.StartsWith("Thigh") || name.StartsWith("Shin") ? 0.3f : 0.7f);
            r0x *= bw; r0y *= bw; r1x *= bw; r1y *= bw;
            var k = new MeshKit();
            var zs = new List<float>();
            var rs = new List<Vector2>();
            var off = new List<Vector2>();
            RoundEnd(zs, rs, off, 0f, r0x, r0y, -1f, roundStart);
            const int n = 12;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                // galbe musculaire décalé vers le haut du segment + plis de manche (légers)
                float bulge = Mathf.Sin(Mathf.Pow(t, 0.7f) * Mathf.PI) * 0.08f * (1f - t);
                float fold = 0.010f * Mathf.Sin(t * 37f) * Mathf.Sin(t * Mathf.PI);
                zs.Add(t * len);
                rs.Add(new Vector2(Mathf.Lerp(r0x, r1x, t) * (1f + bulge + fold), Mathf.Lerp(r0y, r1y, t) * (1f + bulge * 1.2f - fold)));
                off.Add(new Vector2(0f, bulge * 0.01f));
            }
            RoundEnd(zs, rs, off, len, r1x, r1y, 1f, roundEnd);
            LoftZByLength(k, zs, rs, 16, off, len);
            if (cuff)
                k.Cylinder(new Vector3(0f, 0f, len - 0.035f), new Vector3(0f, 0f, len + 0.012f), r1x * 1.18f, r1x * 1.12f, 18);
            return Part(name, k, mat);
        }

        /// <summary>Membre le long de +Z dont la coordonnée V suit la longueur (m / span) : la trame du tissu ne s'étire pas
        /// sur les sections serrées des bouts arrondis (v32, passe 2).</summary>
        static void LoftZByLength(MeshKit k, List<float> zs, List<Vector2> rs, int seg, List<Vector2> off, float span)
        {
            int start = k.V.Count;
            k.LoftZ(zs, rs, seg, 2f, off);
            float z0 = zs[0];
            for (int i = start; i < k.V.Count; i++) k.UV[i] = new Vector2(k.UV[i].x, (k.V[i].z - z0) / span);
        }

        /// <summary>Bout arrondi d'un membre (v32, passe 2) : sections d'un demi-ellipsoïde au-delà de z0 (dir = −1 avant le
        /// départ, +1 après la fin), ajoutées dans l'ordre des z croissants.</summary>
        static void RoundEnd(List<float> zs, List<Vector2> rs, List<Vector2> off, float z0, float rx, float ry, float dir, bool on)
        {
            if (!on) return;
            float r = 0.5f * (rx + ry) * 0.92f;
            float[] betas = { 14f, 34f, 54f, 74f };
            if (dir < 0f)
                foreach (float bd in betas)
                {
                    float b = bd * Mathf.Deg2Rad;
                    zs.Add(z0 - r * Mathf.Cos(b)); rs.Add(new Vector2(rx * Mathf.Sin(b), ry * Mathf.Sin(b))); off.Add(Vector2.zero);
                }
            else
                for (int i = betas.Length - 1; i >= 0; i--)
                {
                    float b = betas[i] * Mathf.Deg2Rad;
                    zs.Add(z0 + r * Mathf.Cos(b)); rs.Add(new Vector2(rx * Mathf.Sin(b), ry * Mathf.Sin(b))); off.Add(Vector2.zero);
                }
        }

        Transform BuildHarness(ClothingStyle style)
        {
            // Repère sellette : origine au milieu des mousquetons. Légère : sangles de cuisse plus larges (visibles).
            var k = new MeshKit(3);
            var mid = (_carabL0 + _carabR0) * 0.5f;
            float sw = style == ClothingStyle.HarnessLight ? 0.046f : 0.03f;
            foreach (int side in new[] { -1, 1 })
            {
                var c = (side < 0 ? _carabL0 : _carabR0) - mid;
                // mousqueton (forme en D, plan avant/arrière)
                k.Sub = 1;
                k.Torus(c + new Vector3(0f, -0.022f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.022f, 0.0055f, 24, 8, 1.6f);
                // sangles principales : mousqueton → avant et arrière de l'assise
                k.Sub = 0;
                var top = c + new Vector3(0f, -0.05f, 0f);
                var front = new Vector3(side * 0.19f, -HipBelowCarab + 0.02f, 0.15f);
                var back = new Vector3(side * 0.20f, -HipBelowCarab + 0.08f, -0.13f);
                var n = new Vector3(side, 0f, 0f);
                k.Strap(new[] { top, Vector3.Lerp(top, front, 0.5f) + new Vector3(side * 0.01f, 0, 0), front }, new[] { n, n, n }, sw, 0.004f);
                k.Strap(new[] { top, Vector3.Lerp(top, back, 0.5f) + new Vector3(side * 0.01f, 0, 0), back }, new[] { n, n, n }, sw, 0.004f);
                // boucle de sangle au mousqueton
                k.Strap(new[] { top + new Vector3(0, 0.0f, 0.012f), c + new Vector3(0f, -0.035f, 0.0f), top + new Vector3(0, 0.0f, -0.012f) }, new[] { n, n, n }, 0.025f, 0.004f);
                // poulie d'accélérateur sur le flanc de la sellette
                k.Sub = 1;
                k.Cylinder(new Vector3(side * (SpeedPulleyX - 0.02f), -HipBelowCarab + 0.03f, SpeedPulleyZ), new Vector3(side * (SpeedPulleyX - 0.005f), -HipBelowCarab + 0.03f, SpeedPulleyZ), 0.011f, 0.011f, 12);
            }
            return Part("Harness", k, _web, _metal, _harnAcc);
        }

        Transform BuildBack(ClothingStyle style)
        {
            // Repère dossier : origine aux hanches, incliné comme le buste (sans le déport).
            // Cinq silhouettes (v23, v32), reconnaissables de loin :
            //   légère réversible : assise fine et plate, petit sac dans le dos, sangles larges (pas de dossier ni de flancs) ;
            //   standard : assise et dossier moyens, protection dorsale discrète ;
            //   airbag : assise épaisse, gros airbag d'accent dans le dos et un boudin sous l'assise ;
            //   cocon : coque large autour de l'assise et des flancs ; le carénage des jambes est une pièce à part (BuildLegFairing) ;
            //   course (v32) : coque profilée d'un seul tenant, prolongée par une queue (carénage arrière) derrière le dossier.
            bool light = style == ClothingStyle.HarnessLight, airbag = style == ClothingStyle.HarnessAirbag;
            bool cocoon = style == ClothingStyle.HarnessCocoon, race = style == ClothingStyle.HarnessRace;
            bool smooth = cocoon || race;   // coque lisse (matériau lisse), les autres sellettes sont matelassées
            // v33 (V33-SELLETTE-SOL) : la sellette est faite de quatre pièces, pour qu'elle se porte debout comme en vrai :
            //   HarnessBack : l'assise (coque, planchette, boudin d'airbag) : en vol sous les fesses ; debout, elle pend derrière
            //                 les fesses et le haut des cuisses (ApplyPose : HangDeg / HangOffset) ;
            //   HarnessTail : la queue de la sellette de course (en vol vers l'arrière ; debout, elle pend derrière les jambes) ;
            //   HarnessDos  : ce qui est fixé au dos (petit sac de la légère, dôme de l'airbag) : suit le dossier ;
            //   Bassin      : les fesses (pantalon), qui restent au bassin quelle que soit la pose.
            var k = new MeshKit(2);
            k.Sub = 0;
            var shellMat = smooth ? _harnSmooth : _harn;
            var kd = new MeshKit(3);   // dos : 0 coque, 1 accent, 2 toile
            bool dos = false;
            if (light)
            {
                k.Ellipsoid(new Vector3(0f, -0.07f, -0.10f), new Vector3(0.195f, 0.10f, 0.21f), Quaternion.Euler(-12f, 0f, 0f), 28, 18);
                k.RoundBox(new Vector3(0f, -0.07f, 0.10f), new Vector3(0.17f, 0.025f, 0.15f), Quaternion.identity, 4f);
                // Petit sac (dos, toile noire, comme les sangles) posé sur le haut du dos, avec son rabat d'accent.
                kd.Sub = 2;
                kd.RoundBox(new Vector3(0f, 0.24f, -0.205f), new Vector3(0.125f, 0.12f, 0.06f), Quaternion.Euler(-14f, 0f, 0f), 5f);
                kd.Sub = 1;
                kd.RoundBox(new Vector3(0f, 0.36f, -0.262f), new Vector3(0.112f, 0.030f, 0.010f), Quaternion.Euler(-14f, 0f, 0f), 3f);
                dos = true;
            }
            else if (race)
            {
                // Course : coque d'un seul tenant, assise et dos ; la queue (pièce à part, BuildTail) s'amincit vers l'arrière.
                k.Ellipsoid(new Vector3(0f, -0.07f, -0.11f), new Vector3(0.188f, 0.142f, 0.230f), Quaternion.Euler(-14f, 0f, 0f), 28, 18);
                k.RoundBox(new Vector3(0f, -0.075f, 0.12f), new Vector3(0.20f, 0.04f, 0.21f), Quaternion.identity, 4f);
            }
            else
            {
                var shell = cocoon ? new Vector3(0.235f, 0.20f, 0.30f) : airbag ? new Vector3(0.252f, 0.215f, 0.32f)
                    : new Vector3(0.225f, 0.18f, 0.28f);
                k.Ellipsoid(new Vector3(0f, airbag ? -0.10f : -0.08f, -0.10f), shell, Quaternion.Euler(-12f, 0f, 0f), 28, 18);
                k.RoundBox(new Vector3(0f, -0.075f, 0.12f), new Vector3(0.20f, 0.04f, 0.21f), Quaternion.identity, 4f);
            }
            if (airbag)
            {
                // Airbag : gros dôme dans le dos, qui dépasse du dossier (couleur d'accent), et un boudin sous l'assise.
                kd.Sub = 1;
                kd.Ellipsoid(new Vector3(0f, 0.16f, -0.25f), new Vector3(0.215f, 0.26f, 0.13f), Quaternion.Euler(-20f, 0f, 0f), 26, 16);
                dos = true;
                k.Sub = 1;
                k.Ellipsoid(new Vector3(0f, -0.27f, -0.12f), new Vector3(0.20f, 0.08f, 0.20f), Quaternion.identity, 22, 12);
                k.Sub = 0;
            }
            var back = Part("HarnessBack", k, shellMat, _harnAcc);
            _backDos = dos ? Part("HarnessDos", kd, shellMat, _harnAcc, _web) : null;
            _tail = race ? BuildTail() : null;
            // fesses / bassin (pantalon)
            var kb = new MeshKit(1);
            // v32, passe 2 : personnage spécial, bassin plus bas (il ne perce pas la bande de ventre au-dessus de la ceinture).
            if (CharacterLook) kb.Ellipsoid(new Vector3(0f, -0.035f, 0f), new Vector3(0.158f, 0.075f, 0.122f), Quaternion.identity, 20, 12);
            else kb.Ellipsoid(new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.165f, 0.10f, 0.13f), Quaternion.identity, 20, 12);
            _bassin = _fbx != null ? Proxy("Bassin") : Part("Bassin", kb, _pants);   // corps FBX : le bassin est celui du modèle
            // Flancs (coussins et anneaux) : une pièce à part, fixée à l'assise et cachée debout ; absente en légère. La coque
            // lisse (cocon, course) a des flancs sans anneaux (la coque enveloppe les cuisses).
            float sr = cocoon ? 1.25f : 1f;
            var sides = new MeshKit(2);
            foreach (int side in new[] { -1, 1 })
            {
                sides.Sub = 0;
                sides.Ellipsoid(new Vector3(side * 0.205f, 0.06f, -0.03f), new Vector3(0.04f * sr, 0.21f * sr, 0.23f * sr), Quaternion.identity, 16, 10);
                if (smooth) continue;
                sides.Sub = 1;
                sides.Torus(new Vector3(side * 0.232f, 0.06f, -0.03f), Quaternion.Euler(0f, 90f, 0f), 0.205f * sr, 0.007f, 32, 5, 0.93f);
            }
            _backSides = Part("HarnessSides", sides, shellMat, _harnAcc);
            _backSides.SetParent(back, false);
            _sidesOn = !light;
            _backSides.gameObject.SetActive(_sidesOn);
            return back;
        }

        /// <summary>Queue de la sellette de course (v32 ; pièce à part en v33) : carénage arrière qui s'amincit vers l'arrière
        /// (z de −0,14 à −0,60 m, repère de l'assise) et se referme en pointe.</summary>
        Transform BuildTail()
        {
            var k = new MeshKit(1);
            k.LoftZ(new[] { -0.60f, -0.46f, -0.32f, -0.14f },
                    new[] { new Vector2(0.018f, 0.030f), new Vector2(0.075f, 0.082f), new Vector2(0.135f, 0.120f), new Vector2(0.172f, 0.132f) },
                    24, 2f,
                    new[] { new Vector2(0f, -0.050f), new Vector2(0f, -0.060f), new Vector2(0f, -0.070f), new Vector2(0f, -0.085f) });
            return Part("HarnessTail", k, _harnSmooth);
        }

        /// <summary>Dossier rembourré (caché en vue 1re personne : la caméra est derrière la tête).</summary>
        Transform BuildBackrest(ClothingStyle style)
        {
            var k = new MeshKit(3);
            k.Sub = 0;
            float th = style == ClothingStyle.HarnessCocoon || style == ClothingStyle.HarnessAirbag ? 0.072f : 0.055f;
            k.RoundBox(new Vector3(0f, 0.25f, -0.165f), new Vector3(0.20f, 0.27f, th), Quaternion.identity, 3f);
            // boudins latéraux et appui-tête (protection dorsale bombée)
            foreach (int side in new[] { -1, 1 })
                k.Ellipsoid(new Vector3(side * 0.17f, 0.24f, -0.15f), new Vector3(0.05f, 0.27f, 0.07f), Quaternion.identity, 16, 12);
            k.Ellipsoid(new Vector3(0f, 0.53f, -0.16f), new Vector3(0.16f, 0.06f, 0.07f), Quaternion.identity, 20, 10);
            k.Sub = 1;
            foreach (int side in new[] { -1, 1 })
                k.Strap(new[] { new Vector3(side * 0.205f, -0.02f, -0.14f), new Vector3(side * 0.212f, 0.25f, -0.145f), new Vector3(side * 0.19f, 0.50f, -0.15f) },
                        new[] { new Vector3(side, 0, 0), new Vector3(side, 0, 0), new Vector3(side, 0.3f, 0) }, 0.012f, 0.03f);
            bool smooth = style == ClothingStyle.HarnessCocoon || style == ClothingStyle.HarnessRace;
            var t = Part("HarnessBackrest", k, smooth ? _harnSmooth : _harn, _harnAcc, _web);
            _headRenderers.Add(t.GetComponent<Renderer>());
            return t;
        }

        /// <summary>Carénage des jambes du cocon (v23) : une coque qui enveloppe les cuisses, de l'assise jusqu'aux genoux. Pièce
        /// à part, dans le repère de la sellette (ApplyPose la place au niveau des cuisses assises) ; matériau lisse de la sellette.</summary>
        Transform BuildLegFairing(bool race = false)
        {
            var k = new MeshKit(1);
            if (race)
            {
                // Course (v32) : carénage des cuisses prolongé vers l'avant ; la pointe enveloppe le cockpit, qui s'y intègre.
                k.LoftZ(new[] { -0.14f, 0.02f, 0.18f, 0.32f, 0.44f, 0.54f },
                        new[] { new Vector2(0.20f, 0.15f), new Vector2(0.23f, 0.16f), new Vector2(0.235f, 0.165f), new Vector2(0.215f, 0.150f),
                                new Vector2(0.15f, 0.12f), new Vector2(0.06f, 0.05f) }, 28, 2f,
                        new[] { new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, -0.01f), new Vector2(0f, -0.02f), new Vector2(0f, -0.03f), new Vector2(0f, -0.04f) });
                return Part("HarnessLegs", k, _harnSmooth);
            }
            // Cuisses assises : quasi horizontales (genoux à ≈ 43 cm devant l'assise, à hauteur des hanches) : la coque est
            // centrée sur elles, et sa pointe avant porte le cockpit.
            k.LoftZ(new[] { -0.14f, 0.02f, 0.18f, 0.32f, 0.42f },
                    new[] { new Vector2(0.20f, 0.15f), new Vector2(0.235f, 0.165f), new Vector2(0.235f, 0.165f), new Vector2(0.20f, 0.15f), new Vector2(0.12f, 0.10f) },
                    28, 2f, new[] { new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, -0.01f), new Vector2(0f, -0.02f), new Vector2(0f, -0.03f) });
            return Part("HarnessLegs", k, _harnSmooth);
        }

        /// <summary>Boîte englobante de la sellette (sangles, assise, dossier, airbag, flancs, carénage, cockpit) : le cadrage de
        /// l'aperçu « Sellette » la tient entière. Faux si aucune de ses pièces n'est active (pilote debout, randonneur).</summary>
        public bool TryHarnessBounds(out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var t in new[] { _harness, _back, _backrest, _cockpit, _legs, _backDos, _tail, _seatAcc })
            {
                if (t == null) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(false))
                {
                    if (!any) { bounds = r.bounds; any = true; }
                    else bounds.Encapsulate(r.bounds);
                }
            }
            return any;
        }

        /// <summary>Col montant de la veste, cache-cou et cou (cachés en vue 1re personne).</summary>
        Transform BuildCollar()
        {
            var k = new MeshKit(3);
            k.Sub = 0;
            // Retours de vol 10/12 : haut noir moulant à col montant pour Jimena Julez (plus ajusté que la veste standard).
            if (CharacterLook)
                k.LoftZ(new[] { 0f, 0.04f, 0.085f }, new[] { new Vector2(0.060f, 0.057f), new Vector2(0.054f, 0.052f), new Vector2(0.047f, 0.046f) }, 22, 2f,
                        null, false, false);
            else
                k.LoftZ(new[] { 0f, 0.04f, 0.085f }, new[] { new Vector2(0.066f, 0.062f), new Vector2(0.063f, 0.060f), new Vector2(0.058f, 0.056f) }, 22, 2f,
                        null, false, false);
            k.Sub = 1;
            // Cou : plus fin et plus long pour la femme (la tête est relevée de NeckLift).
            if (Woman)
                k.LoftZ(new[] { 0.02f, 0.09f, 0.185f }, new[] { new Vector2(0.041f, 0.043f), new Vector2(0.0365f, 0.0385f), new Vector2(0.0350f, 0.0370f) }, 18, 2f,
                        new[] { new Vector2(0f, 0f), new Vector2(0f, -0.004f), new Vector2(0f, -0.010f) });
            else
                k.Cylinder(new Vector3(0f, 0f, 0.03f), new Vector3(0f, -0.01f, 0.16f), 0.047f, 0.045f, 18);
            var t = Part("Collar", k, _jacket, _skin);
            // le loft est construit le long de +Z : on le redresse dans ApplyPose (rotation du buste × −90° en X)
            _headRenderers.Add(t.GetComponent<Renderer>());
            return t;
        }

        /// <summary>Sections du buste (y, demi-largeur, demi-épaisseur, décalage avant) : la veste standard.</summary>
        static readonly float[,] TorsoSec =
        {
                // y, demi-largeur, demi-épaisseur, décalage avant
                { -0.03f, 0.150f, 0.115f, 0.000f },
                { 0.08f, 0.155f, 0.118f, 0.008f },
                { 0.20f, 0.148f, 0.110f, 0.012f },
                { 0.32f, 0.165f, 0.122f, 0.018f },
                { 0.42f, 0.176f, 0.116f, 0.008f },
                { 0.49f, 0.168f, 0.098f, -0.008f },
                { 0.535f, 0.10f, 0.072f, -0.010f },
                { 0.555f, 0.05f, 0.045f, -0.010f },
        };

        /// <summary>Veste alpine : ourlet plus bas (sur la cuisse), même coupe.</summary>
        static float[,] WithLongHem(float[,] sec)
        {
            var o = new float[sec.GetLength(0) + 1, 4];
            o[0, 0] = -0.13f; o[0, 1] = 0.150f; o[0, 2] = 0.116f; o[0, 3] = 0.000f;
            for (int i = 0; i < sec.GetLength(0); i++)
                for (int c = 0; c < 4; c++) o[i + 1, c] = sec[i, c];
            return o;
        }

        readonly Vector3[] _fpElbowDir = new Vector3[2], _fpWristOff = new Vector3[2];
        readonly float[] _fpArmT = { float.NaN, float.NaN };

        /// <summary>Vue 1re personne : le choix du coude (contourner un élévateur par un côté ou l'autre) change d'un coup ; vu des yeux, le bras sautait. Le plan du bras
        /// et le petit décalage de la main rejoignent leur nouvelle place en douceur (≈ 0,15 s), longueurs des os respectées.</summary>
        void CalmArm(int i, Vector3 shoulder, Vector3 wanted, ref Vector3 elbow, ref Vector3 wrist)
        {
            float dt = PoseTime - _fpArmT[i];
            _fpArmT[i] = PoseTime;
            var off = wrist - wanted;
            var axis = (wrist - shoulder).normalized;
            var side = Vector3.ProjectOnPlane(elbow - shoulder, axis);
            if (side.sqrMagnitude < 1e-8f) return;
            side.Normalize();
            if (!(dt >= 0f && dt < 0.25f)) { _fpElbowDir[i] = side; _fpWristOff[i] = off; return; }   // première image, changement de pilote
            float k = 1f - Mathf.Exp(-dt / 0.15f);
            _fpWristOff[i] = Vector3.Lerp(_fpWristOff[i], off, k);
            _fpElbowDir[i] = Vector3.Slerp(_fpElbowDir[i], side, k);
            float l1 = (elbow - shoulder).magnitude, l2 = (wrist - elbow).magnitude;
            wrist = wanted + _fpWristOff[i];
            float d = Mathf.Min((wrist - shoulder).magnitude, (l1 + l2) * 0.999f);
            axis = (wrist - shoulder).normalized;
            wrist = shoulder + axis * d;
            var dir = Vector3.ProjectOnPlane(_fpElbowDir[i], axis);
            if (dir.sqrMagnitude < 1e-8f) dir = side;
            float along = (l1 * l1 - l2 * l2 + d * d) / (2f * Mathf.Max(d, 1e-4f));
            elbow = shoulder + axis * along + dir.normalized * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
        }

        Transform _torsoFp;
        readonly Transform[] _gloveFp = new Transform[2];
        Material _gloveFpMat, _gloveFpPalm, _gloveFpKnit;
        Material _jacketFp;

        /// <summary>Vue 1re personne avec le corps FBX : le buste du modèle (peu de facettes, encolure ouverte) laisse la place à un buste lisse et fermé, aux
        /// couleurs de la veste portée, avec les sangles de la sellette. Les bras, les gants et les jambes restent ceux du modèle. Vue extérieure : rien ne change.</summary>
        void SyncFirstPersonBody()
        {
            if (_fbx == null || Hiker) return;
            bool on = FirstPersonBody;
            if (on && _torsoFp == null)
            {
                if (_jacketFp == null)
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    GliderMaterials.TorsoCloth(out var ta, out var tn);
                    GliderMaterials.BodyFoldsNormal();
                    Debug.Log("[Ch'Mickair] Matières de la vue pilote : " + clock.ElapsedMilliseconds + " ms");
                    _jacketFp = GliderMaterials.Cloth("JacketFp", Jacket, ta, tn, 0.9f, 0.20f);
                }
                _torsoFp = BuildTorso(true, Styles.Jacket, true);
                for (int i = 0; i < 2; i++) _gloveFp[i] = BuildGloveFp(i, Styles.Gloves);
            }
            _fbx.SetFirstPerson(on);
            for (int i = 0; i < 2; i++)
            {
                if (_gloveFp[i] == null) continue;
                if (_gloveFp[i].gameObject.activeSelf != on) _gloveFp[i].gameObject.SetActive(on);
                var r = _hand[i] != null ? _hand[i].GetComponent<MeshRenderer>() : null;
                if (r != null && r.enabled == on) r.enabled = !on;
                if (on && _handle[i] != null && _handle[i].gameObject.activeSelf) _handle[i].gameObject.SetActive(false);   // la poignée du gant détaillé la remplace
            }
            if (on && _gloveFpMat != null)
            {
                var gc = Color.Lerp(_glove.GetColor("_BaseColor"), new Color(0.42f, 0.44f, 0.48f), 0.16f);   // un gant noir garde du relief vu de près
                if (_gloveFpMat.GetColor("_BaseColor") != gc) { _gloveFpMat.SetColor("_BaseColor", gc); _gloveFpPalm.SetColor("_BaseColor", gc * 0.62f); _gloveFpKnit.SetColor("_BaseColor", gc * 0.8f); }
            }
            if (_torso.gameObject.activeSelf == on) _torso.gameObject.SetActive(!on);
            if (_torsoFp == null) return;
            if (_torsoFp.gameObject.activeSelf != on) _torsoFp.gameObject.SetActive(on);
            if (!on) return;
            _torsoFp.localPosition = _torso.localPosition;
            _torsoFp.localRotation = _torso.localRotation;
            bool vest = Styles.Softshell != ClothingStyle.SoftNone && _softMat != null;   // sur-vêtement : c'est lui qu'on voit sur le buste
            var col = (vest ? _softMat : _jacket).GetColor("_BaseColor");
            if (_jacketFp.GetColor("_BaseColor") != col) _jacketFp.SetColor("_BaseColor", col);
        }

        /// <summary>Gant détaillé de la vue 1re personne (repère main : +Z vers les phalanges, +Y dos, X le long de la poignée ; pouce et index du côté tx) : manchette
        /// tricotée, dos rembourré, doigts à trois phalanges refermés sur la poignée, pouce par-dessus. Le bout de manche de la veste recouvre la manchette.</summary>
        Transform BuildGloveFp(int i, ClothingStyle style)
        {
            if (_gloveFpMat == null)
            {
                _gloveFpMat = GliderMaterials.Lit("GloveFp", Glove, 0.24f, 0f, 5, 1.2f, 0.45f);
                _gloveFpPalm = GliderMaterials.Lit("GloveFpPalm", Glove * 0.62f, 0.42f, 0f, 3, 2.5f, 0.5f);
                _gloveFpKnit = GliderMaterials.Lit("GloveFpKnit", Glove * 0.8f, 0.10f, 0f, 2, 3f, 0.9f);
            }
            float tx = i == 0 ? 1f : -1f, th = style == ClothingStyle.GlovesThermal ? 1.14f : 1f;
            var k = new MeshKit(6);
            Vector3 R = Vector3.right, U = Vector3.up;
            void Tube(int sub, Vector3[] c, Vector2[] rad, int seg, float sq = 2f)
            {
                k.Sub = sub;
                var rs = new Vector3[c.Length]; var us = new Vector3[c.Length];
                for (int n = 0; n < c.Length; n++)
                {
                    var t = (n == 0 ? c[1] - c[0] : n == c.Length - 1 ? c[n] - c[n - 1] : c[n + 1] - c[n - 1]).normalized;
                    var r = Vector3.ProjectOnPlane(Mathf.Abs(t.x) > 0.9f ? Vector3.forward : R, t).normalized;
                    rs[n] = r; us[n] = Vector3.Cross(t, r);
                }
                k.Loft(c, rs, us, rad, seg, sq);
            }
            // Bout de manche (veste), manchette tricotée.
            Tube(4, new[] { new Vector3(0, 0, -0.17f), new Vector3(0, 0, -0.10f), new Vector3(0, 0, -0.052f), new Vector3(0, 0, -0.044f) },
                 new[] { new Vector2(0.055f, 0.053f), new Vector2(0.054f, 0.051f), new Vector2(0.050f, 0.046f), new Vector2(0.044f, 0.040f) }, 22);
            Tube(2, new[] { new Vector3(0, 0, -0.060f), new Vector3(0, 0, -0.04f), new Vector3(0, 0, -0.02f), new Vector3(0, 0, 0.004f) },
                 new[] { new Vector2(0.043f, 0.039f) * th, new Vector2(0.041f, 0.036f) * th, new Vector2(0.037f, 0.030f) * th, new Vector2(0.035f, 0.024f) * th }, 22);
            // Paume et dos de la main : du poignet aux phalanges.
            Tube(0, new[] { new Vector3(0, -0.001f, -0.008f), new Vector3(0, -0.002f, 0.015f), new Vector3(0, -0.002f, 0.040f), new Vector3(0, -0.003f, 0.062f), new Vector3(0, -0.008f, 0.076f) },
                 new[] { new Vector2(0.034f, 0.024f) * th, new Vector2(0.040f, 0.023f) * th, new Vector2(0.044f, 0.021f) * th, new Vector2(0.044f, 0.018f) * th, new Vector2(0.040f, 0.011f) * th }, 24, 2.7f);
            // Doigts : arc autour de la poignée ; les articulations sont un peu plus épaisses.
            float[] fx = { 0.0315f, 0.0105f, -0.0105f, -0.0305f }, fr = { 0.0112f, 0.0118f, 0.0114f, 0.0100f };
            var hc = HandGrip;
            for (int f = 0; f < 4; f++)
            {
                const int steps = 13;
                var c = new Vector3[steps + 1]; var rad = new Vector2[steps + 1];
                for (int s = 0; s <= steps; s++)
                {
                    float u = s / (float)steps, a = Mathf.Lerp(-0.55f, 3.75f, u);
                    float loop = 0.0265f + 0.0045f * Mathf.Exp(-Mathf.Pow((a - 1.0f) / 0.38f, 2f)) + 0.0030f * Mathf.Exp(-Mathf.Pow((a - 2.35f) / 0.32f, 2f));   // phalanges : la boucle est anguleuse
                    c[s] = hc + new Vector3(tx * fx[f] * Mathf.Lerp(1f, 0.93f, u), loop * Mathf.Cos(a), loop * Mathf.Sin(a));
                    float w = fr[f] * th * (1f + 0.10f * Mathf.Exp(-Mathf.Pow((a - 1.0f) / 0.25f, 2f)) + 0.07f * Mathf.Exp(-Mathf.Pow((a - 2.35f) / 0.22f, 2f)));
                    if (u > 0.86f) w *= Mathf.Sqrt(Mathf.Max(0.02f, 1f - Mathf.Pow((u - 0.86f) / 0.145f, 2f)));   // bout arrondi
                    rad[s] = new Vector2(w, w * 0.95f);
                }
                Tube(0, c, rad, 14);
                // Renfort de phalange (dos du doigt).
                k.Sub = 1;
                var kp = hc + new Vector3(tx * fx[f], 0.0315f * Mathf.Cos(0.35f), 0.0315f * Mathf.Sin(0.35f));
                k.Ellipsoid(kp + new Vector3(0f, 0.0052f * th, 0.002f), new Vector3(0.0092f, 0.0062f, 0.0120f) * th, Quaternion.Euler(20f, 0f, 0f), 14, 8);
            }
            // Pouce : part du bord de la paume, se referme par-dessus l'index et le majeur.
            var tc = new[] { new Vector3(tx * 0.030f, -0.008f, 0.010f), new Vector3(tx * 0.044f, -0.020f, 0.030f), new Vector3(tx * 0.050f, -0.040f, 0.052f), new Vector3(tx * 0.044f, -0.060f, 0.068f),
                             new Vector3(tx * 0.031f, -0.072f, 0.078f), new Vector3(tx * 0.020f, -0.076f, 0.083f), new Vector3(tx * 0.013f, -0.077f, 0.085f) };
            Tube(0, tc, new[] { new Vector2(0.017f, 0.016f) * th, new Vector2(0.0165f, 0.0155f) * th, new Vector2(0.0140f, 0.0135f) * th, new Vector2(0.0138f, 0.0130f) * th, new Vector2(0.0128f, 0.0118f) * th, new Vector2(0.0095f, 0.0090f) * th, new Vector2(0.002f, 0.002f) }, 16);
            // Patte de serrage au poignet et liseré du dos.
            k.Sub = 1;
            k.Strap(new[] { new Vector3(-0.038f, 0.004f, -0.018f), new Vector3(-0.024f, 0.0235f, -0.018f), new Vector3(0f, 0.0295f, -0.018f), new Vector3(0.024f, 0.0235f, -0.018f), new Vector3(0.038f, 0.004f, -0.018f) },
                    new[] { new Vector3(-1, 0.2f, 0), new Vector3(-0.6f, 0.9f, 0), Vector3.up, new Vector3(0.6f, 0.9f, 0), new Vector3(1, 0.2f, 0) }, 0.020f, 0.004f);
            k.Sub = 3;
            k.RoundBox(new Vector3(0f, 0.0205f * th, 0.030f), new Vector3(0.011f, 0.0016f, 0.0075f), Quaternion.identity, 5f, 14, 6);
            // Poignée de frein : barreau gainé, embouts, anneau du côté de la ligne.
            k.Sub = 5;
            k.Cylinder(hc + new Vector3(-0.066f, 0f, 0f), hc + new Vector3(0.066f, 0f, 0f), 0.0125f, 0.0125f, 18);
            k.Ellipsoid(hc + new Vector3(-0.066f, 0f, 0f), new Vector3(0.008f, 0.0135f, 0.0135f), Quaternion.identity, 14, 10);
            k.Ellipsoid(hc + new Vector3(0.066f, 0f, 0f), new Vector3(0.008f, 0.0135f, 0.0135f), Quaternion.identity, 14, 10);
            k.Sub = 3;
            k.Cylinder(hc + new Vector3(tx * 0.070f, 0f, 0f), hc + new Vector3(tx * 0.092f, 0f, 0f), 0.0055f, 0.0035f, 10);
            var t = PartOn(_hand[i], "GantFp" + Side(i), k, _gloveFpMat, _gloveFpPalm, _gloveFpKnit, _harnAcc, _jacketFp, _toggle);
            return t;
        }

        /// <param name="fp">Buste de la vue 1re personne : toujours la coupe lisse, même avec le corps FBX.</param>
        Transform BuildTorso(bool harness, ClothingStyle style, bool fp = false)
        {
            var _fbx = fp ? null : this._fbx;
            // Repère buste : origine aux hanches, +Y le long du dos, +Z devant.
            var k = new MeshKit(6);
            // v30 : personnage spécial, haut court ; v32, passe 2 : ourlet à 10 cm, bande de ventre de ≈ 5 cm au-dessus de la
            // ceinture (pantalon à taille basse, sous-maillage 5). Le reste du buste est la même coupe.
            float[,] sec = CharacterLook ? SliceSec(TorsoSec, CropHemY, 0.555f)
                : style == ClothingStyle.JacketAlpine ? WithLongHem(TorsoSec) : TorsoSec;
            var c = new List<Vector3>();
            var r = new List<Vector3>();
            var u = new List<Vector3>();
            var rad = new List<Vector2>();
            // Femme (v22) : taille plus fine (largeur × 0,84, épaisseur × 0,92) ; les épaules et les bras restent à leur place.
            float wk = (Woman ? 0.84f : 1f) * BodyW, dk = (Woman ? 0.92f : 1f) * Mathf.Lerp(1f, BodyW, 0.5f);
            for (int i = 0; i < sec.GetLength(0); i++)
            {
                c.Add(new Vector3(0f, sec[i, 0], sec[i, 3]));
                r.Add(Vector3.right);
                u.Add(Vector3.back);
                // v32 : femme, hanches plus larges que la taille (la hanche s'élargit vers le bas du buste).
                rad.Add(new Vector2(sec[i, 1] * wk * HipK(sec[i, 0]), sec[i, 2] * dk));
            }
            if (_fbx == null)   // corps FBX : le buste, la veste et ses coutures sont ceux du modèle ; seules les sangles de la sellette restent
            {
                k.Sub = 0;
                k.Loft(c, r, u, rad, fp ? 40 : 24, 2.6f);
                int bodyVerts = k.V.Count;
                if (CharacterLook)
                {
                    // v30 : haut court : le ventre reste visible, en peau (sous-maillage 1). v32, passe 2 : bande nette entre
                    // l'ourlet roulé du haut (y ≈ 0,10) et la ceinture (y ≈ 0,05) ; pantalon (5) à taille basse dessous.
                    TorsoBand(k, 1, 0.030f, CropHemY + 0.006f, -0.0012f);
                    TorsoBand(k, 0, CropHemY - 0.003f, CropHemY + 0.008f, 0.0035f);    // ourlet roulé du haut
                    TorsoBand(k, 5, -0.045f, BeltY + 0.010f, 0.0030f);                // taille du pantalon
                    k.Sub = 0;
                }
                // v32, passe 2 : plus de boules d'épaule (deltoïdes) sur le buste : le bout arrondi du bras fait l'épaule, là où
                // le bras s'attache vraiment (en vol, plus bas que le haut du buste : la boule flottait au-dessus du bras).
                if (Woman && !fp)   // vue pilote : vues d'en haut, ces formes perçaient la veste ; la coupe lisse du buste suffit
                    foreach (int side in new[] { -1, 1 })   // poitrine (femme, v22)
                        k.Ellipsoid(new Vector3(side * 0.056f, 0.40f, 0.100f), new Vector3(0.058f, 0.050f, 0.050f), Quaternion.identity, 14, 9);
                // ourlet de taille (sauf haut court), poche de poitrine, coutures d'épaules
                if (!CharacterLook) k.Torus(new Vector3(0f, 0.06f, 0.006f), Quaternion.Euler(90f, 0f, 0f), 0.152f, 0.008f, 40, 6, 0.77f);
                k.RoundBox(new Vector3(0.085f, 0.36f, 0.135f), new Vector3(0.045f, 0.03f, 0.008f), Quaternion.Euler(-8f, 12f, 0f), 5f);
                if (style == ClothingStyle.JacketPro)
                {
                    // Veste pro : deuxième poche de poitrine, à gauche
                    k.RoundBox(new Vector3(-0.085f, 0.36f, 0.135f), new Vector3(0.045f, 0.03f, 0.008f), Quaternion.Euler(-8f, -12f, 0f), 5f);
                    k.RoundBox(new Vector3(-0.085f, 0.20f, 0.128f), new Vector3(0.040f, 0.014f, 0.006f), Quaternion.identity, 3f);
                }
                // Vue pilote : poitrine, poches et ourlet prennent le tissu à leur place sur le buste (sinon chaque pièce porte toutes les coutures).
                if (fp) for (int i = bodyVerts; i < k.V.Count; i++) k.UV[i] = new Vector2(0.75f + k.V[i].x * 0.94f, Mathf.Clamp01((k.V[i].y + 0.03f) / 0.585f));
                // fermeture éclair (bande sombre devant)
                k.Sub = 3;
                k.Strap(new[] { new Vector3(0f, CharacterLook ? 0.12f : 0.08f, 0.126f), new Vector3(0f, 0.20f, 0.122f), new Vector3(0f, 0.32f, 0.140f), new Vector3(0f, 0.42f, 0.123f), new Vector3(0f, 0.52f, 0.068f) },
                        new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward, new Vector3(0, 0.5f, 1f) }, 0.012f, 0.004f);
                // v32 : coutures latérales de la veste, posées sur la surface du buste (les hanches et la taille sont suivies).
                foreach (int side in new[] { -1, 1 })
                {
                    var seam = new List<Vector3>();
                    var seamN = new List<Vector3>();
                    foreach (float y in new[] { CharacterLook ? 0.12f : 0.10f, 0.28f, 0.44f })
                    {
                        var o = Interp(sec, y);
                        seam.Add(new Vector3(side * (o[1] * wk * HipK(y) + 0.002f), y, o[3]));
                        seamN.Add(new Vector3(side, 0f, 0f));
                    }
                    k.Strap(seam, seamN, 0.008f, 0.003f);
                }
            }
            if (_fbx != null && _fbx.HasTorso) FbxJacketDetails(k, style);
            if (harness)
            {
                // bretelles de la sellette, sangle de poitrine
                k.Sub = 2;
                bool fb = _fbx != null && _fbx.HasTorso;
                if (fb)
                {
                    // Corps FBX : les sangles se posent sur la surface MESURÉE du buste du modèle (ellipse par tranche), plus sur le buste procédural.
                    float top = _fbx.ShoulderTopY;
                    foreach (int side in new[] { -1, 1 })
                    {
                        float x = side * 0.115f;
                        var path = new List<Vector3>();
                        foreach (float y in new[] { 0.20f, 0.30f, 0.38f, top - 0.055f })
                            path.Add(new Vector3(x, y, _fbx.TorsoZ(y, x, true) + 0.012f));
                        path.Add(new Vector3(x, top + 0.012f, 0.5f * (_fbx.TorsoZ(top, x, true) + _fbx.TorsoZ(top, x, false))));
                        foreach (float y in new[] { top - 0.07f, top - 0.16f })
                            path.Add(new Vector3(x, y, _fbx.TorsoZ(y, x, false) - 0.012f));
                        var nrm = new Vector3[path.Count];
                        for (int i = 0; i < path.Count; i++) nrm[i] = (path[i] - new Vector3(x * 0.9f, top - 0.12f, 0.5f * (_fbx.TorsoZ(top - 0.12f, 0f, true) + _fbx.TorsoZ(top - 0.12f, 0f, false)))).normalized;
                        k.Strap(path.ToArray(), nrm, 0.045f, 0.008f);
                    }
                    const float cy = 0.30f;
                    var cs = new Vector3[5];
                    for (int i = 0; i < 5; i++) { float x = (i - 2) * 0.058f; cs[i] = new Vector3(x, cy, _fbx.TorsoZ(cy, x, true) + 0.018f); }
                    var cn = new Vector3[5];
                    for (int i = 0; i < 5; i++) cn[i] = Vector3.forward;
                    k.Strap(cs, cn, 0.03f, 0.005f);
                    k.Sub = 4;
                    k.RoundBox(new Vector3(0f, cy, _fbx.TorsoZ(cy, 0f, true) + 0.026f), new Vector3(0.022f, 0.02f, 0.006f), Quaternion.identity, 4f);
                    k.Sub = 3;
                    float ry = 0.385f, rx = -0.115f;
                    k.RoundBox(new Vector3(rx, ry, _fbx.TorsoZ(ry, rx, true) + 0.036f), new Vector3(0.028f, 0.055f, 0.017f), Quaternion.Euler(-12f, 0f, 0f), 4f);
                    k.Cylinder(new Vector3(rx - 0.010f, ry + 0.045f, _fbx.TorsoZ(ry + 0.045f, rx, true) + 0.034f), new Vector3(rx - 0.015f, ry + 0.165f, _fbx.TorsoZ(ry + 0.165f, rx, true) + 0.024f), 0.006f, 0.004f, 8);
                }
                else
                {
                k.Sub = 2;
                foreach (int side in new[] { -1, 1 })
                {
                    var path = new[]
                    {
                        new Vector3(side * 0.125f, 0.22f, 0.130f), new Vector3(side * 0.125f, 0.36f, 0.140f),
                        new Vector3(side * 0.120f, 0.47f, 0.105f), new Vector3(side * 0.118f, 0.535f, 0.03f),
                        new Vector3(side * 0.115f, 0.52f, -0.06f), new Vector3(side * 0.11f, 0.42f, -0.125f),
                    };
                    var nrm = new Vector3[path.Length];
                    for (int i = 0; i < path.Length; i++) nrm[i] = (path[i] - new Vector3(side * 0.12f, 0.40f, 0f)).normalized;
                    k.Strap(path, nrm, 0.045f, 0.008f);
                }
                k.Strap(new[] { new Vector3(-0.13f, 0.30f, 0.140f), new Vector3(0f, 0.30f, 0.146f), new Vector3(0.13f, 0.30f, 0.140f) },
                        new[] { Vector3.forward, Vector3.forward, Vector3.forward }, 0.03f, 0.005f);
                k.Sub = 4;
                k.RoundBox(new Vector3(0f, 0.30f, 0.150f), new Vector3(0.022f, 0.02f, 0.006f), Quaternion.identity, 4f);
                // radio sur la bretelle gauche
                k.Sub = 3;
                float rdx = fp ? 0.030f : 0f, rdy = fp ? -0.045f : 0f;   // vue pilote : radio plus bas et plus au centre, hors du bras à l'accélérateur
                k.RoundBox(new Vector3(-0.125f + rdx, 0.385f + rdy, 0.165f), new Vector3(0.028f, 0.055f, 0.017f), Quaternion.Euler(-12f, 0f, 0f), 4f);
                k.Cylinder(new Vector3(-0.135f + rdx, 0.43f + rdy, 0.162f), new Vector3(-0.14f + rdx, fp ? 0.45f : 0.55f, 0.15f), 0.006f, 0.004f, 8);   // vue pilote : antenne courte, elle barrait la main gauche
                }
            }
            return fp ? Part("TorsoFp", k, _jacketFp, _skin, _web, _plastic, _metal, _pants) : Part("Torso", k, _jacket, _skin, _web, _plastic, _metal, _pants);
        }


        /// <summary>Corps FBX : détails de la veste posés sur la surface MESURÉE du buste (fermeture, poches, col) ; chaque modèle a ses détails (pull : col roulé sans zip ; tee-shirt : rien).</summary>
        void FbxJacketDetails(MeshKit k, ClothingStyle style)
        {
            float top = _fbx.ShoulderTopY;
            _fbx.NeckAt(out float ny, out float nz, out float nr);
            bool zip = style == ClothingStyle.JacketStd || style == ClothingStyle.JacketAlpine || style == ClothingStyle.JacketPro;
            if (zip)
            {
                k.Sub = 3;
                var pts = new List<Vector3>(); var nrm = new List<Vector3>();
                foreach (float y in new[] { 0.10f, 0.22f, 0.34f, 0.46f, ny - 0.02f })
                {
                    pts.Add(new Vector3(0f, y, _fbx.TorsoZ(y, 0f, true) + 0.004f)); nrm.Add(Vector3.forward);
                }
                k.Strap(pts.ToArray(), nrm.ToArray(), 0.012f, 0.004f);
            }
            k.Sub = 0;
            if (style == ClothingStyle.JacketStd || style == ClothingStyle.JacketAlpine || style == ClothingStyle.JacketPro)
            {
                float px = 0.085f, py = 0.36f;
                k.RoundBox(new Vector3(px, py, _fbx.TorsoZ(py, px, true) + 0.006f), new Vector3(0.045f, 0.03f, 0.008f), Quaternion.Euler(-8f, 12f, 0f), 5f);
            }
            if (style == ClothingStyle.JacketPro)
            {
                float px = -0.085f, py = 0.36f, qy = 0.20f;
                k.RoundBox(new Vector3(px, py, _fbx.TorsoZ(py, px, true) + 0.006f), new Vector3(0.045f, 0.03f, 0.008f), Quaternion.Euler(-8f, -12f, 0f), 5f);
                k.RoundBox(new Vector3(px, qy, _fbx.TorsoZ(qy, px, true) + 0.006f), new Vector3(0.040f, 0.014f, 0.006f), Quaternion.identity, 3f);
            }
            // Le col (alpin, pro : col montant ; pull : col roulé) est une pièce à part (FbxCollarKit), masquée en vue 1re personne comme la tête.
        }

        /// <summary>Col de la veste sur le corps FBX : alpin et pro, col montant ; pull, col roulé (cylindre épais + bourrelet). null : pas de col. Pièce à part, enfant du buste
        /// et rangée avec la tête : en vue 1re personne la caméra est dans le col, qui masquait le bas du cadre.</summary>
        MeshKit FbxCollarKit(ClothingStyle style)
        {
            float h = style == ClothingStyle.JacketAlpine ? 0.050f : style == ClothingStyle.JacketPro ? 0.040f : style == ClothingStyle.JacketPull ? 0.065f : 0f;
            if (h <= 0f) return null;
            _fbx.NeckAt(out float ny, out float nz, out float nr);
            var k = new MeshKit(1);
            float r = nr + (style == ClothingStyle.JacketPull ? 0.016f : 0.010f);
            k.Cylinder(new Vector3(0f, ny - 0.012f, nz), new Vector3(0f, ny + h, nz), r * 1.04f, r, 20, false);
            if (style == ClothingStyle.JacketPull)
                k.Torus(new Vector3(0f, ny + h, nz), Quaternion.Euler(90f, 0f, 0f), r - 0.002f, 0.014f, 22, 8, 0.8f);
            return k;
        }

        /// <summary>Tour de cou (corps FBX) : tube posé sur le bas du cou du modèle (repère du buste) ; le modèle polaire est plus épais, plus haut, avec un bourrelet en haut.</summary>
        MeshKit NeckKit(ClothingStyle style)
        {
            var k = new MeshKit(1);
            _fbx.NeckAt(out float ny, out float nz, out float nr);
            bool fleece = style == ClothingStyle.NeckFleece;
            float h = Woman ? (fleece ? 0.058f : 0.045f) : (fleece ? 0.080f : 0.060f), r = nr + (fleece ? 0.016f : 0.008f);   // cou de la femme : plus court (il s'arrête sous le menton)
            // Col montant (alpin, pro) : le modèle fin passe par-dessus et le dépasse, sinon le col le cachait. Le col roulé, lui, est remplacé (Refit).
            if (Styles.Jacket == ClothingStyle.JacketAlpine || Styles.Jacket == ClothingStyle.JacketPro) { r = Mathf.Max(r, nr + 0.014f); h = Mathf.Max(h, 0.058f); }
            if (!Woman) r = Mathf.Max(r, nr + 0.013f);
            float foot = r * (Woman ? 1.06f : 1.20f);   // le cou de l'homme s'évase vers les épaules : la peau traversait le bas du tube
            k.Cylinder(new Vector3(0f, ny - 0.018f, nz), new Vector3(0f, ny + h, nz), foot, r, 22, false);
            k.Torus(new Vector3(0f, ny + h, nz), Quaternion.Euler(90f, 0f, 0f), r - 0.002f, fleece ? 0.013f : 0.007f, 22, 8, 0.8f);
            k.Torus(new Vector3(0f, ny - 0.018f, nz), Quaternion.Euler(90f, 0f, 0f), foot - 0.002f, 0.006f, 22, 6, 0.8f);
            return k;
        }

        /// <summary>Corps FBX, personnage spécial : ceinture à la taille (bande posée sur la surface MESURÉE du buste) avec deux poches devant et un émetteur vert au centre.
        /// Sous-maillages : 0 ceinture et poches (cuir brun), 1 émetteur vert, 2 écran.</summary>
        MeshKit FbxBeltKit()
        {
            var k = new MeshKit(3);
            const float y0 = FbxBeltY - 0.014f, y1 = FbxBeltY + 0.014f, grow = 0.010f;
            const int n = 36;
            // Section du bassin à la taille : le modèle est peu maillé (tranches de 2 cm parfois vides au niveau de la jupe) : on prend l'enveloppe de trois tranches
            // (à ± 2 cm), puis une ellipse centrée (z, rayons avant-arrière et de côté).
            float fr = 0f, bk = 0f, hx = 0f;
            for (int d = -1; d <= 1; d++)
            {
                _fbx.TorsoAt(FbxBeltY + d * 0.02f, out float f, out float b, out float h);
                fr = Mathf.Max(fr, f); bk = Mathf.Max(bk, b); hx = Mathf.Max(hx, h);
            }
            float cz = 0.5f * (fr - bk), dz = Mathf.Max(0.06f, 0.5f * (fr + bk)), ax = Mathf.Max(0.08f, hx);
            Vector3 Ring(float y, int i)
            {
                float t = i / (float)n * 2f * Mathf.PI;
                return new Vector3(Mathf.Sin(t) * (ax + grow), y, cz + Mathf.Cos(t) * (dz + grow));
            }
            k.Sub = 0;
            var top = new int[n + 1]; var bot = new int[n + 1];
            for (int i = 0; i <= n; i++) { top[i] = k.Add(Ring(y1, i), new Vector2(i / (float)n, 1f)); bot[i] = k.Add(Ring(y0, i), new Vector2(i / (float)n, 0f)); }
            for (int i = 0; i < n; i++)
            {
                var mid = (k.V[top[i]] + k.V[bot[i + 1]]) * 0.5f;
                OQuad(k, bot[i], bot[i + 1], top[i + 1], top[i], new Vector3(mid.x, 0f, mid.z - cz));
            }
            float Front(float x) => cz + (dz + grow) * Mathf.Sqrt(Mathf.Max(0f, 1f - (x * x) / ((ax + grow) * (ax + grow))));
            foreach (float x in new[] { -0.085f, 0.085f })
            {
                float ang = Mathf.Atan2(Front(x + 0.002f) - Front(x - 0.002f), 0.004f) * Mathf.Rad2Deg;
                k.RoundBox(new Vector3(x, FbxBeltY - 0.004f, Front(x) + 0.004f), new Vector3(0.019f, 0.024f, 0.007f), Quaternion.Euler(0f, -ang, 0f), 4f, 10, 6);
            }
            float fz = Front(0f);
            k.Sub = 1;
            k.RoundBox(new Vector3(0f, FbxBeltY + 0.004f, fz + 0.010f), new Vector3(0.016f, 0.022f, 0.010f), Quaternion.identity, 4f, 12, 8);
            k.Cylinder(new Vector3(0f, FbxBeltY + 0.028f, fz + 0.008f), new Vector3(0f, FbxBeltY + 0.050f, fz + 0.006f), 0.0021f, 0.0021f, 6);
            k.Sub = 2;
            k.RoundBox(new Vector3(0f, FbxBeltY + 0.008f, fz + 0.0205f), new Vector3(0.011f, 0.0125f, 0.0012f), Quaternion.identity, 3f, 10, 6);
            return k;
        }
        /// <summary>Hauteur de la ceinture sur le corps FBX (repère du buste) : à la jonction du haut et du pantalon (Femme : coupe du chemisier à 7 cm au-dessus des hanches).</summary>
        const float FbxBeltY = 0.070f;

        /// <summary>Poche cargo posée sur le côté de la cuisse du corps FBX (repère de la cuisse : +Z vers le genou, x vers l'extérieur) : boîte arrondie à rabat.</summary>
        MeshKit CargoPocketKit(int side)
        {
            var k = new MeshKit(3);
            k.Sub = 2;
            k.RoundBox(new Vector3(side * 0.088f, -0.005f, 0.24f), new Vector3(0.020f, 0.056f, 0.056f), Quaternion.identity, 4f);
            return k;
        }

        /// <summary>v32, passe 2 : ourlet du haut court et ceinture du personnage spécial (repère du buste).</summary>
        const float CropHemY = 0.100f, BeltY = 0.040f;

        /// <summary>Femme : hanches plus larges que la taille (s'élargit vers le bas du buste).</summary>
        static float HipK(float y) => Woman ? 1f + 0.16f * (1f - Mathf.SmoothStep(0f, 0.12f, y)) : 1f;

        /// <summary>Demi-largeur et demi-épaisseur du buste (coupe standard) à la hauteur y, décalage avant en z.</summary>
        static Vector2 TorsoR(float y, out float zoff)
        {
            var o = Interp(TorsoSec, y);
            zoff = o[3];
            float wk = (Woman ? 0.84f : 1f) * BodyW, dk = (Woman ? 0.92f : 1f) * Mathf.Lerp(1f, BodyW, 0.5f);
            return new Vector2(o[1] * wk * HipK(y), o[2] * dk);
        }

        /// <summary>Bande du buste entre y0 et y1 (sections de la coupe standard, élargies de grow), sous-maillage sub.</summary>
        static void TorsoBand(MeshKit k, int sub, float y0, float y1, float grow)
        {
            var c = new List<Vector3>();
            var r = new List<Vector3>();
            var u = new List<Vector3>();
            var rad = new List<Vector2>();
            const int n = 5;
            for (int i = 0; i <= n; i++)
            {
                float y = Mathf.Lerp(y0, y1, i / (float)n);
                var rr = TorsoR(y, out float zo);
                c.Add(new Vector3(0f, y, zo));
                r.Add(Vector3.right);
                u.Add(Vector3.back);
                rad.Add(new Vector2(rr.x + grow, rr.y + grow));
            }
            k.Sub = sub;
            k.Loft(c, r, u, rad, 24, 2.6f);
        }

        /// <summary>Tête (v32, passe 2) : peau d'un seul tenant, obtenue par DÉFORMATION d'une tête lisse (HeadModel : ovale,
        /// mâchoire, menton, pommettes, arcades, nez, orbites, paupières) ; lèvres modelées (arc de Cupidon), sourcils fins,
        /// oreilles (homme), calotte de cheveux ; Jimena : frange balayée et mèches qui encadrent le visage. La longue chevelure
        /// (coque et mèches en rubans) est une pièce à part, pliée au vent (HairFlow). Casque fermé, casque ouvert de Jimena
        /// (coque fine à bord épais, petite visière, jugulaire fine) ou casquette. Sous-maillages : 0 peau, 1 lèvres, 2 cheveux,
        /// 3 visière, 4 sangle, 5 coque, 6-8 autocollants, 9 logo, 10 verres.</summary>
        Transform BuildHead(bool helmet, bool full, ClothingStyle headStyle = ClothingStyle.HeadCap)
        {
            bool nell = CharacterLook;
            // v33 : Jimena porte son casque ouvert, sauf si l'intégral est équipé (il s'ajuste aussi à sa tête).
            bool open = nell && helmet && !full;
            var h = _hm;
            var k = new MeshKit(Accessories.Glasses ? 11 : 10);
            // Sub 0 : peau (grille déformée), oreilles de l'homme (les cheveux longs les couvrent).
            if (_fbx == null)   // corps FBX : peau, lèvres, cheveux et sourcils sont ceux de la tête du modèle ; le casque et les lunettes restent
            {
                k.Sub = 0;
                SkinGrid(k, h);
                if (!h.Woman)
                    foreach (int side in new[] { -1, 1 })
                    {
                        h.Dims(-0.006f, out float ew, out _, out _);
                        k.Ellipsoid(new Vector3(side * (ew + 0.0015f), -0.008f, -0.008f), new Vector3(0.0075f, 0.024f, 0.014f),
                                    Quaternion.Euler(-8f, side * 22f, 0f), 12, 8);
                    }
                // Sub 1 : lèvres ; sub 4 : fente de la bouche (sombre, à peine visible entre les lèvres).
                LipsMesh(k, h);
                // Sub 2 : cheveux. Calotte (ligne de cheveux), sourcils fins ; Jimena : frange et mèches du visage.
                k.Sub = 2;
                if (h.Woman)
                    k.Ellipsoid(ShellC, ShellR, Quaternion.identity, 32, 10, 0f, 90f, lon => Curve(HairlineLon, HairlineW, LonDeg(lon)));
                else
                    k.Ellipsoid(ShellC, ShellR + new Vector3(0.002f, 0.001f, 0.001f), Quaternion.identity, 32, 10, 0f, 90f,
                                lon => Curve(HairlineLon, HairlineM, LonDeg(lon)));
                Brows(k, h);
                if (h.Woman && !full) FaceLocks(k, h, nell);
                if (nell) Fringe(k, h, helmet && full ? 0.5f : 1f);   // v33 : frange plaquée sous l'intégral
            }
            bool perched = helmet && !open && !full;   // v33 : l'intégral a une large ouverture : lunettes sur le nez   // lunettes sur la coque (casque fermé) ou sur le nez (sans casque, casque ouvert)
            if (open)
            {
                // Casque ouvert et fin (Jimena) : coque arrondie à bord épais, posée sur les cheveux (sous-maillage 5), petite
                // visière, aérations, jugulaire fine (4), deux autocollants (6-7). La chevelure sort dessous, à l'arrière.
                k.Sub = 4;
                JawStrap(k, h);
                k.Sub = 5;
                var shellIn = OpenHelmetR;
                ThickCap(k, OpenHelmetC, shellIn, 0.0075f, lon => Curve(OpenRimLon, OpenRimLat, LonDeg(lon)) * Mathf.Deg2Rad, 36, 9);
                Visor(k, OpenHelmetC, shellIn + Vector3.one * 0.0075f);
                var outR = shellIn + Vector3.one * 0.0075f;
                foreach (var v in new[] { new Vector2(60f, 0.22f), new Vector2(60f, -0.22f), new Vector2(48f, 0.62f), new Vector2(48f, -0.62f), new Vector2(66f, 2.9f), new Vector2(66f, -2.9f) })
                    Sticker(k, 4, OpenHelmetC, outR, v.x, v.y, 0.0055f, 0.016f);   // aérations (fentes sombres)
                Sticker(k, 6, OpenHelmetC, outR, 34f, 1.05f, 0.026f, 0.012f);
                Sticker(k, 7, OpenHelmetC, outR, 30f, -1.25f, 0.016f, 0.020f);
            }
            else if (helmet && full)
            {
                // v33 : casque intégral NPB Pass Pro = pièce à part (HelmetFull, voir FullHelmetKit) ; ici, la jugulaire
                // seule (sous-maillage 4), sous la mentonnière.
                k.Sub = 4;
                JawStrap(k, h);
            }
            else if (helmet)
            {
                // Sub 3 : visière (teintée) devant les yeux, qui épouse le front et les côtés du casque
                k.Sub = 3;
                k.Ellipsoid(new Vector3(0f, 0.018f, -0.012f), new Vector3(0.102f, 0.128f, 0.128f), Quaternion.identity, 24, 4, -10f, 12f, null, 2f, -0.95f, 0.95f);
                // Sub 4 : sangle de menton, des oreilles sous le menton
                k.Sub = 4;
                JawStrap(k, h);
                // Sub 5 : coque (lisse), plus haute devant et sur le dessus, descend à l'arrière jusqu'à la nuque
                k.Sub = 5;
                var shellC = new Vector3(0f, 0.020f, -0.012f);
                var shellR = new Vector3(0.106f, 0.135f, 0.124f);
                k.Ellipsoid(shellC, shellR, Quaternion.identity, 36, 16, -30f, 90f, lon => Mathf.Lerp(-30f, 8f, (1f + Mathf.Cos(lon)) * 0.5f));
                // Sub 6-8 : autocollants (rouge, jaune, bleu) collés sur la coque
                Sticker(k, 6, shellC, shellR, 18f, 1.00f, 0.034f, 0.020f);
                Sticker(k, 6, shellC, shellR, 34f, -0.62f, 0.024f, 0.012f);
                Sticker(k, 7, shellC, shellR, 26f, -1.12f, 0.018f, 0.030f);
                Sticker(k, 8, shellC, shellR, 52f, 2.45f, 0.020f, 0.018f);
            }
            else if (headStyle == ClothingStyle.HeadBeanie || headStyle == ClothingStyle.HeadPompon)
            {
                // Bonnet : calotte de maille qui descend sur le front et sur les oreilles (sous-maillage 5) ; pompon sur le dessus.
                k.Sub = 5;
                var bc = new Vector3(0f, 0.014f, -0.010f); var br = new Vector3(0.101f, 0.126f, 0.118f);
                k.Ellipsoid(bc, br, Quaternion.identity, 36, 14, -24f, 90f, lon => Curve(BeanieRimLon, BeanieRimLat, LonDeg(lon)));
                if (headStyle == ClothingStyle.HeadPompon)
                    k.Ellipsoid(bc + new Vector3(0f, br.y + 0.020f, 0f), new Vector3(0.030f, 0.030f, 0.030f), Quaternion.identity, 14, 8);
            }
            else if (headStyle == ClothingStyle.HeadCap)
            {
                // Casquette : calotte souple au-dessus des cheveux (sous-maillage 5), bord relevé devant (le front et les
                // sourcils restent visibles), visière courte.
                k.Sub = 5;
                k.Ellipsoid(new Vector3(0f, 0.024f, -0.010f), new Vector3(0.097f, 0.122f, 0.115f), Quaternion.identity, 36, 12, -4f, 90f,
                            lon => Mathf.Lerp(-8f, 16f, (1f + Mathf.Cos(lon)) * 0.5f));
                k.RoundBox(new Vector3(0f, 0.058f, 0.092f), new Vector3(0.066f, 0.0045f, 0.040f), Quaternion.Euler(-14f, 0f, 0f), 4f);
            }
            if (Accessories.Glasses)
            {
                // Lunettes de soleil : sous-maillage 10 (verres orangés), monture en 4 (sangle, noire). Sur le casque fermé,
                // perchées sur la coque au-dessus de la visière ; sans casque ou casque ouvert, sur le nez, devant les yeux.
                k.Sub = 10;
                if (perched) SunLenses(k, 0.118f, 0.100f); else SunLenses(k, 0.014f, 0.096f);
                k.Sub = 4;
                k.Box(new Vector3(0f, perched ? 0.118f : 0.014f, perched ? 0.100f : 0.096f) + Vector3.forward * 0.002f, new Vector3(0.018f, 0.004f, 0.004f), Quaternion.identity);
            }
            var mats = new List<Material> { _skin, _lips, _hair, _glasses, _web, helmet ? _helmet : Styles.Headwear != ClothingStyle.HeadNone ? _headwear : _cap, _stickRed, _stickYellow, _stickBlue, _helmetLogo };
            if (Accessories.Glasses) mats.Add(_sunLens);
            var t = Part("Head", k, mats.ToArray());
            _headRenderers.Add(t.GetComponent<Renderer>());
            if (helmet && full)
            {
                var hf = PartOn(t, "HelmetFull", FullHelmetKit(), _helmetFull, _helmetDark, _helmetLiner, _stickRed, _stickYellow, _stickBlue, _helmetLogo);
                _headRenderers.Add(hf.GetComponent<Renderer>());
            }
            return t;
        }

        // ------------------------------------------------------------------
        // v32, passe 2 : outils de maillage orientés (faces tournées vers l'extérieur quel que soit le sens de parcours)
        // ------------------------------------------------------------------

        static void OTri(MeshKit k, int a, int b, int c, Vector3 outward)
        {
            var n = Vector3.Cross(k.V[b] - k.V[a], k.V[c] - k.V[a]);
            if (Vector3.Dot(n, outward) < 0f) k.Tri(a, c, b); else k.Tri(a, b, c);
        }

        static void OQuad(MeshKit k, int a, int b, int c, int d, Vector3 outward)
        {
            OTri(k, a, b, c, outward);
            OTri(k, a, c, d, outward);
        }

        /// <summary>Tube à sections super-ellipses (rad.x le long de r, rad.y le long de u), faces orientées vers
        /// l'extérieur ; bouts fermés.</summary>
        static void Tube(MeshKit k, IList<Vector3> c, IList<Vector3> r, IList<Vector3> u, IList<Vector2> rad, int seg, float exp = 2f, bool caps = true)
        {
            int n = c.Count, start = k.V.Count, cols = seg + 1;
            for (int i = 0; i < n; i++)
                for (int s = 0; s <= seg; s++)
                {
                    var q = MeshKit.SuperEllipse(s * Mathf.PI * 2f / seg, rad[i].x, rad[i].y, exp);
                    k.Add(c[i] + r[i] * q.x + u[i] * q.y, new Vector2(s / (float)seg, i / (float)Mathf.Max(1, n - 1)));
                }
            for (int i = 0; i < n - 1; i++)
                for (int s = 0; s < seg; s++)
                {
                    int a = start + i * cols + s, b = a + 1, d = a + cols, e = d + 1;
                    OQuad(k, a, b, e, d, (k.V[a] + k.V[e]) * 0.5f - (c[i] + c[i + 1]) * 0.5f);
                }
            if (!caps) return;
            for (int end = 0; end < 2; end++)
            {
                int i = end == 0 ? 0 : n - 1;
                var t = end == 0 ? c[0] - c[1] : c[n - 1] - c[n - 2];
                int ci = k.Add(c[i], new Vector2(0.5f, 0.5f));
                int ring = start + i * cols;
                for (int s = 0; s < seg; s++) OTri(k, ci, ring + s, ring + s + 1, t);
            }
        }

        /// <summary>Nappe épaisse : surface moyenne P (rangées × colonnes), épaisseur th, normales orientées par refDir ;
        /// deux faces et les quatre bords (bords arrondis par le lissage des normales).</summary>
        static void ThickSheet(MeshKit k, Vector3[,] P, float[,] th, Vector2[,] uv, System.Func<int, int, Vector3> refDir, bool wrapCols = false)
        {
            int R = P.GetLength(0), C = P.GetLength(1);
            var N = new Vector3[R, C];
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    var dc = P[r, Mathf.Min(c + 1, C - 1)] - P[r, Mathf.Max(c - 1, 0)];
                    var dr = P[Mathf.Min(r + 1, R - 1), c] - P[Mathf.Max(r - 1, 0), c];
                    var n = Vector3.Cross(dc, dr);
                    if (n.sqrMagnitude < 1e-14f) n = refDir(r, c);
                    n.Normalize();
                    if (Vector3.Dot(n, refDir(r, c)) < 0f) n = -n;
                    N[r, c] = n;
                }
            int o = k.V.Count;
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++) k.Add(P[r, c] + N[r, c] * (th[r, c] * 0.5f), uv[r, c]);
            int io = k.V.Count;
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++) k.Add(P[r, c] - N[r, c] * (th[r, c] * 0.5f), uv[r, c]);
            for (int r = 0; r < R - 1; r++)
                for (int c = 0; c < C - 1; c++)
                {
                    var n = N[r, c] + N[r + 1, c + 1];
                    int a = r * C + c, b = a + 1, d = a + C, e = d + 1;
                    OQuad(k, o + a, o + b, o + e, o + d, n);
                    OQuad(k, io + a, io + b, io + e, io + d, -n);
                }
            // Bords : chaque segment du pourtour relie la face extérieure à la face intérieure.
            void Edge(int r0, int c0, int r1, int c1, int ri, int cin)
            {
                int a = r0 * C + c0, b = r1 * C + c1;
                var away = P[r0, c0] - P[ri, cin];
                OQuad(k, o + a, o + b, io + b, io + a, away);
            }
            for (int c = 0; c < C - 1; c++)
            {
                Edge(0, c, 0, c + 1, 1, c);
                Edge(R - 1, c, R - 1, c + 1, R - 2, c);
            }
            if (!wrapCols)
            for (int r = 0; r < R - 1; r++)
            {
                Edge(r, 0, r + 1, 0, r, 1);
                Edge(r, C - 1, r + 1, C - 1, r, C - 2);
            }
        }

        /// <summary>Coque épaisse (calotte d'ellipsoïde, rayons intérieurs rIn) : face extérieure, face intérieure et bord
        /// arrondi ; bas de la calotte donné par latMinFn(longitude rad) (rad). Couture à l'arrière.</summary>
        static void ThickCap(MeshKit k, Vector3 c, Vector3 rIn, float thick, System.Func<float, float> latMinFn, int seg, int rings)
        {
            int cols = seg + 1;
            var P = new Vector3[rings + 1, cols];
            var th = new float[rings + 1, cols];
            var uv = new Vector2[rings + 1, cols];
            var rMid = rIn + Vector3.one * (thick * 0.5f);
            for (int i = 0; i <= rings; i++)
                for (int s = 0; s <= seg; s++)
                {
                    float lon = Mathf.PI + s * 2f * Mathf.PI / seg;
                    float lat = Mathf.Lerp(latMinFn(lon), Mathf.PI * 0.5f, i / (float)rings);
                    // la dernière rangée (pôle) est légèrement décalée pour garder une normale propre
                    if (i == rings) lat = Mathf.PI * 0.5f - 0.002f;
                    P[i, s] = c + new Vector3(rMid.x * Mathf.Cos(lat) * Mathf.Sin(lon), rMid.y * Mathf.Sin(lat), rMid.z * Mathf.Cos(lat) * Mathf.Cos(lon));
                    th[i, s] = thick;
                    uv[i, s] = new Vector2(s / (float)seg, i / (float)rings);
                }
            ThickSheet(k, P, th, uv, (r, s) => P[r, s] - c, true);
        }

        /// <summary>Petite visière du casque ouvert : nappe fine qui prolonge le bord avant, légèrement relevée.</summary>
        static void Visor(MeshKit k, Vector3 c, Vector3 rOut)
        {
            const int n = 17, m = 3;
            var P = new Vector3[n, m];
            var th = new float[n, m];
            var uv = new Vector2[n, m];
            for (int j = 0; j < n; j++)
            {
                float lon = Mathf.Lerp(-0.85f, 0.85f, j / (float)(n - 1));
                float lat = (Curve(OpenRimLon, OpenRimLat, LonDeg(lon)) + 2.5f) * Mathf.Deg2Rad;
                var basePt = c + new Vector3(rOut.x * Mathf.Cos(lat) * Mathf.Sin(lon), rOut.y * Mathf.Sin(lat), rOut.z * Mathf.Cos(lat) * Mathf.Cos(lon));
                var dir = (new Vector3(Mathf.Sin(lon), 0.16f, Mathf.Cos(lon))).normalized;
                float ext = 0.024f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(lon / 0.85f * Mathf.PI * 0.5f)), 0.6f);
                for (int i = 0; i < m; i++)
                {
                    P[j, i] = basePt + dir * (ext * i / (m - 1f)) - dir * 0.002f;
                    th[j, i] = Mathf.Lerp(0.0045f, 0.0028f, i / (m - 1f));
                    uv[j, i] = new Vector2(j / (n - 1f), i / (m - 1f));
                }
            }
            ThickSheet(k, P, th, uv, (r, s) => Vector3.up);
        }

        // Casque ouvert de Jimena : centre et rayons intérieurs de la coque ; bord (latitude, °) selon la longitude (°, 0 = devant).
        static readonly Vector3 OpenHelmetC = new Vector3(0f, 0.018f, -0.012f);
        static readonly Vector3 OpenHelmetR = new Vector3(0.095f, 0.119f, 0.117f);
        static readonly float[] OpenRimLon = { 0f, 50f, 80f, 100f, 140f, 180f };
        static readonly float[] OpenRimLat = { 27f, 20f, 7f, 2f, -8f, -14f };

        // Bonnet : bord (latitude, °) selon la longitude (°, 0 = devant) : sur le front devant, sur les oreilles, bas sur la nuque. Même tableau dans PilotHeadCover.
        static readonly float[] BeanieRimLon = { 0f, 45f, 90f, 135f, 180f };
        static readonly float[] BeanieRimLat = { 20f, 15f, -4f, -18f, -24f };

        // Calotte de cheveux (toutes les têtes) et ligne de cheveux (latitude, °) selon la longitude (°) : femme, homme.
        static readonly Vector3 ShellC = new Vector3(0f, 0.010f, -0.004f);
        static readonly Vector3 ShellR = new Vector3(0.078f, 0.106f, 0.100f);
        static readonly float[] HairlineLon = { 0f, 35f, 55f, 70f, 90f, 120f, 180f };
        static readonly float[] HairlineW = { 33f, 30f, 17f, -6f, -20f, -35f, -48f };
        static readonly float[] HairlineM = { 31f, 27f, 15f, 0f, -14f, -32f, -45f };

        /// <summary>Interpolation lisse (Catmull-Rom, nœuds croissants non uniformes) ; constante hors des bornes.</summary>
        static float Curve(float[] xs, float[] ys, float x)
        {
            int n = xs.Length;
            if (x <= xs[0]) return ys[0];
            if (x >= xs[n - 1]) return ys[n - 1];
            int i = 0;
            while (x > xs[i + 1]) i++;
            float h = xs[i + 1] - xs[i], t = (x - xs[i]) / h;
            float m0 = i > 0 ? (ys[i + 1] - ys[i - 1]) / (xs[i + 1] - xs[i - 1]) : (ys[i + 1] - ys[i]) / h;
            float m1 = i + 2 < n ? (ys[i + 2] - ys[i]) / (xs[i + 2] - xs[i]) : (ys[i + 1] - ys[i]) / h;
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * ys[i] + (t3 - 2f * t2 + t) * h * m0 + (-2f * t3 + 3f * t2) * ys[i + 1] + (t3 - t2) * h * m1;
        }

        /// <summary>Longitude (rad, quelconque) ramenée à l'écart à l'avant, en degrés (0 = devant, 180 = derrière).</summary>
        static float LonDeg(float lon)
        {
            float d = Mathf.Repeat(lon, 2f * Mathf.PI) * Mathf.Rad2Deg;
            return d > 180f ? 360f - d : d;
        }

        static float SS(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        static float Sq(float v) => v * v;

        /// <summary>Forme de la tête (v32, passe 2), repère de la tête (+Y haut, +Z devant, origine au centre du crâne) :
        /// tranches horizontales (demi-largeur W, avant F, arrière B) d'une tête lisse, puis déformations locales de la face
        /// (arcades, orbites, pommettes, nez, museau, menton, paupières) et orbite creusée derrière le globe de l'œil, en
        /// amande. Femme : ovale plus fin, mâchoire et menton petits, nez fin et court à pointe relevée, yeux plus grands.</summary>
        sealed class HeadModel
        {
            public readonly bool Woman;
            public readonly float EyeX, EyeY = 0.0135f, EyeZ, AlmW, AlmUp, AlmLo, AlmTilt, MouthY, LipW;
            public const float ERX = 0.0150f, ERY = 0.0122f, ERZ = 0.0110f;
            public const float Y0 = 0.008f, Top = 0.100f, Bottom = -0.114f;
            static readonly float[] Ys = { -0.114f, -0.112f, -0.106f, -0.097f, -0.085f, -0.070f, -0.050f, -0.030f, -0.010f, 0.008f };
            static readonly float[] WW = { 0f, 0.009f, 0.021f, 0.031f, 0.041f, 0.051f, 0.060f, 0.0665f, 0.0695f, 0.0705f };
            static readonly float[] WM = { 0f, 0.010f, 0.026f, 0.040f, 0.052f, 0.061f, 0.067f, 0.071f, 0.073f, 0.073f };
            static readonly float[] FW = { 0.030f, 0.045f, 0.060f, 0.074f, 0.080f, 0.083f, 0.087f, 0.089f, 0.089f, 0.088f };
            static readonly float[] FM = { 0.030f, 0.048f, 0.064f, 0.077f, 0.082f, 0.085f, 0.088f, 0.090f, 0.090f, 0.089f };
            static readonly float[] BB = { 0.030f, 0.015f, 0.000f, -0.020f, -0.042f, -0.062f, -0.078f, -0.088f, -0.094f, -0.095f };
            static readonly float[] NoseY = { -0.040f, -0.035f, -0.031f, -0.026f, -0.018f, -0.005f, 0.010f, 0.020f, 0.030f };
            static readonly float[] NoseW = { 0f, 0.0045f, 0.0125f, 0.0200f, 0.0172f, 0.0108f, 0.0050f, 0.0026f, 0f };
            static readonly float[] NoseM = { 0f, 0.0055f, 0.0145f, 0.0230f, 0.0205f, 0.0130f, 0.0065f, 0.0036f, 0f };
            static readonly float[] NoseS = { 0.0075f, 0.0075f, 0.0072f, 0.0068f, 0.0055f, 0.0047f, 0.0046f, 0.0052f, 0.0062f };
            readonly float[] _w, _f;

            public HeadModel(bool woman)
            {
                Woman = woman;
                _w = woman ? WW : WM;
                _f = woman ? FW : FM;
                EyeX = woman ? 0.0315f : 0.0325f;
                AlmW = woman ? 0.0138f : 0.0128f;
                AlmUp = woman ? 0.0060f : 0.0050f;
                AlmLo = woman ? 0.0042f : 0.0037f;
                AlmTilt = woman ? 0.0020f : 0.0008f;
                MouthY = woman ? -0.0525f : -0.054f;
                LipW = woman ? 0.0200f : 0.0225f;
                EyeZ = BaseZ(EyeX, EyeY) - ERZ + 0.0008f;
            }

            public void Dims(float y, out float w, out float f, out float b)
            {
                int last = Ys.Length - 1;
                if (y >= Y0)
                {
                    float q = Mathf.Clamp01((y - Y0) / (Top - Y0));
                    float kk = Mathf.Sqrt(Mathf.Max(0f, 1f - q * q));
                    w = _w[last] * Mathf.Pow(kk, 0.85f);
                    f = _f[last] * Mathf.Pow(kk, 0.6f);
                    b = BB[last] * Mathf.Pow(kk, 0.8f);
                    return;
                }
                w = Curve(Ys, _w, y);
                f = Curve(Ys, _f, y);
                b = Curve(Ys, BB, y);
            }

            static float G(float x, float y, float cx, float cy, float sx, float sy)
                => Mathf.Exp(-0.5f * (Sq((x - cx) / sx) + Sq((y - cy) / sy)));

            /// <summary>Repère de l'amande de l'œil : u (−1 coin intérieur → +1 coin extérieur), dy (hauteur, inclinaison
            /// retirée), bords supérieur et inférieur de la paupière.</summary>
            public void EyeFrame(float ax, float y, out float u, out float dy, out float yU, out float yL)
            {
                u = (ax - EyeX) / AlmW;
                dy = y - EyeY - AlmTilt * u;
                float c = Mathf.Max(0f, 1f - u * u);
                yU = AlmUp * Mathf.Pow(c, 0.65f) * (1f - 0.10f * u);
                yL = -AlmLo * Mathf.Pow(c, 0.8f) * (1f + 0.10f * u);
            }

            /// <summary>Relief de la face (m, le long de +Z), symétrique en x.</summary>
            float Feat(float ax, float y)
            {
                bool w = Woman;
                float d = 0f;
                d += (w ? 0.0025f : 0.0045f) * G(ax, y, 0.030f, 0.031f, 0.018f, 0.0065f);     // arcades
                d += (w ? 0.0015f : 0.0025f) * G(ax, y, 0f, 0.028f, 0.010f, 0.008f);          // glabelle
                d -= 0.0055f * G(ax, y, EyeX, EyeY, 0.014f, 0.010f);                          // orbite
                d += (w ? 0.0034f : 0.0026f) * G(ax, y, 0.044f, -0.002f, 0.016f, 0.012f);    // pommettes hautes
                d -= (w ? 0.0012f : 0.0008f) * G(ax, y, 0.050f, -0.042f, 0.016f, 0.016f);    // creux des joues (léger)
                d -= 0.0020f * G(ax, y, 0.060f, 0.035f, 0.010f, 0.014f);                      // tempes
                d += 0.0040f * G(ax, y, 0f, MouthY + 0.002f, 0.019f, 0.015f);                 // museau (bouche)
                d -= 0.0015f * G(ax, y, LipW + 0.001f, MouthY, 0.0035f, 0.003f);              // commissures
                d -= 0.0018f * G(ax, y, 0f, -0.068f, 0.012f, 0.004f);                         // sillon sous la lèvre
                d += (w ? 0.0040f : 0.0050f) * G(ax, y, 0f, -0.090f, w ? 0.011f : 0.015f, 0.008f);   // menton
                // Nez : profil le long de la ligne médiane (arête étroite, pointe), section arrondie à support borné.
                float p = Curve(NoseY, w ? NoseW : NoseM, y);
                if (p > 0f)
                {
                    float sg = Curve(NoseY, NoseS, y) * (w ? 0.90f : 1f);
                    float q = ax / (2.2f * sg);
                    if (q < 1f) { float f = 1f - q * q; d += p * f * f; }
                }
                d += (w ? 0.0042f : 0.0060f) * G(ax, y, w ? 0.0100f : 0.0110f, -0.0300f, 0.0040f, 0.0038f);   // ailes du nez
                d -= 0.0015f * G(ax, y, 0.0145f, -0.028f, 0.002f, 0.005f);                    // sillon des ailes
                d -= 0.0020f * G(ax, y, 0.0055f, -0.0335f, 0.0025f, 0.0015f);                 // narines
                // Paupières : épaisseur au-dessus de la fente, petit creux au-dessus, paupière inférieure.
                EyeFrame(ax, y, out float u, out float dy, out float yU, out float yL);
                float win = Mathf.Clamp01((1.25f - Mathf.Abs(u)) * 4f);
                d += 0.0011f * win * Mathf.Exp(-Sq((dy - yU - 0.0018f) / 0.0016f));
                d -= 0.0008f * win * Mathf.Exp(-Sq((dy - yU - 0.0060f) / 0.0018f));
                d += 0.0006f * win * Mathf.Exp(-Sq((dy - yL + 0.0016f) / 0.0012f));
                return d;
            }

            /// <summary>Avant de la peau, sans l'orbite creusée en amande.</summary>
            public float BaseZ(float x, float y)
            {
                Dims(y, out float w, out float f, out float b);
                float zc = 0.5f * (f + b), hf = f - zc;
                float s = Mathf.Clamp(x / Mathf.Max(w, 1e-4f), -0.999f, 0.999f);
                float c = Mathf.Sqrt(1f - s * s);
                return zc + hf * c + Feat(Mathf.Abs(x), y) * SS(0f, 0.35f, c);
            }

            /// <summary>Surface avant du globe de l'œil (z) au point (|x|, y).</summary>
            public float EyeSurf(float ax, float y)
            {
                float q = 1f - Sq((ax - EyeX) / ERX) - Sq((y - EyeY) / ERY);
                return q > 0f ? EyeZ + ERZ * Mathf.Sqrt(q) : EyeZ - 0.002f;
            }

            float EyeClamp(float ax, float y, float z)
            {
                EyeFrame(ax, y, out float u, out float dy, out float yU, out float yL);
                float sd = Mathf.Max((Mathf.Abs(u) - 1f) * AlmW, Mathf.Max(dy - yU, yL - dy));
                float m = SS(0.0010f, -0.0008f, sd);
                if (m <= 0f) return z;
                float target = EyeSurf(ax, y) - 0.0010f;
                return target < z ? z + m * (target - z) : z;
            }

            /// <summary>Avant de la peau (z) au point (x, y), orbite comprise.</summary>
            public float SkinZ(float x, float y) => EyeClamp(Mathf.Abs(x), y, BaseZ(x, y));

            /// <summary>Normale de la peau (avant du visage), par différences finies.</summary>
            public Vector3 SkinNormal(float x, float y)
            {
                const float e = 0.0008f;
                float dzdx = (SkinZ(x + e, y) - SkinZ(x - e, y)) / (2f * e);
                float dzdy = (SkinZ(x, y + e) - SkinZ(x, y - e)) / (2f * e);
                return new Vector3(-dzdx, -dzdy, 1f).normalized;
            }

            /// <summary>Point de la peau sur la tranche y, à l'angle th (rad, 0 = devant, π/2 = côté +x).</summary>
            public Vector3 Point(float y, float th)
            {
                Dims(y, out float w, out float f, out float b);
                float zc = 0.5f * (f + b), hf = f - zc, hb = zc - b;
                float s = Mathf.Sin(th), c = Mathf.Cos(th);
                float x = w * s;
                float z;
                if (c >= 0f)
                {
                    z = zc + hf * c + Feat(Mathf.Abs(x), y) * SS(0f, 0.35f, c);
                    if (c > 0.3f) z = EyeClamp(Mathf.Abs(x), y, z);
                }
                else z = zc + hb * c;
                return new Vector3(x, y, z);
            }
        }

        /// <summary>Peau de la tête : grille (tranches × angles) déformée, plus fine sur la face ; couture à l'arrière.</summary>
        static void SkinGrid(MeshKit k, HeadModel h)
        {
            var rows = new List<float>();
            for (int i = 0; i <= 8; i++) rows.Add(HeadModel.Y0 + (HeadModel.Top - HeadModel.Y0) * Mathf.Sin(Mathf.Lerp(90f, 38f, i / 8f) * Mathf.Deg2Rad));
            for (float y = rows[rows.Count - 1] - 0.0031f; y > -0.0865f; y -= 0.0031f) rows.Add(y);
            foreach (float y in new[] { -0.090f, -0.095f, -0.100f, -0.104f, -0.108f, -0.111f, -0.113f, -0.114f }) rows.Add(y);
            var cols = new List<float>();
            const float fine = 1.25f;
            int nc = Mathf.CeilToInt((Mathf.PI - fine) / 0.32f);
            for (int i = 0; i < nc; i++) cols.Add(Mathf.Lerp(-Mathf.PI, -fine, i / (float)nc));
            int nf = Mathf.CeilToInt(2f * fine / 0.058f);
            for (int i = 0; i < nf; i++) cols.Add(Mathf.Lerp(-fine, fine, i / (float)nf));
            for (int i = 0; i <= nc; i++) cols.Add(Mathf.Lerp(fine, Mathf.PI, i / (float)nc));
            int R = rows.Count, C = cols.Count, start = k.V.Count;
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                    k.Add(h.Point(rows[r], cols[c]), new Vector2(c / (C - 1f), (rows[r] - HeadModel.Bottom) / (HeadModel.Top - HeadModel.Bottom)));
            for (int r = 0; r < R - 1; r++)
            {
                var axis = new Vector3(0f, 0.5f * (rows[r] + rows[r + 1]), 0.01f);
                for (int c = 0; c < C - 1; c++)
                {
                    int a = start + r * C + c, b = a + 1, d = a + C, e = d + 1;
                    OQuad(k, a, b, e, d, (k.V[a] + k.V[e]) * 0.5f - axis);
                }
            }
        }

        /// <summary>Lèvres (sous-maillage 1) : lèvre supérieure en arc de Cupidon, lèvre inférieure plus pleine, effilées aux
        /// commissures, posées sur la peau ; fente de la bouche (sous-maillage 4).</summary>
        static void LipsMesh(MeshKit k, HeadModel h)
        {
            const int n = 15;
            for (int lip = 0; lip < 2; lip++)
            {
                var c = new List<Vector3>();
                var r = new List<Vector3>();
                var u = new List<Vector3>();
                var rad = new List<Vector2>();
                for (int i = 0; i < n; i++)
                {
                    float uu = -1f + 2f * i / (n - 1f);
                    float x = uu * h.LipW;
                    float e = Mathf.Max(0f, 1f - uu * uu);
                    float ry, yc, rz;
                    if (lip == 0)
                    {
                        ry = (h.Woman ? 0.0033f : 0.0025f) * Mathf.Pow(e, 0.55f) * (1f - 0.17f * Mathf.Exp(-Sq(uu / 0.13f)))
                             * (1f + 0.12f * Mathf.Exp(-Sq((Mathf.Abs(uu) - 0.38f) / 0.16f)));
                        yc = h.MouthY + ry * 0.92f;
                        rz = (h.Woman ? 0.0032f : 0.0026f) * Mathf.Pow(e, 0.45f) + 0.0004f;
                    }
                    else
                    {
                        ry = (h.Woman ? 0.0046f : 0.0038f) * Mathf.Pow(e, 0.7f);
                        yc = h.MouthY - ry * 0.92f;
                        rz = (h.Woman ? 0.0040f : 0.0032f) * Mathf.Pow(e, 0.5f) + 0.0004f;
                    }
                    ry = Mathf.Max(ry, 0.0003f);
                    c.Add(new Vector3(x, yc, h.SkinZ(x, yc) - rz * 0.25f));
                    r.Add(Vector3.up);
                    u.Add(Vector3.forward);
                    rad.Add(new Vector2(ry, rz));
                }
                k.Sub = 1;
                Tube(k, c, r, u, rad, 8);
            }
            // Fente de la bouche : trait sombre entre les lèvres, en retrait.
            var mc = new List<Vector3>();
            var mr = new List<Vector3>();
            var mu = new List<Vector3>();
            var mrad = new List<Vector2>();
            for (int i = 0; i < 11; i++)
            {
                float uu = -0.97f + 1.94f * i / 10f;
                float x = uu * h.LipW;
                mc.Add(new Vector3(x, h.MouthY, h.SkinZ(x, h.MouthY) + 0.0014f));
                mr.Add(Vector3.up);
                mu.Add(Vector3.forward);
                mrad.Add(new Vector2(0.00045f, 0.0012f));
            }
            k.Sub = 4;
            Tube(k, mc, mr, mu, mrad, 6);
        }

        /// <summary>Sourcils (sous-maillage des cheveux) : fins et arqués pour la femme (expression assurée : tête du sourcil
        /// basse, arc aux deux tiers, queue effilée), plus droits et épais pour l'homme. Posés sur la peau.</summary>
        static void Brows(MeshKit k, HeadModel h)
        {
            float[] ts = { 0f, 0.35f, 0.68f, 1f };
            float[] ys = h.Woman ? new[] { 0.0278f, 0.0322f, 0.0346f, 0.0300f } : new[] { 0.0285f, 0.0312f, 0.0322f, 0.0298f };
            float[] hs = h.Woman ? new[] { 0.0021f, 0.0017f, 0.0013f, 0.0005f } : new[] { 0.0032f, 0.0027f, 0.0022f, 0.0009f };
            foreach (int side in new[] { -1, 1 })
            {
                var c = new List<Vector3>();
                var r = new List<Vector3>();
                var u = new List<Vector3>();
                var rad = new List<Vector2>();
                for (int i = 0; i <= 10; i++)
                {
                    float t = i / 10f;
                    float x = side * Mathf.Lerp(0.0130f, h.Woman ? 0.0515f : 0.0525f, t);
                    float y = Curve(ts, ys, t);
                    c.Add(new Vector3(x, y, h.SkinZ(x, y) + 0.0006f));
                    var n = h.SkinNormal(x, y);
                    u.Add(n);
                    r.Add(Vector3.ProjectOnPlane(Vector3.up, n).normalized);
                    rad.Add(new Vector2(Curve(ts, hs, t), 0.0007f));
                }
                Tube(k, c, r, u, rad, 6, 2.4f);
            }
        }

        /// <summary>Mèches qui encadrent le visage (devant les oreilles, jusqu'aux clavicules), en rubans épais ondulés.</summary>
        static void FaceLocks(MeshKit k, HeadModel h, bool nell)
        {
            foreach (int side in new[] { -1, 1 })
                for (int layer = 0; layer < 2; layer++)
                {
                    // Chemin de la mèche (côté +x), du dessous du casque aux clavicules.
                    Vector3[] path = layer == 0
                        ? new[] { new Vector3(0.061f, 0.062f, 0.058f), new Vector3(0.068f, 0.032f, 0.052f), new Vector3(0.071f, 0.000f, 0.045f),
                                  new Vector3(0.070f, -0.036f, 0.040f), new Vector3(0.068f, -0.075f, 0.038f), new Vector3(0.071f, -0.120f, 0.048f),
                                  new Vector3(0.083f, -0.168f, 0.064f), new Vector3(0.091f, -0.212f, 0.080f) }
                        : new[] { new Vector3(0.068f, 0.055f, 0.045f), new Vector3(0.079f, 0.025f, 0.040f), new Vector3(0.085f, -0.008f, 0.034f),
                                  new Vector3(0.083f, -0.045f, 0.030f), new Vector3(0.080f, -0.085f, 0.028f), new Vector3(0.086f, -0.128f, 0.034f),
                                  new Vector3(0.094f, -0.172f, 0.046f) };
                    if (layer == 1) continue;   // une mèche par côté (budget)
                    var c = new List<Vector3>();
                    var r = new List<Vector3>();
                    var u = new List<Vector3>();
                    var rad = new List<Vector2>();
                    int m = 12;
                    for (int i = 0; i <= m; i++)
                    {
                        float t = i / (float)m;
                        var p = SamplePath(path, t);
                        float wave = 0.0025f * Mathf.Sin(t * 7f + layer * 1.3f) * t;
                        p += new Vector3(wave, 0f, wave * 0.6f);
                        p.x *= side;
                        var tan = (SamplePath(path, Mathf.Min(1f, t + 0.02f)) - SamplePath(path, Mathf.Max(0f, t - 0.02f)));
                        tan.x *= side;
                        tan.Normalize();
                        var nrm = Vector3.ProjectOnPlane(new Vector3(side, 0f, 0.8f), tan).normalized;
                        c.Add(p);
                        u.Add(nrm);
                        r.Add(Vector3.Cross(tan, nrm).normalized);
                        float wdt = (layer == 0 ? 0.036f : 0.024f) * Mathf.Lerp(1f, 0.42f, t * t) * (t < 0.08f ? Mathf.Lerp(0.6f, 1f, t / 0.08f) : 1f);
                        float thk = (layer == 0 ? 0.0080f : 0.0065f) * Mathf.Lerp(1f, 0.35f, t);
                        rad.Add(new Vector2(wdt * 0.5f, thk * 0.5f));
                    }
                    Tube(k, c, r, u, rad, 8, 3.2f);
                }
        }

        /// <summary>Point d'un chemin (Catmull-Rom uniforme) au paramètre t ∈ [0, 1].</summary>
        static Vector3 SamplePath(Vector3[] p, float t)
        {
            int n = p.Length;
            float f = Mathf.Clamp01(t) * (n - 1);
            int i = Mathf.Min((int)f, n - 2);
            float s = f - i;
            var p0 = p[Mathf.Max(i - 1, 0)];
            var p1 = p[i];
            var p2 = p[i + 1];
            var p3 = p[Mathf.Min(i + 2, n - 1)];
            float s2 = s * s, s3 = s2 * s;
            return 0.5f * (2f * p1 + (-p0 + p2) * s + (2f * p0 - 5f * p1 + 4f * p2 - p3) * s2 + (-p0 + 3f * p1 - 3f * p2 + p3) * s3);
        }

        /// <summary>Frange de Jimena balayée sur le côté : rubans larges posés sur le front, de la raie (côté gauche) vers la
        /// tempe droite ; ils couvrent une partie du front sans descendre sur les yeux.</summary>
        static void Fringe(MeshKit k, HeadModel h, float liftScale = 1f)
        {
            var locks = new[]
            {
                new[] { new Vector2(-0.024f, 0.074f), new Vector2(0.000f, 0.063f), new Vector2(0.025f, 0.052f), new Vector2(0.046f, 0.043f), new Vector2(0.061f, 0.029f) },
                new[] { new Vector2(-0.038f, 0.078f), new Vector2(-0.008f, 0.071f), new Vector2(0.020f, 0.062f), new Vector2(0.045f, 0.053f), new Vector2(0.065f, 0.040f) },
                new[] { new Vector2(-0.012f, 0.076f), new Vector2(0.012f, 0.066f), new Vector2(0.036f, 0.055f), new Vector2(0.054f, 0.044f), new Vector2(0.063f, 0.027f) },
                new[] { new Vector2(-0.026f, 0.075f), new Vector2(-0.042f, 0.066f), new Vector2(-0.055f, 0.053f), new Vector2(-0.063f, 0.040f) },
            };
            float[] widths = { 0.026f, 0.025f, 0.020f, 0.020f };
            float[] lifts = { 0.0085f, 0.0110f, 0.0098f, 0.0080f };
            for (int l = 0; l < locks.Length; l++)
            {
                var pts = locks[l];
                var p3 = new Vector3[pts.Length];
                for (int i = 0; i < pts.Length; i++) p3[i] = new Vector3(pts[i].x, pts[i].y, 0f);
                var c = new List<Vector3>();
                var r = new List<Vector3>();
                var u = new List<Vector3>();
                var rad = new List<Vector2>();
                const int m = 11;
                for (int i = 0; i <= m; i++)
                {
                    float t = i / (float)m;
                    var q = SamplePath(p3, t);
                    var q2 = SamplePath(p3, Mathf.Min(1f, t + 0.03f)) - SamplePath(p3, Mathf.Max(0f, t - 0.03f));
                    var n = h.SkinNormal(q.x, q.y);
                    // le ruban reste au-dessus de la peau, soulevé un peu plus vers la racine (volume)
                    float lift = lifts[l] * liftScale * Mathf.Lerp(1.3f, 0.8f, t);
                    var p = new Vector3(q.x, q.y, h.SkinZ(q.x, q.y)) + n * lift;
                    var tan = Vector3.ProjectOnPlane(new Vector3(q2.x, q2.y, 0f), n).normalized;
                    c.Add(p);
                    u.Add(n);
                    r.Add(Vector3.Cross(tan, n).normalized);
                    float wdt = widths[l] * Mathf.Lerp(1f, 0.30f, t * t);
                    rad.Add(new Vector2(wdt * 0.5f, Mathf.Lerp(0.0032f, 0.0012f, t)));
                }
                Tube(k, c, r, u, rad, 6, 2.4f);
            }
        }

        /// <summary>Jugulaire (sous-maillage 4 de l'appelant) : sangle fine qui suit la mâchoire, sous le menton, d'un côté
        /// de la coque à l'autre.</summary>
        static void JawStrap(MeshKit k, HeadModel h)
        {
            float[] ths = { 86f, 80f, 71f, 58f, 42f, 22f, 0f };
            float[] ysL = { 0.012f, -0.022f, -0.054f, -0.080f, -0.097f, -0.108f, -0.1125f };
            var c = new List<Vector3>();
            var r = new List<Vector3>();
            var u = new List<Vector3>();
            var rad = new List<Vector2>();
            for (int side = -1; side <= 1; side += 2)
                for (int j = 0; j < ths.Length; j++)
                {
                    int i = side < 0 ? j : ths.Length - 1 - j;
                    if (side > 0 && i == ths.Length - 1) continue;   // point du menton déjà posé
                    float th = side * ths[i] * Mathf.Deg2Rad;
                    var p = h.Point(ysL[i], th);
                    var px = h.Point(ysL[i], th + 0.02f) - h.Point(ysL[i], th - 0.02f);
                    var py = h.Point(ysL[i] + 0.002f, th) - h.Point(ysL[i] - 0.002f, th);
                    var n = Vector3.Cross(py, px).normalized;
                    if (Vector3.Dot(n, p - new Vector3(0f, ysL[i] + 0.02f, 0.01f)) < 0f) n = -n;
                    c.Add(p + n * 0.0032f);
                    u.Add(n);
                    rad.Add(new Vector2(0.0042f, 0.0011f));
                }
            for (int i = 0; i < c.Count; i++)
            {
                var tan = (c[Mathf.Min(i + 1, c.Count - 1)] - c[Mathf.Max(i - 1, 0)]).normalized;
                r.Add(Vector3.Cross(u[i], tan).normalized);
            }
            Tube(k, c, r, u, rad, 6, 6f);
        }

        /// <summary>Deux verres ovales (écart des yeux ±0,036 m) à la hauteur y et à l'avant z.</summary>
        static void SunLenses(MeshKit k, float y, float z)
        {
            foreach (int side in new[] { -1, 1 })
                k.Ellipsoid(new Vector3(side * 0.036f, y, z), new Vector3(0.026f, 0.014f, 0.0045f), Quaternion.identity, 14, 8);
        }

        /// <summary>Yeux (v32, passe 2) : globe (blanc, sous-maillage 0) logé dans l'orbite en amande de la peau ; iris (1) et
        /// pupille (2) en calottes sur le globe ; reflet ; trait de cils supérieur (2, effilé en pointe vers l'extérieur
        /// chez la femme) et inférieur, fin. Pièce à part, enfant de la tête.</summary>
        static MeshKit EyesKit(HeadModel h)
        {
            var k = new MeshKit(3);
            var q = Quaternion.Euler(90f, 0f, 0f);   // pôle de la calotte vers l'avant (+Z)
            var er = new Vector3(HeadModel.ERY, HeadModel.ERZ, HeadModel.ERY);   // iris rond (rayon en x = rayon en y)
            foreach (int side in new[] { -1, 1 })
            {
                var ec = new Vector3(side * h.EyeX, h.EyeY, h.EyeZ);
                k.Sub = 0;
                k.Ellipsoid(ec, new Vector3(HeadModel.ERX, HeadModel.ERY, HeadModel.ERZ), Quaternion.identity, 14, 8);
                // iris et pupille : calottes à peine au-dessus du globe, regard un peu vers le bas
                var ic = ec + new Vector3(0f, -0.0004f, 0f);
                k.Sub = 1;
                k.Ellipsoid(ic, er * 1.06f, q, 16, 3, h.Woman ? 57f : 60f, 90f);
                k.Sub = 2;
                k.Ellipsoid(ic, er * 1.07f, q, 12, 2, 78f, 90f);
                k.Sub = 0;
                k.Sphere(ec + new Vector3(side * 0.0018f + 0.0022f, 0.0032f, HeadModel.ERZ + 0.0002f), 0.0010f, 6, 4);   // reflet
                // Trait de cils supérieur (au bord de la paupière), plus épais vers l'extérieur.
                var c = new List<Vector3>();
                var r = new List<Vector3>();
                var u = new List<Vector3>();
                var rad = new List<Vector2>();
                int m = 12;
                for (int i = 0; i <= m + (h.Woman ? 1 : 0); i++)
                {
                    float uu = i <= m ? Mathf.Lerp(-1.0f, 1.04f, i / (float)m) : 1.20f;
                    float ax = h.EyeX + uu * h.AlmW;
                    h.EyeFrame(ax, h.EyeY, out _, out _, out float yU, out _);
                    float y = h.EyeY + h.AlmTilt * uu + yU + 0.0005f + (i > m ? 0.0016f : 0f);
                    float z = Mathf.Max(h.SkinZ(ax, y + 0.0010f), h.EyeSurf(ax, y)) + 0.0004f;
                    c.Add(new Vector3(side * ax, y, z));
                    r.Add(Vector3.up);
                    u.Add(Vector3.forward);
                    float hh = h.Woman ? Mathf.Lerp(0.00075f, 0.00125f, SS(-0.2f, 0.9f, uu)) : 0.00055f;
                    if (i > m) hh = 0.00035f;
                    rad.Add(new Vector2(hh, 0.0007f));
                }
                k.Sub = 2;
                Tube(k, c, r, u, rad, 6);
                // Trait inférieur, très fin.
                c.Clear(); r.Clear(); u.Clear(); rad.Clear();
                for (int i = 0; i <= 9; i++)
                {
                    float uu = Mathf.Lerp(-0.80f, 0.96f, i / 9f);
                    float ax = h.EyeX + uu * h.AlmW;
                    h.EyeFrame(ax, h.EyeY, out _, out _, out _, out float yL);
                    float y = h.EyeY + h.AlmTilt * uu + yL - 0.0002f;
                    float z = Mathf.Max(h.SkinZ(ax, y - 0.0008f), h.EyeSurf(ax, y)) + 0.0003f;
                    c.Add(new Vector3(side * ax, y, z));
                    r.Add(Vector3.up);
                    u.Add(Vector3.forward);
                    rad.Add(new Vector2(0.00030f, 0.0005f));
                }
                Tube(k, c, r, u, rad, 5);
            }
            return k;
        }

        /// <summary>Longue chevelure (v32, passe 2), repère de la tête : surface moyenne d'une coque continue qui épouse le
        /// crâne (au-dessus de la calotte) puis tombe jusqu'au milieu du dos, plus large en bas. Avec un dossier de sellette,
        /// elle passe par-dessus (au lieu de le traverser) ; sinon elle reste près du dos.</summary>
        sealed class HairDrape
        {
            public const float YTop = 0.098f;
            public readonly float YBot;
            static readonly float[] Ys = { -0.39f, -0.26f, -0.17f, -0.13f, -0.105f, -0.075f, -0.04f };
            static readonly float[] Wh = { 0.122f, 0.118f, 0.110f, 0.104f, 0.096f, 0.088f, 0.0828f };
            static readonly float[] ZbRest = { -0.262f, -0.268f, -0.260f, -0.238f, -0.180f, -0.132f, -0.1062f };
            static readonly float[] DhRest = { 0.022f, 0.025f, 0.026f, 0.032f, 0.056f, 0.085f, 0.1022f };
            static readonly float[] ZbFree = { -0.136f, -0.141f, -0.140f, -0.136f, -0.130f, -0.122f, -0.1062f };
            static readonly float[] DhFree = { 0.040f, 0.044f, 0.045f, 0.050f, 0.064f, 0.085f, 0.1022f };
            static readonly float[] Am = { 86f, 89f, 90f, 92f, 97f, 106f, 115f };
            static readonly float[] Th = { 0.010f, 0.022f, 0.024f, 0.024f, 0.024f, 0.022f, 0.020f };
            readonly float[] _zb, _dh;

            public HairDrape(bool overBackrest, float yBot = -0.39f)
            {
                _zb = overBackrest ? ZbRest : ZbFree;
                _dh = overBackrest ? DhRest : DhFree;
                YBot = yBot;
            }

            /// <summary>Section horizontale à la hauteur y : demi-largeur, centre (z), demi-profondeur, demi-angle (rad), épaisseur.</summary>
            public void Section(float y, out float wh, out float zc, out float dh, out float aMax, out float th)
            {
                if (y >= -0.04f)
                {
                    float kk = Mathf.Sqrt(Mathf.Max(0f, 1f - Sq((y - ShellC.y) / ShellR.y)));
                    float o = Mathf.Lerp(0.007f, 0.014f, SS(0f, -0.04f, y));
                    wh = ShellR.x * kk + o;
                    dh = ShellR.z * kk + o;
                    zc = ShellC.z;
                    aMax = Mathf.Lerp(108f, 115f, SS(0.07f, 0f, y)) * Mathf.Deg2Rad;
                    th = Mathf.Lerp(0.012f, 0.020f, SS(0f, -0.04f, y));
                    return;
                }
                wh = Curve(Ys, Wh, y);
                dh = Curve(Ys, _dh, y);
                zc = Curve(Ys, _zb, y) + dh;
                aMax = Curve(Ys, Am, y) * Mathf.Deg2Rad;
                th = Curve(Ys, Th, y);
            }

            public float BottomAt(float a) => YBot + 0.035f * a * a;

            /// <summary>Point de la surface moyenne : a ∈ [−1, 1] (côté gauche → droit, 0 = milieu du dos), t ∈ [0, 1] (haut → pointes).</summary>
            public Vector3 Mid(float a, float t, out float th, out float zc)
            {
                float y = Mathf.Lerp(YTop, BottomAt(a), t);
                Section(y, out float wh, out zc, out float dh, out float aMax, out th);
                float an = a * aMax;
                // bords amincis ; pointes effilées
                th *= Mathf.Lerp(0.45f, 1f, SS(1f, 0.78f, Mathf.Abs(a))) * Mathf.Lerp(0.30f, 1f, SS(1f, 0.85f, t));
                return new Vector3(wh * Mathf.Sin(an), y, zc - dh * Mathf.Cos(an));
            }
        }

        /// <summary>Coque de la chevelure (nappe épaisse continue).</summary>
        static MeshKit HairVolumeKit(HairDrape d, int R, int C)
        {
            var P = new Vector3[R, C];
            var th = new float[R, C];
            var uv = new Vector2[R, C];
            var zc = new float[R, C];
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    float a = -1f + 2f * c / (C - 1f), t = r / (R - 1f);
                    P[r, c] = d.Mid(a, t, out th[r, c], out zc[r, c]);
                    uv[r, c] = new Vector2((a + 1f) * 3f, t);
                }
            var k = new MeshKit(1);
            ThickSheet(k, P, th, uv, (r, c) => new Vector3(P[r, c].x, 0f, P[r, c].z - zc[r, c]));
            return k;
        }

        /// <summary>Mèches en rubans effilés et ondulés, posées sur la coque (texture), dont les pointes dépassent un peu en
        /// bas (pointes irrégulières).</summary>
        static MeshKit HairStrandsKit(HairDrape d, int count)
        {
            var k = new MeshKit(1);
            var rng = new System.Random(3207);
            for (int s = 0; s < count; s++)
            {
                float a0 = Mathf.Lerp(-0.90f, 0.90f, (s + 0.5f) / count) + ((float)rng.NextDouble() - 0.5f) * 0.05f;
                float t0 = 0.04f + 0.14f * (float)rng.NextDouble();
                float extra = 0.010f + 0.040f * (float)rng.NextDouble();
                float w0 = 0.017f + 0.009f * (float)rng.NextDouble();
                float ph = (float)rng.NextDouble() * 6.28f;
                var c = new List<Vector3>();
                var r = new List<Vector3>();
                var u = new List<Vector3>();
                var rad = new List<Vector2>();
                const int m = 11;
                for (int i = 0; i <= m + 2; i++)
                {
                    float t = i <= m ? Mathf.Lerp(t0, 1f, i / (float)m) : 1f;
                    float a = a0 + 0.035f * Mathf.Sin(t * 8.5f + ph) * t;
                    var p = d.Mid(a, t, out float th, out float zc);
                    var pa = d.Mid(a + 0.01f, t, out _, out _) - d.Mid(a - 0.01f, t, out _, out _);
                    var pt = d.Mid(a, Mathf.Min(1f, t + 0.01f), out _, out _) - d.Mid(a, Mathf.Max(0f, t - 0.01f), out _, out _);
                    var n = Vector3.Cross(pa, pt).normalized;
                    if (Vector3.Dot(n, new Vector3(p.x, 0f, p.z - zc)) < 0f) n = -n;
                    if (i > m) p += pt.normalized * (extra * (i - m) / 2f) - n * 0.003f * (i - m);
                    c.Add(p + n * (th * 0.5f + 0.0012f));
                    u.Add(n);
                    r.Add(pa.normalized);
                    float tt = (i <= m ? (t - t0) / (1f - t0) : 1f + (i - m) * 0.5f);
                    float wdt = w0 * Mathf.Lerp(0.7f, 1f, SS(0f, 0.2f, tt)) * (tt > 0.75f ? Mathf.Lerp(1f, 0.15f, Mathf.Clamp01((tt - 0.75f) / 1.25f)) : 1f);
                    rad.Add(new Vector2(wdt * 0.5f, 0.0018f));
                }
                Tube(k, c, r, u, rad, 6, 2.6f);
            }
            return k;
        }

        /// <summary>Texture de cheveux (v32, passe 2) : fines stries claires et sombres le long des mèches (axe V). Multiplie
        /// la couleur des cheveux ; créée une fois.</summary>
        static Texture2D _hairTex;
        static Texture2D HairStreaks()
        {
            if (_hairTex != null) return _hairTex;
            const int w = 128, hgt = 16;
            var rng = new System.Random(32);
            var col = new float[w];
            for (int i = 0; i < w; i++) col[i] = 0.74f + 0.36f * (float)rng.NextDouble();
            var sm = new float[w];
            for (int i = 0; i < w; i++) sm[i] = (col[(i + w - 1) % w] + 2f * col[i] + col[(i + 1) % w]) * 0.25f;
            _hairTex = new Texture2D(w, hgt, TextureFormat.RGB24, true)
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, name = "HairStreaks",
            };
            for (int y = 0; y < hgt; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = sm[x] * (0.96f + 0.04f * Mathf.Sin(y * 0.8f + x * 0.37f));
                    _hairTex.SetPixel(x, y, new Color(v, v * 0.985f, v * 0.97f));
                }
            _hairTex.Apply(true);
            return _hairTex;
        }

        /// <summary>Lissage des normales aux coutures (v32, passe 2) : les sommets confondus (couture d'une grille, pôles)
        /// prennent la moyenne de leurs normales voisines (écart &lt; 60°, les arêtes vives des boîtes restent nettes).</summary>
        static void SmoothSeams(Mesh m)
        {
            var v = m.vertices;
            var n = m.normals;
            if (n == null || n.Length != v.Length) return;
            var map = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(v[i].x * 1e5f), Mathf.RoundToInt(v[i].y * 1e5f), Mathf.RoundToInt(v[i].z * 1e5f));
                if (!map.TryGetValue(key, out var l)) map[key] = l = new List<int>(2);
                l.Add(i);
            }
            var o = (Vector3[])n.Clone();
            const float cosMax = 0.5f;
            bool any = false;
            foreach (var l in map.Values)
            {
                if (l.Count < 2) continue;
                any = true;
                foreach (int i in l)
                {
                    var s = Vector3.zero;
                    foreach (int j in l)
                        if (Vector3.Dot(n[i], n[j]) > cosMax) s += n[j];
                    if (s.sqrMagnitude > 1e-12f) o[i] = s.normalized;
                }
            }
            if (!any) return;
            m.normals = o;
            m.RecalculateTangents();
        }

        /// <summary>Dégradé de peau (v32) : un peu plus clair au front et aux joues, plus doux vers le cou. Multiplie la couleur
        /// de la peau ; créé une fois.</summary>
        static Texture2D _skinGradient;
        static Texture2D SkinGradient()
        {
            if (_skinGradient != null) return _skinGradient;
            _skinGradient = new Texture2D(2, 64, TextureFormat.RGB24, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "SkinGradient",
            };
            for (int y = 0; y < 64; y++)
            {
                float v = Mathf.Lerp(0.90f, 1.0f, Mathf.SmoothStep(0f, 1f, y / 63f));
                var c = new Color(v, v * 0.97f, v * 0.94f);
                _skinGradient.SetPixel(0, y, c);
                _skinGradient.SetPixel(1, y, c);
            }
            _skinGradient.Apply();
            return _skinGradient;
        }

        /// <summary>Couleur des yeux (v32) : brun par défaut ; Jimena a les yeux verts. Partagée par tous les pilotes (le matériau
        /// de l'iris est partagé : la couleur vaut tout de suite pour tous).</summary>
        public static Color EyeColour = new Color(0.30f, 0.20f, 0.11f);

        /// <summary>Change la couleur des yeux de tous les pilotes.</summary>
        public static void SetEyeColour(Color c)
        {
            EyeColour = c;
            GliderMaterials.Lit("Iris", c, 0.75f).SetColor("_BaseColor", c);
        }

        /// <summary>Niveau de détail à distance (v32) : au-delà de cette distance de la caméra principale, les pièces fines de la
        /// tête (yeux, mèches de Jimena) sont masquées. Vérifié toutes les 0,5 s ; sans caméra, le pilote reste complet.</summary>
        public const float FarDetailM = 120f;
        bool _fineOn = true;
        float _lodTimer;

        void Update()
        {
            _lodTimer -= Time.deltaTime;
            if (_lodTimer > 0f) return;
            _lodTimer = 0.5f;
            var cam = Camera.main;
            bool far = cam != null && (cam.transform.position - transform.position).sqrMagnitude > FarDetailM * FarDetailM;
            _fineOn = !far;
            if (_eyes != null) _eyes.gameObject.SetActive(_fineOn);
            if (_strands != null && _strands.gameObject.activeSelf != _fineOn)
            {
                _strands.gameObject.SetActive(_fineOn);
                _flowT = float.NaN;   // rubans revenus : à replier au prochain ApplyPose
            }
        }

        /// <summary>Boîtier du vario de poignet (repère du poignet : +Y dos de la main, +Z vers la poignée) : corps et petit écran.</summary>
        static MeshKit WristVarioKit()
        {
            var k = new MeshKit(2);
            k.Sub = 0;
            k.RoundBox(new Vector3(0f, 0.044f, -0.052f), new Vector3(0.024f, 0.011f, 0.030f), Quaternion.identity, 3f);
            k.Sub = 1;
            k.RoundBox(new Vector3(0f, 0.056f, -0.052f), new Vector3(0.016f, 0.002f, 0.020f), Quaternion.identity, 1f);
            return k;
        }

        /// <summary>GPS sur la sellette, à l'avant gauche (repère sellette : origine au milieu des mousquetons).</summary>
        static MeshKit GpsKit()
        {
            var k = new MeshKit(2);
            k.Sub = 0;
            k.RoundBox(new Vector3(-0.150f, -0.112f, 0.120f), new Vector3(0.032f, 0.022f, 0.016f), Quaternion.Euler(-20f, 0f, 0f), 3f);
            k.Sub = 1;
            k.RoundBox(new Vector3(-0.150f, -0.094f, 0.136f), new Vector3(0.024f, 0.001f, 0.012f), Quaternion.Euler(-20f, 0f, 0f), 1f);
            return k;
        }

        /// <summary>Sac de secours sous la sellette, à l'arrière (v20, repère sellette) : un coffre arrondi sous l'assise, qui dépasse
        /// du dossier ; sa bande d'ouverture (sous-maillage 1, matériau de sangle).</summary>
        static MeshKit RescueBagKit()
        {
            var k = new MeshKit(2);
            k.Sub = 0;
            k.RoundBox(new Vector3(0f, -0.165f, -0.085f), new Vector3(0.115f, 0.075f, 0.085f), Quaternion.identity, 6f);
            k.Sub = 1;
            k.RoundBox(new Vector3(0f, -0.088f, -0.085f), new Vector3(0.095f, 0.002f, 0.070f), Quaternion.identity, 2f);
            return k;
        }

        /// <summary>Poignée du secours (v21, repère sellette) : une poignée rouge sortie de la veste sur la sangle avant droite, à hauteur de poitrine,
        /// reliée à la sangle de la sellette par une bande (sous-maillage 1, matériau de sangle). Visible de face.</summary>
        static MeshKit RescueHandleKit()
        {
            var k = new MeshKit(2);
            k.Sub = 0;
            k.RoundBox(new Vector3(0.115f, -0.025f, 0.225f), new Vector3(0.055f, 0.017f, 0.020f), Quaternion.identity, 4f);
            k.Sub = 1;
            var up = Vector3.up;
            k.Strap(new[] { new Vector3(0.030f, -0.025f, 0.160f), new Vector3(0.070f, -0.025f, 0.195f), new Vector3(0.100f, -0.025f, 0.215f) },
                    new[] { up, up, up }, 0.026f, 0.005f);
            return k;
        }

        /// <summary>Radio sur la bretelle gauche (repère du buste : +Y vers la tête, +Z devant).</summary>
        static MeshKit RadioKit()
        {
            var k = new MeshKit(2);
            k.Sub = 0;
            k.RoundBox(new Vector3(-0.150f, 0.340f, 0.110f), new Vector3(0.030f, 0.050f, 0.018f), Quaternion.identity, 3f);
            k.Sub = 1;
            k.Cylinder(new Vector3(-0.150f, 0.395f, 0.110f), new Vector3(-0.150f, 0.415f, 0.110f), 0.006f, 0.006f, 8);
            return k;
        }

        /// <summary>Anémomètre : mât sur la bretelle droite (repère du buste), coupelles en croix au sommet.</summary>
        static MeshKit AnemometerKit()
        {
            var k = new MeshKit(2);
            k.Sub = 0;
            k.Cylinder(new Vector3(0.150f, 0.345f, 0.110f), new Vector3(0.150f, 0.425f, 0.110f), 0.004f, 0.004f, 6);
            k.RoundBox(new Vector3(0.150f, 0.425f, 0.110f), new Vector3(0.030f, 0.004f, 0.004f), Quaternion.identity, 1f);
            k.RoundBox(new Vector3(0.150f, 0.425f, 0.110f), new Vector3(0.004f, 0.004f, 0.030f), Quaternion.identity, 1f);
            k.Sub = 1;
            k.RoundBox(new Vector3(0.150f, 0.446f, 0.110f), new Vector3(0.016f, 0.014f, 0.016f), Quaternion.identity, 4f);
            return k;
        }

        /// <summary>Gourde sur la sellette, côté droit (repère sellette : origine au milieu des mousquetons) : corps cylindrique et bouchon.</summary>
        static MeshKit FlaskKit()
        {
            var k = new MeshKit(2);
            k.Sub = 0;
            k.Cylinder(new Vector3(0.140f, -0.120f, 0.060f), new Vector3(0.140f, -0.050f, 0.060f), 0.026f, 0.026f, 10);
            k.Sub = 1;
            k.Cylinder(new Vector3(0.140f, -0.050f, 0.060f), new Vector3(0.140f, -0.036f, 0.060f), 0.014f, 0.014f, 8);
            return k;
        }

        /// <summary>Ajoute un accessoire (maillage propre) comme enfant d'une pièce du pilote, sur la même couche ; détruit avec elle.</summary>
        Transform AddAccessory(Transform parent, string name, MeshKit k, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = gameObject.layer;
            _owned.Add(go);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = SharedMesh(name, k, false);
            mr.sharedMaterials = mats;
            return go.transform;
        }

        /// <summary>Autocollant plat sur la coque : latitude (°) et longitude (rad, 0 = devant) de l'ellipsoïde, largeur et hauteur (m).</summary>
        static void Sticker(MeshKit k, int sub, Vector3 c, Vector3 r, float latDeg, float lon, float w, float h)
        {
            float lat = latDeg * Mathf.Deg2Rad;
            float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
            var p = c + new Vector3(r.x * cl * Mathf.Sin(lon), r.y * sl, r.z * cl * Mathf.Cos(lon));
            var n = new Vector3(cl * Mathf.Sin(lon) / r.x, sl / r.y, cl * Mathf.Cos(lon) / r.z).normalized;
            k.Sub = sub;
            k.Box(p + n * 0.002f, new Vector3(w, h, 0.0012f), Quaternion.LookRotation(n, Vector3.up));
        }

        // ------------------------------------------------------------------
        // v33 (lot V33-CASQUE) : casque intégral NPB Pass Pro, modèle procédural maison. Forme inspirée des casques
        // intégraux légers de descente (coque basse allongée vers l'arrière, mentonnière fine projetée, grandes
        // aérations, large ouverture des yeux pour masque ou lunettes, visière courte) ; aucun logo, nom ni motif repris.
        // Repère de la tête (+Y haut, +Z devant). Sous-maillages : 0 coque (couleur du joueur), 1 inserts et liseré noirs,
        // 2 garnissage intérieur, 3-5 autocollants (rouge, jaune, bleu), 6 logo NPB.
        // ------------------------------------------------------------------

        static readonly Vector3 FhC = new Vector3(0f, 0.012f, -0.016f);
        const float FhRx = 0.110f, FhRy = 0.113f, FhRzF = 0.124f, FhRzB = 0.138f, FhTh = 0.008f, FhChinTh = 0.009f;
        const float FhChinLon = 80f;   // demi-étendue de la mentonnière (°), ses bouts entrent dans la coque
        // Bord de la coque (latitude, °) selon la longitude (°, 0 = devant) : haut de l'ouverture des yeux, côtés de
        // l'ouverture, bas des joues, nuque.
        static readonly float[] FhRimLon = { 0f, 30f, 44f, 52f, 58f, 65f, 75f, 100f, 135f, 180f };
        static readonly float[] FhRimLat = { 21f, 20f, 13f, 2f, -18f, -38f, -46f, -45f, -36f, -33f };

        /// <summary>Surface moyenne de la coque : ellipsoïde au bas élargi (presque cylindrique sous l'équateur), plus long
        /// derrière, avec une queue basse qui s'allonge vers l'arrière.</summary>
        static Vector3 FhShell(float lon, float lat)
        {
            float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
            float clx = lat < 0f ? Mathf.Pow(cl, 0.15f) : cl;
            float clz = lat < 0f ? Mathf.Pow(cl, 0.40f) : cl;
            float cz = Mathf.Cos(lon);
            float rz = Mathf.Lerp(FhRzB, FhRzF, SS(-0.4f, 0.4f, cz));
            float tail = 0.028f * Sq(Mathf.Max(0f, -cz)) * Mathf.Exp(-Sq((lat * Mathf.Rad2Deg + 6f) / 30f));
            return FhC + new Vector3(FhRx * clx * Mathf.Sin(lon), FhRy * sl, rz * clz * cz - tail);
        }

        static Vector3 FhShellN(float lon, float lat)
        {
            const float e = 0.004f;
            var a = FhShell(lon + e, lat) - FhShell(lon - e, lat);
            var b = FhShell(lon, Mathf.Min(lat + e, Mathf.PI * 0.5f)) - FhShell(lon, lat - e);
            // dérivées mises à l'échelle (Vector3.Normalize rend zéro sous 1e-5 de norme)
            var n = Vector3.Cross(a * 100f, b * 100f);
            var rd = FhShell(lon, lat) - FhC;
            if (n.sqrMagnitude < 1e-10f) return rd.normalized;
            n.Normalize();
            return Vector3.Dot(n, rd) < 0f ? -n : n;
        }

        /// <summary>Face extérieure de la coque (paramètres longitude, latitude en rad).</summary>
        static Vector3 FhOuter(float lon, float lat) => FhShell(lon, lat) + FhShellN(lon, lat) * (FhTh * 0.5f);

        static float FhRim(float lon) => Curve(FhRimLon, FhRimLat, LonDeg(lon)) * Mathf.Deg2Rad;

        /// <summary>Surface moyenne de la mentonnière : s ∈ [−1, 1] (côté gauche → droit), t ∈ [0, 1] (bas → haut). Fine
        /// et projetée vers l'avant au centre ; ses bouts rejoignent la coque (juste sous sa face extérieure).</summary>
        static Vector3 FhChin(float s, float t)
        {
            float lon = s * FhChinLon * Mathf.Deg2Rad;
            float w = SS(1f, 0.45f, Mathf.Abs(s));
            float yBot = Mathf.Lerp(-0.072f, -0.118f, w);
            float yTop = Mathf.Lerp(-0.008f, -0.033f, w);
            float y = Mathf.Lerp(yBot, yTop, t);
            // profil incliné (le haut avance, le bas rentre sous le menton) ; arête centrale douce (pointe vers l'avant)
            float rz = 0.148f - 0.006f * Sq((y + 0.065f) / 0.045f) - 0.030f * SS(-0.080f, -0.122f, y);
            float sn = Mathf.Sin(lon);
            var chin = new Vector3(0.082f * sn, y, -0.004f + rz * Mathf.Cos(lon) - 0.014f * (Mathf.Sqrt(sn * sn + 0.012f) - 0.1095f));
            float lat = Mathf.Asin(Mathf.Clamp((y - FhC.y) / FhRy, -0.99f, 0.99f));
            var sh = FhShell(lon, lat) - FhShellN(lon, lat) * 0.003f;
            return Vector3.Lerp(sh, chin, w);
        }

        static Vector3 FhChinN(float s, float t)
        {
            const float e = 0.01f;
            var a = FhChin(s + e, t) - FhChin(s - e, t);
            var b = FhChin(s, t + e) - FhChin(s, t - e);
            var n = Vector3.Cross(a * 100f, b * 100f).normalized;
            var p = FhChin(s, t);
            return Vector3.Dot(n, p - new Vector3(0f, p.y, -0.01f)) < 0f ? -n : n;
        }

        static Vector3 FhChinOuter(float s, float t) => FhChin(s, t) + FhChinN(s, t) * (FhChinTh * 0.5f);

        /// <summary>Nappe épaisse (comme ThickSheet) avec une face extérieure, une face intérieure et des bords sur des
        /// sous-maillages distincts (coque colorée, garnissage sombre).</summary>
        static void FhSheet(MeshKit k, Vector3[,] P, float[,] th, System.Func<int, int, Vector3> refDir, bool wrapCols,
                            int outSub, int inSub, int edgeSub)
        {
            int R = P.GetLength(0), C = P.GetLength(1);
            var N = new Vector3[R, C];
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    int c0 = c - 1, c1 = c + 1;
                    if (wrapCols) { if (c0 < 0) c0 = C - 2; if (c1 > C - 1) c1 = 1; }
                    var dc = P[r, Mathf.Clamp(c1, 0, C - 1)] - P[r, Mathf.Clamp(c0, 0, C - 1)];
                    var dr = P[Mathf.Min(r + 1, R - 1), c] - P[Mathf.Max(r - 1, 0), c];
                    var n = dc.sqrMagnitude < 1e-14f || dr.sqrMagnitude < 1e-14f ? Vector3.zero : Vector3.Cross(dc.normalized, dr.normalized);
                    if (n.sqrMagnitude < 1e-6f) n = refDir(r, c);
                    n.Normalize();
                    if (Vector3.Dot(n, refDir(r, c)) < 0f) n = -n;
                    N[r, c] = n;
                }
            int o = k.V.Count;
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++) k.Add(P[r, c] + N[r, c] * (th[r, c] * 0.5f), new Vector2(c / (C - 1f), r / (R - 1f)));
            int io = k.V.Count;
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++) k.Add(P[r, c] - N[r, c] * (th[r, c] * 0.5f), new Vector2(c / (C - 1f), r / (R - 1f)));
            for (int r = 0; r < R - 1; r++)
                for (int c = 0; c < C - 1; c++)
                {
                    var n = N[r, c] + N[r + 1, c + 1];
                    int a = r * C + c, b = a + 1, d = a + C, e = d + 1;
                    k.Sub = outSub;
                    OQuad(k, o + a, o + b, o + e, o + d, n);
                    k.Sub = inSub;
                    OQuad(k, io + a, io + b, io + e, io + d, -n);
                }
            k.Sub = edgeSub;
            void Edge(int r0, int c0, int r1, int c1, int ri, int cin)
            {
                int a = r0 * C + c0, b = r1 * C + c1;
                var away = P[r0, c0] - P[ri, cin];
                if (away.sqrMagnitude < 1e-14f) return;
                OQuad(k, o + a, o + b, io + b, io + a, away);
            }
            for (int c = 0; c < C - 1; c++)
            {
                Edge(0, c, 0, c + 1, 1, c);
                if (!wrapCols) Edge(R - 1, c, R - 1, c + 1, R - 2, c);
            }
            if (!wrapCols)
                for (int r = 0; r < R - 1; r++)
                {
                    Edge(r, 0, r + 1, 0, r, 1);
                    Edge(r, C - 1, r + 1, C - 1, r, C - 2);
                }
        }

        /// <summary>Insert posé sur une surface paramétrée (aération, autocollant) : super-ellipse (demi-axes hu, hv dans
        /// l'espace des paramètres) centrée en (u0, v0), décollée de lift ; une face, tournée vers l'extérieur.</summary>
        static void FhPatch(MeshKit k, int sub, System.Func<float, float, Vector3> S, System.Func<float, float, Vector3> Nf,
                            float u0, float v0, float hu, float hv, float lift, float exp = 4f, int seg = 10)
        {
            k.Sub = sub;
            var nc = Nf(u0, v0);
            int c = k.Add(S(u0, v0) + nc * lift, new Vector2(0.5f, 0.5f));
            int start = k.V.Count;
            for (int ring = 1; ring <= 2; ring++)
            {
                float f = ring == 1 ? 0.62f : 1f;
                for (int j = 0; j < seg; j++)
                {
                    var q = MeshKit.SuperEllipse(j * Mathf.PI * 2f / seg, hu * f, hv * f, exp);
                    float u = u0 + q.x, v = v0 + q.y;
                    k.Add(S(u, v) + Nf(u, v) * lift, new Vector2(0.5f + q.x / (2f * hu), 0.5f + q.y / (2f * hv)));
                }
            }
            for (int j = 0; j < seg; j++)
            {
                int j1 = (j + 1) % seg;
                OTri(k, c, start + j, start + j1, nc);
                OQuad(k, start + j, start + j1, start + seg + j1, start + seg + j, nc);
            }
        }

        /// <summary>Liseré : jonc noir qui coiffe un bord (section aplatie : largeur wIn dans la surface, wOut le long de la
        /// normale, un peu plus que l'épaisseur).</summary>
        static void FhTrim(MeshKit k, List<Vector3> c, List<Vector3> n, float wIn, float wOut, bool closed)
        {
            int cnt = c.Count;
            var r = new List<Vector3>(cnt);
            var rad = new List<Vector2>(cnt);
            for (int i = 0; i < cnt; i++)
            {
                int ip = i - 1, inx = i + 1;
                if (closed) { if (ip < 0) ip = cnt - 2; if (inx > cnt - 1) inx = 1; }
                var tan = (c[Mathf.Clamp(inx, 0, cnt - 1)] - c[Mathf.Clamp(ip, 0, cnt - 1)]).normalized;
                r.Add(Vector3.Cross(n[i], tan).normalized);
                rad.Add(new Vector2(wIn, wOut));
            }
            Tube(k, c, r, n, rad, 4, 2.6f, !closed);
        }

        /// <summary>Casque intégral NPB Pass Pro (v33) : coque lisse et basse, queue allongée, mentonnière fine projetée,
        /// large ouverture des yeux, visière courte, liseré noir, aérations (inserts sombres) devant, dessus, derrière, aux
        /// joues et sur la mentonnière, garnissage intérieur sombre, autocollants et logo NPB. ≈ 3 800 triangles.</summary>
        static MeshKit FullHelmetKit()
        {
            var k = new MeshKit(7);
            // Coque : grille longitude × latitude, du bord (FhRim) au sommet ; couture à l'arrière.
            const int SC = 40, SR = 10;
            var P = new Vector3[SR + 1, SC + 1];
            var th = new float[SR + 1, SC + 1];
            var lons = new float[SC + 1];
            for (int c = 0; c <= SC; c++)
            {
                float lon = Mathf.PI + c * 2f * Mathf.PI / SC;
                lons[c] = lon;
                float lat0 = FhRim(lon);
                for (int r = 0; r <= SR; r++)
                {
                    float q = r / (float)SR;
                    // moitié basse : du bord à 38° ; moitié haute : rangées communes à toutes les longitudes (dessus régulier)
                    const float latMid = 38f * Mathf.Deg2Rad;
                    float lat = r == SR ? Mathf.PI * 0.5f
                              : q <= 0.5f ? Mathf.Lerp(lat0, latMid, q / 0.5f) : Mathf.Lerp(latMid, Mathf.PI * 0.5f, (q - 0.5f) / 0.5f);
                    P[r, c] = FhShell(lon, lat);
                    th[r, c] = FhTh;
                }
            }
            FhSheet(k, P, th, (r, c) => P[r, c] - FhC, true, 0, 2, 1);
            // Liseré du bord de la coque (boucle fermée : ouverture des yeux, joues, nuque).
            var rim = new List<Vector3>(SC + 1);
            var rimN = new List<Vector3>(SC + 1);
            for (int c = 0; c <= SC; c++)
            {
                float lat0 = FhRim(lons[c]);
                rim.Add(FhShell(lons[c], lat0));
                rimN.Add(FhShellN(lons[c], lat0));
            }
            k.Sub = 1;
            FhTrim(k, rim, rimN, 0.0030f, FhTh * 0.5f + 0.0012f, true);

            // Mentonnière : nappe fine, bouts noyés dans la coque ; liseré en haut (bas de l'ouverture) et en bas.
            const int CC = 20, CR = 4;
            var Q = new Vector3[CR + 1, CC + 1];
            var qt = new float[CR + 1, CC + 1];
            for (int r = 0; r <= CR; r++)
                for (int c = 0; c <= CC; c++)
                {
                    Q[r, c] = FhChin(-1f + 2f * c / CC, r / (float)CR);
                    qt[r, c] = FhChinTh;
                }
            FhSheet(k, Q, qt, (r, c) => FhChinN(-1f + 2f * c / CC, r / (float)CR), false, 0, 2, 1);
            foreach (int r in new[] { 0, CR })
            {
                var e = new List<Vector3>(CC - 1);
                var en = new List<Vector3>(CC - 1);
                for (int c = 1; c < CC; c++)
                {
                    float s = -1f + 2f * c / CC;
                    e.Add(Q[r, c]);
                    en.Add(FhChinN(s, r / (float)CR));
                }
                k.Sub = 1;
                FhTrim(k, e, en, 0.0030f, FhChinTh * 0.5f + 0.0012f, false);
            }

            // Visière courte, au-dessus de l'ouverture des yeux (dessus couleur coque, dessous noir).
            const int VN = 15, VM = 3;
            var V = new Vector3[VN, VM];
            var vt = new float[VN, VM];
            for (int j = 0; j < VN; j++)
            {
                float lon = Mathf.Lerp(-0.74f, 0.74f, j / (VN - 1f));
                float lat = FhRim(lon) + 4f * Mathf.Deg2Rad;
                var nn = FhShellN(lon, lat);
                var b = FhShell(lon, lat) + nn * (FhTh * 0.5f);
                var dir = new Vector3(Mathf.Sin(lon) * 0.85f, 0.12f, Mathf.Cos(lon)).normalized;
                float ext = 0.032f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(lon / 0.74f * Mathf.PI * 0.5f)), 0.55f);
                for (int i = 0; i < VM; i++)
                {
                    float f = i / (VM - 1f);
                    V[j, i] = b + dir * (ext * f) - nn * (0.0015f * (1f - f));
                    vt[j, i] = Mathf.Lerp(0.0050f, 0.0030f, f);
                }
            }
            FhSheet(k, V, vt, (r, c) => Vector3.up, false, 0, 1, 1);

            // Aérations (inserts sombres) sur la coque : front, dessus, arrière, joues.
            System.Func<float, float, Vector3> so = FhOuter, sn = FhShellN;
            float D = Mathf.Deg2Rad;
            const float lift = 0.0012f;
            foreach (int side in new[] { -1, 1 })
            {
                FhPatch(k, 1, so, sn, side * 13f * D, 31f * D, 6.5f * D, 2.6f * D, lift);              // fentes du front
                FhPatch(k, 1, so, sn, side * 24f * D, 58f * D, 5.5f * D, 11f * D, lift);               // fentes du dessus
                FhPatch(k, 1, so, sn, Mathf.PI + side * 25f * D, -13f * D, 14f * D, 5.5f * D, lift, 6f);   // grandes aérations arrière
                FhPatch(k, 1, so, sn, Mathf.PI + side * 11f * D, 24f * D, 2.4f * D, 10f * D, lift, 6f, 8);  // extracteurs (ailettes)
                FhPatch(k, 1, so, sn, side * 100f * D, -29f * D, 9f * D, 7f * D, lift);                // joues ouvertes (oreilles)
            }
            // Mentonnière : grande aération centrale à barrettes, deux aérations latérales.
            System.Func<float, float, Vector3> co = FhChinOuter, cn = FhChinN;
            FhPatch(k, 1, co, cn, 0f, 0.50f, 0.095f, 0.32f, lift);
            foreach (float tb in new[] { 0.40f, 0.60f })
                FhPatch(k, 0, co, cn, 0f, tb, 0.090f, 0.035f, lift * 2f, 8f, 8);
            foreach (int side in new[] { -1, 1 })
            {
                FhPatch(k, 1, co, cn, side * 0.27f, 0.55f, 0.055f, 0.27f, lift);
                // trait rouge sur le flanc de la mentonnière, sous l'ouverture des yeux
                FhPatch(k, 3, co, cn, side * 0.50f, 0.80f, 0.10f, 0.045f, lift, 6f, 8);
                // filet jaune sous le logo
                FhPatch(k, 4, so, sn, side * 90f * D, -3.5f * D, 15f * D, 1.0f * D, lift, 8f, 8);
            }
            // Extracteur central et petit écusson bleu au-dessus du bord arrière.
            FhPatch(k, 1, so, sn, Mathf.PI, 26f * D, 2.4f * D, 11f * D, lift, 6f, 8);
            FhPatch(k, 5, so, sn, Mathf.PI, -22f * D, 4f * D, 2.4f * D, lift, 6f, 8);
            // Logo NPB sur les deux côtés.
            HelmetLogo(k, 6);
            return k;
        }

        /// <summary>Logo « NPB » (v29, reposé en v33 sur la coque de l'intégral) : lettres en traits (blocs), lues dans le bon
        /// sens des deux côtés. Chaque trait : centre (x, y), demi-longueur, demi-épaisseur (m) et angle (°) dans le repère de
        /// la lettre (x vers la droite du lecteur).</summary>
        static void HelmetLogo(MeshKit k, int sub)
        {
            const float H = 0.0095f;   // demi-hauteur des lettres
            const float S = 0.9f;      // échelle horizontale
            // N centré en x = -0.024, P en 0, B en +0.024
            float[][] strokes =
            {
                new[] { -0.0315f, 0f, 0.0016f, H, 0f }, new[] { -0.0165f, 0f, 0.0016f, H, 0f }, new[] { -0.024f, 0f, 0.0122f, 0.0016f, -52f },
                new[] { -0.0065f, 0f, 0.0016f, H, 0f }, new[] { 0.0005f, H - 0.0016f, 0.0070f, 0.0016f, 0f },
                new[] { 0.0005f, 0f, 0.0070f, 0.0016f, 0f }, new[] { 0.0075f, 0.0047f, 0.0016f, 0.0047f, 0f },
                new[] { 0.0175f, 0f, 0.0016f, H, 0f }, new[] { 0.0245f, H - 0.0016f, 0.0070f, 0.0016f, 0f },
                new[] { 0.0245f, 0f, 0.0070f, 0.0016f, 0f }, new[] { 0.0245f, -H + 0.0016f, 0.0070f, 0.0016f, 0f },
                new[] { 0.0315f, 0.0047f, 0.0016f, 0.0047f, 0f }, new[] { 0.0315f, -0.0047f, 0.0016f, 0.0047f, 0f },
            };
            k.Sub = sub;
            const float lat0 = 9f * Mathf.Deg2Rad;
            foreach (float lon0 in new[] { Mathf.PI * 0.5f, -Mathf.PI * 0.5f })
                foreach (var s in strokes)
                {
                    // Droite du lecteur : vers l'avant sur le côté +x, vers l'arrière sur le côté −x (longitude décroissante).
                    float lon = lon0 - (s[0] * S) / 0.125f;
                    float lat = lat0 + s[1] / FhRy;
                    var n = FhShellN(lon, lat);
                    var p = FhShell(lon, lat) + n * (FhTh * 0.5f + 0.0011f);
                    var q = Quaternion.LookRotation(-n, Vector3.up) * Quaternion.Euler(0f, 0f, s[4]);
                    k.Box(p, new Vector3(s[2] * (s[3] > s[2] ? 1f : S), s[3], 0.0009f), q);
                }
        }

        /// <summary>Liste de n vecteurs identiques (normales de sangle).</summary>
        static List<Vector3> Same(int n, Vector3 v)
        {
            var l = new List<Vector3>(n);
            for (int i = 0; i < n; i++) l.Add(v);
            return l;
        }

        Transform BuildCockpit()
        {
            var k = new MeshKit(4);
            k.Sub = 0;
            k.RoundBox(Vector3.zero, new Vector3(0.165f, 0.052f, 0.085f), Quaternion.identity, 3.5f, 16, 8);
            k.Sub = 1;
            k.RoundBox(new Vector3(0f, 0.044f, 0f), new Vector3(0.16f, 0.012f, 0.08f), Quaternion.identity, 6f, 14, 6);
            // vario
            k.Sub = 2;
            k.RoundBox(new Vector3(0f, 0.066f, -0.005f), new Vector3(0.096f, 0.013f, 0.066f), Quaternion.identity, 7f, 20, 8);
            // écran (quad avec UV explicites, lisible depuis le pilote)
            k.Sub = 3;
            float w = 0.081f, d = 0.054f, y = 0.0797f;   // écran 3:2, agrandi (lot 3) : il se lit depuis les yeux
            var o = new Vector3(0f, y, -0.005f);
            int i0 = k.Add(o + new Vector3(-w, 0, -d), new Vector2(0, 0));
            int i1 = k.Add(o + new Vector3(w, 0, -d), new Vector2(1, 0));
            int i2 = k.Add(o + new Vector3(w, 0, d), new Vector2(1, 1));
            int i3 = k.Add(o + new Vector3(-w, 0, d), new Vector2(0, 1));
            k.Quad(i0, i3, i2, i1);
            return Part("Cockpit", k, _harn, _harnAcc, _plastic, _screen);
        }

        /// <summary>Couleurs de la veste, des gants et du casque (ou de la casquette du randonneur, teintée comme le casque).
        /// Les matériaux sont partagés par nom (GliderMaterials.Lit) : la couleur vaut pour tous les pilotes et randonneurs
        /// de la scène. Appelée avant ou après Build, avec les mêmes réglages de matière que Build.</summary>
        public static void SetGearColors(Color jacket, Color glove, Color helmet)
        {
            GliderMaterials.Lit("Jacket", jacket, 0.2f, 0f, 1, 12f, 0.7f).SetColor("_BaseColor", jacket);
            GliderMaterials.Lit("Glove", glove, 0.36f, 0f, 3, 10f, 1.4f).SetColor("_BaseColor", glove);
            GliderMaterials.Lit("Helmet", helmet, 0.7f).SetColor("_BaseColor", helmet);
            GliderMaterials.Lit("HelmetFull", helmet, 0.45f).SetColor("_BaseColor", helmet);   // v33 : casque intégral
            GliderMaterials.Lit("Cap", helmet, 0.3f, 0f, 3, 6f, 0.5f).SetColor("_BaseColor", helmet);
            RefreshFbxLooks();
            // Logo NPB (v29) : blanc sur coque sombre, bleu nuit sur coque claire
            var logo = helmet.grayscale > 0.55f ? new Color(0.10f, 0.14f, 0.22f) : new Color(0.95f, 0.95f, 0.93f);
            GliderMaterials.Lit("HelmetLogo", logo, 0.5f).SetColor("_BaseColor", logo);
        }

        /// <summary>Couleurs du pantalon, des chaussures et de la veste de marche (mêmes matériaux partagés que le pilote).</summary>
        public static void SetWearColors(Color pants, Color boot, Color softshell)
        {
            GliderMaterials.Lit("Pants", pants, 0.14f, 0f, 1, 12f, 0.7f).SetColor("_BaseColor", pants);
            GliderMaterials.Lit("PantsPatch", pants * 0.7f, 0.2f, 0f, 1, 30f, 0.6f).SetColor("_BaseColor", pants * 0.7f);
            GliderMaterials.Lit("Boot", boot, 0.25f, 0f, 3, 5f, 0.8f).SetColor("_BaseColor", boot);
            GliderMaterials.Lit("Softshell", softshell, 0.3f, 0f, 1, 12f, 0.6f).SetColor("_BaseColor", softshell);
            RefreshFbxLooks();
        }

        /// <summary>Couleur de la sellette (article de la boutique) : même matériau partagé que la sellette du pilote.</summary>
        public static void SetHarnessColor(Color harness)
        {
            GliderMaterials.Lit("Harness", harness, 0.22f, 0f, 4, 5f, 0.9f).SetColor("_BaseColor", harness);
            // Pièces lisses (coque du cocon, son carénage) : même couleur, un ton plus sombre comme à la création.
            GliderMaterials.Lit("HarnessSmooth", harness * 0.85f, 0.3f, 0f, 1, 30f, 0.5f).SetColor("_BaseColor", harness * 0.85f);
        }

        Transform BuildGlove(string name, int side, ClothingStyle style, bool fingerless = false)
        {
            // Repère main : origine au poignet, +Z vers la poignée, +Y dos de la main, paume vers −Y.
            // Sans doigts (Jimena, v32) : le gant couvre les doigts jusqu'aux phalanges médianes ; les bouts restent nus (peau, sous-maillage 3).
            var k = new MeshKit(4);
            k.Sub = 0;
            k.Cylinder(new Vector3(0, 0, -0.055f), new Vector3(0, 0, 0.012f), 0.035f, 0.032f, 14);
            if (style == ClothingStyle.GlovesLeather)
                k.Cylinder(new Vector3(0, 0, -0.105f), new Vector3(0, 0, -0.045f), 0.046f, 0.041f, 18);   // manchette de cuir
            float thick = style == ClothingStyle.GlovesThermal ? 1.3f : 1f;
            k.RoundBox(new Vector3(0f, -0.004f, 0.040f), new Vector3(0.037f * (thick > 1f ? 1.15f : 1f), 0.018f * thick, 0.040f), Quaternion.identity, 3f, 14, 8);
            float[] fx = { -0.027f, -0.009f, 0.009f, 0.027f };
            float[] fr = { 0.0078f, 0.0086f, 0.0086f, 0.0080f };
            var hc = HandGrip;
            // Un doigt : boucle autour de la poignée, de th0 à th1 (rad), dans le sous-maillage sub.
            void Finger(int f, float th0, float th1, int sub, float rs)
            {
                var c = new List<Vector3>();
                var r = new List<Vector3>();
                var u = new List<Vector3>();
                var rad = new List<Vector2>();
                const int steps = 6;
                float R = 0.025f;
                for (int i = 0; i <= steps; i++)
                {
                    float th = Mathf.Lerp(th0, th1, i / (float)steps);
                    var p = hc + new Vector3(fx[f], R * Mathf.Cos(th), R * Mathf.Sin(th));
                    var tan = new Vector3(0f, -Mathf.Sin(th), Mathf.Cos(th));
                    c.Add(p);
                    r.Add(Vector3.right);
                    u.Add(Vector3.Cross(tan, Vector3.right));
                    float rr = fr[f] * thick * rs * (i == steps ? 0.85f : 1f);
                    rad.Add(new Vector2(rr, rr * 0.92f));
                }
                k.Sub = sub;
                k.Loft(c, r, u, rad, 8);
            }
            for (int f = 0; f < 4; f++)
                Finger(f, -0.25f, fingerless ? 1.95f : 3.6f, 0, 1f);
            if (fingerless)
                for (int f = 0; f < 4; f++)
                    Finger(f, 1.95f, 3.6f, 3, 0.80f);   // bouts des doigts nus (peau)
            // pouce
            float tx = -side;
            k.Sub = 0;
            k.Loft(new[] { new Vector3(tx * 0.040f, -0.018f, 0.028f), new Vector3(tx * 0.046f, -0.042f, 0.060f), new Vector3(tx * 0.030f, -0.066f, 0.085f), new Vector3(tx * 0.012f, -0.072f, 0.098f) },
                   new[] { Vector3.right, Vector3.right, Vector3.right, Vector3.right },
                   new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                   new[] { new Vector2(0.013f, 0.013f), new Vector2(0.0115f, 0.0115f), new Vector2(0.0105f, 0.0105f), new Vector2(0.009f, 0.009f) }, 10);
            // patte velcro du poignet, renfort de phalanges
            k.Sub = 2;
            k.Strap(new[] { new Vector3(-0.04f, 0.006f, -0.030f), new Vector3(0f, 0.04f, -0.030f), new Vector3(0.04f, 0.006f, -0.030f) },
                    new[] { new Vector3(-1, 0.3f, 0), Vector3.up, new Vector3(1, 0.3f, 0) }, 0.02f, 0.004f);
            k.Sub = 0;
            k.RoundBox(new Vector3(0f, 0.016f, 0.074f), new Vector3(0.040f, 0.008f, 0.014f), Quaternion.identity, 4f, 16, 8);
            var t = Part(name, k, _glove, _toggle, _harnAcc, _skin);
            // Poignée de frein (dans le poing) : objet à part, enfant de la main, pour pouvoir la masquer (ShowBrakeHandles).
            var kh = new MeshKit(2);
            kh.Cylinder(hc + new Vector3(-0.060f, 0f, 0f), hc + new Vector3(0.060f, 0f, 0f), 0.011f, 0.011f, 14);
            kh.Sub = 1;
            kh.Sphere(hc + new Vector3(-0.062f, 0f, 0f), 0.012f, 10, 6);
            kh.Sphere(hc + new Vector3(0.062f, 0f, 0f), 0.012f, 10, 6);
            var hm = SharedMesh("Poignee", kh, false);
            var hgo = new GameObject("Poignee");
            hgo.transform.SetParent(t, false);
            hgo.layer = gameObject.layer;
            hgo.AddComponent<MeshFilter>().sharedMesh = hm;
            hgo.AddComponent<MeshRenderer>().sharedMaterials = new[] { _toggle, _harnAcc };
            return t;
        }

        Transform BuildThigh(string name, int side, ClothingStyle style)
        {
            float g = style == ClothingStyle.PantsTech ? 0.93f : style == ClothingStyle.PantsCargo ? 1.10f : 1f;
            var k = new MeshKit(3);
            k.Sub = 0;
            // v32, passe 2 : genou arrondi au bout de la cuisse (pas de boule) ; il rejoint le bout arrondi du tibia.
            var tz = new List<float> { -0.02f, 0.10f, 0.22f, 0.34f, 0.44f };
            var tr = new List<Vector2> { new Vector2(0.084f * g, 0.080f * g), new Vector2(0.085f * g, 0.080f * g), new Vector2(0.078f * g, 0.072f * g),
                                         new Vector2(0.066f * g, 0.062f * g), new Vector2(0.058f * g, 0.057f * g) };
            var to = new List<Vector2> { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero };
            RoundEnd(tz, tr, to, 0.44f, 0.058f * g, 0.057f * g, 1f, true);
            LoftZByLength(k, tz, tr, 18, to, 0.46f);
            k.Sub = 1;
            k.Torus(new Vector3(0f, 0f, 0.13f), Quaternion.identity, 0.084f * g, 0.006f, 28, 6, 0.95f);
            k.Sub = 2;
            if (style == ClothingStyle.PantsCargo)
                k.RoundBox(new Vector3(side * 0.092f, -0.02f, 0.25f), new Vector3(0.022f, 0.058f, 0.058f), Quaternion.identity, 4f);   // poche cargo
            // v32 : couture latérale du pantalon, sur la surface de la cuisse (matériau de pli, sous-maillage 2).
            k.Strap(new[] { new Vector3(side * 0.0845f, 0f, 0.04f), new Vector3(side * 0.0835f, 0f, 0.12f), new Vector3(side * 0.070f, 0f, 0.30f) },
                    new[] { new Vector3(side, 0f, 0f), new Vector3(side, 0f, 0f), new Vector3(side, 0f, 0f) }, 0.007f, 0.003f);
            if (style == ClothingStyle.PantsTech)
                k.Torus(new Vector3(0f, 0f, 0.39f), Quaternion.identity, 0.062f, 0.005f, 24, 6, 1f);                                  // bande de genou
            return Part(name, k, _pants, _web, _pantsPatch);
        }

        Transform BuildShin(string name, ClothingStyle style)
        {
            float g = style == ClothingStyle.PantsTech ? 0.93f : style == ClothingStyle.PantsCargo ? 1.10f : 1f;
            var k = new MeshKit(2);
            // v32, passe 2 : départ arrondi (genou continu avec la cuisse), plus de boule ni de rotule rapportée.
            var sz = new List<float> { 0f, 0.12f, 0.28f, 0.44f };
            var sr = new List<Vector2> { new Vector2(0.057f * g, 0.057f * g), new Vector2(0.056f * g, 0.062f * g), new Vector2(0.047f * g, 0.050f * g),
                                         new Vector2(0.044f * g, 0.046f * g) };
            var so = new List<Vector2> { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero };
            var z0 = new List<float>();
            var r0 = new List<Vector2>();
            var o0 = new List<Vector2>();
            RoundEnd(z0, r0, o0, 0f, 0.057f * g, 0.057f * g, -1f, true);
            z0.AddRange(sz); r0.AddRange(sr); o0.AddRange(so);
            LoftZByLength(k, z0, r0, 16, o0, 0.44f);
            k.Sub = 1;
            if (style == ClothingStyle.PantsCargo)
                k.RoundBox(new Vector3(0f, 0.20f, 0.060f), new Vector3(0.030f, 0.050f, 0.016f), Quaternion.identity, 3f);             // poche de mollet
            if (style == ClothingStyle.PantsTech)
                k.LoftZ(new[] { 0.01f, 0.05f, 0.09f }, new[] { new Vector2(0.0595f * g, 0.0600f * g), new Vector2(0.0600f * g, 0.0640f * g), new Vector2(0.0590f * g, 0.0640f * g) }, 18); // panneau de genou
            return Part(name, k, _pants, _pantsPatch);
        }

        Transform BuildBoot(string name, ClothingStyle style) => Part(name, BootKit(style), _boot, _rubber, _web, _sole, _metal);

        /// <summary>Chaussure (repère pied : origine à la cheville, +Z vers la pointe) : 0 tige, 1 caoutchouc, 2 lacets, 3 col, 4 crochets. Portée aussi par les
        /// personnages (NpcFigures).</summary>
        internal static MeshKit BootKit(ClothingStyle style)
        {
            // Repère pied : origine à la cheville, +Z vers la pointe, +Y vers le tibia.
            // Formes : basses (tige à la cheville, baskets), montantes (départ), randonnée (tige haute, plus large).
            bool low = style == ClothingStyle.ShoesLow, hike = style == ClothingStyle.ShoesHike, ankleBoot = style == ClothingStyle.ShoesAnkle;
            float top = low ? 0.05f : hike ? 0.165f : ankleBoot ? 0.095f : 0.135f, wide = hike ? 1.12f : ankleBoot ? 1.04f : 1f;
            var k = new MeshKit(5);
            k.Sub = 0;
            k.Cylinder(new Vector3(0f, -0.03f, -0.005f), new Vector3(0f, top, 0f), 0.056f * wide, 0.051f * wide, 14);
            float[] z = { -0.075f, -0.03f, 0.04f, 0.10f, 0.16f, 0.20f, 0.218f };
            float[] yc = { -0.038f, -0.032f, -0.044f, -0.056f, -0.064f, -0.068f, -0.070f };
            float[] hw = { 0.042f, 0.047f, 0.050f, 0.050f, 0.045f, 0.034f, 0.020f };
            float[] hh = { 0.048f, 0.058f, 0.047f, 0.034f, 0.025f, 0.018f, 0.010f };
            var rad = new Vector2[z.Length];
            var off = new Vector2[z.Length];
            for (int i = 0; i < z.Length; i++)
            {
                rad[i] = new Vector2(hw[i], hh[i]);
                off[i] = new Vector2(0f, yc[i]);
            }
            k.LoftZ(z, rad, 16, 2.4f, off);
            // semelle crantée
            k.Sub = 1;
            k.LoftZ(new[] { -0.082f, -0.04f, 0.10f, 0.20f, 0.228f },
                    new[] { new Vector2(0.046f, 0.011f), new Vector2(0.049f, 0.012f), new Vector2(0.053f, 0.012f), new Vector2(0.046f, 0.012f), new Vector2(0.026f, 0.010f) }, 16, 5f,
                    new[] { new Vector2(0, -0.084f), new Vector2(0, -0.084f), new Vector2(0, -0.090f), new Vector2(0, -0.088f), new Vector2(0, -0.082f) });
            // lacets (basses : deux croisés ; sinon quatre et trois crochets)
            k.Sub = 2;
            float[] lz = { -0.005f, 0.025f, 0.055f, 0.085f };
            float[] ly = { 0.024f, 0.012f, 0.002f, -0.012f };
            int nl = low ? 2 : lz.Length;
            for (int i = 0; i < nl; i++)
                k.Box(new Vector3(0f, ly[i], lz[i]), new Vector3(0.026f, 0.003f, 0.004f), Quaternion.Euler(-25f, 0f, 0f));
            if (!low)
                for (int i = 0; i < 3; i++)
                    k.Box(new Vector3(0f, 0.05f + i * 0.03f, 0.052f), new Vector3(0.024f, 0.004f, 0.003f), Quaternion.identity);
            // pare-pierre caoutchouc (pointe), contrefort de talon, col rembourré, crochets de laçage
            k.Sub = 1;
            k.LoftZ(new[] { 0.10f, 0.16f, 0.205f, 0.222f }, new[] { new Vector2(0.052f, 0.018f), new Vector2(0.047f, 0.019f), new Vector2(0.036f, 0.016f), new Vector2(0.022f, 0.011f) }, 16, 2.4f,
                    new[] { new Vector2(0, -0.071f), new Vector2(0, -0.074f), new Vector2(0, -0.074f), new Vector2(0, -0.072f) });
            k.Ellipsoid(new Vector3(0f, -0.052f, -0.068f), new Vector3(0.045f, 0.030f, 0.022f), Quaternion.identity, 12, 6);
            k.Sub = 3;
            k.Torus(new Vector3(0f, top - 0.003f, 0f), Quaternion.Euler(90f, 0f, 0f), 0.051f * wide, 0.011f, 18, 6, 1f);
            k.Sub = 4;
            foreach (int sd in new[] { -1, 1 })
                for (int i = 0; i < (low ? 0 : 3); i++)
                    k.Sphere(new Vector3(sd * 0.026f, 0.05f + i * 0.03f, 0.05f), 0.0045f, 8, 5);
            return k;
        }

        /// <summary>Veste de marche (calque sur le buste) : coupe-vent mince, softshell à coutures, doudoune matelassée.
        /// Même calage que le buste (ApplyPose), légèrement plus ample ; visible en vol comme à pied.</summary>
        Transform BuildSoftshell(ClothingStyle style)
        {
            float grow = style == ClothingStyle.SoftDown ? 0.034f : style == ClothingStyle.SoftShell ? 0.016f : 0.010f;
            if (_fbx != null && _fbx.HasTorso) grow += 0.022f;   // corps FBX : le buste du modèle n'est pas une ellipse parfaite : la coque l'enveloppe franchement (plus de plaques qui affleurent)
            var k = new MeshKit(2);
            var c = new List<Vector3>();
            var r = new List<Vector3>();
            var u = new List<Vector3>();
            var rad = new List<Vector2>();
            bool fb = _fbx != null && _fbx.HasTorso;
            for (int i = 0; i < (fb ? 7 : 6); i++)
            {
                float y = i < 6 ? TorsoSec[i, 0] : Mathf.Min(0.53f, _fbx.ShoulderTopY - 0.06f);   // corps FBX : une section de plus jusqu'au bas des épaules
                if (fb)
                {
                    // Corps FBX : sections de la surface mesurée du buste (ellipse centrée entre le devant et le derrière).
                    _fbx.TorsoAt(y, out float fr, out float bk, out float half);
                    c.Add(new Vector3(0f, y, 0.5f * (fr - bk)));
                    r.Add(Vector3.right);
                    u.Add(Vector3.back);
                    rad.Add(new Vector2(half + grow, 0.5f * (fr + bk) + grow));
                    continue;
                }
                c.Add(new Vector3(0f, TorsoSec[i, 0], TorsoSec[i, 3]));
                r.Add(Vector3.right);
                u.Add(Vector3.back);
                rad.Add(new Vector2(TorsoSec[i, 1] + grow, TorsoSec[i, 2] + grow));
            }
            k.Sub = 0;
            k.Loft(c, r, u, rad, 24, 2.6f);
            k.Sub = 1;
            if (style == ClothingStyle.SoftWindbreaker)
                k.Strap(new[] { new Vector3(0f, 0.00f, 0.13f + grow), new Vector3(0f, 0.25f, 0.13f + grow), new Vector3(0f, 0.46f, 0.11f + grow) },
                        new[] { Vector3.forward, Vector3.forward, Vector3.forward }, 0.010f, 0.004f);             // fermeture éclair
            if (style == ClothingStyle.SoftShell)
                foreach (int side in new[] { -1, 1 })
                    k.Strap(new[] { new Vector3(side * 0.10f, 0.02f, 0.14f + grow), new Vector3(side * 0.10f, 0.45f, 0.12f + grow) },
                            new[] { Vector3.forward, Vector3.forward }, 0.008f, 0.003f);                           // coutures
            if (style == ClothingStyle.SoftDown)
                for (int i = 0; i < 4; i++)
                    k.Torus(new Vector3(0f, 0.10f + i * 0.10f, 0.004f), Quaternion.Euler(90f, 0f, 0f), 0.160f + grow * 0.6f, 0.012f, 40, 6, 0.8f);   // matelassage
            return Part("Softshell", k, _softMat, _web);
        }

        Transform BuildBar()
        {
            var k = new MeshKit(2);
            k.Sub = 0;
            k.Cylinder(new Vector3(0, 0, -0.19f), new Vector3(0, 0, 0.19f), 0.011f, 0.011f, 12);
            k.Sub = 1;
            k.Sphere(new Vector3(0, 0, -0.195f), 0.016f, 12, 8);
            k.Sphere(new Vector3(0, 0, 0.195f), 0.016f, 12, 8);
            return Part("Speedbar", k, _plastic, _harnAcc);
        }

        // ------------------------------------------------------------------
        // Pose
        // ------------------------------------------------------------------

        /// <summary>Barreau d'accélérateur au sol (debout), devant les pieds, hors des jambes : le bout de la drisse.</summary>
        static Vector3 BarEndStanding(int side) => new Vector3(side * 0.26f, FeetLocalY + 0.01f, 0.22f);

        /// <summary>Coude : parmi les positions possibles (cercle autour de l'axe épaule → poignet), celle qui laisse
        /// le bras le plus loin des élévateurs et des freins, en gardant le coude vers l'extérieur et l'arrière (pref).</summary>
        Vector3 SolveElbow(Vector3 shoulder, Vector3 target, Vector3 pref, out Vector3 wrist, out float score)
        {
            var d = target - shoulder;
            var dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            var pu = Vector3.ProjectOnPlane(pref, dir);
            if (pu.sqrMagnitude < 1e-8f) pu = Vector3.ProjectOnPlane(Vector3.back, dir);
            pu = pu.normalized;
            var pv = Vector3.Cross(dir, pu);
            float bestTheta = 0f, bestScore = float.NegativeInfinity;
            for (int k = 0; k < 24; k++)
            {
                float s = ElbowScore(shoulder, target, pu, pv, k * 15f, out _, out _);
                if (s > bestScore) { bestScore = s; bestTheta = k * 15f; }
            }
            for (float step = 7.5f; step > 1.9f; step *= 0.5f)
            {
                float lo = bestTheta - step, hi = bestTheta + step;
                float sLo = ElbowScore(shoulder, target, pu, pv, lo, out _, out _);
                float sHi = ElbowScore(shoulder, target, pu, pv, hi, out _, out _);
                if (sLo > bestScore) { bestScore = sLo; bestTheta = lo; }
                if (sHi > bestScore) { bestScore = sHi; bestTheta = hi; }
            }
            score = ElbowScore(shoulder, target, pu, pv, bestTheta, out var elbow, out wrist);
            return elbow;
        }

        float ElbowScore(Vector3 shoulder, Vector3 target, Vector3 pu, Vector3 pv, float theta, out Vector3 elbow, out Vector3 wrist)
        {
            float rad = theta * Mathf.Deg2Rad;
            var pole = pu * Mathf.Cos(rad) + pv * Mathf.Sin(rad);
            elbow = SolveIK(shoulder, target, UpperArm, Forearm, pole, out wrist);
            float clear = Mathf.Min(Clearance(shoulder, elbow, UpperArmR), Clearance(elbow, wrist, ForearmR));
            return clear + _elbowPrefW * Mathf.Cos(rad);   // à égalité, le coude reste du côté de la préférence
        }

        /// <summary>Marge (m) entre un segment de membre (rayon r) et les obstacles libres (surface à surface).</summary>
        float Clearance(Vector3 a, Vector3 b, float r)
        {
            float best = float.MaxValue;
            var list = _obstArm;
            for (int i = 0; i < list.Count; i++) { var s = list[i]; best = Mathf.Min(best, SegDist(a, b, s.A, s.B) - r - s.R); }
            return best;
        }

        /// <summary>Ajoute a–b aux obstacles (rayon radius), sauf les tronçons à moins de HoldRadius d'un point de prise
        /// (tenus dans la main) ou de CarabExempt d'un mousqueton (attache).</summary>
        void AddHeld(Vector3 a, Vector3 b, float radius, Vector3[] holds, Vector3[] carabs)
        {
            var d = b - a;
            float len2 = d.sqrMagnitude;
            _ex.Clear();
            var ex = _ex;
            int n = holds.Length + carabs.Length;
            for (int k = 0; k < n; k++)
            {
                bool hold = k < holds.Length;
                var g = hold ? holds[k] : carabs[k - holds.Length];
                float rr = hold ? HoldRadius : CarabExempt;
                var f = a - g;
                float c = f.sqrMagnitude - rr * rr;
                if (len2 < 1e-12f)
                {
                    if (c < 0f) ex.Add((0f, 1f));
                    continue;
                }
                float bq = 2f * Vector3.Dot(f, d);
                float disc = bq * bq - 4f * len2 * c;
                if (disc <= 0f) continue;
                float sq = Mathf.Sqrt(disc);
                float t1 = Mathf.Clamp01((-bq - sq) / (2f * len2)), t2 = Mathf.Clamp01((-bq + sq) / (2f * len2));
                if (t2 > t1) ex.Add((t1, t2));
            }
            for (int a1 = 1; a1 < ex.Count; a1++)   // tri par insertion (listes de 1 à 6 éléments) : ni délégué ni allocation
            {
                var key = ex[a1];
                int b1 = a1 - 1;
                while (b1 >= 0 && ex[b1].s > key.s) { ex[b1 + 1] = ex[b1]; b1--; }
                ex[b1 + 1] = key;
            }
            float cur = 0f;
            foreach (var (s, e) in ex)
            {
                if (s > cur) _obst.Add(new Seg2 { A = a + d * cur, B = a + d * s, R = radius });
                cur = Mathf.Max(cur, e);
            }
            if (cur < 1f) _obst.Add(new Seg2 { A = a + d * cur, B = b, R = radius });
        }

        /// <summary>Distance entre deux segments (Ericson, « Real-Time Collision Detection »).</summary>
        static float SegDist(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            const float eps = 1e-9f;
            if (a <= eps && e <= eps) return Vector3.Distance(p1, p2);
            if (a <= eps) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= eps) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > eps ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
        }

        struct Seg2 { public Vector3 A, B; public float R; }

        struct ArmTarget
        {
            public int Side;
            public Vector3 Carab, RiserDir, Pulley, Grip, Wrist, Shoulder, Outward;
            public Quaternion QHand;
            public bool Gonflage;
        }

        static Vector3 SolveIK(Vector3 a, Vector3 target, float l1, float l2, Vector3 pole, out Vector3 end)
        {
            var d = target - a;
            float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
            var dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            end = a + dir * dist;
            float x = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            var pn = Vector3.ProjectOnPlane(pole, dir);
            pn = pn.sqrMagnitude > 1e-8f ? pn.normalized : Vector3.Cross(dir, Vector3.right).normalized;
            return a + dir * x + pn * h;
        }

        static void Place(Transform t, Vector3 from, Vector3 to, Vector3 upHint)
        {
            t.localPosition = from;
            var f = to - from;
            t.localRotation = f.sqrMagnitude > 1e-10f ? Quaternion.LookRotation(f, upHint) : Quaternion.identity;
        }

        /// <summary>Applique les commandes. riserDir* : direction mousqueton → voile (repère parent).</summary>
        /// <summary>Hauteur du sol dans le repère pilote (pieds posés, voile étalée) : −0,95 m.</summary>
        public const float FeetLocalY = -0.95f;

        /// <summary>Niveau de détail par la distance (en jeu seulement) : un pilote lointain (concurrent, joueur en ligne, randonneur) recalcule sa pose
        /// une image sur 2 (&gt; 40 m), 4 (&gt; 120 m) ou 8 (&gt; 300 m) ; le pilote du joueur, près de la caméra, est toujours à pleine fréquence.</summary>
        public bool AutoLod = true;
        int _lodCount, _lodStride = 1;
        float _lodNext;
        Camera _lodCam;

        bool LodSkip()
        {
            if (!AutoLod || !Application.isPlaying) return false;
            if (Time.unscaledTime >= _lodNext)
            {
                _lodNext = Time.unscaledTime + 0.25f;
                if (_lodCam == null || !_lodCam.isActiveAndEnabled) _lodCam = Camera.main;
                if (_lodCam == null) _lodStride = 1;
                else
                {
                    float d2 = (_lodCam.transform.position - transform.position).sqrMagnitude;
                    _lodStride = d2 > 300f * 300f ? 8 : d2 > 120f * 120f ? 4 : d2 > 40f * 40f ? 2 : 1;
                }
            }
            if (_lodStride <= 1) { _lodCount = 0; return false; }
            return ++_lodCount % _lodStride != 0;
        }

        public void ApplyPose(GliderPose pose, Vector3 riserDirL, Vector3 riserDirR)
        {
            if (LodSkip()) return;
            if (_fbx != null && _looksSeen != _looksStamp) { _looksSeen = _looksStamp; _fbx.SetLook(FbxLook()); }
            float ws = pose.Standing ? 0f : Mathf.Clamp(pose.WeightShift, -1f, 1f);
            float sb = pose.Standing ? 0f : Mathf.Clamp01(pose.Speedbar);
            float dissym = pose.Standing ? 0f : Mathf.Clamp01(pose.BrakeRight) - Mathf.Clamp01(pose.BrakeLeft);   // virage aux freins (jambes)
            var qH = Quaternion.Euler(0f, 0f, -ws * HarnessRollDeg) * Quaternion.Euler(-sb * ReclineSpeedbarDeg, 0f, 0f);
            var mid = (_carabL0 + _carabR0) * 0.5f;
            HarnessRotation = qH;
            CarabinerLeft = mid + qH * (_carabL0 - mid);
            CarabinerRight = mid + qH * (_carabR0 - mid);
            // Debout (pilote de la simulation) : hanches à la hauteur du CoM (pieds au sol à −0,95 m), et non 15 cm
            // sous les mousquetons (les pieds flottaient à 35 cm). Le randonneur garde sa hauteur (HikerView).
            float hipDrop = pose.Standing && !Hiker ? mid.y : SeatBelowCarab;
            var hipC = mid + qH * new Vector3(0f, -hipDrop, pose.Standing ? 0f : 0.05f);
            // Agenouillé (étalage / rangement) : hanches à 50 cm du sol, buste penché vers la voile.
            float kn = Mathf.Clamp01(pose.Kneel);
            var hipStand = hipC;
            hipC = Vector3.Lerp(hipC, mid + new Vector3(0f, -0.87f, 0.02f), kn);
            // v33 : à genoux, la sellette (sangles, mousquetons, élévateurs) descend avec le bassin, au lieu de rester à
            // hauteur de tête au-dessus du pilote agenouillé.
            var kneelShift = hipC - hipStand;
            if (kn > 0f)
            {
                CarabinerLeft += kneelShift;
                CarabinerRight += kneelShift;
            }
            // Marche / course au sol : pilote debout, ni agenouillé, ni couché, ni rangé.
            bool walking = pose.Standing && !Hiker && !pose.Lying && pose.LyingFraction <= 0f && !pose.WingPacked && !pose.Stowing && kn <= 0f;
            // Mains sur les élévateurs A seulement en mouvement (à l'arrêt, elles restent devant le bassin).
            bool moving = walking && GaitSpeed > 0.3f && !FirstPersonBody;   // vue 1re personne : mains aux commandes, visibles, même en courant
            float amp = walking ? Mathf.Clamp01(GaitSpeed) : 0f;                 // pleine amplitude dès 1 m/s
            float run = walking ? Mathf.Clamp01((GaitSpeed - 2f) / 2f) : 0f;    // 0 = pas, 1 = course (≥ 4 m/s)
            float ph = GaitPhase;
            // Relevé (couché → debout, LyingFraction 1 → 0) : les jambes se replient au milieu du mouvement.
            float rise = pose.Standing && !pose.Lying && pose.LyingFraction > 0f && pose.LyingFraction < 1f
                ? Mathf.Sin(Mathf.PI * pose.LyingFraction) : 0f;
            if (walking) hipC += Vector3.up * (0.018f * amp * Mathf.Cos(2f * ph));   // rebond du bassin à chaque pas
            float strideNow = amp * (0.07f + 0.15f * run);
            ReadFeet(walking, strideNow * Mathf.Sin(ph), strideNow * Mathf.Sin(ph + Mathf.PI));
            // Pente : le bassin descend jusqu'à ce que le pied le plus bas touche ; l'autre jambe plie.
            hipC += Vector3.up * Mathf.Min(0f, Mathf.Min(_footDy[0], _footDy[1]));
            HipLocal = hipC;
            float runLean = amp * (4f + 11f * run);                              // buste penché vers l'avant (°)
            float recline = Mathf.Lerp(pose.Standing ? 4f : ReclineDeg + sb * 8f, -12f, kn);
            float reclineSeat = recline;   // l'assise garde l'inclinaison de la pose : seul le buste s'allonge en vue 1re personne
            // Vue 1re personne : buste plus allongé, comme un vrai pilote en vol (tête derrière les élévateurs, poitrine sous le regard).
            if (FirstPersonBody && !pose.Standing && !pose.Lying && kn <= 0f) recline += FpReclineDeg * (1f - 0.35f * sb) - 8f * sb;   // accélérateur : la sellette bascule déjà (ReclineSpeedbarDeg)
            if (walking) recline = -runLean;
            // Ondulation lente du buste en vol (±1,2°, période 8 s) : casse la raideur robotique (proposition v9).
            if (!pose.Standing && !pose.Lying && kn <= 0f) recline += 1.2f * Mathf.Sin(PoseTime * 0.8f);
            var qBack = qH * Quaternion.Euler(-recline, 0f, 0f);
            float lean = float.IsNaN(pose.TorsoLeanDeg) || pose.TorsoLeanDeg == 0f ? ws * LeanDeg : pose.TorsoLeanDeg;
            if (pose.Standing) lean = walking ? amp * 2f * Mathf.Sin(2f * ph) : 0f;   // roulis de la foulée
            // Corps FBX : épaules et bras plus épais que les capsules de réglage : le buste penche moins (0,55) pour que l'épaule intérieure ne rentre pas dans l'élévateur ; la caméra garde l'inclinaison d'origine.
            var qTorso = qBack * Quaternion.Euler(0f, 0f, -lean * (_fbx != null && !pose.Standing ? FbxLeanScale : 1f));
            var right = qH * Vector3.right;
            var fwd = qH * Vector3.forward;
            var up = qH * Vector3.up;

            _harness.localPosition = mid + (kn > 0f ? kneelShift : Vector3.zero);
            _harness.localRotation = qH;
            _back.localPosition = hipC;
            _back.localRotation = qBack;
            _torso.localPosition = hipC;
            _torso.localRotation = qTorso;
            SyncFirstPersonBody();
            if (_softshell != null)
            {
                _softshell.localPosition = hipC;
                _softshell.localRotation = qTorso;
            }
            _backrest.localPosition = hipC;
            _backrest.localRotation = qBack;
            _kneel = kn;
            PlaceWornHarness(pose.Standing, hipC, FirstPersonBody && !pose.Standing ? qH * Quaternion.Euler(-reclineSeat, 0f, 0f) : qBack, qH, mid + (kn > 0f ? kneelShift : Vector3.zero));
            _collar.localPosition = hipC + qTorso * new Vector3(0f, 0.50f, -0.004f);
            _collar.localRotation = qTorso * Quaternion.Euler(-90f, 0f, 0f);
            // v32 : sellette de course, cockpit enfoncé dans la pointe du carénage (intégré à la coque).
            float cockpitY = _raceShell ? 0.10f : 0.13f;
            _cockpit.localPosition = hipC + qH * new Vector3(0f, cockpitY + sb * 0.02f, 0.31f);
            _cockpit.localRotation = qH * Quaternion.Euler(-22f - sb * 8f, 0f, 0f);
            // Vue 1re personne : cockpit plus petit, posé sur les cuisses et tourné vers les yeux (le vario se lit, les cuisses se voient de chaque côté).
            bool fpCockpit = FirstPersonBody && !_raceShell && !pose.Standing;
            _cockpit.localScale = Vector3.one * (fpCockpit ? 0.62f : 1f);
            if (fpCockpit)
            {
                _cockpit.localPosition = hipC + qH * new Vector3(0f, 0.175f, 0.17f);
                _cockpit.localRotation = qH * Quaternion.Euler(-34f, 0f, 0f);
            }
            CockpitLeft = _cockpit.localPosition + _cockpit.localRotation * new Vector3(-0.15f, 0.03f, -0.07f);
            CockpitRight = _cockpit.localPosition + _cockpit.localRotation * new Vector3(0.15f, 0.03f, -0.07f);
            // Debout, le cockpit est masqué : la sangle qui le rejoint part de l'arrière de la sellette, hors des bras.
            if (pose.Standing && !Hiker)
            {
                CockpitLeft = mid + qH * new Vector3(-0.14f, -0.22f, -0.10f);
                CockpitRight = mid + qH * new Vector3(0.14f, -0.22f, -0.10f);
            }
            // Debout (au sol, tenue, randonneur) : le cockpit, les flancs du dossier et le barreau d'accélérateur
            // sont des pièces de la position assise ; debout, ils flotteraient à côté des hanches et des cuisses.
            // v25 : la coque et le dossier de la sellette se voient aussi debout (au sol, pendant l'étalage, la course, le
            // posé, dans l'aperçu « Pilote entier ») et à pied (randonneur qui la porte) ; seuls les flancs, le cockpit,
            // le barreau et les cuisses restent des pièces assises.
            bool shell = !Hiker || ShowHarnessOnFoot;
            // v33 : tout début d'étalage / toute fin de pliage (Stow > 0,94) : la sellette classique est encore dans le sac porté
            // (PlaceGroundBag) ; elle n'apparaît qu'une fois le sac posé.
            if (_groundBag != null && pose.Stowing && pose.Stow > BagOnlyStow) shell = false;
            _cockpit.gameObject.SetActive(!Hiker && !pose.Standing);
            // v33 : debout, la sellette de course montre aussi son dos (protection dorsale) au-dessus de la queue qui pend.
            _backrest.gameObject.SetActive(shell && (_backrestOn || (_raceShell && pose.Standing)));
            _backSides.gameObject.SetActive(!pose.Standing && _sidesOn);
            _back.gameObject.SetActive(shell);
            if (_backDos != null) _backDos.gameObject.SetActive(shell);
            if (_tail != null) _tail.gameObject.SetActive(shell);
            if (_seatAcc != null && _seatAcc.gameObject.activeSelf != shell) _seatAcc.gameObject.SetActive(shell);
            // À pied (randonneur), la sellette est dans le sac (classique) ou EST le sac (légère) : ni sangles ni mousquetons.
            if (_harness.gameObject.activeSelf != shell) _harness.gameObject.SetActive(shell);
            if (_groundBag != null)
            {
                bool bagOn = pose.Stowing && !Hiker;
                if (_groundBag.gameObject.activeSelf != bagOn) _groundBag.gameObject.SetActive(bagOn);
                if (bagOn) PlaceGroundBag(Mathf.Clamp01(pose.Stow), kn, hipC, qBack);
            }
            _bar.gameObject.SetActive(!pose.Standing);
            // Carénage des jambes (cocon, v23) : dans le repère de la sellette, au niveau des cuisses assises ; seulement assis
            // (pas debout, pas agenouillé, pas randonneur).
            if (_legs != null)
            {
                _legs.localPosition = hipC;
                _legs.localRotation = qH;
                _legs.gameObject.SetActive(!Hiker && !pose.Standing && kn <= 0f);
            }

            // Tête : compense une part du roulis / tangage du buste, puis regard libre.
            var qHeadBase = Quaternion.Slerp(qTorso, Quaternion.identity, HeadStabilize);
            var qHead = qHeadBase * Quaternion.Euler(0f, pose.LookYaw, 0f) * Quaternion.Euler(-pose.LookPitch, 0f, 0f);
            Vector3 neck, headC, headBone = default;
            if (_fbx != null)
            {
                // Corps FBX : bassin, colonne et tête posés sur le squelette du modèle ; la tête procédurale (casque, lunettes) se cale sur son visage.
                _fbx.PoseUpper(hipC, qH, qTorso, qHead, pose.Standing ? 0f : ws, FirstPersonBody && !(pose.HoldRisers || moving) && kn <= 0f ? FpShoulderBack : Vector3.zero);
                headBone = _fbx.HeadBone;
                neck = headBone;
                headC = headBone + qHead * _fbx.HeadAttach;
            }
            else
            {
                neck = hipC + qTorso * new Vector3(0f, 0.585f + NeckLift, 0f);
                headC = neck + qHead * new Vector3(0f, 0.105f, 0.008f);
            }
            _head.localPosition = headC;
            _head.localRotation = qHead;
            if (_volMesh != null)
            {
                // v32, passe 2 : chevelure pliée vers l'arrière par le vent en vol (≈ 22°, léger flottement), un peu en marche,
                // pendante à l'arrêt. Le haut (sur le crâne, sous le casque) ne bouge pas.
                float bend = 0f;
                if (!pose.Standing && !pose.Lying) bend = 22f + 2.5f * Mathf.Sin(Time.time * 4.1f);
                else if (walking) bend = amp * (5f + 6f * run) + 2f * amp * Mathf.Sin(2f * ph);
                BendHair(bend);
            }
            // Caméra 1re personne : même tête, mais n'emporte qu'une part du déport du buste
            // (sinon la tête « colle » à l'élévateur intérieur en virage) ; roulis de la sellette conservé.
            var qTorsoCam = qBack * Quaternion.Euler(0f, 0f, -lean * CameraLeanFactor);
            // Corps FBX : la caméra garde sa position validée (chantier 10 : poings dans le cadre) ; seule la tête affichée suit le modèle.
            var neckCam = hipC + qTorsoCam * new Vector3(0f, 0.585f + NeckLift, 0f);
            // Orientation de la caméra : roulis partiel du buste (l'horizon s'incline en virage),
            // dossier compensé à CameraHeadStabilize (la tête regarde l'horizon, pas le ciel).
            float camRoll = -(ws * HarnessRollDeg + lean) * CameraRollFactor;
            float camTilt = -Mathf.Min(recline, ReclineDeg + 8f) * (1f - CameraHeadStabilize);
            var qHeadCam = Quaternion.Euler(0f, 0f, camRoll) * Quaternion.Euler(camTilt, 0f, 0f)
                           * Quaternion.Euler(0f, pose.LookYaw, 0f) * Quaternion.Euler(-pose.LookPitch, 0f, 0f);
            EyeLocal = neckCam + qHeadCam * new Vector3(0f, 0.127f, 0.083f);
            if (_fbx != null && !Hiker)
            {
                // Vrais yeux du modèle : l'os de la tête, ramené au buste peu penché de la caméra, puis l'œil devant lui.
                var bone = hipC + qTorsoCam * (Quaternion.Inverse(qTorso) * (headBone - hipC));
                EyeLocal = bone + qHeadCam * _fbx.EyeFromHeadBone;
            }
            HeadLocalRotation = qHeadCam;
            ViewBaseLocal = Quaternion.Euler(0f, 0f, camRoll) * Quaternion.Euler(camTilt, 0f, 0f);

            // Bras : poignées de frein (course des mains 0 → 80 cm, de la poulie C à la hanche / sous l'assise).
            var tR = qTorso * Vector3.right;
            var tU = qTorso * Vector3.up;
            var tF = qTorso * Vector3.forward;
            // 1. Mains : point de prise (poignée, ou élévateur A tenu au gonflage / à la course), poignet, épaule.
            var arms = _arms;
            float ear = 0f;
            bool fpUpright = FirstPersonBody && !Hiker && pose.Standing && !pose.HoldRisers && !moving && kn <= 0f && rise <= 0f
                             && !pose.Lying && !pose.Stowing && !pose.WingPacked && !pose.WingLaidOut;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var carab = side < 0 ? CarabinerLeft : CarabinerRight;
                var rdir = (side < 0 ? riserDirL : riserDirR).normalized;
                var pulley = RiserGeometry.BrakePulley(carab, rdir, fwd);
                float b = Mathf.Clamp01(side < 0 ? pose.BrakeLeft : pose.BrakeRight);
                Vector3 grip;
                if (pose.HoldRisers || moving)
                {
                    // Gonflage : les deux mains tiennent les élévateurs A, bras levés, coudes pliés. Course avant le
                    // décollage : les mains tiennent les A, bras ramenés en arrière, balancement opposé à la jambe du même côté.
                    float swing = walking ? amp * 0.05f * Mathf.Sin(ph + (side < 0 ? Mathf.PI : 0f)) : 0f;
                    grip = carab + rdir * 0.40f + RiserGeometry.ForeAft(rdir, fwd) * (RiserGeometry.Spacing * 0.5f) + fwd * swing;
                }
                else if (fpUpright)
                {
                    // Vue 1re personne, redressé (approche, prêt au décollage) : mains aux commandes devant la poitrine, qui descendent aux hanches avec le frein (l'arrondi se voit).
                    grip = hipC + Vector3.Lerp(new Vector3(side * 0.25f, 0.53f, 0.34f), new Vector3(side * 0.29f, 0.24f, 0.32f), b)
                         + new Vector3(0f, 0f, 0.08f * Mathf.Sin(Mathf.PI * b));
                }
                else if (pose.Standing)
                {
                    // Mains devant le bassin, à l'intérieur de la ligne des élévateurs (les suspentes restent derrière).
                    grip = hipC + new Vector3(side * 0.12f, 0.15f - b * 0.15f, 0.18f + b * 0.05f);
                    // Agenouillé : mains devant, sur les suspentes posées au sol.
                    if (kn > 0f) grip = Vector3.Lerp(grip, new Vector3(side * 0.20f, FeetLocalY + 0.55f, 0.45f + b * 0.1f), kn);
                }
                else
                {
                    // Vol, bras hauts (retour client) : frein 0 → poings devant le buste, à hauteur du menton, un peu à
                    // l'extérieur des élévateurs (coudes au bas des côtes, avant-bras presque verticaux). Frein croissant →
                    // la main descend le long du corps, côté hanche à 100 %.
                    var h0 = mid + qH * new Vector3(side * BrakeHandX, BrakeHandY, BrakeHandZ);
                    var h1 = hipC + qH * new Vector3(side * BrakeHipX, 0.02f, BrakeHipZ);
                    grip = Vector3.Lerp(h0, h1, b);
                    float arc = Mathf.Sin(Mathf.PI * b);   // 0 à 0 % et à 100 %, max à 50 %
                    grip += qH * new Vector3(side * BrakeBumpX * arc, 0f, BrakeBumpZ * arc);
                    grip += (fwd * SpeedHandOffset.z + up * SpeedHandOffset.y + right * (side * SpeedHandOffset.x)) * sb;
                    if (FirstPersonBody) grip += qH * new Vector3(side * FpHandOffset.x, FpHandOffset.y, FpHandOffset.z) * (1f - 0.35f * b);
                    // Main vivante (proposition v9) : micro-corrections de pilotage, ≤ 0,5 cm (le banc exige 2 cm de dégagement).
                    PilotHandPath.Micro(i, PoseTime, 1f - b * 0.5f, out float mdx, out float mdy);
                    grip += right * (side * mdx) + up * mdy;
                }
                // Oreilles : les mains tiennent les A extérieures (élévateur A, ≈ 44 cm au-dessus de la sellette), bras
                // hauts, au-dessus des épaules, sans croiser les bras ; la main se referme sur l'élévateur.
                // Relevé : les mains poussent sur le sol, devant le corps.
                if (rise > 0f) grip = Vector3.Lerp(grip, hipC + new Vector3(side * 0.32f, 0.25f, 0.12f), rise * 0.8f);
                ear = pose.Standing || pose.HoldRisers ? 0f : Mathf.Clamp01(pose.BigEars);
                if (ear > 0f)
                {
                    var earGrip = carab + rdir * EarGripAlongM + right * side * EarGripOutM + fwd * EarGripForwardM;
                    grip = Vector3.Lerp(grip, earGrip, ear);
                }
                // Vol : poing vertical, pouce en haut ; dos de la main vers l'extérieur et un peu vers l'arrière, paume
                // vers l'intérieur et l'avant (référence client, le poignet reste droit).
                bool flightHand = fpUpright || (!pose.Standing && !pose.HoldRisers);
                var lineDir = (pulley - grip).normalized;
                if (pose.HoldRisers || moving) lineDir = rdir;   // poing serré sur l'élévateur, pouce vers l'avant
                else if (pose.Standing && !fpUpright) lineDir = Vector3.Slerp(up, lineDir, 0.4f).normalized;
                else lineDir = up;
                if (ear > 0f) lineDir = Vector3.Slerp(lineDir, rdir, ear).normalized;
                var dorsal = flightHand
                    ? Vector3.ProjectOnPlane(right * side - fwd * 0.4f, lineDir).normalized
                    : Vector3.ProjectOnPlane(fwd * 0.7f + right * side * 0.5f, lineDir).normalized;
                var qHand = Quaternion.LookRotation(lineDir, dorsal);
                // Poignet qui s'articule à la traction (proposition v14) : le poing s'enroule vers la paume.
                if (flightHand && ear <= 0f) qHand *= Quaternion.Euler(PilotHandPath.WristFlexDegAtFullBrake * b, 0f, 0f);
                var wristTarget = grip - qHand * HandGrip;
                float seatK = pose.Standing ? 0f : 1f;
                var shoulder = _fbx != null ? _fbx.Joint(PilotBodyRig.Arm(i, 0))   // épaule réelle du modèle
                    : hipC + qBack * new Vector3(side * ShoulderX * BodyW, Mathf.Lerp(ShoulderY, ShoulderYSeat, seatK), Mathf.Lerp(ShoulderZ, ShoulderZSeat, seatK));
                arms[i] = new ArmTarget
                {
                    Side = side, Carab = carab, RiserDir = rdir, Pulley = pulley, Grip = grip, Wrist = wristTarget,
                    Shoulder = shoulder, QHand = qHand, Outward = tR * side,
                    Gonflage = pose.HoldRisers || moving,
                };
            }

            // 2. Obstacles des bras : élévateurs A, B, C et freins (tronçon tenu dans la main, à 10 cm des points de
            // prise, exempté), drisse d'accélérateur au sol (debout : barreau au sol → poulie de sellette, hors des cuisses).
            var holds = _holds;
            var carabs = _carabsBuf;
            holds[0] = arms[0].Grip; holds[1] = arms[1].Grip; holds[2] = arms[0].Wrist; holds[3] = arms[1].Wrist;
            carabs[0] = arms[0].Carab; carabs[1] = arms[1].Carab;
            _obst.Clear();
            for (int i = 0; i < 2; i++)
            {
                var a = arms[i];
                for (int row = 0; row < 3; row++)
                {
                    var top = RiserGeometry.Maillon(a.Carab, a.RiserDir, fwd, row, sb);
                    AddHeld(a.Carab, top, RiserR, holds, carabs);                                   // élévateur A, B, C
                    // Suspentes (faisceau, éventail de ±20° autour de l'élévateur, vers la voile).
                    var fa = RiserGeometry.ForeAft(a.RiserDir, fwd);
                    var lat = Vector3.Cross(a.RiserDir, fa).normalized;
                    AddHeld(top, top + a.RiserDir * 0.5f, 0.008f, holds, carabs);
                    for (int k = 0; k < 4; k++)
                    {
                        var fan = Quaternion.AngleAxis(k % 2 == 0 ? 20f : -20f, k < 2 ? lat : fa) * a.RiserDir;
                        AddHeld(top, top + fan * 0.5f, 0.008f, holds, carabs);
                    }
                    // En vol, la voile est au-dessus : les suspentes montent vers elle, plus verticales que l'élévateur.
                    if (!pose.Standing)
                    {
                        AddHeld(top, top + Vector3.Slerp(a.RiserDir, Vector3.up, 0.5f).normalized * 0.5f, 0.008f, holds, carabs);
                        AddHeld(top, top + Vector3.up * 0.5f, 0.008f, holds, carabs);
                    }
                }
                AddHeld(a.Pulley, a.Grip, LineRadius, holds, carabs);                               // frein
                if (pose.Standing && !Hiker)                                                        // drisse au sol
                    _obst.Add(new Seg2 { A = BarEndStanding(a.Side), B = mid + qH * new Vector3(a.Side * 0.24f, -0.18f, -0.14f), R = LineRadius });
            }

            // 3. Coudes : contournent l'élévateur le plus proche par l'extérieur (et l'arrière) ; ≥ 3 cm du tronçon
            // d'élévateur ou de frein libre, sur tout le bras et l'avant-bras.
            for (int i = 0; i < 2; i++)
            {
                var a = arms[i];
                // Vol : coudes sous les épaules et écartés (au bas des côtes), avant-bras presque verticaux.
                var pref = a.Outward * (a.Gonflage ? 1.0f + 0.8f * rise : 0.7f)
                           - tF * (a.Gonflage ? 0.6f : 0.2f)
                           + tU * (a.Gonflage ? 0.4f : -1.0f);
                // Coude : si aucune position ne tient 3 cm, la main se décale de 3 cm (poignée tenue autrement).
                // Vol : la préférence (coudes bas, écartés) pèse face à la marge ; gonflage inchangé.
                _elbowPrefW = a.Gonflage ? 0.002f : 0.03f;
                if (FirstPersonBody && !a.Gonflage && !pose.Standing)
                {
                    // Vue 1re personne : coudes écartés, les manches descendent vers les coins de l'image (références client du 24/12).
                    pref = a.Outward * 1.4f - tU * 0.7f;
                    _elbowPrefW = 0.4f;
                }
                _obstArm.Clear();
                float reach = UpperArm + Forearm + 0.07f + ObstCap + Mathf.Max(UpperArmR, ForearmR);
                foreach (var o in _obst)
                    if (!ObstacleCull || SegDist(a.Shoulder, a.Shoulder, o.A, o.B) - o.R <= reach) _obstArm.Add(o);
                var elbow = SolveElbow(a.Shoulder, a.Wrist, pref, out var wrist, out float score);
                if (score < ClearTarget)
                {
                    var shifts = _shifts;
                    shifts[0] = a.Outward; shifts[1] = -a.Outward; shifts[2] = tF; shifts[3] = -tF; shifts[4] = tU; shifts[5] = -tU;
                    // Les six décalages coûtent six résolutions complètes : le corps FBX (bras plus épais) tombe souvent ici. On rejoue le décalage gagnant de l'image
                    // précédente seul, et la recherche complète une image sur 8 (le décalage gagnant varie lentement).
                    bool full = !ShiftMemo || (_shiftTick[i]++ & 7) == 0;
                    int from = full ? 0 : _shiftBest[i], to = full ? shifts.Length : _shiftBest[i] + 1;
                    if (!full && _shiftBest[i] < 0) { from = 0; to = 0; }
                    int win = full ? -1 : _shiftBest[i];
                    for (int si = from; si < to; si++)
                    {
                        var sh = shifts[si];
                        var t2 = a.Wrist + sh * 0.05f;
                        var e2 = SolveElbow(a.Shoulder, t2, pref, out var w2, out float s2);
                        if (s2 > score) { score = s2; elbow = e2; wrist = w2; win = si; }
                    }
                    _shiftBest[i] = win;
                }
                else _shiftBest[i] = -1;
                if (FirstPersonBody) CalmArm(i, a.Shoulder, a.Wrist, ref elbow, ref wrist);
                Place(_upper[i], a.Shoulder, elbow, tF);
                Place(_fore[i], elbow, wrist, tF);
                _hand[i].localPosition = wrist;
                if (FirstPersonBody && !a.Gonflage && ear <= 0f && _fbx != null)
                {
                    // Vue 1re personne : la main prolonge l'avant-bras (poignet droit) et la poignée s'aligne sur la ligne de frein, pouce et index en haut.
                    var z = (wrist - elbow).normalized;
                    var line = (a.Pulley - wrist).normalized;
                    z = (z - line * (0.35f * Mathf.Max(0f, Vector3.Dot(z, line)))).normalized;
                    var y = Vector3.Cross(z, line * -a.Side);
                    if (y.sqrMagnitude > 0.02f) a.QHand = Quaternion.LookRotation(z, y.normalized);
                }
                _hand[i].localRotation = a.QHand;
                if (_handle[i] != null && _handle[i].gameObject.activeSelf != ShowBrakeHandles) _handle[i].gameObject.SetActive(ShowBrakeHandles);
                var g = wrist + a.QHand * HandGrip;
                if (FirstPersonBody && !a.Gonflage && ear <= 0f && _fbx != null) g += a.QHand * new Vector3(-a.Side * 0.09f, 0f, 0f);   // la ligne part du haut de la poignée
                if (a.Side < 0) GripLeft = g; else GripRight = g;
            }

            // Jambes : pliées sur le barreau, tendues à l'accélérateur ; suivent la sellette.
            Vector3 barC = Vector3.zero;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var hipJ = _fbx != null ? _fbx.Joint(PilotBodyRig.Leg(i, 0)) : hipC + right * (side * 0.095f);   // corps FBX : hanche réelle du modèle
                Vector3 ankleT;
                Vector3 footZ;
                float toePitch = 0f;
                float crois = 0f;   // poids du croisement de cette jambe : le pied pend davantage
                if (kn > 0.5f)
                {
                    // Genoux au sol : tibias couchés en arrière, pieds pointes vers l'arrière.
                    ankleT = new Vector3(side * 0.11f, FeetLocalY + AnkleH - 0.04f, hipC.z - 0.40f);
                }
                else if (pose.Standing)
                {
                    // Debout : chevilles au sol (semelle à FeetLocalY). Marche : pied levé pendant la phase de levée
                    // (cos > 0 pour la jambe gauche, décalée de π pour la droite), foulée avant/arrière selon la cadence.
                    float a = ph + (i == 0 ? 0f : Mathf.PI);
                    float swing = Mathf.Max(0f, Mathf.Cos(a));
                    float stride = amp * (0.07f + 0.15f * run);
                    float lift = amp * (0.015f + 0.08f * run) * swing;
                    toePitch = walking ? 22f * amp * swing : 0f;
                    var stand = new Vector3(side * 0.11f, FeetLocalY + AnkleH + lift + _footDy[i], 0.02f + stride * Mathf.Sin(a));
                    toePitch -= _footTilt[i];   // la semelle suit la pente
                    ankleT = rise > 0f ? Vector3.Lerp(stand, new Vector3(side * 0.12f, -0.55f, 0.30f), rise * 0.85f) : stand;
                }
                else
                {
                    // Proposition v10-v14 : jambes pendantes vivantes, chevilles croisées au repos, jambe intérieure qui croise en
                    // virage appuyé (formules pures PilotLegPose, auditées sans collision) ; dans un carénage (cocon, course) : origine.
                    bool free = _legs == null && !pose.Lying && pose.LyingFraction <= 0f;
                    PilotLegPose.Ankle(side, ws, sb, dissym, PoseTime, free ? 1f : 0f, out float lx, out float ly, out float lz, out crois);
                    ankleT = hipC + qH * new Vector3(lx, ly, lz);
                    if (FirstPersonBody && free) ankleT += qH * new Vector3(side * 0.035f, 0.20f, 0.10f) * (1f - sb);   // genoux relevés : les cuisses se voient (références client)
                }
                var knee = SolveIK(hipJ, ankleT, Thigh, Shin, up * 0.3f + fwd, out var ankle);
                Place(_thigh[i], hipJ, knee, up);
                Place(_shin[i], knee, ankle, fwd);
                var shinDown = (ankle - knee).normalized;
                var axePied = right;
                if (kn > 0.5f)
                    footZ = new Vector3(0f, -0.25f, -1f).normalized;
                else if (pose.Standing)
                    footZ = Quaternion.AngleAxis(toePitch, right) * Vector3.ProjectOnPlane(fwd, Vector3.up).normalized;
                else
                {
                    // Pied détendu, perpendiculaire au tibia DE CETTE JAMBE (axe latéral projeté sur le tibia : la botte ne se vrille
                    // pas quand la jambe croise), surpendu quand elle croise (proposition v13).
                    axePied = Vector3.ProjectOnPlane(right, shinDown);
                    axePied = axePied.sqrMagnitude > 1e-8f ? axePied.normalized : right;
                    footZ = Quaternion.AngleAxis(-(90f - (Mathf.Lerp(28f, 8f, sb) + crois * 6f)), axePied) * shinDown;
                }
                var footY = Vector3.Cross(footZ, axePied).normalized;
                _foot[i].localPosition = ankle;
                _foot[i].localRotation = Quaternion.LookRotation(footZ, footY);
                barC += ankle + _foot[i].localRotation * new Vector3(0f, -AnkleH, 0.11f);
            }
            barC *= 0.5f;
            if (pose.Standing) barC = hipC + new Vector3(0f, -0.42f, 0.16f);
            _bar.localPosition = barC;
            _bar.localRotation = Quaternion.LookRotation(right, up);
            BarEndLeft = barC - right * 0.17f;
            BarEndRight = barC + right * 0.17f;
            // Debout : le barreau est au sol, à l'extérieur des jambes (la drisse ne traverse pas la cuisse).
            if (pose.Standing && !Hiker)
            {
                BarEndLeft = BarEndStanding(-1);
                BarEndRight = BarEndStanding(1);
            }
            // Poulies de l'accélérateur sur le flanc de la sellette, hors des cuisses (la drisse ne les traverse pas).
            SpeedPulleyLeft = mid + qH * new Vector3(-SpeedPulleyX, -HipBelowCarab + 0.03f, SpeedPulleyZ);
            SpeedPulleyRight = mid + qH * new Vector3(SpeedPulleyX, -HipBelowCarab + 0.03f, SpeedPulleyZ);
            // Debout : la poulie de sellette est à l'arrière du flanc (la drisse ne traverse pas les bras devant les hanches).
            if (pose.Standing && !Hiker)
            {
                SpeedPulleyLeft = mid + qH * new Vector3(-0.24f, -0.18f, -0.14f);
                SpeedPulleyRight = mid + qH * new Vector3(0.24f, -0.18f, -0.14f);
            }
            _fbx?.PoseLimbs(_upper, _fore, _hand, _thigh, _shin, _foot);
        }

        // ------------------------------------------------------------------
        // v33 (lot V33-SELLETTE-SOL) : la sellette portée debout, le sac de portage (porté, posé au sol, rangé)
        // ------------------------------------------------------------------

        /// <summary>Debout : l'assise (planchette, coque, boudin) tourne de HangDeg vers le bas (l'avant suit les cuisses) et
        /// recule de HangOffset (repère du dossier) : elle pend derrière les fesses et le haut des cuisses, comme une sellette
        /// portée debout. La queue de course pend derrière les jambes (TailHangDeg, racine en TailRootStand).</summary>
        public static float HangDeg = 78f;
        public static Vector3 HangOffset = new Vector3(0f, -0.07f, -0.07f);
        /// <summary>Debout, le GPS et la gourde (fixés à l'avant de l'assise en vol) se retrouveraient dans la coque pendante :
        /// ils passent sur ses flancs, à l'extérieur (décalage latéral, m).</summary>
        const float StandAccOut = 0.10f;
        public static float TailHangDeg = -62f;
        public static Vector3 TailRootStand = new Vector3(0f, -0.10f, -0.20f);
        static readonly Vector3 TailRoot = new Vector3(0f, -0.085f, -0.14f);
        float _kneel;

        /// <summary>Place les pièces de la sellette portée : assise et queue (pendantes debout), dos, bassin, accessoires de
        /// l'assise. En vol (standing faux), tout reste à la place du vol (assise et queue dans le repère du dossier).</summary>
        void PlaceWornHarness(bool standing, Vector3 hipC, Quaternion qBack, Quaternion qH, Vector3 harnessPos)
        {
            var backRot = qBack;
            var backPos = hipC;
            if (standing)
            {
                backRot = qBack * Quaternion.Euler(HangDeg, 0f, 0f);
                backPos = hipC + qBack * HangOffset;
            }
            _back.localPosition = backPos;
            _back.localRotation = backRot;
            if (_bassin != null) { _bassin.localPosition = hipC; _bassin.localRotation = qBack; }
            if (_backDos != null) { _backDos.localPosition = hipC; _backDos.localRotation = qBack; }
            if (_tail != null)
            {
                if (standing)
                {
                    // À genoux, la queue se couche vers l'arrière au lieu de percer le sol.
                    var qt = qBack * Quaternion.Euler(Mathf.Lerp(TailHangDeg, -18f, _kneel), 0f, 0f);
                    _tail.localRotation = qt;
                    _tail.localPosition = hipC + qBack * TailRootStand - qt * TailRoot;
                }
                else
                {
                    _tail.localPosition = backPos;
                    _tail.localRotation = backRot;
                }
            }
            if (_seatAcc != null)
            {
                for (int i = 0; i < _seatAcc.childCount; i++)
                {
                    var c = _seatAcc.GetChild(i);
                    float side = c.name == "GPS" ? -1f : c.name == "Gourde" ? 1f : 0f;
                    c.localPosition = standing ? new Vector3(side * StandAccOut, 0f, 0f) : Vector3.zero;
                }
                if (standing)
                {
                    // Repère de la sellette exprimé dans celui de l'assise en vol (sans sellette ni accélérateur), puis reporté
                    // sur l'assise pendante : GPS, secours et gourde suivent l'assise.
                    var rel = Quaternion.Euler(ReclineDeg, 0f, 0f);
                    var relPos = rel * new Vector3(0f, SeatBelowCarab, -0.05f);
                    _seatAcc.localRotation = backRot * rel;
                    _seatAcc.localPosition = backPos + backRot * relPos;
                }
                else
                {
                    _seatAcc.localPosition = harnessPos;
                    _seatAcc.localRotation = qH;
                }
            }
        }

        /// <summary>Épaisseur relative du sac vide posé au sol (le sac porté est plein : voile et sellette dedans).</summary>
        const float GroundBagFlat = 0.55f;
        /// <summary>Au-delà de ce Stow (début d'étalage, fin de pliage), la sellette classique est dans le sac porté.</summary>
        const float BagOnlyStow = 0.94f;
        /// <summary>Hauteur du bassin du randonneur au-dessus de sa racine (m) : le repère de CarryBagCentre.</summary>
        public const float HikerHipY = 0.36f;

        static float Ramp01(float a, float b, float x) => Mathf.Clamp01((x - a) / (b - a));

        /// <summary>Sac de portage pendant l'étalage et le pliage (Stow : 1 = rangée … 0 = étalée). Début d'étalage / fin de
        /// pliage (Stow ≥ 0,88) : le sac passe du dos au sol ; à genoux, il est posé à plat à côté du pilote, à sa place du
        /// monde (la racine tourne de 180° × Kneel, il tourne à l'inverse) ; fin d'étalage / début de pliage (Stow ≤ 0,06) :
        /// vidé, il se range dans la poche dorsale de la sellette (il rétrécit derrière le dossier).</summary>
        void PlaceGroundBag(float stow, float kn, Vector3 hipC, Quaternion qBack)
        {
            var st = _built.Harness;
            var h = CarryBagHalf(st);
            var yaw = Quaternion.Euler(0f, -180f * kn, 0f);
            var pos = yaw * new Vector3(0.66f, FeetLocalY + h.z * GroundBagFlat, 0.30f);
            var rot = yaw * Quaternion.Euler(0f, 24f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            var scale = new Vector3(1f, 1f, GroundBagFlat);
            float worn = Ramp01(0.88f, 1f, stow);
            if (worn > 0f)
            {
                // Porté : par-dessus le dossier de la sellette (le sac plein contient la voile et la sellette).
                var wPos = hipC + qBack * (CarryBagCentre(st) - new Vector3(0f, HikerHipY, 0.07f));
                pos = Vector3.Lerp(pos, wPos, worn);
                rot = Quaternion.Slerp(rot, qBack, worn);
                scale = Vector3.Lerp(scale, Vector3.one, worn);
            }
            float pocket = 1f - Ramp01(0f, 0.06f, stow);
            if (pocket > 0f)
            {
                var pPos = hipC + qBack * new Vector3(0f, 0.16f, -0.20f);
                pos = Vector3.Lerp(pos, pPos, pocket);
                rot = Quaternion.Slerp(rot, qBack, pocket);
                scale = Vector3.Lerp(scale, Vector3.one * 0.2f, pocket);
            }
            _groundBag.localPosition = pos;
            _groundBag.localRotation = rot;
            _groundBag.localScale = scale;
        }

        /// <summary>Demi-dimensions du sac porté (m). Légère réversible : la sellette retournée (≈ 30 L) ; classiques : sac de
        /// portage assorti (≈ 90 L : voile, sellette, secours).</summary>
        public static Vector3 CarryBagHalf(ClothingStyle style) => style == ClothingStyle.HarnessLight
            ? new Vector3(0.17f, 0.235f, 0.12f) : new Vector3(0.20f, 0.275f, 0.145f);

        /// <summary>Centre du sac porté, repère du randonneur (bassin à HikerHipY) : face avant contre le dos (z = −0,14).</summary>
        public static Vector3 CarryBagCentre(ClothingStyle style)
        {
            var h = CarryBagHalf(style);
            return new Vector3(0f, style == ClothingStyle.HarnessLight ? 0.52f : 0.53f, -0.14f - h.z);
        }

        /// <summary>Matériaux du sac (sous-maillages de CarryBagKit) : ceux de la sellette (partagés par nom : la couleur de la
        /// sellette équipée, SetHarnessColor), accent, sangles, métal, toile sombre.</summary>
        public static Material[] CarryBagMaterials()
        {
            var hc = new Color(0.25f, 0.27f, 0.30f);
            return new[]
            {
                GliderMaterials.Lit("Harness", hc, 0.22f, 0f, 4, 5f, 0.9f),
                GliderMaterials.Lit("HarnessSmooth", hc * 0.85f, 0.3f, 0f, 1, 30f, 0.5f),
                GliderMaterials.Lit("HarnessAcc", new Color(1.0f, 0.45f, 0.08f), 0.35f),
                GliderMaterials.WebbingMaterial(),
                GliderMaterials.Lit("Metal", new Color(0.78f, 0.79f, 0.81f), 0.82f, 1f),
                GliderMaterials.Lit("SacToile", new Color(0.085f, 0.09f, 0.10f), 0.18f, 0f, 1, 14f, 0.6f),
            };
        }

        /// <summary>Sac porté (repère du sac : origine au centre, +Y en haut, +Z vers le dos du porteur ; sous-maillages : 0 toile
        /// de sellette, 1 coque lisse, 2 accent, 3 sangle, 4 métal, 5 toile sombre).
        ///   légère réversible : le sac EST la sellette retournée : sa toile et sa couleur, le rabat d'accent de son petit sac,
        ///                       ses bretelles et ses cuissardes refermées sur le dos, ses deux mousquetons en haut ;
        ///   école / airbag / cocon / course : sac de portage assorti (couleur de la sellette, rabat et fond sombres, sangles de
        ///                       compression), avec le signe de la sellette dedans : fermeture d'accent (école), dôme d'accent
        ///                       (airbag), carénage roulé sur le dessus (cocon), queue sanglée sur le dos, pointe en bas (course).</summary>
        public static MeshKit CarryBagKit(ClothingStyle style, bool worn)
        {
            bool light = style == ClothingStyle.HarnessLight, race = style == ClothingStyle.HarnessRace;
            bool cocoon = style == ClothingStyle.HarnessCocoon, airbag = style == ClothingStyle.HarnessAirbag;
            var h = CarryBagHalf(style);
            var k = new MeshKit(6);
            float bz = -h.z;
            var id = Quaternion.identity;
            if (light)
            {
                k.Sub = 0;
                k.RoundBox(Vector3.zero, h, id, 3.2f, 18, 10);
                k.Sub = 2;
                k.RoundBox(new Vector3(0f, h.y - 0.03f, -0.006f), new Vector3(h.x * 0.94f, 0.04f, h.z * 1.03f), id, 3f, 14, 8);
                k.Sub = 3;
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * 0.09f;
                    // bretelle de la sellette, refermée sur le dos du sac
                    k.Strap(new[] { new Vector3(x, h.y - 0.06f, bz - 0.002f), new Vector3(x, 0f, bz - 0.006f), new Vector3(x, -h.y + 0.03f, bz - 0.002f) },
                            new[] { Vector3.back, Vector3.back, Vector3.back }, 0.03f, 0.006f);
                    // cuissarde : boucle sur le bas du sac
                    var n = new Vector3(side * 0.2f, 0f, -1f).normalized;
                    k.Strap(new[] { new Vector3(side * 0.02f, -0.03f, bz - 0.010f), new Vector3(side * 0.10f, -0.07f, bz - 0.011f),
                                    new Vector3(side * 0.125f, -0.14f, bz - 0.010f), new Vector3(side * 0.07f, -0.19f, bz - 0.009f) },
                            new[] { n, n, n, n }, 0.034f, 0.006f);
                }
                // sangle de poitrine, refermée en travers
                k.Strap(new[] { new Vector3(-h.x - 0.002f, 0.09f, bz * 0.4f), new Vector3(-0.08f, 0.09f, bz - 0.012f), new Vector3(0.08f, 0.09f, bz - 0.012f), new Vector3(h.x + 0.002f, 0.09f, bz * 0.4f) },
                        new[] { Vector3.left, Vector3.back, Vector3.back, Vector3.right }, 0.026f, 0.005f);
                k.Sub = 4;
                foreach (int side in new[] { -1, 1 })
                    k.Torus(new Vector3(side * (h.x - 0.04f), h.y + 0.022f, 0.0f), id, 0.021f, 0.0055f, 16, 6, 1.5f);
                return k;
            }
            k.Sub = race || cocoon ? 1 : 0;
            k.RoundBox(Vector3.zero, h, id, 3.6f, 18, 10);
            k.Sub = 5;
            k.Ellipsoid(new Vector3(0f, h.y - 0.012f, -0.008f), new Vector3(h.x * 0.97f, 0.058f, h.z * 1.04f), id, 16, 8);
            k.RoundBox(new Vector3(0f, -h.y + 0.035f, 0f), new Vector3(h.x * 1.015f, 0.04f, h.z * 1.015f), id, 3f, 14, 6);
            // sangles de compression : elles font le tour des flancs et de l'arrière
            k.Sub = 3;
            foreach (float y in new[] { 0.12f, -0.07f })
                k.Strap(new[] { new Vector3(-h.x - 0.004f, y, -0.02f), new Vector3(-h.x * 0.8f, y, bz - 0.006f), new Vector3(h.x * 0.8f, y, bz - 0.006f), new Vector3(h.x + 0.004f, y, -0.02f) },
                        new[] { Vector3.left, Vector3.back, Vector3.back, Vector3.right }, 0.024f, 0.005f);
            k.Sub = 2;
            if (!race)
                k.Strap(new[] { new Vector3(-0.04f, h.y - 0.07f, bz - 0.004f), new Vector3(0f, h.y - 0.08f, bz - 0.006f), new Vector3(0f, -h.y + 0.09f, bz - 0.006f) },
                        new[] { Vector3.back, Vector3.back, Vector3.back }, 0.014f, 0.004f);
            if (airbag)
            {
                // dôme de l'airbag (toile sombre bordée d'accent), comme celui du dos de la sellette
                k.Sub = 5;
                k.Ellipsoid(new Vector3(0f, 0.04f, bz + 0.010f), new Vector3(0.155f, 0.175f, 0.05f), id, 16, 10);
                k.Sub = 2;
                k.Torus(new Vector3(0f, 0.04f, bz - 0.022f), id, 0.150f, 0.008f, 28, 4, 1.12f);
            }
            if (cocoon)
            {
                var a = new Vector3(-h.x - 0.035f, h.y + 0.065f, -0.02f);
                var b = new Vector3(h.x + 0.035f, h.y + 0.065f, -0.02f);
                k.Sub = 1;
                k.Cylinder(a, b, 0.072f, 0.072f, 16);
                k.Sub = 3;
                foreach (float x in new[] { -0.12f, 0.12f })
                    k.Torus(new Vector3(x, h.y + 0.065f, -0.02f), Quaternion.Euler(0f, 90f, 0f), 0.075f, 0.006f, 18, 4);
            }
            if (race)
            {
                // queue de la sellette (carénage aplati), sanglée sur le dos du sac, pointe en bas
                float yTop = h.y - 0.03f, yBot = -h.y - 0.09f;
                const int n = 6;
                var cs = new Vector3[n];
                var rs = new Vector3[n];
                var us = new Vector3[n];
                var rad = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)(n - 1);
                    float rx = Mathf.Lerp(0.155f, 0.02f, Mathf.Pow(t, 1.3f)), rz = Mathf.Lerp(0.075f, 0.016f, t);
                    cs[i] = new Vector3(0f, Mathf.Lerp(yTop, yBot, t), bz - rz + 0.006f);
                    rs[i] = Vector3.right;
                    us[i] = Vector3.back;
                    rad[i] = new Vector2(rx, rz);
                }
                k.Sub = 1;
                k.Loft(cs, rs, us, rad, 18, 2.4f);
                k.Sub = 3;
                foreach (float y in new[] { 0.10f, -0.08f })
                {
                    float t = (yTop - y) / (yTop - yBot);
                    float rx = Mathf.Lerp(0.155f, 0.02f, Mathf.Pow(t, 1.3f)), rz = Mathf.Lerp(0.075f, 0.016f, t);
                    float zc = bz - rz + 0.006f;
                    k.Strap(new[] { new Vector3(-h.x - 0.004f, y, -0.02f), new Vector3(-h.x * 0.85f, y, bz - 0.006f), new Vector3(-rx * 0.8f, y, zc - rz * 0.65f),
                                    new Vector3(0f, y, zc - rz - 0.004f), new Vector3(rx * 0.8f, y, zc - rz * 0.65f), new Vector3(h.x * 0.85f, y, bz - 0.006f), new Vector3(h.x + 0.004f, y, -0.02f) },
                            new[] { Vector3.left, Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.right }, 0.024f, 0.005f);
                }
            }
            return k;
        }

        /// <summary>Bretelles (et, pour le sac de portage, ceinture ventrale) du sac porté, repère du randonneur : elles passent
        /// sur les épaules, posées sur le buste de la pose debout (bassin à HikerHipY, dos incliné de 4°). Sous-maillages :
        /// 0 sangle, 1 accent (boucles), 2 toile de sellette (bretelles de la légère : celles de la sellette).</summary>
        public static MeshKit CarryStrapsKit(ClothingStyle style)
        {
            bool light = style == ClothingStyle.HarnessLight;
            var k = new MeshKit(3);
            var hip = new Vector3(0f, HikerHipY, 0f);
            var q = Quaternion.Euler(-4f, 0f, 0f);
            float wk = Woman ? 0.86f : 1f, dk = Woman ? 0.93f : 1f;
            Vector3 T(float x, float y, float z) => hip + q * new Vector3(x, y, z);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 0.10f;
                var rel = new[]
                {
                    new Vector3(x, 0.40f, -0.130f * dk), new Vector3(x, 0.47f, -0.116f * dk), new Vector3(x, 0.522f, -0.070f * dk),
                    new Vector3(x * 1.02f, 0.545f, 0.005f), new Vector3(x * 1.05f, 0.515f, 0.075f * dk), new Vector3(x * 1.1f, 0.43f, 0.128f * dk),
                    new Vector3(x * 1.2f * wk, 0.31f, 0.140f * dk), new Vector3(x * 1.35f * wk, 0.20f, 0.132f * dk),
                };
                var path = new Vector3[rel.Length];
                var nrm = new Vector3[rel.Length];
                for (int i = 0; i < rel.Length; i++)
                {
                    path[i] = T(rel[i].x, rel[i].y, rel[i].z);
                    nrm[i] = q * (rel[i] - new Vector3(x, 0.40f, 0f)).normalized;
                }
                k.Sub = light ? 2 : 0;
                k.Strap(path, nrm, light ? 0.042f : 0.05f, 0.008f);
            }
            // sangle de poitrine et sa boucle
            k.Sub = 0;
            k.Strap(new[] { T(-0.115f, 0.37f, 0.140f * dk), T(0f, 0.37f, 0.150f * dk), T(0.115f, 0.37f, 0.140f * dk) },
                    new[] { q * Vector3.forward, q * Vector3.forward, q * Vector3.forward }, 0.018f, 0.004f);
            k.Sub = 1;
            k.RoundBox(T(0f, 0.37f, 0.156f * dk), new Vector3(0.018f, 0.014f, 0.005f), q, 4f, 10, 6);
            if (!light)
            {
                // ceinture ventrale : de la base du sac au ventre, boucle d'accent devant
                k.Sub = 0;
                const int n = 9;
                var p = new Vector3[n];
                var nn = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(-125f, 125f, i / (float)(n - 1)) * Mathf.Deg2Rad;
                    var d = new Vector3(Mathf.Sin(a) * 0.168f * wk * (Woman ? 1.12f : 1f), 0.03f, Mathf.Cos(a) * 0.132f * dk);
                    p[i] = T(d.x, d.y, d.z);
                    nn[i] = q * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                }
                k.Strap(p, nn, 0.045f, 0.007f);
                k.Sub = 1;
                k.RoundBox(T(0f, 0.03f, 0.140f * dk), new Vector3(0.026f, 0.018f, 0.007f), q, 4f, 10, 6);
            }
            return k;
        }

        // ------------------------------------------------------------------
        // v33 (lot V33-SIEGE) : assis sur un siège (télésiège), à pied, voile pliée dans le sac.
        // ------------------------------------------------------------------

        /// <summary>Centre du bassin (repère du rig) de la dernière pose : HikerView y cale l'assise d'un siège.</summary>
        public Vector3 HipLocal { get; private set; }

        // ------------------------------------------------------------------
        // Membres repris par l'appelant après la pose (HikerView : marche, vélo). Recette du 23/12/2026 : seules les mains et les
        // bottes suivaient, le corps FBX gardait les bras et les jambes de la pose debout (« mains pas connectées au corps »).
        // ------------------------------------------------------------------

        /// <summary>Épaule du corps affiché (repère du rig) ; `fallback` : celle du corps procédural.</summary>
        public Vector3 ShoulderJoint(int i, Vector3 fallback) => _fbx != null ? _fbx.Joint(PilotBodyRig.Arm(i, 0)) : fallback;
        /// <summary>Hanche du corps affiché (repère du rig) ; `fallback` : celle du corps procédural.</summary>
        public Vector3 HipJoint(int i, Vector3 fallback) => _fbx != null ? _fbx.Joint(PilotBodyRig.Leg(i, 0)) : fallback;
        public float UpperArmLen => UpperArm;
        public float ForearmLen => Forearm;
        public float ThighLen => Thigh;
        public float ShinLen => Shin;
        /// <summary>À appeler après avoir placé bras, mains, jambes et pieds : le corps suit ces articulations.</summary>
        public void DriveLimbs() => _fbx?.PoseLimbs(_upper, _fore, _hand, _thigh, _shin, _foot);

        /// <summary>Pose « assis sur un siège » (v33, V33-SIEGE). Sit : 0 debout … 1 assis (transition : les chevilles et
        /// les mains glissent de la pose debout à la pose assise, les genoux plient vers l'avant). LapTop : hauteur (m, au-dessus
        /// du bassin) de ce qui est posé sur les cuisses (sac) ; 0 : les mains se posent sur les cuisses.</summary>
        public struct SeatedPose
        {
            public float Sit;
            public float LookYaw, LookPitch;
            public float LapTop;
        }

        /// <summary>Cuisse horizontale vers l'avant, genou plié à angle droit, tibia vertical, pied pendant (pointe à 12° vers
        /// le bas) : cheville à 0,43 m sous le bassin et 0,53 m devant (cuisse et tibia de 0,44 m).</summary>
        static readonly Vector3 SeatAnkle = new Vector3(0.02f, -0.43f, 0.53f);

        /// <summary>Assis sur un siège : le buste et la tête sont ceux de la pose debout (dos droit, regard LookYaw/LookPitch,
        /// visage, cheveux et couvre-chef inchangés), puis les jambes et les bras sont repris : bassin sur l'assise, cuisses
        /// horizontales, genoux pliés, tibias verticaux, pieds pendants ; mains à plat sur les cuisses ou sur le sac posé
        /// dessus. Le bassin reste au même point (HipLocal) : l'appelant pose ce point sur l'assise.</summary>
        public void ApplySeatedPose(SeatedPose s)
        {
            ApplyPose(new GliderPose { Standing = true, LookYaw = s.LookYaw, LookPitch = s.LookPitch }, Vector3.up, Vector3.up);
            float k = Mathf.Clamp01(s.Sit);
            if (k <= 0f) return;
            // Assis, la coque de la sellette portée (assise, boudin, petit sac) traverserait le dossier du siège : elle se range
            // sous les fesses (masquée) ; le dossier de la sellette reste, entre le dos et le siège.
            if (k > 0.5f && _back != null) _back.gameObject.SetActive(false);
            var hipC = HipLocal;
            var right = Vector3.right;
            var fwd = Vector3.forward;
            var up = Vector3.up;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                if (_thigh[i] == null || _shin[i] == null || _foot[i] == null) continue;
                var hipJ = _fbx != null ? _fbx.Joint(PilotBodyRig.Leg(i, 0)) : hipC + right * (side * 0.095f);
                var stand = new Vector3(side * 0.11f, FeetLocalY + AnkleH, 0.02f);
                var seat = hipJ + new Vector3(side * SeatAnkle.x, SeatAnkle.y, SeatAnkle.z);
                var ankleT = Vector3.Lerp(stand, seat, k);
                var knee = SolveIK(hipJ, ankleT, Thigh, Shin, up * 0.6f + fwd, out var ankle);
                Place(_thigh[i], hipJ, knee, up);
                Place(_shin[i], knee, ankle, fwd);
                var footZ = Quaternion.AngleAxis(12f * k, right) * fwd;
                _foot[i].localPosition = ankle;
                _foot[i].localRotation = Quaternion.LookRotation(footZ, Vector3.Cross(footZ, right).normalized);
            }
            var qBack = Quaternion.Euler(-4f, 0f, 0f);   // dos de la pose debout (ApplyPose : recline 4°)
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                if (_upper[i] == null || _fore[i] == null || _hand[i] == null) continue;
                var shoulder = _fbx != null ? _fbx.Joint(PilotBodyRig.Arm(i, 0)) : hipC + qBack * new Vector3(side * ShoulderX * BodyW, ShoulderY, ShoulderZ);
                // Main à plat : doigts vers l'avant, dos de la main en haut, paume sur la cuisse (ou le sac) à mi-cuisse.
                var qSeat = Quaternion.LookRotation(fwd, up);
                float top = s.LapTop > 0f ? s.LapTop : 0.085f;
                var palm = hipC + new Vector3(side * 0.12f, top + 0.035f, 0.24f);
                var wristSeat = palm - qSeat * new Vector3(0f, 0f, 0.07f);
                var wrist = Vector3.Lerp(_hand[i].localPosition, wristSeat, k);
                var qHand = Quaternion.Slerp(_hand[i].localRotation, qSeat, k);
                var pole = right * (side * 0.7f) - fwd * 0.4f - up * 0.6f;
                var elbow = SolveIK(shoulder, wrist, UpperArm, Forearm, pole, out var end);
                Place(_upper[i], shoulder, elbow, fwd);
                Place(_fore[i], elbow, end, fwd);
                _hand[i].localPosition = end;
                _hand[i].localRotation = qHand;
                var g = end + qHand * HandGrip;
                if (side < 0) GripLeft = g; else GripRight = g;
            }
            _fbx?.PoseLimbs(_upper, _fore, _hand, _thigh, _shin, _foot);
        }

        /// <summary>v32, passe 2 : cou plus long pour la femme (la tête est relevée d'autant).</summary>
        static float NeckLift => Woman ? 0.015f : 0f;

        /// <summary>Plie la chevelure (coque et rubans) de bend degrés vers l'arrière sous la nuque : chaque sommet sous
        /// HairBendY tourne autour de sa propre colonne, d'un angle qui croît sur HairBendS puis reste constant (courbure
        /// douce, longueur gardée) ; normales tournées d'autant. Rien n'est refait si l'angle bouge de moins de 0,25°.</summary>
        void BendHair(float bend)
        {
            if (_volMesh == null) return;
            if (!float.IsNaN(_flowT) && Mathf.Abs(bend - _flowT) < 0.25f) return;
            _flowT = bend;
            BendMesh(_volMesh, _volRest, _volRestN, bend);
            if (_strMesh != null && (_strands == null || _strands.gameObject.activeSelf)) BendMesh(_strMesh, _strRest, _strRestN, bend);
            else _flowT = float.NaN;   // rubans masqués : ils seront pliés à leur retour
        }

        const float HairBendY = -0.035f, HairBendS = 0.06f;

        void BendMesh(Mesh m, Vector3[] rest, Vector3[] restN, float bendDeg)
        {
            int n = rest.Length;
            if (_bufV == null || _bufV.Length < n) { _bufV = new Vector3[n]; _bufN = new Vector3[n]; }
            float T = bendDeg * Mathf.Deg2Rad;
            float sT = Mathf.Sin(T), cT = Mathf.Cos(T);
            for (int i = 0; i < n; i++)
            {
                var p = rest[i];
                float d = HairBendY - p.y;
                if (d <= 0f || Mathf.Abs(T) < 1e-4f) { _bufV[i] = p; _bufN[i] = restN[i]; continue; }
                float phi, dz, dy;
                if (d < HairBendS)
                {
                    float a = T * d / HairBendS;
                    float k = HairBendS / T;
                    dz = k * (1f - Mathf.Cos(a));
                    dy = d - k * Mathf.Sin(a);
                    phi = a;
                }
                else
                {
                    float k = HairBendS / T;
                    dz = k * (1f - cT) + (d - HairBendS) * sT;
                    dy = (HairBendS - k * sT) + (d - HairBendS) * (1f - cT);
                    phi = T;
                }
                _bufV[i] = new Vector3(p.x, p.y + dy, p.z - dz);
                var nn = restN[i];
                float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                _bufN[i] = new Vector3(nn.x, nn.y * cp - nn.z * sp, nn.y * sp + nn.z * cp);
            }
            m.SetVertices(_bufV, 0, n);
            m.SetNormals(_bufN, 0, n);
        }

        /// <summary>Œil (repère monde) et orientation de la tête : pour la vue 1re personne.</summary>
        public void EyeWorld(out Vector3 pos, out Quaternion rot)
        {
            var p = transform.parent != null ? transform.parent : transform;
            pos = p.TransformPoint(EyeLocal);
            rot = p.rotation * HeadLocalRotation;
        }
    }

    /// <summary>Géométrie des élévateurs, partagée par le pilote (poignées) et le suspentage.</summary>
    public static class RiserGeometry
    {
        public const float Length = 0.52f;     // mousqueton → maillons (bras hauts)
        public const float Spacing = 0.028f;   // écart avant/arrière entre les maillons A, B, C

        public static Vector3 ForeAft(Vector3 dir, Vector3 harnessFwd)
        {
            var f = Vector3.ProjectOnPlane(harnessFwd, dir);
            return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
        }

        /// <summary>Maillon en haut de l'élévateur (row 0 = A, 1 = B, 2 = C), raccourci par l'accélérateur.</summary>
        public static Vector3 Maillon(Vector3 carab, Vector3 dir, Vector3 harnessFwd, int row, float speedbar)
        {
            float shorten = row == 0 ? GliderPose.SpeedbarShortenA : row == 1 ? GliderPose.SpeedbarShortenB : 0f;
            return carab + dir * (Length - shorten * speedbar) + ForeAft(dir, harnessFwd) * (Spacing * (1 - row));
        }

        public static Vector3 Bottom(Vector3 carab, Vector3 dir, Vector3 harnessFwd, int row)
            => carab + dir * 0.035f + ForeAft(dir, harnessFwd) * (0.007f * (1 - row));

        public static Vector3 BrakePulley(Vector3 carab, Vector3 dir, Vector3 harnessFwd)
            => carab + dir * BrakePulleyAlongRiser + ForeAft(dir, harnessFwd) * (-Spacing - 0.018f);

        /// <summary>Poulie de frein : tout en haut de l'élévateur C, juste sous son maillon (0,52 m).</summary>
        public const float BrakePulleyAlongRiser = 0.46f;

        public static Vector3 SpeedPulley(Vector3 carab, Vector3 dir, Vector3 harnessFwd, float speedbar)
            => carab + dir * (0.20f - 0.05f * speedbar) + ForeAft(dir, harnessFwd) * (Spacing + 0.012f);
    }
}
