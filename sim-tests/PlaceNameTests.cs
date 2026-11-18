using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;

// Noms de lieux traduits (v17) : chaque point de la carte, hameau et région a sa clé POI_NAME_<id>, HAMLET_<id>,
// REGION_<id> en français, anglais et espagnol ; les menus de compétition, de bulletin et de vol libre aussi.
// Lit strings.csv (même fichier que l'interface Unity) et region.json : aucune liste recopiée.
namespace ChMickair.Sim.Tests
{
    public class PlaceNameTests
    {
        static RegionData Region => TestData.Region;

        static string StringsPath => Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));

        /// <summary>Lignes du CSV (clé, fr, en, es) ; gère les champs entre guillemets et les retours à la ligne internes.</summary>
        static Dictionary<string, string[]> Table()
        {
            var table = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var row in ParseCsv(File.ReadAllText(StringsPath, Encoding.UTF8)))
                if (row.Count >= 4 && row[0] != "keys") table[row[0]] = new[] { row[1], row[2], row[3] };
            return table;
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
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(field.ToString()); field.Clear();
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row);
                    row = new List<string>();
                }
                else field.Append(c);
            }
            if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
            return rows;
        }

        static void AssertThreeLanguages(Dictionary<string, string[]> table, string key)
        {
            Assert.That(table.ContainsKey(key), $"clé absente de strings.csv : {key}");
            var v = table[key];
            for (int k = 0; k < 3; k++)
                Assert.That(!string.IsNullOrWhiteSpace(v[k]), $"{key} : texte vide (langue {k})");
        }

        [Test]
        public void EveryMapPointHasItsNameInThreeLanguages()
        {
            var table = Table();
            foreach (var p in Region.Pois)
                AssertThreeLanguages(table, "POI_NAME_" + p.Id);
        }

        [Test]
        public void EveryHamletAndTheRegionHaveTheirNames()
        {
            var table = Table();
            foreach (var d in Hamlets.Defs) AssertThreeLanguages(table, "HAMLET_" + d.Id);
            AssertThreeLanguages(table, "REGION_" + Region.Id);
        }

        [Test]
        public void TheEnglishAndSpanishNamesAreNotTheFrenchOnesForPlainPlaces()
        {
            var table = Table();
            // Noms propres gardés tels quels : Saint-Aile, Mickair.
            foreach (var p in Region.Pois)
            {
                var v = table["POI_NAME_" + p.Id];
                if (p.Name.Contains("Saint-Aile") || p.Name.Contains("Mickair")) continue;
                Assert.AreNotEqual(p.Name, v[1], $"{p.Id} : nom anglais traduit");
            }
            Assert.AreEqual("Alpine Meadows Takeoff", table["POI_NAME_deco_alpages"][1]);
            Assert.AreEqual("Despegue de los Alpages", table["POI_NAME_deco_alpages"][2]);
        }

        [Test]
        public void CompetitionsBulletinAndFoehnTextsExistInThreeLanguages()
        {
            var table = Table();
            foreach (var d in CompetitionCatalog.All())
            {
                AssertThreeLanguages(table, d.NameKey);
                AssertThreeLanguages(table, d.BriefKey);
                AssertThreeLanguages(table, "CP_REG_" + d.Id.ToUpperInvariant());
            }
            foreach (var key in new[] { "BULLETIN_NO_FLIGHT_FOEHN", "LAUNCH_FOEHN_CONFIRM", "MAP_IDEAL_WIND", "MAP_SITE_WIND_NOW",
                                        "MAP_SITE_WIND_WINDSOCK", "MAP_SITE_WIND_CALM", "MAP_LUCIE_SHOP", "MAP_STOP", "NPC_ANNA_THANKS_CORD" })
                AssertThreeLanguages(table, key);
        }

        [Test]
        public void TheAnnaSecretIsPlacedNorthEastAndSixKilometresAway()
        {
            var corniche = Region.Poi("secret_corniche");
            var saint = Region.Poi("saint_aile");
            float dist = MathF.Sqrt((corniche.X - saint.X) * (corniche.X - saint.X) + (corniche.Z - saint.Z) * (corniche.Z - saint.Z));
            Assert.That(dist > 5500f && dist < 6500f, $"la Corniche est à {dist:F0} m de Saint-Aile (≈ 6 km)");
            Assert.That(corniche.X > saint.X && corniche.Z < saint.Z, "au nord-est de Saint-Aile");
            var fr = Table()["NPC_ANNA_THANKS_CORD"][0];
            Assert.That(fr.Contains("6 km de Saint-Aile"), "le texte d'Anna donne la distance, pas « au-dessus de Saint-Aile »");
        }
    }
}
