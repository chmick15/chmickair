using System;
using System.Collections.Generic;
using System.Numerics;

// École (jalon 6, v17) : cursus de 12 leçons, dans l'ordre, inspiré du brevet initial et du brevet de pilote FFVL (noms
// fictifs), puis progression après le brevet (v26) : vol de pente, soaring, acrobatie de base, speedfly, vol longue distance,
// cross (triangle de balises). Au sol, sur la pente-école douce (12–18°, relief réel : bas de la Crête du Soaring,
// `SoftSiteId`), vent de nord (préréglage « soaring ») : pré-vol et lecture du vent, gonflage dos voile (temporisé, puis
// « tuer » la voile aux freins à fond ; le retournement sous la voile n'est pas modélisé), décollage et freinage, virages,
// sellette, oreilles. En vol : thermique ; premier grand vol (décollage → atterrissage du Soaring, posé < 30 m) ; approche ;
// brevet de pilote (examen depuis la Crête du Soaring : gain de 150 m en thermique, posé < 25 m à l'atterrissage du Soaring,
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
    }

    /// <summary>Leçon en cours : étapes successives, réussie après la dernière, échouée sur une étape fatale.</summary>
    public sealed class LessonTask : IFlightTask
    {
        readonly List<LessonStep> _steps;
        readonly bool _landingIsSuccess;
        bool _airborne, _entered;

        public LessonTask(IList<LessonStep> steps, bool landingIsSuccess)
        {
            _steps = new List<LessonStep>(steps);
            _landingIsSuccess = landingIsSuccess;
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
            if (TaskRules.Flying(pg)) _airborne = true;
            if (pg.CurrentState == Paraglider.State.Crashed) { Fail("LS_FAIL_CRASH"); return; }
            if (pg.CurrentState == Paraglider.State.InTree) { Fail("LS_FAIL_TREE"); return; }
            if (_airborne && !_landingIsSuccess && TaskRules.Ended(pg)) { Fail("LS_FAIL_LANDED"); return; }
            var fatal = _steps[Index].Fatal?.Invoke(pg);
            if (fatal != null) { Fail(fatal); return; }
            if (!_entered)
            {
                _entered = true;
                _steps[Index].Enter?.Invoke(pg);
            }
            if (!_steps[Index].Done(pg, dt)) return;
            Index++;
            _entered = false;
            if (Index >= _steps.Count) Status = TaskStatus.Succeeded;
        }

        /// <summary>Confirmation du joueur : coche l'étape manuelle courante (check-list pré-vol). Faux sans effet ailleurs.</summary>
        public bool Confirm()
        {
            if (Status != TaskStatus.Running || Index >= _steps.Count || !_steps[Index].Manual) return false;
            Index++;
            _entered = false;
            if (Index >= _steps.Count) Status = TaskStatus.Succeeded;
            return true;
        }

        void Fail(string key) { Status = TaskStatus.Failed; FailKey = key; }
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
    }

    /// <summary>Les dix-huit leçons de l'école, dans l'ordre (chaque leçon exige la précédente réussie).</summary>
    public static class LessonCatalog
    {
        /// <summary>Pente-école (site hors POI) : bas de la Crête du Soaring, pente de 13–15° descendant vers le nord,
        /// à ~100 m de l'atterrissage du Soaring (relief réel, vérifié par SchoolTests.SoftSiteIsAGentleNorthSlope).</summary>
        public const string SoftSiteId = "pente_ecole";
        /// <summary>Première leçon du cursus (proposée par le moniteur à la première rencontre).</summary>
        public const string FirstId = "prevol";
        public const float SoftX = 4800f, SoftZ = -104f, SoftHeadingDeg = 0f;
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
        /// <summary>Préréglage des leçons en vol avec thermiques (thermique, examen).</summary>
        public const string ThermalPreset = "cross_day";
        /// <summary>Posé du premier grand vol (< 30 m) et de l'examen (< 25 m).</summary>
        public const float FirstLandingM = 30f, ExamLandingM = 25f;
        /// <summary>Altitude minimale des figures de l'acrobatie (m au-dessus du sol) : en dessous, la leçon échoue.</summary>
        public const float AcroMinAglM = 40f;
        /// <summary>Hauteur de départ de l'acrobatie, au-dessus du lac (m).</summary>
        public const float AcroStartAglM = 120f;

        public static List<LessonDef> All()
        {
            return new List<LessonDef>
            {
                new LessonDef { Id = "prevol", Index = 0, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_PREVOL_NAME", BriefKey = "LS_PREVOL_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "gonflage", Index = 1, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_GONFLAGE_NAME", BriefKey = "LS_GONFLAGE_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "decollage", Index = 2, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_DECOLLAGE_NAME", BriefKey = "LS_DECOLLAGE_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "virages", Index = 3, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_VIRAGES_NAME", BriefKey = "LS_VIRAGES_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "sellette", Index = 4, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_SELLETTE_NAME", BriefKey = "LS_SELLETTE_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "oreilles", Index = 5, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset, NameKey = "LS_OREILLES_NAME", BriefKey = "LS_OREILLES_BRIEF", RewardCoins = 2 },
                new LessonDef { Id = "thermique", Index = 6, Start = LessonStart.Ground, Site = InFlight, Preset = ThermalPreset, NameKey = "LS_THERMIQUE_NAME", BriefKey = "LS_THERMIQUE_BRIEF", RewardCoins = 3 },
                new LessonDef { Id = "premier_vol", Index = 7, Start = LessonStart.Ground, Site = SoftSiteId, Landing = Landing, Preset = GroundPreset, NameKey = "LS_PREMIER_VOL_NAME", BriefKey = "LS_PREMIER_VOL_BRIEF", Licence = "decollage", LandingIsSuccess = true, RewardCoins = 3, LicenceBonus = 10 },
                new LessonDef { Id = "approche", Index = 8, Start = LessonStart.Air, Site = Landing, Landing = Landing, Preset = GroundPreset, NameKey = "LS_APPROCHE_NAME", BriefKey = "LS_APPROCHE_BRIEF", LandingIsSuccess = true, RewardCoins = 3 },
                // v26 : l'examen part de la Crête du Soaring (315 m du posé de l'école, 150 m à gagner en thermique) ; avant,
                // il partait des Alpages pour un posé à 4 km, hors de portée d'une leçon.
                new LessonDef { Id = "brevet_pilote", Index = 9, Start = LessonStart.Ground, Site = Ridge, Landing = Landing, LandingRadiusM = ExamLandingM, Preset = ThermalPreset, NameKey = "LS_BREVET_NAME", BriefKey = "LS_BREVET_BRIEF", Licence = "cross", LandingIsSuccess = true,
                    Requires = new[] { "virages", "sellette", "thermique", "approche" }, MinFlights = 3, RewardCoins = 3, LicenceBonus = 20 },
                new LessonDef { Id = "siv_asym", Index = 10, Start = LessonStart.Ground, Site = InFlight, Preset = "blue_morning", NameKey = "LS_SIV_ASYM_NAME", BriefKey = "LS_SIV_ASYM_BRIEF", NeedsIncidents = true, RewardCoins = 3 },
                new LessonDef { Id = "siv_frontale", Index = 11, Start = LessonStart.Ground, Site = InFlight, Preset = "blue_morning", NameKey = "LS_SIV_FRONT_NAME", BriefKey = "LS_SIV_FRONT_BRIEF", Licence = "siv", NeedsIncidents = true, RewardCoins = 3, LicenceBonus = 30 },
                // v26 : progression après le brevet. Pas de brevet nouveau : seulement des pièces.
                new LessonDef { Id = "pente", Index = 12, Start = LessonStart.Ground, Site = Ridge, Preset = GroundPreset, NameKey = "LS_PENTE_NAME", BriefKey = "LS_PENTE_BRIEF", RewardCoins = 3 },
                new LessonDef { Id = "soaring", Index = 13, Start = LessonStart.Ground, Site = Ridge, Preset = GroundPreset, NameKey = "LS_SOARING_NAME", BriefKey = "LS_SOARING_BRIEF", RewardCoins = 3 },
                new LessonDef { Id = "acro", Index = 14, Start = LessonStart.Air, Site = "atterro_port", StartAglM = AcroStartAglM, Preset = "blue_morning", NameKey = "LS_ACRO_NAME", BriefKey = "LS_ACRO_BRIEF", RewardCoins = 4 },
                new LessonDef { Id = "speedfly", Index = 15, Start = LessonStart.Ground, Site = "deco_cumulus", Preset = "blue_morning", Points = new[] { "saint_aile", "atterro_saint_aile" }, PointRadiusM = 250f, NameKey = "LS_SPEEDFLY_NAME", BriefKey = "LS_SPEEDFLY_BRIEF", RewardCoins = 4 },
                new LessonDef { Id = "longue", Index = 16, Start = LessonStart.Ground, Site = "deco_cumulus", Preset = ThermalPreset, TargetM = 5000f, NameKey = "LS_LONGUE_NAME", BriefKey = "LS_LONGUE_BRIEF", RewardCoins = 5 },
                new LessonDef { Id = "triangle", Index = 17, Start = LessonStart.Ground, Site = "deco_cumulus", Preset = ThermalPreset, Points = new[] { "saint_aile", "atterro_saint_aile", "atterro_soaring" }, PointRadiusM = 400f, NameKey = "LS_TRIANGLE_NAME", BriefKey = "LS_TRIANGLE_BRIEF", RewardCoins = 5 },
            };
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
            var target = landing ?? Vector2.Zero;
            var pts = points ?? new List<Vector2>();
            switch (d.Id)
            {
                case "prevol":
                    // Check-list (v19) : étaler, puis cocher une à une. Cases manuelles (Entrée / A) et cases vérifiées (freins
                    // libres 1 s, voile face au vent 2 s). Le secours est en place : le moniteur en prête un pour l'école ; sa poignée et ses
                    // goupilles se vérifient à la main (v21, 9 cases au total).
                    steps.Add(new LessonStep { TextKey = "LS_PREVOL_SPREAD", Done = (pg, dt) => pg.Stowage == Paraglider.WingStowage.Spread && pg.CurrentState != Paraglider.State.Flying });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_HARNESS", Manual = true, Done = (pg, dt) => false });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_HELMET", Manual = true, Done = (pg, dt) => false });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_LINES", Manual = true, Done = (pg, dt) => false });
                    var brakes = new Hold(1f);
                    steps.Add(new LessonStep { TextKey = "LS_CHK_BRAKES", Done = (pg, dt) => brakes.Update(pg.Stowage == Paraglider.WingStowage.Spread
                        && pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f && pg.CmdBrakeLeft < 0.05f && pg.CmdBrakeRight < 0.05f, dt) });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_RESCUE", Manual = true, Done = (pg, dt) => false });
                    steps.Add(new LessonStep { TextKey = "LS_CHK_RESCUE_HANDLE", Manual = true, Done = (pg, dt) => false });   // v21 : 9e case
                    steps.Add(new LessonStep { TextKey = "LS_CHK_BULLETIN", Manual = true, Done = (pg, dt) => false });
                    var face = new Hold(2f);
                    steps.Add(new LessonStep { TextKey = "LS_PREVOL_WIND", Done = (pg, dt) => face.Update(pg.Stowage == Paraglider.WingStowage.Spread && FacingWind(pg, 30f), dt) });
                    break;
                case "gonflage":
                    // v26 : gonfler, contrôler au-dessus de la tête, puis tuer la voile (freins à fond) : trois étapes mesurées.
                    steps.Add(new LessonStep { TextKey = "LS_GONFLAGE_INFLATE", Done = (pg, dt) => pg.CurrentState == Paraglider.State.Ground });
                    var hold = new Hold(4f);
                    steps.Add(new LessonStep { TextKey = "LS_GONFLAGE_HOLD", Done = (pg, dt) => hold.Update(OverheadStable(pg), dt) });
                    // Au sol, la voile s'affale (état « Settling » ou « Landed », jamais en vol) : freins à fond, 1 s.
                    var kill = new Hold(1f);
                    steps.Add(new LessonStep { TextKey = "LS_GONFLAGE_KILL", Done = (pg, dt) => kill.Update(!TaskRules.Flying(pg)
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
                    steps.Add(new LessonStep { TextKey = "LS_OREILLES_EARS", Done = (pg, dt) => ears.Update(TaskRules.Flying(pg) && pg.BigEars && pg.EarsPull > 0.8f, dt) });
                    var bar = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "LS_OREILLES_SPEEDBAR", Done = (pg, dt) => bar.Update(TaskRules.Flying(pg) && pg.Speedbar > 0.7f, dt) });
                    break;
                case "thermique":
                    steps.Add(LaunchStep());
                    var lift = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "LS_THERMIQUE_FIND", Done = (pg, dt) => lift.Update(TaskRules.Flying(pg) && pg.Vario > 0.5f, dt) });
                    steps.Add(GainStep("LS_THERMIQUE_GAIN", 30f));
                    break;
                case "premier_vol":
                    steps.Add(LaunchStep());
                    var glide = new Hold(20f);
                    steps.Add(new LessonStep
                    {
                        TextKey = "LS_PREMIER_VOL_FLY",
                        Done = (pg, dt) => glide.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f && !pg.Stalled
                                                        && Dist(pg, target) < 400f, dt),
                        Fatal = pg => TaskRules.Ended(pg) ? "LS_FAIL_LANDED" : null,
                    });
                    steps.Add(LandingStep("LS_PREMIER_VOL_LAND", target, d.LandingRadiusM));
                    break;
                case "approche":
                    steps.Add(new LessonStep { TextKey = "LS_APPROCHE_DESCEND", Done = (pg, dt) => TaskRules.Flying(pg) && pg.HeightAboveGround() < 15f });
                    steps.Add(new LessonStep { TextKey = "LS_APPROCHE_LAND", Done = (pg, dt) => pg.CurrentState == Paraglider.State.Landed && pg.PilotState.Standing });
                    break;
                case "brevet_pilote":
                    steps.Add(LaunchStep());
                    steps.Add(GainStep("LS_BREVET_GAIN", 150f, true));
                    steps.Add(LandingStep("LS_BREVET_LAND", target, d.LandingRadiusM));
                    break;
                case "siv_asym":
                    steps.Add(LaunchStep());
                    steps.Add(StableStep("LS_SIV_STABLE", 10f));
                    steps.Add(CollapseStep("LS_SIV_ASYM", pg => pg.ProvokeCollapse(-1, 0.5f)));
                    steps.Add(RecoverStep());
                    break;
                case "siv_frontale":
                    steps.Add(LaunchStep());
                    steps.Add(StableStep("LS_SIV_STABLE", 10f));
                    steps.Add(CollapseStep("LS_SIV_FRONT", pg => pg.ProvokeFrontalCollapse(0.5f)));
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
                    steps.Add(new LessonStep { TextKey = "LS_SOARING_FIND", Done = (pg, dt) => ridgeLift.Update(TaskRules.Flying(pg) && pg.Vario > 0.3f, dt) });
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
                    steps.Add(FarStep("LS_LONGUE_DIST", d.TargetM));
                    break;
                case "triangle":
                    steps.Add(LaunchStep());
                    for (int k = 0; k < pts.Count; k++) steps.Add(GateStep("LS_TRI_GATE", pts[k], d.PointRadiusM, false, k + 1, pts.Count));
                    break;
                default:
                    throw new ArgumentException("Leçon inconnue : " + d.Id);
            }
            return new LessonTask(steps, d.LandingIsSuccess);
        }

        /// <summary>Lieu de départ d'une leçon : un POI de la région, ou la pente-école (point calé sur le relief réel).</summary>
        public static Poi SiteOf(LessonDef d, RegionData region)
        {
            if (d.Site != SoftSiteId) return region.Poi(d.Site);
            return new Poi
            {
                Id = SoftSiteId, Name = "Pente-école du Soaring", Type = "takeoff",
                X = SoftX, Z = SoftZ, Y = region.GroundAt(SoftX, SoftZ), HeadingDeg = SoftHeadingDeg,
            };
        }

        /// <summary>Posé visé d'une leçon (POI « landing »), ou null si la leçon n'en a pas.</summary>
        public static Poi LandingOf(LessonDef d, RegionData region) => string.IsNullOrEmpty(d.Landing) ? null : region.Poi(d.Landing);

        /// <summary>Balises d'une leçon (v26) : positions (x, z) des POI de `Points`, dans l'ordre (vide si aucune).</summary>
        public static List<Vector2> PointsOf(LessonDef d, RegionData region)
        {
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
                Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f && !pg.Stalled, dt),
            };
        }

        /// <summary>Freinage (v26) : les deux freins au moins à `share` (0..1) pendant `seconds`, sans décrochage.</summary>
        static LessonStep BrakeStep(string key, float share, float seconds)
        {
            var h = new Hold(seconds);
            return new LessonStep
            {
                TextKey = key,
                Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.BrakeLeft >= share && pg.BrakeRight >= share && !pg.Stalled, dt),
            };
        }

        /// <summary>Virage de `deg` degrés dans le sens `side` (−1 gauche, +1 droite) : au frein (`brakes`, du même côté) ou
        /// à la sellette seule (`brakes` faux : sans frein, la sellette penche dans le même sens). Le cap est cumulé, sans
        /// tenir compte des tours complets au-delà de la valeur demandée. `minBrake` : course de frein du côté (v26, figures).
        /// `fatal` : échec propre à l'étape (v26, altitude minimale des figures).</summary>
        static LessonStep TurnStep(string key, int side, float deg, bool shift, float minBrake = 0.15f, Func<Paraglider, string> fatal = null)
        {
            float prev = 0f, acc = 0f;
            bool started = false;
            return new LessonStep
            {
                TextKey = key,
                Fatal = fatal,
                Enter = pg => { prev = pg.HeadingDeg; acc = 0f; started = true; },
                Done = (pg, dt) =>
                {
                    if (!started) { prev = pg.HeadingDeg; started = true; }
                    float h = pg.HeadingDeg;
                    float d = TaskRules.WrapDeg(h - prev);
                    prev = h;
                    if (!TaskRules.Flying(pg)) return false;
                    bool ok = shift
                        ? (pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f && pg.WeightShift * side > 0.5f)
                        : (side < 0 ? pg.BrakeLeft : pg.BrakeRight) > minBrake;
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
            return new LessonStep
            {
                TextKey = key,
                Done = (pg, dt) =>
                {
                    if (!TaskRules.Flying(pg)) return false;
                    var p = TaskRules.PilotXZ(pg);
                    if (!has) { origin = p; has = true; }
                    return TaskRules.Horizontal(p.X, p.Y, origin.X, origin.Y) >= metres;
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
                Done = (pg, dt) => TaskRules.Flying(pg) && Dist(pg, p) <= radius && (!speed || pg.Speedbar > 0.5f),
                Aim = new LessonAim(p, index, count, index == count),
            };
        }

        /// <summary>Posé visé : voile posée, debout, à `radiusM` ou moins du point `target` (x, z). Un posé plus loin fait
        /// échouer la leçon (« trop loin »). Le repère du guidage est la cible.</summary>
        static LessonStep LandingStep(string key, Vector2 target, float radiusM) => new LessonStep
        {
            TextKey = key,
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

        /// <summary>Récupération : voile rouverte, freins relâchés, vol droit pendant 5 s.</summary>
        static LessonStep RecoverStep()
        {
            var h = new Hold(5f);
            return new LessonStep
            {
                TextKey = "LS_SIV_RECOVER",
                Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f
                                            && pg.BrakeLeft < 0.1f && pg.BrakeRight < 0.1f, dt),
            };
        }
    }
}
