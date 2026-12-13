using System;
using System.Collections.Generic;
using System.Numerics;

// L'aérologie de la région : le vent et les mouvements verticaux de l'air en
// tout point, à tout instant. Remplace l'air calme du Jalon 2.
//
// Le vent en un point est la somme de :
//   1. le vent météo, avec son GRADIENT près du sol (loi logarithmique) et
//      sa rotation avec l'altitude (cisaillement) ;
//   2. la BRISE DE VALLÉE (l'après-midi, l'air remonte les vallées) ;
//   3. la BRISE DE PENTE (l'air chauffé remonte les versants ensoleillés) ;
//   4. l'effet de relief : le vent qui bute sur une pente monte (PORTANCE
//      DYNAMIQUE), il descend et tourbillonne derrière (SOUS LE VENT) ;
//   5. l'effet VENTURI : le vent accélère dans les cols et les resserrements ;
//   6. les THERMIQUES (ThermalField.cs) et la descendance générale autour ;
//   7. le FŒHN (préréglage) : rabattant violent sous le vent des crêtes ;
//   8. la TURBULENCE et les RAFALES : un bruit 3D figé, emporté par le vent
//      (hypothèse de Taylor), plus fort près du sol, sous le vent, au bord des
//      thermiques.
// Tout est déterministe : même (préréglage, graine, temps) → même air.
namespace ChMickair.Sim
{
    /// <summary>Cumulus visible (lié à un thermique qui a atteint la base).</summary>
    public struct Cloud
    {
        public float X, Z, Base, Radius, Thickness, Alpha;
        public int Id;
    }

    /// <summary>Nuage lenticulaire (fœhn) : lentille immobile au-dessus du relief.</summary>
    public struct Lenticular
    {
        public float X, Z, Base, Radius, Yaw;
    }

    public class Weather : Atmosphere
    {
        public const float Z0 = 0.3f;              // Rugosité du sol (m) : prairies, buissons
        public const float BreezeGrid = 400f;

        public readonly RegionData Region;
        public readonly WeatherPreset Preset;
        public readonly ThermalField Thermals;
        /// <summary>Microclimat des décollages libres (v28) : un caractère par site, dérivé de la graine et du préréglage.</summary>
        public readonly List<SiteClimate> Sites;
        public readonly int Seed;
        /// <summary>Temps écoulé depuis le début de la journée simulée (s). En double :
        /// la somme de pas de 1/120 s sur des heures perdrait trop de précision en float.</summary>
        public double TimeS = 0.0;
        /// <summary>Accélération de l'horloge de la journée (v29 : 0 = figée, 1 = réelle, 10, 30, 60). Réglée par les options.</summary>
        public float DaySpeed = 1f;
        public bool Dynamic = true;                // La journée évolue (sinon : heure figée)
        /// <summary>Secondes d'horloge écoulées depuis l'heure de départ (× DaySpeed). Séparée de TimeS : changer la vitesse
        /// ne fait pas sauter l'heure, et l'heure ne dépend plus du temps de l'air (v29).</summary>
        double _clockS = 0.0;
        public float TurbulenceScale = 1f;         // Mode accessible : turbulence réduite

        readonly SimplexNoise _noiseU, _noiseV, _noiseW, _gust;
        float[] _breezeH = Array.Empty<float>();   // Relief lissé (échelle des vallées)
        int _breezeN;
        double _lastUpdate = double.NegativeInfinity;

        public Weather(RegionData region, WeatherPreset preset, int seed = 1)
        {
            Region = region;
            Preset = preset;
            Seed = seed;
            _noiseU = new SimplexNoise(seed + 101);
            _noiseV = new SimplexNoise(seed + 202);
            _noiseW = new SimplexNoise(seed + 303);
            foreach (var nz in new[] { _noiseU, _noiseV, _noiseW })
            {
                nz.Frequency = 1f / 35f;
                nz.Octaves = 2;
            }
            _gust = new SimplexNoise(seed + 404) { Frequency = 1f / 400f };  // 5 octaves (défaut de FastNoiseLite)
            BuildBreezeTerrain();
            Sites = SiteClimate.Build(region, preset, seed);
            Thermals = new ThermalField(region, seed);
            Update(0.0);
        }

