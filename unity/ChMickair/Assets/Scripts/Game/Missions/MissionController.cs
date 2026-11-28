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
        int _guidePassed;
        GatesTask _guideTask;
        bool _incidentsForced;
        /// <summary>Résultat de leçon en attente de la fenêtre du moniteur (v24) : elle s'ouvre seule, une seule fois.</summary>
        SchoolResult _schoolResult;
        float _resultAgeS;
        /// <summary>Délai de lecture du résultat avant la proposition du moniteur (v25.4) : seul délai, sans attendre la voile.</summary>
        const float SchoolWaitMinS = 3f;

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
        public string Title { get; private set; } = "";
        /// <summary>Vrai une fois la tâche réussie ou échouée (le résultat reste affiché jusqu'à l'arrêt).</summary>
        public bool Finished => Task != null && Task.Status != TaskStatus.Running;
        public bool Active => Task != null;
        /// <summary>Changé à chaque début ou fin (le menu se met à jour).</summary>
        public event Action Changed;
        /// <summary>Le moniteur montre le résultat d'une leçon au sol (v24) : la fenêtre s'ouvre (HikeFlyGame).</summary>
        public event Action<SchoolResult> SchoolResultReady;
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
            if (!_o.TeleportTo(launch)) return;   // refusé (trajet en cours, voile étalée…) : rien ne démarre (v20)
            _schoolResult = null;                 // v24 : une mission commencée remet l'annonce du moniteur à plus tard
            _o.Hud.ClearMessages();               // v25.4 : le message de l'essai précédent ne reste pas à l'écran
            LaunchAltM = launch.Y;
            Task = MissionCatalog.Build(m, region);
            Mission = m;
            Lesson = null;
            Title = Loc.Get(m.NameKey);
            _o.SetWeatherOverride(m.Preset, m.Hour);
            _scene.ShowMission(m, region, _o.Region.GroundAt);
            _o.Hud.Message(MissionText.F("MS_STARTED", Title), 5f);
            Changed?.Invoke();
        }

        /// <summary>Un défi peut-il démarrer (licence, mission valide) ? Sans effet de bord ; sert à l'écran de chargement (v26).</summary>
        public bool CanStart(MissionDef m) => m != null && MissionCatalog.Check(m, _o.Region) == "";

        /// <summary>Préchargement d'un défi (v26, écran de chargement) : le parcours est calculé et les balises sont construites
        /// une fois, puis retirées : au départ, il n'y a plus rien à construire sous les yeux.</summary>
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
            if (!_o.PlaceForLesson(site, LessonCatalog.StartWingOf(d))) return;
            Stop(null);                         // la leçon précédente (ou son essai) s'arrête ici, après la remise en place
            _schoolResult = null;               // v24 : une leçon commencée remet l'annonce du résultat précédent à plus tard
            _o.Hud.ClearMessages();             // v25.4 : messages de l'essai précédent effacés (redémarrage)
            var landing = LessonCatalog.LandingOf(d, region);
            var points = LessonCatalog.PointsOf(d, region);   // v26 : balises du parcours (speedfly, triangle)
            Task = LessonCatalog.Build(d, landing == null ? (SN.Vector2?)null : new SN.Vector2(landing.X, landing.Z), points);
            Lesson = d;
            Mission = null;
            Title = Loc.Get(d.NameKey);
            _o.SetWeatherOverride(d.Preset, d.Hour);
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
            if (d.NeedsIncidents && !_o.Parapente.IncidentsEnabled)
            {
                _o.Parapente.IncidentsEnabled = true;
                _incidentsForced = true;
                _o.Hud.Message(Loc.Get("LS_INCIDENTS_ON"), 4f);
            }
            else _o.Hud.Message(MissionText.F("LS_STARTED", ChMickair.Sim.TextFormat.LessonNumber(Title)), 5f);   // v21 : « Leçon 1 · Pré-vol et vent »
            Changed?.Invoke();
        }

        /// <summary>« Recommencer la leçon » (v25.5, touche L, menu Échap → Défis) : la leçon en cours repart de son point de départ,
        /// comme au premier lancement (même remise en place). Renvoie faux sans leçon en cours.</summary>
        public bool RestartLesson()
        {
            var d = Lesson;
            if (d == null) return false;
            StartLesson(d);
            return true;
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
            Mission = null;
            Lesson = null;
            Title = "";
            if (_incidentsForced)
            {
                _o.Parapente.IncidentsEnabled = GameSettings.Incidents;
                _incidentsForced = false;
            }
            _o.ClearWeatherOverride();
            GameSettings.HudOverride = null;   // l'interface revient au réglage du joueur (v18)
            _scene.Clear();
            _hud.Reset();                      // v25.4 : bandeau, infobulle et étapes remis à zéro, tout de suite
            _hud.Hide();
            if (message != null) _o.Hud.Message(Loc.Get(message), 4f);
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ pas de simulation

        /// <summary>Un pas de simulation en vol : la tâche lit le parapente ; à sa fin, le résultat est enregistré.</summary>
        public void OnFlightStep(Paraglider pg, float dt)
        {
            if (Task == null || Task.Status != TaskStatus.Running) return;
            Task.Update(pg, dt);
            if (Task.Status != TaskStatus.Running) Settle();
        }

        /// <summary>Téléportation (menu « Aller à… ») : une tâche en cours est abandonnée, son point de départ n'est plus le bon.</summary>
        public void OnTeleport()
        {
            if (Task == null) return;
            Stop(Finished ? null : "MS_ABANDONED");
        }

        /// <summary>Voile rangée (retour à pied) : une tâche encore en cours est abandonnée ; une tâche finie se ferme.</summary>
        public void OnPacked()
        {
            if (Task == null) return;
            Stop(Finished ? null : "MS_ABANDONED");
        }

        /// <summary>Résultat : progression, pièces (une fois par mission), licence (une fois par leçon), messages.</summary>
        void Settle()
        {
            var p = Progress;
            bool ok = Task.Status == TaskStatus.Succeeded;
            if (Mission != null)
            {
                double score = Score(Task);
                bool best = ok && MissionProgress.Better(Mission.LowerIsBetter, score, p.Best(Mission.Id));
                p.Record(Mission, ok, score, out bool firstPay);
                int coins = ok && firstPay ? Mission.RewardCoins : 0;
                if (coins > 0) PlayerInventory.Shared.Add("coin", coins);
                PlayerInventory.Save();
                string text = !ok ? MissionText.F("MS_RESULT_FAIL", Loc.Get(Task.FailKey))
                            : coins > 0 ? MissionText.F("MS_RESULT_OK_PAY", ChMickair.Sim.TextFormat.Coins(coins, Loc.Get)) : Loc.Get("MS_RESULT_OK");
                if (best && !double.IsNaN(score)) text += "  " + Loc.Get("MS_RESULT_BEST");
                _o.Hud.Message(text, 6f);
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
                    bool first = p.PassLesson(Lesson.Id);
                    bool granted = p.GrantLicence(Lesson.Licence, Today());
                    int coins = School.PassReward(Lesson, first, granted);
                    if (coins > 0) PlayerInventory.Shared.Add("coin", coins);
                    var next = School.AfterPass(Lesson, p, all);
                    p.SetOffer(next);
                    _schoolResult = School.ResultOf(Lesson, true, "", granted ? Lesson.Licence : "", p, all);   // v24 : fenêtre au sol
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
                    p.SetOffer(School.AfterFail(Lesson, Task.FailKey));
                    _schoolResult = School.ResultOf(Lesson, false, Task.FailKey, "", p, all);   // v24 : fenêtre au sol
                    _resultAgeS = 0f;
                    PlayerInventory.Save();
                    _o.Hud.Message(MissionText.F("LS_FAILED", Loc.Get(Task.FailKey)) + "  " + Loc.Get("SCH_IN_FLIGHT_RETRY"), 7f);
                }
            }
            Changed?.Invoke();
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
            }
            return 0.0;
        }

        // ------------------------------------------------------------------ affichage

        /// <summary>Chaque image : panneau (masqué sous les menus) et balises 3D.</summary>
        public void Frame(float dt)
        {
            bool glider = _o.CurrentMode == ValleyBootstrap.PlayMode.Glider;
            if (Task != null)
            {
                _hud.Show(!_o.Hud.Modal);
                _hud.Update(this, glider, _o.Parapente, DistanceToTarget(), dt);
            }
            else _hud.Hide();
            _scene.Refresh(Task);
            UpdateGuide(glider, dt);
            UpdateSchoolResult(dt);
        }

        /// <summary>Résultat de leçon (v24, v25.2, v25.4) : dès que les objectifs de la leçon sont remplis, la fenêtre du moniteur
        /// s'ouvre après un court délai de lecture, sans attendre la voile (posée, affalée, rangée) ni la file des messages. Le
        /// menu « Au sol » se ferme à son ouverture (HikeFlyGame) ; une autre fenêtre, un menu ou une compétition en cours la
        /// retiennent. Une seule fois : le résultat est retiré dès qu'il est remis à la fenêtre.</summary>
        void UpdateSchoolResult(float dt)
        {
            if (_schoolResult == null || SchoolResultReady == null) return;
            _resultAgeS += dt;
            if (Task != null && Task.Status == TaskStatus.Running) return;
            if (_o.Competitions != null && _o.Competitions.Active) return;
            if (_o.Hud.Modal) return;
            if (_resultAgeS < SchoolWaitMinS) return;
            var r = _schoolResult;
            _schoolResult = null;
            SchoolResultReady(r);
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
            if (gt == null || Mission == null) { _guide.Hide(); _guideTask = null; return; }
            if (gt != _guideTask) { _guideTask = gt; _guidePassed = 0; }
            var course = gt.Course;
            int passed = course.Passed;
            if (passed > _guidePassed)
            {
                _guide.Flash(Loc.Get("CP_GATE_VALIDATED"), new Color(0.6f, 1f, 0.7f));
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
            if (!flying) { _guide.Update(aim, 0f, 0f, 0f, float.NaN, 0f, false, 0f, false); return; }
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
            return Loc.Code == "fr" ? s.Replace('.', ',') : s;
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

        /// <summary>Date aaaa-mm-jj affichée jj/mm/aaaa (français, espagnol) ou mm/jj/aaaa (anglais).</summary>
        public static string DateText(string iso)
        {
            if (!DateTime.TryParseExact(iso, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                        System.Globalization.DateTimeStyles.None, out var d)) return iso;
            return d.ToString(Loc.Code == "en" ? "MM/dd/yyyy" : "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
