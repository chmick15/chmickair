using System.Text;

// Le pilote (v22) : sexe (apparence 3D : Homme ou Femme) et nom (16 caractères au plus). Pur.
// Sauvegarde : clé « pilot » de la progression, optionnelle. Une sauvegarde d'avant la v22 n'a pas cette clé : le pilote
// garde les valeurs par défaut (nom « Pilote », apparence Homme), comme avant. La version de la sauvegarde reste 3.
namespace ChMickair.Sim
{
    public enum PilotSex { Man, Woman }

    public static class PilotProfile
    {
        /// <summary>Longueur maximale du nom (caractères).</summary>
        public const int MaxNameLength = 16;
        /// <summary>Nom par défaut (nouvelle partie, anciennes sauvegardes, nom effacé).</summary>
        public const string DefaultName = "Pilote";

        /// <summary>Nettoie un nom saisi : espaces de bord et doubles retirés, caractères de contrôle ignorés, 16 caractères
        /// au plus ; vide → nom par défaut.</summary>
        public static string SanitizeName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return DefaultName;
            var sb = new StringBuilder();
            bool space = false;
            foreach (char c in raw)
            {
                if (char.IsControl(c)) continue;
                if (char.IsWhiteSpace(c))
                {
                    if (sb.Length > 0) space = true;
                    continue;
                }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
            }
            string s = sb.ToString();
            if (s.Length > MaxNameLength) s = s.Substring(0, MaxNameLength).TrimEnd();
            return s.Length == 0 ? DefaultName : s;
        }

        /// <summary>Clé de sauvegarde du sexe : « m » ou « f ».</summary>
        public static string SexKey(PilotSex sex) => sex == PilotSex.Woman ? "f" : "m";

        /// <summary>Remplace le jeton « {pilote} » d'un texte par le nom du pilote (v25.2 : toute l'école et les PNJ passent par
        /// ici, pour qu'aucun jeton ne reste affiché). Sans jeton, le texte est rendu tel quel.</summary>
        public static string Fill(string text, string name) =>
            string.IsNullOrEmpty(text) || !text.Contains("{pilote}") ? text : text.Replace("{pilote}", SanitizeName(name));

        /// <summary>Sexe lu dans la sauvegarde ; tout ce qui n'est pas « f » donne Homme (valeur d'avant la v22).</summary>
        public static PilotSex ParseSex(string key) => key == "f" ? PilotSex.Woman : PilotSex.Man;
    }
}
