using System;

// Indicateur d'approche (Lot 2, audit v16) : affiche les règles du bon posé AVANT de toucher, au lieu de les découvrir
// par un crash. Fonction pure (aucun nœud), testée dans sim-tests. Les seuils sont ceux de Paraglider (FallVz, FallLateral,
// FallAlignedSpeed, ApproachMaxClosed, ApproachHeightM) : rien n'est redéfini ici.
//   - hors vol ou au-dessus de PrepHeightM (15 m) : rien ;
//   - entre ApproachHeightM (3 m) et PrepHeightM : « préparation » (valeurs affichées, pas encore de jugement) ;
//   - sous 3 m : vert (toutes les limites tenues), orange (une valeur à 80 % de sa limite ou plus), rouge (une limite
//     franchie, avec la règle en cause). Le conseil suit la règle en cause et, sous FullBrakeHeightM (2 m), demande
//     les freins à fond, cohérent avec l'arrondi (Paraglider.FlareHeightM).
namespace ChMickair.Sim
{
    public enum ApproachLevel { Hidden, Prep, Good, Near, Bad }

    /// <summary>Règle en cause (la première franchie, ou la plus proche de sa limite pour l'orange).</summary>
    public enum ApproachIssue { None, Closed, Descent, Lateral, Fast }

    /// <summary>Conseil affiché (clé de texte dans Loc, voir ApproachPanel).</summary>
    public enum ApproachAdvice { None, Release, Flare, Wind, Brake, FullBrake }

    public readonly struct ApproachReading
    {
        public readonly ApproachLevel Level;
        public readonly ApproachIssue Issue;
        public readonly ApproachAdvice Advice;
        public readonly float DescentMs, LateralMs, AlignedMs;
        public ApproachReading(ApproachLevel level, ApproachIssue issue, ApproachAdvice advice, float descent, float lateral, float aligned)
        {
            Level = level; Issue = issue; Advice = advice; DescentMs = descent; LateralMs = lateral; AlignedMs = aligned;
        }
    }

    public static class ApproachAdvisor
    {
        /// <summary>Hauteur (m) à partir de laquelle l'indicateur apparaît (« préparation »).</summary>
        public const float PrepHeightM = 15f;
        /// <summary>Hauteur (m) sous laquelle les freins sont à fond (cohérent avec l'arrondi, FlareHeightM = 2,5 m).</summary>
        public const float FullBrakeHeightM = 2f;
        /// <summary>Fraction d'une limite à partir de laquelle la valeur passe à l'orange.</summary>
        public const float NearFraction = 0.8f;

        /// <summary>Lecture de l'approche. `flying` : pilote en vol (état Flying). `collapsed` : part fermée (0..1).
        /// `descentMs` : vitesse verticale descendante (m/s, positive en descente). `lateralMs` : dérive ; `alignedMs` : vitesse
        /// sol dans l'axe du pilote. Les limites viennent de Paraglider.</summary>
        public static ApproachReading Evaluate(bool flying, float heightM, float collapsed, float descentMs, float lateralMs, float alignedMs)
        {
            if (!flying || heightM > PrepHeightM)
                return new ApproachReading(ApproachLevel.Hidden, ApproachIssue.None, ApproachAdvice.None, descentMs, lateralMs, alignedMs);
            if (heightM > Paraglider.ApproachHeightM)
                return new ApproachReading(ApproachLevel.Prep, ApproachIssue.None, ApproachAdvice.None, descentMs, lateralMs, alignedMs);

            // Sous 3 m : refus franchis d'abord (voile fermée, puis les trois limites du bon posé).
            if (collapsed >= Paraglider.ApproachMaxClosed)
                return new ApproachReading(ApproachLevel.Bad, ApproachIssue.Closed, ApproachAdvice.Release, descentMs, lateralMs, alignedMs);
            if (descentMs > Paraglider.FallVz)
                return Bad(ApproachIssue.Descent, heightM, descentMs, lateralMs, alignedMs);
            if (lateralMs > Paraglider.FallLateral)
                return Bad(ApproachIssue.Lateral, heightM, descentMs, lateralMs, alignedMs);
            if (alignedMs > Paraglider.FallAlignedSpeed)
                return Bad(ApproachIssue.Fast, heightM, descentMs, lateralMs, alignedMs);

            // Tout dans les limites : orange si une valeur est déjà proche de sa limite (la plus proche donne la règle).
            float rd = descentMs / Paraglider.FallVz, rl = lateralMs / Paraglider.FallLateral, ra = alignedMs / Paraglider.FallAlignedSpeed;
            float worst = Math.Max(rd, Math.Max(rl, ra));
            if (worst >= NearFraction)
            {
                var issue = worst == rd ? ApproachIssue.Descent : worst == rl ? ApproachIssue.Lateral : ApproachIssue.Fast;
                return new ApproachReading(ApproachLevel.Near, issue, AdviceFor(issue, heightM), descentMs, lateralMs, alignedMs);
            }
            return new ApproachReading(ApproachLevel.Good, ApproachIssue.None, heightM < FullBrakeHeightM ? ApproachAdvice.FullBrake : ApproachAdvice.None,
                                       descentMs, lateralMs, alignedMs);
        }

        static ApproachReading Bad(ApproachIssue issue, float h, float d, float l, float a)
            => new ApproachReading(ApproachLevel.Bad, issue, AdviceFor(issue, h), d, l, a);

        /// <summary>Conseil d'une règle : descente → arrondir plus tard et plus ferme ; dérive → face au vent ; trop vite →
        /// freiner progressivement. Sous 2 m, les freins à fond priment (arrondi), sauf voile fermée.</summary>
        public static ApproachAdvice AdviceFor(ApproachIssue issue, float heightM)
        {
            if (heightM > 0f && heightM < FullBrakeHeightM && issue != ApproachIssue.Closed) return ApproachAdvice.FullBrake;
            switch (issue)
            {
                case ApproachIssue.Closed: return ApproachAdvice.Release;
                case ApproachIssue.Descent: return ApproachAdvice.Flare;
                case ApproachIssue.Lateral: return ApproachAdvice.Wind;
                case ApproachIssue.Fast: return ApproachAdvice.Brake;
            }
            return ApproachAdvice.None;
        }
    }
}
