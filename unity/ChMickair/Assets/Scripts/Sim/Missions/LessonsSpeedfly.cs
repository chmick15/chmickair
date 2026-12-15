using System;
using System.Collections.Generic;
using System.Numerics;

// École, parcours « Speedfly » (lot V33-LECONS, index 43 à 49), avec la Cometa 1 prêtée par l'école (LentWingModel). Ouvert
// après le brevet de pilote (leçon 10) ; les leçons s'ouvrent l'une après l'autre. Deux leçons sur la pente-école (gonflage
// de la petite voile, décollage court et posé), puis cinq dans le Couloir du Speedfly (StageCatalog.SpeedflySiteId, le même
// départ que le stage speedfly : toute retouche du départ du couloir s'applique ici) : suivre la pente bas, virages en S,
// balises, accélérateur et oreilles, posé précis au pied du couloir. Les balises et le posé sont calculés depuis le départ
// (direction de la pente), comme ceux du stage : rien n'est écrit en dur.
namespace ChMickair.Sim
{
    public static partial class LessonCatalog
    {
        /// <summary>Décollage court : course maximale (m) entre la position de départ et l'envol.</summary>
        public const float ShortRunM = 45f;
        /// <summary>Suivre la pente : longueur (m) à parcourir entre `HugMinM` et `HugMaxM` au-dessus du sol.</summary>
        public const float HugLengthM = 250f, HugMinM = 2f, HugMaxM = 25f;
        /// <summary>Speedfly : hauteur (m) sous laquelle une figure (virage en S, accélération, oreilles) échoue.</summary>
        public const float SpeedflyLowM = 4f;
        /// <summary>Virages en S : angle de chaque virage (°).</summary>
        public const float SlalomTurnDeg = 45f;
        /// <summary>Balises du couloir : à 200, 400 et 600 m sur la ligne de pente, ±50 m en alternance, rayon 45 m, sous 60 m.</summary>
        public const float SpfGateStepM = 200f, SpfGateLatM = 50f, SpfGateRadiusM = 45f, SpfGateMaxAglM = 60f;
        /// <summary>Posé précis au pied du couloir : rayon (m) de la cible (celle du stage speedfly, StageCatalog.SpeedflyTargetM).</summary>
        public const float SpfLandingM = 25f;

        static IEnumerable<LessonDef> SpeedflyLessons()
        {
            yield return new LessonDef { Id = "spf_gonflage", Index = 43, Tier = TierSpeedfly, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset,
                NameKey = "V33N2_SPF_GONFLAGE_NAME", BriefKey = "V33N2_SPF_GONFLAGE_BRIEF", Requires = new[] { "brevet_pilote" }, RewardCoins = 3 };
            yield return new LessonDef { Id = "spf_court", Index = 44, Tier = TierSpeedfly, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset,
                NameKey = "V33N2_SPF_COURT_NAME", BriefKey = "V33N2_SPF_COURT_BRIEF", LandingIsSuccess = true, RewardCoins = 3 };
            yield return Couloir("spf_pente", 45, "V33N2_SPF_PENTE", 4);
            yield return Couloir("spf_slalom", 46, "V33N2_SPF_SLALOM", 4);
            var gates = Couloir("spf_balises", 47, "V33N2_SPF_BALISES", 5);
            gates.PointRadiusM = SpfGateRadiusM;
            yield return gates;
            yield return Couloir("spf_vitesse", 48, "V33N2_SPF_VITESSE", 4);
            var pose = Couloir("spf_pose", 49, "V33N2_SPF_POSE", 5);
            pose.LandingIsSuccess = true;
            pose.LandingRadiusM = SpfLandingM;
            yield return pose;
        }

        static LessonDef Couloir(string id, int index, string key, int coins) => new LessonDef
        {
            Id = id, Index = index, Tier = TierSpeedfly, Start = LessonStart.Ground, Site = StageCatalog.SpeedflySiteId, Preset = "blue_morning",
            NameKey = key + "_NAME", BriefKey = key + "_BRIEF", RewardCoins = coins,
        };

