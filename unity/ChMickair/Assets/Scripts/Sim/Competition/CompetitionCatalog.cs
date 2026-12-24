using System;
using System.Collections.Generic;
using System.Numerics;

// Compétitions contre IA (jalons 6 et 16) : cinq formats, définis sur les POI de la région (rien en coordonnées écrites).
//   - Course (Race) : départ commun EN L'AIR, balises dans l'ordre (la dernière est l'arrivée) ; le premier arrivé gagne.
//     Deux variantes par leur parcours : course longue (trois balises, ~11 km) et vitesse (descente de la Brise, ranking au temps) ;
//   - Précision (Precision) : chacun pose sur la cible ; classement à la distance du centre au posé. En série (Rounds = 3),
//     le total des trois manches fait le classement ;
//   - Distance libre (Distance) : le plus loin du décollage, à vol d'oiseau, avant le posé ;
//   - Soaring durée (Endurance) : le plus longtemps en l'air, sur la Crête du Soaring, avec des parakites Nanard.
// Les pièces suivent le rang (table Prize, multipliée par PrizeScale) ; la progression (CompetitionProgress) ne paie que
// l'amélioration du rang. Licence exigée : « decollage », « cross » ou « siv » (acquise à l'école).
namespace ChMickair.Sim
{
    // v34 (multijoueur) : Altitude = gain d'altitude maximal sur la durée (score = max(y) - départ), discipline en ligne.
    public enum CompetitionKind { Race = 0, Precision = 1, Distance = 2, Endurance = 3, Altitude = 4 }

    public sealed class CompetitionDef
    {
        public string Id = "", NameKey = "", BriefKey = "";
        public CompetitionKind Kind;
        /// <summary>Décollage : le départ commun est au-dessus, à `StartAltM` mètres.</summary>
        public string Launch = "";
        /// <summary>Course : balises dans l'ordre (la dernière est l'arrivée).</summary>
        public string[] GatePois = Array.Empty<string>();
        /// <summary>Précision : posé cible. Distance : point lointain visé par les IA. Durée : (vide, le décollage).</summary>
        public string Target = "";
        public float StartAltM = 60f;
        public string Preset = "";
        public float Hour;
        /// <summary>Licence exigée (« » = aucune).</summary>
        public string Licence = "";
        /// <summary>Durée maximale d'une manche (s) après le départ : au-delà, les retardataires sont classés hors course.</summary>
        public float TimeLimitS;
        /// <summary>Précision : nombre de manches (série) ; 1 pour les autres formats.</summary>
        public int Rounds = 1;
        /// <summary>Multiplicateur des pièces du podium.</summary>
        public int PrizeScale = 1;
        /// <summary>Voiles imposées aux IA (cinq, même pour tous les niveaux) ; null = catalogue par niveau.</summary>
        public string[] WingsOverride;
        /// <summary>v30 : noms des cinq IA de la compétition ; null = noms du circuit (PilotNames).</summary>
        public string[] NamesOverride;
        /// <summary>v30 (hike & fly) : lieu bas où le joueur part à pied ; il marche jusqu'au décollage `Launch`, puis vole
        /// par `GatePois`. Vide = course classique (départ en l'air).</summary>
        public string WalkFrom = "";
        /// <summary>Course : rayon (m) du posé d'arrivée. Au-dessus de 0, la dernière balise est un atterrissage : il faut s'y poser dans ce
        /// rayon, la survoler ne suffit pas (0 = balise ordinaire, franchie en vol).</summary>
        public float FinishLandingM;
        /// <summary>v34 (slalom en ligne) : circuit fermé de `LoopGates` portes (6 à 10) en anneau de rayon `LoopRadiusM` autour du
        /// décollage, chacune de rayon `LoopGateRadiusM` ; 0 = balises des POI (`GatePois`).</summary>
        public int LoopGates;
        public float LoopRadiusM, LoopGateRadiusM;
        /// <summary>v34 : tours du circuit (1 à 3) ; le compteur de portes repart de zéro à chaque tour, le chrono continue.</summary>
        public int Laps = 1;
    }

