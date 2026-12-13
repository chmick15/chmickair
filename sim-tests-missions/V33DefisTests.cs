using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// v33 « défis » : faisabilité des défis libres (sommets, photos), des survols demandés par les PNJ, des missions de PNJ et
// des temps de compétition. Les ascendances se mesurent sur le modèle Weather, comme les autres tests de faisabilité, mais
// sur une grille fine (25 à 50 m) : une colonne ascendante est étroite. Une part d'au moins un tiers des instants de la
// journée (10 h à 17 h) compte comme faisable. Détail des verdicts : docs/fr/audit-defis-v33.md.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33DefisTests
    {
        static RegionData Region => TestData.Region;
        const float SinkMs = 1.15f;     // chute de la voile d'école (la plus lourde des voiles de départ)

        /// <summary>Part des instants (10 h à 17 h, pas de 150 s) où une ascendance dépasse SinkMs dans le disque (c, radiusM)
        /// à l'altitude altM. Le préréglage est lu à chaque heure de départ (StartHour), comme les autres tests de faisabilité.</summary>
        static float ShareOfDay(string preset, Vector2 c, float radiusM, float stepM, float altM, out string perHour)
        {
            var sb = new System.Text.StringBuilder();
            int ok = 0, total = 0;
            for (float hour = 10f; hour <= 17f; hour += 1f)
            {
                var pr = WeatherPreset.ById(preset);
                pr.StartHour = hour;
                var w = new Weather(Region, pr, 1) { Dynamic = false };
                int okHour = 0, totalHour = 0;
                for (double t = 0; t <= 1800; t += 150)
                {
                    w.TimeS = t; w.Update(t); totalHour++;
                    if (Updraft(w, c, radiusM, stepM, altM, (float)t)) okHour++;
                }
                ok += okHour; total += totalHour;
                sb.Append($" {hour:F0}h:{okHour / (float)totalHour:P0}");
            }
            perHour = sb.ToString();
            return ok / (float)total;
        }

        static bool Updraft(Weather w, Vector2 c, float radiusM, float stepM, float altM, float t)
        {
            for (float x = c.X - radiusM; x <= c.X + radiusM; x += stepM)
                for (float z = c.Y - radiusM; z <= c.Y + radiusM; z += stepM)
                {
                    float dx = x - c.X, dz = z - c.Y;
                    if (dx * dx + dz * dz > radiusM * radiusM) continue;
                    if (w.WindAt(new Vector3(x, altM, z), t).Y > SinkMs) return true;
                }
            return false;
        }

        static float Dist(string a, string b)
        {
            var pa = Region.Poi(a); var pb = Region.Poi(b);
            return MathF.Sqrt((pa.X - pb.X) * (pa.X - pb.X) + (pa.Z - pb.Z) * (pa.Z - pb.Z));
        }

        // --- Sommets ---------------------------------------------------------------------------------------------------------

        [Test]
        public void EverySummitCanBeReachedInTheAirOnATypicalDay()   // « cross_day » : la bande d'altitude est atteignable en vol
        {
            foreach (var c in SummitChallenges.All())
            {
                var p = Region.Poi(c.Poi);
                float share = ShareOfDay("cross_day", new Vector2(p.X, p.Z), c.RadiusM, Math.Max(5f, c.RadiusM / 4f),
                                         p.Y - c.BelowM + 5f, out var ph);
                TestContext.WriteLine($"{c.Id} (cross_day, bande basse, R {c.RadiusM:F0} m) : {share:P0} des instants |{ph}");
                Assert.That(share, Is.GreaterThanOrEqualTo(1f / 3f), c.Id + " : atteignable en vol");
            }
        }

        [Test]
        public void SummitsOnFootFromTheirParkingMeetTheTargets()   // v33 (révisé) : marche estimée (Naismith) depuis le parking
        {
            // Cibles : Brise ≤ 1 h 15 (parking au bout d'une piste, 2 160 m). Venturi et Cumulus : aucune route ne monte au-dessus
            // de 1 708 m et de 2 050 m (fins du chemin du Venturi et de la traversée d'alpage) ; la cible ≤ 1 h 30 / ≤ 2 h est donc
            // hors d'atteinte, et les durées réelles sont bornées ici. Au Cumulus, le dénivelé 2 450 → 3 090 m (640 m) coûte à lui
            // seul 640 / 300 = 2 h 08 (Naismith, montée brute) : 2 h est impossible sous 2 450 m.
            var hours = new Dictionary<string, double>();
            var targetH = new Dictionary<string, double> { ["sommet_brise"] = 1.25, ["sommet_venturi"] = 4.5 };
            foreach (var c in SummitChallenges.All())
            {
                var top = Region.Poi(c.Poi);
                double h = WalkPace.EstimateS(Region, SummitChallenges.StartPos(c), new Vector2(top.X, top.Z)) / 3600.0;
                hours[c.Id] = h;
                TestContext.WriteLine($"{c.Id} à pied depuis le parking {c.Start} ({c.StartName}) : {h * 60:F0} min (Naismith)");
            }
            Assert.LessOrEqual(hours["sommet_brise"], targetH["sommet_brise"], "Brise : 1 h 15 au plus");
            Assert.LessOrEqual(hours["sommet_venturi"], targetH["sommet_venturi"], "Venturi : fin du chemin à 1 708 m, 4 h 30 au plus");
            double minCumulus = (3090.5 - 2450.0) / 300.0;   // montée brute seule, sous 2 450 m (Naismith)
            Assert.That(hours["sommet_cumulus"], Is.GreaterThanOrEqualTo(minCumulus), "le Cumulus ne peut pas être à 2 h depuis un parking sous 2 450 m");
            Assert.That(hours["sommet_cumulus"], Is.LessThanOrEqualTo(4.5), "le Cumulus reste à une marche de 4 h 30 depuis la fin de la traversée");
            Assert.GreaterOrEqual(hours["sommet_cumulus"], 0.75, "le Cumulus demande au moins 45 min de marche");
            Assert.Less(hours["sommet_brise"], hours["sommet_venturi"], "la Brise se marche moins longtemps que le Venturi");
            Assert.Less(hours["sommet_venturi"], hours["sommet_cumulus"], "le Venturi se marche moins longtemps que le Cumulus");
        }

        // --- Survols demandés par Elena (Cumulus) et Sylvain (Venturi) ---------------------------------------------------------

        [Test]
        public void TheSummitFlyoversAreFlyableOnATypicalDay()   // v33 : 30 m au-dessus, pas 60 m (échec de la v32 en « cross_day »)
        {
            foreach (var poi in new[] { "pic_cumulus", "mont_venturi" })
            {
                var p = Region.Poi(poi);
                float share = ShareOfDay("cross_day", new Vector2(p.X, p.Z), FlyoverChallenge.RadiusM, 25f,
                                         p.Y + FlyoverChallenge.HeightM, out var ph);
                TestContext.WriteLine($"survol de {poi} (cross_day, {FlyoverChallenge.HeightM:F0} m au-dessus, R {FlyoverChallenge.RadiusM:F0} m) : {share:P0} |{ph}");
                Assert.That(share, Is.GreaterThanOrEqualTo(1f / 3f), poi + " : survol possible en « cross_day »");
            }
        }

        [Test]
        public void TheFlyoverHeightIsTheOneTheQuestTextsSay()
        {
            Assert.AreEqual(30f, FlyoverChallenge.HeightM);
            Assert.AreEqual(150f, FlyoverChallenge.RadiusM);
        }

        // --- Chusín : vol de la crête du Soaring vers son atterrissage ----------------------------------------------------------

        [Test]
        public void ChusinHikeEndsOnlyWhenTheFlightReachesTheLanding()
        {
            var m = MissionCatalog.Find("hike_soaring");
            float toLanding = Dist("deco_soaring", "atterro_soaring");
            float radius = MissionCatalog.RadiusOf(m);
            TestContext.WriteLine($"hike_soaring : décollage → atterrissage {toLanding:F0} m, balise {radius:F0} m");
            Assert.Less(radius, toLanding, "la balise ne doit pas déjà contenir le décollage");
            Assert.AreEqual(radius, MissionCatalog.GatesOf(m, Region)[0].RadiusM, 1e-3f);
            var rep = MissionFeasibility.Evaluate(m, Region, WingSpec.Ecole().TargetGlide);
            Assert.IsTrue(rep.FeasibleWithoutLift, "planée avec la voile école");
        }

        // --- Elias : dix minutes en vol depuis les Alpages ---------------------------------------------------------------------

        [Test]
        public void EliasTenMinutesAreFlyableOnAfternoonLift()
        {
            var m = MissionCatalog.Find("duree_alpages_600");
            var p = Region.Poi(m.Launch);
            float ground = Region.GroundAt(p.X, p.Z);
            float share = ShareOfDay(m.Preset, new Vector2(p.X, p.Z), 1500f, 100f, ground + 300f, out var ph);
            TestContext.WriteLine($"duree_alpages_600 (valley_breeze, 300 m au-dessus du sol, R 1,5 km) : {share:P0} |{ph}");
            Assert.That(share, Is.GreaterThanOrEqualTo(1f / 3f));
        }

        // --- Adan : aller-retour du Cumulus -------------------------------------------------------------------------------------

        [Test]
        public void AdanRoundTripIsFlyableWithACrossWingWithMargin()
        {
            var m = MissionCatalog.Find("aller_retour_cumulus");
            float glide = WingSpec.Cross().TargetGlide;
            var rep = MissionFeasibility.Evaluate(m, Region, glide);
            TestContext.WriteLine($"aller_retour_cumulus : finesse requise {rep.RequiredGlide:F2} (Cross {glide:F1}), arrivée {rep.ArrivalAglM:F0} m");
            Assert.IsTrue(rep.FeasibleWithoutLift);
            Assert.Less(rep.RequiredGlide, 0.7f * glide, "marge de 30 % sur la finesse (vent de face compris)");
        }

        // --- Marche des missions de PNJ (estimation Naismith) ------------------------------------------------------------------

        [Test]
        public void WalksOfTheNpcMissionsAreReported()
        {
            foreach (var (a, b) in new[] { ("saint_aile", "deco_soaring"), ("deco_alpages", "secret_balcon"), ("saint_aile", "secret_balcon"),
                                           ("atterro_cross", "deco_ecole"), ("deco_ecole", "atterro_ecole"), ("deco_crete_lac", "atterro_crete_lac") })
            {
                double h = WalkPace.EstimateS(Region, a, b) / 3600.0;
                TestContext.WriteLine($"marche {a} → {b} : {h:F2} h (Naismith)");
                Assert.That(h, Is.Not.NaN);
            }
        }
    
        // --- Compétitions : parcours faisable dans le temps limite, avec la finesse la plus forte du brevet ----------------------

        /// <summary>Finesse la plus forte accessible à un brevet (voile la plus fine au niveau, cf. GearLevels.WingLevel) :
        /// décollage → Prado (intermédiaire), cross et siv → Vieja (avancée, accessible à tout brevet supérieur).</summary>
        static float BestGlideOf(string licence) => licence == "decollage" ? WingSpec.Prado().TargetGlide : WingSpec.Vieja().TargetGlide;

        [Test]
        public void CompetitionCoursesCanBeFlownInTheirTimeLimit()
        {
            foreach (var d in CompetitionCatalog.All())
            {
                if (d.Kind == CompetitionKind.Endurance || d.Kind == CompetitionKind.Distance) continue;   // durée, ou point visé libre
                var course = CompetitionCatalog.Build(d, Region);
                var pts = new List<Vector2>();
                if (d.Kind == CompetitionKind.Race) foreach (var g in course.Gates) pts.Add(new Vector2(g.X, g.Z));
                else pts.Add(new Vector2(course.TargetX, course.TargetZ));
                float length = 0f, px = course.Start.X, pz = course.Start.Z;
                foreach (var q in pts) { length += MathF.Sqrt((q.X - px) * (q.X - px) + (q.Y - pz) * (q.Y - pz)); px = q.X; pz = q.Y; }
                float drop = course.Start.Y - Region.GroundAt(px, pz);
                float glide = drop > 0f ? length / drop : float.PositiveInfinity;
                double minS = length / (double)PolarFlight.TrimMs + (d.WalkFrom.Length > 0 ? course.WalkEstimateS : 0.0);
                float best = BestGlideOf(d.Licence);
                TestContext.WriteLine($"{d.Id} ({d.Kind}, {d.Licence}) : {length / 1000f:F1} km, finesse requise {glide:F2} (max {best:F1}), " +
                                      $"temps mini {minS / 60.0:F0} min (limite {d.TimeLimitS / 60f:F0} min)");
                Assert.Less(minS, d.TimeLimitS, d.Id + " : le parcours tient dans le temps limite, air calme au trim");
                Assert.Less(glide, best, d.Id + " : planée possible avec la voile la plus fine du brevet");
            }
        }
    }
}
