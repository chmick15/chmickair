using System;
using System.Collections.Generic;
using System.Numerics;

// École (jalon 6, v17) : cursus de 12 leçons, dans l'ordre, inspiré du brevet initial et du brevet de pilote FFVL (noms
// fictifs). Au sol, sur la pente-école douce (12–18°, relief réel : bas de la Crête du Soaring, `SoftSiteId`), vent de
// nord (préréglage « soaring ») : pré-vol et lecture du vent, gonflage dos voile (temporisé ; le retournement sous
// la voile n'est pas modélisé : la direction au sol fait décoller la voile), décollage, virages, sellette,
// oreilles. En vol : thermique ; premier grand vol (décollage → atterrissage du Soaring, posé < 30 m) ; approche ;
// brevet de pilote (examen : gain de 150 m en thermique, posé < 25 m, après 3 vols) ; fermetures (SIV).
// Chaque leçon est une suite d'étapes ; chaque étape a une consigne (clé de texte, touches réelles via {k:x}) et une
// condition de réussite vérifiée sur la simulation. Une étape peut être fatale (`Fatal`, raison LS_FAIL_*). Une leçon
// échoue si la voile s'écrase ou finit dans un arbre, et, sauf pour les leçons qui se terminent par un posé, si elle se
// pose avant la fin. Les fermetures (SIV) sont provoquées par la leçon à l'entrée de son étape, comme un moniteur.
namespace ChMickair.Sim
{
    /// <summary>Une étape de leçon : consigne, condition de réussite (pg, dt → vrai quand faite), action à l'entrée,
    /// échec fatal propre à l'étape (clé LS_FAIL_* ou null).</summary>
    public sealed class LessonStep
    {
        public string TextKey = "";
        public Func<Paraglider, float, bool> Done;
        public Action<Paraglider> Enter;
        public Func<Paraglider, string> Fatal;
        /// <summary>Étape confirmée par le joueur (touche Entrée ou A) : une case de la check-list (v19). Confirm la coche.</summary>
        public bool Manual;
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

    /// <summary>Les douze leçons de l'école, dans l'ordre (chaque leçon exige la précédente réussie).</summary>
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
        /// <summary>Atterrissage de l'école (manche à air), pour le premier grand vol et l'approche.</summary>
        public const string Landing = "atterro_soaring";
        /// <summary>Atterrissage de Saint-Aile : posé de l'examen du brevet de pilote (depuis les Alpages).</summary>
        public const string ExamLanding = "atterro_saint_aile";
        /// <summary>Préréglage des leçons au sol : vent de nord de la pente-école, sans thermique.</summary>
        public const string GroundPreset = "soaring";
        /// <summary>Préréglage des leçons en vol avec thermiques (thermique, examen).</summary>
        public const string ThermalPreset = "cross_day";
        /// <summary>Posé du premier grand vol (< 30 m) et de l'examen (< 25 m).</summary>
        public const float FirstLandingM = 30f, ExamLandingM = 25f;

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
                new LessonDef { Id = "brevet_pilote", Index = 9, Start = LessonStart.Ground, Site = InFlight, Landing = ExamLanding, Preset = ThermalPreset, NameKey = "LS_BREVET_NAME", BriefKey = "LS_BREVET_BRIEF", Licence = "cross", LandingIsSuccess = true,
                    Requires = new[] { "virages", "sellette", "thermique", "approche" }, MinFlights = 3, RewardCoins = 3, LicenceBonus = 20 },
                new LessonDef { Id = "siv_asym", Index = 10, Start = LessonStart.Ground, Site = InFlight, Preset = "blue_morning", NameKey = "LS_SIV_ASYM_NAME", BriefKey = "LS_SIV_ASYM_BRIEF", NeedsIncidents = true, RewardCoins = 3 },
                new LessonDef { Id = "siv_frontale", Index = 11, Start = LessonStart.Ground, Site = InFlight, Preset = "blue_morning", NameKey = "LS_SIV_FRONT_NAME", BriefKey = "LS_SIV_FRONT_BRIEF", Licence = "siv", NeedsIncidents = true, RewardCoins = 3, LicenceBonus = 30 },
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

        /// <summary>Numéro de la leçon (1 à 12, comme à l'école) qui délivre ce brevet ; 0 si aucune leçon ne le délivre.</summary>
        public static int LessonNumberForLicence(string licence)
        {
            var d = ForLicence(licence);
            return d == null ? 0 : d.Index + 1;
        }

        /// <summary>Construit la tâche de leçon (étapes neuves à chaque appel : l'état des conditions n'est jamais partagé).
        /// `landing` : position (x, z) du posé visé, pour les leçons qui en ont un (ignorée sinon).</summary>
        public static LessonTask Build(LessonDef d, Vector2? landing = null)
        {
            var steps = new List<LessonStep>();
            var target = landing ?? Vector2.Zero;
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
                    steps.Add(new LessonStep { TextKey = "LS_GONFLAGE_INFLATE", Done = (pg, dt) => pg.CurrentState == Paraglider.State.Ground });
                    var hold = new Hold(4f);
                    steps.Add(new LessonStep { TextKey = "LS_GONFLAGE_HOLD", Done = (pg, dt) => hold.Update(OverheadStable(pg), dt) });
                    break;
                case "decollage":
                    steps.Add(LaunchStep());
                    steps.Add(StableStep("LS_DECOLLAGE_STABLE", 10f));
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
                    steps.Add(LandingStep("LS_PREMIER_VOL_LAND", target, FirstLandingM));
                    break;
                case "approche":
                    steps.Add(new LessonStep { TextKey = "LS_APPROCHE_DESCEND", Done = (pg, dt) => TaskRules.Flying(pg) && pg.HeightAboveGround() < 15f });
                    steps.Add(new LessonStep { TextKey = "LS_APPROCHE_LAND", Done = (pg, dt) => pg.CurrentState == Paraglider.State.Landed && pg.PilotState.Standing });
                    break;
                case "brevet_pilote":
                    steps.Add(LaunchStep());
                    steps.Add(GainStep("LS_BREVET_GAIN", 150f, true));
                    steps.Add(LandingStep("LS_BREVET_LAND", target, ExamLandingM));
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

        /// <summary>Virage de `deg` degrés dans le sens `side` (−1 gauche, +1 droite) : au frein (`brakes`, du même côté) ou
        /// à la sellette seule (`brakes` faux : sans frein, la sellette penche dans le même sens). Le cap est cumulé, sans
        /// tenir compte des tours complets au-delà de la valeur demandée.</summary>
        static LessonStep TurnStep(string key, int side, float deg, bool shift)
        {
            float prev = 0f, acc = 0f;
            bool started = false;
            return new LessonStep
            {
                TextKey = key,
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
                        : (side < 0 ? pg.BrakeLeft : pg.BrakeRight) > 0.15f;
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

        /// <summary>Posé visé : voile posée, debout, à `radiusM` ou moins du point `target` (x, z). Un posé plus loin fait
        /// échouer la leçon (« trop loin »).</summary>
        static LessonStep LandingStep(string key, Vector2 target, float radiusM) => new LessonStep
        {
            TextKey = key,
            Done = (pg, dt) => pg.CurrentState == Paraglider.State.Landed && pg.PilotState.Standing && Dist(pg, target) <= radiusM,
            Fatal = pg => pg.CurrentState == Paraglider.State.Landed && Dist(pg, target) > radiusM ? "LS_FAIL_FAR" : null,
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
