using System;
using System.Collections.Generic;
using System.Numerics;

// École (jalon 6, v17) : cursus de 35 leçons (12 en v17, 18 depuis v26, 23 depuis v28, 35 depuis v30 : parcours de pilotage
// en trois niveaux, basique, normal, avancé, index 23 à 34), dans l'ordre, inspiré du brevet initial et du brevet de pilote FFVL (noms
// fictifs), puis progression après le brevet (v26) : vol de pente, soaring, acrobatie de base, speedfly, vol longue distance,
// cross (triangle de balises). Au sol, sur la pente-école (≈ 20°, 37 %, sur 50 m de course, relief réel : bas est de la Crête du Soaring,
// `SoftSiteId`), vent de nord (préréglage « soaring ») : pré-vol et lecture du vent, gonflage dos voile (temporisé, puis
// « tuer » la voile aux freins à fond ; le retournement sous la voile n'est pas modélisé), décollage et freinage, virages,
// sellette, oreilles. En vol : thermique ; premier grand vol (décollage → atterrissage du Soaring, posé < 30 m) ; approche ;
// brevet de pilote (examen depuis la Crête du Soaring : gain de 80 m dans l'ascendance de crête, posé < 25 m à l'atterrissage du Soaring,
// v26 : au lieu de Saint-Aile, à 4 km, hors de portée du départ) ; fermetures (SIV).
// Chaque leçon est une suite d'étapes ; chaque étape a une consigne (clé de texte, touches réelles via {k:x}) et une
// condition de réussite vérifiée sur la simulation. Une étape peut être fatale (`Fatal`, raison LS_FAIL_*). Une leçon
// échoue si la voile s'écrase ou finit dans un arbre, et, sauf pour les leçons qui se terminent par un posé, si elle se
// pose avant la fin. Les fermetures (SIV) sont provoquées par la leçon à l'entrée de son étape, comme un moniteur.
// v26 : une étape peut montrer un repère (`Aim` : point à rejoindre, balise ou posé) ; le guidage du jeu le suit.
namespace ChMickair.Sim
{
    /// <summary>Repère de guidage d'une étape : position (x, z), rang dans le parcours (1-based, 0 si le repère est un
    /// posé), nombre de points du parcours, et vrai pour le dernier (ou pour le posé).</summary>
    public readonly struct LessonAim
    {
        public readonly Vector2 P;
        public readonly int Index, Count;
        public readonly bool IsFinal;

        public LessonAim(Vector2 p, int index, int count, bool isFinal)
        {
            P = p; Index = index; Count = count; IsFinal = isFinal;
        }
    }

    /// <summary>Une étape de leçon : consigne, condition de réussite (pg, dt → vrai quand faite), action à l'entrée,
    /// échec fatal propre à l'étape (clé LS_FAIL_* ou null), repère à rejoindre (v26, `Aim` ou null).</summary>
    public sealed class LessonStep
    {
        public string TextKey = "";
        public Func<Paraglider, float, bool> Done;
        public Action<Paraglider> Enter;
        public Func<Paraglider, string> Fatal;
        /// <summary>Étape confirmée par le joueur (touche Entrée ou A) : une case de la check-list (v19). Confirm la coche.</summary>
        public bool Manual;
        /// <summary>Repère de guidage pendant l'étape (v26), ou null.</summary>
        public LessonAim? Aim;
        /// <summary>Hauteur minimale au-dessus du sol (m) pour déclencher et valider l'étape (0 : aucune ; retours de vol 10/12, § 5,
        /// LessonHeights). Plus bas, l'étape attend et la leçon dit « remonte d'abord ».</summary>
        public float MinAglM;
        /// <summary>Mesure en direct de l'objectif chiffré (« 18/30 m », « 2/4 s », « 120/180° ») ou null : étape binaire, case cochée ou non
        /// (chantier 1b, prévisualisation des objectifs). Lue sur la simulation, sans effet sur la validation.</summary>
        public Func<Paraglider, LessonProgress> Measure;
        /// <summary>Clé d'échec si le vol se termine pendant cette étape sans que la leçon se finisse par un posé (null : « posé avant la
        /// fin », LS_FAIL_LANDED). Une balise manquée dit « balise manquée » (chantier 1b, L2).</summary>
        public string EndKey;
        /// <summary>L4-L6 (leçon « choisir sa voile ») : étape qui se valide sans parapente, à pied (boutique, dialogue) : la condition ne
        /// lit que les événements du jeu (`LessonTask.Flags`). Le jeu la fait avancer par `LessonTask.UpdateOnFoot`.</summary>
        public bool OnFoot;
    }

    /// <summary>Événements du jeu que les étapes à pied lisent (ouverture de la boutique, taille choisie…), posés par l'interface
    /// (`MissionController.LessonEvent`). Pur : un simple ensemble de noms ; chaque tâche a le sien.</summary>
    public sealed class LessonFlags
    {
        readonly HashSet<string> _set = new HashSet<string>();
        public void Set(string name) { if (!string.IsNullOrEmpty(name)) _set.Add(name); }
        public bool Has(string name) => _set.Contains(name);
        public int Count => _set.Count;
    }

    /// <summary>Leçon en cours : étapes successives, réussie après la dernière, échouée sur une étape fatale.</summary>
    public sealed class LessonTask : IFlightTask
    {
        readonly List<LessonStep> _steps;
        readonly bool _landingIsSuccess;
        bool _airborne, _entered, _armed;

        /// <summary>Le pilote est trop bas pour l'étape courante (hauteur minimale, LessonHeights) : la consigne devient « remonte d'abord ».</summary>
        public bool NeedHeight { get; private set; }
        /// <summary>Hauteur requise (m) de l'étape courante quand NeedHeight, et hauteur actuelle du pilote (m).</summary>
        public float NeedHeightM { get; private set; }
        public float NeedHeightNowM { get; private set; }

        public LessonTask(IList<LessonStep> steps, bool landingIsSuccess, LessonFlags flags = null)
        {
            _steps = new List<LessonStep>(steps);
            _landingIsSuccess = landingIsSuccess;
            Flags = flags ?? new LessonFlags();
        }

        /// <summary>Événements du jeu lus par les étapes à pied (leçon « choisir sa voile »).</summary>
        public LessonFlags Flags { get; }

        /// <summary>Un pas à pied (sans parapente) : fait avancer l'étape courante si elle est marquée `OnFoot`. Les autres étapes
        /// attendent le vol : elles ne se valident jamais ici.</summary>
        public void UpdateOnFoot(float dt)
        {
            if (Status != TaskStatus.Running || Index >= _steps.Count || !_steps[Index].OnFoot) return;
            if (!_entered)
            {
                _entered = true;
                _steps[Index].Enter?.Invoke(null);
            }
            if (!_steps[Index].Done(null, dt)) return;
            Index++;
            _entered = false;
            _armed = false;
            if (Index >= _steps.Count) Status = TaskStatus.Succeeded;
        }

        /// <summary>Index de l'étape courante (0-based) et nombre d'étapes.</summary>
        public int Index { get; private set; }
        public int Count => _steps.Count;
        public TaskStatus Status { get; private set; }
        public string FailKey { get; private set; } = "";
        public string ObjectiveKey => Status == TaskStatus.Running && Index < _steps.Count ? _steps[Index].TextKey : "";
        public float Progress => Status == TaskStatus.Succeeded ? 1f : (_steps.Count == 0 ? 0f : Index / (float)_steps.Count);
        public IReadOnlyList<LessonStep> Steps => _steps;
        /// <summary>Repère de l'étape courante (v26) : point à rejoindre pour le guidage, ou null.</summary>
        public LessonAim? Aim => Status == TaskStatus.Running && Index < _steps.Count ? _steps[Index].Aim : null;

        public void Update(Paraglider pg, float dt)
        {
            if (Status != TaskStatus.Running) return;
            if (TaskRules.Flying(pg))
            {
                _airborne = true;
                // L2 : le dernier incident de pilotage (décrochage, fermeture) explique une chute qui suit de près.
                _sinceStallS = pg.Stalled ? 0f : _sinceStallS + dt;
                _sinceCollapseS = pg.CollapsedFraction >= 0.2f ? 0f : _sinceCollapseS + dt;
            }
            if (pg.CurrentState == Paraglider.State.Crashed) { Fail(Cause("LS_FAIL_CRASH")); return; }
            if (pg.CurrentState == Paraglider.State.InTree) { Fail("LS_FAIL_TREE"); return; }
            if (_airborne && !_landingIsSuccess && TaskRules.Ended(pg)) { Fail(_steps[Index].EndKey ?? Cause("LS_FAIL_LANDED")); return; }
            var fatal = _steps[Index].Fatal?.Invoke(pg);
            if (fatal != null) { Fail(fatal); return; }
            // Hauteur minimale (§ 5) : tant que le pilote n'a pas atteint la hauteur de l'étape, rien n'est déclenché ni validé.
            NeedHeight = false;
            float need = _steps[Index].MinAglM;
            if (need > 0f && !_armed && TaskRules.Flying(pg))
            {
                float agl = pg.HeightAboveGround();
                if (agl < need)
                {
                    NeedHeight = true;
                    NeedHeightM = need;
                    NeedHeightNowM = agl;
                    return;
                }
                _armed = true;
            }
            if (!_entered)
            {
                _entered = true;
                _steps[Index].Enter?.Invoke(pg);
            }
            if (!_steps[Index].Done(pg, dt)) return;
            Index++;
            _entered = false;
            _armed = false;
            if (Index >= _steps.Count) Status = TaskStatus.Succeeded;
        }

