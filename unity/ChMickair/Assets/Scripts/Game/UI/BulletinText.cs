using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChMickair.Sim;

// Mise en forme du bulletin (TextMesh Pro, balises <b> et <color>) à partir du contenu pur
// fourni par la simulation (WeatherBulletin.Compose). Même texte que game/src/ui/weather_bulletin.gd.
// Titres de section en or, vitesses du vent en chasse fixe : les colonnes restent alignées.
// Lot UI-2 : SiteLines donne le verdict de chaque décollage pour les cartes du bulletin (T) ; Build reste le texte brut
// utilisé par le menu Météo (MainMenu.Weather).
namespace ChMickair.Game.UI
{
    /// <summary>Verdict d'un décollage pour le bulletin : 0 conseillé, 1 praticable, 2 déconseillé (raison : ReasonKey).</summary>
    public sealed class SiteLine
    {
        public string Name = "";
        public int State;
        public string ReasonKey = "";
    }

    public static class BulletinText
    {
        // Couleurs de la charte (BrandPalette) : titre or, risques en alerte.
        static readonly string HeadOpen = "<color=" + ChMickair.Sim.Hud.BrandPalette.ToHex(ChMickair.Sim.Hud.BrandPalette.Gold) + "><b>";
        static readonly string RiskOpen = "<color=" + ChMickair.Sim.Hud.BrandPalette.ToHex(ChMickair.Sim.Hud.BrandPalette.Alert) + "><b>";
        const string HeadClose = "</b></color>";

        static string Head(string s) => HeadOpen + s + HeadClose;

