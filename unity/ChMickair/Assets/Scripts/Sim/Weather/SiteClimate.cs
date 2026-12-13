using System;
using System.Collections.Generic;
using System.Numerics;

// Microclimat des décollages libres (v28). Chaque site a un caractère propre, dérivé de données du relief (cap et
// pente du décollage, relief dans 1,5 km, lac le plus proche, altitude) et d'une graine fixe, puis modulé par le
// préréglage du jour (vent synoptique, brise de vallée). Effets locaux : plein dans CoreRadiusM, fondus jusqu'à
// ZoneRadiusM, additifs entre sites voisins (pas de saut de vent) :
//   - vent près du sol renforcé sur les crêtes (effet venturi) et adouci au fond des vallées ;
//   - vent plus fort en altitude sur les sites hauts ;
//   - brise de lac, qui souffle du lac vers le site l'après-midi ;
//   - thermiques plus forts sur les faces au soleil (sud), plus faibles sur les faces nord ;
//   - air doux le matin sur les pentes douces (site école).
// Fonction pure et déterministe : même (région, préréglage, graine) → mêmes sites, même air.
namespace ChMickair.Sim
{
    public sealed class SiteClimate
    {
        public const float CoreRadiusM = 600f;      // effet plein dans ce rayon (m)
        public const float ZoneRadiusM = 1200f;     // effet nul au-delà (m)
        public const float LakeSearchM = 2000f;     // au-delà : pas de lac proche, pas de brise de lac
        public const float GentleSlopeDeg = 12f;    // pente mesurée sous laquelle le site est « doux »

        public string Id = "";
        public float X, Z;                          // position du décollage (repère de la simulation)
        public float AltM;                          // altitude du décollage (m)
        public float SouthFace;                     // −1 : face nord … +1 : face sud (d'après le cap)
        public float Ridge;                         // −1 : fond de vallée … +1 : crête (relief dans 1,5 km)
        public float SlopeMeasuredDeg;              // pente mesurée sur la ligne de plus grande pente (°)
        public float LakeDistM;                     // distance au lac le plus proche (LakeSearchM + 1 : aucun)
        public float BreezeX, BreezeZ;              // direction de la brise de lac : du lac vers le site (unitaire)
        public float GroundMul;                     // vent près du sol (× venturi ou abri)
        public float AloftMul;                      // vent en altitude (×)
        public float WindScale;                     // amplitude des effets selon le vent du jour (0,3 à 1,5)
        public float LakeBreezeMs;                  // brise de lac maximale, pleine journée (m/s)
        public float ThermalMul;                    // force des thermiques déclenchés autour du site
        public float MorningCalm;                   // part d'air calme avant 9 h (pentes douces)

        /// <summary>Poids du site au point (x, z) : 1 dans le cœur, fondu jusqu'à 0 à ZoneRadiusM.</summary>
        public float Weight(float x, float z)
        {
            float dx = x - X, dz = z - Z;
            return 1f - SimMath.Smoothstep(CoreRadiusM, ZoneRadiusM, MathF.Sqrt(dx * dx + dz * dz));
        }

        /// <summary>Multiplicateur du vent horizontal à la hauteur agl, à l'heure hour (1 = aucun effet).
        /// Le matin, les pentes douces restent calmes jusque vers 9 h-12 h.</summary>
        public float WindMul(float agl, float hour)
        {
            float m = SimMath.Lerp(GroundMul, AloftMul, SimMath.Smoothstep(30f, 400f, agl));
            m = 1f + (m - 1f) * WindScale;
            float morning = MorningCalm * MathF.Min(WindScale, 1f) * (1f - SimMath.Smoothstep(9f, 12f, hour));
            return m * (1f - morning);
        }

        /// <summary>Brise de lac (m/s, x/z) à la hauteur agl, pour le facteur de journée day (0 la nuit, 1 l'après-midi).</summary>
        public Vector2 LakeBreeze(float agl, float day)
        {
            if (LakeBreezeMs <= 0f) return Vector2.Zero;
            return new Vector2(BreezeX, BreezeZ) * (LakeBreezeMs * day * (1f - SimMath.Smoothstep(300f, 800f, agl)));
        }