    /// <summary>Parcours d'une manche, en repère de la simulation.</summary>
    public sealed class CourseSpec
    {
        /// <summary>Course : cylindres dans l'ordre (le dernier est l'arrivée).</summary>
        public readonly List<Gate> Gates = new List<Gate>();
        /// <summary>Précision : centre de la cible. Distance : point visé par les IA. Durée : point du décollage.</summary>
        public float TargetX, TargetZ;
        /// <summary>Départ commun (position du pilote, en l'air) et cap de départ.</summary>
        public Vector3 Start;
        public float StartHeadingDeg;
        /// <summary>Plafond d'enroulement (m) : au-delà, les IA ne s'enroulent plus (course : au-dessus du départ).</summary>
        public float CeilingM = float.MaxValue;
        /// <summary>v30 (hike & fly) : départ à pied au décollage (WalkX/Z, rayon WalkRadiusM) ; WalkEstimateS = marche estimée
        /// (s) de ce décollage, base du temps de montée des IA (CompetitionRun).</summary>
        public bool HasWalk;
        public float WalkX, WalkZ, WalkRadiusM;
        public double WalkEstimateS;
        /// <summary>Course : la dernière balise est franchie en s'y posant (CompetitionDef.FinishLandingM), pas en la survolant.</summary>
        public bool LandToFinish;
        /// <summary>v34 : tours du circuit (Race, au moins 1).</summary>
        public int Laps = 1;
    }

    public static class CompetitionCatalog
    {
        /// <summary>Rang → pièces (du 1er au 6e) ; hors du podium à six, rien.</summary>
        public static readonly int[] PrizeTable = { 30, 20, 12, 8, 5, 3 };

        /// <summary>Score d'une manche qui ne se pose pas (précision en série) : pénalité en mètres.</summary>
        public const float SeriesPenaltyM = 100f;

        // v25.2 : Théo (le vendeur) n'est plus un pilote IA ; Chus et Nieves entrent au circuit, Sana devient Inés.
        // v29 : noms du client. Mireille → Patricia, Inés → Cesar, Gaspard → Luis (Gaspard reste un PNJ). Noms seulement
        // affichés : la graine et la voile de chaque IA dépendent de son rang, pas de son nom.
        public static readonly string[] PilotNames = { "Patricia", "Chus", "Cesar", "Luis", "Nieves" };

        /// <summary>Voiles des cinq IA, par niveau (du catalogue Niko, Piej, Nanard, Ch'Mick).</summary>
        static readonly string[][] Wings =
        {
            new[] { "niko_ecole", "niko_tranquila", "niko_bio", "piej_vieja", "niko_tranquila" },
            new[] { "niko_bio", "piej_ruta", "nanard_soar", "piej_cross", "niko_bio" },
            new[] { "piej_cross", "nanard_mini", "chmick_pivot", "chmick_acro", "nanard_soar" },
        };