        /// <summary>Confirmation du joueur : coche l'étape manuelle courante (check-list pré-vol). Faux sans effet ailleurs.</summary>
        public bool Confirm()
        {
            if (Status != TaskStatus.Running || Index >= _steps.Count || !_steps[Index].Manual) return false;
            Index++;
            _entered = false;
            _armed = false;
            if (Index >= _steps.Count) Status = TaskStatus.Succeeded;
            return true;
        }

        void Fail(string key) { Status = TaskStatus.Failed; FailKey = key; }

        /// <summary>Durée (s) pendant laquelle un décrochage ou une fermeture reste la cause d'une chute ou d'un posé raté (L2).</summary>
        public const float CauseWindowS = 4f;
        float _sinceStallS = 1e6f, _sinceCollapseS = 1e6f;

        /// <summary>Cause d'un écrasement ou d'un posé prématuré : le décrochage ou la fermeture le plus récent (moins de
        /// `CauseWindowS`), sinon la cause générique. Le moniteur donne alors le conseil de la récupération (L2).</summary>
        string Cause(string generic)
        {
            bool stall = _sinceStallS <= CauseWindowS, collapse = _sinceCollapseS <= CauseWindowS;
            if (stall && (!collapse || _sinceStallS <= _sinceCollapseS)) return LessonCatalog.FailStall;
            if (collapse) return LessonCatalog.FailCollapse;
            return generic;
        }

        /// <summary>Mesure en direct de l'objectif courant (« 18/30 m »), ou une mesure vide si l'étape n'est pas chiffrée.</summary>
        public LessonProgress CurrentMeasure(Paraglider pg)
            => Status == TaskStatus.Running && Index < _steps.Count && _steps[Index].Measure != null && pg != null
                ? _steps[Index].Measure(pg) : default;
    }

    public enum LessonStart { Ground, Air }

    /// <summary>État de la voile au départ d'une leçon : rangée, étalée au décollage, ou en vol (v25.5, LessonCatalog.StartWingOf).</summary>
    public enum WingStart { Packed, Spread, Air }

    /// <summary>Définition d'une leçon : identité, lieu (décollage, ou posé pour une arrivée en vol), posé visé (« » si
    /// aucun), météo imposée, licence accordée à la réussite (« » = aucune), leçons à réussir en plus de la précédente,
    /// vols minimum (compteur de la progression), incidents à activer le temps de la leçon.</summary>
    public sealed class LessonDef
    {
        public string Id = "", NameKey = "", BriefKey = "";
        public int Index;
        public LessonStart Start;
        /// <summary>Décollage (Start = Ground) ou posé (Start = Air : on arrive en vol au-dessus de ce terrain). Un
        /// identifiant de POI de la région, ou `LessonCatalog.SoftSiteId` (pente-école, coordonnées de LessonCatalog).</summary>
        public string Site = "";
        /// <summary>Posé visé (POI « landing ») des leçons qui se terminent par un atterrissage précis ; « » sinon.</summary>
        public string Landing = "";
        /// <summary>Rayon du posé visé (m) : zone affichée au sol et réussite du posé.</summary>
        public float LandingRadiusM = LessonCatalog.FirstLandingM;
        /// <summary>Balises (POI) dans l'ordre (v26 : couloir du speedfly, triangle du cross) ; vide sinon.</summary>
        public string[] Points = Array.Empty<string>();
        /// <summary>Rayon des balises (m) : cylindre à franchir.</summary>
        public float PointRadiusM = 300f;
        /// <summary>Distance à vol d'oiseau du décollage (m) à atteindre (v26 : vol longue distance) ; 0 sinon.</summary>
        public float TargetM;
        /// <summary>Hauteur de départ (m au-dessus du terrain) des leçons qui commencent en vol (Start = Air).</summary>
        public float StartAglM = 60f;
        public string Preset = "";
        /// <summary>Heure de départ du préréglage (h, 0 = celle du préréglage). 14 h pour les leçons en thermique (v27 :
        /// à 11 h, le préréglage « cross_day » n'a une ascendance > 1,15 m/s que sur 3 instants sur 13 près d'Alpages).</summary>
        public float Hour;
        public string Licence = "";
        /// <summary>Leçons à réussir (en plus de la précédente).</summary>
        public string[] Requires = Array.Empty<string>();
        /// <summary>Vols déjà effectués (compteur de la progression) avant de pouvoir passer la leçon.</summary>
        public int MinFlights;
        public bool NeedsIncidents;
        public bool LandingIsSuccess;
        /// <summary>Pièces de la première réussite de la leçon (v18 : dès l'école, une seule fois).</summary>
        public int RewardCoins;
        /// <summary>Pièces en plus, à l'obtention du brevet délivré par la leçon (une seule fois ; 0 si aucun).</summary>
        public int LicenceBonus;
        /// <summary>Niveau du parcours de pilotage (v30) : `LessonCatalog.TierBasic`, `TierNormal`, `TierAdvanced`, ou « » pour
        /// le cursus d'origine. Sert à regrouper l'écran de l'école ; l'ordre de déblocage reste celui des index.</summary>
        public string Tier = "";
        /// <summary>L5 : leçon à pied qui se fait à la boutique (pas de remise en place, pas de météo ni de vol) : `Site` ne sert qu'à
        /// la remise en place des tests ; le joueur reste où il est, le GPS le mène chez le vendeur.</summary>
        public bool AtShop;
    }

    /// <summary>Les vingt-trois leçons de l'école, dans l'ordre (chaque leçon exige la précédente réussie ; v28 : cinq leçons
    /// de pilotage après le triangle, index 18 à 22).</summary>
    public static partial class LessonCatalog
    {
        /// <summary>Pente-école (site hors POI) : bas est de la face nord de la Crête du Soaring, à ~170 m de l'école. Le pilote
        /// part 12 m en arrière du point (remise en place des décollages) et court au cap 15° sur une pente régulière de 33 à
        /// 41 % (≈ 20°) pendant 50 m, puis un replat. V33-DECOLLAGE : l'ancien point (4800, −104, cap 0) était au pied de la
        /// dune (relief fin) : 20 m de pente puis un creux et le fond de vallée qui remonte ; aucun envol sans vent (course
        /// de 160 m, 1 m de hauteur). Vérifié par SchoolTests.SoftSiteIsARegularSlopeIntoTheWind et V33DecollageTests.</summary>
        public const string SoftSiteId = "pente_ecole";
        /// <summary>Première leçon du cursus (proposée par le moniteur à la première rencontre).</summary>
        public const string FirstId = "prevol";
        public const float SoftX = 5078f, SoftZ = -57f, SoftHeadingDeg = 15f;
        /// <summary>Décollage adapté le plus proche de l'école pour les leçons en vol (thermique, fermetures) : Alpages.</summary>
        public const string InFlight = "deco_alpages";
        /// <summary>Crête du Soaring (décollage) : départ de l'examen du brevet (v26) et des leçons de pente et de soaring.</summary>
        public const string Ridge = "deco_soaring";
        /// <summary>Atterrissage de l'école (manche à air), pour le premier grand vol, l'approche et l'examen (v26).</summary>
        public const string Landing = "atterro_soaring";
        /// <summary>Atterrissage de Saint-Aile (v26 : cross, balise du triangle et du speedfly ; plus l'examen).</summary>
        public const string ExamLanding = "atterro_saint_aile";
        /// <summary>Préréglage des leçons au sol : vent de nord de la pente-école, sans thermique.</summary>
        public const string GroundPreset = "soaring";
        /// <summary>Préréglage des leçons en vol avec thermiques (thermique, longue, triangle ; v27 : plus l'examen).</summary>
        public const string ThermalPreset = "cross_day";
        /// <summary>Posé du premier grand vol (< 30 m) et de l'examen (< 25 m).</summary>
        public const float FirstLandingM = 30f, ExamLandingM = 25f;
        /// <summary>Passage de la manche (v28) : rayon de la balise (60 m) et hauteur maximale au passage (40 m).</summary>
        public const float MancheRadiusM = 60f, MancheMaxAglM = 40f;
        /// <summary>Huit (v30) : distance du repère (m) à laquelle on s'écarte avant de revenir dans son cylindre.</summary>
        public const float HuitOutM = 150f;
        /// <summary>Gain d'altitude de l'examen (m), dans l'ascendance de la Crête du Soaring (v27 : préréglage « soaring »).</summary>
        public const float BrevetGainM = 80f;
        /// <summary>Altitude minimale des figures de l'acrobatie (m au-dessus du sol) : en dessous, la leçon échoue.</summary>
        public const float AcroMinAglM = 40f;
        /// <summary>Hauteur de départ de l'acrobatie, au-dessus du lac (m).</summary>
        public const float AcroStartAglM = 120f;
        /// <summary>Niveaux du parcours de pilotage (v30), dans l'ordre d'affichage et de déblocage.</summary>
        public const string TierBasic = "basique", TierNormal = "normal", TierAdvanced = "avance";
        /// <summary>Taux de chute (m/s) au-delà duquel une spirale engagée est une spirale qui pique : la leçon échoue (v30).</summary>
        public const float SpiralSinkMs = 5f;

