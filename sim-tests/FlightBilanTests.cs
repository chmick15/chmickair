using System.Collections.Generic;
using System.Linq;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Chantier 11 : bilan de vol libre. Accumulateurs (durée, distance, gain, temps au ras du relief, thermiques) au pas de simulation,
// paliers payés une fois par vol, plafond de 30 pièces, crash partiel, déterminisme, sauvegarde `milestones`, zone du panneau.
namespace ChMickair.Sim.Tests
{
    [Category("Bilan")]
    public class FlightBilanTests
    {
        const float Dt = 0.1f;

        /// <summary>Vol scripté : `segments` de (durée s, vitesse sol m/s, vario m/s, hauteur sol m au départ du segment, pente de hauteur m/s).
        /// L'altitude absolue suit le vario ; le sol est plat (hauteur sol = altitude − 1 000).</summary>
        sealed class Seg { public float S, Speed, Vario, Agl; public Seg(float s, float speed, float vario, float agl) { S = s; Speed = speed; Vario = vario; Agl = agl; } }

        static FlightSummary Fly(bool crashed, params Seg[] segs)
        {
            var log = new FlightLog();
            log.Start();
            float x = 0f, alt = 1000f + (float.IsNaN(segs[0].Agl) ? 300f : segs[0].Agl);
            foreach (var g in segs)
            {
                if (!float.IsNaN(g.Agl)) alt = 1000f + g.Agl;   // hauteur sol imposée au début du segment (saut de relief)
                int n = (int)(g.S / Dt + 0.5f);
                for (int i = 0; i < n; i++)
                {
                    x += g.Speed * Dt;
                    alt += g.Vario * Dt;
                    log.Step(x, 0f, alt, g.Vario, alt - 1000f, Dt);
                }
            }
            return log.End(crashed);
        }

        static Seg Cruise(float s) => new Seg(s, 10f, -1f, float.NaN);
        static Seg Climb(float s, float vario = 2f) => new Seg(s, 3f, vario, float.NaN);

        [Test]
        public void AccumulatorsFollowTheMissionDefinitions()
        {
            // 100 s à 10 m/s : 1 000 m ; montée de 60 s à +2 m/s = 120 m gagnés ; la descente ne compte pas.
            var s = Fly(false, Cruise(100f), Climb(60f), Cruise(50f));
            Assert.That(s.DurationS, Is.EqualTo(210f).Within(0.5f));
            Assert.That(s.DistanceM, Is.EqualTo(1000f + 180f + 500f).Within(5f));
            Assert.That(s.GainM, Is.EqualTo(120f).Within(1f), "gain = pas montant avec vario positif (GainTask)");
        }

        [Test]
        public void StepIsClampedLikeTimeRewards()
        {
            var log = new FlightLog();
            log.Start();
            log.Step(0f, 0f, 1000f, 0f, 300f, 1800f);   // image figée de 30 min : un seul pas borné
            Assert.That(log.DurationS, Is.EqualTo(FlightRewardValues.MaxStepS).Within(1e-6f));
        }

        [Test]
        public void ReliefTimeIgnoresTakeoffAndLandingPhases()
        {
            // Départ à 2 m du sol (décollage) pendant 20 s : ne compte pas ; passage haut ; 40 s à 10 m : compte ;
            // remontée ; approche et posé à 5 m pendant 30 s : retirés.
            var s = Fly(false,
                new Seg(20f, 8f, 0f, 2f), new Seg(10f, 8f, 3f, 2f),            // décollage puis montée vers ~32 m
                new Seg(40f, 8f, 0f, 10f),                                     // 40 s à 10 m du sol : compte
                new Seg(10f, 8f, 3f, 10f), new Seg(10f, 8f, 0f, 40f),         // ressort vers le haut
                new Seg(30f, 8f, 0f, 5f));
            Assert.That(s.ReliefS, Is.EqualTo(41.6f).Within(1f), "40 s à 10 m + la montée qui traverse 15 m");
        }

        [Test]
        public void ThermalsNeedGainAndAreCountedOnce()
        {
            var good = Fly(false, Cruise(60f), Climb(40f), Cruise(30f), Climb(40f), Cruise(30f), Climb(40f), Cruise(30f));
            Assert.AreEqual(3, good.Thermals);
            var shortLift = Fly(false, Cruise(60f), Climb(10f), Cruise(30f));   // 20 m de gain seulement
            Assert.AreEqual(0, shortLift.Thermals);
            // Une pause de 5 s sous le seuil ne coupe pas la montée.
            var gap = Fly(false, Cruise(30f), Climb(20f), new Seg(5f, 3f, 0f, float.NaN), Climb(20f), Cruise(30f));
            Assert.AreEqual(1, gap.Thermals);
        }

