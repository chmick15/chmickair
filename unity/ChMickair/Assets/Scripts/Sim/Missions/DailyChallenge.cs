using System;
using System.Collections.Generic;
using System.Globalization;

// Défi du jour (chantier 1b, § 2 quinquies de lecons-ecole-ameliorations.md) : un défi par jour, le même pour tous ce jour-là, tiré dans un
// ensemble de modèles dont chacun est réussi par un pilote scripté (V33DailyChallengeTests). Déterministe : la graine est la DATE LOCALE
// (aaaa-mm-jj) ; aucun hasard de l'exécution. Les modèles reprennent le parcours d'une mission du catalogue ou ont le leur (Id
// « daily:… », hors du catalogue des missions) ; la récompense est celle du jour : DailyChallenges.Coins pièces + le badge « Défi du
// jour » (rangs de série 3, 7 et 30 jours), une seule fois par jour. Les jalons (MissionSteps) guident, comme en mission, sans être
// fatals. Le défi du jour ne paie pas le bilan de vol libre (FlightRewardValues.FreeFlightPays) ; il n'exige aucun brevet (la météo
// et le départ sont imposés, la faisabilité est prouvée par pilote scripté pour chaque modèle). Le défi hebdomadaire est reporté.
// Pur : aucune référence à Unity ; la date est toujours passée par l'appelant (Today du contrôleur, ou une date de test).
namespace ChMickair.Sim
{
    /// <summary>Un modèle de défi du jour : un identifiant stable (sauvegarde, tests) et, soit la mission dont il reprend le parcours
    /// (`BaseId`), soit son propre parcours (Kind, Launch, GatePois, TargetM, Preset, textes).</summary>
    public sealed class DailyModel
    {
        public string Id = "", BaseId = "";
        public MissionKind Kind;
        public string Launch = "", Preset = "", NameKey = "", BriefKey = "";
        public string[] GatePois = Array.Empty<string>();
        public float TargetM;
    }

    /// <summary>Rang du badge « Défi du jour » : 1 = premier défi réussi, 2, 3 et 4 = séries de 3, 7 et 30 jours consécutifs.</summary>
    public static class DailyBadge
    {
        public const int None = 0, First = 1, Streak3 = 2, Streak7 = 3, Streak30 = 4, Max = 4;
        public static readonly int[] StreakDays = { 3, 7, 30 };

        /// <summary>Rang du badge pour une série de `streak` jours (au moins un défi réussi : `any`).</summary>
        public static int TierFor(int streak, bool any)
        {
            if (streak >= 30) return Streak30;
            if (streak >= 7) return Streak7;
            if (streak >= 3) return Streak3;
            return any ? First : None;
        }

        /// <summary>Clé de texte du badge (DAILY_BADGE_n).</summary>
        public static string NameKey(int tier) => "DAILY_BADGE_" + tier;
    }

    public static class DailyChallenges
    {
        /// <summary>Pièces du défi du jour (entre une leçon et une mission, valeur réglable à la revue d'économie).</summary>
        public const int Coins = 10;

