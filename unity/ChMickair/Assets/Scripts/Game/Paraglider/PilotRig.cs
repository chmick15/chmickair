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

    /// <summary>Morphologie du pilote (v27) : carrure (0,85 à 1,20, largeur des épaules, du buste et des bras) et longueur
    /// relative des membres (0,94 à 1,06, bras seulement : les jambes gardent leur longueur pour que les pieds restent au
    /// sol, l'ancre des pieds étant fixée par la simulation). Partagée par tous les pilotes et randonneurs de la scène,
    /// comme les couleurs.</summary>
    public struct PilotMorphology
    {
        public float Build, Limbs;
        public static PilotMorphology Default => new PilotMorphology { Build = 1f, Limbs = 1f };
        public bool Same(PilotMorphology o) => Build == o.Build && Limbs == o.Limbs;
    }

    /// <summary>Coiffure (v27) : FromSex garde le comportement v22 (cheveux longs pour Femme, mi-longs pour Homme) ;
    /// sinon la longueur choisie, quel que soit le sexe. Partagée par tous les pilotes de la scène.</summary>
    public enum PilotHair { FromSex, Short, Mid, Long }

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
        public float LeanDeg = 12f;            // buste penché en plus, du côté du virage
        public float ReclineDeg = 18f;         // dossier incliné en vol (buste légèrement penché vers l'arrière, réf. 42)
        public float ReclineSpeedbarDeg = 14f; // couché davantage sur l'accélérateur
        public float HeadStabilize = 0.6f;     // part du roulis/tangage du buste compensée par la tête
        public float CameraLeanFactor = 0.1f;  // part du déport latéral du buste suivie par la caméra (sinon la tête part vers l'élévateur intérieur)
        public float CameraHeadStabilize = 0.8f; // part du dossier incliné (tangage) compensée par la tête vue en 1re personne : horizon stable
        public float CameraRollFactor = 0.6f;    // part du roulis sellette + buste suivie par l'horizon en virage

        // Dimensions (m). Bras et longueur des membres suivent la morphologie (SetMorphology) ; les jambes gardent
        // leur longueur pour que les pieds restent au sol (ancre des pieds fixée par la simulation).
        static float UpperArm = 0.30f, Forearm = 0.27f, Thigh = 0.44f, Shin = 0.44f;
        /// <summary>Carrure (largeur) et longueur des bras courantes (morphologie, recalculées à chaque BuildParts).</summary>
        static float BodyW = 1f, ArmLen = 1f;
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
        const float BrakeHipX = 0.27f;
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
        const float UpperArmR = 0.052f, ForearmR = 0.038f, LineRadius = 0.0015f, RiserR = 0.011f, HoldRadius = 0.10f;
        // Attache au mousqueton : la suspente part du mousqueton, exemptée sur 6 cm (comme au banc).
        const float CarabExempt = 0.06f;
        // Marge visée entre bras et fil (m) : le coude la maximise ; sous cette marge, la main se décale (3 cm).
        const float ClearTarget = 0.03f;
        readonly List<Seg2> _obst = new List<Seg2>();
        // v27 : réutilisés à chaque image sans allocation (obstacles, bras, points de prise).
        readonly List<(float s, float e)> _ex = new List<(float s, float e)>();
        readonly ArmTarget[] _arms = new ArmTarget[2];
        static readonly Vector3[] _holds = new Vector3[4];
        static readonly Vector3[] _carabs = new Vector3[2];
        /// <summary>Poids de la préférence de coude (m par radian de cos) face à la marge aux obstacles : fixé avant chaque résolution.</summary>
        float _elbowPrefW = 0.002f;

        /// <summary>Cycle de marche / course au sol (pilote debout, voile posée ou gonflée) : phase (rad, 2π = deux pas)
        /// et vitesse sol (m/s), mises à jour par <see cref="AdvanceGait"/> depuis la vitesse de la simulation.</summary>
        public float GaitPhase { get; private set; }
        public float GaitSpeed { get; private set; }
        /// <summary>v10 : temps de pose cumulé (s), avancé par <see cref="AdvanceGait"/> — anime les micro-mouvements en vol
        /// (balancement des jambes pendantes) indépendamment du cycle de marche.</summary>
        public float PoseTime { get; private set; }

        /// <summary>Avance le cycle de marche : cadence de 0,55 cycle/s à l'arrêt, ≈ 1,5 cycle/s en course.</summary>
        public void AdvanceGait(float speed, float dt)
        {
            GaitSpeed = Mathf.Max(0f, speed);
            float cadence = 0.55f + 0.24f * GaitSpeed;
            GaitPhase = Mathf.Repeat(GaitPhase + 2f * Mathf.PI * cadence * Mathf.Max(0f, dt), 2f * Mathf.PI);
            PoseTime += Mathf.Max(0f, dt);   // v10 : horloge des micro-mouvements (vol comme au sol)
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
        public Vector3 CockpitLeft { get; private set; }
        public Vector3 CockpitRight { get; private set; }
        public Quaternion HeadLocalRotation { get; private set; } = Quaternion.identity;
        public IReadOnlyList<Renderer> HeadRenderers => _headRenderers;

        Vector3 _carabL0, _carabR0;
        Transform _backrest, _collar, _torso, _back, _backSides, _harness, _head, _cockpit, _bar, _legs;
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
        /// <summary>marche 1 : enveloppe skinnée — les maillages des membres deviennent des SkinnedMeshRenderer liés
        /// à leurs os (avec mélange 2 os aux coudes, genoux, épaules et hanches) : articulations lisses au lieu de
        /// segments rigides. Opt-in (false = rendu rigide d'origine, aucun changement). A activer avant la construction
        /// (inspector / AddComponent), l'enveloppe est créée à la fin du build.</summary>
        public bool PeauSkinee;
        readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _foot = new Transform[2];
        readonly List<Renderer> _headRenderers = new List<Renderer>();
        Material _pantsPatch, _harnSmooth, _rubber, _jacket, _pants, _skin, _hair, _lips, _glasses, _glove, _boot, _sole, _harn, _harnAcc, _web, _metal, _plastic, _screen, _toggle;
        Material _eyeWhite, _iris;   // v27 : yeux (blanc et iris), sous-maillages 10 et 11 de la tête
        /// <summary>v27 : clé du cache de maillages partagés, recalculée à chaque BuildParts (voir SharedMesh).</summary>
        string _meshKey;
        Material _helmet, _cap, _stickRed, _stickYellow, _stickBlue, _sunLens;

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
        /// <summary>Apparence du pilote (v22) : Homme (apparence de départ) ou Femme. Partagée par tous les pilotes et
        /// randonneurs de la scène. Femme : torse plus fin, poitrine, mâchoire plus fine, lèvres un peu plus marquées, cheveux
        /// plus longs (jusqu'au milieu du dos). Un changement refait les pilotes construits.</summary>
        public static PilotSex Sex = PilotSex.Man;
        static bool Woman => Sex == PilotSex.Woman;
        /// <summary>v27 : coiffure (voir PilotHair). FromSex suit le sexe ; sinon la longueur choisie s'applique aux deux.</summary>
        static PilotHair HairStyle = PilotHair.FromSex;
        static PilotHair HairNow => HairStyle == PilotHair.FromSex ? (Woman ? PilotHair.Long : PilotHair.Mid) : HairStyle;
        /// <summary>v27 : morphologie courante (carrure et longueur des membres), partagée par toute la scène.</summary>
        static PilotMorphology Morph = PilotMorphology.Default;

        /// <summary>Change la morphologie de tous les pilotes construits ; un pilote qui change est refait sur place.</summary>
        public static void SetMorphology(PilotMorphology m)
        {
            m.Build = Mathf.Clamp(m.Build, 0.85f, 1.2f);
            m.Limbs = Mathf.Clamp(m.Limbs, 0.94f, 1.06f);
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

        /// <summary>Teintes de peau et de cheveux (v27) : matériaux partagés comme les couleurs d'équipement ; les lèvres
        /// suivent la peau. Appelée avant ou après Build.</summary>
        public static void SetAppearance(Color skin, Color hair)
        {
            GliderMaterials.Lit("Skin", skin, 0.3f, 0f, 3, 10f, 0.15f).SetColor("_BaseColor", skin);
            var lips = Color.Lerp(skin, new Color(0.62f, 0.22f, 0.22f), 0.5f);
            GliderMaterials.Lit("Lips", lips, 0.5f, 0f, 0, 1f, 1f).SetColor("_BaseColor", lips);
            GliderMaterials.Lit("Hair", hair, 0.42f, 0f, 1, 40f, 0.5f).SetColor("_BaseColor", hair);
        }

        /// <summary>Change l'apparence de tous les pilotes construits ; un pilote qui change est refait sur place.</summary>
        public static void SetSex(PilotSex sex)
        {
            if (Sex == sex) return;
            Sex = sex;
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Live[i].Refit();
        }
        bool _isBuilt, _backrestOn = true, _sidesOn = true;
        readonly List<GameObject> _owned = new List<GameObject>();
        // v27 : les maillages des pièces sont partagés entre tous les pilotes de même configuration (SharedMesh) et ne
        // sont plus détruits avec chaque pilote — utile avec plusieurs compétiteurs et randonneurs en scène.
        static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        PilotHair _builtHair;
        PilotMorphology _builtMorph;
        Transform _softshell;
        Material _softMat;

        /// <summary>Maillage d'une pièce, partagé par tous les pilotes de même configuration (clé = configuration de
        /// BuildParts + nom de pièce). La géométrie d'une pièce ne dépend que de cette configuration ; les couleurs
        /// vivent dans les matériaux, déjà partagés par nom.</summary>
        Mesh SharedMesh(string name, MeshKit kit)
        {
            var key = _meshKey + "/" + name;
            if (MeshCache.TryGetValue(key, out var m) && m != null) return m;
            m = kit.ToMesh();
            m.name = name;
            MeshCache[key] = m;
            return m;
        }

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

        void Refit()
        {
            if (!_isBuilt || (_built == Styles && _builtAcc.Same(Accessories) && _builtSex == Sex
                           && _builtHair == HairNow && _builtMorph.Same(Morph))) return;
            foreach (var g in _owned) Discard(g);
            _owned.Clear();
            _headRenderers.Clear();
            LibererPeau();
            BuildParts();
        }

        /// <summary>marche 1 : active/désactive l'enveloppe skinnée à chaud (recrée le pilote si déjà construit).
        /// Pour les pilotes non encore construits, mettre <see cref="PeauSkinee"/> = true avant le build suffit.</summary>
        public void ActiverPeauSkinee(bool actif)
        {
            if (PeauSkinee == actif) return;
            PeauSkinee = actif;
            if (!_isBuilt) return;
            foreach (var g in _owned) Discard(g);
            _owned.Clear();
            _headRenderers.Clear();
            LibererPeau();
            BuildParts();
            ApplyPose(_derniere, _derniereL, _derniereR);
        }

        /// <summary>Libère les pièces du pilote (v20). v27 : les maillages sont partagés (SharedMesh) et restent au cache,
        /// seuls les objets sont détruits.</summary>
        void OnDestroy()
        {
            Live.Remove(this);
            ReleaseMeshes();
        }

        /// <summary>Détruit les pièces du pilote (v20). Appelé à la destruction et par le banc éditeur.</summary>
        public void ReleaseMeshes()
        {
            foreach (var g in _owned) Discard(g);
            _owned.Clear();
            LibererPeau();
        }

        /// <summary>marche 1 : détruit les clones de maillages de l'enveloppe skinnée (hors cache SharedMesh).
        /// Les SkinnedMeshRenderer sont sur les GO de _owned : détruits avec eux.</summary>
        void LibererPeau()
        {
            foreach (var m in _peauMeshes)
                if (m != null)
                {
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
            _peauMeshes.Clear();
            _peauFaite = false;
        }
        readonly List<Mesh> _peauMeshes = new List<Mesh>();

        static void Discard(GameObject g)
        {
            if (g == null) return;
            if (Application.isPlaying) Destroy(g);
            else DestroyImmediate(g);
        }


        void BuildParts()
        {
            _built = Styles;
            _builtAcc = Accessories;
            _builtSex = Sex;
            _builtHair = HairNow;
            _builtMorph = Morph;
            _isBuilt = true;
            var st = Styles;
            // v27 : dimensions recalculées depuis la morphologie (bras seulement pour la longueur, voir PilotMorphology).
            BodyW = Mathf.Clamp(Morph.Build, 0.85f, 1.2f);
            ArmLen = Mathf.Clamp(Morph.Limbs, 0.94f, 1.06f);
            UpperArm = 0.30f * ArmLen;
            Forearm = 0.27f * ArmLen;
            // v27 : clé du cache de maillages partagés (voir SharedMesh) : tout ce qui change la géométrie des pièces.
            _meshKey = $"{Hiker}|{ShowHarnessOnFoot}|{Styles}|{Accessories.Glasses}{Accessories.WristVario}{Accessories.Gps}{Accessories.Radio}{Accessories.Rescue}{Accessories.Anemometer}{Accessories.Flask}|{Sex}|{HairNow}|{BodyW:F3}|{ArmLen:F3}"
                     + $"|{_carabL0.x:F3},{_carabL0.y:F3},{_carabL0.z:F3},{_carabR0.x:F3},{_carabR0.y:F3},{_carabR0.z:F3}";
            _jacket = GliderMaterials.Lit("Jacket", Jacket, 0.2f, 0f, 1, 12f, 0.7f);     // veste : tissage toile, coutures
            _pants = GliderMaterials.Lit("Pants", Pants, 0.14f, 0f, 1, 12f, 0.7f);
            _pantsPatch = GliderMaterials.Lit("PantsPatch", Pants * 0.7f, 0.2f, 0f, 1, 30f, 0.6f);
            _skin = GliderMaterials.Lit("Skin", Skin, 0.3f, 0f, 3, 10f, 0.15f);
            _hair = GliderMaterials.Lit("Hair", Hair, 0.42f, 0f, 1, 40f, 0.5f);
            _lips = GliderMaterials.Lit("Lips", Lips, 0.5f, 0f, 0, 1f, 1f);
            _eyeWhite = GliderMaterials.Lit("EyeWhite", new Color(0.93f, 0.93f, 0.90f), 0.35f, 0f, 3, 30f, 0.3f);   // v27 : yeux
            _iris = GliderMaterials.Lit("Iris", new Color(0.23f, 0.16f, 0.11f), 0.2f, 0f, 3, 30f, 0.4f);
            _glasses = GliderMaterials.Lit("Glasses", new Color(0.02f, 0.025f, 0.03f), 0.95f, 0.4f, 0, 1f, 1f, true);   // visière teintée
            _helmet = GliderMaterials.Lit("Helmet", new Color(0.92f, 0.92f, 0.89f), 0.7f);
            _cap = GliderMaterials.Lit("Cap", new Color(0.10f, 0.20f, 0.15f), 0.3f, 0f, 3, 6f, 0.5f);
            _stickRed = GliderMaterials.Lit("StickerRed", new Color(0.85f, 0.14f, 0.10f), 0.5f);
            _stickYellow = GliderMaterials.Lit("StickerYellow", new Color(0.98f, 0.80f, 0.12f), 0.5f);
            _stickBlue = GliderMaterials.Lit("StickerBlue", new Color(0.12f, 0.36f, 0.86f), 0.5f);
            _glove = GliderMaterials.Lit("Glove", Glove, 0.36f, 0f, 3, 10f, 1.4f);       // gant : cuir, relief marqué
            _boot = GliderMaterials.Lit("Boot", Boot, 0.25f, 0f, 3, 5f, 0.8f);
            _sole = GliderMaterials.Lit("Sole", new Color(0.09f, 0.075f, 0.06f), 0.2f);
            _harn = GliderMaterials.Lit("Harness", HarnessColor, 0.22f, 0f, 4, 5f, 0.9f);
            _harnSmooth = GliderMaterials.Lit("HarnessSmooth", HarnessColor * 0.85f, 0.3f, 0f, 1, 30f, 0.5f);
            _harnAcc = GliderMaterials.Lit("HarnessAcc", HarnessAccent, 0.35f);
            _web = GliderMaterials.Lit("Webbing", new Color(0.04f, 0.04f, 0.045f), 0.25f, 0f, 2, 8f, 0.8f);
            _metal = GliderMaterials.Lit("Metal", new Color(0.78f, 0.79f, 0.81f), 0.82f, 1f);
            _plastic = GliderMaterials.Lit("Plastic", new Color(0.06f, 0.06f, 0.07f), 0.45f);
            _rubber = GliderMaterials.Lit("Rubber", new Color(0.05f, 0.045f, 0.04f), 0.15f, 0f, 3, 4f, 0.6f);
            _toggle = GliderMaterials.Lit("Toggle", new Color(0.12f, 0.12f, 0.13f), 0.4f);
            _screen = GliderMaterials.VarioScreenMaterial(1.2f, 1534, 36, 1.1f);   // v20 : texture créée une seule fois
            _softMat = GliderMaterials.Lit("Softshell", new Color(0.50f, 0.52f, 0.55f), 0.3f, 0f, 1, 12f, 0.6f);
            _sunLens = GliderMaterials.Lit("SunLens", new Color(0.95f, 0.45f, 0.10f), 0.25f);

            _harness = BuildHarness(st.Harness);
            // Accessoires sur la sellette (GPS) et sur la bretelle gauche (radio) : enfants du maillon, donc suivis par la pose.
            if (Accessories.Gps) AddAccessory(_harness, "GPS", GpsKit(), _plastic, _screen);
            // Secours équipé (v20) : le sac se porte sous la sellette, entre les jambes (repère sellette).
            if (Accessories.Rescue) AddAccessory(_harness, "Secours", RescueBagKit(), GliderMaterials.Lit("ReserveBag", new Color(0.82f, 0.22f, 0.16f), 0.4f), _web);
            // v21 : la poignée rouge du secours et sa sangle, sur la sellette devant (visibles de face, dans l'aperçu « Pilote entier »).
            if (Accessories.Rescue) AddAccessory(_harness, "PoigneeSecours", RescueHandleKit(), GliderMaterials.Lit("ReserveHandle", new Color(0.90f, 0.14f, 0.10f), 0.35f), _web);
            _back = BuildBack(st.Harness);
            _backrest = BuildBackrest(st.Harness);
            _backrestOn = st.Harness != ClothingStyle.HarnessLight;
            _legs = st.Harness == ClothingStyle.HarnessCocoon ? BuildLegFairing() : null;
            _collar = BuildCollar();
            _torso = BuildTorso(!Hiker, st.Jacket);
            if (Accessories.Radio) AddAccessory(_torso, "Radio", RadioKit(), _plastic, _toggle);
            // v25 : anémomètre sur la bretelle droite (mât et coupelles) et gourde sur la sellette, côté droit : visibles en vol et dans l'aperçu.
            if (Accessories.Anemometer) AddAccessory(_torso, "Anemometre", AnemometerKit(), _plastic, _screen);
            if (Accessories.Flask) AddAccessory(_harness, "Gourde", FlaskKit(), _plastic, _toggle);
            _softshell = st.Softshell == ClothingStyle.SoftNone ? null : BuildSoftshell(st.Softshell);
            _head = BuildHead(!Hiker, st.Helmet == ClothingStyle.HelmetFull);
            _cockpit = BuildCockpit();
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                _upper[i] = Limb("UpperArm" + Side(i), UpperArm, 0.050f, 0.045f, 0.040f, 0.038f, _jacket, 0.046f, false);
                _fore[i] = Limb("Forearm" + Side(i), Forearm, 0.039f, 0.036f, 0.030f, 0.027f, _jacket, 0.040f, true, true);
                _hand[i] = BuildGlove("Hand" + Side(i), side, st.Gloves);
                if (i == 0 && Accessories.WristVario) AddAccessory(_hand[i], "VarioPoignet", WristVarioKit(), _plastic, _screen);
                _handle[i] = _hand[i].Find("Poignee");
                _thigh[i] = BuildThigh("Thigh" + Side(i), side, st.Pants);
                _shin[i] = BuildShin("Shin" + Side(i), st.Pants);
                _foot[i] = BuildBoot("Foot" + Side(i), st.Shoes);
            }
            _bar = BuildBar();
            ApplyPose(default, Vector3.up, Vector3.up);
            if (PeauSkinee) ConstruirePeauSkinee();
        }

        // Contrat d'orientation (synchronisé avec proposition/apercu-pilote.html) : le rig est
        // construit face +z local et, Unity étant en main gauche, le côté GAUCHE anatomique du
        // pilote est en -x. side = -1 ("L") est toujours ce côté gauche : riserDirL, frein gauche,
        // bras gauche, jambe qui croise en virage à gauche. Ne jamais inverser ce repère dans le
        // code : si un jour le virage paraît en miroir en jeu, c'est le conteneur du rig qui est
        // tourné de 180° en lacet — corriger la rotation du conteneur, pas les formules ci-dessous.
        static string Side(int i) => i == 0 ? "L" : "R";

        Transform Part(string name, MeshKit kit, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            // Même couche que le pilote (l'aperçu ne rend que sa couche) : une pièce refaite après coup la garde.
            go.layer = gameObject.layer;
            _owned.Add(go);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = SharedMesh(name, kit);
            mr.sharedMaterials = mats;
            return go.transform;
        }

        // ---------- marche 1 : enveloppe skinnée (articulations lisses) ----------

        /// <summary>Liaison d'un maillage de membre vers un os voisin : au-dessus de B (Haut) ou en dessous de A,
        /// la part des poids maximale W est transférée progressivement à cet os (rampe lissée A → B, en z local).</summary>
        sealed class LienOs
        {
            public Transform Os;
            public float A, B, W;
            public bool Haut;
        }

        bool _peauFaite;
        GliderPose _derniere;
        Vector3 _derniereL = Vector3.up, _derniereR = Vector3.up;   // dernière pose appliquée (rebuild skinné)

        /// <summary>Convertit les 8 maillages de membres (bras, avant-bras, cuisse, tibia × 2) en SkinnedMeshRenderer
        /// liés à leurs transforms (qui restent les os pilotés par ApplyPose/Place). Chaque sommet garde l'os du
        /// segment auquel il appartient et cède une part de poids aux os voisins près des articulations : la flexion
        /// du coude / du genou / de l'épaule déforme le maillage au lieu de casser le membre en deux cylindres.
        /// Les maillages sont clonés par instance (les originaux partagés par le cache SharedMesh ne sont pas touchés).</summary>
        void ConstruirePeauSkinee()
        {
            if (_peauFaite) return;
            _peauFaite = true;
            for (int i = 0; i < 2; i++)
            {
                int s = i == 0 ? -1 : 1;
                Skinner(_upper[i], new[]
                {
                    new LienOs { Os = _torso, A = 0.00f, B = 0.06f, W = 0.40f, Haut = false },   // deltoïde suit le buste
                    new LienOs { Os = _fore[i], A = UpperArm - 0.06f, B = UpperArm, W = 0.50f, Haut = true },  // coude
                });
                Skinner(_fore[i], new[]
                {
                    new LienOs { Os = _upper[i], A = 0.00f, B = 0.06f, W = 0.50f, Haut = false },
                });
                Skinner(_thigh[i], new[]
                {
                    new LienOs { Os = _torso, A = 0.00f, B = 0.05f, W = 0.35f, Haut = false },   // hanche suit le bassin
                    new LienOs { Os = _shin[i], A = Thigh - 0.08f, B = Thigh, W = 0.45f, Haut = true },        // genou
                });
                Skinner(_shin[i], new[]
                {
                    new LienOs { Os = _thigh[i], A = 0.00f, B = 0.10f, W = 0.45f, Haut = false },
                });
            }
        }

        /// <summary>Skine un segment : os principal = le transform lui-même (index 0), os voisins = liens.
        /// Poids par sommet d'après son z local (0 à l'attache, len au bout), normalisés (≤ 4 os par sommet).</summary>
        void Skinner(Transform os, LienOs[] liens)
        {
            var mf = os.GetComponent<MeshFilter>();
            var mr = os.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return;
            var mesh = Instantiate(mf.sharedMesh);
            _peauMeshes.Add(mesh);
            var sommets = mesh.vertices;
            var osList = new List<Transform> { os };
            foreach (var l in liens)
                if (!osList.Contains(l.Os)) osList.Add(l.Os);
            var poids = new BoneWeight[sommets.Length];
            for (int v = 0; v < sommets.Length; v++)
            {
                float z = sommets[v].z;
                var couples = new List<(int idx, float w)>(liens.Length + 1);
                float somme = 0f;
                foreach (var l in liens)
                {
                    float t = (l.Haut ? Ramp(l.A, l.B, z) : 1f - Ramp(l.A, l.B, z)) * l.W;
                    if (t > 0.001f)
                    {
                        couples.Add((osList.IndexOf(l.Os), t));
                        somme += t;
                    }
                }
                couples.Add((0, Mathf.Max(0f, 1f - somme)));
                couples.Sort((a, b) => b.w.CompareTo(a.w));
                var bw = new BoneWeight();
                for (int c = 0; c < couples.Count && c < 4; c++)
                {
                    switch (c)
                    {
                        case 0: bw.boneIndex0 = couples[c].idx; bw.weight0 = couples[c].w; break;
                        case 1: bw.boneIndex1 = couples[c].idx; bw.weight1 = couples[c].w; break;
                        case 2: bw.boneIndex2 = couples[c].idx; bw.weight2 = couples[c].w; break;
                        case 3: bw.boneIndex3 = couples[c].idx; bw.weight3 = couples[c].w; break;
                    }
                }
                poids[v] = bw;
            }
            mesh.boneWeights = poids;
            var bind = new Matrix4x4[osList.Count];
            for (int b = 0; b < osList.Count; b++)
                bind[b] = osList[b].localToWorldMatrix.inverse;
            mesh.bindposes = bind;
            mr.enabled = false;
            var smr = os.gameObject.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.sharedMaterials = mr.sharedMaterials;
            smr.rootBone = transform;
            smr.bones = osList.ToArray();
            smr.quality = SkinQuality.Bone4;
            smr.updateWhenOffscreen = false;
        }

        /// <summary>Segment de membre le long de +Z (sphère d'articulation au départ si demandé). v27 : rayons élargis
        /// par la carrure (morphologie), la longueur étant déjà multipliée par l'appelant.</summary>
        Transform Limb(string name, float len, float r0x, float r0y, float r1x, float r1y, Material mat, float jointR, bool jointAtStart, bool cuff = false)
        {
            float bw = Mathf.Lerp(1f, BodyW, 0.7f);
            r0x *= bw; r0y *= bw; r1x *= bw; r1y *= bw; jointR *= bw;
            var k = new MeshKit();
            var zs = new List<float>();
            var rs = new List<Vector2>();
            var off = new List<Vector2>();
            const int n = 12;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                // galbe musculaire décalé vers le haut du segment + plis de manche
                float bulge = Mathf.Sin(Mathf.Pow(t, 0.7f) * Mathf.PI) * 0.09f * (1f - t);
                float fold = 0.025f * Mathf.Sin(t * 37f) * Mathf.Sin(t * Mathf.PI);
                zs.Add(t * len);
                rs.Add(new Vector2(Mathf.Lerp(r0x, r1x, t) * (1f + bulge + fold), Mathf.Lerp(r0y, r1y, t) * (1f + bulge * 1.3f - fold)));
                off.Add(new Vector2(0f, bulge * 0.01f));
            }
            k.LoftZ(zs, rs, 20, 2f, off);
            if (jointAtStart)
            {
                k.Ellipsoid(Vector3.zero, new Vector3(jointR, jointR, jointR * 1.08f), Quaternion.identity, 18, 12);
                // pli de coude / genou : bourrelet de tissu sur l'intérieur de l'articulation
                k.Torus(new Vector3(0f, 0f, 0.025f), Quaternion.identity, jointR * 0.92f, jointR * 0.18f, 24, 6, 1f);
            }
            if (cuff)
                k.Cylinder(new Vector3(0f, 0f, len - 0.035f), new Vector3(0f, 0f, len + 0.012f), r1x * 1.18f, r1x * 1.12f, 18);
            return Part(name, k, mat);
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
            // Quatre silhouettes (v23), reconnaissables de loin :
            //   légère réversible : assise fine et plate, petit sac dans le dos, sangles larges (pas de dossier ni de flancs) ;
            //   standard : assise et dossier moyens, protection dorsale discrète ;
            //   airbag : assise épaisse, gros airbag d'accent dans le dos et un boudin sous l'assise ;
            //   cocon : coque large autour de l'assise et des flancs ; le carénage des jambes est une pièce à part (BuildLegFairing).
            bool light = style == ClothingStyle.HarnessLight, airbag = style == ClothingStyle.HarnessAirbag;
            bool cocoon = style == ClothingStyle.HarnessCocoon;
            var k = new MeshKit(4);
            k.Sub = 0;
            // Cocon : coque lisse (matériau lisse), les autres sellettes sont matelassées.
            var shellMat = cocoon ? _harnSmooth : _harn;
            if (light)
            {
                k.Ellipsoid(new Vector3(0f, -0.07f, -0.10f), new Vector3(0.195f, 0.10f, 0.21f), Quaternion.Euler(-12f, 0f, 0f), 28, 18);
                k.RoundBox(new Vector3(0f, -0.07f, 0.10f), new Vector3(0.17f, 0.025f, 0.15f), Quaternion.identity, 4f);
                // Petit sac (dos, sous-maillage 3 : toile noire, comme les sangles) posé sur le haut du dos, avec son rabat
                // d'accent (sous-maillage 1).
                k.Sub = 3;
                k.RoundBox(new Vector3(0f, 0.24f, -0.205f), new Vector3(0.125f, 0.12f, 0.06f), Quaternion.Euler(-14f, 0f, 0f), 5f);
                k.Sub = 1;
                k.RoundBox(new Vector3(0f, 0.36f, -0.262f), new Vector3(0.112f, 0.030f, 0.010f), Quaternion.Euler(-14f, 0f, 0f), 3f);
                k.Sub = 0;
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
                k.Sub = 1;
                k.Ellipsoid(new Vector3(0f, 0.16f, -0.25f), new Vector3(0.215f, 0.26f, 0.13f), Quaternion.Euler(-20f, 0f, 0f), 26, 16);
                k.Ellipsoid(new Vector3(0f, -0.27f, -0.12f), new Vector3(0.20f, 0.08f, 0.20f), Quaternion.identity, 22, 12);
                k.Sub = 0;
            }
            // fesses / bassin (pantalon) dans l'assise
            k.Sub = 2;
            k.Ellipsoid(new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.165f, 0.10f, 0.13f), Quaternion.identity, 20, 12);
            var back = Part("HarnessBack", k, shellMat, _harnAcc, _pants, _web);
            // Flancs (coussins et anneaux) : une pièce à part, fixée à l'assise et cachée debout ; absente en légère. Le cocon a
            // des flancs lisses et sans anneaux (la coque enveloppe les cuisses).
            float sr = cocoon ? 1.25f : 1f;
            var sides = new MeshKit(2);
            foreach (int side in new[] { -1, 1 })
            {
                sides.Sub = 0;
                sides.Ellipsoid(new Vector3(side * 0.205f, 0.06f, -0.03f), new Vector3(0.04f * sr, 0.21f * sr, 0.23f * sr), Quaternion.identity, 20, 12);
                if (cocoon) continue;
                sides.Sub = 1;
                sides.Torus(new Vector3(side * 0.232f, 0.06f, -0.03f), Quaternion.Euler(0f, 90f, 0f), 0.205f * sr, 0.007f, 40, 6, 0.93f);
            }
            _backSides = Part("HarnessSides", sides, shellMat, _harnAcc);
            _backSides.SetParent(back, false);
            _sidesOn = !light;
            _backSides.gameObject.SetActive(_sidesOn);
            return back;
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
            var t = Part("HarnessBackrest", k, style == ClothingStyle.HarnessCocoon ? _harnSmooth : _harn, _harnAcc, _web);
            _headRenderers.Add(t.GetComponent<Renderer>());
            return t;
        }

        /// <summary>Carénage des jambes du cocon (v23) : une coque qui enveloppe les cuisses, de l'assise jusqu'aux genoux. Pièce
        /// à part, dans le repère de la sellette (ApplyPose la place au niveau des cuisses assises) ; matériau lisse de la sellette.</summary>
        Transform BuildLegFairing()
        {
            var k = new MeshKit(1);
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
            foreach (var t in new[] { _harness, _back, _backrest, _cockpit, _legs })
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
            k.LoftZ(new[] { 0f, 0.04f, 0.085f }, new[] { new Vector2(0.066f, 0.062f), new Vector2(0.063f, 0.060f), new Vector2(0.058f, 0.056f) }, 22, 2f,
                    null, false, false);
            k.Sub = 1;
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

        Transform BuildTorso(bool harness, ClothingStyle style)
        {
            // Repère buste : origine aux hanches, +Y le long du dos, +Z devant.
            var k = new MeshKit(5);
            float[,] sec = style == ClothingStyle.JacketAlpine ? WithLongHem(TorsoSec) : TorsoSec;
            var c = new List<Vector3>();
            var r = new List<Vector3>();
            var u = new List<Vector3>();
            var rad = new List<Vector2>();
            // Femme (v22) : taille plus fine (largeur × 0,84, épaisseur × 0,92) ; les épaules et les bras restent à leur place.
            // v27 : carrure (morphologie) : largeur et profondeur du buste.
            float wk = (Woman ? 0.84f : 1f) * BodyW, dk = (Woman ? 0.92f : 1f) * Mathf.Lerp(1f, BodyW, 0.5f);
            for (int i = 0; i < sec.GetLength(0); i++)
            {
                c.Add(new Vector3(0f, sec[i, 0], sec[i, 3]));
                r.Add(Vector3.right);
                u.Add(Vector3.back);
                rad.Add(new Vector2(sec[i, 1] * wk, sec[i, 2] * dk));
            }
            k.Sub = 0;
            k.Loft(c, r, u, rad, 28, 2.6f);
            // épaules (deltoïdes) et col montant (v27 : écart et galbe suivent la carrure)
            foreach (int side in new[] { -1, 1 })
                k.Ellipsoid(new Vector3(side * ShoulderX * BodyW, ShoulderY, ShoulderZ), new Vector3(0.056f * BodyW, 0.060f, 0.062f), Quaternion.identity, 18, 12);
            if (Woman)
                foreach (int side in new[] { -1, 1 })   // poitrine (femme, v22)
                    k.Ellipsoid(new Vector3(side * 0.056f, 0.40f, 0.100f), new Vector3(0.058f, 0.050f, 0.050f), Quaternion.identity, 14, 9);
            // ourlet de taille, poche de poitrine, coutures d'épaules
            k.Torus(new Vector3(0f, 0.06f, 0.006f), Quaternion.Euler(90f, 0f, 0f), 0.152f, 0.008f, 40, 6, 0.77f);
            k.RoundBox(new Vector3(0.085f, 0.36f, 0.135f), new Vector3(0.045f, 0.03f, 0.008f), Quaternion.Euler(-8f, 12f, 0f), 5f);
            if (style == ClothingStyle.JacketPro)
            {
                // Veste pro : deuxième poche de poitrine, à gauche
                k.RoundBox(new Vector3(-0.085f, 0.36f, 0.135f), new Vector3(0.045f, 0.03f, 0.008f), Quaternion.Euler(-8f, -12f, 0f), 5f);
                k.RoundBox(new Vector3(-0.085f, 0.20f, 0.128f), new Vector3(0.040f, 0.014f, 0.006f), Quaternion.identity, 3f);
            }
            // fermeture éclair (bande sombre devant)
            k.Sub = 3;
            k.Strap(new[] { new Vector3(0f, 0.08f, 0.126f), new Vector3(0f, 0.20f, 0.122f), new Vector3(0f, 0.32f, 0.140f), new Vector3(0f, 0.42f, 0.123f), new Vector3(0f, 0.52f, 0.068f) },
                    new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward, new Vector3(0, 0.5f, 1f) }, 0.012f, 0.004f);
            if (harness)
            {
                // bretelles de la sellette, sangle de poitrine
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
                k.RoundBox(new Vector3(-0.125f, 0.385f, 0.165f), new Vector3(0.028f, 0.055f, 0.017f), Quaternion.Euler(-12f, 0f, 0f), 4f);
                k.Cylinder(new Vector3(-0.135f, 0.43f, 0.162f), new Vector3(-0.14f, 0.55f, 0.15f), 0.006f, 0.004f, 8);
            }
            return Part("Torso", k, _jacket, _skin, _web, _plastic, _metal);
        }

        Transform BuildHead(bool helmet, bool full)
        {
            // Tête nue sous un casque de parapente : visage, cheveux longs qui sortent à l'arrière du casque, coque
            // claire (lisse, arrière plus bas), visière teintée devant les yeux, sangle sous le menton, autocollants.
            // Sous-maillages : 0 peau, 1 lèvres, 2 cheveux, 3 visière, 4 sangle, 5 coque, 6-8 autocollants,
            // 9 verres de lunettes (si lunettes), 10 blanc des yeux, 11 iris (v27).
            var k = new MeshKit(Accessories.Glasses ? 12 : 11);
            // Sub 0 : peau (crâne, visage, oreilles, cou)
            k.Sub = 0;
            k.Ellipsoid(Vector3.zero, new Vector3(0.076f, 0.100f, 0.094f), Quaternion.identity, 28, 18);
            // Femme (v22) : mâchoire plus fine.
            k.Ellipsoid(new Vector3(0f, -0.052f, 0.028f), Woman ? new Vector3(0.054f, 0.050f, 0.062f) : new Vector3(0.060f, 0.052f, 0.066f), Quaternion.identity, 20, 12);
            k.Ellipsoid(new Vector3(0f, -0.010f, 0.092f), new Vector3(0.0135f, 0.024f, 0.021f), Quaternion.Euler(-12f, 0f, 0f), 12, 8);
            k.Ellipsoid(new Vector3(0f, -0.088f, 0.070f), new Vector3(0.026f, 0.018f, 0.020f), Quaternion.identity, 12, 8);
            foreach (int side in new[] { -1, 1 })
            {
                k.Ellipsoid(new Vector3(side * 0.040f, -0.018f, 0.068f), new Vector3(0.026f, 0.020f, 0.022f), Quaternion.identity, 12, 8);   // pommettes
                k.Ellipsoid(new Vector3(side * 0.030f, 0.030f, 0.080f), new Vector3(0.026f, 0.010f, 0.016f), Quaternion.identity, 12, 6);    // arcades
                k.Ellipsoid(new Vector3(side * 0.077f, 0.0f, -0.005f), new Vector3(0.010f, 0.027f, 0.018f), Quaternion.Euler(0f, side * 15f, 0f), 10, 8);   // oreilles
            }
            // Sub 1 : lèvres
            k.Sub = 1;
            float lipK = Woman ? 1.2f : 1f;   // femme (v22) : lèvres un peu plus marquées
            k.Ellipsoid(new Vector3(0f, -0.048f, 0.088f), new Vector3(0.019f * lipK, 0.004f, 0.007f * lipK), Quaternion.identity, 12, 6);
            k.Ellipsoid(new Vector3(0f, -0.056f, 0.086f), new Vector3(0.016f * lipK, 0.004f, 0.007f * lipK), Quaternion.identity, 12, 6);
            // Sub 10-11 : yeux (v27), sous les arcades, alignés sur les verres des lunettes (±0,036), à fleur de la
            // surface du visage (le nez est à z 0,092) ; l'iris est légèrement en avant du blanc.
            k.Sub = 10;
            foreach (int side in new[] { -1, 1 })
                k.Ellipsoid(new Vector3(side * 0.034f, -0.006f, 0.084f), new Vector3(0.0105f, 0.008f, 0.006f), Quaternion.identity, 10, 6);
            k.Sub = 11;
            foreach (int side in new[] { -1, 1 })
                k.Ellipsoid(new Vector3(side * 0.034f, -0.006f, 0.0895f), new Vector3(0.0042f, 0.0042f, 0.0022f), Quaternion.identity, 8, 5);
            // Sub 2 : cheveux — calotte qui descend sur les tempes et la nuque, ligne de front en avant,
            // mèches longues tombant dans le dos et sur les épaules (hors du casque, à l'arrière).
            k.Sub = 2;
            k.Ellipsoid(new Vector3(0f, 0.026f, -0.008f), new Vector3(0.089f, 0.113f, 0.107f), Quaternion.identity, 36, 14, 0f, 90f,
                        lon => Mathf.Lerp(30f, -34f, (1f - Mathf.Cos(lon)) * 0.5f));
            foreach (int side in new[] { -1, 1 })
                k.Ellipsoid(new Vector3(side * 0.030f, 0.060f, 0.065f), new Vector3(0.02f, 0.004f, 0.005f), Quaternion.Euler(0f, 0f, side * -12f), 8, 4); // (ligne de front)
            for (int i = -5; i <= 5; i++)
            {
                float x = i * 0.0155f;
                float bend = 1f - Mathf.Abs(i) * 0.08f;
                var c = new List<Vector3>
                {
                    new Vector3(x * 0.9f, 0.098f, -0.030f),
                    new Vector3(x * 1.05f, 0.068f, -0.080f),
                    new Vector3(x * 1.15f * bend, -0.020f, -0.112f),
                    new Vector3(x * 1.2f * bend, -0.100f, -0.122f),
                };
                var rights = new List<Vector3> { Vector3.right, Vector3.right, Vector3.right, Vector3.right };
                var ups = new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                var rr = new List<Vector2> { new Vector2(0.0085f, 0.0085f), new Vector2(0.0090f, 0.0090f), new Vector2(0.0095f, 0.0090f), new Vector2(0.0085f, 0.0080f) };
                // v27 : longueur des mèches selon la coiffure (HairNow) — courte (nuque), mi-longue (épaules, ancien
                // défaut Homme), longue (milieu du dos, ancien défaut Femme). La mèche s'affine vers le bout.
                var hair = HairNow;
                if (hair != PilotHair.Short)
                {
                    c.Add(new Vector3(x * 1.3f * bend, -0.165f, -0.108f));
                    rights.Add(Vector3.right); ups.Add(Vector3.up);
                    rr.Add(new Vector2(0.0040f, 0.0040f));
                }
                if (hair == PilotHair.Long)
                {
                    c.Add(new Vector3(x * 1.38f * bend, -0.245f, -0.092f));
                    c.Add(new Vector3(x * 1.42f * bend, -0.300f, -0.070f));
                    rights.Add(Vector3.right); rights.Add(Vector3.right);
                    ups.Add(Vector3.up); ups.Add(Vector3.up);
                    rr.Add(new Vector2(0.0036f, 0.0036f)); rr.Add(new Vector2(0.0030f, 0.0030f));
                }
                k.Loft(c, rights, ups, rr, 6, 2f);
            }
            if (helmet)
            {
                // Sub 3 : visière (teintée) devant les yeux, qui épouse le front et les côtés du casque
                k.Sub = 3;
                k.Ellipsoid(new Vector3(0f, 0.018f, -0.012f), new Vector3(0.102f, 0.128f, 0.128f), Quaternion.identity, 24, 4, -10f, 12f, null, 2f, -0.95f, 0.95f);
                // Sub 4 : sangle de menton, des oreilles sous le menton
                k.Sub = 4;
                k.Strap(new[]
                {
                    new Vector3(-0.104f, -0.004f, -0.012f), new Vector3(-0.085f, -0.040f, 0.020f), new Vector3(-0.060f, -0.078f, 0.060f),
                    new Vector3(-0.025f, -0.100f, 0.085f), new Vector3(0f, -0.106f, 0.092f), new Vector3(0.025f, -0.100f, 0.085f),
                    new Vector3(0.060f, -0.078f, 0.060f), new Vector3(0.085f, -0.040f, 0.020f), new Vector3(0.104f, -0.004f, -0.012f),
                }, Same(9, new Vector3(0f, 0.25f, 1f)), 0.012f, 0.003f);
            }
            if (helmet)
            {
                // Sub 5 : coque (lisse), plus haute devant et sur le dessus, descend à l'arrière jusqu'à la nuque
                k.Sub = 5;
                var shellC = new Vector3(0f, 0.020f, -0.012f);
                var shellR = new Vector3(0.106f, 0.135f, 0.124f);
                k.Ellipsoid(shellC, shellR, Quaternion.identity, 36, 16, -30f, 90f, lon => Mathf.Lerp(-30f, 8f, (1f + Mathf.Cos(lon)) * 0.5f));
                if (full)
                {
                    // Casque intégral : menton (la coque descend devant la bouche et le menton, les lèvres et le menton y entrent)
                    k.Ellipsoid(new Vector3(0f, -0.052f, 0.060f), new Vector3(0.080f, 0.060f, 0.066f), Quaternion.identity, 24, 12);
                }
                // Sub 6-8 : autocollants (rouge, jaune, bleu) collés sur la coque
                Sticker(k, 6, shellC, shellR, 18f, 1.00f, 0.034f, 0.020f);
                Sticker(k, 6, shellC, shellR, 34f, -0.62f, 0.024f, 0.012f);
                Sticker(k, 7, shellC, shellR, 26f, -1.12f, 0.018f, 0.030f);
                Sticker(k, 8, shellC, shellR, 52f, 2.45f, 0.020f, 0.018f);
            }
            else
            {
                // Casquette : calotte souple au-dessus des cheveux (sous-maillage 5), visière courte devant.
                k.Sub = 5;
                k.Ellipsoid(new Vector3(0f, 0.024f, -0.010f), new Vector3(0.097f, 0.122f, 0.115f), Quaternion.identity, 36, 12, -4f, 90f);
                k.RoundBox(new Vector3(0f, 0.040f, 0.088f), new Vector3(0.066f, 0.0045f, 0.040f), Quaternion.Euler(-10f, 0f, 0f), 4f);
            }
            if (Accessories.Glasses)
            {
                // Lunettes de soleil : sous-maillage 9 (verres orangés), monture en 4 (sangle, noire). Sur le casque, perchées
                // sur la coque au-dessus de la visière ; sans casque, sur le nez, devant les yeux.
                k.Sub = 9;
                if (helmet) SunLenses(k, 0.118f, 0.100f); else SunLenses(k, 0.012f, 0.094f);
                k.Sub = 4;
                k.Box(new Vector3(0f, helmet ? 0.118f : 0.012f, helmet ? 0.100f : 0.094f) + Vector3.forward * 0.002f, new Vector3(0.018f, 0.004f, 0.004f), Quaternion.identity);
            }
            var mats = new List<Material> { _skin, _lips, _hair, _glasses, _web, helmet ? _helmet : _cap, _stickRed, _stickYellow, _stickBlue };
            if (Accessories.Glasses) mats.Add(_sunLens);
            else mats.Add(_web);        // v27 : sous-maillage 9 inutilisé sans lunettes (blanc et iris en 10-11)
            mats.Add(_eyeWhite);
            mats.Add(_iris);
            var t = Part("Head", k, mats.ToArray());
            _headRenderers.Add(t.GetComponent<Renderer>());
            return t;
        }

        /// <summary>Deux verres ovales (écart des yeux ±0,036 m) à la hauteur y et à l'avant z.</summary>
        static void SunLenses(MeshKit k, float y, float z)
        {
            foreach (int side in new[] { -1, 1 })
                k.Ellipsoid(new Vector3(side * 0.036f, y, z), new Vector3(0.026f, 0.014f, 0.0045f), Quaternion.identity, 14, 8);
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
        void AddAccessory(Transform parent, string name, MeshKit k, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = gameObject.layer;
            _owned.Add(go);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = SharedMesh(name, kit);
            mr.sharedMaterials = mats;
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
            k.RoundBox(Vector3.zero, new Vector3(0.165f, 0.052f, 0.085f), Quaternion.identity, 3.5f);
            k.Sub = 1;
            k.RoundBox(new Vector3(0f, 0.044f, 0f), new Vector3(0.16f, 0.012f, 0.08f), Quaternion.identity, 6f);
            // vario
            k.Sub = 2;
            k.RoundBox(new Vector3(0.02f, 0.066f, -0.005f), new Vector3(0.058f, 0.013f, 0.042f), Quaternion.identity, 6f);
            // écran (quad avec UV explicites, lisible depuis le pilote)
            k.Sub = 3;
            float w = 0.047f, d = 0.031f, y = 0.0795f;
            var o = new Vector3(0.02f, y, -0.005f);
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
            GliderMaterials.Lit("Cap", helmet, 0.3f, 0f, 3, 6f, 0.5f).SetColor("_BaseColor", helmet);
        }

        /// <summary>Couleurs du pantalon, des chaussures et de la veste de marche (mêmes matériaux partagés que le pilote).</summary>
        public static void SetWearColors(Color pants, Color boot, Color softshell)
        {
            GliderMaterials.Lit("Pants", pants, 0.14f, 0f, 1, 12f, 0.7f).SetColor("_BaseColor", pants);
            GliderMaterials.Lit("PantsPatch", pants * 0.7f, 0.2f, 0f, 1, 30f, 0.6f).SetColor("_BaseColor", pants * 0.7f);
            GliderMaterials.Lit("Boot", boot, 0.25f, 0f, 3, 5f, 0.8f).SetColor("_BaseColor", boot);
            GliderMaterials.Lit("Softshell", softshell, 0.3f, 0f, 1, 12f, 0.6f).SetColor("_BaseColor", softshell);
        }

        /// <summary>Couleur de la sellette (article de la boutique) : même matériau partagé que la sellette du pilote.</summary>
        public static void SetHarnessColor(Color harness)
        {
            GliderMaterials.Lit("Harness", harness, 0.22f, 0f, 4, 5f, 0.9f).SetColor("_BaseColor", harness);
            // Pièces lisses (coque du cocon, son carénage) : même couleur, un ton plus sombre comme à la création.
            GliderMaterials.Lit("HarnessSmooth", harness * 0.85f, 0.3f, 0f, 1, 30f, 0.5f).SetColor("_BaseColor", harness * 0.85f);
        }

        Transform BuildGlove(string name, int side, ClothingStyle style)
        {
            // Repère main : origine au poignet, +Z vers la poignée, +Y dos de la main, paume vers −Y.
            var k = new MeshKit(3);
            k.Sub = 0;
            k.Cylinder(new Vector3(0, 0, -0.055f), new Vector3(0, 0, 0.012f), 0.035f, 0.032f, 18);
            if (style == ClothingStyle.GlovesLeather)
                k.Cylinder(new Vector3(0, 0, -0.105f), new Vector3(0, 0, -0.045f), 0.046f, 0.041f, 18);   // manchette de cuir
            float thick = style == ClothingStyle.GlovesThermal ? 1.3f : 1f;
            k.RoundBox(new Vector3(0f, -0.004f, 0.040f), new Vector3(0.037f * (thick > 1f ? 1.15f : 1f), 0.018f * thick, 0.040f), Quaternion.identity, 3f);
            float[] fx = { -0.027f, -0.009f, 0.009f, 0.027f };
            float[] fr = { 0.0078f, 0.0086f, 0.0086f, 0.0080f };
            var hc = HandGrip;
            for (int f = 0; f < 4; f++)
            {
                var c = new List<Vector3>();
                var r = new List<Vector3>();
                var u = new List<Vector3>();
                var rad = new List<Vector2>();
                const int steps = 7;
                float R = 0.025f;
                for (int i = 0; i <= steps; i++)
                {
                    float th = Mathf.Lerp(-0.25f, 3.6f, i / (float)steps);
                    var p = hc + new Vector3(fx[f], R * Mathf.Cos(th), R * Mathf.Sin(th));
                    var tan = new Vector3(0f, -Mathf.Sin(th), Mathf.Cos(th));
                    c.Add(p);
                    r.Add(Vector3.right);
                    u.Add(Vector3.Cross(tan, Vector3.right));
                    float rr = fr[f] * thick * (i == steps ? 0.85f : 1f);
                    rad.Add(new Vector2(rr, rr * 0.92f));
                }
                k.Loft(c, r, u, rad, 10);
            }
            // pouce
            float tx = -side;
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
            var t = Part(name, k, _glove, _toggle, _harnAcc);
            // Poignée de frein (dans le poing) : objet à part, enfant de la main, pour pouvoir la masquer (ShowBrakeHandles).
            var kh = new MeshKit(2);
            kh.Cylinder(hc + new Vector3(-0.060f, 0f, 0f), hc + new Vector3(0.060f, 0f, 0f), 0.011f, 0.011f, 14);
            kh.Sub = 1;
            kh.Sphere(hc + new Vector3(-0.062f, 0f, 0f), 0.012f, 10, 6);
            kh.Sphere(hc + new Vector3(0.062f, 0f, 0f), 0.012f, 10, 6);
            var hm = SharedMesh("Poignee", kh);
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
            k.LoftZ(new[] { -0.02f, 0.10f, 0.22f, 0.34f, 0.44f },
                    new[] { new Vector2(0.084f * g, 0.080f * g), new Vector2(0.085f * g, 0.080f * g), new Vector2(0.078f * g, 0.072f * g),
                            new Vector2(0.066f * g, 0.062f * g), new Vector2(0.058f * g, 0.056f * g) }, 20);
            k.Sub = 1;
            k.Torus(new Vector3(0f, 0f, 0.13f), Quaternion.identity, 0.084f * g, 0.006f, 28, 6, 0.95f);
            k.Sub = 2;
            if (style == ClothingStyle.PantsCargo)
                k.RoundBox(new Vector3(side * 0.092f, -0.02f, 0.25f), new Vector3(0.022f, 0.058f, 0.058f), Quaternion.identity, 4f);   // poche cargo
            if (style == ClothingStyle.PantsTech)
                k.Torus(new Vector3(0f, 0f, 0.39f), Quaternion.identity, 0.062f, 0.005f, 24, 6, 1f);                                  // bande de genou
            return Part(name, k, _pants, _web, _pantsPatch);
        }

        Transform BuildShin(string name, ClothingStyle style)
        {
            float g = style == ClothingStyle.PantsTech ? 0.93f : style == ClothingStyle.PantsCargo ? 1.10f : 1f;
            var k = new MeshKit(2);
            k.LoftZ(new[] { 0f, 0.12f, 0.28f, 0.44f },
                    new[] { new Vector2(0.056f * g, 0.058f * g), new Vector2(0.058f * g, 0.064f * g), new Vector2(0.047f * g, 0.050f * g),
                            new Vector2(0.044f * g, 0.046f * g) }, 18);
            k.Sphere(Vector3.zero, 0.059f * g, 16, 10);
            k.Sub = 1;
            k.Ellipsoid(new Vector3(0f, 0.022f, 0.02f), new Vector3(0.05f * g, 0.04f * g, 0.06f), Quaternion.Euler(-20f, 0f, 0f), 16, 10);   // genou
            if (style == ClothingStyle.PantsCargo)
                k.RoundBox(new Vector3(0f, 0.20f, 0.060f), new Vector3(0.030f, 0.050f, 0.016f), Quaternion.identity, 3f);             // poche de mollet
            if (style == ClothingStyle.PantsTech)
                k.Ellipsoid(new Vector3(0f, 0.04f, 0.03f), new Vector3(0.062f, 0.050f, 0.050f), Quaternion.Euler(-20f, 0f, 0f), 16, 10); // panneau de genou
            return Part(name, k, _pants, _pantsPatch);
        }

        Transform BuildBoot(string name, ClothingStyle style)
        {
            // Repère pied : origine à la cheville, +Z vers la pointe, +Y vers le tibia.
            // Formes : basses (tige à la cheville, baskets), montantes (départ), randonnée (tige haute, plus large).
            bool low = style == ClothingStyle.ShoesLow, hike = style == ClothingStyle.ShoesHike;
            float top = low ? 0.05f : hike ? 0.165f : 0.135f, wide = hike ? 1.12f : 1f;
            var k = new MeshKit(5);
            k.Sub = 0;
            k.Cylinder(new Vector3(0f, -0.03f, -0.005f), new Vector3(0f, top, 0f), 0.056f * wide, 0.051f * wide, 18);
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
            k.LoftZ(z, rad, 20, 2.4f, off);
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
            k.Ellipsoid(new Vector3(0f, -0.052f, -0.068f), new Vector3(0.045f, 0.030f, 0.022f), Quaternion.identity, 16, 8);
            k.Sub = 3;
            k.Torus(new Vector3(0f, top - 0.003f, 0f), Quaternion.Euler(90f, 0f, 0f), 0.051f * wide, 0.011f, 24, 8, 1f);
            k.Sub = 4;
            foreach (int sd in new[] { -1, 1 })
                for (int i = 0; i < (low ? 0 : 3); i++)
                    k.Sphere(new Vector3(sd * 0.026f, 0.05f + i * 0.03f, 0.05f), 0.0045f, 8, 5);
            return Part(name, k, _boot, _rubber, _web, _sole, _metal);
        }

        /// <summary>Veste de marche (calque sur le buste) : coupe-vent mince, softshell à coutures, doudoune matelassée.
        /// Même calage que le buste (ApplyPose), légèrement plus ample ; visible en vol comme à pied.</summary>
        Transform BuildSoftshell(ClothingStyle style)
        {
            float grow = style == ClothingStyle.SoftDown ? 0.034f : style == ClothingStyle.SoftShell ? 0.016f : 0.010f;
            var k = new MeshKit(2);
            var c = new List<Vector3>();
            var r = new List<Vector3>();
            var u = new List<Vector3>();
            var rad = new List<Vector2>();
            for (int i = 0; i < 6; i++)
            {
                c.Add(new Vector3(0f, TorsoSec[i, 0], TorsoSec[i, 3]));
                r.Add(Vector3.right);
                u.Add(Vector3.back);
                rad.Add(new Vector2(TorsoSec[i, 1] + grow, TorsoSec[i, 2] + grow));
            }
            k.Sub = 0;
            k.Loft(c, r, u, rad, 28, 2.6f);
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
            foreach (var s in _obst) best = Mathf.Min(best, SegDist(a, b, s.A, s.B) - r - s.R);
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
            ex.Sort((p, q) => p.s.CompareTo(q.s));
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

        /// <summary>Rampe lissée de a à b (0 avant a, 1 après b) — même définition que GliderSimAdapter.Ramp (v10).</summary>
        static float Ramp(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Applique les commandes. riserDir* : direction mousqueton → voile (repère parent).</summary>
        /// <summary>Hauteur du sol dans le repère pilote (pieds posés, voile étalée) : −0,95 m.</summary>
        const float FeetLocalY = -0.95f;

        public void ApplyPose(GliderPose pose, Vector3 riserDirL, Vector3 riserDirR)
        {
            _derniere = pose; _derniereL = riserDirL; _derniereR = riserDirR;
            float ws = pose.Standing ? 0f : Mathf.Clamp(pose.WeightShift, -1f, 1f);
            float sb = pose.Standing ? 0f : Mathf.Clamp01(pose.Speedbar);
            float dissym = Mathf.Clamp01(pose.BrakeRight) - Mathf.Clamp01(pose.BrakeLeft);   // v10 : dissymétrie de freins (virage)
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
            hipC = Vector3.Lerp(hipC, mid + new Vector3(0f, -0.87f, 0.02f), kn);
            // Marche / course au sol : pilote debout, ni agenouillé, ni couché, ni rangé.
            bool walking = pose.Standing && !Hiker && !pose.Lying && pose.LyingFraction <= 0f && !pose.WingPacked && !pose.Stowing && kn <= 0f;
            // Mains sur les élévateurs A seulement en mouvement (à l'arrêt, elles restent devant le bassin).
            bool moving = walking && GaitSpeed > 0.3f;
            float amp = walking ? Mathf.Clamp01(GaitSpeed) : 0f;                 // pleine amplitude dès 1 m/s
            float run = walking ? Mathf.Clamp01((GaitSpeed - 2f) / 2f) : 0f;    // 0 = pas, 1 = course (≥ 4 m/s)
            float ph = GaitPhase;
            // Relevé (couché → debout, LyingFraction 1 → 0) : les jambes se replient au milieu du mouvement.
            float rise = pose.Standing && !pose.Lying && pose.LyingFraction > 0f && pose.LyingFraction < 1f
                ? Mathf.Sin(Mathf.PI * pose.LyingFraction) : 0f;
            if (walking) hipC += Vector3.up * (0.018f * amp * Mathf.Cos(2f * ph));   // rebond du bassin à chaque pas
            float runLean = amp * (4f + 11f * run);                              // buste penché vers l'avant (°)
            float recline = Mathf.Lerp(pose.Standing ? 4f : ReclineDeg + sb * 8f, -12f, kn);
            if (walking) recline = -runLean;
            var qBack = qH * Quaternion.Euler(-recline, 0f, 0f);
            float lean = float.IsNaN(pose.TorsoLeanDeg) || pose.TorsoLeanDeg == 0f ? ws * LeanDeg : pose.TorsoLeanDeg;
            if (pose.Standing) lean = walking ? amp * 2f * Mathf.Sin(2f * ph) : 0f;   // roulis de la foulée
            var qTorso = qBack * Quaternion.Euler(0f, 0f, -lean);
            var right = qH * Vector3.right;
            var fwd = qH * Vector3.forward;
            var up = qH * Vector3.up;

            _harness.localPosition = mid;
            _harness.localRotation = qH;
            _back.localPosition = hipC;
            _back.localRotation = qBack;
            _torso.localPosition = hipC;
            _torso.localRotation = qTorso;
            if (_softshell != null)
            {
                _softshell.localPosition = hipC;
                _softshell.localRotation = qTorso;
            }
            _backrest.localPosition = hipC;
            _backrest.localRotation = qBack;
            _collar.localPosition = hipC + qTorso * new Vector3(0f, 0.50f, -0.004f);
            _collar.localRotation = qTorso * Quaternion.Euler(-90f, 0f, 0f);
            _cockpit.localPosition = hipC + qH * new Vector3(0f, 0.13f + sb * 0.02f, 0.31f);
            _cockpit.localRotation = qH * Quaternion.Euler(-22f - sb * 8f, 0f, 0f);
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
            _cockpit.gameObject.SetActive(!Hiker && !pose.Standing);
            _backrest.gameObject.SetActive(shell && _backrestOn);
            _backSides.gameObject.SetActive(!pose.Standing && _sidesOn);
            _back.gameObject.SetActive(shell);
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
            var neck = hipC + qTorso * new Vector3(0f, 0.585f, 0f);
            var headC = neck + qHead * new Vector3(0f, 0.105f, 0.008f);
            _head.localPosition = headC;
            _head.localRotation = qHead;
            // Caméra 1re personne : même tête, mais n'emporte qu'une part du déport du buste
            // (sinon la tête « colle » à l'élévateur intérieur en virage) ; roulis de la sellette conservé.
            var qTorsoCam = qBack * Quaternion.Euler(0f, 0f, -lean * CameraLeanFactor);
            var neckCam = hipC + qTorsoCam * new Vector3(0f, 0.585f, 0f);
            // Orientation de la caméra : roulis partiel du buste (l'horizon s'incline en virage),
            // dossier compensé à CameraHeadStabilize (la tête regarde l'horizon, pas le ciel).
            float camRoll = -(ws * HarnessRollDeg + lean) * CameraRollFactor;
            float camTilt = -recline * (1f - CameraHeadStabilize);
            var qHeadCam = Quaternion.Euler(0f, 0f, camRoll) * Quaternion.Euler(camTilt, 0f, 0f)
                           * Quaternion.Euler(0f, pose.LookYaw, 0f) * Quaternion.Euler(-pose.LookPitch, 0f, 0f);
            EyeLocal = neckCam + qHeadCam * new Vector3(0f, 0.127f, 0.083f);
            HeadLocalRotation = qHeadCam;

            // Bras : poignées de frein (course des mains 0 → 80 cm, de la poulie C à la hanche / sous l'assise).
            var tR = qTorso * Vector3.right;
            var tU = qTorso * Vector3.up;
            var tF = qTorso * Vector3.forward;
            // 1. Mains : point de prise (poignée, ou élévateur A tenu au gonflage / à la course), poignet, épaule.
            var arms = _arms;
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
                    var h1 = hipC + qH * new Vector3(side * BrakeHipX, 0.02f, 0f);
                    grip = Vector3.Lerp(h0, h1, b);
                    grip += (fwd * SpeedHandOffset.z + up * SpeedHandOffset.y + right * (side * SpeedHandOffset.x)) * sb;
                }
                // Oreilles : les mains tiennent les A extérieures (élévateur A, ≈ 44 cm au-dessus de la sellette), bras
                // hauts, au-dessus des épaules, sans croiser les bras ; la main se referme sur l'élévateur.
                // Relevé : les mains poussent sur le sol, devant le corps.
                if (rise > 0f) grip = Vector3.Lerp(grip, hipC + new Vector3(side * 0.32f, 0.25f, 0.12f), rise * 0.8f);
                float ear = pose.Standing || pose.HoldRisers ? 0f : Mathf.Clamp01(pose.BigEars);
                if (ear > 0f)
                {
                    var earGrip = carab + rdir * EarGripAlongM + right * side * EarGripOutM + fwd * EarGripForwardM;
                    grip = Vector3.Lerp(grip, earGrip, ear);
                }
                // Vol : poing vertical, pouce en haut ; dos de la main vers l'extérieur et un peu vers l'arrière, paume
                // vers l'intérieur et l'avant (référence client, le poignet reste droit).
                bool flightHand = !pose.Standing && !pose.HoldRisers;
                var lineDir = (pulley - grip).normalized;
                if (pose.HoldRisers || moving) lineDir = rdir;   // poing serré sur l'élévateur, pouce vers l'avant
                else if (pose.Standing) lineDir = Vector3.Slerp(up, lineDir, 0.4f).normalized;
                else lineDir = up;
                if (ear > 0f) lineDir = Vector3.Slerp(lineDir, rdir, ear).normalized;
                var dorsal = flightHand
                    ? Vector3.ProjectOnPlane(right * side - fwd * 0.4f, lineDir).normalized
                    : Vector3.ProjectOnPlane(fwd * 0.7f + right * side * 0.5f, lineDir).normalized;
                var qHand = Quaternion.LookRotation(lineDir, dorsal);
                var wristTarget = grip - qHand * HandGrip;
                float seatK = pose.Standing ? 0f : 1f;
                var shoulder = hipC + qBack * new Vector3(side * ShoulderX * BodyW, Mathf.Lerp(ShoulderY, ShoulderYSeat, seatK), Mathf.Lerp(ShoulderZ, ShoulderZSeat, seatK));
                arms[i] = new ArmTarget
                {
                    Side = side, Carab = carab, RiserDir = rdir, Pulley = pulley, Grip = grip, Wrist = wristTarget,
                    Shoulder = shoulder, QHand = qHand, Outward = tR * side,
                    Gonflage = pose.HoldRisers || moving,
                };
            }

            // 2. Obstacles des bras : élévateurs A, B, C et freins (tronçon tenu dans la main, à 10 cm des points de
            // prise, exempté), drisse d'accélérateur au sol (debout : barreau au sol → poulie de sellette, hors des cuisses).
            // v27 : tableaux réutilisés d'une image à l'autre (zéro allocation par image).
            _holds[0] = arms[0].Grip; _holds[1] = arms[1].Grip; _holds[2] = arms[0].Wrist; _holds[3] = arms[1].Wrist;
            _carabs[0] = arms[0].Carab; _carabs[1] = arms[1].Carab;
            var holds = _holds;
            var carabs = _carabs;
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
                var elbow = SolveElbow(a.Shoulder, a.Wrist, pref, out var wrist, out float score);
                if (score < ClearTarget)
                {
                    var shifts = new[] { a.Outward, -a.Outward, tF, -tF, tU, -tU };
                    foreach (var sh in shifts)
                    {
                        var t2 = a.Wrist + sh * 0.05f;
                        var e2 = SolveElbow(a.Shoulder, t2, pref, out var w2, out float s2);
                        if (s2 > score) { score = s2; elbow = e2; wrist = w2; }
                    }
                }
                Place(_upper[i], a.Shoulder, elbow, tF);
                Place(_fore[i], elbow, wrist, tF);
                _hand[i].localPosition = wrist;
                _hand[i].localRotation = a.QHand;
                if (_handle[i] != null && _handle[i].gameObject.activeSelf != ShowBrakeHandles) _handle[i].gameObject.SetActive(ShowBrakeHandles);
                var g = wrist + a.QHand * HandGrip;
                if (a.Side < 0) GripLeft = g; else GripRight = g;
            }

            // Jambes : pliées sur le barreau, tendues à l'accélérateur ; suivent la sellette.
            Vector3 barC = Vector3.zero;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var hipJ = hipC + right * (side * 0.095f);
                Vector3 ankleT;
                Vector3 footZ;
                float toePitch = 0f;
                float crois = 0f;   // v11 : poids du croisement de cette jambe (0 = jamais croisée) — pend le pied
                if (kn > 0.5f)
                {
                    // Genoux au sol : tibias couchés en arrière, pieds pointes vers l'arrière.
                    ankleT = new Vector3(side * 0.11f, FeetLocalY + 0.05f, hipC.z - 0.40f);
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
                    var stand = new Vector3(side * 0.11f, FeetLocalY + 0.09f + lift, 0.02f + stride * Mathf.Sin(a));
                    ankleT = rise > 0f ? Vector3.Lerp(stand, new Vector3(side * 0.12f, -0.55f, 0.30f), rise * 0.85f) : stand;
                }
                else
                {
                    var local = Vector3.Lerp(
                        new Vector3(side * 0.12f + ws * 0.10f, -0.45f, 0.46f),
                        new Vector3(side * 0.10f + ws * 0.06f, -0.27f, 0.83f), sb);
                    bool crisp = !pose.Lying && pose.LyingFraction <= 0f;   // v10 : ni crash ni relevé
                    if (crisp)
                    {
                        // Jambes pendantes vivantes : balancement lent désynchronisé gauche/droite (v10).
                        local.z += 0.03f * Mathf.Sin(PoseTime * 1.25f + side * 1.7f);
                        local.y += 0.012f * Mathf.Sin(PoseTime * 1.7f + side * 2.3f);
                        // Détente en vol droit : chevilles légèrement croisées, l'une posée au-dessus de l'autre ;
                        // écart garanti (0,15 à 0,234 m selon le roulis) : les semelles ne se touchent jamais (v10).
                        float wR = (1f - Ramp(0.05f, 0.25f, Mathf.Abs(dissym))) * (1f - Ramp(0.2f, 0.5f, sb));
                        if (wR > 0f)
                        {
                            local.x = Mathf.Lerp(local.x, side * (0.075f + 0.042f * Mathf.Abs(ws)), wR);
                            local.z += (side > 0 ? 0.09f : -0.025f) * wR;
                            local.y += (side > 0 ? 0.028f : 0f) * wR;
                            crois = Mathf.Max(crois, 0.3f * wR);
                        }
                        // Virage appuyé : la jambe intérieure croise par-dessus l'autre pour accentuer l'appui. Sa cible
                        // est ancrée sur le pied extérieur réel (mêmes formules) : +28 cm au-dessus, +18 cm en dehors,
                        // +30 cm en avant — croisement amplifié (déclenché plus tôt), rotation intérieure réduite
                        // (incline allégé, pied moins tourné) ; passage garanti au-dessus de la botte et du tibia
                        // adverse (v14, audit 6 480 cas, 0 collision).
                        float wC = Ramp(0.10f, 0.55f, Mathf.Abs(dissym)) * (1f - Ramp(0.3f, 0.7f, sb));
                        if (wC > 0f && -Mathf.Sign(dissym) * side > 0f)
                        {
                            int os = -side;
                            var outer = Vector3.Lerp(
                                new Vector3(os * 0.12f + ws * 0.10f, -0.45f, 0.46f),
                                new Vector3(os * 0.10f + ws * 0.06f, -0.27f, 0.83f), sb);
                            outer.z += 0.03f * Mathf.Sin(PoseTime * 1.25f + os * 1.7f);
                            outer.y += 0.012f * Mathf.Sin(PoseTime * 1.7f + os * 2.3f);
                            float wRo = (1f - Ramp(0.05f, 0.25f, Mathf.Abs(dissym))) * (1f - Ramp(0.2f, 0.5f, sb));
                            if (wRo > 0f)
                            {
                                outer.x = Mathf.Lerp(outer.x, os * (0.075f + 0.042f * Mathf.Abs(ws)), wRo);
                                outer.z += (os > 0 ? 0.09f : -0.025f) * wRo;
                                outer.y += (os > 0 ? 0.028f : 0f) * wRo;
                            }
                            // Cohérence avec l'appui : le pied croisé glisse vers l'intérieur du virage (le côté où le
                            // pilote se penche) — la jambe entière s'incline dans le virage, atténuée sous fort roulis
                            // (les pieds ont déjà suivi le débattement ws·0,10).
                            float penche = Mathf.Sign(dissym);
                            float incline = penche * (0.02f + 0.03f * Mathf.Abs(dissym)) * (1f - 0.55f * Mathf.Abs(ws));
                            var cross = new Vector3(outer.x + side * 0.18f + incline, outer.y + 0.28f, outer.z + 0.30f);
                            local = Vector3.Lerp(local, cross, wC);
                            crois = wC;
                        }
                    }
                    ankleT = hipC + qH * local;
                }
                var knee = SolveIK(hipJ, ankleT, Thigh, Shin, up * 0.3f + fwd, out var ankle);
                Place(_thigh[i], hipJ, knee, up);
                Place(_shin[i], knee, ankle, fwd);
                var shinDown = (ankle - knee).normalized;
                var axePied = right;   // axe latéral du pied : suit CETTE jambe (sinon la chaussure se vrille quand le tibia croise)
                if (kn > 0.5f)
                    footZ = new Vector3(0f, -0.25f, -1f).normalized;
                else if (pose.Standing)
                    footZ = Quaternion.AngleAxis(toePitch, right) * Vector3.ProjectOnPlane(fwd, Vector3.up).normalized;
                else
                {
                    // Pied détendu : perpendiculaire au tibia de la jambe (axe latéral projeté sur le tibia),
                    // surpendu quand la jambe croise (pied qui pend naturellement au-dessus de l'autre).
                    axePied = Vector3.ProjectOnPlane(right, shinDown);
                    axePied = axePied.sqrMagnitude > 1e-8f ? axePied.normalized : right;
                    float pendu = Mathf.Lerp(28f, 8f, sb) + crois * 6f;
                    footZ = Quaternion.AngleAxis(-(90f - pendu), axePied) * shinDown;
                }
                var footY = Vector3.Cross(footZ, axePied).normalized;
                _foot[i].localPosition = ankle;
                _foot[i].localRotation = Quaternion.LookRotation(footZ, footY);
                barC += ankle + _foot[i].localRotation * new Vector3(0f, -0.09f, 0.11f);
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
