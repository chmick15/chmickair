using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using NUnit.Framework;
namespace ChMickair.Sim.Tests
{
    [Explicit]
    public class ZzSpeedflyDecoScan
    {
        const float Dt = 1f / 120f;
        static float SlopeDeg(Vector2 g) => MathF.Atan(g.Length()) * 180f / MathF.PI;

        public struct R { public float T, Air, MinAgl; public bool Fail; public string Why; }

        /// Start at (sx, sz) facing heading; after takeoff hold heading by weight shift arms up, watch `watchS` s.
        public static R Sim(float sx, float sz, float headDeg, string preset, float kg, float brake, float watchS)
        {
            var r = TestData.Region;
            var p = WeatherPreset.ById(preset);
            var inv = new Inventory();
            var spec = WingRange.SpecOf("chmick_cometa", "M");
            var pg = new Paraglider(spec, r.Hf, new Weather(r, p, 1) { Dynamic = false })
            { LakeLevel = r.LakeLevel, Obstacles = LayoutTestData.Layout.Obstacles, PilotMass = GearLoadout.SimPilotMass(inv, kg) };
            pg.Harness = ShopCatalog.HarnessOf(inv);
            float h = headDeg * MathF.PI / 180f;
            var pos = new Vector3(sx, r.Hf.HeightAt(sx, sz), sz);
            if (!(pg.SpreadNow(pos, h) || pg.PrepareLaunch(pos, h))) return new R { Fail = true, Why = "spread", T = -1 };
            var fc = new FlightControls();
            var res = new R { T = -1f, MinAgl = 999f };
            for (float t = 0f; t < 40f; t += Dt)
            {
                bool flying = res.T >= 0f;
                bool temper = pg.CurrentState == Paraglider.State.Inflating && pg.InflationRate > 0.9f;
                fc.Apply(pg, Dt, false, new FlightInput { MoveForward = !flying || t < res.T + 1.5f ? 1f : 0f, BrakesBothKey = temper });
                if (pg.CurrentState == Paraglider.State.Ground && brake > 0f) pg.CmdBrakeLeft = pg.CmdBrakeRight = brake;
                if (flying && t > res.T + 1.5f)
                {
                    float err = TaskRules.WrapDeg(headDeg - pg.HeadingDeg);
                    pg.WeightShift = SimMath.Clamp(err / 60f - pg.TurnRateDeg * 0.02f, -0.4f, 0.4f);
                    pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
                }
                pg.Step(Dt);
                if (!flying && pg.CurrentState == Paraglider.State.Flying) { res.T = t; res.Air = pg.Airspeed * 3.6f; }
                if (res.T >= 0f && t > res.T + 0.3f)
                {
                    if (pg.CurrentState != Paraglider.State.Flying) { res.Fail = true; res.Why = pg.CurrentState.ToString(); break; }
                    res.MinAgl = MathF.Min(res.MinAgl, pg.HeightAboveGround());
                }
                if (pg.CurrentState == Paraglider.State.Crashed) { res.Fail = true; res.Why = "crash"; break; }
                if (!flying && t > 22f) { res.Fail = true; res.Why = "notakeoff"; break; }
                if (flying && t > res.T + watchS) break;
            }
            return res;
        }


        static Heightfield Profile(float startDeg, params (float len, float deg)[] segs)
        {
            const int n = 401; const float sp = 2.5f, ox = -500f;
            var d = new float[n * n];
            for (int i = 0; i < n; i++)
            {
                float x = ox + i * sp, y = x < 0f ? -x * MathF.Tan(startDeg * MathF.PI / 180f) : 0f, x0 = 0f;
                if (x > 0f)
                    foreach (var (len, deg) in segs)
                    {
                        float dx = MathF.Min(x - x0, len); if (dx <= 0f) break;
                        y -= dx * MathF.Tan(deg * MathF.PI / 180f); x0 += len;
                    }
                for (int j = 0; j < n; j++) d[j * n + i] = 1000f + y;
            }
            return Heightfield.FromArrays(ox, ox, sp, n, d);
        }

