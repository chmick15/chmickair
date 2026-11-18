using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

// Affinage du relief : du MNT 25 m (961²) au relief fin 6,25 m (3841²), ADR-029.
//
// Explication
// -----------
// Le relief grossier est lisse : une grille de 25 m n'a ni crêtes nettes, ni ravines,
// ni éboulis. L'affineur produit une grille quatre fois plus dense, déterministe
// (même entrée, même sortie, graine fixe), en quatre étapes :
//
//  1. Suréchantillonnage bicubique (Catmull-Rom) : la surface passe exactement par
//     les points grossiers, elle ne change pas la forme générale de la vallée.
//  2. Détail fractal « ridged » : cinq octaves de bruit de Perlin, en crêtes
//     (1 − |bruit|)². Le détail est orienté selon la ligne de plus grande pente
//     (features allongées dans le sens de la descente, comme les ravines réelles).
//     Son amplitude croît avec la pente et l'altitude : quelques mètres en prairie,
//     jusqu'à ~50 m dans les parois au-dessus de 2 000 m.
//  3. Érosion, appliquée uniquement hors des zones verrouillées :
//       • thermique (talus) : la roche dont la pente dépasse 36° glisse vers le bas ;
//         il s'en forme des cônes d'éboulis au pied des parois. Itérations Jacobi
//         (chaque passe ne lit que l'état précédent : résultat indépendant du nombre
//         de threads) ;
//       • hydraulique par gouttelettes : des millions de gouttes descendent la pente,
//         creusent quand elles sont rapides, déposent quand elles ralentissent : ravines
//         et cônes d'alluvions dans les fonds.
//  4. Contraintes (zones verrouillées, rendues au relief grossier, ou aplanies) :
//       • lac : tout point sous le niveau + 8 m reste tel quel (rives intactes) ;
//       • villages : fond de vallée aplani (moyenne sur 120 m), relief libre au-delà de 350 m ;
//       • atterrissages : replat à la cote du point d'atterrissage (rayon 30 m) ;
//       • décollages : pente d'origine conservée (verrou de 120 m, cible = surface grossière) ;
//       • hameaux : verrou de 270 m (chalets sur replat, emplacements calculés par le relief) ;
//       • sentiers : bande de 8 m rendue au relief grossier, fondu jusqu'à 18 m (pas de marche impossible).
//
// Les lignes du champ de contrainte sont dérivées de RegionData (POI, sentiers, lac).
// Le résultat est un Heightfield ordinaire : la simulation et le rendu le lisent tous deux.
//
// Pratique : var hi = TerrainRefiner.Refine(region.Coarse, RefineSpec.FromRegion(region), new RefineOptions());
namespace ChMickair.Sim
{
    /// <summary>Paramètres de l'affinage (valeurs par défaut = relief livré, ADR-029).</summary>
    public sealed class RefineOptions
    {
        /// <summary>Suréchantillonnage (25 m → 6,25 m).</summary>
        public int Factor = 4;
        /// <summary>Nombre de gouttes de l'érosion hydraulique.</summary>
        public int Droplets = 6_000_000;
        /// <summary>Pas maximal d'une goutte (1 pas = 1 maille).</summary>
        public int DropletSteps = 80;
        /// <summary>Passes d'érosion thermique.</summary>
        public int ThermalPasses = 12;
        /// <summary>Pente de talus (°) : au-delà, la roche glisse.</summary>
        public float TalusDeg = 42f;
        /// <summary>Capacité de transport (m) par unité de pente et de vitesse (creusement).</summary>
        public float ErodeK = 3.0f;
        /// <summary>Amplitude maximale du détail (m), dans les parois hautes et raides.</summary>
        public float DetailAmpMax = 52f;
        /// <summary>Longueur d'onde de la plus grande octave du détail (m) ; les suivantes sont deux fois plus fines.</summary>
        public float RidgeLambdaM = 600f;
        /// <summary>Nombre d'octaves du détail.</summary>
        public int RidgeOctaves = 3;
        /// <summary>Gain d'une octave à la suivante (0,5 = amplitude divisée par deux).</summary>
        public float RidgeGain = 0.4f;
        /// <summary>Étirement du détail dans le sens de la descente (ravines longues et droites).</summary>
        public float Anisotropy = 4f;
        /// <summary>Graine du bruit et de l'érosion.</summary>
        public uint Seed = 4242u;
        /// <summary>Faux : pas d'érosion (diagnostic).</summary>
        public bool Erode = true;
        /// <summary>Faux : pas de détail fractal (diagnostic).</summary>
        public bool Detail = true;
        /// <summary>Journal optionnel (diagnostic de cuisson) ; null = silencieux.</summary>
        public Action<string> Log;
    }

