using System;
using System.Collections.Generic;

// Hauteur minimale par étape de leçon (retours de vol 10/12, § 5). Une étape qui provoque une fermeture, engage une figure
// ou tient les oreilles demande une hauteur de sécurité : tant que le pilote est plus bas, l'étape n'est ni déclenchée
// (la fermeture n'est pas provoquée) ni validée, et la leçon le dit tout de suite (« remonte d'abord ») au lieu de
// faire échouer plus tard (« trop bas », AcroMinAglM). La hauteur requise s'affiche au brief et à la fiche de la leçon.
// Les valeurs sont toutes au-dessus de AcroMinAglM (40 m) : la marge de sécurité est de 30 m au moins.
// Une étape est « armée » dès que le pilote l'a atteinte une fois : une figure qui fait perdre de la hauteur ne la
// désarme pas (l'échec « trop bas » sous AcroMinAglM garde son rôle).
namespace ChMickair.Sim
{
    public static class LessonHeights
    {
        /// <summary>Fermeture provoquée par le moniteur (SIV) : de la hauteur pour la fermeture et la récupération (m).</summary>
        public const float CollapseM = 100f;
        /// <summary>Figures engagées (wing-over, spirale, tours engagés, balancements, tangage) (m).</summary>
        public const float FigureM = 70f;
        /// <summary>Oreilles tenues avec chute forte avant une descente rapide (m).</summary>
        public const float EarsM = 80f;
        /// <summary>Secours : ouvrable à partir de RescueChute.MinDeployHeightM (m).</summary>
        public const float RescueM = RescueChute.MinDeployHeightM;

        static readonly Dictionary<string, float> ByKey = new Dictionary<string, float>
        {
            // Leçons du cursus
            { "LS_SIV_ASYM", CollapseM }, { "LS_SIV_FRONT", CollapseM }, { "LS_PA_FERM_COLLAPSE", CollapseM },
            { "LS_ACRO_WINGOVER_L", FigureM }, { "LS_ACRO_WINGOVER_R", FigureM }, { "LS_ACRO_360", FigureM },
            { "LS_DESCENTE_EARS", EarsM }, { "LS_DESCENTE_SPIRAL", FigureM },
            { "LS_PA_ENGAGE_L", FigureM }, { "LS_PA_ENGAGE_R", FigureM }, { "LS_PA_SWING_L", FigureM }, { "LS_PA_SWING_R", FigureM },
            { "LS_PN_TANG_PUSH", FigureM },
            // Niveaux de stage (SIV)
            { "ST_SIV1_EARS", EarsM }, { "ST_SIV2_COLLAPSE", CollapseM }, { "ST_SIV3_FRONT", CollapseM },
            { "ST_SIV4_WO_L", FigureM }, { "ST_SIV4_WO_R", FigureM }, { "ST_SIV5_SPIRAL", FigureM },
            { "ST_SIV6_PITCH", FigureM }, { "ST_SIV7_DEPLOY", RescueM },
            // Leçons d'acrobatie (V33-LECONS)
            { "V33N2_ACRO_ROULIS_SWING", FigureM }, { "V33N2_ACRO_TANGAGE_SWING", FigureM }, { "V33N2_ACRO_WO_SWING", FigureM },
            { "V33N2_ACRO_SERIE_SWING", FigureM }, { "V33N2_ACRO_360_TURN", FigureM }, { "V33N2_ACRO_ABATTEE_SLOW", FigureM },
            // Figures à régime (chantier 9) : la hauteur minimale de la spec, sur la première étape (préparer).
            { "V33N4_ACRO_LOOP_SPEED", LessonCatalog.LoopMinM }, { "V33N4_ACRO_SPIRAL_PREP", LessonCatalog.SpiralMinM },
            { "V33N4_ACRO_SAT_SWING", LessonCatalog.SatMinM }, { "V33N4_ACRO_HELI_STALL", LessonCatalog.HeliMinM },
            { "V33N4_ACRO_INF_SWING", LessonCatalog.InfinityMinM },
        };

        /// <summary>Clés de consigne qui ont une hauteur minimale (contrôle de la table par les tests).</summary>
        public static IEnumerable<string> Keys => ByKey.Keys;

        /// <summary>Hauteur minimale (m au-dessus du sol) de l'étape de texte `textKey` ; 0 si elle n'en demande pas.</summary>
        public static float ForStep(string textKey) => ByKey.TryGetValue(textKey ?? "", out var m) ? m : 0f;

        /// <summary>Pose la hauteur minimale sur les étapes qui n'en ont pas déjà une (appelé à la fin de la construction d'une
        /// leçon ou d'un niveau de stage).</summary>
        public static void Apply(IList<LessonStep> steps)
        {
            foreach (var s in steps)
                if (s.MinAglM <= 0f) s.MinAglM = ForStep(s.TextKey);
        }

        /// <summary>Plus grande hauteur minimale de la leçon (m), 0 si aucune étape n'en demande : affichée au brief.</summary>
        public static float RequiredFor(LessonTask task)
        {
            float max = 0f;
            foreach (var s in task.Steps) max = Math.Max(max, s.MinAglM);
            return max;
        }
    }
}
