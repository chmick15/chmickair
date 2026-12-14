using System.Collections.Generic;

// Conseil à la reprise (lot V33-RETRY-POSE, demande client du 2026-12-07) : après un échec, « Recommencer » affiche au départ
// du nouvel essai un conseil précis, adapté À LA CAUSE de l'échec (écrasé, arbre, posé trop tôt, hors cible, trop bas,
// spirale, mauvais décollage, voile rangée) ET À L'EXERCICE (leçon, niveau de stage ou défi, par thème : gonflage,
// décollage, pilotage, thermique, approche, fermetures, acro, crête, speedfly, cross, précision, hike & fly).
// La phrase de la cause réutilise le conseil du moniteur de la fenêtre d'échec (SCH_ADV_*) quand il existe.
// Pur (sans UnityEngine) : sim-tests-missions vérifie que chaque leçon, niveau et défi × cause a un conseil non vide.
namespace ChMickair.Sim
{
    /// <summary>Cause d'un échec, regroupée (plusieurs clés d'échec donnent la même cause).</summary>
    public enum RetryCause { Crash, Tree, LandedEarly, Far, Low, Spiral, NotAtLaunch, Packed, Generic, Stall, LongRun, HardLanding, Collapse, Gate, WingRefused, LoopSpeed, Dorsal, Parachutal, EarlyRelease }

    /// <summary>Thème de l'exercice : la deuxième moitié du conseil.</summary>
    public enum RetryTopic { Ground, Launch, Manoeuvre, Thermal, Landing, Incidents, Acro, Ridge, Speedfly, Cross, Precision, HikeFly }

    public static class RetryAdvice
    {
        /// <summary>Clé d'échec « voile rangée pendant l'essai » (abandon par pliage, MissionController.OnPacked).</summary>
        public const string PackedFailKey = "V33T_FAIL_PACKED";
        /// <summary>Durée d'affichage du bandeau conseil au départ du nouvel essai (s) ; Échap / B le referment avant.</summary>
        public const float ShowS = 9f;

        public static readonly RetryCause[] AllCauses =
            { RetryCause.Crash, RetryCause.Tree, RetryCause.LandedEarly, RetryCause.Far, RetryCause.Low, RetryCause.Spiral,
              RetryCause.NotAtLaunch, RetryCause.Packed, RetryCause.Generic, RetryCause.Stall, RetryCause.LongRun, RetryCause.HardLanding,
              RetryCause.Collapse, RetryCause.Gate, RetryCause.WingRefused, RetryCause.LoopSpeed, RetryCause.Dorsal, RetryCause.Parachutal,
              RetryCause.EarlyRelease };

        /// <summary>Clés d'échec connues (Lessons, Stages, Tasks, HikeFlyTask) et abandon par pliage.</summary>
        public static readonly string[] KnownFailKeys =
            { "LS_FAIL_CRASH", "LS_FAIL_TREE", "LS_FAIL_LANDED", "LS_FAIL_FAR", "LS_FAIL_LOW", "LS_FAIL_SPIRAL",
              "MS_FAIL_CRASH", "MS_FAIL_LANDED", "MS_FAIL_PRECISION_FAR", "MS_FAIL_NOT_AT_LAUNCH", PackedFailKey, "",
              LessonCatalog.FailOverbank, LessonCatalog.FailStall, LessonCatalog.FailRun, LessonCatalog.FailHard,
              LessonCatalog.FailCollapse, LessonCatalog.FailGate, LessonCatalog.FailWingRefused, LessonCatalog.FailLoopSpeed,
              LessonCatalog.FailDorsal, LessonCatalog.FailParachutal, LessonCatalog.FailEarlyRelease };

