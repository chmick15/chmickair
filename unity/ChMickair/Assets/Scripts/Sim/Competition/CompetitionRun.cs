using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

// Une manche de compétition (jalons 6 et 16) : départ commun en l'air (compte à rebours, IA figées), puis vol de tous les
// concurrents. Le joueur est un concurrent comme les autres : son parapente est lu à chaque pas (il est piloté par
// ValleyBootstrap, avant ce pas). Les IA sont pilotées par Competitor. Règles :
//   - Course : balises dans l'ordre (GateCourse) ; le dernier cylindre est l'arrivée. Ceux qui se posent avant l'arrivée
//     sont hors course. Vitesse : même règle, classement au temps (la descente est dans le parcours).
//   - Précision : chacun pose ; la distance au centre du posé est son score. En série (Rounds > 1) : une manche = un départ
//     commun ; le total des manches fait le classement (une manche sans posé compte SeriesPenaltyM).
//   - Distance libre : le plus loin du décollage (à vol d'oiseau) ; le score est fixé au posé (ou à la chute).
//   - Durée (soaring) : le plus longtemps en l'air ; le score est fixé au posé (ou à la chute).
//   - Fin de manche : tous arrivés ou posés, ou durée limite (les retardataires sont classés hors course / à leur score).
// Une manche se lit à un pas de simulation : Step (temps réel) ou Skip (avance rapide, déterministe : mêmes pas, même temps).
namespace ChMickair.Sim
{
    public enum RunPhase { Countdown, Running, Finished }

    /// <summary>Walking (hike & fly) : encore à pied, pas décollé.</summary>
    public enum StandingStatus { Finished, Landed, Flying, Dnf, Walking }

    /// <summary>Un concurrent (joueur ou IA) pendant la manche.</summary>
    public sealed class Entrant
    {
        public string Name = "";
        public bool IsPlayer;
        public Competitor Ai;
        /// <summary>v34 (multijoueur) : parapente d'un pilote HUMAIN en ligne (local ou distant), simulé par l'appelant (la manche
        /// en ligne), lu à chaque pas comme celui du joueur. Null pour une IA et pour le joueur solo.</summary>
        public Paraglider Glider;
        /// <summary>v34 : pilote humain en ligne (Glider non nul), hors du joueur solo.</summary>
        public bool IsHuman => Glider != null;
        /// <summary>v34 : tours de circuit terminés (slalom).</summary>
        public int LapsDone;
        /// <summary>v34 : plus grande altitude atteinte en vol (m) ; gain d'altitude = MaxY - départ.</summary>
        public float MaxY;
        /// <summary>Course : avancement dans les balises.</summary>
        public GateCourse Course;
        public bool Finished;
        /// <summary>Temps d'arrivée (s depuis le départ), NaN avant l'arrivée.</summary>
        public double FinishS = double.NaN;
        /// <summary>Fin de vol (posé, chute, arbre) : le concurrent ne vole plus.</summary>
        public bool Ended;
        public bool Landed;
        /// <summary>Précision : distance du centre au posé (m), NaN avant le posé.</summary>
        public float DistanceM = float.NaN;
        /// <summary>Précision : distance actuelle à la cible (m) tant qu'il vole.</summary>
        public float LiveDistanceM = float.NaN;
        /// <summary>Course : distance à la prochaine balise (m), NaN si arrivé.</summary>
        public float DistNextM = float.NaN;
        /// <summary>Distance : plus grande distance du décollage (m), à vol d'oiseau.</summary>
        public float MaxDistM;
        /// <summary>Durée : temps passé en l'air (s).</summary>
        public double AirTimeS;
        /// <summary>Le joueur a volé pendant la manche (en vol au moins une fois) : sa fin de vol ne compte qu'alors, pour qu'un
        /// état résiduel du parapente au départ ne le termine pas d'emblée.</summary>
        public bool Flown;
        /// <summary>v30 (hike & fly) : temps de marche (s) avant le décollage. Pour une IA, il est ajouté à son temps d'arrivée
        /// (elle marche puis vole ; son vol est simulé depuis le décollage). Pour le joueur, le chronomètre le compte déjà.</summary>
        public double WalkS;
        /// <summary>Hike & fly : instants (s de manche, marche comprise) où l'IA a franchi chaque balise et où son vol s'est arrêté.
        /// Son vol est simulé dès le départ, mais le classement en direct ne le montre qu'à ces instants (ShownStanding).</summary>
        public readonly List<double> ShownGateS = new List<double>();
        public double ShownEndS = double.PositiveInfinity;
        /// <summary>v30 (hike & fly) : le joueur est arrivé à pied au décollage (vrai pour une IA, qui marche « hors écran »).</summary>
        public bool Walked;
        /// <summary>Précision en série : score de chaque manche jouée (m ; pénalité si pas posé).</summary>
        public readonly List<float> RoundM = new List<float>();
        /// <summary>Précision en série : posé (vrai) ou non, pour chaque manche jouée.</summary>
        public readonly List<bool> RoundLanded = new List<bool>();
        /// <summary>Position du pilote (repère de la simulation), pour la carte et la 3D.</summary>
        public Vector3 Position;
        /// <summary>Posé d'arrivée : l'IA a rejoint le terrain, elle y perd sa hauteur puis se pose.</summary>
        public bool OverFinish;
        public int GatesPassed => Course == null ? 0 : Course.Passed;
        /// <summary>v34 : portes franchies depuis le départ, tours compris (classement en vol d'un slalom multi-tours).</summary>
        public int GatesTotal => Course == null ? 0 : LapsDone * Course.Gates.Count + Course.Passed;
        /// <summary>Précision en série : total des manches jouées (pénalité comprise).</summary>
        public float SeriesTotalM { get { float t = 0f; foreach (var r in RoundM) t += r; return t; } }
    }

