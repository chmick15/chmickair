using System;
using System.Collections.Generic;

// Chantier 1b (L1 et MS1) : recommandation complète d'une leçon et d'une mission, fonctions PURES (aucun texte : des clés, des
// identifiants). Voile conseillée (une des 24 de WingRange), brevet exigé (déduit de l'enchaînement des leçons), brevet obtenu et
// pièces, ce que le brevet ouvre (défis et compétitions). La voile conseillée est une GAMME ET UN MODÈLE : la taille se calcule du
// poids du pilote (WingFit, côté jeu). L'école ne l'impose jamais : le joueur vole toujours avec sa voile équipée ; sans la voile,
// la fiche renvoie à la boutique (achat hors PTV jamais bloqué, WingAdvice). Voile prêtée par l'école (parcours speedfly :
// Cometa 1) : la voile conseillée est celle qui est prêtée.
namespace ChMickair.Sim
{
    /// <summary>Recommandation d'une leçon (affichée dans la fiche et par le moniteur).</summary>
    public sealed class LessonAdviceInfo
    {
        /// <summary>Clé du modèle de voile conseillé (WingRange).</summary>
        public string WingKey = "";
        /// <summary>Vrai si l'école prête cette voile le temps de la leçon (le joueur n'a rien à acheter).</summary>
        public bool WingLent;
        /// <summary>Brevet exigé pour ouvrir la leçon, déduit de l'enchaînement (« » = aucun, « decollage », « cross », « siv »).</summary>
        public string LicenceRequired = "";
        /// <summary>Brevet obtenu à la réussite (« » = aucun) et pièces : de la leçon, puis du brevet.</summary>
        public string LicenceGranted = "";
        public int Coins, LicenceBonus;
        /// <summary>Identifiants des défis et des compétitions que le brevet obtenu ouvre (vide si la leçon n'en délivre pas).</summary>
        public List<string> MissionIds = new List<string>(), CompetitionIds = new List<string>();
    }

    /// <summary>Recommandation d'un défi : voile conseillée et brevet exigé.</summary>
    public sealed class MissionAdviceInfo
    {
        public string WingKey = "", Licence = "";
        public int Coins;
    }

    public static class LessonAdvice
    {
        /// <summary>Brevets de l'école dans l'ordre de progression (le plus haut l'emporte quand plusieurs sont exigés).</summary>
        public static readonly string[] LicenceOrder = { "decollage", "cross", "siv" };

        /// <summary>Voile conseillée par leçon (identifiant de leçon → modèle de WingRange). Écoles : Niko École 2 (EN-A, la plus
        /// facile) jusqu'au brevet de décollage ; Niko Bio (la voile de départ, tolérante) pour le premier vol, l'approche, les
        /// fermetures ; Piej Cross 5 dès le thermique ; Épure 2 (hike) pour la pente ; Acro ; Nanard Sprint 11 pour le speedfly ;
        /// Borée 2 et Javelot 2 pour la distance (finesse).</summary>
        static readonly Dictionary<string, string> LessonWings = new Dictionary<string, string>
        {
            { "prevol", "niko_ecole" }, { "gonflage", "niko_ecole" }, { "decollage", "niko_ecole" }, { "virages", "niko_ecole" },
            { "sellette", "niko_ecole" }, { "oreilles", "niko_ecole" }, { "thermique", "piej_cross" }, { "premier_vol", "niko_bio" },
            { "approche", "niko_bio" }, { "brevet_pilote", "piej_cross" }, { "siv_asym", "niko_bio" }, { "siv_frontale", "niko_bio" },
            { "pente", "chmick_epure" }, { "soaring", "piej_cross" }, { "acro", "chmick_acro" }, { "speedfly", "nanard_sprint" },
            { "longue", "piej_boree" }, { "triangle", "chmick_javelot" },
            // v28
            { "descente", "niko_bio" }, { "centrage", "piej_cross" }, { "manche", "niko_bio" }, { "vent", "piej_cross" }, { "plouf", "piej_cross" },
            // v30 : parcours de pilotage
            { "pil_droit", "niko_ecole" }, { "pil_virages", "niko_ecole" }, { "pil_freins", "niko_ecole" }, { "pil_approche_u", "niko_ecole" },
            { "pil_huit", "niko_bio" }, { "pil_tangage", "niko_ecole" }, { "pil_accel", "piej_cross" }, { "pil_approche_s", "niko_bio" },
            { "av_engage", "chmick_epure" }, { "av_wingover", "chmick_epure" }, { "av_fermeture", "niko_bio" }, { "av_courte", "piej_cross" },
            // V33-LECONS : compléments, acro au-dessus du lac (voltige), speedfly (Cometa 1 prêtée)
            { "pf_arrondi", "niko_ecole" }, { "pf_plier", "niko_ecole" },
            { "acro_roulis", "chmick_acro" }, { "acro_tangage", "chmick_acro" }, { "acro_wingover", "chmick_acro" },
            { "acro_wingover_serie", "chmick_acro" }, { "acro_360", "chmick_acro" }, { "acro_abattee", "chmick_acro" },
            // Chantier 9 : figures à régime, voile prêtée (Ch'Mick Acro, taille M ; Pivot et Vortex 3 ont les mêmes régimes)
            { "acro_looping", "chmick_acro" }, { "acro_spirale", "chmick_acro" }, { "acro_sat", "chmick_acro" },
            { "acro_helico", "chmick_acro" }, { "acro_infinity", "chmick_acro" },
            { "choix_voile", "niko_bio" },   // L5 : « Choisir sa voile » à la boutique
            { "spf_gonflage", LessonCatalog.SpeedflyWingModel }, { "spf_court", LessonCatalog.SpeedflyWingModel },
            { "spf_pente", LessonCatalog.SpeedflyWingModel }, { "spf_slalom", LessonCatalog.SpeedflyWingModel },
            { "spf_balises", LessonCatalog.SpeedflyWingModel }, { "spf_vitesse", LessonCatalog.SpeedflyWingModel },
            { "spf_pose", LessonCatalog.SpeedflyWingModel },
        };

