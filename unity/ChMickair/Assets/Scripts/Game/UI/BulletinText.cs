using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChMickair.Sim;

// Mise en forme du bulletin (TextMesh Pro, balises <b> et <color>) à partir du contenu pur
// fourni par la simulation (WeatherBulletin.Compose). Même texte que game/src/ui/weather_bulletin.gd.
// Titres de section en or, vitesses du vent en chasse fixe : les colonnes restent alignées.
namespace ChMickair.Game.UI
{
    public static class BulletinText
    {
        const string HeadOpen = "<color=#ffe89a><b>";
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
                  .Append(Dir(w)).Append("   ")
                  .Append(UiKit.Num(GameSettings.SpeedNumber(w.Kmh / 3.6f), 3)).Append(' ').Append(GameSettings.SpeedUnit).Append('\n');
            sb.Append("  ").Append(Loc.Get("BULLETIN_GROUND")).Append(" : ").Append(Dir(r.Ground)).Append("   ")
              .Append(UiKit.Num(GameSettings.SpeedNumber(r.Ground.Kmh / 3.6f), 3)).Append(' ').Append(GameSettings.SpeedUnit).Append('\n');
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
                sb.Append('\n').Append("<color=#ff9966><b>").Append(Loc.Get("BULLETIN_RISKS")).Append("</b></color>\n");
                var risks = new List<string>();
                foreach (var k in r.RiskKeys) risks.Add(Loc.Get(k));
                sb.Append("  ").Append(string.Join("\n  ", risks)).Append('\n');
            }

            sb.Append('\n').Append(Head(Loc.Get("BULLETIN_TAKEOFFS"))).Append("\n  ");
            if (r.NoFlightKey.Length > 0)
                sb.Append("<color=#ff9966><b>").Append(Loc.Get(r.NoFlightKey)).Append("</b></color>").Append('\n');   // fœhn : aucun décollage conseillé
            else
            {
                var names = new List<string>();
                foreach (var id in r.Takeoffs) names.Add(Loc.PlaceName(id, region.Poi(id)?.Name ?? id));
                sb.Append(names.Count > 0 ? string.Join(", ", names) : Loc.Get("BULLETIN_NONE")).Append('\n');
            }
            return sb.ToString();
        }

        static string Dir(BulletinWind w)
        {
            if (w.DirIndex < 0) return Loc.Get("BULLETIN_CALM");
            return WeatherBulletin.DirAbbrev(w.DirIndex, Loc.Code);
        }
    }
}