    /// <summary>Une ligne du classement.</summary>
    public readonly struct Standing
    {
        public readonly int Rank;
        public readonly Entrant Entrant;
        public readonly StandingStatus Status;
        /// <summary>Course, arrivé : temps (s). Précision : distance (m) du posé, en vol : distance actuelle ; série : total.
        /// Distance : plus grande distance (m). Durée : temps en l'air (s). Sinon NaN.</summary>
        public readonly double Value;

        public Standing(int rank, Entrant e, StandingStatus status, double value)
        {
            Rank = rank; Entrant = e; Status = status; Value = value;
        }
    }

    public sealed class CompetitionRun
    {
        /// <summary>Durée du compte à rebours avant le départ (s) : les IA restent figées.</summary>
        public const float CountdownS = 5f;
        /// <summary>Espacement latéral et en arrière des concurrents au départ (m).</summary>
        public const float StartSpacingM = 25f;
        /// <summary>Précision : rayon (3D, m) de la physique complète des IA autour de la cible, mesuré : à 250 m, le posé en
        /// physique complète réussit avec certaines voiles (12 à 18 m) et échoue avec d'autres (FALL_VERTICAL). Non activé
        /// par défaut : les IA de précision restent en polaire (voir docs/fr/jalon-06-competitions.md, limites).</summary>
        public const float PrecisionFullRadiusProbeM = 250f;

        public readonly CompetitionKind Kind;
        public readonly CourseSpec Course;
        public readonly FlightWorld World;
        public readonly List<Entrant> Entrants = new List<Entrant>();
        /// <summary>Distance du joueur en dessous de laquelle les IA volent en physique complète (m), hors précision.</summary>
        public float FullRadiusM = Competitor.FullRadiusM;
        /// <summary>Précision : rayon de la physique complète autour de la cible (m) ; 0 = polaire seule (défaut).</summary>
        public float PrecisionFullRadiusM = 0f;
        /// <summary>Durée limite d'une manche (s), après le départ.</summary>
        public float TimeLimitS = 600f;
        /// <summary>Nombre de manches (précision en série) ; 1 pour les autres formats.</summary>
        public readonly int Rounds;

        /// <summary>Vrai si le joueur concourt (concurrent 0).</summary>
        public bool HasPlayer => Entrants.Count > 0 && Entrants[0].IsPlayer;

        public RunPhase Phase { get; private set; } = RunPhase.Countdown;
        /// <summary>Manche en cours (1 à Rounds). Change au départ de chaque nouvelle manche (le joueur doit être replacé).</summary>
        public int Round { get; private set; } = 1;
        /// <summary>Temps restant avant le départ (s).</summary>
        public float CountdownLeftS { get; private set; } = CountdownS;
        /// <summary>Temps écoulé depuis le départ de la manche (s).</summary>
        public double RaceS { get; private set; }
        /// <summary>Dernier temps de l'air passé à Step (s) : Skip continue depuis là.</summary>
        public double LastTimeS { get; private set; }

