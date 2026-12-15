using System;
using System.Collections.Generic;

namespace ChMickair.Sim
{
    /// <summary>Astuces de l'écran de chargement sans doublon d'une partie à l'autre (bloc 4) : on mémorise les dernières
    /// affichées (historique) et on tire parmi les autres. Simulation pure : l'historique est passé en paramètre (le jeu le range
    /// en préférences), le hasard aussi.</summary>
    public static class TipRotation
    {
        /// <summary>Nombre d'astuces gardées en mémoire : la même n'est donc pas revue avant que les autres aient passé.</summary>
        public static int Memory(int count) => Math.Max(0, Math.Min(count - 1, 8));

        /// <summary>Tire une astuce (1…count) hors de celles de l'historique (les `Memory(count)` plus récentes).</summary>
        public static int Pick(int count, IReadOnlyList<int> history, Func<int, int> randomBelow)
        {
            int keep = Memory(count);
            var banned = new HashSet<int>();
            for (int i = Math.Max(0, history.Count - keep); i < history.Count; i++) banned.Add(history[i]);
            var free = new List<int>();
            for (int t = 1; t <= count; t++) if (!banned.Contains(t)) free.Add(t);
            if (free.Count == 0) return 1;
            return free[randomBelow(free.Count)];
        }

        /// <summary>Historique mis à jour avec l'astuce affichée (borné à `Memory(count)`).</summary>
        public static List<int> Push(int count, IReadOnlyList<int> history, int shown)
        {
            var list = new List<int>(history) { shown };
            int keep = Memory(count);
            if (list.Count > keep) list.RemoveRange(0, list.Count - keep);
            return list;
        }

        /// <summary>Historique en texte « 3,7,1 » (préférences).</summary>
        public static string Serialize(IEnumerable<int> history) => string.Join(",", history);

        /// <summary>Lit l'historique en texte ; ignore ce qui n'est pas un nombre.</summary>
        public static List<int> Parse(string text)
        {
            var list = new List<int>();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (var part in text.Split(','))
                if (int.TryParse(part, out int v) && v > 0) list.Add(v);
            return list;
        }
    }
}
