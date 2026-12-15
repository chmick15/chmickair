using System;
using System.Collections.Generic;
using System.Numerics;

// Stages (v30) : exercices en niveaux, hors du cursus de l'école (leçons et brevets inchangés). Trois stages :
//  - SIV au-dessus du lac, avec secours prêté par le moniteur (7 niveaux : oreilles, fermeture asymétrique et contre-assiette,
//    décrochage frontal, wing-over, spirale engagée, tangage et roulis, lancement du secours) ;
//  - speedfly sur le Couloir du Speedfly (4 niveaux : vol rasant suivi, slalom entre balises, carving près du relief, posé rapide) ;
//  - soaring de pente à la Crête du Lac, au bord du lac (5 niveaux : tenir la bande, huit face à la pente, gain de hauteur,
//    posé sur la crête, vent fort avec accélérateur).
// Chaque niveau est une tâche de vol : une suite d'étapes (LessonStep) jouée par LessonTask, comme les leçons. Les types d'étapes
// et de vérification sont ceux des leçons ; leurs helpers sont recopiés ici (Lessons.cs reste inchangé). Les niveaux d'un stage se
// font dans l'ordre : le niveau n + 1 s'ouvre quand le niveau n est réussi. Progression rangée dans les « flags » de l'inventaire
// (clé « stages »), à part de celle de l'école. Pièces : une fois par niveau réussi. Pure : aucune référence à Unity.
namespace ChMickair.Sim
{
    /// <summary>Un niveau de stage : lieu et météo, départ (au sol ou en vol), règles de l'air (incidents, secours), pièces.
    /// Les repères (balises, posé) se calculent avec le lieu (StageCatalog.PointsOf, LandingOf) : rien n'est écrit en dur.</summary>
    public sealed class StageExercise
    {
        public string Id = "", StageId = "", NameKey = "", BriefKey = "";
        /// <summary>Rang dans le stage (1-based).</summary>
        public int Level;
        public LessonStart Start = LessonStart.Ground;
        /// <summary>Hauteur de départ en vol (m au-dessus du sol), pour les niveaux qui commencent en l'air.</summary>
        public float StartAglM = 60f;
        public string Preset = "";
        /// <summary>Heure de départ du préréglage (h, 0 = celle du préréglage).</summary>
        public float Hour;
        /// <summary>Fermetures provoquées pendant le niveau : les incidents sont activés le temps du niveau.</summary>
        public bool NeedsIncidents;
        /// <summary>Secours prêté par le moniteur pendant le niveau (remis comme avant à l'arrêt).</summary>
        public bool NeedsRescue;
        public bool LandingIsSuccess;
        /// <summary>Rayon des balises (m) et du posé (m) quand le niveau en a.</summary>
        public float PointRadiusM = 60f, LandingRadiusM = 30f;
        /// <summary>Pièces de la première réussite du niveau.</summary>
        public int RewardCoins;
    }

    /// <summary>Identifiants des trois stages.</summary>
    public static class StageIds
    {
        public const string Siv = "siv", Speedfly = "speedfly", Soaring = "soaring";
    }

    /// <summary>Matériel conseillé avant un stage : un emplacement (wing, harness, helmet), le modèle, et un modèle de repli.</summary>
    public readonly struct StageGearAdvice
    {
        public readonly string Slot, Model, AltModel;

        public StageGearAdvice(string slot, string model, string altModel = "")
        {
            Slot = slot; Model = model; AltModel = altModel ?? "";
        }
    }

    public static class StageGear
    {
        /// <summary>Speedfly : une petite voile rapide (Cometa 1, ou Mini à défaut), une sellette légère et un casque intégral.</summary>
        public static readonly StageGearAdvice[] Speedfly =
        {
            new StageGearAdvice("wing", "chmick_cometa", "nanard_mini"),
            new StageGearAdvice("harness", "harness_light"),
            new StageGearAdvice("helmet", "helmet_pro"),
        };
    }

    /// <summary>Progression des stages : niveaux réussis et niveaux déjà payés (une fois chacun), dans les « flags » de l'inventaire.</summary>
    public sealed class StageProgress
    {
        /// <summary>Clé de la progression dans Inventory.Flags.</summary>
        public const string FlagKey = "stages";

        readonly Dictionary<string, object> _passed, _paid;

        public StageProgress(Dictionary<string, object> flags)
        {
            if (flags == null) throw new ArgumentNullException(nameof(flags));
            if (!(flags.TryGetValue(FlagKey, out var o) && o is Dictionary<string, object> root))
            {
                root = new Dictionary<string, object>();
                flags[FlagKey] = root;
            }
            _passed = Sub(root, "passed");
            _paid = Sub(root, "paid");
        }

        static Dictionary<string, object> Sub(Dictionary<string, object> root, string key)
        {
            if (root.TryGetValue(key, out var o) && o is Dictionary<string, object> d) return d;
            var n = new Dictionary<string, object>();
            root[key] = n;
            return n;
        }

