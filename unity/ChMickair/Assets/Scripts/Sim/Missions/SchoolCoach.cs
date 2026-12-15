using System;
using System.Collections.Generic;

// Chantier 1b, L4 : recommandation contextuelle du moniteur. La chaîne par défaut (leçon suivante, index + 1) reste le cas général ;
// on ne redessine pas le cursus. Le moniteur regarde seulement le profil du pilote à la fin d'une leçon réussie :
//  1. voile équipée hors de sa plage de PTV (poids total volant) : si la leçon « Choisir sa voile » est ouverte et à faire, il la
//     propose d'abord ; sinon il garde la suite et ajoute le conseil « passe à la boutique » ;
//  2. voile de speedfly (parakite, gamme Nanard) possédée et parcours speedfly ouvert (brevet de pilote) et pas commencé : il propose
//     la première leçon du parcours speedfly, avec la voile prêtée par l'école ;
//  3. leçon ratée au moins deux fois d'affilée : le conseil d'échec (L2) est complété par un rappel du thème de la leçon
//     (SchoolCoach.RepeatKey, affiché par l'école).
// Après « Choisir sa voile », la suite est la première leçon du cursus encore à faire. Pur : aucune référence à Unity, des clés.
namespace ChMickair.Sim
{
    /// <summary>Ce que le moniteur sait du pilote à la fin d'une leçon : voile équipée et voiles possédées.</summary>
    public sealed class SchoolProfile
    {
        /// <summary>Voile équipée hors de la plage de PTV avec le poids du pilote (matériel porté compris).</summary>
        public bool WingOutOfPtv;
        /// <summary>Le pilote possède au moins un parakite (gamme Nanard).</summary>
        public bool OwnsParakite;

        public static SchoolProfile Neutral => new SchoolProfile();
    }

    /// <summary>Échecs consécutifs par leçon, gardés dans les « flags » de l'inventaire (sauvegarde existante) : remis à zéro à la
    /// réussite.</summary>
    public sealed class LessonFailLog
    {
        public const string FlagKey = "lesson_fails";
        readonly Dictionary<string, object> _fails;

        public LessonFailLog(Dictionary<string, object> flags)
        {
            if (flags == null) throw new ArgumentNullException(nameof(flags));
            if (!(flags.TryGetValue(FlagKey, out var o) && o is Dictionary<string, object> d))
            {
                d = new Dictionary<string, object>();
                flags[FlagKey] = d;
            }
            _fails = d;
        }

        public int Count(string lessonId) => _fails.TryGetValue(lessonId ?? "", out var v) && v is double n ? (int)n : 0;
        public int Add(string lessonId) { int n = Count(lessonId) + 1; _fails[lessonId] = (double)n; return n; }
        public void Reset(string lessonId) { if (lessonId != null) _fails.Remove(lessonId); }
    }

    public static class SchoolCoach
    {
        public const string AdvPtvChoose = "V34L4_ADV_PTV_CHOOSE", AdvPtvShop = "V34L4_ADV_PTV_SHOP", AdvParakite = "V34L4_ADV_PARAKITE";
        /// <summary>Échecs d'affilée à partir desquels le moniteur ajoute un rappel ciblé.</summary>
        public const int RepeatFrom = 2;
        /// <summary>Première leçon du parcours speedfly (proposée aux pilotes qui possèdent un parakite).</summary>
        public const string SpeedflyFirstId = "spf_gonflage";

        /// <summary>Offre après une réussite, selon le profil. Sans profil particulier : celle de School.AfterPass.</summary>
        public static SchoolOffer AfterPass(LessonDef d, MissionProgress p, IList<LessonDef> all, SchoolProfile profile)
        {
            profile = profile ?? SchoolProfile.Neutral;
            var next = School.AfterPass(d, p, all);
            // Après « Choisir sa voile » : le cursus reprend là où il en était.
            if (d.Id == ShopLesson.Id) next = ResumeCursus(p, all) ?? next;
            if (profile.WingOutOfPtv)
            {
                var shop = School.Find(ShopLesson.Id, all);
                if (shop != null && d.Id != ShopLesson.Id && !p.LessonPassed(shop.Id) && p.LessonUnlocked(shop, all))
                    return new SchoolOffer { Kind = SchoolOffer.Next, LessonId = shop.Id, AdviceKey = AdvPtvChoose };
                if (next != null) next.AdviceKey = AdvPtvShop;
                return next;
            }
            if (profile.OwnsParakite && d.Tier != LessonCatalog.TierSpeedfly)
            {
                var spf = School.Find(SpeedflyFirstId, all);
                if (spf != null && !p.LessonPassed(spf.Id) && p.LessonUnlocked(spf, all))
                    return new SchoolOffer { Kind = SchoolOffer.Next, LessonId = spf.Id, AdviceKey = AdvParakite };
            }
            return next;
        }

        /// <summary>Première leçon du cursus (hors parcours) ouverte et à faire, ou null.</summary>
        static SchoolOffer ResumeCursus(MissionProgress p, IList<LessonDef> all)
        {
            LessonDef best = null;
            foreach (var l in all)
                if (!LessonCatalog.IsTrack(l.Tier) && !p.LessonPassed(l.Id) && p.LessonUnlocked(l, all) && (best == null || l.Index < best.Index)) best = l;
            return best == null ? null : new SchoolOffer { Kind = SchoolOffer.Next, LessonId = best.Id };
        }

        /// <summary>Clé du rappel ciblé d'une leçon ratée `fails` fois d'affilée (thème de la leçon, RetryAdvice) ; « » avant le seuil.</summary>
        public static string RepeatKey(LessonDef d, int fails)
            => fails >= RepeatFrom && d != null ? RetryAdvice.TopicKey(RetryAdvice.TopicOf(d)) : "";
    }
}
