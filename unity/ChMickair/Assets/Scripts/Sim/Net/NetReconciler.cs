using System;
using System.Numerics;

// Réconciliateur : recadre le pilote distant simulé localement sur son dernier instantané
// (socle multijoueur, partie PURE).
//
// Chaque client simule TOUS les pilotes (comme les IA) à partir des commandes reçues ; la
// physique est déterministe à graines égales, mais les arrondis diffèrent d'une plateforme à
// l'autre (x64, ARM, WebGL) et un paquet perdu tient la dernière commande : l'écart s'accumule
// lentement. `decisions-techniques.md` a tranché la stratégie : on ne transmet que les entrées,
// et un instantané toutes les quelques secondes pour se recaler.
//
// Trois cas (testés dans `NetSessionTests`) :
//  - écart < `TolM` : rien (les deux mondes coïncident) ;
//  - écart entre les deux seuils : rattrapage exponentiel (constante `TauS`), pilote et voile
//    décalés du même delta — jamais de saut visible, jamais de dépassement de la cible ;
//  - écart > `HardM` : recalage fort (`NetSnapshot.ApplyHard`, repasse par `StartInFlight`).
//
// Si l'instantané annonce une fin de vol (posé, crash, arbre, secours) alors que le pilote
// vole encore localement, on ne recale pas en vol : on rend `StateMismatch` et la session
// clôt le pilote (l'instantané fait foi — c'est le client du pilote qui sait).
namespace ChMickair.Sim
{
    public enum NetCorrection { None, Soft, Hard, StateMismatch }

    public sealed class NetReconciler
    {
        /// <summary>En dessous de cette distance (m), on ne touche à rien.</summary>
        public const float TolM = 0.75f;
        /// <summary>Au-delà de cette distance (m), recalage fort.</summary>
        public const float HardM = 60f;
        /// <summary>Constante de temps du rattrapage doux (s) : ~95 % de l'écart résorbé en 1,5 s.</summary>
        public const float TauS = 0.5f;
        /// <summary>Écart de cap (°) en dessous duquel on ne touche à rien.</summary>
        public const float TolHeadingDeg = 3f;
        /// <summary>Déplacement maximal par tick pendant le rattrapage (m à 120 Hz) : garde-fou
        // anti-téléportation si un instantané arrive très décalé mais sous `HardM`.</summary>
        public const float MaxNudgeM = 0.05f;
        /// <summary>v34 : âge (s) au-delà duquel un instantané ne tire plus (avec `tick` donné à Correct).</summary>
        public const float MaxAgeS = 0.3f;

        NetSnapshot _target;
        bool _has;

        public bool HasTarget => _has;
        public NetSnapshot Target => _target;

        public void Observe(in NetSnapshot snapshot) { _target = snapshot; _has = true; }

        public void Reset() { _has = false; }

        /// <summary>Un pas de correction sur `pg` (à appeler chaque tick après `pg.Step`). Renvoie ce qui a été fait ce tick.
        // v34 : `tick` (tick de la manche, −1 : pas d'extrapolation) vieillit l'instantané — la cible avance à sa vitesse depuis son
        // tick (au plus 2 s), sinon un instantané de 1 s fait croire à 10 m d'écart. Le déplacement par tick est plafonné APRÈS
        // le facteur exponentiel (avant, le plafond était multiplié par k : le rattrapage était 60 fois plus faible que documenté).</summary>
        public NetCorrection Correct(Paraglider pg, float dt, long tick = -1)
        {
            if (!_has) return NetCorrection.None;
            if (_target.Terminal)
                return pg.CurrentState == _target.State ? NetCorrection.None : NetCorrection.StateMismatch;

            var aimed = _target;
            if (tick >= 0)
            {
                // L'instantané vieillit : on vise sa position extrapolée à sa vitesse, et on cesse de tirer passé MaxAgeS (au-delà,
                // l'extrapolation se trompe plus que la simulation locale : on attend le suivant).
                float age = (tick + 1 - _target.Tick) / 120f;
                if (age > MaxAgeS) return NetCorrection.None;
                if (age > 0f) aimed.Position += _target.Velocity * age;
            }

            float err = aimed.ErrorM(pg);
            if (err > HardM)
            {
                aimed.ApplyHard(pg);
                return NetCorrection.Hard;
            }

            float k = 1f - MathF.Exp(-dt / TauS);
            Vector3 dp = aimed.Position - pg.PilotWorldPosition();   // repère monde, comme l'instantané
            float dpLen = dp.Length();
            Vector3 dv = aimed.Velocity - pg.Pilot.Velocity;
            Vector3 stepP = dp * k;
            if (stepP.Length() > MaxNudgeM) stepP *= MaxNudgeM / stepP.Length();
            Vector3 stepV = dv * k;
            if (stepV.Length() > MaxNudgeM * 4f) stepV *= MaxNudgeM * 4f / stepV.Length();
            // v34 : on ne touche à rien tant que la position est dans la tolérance (la vitesse d'un pilote oscille de ±1 m/s d'un tick à
            // l'autre : la tirer vers un instantané de quelques ticks injectait du bruit, mesuré 0,6 m en 10 s sans aucune perte).
            if (dpLen >= TolM)
                aimed.Nudge(pg, stepP, stepV);

            float dh = SimMath.WrapAngle(aimed.CanopyHeadingDeg - pg.CanopyHeadingDeg) * SimMath.Deg2Rad;
            float dhDeg = MathF.Abs(dh) * SimMath.Rad2Deg;
            if (dhDeg > TolHeadingDeg)
                pg.CanopyHeadingDeg += SimMath.Clamp(dh * k, -MaxNudgeM * 4f, MaxNudgeM * 4f) * SimMath.Rad2Deg;

            return dpLen >= TolM ? NetCorrection.Soft : NetCorrection.None;
        }
    }
}