        static bool BuildSpeedfly(LessonDef d, List<LessonStep> steps, Vector2 target, IList<Vector2> pts)
        {
            switch (d.Id)
            {
                case "spf_gonflage":
                {
                    // Gonfler la petite voile (vive : elle monte vite), la tenir au-dessus de la tête 3 s, puis la tuer (freins à fond 1 s).
                    steps.Add(new LessonStep { TextKey = "V33N2_SPF_GONFLAGE_UP", Done = (pg, dt) => pg.CurrentState == Paraglider.State.Ground });
                    var hold = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "V33N2_SPF_GONFLAGE_HOLD",
                        Measure = HoldMeasure(hold), Done = (pg, dt) => hold.Update(pg.CurrentState == Paraglider.State.Ground && pg.CollapsedFraction < 0.1f, dt) });
                    var kill = new Hold(1f);
                    steps.Add(new LessonStep { TextKey = "V33N2_SPF_GONFLAGE_KILL",
                        Measure = HoldMeasure(kill), Done = (pg, dt) => kill.Update(!TaskRules.Flying(pg) && pg.CurrentState != Paraglider.State.Crashed && pg.CurrentState != Paraglider.State.InTree
                                                       && pg.BrakeLeft > 0.9f && pg.BrakeRight > 0.9f && pg.CollapsedFraction >= 0.5f, dt) });
                    return true;
                }
                case "spf_court":
                {
                    // Décollage court : en vol avant 45 m de course (depuis la position de départ) ; au-delà, échec « course trop
                    // longue ». Puis posé debout dans la pente (la leçon finit au posé).
                    Vector2 from = Vector2.Zero;
                    bool has = false;
                    Func<Paraglider, float> run = pg =>
                    {
                        var p = TaskRules.PilotXZ(pg);
                        if (!has) { from = p; has = true; }
                        return Vector2.Distance(p, from);
                    };
                    steps.Add(new LessonStep
                    {
                        TextKey = "V33N2_SPF_COURT_RUN",
                        Fatal = pg => !TaskRules.Flying(pg) && run(pg) > ShortRunM ? FailRun : null,
                        Done = (pg, dt) => TaskRules.Flying(pg) && run(pg) <= ShortRunM,
                    });
                    steps.Add(new LessonStep
                    {
                        TextKey = "V33N2_SPF_COURT_LAND",
                        Done = (pg, dt) => (pg.CurrentState == Paraglider.State.Landed || pg.CurrentState == Paraglider.State.Settling) && pg.PilotState.Standing,
                    });
                    return true;
                }
                case "spf_pente":
                    // Suivre la pente : 250 m parcourus entre 2 et 25 m du sol, sans décrocher.
                    steps.Add(LaunchStep());
                    steps.Add(PathStep("V33N2_SPF_PENTE_HUG", HugLengthM, pg => TaskRules.Flying(pg) && !pg.Stalled
                                                                           && pg.HeightAboveGround() >= HugMinM && pg.HeightAboveGround() <= HugMaxM));
                    return true;
                case "spf_slalom":
                    // Virages en S : quatre virages de 45° alternés, au frein (25 % au moins), jamais sous 4 m. À 45°, la voile
                    // descend encore la pente entre deux virages et reprend de la hauteur ; un virage de 90° coûte ~45 m à la Cometa.
                    steps.Add(LaunchStep());
                    for (int k = 0; k < 4; k++)
                    {
                        int side = k % 2 == 0 ? -1 : 1;
                        steps.Add(TurnStep(side < 0 ? "V33N2_SPF_SLALOM_L" : "V33N2_SPF_SLALOM_R", side, SlalomTurnDeg, false, 0.25f, SpeedflyLow));
                    }
                    return true;
                case "spf_balises":
                    // Trois balises du couloir, dans l'ordre, chacune passée à moins de 60 m du sol.
                    steps.Add(LaunchStep());
                    for (int k = 0; k < pts.Count; k++)
                    {
                        var p = pts[k];
                        steps.Add(new LessonStep
                        {
                            TextKey = "V33N2_SPF_BALISE",
                            Measure = pg => new LessonProgress(TrackDist(pg, p), d.PointRadiusM, MeasureUnit.Meters, true),
                            EndKey = FailGate,
                            Done = (pg, dt) => TaskRules.Flying(pg) && TrackDist(pg, p) <= d.PointRadiusM && pg.HeightAboveGround() <= SpfGateMaxAglM,
                            Aim = new LessonAim(p, k + 1, pts.Count, k + 1 == pts.Count),
                        });
                    }
                    return true;
                case "spf_vitesse":
                {
                    // Accélérateur (≥ 70 %) 4 s, puis oreilles 3 s (la chute augmente : plus de 3 m/s), puis tout relâché 3 s (la
                    // meilleure finesse de la voile), jamais sous 4 m.
                    steps.Add(LaunchStep());
                    var bar = new Hold(4f);
                    steps.Add(new LessonStep { TextKey = "V33N2_SPF_VITESSE_BAR", Fatal = SpeedflyLow,
                        Measure = HoldMeasure(bar), Done = (pg, dt) => bar.Update(TaskRules.Flying(pg) && pg.Speedbar >= 0.7f, dt) });
                    var ears = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "V33N2_SPF_VITESSE_EARS", Fatal = SpeedflyLow,
                        Measure = HoldMeasure(ears), Done = (pg, dt) => ears.Update(TaskRules.Flying(pg) && pg.BigEars && pg.EarsPull > 0.8f && pg.Vario < -3f, dt) });
                    var free = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "V33N2_SPF_VITESSE_GLIDE", Fatal = SpeedflyLow,
                        Measure = HoldMeasure(free), Done = (pg, dt) => free.Update(TaskRules.Flying(pg) && !pg.BigEars && pg.EarsPull < 0.05f && pg.Speedbar < 0.05f
                                                       && pg.BrakeLeft < 0.1f && pg.BrakeRight < 0.1f && !pg.Stalled, dt) });
                    return true;
                }
                case "spf_pose":
                {
                    // Posé précis : accélérateur 2 s en vol (au-dessus de 12 m), puis posé debout à 25 m au plus de la cible du pied du couloir.
                    steps.Add(LaunchStep());
                    var fast = new Hold(2f);
                    steps.Add(new LessonStep { TextKey = "V33N2_SPF_POSE_FAST", Fatal = pg => TaskRules.Ended(pg) ? "LS_FAIL_LANDED" : null,
                        Measure = HoldMeasure(fast), Done = (pg, dt) => fast.Update(TaskRules.Flying(pg) && pg.Speedbar > 0.5f && pg.HeightAboveGround() >= 12f, dt) });
                    steps.Add(LandingStep("V33N2_SPF_POSE_LAND", target, d.LandingRadiusM));
                    return true;
                }
            }
            return false;
        }

        /// <summary>Speedfly : sous `SpeedflyLowM` en vol, la figure échoue (« trop bas »).</summary>
        static string SpeedflyLow(Paraglider pg) => TaskRules.Flying(pg) && pg.HeightAboveGround() < SpeedflyLowM ? "LS_FAIL_LOW" : null;

        /// <summary>Balises du couloir (spf_balises) : à 200, 400 et 600 m sur la ligne de pente depuis le départ, ±50 m en
        /// alternance (droite, gauche, droite). Null pour les autres leçons (balises des POI).</summary>
        static List<Vector2> TrackPointsOf(LessonDef d, RegionData region)
        {
            if (d.Id != "spf_balises") return null;
            var list = new List<Vector2>();
            var s = region.Poi(d.Site);
            if (s == null) return list;
            return CorridorGates(new Vector2(s.X, s.Z), s.HeadingDeg);
        }

        /// <summary>Balises du couloir depuis un départ (x, z) et son cap (°) : utilisées par le jeu et les tests.</summary>
        public static List<Vector2> CorridorGates(Vector2 origin, float headingDeg)
        {
            var f = Fwd(headingDeg);
            var r = new Vector2(-f.Y, f.X);
            var list = new List<Vector2>();
            for (int k = 0; k < 3; k++)
                list.Add(origin + f * (SpfGateStepM * (k + 1)) + r * (k % 2 == 0 ? SpfGateLatM : -SpfGateLatM));
            return list;
        }

        /// <summary>Cible du posé précis depuis un départ (x, z) et son cap (°) : au pied du couloir (StageCatalog.SpeedflyTargetM).</summary>
        public static Vector2 CorridorLanding(Vector2 origin, float headingDeg) => origin + Fwd(headingDeg) * StageCatalog.SpeedflyTargetM;

        static Vector2 Fwd(float headingDeg)
        {
            double h = headingDeg * Math.PI / 180.0;
            return new Vector2((float)Math.Sin(h), -(float)Math.Cos(h));
        }

        /// <summary>Posé visé calculé (spf_pose : pied du couloir), ou null (posé des POI).</summary>
        static Poi TrackLandingOf(LessonDef d, RegionData region)
        {
            if (d.Id != "spf_pose") return null;
            var s = region.Poi(d.Site);
            if (s == null) return null;
            var p = CorridorLanding(new Vector2(s.X, s.Z), s.HeadingDeg);
            return new Poi { Id = "spf_pose_cible", Name = s.Name, Type = "landing", X = p.X, Z = p.Y, Y = region.GroundAt(p.X, p.Y) };
        }
    }
}