        public static List<CompetitionDef> All()
        {
            return new List<CompetitionDef>
            {
                new CompetitionDef
                {
                    Id = "course_alpages", Kind = CompetitionKind.Race, Launch = "deco_alpages",
                    GatePois = new[] { "atterro_soaring", "saint_aile" }, StartAltM = 600f, TimeLimitS = 1200f,
                    Preset = "blue_morning", Hour = 12f, Licence = "cross",
                    NameKey = "CP_RACE_ALPAGES_NAME", BriefKey = "CP_RACE_ALPAGES_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "precision_soaring", Kind = CompetitionKind.Precision, Launch = "deco_soaring",
                    Target = "atterro_saint_aile", StartAltM = 120f, TimeLimitS = 420f,
                    Preset = "calm", Hour = 10f, Licence = "decollage",
                    NameKey = "CP_PRECISION_SOARING_NAME", BriefKey = "CP_PRECISION_SOARING_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "course_longue", Kind = CompetitionKind.Race, Launch = "deco_cumulus",
                    // v29 : balises à la portée d'un départ à 2 350 m (le Pic du Cumulus, à 3 091 m, était injouable) ; ~12 km.
                    // v33 : l'arrivée passe de Saint-Aile (le village, 0,9 km plus loin) à l'atterrissage de Saint-Aile : ~11 km,
                    // finesse requise sans ascendance 8,1 au lieu de 8,8 (MissionFeasibility), à la portée d'une voile intermédiaire
                    // (Prado 8,9) ; docs/fr/audit-defis-v33.md.
                    GatePois = new[] { "atterro_soaring", "atterro_ecole", "atterro_saint_aile" }, StartAltM = 300f, TimeLimitS = 3000f,
                    Preset = "cross_day", Hour = 13f, Licence = "siv", PrizeScale = 2,
                    NameKey = "CP_RACE_LONGUE_NAME", BriefKey = "V33M_RACE_LONGUE_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "vitesse_brise", Kind = CompetitionKind.Race, Launch = "deco_brise",
                    GatePois = new[] { "port_thermique", "atterro_port" }, StartAltM = 150f, TimeLimitS = 900f,
                    Preset = "blue_morning", Hour = 12f, Licence = "cross",
                    NameKey = "CP_RACE_VITESSE_NAME", BriefKey = "CP_RACE_VITESSE_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "distance_libre", Kind = CompetitionKind.Distance, Launch = "deco_cumulus",
                    Target = "mont_venturi", StartAltM = 200f, TimeLimitS = 1800f,
                    Preset = "cross_day", Hour = 13f, Licence = "cross", PrizeScale = 2,
                    NameKey = "CP_DISTANCE_NAME", BriefKey = "CP_DISTANCE_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "precision_serie", Kind = CompetitionKind.Precision, Launch = "deco_soaring",
                    Target = "atterro_saint_aile", StartAltM = 120f, TimeLimitS = 420f, Rounds = 3,
                    Preset = "blue_morning", Hour = 11f, Licence = "cross", PrizeScale = 2,
                    NameKey = "CP_SERIE_NAME", BriefKey = "CP_SERIE_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "soaring_duree", Kind = CompetitionKind.Endurance, Launch = "deco_soaring",
                    StartAltM = 60f, TimeLimitS = 900f, Preset = "soaring", Hour = 13f, Licence = "decollage",
                    WingsOverride = new[] { "nanard_mini", "nanard_soar", "nanard_soar", "nanard_mini", "nanard_soar" },
                    NameKey = "CP_ENDURANCE_NAME", BriefKey = "CP_ENDURANCE_BRIEF",
                },
                // v30 : trois compétitions de plus, sur des sites différents. Les IA portent les noms des nouveaux personnages.
                new CompetitionDef
                {
                    Id = "tour_des_pres", Kind = CompetitionKind.Race, Launch = "deco_speedfly",
                    GatePois = new[] { "deco_ecole", "atterro_ecole" }, StartAltM = 80f, TimeLimitS = 900f,
                    Preset = "cross_day", Hour = 13f, Licence = "decollage",
                    NamesOverride = new[] { "Chusín", "Lima", "Elias", "Flavie", "Julia" },
                    NameKey = "CP_RACE_PRES_NAME", BriefKey = "CP_RACE_PRES_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "precision_acro_serie", Kind = CompetitionKind.Precision, Launch = "deco_acro",
                    Target = "atterro_acro", StartAltM = 120f, TimeLimitS = 420f, Rounds = 3,
                    Preset = "blue_morning", Hour = 11f, Licence = "decollage",
                    NamesOverride = new[] { "Adan", "Julia", "Lima", "Chusín", "Flavie" },
                    NameKey = "CP_SERIE_ACRO_NAME", BriefKey = "CP_SERIE_ACRO_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "tour_des_cretes", Kind = CompetitionKind.Race, Launch = "deco_mont_venturi",
                    GatePois = new[] { "deco_soaring", "atterro_soaring" }, StartAltM = 150f, TimeLimitS = 2400f,
                    Preset = "blue_morning", Hour = 12f, Licence = "siv", PrizeScale = 2,
                    NamesOverride = new[] { "Elias", "Adan", "Flavie", "Chusín", "Lima" },
                    NameKey = "CP_RACE_CRETES_NAME", BriefKey = "CP_RACE_CRETES_BRIEF",
                },
                // v30 : hike & fly en course. Départ à pied à Saint-Aile ; première balise = la crête du Soaring (à pied), puis
                // l'atterrissage du Soaring en vol. Le temps compte la marche et le vol ; les IA marchent aussi (PaceFactor).
                new CompetitionDef
                {
                    Id = "montee_soaring", Kind = CompetitionKind.Race, Launch = "deco_soaring", WalkFrom = "saint_aile",
                    GatePois = new[] { "atterro_soaring" }, FinishLandingM = 100f, StartAltM = 20f, TimeLimitS = 7200f,
                    Preset = "cross_day", Hour = 13f, Licence = "decollage",
                    NamesOverride = new[] { "Lima", "Julia", "Adan", "Elias", "Flavie" },
                    NameKey = "CP_RACE_MONTEE_NAME", BriefKey = "CP_RACE_MONTEE_BRIEF",
                },
            };
        }