        /// <summary>Modèles de défi : six parcours de balises (Cumulus, Brise, Alpages). Tous demandent une action (virer vers la balise) :
        /// un pilote passif ne les réussit pas, un pilote scripté les réussit avec tous leurs jalons (V33DailyChallengeTests). Écartés : les
        /// distances pures (planer droit devant suffit) et le gain d'altitude (en soaring de crête, un pilote passif gagne la hauteur ; en
        /// thermique, aucun pilote scripté ne le réussit encore) : le kind Altitude reste dans les missions.</summary>
        public static List<DailyModel> Models() => new List<DailyModel>
        {
            new DailyModel { Id = "balises_cumulus", BaseId = "gates_cumulus" },
            new DailyModel { Id = "balises_brise", BaseId = "gates_brise" },
            new DailyModel { Id = "aller_retour", BaseId = "aller_retour_cumulus" },
            new DailyModel { Id = "balises_cumulus_inverse", Kind = MissionKind.Gates, Launch = "deco_cumulus", GatePois = new[] { "saint_aile", "atterro_saint_aile" },
                             Preset = "cross_day", NameKey = "DAILY_CUMULUS_REVERSE_NAME", BriefKey = "DAILY_CUMULUS_REVERSE_BRIEF" },
            new DailyModel { Id = "balises_port", Kind = MissionKind.Gates, Launch = "deco_brise", GatePois = new[] { "port_thermique", "atterro_port" },
                             Preset = "cross_day", NameKey = "DAILY_PORT_NAME", BriefKey = "DAILY_PORT_BRIEF" },
            new DailyModel { Id = "balises_alpages", Kind = MissionKind.Gates, Launch = "deco_alpages", GatePois = new[] { "atterro_saint_aile" },
                             Preset = "blue_morning", NameKey = "DAILY_ALPAGES_NAME", BriefKey = "DAILY_ALPAGES_BRIEF" },
        };

        public static DailyModel FindModel(string id)
        {
            foreach (var m in Models()) if (m.Id == id) return m;
            return null;
        }