        /// <summary>Niveau réussi.</summary>
        public bool Passed(string id) => _passed.ContainsKey(id);

        /// <summary>Un niveau est ouvert s'il est réussi, s'il est le premier de son stage, ou si le précédent est réussi.</summary>
        public bool Unlocked(StageExercise e)
        {
            if (e == null) return false;
            if (Passed(e.Id) || e.Level <= 1) return true;
            var prev = StageCatalog.Previous(e);
            return prev == null || Passed(prev.Id);
        }

        /// <summary>Marque un niveau réussi. Renvoie vrai si c'est la première fois (il est réussi pour la première fois) ;
        /// `firstPay` : vrai si ses pièces ne sont pas encore payées (une seule fois par niveau).</summary>
        public bool Pass(string id, out bool firstPay)
        {
            bool first = !_passed.ContainsKey(id);
            _passed[id] = true;
            firstPay = !_paid.ContainsKey(id);
            if (firstPay) _paid[id] = true;
            return first;
        }

        /// <summary>Nombre de niveaux réussis d'un stage (sur la liste `all`).</summary>
        public int PassedIn(string stageId, IList<StageExercise> all)
        {
            int n = 0;
            foreach (var e in all) if (e.StageId == stageId && Passed(e.Id)) n++;
            return n;
        }
    }

    /// <summary>Catalogue des stages : niveaux, lieux, repères, étapes. Les étapes reprennent les types et vérifications des
    /// leçons (LessonStep, LessonTask, LessonAim) ; les helpers sont ceux de LessonCatalog, recopiés pour ne pas modifier Lessons.cs.</summary>
    public static class StageCatalog
    {
        /// <summary>Lieux : speedfly (Couloir du Speedfly), soaring (Crête du Lac). Le SIV part d'une rive du lac (point fixe, à
        /// 50 m de l'eau, face au lac) : relevé du relief réel (sol 455,5 m, eau à 452 m, 408 cellules de 50 m dans 800 m).
        /// v33 (lot V33-SPEEDFLY-2) : le couloir est passé du « Balcon des Prés » (deco_speedfly, 12° de pente moyenne) à une
        /// vraie pente raide au-dessus du hameau de la Brise (deco_couloir_speedfly) : 1 075 m à 27,1° de moyenne, 551 m de
        /// dénivelé, sans forêt, posé dans le replat du bas. Lot V33-SPEEDFLY-DECO : le départ descend de 232 m dans la ligne
        /// (12 m à gauche), à 1 918 m, sur une pente régulière de 27° (relief fin verrouillé sur le relief grossier dans 120 m,
        /// comme tout décollage) juste au-dessus de la barre à 45-50° : le haut du couloir (bosse, marche de 4 m, replat) faisait
        /// quitter le sol à 25 km/h puis tomber la Cometa. Le posé ne bouge pas (12 m près).</summary>
        public const string SpeedflySiteId = "deco_couloir_speedfly", SoaringSiteId = "deco_crete_lac";
        public const float SivShoreX = -6675f, SivShoreZ = -798.4f, SivShoreHeadingDeg = 0f;
        /// <summary>Hauteur de départ du SIV (m au-dessus du lac, pour la voile et le secours).</summary>
        public const float SivStartAglM = 150f;
        /// <summary>Speedfly : posé rapide à 843 m du décollage, à vol d'oiseau, dans le replat au pied du couloir (457 m plus
        /// bas : finesse requise 1,8 ; la difficulté est de perdre assez de hauteur, pas d'arriver). Avant le lot V33-SPEEDFLY-DECO :
        /// 1 075 m depuis l'ancien départ, même point au sol.</summary>
        public const float SpeedflyTargetM = 843f;
        /// <summary>Speedfly : balises du slalom, à 200, 400 et 600 m sur la ligne de pente, décalées de 90 m alternativement
        /// (260 / 520 / 780 m avant le lot V33-SPEEDFLY-DECO : la troisième serait tombée dans le replat du posé).</summary>
        public const float SpeedflyGateStepM = 200f, SpeedflyGateLatM = 90f, SpeedflyGateRadiusM = 55f;
        /// <summary>Speedfly : hauteur sous laquelle le carving échoue (m), et vol rasant : bande de hauteur (m).</summary>
        public const float CarvingSafeM = 6f, RasantMaxM = 30f, RasantMinM = 3f, RasantLengthM = 200f;
        /// <summary>Soaring : bande de pente (m devant la crête, et de part et d'autre), sous laquelle le huit échoue.</summary>
        public const float BandDepthM = 250f, BandWidthM = 400f, FigureLowM = 15f;
        /// <summary>Soaring : posé sur la crête (rayon, m) ; gain de hauteur demandé (m).</summary>
        public const float CrestLandingM = 40f, CrestGainM = 20f;
        /// <summary>Soaring niveau 1 (V33-VALIDATION) : distance parcourue le long de la crête pendant la minute dans la bande (m).</summary>
        public const float BandTravelM = 300f;
        /// <summary>Hauteur des figures du SIV (m au-dessus du sol) : en dessous, l'étape échoue (« trop bas »).</summary>
        public const float AcroMinAglM = 40f;

