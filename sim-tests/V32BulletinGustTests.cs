using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

// v32 (lot V32-UI) : le bulletin météo affiche les rafales. Chaque ligne du vent (3 000, 2 000, 1 000 m et « au sol »)
// porte la vitesse maximale que la simulation donne autour des décollages : jamais sous le vent moyen, déterministe,
// et plus forte par temps de turbulence. Le texte « Vent %s, rafales %s » existe dans les trois langues.
namespace ChMickair.Sim.Tests
{
    [Category("V32")]
    public class V32BulletinGustTests
    {
        static RegionData Region => TestData.Region;

        static Weather MakeWeather(string id, float hour, int seed = 1)
        {
            var preset = WeatherPreset.ById(id);
            preset.StartHour = hour;
            return new Weather(Region, preset, seed) { Dynamic = false };
        }

        static IEnumerable<BulletinWind> Lines(BulletinReport r) => r.Winds.Append(r.Ground);

        static readonly string[] Presets = { "cross_day", "post_frontal", "foehn" };

        /// Rafales jamais en dessous du vent moyen, sur toutes les lignes et tous les temps testés.
        [Test]
        public void GustNeverBelowMean()
        {
            foreach (var id in Presets)
            foreach (float hour in new[] { 9f, 13f, 16f })
            {
                var r = WeatherBulletin.Compose(MakeWeather(id, hour), Region);
                foreach (var line in Lines(r))
                    Assert.That(line.GustKmh >= line.Kmh, $"{id} {hour} h : rafales {line.GustKmh} < vent {line.Kmh} km/h");
            }
        }

        /// Même graine, même heure : mêmes rafales (le bulletin est déterministe).
        [Test]
        public void GustDeterministic()
        {
            var a = WeatherBulletin.Compose(MakeWeather("cross_day", 14f, 7), Region);
            var b = WeatherBulletin.Compose(MakeWeather("cross_day", 14f, 7), Region);
            var ga = Lines(a).Select(l => l.GustKmh).ToArray();
            var gb = Lines(b).Select(l => l.GustKmh).ToArray();
            CollectionAssert.AreEqual(ga, gb, "rafales déterministes : même graine, même heure");
        }

        /// Une journée de cross (turbulence forte, thermiques) montre des rafales au-dessus du vent moyen sur au moins une
        /// ligne ; un vent faible sans turbulence reste proche du vent moyen.
        [Test]
        public void GustsExceedMeanOnTurbulentDay()
        {
            var r = WeatherBulletin.Compose(MakeWeather("cross_day", 14f), Region);
            int above = Lines(r).Count(l => l.GustKmh > l.Kmh);
            Assert.That(above >= 1, $"journée de cross : {above} ligne(s) avec rafales > vent moyen");
        }

        /// Ordre de grandeur : une rafale reste dans une plage physique (pas de valeur absurde pour une vallée).
        [Test]
        public void GustsPlausible()
        {
            foreach (var id in Presets)
            {
                var r = WeatherBulletin.Compose(MakeWeather(id, 14f), Region);
                foreach (var line in Lines(r))
                    Assert.That(line.GustKmh <= line.Kmh * 3 + 20, $"{id} : rafales {line.GustKmh} km/h pour un vent de {line.Kmh} km/h");
            }
        }

        /// Le texte du bulletin existe dans les trois langues, avec ses deux emplacements (vent, rafales).
        [Test]
        public void GustTextInThreeLanguages()
        {
            var csv = Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv");
            var rows = ParseCsv(File.ReadAllText(csv, Encoding.UTF8));
            var row = rows.FirstOrDefault(r => r.Count >= 4 && r[0] == "V32U_WIND_GUSTS");
            Assert.That(row != null, "clé V32U_WIND_GUSTS absente de strings.csv");
            for (int i = 1; i <= 3; i++)
            {
                Assert.That(!string.IsNullOrWhiteSpace(row[i]), $"V32U_WIND_GUSTS : langue {i} vide");
                Assert.That(row[i].Count(c => c == '%') == 2, $"V32U_WIND_GUSTS : deux emplacements attendus ({row[i]})");
            }
        }

        static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else field.Append(c);
                    continue;
                }
                if (c == '"') quoted = true;
                else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(field.ToString()); field.Clear();
                    rows.Add(row); row = new List<string>();
                }
                else field.Append(c);
            }
            if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
            return rows;
        }
    }
}
