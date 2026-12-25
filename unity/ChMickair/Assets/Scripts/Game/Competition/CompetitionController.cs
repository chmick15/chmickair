using System;
using System.Collections.Generic;
using System.Diagnostics;
using ChMickair.Game.Audio;
using ChMickair.Game.Missions;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using SN = System.Numerics;

// Compétitions contre IA (jalons 6 et 16) côté jeu : une manche à la fois, lancée depuis l'onglet « Missions » (section
// Compétitions), après l'inscription auprès de l'organisateur (bâtiment des compétitions, Saint-Aile). Départ commun en
// l'air (ValleyBootstrap.StartFlightAt), météo imposée (préréglage de la compétition), logique dans Sim/Competition.
//  - Un pas de simulation (OnTick, 120 Hz) après le parapente du joueur ; une image (Frame) pour l'affichage.
//  - Ranger la voile, se téléporter ou arrêter abandonne la manche (sans pièces).
//  - Posé du joueur : son score est fixé (distance, cm du centre, temps en l'air) ; les IA finissent. F : avance rapide
//    jusqu'à la fin ; G : jusqu'à l'approche finale des IA (précision). L'avance rapide travaille par lots, dans un budget
//    de temps par image ; le résultat ne dépend pas du découpage (Sim : Skip).
//  - Une précision en série enchaîne ses manches : le joueur est replacé au départ à chaque manche.
//  - Le guidage (GateGuide) et le GPS visent la prochaine balise, ou le posé ; une balise validée fait un bip.
namespace ChMickair.Game.Competition
{
    public sealed class CompetitionController
    {
        /// <summary>Durée d'affichage du résultat (s) avant que le menu « Au sol » puisse s'ouvrir.</summary>
        public const float ResultSeconds = 8f;
        /// <summary>Budget de temps réel par image pour l'avance rapide (s) : la manche défile sans geler l'affichage.</summary>
        const double FastBudgetS = 0.05;
        /// <summary>Pas de simulation par lot d'avance rapide (entre deux contrôles de temps).</summary>
        const int FastChunk = 60;
        const float Dt = 1f / 120f;
        /// <summary>Distance (m) du posé cible à partir de laquelle les IA sont « à l'approche finale » (saut G).</summary>
        const float ApproachM = 400f;

        readonly ValleyBootstrap _o;
        readonly CompetitionHud _hud;
        readonly MissionScene _scene;
        readonly CompetitorViews _views;
        readonly GateGuide _guide;
        public RectTransform GuidePanel => _guide.ShownPanel;
        // v27 : objets de l'avance rapide, créés une fois (ils servaient à chaque image).
        readonly Stopwatch _fastClock = new Stopwatch();
        readonly Func<bool> _approachStop;
        MissionDef _course;
        bool _settled, _playerNoted, _fast, _fastApproach, _setWaypoint;
        float _resultLeftS;
        int _round, _lastPassed;

        /// <summary>Vrai pendant l'affichage du résultat (quelques secondes après l'arrivée) : le menu « Au sol » attend.</summary>
        public bool ResultVisible => Finished && _resultLeftS > 0f;
        /// <summary>Pièces (ou leur absence) et record de la fin de manche : affichés une seule fois, dans le bandeau de résultat.</summary>
        public string SettleNote { get; private set; } = "";

        public CompetitionController(ValleyBootstrap owner)
        {
            _o = owner;
            _hud = new CompetitionHud();
            _hud.FastForward = () => RequestFastForward(false);   // écran de fin du joueur : trois choix
            _hud.Restart = Restart;
            _hud.Quit = Quit;
            _scene = new MissionScene();
            _views = new CompetitorViews();
            _guide = new GateGuide(_hud.Canvas);
            _approachStop = ApproachReached;
        }

        /// <summary>Progression des compétitions (meilleur rang, scores, inscriptions), lue dans la sauvegarde de l'inventaire.</summary>
        public CompetitionProgress Progress => new CompetitionProgress(PlayerInventory.Shared.Flags);

