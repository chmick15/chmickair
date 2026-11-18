using System.Globalization;
using System.Text;
using ChMickair.Game.Missions;
using ChMickair.Game.UI;
using ChMickair.Sim;

// Textes de l'organisateur des compétitions (jalon 16) : liste des épreuves (format, licence) et palmarès (meilleur rang
// et meilleur score de chacune). Le texte est construit ici, côté jeu, parce qu'il a besoin de la traduction.
namespace ChMickair.Game.Competition
{
    public static class CompetitionInfo
    {
        /// <summary>Liste des compétitions de la vallée : nom, genre d'épreuve et licence exigée.</summary>
        public static string List()
        {
            var sb = new StringBuilder(Loc.Get("CP_LIST_HEAD"));
            foreach (var d in CompetitionCatalog.All())
            {
                sb.Append('\n');
                sb.Append(Loc.F("CP_LIST_LINE", Loc.Get(d.NameKey), Loc.Get(KindKey(d.Kind)), Loc.Get(MissionText.LicenceKey(d.Licence))));
            }
            return sb.ToString();
        }

        /// <summary>Palmarès : meilleur rang et meilleur score de chaque compétition déjà disputée, PAR NIVEAU d'IA (v18).</summary>
        public static string Palmares()
        {
            var progress = new CompetitionProgress(PlayerInventory.Shared.Flags);
            var sb = new StringBuilder();
            bool any = false;
            foreach (var d in CompetitionCatalog.All())
            {
                if (sb.Length > 0) sb.Append('\n');
                bool played = false;
                foreach (AiLevel level in new[] { AiLevel.Beginner, AiLevel.Confirmed, AiLevel.Expert })
                {
                    int rank = progress.BestRank(d.Id, level);
                    double best = progress.BestScore(d.Id, level);
                    if (rank <= 0 && double.IsNaN(best)) continue;
                    if (played) sb.Append('\n');
                    played = true;
                    any = true;
                    string score = double.IsNaN(best) ? "—" : ScoreText(d, best);
                    sb.Append(Loc.F("CP_RESULTS_LINE", Loc.Get(d.NameKey) + " · " + Loc.Get(AiLevels.KeyOf(level)), rank, score));
                }
                if (!played) sb.Append(Loc.F("CP_RESULTS_NONE", Loc.Get(d.NameKey)));
            }
            if (!any) return Loc.Get("CP_RESULTS_EMPTY") + "\n" + sb;
            return sb.ToString();
        }

        /// <summary>Score lisible selon le genre : temps (course, durée), distance (précision, distance).</summary>
        public static string ScoreText(CompetitionDef d, double value)
        {
            switch (d.Kind)
            {
                case CompetitionKind.Precision: return CompetitionHud.Score(value);
                case CompetitionKind.Distance: return UiKit.Km((float)value);
                default: return CompetitionHud.Clock(value);
            }
        }

        static string KindKey(CompetitionKind k)
        {
            switch (k)
            {
                case CompetitionKind.Precision: return "CP_KIND_PRECISION";
                case CompetitionKind.Distance: return "CP_KIND_DISTANCE";
                case CompetitionKind.Endurance: return "CP_KIND_ENDURANCE";
                default: return "CP_KIND_RACE";
            }
        }
    }
}
