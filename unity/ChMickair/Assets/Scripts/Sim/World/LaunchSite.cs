using System;
using System.Numerics;

// Décollage libre (E hors d'un site officiel) : ce qui est physiquement possible à cet endroit.
// Fonction pure (aucun nœud), testée dans sim-tests-world.
//   1. Refusé : hors de la carte, dans l'eau, sur un bâtiment, dans la forêt ou parmi les rochers
//      et personnages (sondes autour du pilote, voile étalée d'environ 7 m de rayon).
//   2. Refusé : pente supérieure à 35° en un point quelconque de l'emprise.
//   3. Pente dégagée d'au moins 12° : on décolle SANS vent, cap = ligne de plus grande pente descendante.
//      Le vent ne sert alors qu'à refuser le vent de dos : composante dans le sens du cap ≥ 3 m/s (« Vent de dos »).
//   4. Terrain plus plat (ou pente plus faible) : décollage seulement avec un vent d'au moins 7 m/s de face,
//      cap face au vent ; sinon « terrain trop plat ».
//   Hystérésis (margin, 0,5 m/s par défaut) : pour passer de refusé à accepté, le vent doit franchir le seuil
//   de `margin` ; pour rester accepté, il suffit qu'il reste au-delà du seuil − `margin` (le verdict ne clignote pas).
//   Seuils uniques du jeu (v17) : ce fichier les définit ; l'anémomètre et le conseil (Sim/Items/WindAdvice.cs), le
//   bulletin (Sim/Weather/WeatherBulletin.cs) et l'interface les lisent ici. Vent de dos : 3 m/s, à l'entrée 2,5 m/s.
// Cap : rad, 0 = nord, comme Paraglider.HeadingDeg ; fwd = (sin h, 0, −cos h) dans le repère de la simulation.
namespace ChMickair.Sim
{
    public enum LaunchVerdict { Ok, OutOfMap, Water, Building, Encumbered, TooSteep, Downwind, TooFlat }

    public static class LaunchSite
    {
        public const float MaxSlopeDeg = 35f;
        /// <summary>Pente minimale pour décoller sans vent.</summary>
        public const float SlopeLaunchMinDeg = 12f;
        /// <summary>Composante de vent de dos refusée sur une pente (m/s), seuil nominal. Le verdict d'entrée l'applique
        /// à TailwindMaxMs − WindMarginMs (2,5 m/s), le maintien jusqu'à TailwindMaxMs + WindMarginMs (3,5 m/s).</summary>
        public const float TailwindMaxMs = 3f;
        /// <summary>Vent de face minimal pour décoller sur terrain plat ou peu incliné (m/s). 7 m/s : au-dessous, l'envol sur plat
        /// n'est pas fiable dans le modèle (mesures au décollage à l'entrée standard, § 15.17 de physique-reference.md).</summary>
        public const float FlatWindMs = 7f;
        /// <summary>Marge d'hystérésis sur les seuils de vent (m/s).</summary>
        public const float WindMarginMs = 0.5f;
        /// <summary>Hauteur (m) à laquelle se lit le vent « au sol » d'un site : celle du pilote debout.</summary>
        public const float SiteWindHeightM = 2f;
        /// <summary>Rayon de la ronde de sondes (m) ; s'y ajoute le rayon de chaque sonde.</summary>
        public const float RingRadius = 4.5f;
        public const float ProbeRadius = 2.5f;
        /// <summary>Hauteur des sondes au-dessus du sol (m) : le corps et la voile gonflée.</summary>
        public const float ProbeHeight = 1.8f;
        const float MapMargin = 30f;
        const float WaterMargin = 0.3f;