        /// <summary>Manche en cours (null hors manche).</summary>
        public CompetitionRun Run { get; private set; }
        /// <summary>Compétition en cours (définition) et niveau des IA.</summary>
        public CompetitionDef Def { get; private set; }
        public AiLevel Level { get; private set; }
        public bool Active => Run != null;
        /// <summary>Départ au signal (v17) : pendant le compte à rebours, le parapente du joueur est figé, comme les IA ;
        /// ni le chrono ni les positions ne courent avant le départ réel.</summary>
        public bool PlayerHeld => Run != null && Run.Phase == RunPhase.Countdown;
        public bool Finished => Run != null && Run.Phase == RunPhase.Finished;
        public string Title => Def != null ? Loc.Get(Def.NameKey) : "";
        /// <summary>Avance rapide en cours (F ou G).</summary>
        public bool FastRunning => _fast && Run != null && !Finished;
        /// <summary>Le joueur ne vole plus (posé, tombé, ou hors vol) : les IA peuvent finir en avance rapide.</summary>
        public bool CanFastForward => Run != null && !Finished && (!Run.HasPlayer || Run.Entrants[0].Ended);
        /// <summary>Changé à chaque début ou fin (le menu se met à jour).</summary>
        public event Action Changed;

        // ------------------------------------------------------------------ départ et arrêt

        /// <summary>Lance la compétition : licence et inscription exigées ; à pied au décollage, puis en vol au point de
        /// départ, cap vers le premier point. L'inscription est consommée au départ.</summary>
        public void Start(CompetitionDef d, AiLevel level)
        {
            Stop(null);
            var region = _o.Region;
            if (d == null || CompetitionCatalog.Check(d, region) != "") return;
            // v20 : pendant un trajet on ne part pas (l'essai n'est pas consommé).
            if (_o.Extension != null && _o.Extension.Travelling)
            {
                _o.Hud.Message(Loc.Get("TELEPORT_TRIP_FIRST"), 3f);
                return;
            }
            if (!new MissionProgress(PlayerInventory.Shared.Flags).HasLicence(d.Licence)) return;
            // v27 : la téléportation vient d'abord, comme pour une mission (MissionController.StartMission) : refusée (voile
            // étalée, en vol…), rien ne part et l'inscription n'est pas consommée. TeleportTo n'arrête pas la manche.
            // v30 : une course hike & fly part à pied du lieu bas (WalkFrom) ; les autres du décollage.
            var launch = region.Poi(d.Launch);
            var start = string.IsNullOrEmpty(d.WalkFrom) ? launch : region.Poi(d.WalkFrom);
            if (launch == null || start == null || !_o.TeleportTo(start)) return;
            var cprog = Progress;
            if (!cprog.Consume(d.Id))
            {
                _o.Hud.Message(Loc.Get("CP_NEED_REG"), 5f);
                return;
            }
            // Un essai de l'inscription (v18) : son numéro fixe la météo et les IA de cette manche (une graine par essai).
            int attempt = cprog.NextAttempt(d.Id);
            int seed = CompetitionCatalog.AttemptSeed(d.Id, level, attempt);
            PlayerInventory.Save();
            _o.Missions?.Stop(null);   // une seule tâche à la fois
            var course = CompetitionCatalog.Build(d, region);
            _o.SetWeatherOverride(d.Preset, d.Hour, seed);
            var world = new FlightWorld { Air = _o.Weather, Hf = region.Hf, Ground = region.GroundAt, Obstacles = _o.Obstacles };
            var roster = CompetitionCatalog.Roster(d, level, (ulong)seed);
            Run = new CompetitionRun(d.Kind, course, world, roster, Loc.Get("CP_YOU"), d.Rounds) { TimeLimitS = d.TimeLimitS };
            Run.Begin();
            Def = d;
            Level = level;
            _settled = false;
            _playerNoted = false;
            _fast = false;
            _round = 1;
            _lastPassed = 0;
            _course = CourseMission(d);
            // Hike & fly : le joueur reste à pied (il marche jusqu'au décollage) ; sinon il part en l'air au décollage.
            if (!course.HasWalk) _o.StartFlightAt(new SN.Vector3(course.Start.X, course.Start.Y, course.Start.Z), course.StartHeadingDeg);
            _scene.ShowMission(_course, region, region.GroundAt);
            SetWaypoint();
            _o.Hud.Message(MissionText.F("CP_STARTED", Title), 5f, MessageKind.Objective);   // v27 : style objectif
            Changed?.Invoke();
        }

