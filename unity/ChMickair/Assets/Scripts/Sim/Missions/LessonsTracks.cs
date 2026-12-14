using System;
using System.Collections.Generic;
using System.Numerics;

// École, lot V33-LECONS (demande client du 2026-12-08 : « leçons pour apprendre le parapente, mais aussi l'acro, le speedfly :
// plusieurs leçons pour apprendre »). Trois parcours de leçons ajoutés APRÈS les 35 leçons du cursus (index 35 à 49), sans
// toucher aux identifiants ni aux index existants (sauvegardes) :
//  - « Compléments du cursus » (2 leçons, index 35-36) : les deux trous du cursus d'origine, l'arrondi mesuré et le posé
//    « tuer puis plier » ; ouverts après l'approche (leçon 9), dans l'ordre pédagogique ;
//  - « Acro au-dessus du lac » (6 leçons, index 37-42, LessonsAcro.cs) : après le brevet SIV, secours prêté ;
//  - « Speedfly » (7 leçons, index 43-49, LessonsSpeedfly.cs) : après le brevet de pilote, Cometa 1 prêtée par l'école.
// Déblocage d'un parcours : sa première leçon s'ouvre avec ses `Requires` (pas avec la leçon d'index précédent) ; les suivantes
// s'ouvrent l'une après l'autre DANS le parcours (MissionProgress.LessonUnlocked, School.BlockOf). Le moniteur propose la leçon
// suivante du même parcours (School.NextLesson) ; le cursus d'origine garde sa chaîne (av_courte reste la dernière leçon).
// Figures écartées (le modèle de vol ne les produit pas de façon sûre, docs/recherche/physique-reference.md § 15.4) : spirale
// engagée (frein + sellette : 20 m/s de chute puis sortie chaotique, écrasement), SAT (pas de rotation stable), décrochage
// aux B (I8 ignoré), décollage face voile (cobra : 18 km/h de vent de dos exigés, jamais réunis sur les sites d'école).
namespace ChMickair.Sim
{
    public static partial class LessonCatalog
    {
        /// <summary>Parcours ajoutés (lot V33-LECONS) : valeur de `LessonDef.Tier`, dans l'ordre d'affichage.</summary>
        public const string TierComplements = "complements", TierAcro = "acro", TierSpeedfly = "speedfly";

        /// <summary>Parcours dont les leçons s'ouvrent dans le parcours (et non par la chaîne d'index du cursus).</summary>
        public static readonly string[] Tracks = { TierComplements, TierAcro, TierSpeedfly, TierWing };

        /// <summary>Lieu de départ des leçons d'acro : la rive du lac du stage SIV (départ en vol, 150 m, cap sur l'eau).</summary>
        public const string AcroSiteId = "stage_siv_rive";

        /// <summary>Voile prêtée par l'école pour le parcours speedfly (Cometa 1, la voile de vitesse de la gamme).</summary>
        public const string SpeedflyWingModel = "chmick_cometa";

        /// <summary>Premier index des leçons ajoutées (les 35 leçons du cursus d'origine sont avant).</summary>
        public const int TrackFirstIndex = 35;

        /// <summary>Clés d'échec ajoutées (strings.csv, préfixe V33N2_) : trop incliné (figure qui part en spirale), voile
        /// décrochée, course trop longue (décollage court), posé dur (sans arrondi).</summary>
        public const string FailOverbank = "V33N2_FAIL_OVERBANK", FailStall = "V33N2_FAIL_STALL", FailRun = "V33N2_FAIL_RUN",
                            FailHard = "V33N2_FAIL_HARD";

        /// <summary>Chantier 1b (L2) : fermeture non rattrapée (écrasement ou posé prématuré peu après une fermeture), balise manquée
        /// (posé avant d'avoir passé toutes les balises).</summary>
        public const string FailCollapse = "V33N3_FAIL_COLLAPSE", FailGate = "V33N3_FAIL_GATE";

        /// <summary>Vrai pour un parcours ajouté (déblocage dans le parcours).</summary>
        public static bool IsTrack(string tier) => tier == TierComplements || tier == TierAcro || tier == TierSpeedfly || tier == TierWing;

        /// <summary>Leçon précédente du même parcours (index le plus proche en dessous), ou null pour la première.</summary>
        public static LessonDef PreviousInTrack(LessonDef d, IList<LessonDef> all)
        {
            LessonDef best = null;
            foreach (var l in all)
                if (l.Tier == d.Tier && l.Index < d.Index && (best == null || l.Index > best.Index)) best = l;
            return best;
        }

