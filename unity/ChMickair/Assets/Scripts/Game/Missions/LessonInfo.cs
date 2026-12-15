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
            var model = WingRange.Find(wingKey);
            // Chantier 9 : voile de voltige prêtée en taille M pour les leçons de figures (la Cometa du speedfly garde sa ligne).
            if (lent && wingKey != LessonCatalog.SpeedflyWingModel && model != null)
                return Loc.F("V33N4_FACT_WING_LENT", Loc.Get(model.NameKey), LessonCatalog.AcroLentSize);
            if (lent) return Loc.Get("V33N2_FACT_WING");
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

        /// <summary>L4 : « Tu as raté cette leçon 2 fois d'affilée : (rappel du thème) », à partir du deuxième échec ; vide avant.</summary>
        public static string RepeatLine(LessonDef d)
        {
            if (d == null) return "";
            int fails = new LessonFailLog(PlayerInventory.Shared.Flags).Count(d.Id);
            string key = SchoolCoach.RepeatKey(d, fails);
            return key == "" ? "" : Loc.F("V34L4_REPEAT", fails, Loc.Get(key));
        }

        /// <summary>L4 : conseil du moniteur sur une proposition de leçon suivante (voile hors plage, parakite) ; vide sans conseil.</summary>
        public static string OfferAdviceLine(SchoolOffer o)
            => o == null || o.Kind != SchoolOffer.Next || string.IsNullOrEmpty(o.AdviceKey) ? "" : Loc.F("SCH_ADVICE", Loc.Get(o.AdviceKey));

        /// <summary>L5 : lieu affiché d'une leçon (nom du lieu de départ, ou la boutique pour la leçon qui s'y fait).</summary>
        public static string PlaceOf(LessonDef d, Poi site)
            => d.AtShop ? Loc.Get("V34L5_PLACE") : site == null ? d.Site : Loc.PlaceName(site.Id, site.Name);

        /// <summary>Chantier 9 : lignes de la fiche d'une leçon de figure (physique mesurée, erreurs classiques) ; vide pour les autres leçons.</summary>
        public static List<string> FigureLines(LessonDef d)
        {
            var lines = new List<string>();
            string key = LessonCatalog.FigureTextKey(d.Id);
            if (key == "") return lines;
            lines.Add(Loc.Get(key + "_PHYS"));
            lines.Add(Loc.Get(key + "_MISTAKES"));
            return lines;
        }

        /// <summary>Mesure en direct d'une leçon de figure (G lissé et pic, rotation, hauteur et marge, rappel de la sortie), ou « » :
        /// sous la consigne du panneau de leçon. `step` : index de l'étape courante.</summary>
        public static string AcroLiveText(LessonDef d, int step, Paraglider pg)
        {
            var r = LessonAcroLive.Read(d, step, pg);
            if (!r.Show) return "";
            var parts = new List<string>
            {
                Loc.F("V33N4_LIVE_G", ChMickair.Sim.TextFormat.Decimal(r.G, 1, Loc.Code), ChMickair.Sim.TextFormat.Decimal(r.GPeak, 1, Loc.Code)),
            };
            if (r.RotationDeg >= 1f) parts.Add(Loc.F("V33N4_LIVE_ROT", Mathf.RoundToInt(r.RotationDeg)));
            parts.Add(r.BelowMin && step == 0 ? Loc.F("V33N4_LIVE_HEIGHT_LOW", Mathf.RoundToInt(r.HeightM), Mathf.RoundToInt(r.MinHeightM))
                                              : Loc.F("V33N4_LIVE_HEIGHT", Mathf.RoundToInt(r.HeightM), Mathf.RoundToInt(r.MarginM)));
            string text = string.Join("  ·  ", parts);
            if (r.ReminderKey != "") text += "\n" + Loc.Get(r.ReminderKey);
            return text;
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
