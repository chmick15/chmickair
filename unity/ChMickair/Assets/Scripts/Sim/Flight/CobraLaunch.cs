using System;
using System.Numerics;

// Décollage en cobra (v29, retour client : « je peux décoller en cobra si les conditions le permettent »). Pure (sans Unity).
//
// Technique de gonflage face à la voile, par vent moyen à fort. Le pilote fait face à la voile étalée devant lui, le vent
// vient de son dos (il arrive sur le bord d'attaque de la voile). Puis :
//   1. Arc : il tire un frein d'un côté (Q ou D) ; l'aile se lève de ce côté, en arc, jusqu'au-dessus de la tête ;
//   2. Recentrage : il relâche le frein ; le vent recentre l'aile au-dessus de lui ;
//   3. Demi-tour : quand la voile est centrée et haute, il tourne (Z) : il se retourne dessous, face au vent ;
//   4. Course : la voile est alors dans la posture de décollage classique (dos voile, vent de face) : il court (Gonflage
//      existant, Paraglider) et décolle presque sur place.
// Échecs possibles, un seul motif : frein tenu trop longtemps (la voile bascule), frein relâché trop tôt (arc trop court),
// demi-tour avant le recentrage (la voile tombe devant), recentrage impossible (vent trop faible), vent tombé.
// Toutes les valeurs sont [E] (réglées pour le jeu, aucune source chiffrée publiée) : le dossier § 15.18 les justifie.
namespace ChMickair.Sim
{
    /// <summary>Verdict au sol : le cobra est-il possible avec le vent et le cap du pilote ?</summary>
    public enum CobraVerdict { Ok, WindWeak, WindStrong, NotBack }

    /// <summary>Étapes du cobra. Ready : voile étalée, en attente d'un frein tiré ; Done : demi-tour fini (le gonflage
    /// normal prend le relais) ; Failed : voile retombée (motif dans Fail).</summary>
    public enum CobraPhase { Ready, Arc, Centre, Turn, Done, Failed }

    /// <summary>Motif d'échec du cobra (un seul par tentative).</summary>
    public enum CobraFail { None, ArcTooShort, Overshoot, Early, Uncentred, WindLost }

    public sealed class CobraLaunch
    {
        /// <summary>Vent minimum (m/s, 18 km/h) venant du dos du pilote. Retour client : « environ 15-30 km/h ». Dans le modèle,
        /// à 15 km/h (4,2 m/s) la voile ne décolle pas après le demi-tour, même freins tenus (dossier § 15.18) : seuil relevé.</summary>
        public const float MinWindMs = 5f;
        /// <summary>Hauteur (m) où le vent est lu : celle de la voile qui se lève, pas celle des chaussures. Au ras du sol le
        /// gradient ne laisse que 15 % du vent : le cobra était refusé partout (recette du 23/12/2026).</summary>
        public const float WindHeightM = 7f;
        /// <summary>Vent maximum (m/s, 30 km/h) : au-delà, la voile monte trop vite pour se recentrer en sécurité.</summary>
        public const float MaxWindMs = 8.3f;
        /// <summary>Écart maximum (°) entre le vent et le dos du pilote.</summary>
        public const float BackDeg = 30f;
        /// <summary>Écart (course de frein, 0..1) entre les deux freins à partir duquel un frein est « tiré ».</summary>
        public const float BrakeOn = 0.2f;
        /// <summary>Inclinaison maximale (rad, ≈ 29°) de l'aile levée d'un côté, au plein arc.</summary>
        public const float ArcRoll = 0.5f;
        /// <summary>Levée minimale (0..1, 1 = au-dessus de la tête) avant de relâcher le frein.</summary>
        public const float ArcMin = 0.6f;
        /// <summary>Levée (0..1) à partir de laquelle le demi-tour est permis (voile presque au-dessus de la tête).</summary>
        public const float OverheadMin = 0.95f;
        /// <summary>Temps (s) de frein tenu une fois l'aile au-dessus de la tête, au-delà duquel elle bascule.</summary>
        public const float OvershootS = 1f;
        /// <summary>Temps maximum (s) pour se recentrer après avoir relâché le frein.</summary>
        public const float CentreMaxS = 3f;
        /// <summary>Écart (rad) sous lequel l'aile est centrée (prête au demi-tour).</summary>
        public const float CentredRad = 0.12f;
        /// <summary>Durée (s) du demi-tour sous la voile.</summary>
        public const float TurnS = 1.2f;
        /// <summary>Levée par seconde à 6 m/s de vent (ramenée au vent réel : 0,5 à 1,4 fois cette valeur).</summary>
        public const float LiftRateAt6 = 0.7f;
        /// <summary>Vent (m/s) sous lequel le cobra échoue (le vent est tombé pendant l'arc ou le recentrage).</summary>
        public const float WindLostMs = MinWindMs - 1f;

        /// <summary>Verdict à partir du vent et de l'écart au dos du pilote (vent qui arrive sur la voile, de dos).</summary>
        /// <param name="wind">Vent (m/s, repère du simulateur).</param>
        /// <param name="back">Direction du regard du pilote (vers la voile), horizontale et unitaire.</param>
        public static CobraVerdict Evaluate(Vector3 wind, Vector3 back, out float headMs, out float offDeg)
        {
            var w = new Vector3(wind.X, 0f, wind.Z);
            float speed = w.Length();
            // Le vent « de dos » : composante du vent dans le sens du regard (il pousse le pilote vers sa voile).
            headMs = Vector3.Dot(w, back);
            if (speed < 0.5f) { offDeg = 180f; return CobraVerdict.WindWeak; }
            float c = SimMath.Clamp(headMs / speed, -1f, 1f);
            offDeg = MathF.Acos(c) * SimMath.Rad2Deg;
            return Check(headMs, offDeg);
        }

