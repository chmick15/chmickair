using System.Collections.Generic;

// Fiche des hameaux (v28) : ce qu'on trouve dans un hameau et comment y aller, pour la carte M et « Aller à… ».
// Pur (sans Unity) : les textes viennent de l'interface (Loc). Les hameaux sont des lieux comme les villages :
// même Poi (type « village »), même itinéraire (TrailNetwork.AddHamlets), même arrêt de navette (Shuttle).
namespace ChMickair.Sim
{
    public static class HamletSheet
    {
        /// <summary>Distance horizontale (m) sous laquelle un personnage est « au hameau ».</summary>
        public const float ResidentRadiusM = 100f;

        /// <summary>Services possibles d'un hameau (clés de texte côté interface).</summary>
        public const string ServiceFountain = "fountain", ServiceShuttle = "shuttle";

        /// <summary>Le hameau d'identifiant `id`, ou null.</summary>
        public static Hamlet Find(Hamlets hamlets, string id)
        {
            if (hamlets == null || string.IsNullOrEmpty(id)) return null;
            return hamlets.List.Find(h => h.Id == id);
        }

        /// <summary>Le hameau vu comme un lieu : nom, type village, position au sol.</summary>
        public static Poi PoiOf(Hamlet h) => new Poi { Id = h.Id, Name = h.Name, Type = "village", X = h.Pos.X, Y = h.Pos.Y, Z = h.Pos.Z };

        /// <summary>Personnages (Npcs) à moins de <see cref="ResidentRadiusM"/> du hameau, dans l'ordre de Npcs.Ids.</summary>
        public static List<string> Residents(Hamlet h, Npcs npcs)
        {
            var list = new List<string>();
            foreach (var id in npcs.Ids)
            {
                var p = npcs.Positions[id];
                float dx = p.X - h.Pos.X, dz = p.Z - h.Pos.Z;
                if (dx * dx + dz * dz <= ResidentRadiusM * ResidentRadiusM) list.Add(id);
            }
            return list;
        }

        /// <summary>Services du hameau : la fontaine (gourde gratuite, chaque hameau en a une) et l'arrêt de navette.</summary>
        public static List<string> Services(Hamlet h, Shuttle shuttle)
        {
            var list = new List<string> { ServiceFountain };
            if (shuttle != null && shuttle.Stops.ContainsKey(h.Id)) list.Add(ServiceShuttle);
            return list;
        }
    }
}
