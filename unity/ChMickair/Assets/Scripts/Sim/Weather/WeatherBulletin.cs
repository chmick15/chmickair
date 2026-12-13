using System;
using System.Collections.Generic;
using System.Numerics;

// Bulletin de prévisions « comme un briefing pilote » : situation, vent par
// tranche d'altitude, brise, thermiques, plafond, nuages, turbulence, risques,
// et décollages conseillés pour la journée.
// Partie PURE seulement : on renvoie des clés de traduction et des valeurs ;
// la mise en page (texte riche, couleurs, traduction) revient à l'UI Unity.
namespace ChMickair.Sim
{
    /// <summary>Vent à une altitude du bulletin.</summary>
    public struct BulletinWind
    {
        public float AltitudeM;   // 3000, 2000, 1000 ; NaN pour la ligne « au sol »
        public int DirIndex;      // -1 = calme (clé BULLETIN_CALM), sinon 0..7 (N, NE, E…)
        public int Kmh;
        /// <summary>Rafales (km/h) : vitesse maximale relevée par la simulation autour des décollages à cette hauteur
        /// (v32). Jamais inférieure à Kmh.</summary>
        public int GustKmh;
    }

    public sealed class BulletinReport
    {
        public string RegionName = "";
        public int HourH, Minute;                 // heure simulée (HH:MM)
        public string SummaryKey = "";            // résumé du préréglage (WX_…_SUMMARY)
        public List<BulletinWind> Winds = new List<BulletinWind>();  // 3000, 2000, 1000 m
        public BulletinWind Ground;               // ligne BULLETIN_GROUND (vent à 10 m du préréglage)
        public int? BreezeKmh;                    // BULLETIN_BREEZE % valeur, si brise > 0,5 m/s
        public bool NoThermals;                   // BULLETIN_NO_THERMALS
        public float ThermalMs;                   // BULLETIN_THERMALS % [m/s, plafond]
        public int ConvectionTopM;
        public bool Humid;                        // true : BULLETIN_CLOUDS % base ; false : BULLETIN_BLUE
        public int CloudBaseM;
        public string TurbulenceKey = "";         // BULLETIN_TURB_LOW | _MOD | _STRONG
        public List<string> RiskKeys = new List<string>();      // BULLETIN_RISK_…
        /// <summary>Vol déconseillé (fœhn) : clé BULLETIN_NO_FLIGHT_FOEHN, sinon vide. Dans ce cas aucun décollage n'est conseillé.</summary>
        public string NoFlightKey = "";
        /// <summary>Décollages conseillés : identifiants de lieux (Poi.Id, à traduire à l'affichage) ; vide → BULLETIN_NONE.</summary>
        public List<string> Takeoffs = new List<string>();
    }

    public static class WeatherBulletin
    {
        /// <summary>Contenu du bulletin (utilisé par la fenêtre ET par l'onglet Météo du menu).</summary>
        public static BulletinReport Compose(Weather weather, RegionData region)
        {
            var p = weather.Preset;
            float hr = weather.Hour();
            var r = new BulletinReport
            {
                RegionName = region.Name,
                HourH = (int)hr,
                Minute = (int)((hr % 1f) * 60f),
                SummaryKey = p.SummaryKey,
            };
            foreach (float alt in new[] { 3000f, 2000f, 1000f })
            {
                Vector2 wv = weather.FreeWind(alt);
                int kmh = RoundI(wv.Length() * 3.6f);
                r.Winds.Add(new BulletinWind { AltitudeM = alt, DirIndex = DirIndex(wv), Kmh = kmh, GustKmh = GustKmh(weather, region, alt, false, kmh) });
            }
            int groundKmh = RoundI(p.WindKmhGround);
            r.Ground = new BulletinWind
            {
                AltitudeM = float.NaN, DirIndex = DirIndex(weather.FreeWind(600f)), Kmh = groundKmh,
                GustKmh = GustKmh(weather, region, GroundSampleM, true, groundKmh),
            };
            if (p.ValleyBreezeMs > 0.5f) r.BreezeKmh = RoundI(p.ValleyBreezeMs * 3.6f);
            r.NoThermals = p.ThermalMs < 0.3f;
            r.ThermalMs = p.ThermalMs;
            r.ConvectionTopM = RoundI(weather.ConvectionTop());
            r.Humid = p.Humid;
            r.CloudBaseM = RoundI(p.CloudBaseM);
            r.TurbulenceKey = p.Turbulence < 0.9f ? "BULLETIN_TURB_LOW" : (p.Turbulence < 1.5f ? "BULLETIN_TURB_MOD" : "BULLETIN_TURB_STRONG");
            if (p.Foehn)
            {
                r.RiskKeys.Add("BULLETIN_RISK_FOEHN");
                r.NoFlightKey = "BULLETIN_NO_FLIGHT_FOEHN";
            }
            if (p.Overdevelop > 0.2f) r.RiskKeys.Add("BULLETIN_RISK_OVERDEV");
            if (p.WindKmh3000 > 25f) r.RiskKeys.Add("BULLETIN_RISK_WIND");
            r.Takeoffs = r.NoFlightKey.Length > 0 ? new List<string>() : RecommendedTakeoffs(weather, region);
            return r;
        }

        /// <summary>Hauteur (m au-dessus du relief) du vent « au sol » du bulletin : celle de la ligne « Au sol » (10 m).</summary>
        public const float GroundSampleM = 10f;
        // Points d'échantillonnage autour de chaque décollage (m) : le centre et quatre points à 150 m.
        static readonly (float dx, float dz)[] GustOffsets = { (0f, 0f), (150f, 0f), (-150f, 0f), (0f, 150f), (0f, -150f) };

