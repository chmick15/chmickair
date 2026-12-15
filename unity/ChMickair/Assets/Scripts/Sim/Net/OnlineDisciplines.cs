using System;
using System.Collections.Generic;

// Les cinq disciplines en ligne (docs/fr/regles-disciplines-en-ligne.md § 1) : catalogue, bornes de réglage, construction de
// l'épreuve (`CompetitionDef`) d'une salle à partir de sa config, et points de classement (§ 1.6). Pur : testé hors Unity.
namespace ChMickair.Sim
{
    public sealed class DisciplineInfo
    {
        public string Id = "", NameKey = "", DescKey = "";
        /// <summary>Épreuves proposées (ids de `CompetitionCatalog.OnlineEvents`) ; la première est celle par défaut.</summary>
        public string[] Events = Array.Empty<string>();
        /// <summary>Durées proposées au lobby (s) : la première est celle par défaut ; vide = bornes libres.</summary>
        public int[] DurationChoices = Array.Empty<int>();
        public bool HasLaps;
    }

    public static class OnlineDisciplines
    {
        public static readonly DisciplineInfo[] All =
        {
            new DisciplineInfo { Id = "speedfly", NameKey = "DIS_SPEEDFLY", DescKey = "DIS_SPEEDFLY_DESC",
                Events = new[] { "speedfly_vitesse", "speedfly_slalom", "speedfly_precision" }, DurationChoices = new[] { 60, 90, 120, 180, 300 } },
            new DisciplineInfo { Id = "altitude", NameKey = "DIS_ALTITUDE", DescKey = "DIS_ALTITUDE_DESC",
                Events = new[] { "altitude" }, DurationChoices = new[] { 180, 300 } },
            new DisciplineInfo { Id = "slalom", NameKey = "DIS_SLALOM", DescKey = "DIS_SLALOM_DESC",
                Events = new[] { "slalom" }, DurationChoices = new[] { 300, 180, 600 }, HasLaps = true },
            new DisciplineInfo { Id = "soaring", NameKey = "DIS_SOARING", DescKey = "DIS_SOARING_DESC",
                Events = new[] { "soaring" }, DurationChoices = new[] { 300, 180, 600 } },
            new DisciplineInfo { Id = "precision", NameKey = "DIS_PRECISION", DescKey = "DIS_PRECISION_DESC",
                Events = new[] { "precision" }, DurationChoices = new[] { 180, 120, 300 } },
        };

        public static DisciplineInfo Find(string id)
        {
            foreach (var d in All) if (d.Id == id) return d;
            return null;
        }

        /// <summary>Discipline d'une épreuve en ligne (« » si inconnue).</summary>
        public static string DisciplineOf(string eventId)
        {
            foreach (var d in All) foreach (var e in d.Events) if (e == eventId) return d.Id;
            return "";
        }

        /// <summary>Bornes de durée (s) d'une épreuve : spec § 1.1 à § 1.5.</summary>
        public static void DurationBounds(string eventId, out int min, out int max, out int def)
        {
            switch (eventId)
            {
                case "speedfly_vitesse": min = 60; max = 300; def = 120; break;
                case "speedfly_slalom": min = 60; max = 300; def = 90; break;
                case "speedfly_precision": min = 60; max = 300; def = 120; break;
                case "altitude": min = 60; max = 600; def = 180; break;
                case "slalom": min = 60; max = 600; def = 300; break;
                case "soaring": min = 120; max = 600; def = 300; break;
                default: min = 120; max = 300; def = 180; break;   // précision
            }
        }

        /// <summary>Épreuve effective d'une config : `EventId` s'il est de la discipline, sinon la première de la discipline.</summary>
        public static string EventOf(NetSessionConfig cfg)
        {
            var d = Find(cfg.Discipline) ?? Find("precision");
            foreach (var e in d.Events) if (e == cfg.EventId) return e;
            return d.Events[0];
        }