        /// <summary>Verdict à partir de la composante de vent de dos (m/s) et de son écart (°).</summary>
        public static CobraVerdict Check(float headMs, float offDeg)
        {
            if (offDeg > BackDeg) return CobraVerdict.NotBack;
            if (headMs < MinWindMs) return CobraVerdict.WindWeak;
            if (headMs > MaxWindMs) return CobraVerdict.WindStrong;
            return CobraVerdict.Ok;
        }

        public CobraPhase Phase { get; private set; } = CobraPhase.Ready;
        public CobraFail Fail { get; private set; } = CobraFail.None;
        /// <summary>Côté de l'aile levée : −1 gauche, +1 droite (0 au départ).</summary>
        public int Side { get; private set; }
        /// <summary>Levée de la voile (0 = posée, 1 = au-dessus de la tête).</summary>
        public float Lift { get; private set; }
        /// <summary>Inclinaison de l'aile (rad, signe = côté levé).</summary>
        public float Roll { get; private set; }
        /// <summary>Avancement du demi-tour (0..1).</summary>
        public float Turn { get; private set; }

        float _t;
        float _over;
        bool _turnHeld;

        /// <summary>Remet le cobra à son départ : voile posée, en attente d'un frein tiré.</summary>
        public void Reset()
        {
            Phase = CobraPhase.Ready;
            Fail = CobraFail.None;
            Side = 0;
            Lift = 0f;
            Roll = 0f;
            Turn = 0f;
            _t = 0f;
            _over = 0f;
            _turnHeld = false;
        }

        /// <summary>Un pas de simulation. brakeLeft / brakeRight : freins réels (0..1) ; headMs : vent de dos (m/s) ;
        /// turnHeld : touche de demi-tour (Z) tenue (le demi-tour part sur l'appui, pas sur le maintien).</summary>
        public void Step(float dt, float brakeLeft, float brakeRight, float headMs, bool turnHeld)
        {
            bool turnPressed = turnHeld && !_turnHeld;
            _turnHeld = turnHeld;
            if (Phase == CobraPhase.Done || Phase == CobraPhase.Failed) return;

            float diff = brakeRight - brakeLeft;
            bool pulled = MathF.Abs(diff) >= BrakeOn;
            int side = diff >= 0f ? 1 : -1;
            // Vitesse de levée et de recentrage proportionnelles au vent (0,5 à 1,4 fois la valeur à 6 m/s).
            float wind = SimMath.Clamp(headMs / 6f, 0.5f, 1.4f);

            switch (Phase)
            {
                case CobraPhase.Ready:
                    if (pulled) { Phase = CobraPhase.Arc; Side = side; }
                    break;

                case CobraPhase.Arc:
                    if (headMs < WindLostMs) { Fail_(CobraFail.WindLost); break; }
                    if (!pulled)
                    {
                        // Frein relâché : l'arc doit être assez haut, sinon la voile retombe.
                        if (Lift < ArcMin) { Fail_(CobraFail.ArcTooShort); break; }
                        Phase = CobraPhase.Centre;
                        _t = 0f;
                        break;
                    }
                    Side = side;
                    Lift = MathF.Min(1f, Lift + LiftRateAt6 * wind * dt);
                    Roll = Side * ArcRoll * Lift;
                    _over = Lift >= 1f ? _over + dt : 0f;
                    if (_over >= OvershootS) Fail_(CobraFail.Overshoot);
                    break;

                case CobraPhase.Centre:
                    if (headMs < WindLostMs) { Fail_(CobraFail.WindLost); break; }
                    if (pulled)
                    {
                        // Frein repris avant le recentrage : on refait l'arc de ce côté.
                        Phase = CobraPhase.Arc;
                        Side = side;
                        _over = 0f;
                        break;
                    }
                    _t += dt;
                    // Le vent continue de monter l'aile et la recentre (1 s à 6 m/s pour l'arc complet).
                    Lift = MoveToward(Lift, 1f, LiftRateAt6 * wind * dt);
                    Roll = MoveToward(Roll, 0f, ArcRoll * wind * dt);
                    if (turnPressed)
                    {
                        // Demi-tour bien trop tôt : la voile est encore inclinée, elle tombe devant le pilote.
                        if (MathF.Abs(Roll) > 2f * CentredRad) { Fail_(CobraFail.Early); break; }
                        if (MathF.Abs(Roll) <= CentredRad && Lift >= OverheadMin) StartTurn();
                    }
                    if (Phase == CobraPhase.Centre && _t >= CentreMaxS && (MathF.Abs(Roll) > CentredRad || Lift < OverheadMin))
                        Fail_(CobraFail.Uncentred);
                    break;

                case CobraPhase.Turn:
                    _t += dt;
                    Turn = MathF.Min(1f, _t / TurnS);
                    Lift = 1f;
                    Roll = 0f;
                    if (_t >= TurnS) Phase = CobraPhase.Done;
                    break;
            }
        }

        void StartTurn()
        {
            Phase = CobraPhase.Turn;
            _t = 0f;
            Turn = 0f;
            Roll = 0f;
        }

        void Fail_(CobraFail f)
        {
            Phase = CobraPhase.Failed;
            Fail = f;
        }

        static float MoveToward(float v, float target, float maxDelta)
        {
            if (v < target) return MathF.Min(v + maxDelta, target);
            return MathF.Max(v - maxDelta, target);
        }
    }
}
