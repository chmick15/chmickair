using System;
using System.Collections.Generic;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// Vent au sol de la Crête du Soaring (v17) : face au vent aux heures d'école et de compétition, brise de vallée de
// l'après-midi qui prend la face nord par l'arrière (préréglage « valley_breeze »), conseil du bulletin fondé sur le vent
// au sol du site, accès direct depuis le fond de vallée, et seuils de vent identiques pour le décollage, l'anémomètre
// et le conseil. Région réelle (TestData) et terrain synthétique (maille 25 m), comme LaunchSiteTests.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class SoaringWindTests
    {
        static RegionData Region => TestData.Region;
        static Vector3 CrestSite
        {
            get
            {
                var p = Region.Poi("deco_soaring");
                return new Vector3(p.X, Region.Hf.HeightAt(p.X, p.Z), p.Z);
            }
        }

        static Weather MakeWeather(string id, float hour)
        {
            var preset = WeatherPreset.ById(id);
            preset.StartHour = hour;
            return new Weather(Region, preset, 1) { Dynamic = false };
        }

        /// <summary>Composante de vent de face (m/s) au cap h : positive = le vent vient de face.</summary>
        static float Headwind(Vector3 wind, float headingRad)
        {
            float fx = MathF.Sin(headingRad), fz = -MathF.Cos(headingRad);
            return -(wind.X * fx + wind.Z * fz);
        }

        [Test]
        public void SoaringPresetGivesAHeadwindOnTheCrestAtSchoolAndContestHours()
        {
            foreach (float hour in new[] { 10f, 13f, 16f })
            {
                var w = MakeWeather("soaring", hour);
                var wind = WeatherBulletin.SiteWind(w, Region, Region.Poi("deco_soaring"));
                var v = LaunchSite.Evaluate(Region.Hf, null, Region.LakeLevel, CrestSite, wind, out float h);
                Assert.AreEqual(LaunchVerdict.Ok, v, $"soaring {hour} h : décollable au sol");
                float head = Headwind(wind, h);
                Assert.That(head >= 2.5f, $"soaring {hour} h : vent de face sur la Crête ({head:F1} m/s à 2 m)");
            }
        }

        [Test]
        public void ValleyBreezeInTheAfternoonTakesTheNorthFaceFromBehind()
        {
            var w = MakeWeather("valley_breeze", 13f);
            var wind = WeatherBulletin.SiteWind(w, Region, Region.Poi("deco_soaring"));
            var v = LaunchSite.Evaluate(Region.Hf, null, Region.LakeLevel, CrestSite, wind, out float h);
            Assert.AreEqual(LaunchVerdict.Downwind, v, "la brise de vallée (vent de sud) arrive par l'arrière : vent de dos refusé");
            Assert.That(Headwind(wind, h) < -LaunchSite.TailwindMaxMs + LaunchSite.WindMarginMs,
                "brise de vallée : le vent pousse vers le nord, par-dessus la pente");
        }

        [Test]
        public void BulletinSuggestsTheCrestOnlyWhenItsGroundWindIsFavourable()
        {
            var soaring = WeatherBulletin.Compose(MakeWeather("soaring", 13f), Region);
            CollectionAssert.Contains(soaring.Takeoffs, "deco_soaring", "soaring 13 h : la Crête est conseillée (vent de face)");
            var valley = WeatherBulletin.Compose(MakeWeather("valley_breeze", 13f), Region);
            CollectionAssert.DoesNotContain(valley.Takeoffs, "deco_soaring", "brise de vallée 13 h : pas de conseil sur la Crête");
            foreach (var p in WeatherPreset.All())
            {
                if (p.Foehn) continue;
                var r = WeatherBulletin.Compose(MakeWeather(p.Id, 13f), Region);
                Assert.That(r.Takeoffs.Count >= 1, $"{p.Id} 13 h : au moins un décollage conseillé");
                foreach (var id in r.Takeoffs) Assert.That(Region.Poi(id) != null, $"{p.Id} : identifiant de lieu connu ({id})");
            }
        }

        [Test]
        public void SoaringActivitiesFlyInTheSoaringWind()
        {
            Assert.AreEqual("soaring", LessonCatalog.GroundPreset, "leçons au sol : préréglage soaring (vent de face)");
            foreach (var d in LessonCatalog.All())
                if (d.Start == LessonStart.Ground && d.Site == LessonCatalog.SoftSiteId)
                    Assert.AreEqual(LessonCatalog.GroundPreset, d.Preset, $"leçon « {d.Id} » : vent de la pente-école");
            var endurance = CompetitionCatalog.Find("soaring_duree");
            Assert.AreEqual("soaring", endurance.Preset, "durée au soaring : préréglage soaring (vent de face)");
            Assert.NotNull(CompetitionCatalog.Find("precision_soaring"), "précision depuis le Soaring (renommée)");
            Assert.Null(CompetitionCatalog.Find("precision_alpages"), "l'ancien identifiant n'existe plus");
        }

        [Test]
        public void EnduranceRivalsStayAloftAtTheStart()   // recette du 24/12/2026 : départ vent de travers, posés en 7 à 30 s
        {
            var def = CompetitionCatalog.Find("soaring_duree");
            var course = CompetitionCatalog.Build(def, Region);
            foreach (int seed in new[] { 3, 7 })
            {
                var air = new Weather(Region, WeatherPreset.ById(def.Preset), seed);
                air.SetClockHour(def.Hour);
                var wind = air.WindAt(course.Start, 0f);
                Assert.That(Headwind(wind, course.StartHeadingDeg * MathF.PI / 180f) >= 5f, "départ face au vent");
                var world = new FlightWorld { Air = air, Hf = Region.Hf, Ground = Region.GroundAt, Obstacles = NoObstacles.Instance };
                var run = new CompetitionRun(def.Kind, course, world, CompetitionCatalog.Roster(def, AiLevel.Beginner, (ulong)seed), null) { TimeLimitS = def.TimeLimitS };
                run.Begin();
                const float dt = 1f / 120f;
                for (int i = 0; i < 40 * 120; i++) run.Step(dt, i * dt, null, course.Start);
                int up = 0;
                foreach (var e in run.Entrants) { TestContext.WriteLine($"graine {seed} {e.Name} {e.AirTimeS:F0} s"); if (!e.Ended) up++; }
                Assert.That(up >= 4, $"graine {seed} : {up} concurrents sur 5 encore en vol après 35 s");
            }
        }

        [Test]
        public void SchoolSlopeHasAHeadwindAllDayOnTheSoaringPreset()
        {
            var site = new Vector3(LessonCatalog.SoftX, Region.Hf.HeightAt(LessonCatalog.SoftX, LessonCatalog.SoftZ), LessonCatalog.SoftZ);
            foreach (float hour in new[] { 10f, 13f, 16f })
            {
                var w = MakeWeather("soaring", hour);
                var v = w.WindAt(site + new Vector3(0f, LaunchSite.SiteWindHeightM, 0f));
                var wind = new Vector3(v.X, 0f, v.Z);
                var verdict = LaunchSite.Evaluate(Region.Hf, null, Region.LakeLevel, site, wind, out float h);
                Assert.AreEqual(LaunchVerdict.Ok, verdict, $"pente-école {hour} h : décollable");
                Assert.That(Headwind(wind, h) >= 2f, $"pente-école {hour} h : vent de face ({Headwind(wind, h):F1} m/s)");
            }
        }

        [Test]
        public void ShuttleStopsAtTheCrestAndADirectTrailFromTheValley()
        {
            var npcs = new Npcs(Region);
            var hamlets = new Hamlets(Region, npcs);
            var shuttle = new Shuttle(Region, WorldTestData.Trails, hamlets);
            Assert.That(shuttle.Stops.ContainsKey("deco_soaring"), "arrêt de navette à la Crête du Soaring");
            // Depuis le fond de vallée (là où le sentier du fond passe au pied de la dune), la Crête est directe : pas de détour
            // par le pied nord (l'ancien tracé faisait ~1,25 km aller-retour pour 315 m à vol d'oiseau).
            var start = new Vector3(4801f, Region.Hf.HeightAt(4801f, 750f), 750f);
            var path = WorldTestData.Trails.RouteToPoi(start, "deco_soaring");
            Assert.That(path.Count > 0, "un itinéraire mène du fond de vallée à la Crête");
            path.Insert(0, start);
            float len = TrailNetwork.GetPathStats(path).LengthM;
            Assert.That(len <= 700f, $"accès direct : {len:F0} m du fond de vallée à la Crête (≤ 700 m)");
        }

        [Test]
        public void SiteWindHeightIsThePilotsHeight()
        {
            Assert.AreEqual(2f, LaunchSite.SiteWindHeightM);
            Assert.AreEqual(3f, LaunchSite.TailwindMaxMs, "vent de dos : 3 m/s, seuil nominal");
            Assert.AreEqual(7f, LaunchSite.FlatWindMs, "terrain plat : 7 m/s de face");
        }

        // --- Seuils : un seul jeu pour le décollage, l'anémomètre (conseil) et le bulletin ----------------------------

        const int N = 41;
        const float Spacing = 25f;
        static readonly Vector3 Centre = new Vector3(500f, 0f, 500f);

        static Heightfield Slope(float h0, float slopeTan)
        {
            var data = new float[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                    data[j * N + i] = h0 + slopeTan * (i * Spacing);
            return Heightfield.FromArrays(0f, 0f, Spacing, N, data);
        }

        [Test]
        public void TailwindIsRefusedAtTheSameThresholdOnTheSlopeAndInTheAnemometer()
        {
            var hf = Slope(100f, (float)Math.Tan(20.0 * Math.PI / 180.0));
            var v0 = LaunchSite.Evaluate(hf, null, -2000f, Centre, Vector3.Zero, out float h);
            Assert.AreEqual(LaunchVerdict.Ok, v0);
            var fwd = new Vector2(MathF.Sin(h), -MathF.Cos(h));
            foreach (float tail in new[] { 1.0f, 2.0f, 2.4f, 2.6f, 3.0f, 3.6f, 4.5f })
            {
                var wind3 = new Vector3(fwd.X * tail, 0f, fwd.Y * tail);
                var site = LaunchSite.Evaluate(hf, null, -2000f, Centre, wind3, out _);
                var advice = LaunchAdvice.Evaluate(hf, null, -2000f, Centre, new Vector2(wind3.X, wind3.Z), 6f, 30f, out _);
                bool siteRefuses = site == LaunchVerdict.Downwind;
                bool adviceRefuses = advice == LaunchAdviceVerdict.Downwind;
                Assert.AreEqual(siteRefuses, adviceRefuses, $"vent de dos {tail} m/s : même verdict au décollage et au conseil");
            }
            // Entrée à 2,5 m/s (seuil 3 − hystérésis 0,5) : 2,6 m/s refusé, 2,4 m/s accepté.
            Assert.AreEqual(LaunchVerdict.Ok, LaunchSite.Evaluate(hf, null, -2000f, Centre, new Vector3(fwd.X * 2.4f, 0f, fwd.Y * 2.4f), out _));
            Assert.AreEqual(LaunchVerdict.Downwind, LaunchSite.Evaluate(hf, null, -2000f, Centre, new Vector3(fwd.X * 2.6f, 0f, fwd.Y * 2.6f), out _));
        }

        [Test]
        public void FlatGroundNeedsSevenMetresOfHeadwindInTheAnemometerToo()
        {
            var flat = Slope(100f, 0f);
            var site = LaunchSite.Evaluate(flat, null, -2000f, Centre, new Vector3(0f, 0f, -6f), out _);
            Assert.AreEqual(LaunchVerdict.TooFlat, site, "plat, 6 m/s : terrain trop plat");
            var advice = LaunchAdvice.Evaluate(flat, null, -2000f, Centre, new Vector2(0f, -6f), 6f, 60f, out _);
            Assert.AreEqual(LaunchAdviceVerdict.TooWeak, advice, "le conseil dit « trop faible » comme le décollage refuse");
            var ok = LaunchAdvice.Evaluate(flat, null, -2000f, Centre, new Vector2(0f, -8f), 6f, 60f, out _);
            Assert.AreEqual(LaunchAdviceVerdict.Ok, ok, "plat, 8 m/s de face : décollable");
        }
    }
}