        static readonly List<StageExercise> _all = BuildAll();

        static List<StageExercise> BuildAll()
        {
            var list = new List<StageExercise>();
            // ---- SIV au-dessus du lac, départ en vol, secours prêté, météo calme (« blue_morning ») ----
            Add(list, "siv_1", StageIds.Siv, 1, "ST_SIV_1_NAME", "ST_SIV_1_BRIEF", 2, air: true, rescue: true);
            Add(list, "siv_2", StageIds.Siv, 2, "ST_SIV_2_NAME", "ST_SIV_2_BRIEF", 3, air: true, rescue: true, incidents: true);
            Add(list, "siv_3", StageIds.Siv, 3, "ST_SIV_3_NAME", "V33V_SIV3_BRIEF", 3, air: true, rescue: true, incidents: true);
            Add(list, "siv_4", StageIds.Siv, 4, "ST_SIV_4_NAME", "ST_SIV_4_BRIEF", 3, air: true, rescue: true);
            Add(list, "siv_5", StageIds.Siv, 5, "ST_SIV_5_NAME", "ST_SIV_5_BRIEF", 4, air: true, rescue: true);
            Add(list, "siv_6", StageIds.Siv, 6, "ST_SIV_6_NAME", "ST_SIV_6_BRIEF", 4, air: true, rescue: true);
            Add(list, "siv_7", StageIds.Siv, 7, "ST_SIV_7_NAME", "ST_SIV_7_BRIEF", 5, air: true, rescue: true);
            // ---- Speedfly, Couloir du Speedfly, départ au sol, « blue_morning » (vent de nord-est sur la pente) ----
            Add(list, "spd_1", StageIds.Speedfly, 1, "ST_SPD_1_NAME", "ST_SPD_1_BRIEF", 2);
            Add(list, "spd_2", StageIds.Speedfly, 2, "ST_SPD_2_NAME", "ST_SPD_2_BRIEF", 3);
            Add(list, "spd_3", StageIds.Speedfly, 3, "ST_SPD_3_NAME", "ST_SPD_3_BRIEF", 3);
            Add(list, "spd_4", StageIds.Speedfly, 4, "ST_SPD_4_NAME", "ST_SPD_4_BRIEF", 4, landingOk: true);
            // ---- Soaring, Crête du Lac (au bord du lac), départ au sol, préréglage « soaring » (vent de nord) ----
            Add(list, "sor_1", StageIds.Soaring, 1, "ST_SOR_1_NAME", "V33V_SOR1_BRIEF", 3);
            Add(list, "sor_2", StageIds.Soaring, 2, "ST_SOR_2_NAME", "ST_SOR_2_BRIEF", 3);
            Add(list, "sor_3", StageIds.Soaring, 3, "ST_SOR_3_NAME", "V33V_SOR3_BRIEF", 4);
            Add(list, "sor_4", StageIds.Soaring, 4, "ST_SOR_4_NAME", "ST_SOR_4_BRIEF", 5, landingOk: true);
            Add(list, "sor_5", StageIds.Soaring, 5, "ST_SOR_5_NAME", "ST_SOR_5_BRIEF", 4, landingOk: false, preset: "post_frontal");
            return list;
        }

        static void Add(List<StageExercise> list, string id, string stage, int level, string nameKey, string briefKey, int coins,
                        bool air = false, bool rescue = false, bool incidents = false, bool landingOk = false, string preset = null)
        {
            list.Add(new StageExercise
            {
                Id = id, StageId = stage, Level = level, NameKey = nameKey, BriefKey = briefKey, RewardCoins = coins,
                Start = air ? LessonStart.Air : LessonStart.Ground,
                StartAglM = air ? SivStartAglM : 0f,
                Preset = preset ?? PresetOf(stage),
                NeedsRescue = rescue, NeedsIncidents = incidents, LandingIsSuccess = landingOk,
                LandingRadiusM = stage == StageIds.Soaring ? CrestLandingM : 30f,
                PointRadiusM = stage == StageIds.Speedfly ? SpeedflyGateRadiusM : 60f,
            });
        }

        static string PresetOf(string stage)
        {
            switch (stage)
            {
                case StageIds.Siv: return "blue_morning";
                case StageIds.Speedfly: return "blue_morning";
                default: return "soaring";
            }
        }

        /// <summary>Tous les niveaux, stage par stage, dans l'ordre (SIV, speedfly, soaring).</summary>
        public static List<StageExercise> All() => new List<StageExercise>(_all);