        /// <summary>v34 : ajoute un pilote humain en ligne (parapente simulé par l'appelant). Il n'est pas « le joueur » : le
        /// parapente est lu dans Entrant.Glider à chaque pas. À appeler avant Begin ; renvoie l'entrant.</summary>
        public Entrant AddHuman(string name, Paraglider glider, int index = -1)
        {
            var e = NewEntrant(name, false, null);
            e.Glider = glider ?? throw new ArgumentNullException(nameof(glider));
            if (index < 0 || index > Entrants.Count) Entrants.Add(e); else Entrants.Insert(index, e);
            return e;
        }

        /// <summary>v34 : le pilote revient (reconnexion) : son parapente reprend la place de l'IA qui l'a remplacé.</summary>
        public void ReplaceAiByHuman(Entrant e, Paraglider glider)
        {
            e.Glider = glider;
            e.Ai = null;
        }

        /// <summary>v34 : un pilote humain lâché (déconnexion) devient une IA à sa position ; `ai` est déjà placée par l'appelant.</summary>
        public void ReplaceHumanByAi(Entrant e, Competitor ai)
        {
            e.Ai = ai;
            e.Glider = null;
        }

        public CompetitionRun(CompetitionKind kind, CourseSpec course, FlightWorld world, IList<AiEntry> roster, string playerName, int rounds = 1)
        {
            Kind = kind;
            Course = course ?? throw new ArgumentNullException(nameof(course));
            World = world ?? throw new ArgumentNullException(nameof(world));
            Rounds = Math.Max(1, rounds);
            // Le joueur est le concurrent 0 ; sans nom (playerName null), la manche ne compte que les IA.
            if (playerName != null) Entrants.Add(NewEntrant(playerName, true, null));
            for (int i = 0; i < roster.Count; i++)
            {
                var a = roster[i];
                var e = NewEntrant(a.Name, false, new Competitor(a));
                if (Course.HasWalk) e.WalkS = Course.WalkEstimateS * CompetitionCatalog.PaceFactor(a.Level, a.Seed, i);
                Entrants.Add(e);
            }
        }

        Entrant NewEntrant(string name, bool player, Competitor ai)
        {
            var e = new Entrant { Name = name, IsPlayer = player, Ai = ai };
            if (Kind == CompetitionKind.Race) e.Course = new GateCourse(Course.Gates);
            return e;
        }

        /// <summary>Position de départ du concurrent d'indice `slot` dans Entrants (0 au centre, les autres en quinconce).</summary>
        public Vector3 StartPosition(int slot)
        {
            var f = Forward(Course.StartHeadingDeg);
            var right = new Vector3(MathF.Cos(Course.StartHeadingDeg * SimMath.Deg2Rad), 0f, MathF.Sin(Course.StartHeadingDeg * SimMath.Deg2Rad));
            if (slot == 0) return Course.Start;
            float side = slot % 2 == 1 ? 1f : -1f;
            float lateral = side * ((slot + 1) / 2) * StartSpacingM;
            float back = slot % 2 == 1 ? 0f : StartSpacingM * 0.6f;
            return Course.Start + right * lateral - f * back;
        }

        /// <summary>Cap de départ (degrés) : vers la première balise, ou la cible.</summary>
        public float StartHeadingDeg => Course.StartHeadingDeg;

        /// <summary>Point de la précision (3D, sol + 30 m) : l'endroit où la physique complète des IA commence.</summary>
        Vector3 TargetFocus() => new Vector3(Course.TargetX, World.Ground(Course.TargetX, Course.TargetZ) + 30f, Course.TargetZ);

        /// <summary>Forme la manche : chaque IA est posée à son départ, le joueur reste à la place que lui donne l'appelant.
        /// Une nouvelle manche remet tout à zéro (scores de la manche précédente gardés dans RoundM).</summary>
        public void Begin()
        {
            Phase = RunPhase.Countdown;
            CountdownLeftS = CountdownS;
            RaceS = 0.0;
            _walkLengthM = 0f;
            for (int i = 0; i < Entrants.Count; i++)
            {
                var e = Entrants[i];
                e.Finished = false;
                e.FinishS = double.NaN;
                e.ShownGateS.Clear();
                e.ShownEndS = double.PositiveInfinity;
                e.Ended = false;
                e.Landed = false;
                e.DistanceM = float.NaN;
                e.LiveDistanceM = float.NaN;
                e.DistNextM = float.NaN;
                e.MaxDistM = 0f;
                e.AirTimeS = 0.0;
                e.LapsDone = 0;
                e.OverFinish = false;
                e.MaxY = Course.Start.Y;
                e.Flown = false;
                e.Walked = !Course.HasWalk || !e.IsPlayer;
                if (Kind == CompetitionKind.Race) e.Course = new GateCourse(Course.Gates);
                var pos = StartPosition(i);
                e.Position = pos;
                if (e.Ai != null) e.Ai.Place(pos, Course.StartHeadingDeg);
            }
        }