    /// <summary>Zone à contraindre. Plateau : aplanie à la cote moyenne (villages) ou au point (atterrissages).
    /// Dans `Full` la zone est verrouillée (relief d'origine), entre `Full` et `Outer` elle s'estompe.</summary>
    public struct RefineZone
    {
        public enum Kind { Village, Landing, Plain }
        public Kind Type;
        public float X, Z;
        /// <summary>Rayon du replat (m) : nul pour Plain.</summary>
        public float Core;
        public float Full, Outer;
        /// <summary>Décollage : la cible est la surface grossière (triangles), pour garder la pente d'origine.</summary>
        public bool KeepSlope;
    }

    /// <summary>Contraintes géographiques de l'affinage, dérivées de la région.</summary>
    public sealed class RefineSpec
    {
        public float LakeLevel;
        /// <summary>Marge sous le niveau du lac verrouillée (m) et largeur du fondu.</summary>
        public float LakeLockM = 8f, LakeFadeM = 12f;
        /// <summary>Demi-largeur de la bande de sentier (m) rendue au relief grossier, puis fondu.
        /// 8 m : une maille fine fait 6,25 m, une bande de 3 m ne couvrirait pas les triangles voisins
        /// (pentes de 3 à 4 sur la grille fine contre 2,3 sur la grossière : marcheur arrêté).</summary>
        public float TrailBandM = 8f, TrailFadeM = 10f;
        public readonly List<RefineZone> Zones = new List<RefineZone>();
        public readonly List<Vector2[]> Trails = new List<Vector2[]>();

        public static RefineSpec FromRegion(RegionData region)
        {
            var s = new RefineSpec { LakeLevel = region.LakeLevel };
            foreach (var p in region.Pois)
            {
                switch (p.Type)
                {
                    case "village":
                        s.Zones.Add(new RefineZone { Type = RefineZone.Kind.Village, X = p.X, Z = p.Z, Core = 120f, Full = 350f, Outer = 400f });
                        break;
                    case "landing":
                        s.Zones.Add(new RefineZone { Type = RefineZone.Kind.Landing, X = p.X, Z = p.Z, Core = 30f, Full = 60f, Outer = 95f });
                        break;
                    case "access":
                        // Accès à pied (pied de structure, de paroi) : replat pour que le marcheur puisse s'y tenir.
                        s.Zones.Add(new RefineZone { Type = RefineZone.Kind.Plain, X = p.X, Z = p.Z, Full = 45f, Outer = 80f, KeepSlope = true });
                        break;
                    case "takeoff":
                        // Rayon 120 m : le décollage (course, voile, sondes du pilote) lit le sol sur ~100 m.
                        s.Zones.Add(new RefineZone { Type = RefineZone.Kind.Plain, X = p.X, Z = p.Z, Full = 120f, Outer = 150f, KeepSlope = true });
                        break;
                }
            }
            // Hameaux : centre nominal (le lieu d'implantation peut glisser de 120 m vers un replat).
            foreach (var d in Hamlets.Defs)
            {
                var p = region.Poi(d.Poi);
                if (p == null) continue;   // point absent de la région : rien à implanter
                float a = d.Deg * SimMath.Deg2Rad;
                float x = p.X + MathF.Sin(a) * d.Dist, z = p.Z - MathF.Cos(a) * d.Dist;
                s.Zones.Add(new RefineZone { Type = RefineZone.Kind.Plain, X = x, Z = z, Full = 270f, Outer = 310f });
            }
            foreach (var t in region.Trails) s.Trails.Add(t.Points);
            return s;
        }
    }

