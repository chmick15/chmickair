using System;
using System.Collections.Generic;
using ChMickair.Game.Audio;
using ChMickair.Game.Competition;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Missions et école (jalon 6) côté jeu : une tâche de vol à la fois (une mission ou une leçon), lancée au décollage
// choisi dans le menu « Missions ». La logique est dans Sim/Missions ; ici : départ à pied (TeleportTo), météo imposée
// (préréglage existant, relâchée à la fin), incidents activés le temps d'une leçon qui en a besoin, résultat (pièces,
// licences, meilleur score, sauvegarde dans la progression de l'inventaire), et l'affichage (MissionHud, MissionScene).
//  - La tâche avance à chaque pas de simulation (OnFlightStep, en vol) ; ranger la voile la termine (OnPacked).
//  - Une mission réussie paie ses pièces une seule fois ; une leçon réussie accorde sa licence.
namespace ChMickair.Game.Missions
{
    public sealed class MissionController
    {
        readonly ValleyBootstrap _o;
        readonly MissionHud _hud;
        readonly MissionScene _scene;
        readonly GateGuide _guide;
        public UnityEngine.RectTransform GuidePanel => _guide.ShownPanel;
        public UnityEngine.RectTransform TaskPanel => _hud.ShownPanel;
        public float FlightPanelRightPx => _hud.FlightPanelRightPx;
        int _guidePassed;
        GatesTask _guideTask;
        bool _incidentsForced;
        /// <summary>Résultat de leçon en attente de la fenêtre du moniteur (v24) : elle s'ouvre seule, une seule fois.</summary>
        SchoolResult _schoolResult;
        float _resultAgeS;
        /// <summary>Délai de lecture du résultat avant la proposition du moniteur (v25.4) : seul délai, sans attendre la voile.</summary>
        const float SchoolWaitMinS = AttemptFlow.WindowDelayS;
        /// <summary>V33-ECOLE-FLUX : bandeau de résultat (disparaît toujours), essai à recommencer, échec de stage ou de défi
        /// en attente de sa fenêtre (Recommencer / Quitter).</summary>
        readonly ResultBanner _banner = new ResultBanner();
        readonly AttemptMemory _memory = new AttemptMemory();
        MissionDef _retryMission;
        AttemptOutcome _failure;
        /// <summary>Départ en cours par « Recommencer » (l'énergie du premier départ est rendue).</summary>
        bool _retrying;
        /// <summary>Départ en cours (la téléportation du départ n'oublie pas l'essai).</summary>
        bool _starting;

        public MissionController(ValleyBootstrap owner)
        {
            _o = owner;
            _hud = new MissionHud();
            _scene = new MissionScene();
            _guide = new GateGuide(_hud.Canvas);
        }

        /// <summary>Progression (leçons, licences, meilleurs scores), lue dans la sauvegarde de l'inventaire.</summary>
        public MissionProgress Progress => new MissionProgress(PlayerInventory.Shared.Flags);

        /// <summary>Tâche en cours (mission ou leçon), ou null.</summary>
        public IFlightTask Task { get; private set; }
        public MissionDef Mission { get; private set; }
        public LessonDef Lesson { get; private set; }
        /// <summary>Niveau de stage en cours (v30, Sim/Missions/Stages.cs), ou null. `Lesson` en garde la vue (repères, étapes).</summary>
        public StageExercise Exercise { get; private set; }
        /// <summary>Progression des stages (niveaux réussis), lue dans la sauvegarde de l'inventaire.</summary>
        public StageProgress StageProgress => new StageProgress(PlayerInventory.Shared.Flags);
        /// <summary>Secours prêté par le moniteur pendant un niveau de stage : l'état d'avant, rendu à l'arrêt.</summary>
        bool _rescueForced, _rescuePrev;
        public string Title { get; private set; } = "";
        /// <summary>MS5 : jalons guidés de la mission ou du défi en cours (non fatals : la tâche reste la validation officielle), ou null.</summary>
        public MissionStepper Steps { get; private set; }
        /// <summary>Défi du jour réussi : ligne de récompense (pièces, série), lue par le bandeau de résultat ; vide sinon.</summary>
        public string DailyLine { get; private set; } = "";
        /// <summary>Vrai une fois la tâche réussie ou échouée (le résultat reste affiché jusqu'à l'arrêt).</summary>
        public bool Finished => Task != null && Task.Status != TaskStatus.Running;
        public bool Active => Task != null;
        /// <summary>Changé à chaque début ou fin (le menu se met à jour).</summary>
        public event Action Changed;
        /// <summary>Le moniteur montre le résultat d'une leçon au sol (v24) : la fenêtre s'ouvre (HikeFlyGame).</summary>
        public event Action<SchoolResult> SchoolResultReady;
        /// <summary>V33-ECOLE-FLUX : un niveau de stage ou un défi raté : la fenêtre « Recommencer / Quitter » s'ouvre (HikeFlyGame).
        /// Le gestionnaire renvoie faux s'il n'a pas pu l'ouvrir (le résultat reste en attente).</summary>
        public event Func<AttemptOutcome, bool> FailureReady;
        /// <summary>V33-ECOLE-FLUX : un nouvel essai commence, ou le pilote part ailleurs : une fenêtre de résultat encore ouverte
        /// (celle de l'essai précédent) se ferme, sans valoir « Quitter ».</summary>
        public event Action AttemptReset;
        /// <summary>Le bandeau de résultat est à l'écran (fin d'essai, ni renvoyé, ni expiré).</summary>
        public bool BannerVisible => _banner.Visible;
        /// <summary>Un essai peut être recommencé maintenant (touche L) : leçon ou niveau en cours, défi terminé, ou essai mémorisé.</summary>
        public bool CanRetryNow => Lesson != null || Exercise != null || (Mission != null && Finished) || (Task == null && _memory.CanRetry);
        /// <summary>Nature de l'essai mémorisé (captures, tests).</summary>
        public AttemptKind RetryKind => _memory.Kind;
        /// <summary>V33-RETRY-POSE : cause du dernier échec (clé), pour le conseil de la reprise ; null après une réussite.</summary>
        string _lastFailKey;
        /// <summary>V33-RETRY-POSE : conseil à afficher au départ de l'essai qui commence (Recommencer après un échec), ou null.</summary>
        string _pendingAdviceKind, _pendingAdviceId, _pendingAdviceFail;
        /// <summary>Dernier conseil de reprise affiché (essais en jeu, captures).</summary>
        public string LastRetryAdvice { get; private set; } = "";
        /// <summary>Altitude du décollage de la mission en cours (m) : base de l'indicateur d'altitude cible.</summary>
        public float LaunchAltM { get; private set; }
        /// <summary>Bord bas du bandeau de résultat (px au-dessus du centre, repère 1600 × 900), NaN s'il n'est pas affiché (v25.4) :
        /// l'alerte de chute s'y place dessous.</summary>
        public float ResultBottomPx => _hud.ResultBottomPx;

