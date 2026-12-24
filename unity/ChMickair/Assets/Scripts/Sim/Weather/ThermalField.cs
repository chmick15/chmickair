using System;
using System.Collections.Generic;
using System.Numerics;

// Les thermiques de la région.
//
// DÉCLENCHEURS : au chargement, on repère les endroits où le sol chauffe le
// plus — pentes tournées vers le soleil, éboulis, champs ; peu en forêt, pas
// sur l'eau ni la neige. Chaque déclencheur « respire » à son rythme : une
// bulle d'air chaud se détache, monte, s'alimente (colonne), puis se coupe du
// sol et finit de monter (bulle détachée) avant de disparaître.
//
// DÉTERMINISME : l'état des thermiques est une fonction pure de
// (graine, préréglage, temps). Deux joueurs avec la même graine voient les
// mêmes thermiques au même endroit au même moment (multijoueur, Jalon 7).
namespace ChMickair.Sim
{
    /// <summary>Un déclencheur de thermique (point du sol qui chauffe bien).</summary>
    public sealed class ThermalTrigger
    {
        public float X, Z, H;        // position et altitude du sol
        public Vector3 Normal;       // normale lissée du terrain (orientation au soleil)
        public float Soil;           // aptitude du sol à chauffer
        public float Period;         // un cycle toutes les 15-30 min (s)
        public float Phase;          // décalage du cycle (s)
        public int Id;
    }

    /// <summary>Un thermique actif à l'instant de la dernière mise à jour.</summary>
    public sealed class Thermal
    {
        public int Id;
        public float X, Z;           // pied de la colonne (déclencheur)
        public float Base, Top, Bottom, Ceiling;
        public float Strength;       // m/s au cœur
        public float Rise;           // vitesse de montée de la bulle (m/s)
        public float Radius0;        // rayon au sol (m)
        public float CloudAge;       // > 0 : le thermique a atteint le plafond (s)
        public float EndAge;         // > 0 : coupé du sol (s)
        public Vector2 Drift;        // dérive de la colonne (m/s, x/z)
    }

    public sealed class ThermalField
    {
        public const float TriggerGrid = 100f;   // Maille d'analyse du terrain (m)
        public const int MaxTriggers = 170;
        public const float Cell = 1000f;          // Grille de recherche des thermiques actifs
        /// <summary>Penché maximal d'une colonne (déport horizontal / hauteur, 0,8 ≈ 39°). Au-delà, une colonne faible par vent
        /// soutenu se couchait : son centre sortait des 2 km fouillés par VerticalAt (colonne affichée, mais aucune portance) et
        /// elle n'était plus qu'une file de bulles impossible à enrouler (recette du 23/12/2026).</summary>
        public const float MaxLean = 0.8f;

        public readonly RegionData Region;
        public readonly int Seed;
        public readonly List<ThermalTrigger> Triggers = new List<ThermalTrigger>();
        /// <summary>Thermiques actifs (recalculés par Update).</summary>
        public readonly List<Thermal> Active = new List<Thermal>();
        readonly Dictionary<(int, int), List<Thermal>> _grid = new Dictionary<(int, int), List<Thermal>>();
        readonly Rng _cycleRng = new Rng(0);

        public ThermalField(RegionData region, int seed)
        {
            Region = region;
            Seed = seed;
            FindTriggers();
        }

        /// <summary>Repère les déclencheurs : un tirage pondéré par l'aptitude du sol à chauffer.</summary>
        void FindTriggers()
        {
            var hf = Region.Hf;
            var rng = new Rng((ulong)((long)Seed * 7919 + 13));
            var candidates = new List<ThermalTrigger>();
            var cumulative = new List<double>();
            int n = (int)(hf.SizeM / TriggerGrid);
            double total = 0.0;
            for (int j = 2; j < n - 2; j++)
            {
                for (int i = 2; i < n - 2; i++)
                {
                    float x = hf.OriginX + (i + rng.Randf()) * TriggerGrid;
                    float z = hf.OriginZ + (j + rng.Randf()) * TriggerGrid;
                    float h = hf.HeightAt(x, z);
                    float soil = SoilFactor(x, z, h);
                    if (soil <= 0.05f) continue;
                    Vector2 g = SmoothGradient(x, z);
                    Vector3 normal = Vector3.Normalize(new Vector3(-g.X, 1f, -g.Y));
                    // Les reliefs (pentes, crêtes) déclenchent mieux que le plat.
                    float relief = SimMath.Clamp(g.Length() / 0.5f, 0f, 1f);
                    float w = soil * (0.5f + relief);
                    total += w;
                    cumulative.Add(total);
                    candidates.Add(new ThermalTrigger { X = x, Z = z, H = h, Normal = normal, Soil = soil });
                }
            }
            if (candidates.Count == 0) return;
            // Tirage pondéré déterministe (recherche dichotomique dans les cumuls).
            for (int k = 0; k < MaxTriggers; k++)
            {
                int idx = Math.Min(LowerBound(cumulative, rng.Randf() * total), candidates.Count - 1);
                var c = candidates[idx];
                Triggers.Add(new ThermalTrigger
                {
                    X = c.X, Z = c.Z, H = c.H, Normal = c.Normal, Soil = c.Soil,
                    Period = rng.RandfRange(900f, 1800f),   // un cycle toutes les 15-30 min
                    Phase = rng.Randf() * 1800f,
                    Id = k,
                });
            }
        }