    public static class TerrainRefiner
    {
        // Constantes de l'érosion thermique (coefficient de transfert par voisin et par passe).
        const float ThermalRate = 0.12f;
        // Constantes de l'érosion hydraulique (valeurs usuelles des gouttelettes, pente en m/m).
        const float Inertia = 0.1f, MinSlope = 0.02f, ErodeSpeed = 0.3f, DepositSpeed = 0.3f;
        const float Evaporation = 0.02f, Gravity = 4f;
        const int BrushRadius = 3;

        /// <summary>Calcule le relief fin. Le résultat a `Factor` fois plus de points par côté (N−1)·Factor + 1
        /// et le même repère (origine, côté total).</summary>
        public static Heightfield Refine(Heightfield coarse, RefineSpec spec, RefineOptions o)
        {
            int f = o.Factor;
            int n = (coarse.N - 1) * f + 1;
            float sp = coarse.Spacing / f;

            // 1. Surface de base (bicubique) et verrous : T = cible, L = verrou (0 libre, 1 verrouillé).
            var B = Bicubic(coarse, n, f);
            var T = new float[B.Length];
            var L = new float[B.Length];
            Array.Copy(B, T, B.Length);
            BuildLocks(spec, coarse, sp, n, B, T, L);

            // 2. Détail fractal orienté par la pente, appliqué hors verrous. H = B + D·(1 − L), puis T là où L = 1.
            var H = o.Detail ? Detail(B, L, coarse.OriginX, coarse.OriginZ, sp, n, o) : (float[])B.Clone();
            Report(o, "détail", B, H);

            var gate = new float[L.Length];
            for (int k = 0; k < gate.Length; k++) gate[k] = 1f - L[k];

            // 3. Érosion (sur les zones libres seulement).
            if (o.Erode)
            {
                var rng = new Rng(o.Seed);
                var pre = (float[])H.Clone();
                H = Thermal(H, gate, n, sp, o.ThermalPasses, o.TalusDeg);
                Report(o, "thermique 1", pre, H);
                pre = (float[])H.Clone();
                Hydraulic(H, gate, n, sp, o, rng);
                Report(o, "hydraulique", pre, H);
                pre = (float[])H.Clone();
                H = Thermal(H, gate, n, sp, o.ThermalPasses / 3, o.TalusDeg);
                Report(o, "thermique 2", pre, H);
            }

            // 4. Rendu final : les zones verrouillées reprennent leur cible.
            for (int k = 0; k < H.Length; k++) H[k] = H[k] + (T[k] - H[k]) * L[k];
            return Heightfield.FromArrays(coarse.OriginX, coarse.OriginZ, sp, n, H);
        }

        static void Report(RefineOptions o, string stage, float[] before, float[] after)
        {
            if (o.Log == null) return;
            double sq = 0, mx = 0, sum = 0; int cnt = 0;
            for (int k = 0; k < before.Length; k++)
            {
                double d = after[k] - before[k];
                sq += d * d; sum += d;
                if (Math.Abs(d) > mx) mx = Math.Abs(d);
                cnt++;
            }
            o.Log($"  {stage} : écart type {Math.Sqrt(sq / cnt):0.00} m, max {mx:0.0} m, bilan de masse {sum / cnt:0.0000} m.");
        }

        // ------------------------------------------------------------------ base

