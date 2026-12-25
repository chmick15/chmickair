using System;
using System.Numerics;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// Cobra dans la vraie météo (hors de V29CobraTests, que sim-tests-flight compile sans la météo).
    public class CobraWeatherTests
    {
        /// Recette du 23/12/2026 : « le cobra ne fonctionne pas ». Sur la Crête du Soaring, météo « Soaring », il doit être permis
        /// la plupart du temps, puis mener à l'envol.
        [Test]
        public void Cobra_IsAllowedAtTheSoaringRidge()
        {
            var region = TestData.Region;
            var site = region.Pois.Find(p => p.Id == "deco_soaring");
            var w = new Weather(region, WeatherPreset.ById("soaring"), 1) { Dynamic = false };
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), w);
            var pos = new Vector3(site.X, region.GroundAt(site.X, site.Z), site.Z);
            int ok = 0, n = 0; float sum = 0f;
            for (double t = 0; t < 600; t += 10) { w.Update(t); if (pg.CobraVerdictAt(pos, site.HeadingDeg * SimMath.Deg2Rad + MathF.PI, out float head) == CobraVerdict.Ok) ok++; sum += head; n++; }
            TestContext.WriteLine($"cobra permis {ok}/{n}, vent de dos moyen {sum / n:F1} m/s");
            Assert.That(ok, Is.GreaterThan(n * 3 / 4), $"cobra permis {ok}/{n}, vent de dos moyen {sum / n:F1} m/s");
        }
    }
}