        /// <summary>Premier indice i tel que list[i] >= value (équivalent de bsearch de Godot).</summary>
        static int LowerBound(List<double> list, double value)
        {
            int lo = 0, hi = list.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (list[mid] < value) lo = mid + 1; else hi = mid;
            }
            return lo;
        }

        /// <summary>Aptitude du sol à produire des thermiques (0..1).</summary>
        public float SoilFactor(float x, float z, float h)
        {
            if (h < Region.LakeLevel + 1f || h > 2850f) return 0f;  // eau, neige
            float forest = Region.ForestDensity(x, z);
            float slope = Region.Hf.Gradient(x, z).Length();
            float rock = SimMath.Smoothstep(0.35f, 0.6f, slope);
            return SimMath.Clamp(1f - 0.55f * forest + 0.25f * rock, 0.05f, 1.2f);
        }

        Vector2 SmoothGradient(float x, float z)
        {
            const float e = 60f;
            var hf = Region.Hf;
            return new Vector2(hf.HeightAt(x + e, z) - hf.HeightAt(x - e, z), hf.HeightAt(x, z + e) - hf.HeightAt(x, z - e)) / (2f * e);
        }

        /// <summary>Graine du cycle `c` du déclencheur `id` (remplace hash([seed, id, c]) de Godot).</summary>
        public static ulong CycleSeed(int seed, int id, long c)
        {
            ulong h = 0x9E3779B97F4A7C15UL;
            h = Mix(h ^ (ulong)(long)seed);
            h = Mix(h ^ (ulong)(long)id);
            h = Mix(h ^ (ulong)c);
            return h;
        }