        /// <summary>Les sites de décollage libre (POI « takeoff », secrets compris), dans l'ordre du fichier.
        /// Le préréglage du jour règle l'amplitude (vent, brise de vallée) ; la graine ajoute de petites variations par site.</summary>
        public static List<SiteClimate> Build(RegionData region, WeatherPreset preset, int seed)
        {
            var list = new List<SiteClimate>();
            var hf = region.Hf;
            var takeoffs = region.PoisOfType("takeoff");
            // Préréglage « soaring » : vent de dune réglé pour le brevet de crête (LessonLiftTests). Le microclimat y est
            // neutre ; les +15 % de vent sur la crête suffisent à faire dévier le vol de crête scripté.
            float windScale = preset.Id == "soaring" ? 0f : SimMath.Clamp(preset.WindKmh3000 / 20f, 0.3f, 1.5f);
            for (int k = 0; k < takeoffs.Count; k++)
            {
                var poi = takeoffs[k];
                var s = new SiteClimate { Id = poi.Id, X = poi.X, Z = poi.Z, AltM = poi.Y, WindScale = windScale };
                var rng = new Rng(ThermalField.CycleSeed(seed + 6100, k, 28));
                float varG = rng.RandfRange(0.94f, 1.06f), varT = rng.RandfRange(0.9f, 1.1f);

                // Relief : crête ou fond de vallée, par rapport à la moyenne de l'anneau à 1,5 km.
                float h = hf.HeightAt(poi.X, poi.Z);
                float mean = 0f;
                for (int a = 0; a < 8; a++)
                {
                    float ang = a * MathF.PI / 4f;
                    mean += region.GroundAt(poi.X + 1500f * MathF.Cos(ang), poi.Z + 1500f * MathF.Sin(ang));
                }
                mean /= 8f;
                s.Ridge = SimMath.Clamp((h - mean) / 150f, -1f, 1f);
                float up = MathF.Max(s.Ridge, 0f), down = MathF.Max(-s.Ridge, 0f);

                // Face : le cap de décollage est la ligne de plus grande pente descendante (fwd = (sin h, −cos h)),
                // donc une face sud a un cap voisin de 180°, et SouthFace = −cos(cap).
                s.SouthFace = SimMath.Clamp(-MathF.Cos(poi.HeadingDeg * SimMath.Deg2Rad), -1f, 1f);
                s.SlopeMeasuredDeg = MeasuredSlopeDeg(hf, poi.X, poi.Z, poi.HeadingDeg);

                // Lac : brise de lac si l'eau est à moins de LakeSearchM.
                float lx, lz;
                float lakeD = NearestWater(region, poi.X, poi.Z, out lx, out lz);
                s.LakeDistM = lakeD;
                if (lakeD <= LakeSearchM)
                {
                    float d = MathF.Max(lakeD, 1f);
                    s.BreezeX = (poi.X - lx) / d;
                    s.BreezeZ = (poi.Z - lz) / d;
                    s.LakeBreezeMs = 0.6f * preset.ValleyBreezeMs * (1f - lakeD / LakeSearchM);
                }

                s.GroundMul = (1f + 0.15f * up - 0.08f * down) * varG;
                s.AloftMul = 1.05f + 0.2f * SimMath.Clamp((poi.Y - 800f) / 1200f, 0f, 1f) + 0.05f * up;
                s.ThermalMul = (1f + 0.35f * s.SouthFace) * varT;
                s.MorningCalm = s.SlopeMeasuredDeg < GentleSlopeDeg ? 0.35f : 0f;
                list.Add(s);
            }
            return list;
        }

