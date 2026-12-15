using System;

// V33-VALIDATION : étapes qui exigent une action du pilote là où la leçon se validait seule (fermetures qui se rouvrent sans
// rien faire, gain de soaring en ligne droite). Partagées par les leçons et les stages (StageCatalog les reprend).
namespace ChMickair.Sim
{
    public static partial class LessonCatalog
    {
        /// <summary>Vol longue distance : gain en thermique exigé avant les 5 km (m).</summary>
        public const float LongueGainM = 50f;

        /// <summary>Contre-braquage après une fermeture asymétrique : frein du côté ouvert (`side` : −1 gauche, +1 droit) au moins à
        /// 20 % pendant 2 s, l'autre frein relâché, sans décrocher (même règle que le niveau 2 du stage SIV).</summary>
        public static LessonStep CounterStep(string key, int side)
        {
            var h = new Hold(2f);
            return new LessonStep
            {
                TextKey = key,
                Done = (pg, dt) =>
                {
                    float open = side > 0 ? pg.BrakeRight : pg.BrakeLeft, other = side > 0 ? pg.BrakeLeft : pg.BrakeRight;
                    return h.Update(TaskRules.Flying(pg) && open >= 0.2f && other < 0.1f && !pg.Stalled, dt);
                },
            };
        }

        /// <summary>Abattée amortie après une fermeture frontale : les deux freins au moins à 25 % pendant 1 s, sans décrocher.</summary>
        public static LessonStep DampStep(string key)
        {
            var h = new Hold(1f);
            return new LessonStep
            {
                TextKey = key,
                Measure = HoldMeasure(h), Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.BrakeLeft >= 0.25f && pg.BrakeRight >= 0.25f && !pg.Stalled, dt),
            };
        }

        /// <summary>Demi-tour (180° cumulés d'un même côté, au frein ou à la sellette), sans fermeture : en soaring, on fait demi-tour
        /// face à la pente pour rester dans l'ascendance au lieu de partir tout droit.</summary>
        public static LessonStep HalfTurnStep(string key)
        {
            float prev = 0f, left = 0f, right = 0f;
            bool started = false;
            return new LessonStep
            {
                TextKey = key,
                Measure = pg => new LessonProgress(MathF.Max(left, right), 180f, MeasureUnit.Degrees),
                Enter = pg => { prev = pg.HeadingDeg; left = right = 0f; started = true; },
                Done = (pg, dt) =>
                {
                    if (!started) { prev = pg.HeadingDeg; started = true; }
                    float d = TaskRules.WrapDeg(pg.HeadingDeg - prev);
                    prev = pg.HeadingDeg;
                    if (!TaskRules.Flying(pg)) return false;
                    bool input = pg.BrakeLeft > 0.1f || pg.BrakeRight > 0.1f || MathF.Abs(pg.WeightShift) > 0.3f;
                    if (input && d > 0f) right += d;
                    if (input && d < 0f) left -= d;
                    return left >= 180f || right >= 180f;
                },
            };
        }
    }
}
