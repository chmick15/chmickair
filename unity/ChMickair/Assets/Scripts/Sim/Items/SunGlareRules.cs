using System.Numerics;

// Éblouissement du soleil (accessoire « lunettes de soleil »). Fonctions pures, testées hors Unity : le rendu
// (bloom, exposition, teinte du volume de post-traitement URP) est dans Game/Sky/SunGlareEffect.
//
// Le niveau dépend de l'angle entre le regard et le soleil (plein éblouissement près du soleil, nul au-delà de
// ZeroAngleDeg), de la hauteur du soleil (pas de soleil sous l'horizon), de la vue (3e personne : discret) et des
// lunettes (éblouissement réduit et légère teinte).
namespace ChMickair.Sim
{
    public static class SunGlareRules
    {
        /// <summary>Angle regard–soleil (°) en deçà duquel l'éblouissement est maximal.</summary>
        public const float FullAngleDeg = 12f;
        /// <summary>Angle regard–soleil (°) au-delà duquel il n'y a plus d'éblouissement.</summary>
        public const float ZeroAngleDeg = 55f;
        /// <summary>Hauteur du soleil (°) à partir de laquelle il éblouit pleinement (en dessous : fondu jusqu'à l'horizon).</summary>
        public const float DayElevationDeg = 6f;
        /// <summary>Facteur de la vue à la 3e personne : le pilote ne regarde pas à travers ses yeux.</summary>
        public const float ThirdPersonFactor = 0.4f;
        /// <summary>Facteur des lunettes de soleil : éblouissement réduit au tiers.</summary>
        public const float SunglassesFactor = 0.33f;

        /// <summary>Bloom de base (SkyRig) et gain du bloom avec l'éblouissement.</summary>
        public const float BloomBase = 0.30f, BloomGain = 1.6f;
        /// <summary>Exposition ajoutée à pleine intensité (IL) : l'image s'éclaircit comme sous un soleil dur.</summary>
        public const float ExposureGain = 0.5f;

        /// <summary>Niveau d'éblouissement, de 0 (aucun) à 1 (plein). angleDeg : angle entre le regard et le soleil ;
        /// sunElevationDeg : hauteur du soleil au-dessus de l'horizon ; sunglasses : lunettes portées ;
        /// firstPerson : vue à travers les yeux du pilote (sinon 3e personne).</summary>
        public static float Level(float angleDeg, float sunElevationDeg, bool sunglasses, bool firstPerson)
        {
            float near = 1f - SimMath.Smoothstep(FullAngleDeg, ZeroAngleDeg, angleDeg);
            float day = SimMath.Smoothstep(0f, DayElevationDeg, sunElevationDeg);
            float level = near * day;
            if (!firstPerson) level *= ThirdPersonFactor;
            if (sunglasses) level *= SunglassesFactor;
            return level;
        }

        /// <summary>Intensité du bloom pour un niveau d'éblouissement (0 : valeur de base du ciel).</summary>
        public static float BloomIntensity(float level) => BloomBase + BloomGain * level;

        /// <summary>Exposition ajoutée (IL) pour un niveau d'éblouissement.</summary>
        public static float PostExposure(float level) => ExposureGain * level;

        /// <summary>Teinte (RVB 0..1) du post-traitement : blanche sans lunettes, légèrement ambrée avec (plus discrète
        /// à la 3e personne).</summary>
        public static Vector3 Tint(bool sunglasses, bool firstPerson)
        {
            if (!sunglasses) return new Vector3(1f, 1f, 1f);
            var full = new Vector3(0.97f, 0.88f, 0.72f);
            float k = firstPerson ? 1f : 0.45f;
            return Vector3.Lerp(new Vector3(1f, 1f, 1f), full, k);
        }
    }
}
