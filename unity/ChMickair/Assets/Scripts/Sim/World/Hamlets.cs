using System;
using System.Collections.Generic;
using System.Numerics;

// Hameaux d'altitude : de petits groupes de chalets près des décollages et
// des gares, pour que tout ne soit pas concentré à Saint-Aile. Chacun a une
// fontaine (gourde gratuite qui réapparaît) et un arrêt de la navette.
namespace ChMickair.Sim
{
    public sealed class Hamlet
    {
        public string Id, Name;
        public Vector3 Pos;
        public int Houses;
    }

    public sealed class Hamlets
    {
        /// <summary>id, nom, lieu de référence, distance (m), angle (°), nombre de chalets.</summary>
        public static readonly (string Id, string Name, string Poi, float Dist, float Deg, int Houses)[] Defs =
        {
            ("granges", "Les Granges", "deco_alpages", 240f, 200f, 7),
            ("brise", "Hameau de la Brise", "deco_brise", 260f, 210f, 6),
            ("venturi", "Venturi-le-Haut", "deco_mont_venturi", 260f, 190f, 6),
            ("plan_cumulus", "Plan du Cumulus", "deco_cumulus", 180f, 220f, 4),
            // Nouveaux hameaux (v26) : près de la Crête du Lac, de la pente-école et du Cross (atterrissage).
            ("hameau_crete", "Hameau du Crêt", "deco_crete_lac", 320f, 100f, 5),
            ("hameau_pres", "Hameau des Prés", "deco_ecole", 230f, 250f, 4),
            ("hameau_cross", "Hameau des Tuiles", "atterro_cross", 200f, 90f, 4),
        };

        public readonly RegionData Region;
        /// <summary>Hameaux dans l'ordre de Defs.</summary>
        public readonly List<Hamlet> List = new List<Hamlet>();
        readonly Dictionary<string, Hamlet> _byId = new Dictionary<string, Hamlet>();

        public Hamlets(RegionData region, Npcs npcs)
        {
            Region = region;
            foreach (var d in Defs)
            {
                var p = region.Poi(d.Poi);
                float a = d.Deg * SimMath.Deg2Rad;
                var xz = new Vector2(p.X, p.Z) + new Vector2(MathF.Sin(a), -MathF.Cos(a)) * d.Dist;
                xz = npcs.FlatSpot(xz, 150f);
                var h = new Hamlet { Id = d.Id, Name = d.Name, Pos = new Vector3(xz.X, region.Hf.HeightAt(xz.X, xz.Y), xz.Y), Houses = d.Houses };
                List.Add(h);
                _byId[d.Id] = h;
            }
        }

        public Hamlet Get(string id) => _byId[id];
        public Vector3 Position(string id) => _byId[id].Pos;
    }
}
