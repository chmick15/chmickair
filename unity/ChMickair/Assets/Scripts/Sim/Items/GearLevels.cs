using System;
using System.Collections.Generic;
using System.Globalization;

// Niveaux de l'équipement et du pilote (v30). Pur : les textes passent par des clés (tr) et les nombres par un
// formateur (num), fournis par l'interface ; les tests utilisent des traductions neutres.
//
// Quatre niveaux, du plus simple au plus exigeant : Basique, Intermédiaire, Avancé, Expert.
//   - Voile : le niveau du pilote qu'elle demande (sa fiche « niveau conseillé ») : Basique (élève, sans brevet),
//     Intermédiaire (brevet initial), Avancé (brevet de pilote), Expert (formation SIV).
//   - Pilote : le plus haut brevet obtenu (MissionProgress) : 0 sans brevet, 1 brevet initial (« décollage »),
//     2 brevet de pilote (« cross »), 3 formation SIV (« siv »). Les leçons réussies mènent à ces brevets.
//   - Sellette, vêtements et accessoires : niveau propre à chaque article (table ci-dessous), affiché dans la boutique
//     et dans le sac. Seule la sellette a des effets de vol (HarnessSpec) ; le reste est informatif (poids, effet existant).
// Une voile au-dessus du niveau du pilote n'est pas interdite : elle est signalée au décollage et à l'achat.
namespace ChMickair.Sim
{
    /// <summary>Niveau d'un article, d'une voile demandée ou d'un pilote (ordre croissant).</summary>
    public enum GearLevel { Basic = 0, Intermediate = 1, Advanced = 2, Expert = 3 }

    public static class GearLevels
    {
        /// <summary>Clé de texte du niveau (« GEAR_LEVEL_0 » … « GEAR_LEVEL_3 »).</summary>
        public static string LevelKey(GearLevel level) => "GEAR_LEVEL_" + (int)level;

        /// <summary>Clé de texte du niveau de pilote, nom court (« PILOT_LEVEL_0 » : « élève (sans brevet) »…).</summary>
        public static string PilotKey(GearLevel level) => "PILOT_LEVEL_" + (int)level;

        /// <summary>Clé de texte de ce qu'exige un niveau de voile (« PILOT_NEED_1 » : « le brevet initial »…). Basique : rien.</summary>
        public static string NeedKey(GearLevel level) => "PILOT_NEED_" + (int)level;

        /// <summary>Niveau de pilote selon ses brevets : le plus haut obtenu (siv 3, cross 2, décollage 1, sinon 0).</summary>
        public static GearLevel PilotLevel(MissionProgress progress)
        {
            if (progress == null) return GearLevel.Basic;
            // HasLicence(nom) : vrai si le brevet est obtenu (un nom vide, « aucune licence », donne vrai : on ne le teste pas).
            if (progress.HasLicence("siv")) return GearLevel.Expert;
            if (progress.HasLicence("cross")) return GearLevel.Advanced;
            if (progress.HasLicence("decollage")) return GearLevel.Intermediate;
            return GearLevel.Basic;
        }

        /// <summary>Niveau de pilote d'un inventaire (ses brevets).</summary>
        public static GearLevel PilotLevel(Inventory inv) => inv == null ? GearLevel.Basic : PilotLevel(new MissionProgress(inv.Flags));

        /// <summary>Niveau demandé par une voile, selon le modèle (clé WingRange) : fiche « niveau conseillé ».</summary>
        public static GearLevel WingLevel(string wingModelKey)
        {
            switch (wingModelKey)
            {
                case "niko_prado":
                case "piej_randa":
                case "niko_zenith":                             // concordance v33 : modèles de la soufflerie (GitHub « v27 »)
                case "niko_duo":
                    return GearLevel.Intermediate;              // brevet initial
                case "piej_cross":
                case "piej_ruta":
                case "piej_vieja":
                case "nanard_brisa":
                case "nanard_zephyr":
                case "chmick_vortex":
                case "piej_alize":
                case "chmick_epure":
                    return GearLevel.Advanced;                  // brevet de pilote
                case "nanard_soar":
                case "nanard_mini":
                case "chmick_acro":
                case "chmick_pivot":
                case "chmick_cometa":
                case "piej_boree":
                case "nanard_sprint":
                case "nanard_volta":
                case "chmick_javelot":
                    return GearLevel.Expert;                    // formation SIV
                default:
                    return GearLevel.Basic;                     // école, Tranquila, Niko Bio (départ)
            }
        }

