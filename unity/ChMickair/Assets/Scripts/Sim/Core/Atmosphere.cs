using System;
using System.Numerics;

// L'air dans lequel on vole : atmosphère type OACI (ISA) et champ de vent.
// La classe de base = air calme ; Weather (aérologie complète) en hérite.
// Contrat partagé entre le modèle de vol (Flight/) et la météo (Weather/).
namespace ChMickair.Sim
{
    public class Atmosphere
    {
        /// <summary>Masse volumique (kg/m³), ISA : ρ = 1,225 · (1 − 2,2558e-5·h)^4,2559.</summary>
        public static float AirDensity(float altitudeM)
            => 1.225f * MathF.Pow(MathF.Max(1f - 2.2558e-5f * altitudeM, 0.1f), 4.2559f);

        /// <summary>Température ISA (K) : 288,15 − 0,0065·h (troposphère).</summary>
        public static float TemperatureK(float altitudeM) => 288.15f - 0.0065f * altitudeM;

        /// <summary>Vitesse de l'air (m/s, repère monde, y = vertical) au point et à l'instant donnés.</summary>
        public virtual Vector3 WindAt(Vector3 worldPos, float timeS) => Vector3.Zero;
    }
}