        /// <summary>Rafales d'une ligne du bulletin (v32) : vent moyen de la ligne, plus la plus forte excursion de turbulence
        /// que la simulation donne autour des décollages non secrets, à l'altitude `altitudeM` (ou à 10 m du relief si
        /// `ground`), à l'instant courant. L'excursion est la différence de vitesse horizontale entre l'air turbulent et le
        /// même air sans turbulence (TurbulenceScale = 0) au même point : les brises et le relief ne s'ajoutent pas à la
        /// rafale. Jamais inférieure à `meanKmh` ; sans décollage : `meanKmh`.</summary>
        public static int GustKmh(Weather weather, RegionData region, float altitudeM, bool ground, int meanKmh)
        {
            float excessMs = 0f;
            float saved = weather.TurbulenceScale;
            foreach (var poi in region.PoisOfType("takeoff"))
            {
                if (poi.Secret) continue;
                foreach (var (dx, dz) in GustOffsets)
                {
                    float x = poi.X + dx, z = poi.Z + dz;
                    float y = ground ? region.Hf.HeightAt(x, z) + GroundSampleM : altitudeM;
                    var p = new Vector3(x, y, z);
                    Vector3 smooth;
                    try
                    {
                        weather.TurbulenceScale = 0f;
                        smooth = weather.WindAt(p);
                    }
                    finally { weather.TurbulenceScale = saved; }
                    var turb = weather.WindAt(p);
                    float e = new Vector2(turb.X, turb.Z).Length() - new Vector2(smooth.X, smooth.Z).Length();
                    if (e > excessMs) excessMs = e;
                }
            }
            return meanKmh + RoundI(excessMs * 3.6f);
        }

        /// <summary>Vent « au sol » d'un décollage : celui de la simulation à hauteur de pilote (LaunchSite.SiteWindHeightM),
        /// brises du point compris. Vecteur horizontal (x, 0, z) en m/s, repère de la simulation.</summary>
        public static Vector3 SiteWind(Weather weather, RegionData region, Poi poi)
        {
            float y = region.Hf.HeightAt(poi.X, poi.Z) + LaunchSite.SiteWindHeightM;
            var v = weather.WindAt(new Vector3(poi.X, y, poi.Z));
            return new Vector3(v.X, 0f, v.Z);
        }

        /// <summary>Décollages conseillés (identifiants) : ceux dont le verdict de LaunchSite est « décollable » avec le vent
        /// AU SOL du site (SiteWind), pas le vent libre en altitude. Entre eux : face au vent quand il souffle (≥ 1,5 m/s),
        /// sinon face au soleil de l'après-midi. Au plus deux ; liste vide si aucun ne convient (→ BULLETIN_NONE).</summary>
        public static List<string> RecommendedTakeoffs(Weather weather, RegionData region)
        {
            const float strongMs = 1.5f;
            var scored = new List<(float score, string id)>();
            Vector3 sun = weather.SunDirection();
            foreach (var poi in region.PoisOfType("takeoff"))
            {
                if (poi.Secret) continue;
                Vector3 wind = SiteWind(weather, region, poi);
                var verdict = LaunchSite.Evaluate(region.Hf, null, region.LakeLevel, new Vector3(poi.X, region.Hf.HeightAt(poi.X, poi.Z), poi.Z),
                                                  wind, out float heading);
                if (verdict != LaunchVerdict.Ok) continue;
                var face = new Vector2(MathF.Sin(heading), -MathF.Cos(heading));   // direction de départ (vers l'aval de la pente)
                var w2 = new Vector2(wind.X, wind.Z);
                float score = w2.Length() >= strongMs
                    ? -Vector2.Dot(face, Vector2.Normalize(w2))   // vent de face = il remonte la pente
                    : Vector2.Dot(face, SimMath.SafeNormalize(new Vector2(sun.X, sun.Z)));
                scored.Add((score, poi.Id));
            }
            // Tri stable par score décroissant.
            var order = new List<int>();
            for (int i = 0; i < scored.Count; i++) order.Add(i);
            order.Sort((a, b) => scored[a].score != scored[b].score ? scored[b].score.CompareTo(scored[a].score) : a.CompareTo(b));
            var output = new List<string>();
            for (int k = 0; k < Math.Min(2, order.Count); k++)
            {
                var s = scored[order[k]];
                if (s.score > 0f) output.Add(s.id);
            }
            return output;
        }

        /// <summary>Secteur d'où VIENT le vent (convention météo) : 0 = N, 1 = NE … 7 = NO ;
        /// -1 si le vent est trop faible (clé BULLETIN_CALM).</summary>
        public static int DirIndex(Vector2 toward)
        {
            if (toward.Length() < 0.3f) return -1;
            Vector2 from = -toward;
            float deg = MathF.Atan2(from.X, -from.Y) * SimMath.Rad2Deg;
            deg = ((deg % 360f) + 360f) % 360f;
            return RoundI(deg / 45f) % 8;
        }

        static readonly string[] DirsLatin = { "N", "NE", "E", "SE", "S", "SO", "O", "NO" };   // fr, es
        static readonly string[] DirsEn = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        /// <summary>Abréviation du secteur selon la langue (fr/es : SO, O, NO ; en : SW, W, NW).</summary>
        public static string DirAbbrev(int dirIndex, string locale)
        {
            if (dirIndex < 0) return "";
            bool latin = locale != null && (locale.StartsWith("fr", StringComparison.Ordinal) || locale.StartsWith("es", StringComparison.Ordinal));
            return (latin ? DirsLatin : DirsEn)[dirIndex % 8];
        }

        // roundi de Godot : arrondi « loin de zéro » pour les demis.
        static int RoundI(float v) => (int)MathF.Round(v, MidpointRounding.AwayFromZero);
    }
}
