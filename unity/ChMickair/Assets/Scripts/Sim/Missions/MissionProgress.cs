using System;
using System.Collections.Generic;

// Progression de l'école et des missions (jalon 6), rangée dans les « flags » de l'inventaire, donc dans la sauvegarde
// existante (progress.json) : leçons réussies, diplômes (les licences « decollage », « cross », « siv », avec la date
// d'obtention), missions réussies, meilleur score par mission, nombre d'essais, première réussite payée (les pièces ne se
// gagnent qu'une fois), et la proposition du moniteur en attente (v16, School.cs).
// Migration (v16) : une licence du jalon 6 valait `true` ; elle devient une date vide (« » = date inconnue).
// Pure : aucune référence à Unity ; le dictionnaire est celui de Inventory.Flags.
namespace ChMickair.Sim
{
    public sealed class MissionProgress
    {
        /// <summary>Clé de la progression dans Inventory.Flags.</summary>
        public const string FlagKey = "missions";

        readonly Dictionary<string, object> _lessons, _licences, _done, _best, _tries, _paid, _offer, _milestones;

        public MissionProgress(Dictionary<string, object> flags)
        {
            if (flags == null) throw new ArgumentNullException(nameof(flags));
            if (!(flags.TryGetValue(FlagKey, out var o) && o is Dictionary<string, object> root))
            {
                root = new Dictionary<string, object>();
                flags[FlagKey] = root;
            }
            _lessons = Sub(root, "lessons");
            _licences = Sub(root, "licences");
            _done = Sub(root, "done");
            _best = Sub(root, "best");
            _tries = Sub(root, "tries");
            _paid = Sub(root, "paid");
            _offer = Sub(root, "offer");
            _milestones = Sub(root, "milestones");   // chantier 11 : paliers du bilan de vol libre (nombre de fois payés) et records
            _root = root;
            MigrateLicences(_licences);
            MigrateSchool();
        }

        /// <summary>Version du cursus de l'école : 2 (v17, 12 leçons). Une sauvegarde sans version est de la v16.</summary>
        public const int SchoolVersion = 2;

        readonly Dictionary<string, object> _root;

        /// <summary>v17 : une sauvegarde sans version est migrée. Les leçons déjà réussies et les licences (diplômes) sont
        /// gardées telles quelles (les identifiants de leçon de la v16 existent encore) ; une partie neuve reçoit la
        /// proposition initiale du moniteur (leçon 1 : pré-vol). Les vols déjà faits démarrent à zéro.</summary>
        void MigrateSchool()
        {
            if (_root.ContainsKey("version")) return;
            bool empty = _lessons.Count == 0 && _licences.Count == 0 && _done.Count == 0 && _offer.Count == 0 && _tries.Count == 0;
            _root["version"] = (double)SchoolVersion;
            if (empty) SetOffer(new SchoolOffer { Kind = SchoolOffer.Next, LessonId = LessonCatalog.FirstId });
            // Un brevet de pilote déjà obtenu (v16) suppose ses trois vols : l'examen reste ouvert.
            if (_licences.ContainsKey("cross") && Flights < 3) _root["flights"] = 3.0;
        }

        /// <summary>Vols effectués (atterrissages en fin de leçon ou de mission) : l'examen du brevet de pilote en exige 3.</summary>
        public int Flights => _root.TryGetValue("flights", out var v) && v is double d ? (int)d : 0;

        /// <summary>Compte un vol de plus (une leçon ou une mission qui s'est terminée par un atterrissage).</summary>
        public void AddFlight() => _root["flights"] = (double)(Flights + 1);

        /// <summary>Jalon 6 : une licence valait `true`, sans date. Elle devient une date vide (date inconnue).</summary>
        static void MigrateLicences(Dictionary<string, object> licences)
        {
            foreach (var k in new List<string>(licences.Keys))
                if (!(licences[k] is string)) licences[k] = "";
        }

        static Dictionary<string, object> Sub(Dictionary<string, object> root, string key)
        {
            if (root.TryGetValue(key, out var o) && o is Dictionary<string, object> d) return d;
            var n = new Dictionary<string, object>();
            root[key] = n;
            return n;
        }