        /// <summary>Suréchantillonnage bicubique (Catmull-Rom) : passe par les points grossiers.</summary>
        public static float[] Bicubic(Heightfield c, int n, int f)
        {
            int N = c.N;
            var idx = new int[n, 4];
            var w = new float[n, 4];
            for (int I = 0; I < n; I++)
            {
                float g = (float)I / f;
                int ci = Math.Min((int)MathF.Floor(g), N - 2);
                float t = g - ci, t2 = t * t, t3 = t2 * t;
                w[I, 0] = (-t3 + 2f * t2 - t) * 0.5f;
                w[I, 1] = (3f * t3 - 5f * t2 + 2f) * 0.5f;
                w[I, 2] = (-3f * t3 + 4f * t2 + t) * 0.5f;
                w[I, 3] = (t3 - t2) * 0.5f;
                for (int a = 0; a < 4; a++) idx[I, a] = SimMath.Clamp(ci - 1 + a, 0, N - 1);
            }
            var data = c.Data;
            var B = new float[n * n];
            Parallel.For(0, n, J =>
            {
                for (int I = 0; I < n; I++)
                {
                    float s = 0f;
                    for (int b = 0; b < 4; b++)
                    {
                        int row = idx[J, b] * N;
                        float sr = 0f;
                        for (int a = 0; a < 4; a++) sr += w[I, a] * data[row + idx[I, a]];
                        s += w[J, b] * sr;
                    }
                    B[J * n + I] = s;
                }
            });
            return B;
        }

        // ------------------------------------------------------------------ verrous

        /// <summary>Remplit T (cible) et L (verrou) : lac, zones (replats, verrous), sentiers.</summary>
        static void BuildLocks(RefineSpec s, Heightfield coarse, float sp, int n, float[] B, float[] T, float[] L)
        {
            float ox = coarse.OriginX, oz = coarse.OriginZ;
            // Lac : tout ce qui est sous le niveau + marge reste au relief d'origine.
            float lakeFull = s.LakeLevel + s.LakeLockM, lakeOuter = lakeFull + s.LakeFadeM;
            for (int k = 0; k < L.Length; k++)
            {
                float b = B[k];
                if (b < lakeOuter) L[k] = 1f - SimMath.Smoothstep(lakeFull, lakeOuter, b);
            }

            // Zones : replats (villages, atterrissages) et verrous (décollages, hameaux).
            foreach (var z in s.Zones)
            {
                float outer = z.Outer;
                int i0 = Math.Max(0, (int)MathF.Floor((z.X - outer - ox) / sp));
                int i1 = Math.Min(n - 1, (int)MathF.Ceiling((z.X + outer - ox) / sp));
                int j0 = Math.Max(0, (int)MathF.Floor((z.Z - outer - oz) / sp));
                int j1 = Math.Min(n - 1, (int)MathF.Ceiling((z.Z + outer - oz) / sp));
                // Cible du replat : moyenne du relief dans le rayon Core (village) ou cote au centre (atterrissage).
                float plateau = 0f;
                if (z.Type != RefineZone.Kind.Plain)
                {
                    plateau = z.Type == RefineZone.Kind.Landing ? SampleBilinear(B, n, sp, ox, oz, z.X, z.Z) : MeanWithin(B, n, sp, ox, oz, z.X, z.Z, z.Core);
                }
                for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float dx = ox + i * sp - z.X, dz = oz + j * sp - z.Z;
                    float d = MathF.Sqrt(dx * dx + dz * dz);
                    if (d > outer) continue;
                    float lk = d <= z.Full ? 1f : 1f - SimMath.Smoothstep(z.Full, outer, d);
                    int k = j * n + i;
                    if (lk <= L[k]) continue;
                    L[k] = lk;
                    if (z.Type == RefineZone.Kind.Plain)
                    {
                        // Décollage : la surface grossière (triangles, pentes exactes) ; sinon le relief bicubique.
                        T[k] = z.KeepSlope ? coarse.HeightAt(ox + i * sp, oz + j * sp) : B[k];
                        continue;
                    }
                    // Replat : plat dans le rayon Core, puis fondu vers le relief d'origine à Full.
                    float blend = d <= z.Core ? 0f : SimMath.Smoothstep(z.Core, z.Full, d);
                    T[k] = plateau + (B[k] - plateau) * blend;
                }
            }

