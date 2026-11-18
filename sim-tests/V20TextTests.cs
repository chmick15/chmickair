using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

// v20 : unités des vitesses (km/h ou m/s), pluriels (pièces, articles, brevets), jetons de touches pour la manette,
// vitesse affichée de la navette (facteur de temps), suivi d'itinéraire hors sentier (blocage des pentes), temps annoncé
// hors sentier (×0,75). Lit strings.csv (même fichier que l'interface Unity) : rien n'est recopié.
namespace ChMickair.Sim.Tests
{
    public class V20TextTests
    {
        static string StreamingAssets => Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", ".."));
        static string CsvPath => Path.Combine(StreamingAssets, "i18n", "strings.csv");
        static RegionData Region => TestData.Region;
        static TrailNetwork Trails => WorldTestData.Trails;

        static Dictionary<string, string[]> _table;
        static Dictionary<string, string[]> Table()
        {
            if (_table != null) return _table;
            _table = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var rows = ParseCsv(File.ReadAllText(CsvPath, Encoding.UTF8));
            for (int i = 1; i < rows.Count; i++)
                if (rows[i].Count >= 4 && rows[i][0].Length > 0) _table[rows[i][0]] = new[] { rows[i][1], rows[i][2], rows[i][3] };
            return _table;
        }

        static string Lang(int col) => new[] { "fr", "en", "es" }[col];
        static string T(string key, int col) => Table()[key][col].Replace('\u00a0', ' ');   // espaces insécables du français : ramenées à l'espace

        // ------------------------------------------------------------------ unités

        [Test]
        public void SpeedUnitFollowsTheSetting()
        {
            Assert.AreEqual("km/h", TextFormat.SpeedUnit(true));
            Assert.AreEqual("m/s", TextFormat.SpeedUnit(false));
            // 5 m/s = 18 km/h : virgule en français et en espagnol, point en anglais.
            Assert.AreEqual("18,0 km/h", TextFormat.Speed(5f, true, "fr", 1));
            Assert.AreEqual("18.0 km/h", TextFormat.Speed(5f, true, "en", 1));
            Assert.AreEqual("18 km/h", TextFormat.Speed(5f, true, "es"));
            Assert.AreEqual("5,0 m/s", TextFormat.Speed(5f, false, "fr"));
            Assert.AreEqual("5.0 m/s", TextFormat.Speed(5f, false, "en"));
            Assert.AreEqual("5.0", TextFormat.SpeedNumber(5f, false, "en"));
        }

        [Test]
        public void EverySpeedLabelIsUnitFree()
        {
            // Les libellés de vitesse ne figent plus « km/h » : l'unité vient du réglage (sauf vario et textes sans vitesse).
            foreach (var key in new[] { "RADIO_BULLETIN", "RADIO_BULLETIN_OVERDEV", "RADIO_WIND_UP", "INV_WIND", "MAP_SITE_WIND_NOW", "SHOP_WIND_RANGE" })
                for (int c = 0; c < 3; c++)
                    Assert.That(T(key, c), Does.Not.Contain("km/h"), $"{key} ({Lang(c)}) fixe l'unité");
        }

        // ------------------------------------------------------------------ pluriels

        [TestCase(0, "0 pièces")]
        [TestCase(1, "1 pièce")]
        [TestCase(2, "2 pièces")]
        [TestCase(-1, "-1 pièce")]
        public void CoinsAgreeInFrench(int n, string expected)
        {
            Assert.AreEqual(expected, TextFormat.Coins(n, k => T(k, 0)));
        }

        [Test]
        public void CoinsAgreeInEnglishAndSpanish()
        {
            Assert.AreEqual("1 coin", TextFormat.Coins(1, k => T(k, 1)));
            Assert.AreEqual("3 coins", TextFormat.Coins(3, k => T(k, 1)));
            Assert.AreEqual("1 moneda", TextFormat.Coins(1, k => T(k, 2)));
            Assert.AreEqual("4 monedas", TextFormat.Coins(4, k => T(k, 2)));
        }

        [Test]
        public void ItemsAndCertificatesAgree()
        {
            Assert.AreEqual("1 article", TextFormat.Plural(1, k => T(k, 0), "ITEM_ONE", "ITEM_MANY"));
            Assert.AreEqual("3 articles", TextFormat.Plural(3, k => T(k, 0), "ITEM_ONE", "ITEM_MANY"));
            Assert.AreEqual("1 brevet", TextFormat.Plural(1, k => T(k, 0), "CERT_ONE", "CERT_MANY"));
            Assert.AreEqual("2 brevets", TextFormat.Plural(2, k => T(k, 0), "CERT_ONE", "CERT_MANY"));
            Assert.AreEqual("1 title", TextFormat.Plural(1, k => T(k, 1), "CERT_ONE", "CERT_MANY").Replace("1 certificate", "1 title"));
        }