        // ------------------------------------------------------------------ départ

        /// <summary>Mission : on est déposé à pied au décollage ; la météo du préréglage est imposée.</summary>
        public void StartMission(MissionDef m)
        {
            Stop(null);
            var region = _o.Region;
            var launch = region.Poi(m.Launch);
            if (launch == null) return;
            // v30 : un hike & fly part à pied du lieu bas (WalkFrom) ; les autres à pied au décollage.
            var start = m.Kind == MissionKind.HikeFly ? region.Poi(m.WalkFrom) : launch;
            if (start == null) return;
            _starting = true;
            // V33-ECOLE-FLUX : « Recommencer » un défi raté part d'où que l'on soit (couché, voile étalée, en vol) : remise en
            // place directe, voile au sac, comme une leçon ; un premier départ depuis le menu reste à pied (TeleportTo).
            bool placed = _retrying ? _o.PlaceForLesson(start, WingStart.Packed) : _o.TeleportTo(start);
            _starting = false;
            if (!placed) { _retrying = false; return; }   // refusé (trajet en cours, voile étalée…) : rien ne démarre (v20)
            _schoolResult = null;                 // v24 : une mission commencée remet l'annonce du moniteur à plus tard
            BeginAttempt(AttemptKind.Mission, m.Id);
            _retryMission = m;
            _o.Hud.ClearMessages();               // v25.4 : le message de l'essai précédent ne reste pas à l'écran
            PostRetryAdvice();   // V33-RETRY-POSE : conseil de la reprise
            LaunchAltM = launch.Y;
            Task = MissionCatalog.Build(m, region);
            Steps = MissionSteps.For(m, Task, region);   // MS5 : jalons guidés (mêmes composants d'affichage que les leçons)
            DailyLine = "";
            Mission = m;
            Lesson = null;
            Title = m.Daily ? MissionText.F("DAILY_NAME", Loc.Get(m.NameKey)) : Loc.Get(m.NameKey);
            _o.SetWeatherOverride(m.Preset, m.Hour);
            _scene.ShowMission(m, region, _o.Region.GroundAt);
            _o.Hud.Message(MissionText.F("MS_STARTED", Title), 5f, MessageKind.Objective);   // v27 : style objectif
            Changed?.Invoke();
        }

        /// <summary>Un défi peut-il démarrer (licence, mission valide) ? Sans effet de bord ; sert à l'écran de chargement (v26).</summary>
        public bool CanStart(MissionDef m) => m != null && MissionCatalog.Check(m, _o.Region) == "";

        /// <summary>Préchargement d'un défi (v26, écran de chargement) : le parcours est calculé et les balises sont construites
        /// une fois, puis retirées : au départ, il n'y a plus rien à construire sous les yeux.</summary>
        /// <summary>Étapes du préchargement d'un défi (v29, écran de chargement) : le parcours, ses balises et sa cible.</summary>
        public List<KeyValuePair<string, Action>> PrewarmSteps(MissionDef m)
        {
            var steps = new List<KeyValuePair<string, Action>>();
            if (m == null) return steps;
            steps.Add(new KeyValuePair<string, Action>(Loc.Get("LOAD_STEP_GATES"), () => Prewarm(m)));
            return steps;
        }

        /// <summary>Ligne du lieu d'un défi (« Site : … », nom du décollage) pour l'écran de chargement ; vide sans nom.</summary>
        public string SiteLine(MissionDef m)
        {
            var p = m == null || _o.Region == null ? null : _o.Region.Poi(m.Launch);
            return p == null || string.IsNullOrEmpty(p.Name) ? "" : MissionText.F("LOAD_SITE", p.Name);
        }

        public void Prewarm(MissionDef m)
        {
            if (m == null) return;
            var region = _o.Region;
            _scene.ShowMission(m, region, region.GroundAt);
            _scene.Clear();
        }