        /// <summary>Un pas (dt en s). `timeS` = temps de l'air (Weather.TimeS). `player` = parapente du joueur (null si
        /// absent) ; `focus` = position du joueur pour la physique complète des IA (sinon, la dernière position connue).</summary>
        public void Step(float dt, double timeS, Paraglider player, Vector3 focus)
        {
            LastTimeS = timeS;
            if (Phase == RunPhase.Finished) return;
            if (Phase == RunPhase.Countdown)
            {
                CountdownLeftS -= dt;
                if (CountdownLeftS <= 0f) { CountdownLeftS = 0f; Phase = RunPhase.Running; }
                return;
            }
            RaceS += dt;
            if (HasPlayer)
            {
                // Sans parapente (le joueur n'a pas décollé, ou la manche avance sans lui), il ne vole pas : il est hors vol.
                var pe = Entrants[0];
                if (player != null)
                {
                    pe.Position = player.PilotWorldPosition();
                    if (TaskRules.Flying(player)) pe.Flown = true;
                    // Hike & fly : voler sans être arrivé à pied au décollage désigné, c'est hors course.
                    if (Course.HasWalk && TaskRules.Flying(player) && !pe.Walked) pe.Ended = true;
                    if (pe.Flown)
                    {
                        pe.Ended = pe.Ended || TaskRules.Ended(player);
                        pe.Landed = pe.Landed || player.CurrentState == Paraglider.State.Landed;
                    }
                }
                else if (!Course.HasWalk) pe.Ended = true;   // hike & fly : le joueur marche d'abord, il reste dans la manche
            }
            for (int i = 0; i < Entrants.Count; i++)
            {
                var h = Entrants[i];
                if (h.Glider == null || h.Ended) continue;
                var g = h.Glider;
                h.Position = g.PilotWorldPosition();
                if (TaskRules.Flying(g)) h.Flown = true;
                if (h.Flown)
                {
                    h.Ended = TaskRules.Ended(g);
                    h.Landed = g.CurrentState == Paraglider.State.Landed;
                }
            }
            for (int i = 0; i < Entrants.Count; i++)
            {
                if (Entrants[i].IsPlayer || Entrants[i].Glider != null) continue;
                var e = Entrants[i];
                if (e.Ended) continue;
                var (tx, tz, landing) = Target(e);
                // Précision : physique complète près de la cible seulement ; autres formats : près du joueur.
                bool precision = Kind == CompetitionKind.Precision;
                float radius = precision ? PrecisionFullRadiusM : FullRadiusM;
                // Hike & fly : le vol d'une IA est simulé en avance et ne se voit pas : polaire seule. Près du joueur, la physique complète en
                // laissait une debout au sol sans fin de vol, et la manche ne finissait qu'à la durée limite.
                if (e.WalkS > 0.0) radius = 0f;
                var fx = precision ? TargetFocus() : focus;
                e.Ai.Step(dt, (float)timeS, World, fx, tx, tz, World.Ground(tx, tz), landing, radius, Course.CeilingM);
                e.Position = e.Ai.Position;
                e.Ended = e.Ai.Ended;
                e.Landed = e.Ai.Landed;
            }
            foreach (var e in Entrants) UpdateProgress(e, player, dt);
            if (Course.HasWalk) NoteShownTimes();
            if (Done() || RaceS >= TimeLimitS) EndRound();
        }

