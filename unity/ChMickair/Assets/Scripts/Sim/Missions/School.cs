using System;
using System.Collections.Generic;
using System.Numerics;

// École de parapente (v16) : le moniteur, l'état des leçons, la proposition en attente (la leçon suivante après une
// réussite, la reprise avec un conseil après un échec), les diplômes (ce sont les licences de la progression, nommées
// autrement) et l'emplacement de l'école. Pure : aucune référence à Unity ; les textes sont des clés, résolues côté jeu.
namespace ChMickair.Sim
{
    /// <summary>État d'une leçon, tel que le moniteur et le menu l'affichent.</summary>
    public enum LessonState { Locked, Available, Passed }

    /// <summary>Proposition du moniteur en attente : la leçon suivante (« next ») ou une reprise (« retry », avec un conseil).
    /// `Announced` : vrai une fois que le moniteur est venu la proposer au sol (il ne revient pas seul une deuxième fois).</summary>
    public sealed class SchoolOffer
    {
        public const string Next = "next", Retry = "retry";
        public string Kind = "", LessonId = "", AdviceKey = "";
        public bool Announced;
    }

    /// <summary>Résultat d'une leçon, tel que le moniteur le dit au sol (v24, fenêtre automatique). Réussite : `Offer` est la
    /// suite proposée ; sans offre, `Next` est la leçon suivante (verrouillée, avec `Blocked` pour la raison), ou rien à la fin
    /// de l'école. Échec : `Offer` est la reprise, avec son conseil. `Licence` : brevet obtenu à cette réussite, « » sinon.</summary>
    public sealed class SchoolResult
    {
        public bool Passed;
        public LessonDef Lesson;
        public string Licence = "", FailKey = "";
        public SchoolOffer Offer;
        public LessonDef Next;
        public LessonBlock Blocked;
    }

    /// <summary>Diplôme : une licence de la progression (decollage, cross, siv), délivrée par une leçon.</summary>
    public sealed class DiplomaDef
    {
        public string Licence = "";
        public string LessonId = "", LessonNameKey = "";
        public int LessonIndex;
    }

    /// <summary>Ce qui bloque une leçon verrouillée : la leçon précédente ou une leçon exigée (`Lesson`), ou les vols
    /// manquants (`Have` sur `Need`). Aucun blocage : `Kind` = None.</summary>
    public enum BlockKind { None, Lesson, Flights }

    public readonly struct LessonBlock
    {
        public readonly BlockKind Kind;
        /// <summary>Leçon à réussir d'abord (Kind = Lesson).</summary>
        public readonly LessonDef Lesson;
        /// <summary>Vols effectués et vols exigés (Kind = Flights).</summary>
        public readonly int Have, Need;

        public LessonBlock(BlockKind kind, LessonDef lesson, int have, int need)
        {
            Kind = kind; Lesson = lesson; Have = have; Need = need;
        }
    }

    public static class School
    {
        /// <summary>Identifiant du PNJ moniteur (Npcs) ; sa maison (Building.Group) est l'école.</summary>
        public const string MonitorId = "moniteur";

        public static LessonState StateOf(LessonDef d, MissionProgress p, IList<LessonDef> all)
        {
            if (p.LessonPassed(d.Id)) return LessonState.Passed;
            return p.LessonUnlocked(d, all) ? LessonState.Available : LessonState.Locked;
        }

        public static LessonDef NextLesson(LessonDef d, IList<LessonDef> all)
        {
            // V33-LECONS : dans un parcours ajouté, la suivante du parcours ; le cursus d'origine ne mène pas aux parcours.
            if (LessonCatalog.IsTrack(d.Tier)) return LessonCatalog.NextInTrack(d, all);
            foreach (var l in all) if (l.Index == d.Index + 1 && !LessonCatalog.IsTrack(l.Tier)) return l;
            return null;
        }

        public static LessonDef Find(string id, IList<LessonDef> all)
        {
            foreach (var l in all) if (l.Id == id) return l;
            return null;
        }

