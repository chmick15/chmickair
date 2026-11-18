using System;

// Repère posé par le joueur sur la carte (v12) : un seul à la fois, dans la région en cours (il est effacé au changement
// de région, car chaque scène crée le sien). Géométrie seulement : le GPS, la carte et la balise 3D l'interprètent.
//  - Cap : relèvement depuis le pilote, en degrés (0 = nord, 90 = est), comme le cap du GPS (HeadingDeg).
//  - Finesse requise : distance horizontale / hauteur à perdre (au-dessus du sol du repère) ; comparée à la finesse
//    actuelle (vitesse sol / taux de chute). Hauteur nulle ou négative : il faut monter d'abord (infinie).
//  - Arrivée à pied : moins de 30 m (le repère est alors effacé automatiquement).
namespace ChMickair.Sim
{
    public sealed class Waypoint
    {
        /// <summary>Rayon d'arrivée à pied (m).</summary>
        public const float ArrivalRadiusM = 30f;

        /// <summary>Vrai quand un repère est posé.</summary>
        public bool IsSet { get; private set; }
        /// <summary>Position du repère (x, z) de la simulation (m).</summary>
        public float X { get; private set; }
        public float Z { get; private set; }

        public void Set(float x, float z)
        {
            X = x;
            Z = z;
            IsSet = true;
        }

        public void Clear() => IsSet = false;

        /// <summary>Distance horizontale entre deux points (x, z) (m).</summary>
        public static float Horizontal(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Relèvement (°, 0 = nord, sens horaire) du point (dx, dz) relatif au départ, dans le repère de la simulation
        /// (le nord est −z, comme sur la carte). Résultat dans [0, 360).</summary>
        public static float BearingDeg(float dx, float dz)
        {
            float deg = MathF.Atan2(dx, -dz) * (180f / MathF.PI);
            return deg < 0f ? deg + 360f : deg;
        }

        /// <summary>Angle (°) du repère par rapport au cap : négatif à gauche, positif à droite, dans (−180, 180].</summary>
        public static float RelativeDeg(float bearingDeg, float headingDeg)
        {
            float d = (bearingDeg - headingDeg) % 360f;
            if (d > 180f) d -= 360f;
            if (d <= -180f) d += 360f;
            return d;
        }

        /// <summary>Finesse requise pour rejoindre le repère : distance horizontale / hauteur à perdre. Infinie si le repère
        /// est à la même hauteur ou plus haut (il faut monter).</summary>
        public static float RequiredGlide(float horizM, float heightAboveTargetM)
        {
            if (heightAboveTargetM <= 0f) return float.PositiveInfinity;
            return horizM / heightAboveTargetM;
        }

        /// <summary>Atteignable en planant : la finesse actuelle suffit. Une finesse infinie (en ascendance ou à plat) l'est
        /// toujours, dès que la hauteur suffit (finesse requise finie).</summary>
        public static bool Reachable(float requiredGlide, float currentGlide)
        {
            if (float.IsPositiveInfinity(requiredGlide)) return false;
            return currentGlide >= requiredGlide;
        }

        /// <summary>Arrivée à pied : à moins de ArrivalRadiusM du repère (m, distance horizontale).</summary>
        public bool Reached(float horizM) => IsSet && horizM < ArrivalRadiusM;
    }
}