        /// <summary>Une compétition peut-elle démarrer (mêmes règles que Start, sans effet de bord) : licence, inscription, pas de
        /// trajet en cours. Sert à décider s'il faut l'écran de chargement (v26).</summary>
        public bool CanStart(CompetitionDef d, AiLevel level)
        {
            if (d == null || CompetitionCatalog.Check(d, _o.Region) != "") return false;
            if (_o.Extension != null && _o.Extension.Travelling) return false;
            if (!new MissionProgress(PlayerInventory.Shared.Flags).HasLicence(d.Licence)) return false;
            return Progress.Registered(d.Id);
        }

        /// <summary>Repère de la manche (balises, cible du posé, décollage) : même construction au préchargement et au départ.</summary>
        static MissionDef CourseMission(CompetitionDef d) =>
            d.Kind == CompetitionKind.Race ? new MissionDef { Id = d.Id, Kind = MissionKind.Gates, GatePois = d.GatePois }
            : d.Kind == CompetitionKind.Precision ? new MissionDef { Id = d.Id, Kind = MissionKind.Precision, Target = d.Target }
            : new MissionDef { Id = d.Id, Kind = MissionKind.Distance };

        /// <summary>Préchargement d'une compétition (v26, écran de chargement) : pilotes IA et voiles de réserve pour ce plateau,
        /// puis balises et cible construites une fois (v27) et retirées ; leurs matériaux restent en cache pour le départ.
        /// Sans effet sur la manche ni sur les essais.</summary>
        public void Prewarm(CompetitionDef d, AiLevel level)
        {
            foreach (var step in PrewarmSteps(d, level)) step.Value();
        }

        /// <summary>Étapes du préchargement (v29, écran de chargement) : une par IA (sa voile et son pilote de réserve), puis les
        /// balises et la cible. Chaque étape porte son libellé (affiché sur l'écran) : la barre avance pour de vrai.</summary>
        public List<KeyValuePair<string, Action>> PrewarmSteps(CompetitionDef d, AiLevel level)
        {
            var steps = new List<KeyValuePair<string, Action>>();
            if (d == null) return steps;
            var roster = CompetitionCatalog.Roster(d, level, (ulong)CompetitionCatalog.AttemptSeed(d.Id, level, 1));
            var region = _o.Region;
            foreach (var entry in roster)
            {
                var one = new List<AiEntry> { entry };
                steps.Add(new KeyValuePair<string, Action>(MissionText.F("LOAD_STEP_AI", entry.Name),
                                                          () => _views.Prewarm(one, region, region.Hf, _o.Weather)));
            }
            steps.Add(new KeyValuePair<string, Action>(Loc.Get("LOAD_STEP_GATES"), () =>
            {
                _scene.ShowMission(CourseMission(d), region, region.GroundAt);
                _scene.Clear();
            }));
            return steps;
        }

        /// <summary>Ligne du lieu de la compétition (« Site : Saint-Aile », nom du décollage), pour l'écran de chargement ; vide sans nom.</summary>
        public string SiteLine(CompetitionDef d)
        {
            var p = d == null || _o.Region == null ? null : _o.Region.Poi(d.Launch);
            return p == null || string.IsNullOrEmpty(p.Name) ? "" : MissionText.F("LOAD_SITE", p.Name);
        }

        /// <summary>Conseil de l'écran de chargement, selon le format de la compétition.</summary>
        public static string TipKey(CompetitionDef d)
        {
            switch (d == null ? CompetitionKind.Race : d.Kind)
            {
                case CompetitionKind.Precision: return "LOAD_CP_TIP_PRECISION";
                case CompetitionKind.Distance: return "LOAD_CP_TIP_DISTANCE";
                case CompetitionKind.Endurance: return "LOAD_CP_TIP_ENDURANCE";
                default: return "LOAD_CP_TIP_RACE";
            }
        }

