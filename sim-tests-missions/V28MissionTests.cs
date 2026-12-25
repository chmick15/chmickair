using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

// v28 : le vol de précision de Chus (Speedfly → pente-école des Prés) est bien formé, faisable avec la voile de départ,
// et ses textes existent dans les trois langues. Relief réel de la région (TestData.Region).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V28MissionTests
    {
        static float Glide => WingSpec.BiosS().TargetGlide;

        [Test]
        public void ChusPrecisionFlightIsWellFormed()
        {
            var m = MissionCatalog.Find("precision_ecole");
            Assert.That(m, Is.Not.Null);
            Assert.That(m.Kind, Is.EqualTo(MissionKind.Precision));
            Assert.That(m.Launch, Is.EqualTo("deco_speedfly"), "décollage à pied depuis le Speedfly");
            Assert.That(m.Target, Is.EqualTo("atterro_ecole"), "posé sur la pente-école des Prés");
            Assert.That(m.Licence, Is.EqualTo("decollage"), "accessible dès la licence de décollage");
            Assert.That(m.RewardCoins, Is.GreaterThan(0));
            Assert.That(MissionCatalog.Check(m, TestData.Region), Is.EqualTo(""), "POI de type décollage et posé");
        }

        [Test]
        public void ChusPrecisionFlightIsFeasibleWithTheStarterWing()
        {
            var m = MissionCatalog.Find("precision_ecole");
            var rep = MissionFeasibility.Evaluate(m, TestData.Region, Glide);
            TestContext.WriteLine($"precision_ecole : finesse requise {rep.RequiredGlide:F2} (voile {Glide:F2}), sans ascendance {rep.FeasibleWithoutLift}");
            Assert.That(rep.Feasible, Is.True, "faisable avec la voile de départ");
            Assert.That(rep.FeasibleWithoutLift, Is.True, "sans ascendance : la pente-école se rejoint en planant");
        }

        [Test]
        public void ChusPrecisionFlightHasItsNameAndBriefInThreeLanguages()
        {
            var path = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));
            var keys = new HashSet<string>();
            foreach (var line in File.ReadAllLines(path))
            {
                var m = Regex.Match(line, "^(MS_PRECISION_ECOLE_(NAME|BRIEF)),(\"(?:[^\"]|\"\")*\"|[^,]*),(\"(?:[^\"]|\"\")*\"|[^,]*),(\"(?:[^\"]|\"\")*\"|[^,]*)$");
                if (!m.Success) continue;
                keys.Add(m.Groups[1].Value);
                for (int g = 3; g <= 5; g++)
                    Assert.That(m.Groups[g].Value.Trim('"').Trim().Length, Is.GreaterThan(0), m.Groups[1].Value + " : langue vide");
            }
            Assert.That(keys.Count, Is.EqualTo(2), "nom et consigne, chacun sur une ligne à trois langues");
        }

        [Test]
        public void ChusPrecisionFlightIsFeasibleWithTheSchoolWing()
        {
            // Voile école (finesse ≈ 8) : la pente-école se rejoint en planant, sans ascendance, depuis le Speedfly.
            var m = MissionCatalog.Find("precision_ecole");
            float glide = WingSpec.Ecole().TargetGlide;
            var rep = MissionFeasibility.Evaluate(m, TestData.Region, glide);
            TestContext.WriteLine($"precision_ecole (école, finesse {glide:F2}) : requise {rep.RequiredGlide:F2}, arrivée {rep.ArrivalAglM:F0} m");
            Assert.That(rep.FeasibleWithoutLift, Is.True, "planée avec la voile école");
            Assert.That(rep.ArrivalAglM, Is.GreaterThan(0f), "arrivée au-dessus du sol");
        }

        [Test]
        public void VenturiPhotoNeedsAMeasuredThermalAboveTheCross()
        {
            // Survol du Mont Venturi (2 805 m + 60 m = 2 866 m) depuis le Grand Décollage du Cross (2 053 m) : il faut une
            // ascendance mesurée, plus forte que la chute de la voile école, dans 2 500 m du Cross, à l'altitude du sommet,
            // à au moins un tiers des instants (préréglage « cross_day », 12 h, comme les missions du Cross).
            var r = TestData.Region;
            var cross = r.Poi("deco_cross");
            var summit = r.Poi("mont_venturi");
            float top = summit.Y + 60f;
            float sink = WingSpec.Ecole().TargetMinSink;
            const float reach = 2500f;
            float bestShare = 0f;
            float bestHour = -1f;
            foreach (float hour in new[] { 9f, 10f, 11f, 12f, 13f, 14f, 15f, 16f })
            {
                var pr = WeatherPreset.ById("cross_day");
                pr.StartHour = hour;
                var w = new Weather(r, pr, 1) { Dynamic = false };
                int ok = 0, total = 0;
                float best = float.NegativeInfinity;
                for (double t = 0; t <= 1800; t += 150)
                {
                    w.TimeS = t; w.Update(t); total++;
                    bool found = false;
                    for (float x = cross.X - reach; x <= cross.X + reach && !found; x += 100f)
                        for (float z = cross.Z - reach; z <= cross.Z + reach && !found; z += 100f)
                        {
                            float dx = x - cross.X, dz = z - cross.Z;
                            if (dx * dx + dz * dz > reach * reach) continue;
                            foreach (float alt in new[] { top - 300f, top - 150f, top })
                            {
                                float v = w.WindAt(new System.Numerics.Vector3(x, alt, z), (float)t).Y;
                                if (v > best) best = v;
                                if (v > sink) { found = true; break; }
                            }
                        }
                    if (found) ok++;
                }
                float share = (float)ok / total;
                TestContext.WriteLine($"Venturi, cross_day à {hour:F0} h : ascendance au sommet dans {ok}/{total} instants, vent vertical max {best:F2} m/s (chute école {sink:F2})");
                if (share > bestShare) { bestShare = share; bestHour = hour; }
            }
            TestContext.WriteLine($"Meilleure heure pour le survol du Venturi : {bestHour:F0} h ({bestShare:P0} des instants)");
            Assert.That(bestShare, Is.GreaterThanOrEqualTo(1f / 3f), "photo du Venturi faisable depuis le Cross à au moins une heure");
        }
    }
}