        /// <summary>Avance rapide : `maxSteps` pas au plus (dt fixe), jusqu'à `stop()`, la fin de manche ou un changement de
        /// manche. Pas de temps : LastTimeS + dt, comme en temps réel (le résultat ne dépend pas du découpage en images).
        /// `focus` = position du joueur (LOD des IA, comme Step). Renvoie le nombre de pas faits.</summary>
        public int Skip(float dt, Vector3 focus, Func<bool> stop, int maxSteps)
        {
            int n = 0;
            int round0 = Round;
            while (n < maxSteps && Phase != RunPhase.Finished && Round == round0 && (stop == null || !stop()))
            {
                Step(dt, LastTimeS + dt, null, focus);
                n++;
            }
            return n;
        }

        /// <summary>Fin de manche : scores fixés (précision et séries : pénalité si pas posé ; la manche suivante part
        /// tout de suite, avec son compte à rebours), ou fin de la compétition.</summary>
        void EndRound()
        {
            if (Kind == CompetitionKind.Altitude)
                foreach (var e in Entrants) e.RoundM.Add(AltitudeGain(e));
            if (Kind == CompetitionKind.Precision)
                foreach (var e in Entrants)
                {
                    bool landed = e.Ended && e.Landed && !float.IsNaN(e.DistanceM);
                    e.RoundM.Add(landed ? e.DistanceM : CompetitionCatalog.SeriesPenaltyM);
                    e.RoundLanded.Add(landed);
                }
            if (Round < Rounds)
            {
                Round++;
                Begin();
                return;
            }
            // Fin de la compétition : ce qui vole encore est arrêté là (son score est celui du moment).
            foreach (var e in Entrants) e.Ended = true;
            Phase = RunPhase.Finished;
        }

        /// <summary>v34 : gain d'altitude d'un concurrent (m, arrondi à 0,1) : plus haut atteint moins l'altitude de départ.</summary>
        public float AltitudeGain(Entrant e) => MathF.Round((e.MaxY - Course.Start.Y) * 10f) / 10f;

        /// <summary>v30 (hike & fly) : un pas à pied du joueur (dt en s, position du marcheur). La manche avance comme en vol
        /// (les IA volent, le compte à rebours tourne) ; le joueur est arrivé au décollage désigné dans son rayon. Sans
        /// marche (course classique), c'est un pas de Step sans parapente.</summary>
        public void StepWalk(float dt, double timeS, Vector3 walker, Vector3 focus)
        {
            if (Course.HasWalk && HasPlayer)
            {
                var pe = Entrants[0];
                pe.Position = walker;
                _walkLengthM = Math.Max(_walkLengthM, WalkLeftM(pe));
                if (Phase == RunPhase.Running && !pe.Walked && TaskRules.Horizontal(walker.X, walker.Z, Course.WalkX, Course.WalkZ) <= Course.WalkRadiusM)
                    pe.Walked = true;
            }
            Step(dt, timeS, null, focus);
        }

        /// <summary>Point visé par un concurrent : balise suivante (course, transit) ; arrivée une fois la course finie ;
        /// cible du posé (précision) ; point lointain (distance) ; décollage (durée, en transit autour de la crête).</summary>
        public (float, float, bool) Target(Entrant e)
        {
            if (Kind == CompetitionKind.Precision) return (Course.TargetX, Course.TargetZ, true);
            if (Kind == CompetitionKind.Distance || Kind == CompetitionKind.Endurance || Kind == CompetitionKind.Altitude) return (Course.TargetX, Course.TargetZ, false);
            if (e.Finished || e.Course.Completed)
            {
                var last = Course.Gates[Course.Gates.Count - 1];
                return (last.X, last.Z, true);
            }
            var g = e.Course.Next.Value;
            // Posé d'arrivée : d'abord en transit jusqu'au terrain, l'approche ensuite. En approche dès l'envol, une IA trop haute perdait sa
            // hauteur en spirale contre la pente du décollage et la touchait en 15 à 20 s.
            return (g.X, g.Z, LandingLeg(e) && e.OverFinish);
        }

        /// <summary>Distance (m) au centre du terrain d'arrivée où une IA commence son approche.</summary>
        public const float FinishApproachM = 60f;

        /// <summary>Vrai si la prochaine balise est le posé d'arrivée.</summary>
        bool LandingLeg(Entrant e) => Course.LandToFinish && e.Course.Passed == e.Course.Gates.Count - 1;

        /// <summary>Vrai une fois les pieds au sol après le vol, voile tuée (le chronomètre n'attend pas que la voile soit à plat).</summary>
        static bool TouchedDown(Entrant e, Paraglider player)
        {
            var pg = e.IsPlayer ? player : e.Glider;
            if (pg == null) return e.Ended && e.Landed;
            return e.Flown && (pg.CurrentState == Paraglider.State.Settling || pg.CurrentState == Paraglider.State.Landed);
        }