        public static string Build(Weather weather, RegionData region)
        {
            BulletinReport r = WeatherBulletin.Compose(weather, region);
            var sb = new StringBuilder(1024);
            sb.Append("<b>").Append(Loc.Get("BULLETIN_TITLE")).Append(" — ").Append(Loc.PlaceName(region.Id, r.RegionName)).Append("</b>\n");
            sb.Append(Loc.Get("BULLETIN_TIME")).Append(' ').Append(r.HourH.ToString("00")).Append(':').Append(r.Minute.ToString("00")).Append("\n\n");
            sb.Append(Loc.Get(r.SummaryKey)).Append("\n\n");

            sb.Append(Head(Loc.Get("BULLETIN_WIND"))).Append('\n');
            foreach (var w in r.Winds)
                sb.Append("  ").Append(UiKit.Num(((int)w.AltitudeM).ToString(CultureInfo.InvariantCulture), 4)).Append(" m   ")
                  .Append(Dir(w)).Append("   ").Append(WindGusts(w)).Append('\n');
            sb.Append("  ").Append(Loc.Get("BULLETIN_GROUND")).Append(" : ").Append(Dir(r.Ground)).Append("   ")
              .Append(WindGusts(r.Ground)).Append('\n');
            if (r.BreezeKmh.HasValue)
                sb.Append("  ").Append(Loc.Format(Loc.Get("BULLETIN_BREEZE"), r.BreezeKmh.Value)).Append('\n');

            sb.Append('\n').Append(Head(Loc.Get("BULLETIN_CONVECTION"))).Append('\n');
            if (r.NoThermals)
                sb.Append("  ").Append(Loc.Get("BULLETIN_NO_THERMALS")).Append('\n');
            else
            {
                sb.Append("  ").Append(Loc.Format(Loc.Get("BULLETIN_THERMALS"), r.ThermalMs, r.ConvectionTopM)).Append('\n');
                sb.Append("  ").Append(r.Humid ? Loc.Format(Loc.Get("BULLETIN_CLOUDS"), r.CloudBaseM) : Loc.Get("BULLETIN_BLUE")).Append('\n');
                sb.Append("  ").Append(Loc.Get("BULLETIN_BEST_HOURS")).Append('\n');
            }
            sb.Append('\n').Append(Head(Loc.Get("BULLETIN_TURBULENCE"))).Append(' ').Append(Loc.Get(r.TurbulenceKey)).Append('\n');

            if (r.RiskKeys.Count > 0)
            {
                sb.Append('\n').Append(RiskOpen).Append(Loc.Get("BULLETIN_RISKS")).Append("</b></color>\n");
                var risks = new List<string>();
                foreach (var k in r.RiskKeys) risks.Add(Loc.Get(k));
                sb.Append("  ").Append(string.Join("\n  ", risks)).Append('\n');
            }

            sb.Append('\n').Append(Head(Loc.Get("BULLETIN_TAKEOFFS"))).Append("\n  ");
            if (r.NoFlightKey.Length > 0)
                sb.Append(RiskOpen).Append(Loc.Get(r.NoFlightKey)).Append("</b></color>").Append('\n');   // fœhn : aucun décollage conseillé
            else
            {
                var names = new List<string>();
                foreach (var id in r.Takeoffs) names.Add(Loc.PlaceName(id, region.Poi(id)?.Name ?? id));
                sb.Append(names.Count > 0 ? string.Join(", ", names) : Loc.Get("BULLETIN_NONE")).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Vent et rafales d'une ligne (v32) : « Vent 15 km/h, rafales 25 km/h », dans l'unité choisie.</summary>
        public static string WindGusts(BulletinWind w) =>
            Loc.Format(Loc.Get("V32U_WIND_GUSTS"), GameSettings.SpeedText(w.Kmh / 3.6f), GameSettings.SpeedText(w.GustKmh / 3.6f));

        /// <summary>Direction d'un vent du bulletin (abréviation locale, ou « calme »).</summary>
        public static string Dir(BulletinWind w)
        {
            if (w.DirIndex < 0) return Loc.Get("BULLETIN_CALM");
            return WeatherBulletin.DirAbbrev(w.DirIndex, Loc.Code);
        }

        /// <summary>Vitesse d'un vent (km/h du bulletin) dans l'unité choisie, avec son nom : « 12 km/h ».</summary>
        public static string Speed(float kmh) => GameSettings.SpeedText(kmh / 3.6f);

        /// <summary>Verdict de chaque décollage non secret : conseillé (vent et sens favorables), praticable, ou déconseillé
        /// avec la raison du verdict de LaunchSite. Même calcul que WeatherBulletin.RecommendedTakeoffs (vent au sol du site).</summary>
        public static List<SiteLine> SiteLines(Weather weather, RegionData region, List<string> recommended)
        {
            var list = new List<SiteLine>();
            foreach (var poi in region.PoisOfType("takeoff"))
            {
                if (poi.Secret) continue;
                var wind = WeatherBulletin.SiteWind(weather, region, poi);
                var verdict = LaunchSite.Evaluate(region.Hf, null, region.LakeLevel,
                                                  new System.Numerics.Vector3(poi.X, region.Hf.HeightAt(poi.X, poi.Z), poi.Z), wind, out _);
                var line = new SiteLine { Name = Loc.PlaceName(poi.Id, poi.Name) };
                if (verdict != LaunchVerdict.Ok)
                {
                    line.State = 2;
                    line.ReasonKey = ReasonKey(verdict);
                }
                else line.State = recommended != null && recommended.Contains(poi.Id) ? 0 : 1;
                list.Add(line);
            }
            return list;
        }

        static string ReasonKey(LaunchVerdict v)
        {
            switch (v)
            {
                case LaunchVerdict.OutOfMap: return "LAUNCH_OUT_OF_MAP";
                case LaunchVerdict.Water: return "LAUNCH_WATER";
                case LaunchVerdict.Building: return "LAUNCH_BUILDING";
                case LaunchVerdict.Encumbered: return "LAUNCH_ENCUMBERED";
                case LaunchVerdict.TooSteep: return "LAUNCH_STEEP";
                case LaunchVerdict.Downwind: return "LAUNCH_DOWNWIND";
                case LaunchVerdict.TooFlat: return "LAUNCH_FLAT";
            }
            return "";
        }
    }
}
