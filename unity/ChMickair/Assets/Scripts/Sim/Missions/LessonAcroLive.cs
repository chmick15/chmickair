using System;

// Chantier 9, mesure en direct des leçons de figures : ce que le panneau de leçon affiche en plus de la consigne (G lissé et son pic,
// rotation en cours, hauteur et marge avant les 40 m, rappel de la sortie). Pur et en lecture seule : tout vient de AcroDetect,
// Paraglider.Acro et de la hauteur au sol ; le texte est mis en forme côté jeu (MissionHud).
namespace ChMickair.Sim
{
    /// <summary>Lecture en direct d'une leçon de figure.</summary>
    public readonly struct AcroLiveReading
    {
        /// <summary>Vrai si la leçon enseigne une figure à régime (sinon rien à afficher).</summary>
        public readonly bool Show;
        /// <summary>Facteur de charge lissé (G) et son pic depuis le départ.</summary>
        public readonly float G, GPeak;
        /// <summary>Rotation en cours (°) : culbute (looping, SAT, infinity), cap tenu (spirale) ou lacet à plat (hélicoptère).</summary>
        public readonly float RotationDeg;
        /// <summary>Hauteur au sol (m), hauteur minimale de la figure (m), marge restante avant le plancher des 40 m (m).</summary>
        public readonly float HeightM, MinHeightM, MarginM;
        /// <summary>Sous la hauteur minimale de la figure (avant la figure : « remonte » ; pendant : la marge est la mesure utile).</summary>
        public readonly bool BelowMin;
        /// <summary>Clé du rappel de sortie à afficher (« » : pas encore ; de l'étape « tenir » jusqu'à la fin).</summary>
        public readonly string ReminderKey;

        public AcroLiveReading(bool show, float g, float gPeak, float rotationDeg, float heightM, float minHeightM, float marginM, bool belowMin, string reminderKey)
        {
            Show = show; G = g; GPeak = gPeak; RotationDeg = rotationDeg; HeightM = heightM; MinHeightM = minHeightM; MarginM = marginM;
            BelowMin = belowMin; ReminderKey = reminderKey ?? "";
        }
    }

    public static class LessonAcroLive
    {
        /// <summary>Rappels de sortie (strings.csv) : looping, spirale, et les figures qui finissent par « relâche, puis l'accélérateur ».</summary>
        public const string RemindLoop = "V33N4_LIVE_REMIND_LOOP", RemindSpiral = "V33N4_LIVE_REMIND_SPIRAL", RemindZ = "V33N4_LIVE_REMIND_Z";

        /// <summary>Rappel de la sortie de la figure (clé), ou « ».</summary>
        public static string ReminderOf(string lessonId)
        {
            switch (LessonCatalog.FigureOf(lessonId))
            {
                case AcroFigures.Loop: return RemindLoop;
                case AcroFigures.Spiral: return RemindSpiral;
                case AcroFigures.Sat:
                case AcroFigures.Helicopter:
                case AcroFigures.Infinity: return RemindZ;
                default: return "";
            }
        }

        /// <summary>Lecture d'une leçon en cours. `step` : index de l'étape courante (0 préparer, 1 entrer, 2 tenir, 3 sortir).</summary>
        public static AcroLiveReading Read(LessonDef d, int step, Paraglider pg)
        {
            var fig = d == null ? AcroFigures.None : LessonCatalog.FigureOf(d.Id);
            if (fig == AcroFigures.None || pg == null) return default;
            var det = pg.AcroDetect;
            float rot;
            switch (fig)
            {
                case AcroFigures.Spiral: rot = det.Spiral.Active ? det.Spiral.RotationDeg : 0f; break;
                case AcroFigures.Helicopter: rot = det.Helicopter.Active ? det.Helicopter.RotationDeg : 0f; break;
                default: rot = det.TumbleRotationDeg; break;
            }
            float h = TaskRules.Flying(pg) ? pg.HeightAboveGround() : 0f;
            float min = LessonCatalog.FigureMinM(d.Id);
            return new AcroLiveReading(true, det.GSmooth, det.GPeak, rot, h, min, Math.Max(0f, h - LessonCatalog.AcroMinAglM), h < min,
                                       step >= 2 ? ReminderOf(d.Id) : "");
        }
    }
}