        /// <summary>Arrête la manche ; `message` (clé) s'affiche, ou rien si null.</summary>
        public void Stop(string message)
        {
            if (Run == null) return;
            // Règle unique des essais (v20, CP_ATTEMPT_RULE) : l'essai est consommé au départ ; une manche arrêtée avant le
            // signal (compte à rebours) rend l'essai, une manche arrêtée après le signal le consomme (rangement,
            // téléportation, fermeture du jeu, abandon).
            if (Def != null && CompetitionProgress.RefundsOnStop(Run.Phase))
            {
                Progress.Refund(Def.Id);
                PlayerInventory.Save();
                if (message == "CP_ABANDONED") message = "CP_ABANDONED_REFUND";
            }
            Run = null;
            Def = null;
            _course = null;
            _fast = false;
            _views.Clear();
            _scene.Clear();
            _hud.Hide();
            _guide.Hide();
            if (_setWaypoint) _o.Target.Clear();
            _setWaypoint = false;
            _o.ClearWeatherOverride();
            if (message != null) _o.Hud.Message(Loc.Get(message), 4f);
            Changed?.Invoke();
        }

        /// <summary>Voile rangée ou téléportation : une manche en cours est abandonnée ; une manche finie se ferme.</summary>
        public void OnPacked()
        {
            if (Run == null) return;
            Stop(Finished ? null : "CP_ABANDONED");
        }

        /// <summary>Téléportation (menu « Partir de… ») : même effet que ranger la voile.</summary>
        public void OnTeleport() => OnPacked();

        /// <summary>Fermeture du jeu (v20) : une manche arrêtée avant le signal rend son essai (sauvegardé), sinon il reste consommé.</summary>
        public void OnQuit() => Stop(null);