        public static CompetitionDef Find(string id)
        {
            foreach (var d in All()) if (d.Id == id) return d;
            return null;
        }

        /// <summary>Vérifie que les POI existent avec le bon type ; renvoie le message d'erreur, ou « ».</summary>
        public static string Check(CompetitionDef d, RegionData region)
        {
            var launch = region.Poi(d.Launch);
            if (launch == null || launch.Type != "takeoff") return d.Id + " : décollage inconnu " + d.Launch;
            if (d.Rounds < 1) return d.Id + " : manches < 1";
            if (!string.IsNullOrEmpty(d.WalkFrom) && region.Poi(d.WalkFrom) == null) return d.Id + " : départ à pied inconnu " + d.WalkFrom;
            switch (d.Kind)
            {
                case CompetitionKind.Race:
                    if (d.LoopGates > 0)
                    {
                        if (d.LoopGates < 6 || d.LoopGates > 10) return d.Id + " : le slalom veut 6 à 10 portes";
                        if (d.Laps < 1 || d.Laps > 3) return d.Id + " : tours hors de 1 à 3";
                        break;
                    }
                    if (d.GatePois.Length == 0) return d.Id + " : aucune balise";
                    foreach (var g in d.GatePois)
                        if (region.Poi(g) == null) return d.Id + " : balise inconnue " + g;
                    break;
                case CompetitionKind.Precision:
                    var t = region.Poi(d.Target);
                    if (t == null || t.Type != "landing") return d.Id + " : posé inconnu " + d.Target;
                    break;
                case CompetitionKind.Distance:
                    if (region.Poi(d.Target) == null) return d.Id + " : point lointain inconnu " + d.Target;
                    break;
            }
            return "";
        }

