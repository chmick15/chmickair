using System;

// Vent sur la boussole du HUD (v22), pur (aucun UnityEngine) : testé hors Unity (sim-tests, WindDialTests).
// Repère de la simulation : vent (x, z) en m/s, le vent SOUFFLE vers ce vecteur ; nord = −z ; cap en degrés, 0 = nord,
// sens horaire. La flèche de la boussole pointe d'où vient le vent (convention de la manche à air et de l'anémomètre).
namespace ChMickair.Sim.Hud
{
    public static class WindDial
    {
        /// <summary>Cap d'où vient le vent (degrés, 0 = nord, sens horaire, dans [0, 360)).</summary>
        public static float FromBearingDeg(float windX, float windZ)
            => Wrap((float)(Math.Atan2(-windX, windZ) * 180.0 / Math.PI));

        /// <summary>Angle de la flèche sur le disque de la boussole (sens horaire depuis le haut, dans [0, 360)). Le disque
        /// tourne avec le cap en vol (cap en haut) : le vent absolu moins le cap. À pied, le cap vaut 0 (nord en haut).</summary>
        public static float ScreenAngleDeg(float fromBearingDeg, float headingDeg) => Wrap(fromBearingDeg - headingDeg);

        /// <summary>Vitesse affichée sous la boussole : la valeur quand il y a un anémomètre ; sans anémomètre, la vitesse
        /// n'est pas mesurée (on la lit sur la manche à air) et la direction n'est qu'indicative.</summary>
        public static bool IsIndicative(bool hasAnemometer) => !hasAnemometer;

        /// <summary>Ramène un angle dans [0, 360).</summary>
        public static float Wrap(float deg)
        {
            float d = deg % 360f;
            return d < 0f ? d + 360f : d;
        }
    }
}