        /// <summary>Leçon suivante du même parcours, ou null pour la dernière.</summary>
        public static LessonDef NextInTrack(LessonDef d, IList<LessonDef> all)
        {
            LessonDef best = null;
            foreach (var l in all)
                if (l.Tier == d.Tier && l.Index > d.Index && (best == null || l.Index < best.Index)) best = l;
            return best;
        }

        /// <summary>Clé du titre d'un niveau ou d'un parcours de l'école (liste du moniteur, Défis › École) ; « » pour le cursus.</summary>
        public static string TierTitleKey(string tier)
        {
            switch (tier)
            {
                case TierBasic: return "SCH_TIER_BASIQUE";
                case TierNormal: return "SCH_TIER_NORMAL";
                case TierAdvanced: return "SCH_TIER_AVANCE";
                case TierComplements: return "V33N2_TIER_COMPLEMENTS";
                case TierAcro: return "V33N2_TIER_ACRO";
                case TierSpeedfly: return "V33N2_TIER_SPEEDFLY";
                case TierWing: return "V34L5_TIER";
                default: return "";
            }
        }

        /// <summary>Le moniteur prête un secours le temps de la leçon (acro au-dessus du lac).</summary>
        public static bool LendsRescue(LessonDef d) => d != null && d.Tier == TierAcro;

        /// <summary>Modèle de voile prêté le temps de la leçon (speedfly : Cometa 1), ou « » : la voile du joueur.</summary>
        public static string LentWingModel(LessonDef d)
            => d == null ? "" : d.Tier == TierSpeedfly ? SpeedflyWingModel : FigureOf(d.Id) != AcroFigures.None ? AcroLentModel : "";

        /// <summary>Taille imposée de la voile prêtée (« » : celle de la plage de poids du pilote). Les figures à régime se volent en
        /// taille M, celle des bancs (les tailles S et L sortent des bornes de sortie ou de G).</summary>
        public static string LentWingSize(LessonDef d) => d != null && FigureOf(d.Id) != AcroFigures.None ? AcroLentSize : "";

        /// <summary>Les vingt leçons des parcours ajoutés, dans l'ordre des index (35 à 54).</summary>
        static IEnumerable<LessonDef> TrackLessons()
        {
            // ---- Compléments du cursus : ouverts après l'approche (leçon 9), dans l'ordre pédagogique ----
            // Arrondi mesuré : départ en vol 45 m au-dessus du posé de l'école, vent de pente (« soaring ») de face.
            yield return new LessonDef { Id = "pf_arrondi", Index = 35, Tier = TierComplements, Start = LessonStart.Air, Site = Landing, Landing = Landing,
                LandingRadiusM = 40f, StartAglM = 45f, Preset = GroundPreset, NameKey = "V33N2_PF_ARRONDI_NAME", BriefKey = "V33N2_PF_ARRONDI_BRIEF",
                LandingIsSuccess = true, Requires = new[] { "approche" }, RewardCoins = 3 };
            // Posé, tuer et plier : départ en vol bas (25 m) au-dessus du posé de l'école ; la leçon finit quand le pliage commence.
            yield return new LessonDef { Id = "pf_plier", Index = 36, Tier = TierComplements, Start = LessonStart.Air, Site = Landing, Landing = Landing,
                LandingRadiusM = 60f, StartAglM = 25f, Preset = GroundPreset, NameKey = "V33N2_PF_PLIER_NAME", BriefKey = "V33N2_PF_PLIER_BRIEF",
                LandingIsSuccess = true, RewardCoins = 3 };
            foreach (var d in AcroLessons()) yield return d;
            foreach (var d in SpeedflyLessons()) yield return d;
            foreach (var d in AcroFigureLessons()) yield return d;   // chantier 9 : looping, spirale, SAT, hélicoptère, infinity (index 50 à 54)
            yield return ShopLessonDef();   // chantier 1b (L5) : « Choisir sa voile », à la boutique (index 55)
        }