        public static List<LessonDef> All()
        {
            var list = new List<LessonDef>
            {
                new LessonDef { Id = "prevol", Index = 0, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_PREVOL_NAME", BriefKey = "LS_PREVOL_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "gonflage", Index = 1, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_GONFLAGE_NAME", BriefKey = "LS_GONFLAGE_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "decollage", Index = 2, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_DECOLLAGE_NAME", BriefKey = "LS_DECOLLAGE_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "virages", Index = 3, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_VIRAGES_NAME", BriefKey = "LS_VIRAGES_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "sellette", Index = 4, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_SELLETTE_NAME", BriefKey = "LS_SELLETTE_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "oreilles", Index = 5, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_OREILLES_NAME", BriefKey = "LS_OREILLES_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "thermique", Index = 6, Start = LessonStart.Ground, Site = InFlight, Preset = ThermalPreset, Hour = 14f, NameKey = "LS_THERMIQUE_NAME", BriefKey = "LS_THERMIQUE_BRIEF", RewardCoins = 3 },
                new LessonDef { Id = "premier_vol", Index = 7, Start = LessonStart.Ground, Site = SoftSiteId, Landing = Landing, Preset = GroundPreset, NameKey = "LS_PREMIER_VOL_NAME", BriefKey = "LS_PREMIER_VOL_BRIEF", Licence = "decollage", LandingIsSuccess = true, RewardCoins = 3, LicenceBonus = 10 },
                new LessonDef { Id = "approche", Index = 8, Start = LessonStart.Air, Site = Landing, Landing = Landing, Preset = GroundPreset, NameKey = "LS_APPROCHE_NAME", BriefKey = "V33V_APPROCHE_BRIEF", LandingIsSuccess = true, RewardCoins = 3 },
                // v26 : l'examen part de la Crête du Soaring (315 m du posé de l'école, 80 m à gagner dans l'ascendance de crête) ;
                // avant, il partait des Alpages pour un posé à 4 km, hors de portée d'une leçon. v27 : préréglage « soaring »
                // (ascendance de crête : > 1,15 m/s à 1,5 km sur 13 instants sur 13 ; « cross_day » n'en a aucune à 1,5 km).
                new LessonDef { Id = "brevet_pilote", Index = 9, Start = LessonStart.Ground, Site = Ridge, Landing = Landing, LandingRadiusM = ExamLandingM, Preset = GroundPreset, NameKey = "LS_BREVET_NAME", BriefKey = "LS_BREVET_BRIEF", Licence = "cross", LandingIsSuccess = true,
                    Requires = new[] { "virages", "sellette", "thermique", "approche" }, MinFlights = 3, RewardCoins = 3, LicenceBonus = 20 },
                new LessonDef { Id = "siv_asym", Index = 10, Start = LessonStart.Ground, Site = InFlight, Preset = "blue_morning", NameKey = "LS_SIV_ASYM_NAME", BriefKey = "LS_SIV_ASYM_BRIEF", NeedsIncidents = true, RewardCoins = 3 },
                new LessonDef { Id = "siv_frontale", Index = 11, Start = LessonStart.Ground, Site = InFlight, Preset = "blue_morning", NameKey = "LS_SIV_FRONT_NAME", BriefKey = "V33V_SIV_FRONT_BRIEF", Licence = "siv", NeedsIncidents = true, RewardCoins = 3, LicenceBonus = 30 },
                // v26 : progression après le brevet. Pas de brevet nouveau : seulement des pièces.
                new LessonDef { Id = "pente", Index = 12, Start = LessonStart.Ground, Site = Ridge, Preset = GroundPreset, NameKey = "LS_PENTE_NAME", BriefKey = "LS_PENTE_BRIEF", RewardCoins = 3 },
                new LessonDef { Id = "soaring", Index = 13, Start = LessonStart.Ground, Site = Ridge, Preset = GroundPreset, NameKey = "LS_SOARING_NAME", BriefKey = "V33V_SOARING_BRIEF", RewardCoins = 3 },
                new LessonDef { Id = "acro", Index = 14, Start = LessonStart.Air, Site = "atterro_port", StartAglM = AcroStartAglM, Preset = "blue_morning", NameKey = "LS_ACRO_NAME", BriefKey = "LS_ACRO_BRIEF", RewardCoins = 4 },
                new LessonDef { Id = "speedfly", Index = 15, Start = LessonStart.Ground, Site = "deco_cumulus", Preset = "blue_morning", Points = new[] { "saint_aile", "atterro_saint_aile" }, PointRadiusM = 250f, NameKey = "LS_SPEEDFLY_NAME", BriefKey = "LS_SPEEDFLY_BRIEF", RewardCoins = 4 },
                new LessonDef { Id = "longue", Index = 16, Start = LessonStart.Ground, Site = "deco_cumulus", Preset = ThermalPreset, Hour = 14f, TargetM = 5000f, NameKey = "LS_LONGUE_NAME", BriefKey = "V33V_LONGUE_BRIEF", RewardCoins = 5 },
                new LessonDef { Id = "triangle", Index = 17, Start = LessonStart.Ground, Site = "deco_cumulus", Preset = ThermalPreset, Hour = 14f, Points = new[] { "saint_aile", "atterro_saint_aile", "atterro_soaring" }, PointRadiusM = 400f, NameKey = "LS_TRIANGLE_NAME", BriefKey = "LS_TRIANGLE_BRIEF", RewardCoins = 5 },
                // ---- v28 : cinq leçons de pilotage après le triangle (index 18 à 22) ----
                // Descente rapide : départ en vol 180 m au-dessus du posé du Soaring, air calme (préréglage « calm »).
                new LessonDef { Id = "descente", Index = 18, Start = LessonStart.Air, Site = Landing, StartAglM = 180f, Preset = "calm", NameKey = "LS_DESCENTE_NAME", BriefKey = "LS_DESCENTE_BRIEF", RewardCoins = 4 },
                // Centrage du thermique : même décollage et même heure que le thermique (14 h, préréglage « cross_day »).
                new LessonDef { Id = "centrage", Index = 19, Start = LessonStart.Ground, Site = InFlight, Preset = ThermalPreset, Hour = 14f, NameKey = "LS_CENTRAGE_NAME", BriefKey = "LS_CENTRAGE_BRIEF", RewardCoins = 4 },
                // Passage de la manche : depuis la Crête, passer à 60 m de la manche à air du Soaring, sous 40 m (approche maîtrisée).
                new LessonDef { Id = "manche", Index = 20, Start = LessonStart.Ground, Site = Ridge, Points = new[] { Landing }, PointRadiusM = MancheRadiusM, Preset = GroundPreset, NameKey = "LS_MANCHE_NAME", BriefKey = "LS_MANCHE_BRIEF", RewardCoins = 5 },
                // Vent fort : tenir sur place près de la Crête (préréglage « post_frontal » : vent de nord-ouest, turbulent).
                new LessonDef { Id = "vent", Index = 21, Start = LessonStart.Ground, Site = Ridge, Preset = "post_frontal", NameKey = "LS_VENT_NAME", BriefKey = "LS_VENT_BRIEF", RewardCoins = 4 },
                // Plouf du matin : air calme et descendant (préréglage « blue_morning »), 1,5 km depuis les Alpages (la pente-école
                // n'a pas assez de hauteur pour 1,5 km : finesse requise 19, contre 8 pour la voile).
                new LessonDef { Id = "plouf", Index = 22, Start = LessonStart.Ground, Site = InFlight, Preset = "blue_morning", TargetM = 1500f, NameKey = "LS_PLOUF_NAME", BriefKey = "LS_PLOUF_BRIEF", RewardCoins = 4 },
                // ---- v30 : parcours de pilotage en trois niveaux (index 23 à 34). Chaque niveau s'ouvre quand le précédent est réussi
                // (chaîne d'index). Pas de brevet : seulement des pièces. Aucune étape de gain d'altitude (pas de « _GAIN » ni « _FIND »).
                // Basique : vol droit, virages doux, freins, approche en U.
                new LessonDef { Id = "pil_droit", Index = 23, Tier = TierBasic, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_PB_DROIT_NAME", BriefKey = "LS_PB_DROIT_BRIEF", RewardCoins = 3 },
                new LessonDef { Id = "pil_virages", Index = 24, Tier = TierBasic, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_PB_VIRAGES_NAME", BriefKey = "LS_PB_VIRAGES_BRIEF", RewardCoins = 3 },
                new LessonDef { Id = "pil_freins", Index = 25, Tier = TierBasic, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_PB_FREINS_NAME", BriefKey = "LS_PB_FREINS_BRIEF", RewardCoins = 3 },
                new LessonDef { Id = "pil_approche_u", Index = 26, Tier = TierBasic, Start = LessonStart.Air, Site = Landing, Landing = Landing, LandingRadiusM = 40f, StartAglM = 70f, Preset = GroundPreset, NameKey = "LS_PB_APPROCHE_NAME", BriefKey = "LS_PB_APPROCHE_BRIEF", LandingIsSuccess = true, RewardCoins = 3 },
                // Normal : huit autour de deux repères, tangage, accélérateur et cap, approche en S.
                new LessonDef { Id = "pil_huit", Index = 27, Tier = TierNormal, Start = LessonStart.Ground, Site = Ridge, Points = new[] { Landing }, PointRadiusM = 80f, Preset = GroundPreset, NameKey = "LS_PN_HUIT_NAME", BriefKey = "LS_PN_HUIT_BRIEF", RewardCoins = 4 },
                new LessonDef { Id = "pil_tangage", Index = 28, Tier = TierNormal, Start = LessonStart.Air, Site = Landing, StartAglM = 100f, Preset = "calm", NameKey = "LS_PN_TANGAGE_NAME", BriefKey = "LS_PN_TANGAGE_BRIEF", RewardCoins = 4 },
                new LessonDef { Id = "pil_accel", Index = 29, Tier = TierNormal, Start = LessonStart.Ground, Site = Ridge, Preset = GroundPreset, NameKey = "LS_PN_ACCEL_NAME", BriefKey = "LS_PN_ACCEL_BRIEF", RewardCoins = 4 },
                new LessonDef { Id = "pil_approche_s", Index = 30, Tier = TierNormal, Start = LessonStart.Air, Site = Landing, Landing = Landing, LandingRadiusM = 40f, StartAglM = 90f, Preset = GroundPreset, NameKey = "LS_PN_APPROCHE_NAME", BriefKey = "LS_PN_APPROCHE_BRIEF", LandingIsSuccess = true, RewardCoins = 4 },
                // Avancé : virages engagés sans spirale, wing-over léger, fermeture asymétrique (cap tenu), approche courte par vent fort.
                new LessonDef { Id = "av_engage", Index = 31, Tier = TierAdvanced, Start = LessonStart.Air, Site = "atterro_port", StartAglM = 150f, Preset = "blue_morning", NameKey = "LS_PA_ENGAGE_NAME", BriefKey = "LS_PA_ENGAGE_BRIEF", RewardCoins = 5 },
                new LessonDef { Id = "av_wingover", Index = 32, Tier = TierAdvanced, Start = LessonStart.Air, Site = "atterro_port", StartAglM = 150f, Preset = "blue_morning", NameKey = "LS_PA_WINGOVER_NAME", BriefKey = "LS_PA_WINGOVER_BRIEF", RewardCoins = 5 },
                new LessonDef { Id = "av_fermeture", Index = 33, Tier = TierAdvanced, Start = LessonStart.Ground, Site = Ridge, Preset = GroundPreset, NeedsIncidents = true, NameKey = "LS_PA_FERM_NAME", BriefKey = "LS_PA_FERM_BRIEF", RewardCoins = 5 },
                new LessonDef { Id = "av_courte", Index = 34, Tier = TierAdvanced, Start = LessonStart.Air, Site = Landing, Landing = Landing, LandingRadiusM = 25f, StartAglM = 45f, Preset = "post_frontal", NameKey = "LS_PA_COURTE_NAME", BriefKey = "LS_PA_COURTE_BRIEF", LandingIsSuccess = true, RewardCoins = 5 },
            };
            list.AddRange(TrackLessons());   // V33-LECONS : parcours ajoutés (LessonsTracks.cs), index 35 et plus
            return list;
        }

        /// <summary>Leçon qui délivre un brevet (« decollage », « cross », « siv »), ou null (v22 : le brevet exigé par une
        /// compétition se lit ici, pour écrire la leçon à suivre).</summary>
        public static LessonDef ForLicence(string licence)
        {
            if (string.IsNullOrEmpty(licence)) return null;
            foreach (var d in All()) if (d.Licence == licence) return d;
            return null;
        }

        /// <summary>Numéro de la leçon (1 à 18, comme à l'école) qui délivre ce brevet ; 0 si aucune leçon ne le délivre.</summary>
        public static int LessonNumberForLicence(string licence)
        {
            var d = ForLicence(licence);
            return d == null ? 0 : d.Index + 1;
        }

        /// <summary>Construit la tâche de leçon (étapes neuves à chaque appel : l'état des conditions n'est jamais partagé).
        /// `landing` : position (x, z) du posé visé, pour les leçons qui en ont un (ignorée sinon). `points` : positions (x, z)
        /// des balises dans l'ordre (PointsOf) ; les leçons qui n'en ont pas les ignorent.</summary>
        public static LessonTask Build(LessonDef d, Vector2? landing = null, IList<Vector2> points = null)
        {
            var steps = new List<LessonStep>();
            var flags = new LessonFlags();
            var target = landing ?? Vector2.Zero;
            var pts = points ?? new List<Vector2>();
            switch (d.Id)
            {
                case ShopLesson.Id:
                    BuildShopLesson(steps, flags);   // L5 : à la boutique, étapes à pied lisant les événements du jeu
                    break;
                case "prevol":
                    // Check-list (v19) : étaler, puis cocher une à une. Cases manuelles (Entrée / A) et cases vérifiées (freins
                    // libres 1 s, voile face au vent 2 s). Le secours est en place : le moniteur en prête un pour l'école ; sa poignée et ses
                    // goupilles se vérifient à la main (v21, 9 cases au total).
                    steps.Add(new LessonStep { TextKey = "LS_PREVOL_SPREAD", Done = (pg, dt) => pg.Stowage == Paraglider.WingStowage.Spread && pg.CurrentState != Paraglider.State.Flying });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_HARNESS", Manual = true, Done = (pg, dt) => false });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_HELMET", Manual = true, Done = (pg, dt) => false });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_LINES", Manual = true, Done = (pg, dt) => false });
                    var brakes = new Hold(1f);
                    steps.Add(new LessonStep { TextKey = "LS_CHK_BRAKES", Measure = HoldMeasure(brakes), Done = (pg, dt) => brakes.Update(pg.Stowage == Paraglider.WingStowage.Spread
                        && pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f && pg.CmdBrakeLeft < 0.05f && pg.CmdBrakeRight < 0.05f, dt) });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_RESCUE", Manual = true, Done = (pg, dt) => false });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_RESCUE_HANDLE", Manual = true, Done = (pg, dt) => false });   // v21 : 9e case
                    steps.Add(new LessonStep { TextKey = "LS_CHK_BULLETIN", Manual = true, Done = (pg, dt) => false });
                    var face = new Hold(2f);
                    steps.Add(new LessonStep { TextKey = "LS_PREVOL_WIND", Measure = HoldMeasure(face), Done = (pg, dt) => face.Update(pg.Stowage == Paraglider.WingStowage.Spread && FacingWind(pg, 30f), dt) });
                    break;
                case "gonflage":
                    // v26 : gonfler, contrôler au-dessus de la tête, puis tuer la voile (freins à fond) : trois étapes mesurées.
                    steps.Add(new LessonStep { TextKey = "LS_GONFLAGE_INFLATE", Done = (pg, dt) => pg.CurrentState == Paraglider.State.Ground });
                    var hold = new Hold(4f);
                    steps.Add(new LessonStep { TextKey = "LS_GONFLAGE_HOLD", Measure = HoldMeasure(hold), Done = (pg, dt) => hold.Update(OverheadStable(pg), dt) });
                    // Au sol, la voile s'affale (état « Settling » ou « Landed », jamais en vol) : freins à fond, 1 s.
                    var kill = new Hold(1f);
                    steps.Add(new LessonStep { TextKey = "LS_GONFLAGE_KILL", Measure = HoldMeasure(kill), Done = (pg, dt) => kill.Update(!TaskRules.Flying(pg)
                        && pg.CurrentState != Paraglider.State.Crashed && pg.CurrentState != Paraglider.State.InTree
                        && pg.BrakeLeft > 0.9f && pg.BrakeRight > 0.9f && pg.CollapsedFraction >= 0.5f, dt) });
                    break;
                case "decollage":
                    steps.Add(LaunchStep());
                    steps.Add(StableStep("LS_DECOLLAGE_STABLE", 10f));
                    steps.Add(BrakeStep("LS_DECOLLAGE_BRAKE", 0.4f, 2f));   // v26 : freiner, à mi-course, sans décrocher
                    break;
                case "virages":
                    steps.Add(LaunchStep());
                    steps.Add(TurnStep("LS_VIRAGES_LEFT", -1, 90f, false));
                    steps.Add(TurnStep("LS_VIRAGES_RIGHT", 1, 90f, false));
                    break;
                case "sellette":
                    steps.Add(LaunchStep());
                    steps.Add(TurnStep("LS_SELLETTE_LEFT", -1, 40f, true));
                    steps.Add(TurnStep("LS_SELLETTE_RIGHT", 1, 40f, true));
                    break;
                case "oreilles":
                    steps.Add(LaunchStep());
                    var ears = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "LS_OREILLES_EARS", Measure = HoldMeasure(ears), Done = (pg, dt) => ears.Update(TaskRules.Flying(pg) && pg.BigEars && pg.EarsPull > 0.8f, dt) });
                    var bar = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "LS_OREILLES_SPEEDBAR", Measure = HoldMeasure(bar), Done = (pg, dt) => bar.Update(TaskRules.Flying(pg) && pg.Speedbar > 0.7f, dt) });
                    break;
                case "thermique":
                    steps.Add(LaunchStep());
                    var lift = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "LS_THERMIQUE_FIND", Measure = HoldMeasure(lift), Done = (pg, dt) => lift.Update(TaskRules.Flying(pg) && pg.Vario > 0.5f, dt) });
                    steps.Add(GainStep("LS_THERMIQUE_GAIN", 30f));
                    break;
                case "premier_vol":
                    steps.Add(LaunchStep());
                    var glide = new Hold(20f);
                    steps.Add(new LessonStep
                    {
                        TextKey = "LS_PREMIER_VOL_FLY",
                        Measure = HoldMeasure(glide), Done = (pg, dt) => glide.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f && !pg.Stalled
                                                        && Dist(pg, target) < 400f, dt),
                        Fatal = pg => TaskRules.Ended(pg) ? "LS_FAIL_LANDED" : null,
                    });
                    steps.Add(LandingStep("LS_PREMIER_VOL_LAND", target, d.LandingRadiusM));
                    break;
                case "approche":
                    steps.Add(new LessonStep { TextKey = "LS_APPROCHE_DESCEND", Done = (pg, dt) => TaskRules.Flying(pg) && pg.HeightAboveGround() < 15f });
                    // V33-VALIDATION : le posé compte dans la zone de 30 m de la manche à air (avant : n'importe où, réussi sans rien faire).
                    steps.Add(LandingStep("V33V_APPROCHE_LAND", target, d.LandingRadiusM));
                    break;
                case "brevet_pilote":
                    steps.Add(LaunchStep());
                    steps.Add(GainStep("LS_BREVET_GAIN", BrevetGainM, true));
                    steps.Add(LandingStep("LS_BREVET_LAND", target, d.LandingRadiusM));
                    break;
                case "siv_asym":
                    steps.Add(LaunchStep());
                    steps.Add(StableStep("LS_SIV_STABLE", 10f));
                    steps.Add(CollapseStep("LS_SIV_ASYM", pg => pg.ProvokeCollapse(-1, 0.5f)));
                    steps.Add(CounterStep("V33V_SIV_COUNTER", 1));   // V33-VALIDATION : contre-braquage exigé (la voile se rouvrait seule)
                    steps.Add(RecoverStep());
                    break;
                case "siv_frontale":
                    steps.Add(LaunchStep());
                    steps.Add(StableStep("LS_SIV_STABLE", 10f));
                    steps.Add(CollapseStep("LS_SIV_FRONT", pg => pg.ProvokeFrontalCollapse(0.5f)));
                    steps.Add(DampStep("V33V_SIV_DAMP"));   // V33-VALIDATION : abattée amortie aux deux freins (la voile se rouvrait seule)
                    steps.Add(RecoverStep());
                    break;
                // ---- v26 : progression après le brevet ----
                case "pente":
                    steps.Add(LaunchStep());
                    steps.Add(PathStep("LS_PENTE_RIDGE", 300f, pg => TaskRules.Flying(pg) && pg.HeightAboveGround() <= 60f && !pg.Stalled));
                    break;
                case "soaring":
                    steps.Add(LaunchStep());
                    var ridgeLift = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "LS_SOARING_FIND", Measure = HoldMeasure(ridgeLift), Done = (pg, dt) => ridgeLift.Update(TaskRules.Flying(pg) && pg.Vario > 0.3f, dt) });
                    steps.Add(HalfTurnStep("V33V_SOARING_TURN"));   // V33-VALIDATION : demi-tour face à la pente (en ligne droite, le gain se faisait seul)
                    steps.Add(GainStep("LS_SOARING_GAIN", 20f));
                    break;
                case "acro":
                    // Au-dessus du lac, départ en vol : deux wing-overs (180° chacun) puis un 360 engagé ; sous 40 m, échec.
                    steps.Add(TurnStep("LS_ACRO_WINGOVER_L", -1, 180f, false, 0.15f, AcroLow));
                    steps.Add(TurnStep("LS_ACRO_WINGOVER_R", 1, 180f, false, 0.15f, AcroLow));
                    steps.Add(TurnStep("LS_ACRO_360", 1, 360f, false, 0.4f, AcroLow));
                    break;
                case "speedfly":
                    steps.Add(LaunchStep());
                    for (int k = 0; k < pts.Count; k++) steps.Add(GateStep("LS_SPEED_GATE", pts[k], d.PointRadiusM, true, k + 1, pts.Count));
                    break;
                case "longue":
                    steps.Add(LaunchStep());
                    // V33-VALIDATION : un thermique d'abord (50 m gagnés) : en plané droit depuis le Cumulus, les 5 km se faisaient seuls.
                    steps.Add(GainStep("V33V_LONGUE_GAIN", LongueGainM));
                    steps.Add(FarStep("LS_LONGUE_DIST", d.TargetM));
                    break;
                case "triangle":
                    steps.Add(LaunchStep());
                    for (int k = 0; k < pts.Count; k++) steps.Add(GateStep("LS_TRI_GATE", pts[k], d.PointRadiusM, false, k + 1, pts.Count));
                    break;
                // ---- v28 : cinq leçons de pilotage (index 18 à 22) ----
                case "descente":
                    // Départ en vol : oreilles tenues jusqu'à plus de 2 m/s de chute (3 s), puis oreilles relâchées (1 s : oreilles et
                    // frein tirés ensemble décrochent la voile), spirale engagée (360°, sous 40 m : échec),
                    // puis sortie propre (vol droit et stable 4 s, au-dessus de 40 m).
                    var descEars = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "LS_DESCENTE_EARS", Measure = HoldMeasure(descEars), Done = (pg, dt) => descEars.Update(TaskRules.Flying(pg) && pg.BigEars && pg.EarsPull > 0.8f && pg.Vario < -2f, dt) });
                    var descRelease = new Hold(1f);
                    steps.Add(new LessonStep { TextKey = "LS_DESCENTE_RELEASE", Measure = HoldMeasure(descRelease), Done = (pg, dt) => descRelease.Update(TaskRules.Flying(pg) && !pg.BigEars && pg.EarsPull < 0.05f && !pg.Stalled, dt) });
                    steps.Add(TurnStep("LS_DESCENTE_SPIRAL", 1, 360f, false, 0.3f, AcroLow));
                    var descExit = new Hold(4f);
                    steps.Add(new LessonStep { TextKey = "LS_DESCENTE_EXIT", Measure = HoldMeasure(descExit), Done = (pg, dt) => descExit.Update(TaskRules.Flying(pg) && !pg.BigEars && pg.EarsPull < 0.05f
                        && pg.BrakeLeft < 0.1f && pg.BrakeRight < 0.1f && pg.CollapsedFraction < 0.05f && !pg.Stalled && pg.HeightAboveGround() >= AcroMinAglM, dt) });
                    break;
                case "centrage":
                    // Ascendance repérée (texte du thermique), un tour complet au frein droit franc (30 % au moins), puis 25 m gagnés.
                    steps.Add(LaunchStep());
                    var centreLift = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "LS_THERMIQUE_FIND", Measure = HoldMeasure(centreLift), Done = (pg, dt) => centreLift.Update(TaskRules.Flying(pg) && pg.Vario > 0.5f, dt) });
                    steps.Add(TurnStep("LS_CENTRAGE_CIRCLE", 1, 360f, false, 0.3f));
                    steps.Add(GainStep("LS_CENTRAGE_GAIN", 25f));
                    break;
                case "manche":
                    // Départ de la Crête ; passer à 60 m de la manche (balise du Soaring), sous 40 m du sol : oreilles pour arriver
                    // bas. Un posé avant le passage fait échouer la leçon (« trop loin »).
                    steps.Add(LaunchStep());
                    Vector2 mancheAt = pts.Count > 0 ? pts[0] : target;
                    steps.Add(new LessonStep
                    {
                        TextKey = "LS_MANCHE_PASS",
                        Measure = pg => new LessonProgress(Dist(pg, mancheAt), MancheRadiusM, MeasureUnit.Meters, true),
                        Done = (pg, dt) => TaskRules.Flying(pg) && Dist(pg, mancheAt) <= MancheRadiusM && pg.HeightAboveGround() <= MancheMaxAglM,
                        Fatal = pg => TaskRules.Ended(pg) ? "LS_FAIL_FAR" : null,
                        Aim = new LessonAim(mancheAt, 1, 1, true),
                    });
                    break;
                case "vent":
                    // Vent fort : sur place 30 s à moins de 150 m du décollage, sans décrocher ni fermer la voile. Le point de
                    // référence est pris au premier instant en vol de l'étape.
                    steps.Add(LaunchStep());
                    Vector2 windOrigin = Vector2.Zero;
                    bool windHas = false;
                    var windHold = new Hold(30f);
                    steps.Add(new LessonStep
                    {
                        TextKey = "LS_VENT_HOLD",
                        Measure = HoldMeasure(windHold),
                        Done = (pg, dt) =>
                        {
                            if (!windHas && TaskRules.Flying(pg)) { windOrigin = TaskRules.PilotXZ(pg); windHas = true; }
                            if (!windHas) return false;
                            var p = TaskRules.PilotXZ(pg);
                            return windHold.Update(TaskRules.Flying(pg) && !pg.Stalled && pg.CollapsedFraction < 0.05f
                                                   && TaskRules.Horizontal(p.X, p.Y, windOrigin.X, windOrigin.Y) <= 150f, dt);
                        },
                    });
                    break;
                case "plouf":
                    // Plouf du matin : accélérateur enfoncé 3 s pour traverser l'air qui descend, puis 1,5 km à vol d'oiseau sans
                    // passer sous 30 m du sol une fois monté au-dessus (les thermiques du matin font monter ; échec « trop bas »).
                    steps.Add(LaunchStep());
                    var ploufSpeed = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "LS_PLOUF_SPEED", Measure = HoldMeasure(ploufSpeed), Done = (pg, dt) => ploufSpeed.Update(TaskRules.Flying(pg) && pg.Speedbar > 0.5f, dt) });
                    var ploufFar = FarStep("LS_PLOUF_FAR", d.TargetM);
                    bool ploufHigh = false;
                    ploufFar.Fatal = pg =>
                    {
                        if (!TaskRules.Flying(pg)) return null;
                        if (pg.HeightAboveGround() >= 30f) ploufHigh = true;
                        return ploufHigh && pg.HeightAboveGround() < 30f ? "LS_FAIL_LOW" : null;
                    };
                    steps.Add(ploufFar);
                    break;
                // ---- v30 : parcours de pilotage, niveau basique (index 23 à 26) ----
                case "pil_droit":
                    // Vol droit à vitesse bras hauts : freins et accélérateur relâchés, cap tenu à 10° près pendant 8 s.
                    steps.Add(LaunchStep());
                    steps.Add(HeadingHoldStep("LS_PB_STRAIGHT", 8f, 10f, pg => pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f && pg.Speedbar < 0.05f));
                    break;
                case "pil_virages":
                    // Virages doux (frein au plus à 60 %) : 90° à gauche, puis 180° à droite, au cap visé.
                    steps.Add(LaunchStep());
                    steps.Add(TurnStep("LS_PB_TURN90", -1, 90f, false, 0.1f, null, 0.6f));
                    steps.Add(TurnStep("LS_PB_TURN180", 1, 180f, false, 0.1f, null, 0.6f));
                    break;
                case "pil_freins":
                    // Contrôle de vitesse : les deux freins entre 30 et 60 % pendant 4 s (sans décrocher), puis relâchés 3 s.
                    steps.Add(LaunchStep());
                    steps.Add(BandStep("LS_PB_BRAKE", 0.3f, 0.6f, 4f));
                    steps.Add(ReleaseStep("LS_PB_RELEASE", 3f));
                    break;
                case "pil_approche_u":
                    // Approche en U : demi-tour (180°) sans toucher le sol, puis posé debout dans la zone de 40 m.
                    steps.Add(TurnStep("LS_PB_UTURN", -1, 180f, false, 0.15f, FarIfEnded));
                    steps.Add(LandingStep("LS_PB_LAND", target, d.LandingRadiusM));
                    break;
                // ---- v30 : niveau normal (index 27 à 30) ----
                case "pil_huit":
                    // Huit autour du repère (le posé du Soaring) : passer son cylindre, s'écarter de 150 m, revenir dans le cylindre.
                    // Deux repères ne tiennent pas : la Crête est plus haut que le posé, il faudrait remonter (v30, voir la doc).
                    steps.Add(LaunchStep());
                    if (pts.Count > 0)
                    {
                        Vector2 huitAt = pts[0];
                        steps.Add(GateStep("LS_PN_HUIT_A", huitAt, d.PointRadiusM, false, 1, 2));
                        steps.Add(new LessonStep
                        {
                            TextKey = "LS_PN_HUIT_OUT",
                            Done = (pg, dt) => TaskRules.Flying(pg) && Dist(pg, huitAt) >= HuitOutM,
                        });
                        steps.Add(GateStep("LS_PN_HUIT_BACK", huitAt, d.PointRadiusM, false, 2, 2));
                    }
                    break;
                case "pil_tangage":
                    // Abattée amortie : accélérateur à fond 2 s, puis relâché ; le tangage doit revenir stable (± 5°) avec des freins doux.
                    var tangagePush = new Hold(2f);
                    var tangageDamp = new Hold(3f);
                    float tangageRef = 0f;
                    // Le tangage de référence (assiette de vol avant la poussée) est pris à l'entrée de la première étape.
                    steps.Add(new LessonStep
                    {
                        TextKey = "LS_PN_TANG_PUSH",
                        Enter = pg => tangageRef = pg.LinePitchDeg,
                        Measure = HoldMeasure(tangagePush), Done = (pg, dt) => tangagePush.Update(TaskRules.Flying(pg) && !pg.Stalled && pg.Speedbar >= 0.9f, dt),
                    });
                    steps.Add(new LessonStep
                    {
                        TextKey = "LS_PN_TANG_DAMP",
                        Measure = HoldMeasure(tangageDamp), Done = (pg, dt) => tangageDamp.Update(TaskRules.Flying(pg) && !pg.Stalled && pg.CollapsedFraction < 0.05f && pg.Speedbar < 0.1f
                                                            && pg.BrakeLeft <= 0.5f && pg.BrakeRight <= 0.5f
                                                            && MathF.Abs(pg.LinePitchDeg - tangageRef) <= 6f, dt),
                    });
                    break;
                case "pil_accel":
                    // Accélérateur et cap tenu : accélérateur enfoncé (au moins 50 %) 6 s, cap tenu à 12° près, puis relâché 3 s.
                    steps.Add(LaunchStep());
                    steps.Add(HeadingHoldStep("LS_PN_ACCEL_HOLD", 6f, 12f, pg => pg.Speedbar >= 0.5f));
                    steps.Add(ReleaseStep("LS_PN_ACCEL_RELEASE", 3f));
                    break;
                case "pil_approche_s":
                    // Approche en S : 60° à gauche puis 60° à droite, puis posé debout dans la zone de 40 m.
                    steps.Add(TurnStep("LS_PN_S_LEFT", -1, 60f, false, 0.15f, FarIfEnded));
                    steps.Add(TurnStep("LS_PN_S_RIGHT", 1, 60f, false, 0.15f, FarIfEnded));
                    steps.Add(LandingStep("LS_PN_S_LAND", target, d.LandingRadiusM));
                    break;
                // ---- v30 : niveau avancé (index 31 à 34) ----
                case "av_engage":
                    // Virages engagés (frein à 45 %, 270° chacun), sans spirale qui pique : au-delà de 5 m/s de chute, échec.
                    steps.Add(TurnStep("LS_PA_ENGAGE_L", -1, 270f, false, 0.4f, SpiralOrLow));
                    steps.Add(TurnStep("LS_PA_ENGAGE_R", 1, 270f, false, 0.4f, SpiralOrLow));
                    break;
                case "av_wingover":
                    // Wing-over léger : deux balancements à la sellette (45° à gauche, 45° à droite), sans frein.
                    steps.Add(TurnStep("LS_PA_SWING_L", -1, 45f, true, 0f, AcroLow));
                    steps.Add(TurnStep("LS_PA_SWING_R", 1, 45f, true, 0f, AcroLow));
                    steps.Add(TurnStep("LS_PA_SWING_L", -1, 45f, true, 0f, AcroLow));
                    steps.Add(TurnStep("LS_PA_SWING_R", 1, 45f, true, 0f, AcroLow));
                    break;
                case "av_fermeture":
                    // Fermeture asymétrique simulée : vol droit 6 s, fermeture à gauche (le cap à ce moment sert de référence),
                    // réouverture, puis cap tenu à 15° près pendant 5 s.
                    steps.Add(LaunchStep());
                    steps.Add(StableStep("LS_PA_FERM_STABLE", 6f));
                    float fermetureCap = 0f;
                    var fermeture = CollapseStep("LS_PA_FERM_COLLAPSE", pg => pg.ProvokeCollapse(-1, 0.5f));
                    var fermetureEnter = fermeture.Enter;
                    fermeture.Enter = pg => { fermetureCap = pg.HeadingDeg; fermetureEnter(pg); };
                    steps.Add(fermeture);
                    steps.Add(CounterStep("V33V_SIV_COUNTER", 1));   // V33-VALIDATION : contre-braquage exigé (le cap tenait seul)
                    var fermetureHold = new Hold(5f);
                    steps.Add(new LessonStep
                    {
                        TextKey = "LS_PA_FERM_HOLD",
                        Measure = HoldMeasure(fermetureHold), Done = (pg, dt) => fermetureHold.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f && !pg.Stalled
                                                                 && MathF.Abs(TaskRules.WrapDeg(pg.HeadingDeg - fermetureCap)) <= 15f, dt),
                    });
                    break;
                case "av_courte":
                    // Approche courte par vent fort : sous 20 m du sol (dans le vent), puis posé debout dans la zone de 25 m.
                    steps.Add(new LessonStep
                    {
                        TextKey = "LS_PA_COURTE_LOW",
                        Done = (pg, dt) => TaskRules.Flying(pg) && pg.HeightAboveGround() < 20f,
                        Fatal = pg => TaskRules.Ended(pg) ? "LS_FAIL_FAR" : null,
                        Aim = new LessonAim(target, 0, 0, true),
                    });
                    steps.Add(LandingStep("LS_PA_COURTE_LAND", target, d.LandingRadiusM));
                    break;
                default:
                    if (!BuildTrack(d, steps, target, pts)) throw new ArgumentException("Leçon inconnue : " + d.Id);   // V33-LECONS
                    break;
            }
            LessonHeights.Apply(steps);   // § 5 : hauteur minimale par étape
            return new LessonTask(steps, d.LandingIsSuccess, flags);
        }

        /// <summary>Construit la tâche d'une leçon avec son posé et ses balises lus dans la région : les mêmes étapes que le vol
        /// (prévisualisation des objectifs : fiche de la leçon, tests).</summary>
        public static LessonTask BuildFor(LessonDef d, RegionData region)
        {
            var landing = LandingOf(d, region);
            return Build(d, landing == null ? (Vector2?)null : new Vector2(landing.X, landing.Z), PointsOf(d, region));
        }

        /// <summary>Lieu de départ d'une leçon : un POI de la région, ou la pente-école (point calé sur le relief réel).</summary>
        public static Poi SiteOf(LessonDef d, RegionData region)
        {
            if (d.Site != SoftSiteId) return TrackSiteOf(d, region) ?? region.Poi(d.Site);
            return new Poi
            {
                Id = SoftSiteId, Name = "Pente-école du Soaring", Type = "takeoff",
                X = SoftX, Z = SoftZ, Y = region.GroundAt(SoftX, SoftZ), HeadingDeg = SoftHeadingDeg,
            };
        }

        /// <summary>Posé visé d'une leçon (POI « landing »), ou null si la leçon n'en a pas.</summary>
        public static Poi LandingOf(LessonDef d, RegionData region) => TrackLandingOf(d, region) ?? (string.IsNullOrEmpty(d.Landing) ? null : region.Poi(d.Landing));

        /// <summary>Balises d'une leçon (v26) : positions (x, z) des POI de `Points`, dans l'ordre (vide si aucune).</summary>
        public static List<Vector2> PointsOf(LessonDef d, RegionData region)
        {
            var track = TrackPointsOf(d, region);   // V33-LECONS : balises calculées (couloir du speedfly)
            if (track != null) return track;
            var list = new List<Vector2>();
            foreach (var id in d.Points)
            {
                var p = region.Poi(id);
                if (p != null) list.Add(new Vector2(p.X, p.Z));
            }
            return list;
        }

        /// <summary>Voile au départ d'une leçon (v25.5), pour la remise en place (école, « Recommencer la leçon ») : rangée pour
        /// le pré-vol (sa première étape l'étale), étalée pour les autres leçons au sol (le pilote est au décollage, prêt à
        /// courir), en vol pour l'approche (départ en l'air).</summary>
        public static WingStart StartWingOf(LessonDef d)
        {
            if (d.Start == LessonStart.Air) return WingStart.Air;
            return d.Id == FirstId ? WingStart.Packed : WingStart.Spread;
        }

        /// <summary>Distance horizontale (m) du pilote à un point (x, z).</summary>
        static float Dist(Paraglider pg, Vector2 target)
        {
            var p = TaskRules.PilotXZ(pg);
            return TaskRules.Horizontal(p.X, p.Y, target.X, target.Y);
        }

        /// <summary>Vrai si la voile (cap InflationHeading, posé à l'étalage) fait face au vent à `tolDeg` près : le cap
        /// pour faire face au vent est celui d'où il vient, au point du pilote (sens : fwd = (sin h, 0, −cos h)).</summary>
        public static bool FacingWind(Paraglider pg, float tolDeg)
        {
            if (pg.Atmosphere == null) return false;
            var w = pg.Atmosphere.WindAt(pg.PilotWorldPosition(), 0f);
            if (w.X == 0f && w.Z == 0f) return false;
            float into = MathF.Atan2(-w.X, w.Z) * 180f / MathF.PI;
            float cap = pg.InflationHeading * 180f / MathF.PI;
            return MathF.Abs(TaskRules.WrapDeg(cap - into)) <= tolDeg;
        }

        /// <summary>Voile au-dessus de la tête au sol, sans fermeture : la condition de temporisation (le pilote ne décolle pas).</summary>
        static bool OverheadStable(Paraglider pg) => pg.CurrentState == Paraglider.State.Ground && pg.CollapsedFraction < 0.1f;

        /// <summary>Acrobatie : sous `AcroMinAglM` au-dessus du sol en vol, la leçon échoue (« trop bas »).</summary>
        static string AcroLow(Paraglider pg) => TaskRules.Flying(pg) && pg.HeightAboveGround() < AcroMinAglM ? "LS_FAIL_LOW" : null;

        /// <summary>Décollage : vol à 5 m du sol au moins (TakeoffClimbM).</summary>
        static LessonStep LaunchStep() => new LessonStep
        {
            TextKey = "LS_LAUNCH",
            Done = (pg, dt) => TaskRules.Flying(pg) && pg.HeightAboveGround() >= Paraglider.TakeoffClimbM,
        };

        /// <summary>Vol droit et stable (sans fermeture ni décrochage) pendant `seconds`.</summary>
        static LessonStep StableStep(string key, float seconds)
        {
            var h = new Hold(seconds);
            return new LessonStep
            {
                TextKey = key,
                Measure = HoldMeasure(h), Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f && !pg.Stalled, dt),
            };
        }

        /// <summary>Freinage (v26) : les deux freins au moins à `share` (0..1) pendant `seconds`, sans décrochage.</summary>
        static LessonStep BrakeStep(string key, float share, float seconds)
        {
            var h = new Hold(seconds);
            return new LessonStep
            {
                TextKey = key,
                Measure = HoldMeasure(h), Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.BrakeLeft >= share && pg.BrakeRight >= share && !pg.Stalled, dt),
            };
        }

        /// <summary>Virage de `deg` degrés dans le sens `side` (−1 gauche, +1 droite) : au frein (`brakes`, du même côté) ou
        /// à la sellette seule (`brakes` faux : sans frein, la sellette penche dans le même sens). Le cap est cumulé, sans
        /// tenir compte des tours complets au-delà de la valeur demandée. `minBrake` : course de frein du côté (v26, figures).
        /// `fatal` : échec propre à l'étape (v26, altitude minimale des figures).</summary>
        static LessonStep TurnStep(string key, int side, float deg, bool shift, float minBrake = 0.15f, Func<Paraglider, string> fatal = null,
                                   float maxBrake = 1f)
        {
            float prev = 0f, acc = 0f;
            bool started = false;
            return new LessonStep
            {
                TextKey = key,
                Fatal = fatal,
                Measure = pg => new LessonProgress(acc, deg, MeasureUnit.Degrees),
                Enter = pg => { prev = pg.HeadingDeg; acc = 0f; started = true; },
                Done = (pg, dt) =>
                {
                    if (!started) { prev = pg.HeadingDeg; started = true; }
                    float h = pg.HeadingDeg;
                    float d = TaskRules.WrapDeg(h - prev);
                    prev = h;
                    if (!TaskRules.Flying(pg)) return false;
                    float sideBrake = side < 0 ? pg.BrakeLeft : pg.BrakeRight;
                    bool ok = shift
                        ? (pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f && pg.WeightShift * side > 0.5f)
                        : sideBrake > minBrake && sideBrake <= maxBrake;
                    if (ok && d * side > 0f) acc += Math.Abs(d);
                    return acc >= deg;
                },
            };
        }

        /// <summary>Altitude gagnée en ascendance (vario positif) : `metres` à cumuler. `examFatal` : une fin de vol avant
        /// le gain (posé, chute) fait échouer l'examen.</summary>
        static LessonStep GainStep(string key, float metres, bool examFatal = false)
        {
            float gain = 0f, prev = 0f;
            bool has = false;
            return new LessonStep
            {
                TextKey = key,
                Measure = pg => new LessonProgress(gain, metres, MeasureUnit.Meters),
                Done = (pg, dt) =>
                {
                    if (!TaskRules.Flying(pg)) { has = false; return false; }
                    float alt = (float)pg.Altitude();
                    if (has && pg.Vario > 0f && alt > prev) gain += alt - prev;
                    prev = alt;
                    has = true;
                    return gain >= metres;
                },
                Fatal = examFatal ? (pg => TaskRules.Ended(pg) ? "LS_FAIL_LANDED" : null) : (Func<Paraglider, string>)null,
            };
        }

        /// <summary>Parcours (v26) : `metres` parcourus au sol du vol (à vol d'oiseau cumulé) pendant que `cond` est vraie.</summary>
        static LessonStep PathStep(string key, float metres, Func<Paraglider, bool> cond)
        {
            float acc = 0f;
            bool has = false;
            Vector2 prev = Vector2.Zero;
            return new LessonStep
            {
                TextKey = key,
                Measure = pg => new LessonProgress(acc, metres, MeasureUnit.Meters),
                Done = (pg, dt) =>
                {
                    var p = TaskRules.PilotXZ(pg);
                    if (has && cond(pg)) acc += Vector2.Distance(p, prev);
                    prev = p;
                    has = true;
                    return acc >= metres;
                },
            };
        }

        /// <summary>Distance du décollage (v26) : `metres` à vol d'oiseau du point où la leçon a commencé en vol (le premier
        /// pas en vol, à 5 m du sol près du décollage).</summary>
        static LessonStep FarStep(string key, float metres)
        {
            Vector2 origin = Vector2.Zero;
            bool has = false;
            float far = 0f;
            return new LessonStep
            {
                TextKey = key,
                Measure = pg => new LessonProgress(far, metres, MeasureUnit.Meters),
                Done = (pg, dt) =>
                {
                    if (!TaskRules.Flying(pg)) return false;
                    var p = TaskRules.PilotXZ(pg);
                    if (!has) { origin = p; has = true; }
                    far = TaskRules.Horizontal(p.X, p.Y, origin.X, origin.Y);
                    return far >= metres;
                },
            };
        }

        /// <summary>Passage d'une balise (v26) : le pilote en vol dans le cylindre `radius` autour de `p` ; `speed` : accélérateur
        /// enfoncé au passage (speedfly). `index` / `count` : rang de la balise dans le parcours (repère du guidage).</summary>
        static LessonStep GateStep(string key, Vector2 p, float radius, bool speed, int index, int count)
        {
            return new LessonStep
            {
                TextKey = key,
                Measure = pg => new LessonProgress(Dist(pg, p), radius, MeasureUnit.Meters, true),
                EndKey = FailGate,   // L2 : posé avant la balise = balise manquée
                Done = (pg, dt) => TaskRules.Flying(pg) && Dist(pg, p) <= radius && (!speed || pg.Speedbar > 0.5f),
                Aim = new LessonAim(p, index, count, index == count),
            };
        }

        /// <summary>Posé visé : voile posée, debout, à `radiusM` ou moins du point `target` (x, z). Un posé plus loin fait
        /// échouer la leçon (« trop loin »). Le repère du guidage est la cible.</summary>
        static LessonStep LandingStep(string key, Vector2 target, float radiusM) => new LessonStep
        {
            TextKey = key,
            Measure = pg => new LessonProgress(Dist(pg, target), radiusM, MeasureUnit.Meters, true),
            Done = (pg, dt) => pg.CurrentState == Paraglider.State.Landed && pg.PilotState.Standing && Dist(pg, target) <= radiusM,
            Fatal = pg => pg.CurrentState == Paraglider.State.Landed && Dist(pg, target) > radiusM ? "LS_FAIL_FAR" : null,
            Aim = new LessonAim(target, 0, 0, true),
        };

        /// <summary>Fermeture provoquée (à l'entrée) : faite quand elle a été vue puis s'est rouverte (1 s stable).</summary>
        static LessonStep CollapseStep(string key, Action<Paraglider> provoke)
        {
            bool seen = false;
            var reopened = new Hold(1f);
            return new LessonStep
            {
                TextKey = key,
                Enter = provoke,
                Done = (pg, dt) =>
                {
                    if (pg.CollapsedFraction >= 0.2f) seen = true;
                    return seen && reopened.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f, dt);
                },
            };
        }

        /// <summary>Cap tenu (v30) : `seconds` de vol sans dévier de plus de `tolDeg` du cap pris à l'entrée de l'étape, avec
        /// la commande `controls` (freins, accélérateur) vraie. Voile ouverte et stable.</summary>
        static LessonStep HeadingHoldStep(string key, float seconds, float tolDeg, Func<Paraglider, bool> controls)
        {
            var h = new Hold(seconds);
            float cap = 0f;
            return new LessonStep
            {
                TextKey = key,
                Enter = pg => cap = pg.HeadingDeg,
                Measure = HoldMeasure(h), Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f && !pg.Stalled && controls(pg)
                                            && MathF.Abs(TaskRules.WrapDeg(pg.HeadingDeg - cap)) <= tolDeg, dt),
            };
        }

        /// <summary>Freins tenus dans une bande (v30) : les deux freins entre `lo` et `hi` (0..1) pendant `seconds`, sans décrochage.</summary>
        static LessonStep BandStep(string key, float lo, float hi, float seconds)
        {
            var h = new Hold(seconds);
            return new LessonStep
            {
                TextKey = key,
                Measure = HoldMeasure(h), Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && !pg.Stalled
                                            && pg.BrakeLeft >= lo && pg.BrakeLeft <= hi && pg.BrakeRight >= lo && pg.BrakeRight <= hi, dt),
            };
        }

        /// <summary>Freins et accélérateur relâchés (v30) : vol sans décrochage pendant `seconds`.</summary>
        static LessonStep ReleaseStep(string key, float seconds)
        {
            var h = new Hold(seconds);
            return new LessonStep
            {
                TextKey = key,
                Measure = HoldMeasure(h), Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && !pg.Stalled && pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f
                                            && pg.Speedbar < 0.05f, dt),
            };
        }

        /// <summary>Échec d'une spirale (v30) : sous 40 m (AcroLow), ou chute au-delà de `SpiralSinkMs` en vol.</summary>
        static string SpiralOrLow(Paraglider pg)
        {
            if (AcroLow(pg) != null) return AcroLow(pg);
            return TaskRules.Flying(pg) && pg.Vario < -LessonCatalog.SpiralSinkMs ? "LS_FAIL_SPIRAL" : null;
        }

        /// <summary>Échec d'une approche : posé avant la fin de l'étape (v30 : le posé est hors de la zone visée).</summary>
        static string FarIfEnded(Paraglider pg) => TaskRules.Ended(pg) ? "LS_FAIL_FAR" : null;

        /// <summary>Récupération : voile rouverte, freins relâchés, vol droit pendant 5 s.</summary>
        static LessonStep RecoverStep()
        {
            var h = new Hold(5f);
            return new LessonStep
            {
                TextKey = "LS_SIV_RECOVER",
                Measure = HoldMeasure(h), Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f
                                            && pg.BrakeLeft < 0.1f && pg.BrakeRight < 0.1f, dt),
            };
        }
    }
}