        void UpdateProgress(Entrant e, Paraglider player, float dt)
        {
            bool flying = !e.Ended && (e.Glider != null ? TaskRules.Flying(e.Glider) : (!e.IsPlayer || (player != null && TaskRules.Flying(player))));
            var p = e.Position;
            switch (Kind)
            {
                case CompetitionKind.Race:
                    if (!e.OverFinish && flying && !e.Finished && !e.Course.Completed && LandingLeg(e)
                        && TaskRules.Horizontal(p.X, p.Z, e.Course.Next.Value.X, e.Course.Next.Value.Z) < FinishApproachM) e.OverFinish = true;
                    if (!e.Finished && !e.Course.Completed && (LandingLeg(e) ? TouchedDown(e, player) : flying) && e.Course.Update(p.X, p.Z) && e.Course.Completed)
                    {
                        if (e.LapsDone + 1 < Course.Laps)
                        {
                            // v34 : slalom multi-tours : le compteur de portes repart de zéro, le chrono continue.
                            e.LapsDone++;
                            e.Course = new GateCourse(Course.Gates);
                        }
                        else
                        {
                            e.Finished = true;
                            e.FinishS = RaceS + (e.IsPlayer ? 0.0 : e.WalkS);   // une IA a marché avant de voler
                        }
                    }
                    e.DistNextM = e.Finished || e.Course.Completed ? 0f
                        : TaskRules.Horizontal(p.X, p.Z, e.Course.Next.Value.X, e.Course.Next.Value.Z);
                    break;
                case CompetitionKind.Precision:
                {
                    float d = TaskRules.Horizontal(p.X, p.Z, Course.TargetX, Course.TargetZ);
                    if (e.Ended && e.Landed && float.IsNaN(e.DistanceM)) e.DistanceM = d;
                    e.LiveDistanceM = flying ? d : float.NaN;
                    break;
                }
                case CompetitionKind.Distance:
                    if (flying) e.MaxDistM = Math.Max(e.MaxDistM, TaskRules.Horizontal(p.X, p.Z, Course.Start.X, Course.Start.Z));
                    break;
                case CompetitionKind.Endurance:
                    if (flying) e.AirTimeS += dt;
                    break;
                case CompetitionKind.Altitude:
                    if (flying) e.MaxY = Math.Max(e.MaxY, p.Y);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Hike & fly : classement en direct (recette du 24/12/2026). Une IA « marche hors écran » : son vol est simulé dès le départ et sa
        // marche s'ajoute à son temps. Le classement affichait donc son heure d'arrivée dès les premières minutes. Il suit maintenant son
        // horaire : à pied, puis en vol, puis arrivée (ou hors course) à l'heure dite. Le résultat final ne change pas.
        // ------------------------------------------------------------------

        /// <summary>Longueur de la marche du joueur, à vol d'oiseau (m) : sert à placer les IA qui marchent.</summary>
        float _walkLengthM;

        float WalkLeftM(Entrant e) => TaskRules.Horizontal(e.Position.X, e.Position.Z, Course.WalkX, Course.WalkZ);

        void NoteShownTimes()
        {
            foreach (var e in Entrants)
            {
                if (e.WalkS <= 0.0) continue;
                while (e.ShownGateS.Count < e.GatesTotal) e.ShownGateS.Add(RaceS + e.WalkS);
                if (e.Ended && double.IsPositiveInfinity(e.ShownEndS)) e.ShownEndS = RaceS + e.WalkS;
            }
        }

        /// <summary>Vrai tant que l'horaire d'une IA de hike & fly n'est pas écoulé : elle n'est pas encore à l'endroit où son vol simulé
        /// l'a menée (sa voile et son repère sur la carte ne se montrent pas).</summary>
        public bool AheadOfSchedule(Entrant e) =>
            Course.HasWalk && e.WalkS > 0.0 && Phase != RunPhase.Finished && !(RaceS >= e.FinishS || RaceS >= e.ShownEndS);

        /// <summary>Balises à montrer dans le classement en direct.</summary>
        public int ShownGates(Entrant e)
        {
            if (!AheadOfSchedule(e)) return e.GatesTotal;
            int n = 0;
            foreach (double t in e.ShownGateS) if (t <= RaceS) n++;
            return n;
        }

        /// <summary>Clé de tri d'un concurrent encore à pied : derrière tous ceux qui volent, le plus près du décollage d'abord.</summary>
        const double WalkingKey = 1e5;

        /// <summary>Ligne d'une IA dont l'horaire n'est pas écoulé : à pied, ou en vol vers sa prochaine balise.</summary>
        Keyed ShownStanding(int i, Entrant e)
        {
            if (RaceS < e.WalkS)
                return Key(i, e, StandingStatus.Walking, 1, WalkingKey + _walkLengthM * (1.0 - RaceS / e.WalkS), double.NaN);
            int n = ShownGates(e);
            double from = n == 0 ? e.WalkS : e.ShownGateS[n - 1];
            double to = n < e.ShownGateS.Count ? e.ShownGateS[n] : e.ShownEndS;
            double part = double.IsInfinity(to) || to <= from ? 0.0 : (RaceS - from) / (to - from);
            var g = Course.Gates[Math.Min(n, Course.Gates.Count - 1)];
            var p = n == 0 ? (X: Course.WalkX, Z: Course.WalkZ) : (X: Course.Gates[n - 1].X, Z: Course.Gates[n - 1].Z);
            double leg = TaskRules.Horizontal(p.X, p.Z, g.X, g.Z);
            return Key(i, e, StandingStatus.Flying, 1, -n * 1e6 + leg * (1.0 - part), double.NaN);
        }

        bool Done()
        {
            if (Kind == CompetitionKind.Race) return Entrants.All(e => e.Finished || e.Ended);
            return Entrants.All(e => e.Ended);
        }

        /// <summary>Classement courant (en direct pendant la manche, définitif une fois la compétition finie).</summary>
        public List<Standing> Ranking()
        {
            var list = new List<Standing>(Entrants.Count);
            RankingInto(list);
            return list;
        }

        /// <summary>Une ligne en cours de classement (v27) : clés de tri et valeur, avant le rang.</summary>
        struct Keyed
        {
            public int Idx;
            public Entrant E;
            public StandingStatus St;
            public int K0;
            public double K1;
            public double Value;
        }

        /// <summary>Tampon du classement (v27) : réutilisé à chaque appel, sans allocation ni LINQ.</summary>
        readonly List<Keyed> _keyed = new List<Keyed>();

        static Keyed Key(int idx, Entrant e, StandingStatus st, int k0, double k1, double value) =>
            new Keyed { Idx = idx, E = e, St = st, K0 = k0, K1 = k1, Value = value };

        /// <summary>Remplit `dest` (vidée d'abord) avec le classement courant. Même ordre que l'ancien tri LINQ (rang de la clé,
        /// puis clé 1 avec NaN en tête, puis indice d'entrant) ; l'affichage s'en sert sans recréer la liste (v27).</summary>
        public void RankingInto(List<Standing> dest)
        {
            bool series = Kind == CompetitionKind.Precision && Rounds > 1 && Phase == RunPhase.Finished;
            var keyed = _keyed;
            keyed.Clear();
            for (int i = 0; i < Entrants.Count; i++)
            {
                var e = Entrants[i];
                switch (Kind)
                {
                    case CompetitionKind.Race:
                        if (AheadOfSchedule(e)) keyed.Add(ShownStanding(i, e));
                        else if (e.Finished) keyed.Add(Key(i, e, StandingStatus.Finished, 0, e.FinishS, e.FinishS));
                        else if (e.Ended || Phase == RunPhase.Finished) keyed.Add(Key(i, e, StandingStatus.Dnf, 2, -e.GatesTotal * 1e6 + e.DistNextM, double.NaN));
                        else if (Course.HasWalk && e.IsPlayer && !e.Flown) keyed.Add(Key(i, e, StandingStatus.Walking, 1, WalkingKey + WalkLeftM(e), double.NaN));
                        else keyed.Add(Key(i, e, StandingStatus.Flying, 1, -e.GatesTotal * 1e6 + e.DistNextM, double.NaN));
                        break;
                    case CompetitionKind.Precision:
                        if (series)
                        {
                            bool all = e.RoundLanded.Count == Rounds && e.RoundLanded.All(l => l);
                            double total = e.SeriesTotalM;
                            keyed.Add(Key(i, e, all ? StandingStatus.Landed : StandingStatus.Dnf, 0, total, total));
                        }
                        else if (e.Ended && e.Landed) keyed.Add(Key(i, e, StandingStatus.Landed, 0, e.DistanceM, e.DistanceM));
                        else if (e.Ended || Phase == RunPhase.Finished) keyed.Add(Key(i, e, StandingStatus.Dnf, 2, 0.0, double.NaN));
                        else keyed.Add(Key(i, e, StandingStatus.Flying, 1, e.LiveDistanceM, e.LiveDistanceM));
                        break;
                    case CompetitionKind.Distance:
                        keyed.Add(Key(i, e, e.Ended ? (e.Landed ? StandingStatus.Landed : StandingStatus.Dnf) : StandingStatus.Flying,
                                      0, -e.MaxDistM, e.MaxDistM));
                        break;
                    case CompetitionKind.Altitude:
                        keyed.Add(Key(i, e, e.Ended ? (e.Landed ? StandingStatus.Landed : StandingStatus.Dnf) : StandingStatus.Flying,
                                      0, -AltitudeGain(e), AltitudeGain(e)));
                        break;
                    default:   // durée
                        keyed.Add(Key(i, e, e.Ended ? (e.Landed ? StandingStatus.Landed : StandingStatus.Dnf) : StandingStatus.Flying,
                                      0, -e.AirTimeS, e.AirTimeS));
                        break;
                }
            }
            // Tri par insertion (quelques concurrents) : ordre total (l'indice départage), donc résultat identique à OrderBy.
            for (int i = 1; i < keyed.Count; i++)
            {
                var cur = keyed[i];
                int j = i - 1;
                while (j >= 0 && KeyBefore(cur, keyed[j])) { keyed[j + 1] = keyed[j]; j--; }
                keyed[j + 1] = cur;
            }
            dest.Clear();
            for (int r = 0; r < keyed.Count; r++)
            {
                var k = keyed[r];
                double value = k.Value;
                if (Kind == CompetitionKind.Race && k.St != StandingStatus.Finished) value = double.NaN;
                if (Kind == CompetitionKind.Precision && !series && k.St == StandingStatus.Dnf) value = double.NaN;
                dest.Add(new Standing(r + 1, k.E, k.St, value));
            }
        }

        /// <summary>Ordre de tri : clé 0, puis clé 1 (NaN avant les nombres, comme Comparer&lt;double&gt;), puis indice.</summary>
        static bool KeyBefore(Keyed a, Keyed b)
        {
            if (a.K0 != b.K0) return a.K0 < b.K0;
            int c = CompareKey(a.K1, b.K1);
            if (c != 0) return c < 0;
            return a.Idx < b.Idx;
        }

        static int CompareKey(double a, double b)
        {
            bool na = double.IsNaN(a), nb = double.IsNaN(b);
            if (na || nb) return na == nb ? 0 : na ? -1 : 1;
            return a < b ? -1 : a > b ? 1 : 0;
        }

        /// <summary>Rang payé du joueur (V33-VALIDATION), 0 s'il n'est pas classé : course, il faut être arrivé ; précision, posé
        /// (en série : posé à chaque manche) ; distance et durée, posé sans accident. Hors course (accident, posé avant l'arrivée,
        /// manche sans posé) : rien. Avant, la distance, la durée et la série payaient le dernier rang même hors course.</summary>
        public int ClassedPlayerRank()
        {
            foreach (var s in Ranking())
            {
                if (!s.Entrant.IsPlayer) continue;
                switch (Kind)
                {
                    case CompetitionKind.Race: return s.Status == StandingStatus.Finished ? s.Rank : 0;
                    case CompetitionKind.Precision:
                        if (Rounds > 1 && Phase != RunPhase.Finished) return 0;
                        return s.Status == StandingStatus.Landed ? s.Rank : 0;
                    default: return s.Status == StandingStatus.Dnf ? 0 : s.Rank;
                }
            }
            return 0;
        }

        /// <summary>Rang du joueur (1 = premier), 0 si absent.</summary>
        public int PlayerRank()
        {
            foreach (var s in Ranking()) if (s.Entrant.IsPlayer) return s.Rank;
            return 0;
        }

        static Vector3 Forward(float headingDeg)
        {
            float h = headingDeg * SimMath.Deg2Rad;
            return new Vector3(MathF.Sin(h), 0f, -MathF.Cos(h));
        }
    }
}