        [Test]
        public void TiersCountedOnceAndAscending()
        {
            Assert.AreEqual(0, FlightBilans.TiersReached(FlightRewardValues.LiftTiersM, 249f));
            Assert.AreEqual(1, FlightBilans.TiersReached(FlightRewardValues.LiftTiersM, 250f));
            Assert.AreEqual(2, FlightBilans.TiersReached(FlightRewardValues.LiftTiersM, 800f));
            Assert.AreEqual(3, FlightBilans.TiersReached(FlightRewardValues.LiftTiersM, 5000f));
            var b = FlightBilans.Evaluate(new FlightSummary { GainM = 800f });
            Assert.AreEqual(new[] { "lift_1", "lift_2" }, b.Earned.Select(e => e.Id).ToArray(), "un palier n'apparaît qu'une fois");
            Assert.AreEqual(2 + 5, b.Coins);
            Assert.AreEqual(b.Earned.Count, b.Earned.Select(e => e.Id).Distinct().Count());
        }

        [Test]
        public void ValuesAreTheClientOnes()
        {
            CollectionAssert.AreEqual(new[] { 250f, 750f, 1500f }, FlightRewardValues.LiftTiersM);
            CollectionAssert.AreEqual(new[] { 300f, 900f, 1800f }, FlightRewardValues.DurationTiersS);
            CollectionAssert.AreEqual(new[] { 30f, 120f, 300f }, FlightRewardValues.ReliefTiersS);
            CollectionAssert.AreEqual(new[] { 2000f, 5000f, 10000f }, FlightRewardValues.DistanceTiersM);
            Assert.AreEqual(30, FlightRewardValues.CapCoins);
            Assert.AreEqual(FlightRewardValues.CapCoins, FlightRewardMeter.FlightCapCoins, "un seul plafond");
        }

        [Test]
        public void CapIs30CoinsPerFlight()
        {
            var b = FlightBilans.Evaluate(new FlightSummary { GainM = 2000f, DurationS = 2000f, ReliefS = 400f, DistanceM = 20000f, Thermals = 5 });
            Assert.AreEqual(5 * 0 + 17 * 4 + 5, b.RawCoins);
            Assert.AreEqual(30, b.Coins);
            Assert.IsTrue(b.CapReached);
            var small = FlightBilans.Evaluate(new FlightSummary { GainM = 300f, DurationS = 400f });
            Assert.AreEqual(4, small.Coins);
            Assert.IsFalse(small.CapReached);
        }

        [Test]
        public void CrashPaysOnlyAltitudeAndRelief()
        {
            var s = new FlightSummary { GainM = 800f, DurationS = 2000f, ReliefS = 130f, DistanceM = 12000f, Thermals = 4, Crashed = true };
            var b = FlightBilans.Evaluate(s);
            Assert.IsTrue(b.Earned.All(e => e.Kind == MilestoneKind.Lift || e.Kind == MilestoneKind.Relief));
            Assert.AreEqual(2 + 5 + 2 + 5, b.Coins);
            Assert.Greater(b.SkippedByCrash, 0);
            s.Crashed = false;
            Assert.Greater(FlightBilans.Evaluate(s).Coins, b.Coins);
        }

        [Test]
        public void ShortHopsHaveNoBilan()
        {
            Assert.IsFalse(FlightBilans.Worth(Fly(false, Cruise(10f))));
            Assert.IsTrue(FlightBilans.Worth(Fly(false, Cruise(60f))));
        }

        [Test]
        public void ScriptedFlightIsDeterministic()
        {
            Seg[] Script() => new[] { Cruise(120f), Climb(90f), Cruise(300f), new Seg(40f, 8f, 0f, 10f), Climb(60f), Cruise(100f) };
            var a = FlightBilans.Evaluate(Fly(false, Script()));
            var c = FlightBilans.Evaluate(Fly(false, Script()));
            Assert.AreEqual(a.Summary.DurationS, c.Summary.DurationS);
            Assert.AreEqual(a.Summary.DistanceM, c.Summary.DistanceM);
            Assert.AreEqual(a.Summary.GainM, c.Summary.GainM);
            Assert.AreEqual(a.Summary.ReliefS, c.Summary.ReliefS);
            Assert.AreEqual(a.Summary.Thermals, c.Summary.Thermals);
            Assert.AreEqual(a.Coins, c.Coins);
            Assert.AreEqual(string.Join(",", a.Earned.Select(e => e.Id)), string.Join(",", c.Earned.Select(e => e.Id)));
        }

