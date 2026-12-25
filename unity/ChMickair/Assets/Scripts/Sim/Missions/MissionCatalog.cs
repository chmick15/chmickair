using System;
using System.Collections.Generic;

// Missions de la Vallée du Mickair (jalon 6) : dix missions placées sur les décollages, balises et posés réels de
// region.json. Une mission décrit son départ (décollage à pied), sa cible (balises, posé ou distance), sa météo imposée
// (préréglage existant), la licence exigée (acquise à l'école) et sa récompense en pièces. Les positions viennent des
// POI : rien n'est écrit en coordonnées.
namespace ChMickair.Sim
{
    /// <summary>v30 : Duration = tenir l'air `TargetM` secondes (TargetM lu en secondes pour ce type).</summary>
    /// <summary>v30 : HikeFly = partir à pied de `WalkFrom`, monter au décollage `Launch`, voler jusqu'aux balises (temps total).</summary>
    /// <summary>MS4 : Altitude (ex-« Lift ») = gagner `TargetM` m au-dessus de l'altitude de départ ; le score est le gain maximal atteint
    /// (même définition que la discipline « Gain d'altitude » en ligne, regles-disciplines-en-ligne.md § 1.2).</summary>
    public enum MissionKind { Distance, Gates, Precision, Altitude, Duration, HikeFly }

    public sealed class MissionDef
    {
        public string Id = "", NameKey = "", BriefKey = "";
        public MissionKind Kind;
        /// <summary>Décollage où l'on est déposé à pied (POI « takeoff »).</summary>
        public string Launch = "";
        /// <summary>v30 (hike & fly) : lieu bas où l'on part à pied (village ou atterrissage), POI quelconque.</summary>
        public string WalkFrom = "";
        /// <summary>Cible : POI de posé (Precision), ou de la balise finale en plus des balises (Gates ; facultatif).</summary>
        public string Target = "";
        /// <summary>Balises (POI), dans l'ordre de passage (Gates).</summary>
        public string[] GatePois = Array.Empty<string>();
        /// <summary>Distance (m) pour Distance, gain (m) pour Lift.</summary>
        public float TargetM;
        public string Preset = "";
        public float Hour;
        /// <summary>Licence exigée (« » = aucune).</summary>
        public string Licence = "";
        public int RewardCoins;
        /// <summary>Rayon (m) des balises de cette mission ; 0 = rayon par défaut (MissionCatalog.GateRadiusM). v33 : le défi de
        /// Chusín (crête du Soaring → atterrissage du Soaring, à 315 m) n'est plus réussi au décollage avec 400 m.</summary>
        public float GateRadiusM;
        /// <summary>La dernière balise est un atterrissage : il faut s'y poser, la survoler ne suffit pas.</summary>
        public bool LandToFinish;
        /// <summary>Défi du jour (DailyChallenges) : défi quotidien tiré par date, hors du catalogue des missions. Il paie sa récompense
        /// du jour une seule fois par jour (DailyProgress), jamais celle d'une mission ; `BaseId` : la mission dont il reprend le parcours
        /// (voile conseillée, texte).</summary>
        public bool Daily;
        public string BaseId = "";
        /// <summary>Balises : le score est un temps (plus bas = mieux) ; sinon plus haut = mieux.</summary>
        public bool LowerIsBetter => Kind == MissionKind.Gates || Kind == MissionKind.HikeFly;
    }

    public static class MissionCatalog
    {
        /// <summary>Rayon des cylindres de balises (m) : cylindre large, comme les balises de compétition.</summary>
        public const float GateRadiusM = 400f;

