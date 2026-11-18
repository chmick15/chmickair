// Loi du vario sonore, pure (aucun objet Unity ; testée par sim-tests/VarioAudioTests.cs).
// Entrée : vitesse verticale lissée (m/s). Sorties : seuils, hauteur et cadence des bips, tonalité de chute.
// Repères (docs/recherche/audio.md) : Flytec 6000/6005 (hauteur et cadence croissent avec la montée),
// Flytec 6015 (seuil réglable 0 à 0,2 m/s, fréquence de base 600 à 1400 Hz), Flytec 5020 (seuil 0 à 40 ft/min).
namespace ChMickair.Sim.Audio
{
    public static class VarioLaw
    {
        /// <summary>Constante de temps du filtre de la vitesse verticale (s) : moyenne courte, comme un vrai vario.</summary>
        public const float FilterTauS = 0.4f;

        /// <summary>Montée : les bips commencent au-dessus de ce seuil (m/s)…</summary>
        public const float BeepOnMs = 0.15f;
        /// <summary>…et s'arrêtent sous celui-ci (hystérésis : pas de va-et-vient autour du seuil).</summary>
        public const float BeepOffMs = 0.10f;

        /// <summary>Hauteur de base du bip à la limite de montée (Hz).</summary>
        public const float BaseHz = 700f;
        /// <summary>Hausse de hauteur par m/s de montée (Hz par m/s).</summary>
        public const float HzPerMs = 120f;
        /// <summary>Au-delà de cette montée la hauteur ne monte plus : 700 + 120 × 6,67 ≈ 1 500 Hz.</summary>
        public const float HzCapMs = 6.67f;

        /// <summary>Intervalle entre deux débuts de bip à plat : 1,0 s ; il diminue de 0,14 s par m/s.</summary>
        public const float PeriodAtZeroS = 1.0f, PeriodPerMsS = 0.14f, PeriodMinS = 0.22f;
        /// <summary>Durée d'un bip : 0,20 s en faible montée, 0,08 s en forte montée (raccourcit de 0,02 s par m/s).</summary>
        public const float OnTimeAtZeroS = 0.20f, OnTimePerMsS = 0.02f, OnTimeMinS = 0.08f;

        /// <summary>Seuil de la tonalité de chute par défaut (m/s) ; réglable entre SinkAlarmMin et SinkAlarmMax.</summary>
        public const float SinkAlarmDefault = -2.5f, SinkAlarmMin = -4f, SinkAlarmMax = -1.5f;
        /// <summary>Hystérésis de la tonalité de chute (m/s) : elle s'arrête quand la chute est plus faible de ce montant.</summary>
        public const float SinkHystMs = 0.2f;
        /// <summary>Hauteur de la tonalité de chute au seuil (Hz), et variation par m/s de chute en plus.</summary>
        public const float SinkBaseHz = 360f, SinkHzPerMs = 20f, SinkHzMin = 300f, SinkHzMax = 380f;

        /// <summary>Hauteur du bip (Hz) pour une montée v (m/s) ; plafonnée.</summary>
        public static float BeepHz(float v) => BaseHz + HzPerMs * Clamp(v, 0f, HzCapMs);

        /// <summary>Intervalle entre deux débuts de bip (s) pour une montée v (m/s).</summary>
        public static float BeepPeriod(float v) => Clamp(PeriodAtZeroS - PeriodPerMsS * v, PeriodMinS, PeriodAtZeroS);

        /// <summary>Durée d'un bip (s) pour une montée v (m/s).</summary>
        public static float BeepOnTime(float v) => Clamp(OnTimeAtZeroS - OnTimePerMsS * v, OnTimeMinS, OnTimeAtZeroS);

        /// <summary>Hauteur de la tonalité de chute (Hz) : plus grave quand la chute s'accentue, depuis le seuil alarm.</summary>
        public static float SinkHz(float v, float alarm) => Clamp(SinkBaseHz + SinkHzPerMs * (v - alarm), SinkHzMin, SinkHzMax);

        /// <summary>Seuil de la tonalité de chute, borné à la plage réglable.</summary>
        public static float ClampSinkAlarm(float alarm) => Clamp(alarm, SinkAlarmMin, SinkAlarmMax);

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