        public static RetryCause CauseOf(string failKey)
        {
            switch (failKey ?? "")
            {
                case "LS_FAIL_CRASH":
                case "MS_FAIL_CRASH": return RetryCause.Crash;
                case "LS_FAIL_TREE": return RetryCause.Tree;
                case "LS_FAIL_LANDED":
                case "MS_FAIL_LANDED": return RetryCause.LandedEarly;
                case "LS_FAIL_FAR":
                case "MS_FAIL_PRECISION_FAR": return RetryCause.Far;
                case "LS_FAIL_LOW": return RetryCause.Low;
                case "LS_FAIL_SPIRAL":
                case LessonCatalog.FailOverbank: return RetryCause.Spiral;   // V33-LECONS : figure trop engagée
                case LessonCatalog.FailStall: return RetryCause.Stall;
                case LessonCatalog.FailRun: return RetryCause.LongRun;
                case LessonCatalog.FailHard: return RetryCause.HardLanding;
                case LessonCatalog.FailCollapse: return RetryCause.Collapse;   // chantier 1b (L2)
                case LessonCatalog.FailGate: return RetryCause.Gate;
                case LessonCatalog.FailWingRefused: return RetryCause.WingRefused;   // chantier 9 : figures à régime
                case LessonCatalog.FailLoopSpeed: return RetryCause.LoopSpeed;
                case LessonCatalog.FailDorsal: return RetryCause.Dorsal;
                case LessonCatalog.FailParachutal: return RetryCause.Parachutal;
                case LessonCatalog.FailEarlyRelease: return RetryCause.EarlyRelease;
                case "MS_FAIL_NOT_AT_LAUNCH": return RetryCause.NotAtLaunch;
                case PackedFailKey: return RetryCause.Packed;
                default: return RetryCause.Generic;
            }
        }

        /// <summary>Phrase de la cause (commence en minuscule, comme après « Conseil : ») : celle du moniteur quand elle existe.</summary>
        public static string CauseKey(RetryCause c)
        {
            switch (c)
            {
                case RetryCause.Crash: return "SCH_ADV_CRASH";
                case RetryCause.Tree: return "SCH_ADV_TREE";
                case RetryCause.LandedEarly: return "SCH_ADV_LANDED";
                case RetryCause.Far: return "SCH_ADV_FAR";
                case RetryCause.Low: return "SCH_ADV_LOW";
                case RetryCause.Spiral: return "V33T_CAUSE_SPIRAL";
                case RetryCause.NotAtLaunch: return "V33T_CAUSE_NOT_AT_LAUNCH";
                case RetryCause.Packed: return "V33T_CAUSE_PACKED";
                case RetryCause.Stall: return "V33N2_CAUSE_STALL";
                case RetryCause.LongRun: return "V33N2_CAUSE_RUN";
                case RetryCause.HardLanding: return "V33N2_CAUSE_HARD";
                case RetryCause.Collapse: return "V33N3_CAUSE_COLLAPSE";
                case RetryCause.Gate: return "V33N3_CAUSE_GATE";
                case RetryCause.WingRefused: return "V33N4_CAUSE_WING";
                case RetryCause.LoopSpeed: return "V33N4_CAUSE_LOOP_SPEED";
                case RetryCause.Dorsal: return "V33N4_CAUSE_DORSAL";
                case RetryCause.Parachutal: return "V33N4_CAUSE_PARACHUTAL";
                case RetryCause.EarlyRelease: return "V33N4_CAUSE_EARLY";
                default: return "SCH_ADV_GENERIC";
            }
        }

        public static string TopicKey(RetryTopic t) => "V33T_TOPIC_" + t.ToString().ToUpperInvariant();

        static readonly Dictionary<string, RetryTopic> LessonTopics = new Dictionary<string, RetryTopic>
        {
            { "prevol", RetryTopic.Ground }, { "gonflage", RetryTopic.Ground },
            { "decollage", RetryTopic.Launch }, { "pente", RetryTopic.Launch },
            { "virages", RetryTopic.Manoeuvre }, { "sellette", RetryTopic.Manoeuvre }, { "oreilles", RetryTopic.Manoeuvre },
            { "pil_droit", RetryTopic.Manoeuvre }, { "pil_virages", RetryTopic.Manoeuvre }, { "pil_freins", RetryTopic.Manoeuvre },
            { "pil_huit", RetryTopic.Manoeuvre }, { "pil_tangage", RetryTopic.Manoeuvre }, { "pil_accel", RetryTopic.Manoeuvre },
            { "thermique", RetryTopic.Thermal }, { "centrage", RetryTopic.Thermal },
            { "premier_vol", RetryTopic.Landing }, { "approche", RetryTopic.Landing }, { "brevet_pilote", RetryTopic.Landing },
            { "manche", RetryTopic.Landing }, { "vent", RetryTopic.Landing }, { "pil_approche_u", RetryTopic.Landing },
            { "pil_approche_s", RetryTopic.Landing }, { "av_courte", RetryTopic.Landing },
            { "siv_asym", RetryTopic.Incidents }, { "siv_frontale", RetryTopic.Incidents }, { "av_fermeture", RetryTopic.Incidents },
            { "acro", RetryTopic.Acro }, { "descente", RetryTopic.Acro }, { "av_wingover", RetryTopic.Acro },
            { "av_engage", RetryTopic.Acro }, { "plouf", RetryTopic.Acro },
            { "soaring", RetryTopic.Ridge },
            { "speedfly", RetryTopic.Speedfly },
            { "longue", RetryTopic.Cross }, { "triangle", RetryTopic.Cross },
        };