        /// <summary>Parcours de la compétition, lu dans la région. Départ en l'air au-dessus du décollage, cap vers la
        /// première balise ou vers la cible.</summary>
        public static CourseSpec Build(CompetitionDef d, RegionData region)
        {
            var launch = region.Poi(d.Launch) ?? throw new ArgumentException("Décollage inconnu : " + d.Launch);
            var c = new CourseSpec();
            float fx, fz;
            switch (d.Kind)
            {
                case CompetitionKind.Race when d.LoopGates > 0:
                {
                    // Slalom : anneau de portes serrées autour du décollage, la première dans le sens du décollage.
                    float h0 = launch.HeadingDeg * SimMath.Deg2Rad;
                    for (int k = 0; k < d.LoopGates; k++)
                    {
                        float a = h0 + k * (2f * MathF.PI / d.LoopGates);
                        c.Gates.Add(new Gate(launch.X + MathF.Sin(a) * d.LoopRadiusM, launch.Z - MathF.Cos(a) * d.LoopRadiusM, d.LoopGateRadiusM));
                    }
                    c.Laps = Math.Max(1, d.Laps);
                    fx = c.Gates[0].X; fz = c.Gates[0].Z;
                    break;
                }
                case CompetitionKind.Race:
                    foreach (var id in d.GatePois)
                    {
                        var p = region.Poi(id) ?? throw new ArgumentException("Balise inconnue : " + id);
                        c.Gates.Add(new Gate(p.X, p.Z, MissionCatalog.GateRadiusM));
                    }
                    if (d.FinishLandingM > 0f)
                    {
                        var last = c.Gates[c.Gates.Count - 1];
                        c.Gates[c.Gates.Count - 1] = new Gate(last.X, last.Z, d.FinishLandingM);
                        c.LandToFinish = true;
                    }
                    fx = c.Gates[0].X; fz = c.Gates[0].Z;
                    break;
                case CompetitionKind.Precision:
                    var t = region.Poi(d.Target) ?? throw new ArgumentException("Posé inconnu : " + d.Target);
                    c.TargetX = t.X;
                    c.TargetZ = t.Z;
                    fx = t.X; fz = t.Z;
                    break;
                case CompetitionKind.Distance:
                    var far = region.Poi(d.Target) ?? throw new ArgumentException("Point lointain inconnu : " + d.Target);
                    c.TargetX = far.X;
                    c.TargetZ = far.Z;
                    fx = far.X; fz = far.Z;
                    break;
                default:
                    // Durée : on tourne autour du décollage (la crête), départ face au vent du préréglage. Cap à l'est (avant) : vent de
                    // travers, les IA touchaient la crête en 7 à 30 s.
                    c.TargetX = launch.X;
                    c.TargetZ = launch.Z;
                    float from = (WeatherPreset.ById(d.Preset)?.WindDirDeg ?? 90f) * SimMath.Deg2Rad;
                    fx = launch.X + MathF.Sin(from) * 100f; fz = launch.Z - MathF.Cos(from) * 100f;
                    break;
            }
            // Départ en l'air : au moins 20 m au-dessus du sol (un départ « à la hauteur du décollage » serait posé).
            float startY = MathF.Max(launch.Y + d.StartAltM, region.GroundAt(launch.X, launch.Z) + 20f);
            c.Start = new Vector3(launch.X, startY, launch.Z);
            c.StartHeadingDeg = AiPilot.Bearing(launch.X, launch.Z, fx, fz);
            if (!string.IsNullOrEmpty(d.WalkFrom))
            {
                c.HasWalk = true;
                c.WalkX = launch.X;
                c.WalkZ = launch.Z;
                c.WalkRadiusM = WalkPace.WalkRadiusM;
                c.WalkEstimateS = WalkPace.EstimateS(region, d.WalkFrom, d.Launch);
            }
            switch (d.Kind)
            {
                case CompetitionKind.Race: c.CeilingM = startY + 300f; break;
                case CompetitionKind.Endurance: c.CeilingM = startY + 250f; break;
                // Précision : pas de montée au-delà du départ : les IA quittent la thermique et se posent dans le temps imparti.
                case CompetitionKind.Precision: c.CeilingM = startY + 10f; break;
                default: c.CeilingM = float.MaxValue; break;
            }
            return c;
        }

        /// <summary>Épreuves réservées au multijoueur (v34), à côté des événements solo (qui gardent leur économie) : speedfly en
        /// mini-voiles (descente-vitesse, slalom, précision), gain d'altitude, slalom, plus les deux disciplines déjà au
        /// catalogue (soaring durée et précision). Voir docs/fr/regles-disciplines-en-ligne.md.</summary>
        public static readonly string[] MiniWings = { "nanard_brisa", "nanard_soar", "nanard_mini", "nanard_sprint", "nanard_volta" };