        /// <summary>Voile conseillée par défi (MS1) : précision et posés → Niko Bio (frein long) ; premières distances et durée →
        /// Prado et Tranquila ; hike &amp; fly → Randa ; cross → Cross 5, Ruta 3 (stable, par temps turbulent), Épure 2 (précise
        /// en thermique), Vieja 4 (courses).</summary>
        static readonly Dictionary<string, string> MissionWings = new Dictionary<string, string>
        {
            { "dist_alpages_3", "niko_prado" }, { "precision_saint_aile", "niko_bio" }, { "precision_port", "niko_bio" },
            { "precision_ecole", "niko_bio" }, { "dist_cumulus_6", "piej_cross" }, { "gates_cumulus", "piej_cross" },
            { "gates_alpages", "piej_ruta" }, { "lift_cumulus_200", "piej_cross" }, { "lift_brise_150", "chmick_epure" },
            { "dist_venturi_8", "piej_cross" }, { "gates_brise", "piej_vieja" }, { "dist_brise_4", "niko_prado" },
            { "duree_alpages_600", "niko_tranquila" }, { "aller_retour_cumulus", "piej_cross" }, { "precision_acro", "niko_bio" },
            { "precision_cross", "piej_ruta" }, { "hike_soaring", "piej_randa" }, { "lift_venturi_180", "chmick_epure" },
        };

        /// <summary>Voile conseillée d'une leçon (« » si la leçon est inconnue de la table : un test l'interdit).</summary>
        public static string WingOfLesson(string lessonId) => LessonWings.TryGetValue(lessonId ?? "", out var k) ? k : "";

        /// <summary>Voile conseillée d'un défi (« » si inconnu : un test l'interdit).</summary>
        public static string WingOfMission(string missionId) => MissionWings.TryGetValue(missionId ?? "", out var k) ? k : "";

        /// <summary>Rang d'un brevet (1 décollage, 2 cross, 3 siv ; 0 si aucun).</summary>
        public static int Rank(string licence) => Array.IndexOf(LicenceOrder, licence ?? "") + 1;

        /// <summary>Recommandation complète d'une leçon.</summary>
        public static LessonAdviceInfo Of(LessonDef d, IList<LessonDef> all = null)
        {
            all = all ?? LessonCatalog.All();
            string lent = LessonCatalog.LentWingModel(d);
            var info = new LessonAdviceInfo
            {
                WingKey = lent != "" ? lent : WingOfLesson(d.Id),
                WingLent = lent != "",
                LicenceRequired = RequiredLicence(d, all),
                LicenceGranted = d.Licence ?? "",
                Coins = d.RewardCoins,
                LicenceBonus = d.LicenceBonus,
            };
            if (info.LicenceGranted != "")
            {
                foreach (var m in MissionCatalog.All()) if (m.Licence == info.LicenceGranted) info.MissionIds.Add(m.Id);
                foreach (var c in CompetitionCatalog.All()) if (c.Licence == info.LicenceGranted) info.CompetitionIds.Add(c.Id);
            }
            return info;
        }

        /// <summary>Recommandation d'un défi.</summary>
        public static MissionAdviceInfo Of(MissionDef m)
            => new MissionAdviceInfo { WingKey = WingOfMission(m.Id), Licence = m.Licence ?? "", Coins = m.RewardCoins };

        /// <summary>Brevet le plus haut qu'il faut avoir obtenu pour ouvrir la leçon : celui des leçons à réussir avant elle (la
        /// précédente de la chaîne ou du parcours, les leçons exigées), en remontant de proche en proche. « » si aucun.</summary>
        public static string RequiredLicence(LessonDef d, IList<LessonDef> all)
        {
            int best = 0;
            var seen = new HashSet<string>();
            Walk(d, all, seen, ref best);
            return best == 0 ? "" : LicenceOrder[best - 1];
        }

        static void Walk(LessonDef d, IList<LessonDef> all, HashSet<string> seen, ref int best)
        {
            foreach (var before in Prerequisites(d, all))
            {
                if (!seen.Add(before.Id)) continue;
                best = Math.Max(best, Rank(before.Licence));
                Walk(before, all, seen, ref best);
            }
        }

        /// <summary>Leçons à réussir pour ouvrir `d` : la précédente de la chaîne (cursus) ou du parcours, et les leçons exigées.</summary>
        static IEnumerable<LessonDef> Prerequisites(LessonDef d, IList<LessonDef> all)
        {
            if (LessonCatalog.IsTrack(d.Tier))
            {
                var prev = LessonCatalog.PreviousInTrack(d, all);
                if (prev != null) yield return prev;
            }
            else if (d.Index > 0)
            {
                foreach (var l in all) if (l.Index == d.Index - 1 && !LessonCatalog.IsTrack(l.Tier)) yield return l;
            }
            foreach (var r in d.Requires)
            {
                var l = School.Find(r, all);
                if (l != null) yield return l;
            }
        }
    }
}