        /// <summary>Thème d'une leçon : table ci-dessus ; une leçon ajoutée plus tard a un thème déduit (posé visé : approche ;
        /// départ en l'air : pilotage ; sinon décollage).</summary>
        public static RetryTopic TopicOf(LessonDef d)
        {
            if (d == null) return RetryTopic.Launch;
            if (LessonTopics.TryGetValue(d.Id, out var t)) return t;
            // V33-LECONS : parcours ajoutés.
            if (d.Tier == LessonCatalog.TierAcro) return RetryTopic.Acro;
            if (d.Tier == LessonCatalog.TierSpeedfly) return d.Site == LessonCatalog.SoftSiteId ? RetryTopic.Launch : RetryTopic.Speedfly;
            if (d.Tier == LessonCatalog.TierComplements) return RetryTopic.Landing;
            if (d.NeedsIncidents) return RetryTopic.Incidents;
            if (!string.IsNullOrEmpty(d.Landing)) return RetryTopic.Landing;
            return d.Start == LessonStart.Air ? RetryTopic.Manoeuvre : RetryTopic.Launch;
        }

        public static RetryTopic TopicOf(StageExercise e)
        {
            if (e == null) return RetryTopic.Manoeuvre;
            switch (e.StageId)
            {
                case StageIds.Siv: return e.NeedsIncidents ? RetryTopic.Incidents : RetryTopic.Acro;
                case StageIds.Speedfly: return RetryTopic.Speedfly;
                case StageIds.Soaring: return RetryTopic.Ridge;
                default: return e.LandingIsSuccess ? RetryTopic.Landing : RetryTopic.Manoeuvre;
            }
        }

        public static RetryTopic TopicOf(MissionDef m)
        {
            if (m == null) return RetryTopic.Cross;
            switch (m.Kind)
            {
                case MissionKind.Precision: return RetryTopic.Precision;
                case MissionKind.HikeFly: return RetryTopic.HikeFly;
                case MissionKind.Altitude: return RetryTopic.Ridge;
                case MissionKind.Duration: return RetryTopic.Thermal;
                default: return RetryTopic.Cross;
            }
        }

        /// <summary>Clés du conseil (cause, thème) d'un essai raté. `id` : leçon, niveau de stage ou défi.</summary>
        public static void Keys(AttemptKind kind, string id, string failKey, out string causeKey, out string topicKey)
        {
            causeKey = CauseKey(CauseOf(failKey));
            RetryTopic topic;
            switch (kind)
            {
                case AttemptKind.Lesson: topic = TopicOf(School.Find(id, LessonCatalog.All())); break;
                case AttemptKind.Stage: topic = TopicOf(StageCatalog.Find(id)); break;
                case AttemptKind.Mission: topic = TopicOf(MissionCatalog.All().Find(m => m.Id == id)); break;
                default: topic = RetryTopic.Launch; break;
            }
            topicKey = TopicKey(topic);
        }

        /// <summary>Texte du bandeau : la cause (majuscule initiale) puis le thème. `tr` traduit une clé.</summary>
        public static string Text(string causeText, string topicText)
        {
            causeText = (causeText ?? "").Trim();
            if (causeText.Length > 0) causeText = char.ToUpperInvariant(causeText[0]) + causeText.Substring(1);
            topicText = (topicText ?? "").Trim();
            return causeText.Length == 0 ? topicText : topicText.Length == 0 ? causeText : causeText + " " + topicText;
        }
    }
}
