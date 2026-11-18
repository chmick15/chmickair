using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// Tests du Jalon 3 : aérologie et météo (portage de game/tests/test_weather.gd).
    public class WeatherTests
    {
        static RegionData Region => TestData.Region;

        static Weather MakeWeather(string id, float hour, int seed = 1)
        {
            var preset = WeatherPreset.ById(id);
            preset.StartHour = hour;
            return new Weather(Region, preset, seed) { Dynamic = false };
        }

        static float HorizLen(Vector3 v) => new Vector2(v.X, v.Z).Length();

        /// Le vent forcit avec la hauteur au-dessus du sol (loi logarithmique).
        [Test]
        public void Gradient()
        {
            var w = MakeWeather("post_frontal", 11f);
            w.Preset.Turbulence = 0f;
            var p = Region.PoiPosition("atterro_saint_aile");
            float low = HorizLen(w.WindAt(p + new Vector3(0, 2, 0)));
            float mid = HorizLen(w.WindAt(p + new Vector3(0, 30, 0)));
            Assert.That(low < mid * 0.8f, $"gradient : vent à 2 m ({low:F1} m/s) < vent à 30 m ({mid:F1} m/s)");
        }

        [Test]
        public void Diurnal()
        {
            var w10 = MakeWeather("cross_day", 10f);
            var w14 = MakeWeather("cross_day", 14f);
            Assert.That(w10.ThermalStrengthNow() < w14.ThermalStrengthNow() * 0.5f,
                $"cycle diurne : thermiques 10 h ({w10.ThermalStrengthNow():F1}) << 14 h ({w14.ThermalStrengthNow():F1})");
            Assert.That(w10.ConvectionTop() < w14.ConvectionTop(), "cycle diurne : le plafond monte");
        }

        [Test]
        public void ThermalsExistAndDeterministic()
        {
            var a = MakeWeather("cross_day", 14f, 5);
            var b = MakeWeather("cross_day", 14f, 5);
            a.Update(1234.0);
            b.Update(1234.0);
            Assert.That(a.Thermals.Active.Count > 15, $"thermiques : {a.Thermals.Active.Count} actifs à 14 h, journée de cross");
            var pa = new Vector3(1000, 1500, -2000);
            bool same = a.Thermals.Active.Count == b.Thermals.Active.Count && a.WindAt(pa) == b.WindAt(pa);
            Assert.That(same, "thermiques : même graine + même instant → même air (déterminisme)");
            var c = MakeWeather("cross_day", 14f, 6);
            c.Update(1234.0);
            Assert.That(c.Thermals.Active.Count != a.Thermals.Active.Count || c.WindAt(pa) != a.WindAt(pa), "thermiques : autre graine → autre journée");
            // Les déclencheurs privilégient les pentes au soleil, pas la forêt ni l'eau.
            int bad = a.Thermals.Triggers.Count(t => t.H < Region.LakeLevel + 1f);
            Assert.AreEqual(0, bad, "thermiques : aucun déclencheur sur le lac");
        }

        static Thermal Strongest(Weather w)
        {
            Thermal best = null;
            foreach (var th in w.Thermals.Active)
                // Thermique attaché au sol (pied = base) : un thermique détaché a un cœur nul à mi-hauteur, par conception.
                if (th.Top - th.Bottom > 600f && th.Bottom <= th.Base + 0.5f && (best == null || th.Strength > best.Strength))
                    best = th;
            return best;
        }

        /// Ascendance au cœur, descendance autour ; nulle au-dessus du plafond.
        [Test]
        public void ThermalProfile()
        {
            var w = MakeWeather("cross_day", 14f);
            w.Preset.Turbulence = 0f;
            w.Update(2000.0);
            var th = Strongest(w);
            Assert.NotNull(th, "un thermique haut de plus de 600 m");
            float mid = SimMath.Lerp(th.Base, th.Top, 0.5f);
            Vector2 c = ThermalField.CenterAt(th, mid);
            float core = w.Thermals.VerticalAt(new Vector3(c.X, mid, c.Y), true).X;
            float r = th.Radius0 + 0.1f * (mid - th.Base);
            float ring = w.Thermals.VerticalAt(new Vector3(c.X + 1.6f * r, mid, c.Y), true).X;
            float above = w.Thermals.VerticalAt(new Vector3(c.X, th.Ceiling + 200f, c.Y), true).X;
            Assert.That(core > 1.5f, $"thermique : {core:F1} m/s au cœur à mi-hauteur");
            Assert.That(ring < 0f, $"thermique : descendance autour du cœur ({ring:F1} m/s)");
            Assert.That(MathF.Abs(above) < 0.01f, "thermique : rien au-dessus du plafond");
        }

        /// Vent face à une pente : ça monte ; derrière la crête : ça descend.
        [Test]
        public void RidgeLift()
        {
            var w = MakeWeather("post_frontal", 11f);
            w.Preset.Turbulence = 0f;
            w.Preset.ThermalMs = 0f;
            w.Update(0.0);
            float up = 0f, down = 0f;
            Vector2 free = Vector2.Normalize(w.FreeWind(1500f));
            for (int k = 0; k < 400; k++)
            {
                float x = -10000f + (k % 20) * 1000f;
                float z = -10000f + (k / 20) * 1000f;
                Vector2 g = w.LocalGradient(x, z);
                if (g.Length() < 0.4f) continue;
                var p = new Vector3(x, w.GroundHeight(x, z) + 30f, z);
                float v = w.WindAt(p).Y;
                float d = Vector2.Dot(free, g);
                if (d > 0.25f) up = MathF.Max(up, v);
                else if (d < -0.25f) down = MathF.Min(down, v);
            }
            Assert.That(up > 1f, $"relief : portance dynamique au vent (+{up:F1} m/s)");
            Assert.That(down < -1f, $"relief : rabattant sous le vent ({down:F1} m/s)");
        }

        [Test]
        public void VenturiAndFoehn()
        {
            var w = MakeWeather("post_frontal", 11f);
            bool found = false;
            for (int k = 0; k < 900; k++)
            {
                float x = -11000f + (k % 30) * 750f;
                float z = -11000f + (k / 30) * 750f;
                var p = new Vector3(x, w.GroundHeight(x, z) + 40f, z);
                Vector2 horiz = w.FreeWind(p.Y);
                if (w.Venturi(p, horiz, w.GroundHeight(x, z)) > 1.25f) { found = true; break; }
            }
            Assert.That(found, "Venturi : accélération du vent dans un resserrement");
            var f = MakeWeather("foehn", 12f);
            Assert.That(f.ThermalStrengthNow() < 1f && f.Lenticulars().Count > 0, "fœhn : convection étouffée, nuages lenticulaires");
        }

        [Test]
        public void Turbulence()
        {
            var w = MakeWeather("post_frontal", 12f);
            var p = Region.PoiPosition("deco_brise") + new Vector3(0, 40, 0);
            float mn = float.PositiveInfinity, mx = float.NegativeInfinity;
            for (int k = 0; k < 50; k++)
            {
                w.TimeS = k * 0.5;
                float v = w.WindAt(p).Y;
                mn = MathF.Min(mn, v);
                mx = MathF.Max(mx, v);
            }
            Assert.That(mx - mn > 0.5f, $"turbulence : l'air bouge dans le temps (écart {mx - mn:F1} m/s)");
            var calm = MakeWeather("calm", 12f);
            float cmn = float.PositiveInfinity, cmx = float.NegativeInfinity;
            for (int k = 0; k < 50; k++)
            {
                calm.TimeS = k * 0.5;
                float v = calm.WindAt(p).Y;
                cmn = MathF.Min(cmn, v);
                cmx = MathF.Max(cmx, v);
            }
            Assert.That(cmx - cmn < mx - mn, "turbulence : calme plat bien plus calme que la traîne");
        }

        [Test]
        public void Clouds()
        {
            var w = MakeWeather("cross_day", 15f);
            w.Update(3000.0);
            var cl = w.Clouds();
            Assert.That(cl.Count > 3, $"nuages : {cl.Count} cumulus à 15 h, journée de cross");
            bool ok = cl.All(c => MathF.Abs(c.Base - w.ConvectionTop()) < 1f);
            Assert.That(ok, $"nuages : tous à la base des cumulus ({w.ConvectionTop():F0} m)");
            var blue = MakeWeather("blue_morning", 14f);
            blue.Update(3000.0);
            Assert.That(blue.Clouds().Count == 0, "thermiques bleus : pas de nuage");
        }

        // test_flight_in_thermal (enrouler un thermique fait monter) dépend du modèle de vol
        // (Paraglider, WingSpec, FlightBench) : il sera porté avec Sim/Flight/.

        // --- Compléments propres au portage C# -------------------------------------------------

        [Test]
        public void PresetsAndSettings()
        {
            var all = WeatherPreset.All();
            Assert.AreEqual(7, all.Count);   // six préréglages + « soaring » (v15, en fin de liste)
            Assert.AreEqual("soaring", all[6].Id);
            Assert.AreEqual("cross_day", all[1].Id);
            Assert.AreEqual("WX_CROSS_DAY_SUMMARY", all[1].SummaryKey);
            var w = Weather.FromSettings(Region, 1, -1f, true, 3, true);
            Assert.AreEqual(11f, w.Preset.StartHour);
            Assert.AreEqual(0.4f, w.TurbulenceScale);
            var w2 = Weather.FromSettings(Region, 99, 14f, false, 3, false);
            Assert.AreEqual("soaring", w2.Preset.Id);   // indice hors plage : dernier préréglage (soaring, v15)
            Assert.AreEqual(14f, w2.Hour());
        }

        [Test]
        public void StepAdvancesDayAndSun()
        {
            var w = new Weather(Region, WeatherPreset.ById("cross_day"), 1) { DaySpeed = 60f };
            for (int i = 0; i < 120 * 60; i++) w.Step(1f / 120f);   // 60 s ×60 = 1 h simulée
            Assert.AreEqual(12f, w.Hour(), 0.01f);
            Vector3 s13 = MakeWeather("cross_day", 13f).SunDirection();
            Assert.That(s13.Z > 0.9f * new Vector2(s13.X, s13.Z).Length(), "soleil plein sud (+z) à 13 h");
            Assert.That(MakeWeather("cross_day", 8f).SunDirection().X > 0f, "soleil à l'est le matin");
        }

        [Test]
        public void Bulletin()
        {
            var w = MakeWeather("post_frontal", 11.5f);
            var r = WeatherBulletin.Compose(w, Region);
            Assert.AreEqual(11, r.HourH);
            Assert.AreEqual(30, r.Minute);
            Assert.AreEqual(3, r.Winds.Count);
            Assert.AreEqual("BULLETIN_TURB_STRONG", r.TurbulenceKey);
            CollectionAssert.AreEqual(new[] { "BULLETIN_RISK_OVERDEV", "BULLETIN_RISK_WIND" }, r.RiskKeys);
            Assert.That(r.Takeoffs.Count >= 1 && r.Takeoffs.Count <= 2);
            // Vent de nord-ouest (320°) : secteur NO.
            Assert.AreEqual(7, WeatherBulletin.DirIndex(w.FreeWind(1000f)));
            Assert.AreEqual("NW", WeatherBulletin.DirAbbrev(7, "en"));
            Assert.AreEqual("NO", WeatherBulletin.DirAbbrev(7, "fr_FR"));
            Assert.AreEqual(-1, WeatherBulletin.DirIndex(Vector2.Zero));
        }
    }
}