        /// <summary>Leçon (lancée par le moniteur, à l'école, ou « Recommencer la leçon ») : remise en place au point de départ
        /// de la leçon, quel que soit l'état de la voile ou du vol (v25.5), voile dans son état de départ (LessonCatalog.StartWingOf),
        /// météo et incidents de la leçon. La proposition du moniteur en attente n'est PAS effacée : si la leçon est abandonnée,
        /// le moniteur la propose encore (v17) ; elle n'est remplacée qu'à la fin de la leçon (réussie ou ratée).</summary>
        public void StartLesson(LessonDef d)
        {
            var region = _o.Region;
            var site = LessonCatalog.SiteOf(d, region);
            if (site == null) return;
            // Refusé pendant un trajet (navette, téléphérique) : rien ne démarre, et la leçon en cours reste (v20, v25.5).
            _starting = true;
            // V33-LECONS : voile prêtée par l'école (speedfly : Cometa 1) ; la voile du joueur sinon.
            // L5 : « Choisir sa voile » se fait à pied, à la boutique : le joueur reste où il est (voile rangée, pour pouvoir l'équiper).
            bool placed = d.AtShop ? CanDoShopErrand() : _o.PlaceForLessonWithWing(site, LessonCatalog.StartWingOf(d), LessonCatalog.LentWingModel(d), LessonCatalog.LentWingSize(d));
            _starting = false;
            if (!placed) { _retrying = false; return; }
            Stop(null);                         // la leçon précédente (ou son essai) s'arrête ici, après la remise en place
            _schoolResult = null;               // v24 : une leçon commencée remet l'annonce du résultat précédent à plus tard
            BeginAttempt(AttemptKind.Lesson, d.Id);
            _o.Hud.ClearMessages();             // v25.4 : messages de l'essai précédent effacés (redémarrage)
            PostRetryAdvice();   // V33-RETRY-POSE : conseil de la reprise
            var landing = LessonCatalog.LandingOf(d, region);
            var points = LessonCatalog.PointsOf(d, region);   // v26 : balises du parcours (speedfly, triangle)
            Task = LessonCatalog.Build(d, landing == null ? (SN.Vector2?)null : new SN.Vector2(landing.X, landing.Z), points);
            Lesson = d;
            Mission = null;
            Title = Loc.Get(d.NameKey);
            if (!d.AtShop) _o.SetWeatherOverride(d.Preset, d.Hour);   // à la boutique : le temps du jour, on ne vole pas
            // Leçons 1 à 6 (index 0 à 5) : interface réduite pendant l'école ; le réglage du joueur revient à l'arrêt (v18).
            if (d.Index <= 5) GameSettings.HudOverride = GameSettings.HudReduced;
            if (d.Start == LessonStart.Air)
            {
                // Arrivée en vol : 60 m au-dessus du terrain, face au vent.
                var w = _o.Weather.WindAt(new SN.Vector3(site.X, site.Y, site.Z), (float)_o.Weather.TimeS);
                float head = Mathf.Atan2(-w.X, w.Z) * Mathf.Rad2Deg;
                _o.StartFlightForBench(d.StartAglM, head);   // v26 : hauteur de la leçon (60 m, 120 m au-dessus du lac)
            }
            // v26 : repères de la leçon : cercle au sol du posé visé, balises du parcours (3D, carte), GPS sur le premier repère.
            _scene.ShowLesson(d, points, landing, region.GroundAt);
            if (landing != null) _o.Target.Set(landing.X, landing.Z);
            else if (points.Count > 0) _o.Target.Set(points[0].X, points[0].Y);
            else if (d.AtShop && _o.Npcs != null && _o.Npcs.Positions.TryGetValue(ShopLesson.VendorId, out var vendor)) _o.Target.Set(vendor.X, vendor.Z);   // L5 : le GPS mène chez le vendeur
            if (LessonCatalog.LendsRescue(d) && _o.Parapente != null && !_rescueForced)
            {
                // V33-LECONS : acro au-dessus du lac : le moniteur prête un secours ; le secours d'origine revient à l'arrêt.
                _rescuePrev = _o.Parapente.Rescue.Equipped;
                _rescueForced = true;
                _o.Parapente.Rescue.Equipped = true;
            }
            if (d.NeedsIncidents && !_o.Parapente.IncidentsEnabled)
            {
                _o.Parapente.IncidentsEnabled = true;
                _incidentsForced = true;
                _o.Hud.Message(Loc.Get("LS_INCIDENTS_ON"), 4f);
            }
            else _o.Hud.Message(MissionText.F("LS_STARTED", ChMickair.Sim.TextFormat.LessonNumber(Title)), 5f, MessageKind.Objective);   // v21 : « Leçon 1 · Pré-vol et vent »
            Changed?.Invoke();
        }

        /// <summary>« Recommencer la leçon » (v25.5, touche L, menu Échap → Défis) : la leçon en cours repart de son point de départ,
        /// comme au premier lancement (même remise en place). Renvoie faux sans leçon en cours.</summary>
        public bool RestartLesson()
        {
            var e = Exercise;
            if (e != null)
            {
                _retrying = true;
                StartExercise(e);   // v30 : un niveau de stage repart de son point de départ, comme une leçon
                _retrying = false;
                return true;
            }
            var d = Lesson;
            if (d != null)
            {
                _retrying = true;
                StartLesson(d);
                _retrying = false;
                return true;
            }
            // V33-ECOLE-FLUX : défi terminé (raté), ou essai fini et fermé (voile pliée) : L le recommence aussi.
            if ((Mission != null && Finished) || (Task == null && _memory.CanRetry)) return Retry();
            return false;
        }

        /// <summary>« Recommencer » (fenêtre de résultat, touche L) : l'essai mémorisé repart de son départ, état propre (voile
        /// dans son état de départ, météo et heure de l'essai, énergie du premier départ, bandeau et compteurs remis à zéro).
        /// Un défi repasse par l'écran de chargement. Renvoie faux s'il n'y a rien à recommencer.</summary>
        public bool Retry()
        {
            if (!_memory.CanRetry) return false;
            _failure = null;
            _banner.Clear();
            switch (_memory.Kind)
            {
                case AttemptKind.Lesson:
                {
                    var d = School.Find(_memory.Id, LessonCatalog.All());
                    if (d == null) return false;
                    _retrying = true;
                    StartLesson(d);
                    _retrying = false;
                    return true;
                }
                case AttemptKind.Stage:
                {
                    var e = StageCatalog.Find(_memory.Id);
                    if (e == null) return false;
                    _retrying = true;
                    StartExercise(e);
                    _retrying = false;
                    return true;
                }
                case AttemptKind.Mission:
                {
                    var m = _retryMission;
                    if (m == null) return false;
                    _retrying = true;   // consommé par StartMission (après l'écran de chargement)
                    if (CanStart(m)) _o.LoadEpreuve(Loc.Get(m.NameKey), SiteLine(m), null, PrewarmSteps(m), () => StartMission(m));
                    else StartMission(m);
                    return true;
                }
            }
            return false;
        }

        /// <summary>« Quitter » (fenêtre de résultat, Échap, B) : l'essai terminé se ferme (bandeau, repères, météo imposée),
        /// rien n'est à recommencer ; retour au jeu libre là où l'on est.</summary>
        public void QuitAttempt()
        {
            _memory.Forget();
            _retryMission = null;
            _failure = null;
            _banner.Dismiss();
            if (Task != null && Finished) Stop(null);
        }

        /// <summary>Échap / B pendant que le bandeau est à l'écran : il disparaît (la fenêtre de résultat, s'il y en a une,
        /// s'ouvre alors sans attendre). Renvoie vrai si la touche a servi.</summary>
        public bool DismissBanner()
        {
            if (!_banner.Visible) return false;
            _banner.Dismiss();
            return true;
        }

