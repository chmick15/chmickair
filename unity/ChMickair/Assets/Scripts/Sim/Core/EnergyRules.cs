using System;

// Énergie du pilote (v29) : une seule réserve 0..1, celle du randonneur à pied (Walker.Energy) et du pilote en vol.
//
// Elle se remplit au repos (immobile, marche lente sans monter, vol calme sans commandes) et en mangeant ou buvant
// (Inventory.Use). Elle se vide en montée, en course, et en pilotant (commandes du parapente). Sous LowLevel, les effets
// se font sentir, progressivement : marche et montée plus lentes, course impossible sous RunMin, commandes du parapente
// un peu retardées et freins moins forts. Rien ne tue ni ne bloque : une pause ou un casse-croûte suffit à s'en sortir.
//
// Pur : aucune dépendance (pas de moteur). Les constantes sont des taux par seconde (de 0 à 1).
namespace ChMickair.Sim
{
    /// <summary>Sens d'évolution de l'énergie, pour la barre du HUD (tendance lissée, voir Walker.EnergyRatePerS).</summary>
    public enum EnergyTrend { Steady, Falling, Rising }

    public static class EnergyRules
    {
        /// <summary>Sous ce niveau, les effets de fatigue se font sentir (marche, montée, commandes, freins).</summary>
        public const float LowLevel = 0.3f;
        /// <summary>Sous ce niveau, la course est impossible : on marche.</summary>
        public const float RunMin = 0.15f;
        /// <summary>Vitesse (m/s) sous laquelle la marche compte comme « lente » : la récupération reprend.</summary>
        public const float SlowWalkMs = 0.7f;
        /// <summary>Pente (dh/dx) au-delà de laquelle la marche est une montée (la fatigue s'y ajoute).</summary>
        public const float ClimbSlope = 0.02f;

        /// <summary>Récupération à l'arrêt : ~8 min de 0 à 100 % (la valeur de la v19).</summary>
        public const double RestRate = 1.0 / 480.0;
        /// <summary>Récupération en marche lente, sans monter : ~20 min de 0 à 100 %.</summary>
        public const double SlowWalkRate = 1.0 / 1200.0;
        /// <summary>Course au décollage (voile gonflée en courant) : coût par seconde de course pleine.</summary>
        public const double LaunchRunDrainRate = 1.0 / 1500.0;
        /// <summary>Vol calme (commandes au neutre) : récupération par seconde, ~10 min de 0 à 100 %.</summary>
        public const double FlightCalmRate = 1.0 / 600.0;
        /// <summary>Vol actif : coût par seconde à pleine activité des commandes, ~1 h pour tout vider.</summary>
        public const double FlightActiveDrain = 1.0 / 3600.0;
        /// <summary>Activité des commandes (0..1) en dessous de laquelle le vol est calme.</summary>
        public const float CalmActivity = 0.05f;
        /// <summary>Durée calme (s) avant que la récupération en vol ne commence.</summary>
        public const double CalmAfterS = 3.0;
        /// <summary>Constante de temps (s) du lissage de la tendance affichée.</summary>
        public const double TrendTauS = 2.0;
        /// <summary>Variation (par seconde) en dessous de laquelle la barre dit « stable ».</summary>
        public const double TrendThreshold = 1e-5;

        /// <summary>Peut-on courir ? (non sous RunMin.)</summary>
        public static bool CanRun(double energy) => energy >= RunMin;

        /// <summary>Facteur de vitesse de marche (1 = aucun effet). Sous LowLevel : 0,45 à vide, 1 au seuil ; en montée,
        /// 15 % de plus à vide (la montée reste la plus pénible).</summary>
        public static float WalkFactor(double energy, float slope)
        {
            if (energy >= LowLevel) return 1f;
            float missing = (float)(1.0 - Math.Max(energy, 0.0) / LowLevel);
            float f = 0.45f + 0.55f * (1f - missing);
            if (slope > ClimbSlope) f *= 1f - 0.15f * missing;
            return f;
        }

        /// <summary>Facteur sur la vitesse de réaction des commandes du parapente (freins, accélérateur, sellette, élévateurs) :
        /// 1 au-dessus du seuil, 0,6 à vide (réactions légèrement retardées).</summary>
        public static float ControlRateFactor(double energy)
        {
            if (energy >= LowLevel) return 1f;
            float missing = (float)(1.0 - Math.Max(energy, 0.0) / LowLevel);
            return 1f - 0.4f * missing;
        }

        /// <summary>Facteur sur la force des freins (course de main demandée) : 1 au-dessus du seuil, 0,75 à vide.</summary>
        public static float BrakeFactor(double energy)
        {
            if (energy >= LowLevel) return 1f;
            float missing = (float)(1.0 - Math.Max(energy, 0.0) / LowLevel);
            return 1f - 0.25f * missing;
        }

        /// <summary>Activité des commandes du parapente (0..1) : freins et accélérateur en premier, puis sellette, élévateurs
        /// et oreilles. Sert au coût du vol actif et à la détection du vol calme.</summary>
        public static float Activity(float brakeL, float brakeR, float speedbar, float shift, bool bigEars, float riserL, float riserR)
        {
            float a = Math.Max(Math.Max(brakeL, brakeR), 0f)
                      + 0.5f * Math.Max(speedbar, 0f)
                      + 0.5f * Math.Abs(shift)
                      + (bigEars ? 0.5f : 0f)
                      + 0.5f * Math.Max(Math.Max(riserL, riserR), 0f);
            return Math.Min(Math.Max(a, 0f), 1f);
        }

        /// <summary>Tendance d'après la variation par seconde (lissée).</summary>
        public static EnergyTrend TrendOf(double ratePerS)
        {
            if (ratePerS > TrendThreshold) return EnergyTrend.Rising;
            if (ratePerS < -TrendThreshold) return EnergyTrend.Falling;
            return EnergyTrend.Steady;
        }

        /// <summary>Coefficient d'un lissage exponentiel de constante TrendTauS pour un pas dt (s).</summary>
        public static double TrendAlpha(double dt) => 1.0 - Math.Exp(-dt / TrendTauS);

        public static double Clamp01(double e) => e < 0.0 ? 0.0 : e > 1.0 ? 1.0 : e;
    }
}