        /// <summary>Défi du jour (MS5) : dernier jour réussi, série et badge, dans la même progression que les missions.</summary>
        public DailyProgress Daily => new DailyProgress(Sub(_root, "daily"));

        // --- Licences -----------------------------------------------------------------------

        /// <summary>Vrai si la licence est acquise. « » (aucune exigence) est toujours acquise.</summary>
        public bool HasLicence(string name) => string.IsNullOrEmpty(name) || _licences.ContainsKey(name);
        /// <summary>Vrai dès qu'un brevet (licence) est obtenu : l'école reste mise en avant tant que ce n'est pas le cas (v18).</summary>
        public bool HasAnyLicence => _licences.Count > 0;
        /// <summary>Nombre de brevets (licences) obtenus : listé avant « Recommencer depuis le début » (v19).</summary>
        public int LicenceCount => _licences.Count;

        /// <summary>Date d'obtention (aaaa-mm-jj) d'une licence ; « » si elle n'est pas acquise ou si la date est inconnue
        /// (licence de la version précédente). Voir HasLicence pour distinguer les deux.</summary>
        public string LicenceDate(string name) => _licences.TryGetValue(name, out var v) && v is string s ? s : "";

        /// <summary>Accorde une licence (diplôme) à la date `date` (aaaa-mm-jj) ; vrai si elle vient d'être obtenue.</summary>
        public bool GrantLicence(string name, string date = "")
        {
            if (string.IsNullOrEmpty(name) || _licences.ContainsKey(name)) return false;
            _licences[name] = date ?? "";
            return true;
        }

        // --- Proposition du moniteur ----------------------------------------------------------

        /// <summary>Proposition en attente (null si aucune).</summary>
        public SchoolOffer Offer
        {
            get
            {
                if (!(_offer.TryGetValue("kind", out var k) && k is string kind) || kind == "") return null;
                return new SchoolOffer
                {
                    Kind = kind,
                    LessonId = _offer.TryGetValue("lesson", out var l) && l is string ls ? ls : "",
                    AdviceKey = _offer.TryGetValue("advice", out var a) && a is string ast ? ast : "",
                    Announced = _offer.TryGetValue("announced", out var n) && n is bool nb && nb,
                };
            }
        }

        /// <summary>Remplace la proposition en attente (null pour n'en garder aucune).</summary>
        public void SetOffer(SchoolOffer o)
        {
            _offer.Clear();
            if (o == null) return;
            _offer["kind"] = o.Kind;
            _offer["lesson"] = o.LessonId;
            _offer["advice"] = o.AdviceKey ?? "";
            _offer["announced"] = o.Announced;
        }

        /// <summary>Le moniteur est venu proposer la leçon au sol : il ne reviendra pas seul pour cette proposition.</summary>
        public void MarkOfferAnnounced()
        {
            if (_offer.ContainsKey("kind")) _offer["announced"] = true;
        }

        // --- École --------------------------------------------------------------------------

        public bool LessonPassed(string id) => _lessons.ContainsKey(id);

        /// <summary>Marque une leçon réussie ; vrai si c'est la première fois.</summary>
        public bool PassLesson(string id)
        {
            if (_lessons.ContainsKey(id)) return false;
            _lessons[id] = true;
            return true;
        }

        /// <summary>Une leçon est ouverte si elle est réussie (elle le reste), ou si la précédente est réussie, les leçons
        /// exigées aussi (`Requires`) et le nombre de vols atteint (`MinFlights`).</summary>
        public bool LessonUnlocked(LessonDef d, IList<LessonDef> all)
        {
            if (LessonPassed(d.Id)) return true;
            if (Flights < d.MinFlights) return false;
            foreach (var r in d.Requires)
                if (!LessonPassed(r)) return false;
            if (d.Index == 0) return true;
            if (LessonCatalog.IsTrack(d.Tier))
            {
                // V33-LECONS : parcours ajouté : la première leçon s'ouvre avec ses Requires, les suivantes dans le parcours.
                var prev = LessonCatalog.PreviousInTrack(d, all);
                return prev == null || LessonPassed(prev.Id);
            }
            foreach (var l in all)
                if (l.Index == d.Index - 1) return LessonPassed(l.Id);
            return false;
        }


