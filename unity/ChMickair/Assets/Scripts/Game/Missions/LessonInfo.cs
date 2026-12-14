using System.Collections.Generic;
using System.Text;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;

// Chantier 1b : lignes de la fiche d'une leçon ou d'une mission (voile conseillée, déblocages, objectifs), partagées par le menu
// Missions / École, le moniteur et le panneau de leçon. Les décisions viennent de Sim (LessonAdvice) ; ici, seulement les textes.
namespace ChMickair.Game.Missions
{
    public static class LessonInfo
    {
        /// <summary>« Voile conseillée : Piej Cross 5, taille M pour ton poids · à la boutique » (ou « · tu l'as »). Vide si le
        /// modèle est inconnu. Pour une voile prêtée par l'école : la ligne de prêt.</summary>
        public static string WingLine(string wingKey, bool lent)
        {
            if (lent) return Loc.Get("V33N2_FACT_WING");
            var model = WingRange.Find(wingKey);
            if (model == null) return "";
            var inv = PlayerInventory.Shared;
            string size = WingFit.Advise(inv, wingKey, GameSettings.PilotKg).Size;
            string state = inv.OwnsModel(wingKey) ? Loc.Get("V33N3_WING_OWNED") : Loc.Get("V33N3_WING_SHOP");
            return Loc.F("V33N3_FACT_WING", Loc.Get(model.NameKey), size) + " · " + state;
        }

        public static string WingLine(LessonDef d)
        {
            var a = LessonAdvice.Of(d);
            return WingLine(a.WingKey, a.WingLent);
        }

        /// <summary>Ce que le brevet délivré par la leçon ouvre : les missions et les compétitions, par leur nom (lignes vides si rien).</summary>
        public static List<string> UnlockLines(LessonAdviceInfo a)
        {
            var lines = new List<string>();
            if (a.MissionIds.Count > 0)
            {
                var names = new List<string>();
                foreach (var id in a.MissionIds) { var m = MissionCatalog.Find(id); if (m != null) names.Add(Loc.Get(m.NameKey)); }
                lines.Add(Loc.F("V33N3_FACT_UNLOCK_MISSIONS", names.Count, string.Join(", ", names)));
            }
            if (a.CompetitionIds.Count > 0)
            {
                var names = new List<string>();
                foreach (var id in a.CompetitionIds) { var c = CompetitionCatalog.Find(id); if (c != null) names.Add(Loc.Get(c.NameKey)); }
                lines.Add(Loc.F("V33N3_FACT_UNLOCK_COMPS", names.Count, string.Join(", ", names)));
            }
            return lines;
        }

        /// <summary>Texte d'un objectif (consigne, rang de la balise) : LessonPreview, traduit par Loc.</summary>
        public static string ObjectiveText(LessonStep st) => LessonPreview.ObjectiveText(st, Loc.Get);

        /// <summary>Tous les objectifs de la leçon, avant de commencer : « Objectifs (n) : » puis une ligne par étape, cochée si la leçon
        /// est réussie. Les mêmes étapes que le vol (LessonCatalog.BuildFor).</summary>
        public static string ObjectivesBlock(LessonDef d, RegionData region, bool passed)
        {
            var task = LessonCatalog.BuildFor(d, region);
            var sb = new StringBuilder(Loc.F("V33N3_FACT_OBJECTIVES", task.Count));
            var lines = LessonPreview.Objectives(task, Loc.Get);
            for (int i = 0; i < lines.Count; i++)
                sb.Append('\n').Append(passed ? "[x] " : "[ ] ").Append(lines[i]);
            return sb.ToString();
        }

        /// <summary>Mesure en direct de l'objectif courant (« 18/30 m »), ou « » : pour une distance à ramener sous le rayon, « distance : 42/25 m ».</summary>
        public static string MeasureText(LessonProgress m)
        {
            if (!m.Has) return "";
            string t = m.Text(Loc.Code);
            return m.Within ? Loc.F("V33N3_MEAS_DIST", t) : t;
        }
    }
}