        /// <summary>Construit la météo à partir des réglages joueur (cf. settings.gd / game.gd) :
        /// presetIndex = index dans WeatherPreset.All() (1 = journée de cross par défaut),
        /// hour ≤ 0 = heure du préréglage, accessibleFlight → turbulence ×0,4.</summary>
        public static Weather FromSettings(RegionData region, int presetIndex, float hour, bool dynamic, int seed, bool accessibleFlight)
        {
            var presets = WeatherPreset.All();
            var preset = presets[SimMath.Clamp(presetIndex, 0, presets.Count - 1)];
            if (hour > 0f) preset.StartHour = hour;
            return new Weather(region, preset, seed)
            {
                Dynamic = dynamic,
                TurbulenceScale = accessibleFlight ? 0.4f : 1f,
            };
        }

        // --- Horloge de la journée ----------------------------------------------------------

        /// <summary>Heure du jour (5 h à 21 h ; la journée reprend à 5 h le lendemain, voir WorldClock).</summary>
        public float Hour()
        {
            float h = Preset.StartHour + (Dynamic ? (float)(_clockS / 3600.0) : 0f);
            return WorldClock.Wrap(h);
        }

        /// <summary>Numéro du jour simulé (0 au départ ; +1 à chaque passage à 21 h).</summary>
        public int DayIndex() => WorldClock.DayIndex(Preset.StartHour + (Dynamic ? _clockS / 3600.0 : 0.0));

        /// <summary>Fixe l'heure de départ de la journée (reprise d'une sauvegarde, réglage de l'heure) : l'horloge repart de là.</summary>
        public void SetClockHour(float hour)
        {
            Preset.StartHour = WorldClock.Wrap(hour);
            _clockS = 0.0;
        }

        /// <summary>Direction du soleil (vecteur unitaire vers le soleil) selon l'heure :
        /// lever à l'est, plein sud à 13 h (heure d'été), coucher à l'ouest.</summary>
        public Vector3 SunDirection()
        {
            float hr = Hour();
            float az = (90f + (hr - 6f) / 14f * 180f) * SimMath.Deg2Rad;  // 90° = est … 270° = ouest
            float elev = MathF.Max(62f * MathF.Sin(MathF.PI * SimMath.Clamp((hr - 6f) / 14f, 0f, 1f)), 1f) * SimMath.Deg2Rad;
            // Repère : x = est, −z = nord.
            return Vector3.Normalize(new Vector3(MathF.Sin(az) * MathF.Cos(elev), MathF.Sin(elev), -MathF.Cos(az) * MathF.Cos(elev)));
        }

        /// <summary>Facteur diurne de la convection : rien le matin tôt, maximum 13 h-16 h.</summary>
        public float Diurnal() => DiurnalAt(Hour());

        /// <summary>Facteur diurne à l'heure hr (même courbe que Diurnal, pour un calcul à une autre heure, v28).</summary>
        public static float DiurnalAt(float hr) => SimMath.Smoothstep(9f, 13f, hr) * (1f - SimMath.Smoothstep(16.5f, 19.5f, hr));

        public float ThermalStrengthNow() => Preset.ThermalMs * Diurnal();

        /// <summary>Sommet de la convection : base des cumulus (ou inversion si « thermiques
        /// bleus »). Elle monte au fil de la journée (l'air se réchauffe).</summary>
        public float ConvectionTop()
        {
            float hr = Hour();
            return Preset.CloudBaseM - 600f * (1f - SimMath.Smoothstep(10f, 15f, hr));
        }

        /// <summary>Avance la journée (appelé au pas fixe de SimClock) ; thermiques recalculés toutes les 0,5 s.</summary>
        public void Step(float dt)
        {
            TimeS += dt;
            if (Dynamic) _clockS += dt * DaySpeed;
            if (TimeS - _lastUpdate >= 0.5) Update(TimeS);
        }

        public void Update(double t)
        {
            TimeS = t;
            _lastUpdate = t;
            Thermals.Update(t, this);
        }

        // --- Le vent en un point ------------------------------------------------------------

        public float GroundHeight(float x, float z) => Region.GroundAt(x, z);

        /// <summary>Vent « libre » (sans effet de relief) à l'altitude h : vecteur (x, z) en m/s.</summary>
        public Vector2 FreeWind(float h)
        {
            float u3000 = Preset.WindKmh3000 / 3.6f;
            float uBl = SimMath.Lerp(Preset.WindKmhGround / 3.6f * 1.6f, u3000, SimMath.Clamp((h - 1200f) / 1800f, 0f, 1f));
            float dir = (Preset.WindDirDeg + Preset.VeerDegPerKm * (h - 1000f) / 1000f) * SimMath.Deg2Rad;
            // Le vent VIENT de dir : il souffle vers dir + 180°.
            return new Vector2(-MathF.Sin(dir), MathF.Cos(dir)) * uBl;
        }