        /// <summary>L'épreuve de la salle, réglée par la config (durée bornée, tours 1 à 3, manches 1 à 3) ; null si la discipline est inconnue.</summary>
        public static CompetitionDef BuildDef(NetSessionConfig cfg)
        {
            if (cfg == null || Find(cfg.Discipline) == null) return null;
            var def = CompetitionCatalog.FindOnline(EventOf(cfg));
            if (def == null) return null;
            DurationBounds(def.Id, out int min, out int max, out int dflt);
            int dur = cfg.DurationS <= 0 ? dflt : Math.Max(min, Math.Min(max, cfg.DurationS));
            def.TimeLimitS = dur;
            def.Rounds = 1;   // les manches se jouent une par une (OnlineRound) ; le classement général est ici
            if (def.LoopGates > 0) def.Laps = Math.Max(1, Math.Min(3, cfg.Laps));
            return def;
        }

        /// <summary>Argument du nom de l'épreuve (« %d min » ou « %d tours »), 0 s'il n'en a pas.</summary>
        public static int NameArg(CompetitionDef def)
        {
            switch (def.NameKey)
            {
                case "CP_ALTITUDE_NAME":
                case "CP_SOARING_NAME": return (int)Math.Round(def.TimeLimitS / 60f);
                case "CP_SLALOM_NAME": return def.Laps;
                default: return 0;
            }
        }

        /// <summary>Voile imposée (mini-voiles du speedfly) ou la voile du pilote ; la Niko École si le modèle est vide.</summary>
        public static string WingFor(CompetitionDef def, NetPilotEntry entry, int index)
        {
            if (def.Id.StartsWith("speedfly", StringComparison.Ordinal))
            {
                foreach (var w in CompetitionCatalog.MiniWings) if (w == entry.WingModel) return w;
                return CompetitionCatalog.MiniWings[index % CompetitionCatalog.MiniWings.Length];
            }
            return string.IsNullOrEmpty(entry.WingModel) ? "niko_ecole" : entry.WingModel;
        }

        /// <summary>Plus petit est meilleur (chrono, distance au centre) ; sinon plus grand (gain, temps en l'air).</summary>
        public static bool LowerIsBetter(CompetitionKind kind) => kind == CompetitionKind.Race || kind == CompetitionKind.Precision;

        /// <summary>Unité du score : « s » (temps), « m » (distance, gain).</summary>
        public static string Unit(CompetitionKind kind) => kind == CompetitionKind.Race || kind == CompetitionKind.Endurance ? "s" : "m";
    }

    /// <summary>Classement général d'une manche à trois (§ 1.6) : points par rang, cumul, départage au meilleur score de manche.</summary>
    public sealed class OnlineScoreboard
    {
        /// <summary>Points d'une manche selon le rang (1er à 6e).</summary>
        public static readonly int[] RankPoints = { 10, 8, 6, 4, 2, 1 };

        public sealed class Row
        {
            public string Name = "";
            public bool IsHuman;
            public int Rank;
            public int Total;
            /// <summary>Score de chaque manche jouée (NaN : hors course) et points de manche.</summary>
            public readonly List<double> Values = new List<double>();
            public readonly List<int> Points = new List<int>();
            public readonly List<int> RoundRanks = new List<int>();
        }

        readonly CompetitionKind _kind;
        readonly List<Row> _rows = new List<Row>();
        public int RoundsPlayed { get; private set; }

        public OnlineScoreboard(CompetitionKind kind) { _kind = kind; }

        public static int PointsFor(int rank) => rank >= 1 && rank <= RankPoints.Length ? RankPoints[rank - 1] : 0;

        Row RowOf(string name, bool human)
        {
            foreach (var r in _rows) if (r.Name == name) return r;
            var row = new Row { Name = name, IsHuman = human };
            // Une ligne créée à la 2e manche rattrape les manches passées (0 point).
            for (int i = 0; i < RoundsPlayed; i++) { row.Values.Add(double.NaN); row.Points.Add(0); row.RoundRanks.Add(0); }
            _rows.Add(row);
            return row;
        }