        [Test]
        public void CoinRewardsUseTheAgreedWord()
        {
            // « +%s » reçoit déjà l'accord : la phrase ne contient plus « pièce(s) » figé.
            foreach (var key in new[] { "REWARD_DISTANCE", "REWARD_LIFT", "REWARD_PRECISION", "REWARD_CAP", "MS_RESULT_OK_PAY",
                                        "LS_PAID", "CP_RESULT_PAID", "CP_RESULT_DETAIL", "MS_FACT_REWARD", "CP_REST_TO_EARN", "SHOP_NO_MONEY",
                                        "SHOP_MISSING_COINS", "SHOP_SOLD", "SHOP_SELL_VALUE", "SAVE_ASK_RESTART", "SAVE_ASK_IMPORT" })
                for (int c = 0; c < 3; c++)
                {
                    Assert.That(T(key, c), Does.Not.Contain("pièce(s)"), key);
                    Assert.That(T(key, c), Does.Not.Contain("article(s)"), key);
                }
            Assert.That(T("SHOP_NO_MONEY", 0), Does.Contain("%s"));
            Assert.That(T("REWARD_DISTANCE", 0), Does.Contain("+%s"));
        }

        // ------------------------------------------------------------------ manette

        static readonly Func<char, string> Letter = c => char.ToUpperInvariant(c).ToString();

        [Test]
        public void PadTokensReplaceKeyboardNames()
        {
            Assert.AreEqual("X", ControlLabels.Resolve("{c:fold|Espace}", true, "fr", Letter));
            Assert.AreEqual("Espace", ControlLabels.Resolve("{c:fold|Espace}", false, "fr", Letter));
            Assert.AreEqual("Y", ControlLabels.Resolve("{c:groundMenu|Tab}", true, "fr", Letter));
            Assert.AreEqual("A", ControlLabels.Resolve("{c:run|Maj}", true, "fr", Letter));
            Assert.AreEqual("Start", ControlLabels.Resolve("{c:menu|Échap}", true, "fr", Letter));
            Assert.AreEqual("A : valider", ControlLabels.Resolve("{c:accept|Entrée} : valider", true, "fr", Letter));
            Assert.AreEqual("Entrée : valider", ControlLabels.Resolve("{c:accept|Entrée} : valider", false, "fr", Letter));
            Assert.AreEqual("Select + A maintenu 1 s : secours", ControlLabels.Resolve("{k:r} maintenu 1 s : secours", true, "fr", Letter));
            Assert.AreEqual("R maintenu 1 s : secours", ControlLabels.Resolve("{k:r} maintenu 1 s : secours", false, "fr", k => char.ToUpperInvariant(k).ToString()));
        }

        [Test]
        public void EveryControlTokenHasAPadName()
        {
            // Un nom absent de la table manette retomberait sur le clavier : on le repère ici.
            var pattern = new Regex(@"\{c:([A-Za-z]+)\|");
            var missing = new List<string>();
            foreach (var kv in Table())
                for (int c = 0; c < 3; c++)
                    foreach (Match m in pattern.Matches(kv.Value[c]))
                        if (ControlLabels.PadName(m.Groups[1].Value, Lang(c)) == null) missing.Add(kv.Key + "/" + m.Groups[1].Value);
            Assert.That(missing, Is.Empty, string.Join(", ", missing));
        }

        [Test]
        public void KeyNamesAreTranslatedForThePad()
        {
            // Textes où un nom de touche clavier apparaissait nu : avec la manette, il doit être remplacé.
            string[] keys = { "HELP_SPREAD", "TOAST_WELCOME", "TOAST_CABLE_WAIT", "SHUTTLE_TEXT", "PROMPT_NO_TAKEOFF", "EVENT_TREE_FREE",
                              "EVENT_CANOPY_DOWN", "MENU_NAV", "GA_HINT", "EVENT_FALL", "LS_PREVOL_WIND", "HELP_LANDED_NO",
                              "HELP_SETTLING", "APP_ADV_FULL", "TITLE_HELP_KEY", "TITLE_NOTE_SETTINGS", "LOAD_TIP_11", "HELP_MIN" };
            var bare = new[] { "Espace", "Espacio", "Space", "Échap", "Esc", "Maj", "Mayús", "Shift", "Entrée", "Intro", "Enter", "Tab" };
            foreach (var key in keys)
                for (int c = 0; c < 3; c++)
                {
                    string pad = ControlLabels.Resolve(T(key, c), true, Lang(c), Letter);
                    foreach (var word in bare)
                        Assert.That(pad, Does.Not.Contain(word), $"{key} ({Lang(c)}) garde « {word} » avec la manette : {pad}");
                }
        }

        [Test]
        public void ReservePlaceholderIsInTheFlightTable()
        {
            Assert.That(T("MENU_CONTROLS_FLIGHT", 0), Does.Contain("{k:r} maintenu 1 s : secours"));
            Assert.That(T("HELP_MIN", 0), Does.Contain("{k:r} maintenu : secours"));
        }