        static string Synth(Heightfield hf, float wind, float kg, float brake)
        {
            var spec = WingRange.SpecOf("chmick_cometa", "M");
            var inv = new Inventory();
            var pg = new Paraglider(spec, hf, new UniformWindAtmosphere(new Vector3(-wind, 0f, 0f))) { PilotMass = GearLoadout.SimPilotMass(inv, kg) };
            pg.Harness = ShopCatalog.HarnessOf(inv);
            float h = MathF.PI / 2f; var pos = new Vector3(-12f, hf.HeightAt(-12f, 0f), 0f);
            if (!(pg.SpreadNow(pos, h) || pg.PrepareLaunch(pos, h))) return "spread?";
            var fc = new FlightControls(); float T = -1f, minAgl = 999f, air = 0f, x = 0f;
            for (float t = 0f; t < 30f; t += Dt)
            {
                bool flying = T >= 0f;
                bool temper = pg.CurrentState == Paraglider.State.Inflating && pg.InflationRate > 0.9f;
                fc.Apply(pg, Dt, false, new FlightInput { MoveForward = !flying || t < T + 1.5f ? 1f : 0f, BrakesBothKey = temper });
                if (pg.CurrentState == Paraglider.State.Ground && brake > 0f) pg.CmdBrakeLeft = pg.CmdBrakeRight = brake;
                if (flying && t > T + 1.5f) { pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f; pg.WeightShift = 0f; }
                pg.Step(Dt);
                if (!flying && pg.CurrentState == Paraglider.State.Flying) { T = t; air = pg.Airspeed * 3.6f; x = pg.PilotWorldPosition().X; }
                if (T >= 0f && t > T + 0.3f) { if (pg.CurrentState != Paraglider.State.Flying) return $"envol {T:F1} s x {x:F0} {air:F0} km/h puis {pg.CurrentState} à {t - T:F1} s, x {pg.PilotWorldPosition().X:F0}"; minAgl = MathF.Min(minAgl, pg.HeightAboveGround()); }
                if (!flying && t > 22f) return $"pas d'envol, x {pg.PilotWorldPosition().X:F0}, air {pg.Airspeed * 3.6f:F0}";
                if (flying && t > T + 8f) break;
            }
            return $"OK envol {T:F1} s x {x:F0} {air:F0} km/h, agl mini {minAgl:F1}, V {pg.Airspeed * 3.6f:F0}";
        }

        [Test]
        public void Synthetic()
        {
            foreach (var segs in new[] {
                new[] { (2000f, 25f) }, new[] { (2000f, 30f) }, new[] { (2000f, 35f) }, new[] { (2000f, 40f) } })
            {
                foreach (float sd in new[] { 0f, 15f, segs[0].Item2 })
              {
                var hf = Profile(sd, segs);
                foreach (float w in new[] { 0f, 2f })
                    foreach (float kg in new[] { 55f, 80f, 110f })
                        foreach (float b in new[] { 0f, 0.25f })
                            TestContext.WriteLine($"dep {sd} {string.Join("+", segs.Select(s => $"{s.Item1:F0}m@{s.Item2:F0}"))} vent {w} {kg} kg frein {b} : {Synth(hf, w, kg, b)}");
              }
            }
        }



        [Test]
        public void Diag()
        {
            var r = TestData.Region;
            var site = r.Poi(StageCatalog.SpeedflySiteId);
            float h = site.HeadingDeg * MathF.PI / 180f;
            var f = new Vector2(MathF.Sin(h), -MathF.Cos(h)); var rt = new Vector2(-f.Y, f.X);
            var o = new Vector2(site.X, site.Z);
            var sb = new System.Text.StringBuilder();
            for (float a = 200f; a <= 320f; a += 5f)
            {
                sb.Append($"{a,5:F0}:");
                for (float l = -20f; l <= 20f; l += 5f)
                {
                    var q = o + f * a + rt * l;
                    float maxp = 0f;
                    for (int k = 0; k < 9; k++) { float x = q.X, z = q.Y; if (k > 0) { double an = (k - 1) * Math.PI / 4.0; x += 4.5f * (float)Math.Cos(an); z += 4.5f * (float)Math.Sin(an); } maxp = MathF.Max(maxp, SlopeDeg(r.Hf.Gradient(x, z))); }
                    sb.Append($" [{SlopeDeg(r.Hf.Gradient(q.X, q.Y)),2:F0}/{SlopeDeg(r.Coarse.Gradient(q.X, q.Y)),2:F0} m{maxp,2:F0} d{r.Hf.HeightAt(q.X, q.Y) - r.Coarse.HeightAt(q.X, q.Y),4:F1}]");
                }
                var g = o + f * a;
                sb.AppendLine($"  sol {r.Hf.HeightAt(g.X, g.Y):F1}");
            }
            TestContext.WriteLine(sb.ToString());
        }