        public static List<CompetitionDef> OnlineEvents()
        {
            return new List<CompetitionDef>
            {
                new CompetitionDef
                {
                    Id = "speedfly_vitesse", Kind = CompetitionKind.Race, Launch = "deco_speedfly",
                    GatePois = new[] { "deco_ecole", "atterro_ecole" }, StartAltM = 80f, TimeLimitS = 120f,
                    Preset = "cross_day", Hour = 13f, WingsOverride = MiniWings,
                    NameKey = "CP_SPEEDFLY_VITESSE_NAME", BriefKey = "CP_SPEEDFLY_VITESSE_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "speedfly_slalom", Kind = CompetitionKind.Race, Launch = "deco_speedfly",
                    LoopGates = 8, LoopRadiusM = 140f, LoopGateRadiusM = 40f, StartAltM = 150f, TimeLimitS = 90f,
                    Preset = "cross_day", Hour = 13f, WingsOverride = MiniWings,
                    NameKey = "CP_SPEEDFLY_SLALOM_NAME", BriefKey = "CP_SPEEDFLY_SLALOM_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "speedfly_precision", Kind = CompetitionKind.Precision, Launch = "deco_speedfly",
                    Target = "atterro_ecole", StartAltM = 80f, TimeLimitS = 120f,
                    Preset = "calm", Hour = 10f, WingsOverride = MiniWings,
                    NameKey = "CP_SPEEDFLY_PRECISION_NAME", BriefKey = "CP_SPEEDFLY_PRECISION_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "altitude", Kind = CompetitionKind.Altitude, Launch = "deco_cumulus",
                    StartAltM = 100f, TimeLimitS = 180f, Preset = "cross_day", Hour = 13f,
                    NameKey = "CP_ALTITUDE_NAME", BriefKey = "CP_ALTITUDE_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "slalom", Kind = CompetitionKind.Race, Launch = "deco_soaring",
                    LoopGates = 8, LoopRadiusM = 220f, LoopGateRadiusM = 60f, StartAltM = 250f, TimeLimitS = 300f,
                    Preset = "blue_morning", Hour = 12f,
                    NameKey = "CP_SLALOM_NAME", BriefKey = "CP_SLALOM_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "soaring", Kind = CompetitionKind.Endurance, Launch = "deco_soaring",
                    StartAltM = 30f, TimeLimitS = 300f, Preset = "soaring", Hour = 13f,
                    WingsOverride = new[] { "nanard_mini", "nanard_soar", "nanard_soar", "nanard_mini", "nanard_soar" },
                    NameKey = "CP_SOARING_NAME", BriefKey = "CP_SOARING_BRIEF",
                },
                new CompetitionDef
                {
                    Id = "precision", Kind = CompetitionKind.Precision, Launch = "deco_soaring",
                    Target = "atterro_saint_aile", StartAltM = 120f, TimeLimitS = 180f, Preset = "calm", Hour = 10f,
                    NameKey = "CP_PRECISION_SOARING_NAME", BriefKey = "CP_PRECISION_SOARING_BRIEF",
                },
            };
        }

        public static CompetitionDef FindOnline(string id)
        {
            foreach (var d in OnlineEvents()) if (d.Id == id) return d;
            return null;
        }

        /// <summary>Météo de la manche : préréglage de la compétition, heure figée à `Hour` (comme les missions : les
        /// thermiques sont au plus fort vers 13 h, à moitié à 11 h). Même graine pour tout le monde.</summary>
        public static Weather MakeWeather(CompetitionDef d, RegionData region, int seed)
        {
            var preset = WeatherPreset.ById(d.Preset) ?? throw new ArgumentException("Préréglage inconnu : " + d.Preset);
            if (d.Hour > 0f) preset.StartHour = d.Hour;
            return new Weather(region, preset, seed) { Dynamic = false };
        }

        /// <summary>Plateau des cinq IA d'un niveau. Noms et voiles fixes ; le niveau règle le pilotage.</summary>
        public static List<AiEntry> Roster(AiLevel level, ulong seed) => Roster(level, seed, null);

        /// <summary>Plateau d'une compétition : voiles imposées si la compétition en fixe (parakites Nanard, durée).</summary>
        public static List<AiEntry> Roster(CompetitionDef d, AiLevel level, ulong seed) => Roster(level, seed, d?.WingsOverride, d?.NamesOverride);

        static List<AiEntry> Roster(AiLevel level, ulong seed, string[] wingsOverride, string[] namesOverride = null)
        {
            var list = new List<AiEntry>();
            var wings = wingsOverride ?? Wings[(int)level];
            var names = namesOverride ?? PilotNames;
            for (int i = 0; i < PilotNames.Length; i++)
            {
                list.Add(new AiEntry
                {
                    Name = names[i], WingModel = wings[i], Size = "M", Level = level,
                    Seed = seed * 97UL + (ulong)(i + 1),
                });
            }
            return list;
        }