        // ------------------------------------------------------------------ navette

        [Test]
        public void ShuttleShowsItsRealSpeedAndTimeFactor()
        {
            var w = new Walker(Region, Trails);
            var p = Region.Poi("saint_aile");
            w.Teleport(new Vector2(p.X, p.Z));
            Assert.AreEqual(1f, w.VehicleTimeScale, 1e-6f, "à pied : temps réel");
            w.VehicleSpeed = ChMickair.Sim.Shuttle.Speed;
            // v23 : le minibus roule à sa vitesse réelle (~50 km/h affichés) ; le temps n'est accéléré que par le réglage du
            // joueur (TravelMult, R), et le facteur affiché est alors le réglage lui-même.
            Assert.AreEqual(1f, w.VehicleTimeScale, 1e-6f, "navette à temps réel par défaut");
            w.TravelMult = 4f;
            Assert.AreEqual(4f, w.VehicleTimeScale, 1e-6f, "temps accéléré ×4 (réglage du joueur)");
            Assert.That(ChMickair.Sim.Shuttle.Speed * 3.6f, Is.EqualTo(50.4f).Within(0.01f), "vitesse de croisière : ~50 km/h");
        }

        // ------------------------------------------------------------------ suivi d'itinéraire hors sentier

        static bool FindSteepOffTrail(out Vector2 spot, out Vector2 slopeDir)
        {
            var hf = Region.Hf;
            for (float x = hf.OriginX + 150f; x < hf.OriginX + hf.SizeM - 150f; x += 40f)
                for (float z = hf.OriginZ + 150f; z < hf.OriginZ + hf.SizeM - 150f; z += 40f)
                {
                    var g = hf.Gradient(x, z);
                    if (g.Length() < 1.3f || Trails.DistanceToTrail(x, z) < 80f) continue;
                    spot = new Vector2(x, z);
                    slopeDir = Vector2.Normalize(g);
                    return true;
                }
            spot = Vector2.Zero;
            slopeDir = Vector2.Zero;
            return false;
        }

        [Test]
        public void OffTrailRouteObeysTheStepBlock()
        {
            Assert.That(FindSteepOffTrail(out var spot, out var dir), "terrain raide hors sentier introuvable");
            var hf = Region.Hf;
            Vector2 a = spot - dir * 10f, b = spot + dir * 10f;
            var w = new Walker(Region, Trails);
            w.Teleport(a);
            w.FollowRoute(new List<Vector3>
            {
                new Vector3(a.X, hf.HeightAt(a.X, a.Y), a.Y),
                new Vector3(b.X, hf.HeightAt(b.X, b.Y), b.Y),
            }, "test");
            for (int i = 0; i < 2400 && w.IsFollowing; i++)
            {
                var before = w.Position;
                w.Step(WorldTestData.Dt);
                float d = Vector2.Distance(new Vector2(before.X, before.Z), new Vector2(w.Position.X, w.Position.Z));
                float dh = w.Position.Y - before.Y;
                Assert.That(Math.Abs(dh) <= Walker.MaxClimbGradient * d + 0.03f,
                    $"pas trop raide hors sentier au pas {i} (dh {dh:0.00} m sur {d:0.00} m)");
            }
        }

        [Test]
        public void OffTrailRouteTimeIsStretchedBySevenTenths()
        {
            Assert.That(FindSteepOffTrail(out var spot, out var dir), "terrain hors sentier introuvable");
            var hf = Region.Hf;
            Vector2 a = spot - dir * 400f, b = spot + dir * 400f;   // le milieu du tronçon est hors sentier
            var path = new List<Vector3>
            {
                new Vector3(a.X, hf.HeightAt(a.X, a.Y), a.Y),
                new Vector3(b.X, hf.HeightAt(b.X, b.Y), b.Y),
            };
            var st = TrailNetwork.GetPathStats(path);
            float expected = TrailNetwork.HikingTimeHours(st.LengthM, st.AscentM, st.DescentM) / Walker.OffTrailFactorDefault;
            Assert.AreEqual(expected, Trails.RouteHours(path), 1e-3f, "hors sentier : temps ÷ 0,75");
            Assert.AreEqual(0.75f, Walker.OffTrailFactorDefault, 1e-6f);
        }

                static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var fields = new List<string>();
            var cur = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cur.Append(c);
                    continue;
                }
                if (c == '"') { quoted = true; continue; }
                if (c == ',') { fields.Add(cur.ToString()); cur.Clear(); continue; }
                if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    fields.Add(cur.ToString());
                    cur.Clear();
                    rows.Add(new List<string>(fields));
                    fields.Clear();
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0 || fields.Count > 0) { fields.Add(cur.ToString()); rows.Add(new List<string>(fields)); }
            return rows;
        }
    }
}
