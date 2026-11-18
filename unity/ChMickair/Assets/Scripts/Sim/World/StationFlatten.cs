using System;
using System.Collections.Generic;
using System.Numerics;

// Gares du téléphérique : plateforme plate, raccordée au relief par des talus à pente bornée.
//
// Explication
// -----------
// Autour de chaque gare, le relief fin est remplacé par une plateforme : plate dans un rayon de Core (40 m : la gare,
// sa rampe, ses flèches et le sentier voisin), puis une pente limitée jusqu'au relief d'origine. La pente du talus est
// bornée : 20° dans l'axe du sentier voisin (le chemin de sortie), 30° ailleurs. Là où le relief d'origine est déjà
// plus doux que ces pentes, il n'est pas modifié ; au-delà de Outer (90 m), le relief revient en fondu sur 30 m.
// Ce n'est PAS une recuisson de tout le relief : seules les mailles à moins de 90 m des gares sont modifiées
// (tools/bake_terrain.sh --stations-only sur les données existantes, et à chaque cuisson complète).
namespace ChMickair.Sim
{
    public static class StationFlatten
    {
        /// <summary>Rayon du replat plat (m), rayon extérieur de l'action (m), début du retour au relief d'origine (m).</summary>
        public const float Core = 40f, Outer = 76f;
        /// <summary>Pente maximale du talus : tan 20° dans l'axe du sentier, tan 30° ailleurs.</summary>
        public static readonly float AxisSlope = MathF.Tan(20f * MathF.PI / 180f), LateralSlope = MathF.Tan(30f * MathF.PI / 180f);
        /// <summary>Rayon de recherche du sentier voisin (m) : au-delà, l'axe est celui de la télécabine.</summary>
        const float TrailSearchM = 60f;

        /// <summary>Axe d'une gare : tangente du sentier le plus proche (dans TrailSearchM), sinon `fallback` (unitaire).</summary>
        public static Vector2 AxisAt(RegionData region, Vector2 centre, Vector2 fallback)
        {
            float best = float.MaxValue;
            Vector2 axis = fallback;
            foreach (var t in region.Trails)
            {
                var p = t.Points;
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    var seg = p[i + 1] - p[i];
                    float len2 = seg.LengthSquared();
                    if (len2 < 1e-6f) continue;
                    float u = Math.Clamp(Vector2.Dot(centre - p[i], seg) / len2, 0f, 1f);
                    float d = Vector2.Distance(centre, p[i] + seg * u);
                    if (d < best && d <= TrailSearchM)
                    {
                        best = d;
                        axis = Vector2.Normalize(seg);
                    }
                }
            }
            return axis;
        }

        /// <summary>Aplanit `hi` autour de chaque gare (centre xz, axe unitaire). Replat (d ≤ Core) à la cote du centre ;
        /// anneau (Core &lt; d &lt; Outer) : le relief d'origine ramené dans le cône de pente admise (plateau ± pente × distance,
        /// 20° dans l'axe du sentier, 30° ailleurs). Au-delà de Outer, rien ne change.
        /// Limite : là où la roche d'origine est déjà plus raide que le cône, elle est gardée (pentes locales jusqu'à ~40°).</summary>
        public static void Apply(Heightfield hi, IList<(Vector2 Centre, Vector2 Axis)> stations)
        {
            foreach (var st in stations)
            {
                var c = st.Centre;
                float plateau = hi.HeightAt(c.X, c.Y);
                int i0 = Math.Max(0, (int)MathF.Floor((c.X - Outer - hi.OriginX) / hi.Spacing));
                int i1 = Math.Min(hi.N - 1, (int)MathF.Ceiling((c.X + Outer - hi.OriginX) / hi.Spacing));
                int j0 = Math.Max(0, (int)MathF.Floor((c.Y - Outer - hi.OriginZ) / hi.Spacing));
                int j1 = Math.Min(hi.N - 1, (int)MathF.Ceiling((c.Y + Outer - hi.OriginZ) / hi.Spacing));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float dx = hi.OriginX + i * hi.Spacing - c.X, dz = hi.OriginZ + j * hi.Spacing - c.Y;
                        float d = MathF.Sqrt(dx * dx + dz * dz);
                        if (d >= Outer) continue;
                        int k = j * hi.N + i;
                        if (d <= Core)
                        {
                            hi.Data[k] = plateau;
                            continue;
                        }
                        float cos = MathF.Abs((dx * st.Axis.X + dz * st.Axis.Y) / d);
                        float slope = AxisSlope + (LateralSlope - AxisSlope) * (1f - cos * cos);
                        float band = slope * (d - Core);
                        float orig = hi.Data[k];
                        float cut = Math.Clamp(orig, plateau - band, plateau + band);
                        // Fondu vers le relief d'origine sur les 25 derniers mètres : pas de marche au bord de l'action.
                        float keep = SimMath.Smoothstep(Outer - 25f, Outer, d);
                        hi.Data[k] = cut + (orig - cut) * keep;
                    }
            }
        }
    }
}