        /// <summary>Niveau d'un article de la boutique : voile (niveau du modèle), sellette, vêtement ou accessoire.</summary>
        public static GearLevel LevelOf(ShopArticle a)
        {
            if (a == null) return GearLevel.Basic;
            if (a.IsWing) return WingLevel(a.ModelKey);
            if (a.IsAccessory) return AccessoryLevel(a.Id);
            return ClothingLevel(a.ModelKey);
        }

        /// <summary>Niveau d'un accessoire (identifiant de l'article).</summary>
        public static GearLevel AccessoryLevel(string id)
        {
            switch (id)
            {
                case "acc_vario":
                case "acc_radio":
                case "acc_boussole":
                case "acc_sac":
                    return GearLevel.Intermediate;   // vario de poignet, radio, boussole, sac léger
                case "acc_gps":
                    return GearLevel.Advanced;       // GPS : carte, repère, finesse requise en vol
                default:
                    return GearLevel.Basic;          // anémomètre, gourde, lunettes, lampe, sifflet
            }
        }

        /// <summary>Niveau d'un vêtement, de marche ou de vol (clé de modèle ClothingRange).</summary>
        public static GearLevel ClothingLevel(string modelKey)
        {
            switch (modelKey)
            {
                case "harness_light":
                case "jacket_pro":
                case "helmet_pro":
                case "gloves_thermo":
                case "pants_tech":
                case "softshell_std":
                case "softshell_doudoune":
                case "neck_fleece":
                    return GearLevel.Intermediate;
                case "harness_airbag":
                case "harness_cocoon":
                case "shoes_hike":
                case "rescue_std":
                    return GearLevel.Advanced;
                case "harness_race":
                    return GearLevel.Expert;
                default:
                    return GearLevel.Basic;
            }
        }

        /// <summary>Voile au-dessus du niveau du pilote : vrai si le niveau demandé dépasse celui du pilote.</summary>
        public static bool AboveLevel(GearLevel wing, GearLevel pilot) => wing > pilot;

        /// <summary>Avertissement « voile au-dessus de ton niveau » (texte par clés) ; null si la voile convient.
        /// tr : traduction d'une clé ; l'avertissement contient ce qu'elle demande et le niveau du pilote.</summary>
        public static string WingWarning(string wingModelKey, GearLevel pilot, Func<string, string> tr)
        {
            var need = WingLevel(wingModelKey);
            if (!AboveLevel(need, pilot)) return null;
            return Fill(tr("WING_LEVEL_WARN"), tr(NeedKey(need)), tr(PilotKey(pilot)));
        }

        /// <summary>Effets de vol d'une sellette, en clair (« traînée −7 % », « finesse +0,3 », « protection +15 % »…).
        /// Une ligne par effet non nul. tr : traduction d'une clé (GEAR_FX_*) ; signed(valeur, décimales) : nombre signé
        /// dans la langue de l'interface. Référence (standard) : aucune ligne.</summary>
        public static List<string> HarnessEffects(HarnessSpec h, Func<string, string> tr, Func<float, int, string> signed)
        {
            var lines = new List<string>();
            if (h.DragFactor != 1f)
                lines.Add(Fmt(tr("GEAR_FX_DRAG"), signed(h.DragPct, 0)));
            float gain = h.DisplayGlideGain;
            if (Math.Abs(gain) >= 0.05f)
                lines.Add(Fmt(tr("GEAR_FX_FINESSE"), signed(gain, 1)));
            if (h.ShiftGain != 1f)
                lines.Add(Fmt(tr("GEAR_FX_SHIFT"), signed(h.ShiftPct, 0)));
            if (h.RollDamping > 0f)
                lines.Add(Fmt(tr("GEAR_FX_ROLL"), signed(h.RollDamping, 2)));
            if (h.ImpactFactor != 1f)
                lines.Add(Fmt(tr("GEAR_FX_PROTECT"), signed(h.ProtectionPct, 0)));
            return lines;
        }

        static string Fmt(string template, string arg) => Fill(template, arg);

        /// <summary>Remplit les « %s » d'un texte de strings.csv, dans l'ordre (même convention que Loc.Format).</summary>
        public static string Fill(string template, params string[] args)
        {
            if (template == null) return "";
            var sb = new System.Text.StringBuilder(template);
            int next = 0;
            for (int i = 0; i < sb.Length - 1 && next < args.Length; i++)
                if (sb[i] == '%' && sb[i + 1] == 's')
                {
                    sb.Remove(i, 2).Insert(i, args[next++] ?? "");
                    i += (args[next - 1] ?? "").Length - 1;
                }
            return sb.ToString();
        }
    }
}