        [Test]
        public void MilestonesAreSavedAndReloaded()
        {
            var flags = new Dictionary<string, object>();
            var p = new MissionProgress(flags);
            var b = FlightBilans.Evaluate(new FlightSummary { GainM = 800f, DurationS = 400f });
            var rec = p.RecordFlightBilan(b);
            Assert.AreEqual(0, rec.Count, "premier vol : pas de « record battu »");
            var again = new MissionProgress(flags);   // relecture du même dictionnaire (progress.json)
            Assert.AreEqual(1, again.FreeFlights);
            Assert.AreEqual(1, again.MilestoneCount("lift_2"));
            Assert.AreEqual(0, again.MilestoneCount("lift_3"));
            Assert.AreEqual(800f, again.FreeBest(MilestoneKind.Lift));
            rec = again.RecordFlightBilan(FlightBilans.Evaluate(new FlightSummary { GainM = 900f, DurationS = 100f }));
            CollectionAssert.AreEqual(new[] { MilestoneKind.Lift }, rec);
            Assert.AreEqual(2, again.FreeFlights);
            Assert.AreEqual(2, again.MilestoneCount("lift_2"));
            // Un crash ne bat pas de record de durée.
            again.RecordFlightBilan(FlightBilans.Evaluate(new FlightSummary { DurationS = 5000f, Crashed = true }));
            Assert.AreEqual(400f, again.FreeBest(MilestoneKind.Duration));
            // Les vols libres ne comptent pas comme vols d'école.
            Assert.AreEqual(0, again.Flights);
        }

        [Test]
        public void BilanPanelZoneDoesNotTouchAnyFlightMessageZone()
        {
            var bil = MessageZones.Bilan();
            foreach (var z in MessageZones.Flight())
                Assert.IsFalse(HudLayout.Overlaps(bil, z.Box), "le bilan recouvre la zone " + z.Name);
            Assert.IsTrue(UiGrid.OnGrid(bil.X) && UiGrid.OnGrid(bil.Y) && UiGrid.OnGrid(bil.W) && UiGrid.OnGrid(bil.H));
        }

        // --- Textes (fr, en, es) ---
        static readonly string[] RlKeys =
        {
            "RL_TITLE", "RL_TITLE_CRASH", "RL_ROW_LIFT", "RL_ROW_DURATION", "RL_ROW_RELIEF", "RL_ROW_DISTANCE", "RL_ROW_THERMALS",
            "RL_THERMAL_ONE", "RL_THERMAL_MANY", "RL_TIER", "RL_NEXT", "RL_NEXT_THERMALS", "RL_BONUS", "RL_UNPAID_CRASH", "RL_TOTAL",
            "RL_TOTAL_NONE", "RL_CAP", "RL_CRASH_NOTE", "RL_RECORD", "RL_CONTINUE",
        };

        static Dictionary<string, List<string>> Table()
        {
            var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));
            var t = new Dictionary<string, List<string>>();
            var row = new List<string>();
            var cell = new System.Text.StringBuilder();
            bool q = false;
            string text = System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (q) { if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } else q = false; } else cell.Append(c); }
                else if (c == '"') q = true;
                else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n') { row.Add(cell.ToString()); cell.Clear(); if (row.Count >= 4) t[row[0]] = row; row = new List<string>(); }
                else if (c != '\r') cell.Append(c);
            }
            return t;
        }

        static int Count(string s, string tok) { int n = 0, i = 0; while ((i = s.IndexOf(tok, i, System.StringComparison.Ordinal)) >= 0) { n++; i += tok.Length; } return n; }

        [Test]
        public void RlTextsExistInThreeLanguagesWithSamePlaceholders()
        {
            var t = Table();
            foreach (var k in RlKeys)
            {
                Assert.IsTrue(t.ContainsKey(k), k + " absente");
                for (int l = 1; l <= 3; l++) Assert.IsNotEmpty(t[k][l], k + " vide en langue " + l);
                foreach (var tok in new[] { "%s", "%d" })
                    Assert.AreEqual(Count(t[k][1], tok), Count(t[k][2], tok) , k + " " + tok + " fr/en");
                foreach (var tok in new[] { "%s", "%d" })
                    Assert.AreEqual(Count(t[k][1], tok), Count(t[k][3], tok), k + " " + tok + " fr/es");
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(t[k][1] + t[k][2] + t[k][3], "%(?![sd%])"), k + " : % nu");
            }
        }

        [Test]
        public void RlColumnTextsFitTheirColumns()
        {
            // Colonnes du panneau : libellé 232 px, palier 272 px, corps 18 px (≈ 9,5 px par caractère) : bornes en caractères (valeur ≈ 6 caractères en plus).
            var t = Table();
            foreach (var k in new[] { "RL_ROW_LIFT", "RL_ROW_DURATION", "RL_ROW_RELIEF", "RL_ROW_DISTANCE", "RL_ROW_THERMALS" })
                for (int l = 1; l <= 3; l++) Assert.LessOrEqual(t[k][l].Length, 24, k + " trop long pour la colonne");
            foreach (var k in new[] { "RL_TIER", "RL_NEXT", "RL_NEXT_THERMALS", "RL_BONUS", "RL_UNPAID_CRASH" })
                for (int l = 1; l <= 3; l++) Assert.LessOrEqual(t[k][l].Replace("%s", "000000").Replace("%d", "0").Length, 29, k + " trop long");
        }
    }
}