        /// <summary>Début d'un essai : bandeau effacé, essai mémorisé ; « Recommencer » rend l'énergie du premier départ.</summary>
        void BeginAttempt(AttemptKind kind, string id)
        {
            _banner.Clear();
            _failure = null;
            if (kind != AttemptKind.Mission) _retryMission = null;
            var w = _o.Walker;
            // V33-RETRY-POSE : « Recommencer » après un échec : le conseil (cause et exercice) s'affichera au départ.
            bool sameAttempt = _retrying && _memory.Kind == kind && _memory.Id == (id ?? "");
            _pendingAdviceKind = sameAttempt && _lastFailKey != null ? kind.ToString() : null;
            _pendingAdviceId = id;
            _pendingAdviceFail = _lastFailKey;
            _lastFailKey = null;
            double energy = _memory.Begin(kind, id, w != null ? w.Energy : 1.0, _retrying);
            if (w != null) w.Energy = energy;
            _retrying = false;
            AttemptReset?.Invoke();
        }

        /// <summary>V33-RETRY-POSE : bandeau conseil au départ d'un essai recommencé après un échec : la cause (conseil du moniteur
        /// quand il existe) puis le thème de l'exercice (RetryAdvice). Quelques secondes, refermable (Échap / B), au-dessus des invites.</summary>
        void PostRetryAdvice()
        {
            if (_pendingAdviceKind == null) return;
            var kind = (AttemptKind)System.Enum.Parse(typeof(AttemptKind), _pendingAdviceKind);
            _pendingAdviceKind = null;
            RetryAdvice.Keys(kind, _pendingAdviceId, _pendingAdviceFail, out string causeKey, out string topicKey);
            LastRetryAdvice = RetryAdvice.Text(Loc.Get(causeKey), Loc.Get(topicKey));
            _o.Hud.Advice(LastRetryAdvice, RetryAdvice.ShowS, true);
        }

        /// <summary>Niveau de stage (v30, menu « Défis › Stages ») : remise en place au lieu du niveau, voile dans son état de départ,
        /// météo du niveau, incidents et secours prêtés le temps du niveau. Pas d'école : le résultat se règle dans Settle.</summary>
        public void StartExercise(StageExercise e)
        {
            if (e == null) return;
            var region = _o.Region;
            var site = StageCatalog.SiteOf(e, region);
            if (site == null) return;
            // Refusé pendant un trajet (navette, téléphérique) : rien ne démarre, et le niveau en cours reste.
            _starting = true;
            bool placed = _o.PlaceForLesson(site, StageCatalog.StartWingOf(e));
            _starting = false;
            if (!placed) { _retrying = false; return; }
            Stop(null);
            _schoolResult = null;
            BeginAttempt(AttemptKind.Stage, e.Id);
            _o.Hud.ClearMessages();
            PostRetryAdvice();   // V33-RETRY-POSE : conseil de la reprise
            var landing = StageCatalog.LandingOf(e, region);
            var points = StageCatalog.PointsOf(e, region);
            var view = StageCatalog.AsLesson(e);
            Task = StageCatalog.Build(e, landing, points, site);
            Exercise = e;
            Lesson = view;
            Mission = null;
            Title = Loc.Get(e.NameKey);
            _o.SetWeatherOverride(e.Preset, e.Hour);
            if (e.Start == LessonStart.Air)
            {
                // Arrivée en vol : au-dessus du lac (SIV), face au vent.
                var w = _o.Weather.WindAt(new SN.Vector3(site.X, site.Y, site.Z), (float)_o.Weather.TimeS);
                float head = Mathf.Atan2(-w.X, w.Z) * Mathf.Rad2Deg;
                _o.StartFlightForBench(e.StartAglM, head);
            }
            if (e.NeedsRescue && _o.Parapente != null)
            {
                // Le moniteur prête un secours pour le niveau ; le secours d'origine (ou son absence) revient à l'arrêt.
                _rescuePrev = _o.Parapente.Rescue.Equipped;
                _rescueForced = true;
                _o.Parapente.Rescue.Equipped = true;
            }
            Poi landingPoi = null;
            if (landing.HasValue) landingPoi = new Poi { Id = "stage_target", X = landing.Value.X, Z = landing.Value.Y, Y = region.GroundAt(landing.Value.X, landing.Value.Y) };
            _scene.ShowLesson(view, points, landingPoi, region.GroundAt);
            if (landing.HasValue) _o.Target.Set(landing.Value.X, landing.Value.Y);
            else if (points.Count > 0) _o.Target.Set(points[0].X, points[0].Y);
            if (e.NeedsIncidents && !_o.Parapente.IncidentsEnabled)
            {
                _o.Parapente.IncidentsEnabled = true;
                _incidentsForced = true;
                _o.Hud.Message(Loc.Get("LS_INCIDENTS_ON"), 4f);
            }
            else _o.Hud.Message(MissionText.F("ST_STARTED", Title), 5f, MessageKind.Objective);
            Changed?.Invoke();
        }

        /// <summary>Onglet « Missions » : une leçon ne se lance pas d'ici. « Commencer » pose le repère GPS sur l'école et
        /// rappelle que Julien attend (la leçon se lance chez lui, par son menu).</summary>
        public void SendToSchool()
        {
            var monitor = _o.Npcs != null && _o.Npcs.Positions.TryGetValue(School.MonitorId, out var pos) ? pos : (SN.Vector3?)null;
            if (monitor.HasValue) _o.Target.Set(monitor.Value.X, monitor.Value.Z);
            _o.Hud.Message(Loc.Get("SCH_GO_TO_SCHOOL"), 6f);
        }