        /// <summary>Vent météo + gradient logarithmique près du sol.</summary>
        Vector2 GradientWind(float y, float agl)
        {
            Vector2 free = FreeWind(y);
            float u10 = Preset.WindKmhGround / 3.6f;
            float near = u10 * MathF.Log(MathF.Max(agl, Z0 * 1.5f) / Z0) / MathF.Log(10f / Z0);
            return free.Length() > 0.01f ? free * MathF.Min(near / MathF.Max(free.Length(), 0.01f), 1f) : Vector2.Zero;
        }

        Vector2 ValleyBreeze(float x, float z, float agl, float gH) => ValleyBreezeAt(x, z, agl, gH, Diurnal());

        Vector2 ValleyBreezeAt(float x, float z, float agl, float gH, float day)
            => BreezeGradient(x, z) * Preset.ValleyBreezeMs * day * (1f - SimMath.Smoothstep(300f, 800f, agl)) * (1f - SimMath.Smoothstep(1400f, 2000f, gH));

        /// <summary>Écoulement horizontal (sans thermiques ni turbulence) : vent météo +
        /// gradient + brises + Venturi. Sert aussi à faire dériver les colonnes.</summary>
        public Vector2 HorizontalFlow(Vector3 p)
        {
            float gH = GroundHeight(p.X, p.Z);
            float agl = MathF.Max(p.Y - gH, 0.5f);
            Vector2 horiz = GradientWind(p.Y, agl);
            horiz += ValleyBreeze(p.X, p.Z, agl, gH);
            horiz = SiteAdjust(p, horiz, agl);
            return horiz * Venturi(p, horiz, gH);
        }

        /// <summary>Vent au point p (le temps vient de TimeS : l'argument est ignoré, comme dans Godot).</summary>
        public Vector3 WindAt(Vector3 p) => WindAt(p, 0f);

        public override Vector3 WindAt(Vector3 p, float timeS)
        {
            float gH = GroundHeight(p.X, p.Z);
            float agl = MathF.Max(p.Y - gH, 0.5f);
            // 1. Vent météo + gradient près du sol.
            Vector2 horiz = GradientWind(p.Y, agl);
            // 2. Brise de vallée : l'air remonte la pente générale du relief, sous les crêtes.
            float day = Diurnal();
            horiz += ValleyBreeze(p.X, p.Z, agl, gH);
            // 2 bis. Microclimat du décollage voisin (v28) : vent renforcé ou adouci, brise de lac.
            horiz = SiteAdjustAt(p, horiz, agl, Hour(), day);
            // 3. Brise de pente : versants ensoleillés, quelques dizaines de mètres.
            Vector2 grad = LocalGradient(p.X, p.Z);
            Vector3 sun = SunDirection();
            Vector3 normal = Vector3.Normalize(new Vector3(-grad.X, 1f, -grad.Y));
            float heat = MathF.Max(Vector3.Dot(normal, sun), 0f) * day;
            Vector2 slopeFlow = grad.Length() > 0.05f ? Vector2.Normalize(grad) * 1.2f * heat * MathF.Exp(-agl / 60f) : Vector2.Zero;
            horiz += slopeFlow;
            // 5. Venturi : resserrement perpendiculaire au vent.
            horiz *= Venturi(p, horiz, gH);
            // 4. Relief : portance dynamique au vent, rabattant sous le vent.
            float intoSlope = Vector2.Dot(horiz, grad);  // > 0 : le vent remonte la pente
            float ridgeDecay = MathF.Exp(-agl / Preset.RidgeDecayM);
            float w = 0.7f * intoSlope * ridgeDecay;
            float lee = 0f;
            if (intoSlope < 0f)
            {
                lee = SimMath.Clamp(-intoSlope / 3f, 0f, 1f) * MathF.Exp(-agl / 300f);
                if (Preset.Foehn) w *= 2.2f;  // le fœhn plonge dans les vallées
            }
            w += slopeFlow.Length() * grad.Length() * 0.8f;  // l'air qui remonte la pente monte aussi
            // 6. Thermiques (chaque colonne dérive avec l'air qu'elle traverse)
            //    + descendance compensatoire entre eux.
            Vector2 th = Thermals.VerticalAt(p, Preset.Humid);
            w += th.X;
            if (agl > 30f && p.Y < ConvectionTop()) w -= 0.12f * ThermalStrengthNow();
            // 8. Turbulence et rafales (bruit figé emporté par le vent).
            float speed = horiz.Length();
            float sigma = Preset.Turbulence * TurbulenceScale * (0.10f + 0.08f * speed * MathF.Exp(-agl / 300f) + 1.2f * lee + 0.4f * th.Y);
            if (Preset.Foehn) sigma *= 1.6f;
            float ts = (float)TimeS;
            Vector3 q = p - new Vector3(horiz.X, 0f, horiz.Y) * ts;
            Vector3 turb = new Vector3(_noiseU.GetNoise3D(q.X, q.Y, q.Z), 0.6f * _noiseW.GetNoise3D(q.X, q.Y, q.Z), _noiseV.GetNoise3D(q.X, q.Y, q.Z)) * sigma * 1.8f;
            float gust = 1f + 0.15f * Preset.Turbulence * TurbulenceScale * _gust.GetNoise2D(q.X, q.Z);
            return new Vector3(horiz.X * gust, w, horiz.Y * gust) + turb;
        }

