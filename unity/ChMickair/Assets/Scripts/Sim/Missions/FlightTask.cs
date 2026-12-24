using System;
using System.Numerics;

// Cadre commun des tâches de vol (jalon 6) : missions, leçons de l'école, et plus tard manches de compétition
// contre des IA (un second parapente suivi de la même façon). Une tâche reçoit le parapente à chaque pas de la
// simulation (120 Hz) et dit où elle en est. Elle LIT la simulation ; seule une leçon peut déclencher un incident
// (fermeture) à l'entrée d'une de ses étapes, comme le ferait un moniteur.
namespace ChMickair.Sim
{
    public enum TaskStatus { Running, Succeeded, Failed }

    public interface IFlightTask
    {
        TaskStatus Status { get; }
        /// <summary>Clé de texte de la consigne courante (Loc) ; vide quand la tâche est terminée.</summary>
        string ObjectiveKey { get; }
        /// <summary>Clé de texte de la raison de l'échec ; vide tant que la tâche n'a pas échoué.</summary>
        string FailKey { get; }
        /// <summary>Avancement 0..1 (barre de progression).</summary>
        float Progress { get; }
        /// <summary>Un pas de simulation (dt en s) : lit le parapente, fait avancer la tâche.</summary>
        void Update(Paraglider pg, float dt);
    }

    /// <summary>Règles communes de lecture de la simulation.</summary>
    public static class TaskRules
    {
        /// <summary>Vrai une fois la voile posée, tombée, dans un arbre ou abandonnée : la partie de vol est finie.</summary>
        public static bool Ended(Paraglider pg) =>
            pg.CurrentState == Paraglider.State.Landed || pg.CurrentState == Paraglider.State.Crashed
            || pg.CurrentState == Paraglider.State.Aborted || pg.CurrentState == Paraglider.State.InTree;

        /// <summary>Vrai une fois les pieds au sol, voile tuée : elle retombe ou est posée (le chronomètre n'attend pas qu'elle soit à plat).</summary>
        public static bool TouchedDown(Paraglider pg) =>
            pg.CurrentState == Paraglider.State.Settling || pg.CurrentState == Paraglider.State.Landed;

        /// <summary>Vrai en vol (voile gonflée, pieds décollés).</summary>
        public static bool Flying(Paraglider pg) => pg.CurrentState == Paraglider.State.Flying;

        /// <summary>Distance horizontale entre deux points (x, z) (m).</summary>
        public static float Horizontal(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Position horizontale du pilote (x, z) de la simulation (repère de la région).</summary>
        public static Vector2 PilotXZ(Paraglider pg)
        {
            var p = pg.PilotWorldPosition();
            return new Vector2(p.X, p.Z);
        }

        /// <summary>Écart d'angle ramené dans (−180, 180] (degrés).</summary>
        public static float WrapDeg(float d)
        {
            d %= 360f;
            if (d > 180f) d -= 360f;
            if (d <= -180f) d += 360f;
            return d;
        }
    }

    /// <summary>Une condition qui doit rester vraie pendant `Seconds` d'affilée (remise à zéro dès qu'elle cesse).</summary>
    public sealed class Hold
    {
        public readonly float Seconds;
        float _t;

        public Hold(float seconds) { Seconds = seconds; }

        /// <summary>Temps déjà tenu (s).</summary>
        public float Time => _t;
        /// <summary>Part tenue, 0..1.</summary>
        public float Fraction => Math.Min(1f, _t / Seconds);

        /// <summary>Avance d'un pas ; vrai quand la condition a été tenue assez longtemps.</summary>
        public bool Update(bool cond, float dt)
        {
            _t = cond ? _t + dt : 0f;
            return _t >= Seconds;
        }

        public void Reset() => _t = 0f;
    }
}