        /// <summary>Arrête la tâche (menu « Arrêter » ou abandon) ; `message` (clé) s'affiche, ou rien si null.</summary>
        public void Stop(string message)
        {
            if (Task == null) return;
            Task = null;
            Steps = null;
            DailyLine = "";
            Mission = null;
            Lesson = null;
            Exercise = null;
            Title = "";
            if (_rescueForced && _o.Parapente != null)
            {
                _o.Parapente.Rescue.Equipped = _rescuePrev;   // v30 : le secours prêté repart, le sien revient
                _rescueForced = false;
            }
            if (_incidentsForced)
            {
                _o.Parapente.IncidentsEnabled = GameSettings.Incidents;
                _incidentsForced = false;
            }
            _o.ClearWeatherOverride();
            GameSettings.HudOverride = null;   // l'interface revient au réglage du joueur (v18)
            _scene.Clear();
            _hud.Reset();                      // v25.4 : bandeau, infobulle et étapes remis à zéro, tout de suite
            _banner.Clear();                   // V33-ECOLE-FLUX : plus de bandeau résiduel après l'arrêt
            _hud.Hide();
            if (message != null) _o.Hud.Message(Loc.Get(message), 4f);
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ pas de simulation

        /// <summary>v30 : un pas à pied (hike & fly) : le chronomètre court, le décollage désigné est atteint dans son rayon.</summary>
        public void OnFootStep(System.Numerics.Vector3 pos, float dt)
        {
            if (Task is HikeFlyTask h && h.Status == TaskStatus.Running) { h.UpdateOnFoot(pos.X, pos.Z, dt); Steps?.UpdateOnFoot(dt); }
            // L5 : les étapes à pied de « Choisir sa voile » avancent sur les événements de la boutique ; à la fin, le moniteur valide.
            if (Task is LessonTask lt && lt.Status == TaskStatus.Running)
            {
                lt.UpdateOnFoot(dt);
                if (lt.Status != TaskStatus.Running) Settle();
            }
        }

        /// <summary>Événement du jeu pour la leçon en cours (boutique ouverte, taille choisie, essai, achat ou équipement : noms de
        /// `ShopLesson`). Sans effet hors d'une leçon.</summary>
        public void LessonEvent(string name)
        {
            if (Task is LessonTask lt && lt.Status == TaskStatus.Running) lt.Flags.Set(name);
        }

        /// <summary>Leçon « Choisir sa voile » : possible à pied, voile rangée (la boutique n'équipe pas une voile étalée).</summary>
        bool CanDoShopErrand()
        {
            if (_o.CurrentMode == ValleyBootstrap.PlayMode.Glider)
            {
                _o.Hud.Message(Loc.Get("V34L5_PACK_FIRST"), 5f);
                return false;
            }
            return true;
        }

        /// <summary>Leçon qui se fait à la boutique en cours : un déplacement ou le rangement de la voile ne l'abandonne pas.</summary>
        bool ShopErrandRunning => Lesson != null && Lesson.AtShop && Task != null && Task.Status == TaskStatus.Running && !_starting;

        /// <summary>Un pas de simulation en vol : la tâche lit le parapente ; à sa fin, le résultat est enregistré.</summary>
        public void OnFlightStep(Paraglider pg, float dt)
        {
            if (Task == null || Task.Status != TaskStatus.Running) return;
            Task.Update(pg, dt);
            Steps?.Update(pg, dt);   // MS5 : après la tâche, jamais avant ; un jalon ne change jamais l'état de la tâche
            if (Task.Status != TaskStatus.Running) Settle();
        }

        /// <summary>Téléportation (menu « Aller à… ») : une tâche en cours est abandonnée, son point de départ n'est plus le bon.</summary>
        public void OnTeleport()
        {
            if (ShopErrandRunning) return;   // L5 : aller à la boutique (navette, « Aller à… ») fait partie de la leçon
            // V33-ECOLE-FLUX : partir ailleurs (« Aller à… », navette…) ferme l'essai et oublie son résultat en attente ; la
            // téléportation d'un départ (Recommencer, leçon suivante) garde la mémoire, BeginAttempt la remplace.
            if (!_starting)
            {
                _memory.Forget();
                _retryMission = null;
                _failure = null;
                _schoolResult = null;
                AttemptReset?.Invoke();
            }
            if (Task == null) return;
            Stop(Finished || _starting ? null : "V33E_ABANDONED_MOVED");
        }

        /// <summary>Voile rangée (retour à pied) : une tâche encore en cours est abandonnée ; une tâche finie se ferme.</summary>
        public void OnPacked()
        {
            if (Task == null || ShopErrandRunning) return;
            if (!Finished) _lastFailKey = RetryAdvice.PackedFailKey;   // V33-RETRY-POSE : abandon par pliage : conseil à la reprise
            // V33-ECOLE-FLUX : l'essai plié en cours est interrompu, mais reste à recommencer (L) ; le message le dit.
            Stop(Finished ? null : AttemptFlow.KeepsRetryAfterAbandon(true) && _memory.CanRetry ? "V33E_ABANDONED_RETRY" : "MS_ABANDONED");
        }

        /// <summary>Résultat : progression, pièces (une fois par mission), licence (une fois par leçon), messages.</summary>
        void Settle()
        {
            var p = Progress;
            bool ok = Task.Status == TaskStatus.Succeeded;
            _banner.Begin();                   // V33-ECOLE-FLUX : bandeau jusqu'au renvoi, au délai ou à la fenêtre
            _resultAgeS = 0f;
            _lastFailKey = ok ? null : (Task.FailKey ?? "");   // V33-RETRY-POSE : cause, pour le conseil de la reprise
            if (ok) { _memory.Forget(); _retryMission = null; }
            else if (Exercise != null || Mission != null)
                _failure = new AttemptOutcome { Kind = Exercise != null ? AttemptKind.Stage : AttemptKind.Mission, Passed = false,
                                                FailKey = Task.FailKey ?? "", NameKey = Exercise != null ? Exercise.NameKey : Mission.NameKey };
            if (Exercise != null)
            {
                SettleExercise(ok);   // v30 : un niveau de stage ne passe pas par l'école (ni brevet, ni proposition)
                Changed?.Invoke();
                return;
            }
            if (Mission != null && Mission.Daily)
            {
                SettleDaily(ok);   // défi du jour : sa propre récompense, une seule fois par jour (jamais celle d'une mission)
                Changed?.Invoke();
                return;
            }
            if (Mission != null)
            {
                double score = Score(Task);
                bool best = ok && MissionProgress.Better(Mission.LowerIsBetter, score, p.Best(Mission.Id));
                p.Record(Mission, ok, score, out bool firstPay);
                int coins = ok && firstPay ? Mission.RewardCoins : 0;
                if (coins > 0) PlayerInventory.Shared.Add("coin", coins);
                PlayerInventory.Save();
                string text = !ok ? ""   // V33-ECOLE-FLUX : l'échec est dit par le bandeau puis la fenêtre « Défi raté »
                            : coins > 0 ? MissionText.F("MS_RESULT_OK_PAY", ChMickair.Sim.TextFormat.Coins(coins, Loc.Get)) : Loc.Get("MS_RESULT_OK");
                if (best && !double.IsNaN(score)) text += "  " + Loc.Get("MS_RESULT_BEST");
                if (ok) _o.Hud.Message(text, 6f, MessageKind.Toast);
                if (coins > 0) GameAudio.Play(UiSound.Coin);   // le son de pièce ne joue que s'il y a des pièces (v18)
            }
            else if (Lesson != null)
            {
                // Le moniteur propose la suite au sol (proposition gardée dans la progression, School.cs).
                var all = LessonCatalog.All();
                if (ok)
                {
                    // Pièces dès l'école (v18) : la première réussite de la leçon, plus le bonus du brevet qu'elle délivre ;
                    // chacun une seule fois (PassLesson et GrantLicence disent si c'est la première fois).
                    new LessonFailLog(PlayerInventory.Shared.Flags).Reset(Lesson.Id);   // L4 : une réussite remet le compte des échecs à zéro
                    bool first = p.PassLesson(Lesson.Id);
                    bool granted = p.GrantLicence(Lesson.Licence, Today());
                    int coins = School.PassReward(Lesson, first, granted);
                    if (coins > 0) PlayerInventory.Shared.Add("coin", coins);
                    var profile = SchoolProfiles.From(PlayerInventory.Shared, GameSettings.PilotKg);   // L4 : voile équipée dans sa plage de PTV ? parakite possédé ?
                    var next = SchoolCoach.AfterPass(Lesson, p, all, profile);
                    p.SetOffer(next);
                    _schoolResult = School.ResultOf(Lesson, true, "", granted ? Lesson.Licence : "", p, all, profile);   // v24 : fenêtre au sol
                    _resultAgeS = 0f;
                    PlayerInventory.Save();
                    string lic = granted ? Loc.Get(MissionText.LicenceKey(Lesson.Licence)) : "";
                    string text = granted ? MissionText.F("LS_PASSED_LICENCE", lic) : Loc.Get("LS_PASSED");
                    if (coins > 0) text += "  " + MissionText.F("LS_PAID", ChMickair.Sim.TextFormat.Coins(coins, Loc.Get));
                    if (next != null) text += "  " + MissionText.F("SCH_IN_FLIGHT_NEXT", Loc.Get(School.Find(next.LessonId, all).NameKey));
                    _o.Hud.Message(text, 7f);
                    if (coins > 0) GameAudio.Play(UiSound.Coin);
                }
                else
                {
                    // v27 : une leçon déjà réussie, rejouée puis échouée, garde la proposition en attente (la suivante) ;
                    // seule une première réussite manquée remplace la proposition par la reprise.
                    new LessonFailLog(PlayerInventory.Shared.Flags).Add(Lesson.Id);   // L4 : échecs d'affilée (rappel ciblé à partir du deuxième)
                    if (!p.LessonPassed(Lesson.Id)) p.SetOffer(School.AfterFail(Lesson, Task.FailKey));
                    _schoolResult = School.ResultOf(Lesson, false, Task.FailKey, "", p, all);   // v24 : fenêtre au sol
                    _resultAgeS = 0f;
                    PlayerInventory.Save();
                    // V33-ECOLE-FLUX : le message « Leçon échouée … le moniteur te proposera de reprendre au sol » doublait le bandeau
                    // et la fenêtre du moniteur (qui s'ouvre aussi en vol) : retiré.
                }
            }
            Changed?.Invoke();
        }

        /// <summary>Défi du jour réussi : pièces et série du jour (DailyProgress.Complete : une seule fois par jour), badge relevé aux
        /// séries de 3, 7 et 30 jours. Un second essai le même jour ne paie rien (message dit). Raté : rien n'est gardé (la fenêtre
        /// « Recommencer / Quitter » le dit).</summary>
        void SettleDaily(bool ok)
        {
            DailyLine = "";
            if (!ok) return;
            var r = Progress.Daily.Complete(Today());
            if (r.Paid && r.Coins > 0) PlayerInventory.Shared.Add("coin", r.Coins);
            PlayerInventory.Save();
            DailyLine = r.Paid ? MissionText.F("DAILY_RESULT_PAID", ChMickair.Sim.TextFormat.Coins(r.Coins, Loc.Get), r.Streak) : Loc.Get("DAILY_RESULT_AGAIN");
            string text = Loc.Get("DAILY_RESULT_TITLE") + "  " + DailyLine;
            if (r.NewBadgeTier > 0) text += "\n" + MissionText.F("DAILY_BADGE_UP", Loc.Get(DailyBadge.NameKey(r.NewBadgeTier)));
            _o.Hud.Message(text, 7f, MessageKind.Toast);
            if (r.Paid && r.Coins > 0) GameAudio.Play(UiSound.Coin);
        }

        /// <summary>Résultat d'un niveau de stage (v30) : réussi, il est gardé et paie ses pièces une seule fois ; le niveau suivant
        /// s'ouvre. Raté, rien n'est gardé : on reprend le niveau (« Recommencer la leçon »).</summary>
        void SettleExercise(bool ok)
        {
            var e = Exercise;
            if (!ok)
            {
                // V33-ECOLE-FLUX : plus de message en double : le bandeau puis la fenêtre « Niveau raté » disent la cause.
                return;
            }
            var sp = StageProgress;
            sp.Pass(e.Id, out bool firstPay);
            int coins = firstPay ? e.RewardCoins : 0;
            if (coins > 0) PlayerInventory.Shared.Add("coin", coins);
            PlayerInventory.Save();
            string text = coins > 0 ? MissionText.F("ST_PASSED_PAY", ChMickair.Sim.TextFormat.Coins(coins, Loc.Get)) : Loc.Get("ST_PASSED");
            var next = StageCatalog.Next(e);
            text += "  " + (next != null ? MissionText.F("ST_NEXT", Loc.Get(next.NameKey)) : Loc.Get("ST_STAGE_DONE"));
            _o.Hud.Message(text, 7f, MessageKind.Toast);
            if (coins > 0) GameAudio.Play(UiSound.Coin);
        }

        /// <summary>Un vol s'est terminé par un posé (libre, leçon, mission ou compétition) : il compte une fois (v18).
        /// L'appelant (ValleyBootstrap) ne le signale qu'à l'entrée dans l'état « posé » après un vol.</summary>
        public void OnFlightLanded()
        {
            Progress.AddFlight();
            PlayerInventory.Save();
        }

        /// <summary>Date du jour (aaaa-mm-jj) : date d'obtention d'un diplôme.</summary>
        public static string Today() => DateTime.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Score d'une tâche terminée (distance m, temps s, points, gain m).</summary>
        public static double Score(IFlightTask t)
        {
            switch (t)
            {
                case DistanceTask d: return d.Score;
                case GatesTask g: return g.Score;
                case PrecisionTask p: return p.Score;
                case GainTask q: return q.Score;
                case AltitudeTask a: return a.Score;
                case DurationTask dt: return dt.Score;
                case HikeFlyTask hf: return hf.Score;
            }
            return 0.0;
        }

        // ------------------------------------------------------------------ affichage

        /// <summary>Chaque image : panneau (masqué sous les menus) et balises 3D.</summary>
        public void Frame(float dt)
        {
            bool glider = _o.CurrentMode == ValleyBootstrap.PlayMode.Glider;
            // V33-LECONS : la voile prêtée par l'école revient au sac une fois la leçon finie et le pilote à pied, voile rangée.
            _o.ReturnLentWingIfIdle(Task != null && Lesson != null && LessonCatalog.LentWingModel(Lesson) != "");
            // V33-ECOLE-FLUX : la fenêtre de résultat s'ouvre AVANT la mise à jour du bandeau : pas une image où les deux se voient.
            _banner.Tick(dt);
            UpdateSchoolResult(dt);
            if (Task != null)
            {
                _hud.Show(!_o.Hud.Modal);
                _hud.Update(this, glider, _o.Parapente, DistanceToTarget(), dt);
            }
            else _hud.Hide();
            _scene.Refresh(Task);
            UpdateGuide(glider, dt);
        }

        /// <summary>Résultat de leçon (v24, v25.2, v25.4) : dès que les objectifs de la leçon sont remplis, la fenêtre du moniteur
        /// s'ouvre après un court délai de lecture, sans attendre la voile (posée, affalée, rangée) ni la file des messages. Le
        /// menu « Au sol » se ferme à son ouverture (HikeFlyGame) ; une autre fenêtre, un menu ou une compétition en cours la
        /// retiennent. Une seule fois : le résultat est retiré dès qu'il est remis à la fenêtre.</summary>
        void UpdateSchoolResult(float dt)
        {
            bool school = _schoolResult != null && SchoolResultReady != null;
            bool fail = _failure != null && FailureReady != null;
            if (!school && !fail) return;
            _resultAgeS += dt;
            // V33-ECOLE-FLUX : une autre fenêtre ouverte (dialogue, sac…) retient le résultat au lieu de le perdre ; Échap / B sur
            // le bandeau l'ouvre sans attendre.
            bool otherWindow = _o.Extension != null && _o.Extension.Modal;
            if (!AttemptFlow.WindowReady(Task != null && Task.Status == TaskStatus.Running, _o.Competitions != null && _o.Competitions.Active,
                                         _o.Hud.Modal, otherWindow, _resultAgeS, _banner.Dismissed)) return;
            _banner.Dismiss();                 // la fenêtre remplace le bandeau : jamais l'un sur l'autre
            if (school)
            {
                var r = _schoolResult;
                _schoolResult = null;
                SchoolResultReady(r);
                return;
            }
            var f = _failure;
            if (FailureReady(f)) _failure = null;
        }

        /// <summary>Guidage vers la prochaine balise d'une mission de balises : flèche, distance, altitude requise ; une
        /// balise validée fait un bandeau et un bip (même guidage que les compétitions).</summary>
        void UpdateGuide(bool glider, float dt)
        {
            if (Task is LessonTask lt)
            {
                // v26 : une leçon guide vers son repère courant (balise du parcours, ou posé visé).
                var la = lt.Aim;
                var laim = new GateGuide.Aim();
                if (la.HasValue && lt.Status == TaskStatus.Running)
                    laim = new GateGuide.Aim { Active = true, X = la.Value.P.X, Z = la.Value.P.Y, GroundM = _o.Region.GroundAt(la.Value.P.X, la.Value.P.Y),
                                                Index = la.Value.Index, Count = la.Value.Count, IsFinal = la.Value.IsFinal };
                ShowGuide(laim, glider, dt);
                return;
            }
            var gt = Task as GatesTask;
            if (gt == null && Mission != null && Steps != null && Steps.Aim.HasValue && Task.Status == TaskStatus.Running)
            {
                // MS5 : le jalon courant d'une mission qui n'est pas une course de balises (posé de précision, marche du hike & fly) guide
                // vers son repère, comme une leçon ; sans repère, pas de flèche.
                var sa = Steps.Aim.Value;
                ShowGuide(new GateGuide.Aim { Active = true, X = sa.P.X, Z = sa.P.Y, GroundM = _o.Region.GroundAt(sa.P.X, sa.P.Y),
                                              Index = sa.Index, Count = sa.Count, IsFinal = sa.IsFinal }, glider, dt);
                _guideTask = null;
                return;
            }
            if (gt == null || Mission == null) { _guide.Hide(); _guideTask = null; return; }
            if (gt != _guideTask) { _guideTask = gt; _guidePassed = 0; }
            var course = gt.Course;
            int passed = course.Passed;
            if (passed > _guidePassed)
            {
                _guide.Flash(Loc.Get("CP_GATE_VALIDATED"), ChMickair.Game.UI.Kit.UiTheme.ToneSuccess);
                GameAudio.Play(UiSound.Pickup);
            }
            _guidePassed = passed;
            var aim = new GateGuide.Aim();
            if (Task.Status == TaskStatus.Running && passed < course.Gates.Count)
            {
                var g = course.Gates[passed];
                aim = new GateGuide.Aim { Active = true, X = g.X, Z = g.Z, GroundM = _o.Region.GroundAt(g.X, g.Z),
                                          Index = passed + 1, Count = course.Gates.Count, IsFinal = passed == course.Gates.Count - 1 };
            }
            ShowGuide(aim, glider, dt);
        }

        /// <summary>Flèche du guidage vers `aim` (en vol seulement ; sinon masquée).</summary>
        void ShowGuide(GateGuide.Aim aim, bool glider, float dt)
        {
            var pg = _o.Parapente;
            bool flying = glider && pg != null && TaskRules.Flying(pg);
            if (!flying) { _guide.Update(aim, 0f, 0f, 0f, float.NaN, 0f, false, dt, false); return; }
            var p = pg.PilotWorldPosition();
            float glide = pg.Vario < -0.05f ? pg.GroundSpeed / Mathf.Max(-pg.Vario, 0.05f) : float.PositiveInfinity;
            _guide.Update(aim, p.X, p.Z, pg.HeadingDeg, glide, (float)pg.Altitude(), true, dt, !_o.Hud.Modal);
        }

        /// <summary>Distance horizontale du pilote au posé cible (m), pour une mission de précision ; NaN sinon.</summary>
        public float DistanceToTarget()
        {
            if (Mission == null || Mission.Kind != MissionKind.Precision || _o.Parapente == null) return float.NaN;
            var t = _o.Region.Poi(Mission.Target);
            if (t == null) return float.NaN;
            var p = _o.Parapente.PilotWorldPosition();
            return TaskRules.Horizontal(p.X, p.Z, t.X, t.Z);
        }

        /// <summary>Repères de la carte et du GPS : balises numérotées, cible de la mission.</summary>
        public IList<MapMarker> MapMarkers() => _scene.Markers(Mission);
    }