        [TestCase(97f, 0f), TestCase(102f, -16f), TestCase(114f, -17f), TestCase(-23f, 28f), TestCase(0f, 0f), TestCase(265f, 0f)]
        public void Detail(float a, float l)
        {
            var r = TestData.Region;
            var site = r.Poi(StageCatalog.SpeedflySiteId);
            float headDeg = site.HeadingDeg, h = headDeg * MathF.PI / 180f;
            var f = new Vector2(MathF.Sin(h), -MathF.Cos(h)); var rt = new Vector2(-f.Y, f.X);
            var o = new Vector2(site.X, site.Z);
            var lines = new System.Collections.Concurrent.ConcurrentBag<string>();
            var jobs = new List<(string, float, float)>();
            foreach (var pr in new[] { "calm", "blue_morning", "valley_breeze", "soaring" }) foreach (var kg in new[] { 55f, 80f, 110f }) foreach (var b in new[] { 0f, 0.25f }) jobs.Add((pr, kg, b));
            Parallel.ForEach(jobs, j =>
            {
                var sb = new System.Text.StringBuilder($"{j.Item1,-13} {j.Item2,4} kg frein {j.Item3:F2} :");
                foreach (var (back, side) in new[] { (12f, 0f), (12f, 4f), (12f, -4f), (8.5f, 0f), (15.5f, 0f) })
                {
                    var s = o + f * (a - back) + rt * (l + side);
                    var res = Sim(s.X, s.Y, headDeg, j.Item1, j.Item2, j.Item3, 10f);
                    sb.Append(res.Fail ? $" [{res.Why} {res.T:F1}]" : $" [{res.T:F1}s {res.Air:F0}km/h agl{res.MinAgl:F1}]");
                }
                lines.Add(sb.ToString());
            });
            TestContext.WriteLine($"point a {a} l {l}");
            foreach (var x in lines.OrderBy(x => x)) TestContext.WriteLine(x);
        }


        /// Verrou de décollage de la cuisson (TerrainRefiner, KeepSlope) : fine = grossière dans 120 m, fondu à 150 m. En place ; renvoie la sauvegarde.
        public static List<(int k, float v)> Lock(RegionData r, float cx, float cz)
        {
            var hf = r.Hf; var saved = new List<(int, float)>();
            int i0 = (int)((cx - 160f - hf.OriginX) / hf.Spacing), i1 = (int)((cx + 160f - hf.OriginX) / hf.Spacing);
            int j0 = (int)((cz - 160f - hf.OriginZ) / hf.Spacing), j1 = (int)((cz + 160f - hf.OriginZ) / hf.Spacing);
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                float x = hf.OriginX + i * hf.Spacing, z = hf.OriginZ + j * hf.Spacing;
                float d = MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                if (d >= 150f) continue;
                float w = d <= 120f ? 1f : 1f - SimMath.Smoothstep(120f, 150f, d);
                int k = j * hf.N + i; saved.Add((k, hf.Data[k]));
                hf.Data[k] = hf.Data[k] + w * (r.Coarse.HeightAt(x, z) - hf.Data[k]);
            }
            return saved;
        }
        public static void Restore(RegionData r, List<(int k, float v)> saved) { foreach (var (k, v) in saved) r.Hf.Data[k] = v; }