        /// <summary>Les identifiants des stages, dans l'ordre d'affichage.</summary>
        public static readonly string[] StageOrder = { StageIds.Siv, StageIds.Speedfly, StageIds.Soaring };

        /// <summary>Clé du nom d'un stage (fiche de groupe).</summary>
        public static string StageNameKey(string stageId)
        {
            switch (stageId)
            {
                case StageIds.Siv: return "ST_STAGE_SIV";
                case StageIds.Speedfly: return "ST_STAGE_SPEEDFLY";
                default: return "ST_STAGE_SOARING";
            }
        }

        /// <summary>Niveau par identifiant, ou null.</summary>
        public static StageExercise Find(string id)
        {
            foreach (var e in _all) if (e.Id == id) return e;
            return null;
        }

        /// <summary>Niveau précédent du même stage, ou null pour le premier.</summary>
        public static StageExercise Previous(StageExercise e)
        {
            if (e == null || e.Level <= 1) return null;
            foreach (var x in _all) if (x.StageId == e.StageId && x.Level == e.Level - 1) return x;
            return null;
        }

        /// <summary>Niveau suivant du même stage, ou null pour le dernier.</summary>
        public static StageExercise Next(StageExercise e)
        {
            if (e == null) return null;
            foreach (var x in _all) if (x.StageId == e.StageId && x.Level == e.Level + 1) return x;
            return null;
        }

        /// <summary>Lieu d'un niveau : POI de la région (SIV : Atterrissage du Lac ; speedfly : Couloir du Speedfly ; soaring :
        /// Crête du Lac). Null si le POI manque.</summary>
        public static Poi SiteOf(StageExercise e, RegionData region)
        {
            if (e == null || region == null) return null;
            switch (e.StageId)
            {
                case StageIds.Siv:
                    // Rive du lac : départ en vol au-dessus du sol de la rive, cap sur l'eau (pas de décalage de marche).
                    return new Poi { Id = "stage_siv_rive", Name = "Rive du lac", Type = "shore", X = SivShoreX, Z = SivShoreZ,
                                     Y = region.GroundAt(SivShoreX, SivShoreZ), HeadingDeg = SivShoreHeadingDeg };
                case StageIds.Speedfly: return region.Poi(SpeedflySiteId);
                default: return region.Poi(SoaringSiteId);
            }
        }

        /// <summary>Direction de la pente du lieu (vers l'aval : (sin cap, −cos cap), même convention que les décollages).</summary>
        public static Vector2 Fwd(Poi site)
        {
            double h = (site == null ? 0.0 : site.HeadingDeg) * Math.PI / 180.0;
            return new Vector2((float)Math.Sin(h), -(float)Math.Cos(h));
        }

        /// <summary>Perpendiculaire à droite de la direction `fwd` (x, z).</summary>
        static Vector2 Right(Vector2 fwd) => new Vector2(-fwd.Y, fwd.X);

        /// <summary>Posé visé du niveau (x, z) : speedfly (843 m à l'aval du décollage, SpeedflyTargetM) et soaring (la crête, à l'aplomb du
        /// décollage). Null pour les autres niveaux.</summary>
        public static Vector2? LandingOf(StageExercise e, RegionData region)
        {
            var s = SiteOf(e, region);
            if (s == null) return null;
            var p = new Vector2(s.X, s.Z);
            if (e.Id == "spd_4") return p + Fwd(s) * SpeedflyTargetM;
            if (e.Id == "sor_4") return p;
            return null;
        }

        /// <summary>Balises du niveau (x, z), dans l'ordre : le slalom du speedfly (trois balises en alternance de part et d'autre
        /// de la ligne de pente). Vide sinon.</summary>
        public static List<Vector2> PointsOf(StageExercise e, RegionData region)
        {
            var list = new List<Vector2>();
            var s = SiteOf(e, region);
            if (s == null || e.Id != "spd_2") return list;
            var f = Fwd(s);
            var r = Right(f);
            var p = new Vector2(s.X, s.Z);
            for (int k = 0; k < 3; k++)
            {
                float lat = k % 2 == 0 ? StageCatalog.SpeedflyGateLatM : -StageCatalog.SpeedflyGateLatM;
                list.Add(p + f * (SpeedflyGateStepM * (k + 1)) + r * lat);
            }
            return list;
        }

        /// <summary>Voile au départ d'un niveau : étalée au sol (le pilote court), ou en vol.</summary>
        public static WingStart StartWingOf(StageExercise e) => e.Start == LessonStart.Air ? WingStart.Air : WingStart.Spread;