        /// <summary>Renouvellement de l'inscription depuis l'onglet Missions (v18) : possible une fois l'organisatrice
        /// rencontrée (son abri). L'inscription vaut MaxTries essais. Renvoie vrai si elle a été prise.</summary>
        public bool Enlist(CompetitionDef d)
        {
            var p = Progress;
            if (d == null || !p.Met || p.Registered(d.Id)) return false;
            p.Register(d.Id);
            PlayerInventory.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Le GPS et la carte visent la prochaine balise (ou l'arrivée, puis le posé de précision).</summary>
        void SetWaypoint()
        {
            if (Run == null) return;
            var c = Run.Course;
            if (Def.Kind == CompetitionKind.Race)
            {
                int i = Math.Min(Run.Entrants[0].GatesPassed, c.Gates.Count - 1);
                _o.Target.Set(c.Gates[i].X, c.Gates[i].Z);
                _setWaypoint = true;
            }
            else if (Def.Kind == CompetitionKind.Precision)
            {
                _o.Target.Set(c.TargetX, c.TargetZ);
                _setWaypoint = true;
            }
        }

        // ------------------------------------------------------------------ pas de simulation et image

        /// <summary>Un pas de simulation (120 Hz), après le parapente du joueur. `inFlight` = le joueur vole (sinon il est à pied).</summary>
        public void OnTick(Paraglider pg, bool inFlight, float dt)
        {
            if (Run == null) return;
            SN.Vector3 focus = inFlight ? pg.PilotWorldPosition() : _o.Walker.Position;
            long t0 = Stopwatch.GetTimestamp();
            long m0 = GC.GetTotalMemory(false);
            Run.Step(dt, _o.Weather.TimeS, inFlight ? pg : null, focus);
            CompetitionTiming.SimAlloc += Math.Max(0L, GC.GetTotalMemory(false) - m0);
            CompetitionTiming.Sim += Stopwatch.GetTimestamp() - t0;
            SyncRound();
            if (Run.Phase == RunPhase.Finished && !_settled) Settle();
        }

        /// <summary>v30 (hike & fly) : un pas à pied du joueur, pendant la manche : les IA avancent, le marcheur est lu.</summary>
        public void OnFootTick(SN.Vector3 walker, float dt)
        {
            if (Run == null || Run.Phase == RunPhase.Finished) return;
            Run.StepWalk(dt, _o.Weather.TimeS, walker, walker);
            SyncRound();
            if (Run.Phase == RunPhase.Finished && !_settled) Settle();
        }

        /// <summary>Changement de manche (précision en série) : le joueur repart du départ, en l'air.</summary>
        void SyncRound()
        {
            if (Run == null || Run.Round == _round) return;
            _round = Run.Round;
            _playerNoted = false;
            _fast = false;
            _lastPassed = 0;
            _o.StartFlightAt(Run.StartPosition(0), Run.StartHeadingDeg);
            _o.Hud.Message(MissionText.F("CP_ROUND_START", _round, Run.Rounds), 5f);
            SetWaypoint();
        }

        /// <summary>Chaque image : classement, guidage, balises, voiles des IA, avance rapide, consignes.</summary>
        public void Frame(float dt)
        {
            if (Run == null)
            {
                _hud.Hide();
                return;
            }
            if (_resultLeftS > 0f) _resultLeftS -= dt;
            ReadKeys();
            if (_fast) AdvanceFast();
            if (!_playerNoted && Run != null && Run.HasPlayer && Run.Entrants[0].Ended) NotePlayerEnded();
            int passed = PlayerPassed();
            if (passed > _lastPassed && Run != null)
            {
                _lastPassed = passed;
                _guide.Flash(Loc.Get("CP_GATE_VALIDATED"), new Color(0.6f, 1f, 0.7f));
                GameAudio.Play(UiSound.Pickup);
                _o.Hud.Message(MissionText.F("CP_GATE_DONE", passed, Run.Course.Gates.Count), 3f);
                SetWaypoint();
            }
            if (Run == null) return;
            _scene.RefreshPassed(passed);
            long v0 = Stopwatch.GetTimestamp();
            long vm0 = GC.GetTotalMemory(false);
            _views.Update(Run, _o.Region, _o.Parapente);
            CompetitionTiming.ViewsAlloc += Math.Max(0L, GC.GetTotalMemory(false) - vm0);
            CompetitionTiming.Views += Stopwatch.GetTimestamp() - v0;
            bool glider = _o.CurrentMode == ValleyBootstrap.PlayMode.Glider;
            _hud.Show(!_o.Hud.Modal);
            _hud.Update(this, glider, dt);
            UpdateGuide(glider, dt);
        }

        /// <summary>Touches F (fin de manche) et G (jusqu'à l'approche finale), quand le joueur ne vole plus.</summary>
        void ReadKeys()
        {
            if (Run == null) return;
            // v33 : Y (clavier) ou Select + Y (manette) : jusqu'à la fin ; G ou Select + X : jusqu'à l'approche. F recentre la caméra
            // (il ne lance plus l'avance rapide). Tout passe par PlayInput, qui ignore les touches pendant une saisie de texte.
            var pin = ChMickair.Game.Play.PlayInputReader.Read();
            if (pin.FastEndPressed) RequestFastForward(false);
            else if (pin.FastApproachPressed) RequestFastForward(true);
        }

        /// <summary>Avance rapide (F : jusqu'à la fin ; G : jusqu'à l'approche finale des IA, en précision). Sans effet tant
        /// que le joueur vole : il faut qu'il soit posé (ou tombé) ; l'avance rapide s'arrête au changement de manche.</summary>
        public void RequestFastForward(bool toApproach)
        {
            if (Run == null || Finished || !CanFastForward) return;
            _fast = true;
            _fastApproach = toApproach && Def.Kind == CompetitionKind.Precision;
        }

        /// <summary>Avance rapide : lots de pas, dans le budget de l'image. Arrêt à la fin, au changement de manche, ou à
        /// l'approche finale des IA (précision, G).</summary>
        void AdvanceFast()
        {
            // v27 : chronomètre et délégué réutilisés (une allocation par image évitée).
            _fastClock.Restart();
            Func<bool> stop = _fastApproach ? _approachStop : null;
            while (_fastClock.Elapsed.TotalSeconds < FastBudgetS && Run != null && Run.Phase != RunPhase.Finished)
            {
                int n = Run.Skip(Dt, Run.Entrants[0].Position, stop, FastChunk);
                if (n == 0) break;
                SyncRound();
            }
            if (Run != null && (Run.Phase == RunPhase.Finished || ApproachReached()))
                _fast = false;
            if (Run != null && Run.Phase == RunPhase.Finished && !_settled) Settle();
        }

        /// <summary>Précision : toutes les IA encore en vol sont à moins de ApproachM du posé (ou ont fini).</summary>
        bool ApproachReached()
        {
            if (Run == null || Run.Kind != CompetitionKind.Precision) return false;
            foreach (var e in Run.Entrants)
            {
                if (e.IsPlayer || e.Ended) continue;
                if (TaskRules.Horizontal(e.Position.X, e.Position.Z, Run.Course.TargetX, Run.Course.TargetZ) > ApproachM) return false;
            }
            return true;
        }

        /// <summary>Balises validées par le joueur (course).</summary>
        int PlayerPassed() => Run != null && Run.HasPlayer && Run.Kind == CompetitionKind.Race ? Run.Entrants[0].GatesPassed : 0;

        /// <summary>Le joueur ne vole plus : son score est fixé ici. v29 : plus de message ni de bandeau à cet instant ; l'écran
        /// de fin de manche du joueur (CompetitionHud) donne la raison, le classement provisoire et les choix. Les IA finissent.</summary>
        void NotePlayerEnded()
        {
            _playerNoted = true;
        }

        /// <summary>Le joueur est hors course : son parapente a fini (posé, tombé, arbre) pendant la manche, qui continue pour les
        /// IA. Vrai tant que la manche n'est pas finie : l'écran de fin du joueur, et lui seul, s'affiche alors (et le guidage
        /// vers la balise, la remise en vol et les messages de vol se taisent).</summary>
        public bool PlayerOut => Run != null && Run.Phase != RunPhase.Finished && Run.HasPlayer && Run.Entrants[0].Ended;

        /// <summary>Raison de la fin pour le joueur (une ligne) : posé avant l'arrivée, accident, ou le score fixé du format.</summary>
        public string OutReasonLine()
        {
            if (Run == null || !Run.HasPlayer) return "";
            var me = Run.Entrants[0];
            switch (Run.Kind)
            {
                case CompetitionKind.Race:
                    if (me.Finished) return MissionText.F("CP_OUT_ARRIVED", CompetitionHud.Clock(me.FinishS));   // arrivé, puis posé avant la fin des IA : pas « hors course »
                    if (me.Landed && Run.Course.LandToFinish && !float.IsNaN(me.DistNextM))
                        return MissionText.F("CP_OUT_LANDED_FAR", Mathf.RoundToInt(me.DistNextM), Mathf.RoundToInt(Run.Course.Gates[Run.Course.Gates.Count - 1].RadiusM));
                    return Loc.Get(me.Landed ? "CP_OUT_LANDED_RACE" : "CP_OUT_CRASH_RACE");
                case CompetitionKind.Precision:
                    return me.Landed && !float.IsNaN(me.DistanceM)
                        ? MissionText.F("CP_PLAYER_LANDED_PREC", CompetitionHud.Score(me.DistanceM))
                        : Loc.Get("CP_PLAYER_CRASH");
                case CompetitionKind.Distance:
                    return MissionText.F("CP_PLAYER_LANDED_DIST", UiKit.Km(me.MaxDistM));
                default:
                    return MissionText.F("CP_PLAYER_LANDED_TIME", CompetitionHud.Clock(me.AirTimeS));
            }
        }

        /// <summary>Rang provisoire du joueur parmi les concurrents (0 s'il n'est pas classé, par exemple une course sans
        /// arrivée qui n'est pas encore finie).</summary>
        public int ProvisionalRank => Run == null ? 0 : Run.PlayerRank();

        /// <summary>Choix « Recommencer » de l'écran de fin : une nouvelle tentative de la même compétition (règles des essais,
        /// écran de chargement comme au départ).</summary>
        public void Restart()
        {
            var d = Def;
            var level = Level;
            if (d == null) return;
            if (CanStart(d, level)) _o.LoadEpreuve(Loc.Get(d.NameKey), SiteLine(d), Loc.Get(TipKey(d)), PrewarmSteps(d, level), () => Start(d, level));
            else Start(d, level);
        }

        /// <summary>Choix « Quitter vers la vallée » de l'écran de fin : la manche s'arrête, le joueur reste dans la vallée.</summary>
        public void Quit() => Stop("CP_OUT_QUIT_MSG");

        /// <summary>Guidage : prochaine balise (course), arrivée, ou posé cible ; repère du GPS identique.</summary>
        void UpdateGuide(bool glider, float dt)
        {
            var pg = _o.Parapente;
            bool flying = glider && pg != null && TaskRules.Flying(pg);
            var aim = new GateGuide.Aim();
            var c = Run.Course;
            if (Run.HasPlayer && !Run.Entrants[0].Ended)
            {
                if (Def.Kind == CompetitionKind.Race && !Run.Entrants[0].Finished)
                {
                    int i = Math.Min(Run.Entrants[0].GatesPassed, c.Gates.Count - 1);
                    var g = c.Gates[i];
                    aim = new GateGuide.Aim { Active = true, X = g.X, Z = g.Z, GroundM = _o.Region.GroundAt(g.X, g.Z), Index = i + 1, Count = c.Gates.Count, IsFinal = i == c.Gates.Count - 1 };
                }
                else if (Def.Kind == CompetitionKind.Precision)
                    aim = new GateGuide.Aim { Active = true, X = c.TargetX, Z = c.TargetZ, GroundM = _o.Region.GroundAt(c.TargetX, c.TargetZ), IsFinal = true };
            }
            if (!flying) { _guide.Update(aim, 0f, 0f, 0f, float.NaN, 0f, false, dt, false); return; }   // dt : « Balise validée ! » s'efface aussi au sol
            var p = pg.PilotWorldPosition();
            float glide = pg.Vario < -0.05f ? pg.GroundSpeed / Mathf.Max(-pg.Vario, 0.05f) : float.PositiveInfinity;
            _guide.Update(aim, p.X, p.Z, pg.HeadingDeg, glide, (float)pg.Altitude(), true, dt, !_o.Hud.Modal);
        }

        /// <summary>Repères de la carte et du GPS pendant une manche : IA (nom, couleur de leur voile), balises et cible.
        /// Le bâtiment des compétitions a son repère dans la liste des maisons (HikeFlyGame).</summary>
        public IList<MapMarker> MapMarkers()
        {
            var list = new List<MapMarker>();
            if (Run == null) return list;
            foreach (var e in Run.Entrants)
            {
                if (e.IsPlayer || e.Ai == null || Run.AheadOfSchedule(e)) continue;
                list.Add(new MapMarker(e.Position.X, e.Position.Z, CompetitorViews.ColorOf(e.Ai.Entry.WingModel), e.Name, MapIcon.Disc));
            }
            if (_course != null) list.AddRange(_scene.Markers(_course));
            return list;
        }

        // ------------------------------------------------------------------ résultat

        /// <summary>Fin de manche : rang du joueur (s'il est classé), pièces (seulement une amélioration), record.</summary>
        void Settle()
        {
            _settled = true;
            _fast = false;
            int rank = ClassedRank();
            var p = Progress;
            // Records et pièces PAR NIVEAU d'IA (v18) : Débutant ×1, Confirmé ×1,5, Expert ×2.
            int coins = p.Record(Def.Id, rank, Def.PrizeScale, Level);
            bool lowerBetter = Def.Kind == CompetitionKind.Race || Def.Kind == CompetitionKind.Precision;
            double score = PlayerScore();
            bool record = !double.IsNaN(score) && p.RecordScore(Def.Id, score, lowerBetter, Level);
            if (coins > 0) PlayerInventory.Shared.Add("coin", coins);
            PlayerInventory.Save();
            // Résultat une seule fois (v17, lot 7) : plus de toast ; le bandeau (CompetitionHud) affiche rang, pièces et record.
            SettleNote = (coins > 0 ? MissionText.F("CP_RESULT_PAID", ChMickair.Sim.TextFormat.Coins(coins, Loc.Get)) : rank > 0 ? Loc.Get("CP_RESULT_NOPAY") : "")   // hors classement : le titre le dit déjà
                       + (record ? "  " + Loc.Get("CP_BEST") : "");
            _resultLeftS = ResultSeconds;
            if (coins > 0) GameAudio.Play(UiSound.Coin);
            _o.Target.Clear();
            _setWaypoint = false;
            Changed?.Invoke();
        }

        /// <summary>Score du joueur (valeur de sa ligne du classement), NaN s'il n'est pas classé.</summary>
        double PlayerScore()
        {
            if (Run == null || !Run.HasPlayer) return double.NaN;
            foreach (var s in Run.Ranking()) if (s.Entrant.IsPlayer) return s.Value;
            return double.NaN;
        }

        /// <summary>Rang classé du joueur (1 = premier), 0 s'il est hors course : course sans arrivée, précision sans posé
        /// (en série : une manche sans posé), distance ou durée finie par un accident (V33-VALIDATION, CompetitionRun.ClassedPlayerRank).</summary>
        public int ClassedRank()
        {
            if (Run == null || !Run.HasPlayer) return 0;
            return Run.ClassedPlayerRank();   // V33-VALIDATION : règle pure (Sim), hors course = rien
        }

        /// <summary>Ligne de résultat du joueur : rang, score, pièces (le texte dépend du format).</summary>
        public string ResultLine(int rank)
        {
            double score = PlayerScore();
            string value;
            switch (Run.Kind)
            {
                case CompetitionKind.Race: value = CompetitionHud.Clock(score); break;
                case CompetitionKind.Precision: value = CompetitionHud.Score(score); break;
                case CompetitionKind.Distance: value = UiKit.Km((float)score); break;
                default: value = CompetitionHud.Clock(score); break;
            }
            return MissionText.F("CP_RESULT_DETAIL", rank, value, ChMickair.Sim.TextFormat.Coins(CompetitionCatalog.PrizeFor(Def, rank, Level), Loc.Get));
        }

        /// <summary>Une ligne du tableau du bilan (kit, phase 2, lot 8) : rang (0 : non classé), nom, résultat dans le format
        /// (temps, score ou distance ; « » si aucun), pièces du rang (0 sans rang), et si c'est le joueur.</summary>
        public readonly struct StandingLine
        {
            public readonly int Rank;
            public readonly string Name;
            public readonly string Value;
            public readonly int Prize;
            public readonly bool IsPlayer;

            public StandingLine(int rank, string name, string value, int prize, bool isPlayer)
            {
                Rank = rank; Name = name; Value = value; Prize = prize; IsPlayer = isPlayer;
            }
        }

        /// <summary>Tableau du bilan de fin de manche : le classement, du premier au dernier, avec le résultat de chacun dans le
        /// format, les pièces du rang choisi et le joueur repéré. Vide sans manche. L'écran (CompetitionHud) l'affiche en tableau.</summary>
        public List<StandingLine> StandingsRows()
        {
            var rows = new List<StandingLine>();
            if (Run == null) return rows;
            foreach (var s in Run.Ranking())
            {
                string value;
                switch (Run.Kind)
                {
                    case CompetitionKind.Precision: value = double.IsNaN(s.Value) ? "" : CompetitionHud.Score(s.Value); break;
                    case CompetitionKind.Distance: value = double.IsNaN(s.Value) ? "" : UiKit.Km((float)s.Value); break;
                    default: value = double.IsNaN(s.Value) ? "" : CompetitionHud.Clock(s.Value); break;
                }
                // v32 : hors course (accident, posé avant l'arrivée) : pas de rang, pas de pièces, « hors course » à la place du
                // résultat (le tableau montrait une case vide et les pièces du dernier rang).
                bool classed = s.Status != StandingStatus.Dnf;
                if (!classed) value = Loc.Get("CP_STATUS_DNF");
                int prize = classed && s.Rank > 0 && Def != null ? CompetitionCatalog.PrizeFor(Def, s.Rank, Level) : 0;
                rows.Add(new StandingLine(classed ? s.Rank : 0, s.Entrant.Name, value, prize, s.Entrant.IsPlayer));
            }
            return rows;
        }
    }

}