        /// <summary>Pente locale (dh/dx, dh/dz) par différences centrées sur ±40 m.</summary>
        public Vector2 LocalGradient(float x, float z)
        {
            const float e = 40f;
            var hf = Region.Hf;
            if (!hf.Contains(x, z, e)) return Vector2.Zero;
            return new Vector2(hf.HeightAt(x + e, z) - hf.HeightAt(x - e, z), hf.HeightAt(x, z + e) - hf.HeightAt(x, z - e)) / (2f * e);
        }

        // --- Microclimat des décollages (v28) ---------------------------------------------------------

        /// <summary>Le site de décollage `id` (microclimat), ou null.</summary>
        public SiteClimate Site(string id) => Sites.Find(s => s.Id == id);

        /// <summary>Vent horizontal modifié par les sites voisins : additif et continu (chaque site pèse selon son fondu).</summary>
        Vector2 SiteAdjust(Vector3 p, Vector2 horiz, float agl) => SiteAdjustAt(p, horiz, agl, Hour(), Diurnal());

        Vector2 SiteAdjustAt(Vector3 p, Vector2 horiz, float agl, float hour, float day)
        {
            Vector2 outV = horiz;
            foreach (var s in Sites)
            {
                float w = s.Weight(p.X, p.Z);
                if (w <= 0f) continue;
                outV += w * (horiz * (s.WindMul(agl, hour) - 1f) + s.LakeBreeze(agl, day));
            }
            return outV;
        }

        /// <summary>Facteur de force des thermiques au point (x, z) : au soleil > 1, faces nord < 1 (v28).</summary>
        public float SiteThermalMul(float x, float z)
        {
            float m = 1f;
            foreach (var s in Sites) m += s.Weight(x, z) * (s.ThermalMul - 1f);
            return SimMath.Clamp(m, 0.5f, 1.5f);
        }

        /// <summary>Écoulement moyen à hauteur de pilote (2 m) au point (x, z), à l'heure `hour` : vent météo, brise de
        /// vallée, microclimat du site, venturi. Sans turbulence ni thermiques : le caractère du site, pas une mesure.</summary>
        public Vector2 SiteMeanWind(float x, float z, float hour)
        {
            float gH = GroundHeight(x, z);
            float agl = LaunchSite.SiteWindHeightM;
            float h = gH + agl;
            float day = DiurnalAt(hour);
            var p = new Vector3(x, h, z);
            Vector2 horiz = GradientWind(h, agl);
            horiz += ValleyBreezeAt(x, z, agl, gH, day);
            horiz = SiteAdjustAt(p, horiz, agl, hour, day);
            return horiz * Venturi(p, horiz, gH);
        }

        /// <summary>Facteur d'accélération Venturi (1 = aucun) : murs de part et d'autre du vent.</summary>
        public float Venturi(Vector3 p, Vector2 horiz, float gH)
        {
            if (horiz.Length() < 1f) return 1f;
            Vector2 side = Vector2.Normalize(new Vector2(-horiz.Y, horiz.X)) * 700f;
            float hl = GroundHeight(p.X + side.X, p.Z + side.Y);
            float hr = GroundHeight(p.X - side.X, p.Z - side.Y);
            float walls = MathF.Min(hl, hr) - gH;
            if (walls <= 50f || p.Y > MathF.Min(hl, hr) + 100f) return 1f;
            return 1f + 0.6f * SimMath.Clamp(walls / 500f, 0f, 1f);
        }

        // --- Relief lissé pour la brise de vallée -----------------------------------------------