        /// <summary>Étapes d'une leçon des parcours ajoutés ; faux si la leçon n'en fait pas partie.</summary>
        static bool BuildTrack(LessonDef d, List<LessonStep> steps, Vector2 target, IList<Vector2> pts)
        {
            switch (d.Id)
            {
                case "pf_arrondi":
                {
                    // Descente dans l'axe jusqu'à 8 m (un posé avant : trop court), arrondi franc (freins ≥ 70 % sous 2,5 m), posé
                    // debout, doux (vitesse verticale au contact < 1,6 m/s) et dans la zone de 40 m. Posé dur : échec « posé dur ».
                    steps.Add(new LessonStep { TextKey = "V33N2_PF_ARRONDI_FINAL", Done = (pg, dt) => TaskRules.Flying(pg) && pg.HeightAboveGround() < 8f,
                                               Fatal = pg => TaskRules.Ended(pg) ? "LS_FAIL_FAR" : null, Aim = new LessonAim(target, 0, 0, true) });
                    steps.Add(new LessonStep
                    {
                        TextKey = "V33N2_PF_ARRONDI_FLARE",
                        Done = (pg, dt) => pg.BrakeLeft >= FlareBrake && pg.BrakeRight >= FlareBrake && pg.HeightAboveGround() < 2.5f,
                        Fatal = pg => TaskRules.Ended(pg) ? FailHard : null,
                        Aim = new LessonAim(target, 0, 0, true),
                    });
                    steps.Add(new LessonStep
                    {
                        TextKey = "V33N2_PF_ARRONDI_LAND",
                        Done = (pg, dt) => pg.CurrentState == Paraglider.State.Landed && pg.PilotState.Standing && pg.TouchdownVz < SoftTouchdownMs
                                           && TrackDist(pg, target) <= d.LandingRadiusM,
                        Fatal = pg =>
                        {
                            if (pg.CurrentState != Paraglider.State.Landed && pg.CurrentState != Paraglider.State.Settling) return null;
                            if (pg.TouchdownVz >= SoftTouchdownMs || !pg.PilotState.Standing) return FailHard;
                            return pg.CurrentState == Paraglider.State.Landed && TrackDist(pg, target) > d.LandingRadiusM ? "LS_FAIL_FAR" : null;
                        },
                        Aim = new LessonAim(target, 0, 0, true),
                    });
                    return true;
                }
                case "pf_plier":
                {
                    // Posé debout dans la zone de 60 m, voile tuée (freins à fond 1 s au sol : elle s'affale), puis pliage commencé.
                    steps.Add(new LessonStep
                    {
                        TextKey = "V33N2_PF_PLIER_LAND",
                        Done = (pg, dt) => (pg.CurrentState == Paraglider.State.Settling || pg.CurrentState == Paraglider.State.Landed)
                                           && pg.PilotState.Standing && TrackDist(pg, target) <= d.LandingRadiusM,
                        Fatal = pg => (pg.CurrentState == Paraglider.State.Settling || pg.CurrentState == Paraglider.State.Landed)
                                      && TrackDist(pg, target) > d.LandingRadiusM ? "LS_FAIL_FAR" : null,
                        Aim = new LessonAim(target, 0, 0, true),
                    });
                    var kill = new Hold(1f);
                    steps.Add(new LessonStep
                    {
                        TextKey = "V33N2_PF_PLIER_KILL",
                        Measure = HoldMeasure(kill), Done = (pg, dt) => kill.Update(!TaskRules.Flying(pg) && pg.CurrentState != Paraglider.State.Crashed
                                                       && pg.BrakeLeft > 0.9f && pg.BrakeRight > 0.9f, dt),
                    });
                    steps.Add(new LessonStep
                    {
                        TextKey = "V33N2_PF_PLIER_FOLD",
                        Done = (pg, dt) => pg.Stowage == Paraglider.WingStowage.Folding || pg.Stowage == Paraglider.WingStowage.Packed,
                    });
                    return true;
                }
            }
            return BuildAcro(d, steps) || BuildSpeedfly(d, steps, target, pts);
        }

        /// <summary>Freins de l'arrondi (fraction de la course) et vitesse verticale maximale d'un posé doux (m/s).</summary>
        public const float FlareBrake = 0.7f, SoftTouchdownMs = 1.6f;

        /// <summary>Lieu des parcours ajoutés hors POI : la rive du lac (acro) ; null sinon (POI de la région).</summary>
        static Poi TrackSiteOf(LessonDef d, RegionData region)
        {
            if (d.Site != AcroSiteId) return null;
            return new Poi { Id = AcroSiteId, Name = "Rive du lac", Type = "shore", X = StageCatalog.SivShoreX, Z = StageCatalog.SivShoreZ,
                             Y = region.GroundAt(StageCatalog.SivShoreX, StageCatalog.SivShoreZ), HeadingDeg = StageCatalog.SivShoreHeadingDeg };
        }

        /// <summary>Distance horizontale (m) du pilote à un point (x, z).</summary>
        static float TrackDist(Paraglider pg, Vector2 p)
        {
            var q = TaskRules.PilotXZ(pg);
            return TaskRules.Horizontal(q.X, q.Y, p.X, p.Y);
        }
    }
}