        /// <summary>Après une réussite : la leçon suivante, si elle reste à faire (rien à proposer à la fin de l'école).</summary>
        public static SchoolOffer AfterPass(LessonDef d, MissionProgress p, IList<LessonDef> all)
        {
            var next = NextLesson(d, all);
            if (next == null || p.LessonPassed(next.Id) || !p.LessonUnlocked(next, all)) return null;
            return new SchoolOffer { Kind = SchoolOffer.Next, LessonId = next.Id };
        }

        /// <summary>Pièces d'une réussite de leçon (v18) : `firstPass` (première réussite, une seule fois) apporte
        /// RewardCoins ; `licenceGranted` (brevet obtenu pour la première fois) apporte LicenceBonus.</summary>
        public static int PassReward(LessonDef d, bool firstPass, bool licenceGranted)
            => (firstPass ? d.RewardCoins : 0) + (licenceGranted ? d.LicenceBonus : 0);

        /// <summary>La condition manquante d'une leçon verrouillée, dans l'ordre où le moniteur la vérifie : la leçon
        /// précédente, puis les leçons exigées, puis les vols (v18 : « Brevet : 3 vols (2/3) »). Une leçon ouverte ou
        /// réussie n'a aucun blocage.</summary>
        public static LessonBlock BlockOf(LessonDef d, MissionProgress p, IList<LessonDef> all)
        {
            if (p.LessonUnlocked(d, all)) return new LessonBlock(BlockKind.None, null, 0, 0);
            if (LessonCatalog.IsTrack(d.Tier))
            {
                var prev = LessonCatalog.PreviousInTrack(d, all);
                if (prev != null && !p.LessonPassed(prev.Id)) return new LessonBlock(BlockKind.Lesson, prev, 0, 0);
            }
            else if (d.Index > 0)
                foreach (var l in all)
                    if (l.Index == d.Index - 1 && !p.LessonPassed(l.Id)) return new LessonBlock(BlockKind.Lesson, l, 0, 0);
            foreach (var r in d.Requires)
                if (!p.LessonPassed(r)) return new LessonBlock(BlockKind.Lesson, Find(r, all), 0, 0);
            if (p.Flights < d.MinFlights) return new LessonBlock(BlockKind.Flights, null, p.Flights, d.MinFlights);
            return new LessonBlock(BlockKind.None, null, 0, 0);
        }

        /// <summary>Le moniteur vient proposer la suite (une fois) : à pied, à portée de sa voix (donc à l'école), et une
        /// proposition qu'il n'a pas encore faite. Ailleurs, il ne bouge pas : seul son menu répond, près de lui.</summary>
        public static bool ComesToSuggest(SchoolOffer offer, bool onFoot, bool nearMonitor) =>
            onFoot && nearMonitor && offer != null && !offer.Announced;

        /// <summary>Proposition initiale, à la première rencontre avec le moniteur : la première leçon (pré-vol).
        /// Le joueur peut l'ignorer ; elle reste en attente tant qu'une leçon n'a pas été réussie ou ratée.</summary>
        public static SchoolOffer FirstOffer() => new SchoolOffer { Kind = SchoolOffer.Next, LessonId = LessonCatalog.FirstId };

        /// <summary>Après un échec : reprendre la même leçon, avec le conseil qui correspond à la cause.</summary>
        public static SchoolOffer AfterFail(LessonDef d, string failKey)
            => new SchoolOffer { Kind = SchoolOffer.Retry, LessonId = d.Id, AdviceKey = AdviceOf(failKey) };

        /// <summary>Ce que le moniteur dit au sol après une leçon (v24). À appeler une fois la progression à jour (réussite
        /// enregistrée, brevet accordé) : `licence` est le brevet obtenu à cette réussite (« » sinon). La proposition est
        /// celle de AfterPass ou de AfterFail, comme celle que la progression garde.</summary>
        public static SchoolResult ResultOf(LessonDef d, bool passed, string failKey, string licence, MissionProgress p, IList<LessonDef> all,
                                            SchoolProfile profile = null)
        {
            var r = new SchoolResult { Passed = passed, Lesson = d, Licence = licence ?? "", FailKey = failKey ?? "" };
            if (!passed)
            {
                r.Offer = AfterFail(d, failKey);
                return r;
            }
            r.Offer = SchoolCoach.AfterPass(d, p, all, profile);   // L4 : offre selon le profil du pilote (sans profil : la chaîne par défaut)
            r.Next = NextLesson(d, all);
            if (r.Offer == null && r.Next != null && !p.LessonPassed(r.Next.Id)) r.Blocked = BlockOf(r.Next, p, all);
            return r;
        }