        /// <summary>Date locale au format de sauvegarde : aaaa-mm-jj.</summary>
        public static string DateKey(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static bool TryParse(string dateKey, out DateTime date)
            => DateTime.TryParseExact(dateKey, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        /// <summary>Numéro du jour (jours depuis le 1er janvier 2020) ; -1 si la date est illisible.</summary>
        public static int DayNumber(string dateKey)
            => TryParse(dateKey, out var d) ? (int)(d.Date - new DateTime(2020, 1, 1)).TotalDays : -1;

        /// <summary>Modèle du jour. Le temps est découpé en cycles de n jours (n = nombre de modèles) : chaque cycle est une
        /// permutation des modèles tirée de la graine du cycle, donc chaque modèle revient une fois par cycle ; au changement de cycle,
        /// le premier modèle n'est jamais celui de la veille. Même date, même modèle, pour tous.</summary>
        public static DailyModel For(string dateKey)
        {
            var models = Models();
            int day = DayNumber(dateKey);
            if (day < 0) return models[0];
            int n = models.Count, cycle = day / n, pos = day % n;
            var order = Permutation(cycle, n);
            if (cycle > 0)
            {
                int yesterday = Permutation(cycle - 1, n)[n - 1];
                if (order[0] == yesterday) { int t = order[0]; order[0] = order[1]; order[1] = t; }
            }
            return models[order[pos]];
        }

        /// <summary>Permutation de 0..n-1 de graine `cycle` (mélange de Fisher-Yates, générateur congruentiel).</summary>
        static int[] Permutation(int cycle, int n)
        {
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = i;
            uint s = unchecked((uint)cycle * 2654435761u + 12345u);
            for (int i = n - 1; i > 0; i--)
            {
                s = unchecked(s * 1664525u + 1013904223u);
                int j = (int)((s >> 8) % (uint)(i + 1));
                int t = a[i]; a[i] = a[j]; a[j] = t;
            }
            return a;
        }

        /// <summary>Défi du jour sous forme de mission jouable (MissionCatalog.Build, jalons, menu) : parcours, météo et heure de la
        /// mission de base, sans brevet exigé, récompense du jour. `Id` : « daily:<modèle> ». Null si la mission de base a disparu.</summary>
        public static MissionDef Def(DailyModel model)
        {
            var d = new MissionDef { Id = "daily:" + model.Id, Daily = true, Licence = "", RewardCoins = Coins };
            if (model.BaseId != "")
            {
                var b = MissionCatalog.Find(model.BaseId);
                if (b == null) return null;
                d.BaseId = b.Id; d.Kind = b.Kind; d.Launch = b.Launch; d.WalkFrom = b.WalkFrom; d.Target = b.Target; d.GatePois = b.GatePois;
                d.TargetM = b.TargetM; d.Preset = b.Preset; d.Hour = b.Hour; d.GateRadiusM = b.GateRadiusM; d.LandToFinish = b.LandToFinish; d.NameKey = b.NameKey; d.BriefKey = b.BriefKey;
                return d;
            }
            d.Kind = model.Kind; d.Launch = model.Launch; d.GatePois = model.GatePois; d.TargetM = model.TargetM; d.Preset = model.Preset;
            d.NameKey = model.NameKey; d.BriefKey = model.BriefKey;
            return d;
        }

        public static MissionDef DefFor(string dateKey) => Def(For(dateKey));
    }

    /// <summary>Résultat d'un défi du jour réussi : récompense payée (une seule fois par jour), série, badge gagné.</summary>
    public readonly struct DailyResult
    {
        /// <summary>Vrai si c'est le premier défi réussi ce jour-là : les pièces et la série comptent.</summary>
        public readonly bool Paid;
        public readonly int Coins, Streak, NewBadgeTier;

        public DailyResult(bool paid, int coins, int streak, int newBadgeTier)
        {
            Paid = paid; Coins = coins; Streak = streak; NewBadgeTier = newBadgeTier;
        }
    }

    /// <summary>Progression du défi du jour, rangée dans les « flags » de la progression (MissionProgress.Daily) : dernier jour réussi,
    /// série en cours et meilleure, total, rang du badge. Une série continue si le dernier jour réussi est la veille ; elle repart à 1
    /// après un jour manqué.</summary>
    public sealed class DailyProgress
    {
        readonly Dictionary<string, object> _d;

        public DailyProgress(Dictionary<string, object> d) { _d = d ?? throw new ArgumentNullException(nameof(d)); }

        /// <summary>Dernier jour réussi (aaaa-mm-jj), « » si aucun.</summary>
        public string LastDate => _d.TryGetValue("last", out var v) && v is string s ? s : "";
        /// <summary>Série enregistrée (au dernier jour réussi).</summary>
        int RawStreak => Int("streak");
        public int BestStreak => Int("best");
        public int Total => Int("total");
        /// <summary>Rang du badge (DailyBadge) : ne baisse jamais, même si la série est rompue.</summary>
        public int BadgeTier => Int("badge");

        int Int(string key) => _d.TryGetValue(key, out var v) && v is double x ? (int)x : 0;

        public bool DoneOn(string date) => LastDate == date && date != "";

        /// <summary>Série en cours vue de `today` : celle du dernier jour réussi s'il est aujourd'hui ou hier, sinon 0.</summary>
        public int StreakAt(string today)
        {
            string last = LastDate;
            if (last == "") return 0;
            if (last == today) return RawStreak;
            return last == Previous(today) ? RawStreak : 0;
        }

        /// <summary>Jour précédent (aaaa-mm-jj) ; « » si la date est illisible.</summary>
        public static string Previous(string date) => DailyChallenges.TryParse(date, out var d) ? DailyChallenges.DateKey(d.AddDays(-1)) : "";

        /// <summary>Enregistre un défi du jour réussi le `today`. Premier du jour : +Coins, série +1 (ou 1 si un jour a été manqué),
        /// badge relevé si la série atteint 3, 7 ou 30 jours. Les suivants du même jour ne paient rien et ne changent rien.</summary>
        public DailyResult Complete(string today)
        {
            if (DoneOn(today)) return new DailyResult(false, 0, RawStreak, 0);
            int streak = LastDate != "" && LastDate == Previous(today) ? RawStreak + 1 : 1;
            _d["last"] = today;
            _d["streak"] = (double)streak;
            _d["total"] = (double)(Total + 1);
            if (streak > BestStreak) _d["best"] = (double)streak;
            int tier = DailyBadge.TierFor(streak, true), old = BadgeTier;
            if (tier > old) _d["badge"] = (double)tier;
            return new DailyResult(true, DailyChallenges.Coins, streak, tier > old ? tier : 0);
        }
    }
}