        /// <summary>Vue « leçon » du niveau : même forme que LessonDef, pour l'affichage (repères, panneau d'étapes, résultat).
        /// Sans licence, sans école : la progression des niveaux est ailleurs (StageProgress).</summary>
        public static LessonDef AsLesson(StageExercise e)
        {
            return new LessonDef
            {
                Id = e.Id, Index = -1, NameKey = e.NameKey, BriefKey = e.BriefKey,
                Start = e.Start, Site = e.StageId, StartAglM = e.StartAglM, Preset = e.Preset, Hour = e.Hour,
                PointRadiusM = e.PointRadiusM, LandingRadiusM = e.LandingRadiusM, NeedsIncidents = e.NeedsIncidents,
                LandingIsSuccess = e.LandingIsSuccess, RewardCoins = e.RewardCoins,
            };
        }

        /// <summary>Construit la tâche du niveau (étapes neuves à chaque appel). `landing` : posé (x, z) ou null ; `points` :
        /// balises (x, z) ; `site` : le lieu (direction de la pente, bande de la crête).</summary>
        public static LessonTask Build(StageExercise e, Vector2? landing = null, IList<Vector2> points = null, Poi site = null)
        {
            var steps = new List<LessonStep>();
            var target = landing ?? Vector2.Zero;
            var pts = points ?? new List<Vector2>();
            var fwd = Fwd(site);
            var origin = site == null ? Vector2.Zero : new Vector2(site.X, site.Z);
            switch (e.Id)
            {
                // ---- SIV ----
                case "siv_1":
                {
                    // Oreilles : tenues 3 s (chute bien plus forte), relâchées 1 s, puis vol droit 4 s.
                    var ears = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "ST_SIV1_EARS", Done = (pg, dt) => ears.Update(TaskRules.Flying(pg) && pg.BigEars && pg.EarsPull > 0.8f && pg.Vario < -2f, dt) });
                    var release = new Hold(1f);
                    steps.Add(new LessonStep { TextKey = "ST_SIV1_RELEASE", Done = (pg, dt) => release.Update(TaskRules.Flying(pg) && !pg.BigEars && pg.EarsPull < 0.05f && !pg.Stalled, dt) });
                    steps.Add(ExitStep("ST_SIV1_FLY", 4f));
                    break;
                }
                case "siv_2":
                {
                    steps.Add(StableStep("ST_SIV2_STABLE", 5f));
                    steps.Add(CollapseStep("ST_SIV2_COLLAPSE", pg => pg.ProvokeCollapse(-1, 0.5f)));
                    // Contre-assiette : frein du côté ouvert (droit) tiré 2 s, sans décrocher, voile rouverte.
                    var counter = new Hold(2f);
                    steps.Add(new LessonStep { TextKey = "ST_SIV2_COUNTER", Done = (pg, dt) => counter.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f && pg.BrakeRight >= 0.2f && pg.BrakeLeft < 0.1f && !pg.Stalled, dt) });
                    steps.Add(RecoverStep());
                    break;
                }
                case "siv_3":
                {
                    steps.Add(StableStep("ST_SIV3_STABLE", 5f));
                    steps.Add(CollapseStep("ST_SIV3_FRONT", pg => pg.ProvokeFrontalCollapse(0.5f)));
                    steps.Add(LessonCatalog.DampStep("V33V_SIV_DAMP"));   // V33-VALIDATION : abattée amortie (le niveau se validait sans rien faire)
                    steps.Add(RecoverStep());
                    break;
                }
                case "siv_4":
                {
                    steps.Add(TurnStep("ST_SIV4_WO_L", -1, 180f, false, 0.15f, AcroLow));
                    steps.Add(TurnStep("ST_SIV4_WO_R", 1, 180f, false, 0.15f, AcroLow));
                    break;
                }
                case "siv_5":
                {
                    steps.Add(TurnStep("ST_SIV5_SPIRAL", 1, 360f, false, 0.3f, AcroLow));
                    steps.Add(ExitStep("ST_SIV5_EXIT", 4f));
                    break;
                }
                case "siv_6":
                {
                    // Tangage : accélérateur à fond 2 s, puis relâché 2 s. Roulis : sellette à gauche puis à droite, 2 s chacune.
                    var pitch = new Hold(2f);
                    steps.Add(new LessonStep { TextKey = "ST_SIV6_PITCH", Fatal = AcroLow, Done = (pg, dt) => pitch.Update(TaskRules.Flying(pg) && pg.Speedbar > 0.6f, dt) });
                    var pitchBack = new Hold(2f);
                    steps.Add(new LessonStep { TextKey = "ST_SIV6_PITCH_REL", Fatal = AcroLow, Done = (pg, dt) => pitchBack.Update(TaskRules.Flying(pg) && pg.Speedbar < 0.05f, dt) });
                    var left = new Hold(2f);
                    steps.Add(new LessonStep { TextKey = "ST_SIV6_ROLL_L", Fatal = AcroLow, Done = (pg, dt) => left.Update(TaskRules.Flying(pg) && pg.WeightShift < -0.5f, dt) });
                    var right = new Hold(2f);
                    steps.Add(new LessonStep { TextKey = "ST_SIV6_ROLL_R", Fatal = AcroLow, Done = (pg, dt) => right.Update(TaskRules.Flying(pg) && pg.WeightShift > 0.5f, dt) });
                    break;
                }
                case "siv_7":
                {
                    // Secours : ouvert en vol, à au moins 30 m du sol (le moniteur l'a prêté). Réussi dès qu'il est ouvert.
                    steps.Add(new LessonStep { TextKey = "ST_SIV7_DEPLOY", Done = (pg, dt) => pg.Rescue.Open || pg.Rescue.Used });
                    break;
                }

