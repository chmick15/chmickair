using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using System.Text;
using ChMickair.Sim;

// Outil de cuisson du relief fin (ADR-029).
//   dotnet run -c Release -- --region <dossier> [--factor 4] [--droplets 2500000] [--no-erode]
//                             [--png <fichier.png> --crop <i0>,<j0>,<taille> --px <pixels>] [--no-write]
// Écrit heights_hi.f32 dans le dossier de la région et ajoute/remplace le bloc "hi" de region.json.
// La dune de soaring (Sim/World/SoaringDune.cs) fait partie du relief grossier ; --no-dune l'omet. Hors de sa zone
// (emprise + 100 m), le relief fin précédent est conservé : l'érosion est globale et ne doit pas tout changer.
namespace ChMickair.TerrainBake
{
    static class Program
    {
        static int Main(string[] args)
        {
            string region = null, png = null, crop = null;
            var o = new RefineOptions { Log = Console.WriteLine };
            int pxOut = 1024;
            bool write = true, stationsOnly = false, dune = true;
            string[] localIds = null;
            for (int k = 0; k < args.Length; k++)
            {
                switch (args[k])
                {
                    case "--region": region = args[++k]; break;
                    case "--factor": o.Factor = int.Parse(args[++k]); break;
                    case "--droplets": o.Droplets = int.Parse(args[++k]); break;
                    case "--steps": o.DropletSteps = int.Parse(args[++k]); break;
                    case "--thermal": o.ThermalPasses = int.Parse(args[++k]); break;
                    case "--erodek": o.ErodeK = float.Parse(args[++k], System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--detail": o.DetailAmpMax = float.Parse(args[++k], System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--no-erode": o.Erode = false; break;
                    case "--no-detail": o.Detail = false; break;
                    case "--lambda": o.RidgeLambdaM = float.Parse(args[++k], System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--octaves": o.RidgeOctaves = int.Parse(args[++k]); break;
                    case "--gain": o.RidgeGain = float.Parse(args[++k], System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--talus": o.TalusDeg = float.Parse(args[++k], System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--aniso": o.Anisotropy = float.Parse(args[++k], System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--no-write": write = false; break;
                    case "--no-dune": dune = false; break;
                    case "--local": localIds = args[++k].Split(','); break;   // recalcule seulement autour de ces lieux, hameaux et sentiers (identifiants)
                    case "--stations-only": stationsOnly = true; break;
                    case "--probe": break;
                    case "--png": png = args[++k]; break;
                    case "--crop": crop = args[++k]; break;
                    case "--px": pxOut = int.Parse(args[++k]); break;
                    default: Console.Error.WriteLine("Option inconnue : " + args[k]); return 2;
                }
            }
            if (region == null) { Console.Error.WriteLine("--region requis"); return 2; }
            ChMickair.Sim.SoaringDune.Enabled = dune;   // la dune entre dans le relief grossier (RegionData.FromBytes)
            if (args.Contains("--probe"))
            {
                var r = RegionData.Load(region);
                var h = r.Hf;
                Console.WriteLine($"Hf : N={h.N} sp={h.Spacing} origin=({h.OriginX},{h.OriginZ}) data={h.Data.Length} ; Coarse N={r.Coarse.N} sp={r.Coarse.Spacing}");
                float ex = h.OriginX + h.SizeM, ez = h.OriginZ + h.SizeM;
                Console.WriteLine($"coin : {h.HeightAt(ex, ez)} ; centre : {h.HeightAt(0, 0)}");
                var dp = r.Poi("deco_alpages"); float hd = dp.HeadingDeg * MathF.PI / 180f;
                foreach (var rr in new[] { 60f, 90f, 150f, 300f })
                {
                    float mx = 0; int cnt = 0;
                    for (float x = dp.X - rr; x <= dp.X + rr; x += 3f)
                    for (float z = dp.Z - rr; z <= dp.Z + rr; z += 3f)
                    {
                        if ((x - dp.X) * (x - dp.X) + (z - dp.Z) * (z - dp.Z) > rr * rr) continue;
                        float dd = MathF.Abs(h.HeightAt(x, z) - r.Coarse.HeightAt(x, z)); if (dd > mx) mx = dd; cnt++;
                    }
                    Console.WriteLine($"  écart max fine/grossière dans {rr} m : {mx:0.000000} m ({cnt} points)");
                }
                for (int d = 0; d <= 90; d += 10)
                {
                    float x = dp.X + MathF.Sin(hd) * d, z = dp.Z - MathF.Cos(hd) * d;
                    float a1 = h.HeightAt(x, z), a2 = r.Coarse.HeightAt(x, z);
                    var gf = h.Gradient(x, z); var gc = r.Coarse.Gradient(x, z);
                    Console.WriteLine($"  alpages +{d} m : fine {a1:0.00} grossière {a2:0.00} ; pente fine {MathF.Atan(gf.Length())*180f/MathF.PI:0.00}° grossière {MathF.Atan(gc.Length())*180f/MathF.PI:0.00}° ; dir fine ({gf.X:0.000},{gf.Y:0.000}) grossière ({gc.X:0.000},{gc.Y:0.000})");
                }
                foreach (var p in r.PoisOfType("takeoff"))
                {
                    var gc = r.Coarse.Gradient(p.X, p.Z); var gf = h.Gradient(p.X, p.Z);
                    Console.WriteLine($"{p.Id}: pente déclarée {p.SlopeDeg:0.0}° ; grossière {MathF.Atan(gc.Length()) * 180f / MathF.PI:0.0}° ; fine {MathF.Atan(gf.Length()) * 180f / MathF.PI:0.0}° ; altitude {p.Y:0} / fine {h.HeightAt(p.X, p.Z):0.0} / grossière {r.Coarse.HeightAt(p.X, p.Z):0.0}");
                }
                for (int i = 0; i <= 60; i++) { var v = h.HeightAt(h.OriginX + i * 400f, h.OriginZ + 400f * 60); if (float.IsNaN(v)) { Console.WriteLine("NaN at " + i); break; } }
                return 0;
            }

            if (stationsOnly)
            {
                // Replat des gares seul, sur le relief fin déjà cuit : aucune autre maille ne change.
                var cuit = RegionData.Load(region);
                StationFlatten.Apply(cuit.Hf, StationCentres(cuit));
                var raw = new byte[cuit.Hf.Data.Length * 4];
                Buffer.BlockCopy(cuit.Hf.Data, 0, raw, 0, raw.Length);
                if (write) File.WriteAllBytes(Path.Combine(region, "heights_hi.f32"), raw);
                Console.WriteLine("Gares aplanies (relief fin existant) : " + (write ? "écrit" : "non écrit (--no-write)"));
                return 0;
            }

            string json = File.ReadAllText(Path.Combine(region, "region.json"));
            var coarse = RegionData.FromBytes(json,
                File.ReadAllBytes(Path.Combine(region, "heights.f32")),
                File.ReadAllBytes(Path.Combine(region, "far.f32")),
                File.ReadAllBytes(Path.Combine(region, "forest.u8"))).Coarse;
            Console.WriteLine(dune ? "Dune de soaring : présente dans le relief grossier (RegionData.FromBytes)." : "Cuisson de référence sans dune (--no-dune).");
            var regionData = RegionData.FromBytes(json,
                File.ReadAllBytes(Path.Combine(region, "heights.f32")),
                File.ReadAllBytes(Path.Combine(region, "far.f32")),
                File.ReadAllBytes(Path.Combine(region, "forest.u8")));
            var spec = RefineSpec.FromRegion(regionData);

            var sw = Stopwatch.StartNew();
            var hi = TerrainRefiner.Refine(coarse, spec, o);
            StationFlatten.Apply(hi, StationCentres(regionData));
            string f32Path = Path.Combine(region, "heights_hi.f32");
            // Dune de soaring : l'érosion est globale, donc la cuisson changerait toute la carte. On ne garde le
            // nouveau relief que dans l'emprise de la dune (fondu de SoaringDune.FeatherM) ; ailleurs, le relief fin
            // précédent (heights_hi.f32 existant, avant la dune) est conservé à l'identique.
            // Mode --local : on ne recalcule que autour des lieux et sentiers nommés (fondu) ; ailleurs, le relief fin précédent.
            // Dune de soaring (mode par défaut) : même principe, l'emprise de la dune est recalculée.
            if ((dune || localIds != null) && write && File.Exists(f32Path))
            {
                var prev = File.ReadAllBytes(f32Path);
                if (prev.Length == hi.Data.Length * 4)
                {
                    var before = new float[hi.Data.Length];
                    Buffer.BlockCopy(prev, 0, before, 0, prev.Length);
                    var wl = localIds != null ? LocalWeights(regionData, new HashSet<string>(localIds), hi) : null;
                    int kept = 0;
                    for (int j = 0; j < hi.N; j++)
                    for (int i = 0; i < hi.N; i++)
                    {
                        int k = j * hi.N + i;
                        float w = dune ? SoaringDune.BlendWeight(hi.OriginX + i * hi.Spacing, hi.OriginZ + j * hi.Spacing) : 0f;
                        if (wl != null) w = Math.Max(w, wl[k]);
                        if (w < 1f) kept++;
                        hi.Data[k] = before[k] + w * (hi.Data[k] - before[k]);
                    }
                    Console.WriteLine($"Relief précédent conservé hors emprise ({kept} mailles en fondu ou hors emprise).");
                }
            }
            double secs = sw.Elapsed.TotalSeconds;
            Console.WriteLine($"Relief fin : {hi.N}² points, pas {hi.Spacing} m, cuisson {secs:0.0} s.");
            Stats(coarse, hi);

            if (write)
            {
                string f32 = Path.Combine(region, "heights_hi.f32");
                WriteMeta(Path.Combine(region, "region.json"), hi, o, secs);
                var bytes = new byte[hi.Data.Length * 4];
                Buffer.BlockCopy(hi.Data, 0, bytes, 0, bytes.Length);
                File.WriteAllBytes(f32, bytes);
                Console.WriteLine($"Écrit : {f32} ({bytes.Length / 1048576.0:0.0} Mo), region.json mis à jour.");
            }

            if (png != null)
            {
                int i0 = 0, j0 = 0, size = hi.N;
                if (crop != null)
                {
                    var p = crop.Split(',').Select(int.Parse).ToArray();
                    i0 = p[0]; j0 = p[1]; size = p[2];
                }
                WritePng(png, hi, i0, j0, size, pxOut);
                Console.WriteLine($"Image : {png}");
            }
            return 0;
        }

        /// <summary>Gares du téléphérique (centre xz, axe du sentier voisin) : aplanies par StationFlatten.</summary>
        /// <summary>Poids 0..1 du recalcul local (--local) : 1 au cœur d'un lieu ou d'un hameau nommé, fondu jusqu'à 0 ;
        /// 1 le long d'un sentier nommé (60 m), fondu jusqu'à 0 à 120 m.</summary>
        static float[] LocalWeights(RegionData r, HashSet<string> ids, Heightfield hi)
        {
            var w = new float[hi.Data.Length];
            int n = hi.N;
            void Disk(float cx, float cz, float r0, float r1)
            {
                float outer = r1;
                int i0 = Math.Max(0, (int)Math.Floor((cx - outer - hi.OriginX) / hi.Spacing)), i1 = Math.Min(n - 1, (int)Math.Ceiling((cx + outer - hi.OriginX) / hi.Spacing));
                int j0 = Math.Max(0, (int)Math.Floor((cz - outer - hi.OriginZ) / hi.Spacing)), j1 = Math.Min(n - 1, (int)Math.Ceiling((cz + outer - hi.OriginZ) / hi.Spacing));
                for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float dx = hi.OriginX + i * hi.Spacing - cx, dz = hi.OriginZ + j * hi.Spacing - cz;
                    float f = Fade(MathF.Sqrt(dx * dx + dz * dz), r0, r1);
                    int k = j * n + i;
                    if (f > w[k]) w[k] = f;
                }
            }
            void Corridor(Vector2 a, Vector2 b, float r0, float r1)
            {
                int i0 = Math.Max(0, (int)Math.Floor((MathF.Min(a.X, b.X) - r1 - hi.OriginX) / hi.Spacing)), i1 = Math.Min(n - 1, (int)Math.Ceiling((MathF.Max(a.X, b.X) + r1 - hi.OriginX) / hi.Spacing));
                int j0 = Math.Max(0, (int)Math.Floor((MathF.Min(a.Y, b.Y) - r1 - hi.OriginZ) / hi.Spacing)), j1 = Math.Min(n - 1, (int)Math.Ceiling((MathF.Max(a.Y, b.Y) + r1 - hi.OriginZ) / hi.Spacing));
                var ab = b - a; float L2 = ab.LengthSquared();
                for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    var q = new Vector2(hi.OriginX + i * hi.Spacing, hi.OriginZ + j * hi.Spacing);
                    float t = L2 > 0f ? Math.Clamp(Vector2.Dot(q - a, ab) / L2, 0f, 1f) : 0f;
                    float d = Vector2.Distance(q, a + ab * t);
                    float f = Fade(d, r0, r1);
                    int k = j * n + i;
                    if (f > w[k]) w[k] = f;
                }
            }
            foreach (var p in r.Pois)
                if (ids.Contains(p.Id)) Disk(p.X, p.Z, 260f, 340f);
            foreach (var d in ChMickair.Sim.Hamlets.Defs)
            {
                if (!ids.Contains(d.Id)) continue;
                var poi = r.Poi(d.Poi);
                if (poi == null) { Console.WriteLine("Hameau sans lieu : " + d.Id); continue; }
                float a = d.Deg * MathF.PI / 180f;
                Disk(poi.X + MathF.Sin(a) * d.Dist, poi.Z - MathF.Cos(a) * d.Dist, 320f, 360f);
            }
            foreach (var t in r.Trails)
                if (ids.Contains(t.Id))
                    for (int k = 0; k + 1 < t.Points.Length; k++) Corridor(t.Points[k], t.Points[k + 1], 60f, 120f);
            return w;
        }

        static float Fade(float d, float r0, float r1)
        {
            if (d <= r0) return 1f;
            if (d >= r1) return 0f;
            float t = (d - r0) / (r1 - r0);
            return 1f - t * t * (3f - 2f * t);
        }


        static List<(Vector2 Centre, Vector2 Axis)> StationCentres(RegionData r)
        {
            var (bottom, top) = CableCar.StationSites(r);
            var cable = new CableCar(r);
            var fallbackDown = -cable.DirAt(cable.Length);
            var fallbackUp = cable.DirAt(0f);
            var fu = Vector2.Normalize(new Vector2(fallbackUp.X, fallbackUp.Z));
            var fd = Vector2.Normalize(new Vector2(fallbackDown.X, fallbackDown.Z));
            return new List<(Vector2, Vector2)>
            {
                (bottom, StationFlatten.AxisAt(r, bottom, fu)),
                (top, StationFlatten.AxisAt(r, top, fd)),
            };
        }

        static void Stats(Heightfield c, Heightfield hi)
        {
            float mn = float.MaxValue, mx = float.MinValue; double sum = 0;
            foreach (var h in hi.Data) { mn = Math.Min(mn, h); mx = Math.Max(mx, h); sum += h; }
            Console.WriteLine($"Altitudes : {mn:0} – {mx:0} m (moyenne {sum / hi.Data.Length:0.0}) ; grossier : {c.Data.Min():0} – {c.Data.Max():0} m.");
            // Écart au relief grossier, interpolé sur la grille fine.
            double sq = 0; float maxd = 0;
            int n = hi.N, step = hi.Spacing > 0 ? (c.N - 1) / (hi.N - 1) : 1;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = hi.OriginX + i * hi.Spacing, z = hi.OriginZ + j * hi.Spacing;
                float d = Math.Abs(hi.Data[j * n + i] - c.HeightAt(x, z));
                sq += d * d; if (d > maxd) maxd = d;
            }
            Console.WriteLine($"Écart au grossier : écart type {Math.Sqrt(sq / hi.Data.Length):0.0} m, max {maxd:0} m.");
        }

        static void WriteMeta(string path, Heightfield hi, RefineOptions o, double secs)
        {
            string json = File.ReadAllText(path);
            // Retire un ancien bloc « hi » (objet plat, sans accolade imbriquée), puis l'ajoute en fin d'objet.
            int at = json.IndexOf("\"hi\"", StringComparison.Ordinal);
            if (at >= 0)
            {
                int start = json.LastIndexOf(',', at);
                int end = json.IndexOf('}', at) + 1;
                json = json.Remove(start, end - start);
            }
            int close = json.LastIndexOf('}');
            string body = json.Substring(0, close).TrimEnd();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var block = new StringBuilder();
            block.Append("\t\"hi\": {\n");
            block.Append($"\t\t\"n\": {hi.N},\n");
            block.Append($"\t\t\"spacing\": {hi.Spacing.ToString("0.0###", inv)},\n");
            block.Append($"\t\t\"file\": \"heights_hi.f32\",\n");
            block.Append($"\t\t\"method\": \"TerrainRefiner v1 (ADR-029)\",\n");
            block.Append($"\t\t\"factor\": {o.Factor},\n");
            block.Append($"\t\t\"droplets\": {o.Droplets},\n");
            block.Append($"\t\t\"thermal_passes\": {o.ThermalPasses},\n");
            block.Append($"\t\t\"erode\": {(o.Erode ? "true" : "false")},\n");
            block.Append($"\t\t\"detail_amp_max\": {o.DetailAmpMax.ToString("0.###", inv)},\n");
            block.Append($"\t\t\"seed\": {o.Seed},\n");
            block.Append($"\t\t\"bake_seconds\": {secs.ToString("0", inv)}\n");
            block.Append("\t}");
            // Un bloc « hi » qui se termine par un objet : le JSON reste valide.
            File.WriteAllText(path, body + ",\n" + block + "\n}\n");
        }

        // PNG en niveaux de gris × teinte d'altitude : ombrage du relief (éclairage NO, 45°).
        static void WritePng(string path, Heightfield hf, int i0, int j0, int size, int px)
        {
            int n = hf.N;
            var raw = new byte[(px * 3 + 1) * px];
            float cell = hf.Spacing;
            float cellsPerPx = (float)size / px;
            // Ombrage et teinte, calculés à la résolution de l'image.
            for (int y = 0; y < px; y++)
            {
                raw[y * (px * 3 + 1)] = 0;
                for (int x = 0; x < px; x++)
                {
                    int i = Math.Min(n - 2, Math.Max(1, i0 + (int)((x + 0.5f) * cellsPerPx)));
                    int j = Math.Min(n - 2, Math.Max(1, j0 + (int)((y + 0.5f) * cellsPerPx)));
                    float h = hf.Data[j * n + i];
                    float gx = (hf.Data[j * n + i + 1] - hf.Data[j * n + i - 1]) / (2 * cell);
                    float gz = (hf.Data[(j + 1) * n + i] - hf.Data[(j - 1) * n + i]) / (2 * cell);
                    var nrm = Vector3.Normalize(new Vector3(-gx, 1f, -gz));
                    var light = Vector3.Normalize(new Vector3(-0.6f, 0.7f, -0.4f));
                    float shade = Math.Max(0f, Vector3.Dot(nrm, light)) * 0.85f + 0.15f;
                    float t = Math.Clamp((h - 450f) / 2300f, 0f, 1f);
                    float slope = (float)Math.Sqrt(gx * gx + gz * gz);
                    float rock = Math.Clamp((slope - 0.55f) / 0.35f, 0f, 1f);
                    // Vert alpin → beige sec → roche grise, selon l'altitude et la pente.
                    float r = Lerp3(0.30f, 0.62f, 0.55f, t), g = Lerp3(0.45f, 0.58f, 0.52f, t), b = Lerp3(0.22f, 0.40f, 0.48f, t);
                    r = r + (0.45f - r) * rock; g = g + (0.43f - g) * rock; b = b + (0.42f - b) * rock;
                    int o = y * (px * 3 + 1) + 1 + x * 3;
                    raw[o] = (byte)Math.Clamp(r * shade * 255f, 0, 255);
                    raw[o + 1] = (byte)Math.Clamp(g * shade * 255f, 0, 255);
                    raw[o + 2] = (byte)Math.Clamp(b * shade * 255f, 0, 255);
                }
            }
            using var ms = new MemoryStream();
            using (var z = new ZLibStream(ms, CompressionLevel.Fastest, true)) z.Write(raw, 0, raw.Length);
            var idat = ms.ToArray();
            using var fs = File.Create(path);
            fs.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var ihdr = new byte[13];
            Be32(ihdr, 0, px); Be32(ihdr, 4, px);
            ihdr[8] = 8; ihdr[9] = 2; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
            Chunk(fs, "IHDR", ihdr);
            Chunk(fs, "IDAT", idat);
            Chunk(fs, "IEND", Array.Empty<byte>());
        }

        static float Lerp3(float a, float b, float c, float t) => t < 0.5f ? a + (b - a) * (t * 2f) : b + (c - b) * ((t - 0.5f) * 2f);

        static void Be32(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

        static void Chunk(Stream s, string type, byte[] data)
        {
            var len = new byte[4]; Be32(len, 0, data.Length);
            s.Write(len, 0, 4);
            var td = new byte[4 + data.Length];
            Encoding.ASCII.GetBytes(type).CopyTo(td, 0);
            data.CopyTo(td, 4);
            s.Write(td, 0, td.Length);
            var crc = new byte[4]; Be32(crc, 0, (int)Crc32(td));
            s.Write(crc, 0, 4);
        }

        static uint Crc32(byte[] data)
        {
            uint c = 0xFFFFFFFFu;
            foreach (var b in data)
            {
                c ^= b;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }
            return c ^ 0xFFFFFFFFu;
        }
    }
}