        static ulong Mix(ulong z)   // splitmix64
        {
            z += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Recalcule la liste des thermiques actifs à l'instant `t` (secondes depuis
        /// le début de la journée simulée). Appelé ~2 fois par seconde.</summary>
        public void Update(double t, Weather weather)
        {
            Active.Clear();
            _grid.Clear();
            float wDay = weather.ThermalStrengthNow();
            if (wDay < 0.2f) return;
            Vector3 sun = weather.SunDirection();
            float ceiling = weather.ConvectionTop();
            foreach (var trig in Triggers)
            {
                // v28 : microclimat du site voisin (faces au soleil plus fortes, faces nord plus faibles).
                float heating = trig.Soil * (0.35f + 0.65f * MathF.Max(Vector3.Dot(trig.Normal, sun), 0f)) * weather.SiteThermalMul(trig.X, trig.Z);
                double period = trig.Period;
                double tt = t + trig.Phase;
                long cycle = (long)Math.Floor(tt / period);
                for (int ci = 0; ci < 2; ci++)
                {
                    long c = cycle - ci;
                    var rng = _cycleRng;
                    rng.Seed(CycleSeed(Seed, trig.Id, c));
                    double tStart = c * period - trig.Phase + rng.Randf() * period * 0.3;
                    double life = period * rng.RandfRange(0.35f, 0.7f);
                    float k = rng.RandfRange(0.6f, 1.3f);
                    if (rng.Randf() > weather.Preset.ThermalDensity) continue;  // ce cycle-là, le déclencheur ne part pas
                    float strength = wDay * heating * k;
                    if (strength < 0.4f) continue;
                    float bas = trig.H;
                    if (bas > ceiling - 150f) continue;
                    float rise = 0.8f * strength + 0.5f;
                    float top = (float)Math.Min(bas + rise * Math.Max(t - tStart, 0.0), ceiling);
                    float bottom = t < tStart + life ? bas : (float)(bas + rise * (t - tStart - life));
                    if (t < tStart || bottom >= top - 20f) continue;
                    double reached = (ceiling - bas) / rise;
                    var th = new Thermal
                    {
                        Id = trig.Id * 1000 + (int)(c & 511),
                        X = trig.X, Z = trig.Z, Base = bas, Top = top, Bottom = bottom,
                        Ceiling = ceiling, Strength = strength, Rise = rise,
                        Radius0 = rng.RandfRange(35f, 60f),
                        CloudAge = (float)(t - tStart - reached),  // > 0 : le thermique a atteint le plafond
                        EndAge = (float)(t - tStart - life),       // > 0 : coupé du sol
                    };
                    // Dérive de la colonne : l'écoulement réel (vent + brises) à mi-hauteur.
                    float mid = (bas + top) * 0.5f;
                    th.Drift = LimitLean(weather.HorizontalFlow(new Vector3(trig.X, mid, trig.Z)), rise);
                    Active.Add(th);
                    var key = ((int)MathF.Floor(th.X / Cell), (int)MathF.Floor(th.Z / Cell));
                    if (!_grid.TryGetValue(key, out var list))
                    {
                        list = new List<Thermal>();
                        _grid[key] = list;
                    }
                    list.Add(th);
                }
            }
        }

        /// <summary>Dérive bornée : la colonne ne penche jamais plus que MaxLean.</summary>
        public static Vector2 LimitLean(Vector2 drift, float rise)
        {
            float v = drift.Length(), max = MaxLean * rise;
            return v > max && v > 1e-4f ? drift * (max / v) : drift;
        }

        /// <summary>Centre du thermique à l'altitude h : la colonne penche avec le vent.</summary>
        public static Vector2 CenterAt(Thermal th, float h)
        {
            float climbTime = (h - th.Base) / th.Rise;
            return new Vector2(th.X, th.Z) + th.Drift * MathF.Max(climbTime, 0f);
        }

        /// <summary>Vitesse verticale due aux thermiques au point p.
        /// Renvoie (vitesse verticale m/s, « bord de thermique » 0..1 pour la turbulence).</summary>
        public Vector2 VerticalAt(Vector3 p, bool humid)
        {
            float w = 0f;
            float edge = 0f;
            // La colonne dérive : on cherche autour du point remonté face au vent.
            int kx = (int)MathF.Floor(p.X / Cell), kz = (int)MathF.Floor(p.Z / Cell);
            for (int dx = -2; dx < 3; dx++)
            {
                for (int dz = -2; dz < 3; dz++)
                {
                    if (!_grid.TryGetValue((kx + dx, kz + dz), out var list)) continue;
                    foreach (var th in list)
                    {
                        if (p.Y < th.Bottom || p.Y > th.Top + 30f) continue;
                        Vector2 c = CenterAt(th, p.Y);
                        float d = Vector2.Distance(new Vector2(p.X, p.Z), c);
                        float radius = th.Radius0 + 0.1f * (p.Y - th.Base);
                        if (d > radius * 2.6f) continue;
                        float rr = d / radius;
                        // Profil vertical : faible au sol, maximum vers 60 % de la hauteur,
                        // s'éteint sous le plafond (inversion ou base des nuages).
                        float zs = SimMath.Clamp((p.Y - th.Base) / MathF.Max(th.Ceiling - th.Base, 1f), 0f, 1f);
                        float prof = (0.35f + MathF.Pow(zs, 0.4f)) * (1f - 0.85f * MathF.Pow(zs, 3f));
                        if (humid && zs > 0.85f) prof *= 1.2f;  // « aspiration » sous le cumulus
                        float ends = SimMath.Smoothstep(th.Bottom, th.Bottom + 60f, p.Y) * (1f - SimMath.Smoothstep(th.Top - 40f, th.Top + 30f, p.Y));
                        // Cœur ascendant + anneau descendant autour (l'air redescend).
                        float core = 1.1f * MathF.Exp(-2f * rr * rr);
                        float ring = 0.22f * MathF.Exp(-MathF.Pow((rr - 1.6f) / 0.5f, 2f));
                        w += th.Strength * prof * ends * (core - ring);
                        edge = MathF.Max(edge, MathF.Exp(-MathF.Pow((rr - 1f) / 0.35f, 2f)) * ends);
                    }
                }
            }
            return new Vector2(w, edge);
        }
    }
}
