using System;
using System.Collections.Generic;

// Prévisualisation des objectifs d'une leçon (chantier 1b, décision client du 2026-12-09) : tous les objectifs sont visibles AVANT de
// commencer (fiche du menu Missions / École), puis cochés au fil du vol (panneau de leçon). Pur : la liste est celle des étapes
// réelles de la tâche (`LessonTask.Steps`), jamais une liste à part qui pourrait s'en écarter ; `get` traduit une clé.
namespace ChMickair.Sim
{
    public static class LessonPreview
    {
        /// <summary>Texte d'un objectif : la consigne de l'étape, suivie du rang de la balise (« 1/2 ») quand le parcours en compte
        /// plusieurs (les balises d'un même parcours partagent la même consigne).</summary>
        public static string ObjectiveText(LessonStep step, Func<string, string> get)
        {
            string text = get(step.TextKey);
            if (step.Aim.HasValue && step.Aim.Value.Count > 1 && step.Aim.Value.Index > 0)
                text += " (" + step.Aim.Value.Index + "/" + step.Aim.Value.Count + ")";
            return text;
        }

        /// <summary>Tous les objectifs de la tâche, dans l'ordre des étapes.</summary>
        public static List<string> Objectives(LessonTask task, Func<string, string> get)
        {
            var list = new List<string>(task.Count);
            foreach (var st in task.Steps) list.Add(ObjectiveText(st, get));
            return list;
        }

        /// <summary>Marque d'une ligne de la liste : [x] validé, &gt; en cours, [ ] à venir.</summary>
        public static string Marker(int index, int current, bool allDone)
            => allDone || index < current ? "[x] " : index == current ? "> " : "[ ] ";
    }
}
