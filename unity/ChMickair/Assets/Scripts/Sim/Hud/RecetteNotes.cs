using System.Collections.Generic;
using System.Text;

namespace ChMickair.Sim.Hud
{
    /// <summary>Note de recette en jeu : statut, texte libre, contexte (lignes « clé : valeur »), numéro de capture (0 = aucune).</summary>
    [System.Serializable]
    public sealed class RecetteNote
    {
        public string Status = "remark";   // ok | problem | remark
        public string Text = "";
        public string Context = "";
        public int Capture;
    }

    /// <summary>Génération pure du Markdown de recette (aucun UnityEngine, testée dans sim-tests).</summary>
    public static class RecetteNotes
    {
        public static string Icon(string status) => status == "ok" ? "✔ OK" : status == "problem" ? "✘ Problème" : "⚠ Remarque";

        /// <summary>Échappe le texte libre : pas de titre, de liste ou d'image Markdown involontaires ; retours à la ligne gardés.</summary>
        public static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (var raw in s.Replace("\r", "").Split('\n'))
            {
                string line = raw;
                if (line.Length > 0 && (line[0] == '#' || line[0] == '>' || line[0] == '-' || line[0] == '+')) line = "\\" + line;
                line = line.Replace("*", "\\*").Replace("_", "\\_").Replace("`", "\\`").Replace("[", "\\[").Replace("![", "\\![");
                sb.Append(line).Append("  \n");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>Numérote les captures 1, 2, 3… dans l'ordre des notes qui en ont une (renvoie le nom de fichier par note).</summary>
        public static string CaptureName(int n) => "capture-" + n + ".jpg";

        public static string ToMarkdown(string title, IList<RecetteNote> notes)
        {
            var sb = new StringBuilder();
            sb.Append("# ").Append(title).Append("\n\n");
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                sb.Append("## ").Append(i + 1).Append(". ").Append(Icon(n.Status)).Append("\n\n");
                sb.Append(Escape(n.Text)).Append("\n\n");
                if (n.Capture > 0) sb.Append("![capture](").Append(CaptureName(n.Capture)).Append(")\n\n");
                if (!string.IsNullOrEmpty(n.Context))
                    foreach (var l in n.Context.Split('\n')) if (l.Length > 0) sb.Append("- ").Append(l).Append('\n');
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
