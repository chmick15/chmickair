using System;
using System.Collections.Generic;

// Missions de la Vallée du Mickair (jalon 6) : dix missions placées sur les décollages, balises et posés réels de
// region.json. Une mission décrit son départ (décollage à pied), sa cible (balises, posé ou distance), sa météo imposée
// (préréglage existant), la licence exigée (acquise à l'école) et sa récompense en pièces. Les positions viennent des
// POI : rien n'est écrit en coordonnées.
namespace ChMickair.Sim
{
    public enum MissionKind { Distance, Gates, Precision, Lift }

    public sealed class MissionDef
    {
        public string Id = "", NameKey = "", BriefKey = "";
        public MissionKind Kind;
        /// <summary>Décollage où l'on est déposé à pied (POI « takeoff »).</summary>
        public string Launch = "";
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
        /// <summary>Balises : le score est un temps (plus bas = mieux) ; sinon plus haut = mieux.</summary>
        public bool LowerIsBetter => Kind == MissionKind.Gates;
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
                new MissionDef { Id = "dist_cumulus_6", Kind = MissionKind.Distance, Launch = "deco_cumulus", TargetM = 6000f, Preset = "cross_day", Licence = "cross", RewardCoins = 12, NameKey = "MS_DIST_CUMULUS_6_NAME", BriefKey = "MS_DIST_CUMULUS_6_BRIEF" },
                new MissionDef { Id = "gates_cumulus", Kind = MissionKind.Gates, Launch = "deco_cumulus", GatePois = new[] { "atterro_saint_aile", "saint_aile" }, Preset = "cross_day", Licence = "cross", RewardCoins = 15, NameKey = "MS_GATES_CUMULUS_NAME", BriefKey = "MS_GATES_CUMULUS_BRIEF" },
                new MissionDef { Id = "gates_alpages", Kind = MissionKind.Gates, Launch = "deco_alpages", GatePois = new[] { "saint_aile", "atterro_saint_aile" }, Preset = "post_frontal", Licence = "cross", RewardCoins = 15, NameKey = "MS_GATES_ALPAGES_NAME", BriefKey = "MS_GATES_ALPAGES_BRIEF" },
                new MissionDef { Id = "lift_cumulus_200", Kind = MissionKind.Lift, Launch = "deco_cumulus", TargetM = 200f, Preset = "cross_day", Licence = "cross", RewardCoins = 12, NameKey = "MS_LIFT_CUMULUS_200_NAME", BriefKey = "MS_LIFT_CUMULUS_200_BRIEF" },
                new MissionDef { Id = "lift_brise_150", Kind = MissionKind.Lift, Launch = "deco_brise", TargetM = 150f, Preset = "cross_day", Licence = "cross", RewardCoins = 10, NameKey = "MS_LIFT_BRISE_150_NAME", BriefKey = "MS_LIFT_BRISE_150_BRIEF" },
                new MissionDef { Id = "dist_venturi_8", Kind = MissionKind.Distance, Launch = "deco_mont_venturi", TargetM = 8000f, Preset = "post_frontal", Licence = "siv", RewardCoins = 20, NameKey = "MS_DIST_VENTURI_8_NAME", BriefKey = "MS_DIST_VENTURI_8_BRIEF" },
                new MissionDef { Id = "gates_brise", Kind = MissionKind.Gates, Launch = "deco_brise", GatePois = new[] { "atterro_port", "port_thermique" }, Preset = "cross_day", Licence = "siv", RewardCoins = 25, NameKey = "MS_GATES_BRISE_NAME", BriefKey = "MS_GATES_BRISE_BRIEF" },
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
                case MissionKind.Lift:
                    return new GainTask(m.TargetM);
                case MissionKind.Precision:
                    var t = region.Poi(m.Target) ?? throw new ArgumentException("Posé inconnu : " + m.Target);
                    return new PrecisionTask(t.X, t.Z);
                case MissionKind.Gates:
                    var gates = new List<Gate>();
                    foreach (var id in m.GatePois)
                    {
                        var p = region.Poi(id) ?? throw new ArgumentException("Balise inconnue : " + id);
                        gates.Add(new Gate(p.X, p.Z, GateRadiusM));
                    }
                    return new GatesTask(gates);
            }
            throw new ArgumentOutOfRangeException(nameof(m));
        }

        /// <summary>Position (x, z) des balises d'une mission, dans l'ordre (pour la carte et la 3D).</summary>
        public static List<Gate> GatesOf(MissionDef m, RegionData region)
        {
            var list = new List<Gate>();
            foreach (var id in m.GatePois)
            {
                var p = region.Poi(id);
                if (p != null) list.Add(new Gate(p.X, p.Z, GateRadiusM));
            }
            return list;
        }
    }
}
