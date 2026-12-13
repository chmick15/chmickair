using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// v28 : microclimat par décollage, pente mesurée de la fiche de site, conseil de Ramón (météo réelle du jour).
    public class V28ClimateTests
    {
        static RegionData Region => TestData.Region;

        static Weather Make(string id, float hour, int seed = 1)
        {
            var preset = WeatherPreset.ById(id);
            preset.StartHour = hour;
            return new Weather(Region, preset, seed) { Dynamic = false };
        }

        static readonly string[] WhyKeys = { "SITE_WHY_HEAD", "SITE_WHY_SUN", "SITE_WHY_LAKE", "SITE_WHY_GENTLE", "SITE_WHY_CALM" };

        /// Chaque décollage a son caractère : vent moyen et force des thermiques diffèrent d'un site à l'autre.
        [Test]
        public void SitesHaveTheirOwnWindAndThermals()
        {
            var w = Make("cross_day", 14f);
            Assert.That(w.Sites.Count, Is.EqualTo(13), "13 décollages libres (v33 : + Couloir du Speedfly) : un caractère par site");
            var speeds = w.Sites.Select(s => w.SiteMeanWind(s.X, s.Z, 14f).Length()).ToList();
            var thermals = w.Sites.Select(s => s.ThermalMul).ToList();
            TestContext.WriteLine("site : vent 14 h (m/s), facteur thermique, pente mesurée, lac (m)");
            for (int i = 0; i < w.Sites.Count; i++)
                TestContext.WriteLine($"  {w.Sites[i].Id,-20} {speeds[i],5:F2}  {thermals[i],5:F2}  {w.Sites[i].SlopeMeasuredDeg,5:F1}  {w.Sites[i].LakeDistM,6:F0}");
            Assert.That(speeds.Max() - speeds.Min(), Is.GreaterThan(0.3f), "vent moyen : écart mesurable entre sites");
            Assert.That(thermals.Max() - thermals.Min(), Is.GreaterThan(0.3f), "thermiques : écart entre faces sud et nord");
        }

        /// Loin de tout décollage, le vent est celui du relief régional ; près d'un décollage, il change.
        [Test]
        public void MicroclimateActsOnlyNearItsSite()
        {
            var with = Make("post_frontal", 14f);
            var without = Make("post_frontal", 14f);
            without.Sites.Clear();
            var far = new Vector2(-11000f, -11000f);
            var a = with.SiteMeanWind(far.X, far.Y, 14f);
            var b = without.SiteMeanWind(far.X, far.Y, 14f);
            Assert.That(Vector2.Distance(a, b), Is.LessThan(1e-4f), "hors zone (> 1,2 km de tout site) : aucun effet");
            int changed = 0;
            foreach (var s in with.Sites)
            {
                float d = Vector2.Distance(with.SiteMeanWind(s.X, s.Z, 14f), without.SiteMeanWind(s.X, s.Z, 14f));
                if (d > 0.05f) changed++;
            }
            Assert.That(changed, Is.GreaterThanOrEqualTo(6), "au moins la moitié des sites modifient le vent sur place");
        }

        /// Préréglage soaring (brevet de crête) : le microclimat est neutre, le vent de la dune est celui du préréglage.
        [Test]
        public void SoaringPresetKeepsItsDuneWind()
        {
            var with = Make("soaring", 10f);
            var without = Make("soaring", 10f);
            without.Sites.Clear();
            foreach (var s in with.Sites)
            {
                var a = with.SiteMeanWind(s.X, s.Z, 10f);
                var b = without.SiteMeanWind(s.X, s.Z, 10f);
                Assert.That(Vector2.Distance(a, b), Is.LessThan(1e-4f), s.Id);
            }
        }

        /// Même graine et même préréglage : mêmes caractères ; une autre graine change la journée.
        [Test]
        public void SiteCharactersAreDeterministic()
        {
            var a = Make("cross_day", 14f, 5);
            var b = Make("cross_day", 14f, 5);
            var c = Make("cross_day", 14f, 6);
            for (int i = 0; i < a.Sites.Count; i++)
            {
                Assert.That(a.Sites[i].ThermalMul, Is.EqualTo(b.Sites[i].ThermalMul));
                Assert.That(a.SiteMeanWind(a.Sites[i].X, a.Sites[i].Z, 14f), Is.EqualTo(b.SiteMeanWind(b.Sites[i].X, b.Sites[i].Z, 14f)));
            }
            bool otherSeed = false;
            for (int i = 0; i < a.Sites.Count; i++) if (a.Sites[i].ThermalMul != c.Sites[i].ThermalMul) otherSeed = true;
            Assert.That(otherSeed, Is.True, "autre graine → autres variations par site");
        }

        /// Faces au soleil : thermiques plus forts ; faces nord : plus faibles. Le caractère suit la géométrie du cap.
        [Test]
        public void SouthFacesHeatMoreThanNorthFaces()
        {
            var w = Make("cross_day", 14f);
            var acro = w.Site("deco_acro");      // cap 126° : face sud-est
            var school = w.Site("deco_ecole");   // cap 344° : face nord
            Assert.That(acro.SouthFace, Is.GreaterThan(0.3f));
            Assert.That(school.SouthFace, Is.LessThan(-0.3f));
            Assert.That(acro.ThermalMul, Is.GreaterThan(school.ThermalMul));
            Assert.That(w.SiteThermalMul(acro.X, acro.Z), Is.GreaterThan(w.SiteThermalMul(school.X, school.Z)));
        }

        /// École : pente douce, air doux le matin (vent adouci avant 9 h-12 h), plus fort l'après-midi.
        [Test]
        public void SchoolSiteIsGentleInTheMorning()
        {
            var w = Make("cross_day", 14f);
            var school = w.Site("deco_ecole");
            Assert.That(school.MorningCalm, Is.GreaterThan(0f));
            Assert.That(school.WindMul(2f, 8f), Is.LessThan(school.WindMul(2f, 14f)), "matin : vent adouci");
            float morning = w.SiteMeanWind(school.X, school.Z, 8f).Length();
            float afternoon = w.SiteMeanWind(school.X, school.Z, 14f).Length();
            Assert.That(morning, Is.LessThan(afternoon), "le matin, l'école est plus douce que l'après-midi");
        }

        /// Crête du Lac : brise de lac l'après-midi, absente le matin.
        [Test]
        public void LakeBreezeBlowsInTheAfternoonOnly()
        {
            var w = Make("cross_day", 14f);
            var lake = w.Site("deco_crete_lac");
            Assert.That(lake.LakeDistM, Is.LessThan(SiteClimate.LakeSearchM), "un lac est proche de la Crête du Lac");
            float afternoon = lake.LakeBreeze(2f, Weather.DiurnalAt(15f)).Length();
            float morning = lake.LakeBreeze(2f, Weather.DiurnalAt(8f)).Length();
            Assert.That(afternoon, Is.GreaterThan(0.5f), "brise de lac l'après-midi");
            Assert.That(morning, Is.EqualTo(0f), "pas de brise de lac le matin");
            Assert.That(MathF.Abs(new Vector2(lake.BreezeX, lake.BreezeZ).Length() - 1f), Is.LessThan(1e-3f), "direction unitaire");
        }

        /// Pente mesurée sur le terrain (pas celle du fichier) : l'école mesure environ 9°, non 10,6° déclaré.
        [Test]
        public void SiteCardUsesTheMeasuredSlope()
        {
            var w = Make("cross_day", 14f);
            var school = w.Site("deco_ecole");
            Assert.That(school.SlopeMeasuredDeg, Is.InRange(7.5f, 10.5f), "pente mesurée de la pente-école");
            Assert.That(school.SlopeMeasuredDeg, Is.Not.EqualTo(Region.Poi("deco_ecole").SlopeDeg).Within(0.05f));
            foreach (var poi in Region.PoisOfType("takeoff"))
                Assert.That(w.Site(poi.Id).SlopeMeasuredDeg, Is.GreaterThan(0f), poi.Id);
        }

        /// Caractère lisible : au moins un trait, une meilleure heure et un niveau connus.
        [Test]
        public void EverySiteHasACharacterCard()
        {
            var w = Make("cross_day", 14f);
            foreach (var s in w.Sites)
            {
                Assert.That(s.TraitKeys(), Is.Not.Empty, s.Id);
                Assert.That(new[] { "SITE_BEST_MORNING", "SITE_BEST_LAKE", "SITE_BEST_SUN", "SITE_BEST_MIDDAY" }, Does.Contain(s.BestHourKey()), s.Id);
                Assert.That(new[] { "SITE_LEVEL_EASY", "SITE_LEVEL_MID", "SITE_LEVEL_HARD" }, Does.Contain(s.LevelKey()), s.Id);
            }
            Assert.That(w.Site("deco_ecole").LevelKey(), Is.EqualTo("SITE_LEVEL_EASY"), "l'école est un site débutant");
            Assert.That(w.Site("deco_ecole").BestHourKey(), Is.EqualTo("SITE_BEST_MORNING"), "l'école se fréquente le matin");
        }

        /// Ramón : un site praticable avec le vent du modèle, une raison connue, et le même choix à chaque appel.
        [Test]
        public void RamonRecommendsAFlyableSiteWithAReason()
        {
            int withSite = 0, total = 0;
            foreach (var id in new[] { "cross_day", "post_frontal", "valley_breeze", "blue_morning", "soaring" })
                foreach (float hr in new[] { 10f, 13f, 16f })
                {
                    var w = Make(id, hr);
                    var f = RamonForecast.Compose(w, Region);
                    var again = RamonForecast.Compose(w, Region);
                    Assert.That(again.BestSiteId, Is.EqualTo(f.BestSiteId), $"{id} {hr} h : choix déterministe");
                    total++;
                    if (f.BestSiteId == "") continue;
                    withSite++;
                    var poi = Region.Poi(f.BestSiteId);
                    Assert.That(poi.Type, Is.EqualTo("takeoff"));
                    Assert.That(poi.Secret, Is.False, "un décollage secret n'est pas conseillé");
                    var wind = WeatherBulletin.SiteWind(w, Region, poi);
                    var verdict = LaunchSite.Evaluate(Region.Hf, null, Region.LakeLevel,
                                                      new Vector3(poi.X, Region.Hf.HeightAt(poi.X, poi.Z), poi.Z), wind, out _);
                    Assert.That(verdict, Is.EqualTo(LaunchVerdict.Ok), $"{id} {hr} h : {poi.Id} est praticable avec le vent du site");
                    Assert.That(WhyKeys, Does.Contain(f.ReasonKey), $"{id} {hr} h : raison connue");
                }
            Assert.That(withSite, Is.GreaterThanOrEqualTo(total * 2 / 3), "Ramón trouve presque toujours un site praticable");
        }

        /// Ramón lit la vraie météo : son vent est celui que calcule le bulletin au décollage de la Crête du Lac,
        /// et le plafond est celui du modèle à l'heure du conseil.
        [Test]
        public void RamonReadsTheRealWeather()
        {
            var w = Make("post_frontal", 13f);
            var f = RamonForecast.Compose(w, Region);
            var v = WeatherBulletin.SiteWind(w, Region, Region.Poi(RamonForecast.RamonSite));
            Assert.That(f.Wind.X, Is.EqualTo(v.X).Within(1e-5f));
            Assert.That(f.Wind.Y, Is.EqualTo(v.Z).Within(1e-5f));
            Assert.That(f.CeilingM, Is.EqualTo(w.ConvectionTop()).Within(1e-3f));
            Assert.That(f.ThermalMaxMs, Is.EqualTo(w.Preset.ThermalMs));
        }
    }
}
