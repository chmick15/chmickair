using System;

// Dune de soaring (v15) : une crête artificielle posée sur le fond de vallée. Elle est ajoutée au relief GROSSIER
// (25 m) par RegionData.FromBytes, donc par la simulation, les tests et la cuisson (tools/terrain_bake).
// Aucun versant naturel de la vallée ne fait 80–200 m de haut sur plus d'un kilomètre à 25–35° : on façonne
// donc une dune E–O sur le fond de vallée. Emplacement choisi par balayage sur la carte réelle (couverts, bâtiments,
// téléphérique, navette, accessoires, sentiers, lieux) : au plus 361 arbres dans l'emprise (le plus faible couvert trouvé pour une emprise de cette taille) ;
// pente ≤ 10° hors dune ; bâtiments ≥ 890 m, téléphérique ≥ 378 m, sentier du fond de vallée à 260 m (non traversé).
//
//   • crête : ligne E–O à z = CenterZ, longueur LengthM (1,2 km), fondu de EndTaperM aux extrémités ;
//   • face NORD (au vent du vent de nord, préréglage « soaring ») : 150 m sur 230 m, soit ≈ 33° ;
//   • face SUD (sous le vent) : 150 m sur 300 m, soit ≈ 27° ;
//   • sommet plat sur 60 m. Hauteur au-dessus du fond : 150 m (la bande d'ascendance va jusqu'à ~200 m).
//   • centre (4800, 150) : entre Saint-Aile et le lac.
//
// Repère : x = est, z = sud (Unity z = −sim z). Le décollage « Crête du Soaring » est sur la face nord,
// 45 m sous la crête ; l'atterrissage « manche à air » est au pied nord.
namespace ChMickair.Sim
{
    public static class SoaringDune
    {
        public const float CenterX = 4800f, CenterZ = 150f;
        public const float LengthM = 1200f, EndTaperM = 250f;
        public const float HeightM = 150f;
        public const float CrestHalfM = 30f;
        public const float WindwardM = 230f;
        public const float LeeM = 300f;
        /// <summary>Atterrissage « manche à air » au pied nord de la dune (z de la piste) : sa zone de replat est
        /// dans l'emprise de cuisson, pour que le relief fin y soit aplani comme aux autres atterrissages.</summary>
        public const float LandingZ = -210f;
        /// <summary>Déboisement : marge (m) autour de l'emprise de la dune où l'on retire les arbres. La crête est en herbe
        /// pour décoller et poser au sommet. Les autres arbres ne changent pas (même graine, mêmes cellules).</summary>
        public const float ForestMarginM = 30f;
        /// <summary>Déboisement de la zone (RegionData.FromBytes). Faux : forêt d'origine conservée.</summary>
        public static bool ClearForest = true;

        /// <summary>Vrai dans l'emprise de la dune (crête, pieds nord et sud) élargie de ForestMarginM.</summary>
        public static bool InClearing(float x, float z, float extraM = 0f)
        {
            float half = LengthM * 0.5f + ForestMarginM + extraM;
            return MathF.Abs(x - CenterX) <= half
                && z >= CenterZ - CrestHalfM - WindwardM - ForestMarginM - extraM
                && z <= CenterZ + CrestHalfM + LeeM + ForestMarginM + extraM;
        }

        /// <summary>Met à zéro la densité de forêt des mailles grossières (origine ox, oz ; pas spacing ; n × n) dont le centre
        /// est dans la zone de déboisement élargie d'une maille (la densité est interpolée entre mailles : sans cette
        /// rangée, des arbres subsistent au bord). Renvoie le nombre de mailles mises à zéro.</summary>
        public static int ClearForestCells(byte[] forest, int n, float ox, float oz, float spacing)
        {
            int cleared = 0;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                if (!InClearing(ox + i * spacing, oz + j * spacing, spacing)) continue;
                if (forest[j * n + i] != 0) cleared++;
                forest[j * n + i] = 0;
            }
            return cleared;
        }

        /// <summary>Dune présente dans le relief grossier (RegionData.FromBytes). Faux : cuisson de référence sans dune.</summary>
        public static bool Enabled = true;

        /// <summary>Hauteur ajoutée (m) au point (x, z) du relief, 0 hors de la dune.</summary>
        public static float Bump(float x, float z)
        {
            float d = z - CenterZ;
            float u = d < 0f ? -d - CrestHalfM : d - CrestHalfM;   // distance à la crête, côté nord (d < 0) ou sud
            if (u <= 0f) u = 0f;
            float run = d < 0f ? WindwardM : LeeM;
            float profile = u >= run ? 0f : 1f - u / run;
            float a = MathF.Abs(x - CenterX);
            float half = LengthM * 0.5f;
            float taper = a <= half - EndTaperM ? 1f : a >= half ? 0f : (half - a) / EndTaperM;
            return HeightM * profile * taper;
        }

        /// <summary>Marge de fondu (m) autour de l'emprise : hors de la dune, la cuisson ne change rien.</summary>
        public const float FeatherM = 100f;

        /// <summary>Poids de la cuisson avec dune au point (x, z) : 1 dans l'emprise, 0 au-delà de FeatherM,
        /// fondu lisse entre les deux. L'érosion est globale : sans ce mélange, toute la carte bougerait.</summary>
        public static float BlendWeight(float x, float z)
        {
            float dx = MathF.Max(MathF.Abs(x - CenterX) - LengthM * 0.5f, 0f);
            float zMin = MathF.Min(CenterZ - CrestHalfM - WindwardM, LandingZ - 130f), zMax = CenterZ + CrestHalfM + LeeM;
            float dz = MathF.Max(MathF.Max(zMin - z, 0f), z - zMax);
            float d = MathF.Sqrt(dx * dx + dz * dz);
            float t = SimMath.Clamp(1f - d / FeatherM, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Ajoute la dune au relief (grille hf, mailles de hf.Spacing). Renvoie le nombre de mailles modifiées.</summary>
        public static int Apply(Heightfield hf)
        {
            int changed = 0;
            for (int j = 0; j < hf.N; j++)
            for (int i = 0; i < hf.N; i++)
            {
                float x = hf.OriginX + i * hf.Spacing, z = hf.OriginZ + j * hf.Spacing;
                float b = Bump(x, z);
                if (b <= 0f) continue;
                hf.Data[j * hf.N + i] += b;
                changed++;
            }
            return changed;
        }
    }
}
