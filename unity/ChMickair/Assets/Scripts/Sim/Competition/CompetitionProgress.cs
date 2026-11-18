using System;
using System.Collections.Generic;

// Résultats des compétitions (jalon 6), rangés dans les « flags » de l'inventaire, donc dans progress.json.
//   - Records PAR NIVEAU d'IA (v18) : meilleur rang, meilleur score et pièces. Le niveau Débutant garde la clé de la
//     compétition (une sauvegarde v17 y retrouve ses records, comptés comme débutant) ; Confirmé et Expert ont la clé
//     « id@niveau ». Les pièces ne paient que l'AMÉLIORATION du rang, au même niveau.
//   - Inscriptions (v18) : une inscription vaut MaxTries essais (un départ en consomme un ; une manche abandonnée le rend).
//     Renouvelable depuis l'onglet Missions une fois l'organisatrice rencontrée (drapeau « met »). Une inscription v17
//     (valeur booléenne) vaut un essai.
//   - Essais : `tries` compte les manches jouées (tous niveaux) ; `attempts` compte les départs (il sert de numéro
//     d'essai : la météo et les IA d'un essai en dépendent, voir CompetitionCatalog.AttemptSeed).
namespace ChMickair.Sim
{
    public sealed class CompetitionProgress
    {
        /// <summary>Clé dans Inventory.Flags.</summary>
        public const string FlagKey = "competitions";
        /// <summary>Essais d'une inscription (v18).</summary>
        public const int MaxTries = 3;
        /// <summary>Clé des inscriptions, dans la même racine que les résultats (sans collision : un id de compétition).</summary>
        const string RegKey = "_registered";
        /// <summary>Drapeau : l'organisatrice a été rencontrée (renouvellement depuis l'onglet Missions).</summary>
        const string MetKey = "_met";

        readonly Dictionary<string, object> _root;

        public CompetitionProgress(Dictionary<string, object> flags)
        {
            if (flags == null) throw new ArgumentNullException(nameof(flags));
            if (!(flags.TryGetValue(FlagKey, out var o) && o is Dictionary<string, object> r))
            {
                r = new Dictionary<string, object>();
                flags[FlagKey] = r;
            }
            _root = r;
        }

        /// <summary>Clé des records d'un niveau : l'id seul pour le débutant (sauvegardes v17), « id@niveau » sinon.</summary>
        public static string LevelKey(string id, AiLevel level) => level == AiLevel.Beginner ? id : id + "@" + (int)level;

        Dictionary<string, object> Entry(string key)
        {
            if (_root.TryGetValue(key, out var o) && o is Dictionary<string, object> d) return d;
            var n = new Dictionary<string, object>();
            _root[key] = n;
            return n;
        }

        static int IntOf(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) && v is double x ? (int)x : 0;

        Dictionary<string, object> Peek(string key)
            => _root.TryGetValue(key, out var o) ? o as Dictionary<string, object> : null;

        /// <summary>Meilleur rang obtenu à ce niveau (0 = jamais classé).</summary>
        public int BestRank(string id, AiLevel level = AiLevel.Beginner) => IntOf(Peek(LevelKey(id, level)), "best");

        /// <summary>Nombre de manches jouées (tous niveaux).</summary>
        public int Tries(string id) => IntOf(Peek(id), "tries");

        /// <summary>Départs effectués (tous niveaux) : le numéro du prochain essai est Attempts + 1.</summary>
        public int Attempts(string id) => IntOf(Peek(id), "attempts");

        /// <summary>Compte un départ et renvoie son numéro (1, 2, …). Sa météo et les IA en dépendent.</summary>
        public int NextAttempt(string id)
        {
            var e = Entry(id);
            int n = IntOf(e, "attempts") + 1;
            e["attempts"] = (double)n;
            return n;
        }

