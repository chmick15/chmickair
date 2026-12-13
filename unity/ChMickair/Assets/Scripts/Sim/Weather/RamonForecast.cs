using System;
using System.Numerics;

// Conseil de Ramón (v28) : la vraie météo du jour, lue dans le modèle et non écrite à l'avance. Il donne le vent au
// décollage de la Crête du Lac (direction et force), la force et le plafond des thermiques, et le meilleur décollage
// libre du moment, avec la raison. Purement informatif : ne modifie ni la simulation ni l'inventaire.
namespace ChMickair.Sim
{
    public sealed class RamonForecast
    {
        /// <summary>Décollage où se tient Ramón : son vent est celui du site (même calcul que le bulletin).</summary>
        public const string RamonSite = "deco_crete_lac";

        public Vector2 Wind;             // vent au décollage de la Crête du Lac (m/s ; vers où il souffle)
        public bool Calm;                // vent trop faible pour donner une direction (< 0,3 m/s)
        public float ThermalMaxMs;       // force des thermiques au meilleur moment du préréglage (m/s)
        public bool NoThermals;          // pas de thermique aujourd'hui
        public float CeilingM;           // plafond des thermiques à l'heure du conseil (m)
        public string BestSiteId = "";   // "" : aucun décollage libre praticable en ce moment
        public string ReasonKey = "";    // raison du choix (clé SITE_WHY_…)
        public float BestScore;

        /// <summary>Compose le conseil à l'heure courante de la météo. Le meilleur site est le décollage libre praticable
        /// (LaunchSite, vent au sol du site) qui cumule le plus : vent de face (il remonte la pente), thermiques de sa
        /// face au soleil, brise de lac l'après-midi, air doux le matin sur une pente douce.</summary>
        public static RamonForecast Compose(Weather w, RegionData region)
        {
            var f = new RamonForecast();
            var crest = region.Poi(RamonSite);
            if (crest != null)
            {
                var v = WeatherBulletin.SiteWind(w, region, crest);
                f.Wind = new Vector2(v.X, v.Z);
            }
            f.Calm = f.Wind.Length() < 0.3f;
            f.ThermalMaxMs = w.Preset.ThermalMs;
            f.NoThermals = w.Preset.ThermalMs < 0.3f;
            f.CeilingM = w.ConvectionTop();

            float day = w.Diurnal();
            float hour = w.Hour();
            float best = float.NegativeInfinity;
            foreach (var poi in region.PoisOfType("takeoff"))
            {
                if (poi.Secret) continue;
                var site = w.Site(poi.Id);
                if (site == null) continue;
                Vector3 wind = WeatherBulletin.SiteWind(w, region, poi);
                var verdict = LaunchSite.Evaluate(region.Hf, null, region.LakeLevel,
                                                  new Vector3(poi.X, region.Hf.HeightAt(poi.X, poi.Z), poi.Z), wind, out float heading);
                if (verdict != LaunchVerdict.Ok) continue;

                // Face de départ : la ligne de plus grande pente (fwd = (sin h, −cos h)) ; vent de face = il la remonte.
                var face = new Vector2(MathF.Sin(heading), -MathF.Cos(heading));
                var w2 = new Vector2(wind.X, wind.Z);
                float head = w2.Length() >= 1.5f ? MathF.Max(-Vector2.Dot(face, w2), 0f) : 0f;
                float sun = 0.6f * site.ThermalMul * w.Preset.ThermalMs * day;
                float lake = 0.6f * site.LakeBreezeMs * day;
                float gentle = site.MorningCalm > 0f && hour < 11f ? 1.5f : 0f;
                float score = head + sun + lake + gentle;
                if (score > best)
                {
                    float top = MathF.Max(MathF.Max(head, sun), MathF.Max(lake, gentle));
                    string reason = top < 0.5f ? "SITE_WHY_CALM"
                        : top == head ? "SITE_WHY_HEAD"
                        : top == sun ? "SITE_WHY_SUN"
                        : top == lake ? "SITE_WHY_LAKE"
                        : "SITE_WHY_GENTLE";
                    best = score;
                    f.BestSiteId = poi.Id;
                    f.ReasonKey = reason;
                    f.BestScore = score;
                }
            }
            return f;
        }
    }
}