        // --- Bilan de vol libre (chantier 11) -------------------------------------------------

        /// <summary>Nombre de vols libres bilanés.</summary>
        public int FreeFlights => _milestones.TryGetValue("flights", out var v) && v is double d ? (int)d : 0;

        /// <summary>Nombre de fois qu'un palier (« lift_2 »…) a été payé.</summary>
        public int MilestoneCount(string id) => _milestones.TryGetValue(id, out var v) && v is double d ? (int)d : 0;

        /// <summary>Meilleure valeur d'une mesure sur tous les vols libres (0 si aucun).</summary>
        public float FreeBest(MilestoneKind k) => _milestones.TryGetValue("best_" + k.ToString().ToLowerInvariant(), out var v) && v is double d ? (float)d : 0f;

        /// <summary>Enregistre un bilan payé : compte chaque palier, met à jour les records ; renvoie les mesures dont le record
        /// précédent (non nul) est battu. Les pièces sont créditées par l'appelant.</summary>
        public List<MilestoneKind> RecordFlightBilan(FlightBilan b)
        {
            var records = new List<MilestoneKind>();
            _milestones["flights"] = (double)(FreeFlights + 1);
            foreach (var e in b.Earned) _milestones[e.Id] = (double)(MilestoneCount(e.Id) + 1);
            Best(b, MilestoneKind.Lift, b.Summary.GainM, records);
            Best(b, MilestoneKind.Duration, b.Summary.DurationS, records);
            Best(b, MilestoneKind.Relief, b.Summary.ReliefS, records);
            Best(b, MilestoneKind.Distance, b.Summary.DistanceM, records);
            Best(b, MilestoneKind.Thermals, b.Summary.Thermals, records);
            return records;
        }

        void Best(FlightBilan b, MilestoneKind k, float value, List<MilestoneKind> records)
        {
            if (b.Summary.Crashed && !FlightBilans.PaysOnCrash(k)) return;   // un crash ne bat pas de record de distance ou de durée
            float old = FreeBest(k);
            if (value <= old) return;
            _milestones["best_" + k.ToString().ToLowerInvariant()] = (double)value;
            if (old > 0f) records.Add(k);
        }

        // --- Missions -----------------------------------------------------------------------

        /// <summary>Une mission est ouverte quand sa licence est acquise.</summary>
        public bool MissionUnlocked(MissionDef m) => HasLicence(m.Licence);

        public bool MissionDone(string id) => _done.ContainsKey(id);

        /// <summary>Meilleur score réussi (NaN si aucune réussite).</summary>
        public double Best(string id) => _best.TryGetValue(id, out var v) && v is double d ? d : double.NaN;

        public int Tries(string id) => _tries.TryGetValue(id, out var v) && v is double d ? (int)d : 0;

        /// <summary>Vrai si `score` bat `previous` (plus bas = mieux pour les balises, plus haut sinon).</summary>
        public static bool Better(bool lowerIsBetter, double score, double previous)
        {
            if (double.IsNaN(previous)) return true;
            return lowerIsBetter ? score < previous : score > previous;
        }

        /// <summary>Enregistre un essai terminé. Un essai réussi met à jour le meilleur score et la réussite.
        /// `firstPay` : vrai à la première réussite de cette mission (les pièces se gagnent une seule fois).</summary>
        public void Record(MissionDef m, bool success, double score, out bool firstPay)
        {
            firstPay = false;
            _tries[m.Id] = (double)(Tries(m.Id) + 1);
            if (!success) return;
            _done[m.Id] = true;
            if (Better(m.LowerIsBetter, score, Best(m.Id))) _best[m.Id] = score;
            if (!_paid.ContainsKey(m.Id))
            {
                _paid[m.Id] = true;
                firstPay = true;
            }
        }
    }
}