        /// <summary>Ajoute une manche terminée : classement du moteur ; `abandoned` = noms hors course volontaire (0 point).</summary>
        public void AddRound(IList<Standing> ranking, ICollection<string> abandoned)
        {
            foreach (var s in ranking)
            {
                var row = RowOf(s.Entrant.Name, s.Entrant.IsHuman || s.Entrant.IsPlayer);
                bool abandonedNow = abandoned != null && abandoned.Contains(s.Entrant.Name);
                bool eligible;
                switch (_kind)
                {
                    case CompetitionKind.Race: eligible = s.Status == StandingStatus.Finished; break;       // arrivé seulement
                    case CompetitionKind.Precision: eligible = s.Status == StandingStatus.Landed; break;   // posé seulement
                    default: eligible = true; break;   // durée, gain : le score du moment compte
                }
                if (abandonedNow) eligible = false;
                int pts = eligible ? PointsFor(s.Rank) : 0;
                double v = eligible || _kind == CompetitionKind.Altitude || _kind == CompetitionKind.Endurance ? s.Value : double.NaN;
                if (abandonedNow) v = double.NaN;
                row.Values.Add(v);
                row.Points.Add(pts);
                row.RoundRanks.Add(s.Rank);
                row.Total += pts;
            }
            RoundsPlayed++;
        }

        /// <summary>Lignes de la dernière manche, dans l'ordre du rang de manche.</summary>
        public List<Row> LastRound()
        {
            var list = new List<Row>(_rows);
            int idx = RoundsPlayed - 1;
            list.Sort((a, b) => idx < 0 ? 0 : a.RoundRanks[idx].CompareTo(b.RoundRanks[idx]));
            return list;
        }

        /// <summary>Classement général : total décroissant, puis meilleur score de manche ; sinon ex æquo (même rang).</summary>
        public List<Row> Final()
        {
            var list = new List<Row>(_rows);
            // Tri stable : l'ordre d'arrivée des lignes départage l'affichage, pas le rang.
            var order = new List<KeyValuePair<int, Row>>();
            for (int i = 0; i < list.Count; i++) order.Add(new KeyValuePair<int, Row>(i, list[i]));
            order.Sort((a, b) =>
            {
                int c = b.Value.Total.CompareTo(a.Value.Total);
                if (c != 0) return c;
                c = CompareBest(a.Value, b.Value);
                return c != 0 ? c : a.Key.CompareTo(b.Key);
            });
            var result = new List<Row>();
            for (int i = 0; i < order.Count; i++)
            {
                var r = order[i].Value;
                r.Rank = i == 0 ? 1 : (order[i - 1].Value.Total == r.Total && CompareBest(order[i - 1].Value, r) == 0 ? order[i - 1].Value.Rank : i + 1);
                result.Add(r);
            }
            return result;
        }

        /// <summary>Meilleur score de manche : négatif si `a` est meilleur ; une ligne sans score valable perd.</summary>
        int CompareBest(Row a, Row b)
        {
            double ba = Best(a), bb = Best(b);
            bool na = double.IsNaN(ba), nb = double.IsNaN(bb);
            if (na || nb) return na == nb ? 0 : na ? 1 : -1;
            if (ba == bb) return 0;
            return (OnlineDisciplines.LowerIsBetter(_kind) ? ba < bb : ba > bb) ? -1 : 1;
        }

        double Best(Row r)
        {
            double best = double.NaN;
            foreach (var v in r.Values)
            {
                if (double.IsNaN(v)) continue;
                if (double.IsNaN(best) || (OnlineDisciplines.LowerIsBetter(_kind) ? v < best : v > best)) best = v;
            }
            return best;
        }
    }
}