        [Test]
        public void Scan3()
        {
            var r = TestData.Region;
            var site = r.Poi(StageCatalog.SpeedflySiteId);
            float headDeg = site.HeadingDeg, h = headDeg * MathF.PI / 180f;
            var f = new Vector2(MathF.Sin(h), -MathF.Cos(h)); var rt = new Vector2(-f.Y, f.X);
            var o = new Vector2(site.X, site.Z);
            var jobs = new List<(string, float, float, float, float)>();
            foreach (var pr in new[] { "calm", "blue_morning", "valley_breeze", "soaring" }) foreach (var kg in new[] { 110f, 55f, 80f }) foreach (var b in new[] { 0f, 0.25f })
                foreach (var (back, side) in new[] { (12f, 0f), (12f, 4f), (12f, -4f), (8.5f, 0f), (15.5f, 0f) }) jobs.Add((pr, kg, b, back, side));
            var screen = jobs.Where(j => j.Item1 == "calm" && j.Item4 == 12f && j.Item5 == 0f).ToList();
            for (float a = 222.5f; a <= 250f; a += 2.5f)
                for (float l = -25f; l <= -5f; l += 2.5f)
                {
                    var q = o + f * a + rt * l;
                    var saved = Lock(r, q.X, q.Y);
                    try
                    {
                        var wind = new Vector3(-f.X * 8f, 0f, -f.Y * 8f);
                        var v = LaunchSite.Evaluate(r.Hf, LayoutTestData.Layout.Obstacles, r.LakeLevel, new Vector3(q.X, r.Hf.HeightAt(q.X, q.Y) + 1f, q.Y), wind, out _);
                        if (v != LaunchVerdict.Ok) { continue; }
                        int bad = 0;
                        Parallel.ForEach(screen, j => { var s0 = o + f * (a - j.Item4) + rt * (l + j.Item5); var res = Sim(s0.X, s0.Y, headDeg, j.Item1, j.Item2, j.Item3, 10f); if (res.Fail || res.T > 20f) System.Threading.Interlocked.Increment(ref bad); });
                        if (bad > 0) { TestContext.WriteLine($"a {a,5:F0} l {l,4:F0} : écran calme {screen.Count - bad}/{screen.Count}"); continue; }
                        var bag = new System.Collections.Concurrent.ConcurrentBag<(bool ok, float T, float agl, string d)>();
                        Parallel.ForEach(jobs, j => { var s0 = o + f * (a - j.Item4) + rt * (l + j.Item5); var res = Sim(s0.X, s0.Y, headDeg, j.Item1, j.Item2, j.Item3, 10f);
                            bag.Add((!res.Fail && res.T <= 20f, res.T, res.MinAgl, $"{j.Item1} {j.Item2} {j.Item3} ({j.Item4},{j.Item5}) {res.Why} {res.T:F1}")); });
                        int ok = bag.Count(x => x.ok);
                        float worst = bag.Where(x => x.ok).Select(x => x.T).DefaultIfEmpty(0).Max();
                        float minAgl = bag.Where(x => x.ok).Select(x => x.agl).DefaultIfEmpty(0).Min();
                        TestContext.WriteLine($"a {a,5:F0} l {l,4:F0} ({q.X:F1}, {q.Y:F1}) sol {r.Hf.HeightAt(q.X, q.Y):F1} pente {SlopeDeg(r.Hf.Gradient(q.X, q.Y)):F1} : {ok}/{bag.Count} pire {worst:F1} s agl mini {minAgl:F1} ; " + string.Join(" ", bag.Where(x => !x.ok).Take(4).Select(x => "[" + x.d + "]")));
                    }
                    finally { Restore(r, saved); }
                }
        }

        [Test]
        public void Scan2()
        {
            var r = TestData.Region;
            var site = r.Poi(StageCatalog.SpeedflySiteId);
            float headDeg = site.HeadingDeg;
            float h = headDeg * MathF.PI / 180f;
            var f = new Vector2(MathF.Sin(h), -MathF.Cos(h)); var rt = new Vector2(-f.Y, f.X);
            var o = new Vector2(site.X, site.Z);
            var tgt = o + f * 1075f; float gT = r.GroundAt(tgt.X, tgt.Y);
            var cands = new List<(float a, float l, float sf, float sc)>();
            for (float a = -30f; a <= 470f; a += 1f)
                for (float l = -40f; l <= 40f; l += 1f)
                {
                    var q = o + f * a + rt * l;
                    var gf = r.Hf.Gradient(q.X, q.Y); var gc = r.Coarse.Gradient(q.X, q.Y);
                    if (MathF.Abs(SlopeDeg(gf) - SlopeDeg(gc)) > 1.8f) continue;
                    if (MathF.Abs(r.Hf.HeightAt(q.X, q.Y) - r.Coarse.HeightAt(q.X, q.Y)) >= 0.45f) continue;
                    var wind = new Vector3(-f.X * 8f, 0f, -f.Y * 8f);
                    if (LaunchSite.Evaluate(r.Hf, LayoutTestData.Layout.Obstacles, r.LakeLevel, new Vector3(q.X, r.Hf.HeightAt(q.X, q.Y) + 1f, q.Y), wind, out _) != LaunchVerdict.Ok) continue;
                    cands.Add((a, l, SlopeDeg(gf), SlopeDeg(gc)));
                }
            TestContext.WriteLine($"candidats : {cands.Count}");
            var results = new (float a, float l, int ok, int n, float worstT, float minAgl, string why, float sf, float sc)[cands.Count];
            var presets = new[] { "calm", "blue_morning", "valley_breeze", "soaring" };
            var kgs = new[] { 110f, 55f, 80f };
            var brakes = new[] { 0f, 0.25f };
            var offs = new[] { (12f, 0f), (12f, 4f), (12f, -4f), (8.5f, 0f), (15.5f, 0f), (9f, 3f), (15f, -3f) };
            Parallel.For(0, cands.Count, i =>
            {
                var (a, l, sf, sc) = cands[i];
                int ok = 0, n = 0; float worst = 0f, minAgl = 999f; string why = "";
                foreach (var pr in presets) foreach (var kg in kgs) foreach (var b in brakes) foreach (var (back, side) in offs)
                {
                    var s = o + f * (a - back) + rt * (l + side);
                    var res = Sim(s.X, s.Y, headDeg, pr, kg, b, 10f);
                    n++;
                    if (!res.Fail && res.T >= 0f && res.T <= 20f) { ok++; worst = MathF.Max(worst, res.T); minAgl = MathF.Min(minAgl, res.MinAgl); }
                    else if (why.Length < 200) why += $"[{pr} {kg} {b} ({back},{side}) {res.Why} T{res.T:F1}]";
                    if (n - ok > 12) goto done;
                }
                done:
                results[i] = (a, l, ok, n, worst, minAgl, why, sf, sc);
            });
            foreach (var x in results.OrderByDescending(x => x.ok).ThenBy(x => MathF.Abs(x.l)).ThenBy(x => x.worstT).Take(60))
            {
                var q = o + f * x.a + rt * x.l; float g = r.Hf.HeightAt(q.X, q.Y);
                float len = 1075f - x.a, drop = g - gT;
                TestContext.WriteLine($"a {x.a,6:F1} l {x.l,5:F1} ({q.X:F1}, {q.Y:F1}) alt {g:F1} pente {x.sf:F1}/{x.sc:F1} : {x.ok}/{x.n} pire {x.worstT:F1} s, agl mini {x.minAgl:F1} ; couloir {len:F0} m, {drop:F0} m, {MathF.Atan(drop / len) * 180f / MathF.PI:F1}° ; {x.why}");
            }
        }