        /// <summary>Évalue un décollage libre au point `pos` (repère de la simulation), avec le vent `wind` en ce point.
        /// `wasOk` : le verdict précédent était accepté (hystérésis). Renvoie Ok et le cap de décollage, ou la raison du refus.</summary>
        public static LaunchVerdict Evaluate(Heightfield hf, IObstacles obstacles, float lakeLevel, Vector3 pos, Vector3 wind,
                                             out float headingRad, bool wasOk = false, float margin = WindMarginMs)
        {
            headingRad = 0f;
            if (hf == null || !hf.Contains(pos.X, pos.Z, MapMargin)) return LaunchVerdict.OutOfMap;
            var verdict = LaunchVerdict.Ok;
            float maxSlope = (float)Math.Tan(MaxSlopeDeg * Math.PI / 180.0);
            bool water = false, building = false, encumbered = false, steep = false;
            // Centre + huit points de la ronde.
            for (int k = 0; k < 9; k++)
            {
                float x = pos.X, z = pos.Z;
                if (k > 0)
                {
                    double a = (k - 1) * Math.PI / 4.0;
                    x += RingRadius * (float)Math.Cos(a);
                    z += RingRadius * (float)Math.Sin(a);
                }
                if (!hf.Contains(x, z)) { verdict = LaunchVerdict.OutOfMap; continue; }
                float h = hf.HeightAt(x, z);
                if (lakeLevel > -1000f && h < lakeLevel + WaterMargin) water = true;
                var g = hf.Gradient(x, z);
                if (g.Length() > maxSlope) steep = true;
                if (obstacles != null && obstacles.Overlap(new Vector3(x, h + ProbeHeight, z), ProbeRadius, out var c))
                {
                    if (c.Kind == ObstacleKind.Building) building = true;
                    else encumbered = true;
                }
            }
            if (verdict == LaunchVerdict.OutOfMap) return verdict;
            if (water) return LaunchVerdict.Water;
            if (building) return LaunchVerdict.Building;
            if (encumbered) return LaunchVerdict.Encumbered;
            if (steep) return LaunchVerdict.TooSteep;

            var gc = hf.Gradient(pos.X, pos.Z);
            float s = gc.Length();
            float wx = wind.X, wz = wind.Z;
            float lo = wasOk ? -margin : margin;   // seuils de vent : entrée à seuil + marge, maintien à seuil − marge

            float slopeMin = (float)Math.Tan(SlopeLaunchMinDeg * Math.PI / 180.0);
            if (s >= slopeMin)
            {
                // Cap = ligne de plus grande pente descendante : (dx, dz) = −gradient, unitaire.
                float dx = -gc.X / s, dz = -gc.Y / s;
                headingRad = (float)Math.Atan2(dx, -dz);
                // Composante du vent dans le sens du cap : positive = vent de dos.
                float tail = wx * dx + wz * dz;
                float limit = TailwindMaxMs + (wasOk ? margin : -margin);
                return tail < limit ? LaunchVerdict.Ok : LaunchVerdict.Downwind;
            }

            // Terrain plat ou peu incliné : il faut du vent de face ; on fait face au vent.
            float n = (float)Math.Sqrt(wx * wx + wz * wz);
            if (n < 0.5f || n < FlatWindMs + lo) return LaunchVerdict.TooFlat;
            // fwd = −wind/|wind| donne h = atan2(−wx, wz).
            headingRad = (float)Math.Atan2(-wx, wz);
            return LaunchVerdict.Ok;
        }

        /// <summary>Repartir du sol après un posé (Paraglider.LaunchAidAvailable) : mêmes seuils que Evaluate, sans
        /// hystérésis (seuils nominaux). `gradient` = (dh/dx, dh/dz) du sol sous le pilote ; `wind` = vent horizontal (x, z).
        /// Pente d'au moins SlopeLaunchMinDeg : Ok sauf vent de dos ≥ TailwindMaxMs ; terrain plus plat : vent de face
        /// d'au moins FlatWindMs, sinon « trop plat ».</summary>
        public static LaunchVerdict Relaunch(Vector2 gradient, Vector2 wind)
        {
            float s = gradient.Length();
            float slopeMin = (float)Math.Tan(SlopeLaunchMinDeg * Math.PI / 180.0);
            if (s >= slopeMin)
            {
                float dx = -gradient.X / s, dz = -gradient.Y / s;
                float tail = wind.X * dx + wind.Y * dz;
                return tail < TailwindMaxMs ? LaunchVerdict.Ok : LaunchVerdict.Downwind;
            }
            float n = wind.Length();
            return n < 0.5f || n < FlatWindMs ? LaunchVerdict.TooFlat : LaunchVerdict.Ok;
        }
    }
}