    /// <summary>Textes numériques : séparateur décimal à la française (virgule), comme le reste de l'interface.</summary>
    public static class MissionText
    {
        public static string F(string key, params object[] args)
        {
            string s = Loc.F(key, args);
            // v32 : seul le point entre deux chiffres est décimal (« 1.5 » → « 1,5 ») ; la ponctuation de fin de phrase reste
            // un point (« ton score est fixé. » ne devient plus « fixé, »).
            return Loc.Code == "fr" ? System.Text.RegularExpressions.Regex.Replace(s, @"(?<=\d)\.(?=\d)", ",") : s;
        }

        /// <summary>Clé de la licence (LIC_*) ; « » pour aucune.</summary>
        public static string LicenceKey(string licence) => string.IsNullOrEmpty(licence) ? "" : "LIC_" + licence.ToUpperInvariant();

        /// <summary>Condition manquante d'une leçon verrouillée, en clair et avec sa progression (v18) : « Réussis d'abord la
        /// leçon 7 : Thermique », « Brevet : 3 vols (2/3) ». Vide si rien ne bloque.</summary>
        public static string LessonBlockText(LessonBlock b)
        {
            switch (b.Kind)
            {
                case BlockKind.Lesson: return F("LS_NEED_LESSON", Loc.Get(b.Lesson.NameKey));
                case BlockKind.Flights: return F("LS_NEED_FLIGHTS", b.Need, b.Have, b.Need);
                default: return "";
            }
        }