        /// <summary>Clé du conseil du moniteur pour la cause d'échec (clé LS_FAIL_*).</summary>
        public static string AdviceOf(string failKey)
        {
            switch (failKey)
            {
                case "LS_FAIL_CRASH": return "SCH_ADV_CRASH";
                case "LS_FAIL_TREE": return "SCH_ADV_TREE";
                case "LS_FAIL_LANDED": return "SCH_ADV_LANDED";
                case "LS_FAIL_FAR": return "SCH_ADV_FAR";
                case "LS_FAIL_LOW": return "SCH_ADV_LOW";   // v26 : acrobatie sous 40 m
                case LessonCatalog.FailOverbank: return "V33T_CAUSE_SPIRAL";   // V33-LECONS
                case LessonCatalog.FailStall: return "V33N2_CAUSE_STALL";
                case LessonCatalog.FailRun: return "V33N2_CAUSE_RUN";
                case LessonCatalog.FailHard: return "V33N2_CAUSE_HARD";
                case "LS_FAIL_SPIRAL": return "V33T_CAUSE_SPIRAL";   // chantier 1b (L2) : avait le conseil générique
                case LessonCatalog.FailCollapse: return "V33N3_CAUSE_COLLAPSE";   // chantier 1b (L2)
                case LessonCatalog.FailGate: return "V33N3_CAUSE_GATE";
                case LessonCatalog.FailWingRefused: return "V33N4_CAUSE_WING";   // chantier 9 : figures à régime
                case LessonCatalog.FailLoopSpeed: return "V33N4_CAUSE_LOOP_SPEED";
                case LessonCatalog.FailDorsal: return "V33N4_CAUSE_DORSAL";
                case LessonCatalog.FailParachutal: return "V33N4_CAUSE_PARACHUTAL";
                case LessonCatalog.FailEarlyRelease: return "V33N4_CAUSE_EARLY";
                default: return "SCH_ADV_GENERIC";
            }
        }

        /// <summary>Diplômes de l'école, dans l'ordre des leçons qui les délivrent (une licence par leçon au plus).</summary>
        public static List<DiplomaDef> Diplomas(IList<LessonDef> all)
        {
            var sorted = new List<LessonDef>(all);
            sorted.Sort((a, b) => a.Index.CompareTo(b.Index));
            var list = new List<DiplomaDef>();
            foreach (var d in sorted)
                if (!string.IsNullOrEmpty(d.Licence))
                    list.Add(new DiplomaDef { Licence = d.Licence, LessonId = d.Id, LessonNameKey = d.NameKey, LessonIndex = d.Index });
            return list;
        }

        /// <summary>Point où l'on est déposé à pied, devant l'école : à 2,5 m du moniteur, côté rue, face à sa maison
        /// (`npc` = position du moniteur, `hut` = centre de l'école, en face de lui). Renvoie x, z et le cap en degrés
        /// (même convention que les décollages : le cap pointe vers (sin, −cos)).</summary>
        public static (float X, float Z, float HeadingDeg) EntrancePoint(Vector3 npc, Vector3 hut)
        {
            float dx = hut.X - npc.X, dz = hut.Z - npc.Z;
            float len = MathF.Sqrt(dx * dx + dz * dz);
            if (len < 1e-3f) return (npc.X, npc.Z, 0f);
            dx /= len;
            dz /= len;
            float heading = MathF.Atan2(dx, -dz) * 180f / MathF.PI;
            return (npc.X - dx * 2.5f, npc.Z - dz * 2.5f, heading);
        }
    }
}