        /// <summary>Allure de marche d'une IA (v30, hike & fly) : facteur sur le temps de marche estimé. Débutant 1,10, confirmé
        /// 1,00, expert 0,92 ; ±6 % selon la graine et le rang de l'IA (déterministe). Les IA ne marchent pas à l'écran : leur
        /// temps de montée est simulé ainsi, puis elles volent depuis le décollage (CompetitionRun).</summary>
        public static double PaceFactor(AiLevel level, ulong seed, int index)
        {
            double f = level == AiLevel.Beginner ? 1.10 : level == AiLevel.Expert ? 0.92 : 1.00;
            ulong h = seed * 0x9E3779B97F4A7C15UL + (ulong)(index + 1) * 0xC2B2AE3D27D4EB4FUL;
            h ^= h >> 31;
            h *= 0xBF58476D1CE4E5B9UL;
            h ^= h >> 29;
            double u = (h % 1000UL) / 999.0;
            return f * (0.94 + 0.12 * u);
        }

        /// <summary>Pièces d'un rang (0 = hors classement, rien).</summary>
        public static int Prize(int rank) => rank >= 1 && rank <= PrizeTable.Length ? PrizeTable[rank - 1] : 0;

        /// <summary>Multiplicateur des pièces selon le niveau des IA (v18), en dixièmes : débutant ×1, confirmé ×1,5,
        /// expert ×2. Les records sont séparés par niveau (CompetitionProgress).</summary>
        public static int LevelMultTenths(AiLevel level)
        {
            switch (level)
            {
                case AiLevel.Confirmed: return 15;
                case AiLevel.Expert: return 20;
                default: return 10;
            }
        }

        /// <summary>Multiplicateur du niveau tel qu'il s'écrit (v21) : « 1 », « 1,5 » ou « 2 » (virgule en français et en espagnol).</summary>
        public static string LevelMultText(AiLevel level, string langCode)
        {
            int t = LevelMultTenths(level);
            return t % 10 == 0 ? (t / 10).ToString(System.Globalization.CultureInfo.InvariantCulture) : TextFormat.Decimal(t / 10.0, 1, langCode);
        }

        /// <summary>Pièces d'un rang avec le multiplicateur de la compétition (`scale`) et celui du niveau (arrondi à l'entier le
        /// plus proche, à moitié vers le haut : 5 × 1,5 = 8).</summary>
        public static int LevelPrizeFor(int rank, int scale, AiLevel level)
            => (Prize(rank) * Math.Max(1, scale) * LevelMultTenths(level) + 5) / 10;

        /// <summary>Pièces d'un rang dans une compétition, au niveau choisi (table × multiplicateur de la compétition × niveau).</summary>
        public static int PrizeFor(CompetitionDef d, int rank, AiLevel level = AiLevel.Beginner)
            => LevelPrizeFor(rank, d?.PrizeScale ?? 1, level);

        /// <summary>Graine d'un essai (v18) : la météo et les IA changent d'un essai à l'autre, mais un même essai (même
        /// compétition, même niveau, même numéro) est toujours le même : les tests restent reproductibles. Renvoie un entier > 0.</summary>
        public static int AttemptSeed(string id, AiLevel level, int attempt)
        {
            ulong h = 1469598103934665603UL;   // FNV-1a sur l'identifiant
            foreach (char c in id ?? "") { h ^= c; h *= 1099511628211UL; }
            h ^= (ulong)(level + 1) * 0x9E3779B97F4A7C15UL;
            h ^= (ulong)attempt * 0xC2B2AE3D27D4EB4FUL;
            // Mélange (splitmix64) pour que deux numéros voisins ne donnent pas des graines voisines.
            h += 0x9E3779B97F4A7C15UL;
            h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL;
            h = (h ^ (h >> 27)) * 0x94D049BB133111EBUL;
            h ^= h >> 31;
            return (int)(h % int.MaxValue) + 1;
        }
    }
}
