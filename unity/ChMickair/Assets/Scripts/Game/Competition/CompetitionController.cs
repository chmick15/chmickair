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
            _scene = new MissionScene();
            _views = new CompetitorViews();
            _guide = new GateGuide(_hud.Canvas);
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
            var launch = region.Poi(d.Launch);
            _o.TeleportTo(launch);     // avant la manche : TeleportTo ne l'arrête pas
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
            _course = d.Kind == CompetitionKind.Race ? new MissionDef { Id = d.Id, Kind = MissionKind.Gates, GatePois = d.GatePois }
                    : d.Kind == CompetitionKind.Precision ? new MissionDef { Id = d.Id, Kind = MissionKind.Precision, Target = d.Target }
                    : new MissionDef { Id = d.Id, Kind = MissionKind.Distance };
            _o.StartFlightAt(new SN.Vector3(course.Start.X, course.Start.Y, course.Start.Z), course.StartHeadingDeg);
            _scene.ShowMission(_course, region, region.GroundAt);
            SetWaypoint();
            _o.Hud.Message(MissionText.F("CP_STARTED", Title), 5f);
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

        /// <summary>Préchargement d'une compétition (v26, écran de chargement) : pilotes IA et voiles de réserve pour ce plateau.
        /// Sans effet sur la manche ni sur les essais.</summary>
        public void Prewarm(CompetitionDef d, AiLevel level)
        {
            if (d == null) return;
            var roster = CompetitionCatalog.Roster(d, level, (ulong)CompetitionCatalog.AttemptSeed(d.Id, level, 1));
            _views.Prewarm(roster, _o.Region, _o.Region.Hf, _o.Weather);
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
            Run.Step(dt, _o.Weather.TimeS, inFlight ? pg : null, focus);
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
            _views.Update(Run, _o.Region, _o.Parapente);
            bool glider = _o.CurrentMode == ValleyBootstrap.PlayMode.Glider;
            _hud.Show(!_o.Hud.Modal);
            _hud.Update(this, glider, dt);
            UpdateGuide(glider, dt);
        }

        /// <summary>Touches F (fin de manche) et G (jusqu'à l'approche finale), quand le joueur ne vole plus.</summary>
        void ReadKeys()
        {
            if (Run == null) return;
            // Manette (v18) : Select + Y (F) et Select + X (G), voir PlayInput.
            var pin = ChMickair.Game.Play.PlayInputReader.Read();
            var kb = UiKit.TextEntry ? null : Keyboard.current;   // v25.3 : pas d'accélération pendant la saisie d'un texte
            if ((kb != null && kb.fKey.wasPressedThisFrame) || pin.FastEndPressed) RequestFastForward(false);
            else if ((kb != null && kb.gKey.wasPressedThisFrame) || pin.FastApproachPressed) RequestFastForward(true);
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
            var clock = Stopwatch.StartNew();
            Func<bool> stop = _fastApproach ? (Func<bool>)ApproachReached : null;
            while (clock.Elapsed.TotalSeconds < FastBudgetS && Run != null && Run.Phase != RunPhase.Finished)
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

        /// <summary>Le joueur ne vole plus : message de son score (fixé ici), puis les IA finissent.</summary>
        void NotePlayerEnded()
        {
            _playerNoted = true;
            var me = Run.Entrants[0];
            string text;
            switch (Run.Kind)
            {
                case CompetitionKind.Race:
                    text = Loc.Get("CP_PLAYER_OUT");
                    break;
                case CompetitionKind.Precision:
                    text = me.Landed && !float.IsNaN(me.DistanceM)
                        ? MissionText.F("CP_PLAYER_LANDED_PREC", ChMickair.Game.Competition.CompetitionHud.Score(me.DistanceM))
                        : Loc.Get("CP_PLAYER_CRASH");
                    break;
                case CompetitionKind.Distance:
                    text = MissionText.F("CP_PLAYER_LANDED_DIST", UiKit.Km(me.MaxDistM));
                    break;
                default:
                    text = MissionText.F("CP_PLAYER_LANDED_TIME", CompetitionHud.Clock(me.AirTimeS));
                    break;
            }
            _o.Hud.Message(text + (Run.Phase == RunPhase.Finished ? "" : "  " + Loc.Get("CP_HINT_FAST_SHORT")), 6f);
            if (Run.Kind == CompetitionKind.Race) _guide.Flash(Loc.Get("CP_PLAYER_OUT"), new Color(1f, 0.6f, 0.5f));
        }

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
            if (!flying) { _guide.Update(aim, 0f, 0f, 0f, float.NaN, 0f, false, 0f, false); return; }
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
                if (e.IsPlayer || e.Ai == null) continue;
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
            SettleNote = (coins > 0 ? MissionText.F("CP_RESULT_PAID", ChMickair.Sim.TextFormat.Coins(coins, Loc.Get)) : Loc.Get("CP_RESULT_NOPAY"))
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

        /// <summary>Rang classé du joueur (1 = premier), 0 s'il est hors course : course sans arrivée, précision tombée
        /// (hors série), manche sans rang. Distance et durée : tout score compte, même après une chute.</summary>
        public int ClassedRank()
        {
            if (Run == null || !Run.HasPlayer) return 0;
            foreach (var s in Run.Ranking())
            {
                if (!s.Entrant.IsPlayer) continue;
                switch (Run.Kind)
                {
                    case CompetitionKind.Race: return s.Status == StandingStatus.Finished ? s.Rank : 0;
                    case CompetitionKind.Precision:
                        if (Run.Rounds > 1 && Run.Phase == RunPhase.Finished) return s.Rank;
                        return s.Status == StandingStatus.Landed ? s.Rank : 0;
                    default: return s.Rank;
                }
            }
            return 0;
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
    }

}