        public static List<MissionDef> All()
        {
            return new List<MissionDef>
            {
                new MissionDef { Id = "dist_alpages_3", Kind = MissionKind.Distance, Launch = "deco_alpages", TargetM = 3000f, Preset = "valley_breeze", Hour = 12f, Licence = "decollage", RewardCoins = 5, NameKey = "MS_DIST_ALPAGES_3_NAME", BriefKey = "MS_DIST_ALPAGES_3_BRIEF" },
                new MissionDef { Id = "precision_saint_aile", Kind = MissionKind.Precision, Launch = "deco_alpages", Target = "atterro_saint_aile", Preset = "blue_morning", Licence = "decollage", RewardCoins = 8, NameKey = "MS_PRECISION_SAINT_AILE_NAME", BriefKey = "MS_PRECISION_SAINT_AILE_BRIEF" },
                new MissionDef { Id = "precision_port", Kind = MissionKind.Precision, Launch = "deco_brise", Target = "atterro_port", Preset = "blue_morning", Licence = "decollage", RewardCoins = 8, NameKey = "MS_PRECISION_PORT_NAME", BriefKey = "MS_PRECISION_PORT_BRIEF" },
                // v28 : défi de Chus, du Speedfly à la pente-école des Prés.
                new MissionDef { Id = "precision_ecole", Kind = MissionKind.Precision, Launch = "deco_speedfly", Target = "atterro_ecole", Preset = "blue_morning", Licence = "decollage", RewardCoins = 8, NameKey = "MS_PRECISION_ECOLE_NAME", BriefKey = "MS_PRECISION_ECOLE_BRIEF" },
                new MissionDef { Id = "dist_cumulus_6", Kind = MissionKind.Distance, Launch = "deco_cumulus", TargetM = 6000f, Preset = "cross_day", Licence = "cross", RewardCoins = 12, NameKey = "MS_DIST_CUMULUS_6_NAME", BriefKey = "MS_DIST_CUMULUS_6_BRIEF" },
                new MissionDef { Id = "gates_cumulus", Kind = MissionKind.Gates, Launch = "deco_cumulus", GatePois = new[] { "atterro_saint_aile", "saint_aile" }, Preset = "cross_day", Licence = "cross", RewardCoins = 15, NameKey = "MS_GATES_CUMULUS_NAME", BriefKey = "MS_GATES_CUMULUS_BRIEF" },
                new MissionDef { Id = "gates_alpages", Kind = MissionKind.Gates, Launch = "deco_alpages", GatePois = new[] { "saint_aile", "atterro_saint_aile" }, Preset = "post_frontal", Licence = "cross", RewardCoins = 15, NameKey = "MS_GATES_ALPAGES_NAME", BriefKey = "MS_GATES_ALPAGES_BRIEF" },
                new MissionDef { Id = "lift_cumulus_200", Kind = MissionKind.Altitude, Launch = "deco_cumulus", TargetM = 200f, Preset = "cross_day", Licence = "cross", RewardCoins = 12, NameKey = "MS_LIFT_CUMULUS_200_NAME", BriefKey = "MS_LIFT_CUMULUS_200_BRIEF" },
                new MissionDef { Id = "lift_brise_150", Kind = MissionKind.Altitude, Launch = "deco_brise", TargetM = 150f, Preset = "cross_day", Licence = "cross", RewardCoins = 10, NameKey = "MS_LIFT_BRISE_150_NAME", BriefKey = "MS_LIFT_BRISE_150_BRIEF" },
                new MissionDef { Id = "dist_venturi_8", Kind = MissionKind.Distance, Launch = "deco_mont_venturi", TargetM = 8000f, Preset = "post_frontal", Licence = "siv", RewardCoins = 20, NameKey = "MS_DIST_VENTURI_8_NAME", BriefKey = "MS_DIST_VENTURI_8_BRIEF" },
                new MissionDef { Id = "gates_brise", Kind = MissionKind.Gates, Launch = "deco_brise", GatePois = new[] { "atterro_port", "port_thermique" }, Preset = "cross_day", Licence = "siv", RewardCoins = 25, NameKey = "MS_GATES_BRISE_NAME", BriefKey = "MS_GATES_BRISE_BRIEF" },
                // v30 : nouveaux défis des PNJ (Chusín, Adan, Elias) et du tableau des missions.
                new MissionDef { Id = "dist_brise_4", Kind = MissionKind.Distance, Launch = "deco_brise", TargetM = 4000f, Preset = "cross_day", Licence = "decollage", RewardCoins = 8, NameKey = "MS_DIST_BRISE_4_NAME", BriefKey = "MS_DIST_BRISE_4_BRIEF" },
                new MissionDef { Id = "duree_alpages_600", Kind = MissionKind.Duration, Launch = "deco_alpages", TargetM = 600f, Preset = "valley_breeze", Licence = "decollage", RewardCoins = 8, NameKey = "MS_DUREE_ALPAGES_600_NAME", BriefKey = "MS_DUREE_ALPAGES_600_BRIEF" },
                // Aller-retour : du Cumulus jusqu'à l'atterrissage de Saint-Aile, puis retour sur la crête du Soaring.
                new MissionDef { Id = "aller_retour_cumulus", Kind = MissionKind.Gates, Launch = "deco_cumulus", GatePois = new[] { "atterro_saint_aile", "deco_soaring" }, Preset = "cross_day", Licence = "cross", RewardCoins = 12, NameKey = "MS_ALLER_RETOUR_CUMULUS_NAME", BriefKey = "MS_ALLER_RETOUR_CUMULUS_BRIEF" },
                new MissionDef { Id = "precision_acro", Kind = MissionKind.Precision, Launch = "deco_acro", Target = "atterro_acro", Preset = "blue_morning", Licence = "decollage", RewardCoins = 8, NameKey = "MS_PRECISION_ACRO_NAME", BriefKey = "MS_PRECISION_ACRO_BRIEF" },
                new MissionDef { Id = "precision_cross", Kind = MissionKind.Precision, Launch = "deco_cross", Target = "atterro_cross", Preset = "blue_morning", Licence = "cross", RewardCoins = 10, NameKey = "MS_PRECISION_CROSS_NAME", BriefKey = "MS_PRECISION_CROSS_BRIEF" },
                // v30 : hike & fly (Chusín) : à pied de Saint-Aile à la crête du Soaring, puis vol jusqu'à l'atterrissage du Soaring.
                new MissionDef { Id = "hike_soaring", Kind = MissionKind.HikeFly, WalkFrom = "saint_aile", Launch = "deco_soaring", GatePois = new[] { "atterro_soaring" }, GateRadiusM = 100f, LandToFinish = true, Preset = "blue_morning", Licence = "decollage", RewardCoins = 12, NameKey = "MS_HIKE_SOARING_NAME", BriefKey = "MS_HIKE_SOARING_BRIEF" },
                new MissionDef { Id = "lift_venturi_180", Kind = MissionKind.Altitude, Launch = "deco_mont_venturi", TargetM = 180f, Preset = "cross_day", Licence = "cross", RewardCoins = 10, NameKey = "MS_LIFT_VENTURI_180_NAME", BriefKey = "MS_LIFT_VENTURI_180_BRIEF" },
            };
        }

