using System;

// Marche à pied (v30, hike & fly) : temps de montée d'un pilote qui marche. Logique pure, sans sentier. Le joueur marche
// sur le réseau réel (Walker) et son temps est chronométré ; les IA n'ont pas de marcheur : leur temps de montée est estimé
// ici. Estimation : règle de Naismith (4 km/h à plat, 300 m/h en montée, 500 m/h en descente, plus la moitié du plus petit
// des deux temps, comme TrailNetwork.HikingTimeHours), appliquée à la ligne droite entre deux lieux, majorée de 30 % pour
// suivre le sentier. Le dénivelé vient du relief de la région (GroundAt), donc la montée d'un sentier raide compte.
namespace ChMickair.Sim
{
    public static class WalkPace
    {
        /// <summary>Rayon (m) autour du décollage désigné : y être arrivé à pied vaut « décollage atteint ».</summary>
        public const float WalkRadiusM = 40f;
        /// <summary>Surcoût du sentier par rapport à la ligne droite (×).</summary>
        public const float DetourFactor = 1.3f;
        /// <summary>Marche maximale acceptée pour un défi ou une manche (s) : une heure et demie.</summary>
        public const float MaxWalkS = 5400f;

        /// <summary>Temps de marche (h) : Naismith (distance, montée, descente).</summary>
        public static double HoursFor(double lengthM, double ascentM, double descentM)
        {
            double tH = lengthM / 4000.0;
            double tV = ascentM / 300.0 + descentM / 500.0;
            return Math.Max(tH, tV) + Math.Min(tH, tV) * 0.5;
        }

        /// <summary>Temps de marche estimé (s) entre deux lieux de la région (POI). +∞ si un lieu manque.</summary>
        public static double EstimateS(RegionData region, string fromPoi, string toPoi)
        {
            var a = region.Poi(fromPoi);
            var b = region.Poi(toPoi);
            if (a == null || b == null) return double.PositiveInfinity;
            return EstimateS(region, new System.Numerics.Vector2(a.X, a.Z), new System.Numerics.Vector2(b.X, b.Z));
        }

        /// <summary>Même estimation entre deux points quelconques du sol (v33 : personnages et objets, sans lieu de la carte).</summary>
        public static double EstimateS(RegionData region, System.Numerics.Vector2 a, System.Numerics.Vector2 b)
        {
            float dx = b.X - a.X, dz = b.Y - a.Y;
            double total = Math.Sqrt(dx * dx + dz * dz);
            int n = Math.Max(1, (int)Math.Ceiling(total / 25.0));
            double up = 0.0, down = 0.0;
            float prev = region.GroundAt(a.X, a.Y);
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                float h = region.GroundAt(a.X + dx * t, a.Y + dz * t);
                float d = h - prev;
                if (d > 0f) up += d; else down -= d;
                prev = h;
            }
            return HoursFor(total * DetourFactor, up, down) * 3600.0;
        }
    }
}