                // ---- Speedfly ----
                case "spd_1":
                {
                    steps.Add(LaunchStep());
                    steps.Add(PathStep("ST_SPD1_LOW", RasantLengthM, pg => TaskRules.Flying(pg) && pg.HeightAboveGround() <= RasantMaxM
                                                                       && pg.HeightAboveGround() >= RasantMinM && !pg.Stalled));
                    break;
                }
                case "spd_2":
                {
                    steps.Add(LaunchStep());
                    for (int k = 0; k < pts.Count; k++) steps.Add(GateStep("ST_SPD2_GATE", pts[k], e.PointRadiusM, false, k + 1, pts.Count));
                    break;
                }
                case "spd_3":
                {
                    // Carving : deux virages de 180° au frein (30 % au moins), sans jamais descendre sous 6 m du sol.
                    steps.Add(LaunchStep());
                    steps.Add(TurnStep("ST_SPD3_L", -1, 180f, false, 0.3f, CarvingLow));
                    steps.Add(TurnStep("ST_SPD3_R", 1, 180f, false, 0.3f, CarvingLow));
                    break;
                }
                case "spd_4":
                {
                    // Posé rapide : accélérateur enfoncé 2 s en vol, puis posé à 30 m du point visé.
                    steps.Add(LaunchStep());
                    var fast = new Hold(2f);
                    steps.Add(new LessonStep { TextKey = "ST_SPD4_FAST", Fatal = pg => TaskRules.Ended(pg) ? "LS_FAIL_LANDED" : null,
                                               Done = (pg, dt) => fast.Update(TaskRules.Flying(pg) && pg.Speedbar > 0.5f && pg.HeightAboveGround() >= 12f, dt) });
                    steps.Add(LandingStep("ST_SPD4_LAND", target, e.LandingRadiusM));
                    break;
                }

