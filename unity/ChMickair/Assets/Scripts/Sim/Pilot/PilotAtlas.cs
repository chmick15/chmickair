using System;

// Tenue du corps FBX (décision client du 2026-12-14) : recoloration PURE de l'atlas du modèle, par zone (haut, bas, peau, cheveux).
//   - classement des triangles par os dominant (haut = buste et bras ; bas = bassin du bas et jambes ; chaussures et mains retirées) ;
//   - carte de zones de l'atlas (rastérisation des triangles dans l'espace UV, puis dilatation de 2 pixels contre les saignements de mip) ;
//   - cuisson : la LUMINANCE d'origine (plis, ombres peintes) est gardée, la teinte est remplacée par celle du choix (boutique).
// Aucune dépendance Unity : testé hors de Unity (PilotAtlasTests) ; la partie Unity (PilotBodyFbx) fournit pixels, UV et poids.
namespace ChMickair.Sim
{
    /// <summary>Zones de l'atlas. Sleeve et Legs ont la couleur de Top et de Bottom mais leur propre luminance de référence (leur texture d'origine est de la peau
    /// ou un mélange peau / manche : elles sont peintes à plat) ; Top et Bottom gardent les plis du modèle.</summary>
    public enum PilotZone : byte { None = 0, Top = 1, Bottom = 2, Skin = 3, Hair = 4, Sleeve = 5, Legs = 6, Forearm = 7, ThighLow = 8, ShinHi = 9, ShinLo = 10 }

    /// <summary>Parties qui restent nues selon la tenue (tee-shirt, pantacourt, short) : masque de bits.</summary>
    public static class PilotBare
    {
        public const int Forearms = 1, ThighLow = 2, ShinHi = 4, ShinLo = 8;
        public const int Capri = ShinLo, Short = ThighLow | ShinHi | ShinLo;
    }

    /// <summary>Couleurs voulues (sRGB 0..1) : haut, bas, rapport de teinte de la peau, cheveux.</summary>
    public struct PilotAtlasLook
    {
        public float TopR, TopG, TopB;
        public float BottomR, BottomG, BottomB;
        /// <summary>Rapport (nouvelle peau / peau du jeu par défaut), par canal ; 1 = inchangé.</summary>
        public float SkinGainR, SkinGainG, SkinGainB;
        /// <summary>Peau actuelle (sRGB 0..1) et parties nues (PilotBare) : tee-shirt, pantacourt, short.</summary>
        public float SkinR, SkinG, SkinB;
        public int Bare;
        /// <summary>Sur-vêtement sans manches (coupe-vent, softshell, doudoune) : le buste (zone Top, flancs et dos compris) prend sa couleur ; les manches gardent celle de la veste.</summary>
        public bool VestOn;
        public float VestR, VestG, VestB;
        public bool HairOn;
        public float HairR, HairG, HairB;

        /// <summary>Clé de cache : une texture par combinaison (octets : aucune texture n'est refaite à chaque image).</summary>
        public string Key()
        {
            return B(TopR) + "." + B(TopG) + "." + B(TopB) + "|" + B(BottomR) + "." + B(BottomG) + "." + B(BottomB) + "|"
                   + G(SkinGainR) + "." + G(SkinGainG) + "." + G(SkinGainB) + "|" + (HairOn ? B(HairR) + "." + B(HairG) + "." + B(HairB) : "-")
                   + (VestOn ? "|v" + B(VestR) + "." + B(VestG) + "." + B(VestB) : "")
                   + (Bare != 0 ? "|b" + Bare + "." + B(SkinR) + "." + B(SkinG) + "." + B(SkinB) : "");
        }
        static int B(float v) => (int)Math.Round(Math.Min(1f, Math.Max(0f, v)) * 255f);
        static int G(float v) => (int)Math.Round(Math.Min(2f, Math.Max(0f, v)) * 64f);
    }

    public static class PilotAtlas
    {
        /// <summary>Zone d'un os (hors bassin : voir <see cref="IsPelvis"/>) ; None = os de tête (peau / cheveux : classés par la géométrie).</summary>
        public static PilotZone ZoneOfBone(string name)
        {
            if (string.IsNullOrEmpty(name)) return PilotZone.None;
            string n = name.ToLowerInvariant();
            if (n.StartsWith("spine") || n.StartsWith("chest") || n.StartsWith("shoulder")) return PilotZone.Top;
            if (n.StartsWith("upper_arm")) return PilotZone.Sleeve;
            if (n.StartsWith("forearm")) return PilotZone.Forearm;
            if (n.StartsWith("thigh") || n.StartsWith("shin")) return PilotZone.Legs;
            return PilotZone.None;
        }

        public static bool IsPelvis(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.StartsWith("pelvis") || n.StartsWith("hips");
        }

