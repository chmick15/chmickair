using System;

// Loi du vent sonore, pure (aucun objet Unity ; testée par sim-tests/VarioAudioTests.cs).
// Le vent relatif suit la vitesse air (volume, brillance, hauteur), le tissu qui flotte à haute vitesse,
// les claquements de voile fermée ; le souffle ambiant suit la météo (vent libre) et l'altitude.
namespace ChMickair.Sim.Audio
{
    public static class WindLaw
    {
        /// <summary>Volume du vent relatif (0..1) selon la vitesse air (m/s) ; une voile qui se replie ajoute du bruit.</summary>
        public static float Loudness(float airMs, float collapsed)
            => Clamp01(Clamp01((airMs - 2f) / 14f) + 0.6f * Clamp01(collapsed));

        /// <summary>Fréquence de coupure du passe-bas (Hz) : le vent devient plus brillant à mesure qu'il forcit.</summary>
        public static float CutoffHz(float airMs) => 350f + 3150f * Clamp01((airMs - 3f) / 18f);

        /// <summary>Hauteur relative de la boucle de vent (1 = hauteur de référence).</summary>
        public static float Pitch(float airMs) => Clamp(0.7f + airMs / 25f, 0.6f, 1.6f);

        /// <summary>Profondeur du flottement du tissu (0..0,4) : nulle sous 9 m/s, pleine à 15 m/s.</summary>
        public static float FlutterDepth(float airMs) => 0.4f * Clamp01((airMs - 9f) / 6f);

        /// <summary>Multiplicateur de volume (1 − depth … 1) : deux battements lents et irréguliers (4,7 et 7,3 Hz).</summary>
        public static float Flutter(double t, float depth)
        {
            double m = 0.5 + 0.25 * Math.Sin(2.0 * Math.PI * 4.7 * t) + 0.25 * Math.Sin(2.0 * Math.PI * 7.3 * t);
            return (float)(1.0 - depth * (1.0 - m));
        }

        /// <summary>Souffle ambiant (0..1) : vent libre à la hauteur de l'observateur (m/s) et altitude (m).
        /// Calme en vallée sans vent, plein en altitude par vent de 9 m/s et plus.</summary>
        public static float AmbientLoudness(float freeWindMs, float altitudeM)
        {
            float t = Clamp01((altitudeM - 900f) / 1300f);
            float alt = t * t * (3f - 2f * t);   // smoothstep 900 → 2200 m
            return Clamp01(freeWindMs / 9f) * (0.25f + 0.75f * alt);
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
