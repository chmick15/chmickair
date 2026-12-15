using System;

// Cheveux du modèle FBX sous un casque, une casquette ou un bonnet (agent 3/3, 2026-12-15). PUR : aucune dépendance au moteur.
// La coiffure du modèle (triangles de la zone Cheveux de l'atlas) dépasse en dents de scie au-dessus de la coque procédurale du casque. Règle :
// chaque sommet de cheveux situé AU-DESSUS du bord de la coque (latitude de l'ellipsoïde de la coque) et en dehors d'elle est ramené sous la
// coque (à Shrink × ses rayons) ; les cheveux situés SOUS le bord (nuque, côtés, queue de cheval) ne bougent pas. Les ellipsoïdes et les bords
// reprennent ceux de PilotRig.BuildHead (repère de la tête du jeu, mètres) ; si l'un change, changer l'autre (PilotBodyFbxTests/PilotHeadCoverTests).
namespace ChMickair.Sim
{
    /// <summary>Ce qui couvre la tête : rien, casque bol, casque ouvert (Jimena), casque intégral, casquette, bonnet (avec ou sans pompon).</summary>
    public enum HeadCoverKind { None = 0, Bowl = 1, Open = 2, Full = 3, Cap = 4, Beanie = 5 }

    /// <summary>Coque ellipsoïdale : centre, rayons (m, repère de la tête du jeu), bord (latitude en degrés selon la longitude 0 = devant … 180 = derrière).</summary>
    public sealed class HeadShell
    {
        public float Cx, Cy, Cz, Rx, Ry, Rz;
        public float[] RimLon, RimLat;

        /// <summary>Latitude du bord (°) à la longitude lon (°, 0..180) : interpolation linéaire.</summary>
        public float Rim(float lonDeg)
        {
            lonDeg = Math.Min(180f, Math.Max(0f, lonDeg));
            for (int i = 0; i < RimLon.Length - 1; i++)
                if (lonDeg <= RimLon[i + 1])
                {
                    float t = (lonDeg - RimLon[i]) / Math.Max(1e-4f, RimLon[i + 1] - RimLon[i]);
                    return RimLat[i] + (RimLat[i + 1] - RimLat[i]) * t;
                }
            return RimLat[RimLat.Length - 1];
        }

        /// <summary>Rayon normalisé du point (1 = sur la coque), longitude (°, 0 = devant) et latitude (°) dans le repère de la coque.</summary>
        public float Locate(float x, float y, float z, out float lonDeg, out float latDeg)
        {
            float dx = (x - Cx) / Rx, dy = (y - Cy) / Ry, dz = (z - Cz) / Rz;
            float q = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            lonDeg = Math.Abs((float)Math.Atan2(dx, dz)) * 57.29578f;
            latDeg = q > 1e-6f ? (float)Math.Asin(Math.Min(1f, Math.Max(-1f, dy / q))) * 57.29578f : 90f;
            return q;
        }

        /// <summary>Le sommet est-il à l'extérieur de la coque (au-dessus du bord) ? Si oui, <paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/> sont ramenés à
        /// <paramref name="shrink"/> × la coque (même direction depuis le centre) et la méthode renvoie vrai.</summary>
        public bool Tuck(ref float x, ref float y, ref float z, float shrink)
        {
            float q = Locate(x, y, z, out float lon, out float lat);
            if (lat <= Rim(lon) || q <= shrink) return false;
            float f = shrink / q;
            x = Cx + (x - Cx) * f; y = Cy + (y - Cy) * f; z = Cz + (z - Cz) * f;
            return true;
        }
    }

    public static class PilotHeadCover
    {
        /// <summary>Marge sous la coque (fraction du rayon) : les cheveux ramenés ne touchent pas la face intérieure de la coque.</summary>
        public const float Shrink = 0.93f;

        // Bords : lat(lon) des constructions de PilotRig (bol : Lerp(−30, 8, (1+cos)/2) ; casquette : Lerp(−8, 16, …) ; bonnet : BeanieRim de PilotRig ; ouvert : OpenRim ; intégral : FhRim).
        static readonly float[] Lon5 = { 0f, 45f, 90f, 135f, 180f };

        static readonly HeadShell BowlShell = new HeadShell { Cx = 0f, Cy = 0.020f, Cz = -0.012f, Rx = 0.106f, Ry = 0.135f, Rz = 0.124f, RimLon = Lon5, RimLat = new[] { 8f, 2.4f, -11f, -24.5f, -30f } };
        static readonly HeadShell OpenShell = new HeadShell { Cx = 0f, Cy = 0.018f, Cz = -0.012f, Rx = 0.095f, Ry = 0.119f, Rz = 0.117f, RimLon = new[] { 0f, 50f, 80f, 100f, 140f, 180f }, RimLat = new[] { 27f, 20f, 7f, 2f, -8f, -14f } };
        static readonly HeadShell FullShell = new HeadShell { Cx = 0f, Cy = 0.012f, Cz = -0.016f, Rx = 0.110f, Ry = 0.113f, Rz = 0.131f, RimLon = new[] { 0f, 30f, 44f, 52f, 58f, 65f, 75f, 100f, 135f, 180f }, RimLat = new[] { 21f, 20f, 13f, 2f, -18f, -38f, -46f, -45f, -36f, -33f } };
        static readonly HeadShell CapShell = new HeadShell { Cx = 0f, Cy = 0.024f, Cz = -0.010f, Rx = 0.097f, Ry = 0.122f, Rz = 0.115f, RimLon = Lon5, RimLat = new[] { 16f, 12.5f, 4f, -4.5f, -8f } };
        static readonly HeadShell BeanieShell = new HeadShell { Cx = 0f, Cy = 0.014f, Cz = -0.010f, Rx = 0.101f, Ry = 0.126f, Rz = 0.118f, RimLon = Lon5, RimLat = new[] { 20f, 15f, -4f, -18f, -24f } };

        /// <summary>Coque d'un couvre-chef ; null pour None.</summary>
        public static HeadShell Shell(HeadCoverKind kind)
        {
            switch (kind)
            {
                case HeadCoverKind.Bowl: return BowlShell;
                case HeadCoverKind.Open: return OpenShell;
                case HeadCoverKind.Full: return FullShell;
                case HeadCoverKind.Cap: return CapShell;
                case HeadCoverKind.Beanie: return BeanieShell;
                default: return null;
            }
        }

        /// <summary>Couvre-chef effectivement porté : le casque d'abord (intégral, ouvert pour Jimena, bol), sinon la casquette ou le bonnet.</summary>
        public static HeadCoverKind Of(bool helmet, bool full, bool openHelmet, ClothingStyle headwear)
        {
            if (helmet) return full ? HeadCoverKind.Full : openHelmet ? HeadCoverKind.Open : HeadCoverKind.Bowl;
            if (headwear == ClothingStyle.HeadBeanie || headwear == ClothingStyle.HeadPompon) return HeadCoverKind.Beanie;
            if (headwear == ClothingStyle.HeadCap) return HeadCoverKind.Cap;
            return HeadCoverKind.None;
        }
    }
}