        /// <summary>Pente mesurée (°) sur la ligne de plus grande pente d'un décollage : régression linéaire de
        /// l'altitude sur ±12 m, dans le sens du cap. C'est la pente que voit le pilote, pas celle du fichier.</summary>
        public static float MeasuredSlopeDeg(Heightfield hf, float x, float z, float headingDeg)
        {
            float a = headingDeg * SimMath.Deg2Rad;
            float dx = MathF.Sin(a), dz = -MathF.Cos(a);
            float sn = 0f, sh = 0f, snn = 0f, snh = 0f;
            int n = 0;
            for (float t = -12f; t <= 12.01f; t += 1.5f)
            {
                float hh = hf.HeightAt(x + dx * t, z + dz * t);
                sn += t; sh += hh; snn += t * t; snh += t * hh;
                n++;
            }
            float den = n * snn - sn * sn;
            float slope = den > 1e-6f ? (n * snh - sn * sh) / den : 0f;
            return MathF.Atan(MathF.Abs(slope)) * SimMath.Rad2Deg;
        }

        /// <summary>Distance (m) au point d'eau le plus proche, sondé en rayons de 50 m à LakeSearchM ; (lx, lz) : ce point.
        /// Renvoie LakeSearchM + 1 s'il n'y a pas d'eau dans le rayon.</summary>
        static float NearestWater(RegionData region, float x, float z, out float lx, out float lz)
        {
            lx = x;
            lz = z;
            if (region.LakeLevel <= -1000f) return LakeSearchM + 1f;
            var hf = region.Hf;
            for (float d = 50f; d <= LakeSearchM; d += 50f)
            {
                for (int a = 0; a < 32; a++)
                {
                    float ang = a * MathF.PI / 16f;
                    float qx = x + d * MathF.Cos(ang), qz = z + d * MathF.Sin(ang);
                    if (hf.Contains(qx, qz) && hf.HeightAt(qx, qz) < region.LakeLevel + 1f)
                    {
                        lx = qx;
                        lz = qz;
                        return d;
                    }
                }
            }
            return LakeSearchM + 1f;
        }

        // --- Caractère du site (fiche de la carte, conseil de Ramón) : clés de texte, sans texte ici -------------

        /// <summary>Traits du caractère (clés SITE_TRAIT_…), dans l'ordre de la fiche. Toujours au moins un trait.</summary>
        public List<string> TraitKeys()
        {
            var keys = new List<string>();
            if (Ridge > 0.4f) keys.Add("SITE_TRAIT_CREST");
            if (Ridge < -0.4f) keys.Add("SITE_TRAIT_SHELTER");
            if (AltM > 1200f) keys.Add("SITE_TRAIT_ALOFT");
            if (LakeDistM <= LakeSearchM) keys.Add("SITE_TRAIT_LAKE");
            if (SouthFace > 0.3f) keys.Add("SITE_TRAIT_SUN");
            if (SouthFace < -0.3f) keys.Add("SITE_TRAIT_SHADE");
            if (MorningCalm > 0f) keys.Add("SITE_TRAIT_GENTLE");
            if (keys.Count == 0) keys.Add("SITE_TRAIT_NEUTRAL");
            return keys;
        }

        /// <summary>Meilleure heure du site (clé SITE_BEST_…) : le matin pour les pentes douces, l'après-midi près du lac,
        /// midi-15 h sur les faces au soleil, sinon le milieu de journée.</summary>
        public string BestHourKey()
        {
            if (MorningCalm > 0f) return "SITE_BEST_MORNING";
            if (LakeDistM <= LakeSearchM) return "SITE_BEST_LAKE";
            if (ThermalMul >= 1.15f) return "SITE_BEST_SUN";
            return "SITE_BEST_MIDDAY";
        }

        /// <summary>Niveau du site (clé SITE_LEVEL_…) : débutant sur pente douce sans crête, confirmé sur pente forte
        /// ou crête venturi, intermédiaire entre les deux.</summary>
        public string LevelKey()
        {
            if (SlopeMeasuredDeg < GentleSlopeDeg && Ridge < 0.4f) return "SITE_LEVEL_EASY";
            if (SlopeMeasuredDeg >= 22f || GroundMul >= 1.1f) return "SITE_LEVEL_HARD";
            return "SITE_LEVEL_MID";
        }
    }
}