        /// <summary>Pied (chaussure, talon du modèle) : triangles retirés, les chaussures de randonnée du jeu les remplacent.</summary>
        public static bool IsFootBone(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.StartsWith("foot") || n.StartsWith("toe");
        }

        /// <summary>Triangle du bassin : haut (ourlet du haut) ou bas (pantalon, jupe) d'après la couleur d'origine de l'atlas (octets sRGB).</summary>
        public static PilotZone PelvisZone(bool woman, int r, int g, int b)
        {
            if (woman) return Math.Max(r, Math.Max(g, b)) < 90 || (r < 110 && Math.Abs(r - g) < 22 && Math.Abs(g - b) < 22) ? PilotZone.Bottom : PilotZone.Top;
            return b > r + 14 && b >= g ? PilotZone.Bottom : PilotZone.Top;
        }

        /// <summary>Rastérise un triangle d'UV (0..1, origine en bas) dans la carte de zones ; tolérance d'un demi-pixel (bords couverts).</summary>
        public static void Rasterize(byte[] zones, int size, float u0, float v0, float u1, float v1, float u2, float v2, PilotZone z)
        {
            float x0 = u0 * size, y0 = v0 * size, x1 = u1 * size, y1 = v1 * size, x2 = u2 * size, y2 = v2 * size;
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2)) - 1f));
            int maxX = Math.Min(size - 1, (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2)) + 1f));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2)) - 1f));
            int maxY = Math.Min(size - 1, (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2)) + 1f));
            float area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
            if (Math.Abs(area) < 1e-6f) return;
            float inv = 1f / area;
            // Tolérance en coordonnées barycentriques : ≈ 0,7 px au bord du triangle.
            float len0 = Dist(x1, y1, x2, y2), len1 = Dist(x2, y2, x0, y0), len2 = Dist(x0, y0, x1, y1);
            float s = Math.Abs(area);
            float t0 = 0.7f * len0 / s, t1 = 0.7f * len1 / s, t2 = 0.7f * len2 / s;
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float w0 = ((x1 - px) * (y2 - py) - (x2 - px) * (y1 - py)) * inv;
                    float w1 = ((x2 - px) * (y0 - py) - (x0 - px) * (y2 - py)) * inv;
                    float w2 = 1f - w0 - w1;
                    if (w0 >= -t0 && w1 >= -t1 && w2 >= -t2) zones[y * size + x] = (byte)z;
                }
        }

        static float Dist(float ax, float ay, float bx, float by) => (float)Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

        /// <summary>Étend chaque zone de <paramref name="iterations"/> pixels sur le vide (marge des îlots : plus de saignement de la couleur d'origine).</summary>
        public static void Dilate(byte[] zones, int size, int iterations)
        {
            var tmp = new byte[zones.Length];
            for (int it = 0; it < iterations; it++)
            {
                Array.Copy(zones, tmp, zones.Length);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int i = y * size + x;
                        if (zones[i] != 0) continue;
                        byte z = 0;
                        if (x > 0 && zones[i - 1] != 0) z = zones[i - 1];
                        else if (x < size - 1 && zones[i + 1] != 0) z = zones[i + 1];
                        else if (y > 0 && zones[i - size] != 0) z = zones[i - size];
                        else if (y < size - 1 && zones[i + size] != 0) z = zones[i + size];
                        tmp[i] = z;
                    }
                Array.Copy(tmp, zones, zones.Length);
            }
        }

        static float Lum(byte r, byte g, byte b) => 0.299f * r + 0.587f * g + 0.114f * b;

        /// <summary>Luminance moyenne d'origine de chaque zone (index = zone), pour normaliser les plis.</summary>
        public static float[] AverageLum(byte[] rgba, byte[] zones, int size)
        {
            var sum = new double[11];
            var cnt = new int[11];
            for (int i = 0; i < zones.Length; i++)
            {
                int z = zones[i];
                if (z == 0) continue;
                sum[z] += Lum(rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2]);
                cnt[z]++;
            }
            var avg = new float[11];
            for (int z = 1; z < 11; z++) avg[z] = cnt[z] > 0 ? (float)(sum[z] / cnt[z]) : 128f;
            return avg;
        }

        /// <summary>Intensité (0..1) avec laquelle la variation de luminance d'origine est gardée dans un vêtement recoloré.</summary>
        public const float FoldKeep = 0.9f;
        /// <summary>Même chose pour les manches et les jambes (peintes presque à plat : leur atlas d'origine est de la peau ou un mélange).</summary>
        public const float FlatKeep = 0.12f;

        /// <summary>Cuit l'atlas : <paramref name="dst"/> (RGBA, même taille que <paramref name="src"/>) reçoit les vêtements recolorés ; hors zone, copie.</summary>
        public static void Bake(byte[] src, byte[] dst, byte[] zones, int size, float[] avgLum, in PilotAtlasLook look)
        {
            for (int i = 0; i < zones.Length; i++)
            {
                int o = i * 4;
                byte r = src[o], g = src[o + 1], b = src[o + 2];
                float outR = r, outG = g, outB = b;
                switch ((PilotZone)zones[i])
                {
                    case PilotZone.Top:
                        if (IsSkinTexel(r, g, b)) { outR = r * look.SkinGainR; outG = g * look.SkinGainG; outB = b * look.SkinGainB; }   // échancrure du col : la peau reste de la peau
                        else if (look.VestOn) Tint(r, g, b, avgLum[1], look.VestR, look.VestG, look.VestB, FoldKeep, out outR, out outG, out outB);
                        else Tint(r, g, b, avgLum[1], look.TopR, look.TopG, look.TopB, FoldKeep, out outR, out outG, out outB);
                        break;
                    case PilotZone.Bottom: Tint(r, g, b, avgLum[2], look.BottomR, look.BottomG, look.BottomB, FoldKeep, out outR, out outG, out outB); break;
                    case PilotZone.Sleeve: Tint(r, g, b, avgLum[5], look.TopR, look.TopG, look.TopB, FlatKeep, out outR, out outG, out outB); break;
                    case PilotZone.Forearm:
                        if ((look.Bare & PilotBare.Forearms) != 0) Tint(r, g, b, avgLum[7], look.SkinR, look.SkinG, look.SkinB, FlatKeep, out outR, out outG, out outB);
                        else Tint(r, g, b, avgLum[7], look.TopR, look.TopG, look.TopB, FlatKeep, out outR, out outG, out outB);
                        break;
                    case PilotZone.Legs: Tint(r, g, b, avgLum[6], look.BottomR, look.BottomG, look.BottomB, FlatKeep, out outR, out outG, out outB); break;
                    case PilotZone.ThighLow: LegPart(r, g, b, avgLum[8], look, PilotBare.ThighLow, out outR, out outG, out outB); break;
                    case PilotZone.ShinHi: LegPart(r, g, b, avgLum[9], look, PilotBare.ShinHi, out outR, out outG, out outB); break;
                    case PilotZone.ShinLo: LegPart(r, g, b, avgLum[10], look, PilotBare.ShinLo, out outR, out outG, out outB); break;
                    case PilotZone.Hair:
                        if (look.HairOn) Tint(r, g, b, avgLum[4], look.HairR, look.HairG, look.HairB, FoldKeep, out outR, out outG, out outB);
                        break;
                    case PilotZone.Skin:
                        if (IsSkinTexel(r, g, b))
                        {
                            outR = r * look.SkinGainR; outG = g * look.SkinGainG; outB = b * look.SkinGainB;
                        }
                        else if (r > 2 * g && r > 2 * b)   // col du chemisier sur les triangles du cou : couleur du haut
                            Tint(r, g, b, avgLum[1], look.TopR, look.TopG, look.TopB, FoldKeep, out outR, out outG, out outB);
                        break;
                }
                dst[o] = ToByte(outR); dst[o + 1] = ToByte(outG); dst[o + 2] = ToByte(outB); dst[o + 3] = 255;
            }
        }

        static void LegPart(byte r, byte g, byte b, float avg, in PilotAtlasLook look, int bit, out float oR, out float oG, out float oB)
        {
            if ((look.Bare & bit) != 0) Tint(r, g, b, avg, look.SkinR, look.SkinG, look.SkinB, FlatKeep, out oR, out oG, out oB);
            else Tint(r, g, b, avg, look.BottomR, look.BottomG, look.BottomB, FlatKeep, out oR, out oG, out oB);
        }

        static void Tint(byte r, byte g, byte b, float avg, float tr, float tg, float tb, float keep, out float oR, out float oG, out float oB)
        {
            float f = Lum(r, g, b) / Math.Max(1f, avg);
            f = Math.Min(1.8f, Math.Max(0.35f, f));
            f = 1f + keep * (f - 1f);
            oR = tr * 255f * f; oG = tg * 255f * f; oB = tb * 255f * f;
        }

        /// <summary>Texel de peau (ni blanc de l'œil, ni iris, ni sourcil sombre) : seule la peau suit la teinte choisie.</summary>
        public static bool IsSkinTexel(byte r, byte g, byte b) => r > g && g >= b && r > 90 && (r - b) > 25 && 2 * g >= r && 2 * (r - b) <= r;

        static byte ToByte(float v) => (byte)Math.Min(255, Math.Max(0, (int)Math.Round(v)));
    }
}
