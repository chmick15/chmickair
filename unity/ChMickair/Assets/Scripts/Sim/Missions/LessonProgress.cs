using System;

// Prévisualisation et progression des objectifs de leçon (chantier 1b, décision client du 2026-12-09) : une étape peut exposer une
// mesure en direct (« 18/30 m », « 2/4 s », « 120/180° », « 3,2/5,0 km », « 42/25 m » pour un posé). Pur : la mesure est lue sur la
// simulation par `LessonStep.Measure` ; le texte ne dépend que de la langue (virgule décimale en français et en espagnol).
namespace ChMickair.Sim
{
    /// <summary>Unité d'une mesure d'objectif : secondes tenues, mètres (gain, distance), degrés tournés, compte d'éléments.</summary>
    public enum MeasureUnit { Seconds, Meters, Degrees, Count, MetersPerSecond, G, Percent }

    /// <summary>Mesure en direct d'un objectif chiffré : `Value` sur `Target`. `Within` : la valeur est une distance à ramener sous
    /// la cible (posé : « 42/25 m » = 42 m de la zone, rayon de 25 m ; balise : distance au repère sur le rayon du cylindre).</summary>
    public readonly struct LessonProgress
    {
        public readonly float Value, Target;
        public readonly MeasureUnit Unit;
        public readonly bool Within;

        public LessonProgress(float value, float target, MeasureUnit unit, bool within = false)
        {
            Value = value; Target = target; Unit = unit; Within = within;
        }

        /// <summary>Vrai si l'étape est chiffrée (sinon : case cochée ou non, ✓ / ○).</summary>
        public bool Has => Target > 0f;

        /// <summary>Avancement 0..1 : valeur sur cible ; pour un objectif `Within`, 1 dans la zone puis cible / distance.</summary>
        public float Fraction
        {
            get
            {
                if (!Has) return 0f;
                if (Within) return Value <= Target ? 1f : Math.Max(0f, Target / Value);
                return Math.Min(1f, Math.Max(0f, Value / Target));
            }
        }

        /// <summary>Texte de la mesure : « 18/30 m », « 2/4 s », « 120/180° », « 3,2/5,0 km », « 42/25 m », « 2/6 ». La valeur
        /// accomplie n'est jamais arrondie vers le haut (29,9 m s'affiche « 29/30 m »), la distance restante jamais vers le bas.</summary>
        public string Text(string langCode)
        {
            if (!Has) return "";
            switch (Unit)
            {
                case MeasureUnit.Seconds: return Whole(Value, false) + "/" + Whole(Target, true) + " s";
                case MeasureUnit.Degrees: return Whole(Value, false) + "/" + Whole(Target, true) + "°";
                case MeasureUnit.Count: return Whole(Value, false) + "/" + Whole(Target, true);
                case MeasureUnit.Percent: return Whole(Value, false) + "/" + Whole(Target, true) + " %";
                case MeasureUnit.MetersPerSecond: return TextFormat.Decimal(Math.Floor(Math.Min(Value, Target) * 10f) / 10f, 1, langCode) + "/" + TextFormat.Decimal(Target, 1, langCode) + " m/s";
                case MeasureUnit.G: return TextFormat.Decimal(Math.Floor(Math.Min(Value, Target) * 10f) / 10f, 1, langCode) + "/" + TextFormat.Decimal(Target, 1, langCode) + " G";
                default:
                    if (Within) return Whole(Value, true) + "/" + Whole(Target, true) + " m";
                    if (Target >= 2000f)
                        return TextFormat.Decimal(Math.Floor(Math.Min(Value, Target) / 100f) / 10f, 1, langCode) + "/" + TextFormat.Decimal(Target / 1000f, 1, langCode) + " km";
                    return Whole(Math.Min(Value, Target), false) + "/" + Whole(Target, true) + " m";
            }
        }

        static string Whole(float v, bool up)
            => ((int)(up ? Math.Ceiling(v - 1e-4f) : Math.Floor(v + 1e-4f))).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public static partial class LessonCatalog
    {
        /// <summary>Mesure d'une condition tenue `Seconds` d'affilée : « 2/4 s ».</summary>
        public static Func<Paraglider, LessonProgress> HoldMeasure(Hold h)
            => pg => new LessonProgress(h.Time, h.Seconds, MeasureUnit.Seconds);
    }
}
