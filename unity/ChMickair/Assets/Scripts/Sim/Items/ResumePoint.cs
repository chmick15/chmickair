using System;
using System.Collections.Generic;
using ChMickair.Sim;

// Reprise (v19, recommandation 5) : la dernière position à pied, et le lieu le plus proche, rangés dans les drapeaux de
// l'inventaire (donc dans progress.json). Mise à jour à pied seulement : en vol, la position reste celle du dernier lieu
// posé à pied (« dernier lieu sûr »). Au lancement suivant, le menu propose « Reprendre où tu étais (<lieu>) ».
namespace ChMickair.Sim
{
    public static class ResumePoint
    {
        /// <summary>Clé du drapeau de reprise dans Inventory.Flags.</summary>
        public const string FlagKey = "resume";

        /// <summary>Position reprise : coordonnées du monde (x, z) dans la région, identifiant de la région et lieu le plus proche.</summary>
        public struct Spot
        {
            public float X, Z;
            public string Region, Poi;
        }

        /// <summary>Enregistre la position à pied (la marche ne la déplace pas pendant un vol : l'appelant ne l'appelle qu'à pied).</summary>
        public static void Record(Inventory inv, float x, float z, string region, string nearestPoi)
        {
            inv.Flags[FlagKey] = new Dictionary<string, object>
            {
                { "x", (double)x }, { "z", (double)z },
                { "region", region ?? "" }, { "poi", nearestPoi ?? "" },
            };
        }

        /// <summary>Lit la reprise enregistrée ; faux s'il n'y en a pas (ou si elle est illisible).</summary>
        public static bool TryRead(Inventory inv, out Spot spot)
        {
            spot = default(Spot);
            if (!inv.Flags.TryGetValue(FlagKey, out var o) || !(o is Dictionary<string, object> d)) return false;
            if (!(d.TryGetValue("x", out var x) && x is double dx) || !(d.TryGetValue("z", out var z) && z is double dz)) return false;
            if (double.IsNaN(dx) || double.IsNaN(dz) || double.IsInfinity(dx) || double.IsInfinity(dz)) return false;
            spot.X = (float)dx;
            spot.Z = (float)dz;
            spot.Region = d.TryGetValue("region", out var r) && r is string rs ? rs : "";
            spot.Poi = d.TryGetValue("poi", out var p) && p is string ps ? ps : "";
            return true;
        }

        /// <summary>Lieu le plus proche de (x, z) parmi `pois` (distance horizontale) ; null s'il n'y en a pas.</summary>
        public static Poi Nearest(IEnumerable<Poi> pois, float x, float z)
        {
            Poi best = null;
            float bestD2 = float.MaxValue;
            foreach (var p in pois)
            {
                float dx = p.X - x, dz = p.Z - z;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; best = p; }
            }
            return best;
        }
    }
}