            // Sentiers : bande de 8 m rendue au relief d'origine, fondu jusqu'à 18 m.
            float band = s.TrailBandM, bandOuter = band + s.TrailFadeM;
            foreach (var pts in s.Trails)
            for (int p = 0; p + 1 < pts.Length; p++)
            {
                Vector2 a = pts[p], b = pts[p + 1];
                int i0 = Math.Max(0, (int)MathF.Floor((MathF.Min(a.X, b.X) - bandOuter - ox) / sp));
                int i1 = Math.Min(n - 1, (int)MathF.Ceiling((MathF.Max(a.X, b.X) + bandOuter - ox) / sp));
                int j0 = Math.Max(0, (int)MathF.Floor((MathF.Min(a.Y, b.Y) - bandOuter - oz) / sp));
                int j1 = Math.Min(n - 1, (int)MathF.Ceiling((MathF.Max(a.Y, b.Y) + bandOuter - oz) / sp));
                for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    var q = new Vector2(ox + i * sp, oz + j * sp);
                    float d = Vector2.Distance(q, SegmentClosest(q, a, b));
                    if (d > bandOuter) continue;
                    float lk = d <= band ? 1f : 1f - SimMath.Smoothstep(band, bandOuter, d);
                    int k = j * n + i;
                    if (lk <= L[k]) continue;
                    L[k] = lk;
                    T[k] = B[k];
                }
            }
        }

        static Vector2 SegmentClosest(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float len2 = Vector2.Dot(ab, ab);
            float t = len2 > 1e-9f ? SimMath.Clamp(Vector2.Dot(p - a, ab) / len2, 0f, 1f) : 0f;
            return a + ab * t;
        }

        static float SampleBilinear(float[] G, int n, float sp, float ox, float oz, float x, float z)
        {
            float fx = SimMath.Clamp((x - ox) / sp, 0f, n - 1f), fz = SimMath.Clamp((z - oz) / sp, 0f, n - 1f);
            int i = Math.Min((int)fx, n - 2), j = Math.Min((int)fz, n - 2); float u = fx - i, v = fz - j;
            return SimMath.Lerp(SimMath.Lerp(G[j * n + i], G[j * n + i + 1], u), SimMath.Lerp(G[(j + 1) * n + i], G[(j + 1) * n + i + 1], u), v);
        }

        static float MeanWithin(float[] G, int n, float sp, float ox, float oz, float x, float z, float r)
        {
            double sum = 0; int count = 0;
            int i0 = Math.Max(0, (int)MathF.Floor((x - r - ox) / sp)), i1 = Math.Min(n - 1, (int)MathF.Ceiling((x + r - ox) / sp));
            int j0 = Math.Max(0, (int)MathF.Floor((z - r - oz) / sp)), j1 = Math.Min(n - 1, (int)MathF.Ceiling((z + r - oz) / sp));
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float dx = ox + i * sp - x, dz = oz + j * sp - z;
                if (dx * dx + dz * dz > r * r) continue;
                sum += G[j * n + i]; count++;
            }
            return count > 0 ? (float)(sum / count) : SampleBilinear(G, n, sp, ox, oz, x, z);
        }

        // ------------------------------------------------------------------ détail

        /// <summary>Détail ridged orienté par la pente. Renvoie B + D·(1 − L), puis la cible T là où L = 1.</summary>
        static float[] Detail(float[] B, float[] L, float ox, float oz, float sp, int n, RefineOptions o)
        {
            var noise = new Perlin(o.Seed);
            var S = new float[B.Length];          // ridged brut
            var A = new float[B.Length];          // amplitude (m)
            var fx = new float[B.Length];          // direction de descente (x, z) : deux tableaux
            var fz = new float[B.Length];
            Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    int k = j * n + i;
                    int il = Math.Max(i - 1, 0), ir = Math.Min(i + 1, n - 1), jd = Math.Max(j - 1, 0), ju = Math.Min(j + 1, n - 1);
                    float gx = (B[j * n + ir] - B[j * n + il]) / ((ir - il) * sp);
                    float gz = (B[ju * n + i] - B[jd * n + i]) / ((ju - jd) * sp);
                    float slope = MathF.Sqrt(gx * gx + gz * gz);
                    float dxF = 1f, dzF = 0f;
                    if (slope > 1e-4f) { dxF = -gx / slope; dzF = -gz / slope; }
                    fx[k] = dxF; fz[k] = dzF;
                    float alt = B[k];
                    // Amplitude : replat (5 m) en prairie, parois hautes (≈ o.DetailAmpMax) au-dessus de 1 650 m.
                    float steep = SimMath.Smoothstep(0.12f, 0.45f, slope);
                    float cliff = SimMath.Smoothstep(0.30f, 0.85f, slope) * SimMath.Smoothstep(1650f, 2250f, alt);
                    A[k] = 2f + 4f * steep + (o.DetailAmpMax - 6f) * cliff;
                    // Coordonnées : le long de la pente (étiré ×2,2), puis en travers.
                    float mx = i * sp, mz = j * sp;
                    float u = (mx * dxF + mz * dzF) / o.Anisotropy;
                    float v = -mx * dzF + mz * dxF;
                            S[k] = Ridged(noise, u, v, o.RidgeLambdaM, o.RidgeOctaves, o.RidgeGain);
                }
            });
            double mean = 0; for (int k = 0; k < S.Length; k++) mean += S[k];
            float m0 = (float)(mean / S.Length);
            var H = new float[B.Length];
            Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    int k = j * n + i;
                    float d = A[k] * (S[k] - m0);
                    H[k] = B[k] + d * (1f - L[k]);
                }
            });
            return H;
        }

        /// <summary>Somme ridged : crêtes nettes (1 − |n|)², octaves de plus en plus fines, pondérées par la crête précédente.</summary>
        static float Ridged(Perlin p, float u, float v, float lambda, int octaves, float gain)
        {
            float sum = 0f, amp = 1f, weight = 1f;
            for (int o = 0; o < octaves; o++)
            {
                float nv = p.Noise(u / lambda + 17.3f * o, v / lambda - 9.1f * o);
                float r = 1f - MathF.Abs(nv);
                r *= r;
                r *= weight;
                weight = SimMath.Clamp(r * 2f, 0f, 1f);
                sum += amp * r;
                amp *= gain;
                lambda *= 0.5f;
            }
            return sum;
        }

        // ------------------------------------------------------------------ érosion

        /// <summary>Érosion thermique (talus), Jacobi : chaque passe ne lit que l'état précédent.
        /// Le flux entre deux voisins est antisymétrique : la masse est conservée.</summary>
        static float[] Thermal(float[] H, float[] gate, int n, float sp, int passes, float talusDeg)
        {
            float tan = MathF.Tan(talusDeg * SimMath.Deg2Rad);
            var dirs = new (int di, int dj, float thr)[]
            {
                (1, 0, sp), (-1, 0, sp), (0, 1, sp), (0, -1, sp),
                (1, 1, sp * 1.41421f), (1, -1, sp * 1.41421f), (-1, 1, sp * 1.41421f), (-1, -1, sp * 1.41421f),
            };
            for (int d = 0; d < dirs.Length; d++) dirs[d].thr *= tan;
            var a = H;
            var b = (float[])H.Clone();
            for (int pass = 0; pass < passes; pass++)
            {
                var src = a; var dst = b;
                Parallel.For(1, n - 1, j =>
                {
                    for (int i = 1; i < n - 1; i++)
                    {
                        int k = j * n + i;
                        float hi = src[k];
                        float gi = gate[k];
                        float delta = 0f;
                        if (gi > 0f)
                        {
                            for (int d = 0; d < dirs.Length; d++)
                            {
                                int kn = (j + dirs[d].dj) * n + (i + dirs[d].di);
                                float g = MathF.Min(gi, gate[kn]);
                                if (g <= 0f) continue;
                                float hj = src[kn];
                                float outE = hi - hj - dirs[d].thr;   // i → j
                                float inE = hj - hi - dirs[d].thr;    // j → i
                                if (outE > 0f) delta -= ThermalRate * outE * g;
                                if (inE > 0f) delta += ThermalRate * inE * g;
                            }
                        }
                        dst[k] = hi + delta;
                    }
                });
                (a, b) = (b, a);
            }
            return a;
        }

        /// <summary>Érosion hydraulique par gouttelettes (creusement, transport, dépôt). Séquentielle :
        /// une seule suite de tirages, donc résultat identique à chaque exécution.</summary>
        static void Hydraulic(float[] H, float[] gate, int n, float sp, RefineOptions o, Rng rng)
        {
            // Pinceau : poids décroissants jusqu'au rayon BrushRadius (somme 1).
            var bi = new List<int>(); var bw = new List<float>();
            float wsum = 0f;
            for (int dj = -BrushRadius; dj <= BrushRadius; dj++)
            for (int di = -BrushRadius; di <= BrushRadius; di++)
            {
                float d = MathF.Sqrt(di * di + dj * dj);
                if (d >= BrushRadius) continue;
                bi.Add(dj * n + di); bw.Add(BrushRadius - d); wsum += BrushRadius - d;
            }
            var brushOff = bi.ToArray();
            var brushW = new float[bw.Count];
            for (int k = 0; k < brushW.Length; k++) brushW[k] = bw[k] / wsum;

            int lo = BrushRadius + 2, hi = n - BrushRadius - 3;
            float span = hi - lo;
            for (int drop = 0; drop < o.Droplets; drop++)
            {
                float px = lo + rng.Randf() * span, py = lo + rng.Randf() * span;
                if (gate[(int)py * n + (int)px] < 0.5f) continue;
                float dirX = 0f, dirY = 0f, speed = 1f, water = 1f, sed = 0f;
                for (int s = 0; s < o.DropletSteps; s++)
                {
                    int ix = (int)px, iy = (int)py;
                    float ux = px - ix, uy = py - iy;
                    int k0 = iy * n + ix;
                    float h00 = H[k0], h10 = H[k0 + 1], h01 = H[k0 + n], h11 = H[k0 + n + 1];
                    float hOld = h00 * (1f - ux) * (1f - uy) + h10 * ux * (1f - uy) + h01 * (1f - ux) * uy + h11 * ux * uy;
                    float gx = (h10 - h00) * (1f - uy) + (h11 - h01) * uy;
                    float gy = (h01 - h00) * (1f - ux) + (h11 - h10) * ux;
                    dirX = dirX * Inertia - gx * (1f - Inertia);
                    dirY = dirY * Inertia - gy * (1f - Inertia);
                    float len = MathF.Sqrt(dirX * dirX + dirY * dirY);
                    if (len < 1e-6f)
                    {
                        float ang = rng.Randf() * 6.2831853f;
                        dirX = MathF.Cos(ang); dirY = MathF.Sin(ang); len = 1f;
                    }
                    dirX /= len; dirY /= len;
                    px += dirX; py += dirY;
                    if (px < lo || px > hi || py < lo || py > hi) break;
                    int jx = (int)px, jy = (int)py;
                    float vx = px - jx, vy = py - jy;
                    int k1 = jy * n + jx;
                    float hNew = H[k1] * (1f - vx) * (1f - vy) + H[k1 + 1] * vx * (1f - vy) + H[k1 + n] * (1f - vx) * vy + H[k1 + n + 1] * vx * vy;
                    float dh = hNew - hOld;                       // < 0 en descente
                    float g = gate[k0];
                    if (g <= 0f) { water *= 1f - Evaporation; continue; }
                    float slope = MathF.Max(-dh / sp, MinSlope);
                    float cap = o.ErodeK * slope * speed * water;  // capacité de transport (m)
                    if (sed > cap || dh > 0f)
                    {
                        // Dépôt : au point courant, réparti sur les 4 mailles voisines.
                        float amt = dh > 0f ? MathF.Min(dh, sed) : (sed - cap) * DepositSpeed;
                        amt = MathF.Min(amt, sed) * g;
                        if (amt > 0f)
                        {
                            sed -= amt;
                            H[k0] += amt * (1f - ux) * (1f - uy);
                            H[k0 + 1] += amt * ux * (1f - uy);
                            H[k0 + n] += amt * (1f - ux) * uy;
                            H[k0 + n + 1] += amt * ux * uy;
                        }
                    }
                    else
                    {
                        // Creusement : retire de la maille et de son pinceau, pondéré par la porte (zones verrouillées).
                        float amt = MathF.Min((cap - sed) * ErodeSpeed, -dh) * g;
                        for (int b = 0; b < brushOff.Length; b++)
                        {
                            int kb = k0 + brushOff[b];
                            if (kb < 0 || kb >= H.Length) continue;
                            float e = amt * brushW[b] * gate[kb];
                            H[kb] -= e;
                            sed += e;
                        }
                    }
                    speed = MathF.Sqrt(MathF.Max(speed * speed - dh * Gravity / sp, 0f));
                    water *= 1f - Evaporation;
                }
            }
        }

        /// <summary>Bruit de Perlin 2D à permutation seedée (déterministe).</summary>
        sealed class Perlin
        {
            readonly int[] _p = new int[512];
            static readonly float[] Gx = { 1f, -1f, 1f, -1f, 1f, -1f, 0f, 0f };
            static readonly float[] Gy = { 1f, 1f, -1f, -1f, 0f, 0f, 1f, -1f };

            public Perlin(uint seed)
            {
                var rng = new Rng(seed);
                var perm = new int[256];
                for (int i = 0; i < 256; i++) perm[i] = i;
                for (int i = 255; i > 0; i--)
                {
                    int j = rng.Randi(i + 1);
                    (perm[i], perm[j]) = (perm[j], perm[i]);
                }
                for (int i = 0; i < 512; i++) _p[i] = perm[i & 255];
            }

            public float Noise(float x, float y)
            {
                float fx = MathF.Floor(x), fy = MathF.Floor(y);
                int X = (int)fx & 255, Y = (int)fy & 255;
                x -= fx; y -= fy;
                float u = x * x * x * (x * (x * 6f - 15f) + 10f), v = y * y * y * (y * (y * 6f - 15f) + 10f);
                int aa = _p[_p[X] + Y], ab = _p[_p[X] + Y + 1], ba = _p[_p[X + 1] + Y], bb = _p[_p[X + 1] + Y + 1];
                float n00 = Grad(aa, x, y), n10 = Grad(ba, x - 1f, y);
                float n01 = Grad(ab, x, y - 1f), n11 = Grad(bb, x - 1f, y - 1f);
                return SimMath.Lerp(SimMath.Lerp(n00, n10, u), SimMath.Lerp(n01, n11, u), v) * 1.4f;
            }

            static float Grad(int h, float x, float y)
            {
                int k = h & 7;
                return Gx[k] * x + Gy[k] * y;
            }
        }
    }
}
