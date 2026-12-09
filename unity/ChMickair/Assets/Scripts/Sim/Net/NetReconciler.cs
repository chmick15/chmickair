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

        NetSnapshot _target;
        bool _has;

        public bool HasTarget => _has;
        public NetSnapshot Target => _target;

        public void Observe(in NetSnapshot snapshot) { _target = snapshot; _has = true; }

        public void Reset() { _has = false; }

        /// <summary>Un pas de correction sur `pg` (à appeler chaque tick après `pg.Step`).
        // Renvoie ce qui a été fait ce tick.</summary>
        public NetCorrection Correct(Paraglider pg, float dt)
        {
            if (!_has) return NetCorrection.None;
            if (_target.Terminal)
                return pg.CurrentState == _target.State ? NetCorrection.None : NetCorrection.StateMismatch;

            float err = _target.ErrorM(pg);
            if (err > HardM)
            {
                _target.ApplyHard(pg);
                return NetCorrection.Hard;
            }

            float k = 1f - MathF.Exp(-dt / TauS);
            Vector3 dp = _target.Position - pg.Pilot.Position;
            float dpLen = dp.Length();
            if (dpLen > MaxNudgeM) dp *= MaxNudgeM / dpLen;
            Vector3 dv = _target.Velocity - pg.Pilot.Velocity;
            float dvLen = dv.Length();
            if (dvLen > MaxNudgeM * 4f) dv *= MaxNudgeM * 4f / dvLen;
            if (dpLen >= TolM || dvLen > 0.5f)
                _target.Nudge(pg, dp * k, dv * k);

            float dh = SimMath.WrapAngle(_target.CanopyHeadingDeg - pg.CanopyHeadingDeg) * SimMath.Deg2Rad;
            float dhDeg = MathF.Abs(dh) * SimMath.Rad2Deg;
            if (dhDeg > TolHeadingDeg)
                pg.CanopyHeadingDeg += SimMath.Clamp(dh * k, -MaxNudgeM * 4f, MaxNudgeM * 4f) * SimMath.Rad2Deg;

            return dpLen >= TolM ? NetCorrection.Soft : NetCorrection.None;
        }
    }
}
