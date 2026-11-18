using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

// Toutes les données d'une région cuite hors-ligne : relief, relief lointain,
// forêt, points d'intérêt et sentiers. Aucune dépendance au rendu.
// Fichiers : region.json, heights.f32, far.f32, forest.u8 (mêmes formats que
// la version Godot, générés par tools/bake_region.sh).
namespace ChMickair.Sim
{
    public sealed class Poi
    {
        public string Id = "", Name = "", Type = "";   // Type : village | landing | summit | takeoff
        public float X, Y, Z;
        public bool Secret;
        public float HeadingDeg, SlopeDeg, Radius;
        public Dictionary<string, object> Raw = new Dictionary<string, object>();
    }

    public sealed class Trail
    {
        public string Id = "", Name = "", From = "", To = "";
        public float LengthM, AscentM, DescentM;
        public Vector2[] Points = Array.Empty<Vector2>();   // (x, z)
    }

    /// <summary>Tracé urbain (rues, rampe, place, enclos) : kind = road | plaza | yard. Route : largeur (m) ; place : rayon ; enclos : polygone fermé.</summary>
    public sealed class StreetLine
    {
        public string Kind = "";
        public float Width;
        public Vector2[] Points = Array.Empty<Vector2>();   // (x, z)
    }

    public sealed class RegionData
    {
        public string Id = "", Name = "";
        public float LakeLevel;
        /// <summary>Relief utilisé par la simulation et le rendu : le relief fin (6,25 m) s'il existe, sinon le grossier.</summary>
        public Heightfield Hf = new Heightfield();
        /// <summary>Relief grossier (25 m) : base de la forêt et de la météo, et source de l'affinage (ADR-029).</summary>
        public Heightfield Coarse = new Heightfield();
        public Heightfield Far = new Heightfield();
        public byte[] Forest = Array.Empty<byte>();   // densité 0..255, même maille que Hf
        public List<Poi> Pois = new List<Poi>();
        public List<Trail> Trails = new List<Trail>();
        /// <summary>Rues et enclos (region.json « streets ») : peinture du sol seulement, aucune collision.</summary>
        public List<StreetLine> Streets = new List<StreetLine>();
        readonly Dictionary<string, Poi> _poiIndex = new Dictionary<string, Poi>();

        /// <summary>Charge depuis un dossier (natif, tests). Le relief fin (heights_hi.f32) est lu s'il est déclaré dans region.json.</summary>
        public static RegionData Load(string dir)
        {
            string json = File.ReadAllText(Path.Combine(dir, "region.json"));
            byte[] hi = null;
            string hiPath = Path.Combine(dir, "heights_hi.f32");
            if (json.Contains("\"hi\"") && File.Exists(hiPath)) hi = File.ReadAllBytes(hiPath);
            return FromBytes(json,
                             File.ReadAllBytes(Path.Combine(dir, "heights.f32")),
                             File.ReadAllBytes(Path.Combine(dir, "far.f32")),
                             File.ReadAllBytes(Path.Combine(dir, "forest.u8")),
                             hi);
        }

