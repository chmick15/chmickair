using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// Chantier 5 (météo / thermiques) : P1 carte des thermiques actifs, P2 oiseaux, P3 sonde d'air, P7 modes de visualisation.
    /// Tout est une LECTURE de ThermalField : les tests comparent les sorties à la simulation, jamais à des valeurs recopiées.
    public class ThermalAirTests
    {
        static Weather MakeWeather(string id, float hour, int seed, double t)
        {
            var preset = WeatherPreset.ById(id);
            preset.StartHour = hour;
            var w = new Weather(TestData.Region, preset, seed) { Dynamic = false };
            w.Update(t);
            return w;
        }

        static Weather Cross(double t = 1234.0, int seed = 5) => MakeWeather("cross_day", 14f, seed, t);

        // ------------------------------------------------------------------ P1

        [Test]
        public void P1_MapMarks_AreTheThermalFieldAtT()
        {
            var w = Cross();
            var marks = ThermalMarks.Active(w.Thermals);
            Assert.AreEqual(w.Thermals.Active.Count, marks.Count);
            Assert.Greater(marks.Count, 15);
            for (int i = 0; i < marks.Count; i++)
            {
                var t = w.Thermals.Active[i];
                var m = marks[i];
                Assert.AreEqual(t.Id, m.Id);
                Assert.AreEqual(t.X, m.X); Assert.AreEqual(t.Z, m.Z);
                Assert.AreEqual(t.Strength, m.Strength); Assert.AreEqual(t.Radius0, m.Radius0);
                Assert.AreEqual(t.Drift.X, m.DriftX); Assert.AreEqual(t.Drift.Y, m.DriftZ);
                Assert.AreEqual(t.EndAge > 0f, m.Cut, "coupée du sol = EndAge > 0");
                Assert.AreEqual(t.CloudAge > 0f, m.AtCeiling, "plafond atteint = CloudAge > 0");
                // Centre de la colonne : la même formule que ThermalField.CenterAt.
                var c = ThermalField.CenterAt(t, t.Base + 200f);
                var c2 = m.CenterAt(t.Base + 200f);
                Assert.AreEqual(c.X, c2.X, 1e-3f); Assert.AreEqual(c.Y, c2.Y, 1e-3f);
            }
        }

        /// Recette du 23/12/2026 : « quand les thermiques apparaissent, si je vais dedans rien ne se passe ». Toute colonne affichée
        /// porte, au point même où l'écran la dessine, quel que soit le vent du préréglage.
        [Test]
        public void EveryDisplayedColumnLiftsWhereItIsDrawn([Values("blue_morning", "cross_day", "post_frontal", "valley_breeze", "foehn")] string id)
        {
            if (WeatherPreset.ById(id) == null) Assert.Ignore("préréglage absent : " + id);
            int seen = 0;
            foreach (double t in new[] { 600.0, 2400.0, 5000.0 })
            {
                var w = MakeWeather(id, 14f, 5, t);
                foreach (var m in ThermalMarks.Active(w.Thermals))
                {
                    if (m.Top - m.Bottom < 200f) continue;
                    float y = 0.5f * (m.Bottom + m.Top);
                    if ((y - m.Base) / (m.Ceiling - m.Base) > 0.9f) continue;
                    var c = m.CenterAt(y);
                    float lift = w.Thermals.VerticalAt(new Vector3(c.X, y, c.Y), false).X;
                    Assert.Greater(lift, 0.3f * m.Strength, $"{id} t={t} colonne {m.Id} : {lift:F2} m/s au cœur, force {m.Strength:F2}");
                    Assert.LessOrEqual(Vector2.Distance(c, new Vector2(m.X, m.Z)), ThermalField.MaxLean * (y - m.Base) + 1f, "colonne penchée, pas couchée");
                    seen++;
                }
            }
            TestContext.WriteLine($"{id} : {seen} colonnes vérifiées");
        }

        [Test]
        public void P1_MapMarks_FollowTheClock_AndAreDeterministic()
        {
            var a = Cross(1234.0); var b = Cross(1234.0); var later = Cross(1234.0 + 600.0);
            var ma = ThermalMarks.Active(a.Thermals); var mb = ThermalMarks.Active(b.Thermals); var ml = ThermalMarks.Active(later.Thermals);
            CollectionAssert.AreEqual(ma.Select(m => (m.Id, m.Strength, m.Top)), mb.Select(m => (m.Id, m.Strength, m.Top)), "même graine, même instant");
            Assert.AreNotEqual(ma.Select(m => m.Id).ToArray(), ml.Select(m => m.Id).ToArray(), "10 minutes plus tard : l'air a vécu");
        }

        [Test]
        public void P1_ACutColumnIsMarkedCut_AndTheOthersAreNot()
        {
            int cut = 0, live = 0;
            for (int k = 0; k < 40 && cut == 0; k++)
            {
                var w = Cross(900.0 + k * 90.0);
                foreach (var m in ThermalMarks.Active(w.Thermals)) { if (m.Cut) cut++; else live++; }
            }
            Assert.Greater(cut, 0, "une bulle coupée du sol existe dans la journée");
            Assert.Greater(live, 0);
        }

        [Test]
        public void P1_MapShowsTheStrongestColumns_AsASubsetOfTheField()
        {
            var w = Cross();
            var all = ThermalMarks.Active(w.Thermals);
            var top = ThermalMarks.Strongest(all, ThermalMarks.MapMax);
            Assert.AreEqual(ThermalMarks.MapMax, top.Count);
            Assert.Greater(all.Count, top.Count, "la carte ne montre pas tout : elle reste lisible");
            for (int i = 1; i < top.Count; i++) Assert.GreaterOrEqual(top[i - 1].Strength, top[i].Strength);
            float weakestShown = top.Min(m => m.Strength);
            foreach (var m in all.Except(top)) Assert.LessOrEqual(m.Strength, weakestShown, "les colonnes écartées sont les plus faibles");
            foreach (var m in top) Assert.IsTrue(w.Thermals.Active.Any(t => t.Id == m.Id));
        }

        [Test]
        public void P1_ArrowAndMarkerSizes_AreBounded()
        {
            Assert.AreEqual(0f, ThermalMarks.ArrowLengthM(0f, 0f));
            Assert.AreEqual(ThermalMarks.ArrowMinM, ThermalMarks.ArrowLengthM(0.1f, 0f));
            Assert.AreEqual(ThermalMarks.ArrowMaxM, ThermalMarks.ArrowLengthM(30f, 40f));
            Assert.AreEqual(5f, ThermalMarks.MarkerRadiusPx(0f));
            Assert.AreEqual(12f, ThermalMarks.MarkerRadiusPx(99f));
            Assert.Less(ThermalMarks.MarkerRadiusPx(1f), ThermalMarks.MarkerRadiusPx(4f));
        }

        // ------------------------------------------------------------------ P2

        static Vector3 FirstViewer(Weather w)
        {
            var t = w.Thermals.Active.First(x => ThermalBirds.Attracts(x));
            return new Vector3(t.X, t.Base + 200f, t.Z);
        }

        [Test]
        public void P2_Birds_AreDeterministic()
        {
            var a = Cross(); var b = Cross();
            var pa = ThermalBirds.Poses(a.Thermals, 5, 42.5, FirstViewer(a));
            var pb = ThermalBirds.Poses(b.Thermals, 5, 42.5, FirstViewer(b));
            Assert.Greater(pa.Count, 0);
            Assert.AreEqual(pa.Count, pb.Count);
            for (int i = 0; i < pa.Count; i++) { Assert.AreEqual(pa[i].Pos, pb[i].Pos); Assert.AreEqual(pa[i].YawRad, pb[i].YawRad); }
            var pc = ThermalBirds.Poses(a.Thermals, 6, 42.5, FirstViewer(a));
            Assert.IsTrue(pc.Count != pa.Count || pc.Select(p => p.Pos).SequenceEqual(pa.Select(p => p.Pos)) == false, "autre graine : autres oiseaux");
        }

        [Test]
        public void P2_Birds_AreInsideAnActiveThermal_AndInTheLift()
        {
            var w = Cross();
            var viewer = FirstViewer(w);
            int seen = 0;
            foreach (double t in new[] { 0.0, 7.3, 31.0, 100.0, 555.5 })
            {
                var poses = ThermalBirds.Poses(w.Thermals, 5, t, viewer);
                var cols = poses.Select(p => p.ColumnId).Distinct().ToList();
                Assert.LessOrEqual(cols.Count, ThermalBirds.MaxColumns);
                foreach (int id in cols)
                {
                    int n = poses.Count(p => p.ColumnId == id);
                    Assert.That(n >= ThermalBirds.MinBirds && n <= ThermalBirds.MaxBirdsPerColumn, $"3 à 5 oiseaux par colonne ({n})");
                    Assert.AreEqual(n, ThermalBirds.CountFor(5, id));
                }
                foreach (var p in poses)
                {
                    var th = w.Thermals.Active.Single(x => x.Id == p.ColumnId);   // la colonne est active dans la simulation
                    Assert.LessOrEqual(th.EndAge, 0f, "colonne encore nourrie par le sol");
                    Assert.That(p.Pos.Y >= th.Bottom && p.Pos.Y <= th.Top, "à l'intérieur de la hauteur de la colonne");
                    var c = ThermalField.CenterAt(th, p.Pos.Y);
                    float d = Vector2.Distance(new Vector2(p.Pos.X, p.Pos.Z), c);
                    float radius = th.Radius0 + 0.1f * (p.Pos.Y - th.Base);
                    Assert.LessOrEqual(d, radius * 0.66f, "tourne dans le cœur de la colonne");
                    Assert.GreaterOrEqual(d, radius * 0.34f);
                    Assert.Greater(w.Thermals.VerticalAt(p.Pos, w.Preset.Humid).X, 0f, "dans l'ascendance");
                    seen++;
                }
            }
            Assert.Greater(seen, 20);
        }

        [Test]
        public void P2_Birds_RiseWithTheColumn_AndCircleOverTime()
        {
            var w1 = Cross(1234.0);
            var w2 = Cross(1234.0 + 150.0);
            bool compared = false;
            foreach (var t1 in w1.Thermals.Active.Where(ThermalBirds.Attracts))
            {
                var t2 = w2.Thermals.Active.FirstOrDefault(x => x.Id == t1.Id);
                if (t2 == null || !ThermalBirds.Attracts(t2) || t2.Top < t1.Top + 60f || t2.Top >= t2.Ceiling - 1f) continue;
                float y1 = Enumerable.Range(0, 4).Average(k => ThermalBirds.Pose(t1, 5, k, 10.0).Pos.Y);
                float y2 = Enumerable.Range(0, 4).Average(k => ThermalBirds.Pose(t2, 5, k, 10.0).Pos.Y);
                Assert.Greater(y2, y1 + 30f, "les oiseaux montent avec la colonne");
                compared = true;
                break;
            }
            Assert.IsTrue(compared, "une colonne encore en montée existe à 14 h");
            var th = w1.Thermals.Active.First(ThermalBirds.Attracts);
            var a = ThermalBirds.Pose(th, 5, 0, 0.0); var b = ThermalBirds.Pose(th, 5, 0, 3.0);
            Assert.AreNotEqual(a.Pos.X, b.Pos.X, "l'oiseau tourne (position qui change avec le temps)");
            var p15 = ThermalBirds.Pose(th, 5, 0, 15.0 + 7.0 * 0.0);
            Assert.That(Vector3.Distance(new Vector3(a.Pos.X, 0, a.Pos.Z), new Vector3(b.Pos.X, 0, b.Pos.Z)) > 1f);
        }

        // ------------------------------------------------------------------ P3

        [Test]
        public void P3_Probe_ValuesAreThermalFieldValues()
        {
            var w = Cross();
            var th = w.Thermals.Active.First(x => x.EndAge <= 0f && x.Strength > 1f);
            float y = (th.Bottom + th.Top) * 0.5f;
            var c = ThermalField.CenterAt(th, y);
            var pilot = new Vector3(c.X + 10f, y, c.Y - 18f);
            float heading = 1.1f;
            var r = AirProbe.Sample(w.Thermals, pilot, heading, w.Preset.Humid);
            float R(float v) => MathF.Round(v, 1, MidpointRounding.AwayFromZero);
            Assert.AreEqual(R(w.Thermals.VerticalAt(pilot, w.Preset.Humid).X), r.Here);
            foreach (ProbeDir d in Enum.GetValues(typeof(ProbeDir)))
            {
                var p = AirProbe.PointOf(pilot, heading, d);
                Assert.AreEqual(AirProbe.RadiusM, Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(pilot.X, pilot.Z)), 1e-3f, "25 m, comme l'IA");
                Assert.AreEqual(R(w.Thermals.VerticalAt(p, w.Preset.Humid).X), r.Value(d), $"valeur {d} = ThermalField");
            }
        }

        [Test]
        public void P3_Probe_PointsToTheCore()
        {
            var w = Cross();
            var th = w.Thermals.Active.First(x => x.EndAge <= 0f && x.Strength > 1.5f);
            float y = th.Base + 0.55f * (th.Top - th.Base);
            var c = ThermalField.CenterAt(th, y);
            // Cap est (π/2) : devant = est (+x), droite = sud (+z). Le pilote est à 25 m au nord du centre : le centre est à sa droite.
            var pilot = new Vector3(c.X, y, c.Y - 25f);
            var r = AirProbe.Sample(w.Thermals, pilot, MathF.PI / 2f, w.Preset.Humid);
            Assert.AreEqual(ProbeDir.Right, r.Best);
            Assert.IsTrue(r.Worth, $"here {r.Here} f {r.Front} b {r.Back} l {r.Left} r {r.Right} str {th.Strength} rad {th.Radius0}");
            Assert.Greater(r.Right, r.Left);
        }

        [Test]
        public void P3_Probe_CadenceAndDisplayTime()
        {
            var w = Cross();
            var s = new AirProbeState();
            var p = FirstViewer(w);
            Assert.IsFalse(s.Visible(0));
            Assert.IsTrue(s.TryProbe(10.0, w.Thermals, p, 0f, true));
            Assert.IsFalse(s.TryProbe(11.0, w.Thermals, p, 0f, true), "une sonde toutes les 2 s");
            Assert.IsTrue(s.Visible(12.9));
            Assert.IsFalse(s.Visible(13.1), "affichée 3 s");
            Assert.IsTrue(s.TryProbe(12.0, w.Thermals, p, 0f, true));
            Assert.IsTrue(s.Visible(14.9));
        }

        [Test]
        public void P3_Probe_DoesNotChangeTheAir()
        {
            var w = Cross();
            var p = FirstViewer(w);
            var before = w.WindAt(p);
            AirProbe.Sample(w.Thermals, p, 0.3f, true);
            Assert.AreEqual(before, w.WindAt(p), "lecture pure");
        }

        // ------------------------------------------------------------------ P7

        [Test]
        public void P7_Modes_AreFourAndClamped()
        {
            Assert.AreEqual(4, ThermalVizPolicy.ModeCount);
            Assert.AreEqual(ThermalVizMode.Off, ThermalVizPolicy.Clamp(-3));
            Assert.AreEqual(ThermalVizMode.Full, ThermalVizPolicy.Clamp(99));
            Assert.AreEqual(ThermalVizMode.Off, default(ThermalVizMode), "défaut : aucune aide");
            Assert.IsFalse(ThermalVizPolicy.ShowsMarkers(ThermalVizMode.Off));
            Assert.IsTrue(ThermalVizPolicy.ShowsMarkers(ThermalVizMode.Markers));
            Assert.IsFalse(ThermalVizPolicy.ShowsColumns(ThermalVizMode.Markers));
            Assert.IsTrue(ThermalVizPolicy.ShowsColumns(ThermalVizMode.Columns));
            Assert.IsFalse(ThermalVizPolicy.ShowsRingAndEdge(ThermalVizMode.Columns));
            Assert.IsTrue(ThermalVizPolicy.ShowsRingAndEdge(ThermalVizMode.Full));
        }

        [Test]
        public void P7_Accessible_ForcesFull_AndLodSwitchesToMarkersBeyond2km()
        {
            foreach (ThermalVizMode m in Enum.GetValues(typeof(ThermalVizMode)))
            {
                Assert.AreEqual(ThermalVizMode.Full, ThermalVizPolicy.Effective(m, true));
                Assert.AreEqual(m, ThermalVizPolicy.Effective(m, false));
            }
            Assert.IsTrue(ThermalVizPolicy.ColumnAt(ThermalVizMode.Columns, 1999f));
            Assert.IsFalse(ThermalVizPolicy.ColumnAt(ThermalVizMode.Columns, 2001f));
            Assert.IsFalse(ThermalVizPolicy.ColumnAt(ThermalVizMode.Markers, 10f));
        }

        [Test]
        public void P7_Select_SortedByDistance_CappedAt8_FiltersCut_AndIsASubsetOfActive()
        {
            var w = Cross();
            var viewer = FirstViewer(w);
            var near = ThermalVizPolicy.Select(w.Thermals, viewer, true);
            Assert.LessOrEqual(near.Count, ThermalVizPolicy.MaxColumns);
            for (int i = 1; i < near.Count; i++) Assert.LessOrEqual(near[i - 1].DistM, near[i].DistM);
            foreach (var c in near)
            {
                Assert.LessOrEqual(c.DistM, ThermalVizPolicy.RangeM);
                Assert.IsTrue(w.Thermals.Active.Any(t => t.Id == c.Mark.Id), "jamais de colonne absente de la simulation");
            }
            var wide = ThermalVizPolicy.Select(w.Thermals, viewer, true, 1e7f, 1000);
            Assert.AreEqual(w.Thermals.Active.Count, wide.Count);
            Assert.AreEqual(ThermalVizPolicy.MaxColumns, ThermalVizPolicy.Select(w.Thermals, viewer, true, 1e7f).Count, "plafond de 8 colonnes");
            // Filtrage des bulles coupées du sol.
            for (int k = 0; k < 40; k++)
            {
                var w2 = Cross(900.0 + k * 90.0);
                if (!w2.Thermals.Active.Any(t => t.EndAge > 0f)) continue;
                var v2 = new Vector3(0, 1500, 0);
                var withCut = ThermalVizPolicy.Select(w2.Thermals, v2, true, 1e7f, 1000);
                var without = ThermalVizPolicy.Select(w2.Thermals, v2, false, 1e7f, 1000);
                Assert.Less(without.Count, withCut.Count);
                Assert.IsFalse(without.Any(c => c.Mark.Cut));
                return;
            }
            Assert.Fail("aucune bulle coupée trouvée dans la journée");
        }
    
        // ------------------------------------------------------------------ V34 : disponibilité des thermiques

        [Test]
        public void V34_Morning0755_IsNoSun_ForEveryPreset_AndFieldIsEmpty()
        {
            foreach (var id in new[] { "blue_morning", "cross_day", "post_frontal", "valley_breeze", "foehn", "calm", "soaring" })
            {
                if (WeatherPreset.ById(id) == null) continue;
                var w = MakeWeather(id, 7.92f, 5, 100.0);
                Assert.AreEqual(0, w.Thermals.Active.Count, id);
                Assert.AreEqual(ThermalAvail.NoSun, ThermalAvailability.Of(w, new Vector3(0f, 1700f, 0f)), id);
                Assert.AreEqual("THERMAV_NOSUN", ThermalAvailability.KeyOf(ThermalAvail.NoSun));
            }
        }

        [Test]
        public void V34_Noon_IsActive_NearAColumn_AndNoneNearbyFarAway()
        {
            var w = Cross();
            var col = w.Thermals.Active[0];
            Assert.AreEqual(ThermalAvail.Active, ThermalAvailability.Of(w, new Vector3(col.X, col.Base + 100f, col.Z)));
            Assert.AreEqual(ThermalAvail.NoneNearby, ThermalAvailability.Of(w, new Vector3(1e6f, 1500f, 1e6f)));
            Assert.AreEqual("", ThermalAvailability.KeyOf(ThermalAvail.Active));
        }

        [Test]
        public void V34_WeakConvection_IsTooWeak()
        {
            var p = WeatherPreset.ById("cross_day");
            p.StartHour = 10f; p.ThermalMs = 0.8f;   // Diurnal(10 h) = 0,16 : force du jour 0,13 < 0,2
            var w = new Weather(TestData.Region, p, 5) { Dynamic = false };
            w.Update(100.0);
            Assert.AreEqual(ThermalAvail.TooWeak, ThermalAvailability.Of(w, Vector3.Zero));
        }

        [Test]
        public void V34_EmptyField_GivesNoViewsAndNoException()
        {
            var w = MakeWeather("cross_day", 7.92f, 5, 100.0);
            Assert.That(ThermalVizPolicy.Select(w.Thermals, Vector3.Zero, true), Is.Empty);
            Assert.That(ThermalBirds.Poses(w.Thermals, 5, 10.0, Vector3.Zero), Is.Empty);
        }

        [Test]
        public void V34_Probe_Morning_ReadsZeroEverywhere_NotWorth()
        {
            var w = MakeWeather("cross_day", 7.92f, 5, 100.0);
            var r = AirProbe.Sample(w.Thermals, new Vector3(0f, 1700f, 0f), 0f, false);
            Assert.AreEqual(0f, r.Here); Assert.AreEqual(0f, r.Front); Assert.AreEqual(0f, r.Left);
            Assert.IsFalse(r.Worth);
        }

        [Test]
        public void V34_Notice_OncePerFlight_Then60Seconds()
        {
            var n = new ThermalNotice();
            Assert.IsFalse(n.ShouldTell(0, false, true, ThermalAvail.NoSun), "au sol : rien");
            Assert.IsFalse(n.ShouldTell(1, true, false, ThermalAvail.NoSun), "visualisation éteinte : rien");
            Assert.IsFalse(n.ShouldTell(2, true, true, ThermalAvail.Active), "thermique présent : rien");
            Assert.IsTrue(n.ShouldTell(3, true, true, ThermalAvail.NoSun));
            Assert.IsFalse(n.ShouldTell(4, true, true, ThermalAvail.NoSun), "une seule fois par vol");
            n.ShouldTell(5, false, true, ThermalAvail.NoSun);   // posé : le vol suivant peut reparler...
            Assert.IsFalse(n.ShouldTell(10, true, true, ThermalAvail.NoSun), "... mais pas avant 60 s");
            Assert.IsTrue(n.ShouldTell(70, true, true, ThermalAvail.NoSun));
        }
}
}