        /// <summary>« Prochain objectif » (v18) : la première leçon non réussie (avec ce qui la bloque, le cas échéant) ; à
        /// défaut, la première mission ouverte et à faire ; sinon rien.</summary>
        public static string NextObjective(MissionProgress p, IList<LessonDef> lessons, IList<MissionDef> missions)
        {
            foreach (var d in lessons)
            {
                if (p.LessonPassed(d.Id)) continue;
                // Le nom porte déjà le numéro de la leçon ; la raison du verrou est sur la fiche de la leçon.
                return F("LS_NEXT", Loc.Get(d.NameKey));
            }
            foreach (var m in missions)
                if (p.MissionUnlocked(m) && !p.MissionDone(m.Id)) return F("MS_NEXT_MISSION", Loc.Get(m.NameKey));
            return Loc.Get("MS_NEXT_NONE");
        }

        /// <summary>Lignes de « Mes diplômes » : obtenu (avec sa date), ou à obtenir (la leçon qui le délivre).</summary>
        public static List<string> DiplomaLines(MissionProgress p)
        {
            var lines = new List<string>();
            foreach (var d in School.Diplomas(LessonCatalog.All()))
            {
                string name = Loc.Get(LicenceKey(d.Licence));
                if (!p.HasLicence(d.Licence)) lines.Add(Loc.F("DIP_TODO", name, Loc.Get(d.LessonNameKey)));
                else if (p.LicenceDate(d.Licence) == "") lines.Add(Loc.F("DIP_OBTAINED_NODATE", name));
                else lines.Add(Loc.F("DIP_OBTAINED", name, DateText(p.LicenceDate(d.Licence))));
            }
            return lines;
        }

        /// <summary>Ligne du badge « Défi du jour » : son rang et la meilleure série, ou la consigne pour le gagner.</summary>
        public static string DailyBadgeLine(MissionProgress p)
        {
            var d = p.Daily;
            return d.BadgeTier == DailyBadge.None ? Loc.Get("DAILY_DIP_NONE")
                 : Loc.F("DAILY_DIP_LINE", Loc.Get(DailyBadge.NameKey(d.BadgeTier)), d.BestStreak);
        }

        /// <summary>Date aaaa-mm-jj affichée jj/mm/aaaa (français, espagnol) ou mm/jj/aaaa (anglais).</summary>
        public static string DateText(string iso)
        {
            if (!DateTime.TryParseExact(iso, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                        System.Globalization.DateTimeStyles.None, out var d)) return iso;
            return d.ToString(Loc.Code == "en" ? "MM/dd/yyyy" : "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