        /// <summary>Enregistre une manche terminée au rang `rank` (0 = hors classement) à ce niveau. Renvoie les pièces à
        /// verser : la différence de prix avec le meilleur rang précédent de ce niveau, jamais négative. `scale` : multiplicateur
        /// de la compétition ; le niveau multiplie aussi (CompetitionCatalog.LevelPrize).</summary>
        public int Record(string id, int rank, int scale = 1, AiLevel level = AiLevel.Beginner)
        {
            var e = Entry(id);
            e["tries"] = (double)(Tries(id) + 1);
            int previous = BestRank(id, level);
            if (rank <= 0) return 0;
            if (previous != 0 && rank >= previous) return 0;
            var r = Entry(LevelKey(id, level));
            r["best"] = (double)rank;
            return Math.Max(0, CompetitionCatalog.LevelPrizeFor(rank, scale, level) - CompetitionCatalog.LevelPrizeFor(previous, scale, level));
        }

        /// <summary>Meilleur score de la compétition à ce niveau (m, s ou m de total ; NaN = jamais).</summary>
        public double BestScore(string id, AiLevel level = AiLevel.Beginner)
        {
            var d = Peek(LevelKey(id, level));
            return d != null && d.TryGetValue("score", out var b) && b is double v ? v : double.NaN;
        }

        /// <summary>Enregistre un score à ce niveau ; vrai s'il bat le meilleur (plus bas = mieux pour la précision et la course).</summary>
        public bool RecordScore(string id, double score, bool lowerIsBetter, AiLevel level = AiLevel.Beginner)
        {
            double best = BestScore(id, level);
            bool better = double.IsNaN(best) || (lowerIsBetter ? score < best : score > best);
            if (better) Entry(LevelKey(id, level))["score"] = score;
            return better;
        }

        // --- Inscriptions (auprès de l'organisateur) -----------------------------------------

        /// <summary>Essais restants de l'inscription à la compétition (0 = pas inscrit).</summary>
        public int Remaining(string id)
        {
            if (!_regs().TryGetValue(id, out var v)) return 0;
            if (v is double d) return Math.Max(0, Math.Min(MaxTries, (int)d));
            return v is bool b && b ? 1 : 0;   // inscription v17 : un essai
        }

        /// <summary>Inscrit (ou réinscrit) : l'inscription vaut MaxTries essais.</summary>
        public void Register(string id) => _regs()[id] = (double)MaxTries;

        /// <summary>Consomme un essai au départ de la manche ; vrai si l'inscription existait.</summary>
        public bool Consume(string id)
        {
            int n = Remaining(id);
            if (n <= 0) return false;
            if (n - 1 <= 0) _regs().Remove(id);
            else _regs()[id] = (double)(n - 1);
            return true;
        }

        /// <summary>Règle unique des essais (v20, CP_ATTEMPT_RULE) : l'essai est consommé au départ de la manche (le
        /// lancement). Une manche arrêtée (rangement, téléportation, fermeture du jeu) AVANT le signal de départ rend
        /// l'essai ; après le signal, il est perdu. Pure.</summary>
        public static bool RefundsOnStop(RunPhase phase) => phase == RunPhase.Countdown;

        /// <summary>Rend un essai (manche abandonnée avant le signal de départ) : l'inscription ne dépasse pas MaxTries.
        /// v20 : le numéro d'essai revient avec lui, donc la prochaine tentative reprend la même graine (météo et IA) :
        /// relancer ne donne pas une autre météo.</summary>
        public void Refund(string id)
        {
            int n = Remaining(id);
            _regs()[id] = (double)Math.Min(MaxTries, n + 1);
            var e = Entry(id);
            int attempts = IntOf(e, "attempts");
            if (attempts > 0) e["attempts"] = (double)(attempts - 1);
        }

        /// <summary>Inscrit à au moins un essai.</summary>
        public bool Registered(string id) => Remaining(id) > 0;

        /// <summary>L'organisatrice a été rencontrée : le renouvellement est possible depuis l'onglet Missions.</summary>
        public bool Met => _root.TryGetValue(MetKey, out var v) && v is bool b && b;

        /// <summary>Marque l'organisatrice comme rencontrée (première visite à son abri).</summary>
        public void MarkMet() => _root[MetKey] = true;

        Dictionary<string, object> _regs()
        {
            if (_root.TryGetValue(RegKey, out var o) && o is Dictionary<string, object> d) return d;
            var n = new Dictionary<string, object>();
            _root[RegKey] = n;
            return n;
        }
    }
}