        /// <summary>Construit depuis le contenu des fichiers (Web : chargés par requête).
        /// `heightsHi` : relief fin (n × n float32, bloc `hi` de region.json) ; null = relief grossier seul.</summary>
        public static RegionData FromBytes(string json, byte[] heights, byte[] far, byte[] forest, byte[] heightsHi = null)
        {
            var meta = (Dictionary<string, object>)MiniJson.Parse(json);
            var r = new RegionData
            {
                Id = MiniJson.S(meta, "id"),
                Name = MiniJson.S(meta, "name"),
                LakeLevel = MiniJson.F(meta, "lake_level"),
                Forest = forest,
            };
            r.Coarse = Heightfield.FromArrays(MiniJson.F(meta, "origin_x"), MiniJson.F(meta, "origin_z"),
                MiniJson.F(meta, "spacing"), (int)MiniJson.F(meta, "n"), Heightfield.FloatsFromBytes(heights));
            // Dune de soaring (v15) : posée sur le relief grossier, qui sert de base à tout le reste.
            if (SoaringDune.Enabled) SoaringDune.Apply(r.Coarse);
            if (SoaringDune.Enabled && SoaringDune.ClearForest && forest.Length == r.Coarse.N * r.Coarse.N)
                SoaringDune.ClearForestCells(forest, r.Coarse.N, r.Coarse.OriginX, r.Coarse.OriginZ, r.Coarse.Spacing);
            r.Hf = r.Coarse;
            if (heightsHi != null && meta.TryGetValue("hi", out var hiObj))
            {
                var hm = (Dictionary<string, object>)hiObj;
                r.Hf = Heightfield.FromArrays(MiniJson.F(meta, "origin_x"), MiniJson.F(meta, "origin_z"),
                    MiniJson.F(hm, "spacing"), (int)MiniJson.F(hm, "n"), Heightfield.FloatsFromBytes(heightsHi));
            }
            var fm = (Dictionary<string, object>)meta["far"];
            r.Far = Heightfield.FromArrays(MiniJson.F(fm, "origin_x"), MiniJson.F(fm, "origin_z"),
                MiniJson.F(fm, "spacing"), (int)MiniJson.F(fm, "n"), Heightfield.FloatsFromBytes(far));
            foreach (Dictionary<string, object> p in (List<object>)meta["pois"])
            {
                var poi = new Poi
                {
                    Id = MiniJson.S(p, "id"), Name = MiniJson.S(p, "name"), Type = MiniJson.S(p, "type"),
                    X = MiniJson.F(p, "x"), Y = MiniJson.F(p, "y"), Z = MiniJson.F(p, "z"),
                    Secret = MiniJson.B(p, "secret"), HeadingDeg = MiniJson.F(p, "heading_deg"),
                    SlopeDeg = MiniJson.F(p, "slope_deg"), Radius = MiniJson.F(p, "radius"), Raw = p,
                };
                r.Pois.Add(poi);
                r._poiIndex[poi.Id] = poi;
            }
            foreach (Dictionary<string, object> t in (List<object>)meta["trails"])
            {
                var flat = (List<object>)t["points"];
                var pts = new Vector2[flat.Count / 2];
                for (int k = 0; k < pts.Length; k++) pts[k] = new Vector2((float)(double)flat[2 * k], (float)(double)flat[2 * k + 1]);
                r.Trails.Add(new Trail
                {
                    Id = MiniJson.S(t, "id"), Name = MiniJson.S(t, "name"), From = MiniJson.S(t, "from"), To = MiniJson.S(t, "to"),
                    LengthM = MiniJson.F(t, "length_m"), AscentM = MiniJson.F(t, "ascent_m"), DescentM = MiniJson.F(t, "descent_m"),
                    Points = pts,
                });
            }
            if (meta.TryGetValue("streets", out var sto))
                foreach (Dictionary<string, object> st in (List<object>)sto)
                {
                    var flat = (List<object>)st["points"];
                    var pts = new Vector2[flat.Count / 2];
                    for (int k = 0; k < pts.Length; k++) pts[k] = new Vector2((float)Convert.ToDouble(flat[2 * k]), (float)Convert.ToDouble(flat[2 * k + 1]));
                    r.Streets.Add(new StreetLine { Kind = MiniJson.S(st, "kind"), Width = MiniJson.F(st, "width"), Points = pts });
                }
            return r;
        }

        /// <summary>Densité de forêt interpolée (0..1), sur la grille grossière (forest.u8 est à 25 m).</summary>
        public float ForestDensity(float x, float z)
        {
            int n = Coarse.N;
            float fx = SimMath.Clamp((x - Coarse.OriginX) / Coarse.Spacing, 0f, n - 1f);
            float fz = SimMath.Clamp((z - Coarse.OriginZ) / Coarse.Spacing, 0f, n - 1f);
            int i = Math.Min((int)fx, n - 2), j = Math.Min((int)fz, n - 2);
            float u = fx - i, v = fz - j;
            float top = SimMath.Lerp(Forest[j * n + i], Forest[j * n + i + 1], u);
            float bot = SimMath.Lerp(Forest[(j + 1) * n + i], Forest[(j + 1) * n + i + 1], u);
            return SimMath.Lerp(top, bot, v) / 255f;
        }

        /// <summary>Altitude du sol, y compris hors de la grille détaillée (relief lointain).</summary>
        public float GroundAt(float x, float z)
        {
            float h = Hf.Contains(x, z) ? Hf.HeightAt(x, z) : (Far.Contains(x, z) ? Far.HeightAt(x, z) : 500f);
            return MathF.Max(h, LakeLevel);
        }

        /// <summary>Distance (m) du point (x, z) au tracé de sentier le plus proche (force brute avec filtre par
        /// boîte englobante : quelques milliers de segments). Renvoie `cap` si rien n'est plus proche que `cap`.</summary>
        public float TrailDistance(float x, float z, float cap = 1e6f)
        {
            float best = cap;
            var p = new Vector2(x, z);
            foreach (var t in Trails)
            {
                var pts = t.Points;
                for (int k = 0; k + 1 < pts.Length; k++)
                {
                    var a = pts[k]; var b = pts[k + 1];
                    if (MathF.Max(a.X, b.X) + best < x || MathF.Min(a.X, b.X) - best > x) continue;
                    if (MathF.Max(a.Y, b.Y) + best < z || MathF.Min(a.Y, b.Y) - best > z) continue;
                    var ab = b - a;
                    float len2 = Vector2.Dot(ab, ab);
                    float u = len2 > 1e-9f ? SimMath.Clamp(Vector2.Dot(p - a, ab) / len2, 0f, 1f) : 0f;
                    float d = Vector2.Distance(p, a + ab * u);
                    if (d < best) best = d;
                }
            }
            return best;
        }

        public Poi Poi(string id) => _poiIndex.TryGetValue(id, out var p) ? p : null;

        public Vector3 PoiPosition(string id)
        {
            var p = Poi(id) ?? throw new KeyNotFoundException("Lieu inconnu : " + id);
            return new Vector3(p.X, Hf.HeightAt(p.X, p.Z), p.Z);
        }

        public List<Poi> PoisOfType(string type) => Pois.FindAll(p => p.Type == type);
    }
}