        void BuildBreezeTerrain()
        {
            var hf = Region.Hf;
            _breezeN = (int)(hf.SizeM / BreezeGrid) + 1;
            int n = _breezeN;
            var raw = new float[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    raw[j * n + i] = hf.HeightAt(hf.OriginX + i * BreezeGrid, hf.OriginZ + j * BreezeGrid);
            // Moyenne glissante sur ~2 km : on ne garde que la forme des vallées.
            _breezeH = new float[raw.Length];
            const int r = 2;
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    float s = 0f;
                    int c = 0;
                    for (int dj = -r; dj <= r; dj++)
                    {
                        for (int di = -r; di <= r; di++)
                        {
                            int ii = SimMath.Clamp(i + di, 0, n - 1);
                            int jj = SimMath.Clamp(j + dj, 0, n - 1);
                            s += raw[jj * n + ii];
                            c++;
                        }
                    }
                    _breezeH[j * n + i] = s / c;
                }
            }
        }

        float BreezeHeight(float x, float z)
        {
            int n = _breezeN;
            float fx = SimMath.Clamp((x - Region.Hf.OriginX) / BreezeGrid, 0f, n - 1.001f);
            float fz = SimMath.Clamp((z - Region.Hf.OriginZ) / BreezeGrid, 0f, n - 1.001f);
            int i = (int)fx, j = (int)fz;
            float u = fx - i, v = fz - j;
            return SimMath.Lerp(SimMath.Lerp(_breezeH[j * n + i], _breezeH[j * n + i + 1], u),
                SimMath.Lerp(_breezeH[(j + 1) * n + i], _breezeH[(j + 1) * n + i + 1], u), v);
        }

        /// <summary>Direction de remontée du relief à l'échelle des vallées (unitaire).</summary>
        public Vector2 BreezeGradient(float x, float z)
        {
            const float e = BreezeGrid;
            var g = new Vector2(BreezeHeight(x + e, z) - BreezeHeight(x - e, z), BreezeHeight(x, z + e) - BreezeHeight(x, z - e));
            return g.Length() > 1f ? Vector2.Normalize(g) : Vector2.Zero;
        }

        // --- Nuages ---------------------------------------------------------------------------

        /// <summary>Cumulus visibles. Liés aux thermiques qui ont atteint la base ; ils
        /// grossissent puis se dissipent quelques minutes après la coupure du thermique.</summary>
        public List<Cloud> Clouds()
        {
            var output = new List<Cloud>();
            if (!Preset.Humid) return output;
            float bas = ConvectionTop();
            float late = SimMath.Smoothstep(15f, 18f, Hour()) * Preset.Overdevelop;
            foreach (var th in Thermals.Active)
            {
                float age = th.CloudAge;
                if (age < 0f) continue;
                float endAge = th.EndAge;
                float grow = SimMath.Clamp(age / 240f, 0f, 1f);
                float fade = endAge > 0f ? 1f - SimMath.Clamp(endAge / 360f, 0f, 1f) : 1f;
                if (fade <= 0f) continue;
                Vector2 c = ThermalField.CenterAt(th, bas);
                if (endAge > 0f) c += FreeWind(bas) * endAge;  // nuage orphelin : il part avec le vent
                float radius = (220f + 110f * th.Strength) * (0.4f + 0.6f * grow) * (0.6f + 0.4f * fade);
                output.Add(new Cloud
                {
                    X = c.X, Z = c.Y, Base = bas, Radius = radius,
                    Thickness = radius * (0.8f + 1.5f * late) * grow, Alpha = grow * fade, Id = th.Id,
                });
            }
            return output;
        }

        /// <summary>Nuages lenticulaires (fœhn) : lentilles immobiles au-dessus du relief, sous le vent.</summary>
        public List<Lenticular> Lenticulars()
        {
            var output = new List<Lenticular>();
            if (!Preset.Foehn) return output;
            var rng = new Rng((ulong)((long)Seed + 9));
            float dir = Preset.WindDirDeg * SimMath.Deg2Rad;
            var down = new Vector2(-MathF.Sin(dir), MathF.Cos(dir));
            for (int k = 0; k < 5; k++)
            {
                float cx = rng.RandfRange(-8000f, 8000f);
                float cz = rng.RandfRange(-8000f, 8000f);
                Vector2 c = new Vector2(cx, cz) + down * 3000f;
                float b = rng.RandfRange(4200f, 5200f);
                float rad = rng.RandfRange(1500f, 3000f);
                output.Add(new Lenticular { X = c.X, Z = c.Y, Base = b, Radius = rad, Yaw = dir });
            }
            return output;
        }
    }
}
