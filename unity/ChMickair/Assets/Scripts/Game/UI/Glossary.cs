using System.Collections.Generic;
using System.Text;

// Glossaire des mots du vol (v18, lot A ; v19 : fermeture, décrochage, suspentes, manche à air, arrondi, contre-braquer,
// balise, trim, chute mini, charge alaire, allongement, norme EN, Hike & Fly) : sellette, oreilles, temporiser, accélérateur,
// vario, SIV, PTV, AGL, finesse, thermique, soaring, fœhn, brevet. Textes dans strings.csv : GLOSS_<ID> (le mot), GLOSS_<ID>_DEF (la définition).
// Utilisé par le menu (bouton « Glossaire », liste complète) et par l'infobulle des leçons 1 à 6 (MissionHud).
namespace ChMickair.Game.UI
{
    public static class Glossary
    {
        /// <summary>Identifiants des termes, dans l'ordre d'affichage du menu.</summary>
        public static readonly string[] Terms =
        {
            "SELLETTE", "OREILLES", "TEMPORISER", "ACCELERATEUR", "VARIO", "SIV", "PTV", "AGL", "FINESSE", "THERMIQUE", "SOARING", "FOEHN", "BREVET",
            // v19 : termes de la pratique (fermeture, décrochage, suspentes…) et de la fiche de voile.
            "FERMETURE", "DECROCHAGE", "SUSPENTES", "MANCHE", "ARRONDI", "CONTRE_BRAQUER", "BALISE", "TRIM", "CHUTE_MINI",
            "CHARGE_ALAIRE", "ALLONGEMENT", "NORME_EN", "HIKE_FLY",
            // v22 : mots de la pratique qui manquaient (la dérive du vent, remballer la voile).
            "DERIVE", "REMBALLER",
        };

        /// <summary>Termes utiles pendant les leçons 1 à 6 (infobulle au survol de la leçon).</summary>
        public static readonly string[] LessonTerms = { "SELLETTE", "OREILLES", "TEMPORISER", "ACCELERATEUR", "VARIO" };

        /// <summary>Texte complet du glossaire : « mot — définition » par terme, séparés par une ligne vide.</summary>
        public static string FullText()
        {
            var sb = new StringBuilder();
            foreach (var t in Terms)
            {
                if (sb.Length > 0) sb.Append("\n\n");
                sb.Append("<b>").Append(Loc.Get("GLOSS_" + t)).Append("</b>\n").Append(Loc.Get("GLOSS_" + t + "_DEF"));
            }
            return sb.ToString();
        }

        /// <summary>Infobulle des leçons : les termes de LessonTerms, une ligne chacun (mot en gras, définition courte).</summary>
        public static string LessonTooltip()
        {
            var sb = new StringBuilder();
            foreach (var t in LessonTerms)
            {
                if (sb.Length > 0) sb.Append("\n");
                sb.Append("<b>").Append(Loc.Get("GLOSS_" + t)).Append("</b>  ").Append(Loc.Get("GLOSS_" + t + "_DEF"));
            }
            return sb.ToString();
        }
    }
}
