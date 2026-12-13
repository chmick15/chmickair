using System;

// Effets de vol d'une sellette (v30), par modèle (clé de ClothingRange : harness_std, harness_light, harness_airbag,
// harness_cocoon, harness_race). Pur : aucune dépendance aux articles (ce fichier est compilé aussi par sim-tests-flight).
//
// Quatre effets mesurables, tous à 1 (ou 0) pour la sellette de référence (harness_std, départ) : le vol de référence
// est donc inchangé, et les calibrages des voiles (WingModelBenchTests, Gamme25) se font avec elle.
//   - DragFactor : facteur sur la traînée du corps et de la sellette (PilotCdA, Paraglider). Cocon, carénage : < 1.
//   - ShiftGain : facteur sur la bascule de sellette (poids du corps → roulis, WeightShiftM). > 1 : plus vive.
//   - RollDamping : amortissement de roulis transmis à la voile par la sellette (1/s, couple −k·Iz·ω sur l'axe de corde).
//   - ImpactFactor : facteur sur les seuils de crash à l'impact au sol et contre un obstacle (ViolentVz). > 1 : protection.
// Les dégâts corporels ne sont pas modélisés : la protection se lit comme un seuil de crash plus haut (le pilote
// tombe moins souvent), rien de plus.
namespace ChMickair.Sim
{
    public readonly struct HarnessSpec : IEquatable<HarnessSpec>
    {
        /// <summary>Part de la traînée du corps et de la sellette (PilotCdA) dans la traînée totale, en vol proche de la finesse
        /// maximale. Calibrée sur le banc (sim-tests, V30GearTests) : voir docs/recherche/physique-reference.md.</summary>
        public const float BodyDragShare = 0.36f;

        /// <summary>Vitesse de finesse de référence pour l'affichage (« finesse +0,3 à finesse 9 »).</summary>
        public const float DisplayGlide = 9f;

        public readonly float DragFactor;
        public readonly float ShiftGain;
        public readonly float RollDamping;
        public readonly float ImpactFactor;

        public HarnessSpec(float dragFactor, float shiftGain, float rollDamping, float impactFactor)
        {
            DragFactor = dragFactor;
            ShiftGain = shiftGain;
            RollDamping = rollDamping;
            ImpactFactor = impactFactor;
        }

        /// <summary>Sellette de référence (standard de départ) : aucun effet, vol inchangé.</summary>
        public static HarnessSpec Reference => new HarnessSpec(1f, 1f, 0f, 1f);

        /// <summary>Effets d'un modèle de sellette (clé ClothingRange) ; la référence pour toute autre clé.</summary>
        public static HarnessSpec ForModel(string modelKey)
        {
            switch (modelKey)
            {
                // Intermédiaire : léger, le corps bascule davantage (plus vif), moins de protection dorsale.
                case "harness_light": return new HarnessSpec(1f, 1.10f, 0f, 0.95f);
                // Avancé (confort) : coque dorsale encombrante (un peu de traînée), amortissement de roulis, protection.
                case "harness_airbag": return new HarnessSpec(1.02f, 0.97f, 0.10f, 1.15f);
                // Avancé (cross, cocon et carénage) : traînée réduite, roulis calmé, protection modérée.
                case "harness_cocoon": return new HarnessSpec(0.93f, 0.95f, 0.15f, 1.05f);
                // Expert (compétition) : carénage complet, traînée la plus basse, réactive ; protection minimale.
                case "harness_race": return new HarnessSpec(0.90f, 1.15f, 0f, 0.90f);
                default: return Reference;
            }
        }

        /// <summary>Traînée relative, en % (négatif = moins de traînée) : « traînée −7 % ».</summary>
        public float DragPct => (DragFactor - 1f) * 100f;

        /// <summary>Sensibilité à la bascule, en % : « sensibilité +10 % ».</summary>
        public float ShiftPct => (ShiftGain - 1f) * 100f;

        /// <summary>Protection à l'impact, en % (seuil de crash) : « protection +15 % ».</summary>
        public float ProtectionPct => (ImpactFactor - 1f) * 100f;

        /// <summary>Gain de finesse (unités de finesse) pour une voile de finesse <paramref name="glide"/> : la traînée de
        /// traînée du corps est multipliée par DragFactor, la part BodyDragShare de la traînée totale suit.</summary>
        public float GlideGain(float glide)
            => glide / (BodyDragShare * DragFactor + (1f - BodyDragShare)) - glide;

        /// <summary>Gain de finesse affiché (à DisplayGlide).</summary>
        public float DisplayGlideGain => GlideGain(DisplayGlide);

        /// <summary>Seuil de crash à l'impact corrigé par la sellette (m/s) : ViolentVz × ImpactFactor.</summary>
        public float ImpactLimit(float violentMs) => violentMs * ImpactFactor;

        public bool Equals(HarnessSpec o)
            => DragFactor == o.DragFactor && ShiftGain == o.ShiftGain && RollDamping == o.RollDamping && ImpactFactor == o.ImpactFactor;

        public override bool Equals(object obj) => obj is HarnessSpec o && Equals(o);

        public override int GetHashCode()
            => ((DragFactor.GetHashCode() * 31 + ShiftGain.GetHashCode()) * 31 + RollDamping.GetHashCode()) * 31 + ImpactFactor.GetHashCode();
    }
}
