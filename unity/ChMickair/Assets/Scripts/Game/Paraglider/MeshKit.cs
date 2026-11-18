using System;
using System.Collections.Generic;
using UnityEngine;

// Petit atelier de maillage procédural (voile, pilote, sellette, élévateurs).
// Tout est construit par code : aucun asset externe.
namespace ChMickair.Game.Glider
{
    public sealed class MeshKit
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        readonly List<int>[] _tris;
        public int Sub;   // sous-maillage courant (= matériau)

        public MeshKit(int submeshes = 1)
        {
            _tris = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) _tris[i] = new List<int>();
        }

        public void Clear()
        {
            V.Clear();
            UV.Clear();
            foreach (var t in _tris) t.Clear();
        }

        public int Add(Vector3 p, Vector2 uv)
        {
            V.Add(p);
            UV.Add(uv);
            return V.Count - 1;
        }

        public void Tri(int a, int b, int c)
        {
            var t = _tris[Sub];
            t.Add(a); t.Add(b); t.Add(c);
        }

        /// <summary>Quadrilatère a-b-c-d (ordre de parcours de la face).</summary>
        public void Quad(int a, int b, int c, int d)
        {
            Tri(a, b, c);
            Tri(a, c, d);
        }

        /// <summary>Grille de sommets (rangées × colonnes), relie les quads.</summary>
        public void GridFaces(int start, int rows, int cols, bool flip)
        {
            for (int r = 0; r < rows - 1; r++)
            for (int c = 0; c < cols - 1; c++)
            {
                int a = start + r * cols + c, b = a + 1, d = a + cols, e = d + 1;
                if (flip) Quad(a, d, e, b); else Quad(a, b, e, d);
            }
        }

        // ------------------------------------------------------------------
        // Primitives
        // ------------------------------------------------------------------

        static float SPow(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);

        /// <summary>Point d'une super-ellipse (exposant 2 = ellipse, plus = plus carré).</summary>
        public static Vector2 SuperEllipse(float t, float rx, float ry, float exponent)
        {
            float e = 2f / exponent;
            return new Vector2(rx * SPow(Mathf.Cos(t), e), ry * SPow(Mathf.Sin(t), e));
        }

        /// <summary>Extrusion de sections (super-ellipses) le long d'un chemin. Chaque section i :
        /// centre, axe « droite » (rx), axe « haut » (ry), rayons. Fermée aux deux bouts si demandé.</summary>
        public void Loft(IList<Vector3> centers, IList<Vector3> rights, IList<Vector3> ups, IList<Vector2> radii,
                         int seg, float exponent = 2f, bool capStart = true, bool capEnd = true)
        {
            int n = centers.Count;
            int start = V.Count;
            for (int i = 0; i < n; i++)
            {
                for (int s = 0; s <= seg; s++)
                {
                    float t = s * Mathf.PI * 2f / seg;
                    var q = SuperEllipse(t, radii[i].x, radii[i].y, exponent);
                    Add(centers[i] + rights[i] * q.x + ups[i] * q.y, new Vector2(s / (float)seg, i / (float)(n - 1)));
                }
            }
            int cols = seg + 1;
            for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < seg; s++)
            {
                int a = start + i * cols + s, b = a + 1, d = a + cols, e = d + 1;
                Quad(a, b, e, d);
            }
            if (capStart) Cap(start, seg, centers[0], false);
            if (capEnd) Cap(start + (n - 1) * cols, seg, centers[n - 1], true);
        }

        void Cap(int ring, int seg, Vector3 center, bool end)
        {
            int c = Add(center, new Vector2(0.5f, 0.5f));
            for (int s = 0; s < seg; s++)
            {
                if (end) Tri(c, ring + s, ring + s + 1);
                else Tri(c, ring + s + 1, ring + s);
            }
        }

        /// <summary>Extrusion le long de l'axe local +Z (membres) : rayons (rx, ry) aux positions z.</summary>
        public void LoftZ(IList<float> zs, IList<Vector2> radii, int seg, float exponent = 2f, IList<Vector2> offsets = null,
                          bool capStart = true, bool capEnd = true)
        {
            var c = new List<Vector3>();
            var r = new List<Vector3>();
            var u = new List<Vector3>();
            for (int i = 0; i < zs.Count; i++)
            {
                var o = offsets != null ? offsets[i] : Vector2.zero;
                c.Add(new Vector3(o.x, o.y, zs[i]));
                r.Add(Vector3.right);
                u.Add(Vector3.up);
            }
            Loft(c, r, u, radii, seg, exponent, capStart, capEnd);
        }

        /// <summary>Ellipsoïde (latitudes en degrés : on peut n'en garder qu'une calotte).
        /// latMinFn(longitude rad) permet une découpe variable (casque ouvert devant).</summary>
        public void Ellipsoid(Vector3 c, Vector3 r, Quaternion q, int seg = 24, int rings = 16,
                              float latMin = -90f, float latMax = 90f, Func<float, float> latMinFn = null,
                              float exponent = 2f, float lonStart = 0f, float lonEnd = Mathf.PI * 2f)
        {
            int start = V.Count;
            for (int i = 0; i <= rings; i++)
            {
                float f = i / (float)rings;
                for (int s = 0; s <= seg; s++)
                {
                    float lon = lonStart + s * (lonEnd - lonStart) / seg;
                    float lo = latMinFn != null ? latMinFn(lon) : latMin;
                    float lat = Mathf.Lerp(lo, latMax, f) * Mathf.Deg2Rad;
                    float e = 2f / exponent;
                    float cl = SPow(Mathf.Cos(lat), e), sl = SPow(Mathf.Sin(lat), e);
                    // longitude 0 = +Z (avant), π/2 = +X (droite)
                    var p = new Vector3(r.x * cl * SPow(Mathf.Sin(lon), e), r.y * sl, r.z * cl * SPow(Mathf.Cos(lon), e));
                    Add(c + q * p, new Vector2(s / (float)seg, f));
                }
            }
            int cols = seg + 1;
            for (int i = 0; i < rings; i++)
            for (int s = 0; s < seg; s++)
            {
                int a = start + i * cols + s, b = a + 1, d = a + cols, e = d + 1;
                Quad(a, b, e, d);
            }
        }

        public void Sphere(Vector3 c, float r, int seg = 16, int rings = 10)
            => Ellipsoid(c, new Vector3(r, r, r), Quaternion.identity, seg, rings);

        /// <summary>Boîte à coins arrondis (super-ellipsoïde).</summary>
        public void RoundBox(Vector3 c, Vector3 half, Quaternion q, float exponent = 6f, int seg = 20, int rings = 12)
            => Ellipsoid(c, half, q, seg, rings, -90f, 90f, null, exponent);

        public void Box(Vector3 c, Vector3 half, Quaternion q)
        {
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var f in n)
            {
                Vector3 a = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 b = Vector3.Cross(f, a);
                Vector3 fc = Vector3.Scale(f, half);
                Vector3 aa = Vector3.Scale(a, half), bb = Vector3.Scale(b, half);
                int i0 = Add(c + q * (fc - aa - bb), new Vector2(0, 0));
                int i1 = Add(c + q * (fc + aa - bb), new Vector2(1, 0));
                int i2 = Add(c + q * (fc + aa + bb), new Vector2(1, 1));
                int i3 = Add(c + q * (fc - aa + bb), new Vector2(0, 1));
                Quad(i0, i1, i2, i3);
            }
        }

        /// <summary>Cylindre (ou cône tronqué) entre deux points.</summary>
        public void Cylinder(Vector3 a, Vector3 b, float ra, float rb, int seg = 12, bool caps = true)
        {
            var d = b - a;
            var f = d.normalized;
            var right = Vector3.Cross(f, Mathf.Abs(f.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var up = Vector3.Cross(f, right);
            Loft(new[] { a, b }, new[] { right, right }, new[] { up, up }, new[] { new Vector2(ra, ra), new Vector2(rb, rb) }, seg, 2f, caps, caps);
        }

        /// <summary>Tore (anneaux, maillons, mousquetons) dans le plan XY local de q ; stretchY allonge l'anneau.</summary>
        public void Torus(Vector3 c, Quaternion q, float R, float r, int segR = 24, int segr = 8, float stretchY = 1f)
        {
            int start = V.Count;
            for (int i = 0; i <= segR; i++)
            {
                float u = i * Mathf.PI * 2f / segR;
                var center = new Vector3(Mathf.Cos(u) * R, Mathf.Sin(u) * R * stretchY, 0f);
                var outward = new Vector3(Mathf.Cos(u), Mathf.Sin(u) * stretchY, 0f).normalized;
                for (int j = 0; j <= segr; j++)
                {
                    float v = j * Mathf.PI * 2f / segr;
                    var p = center + outward * (Mathf.Cos(v) * r) + Vector3.forward * (Mathf.Sin(v) * r);
                    Add(c + q * p, new Vector2(i / (float)segR, j / (float)segr));
                }
            }
            int cols = segr + 1;
            for (int i = 0; i < segR; i++)
            for (int j = 0; j < segr; j++)
            {
                int a = start + i * cols + j, b = a + 1, d = a + cols, e = d + 1;
                Quad(a, d, e, b);
            }
        }

        /// <summary>Sangle plate le long d'un chemin : n = normale « extérieure » de la sangle à chaque point.</summary>
        public void Strap(IList<Vector3> path, IList<Vector3> normals, float width, float thickness)
        {
            var c = new List<Vector3>();
            var r = new List<Vector3>();
            var u = new List<Vector3>();
            var rad = new List<Vector2>();
            for (int i = 0; i < path.Count; i++)
            {
                var t = (i < path.Count - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1]).normalized;
                var n = Vector3.ProjectOnPlane(normals[i], t).normalized;
                var w = Vector3.Cross(n, t).normalized;
                c.Add(path[i]);
                r.Add(w);
                u.Add(n);
                rad.Add(new Vector2(width * 0.5f, thickness * 0.5f));
            }
            Loft(c, r, u, rad, 8, 6f, true, true);
        }

        public Mesh ToMesh(Mesh m = null)
        {
            if (m == null)
            {
                m = new Mesh();
                m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }
            else m.Clear();
            m.SetVertices(V);
            m.SetUVs(0, UV);
            m.subMeshCount = _tris.Length;
            for (int i = 0; i < _tris.Length; i++) m.SetTriangles(_tris[i], i, false);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
