using System;

// Règles d'accessibilité de l'interface (v20), pures (aucun UnityEngine) : testées hors Unity (sim-tests, AccessRulesTests).
//   - Taille du texte : 100, 125 ou 150 % ; le corps ne descend jamais sous 16 px canevas (avant le facteur).
//   - Palette d'état (approche) : standard, ou « daltonien » bleu / orange (lisible sans distinguer le vert du rouge).
//   - Réduire les effets : fish-eye à 0, bloom du soleil à 30 %, éblouissement atténué.
//   - Alerte visuelle de chute : affichée tant que le vario passe sous le seuil de la tonalité de chute, en l'air.
namespace ChMickair.Sim.Hud
{
    public static class AccessRules
    {
        /// <summary>Tailles du texte proposées (index 0 = 100 %, 1 = 125 %, 2 = 150 %).</summary>
        public static readonly float[] TextScales = { 1f, 1.25f, 1.5f };
        /// <summary>Taille minimale du corps, des consignes et de la check-list, en px canevas (avant le facteur de taille).</summary>
        public const float MinCanvasText = 16f;
        /// <summary>Bloom du soleil quand « Réduire les effets » est actif (fraction de l'éblouissement normal).</summary>
        public const float ReducedBloom = 0.3f;

        /// <summary>Facteur de taille du texte pour un index (hors plage : borné).</summary>
        public static float TextScale(int index) => TextScales[Clamp(index, 0, TextScales.Length - 1)];

        /// <summary>Taille de police en px canevas : au moins 16 px avant le facteur, puis multipliée par la taille choisie.</summary>
        public static float FontSize(float baseSize, float scale) => Math.Max(baseSize, MinCanvasText) * scale;

        /// <summary>Intensité d'un état (approche, check-list) : bon, limite proche, hors limites.</summary>
        public enum Status { Good, Near, Bad }

        /// <summary>Couleur RGB (0 à 1) d'un état. Mode daltonien (v21) : bleu (bon), jaune vif (limite), rouge-orangé foncé
        /// (hors limites) : trois teintes bien séparées (l'ambre et l'orange se confondaient) ; les formes (●▲■) doublent.</summary>
        public static void StatusColor(Status s, bool colorBlind, out float r, out float g, out float b)
        {
            if (colorBlind)
            {
                switch (s)
                {
                    case Status.Good: r = 0.30f; g = 0.62f; b = 1f; return;
                    case Status.Near: r = 1f; g = 0.88f; b = 0.25f; return;
                    default: r = 1f; g = 0.40f; b = 0.10f; return;
                }
            }
            switch (s)
            {
                case Status.Good: r = 0.45f; g = 1f; b = 0.55f; return;
                case Status.Near: r = 1f; g = 0.75f; b = 0.4f; return;
                default: r = 1f; g = 0.45f; b = 0.35f; return;
            }
        }

        /// <summary>Fish-eye effectif : 0 quand les effets sont réduits, sinon le réglage (0 à 1).</summary>
        public static float Fisheye(float setting, bool reduceEffects) => reduceEffects ? 0f : Clamp01(setting);

        /// <summary>Facteur appliqué au bloom et à l'éblouissement du soleil : 1 normal, ReducedBloom si les effets sont réduits.</summary>
        public static float GlareFactor(bool reduceEffects) => reduceEffects ? ReducedBloom : 1f;

        /// <summary>Alerte de chute visible : en l'air et vario sous le seuil (négatif, m/s).</summary>
        public static bool SinkAlert(bool inAir, float varioMs, float thresholdMs) => inAir && varioMs <= thresholdMs;

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