        [Test]
        public void Scan()
        {
            var r = TestData.Region;
            var site = r.Poi(StageCatalog.SpeedflySiteId);
            float headDeg = site.HeadingDeg;
            float h = headDeg * MathF.PI / 180f;
            var f = new Vector2(MathF.Sin(h), -MathF.Cos(h)); var rt = new Vector2(-f.Y, f.X);
            var o = new Vector2(site.X, site.Z);
            var cands = new List<(float a, float l)>();
            for (float a = -30f; a <= 450f; a += 5f)
                for (float l = -50f; l <= 50f; l += 5f)
                {
                    var q = o + f * a + rt * l;
                    var gf = r.Hf.Gradient(q.X, q.Y); var gc = r.Coarse.Gradient(q.X, q.Y);
                    cands.Add((a, l));
                }
            TestContext.WriteLine($"candidats : {cands.Count}");
            var results = new (float a, float l, int ok, int n, float worstT, float minAgl, string why)[cands.Count];
            var presets = new[] { "calm", "blue_morning", "valley_breeze" };
            var kgs0 = 0;
            var kgs = new[] { 110f, 55f, 80f };
            var brakes = new[] { 0f, 0.25f };
            var offs = new[] { (12f, 0f), (12f, 3.5f), (12f, -3.5f), (8.5f, 0f), (15.5f, 0f) };
            Parallel.For(0, cands.Count, i =>
            {
                var (a, l) = cands[i];
                int ok = 0, n = 0; float worst = 0f, minAgl = 999f; string why = "";
                foreach (var pr in presets) foreach (var kg in kgs) foreach (var b in brakes) foreach (var (back, side) in offs)
                {
                    var s = o + f * (a - back) + rt * (l + side);
                    var res = Sim(s.X, s.Y, headDeg, pr, kg, b, 8f);
                    n++;
                    if (!res.Fail && res.T >= 0f && res.T <= 15f) { ok++; worst = MathF.Max(worst, res.T); minAgl = MathF.Min(minAgl, res.MinAgl); }
                    else if (why == "") why = $"{pr} {kg} {b} ({back},{side}) {res.Why} T{res.T:F1}";
                    if (n - ok > 3) goto done;
                }
                done:
                results[i] = (a, l, ok, n, worst, minAgl, why);
            });
            foreach (var x in results.OrderByDescending(x => x.ok).ThenBy(x => x.worstT).Take(60))
                TestContext.WriteLine($"a {x.a,6:F1} l {x.l,5:F1} : {x.ok}/{x.n} pire {x.worstT:F1} s, agl mini {x.minAgl:F1} ; {x.why}");
        }
    }
}