                // ---- Soaring ----
                case "sor_1":
                {
                    // Tenir la bande 60 s d'affilée : devant la crête (0 à 250 m), à 400 m au plus de part et d'autre, entre 10 et 200 m.
                    steps.Add(LaunchStep());
                    // V33-VALIDATION : en plus, 300 m parcourus le long de la crête pendant ces 60 s (par vent fort, la voile lâchée
                    // tenait la bande sur place, sans rien faire).
                    var band = new Hold(60f);
                    float along = 0f, prevLat = 0f;
                    bool hasLat = false;
                    steps.Add(new LessonStep { TextKey = "V33V_SOR1_BAND", Fatal = pg => TaskRules.Ended(pg) ? "LS_FAIL_LANDED" : null,
                        Done = (pg, dt) =>
                        {
                            bool ok = TaskRules.Flying(pg) && !pg.Stalled && pg.CollapsedFraction < 0.05f
                                      && pg.HeightAboveGround() >= 10f && pg.HeightAboveGround() <= 200f && InBand(pg, origin, fwd);
                            float lat = Vector2.Dot(TaskRules.PilotXZ(pg) - origin, Right(fwd));
                            if (!ok) along = 0f;
                            else if (hasLat) along += Math.Abs(lat - prevLat);
                            prevLat = lat; hasLat = true;
                            return band.Update(ok, dt) && along >= BandTravelM;
                        } });
                    break;
                }
                case "sor_2":
                {
                    // Huit face à la pente : quatre demi-tours de 180°, alternés, sans descendre sous 15 m.
                    steps.Add(LaunchStep());
                    steps.Add(TurnStep("ST_SOR2_1", -1, 180f, false, 0.15f, FigureLow));
                    steps.Add(TurnStep("ST_SOR2_2", 1, 180f, false, 0.15f, FigureLow));
                    steps.Add(TurnStep("ST_SOR2_3", -1, 180f, false, 0.15f, FigureLow));
                    steps.Add(TurnStep("ST_SOR2_4", 1, 180f, false, 0.15f, FigureLow));
                    break;
                }
                case "sor_3":
                {
                    steps.Add(LaunchStep());
                    steps.Add(LessonCatalog.HalfTurnStep("V33V_SOARING_TURN"));   // V33-VALIDATION : demi-tour face à la pente d'abord
                    steps.Add(GainStep("ST_SOR3_GAIN", CrestGainM));
                    break;
                }
                case "sor_4":
                {
                    // Posé sur la crête : voile posée et debout à 40 m au plus du décollage (la crête), un posé plus loin échoue.
                    steps.Add(LaunchStep());
                    steps.Add(LandingStep("ST_SOR4_LAND", target, e.LandingRadiusM));
                    break;
                }
                case "sor_5":
                {
                    // Vent fort : accélérateur 3 s en vol, puis tenir sur place 30 s à moins de 150 m du décollage.
                    steps.Add(LaunchStep());
                    var push = new Hold(3f);
                    steps.Add(new LessonStep { TextKey = "ST_SOR5_SPEED", Done = (pg, dt) => push.Update(TaskRules.Flying(pg) && pg.Speedbar > 0.5f && pg.HeightAboveGround() >= 15f, dt) });
                    Vector2 windOrigin = Vector2.Zero;
                    bool windHas = false;
                    var windHold = new Hold(30f);
                    steps.Add(new LessonStep
                    {
                        TextKey = "ST_SOR5_HOLD",
                        Done = (pg, dt) =>
                        {
                            if (!windHas && TaskRules.Flying(pg)) { windOrigin = TaskRules.PilotXZ(pg); windHas = true; }
                            if (!windHas) return false;
                            var p = TaskRules.PilotXZ(pg);
                            return windHold.Update(TaskRules.Flying(pg) && !pg.Stalled && pg.CollapsedFraction < 0.05f
                                                   && TaskRules.Horizontal(p.X, p.Y, windOrigin.X, windOrigin.Y) <= 150f, dt);
                        },
                    });
                    break;
                }
                default:
                    throw new ArgumentException("Stage inconnu : " + e.Id);
            }
            LessonHeights.Apply(steps);   // § 5 : hauteur minimale par étape
            return new LessonTask(steps, e.LandingIsSuccess);
        }

        /// <summary>Vrai si le pilote est dans la bande de pente : devant la crête (0 à BandDepthM le long de `fwd`) et à
        /// BandWidthM au plus de part et d'autre de la ligne de crête (passant par `origin`).</summary>
        public static bool InBand(Paraglider pg, Vector2 origin, Vector2 fwd)
        {
            var p = TaskRules.PilotXZ(pg);
            var d = p - origin;
            float along = Vector2.Dot(d, fwd);
            float lat = Vector2.Dot(d, Right(fwd));
            return along >= 0f && along <= BandDepthM && Math.Abs(lat) <= BandWidthM;
        }

        // ---------------------------------------------------------------- helpers (recopiés des leçons)

        static bool Dist2(Paraglider pg, Vector2 target, float radius)
        {
            var p = TaskRules.PilotXZ(pg);
            return TaskRules.Horizontal(p.X, p.Y, target.X, target.Y) <= radius;
        }

        /// <summary>Acrobatie : sous `AcroMinAglM` au-dessus du sol en vol, l'étape échoue (« trop bas »).</summary>
        static string AcroLow(Paraglider pg) => TaskRules.Flying(pg) && pg.HeightAboveGround() < AcroMinAglM ? "LS_FAIL_LOW" : null;

        /// <summary>Carving : sous `CarvingSafeM` au-dessus du sol en vol, l'étape échoue (« trop bas »).</summary>
        static string CarvingLow(Paraglider pg) => TaskRules.Flying(pg) && pg.HeightAboveGround() < CarvingSafeM ? "LS_FAIL_LOW" : null;

        /// <summary>Figure face à la pente : sous `FigureLowM` au-dessus du sol en vol, l'étape échoue (« trop bas »).</summary>
        static string FigureLow(Paraglider pg) => TaskRules.Flying(pg) && pg.HeightAboveGround() < FigureLowM ? "LS_FAIL_LOW" : null;

        /// <summary>Décollage : vol à 5 m du sol au moins (TakeoffClimbM).</summary>
        static LessonStep LaunchStep() => new LessonStep
        {
            TextKey = "LS_LAUNCH",
            Done = (pg, dt) => TaskRules.Flying(pg) && pg.HeightAboveGround() >= Paraglider.TakeoffClimbM,
        };

        /// <summary>Vol droit et stable (sans fermeture ni décrochage) pendant `seconds`.</summary>
        static LessonStep StableStep(string key, float seconds)
        {
            var h = new Hold(seconds);
            return new LessonStep
            {
                TextKey = key,
                Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f && !pg.Stalled, dt),
            };
        }

        /// <summary>Sortie propre : oreilles relâchées, freins relâchés, voile ouverte, au-dessus de 40 m, pendant `seconds`.</summary>
        static LessonStep ExitStep(string key, float seconds)
        {
            var h = new Hold(seconds);
            return new LessonStep
            {
                TextKey = key,
                Fatal = AcroLow,
                Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && !pg.BigEars && pg.EarsPull < 0.05f
                    && pg.BrakeLeft < 0.1f && pg.BrakeRight < 0.1f && pg.CollapsedFraction < 0.05f && !pg.Stalled
                    && pg.HeightAboveGround() >= AcroMinAglM, dt),
            };
        }

        /// <summary>Virage de `deg` degrés dans le sens `side` (−1 gauche, +1 droite) : au frein (`brakes`), ou à la sellette
        /// seule (`brakes` faux). Le cap est cumulé. `minBrake` : course de frein du côté. `fatal` : échec propre à l'étape.</summary>
        static LessonStep TurnStep(string key, int side, float deg, bool shift, float minBrake = 0.15f, Func<Paraglider, string> fatal = null)
        {
            float prev = 0f, acc = 0f;
            bool started = false;
            return new LessonStep
            {
                TextKey = key,
                Fatal = fatal,
                Enter = pg => { prev = pg.HeadingDeg; acc = 0f; started = true; },
                Done = (pg, dt) =>
                {
                    if (!started) { prev = pg.HeadingDeg; started = true; }
                    float h = pg.HeadingDeg;
                    float d = TaskRules.WrapDeg(h - prev);
                    prev = h;
                    if (!TaskRules.Flying(pg)) return false;
                    bool ok = shift
                        ? (pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f && pg.WeightShift * side > 0.5f)
                        : (side < 0 ? pg.BrakeLeft : pg.BrakeRight) > minBrake;
                    if (ok && d * side > 0f) acc += Math.Abs(d);
                    return acc >= deg;
                },
            };
        }

        /// <summary>Altitude gagnée en ascendance (vario positif) : `metres` à cumuler.</summary>
        static LessonStep GainStep(string key, float metres)
        {
            float gain = 0f, prev = 0f;
            bool has = false;
            return new LessonStep
            {
                TextKey = key,
                Done = (pg, dt) =>
                {
                    if (!TaskRules.Flying(pg)) { has = false; return false; }
                    float alt = (float)pg.Altitude();
                    if (has && pg.Vario > 0f && alt > prev) gain += alt - prev;
                    prev = alt;
                    has = true;
                    return gain >= metres;
                },
            };
        }

        /// <summary>Parcours : `metres` parcourus au sol du vol (à vol d'oiseau cumulé) pendant que `cond` est vraie.</summary>
        static LessonStep PathStep(string key, float metres, Func<Paraglider, bool> cond)
        {
            float acc = 0f;
            bool has = false;
            Vector2 prev = Vector2.Zero;
            return new LessonStep
            {
                TextKey = key,
                Done = (pg, dt) =>
                {
                    var p = TaskRules.PilotXZ(pg);
                    if (has && cond(pg)) acc += Vector2.Distance(p, prev);
                    prev = p;
                    has = true;
                    return acc >= metres;
                },
            };
        }

        /// <summary>Passage d'une balise : le pilote en vol dans le cylindre `radius` autour de `p` ; `speed` : accélérateur
        /// enfoncé au passage. `index` / `count` : rang de la balise (repère du guidage).</summary>
        static LessonStep GateStep(string key, Vector2 p, float radius, bool speed, int index, int count)
        {
            return new LessonStep
            {
                TextKey = key,
                Done = (pg, dt) => TaskRules.Flying(pg) && Dist2(pg, p, radius) && (!speed || pg.Speedbar > 0.5f),
                Aim = new LessonAim(p, index, count, index == count),
            };
        }

        /// <summary>Posé visé : voile posée, debout, à `radiusM` ou moins du point `target` (x, z). Un posé plus loin échoue.</summary>
        static LessonStep LandingStep(string key, Vector2 target, float radiusM) => new LessonStep
        {
            TextKey = key,
            Done = (pg, dt) => pg.CurrentState == Paraglider.State.Landed && pg.PilotState.Standing && Dist2(pg, target, radiusM),
            Fatal = pg => pg.CurrentState == Paraglider.State.Landed && !Dist2(pg, target, radiusM) ? "LS_FAIL_FAR" : null,
            Aim = new LessonAim(target, 0, 0, true),
        };

        /// <summary>Fermeture provoquée (à l'entrée) : faite quand elle a été vue puis s'est rouverte (1 s stable).</summary>
        static LessonStep CollapseStep(string key, Action<Paraglider> provoke)
        {
            bool seen = false;
            var reopened = new Hold(1f);
            return new LessonStep
            {
                TextKey = key,
                Enter = provoke,
                Done = (pg, dt) =>
                {
                    if (pg.CollapsedFraction >= 0.2f) seen = true;
                    return seen && reopened.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f, dt);
                },
            };
        }

        /// <summary>Récupération : voile rouverte, freins relâchés, vol droit pendant 5 s.</summary>
        static LessonStep RecoverStep()
        {
            var h = new Hold(5f);
            return new LessonStep
            {
                TextKey = "LS_SIV_RECOVER",
                Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && pg.CollapsedFraction < 0.05f
                                            && pg.BrakeLeft < 0.1f && pg.BrakeRight < 0.1f, dt),
            };
        }
    }
}