        public static MissionDef Find(string id)
        {
            foreach (var m in All()) if (m.Id == id) return m;
            return null;
        }

        /// <summary>Vrai si tous les POI référencés existent dans la région, avec le bon type. Renvoie le message d'erreur,
        /// ou une chaîne vide.</summary>
        public static string Check(MissionDef m, RegionData region)
        {
            if (!Typed(region, m.Launch, "takeoff")) return m.Id + " : décollage inconnu " + m.Launch;
            if (!string.IsNullOrEmpty(m.Target) && !Typed(region, m.Target, "landing")) return m.Id + " : posé inconnu " + m.Target;
            if (!string.IsNullOrEmpty(m.WalkFrom) && region.Poi(m.WalkFrom) == null) return m.Id + " : départ à pied inconnu " + m.WalkFrom;
            foreach (var g in m.GatePois)
                if (region.Poi(g) == null) return m.Id + " : balise inconnue " + g;
            return "";
        }

        static bool Typed(RegionData region, string id, string type)
        {
            var p = region.Poi(id);
            return p != null && p.Type == type;
        }

        /// <summary>Tâche de vol correspondant à la mission, positions lues dans la région.</summary>
        public static IFlightTask Build(MissionDef m, RegionData region)
        {
            var launch = region.Poi(m.Launch) ?? throw new ArgumentException("Décollage inconnu : " + m.Launch);
            switch (m.Kind)
            {
                case MissionKind.Distance:
                    return new DistanceTask(launch.X, launch.Z, m.TargetM);
                case MissionKind.Altitude:
                    return new AltitudeTask(m.TargetM);
                case MissionKind.Duration:
                    return new DurationTask(m.TargetM);
                case MissionKind.HikeFly:
                {
                    var goal = new List<Gate>();
                    foreach (var id in m.GatePois)
                    {
                        var p = region.Poi(id) ?? throw new ArgumentException("Balise inconnue : " + id);
                        goal.Add(new Gate(p.X, p.Z, RadiusOf(m)));
                    }
                    return new HikeFlyTask(launch.X, launch.Z, new GatesTask(goal, m.LandToFinish));
                }
                case MissionKind.Precision:
                    var t = region.Poi(m.Target) ?? throw new ArgumentException("Posé inconnu : " + m.Target);
                    return new PrecisionTask(t.X, t.Z);
                case MissionKind.Gates:
                    var gates = new List<Gate>();
                    foreach (var id in m.GatePois)
                    {
                        var p = region.Poi(id) ?? throw new ArgumentException("Balise inconnue : " + id);
                        gates.Add(new Gate(p.X, p.Z, RadiusOf(m)));
                    }
                    return new GatesTask(gates);
            }
            throw new ArgumentOutOfRangeException(nameof(m));
        }

        /// <summary>Rayon réel des balises d'une mission (m) : son rayon propre, sinon le rayon par défaut.</summary>
        public static float RadiusOf(MissionDef m) => m.GateRadiusM > 0f ? m.GateRadiusM : GateRadiusM;

        /// <summary>Position (x, z) des balises d'une mission, dans l'ordre (pour la carte et la 3D).</summary>
        public static List<Gate> GatesOf(MissionDef m, RegionData region)
        {
            var list = new List<Gate>();
            foreach (var id in m.GatePois)
            {
                var p = region.Poi(id);
                if (p != null) list.Add(new Gate(p.X, p.Z, RadiusOf(m)));
            }
            return list;
        }
    }
}
