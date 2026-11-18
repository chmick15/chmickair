using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Atelier de maillage des bâtiments (chalets, église, gares, pylônes, petits objets).
//
// Explication
// -----------
// Chaque face reçoit des coordonnées de texture EN MÈTRES, projetées sur son
// plan : u horizontal (vers la droite quand on regarde la face), v vers le haut
// (ou le long d'un « fil » donné : grain du bois d'une poutre, pente d'un toit).
// Le matériau fixe ensuite la taille d'un motif (1 / taille en m). Résultat :
// les planches, pierres et ardoises ont la même taille réelle partout, sans
// étirement, quelle que soit la pièce.
// Les faces sont plates (sommets non partagés entre faces : arêtes nettes),
// sauf les solides de révolution (bulbe, roues) lissés.
// Un sous-maillage par matériau (BMat) ; ToMesh calcule aussi les tangentes
// (indispensables aux cartes de normales).
namespace ChMickair.Game.Buildings
{
    /// <summary>Matériaux des bâtiments (un sous-maillage chacun).</summary>
    public enum BMat
    {
        Stone, Plaster, WoodH, WoodH2, WoodV, Beam, RoofSlate, RoofMetal, RoofRed,
        Glass, Frame, ShutterGreen, ShutterRed, ShutterNatural, MetalGrey, Tin, Steel,
        Concrete, Yellow, Red, White, Dark, Water, Sign, SignCable, Count
    }

    public sealed class BMesh
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int>[] _t = new List<int>[(int)BMat.Count];

        /// <summary>Repère courant (rotation + translation) appliqué à tout ce qui est ajouté.</summary>
        public Matrix4x4 M = Matrix4x4.identity;
        /// <summary>Décalage des UV (évite que deux maisons voisines aient le même motif).</summary>
        public Vector2 UvOffset;

        public int VertexCount => _v.Count;

        public BMesh()
        {
            for (int i = 0; i < _t.Length; i++) _t[i] = new List<int>();
        }

        Vector3 P(Vector3 p) => M.MultiplyPoint3x4(p);
        Vector3 D(Vector3 d) => M.MultiplyVector(d);

        // ------------------------------------------------------------------ faces planes

        /// <summary>Axes (u, v) d'une face de normale n ; v suit le « fil » g projeté sur la face.</summary>
        static void Axes(Vector3 n, Vector3? grain, out Vector3 u, out Vector3 v)
        {
            Vector3 g = grain ?? (Mathf.Abs(n.y) > 0.92f ? Vector3.forward : Vector3.up);
            v = g - n * Vector3.Dot(g, n);
            if (v.sqrMagnitude < 1e-6f) v = Vector3.ProjectOnPlane(Vector3.forward, n);
            v.Normalize();
            u = Vector3.Cross(n, v);
        }

        /// <summary>Polygone convexe (points déjà dans le repère final), normale sortante n.</summary>
        void PolyRaw(IList<Vector3> pts, Vector3 n, BMat m, Vector3? grain, bool swapUv)
        {
            int c = pts.Count;
            if (c < 3) return;
            // Ordre des sommets : sens horaire vu de l'extérieur (convention Unity).
            var e = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]);
            bool flip = Vector3.Dot(e, n) < 0f;
            Axes(n, grain, out var u, out var v);
            int start = _v.Count;
            for (int i = 0; i < c; i++)
            {
                var p = pts[i];
                var uv = new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)) + UvOffset;
                if (swapUv) uv = new Vector2(uv.y, -uv.x);
                _v.Add(p);
                _n.Add(n);
                _uv.Add(uv);
            }
            var t = _t[(int)m];
            for (int i = 1; i < c - 1; i++)
            {
                if (flip) { t.Add(start); t.Add(start + i + 1); t.Add(start + i); }
                else { t.Add(start); t.Add(start + i); t.Add(start + i + 1); }
            }
        }

        /// <summary>Polygone convexe dans le repère courant, normale sortante n (repère courant).</summary>
        public void Poly(IList<Vector3> pts, Vector3 n, BMat m, Vector3? grain = null, bool swapUv = false)
        {
            var w = new Vector3[pts.Count];
            for (int i = 0; i < w.Length; i++) w[i] = P(pts[i]);
            PolyRaw(w, D(n).normalized, m, grain.HasValue ? D(grain.Value) : (Vector3?)null, swapUv);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, BMat m, Vector3? grain = null, bool swapUv = false)
            => Poly(new[] { a, b, c, d }, n, m, grain, swapUv);

        /// <summary>Normale d'un quadrilatère, orientée du côté de `outside`.</summary>
        public static Vector3 NormalOf(Vector3 a, Vector3 b, Vector3 c, Vector3 outside)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            return Vector3.Dot(n, outside) < 0f ? -n : n;
        }

        // ------------------------------------------------------------------ solides

        /// <summary>Hexaèdre à 8 sommets : 0-3 face « basse » (y−), 4-7 face « haute » (y+), même ordre.
        /// mats : [haut, bas, côtés]. Faces orientées depuis le centre.</summary>
        public void Hexa(Vector3[] c, BMat top, BMat bottom, BMat sides, Vector3? grain = null, bool skipBottom = false)
        {
            var center = Vector3.zero;
            foreach (var p in c) center += p;
            center /= 8f;
            void F(int a, int b, int cc, int d, BMat m)
            {
                var fc = (c[a] + c[b] + c[cc] + c[d]) * 0.25f;
                var n = NormalOf(c[a], c[b], c[cc], fc - center);
                Poly(new[] { c[a], c[b], c[cc], c[d] }, n, m, grain);
            }
            F(4, 5, 6, 7, top);
            if (!skipBottom) F(0, 1, 2, 3, bottom);
            F(0, 1, 5, 4, sides);
            F(1, 2, 6, 5, sides);
            F(2, 3, 7, 6, sides);
            F(3, 0, 4, 7, sides);
        }

        /// <summary>Pavé centré en c, demi-dimensions h, tourné de r (repère courant).</summary>
        public void Box(Vector3 c, Vector3 h, BMat m, Quaternion? r = null, Vector3? grain = null, bool skipBottom = false, BMat? top = null)
        {
            var q = r ?? Quaternion.identity;
            var k = new Vector3[8];
            int i = 0;
            foreach (float y in new[] { -1f, 1f })
            {
                k[i++] = c + q * new Vector3(-h.x, y * h.y, -h.z);
                k[i++] = c + q * new Vector3(h.x, y * h.y, -h.z);
                k[i++] = c + q * new Vector3(h.x, y * h.y, h.z);
                k[i++] = c + q * new Vector3(-h.x, y * h.y, h.z);
            }
            Hexa(k, top ?? m, m, m, grain, skipBottom);
        }

        /// <summary>Pavé de min à max (axes du repère courant).</summary>
        public void BoxMinMax(Vector3 min, Vector3 max, BMat m, Vector3? grain = null, bool skipBottom = false, BMat? top = null)
            => Box((min + max) * 0.5f, (max - min) * 0.5f, m, null, grain, skipBottom, top);

        /// <summary>Poutre de section w × h (h selon `up`) de a à b ; le fil du bois suit la poutre.</summary>
        public void Beam(Vector3 a, Vector3 b, float w, float h, BMat m, Vector3? up = null)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            var f = d / len;
            var upv = up ?? (Mathf.Abs(f.y) > 0.95f ? Vector3.forward : Vector3.up);
            var r = Quaternion.LookRotation(f, upv);
            Box((a + b) * 0.5f, new Vector3(w * 0.5f, h * 0.5f, len * 0.5f), m, r, f);
        }

        /// <summary>Prisme droit : contour convexe (x, y) dans le plan (right, up), extrudé de `depth` selon `fwd`
        /// à partir de `origin` (face avant en origin + fwd·depth).</summary>
        public void Extrude(IList<Vector2> outline, Vector3 origin, Vector3 right, Vector3 up, Vector3 fwd, float depth, BMat m, Vector3? grain = null)
        {
            int c = outline.Count;
            var back = new Vector3[c];
            var front = new Vector3[c];
            for (int i = 0; i < c; i++)
            {
                back[i] = origin + right * outline[i].x + up * outline[i].y;
                front[i] = back[i] + fwd * depth;
            }
            Poly(front, fwd, m, grain);
            Poly(back, -fwd, m, grain);
            var center = origin + fwd * depth * 0.5f;
            for (int i = 0; i < c; i++)
            {
                int j = (i + 1) % c;
                var mid = (back[i] + back[j]) * 0.5f + fwd * depth * 0.5f;
                var n = NormalOf(back[i], back[j], front[j], mid - center - fwd * Vector3.Dot(mid - center, fwd));
                Quad(back[i], back[j], front[j], front[i], n, m, grain);
            }
        }

        /// <summary>Solide de révolution autour de l'axe y passant par `center` : profil (rayon, hauteur)
        /// du bas vers le haut. `smooth` : normales lissées autour de l'axe (sinon facettes).</summary>
        public void Revolve(IList<Vector2> profile, int seg, Vector3 center, BMat m, bool smooth = true, float phase = 0f, bool capBottom = false)
        {
            int n = profile.Count;
            var vlen = new float[n];
            for (int i = 1; i < n; i++) vlen[i] = vlen[i - 1] + Vector2.Distance(profile[i], profile[i - 1]);
            float rmax = 0f;
            foreach (var p in profile) rmax = Mathf.Max(rmax, p.x);
            float circ = 2f * Mathf.PI * Mathf.Max(rmax, 0.05f);
            var t = _t[(int)m];
            for (int i = 0; i < n - 1; i++)
            {
                var p0 = profile[i];
                var p1 = profile[i + 1];
                var tan = (p1 - p0).normalized;
                var pn = new Vector2(tan.y, -tan.x);   // normale du profil (vers l'extérieur)
                for (int s = 0; s < seg; s++)
                {
                    float a0 = phase + s * 2f * Mathf.PI / seg, a1 = phase + (s + 1) * 2f * Mathf.PI / seg;
                    Vector3 Dir(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var d0 = Dir(a0);
                    var d1 = Dir(a1);
                    var q = new[]
                    {
                        center + d0 * p0.x + Vector3.up * p0.y,
                        center + d1 * p0.x + Vector3.up * p0.y,
                        center + d1 * p1.x + Vector3.up * p1.y,
                        center + d0 * p1.x + Vector3.up * p1.y,
                    };
                    var nn = new[] { d0 * pn.x + Vector3.up * pn.y, d1 * pn.x + Vector3.up * pn.y };
                    var dm = Dir((a0 + a1) * 0.5f);
                    var flat = dm * pn.x + Vector3.up * pn.y;
                    int start = _v.Count;
                    float u0 = s * circ / seg, u1 = (s + 1) * circ / seg;
                    var uvs = new[] { new Vector2(u0, vlen[i]), new Vector2(u1, vlen[i]), new Vector2(u1, vlen[i + 1]), new Vector2(u0, vlen[i + 1]) };
                    for (int k = 0; k < 4; k++)
                    {
                        _v.Add(P(q[k]));
                        var nk = smooth ? nn[k == 0 || k == 3 ? 0 : 1] : flat;
                        _n.Add(D(nk).normalized);
                        _uv.Add(uvs[k] + UvOffset);
                    }
                    // Vu de l'extérieur, (0, 3, 2, 1) est horaire : a croît vers… on vérifie par la normale.
                    var e = Vector3.Cross(q[1] - q[0], q[3] - q[0]);
                    bool cw = Vector3.Dot(e, flat) > 0f;
                    if (cw) { t.Add(start); t.Add(start + 1); t.Add(start + 3); t.Add(start + 1); t.Add(start + 2); t.Add(start + 3); }
                    else { t.Add(start); t.Add(start + 3); t.Add(start + 1); t.Add(start + 1); t.Add(start + 3); t.Add(start + 2); }
                }
            }
            if (capBottom && profile[0].x > 0f)
            {
                var ring = new Vector3[seg];
                for (int s = 0; s < seg; s++)
                {
                    float a = phase + s * 2f * Mathf.PI / seg;
                    ring[s] = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * profile[0].x + Vector3.up * profile[0].y;
                }
                Poly(ring, Vector3.down, m);
            }
        }

        /// <summary>Cylindre (ou tube) de a à b, rayon r, `sides` facettes, fermé aux bouts si `caps`.</summary>
        public void Cylinder(Vector3 a, Vector3 b, float r, int sides, BMat m, bool caps = true, bool smooth = true)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            var save = M;
            var rot = Quaternion.FromToRotation(Vector3.up, d / len);
            M = save * Matrix4x4.TRS(a, rot, Vector3.one);
            Revolve(new[] { new Vector2(r, 0f), new Vector2(r, len) }, sides, Vector3.zero, m, smooth);
            if (caps)
            {
                var top = new Vector3[sides];
                var bot = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float an = s * 2f * Mathf.PI / sides;
                    var p = new Vector3(Mathf.Cos(an) * r, 0f, Mathf.Sin(an) * r);
                    bot[s] = p;
                    top[s] = p + Vector3.up * len;
                }
                Poly(top, Vector3.up, m);
                Poly(bot, Vector3.down, m);
            }
            M = save;
        }

        /// <summary>Tronc de cône de a (rayon r0) à b (rayon r1), `sides` facettes ; `caps` ferme les bouts.
        /// Généralise Cylinder (r0 = r1) : mâts, manches à air, pieds de pylône.</summary>
        public void Frustum(Vector3 a, Vector3 b, float r0, float r1, int sides, BMat m, bool caps = true, bool smooth = true)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            var save = M;
            var rot = Quaternion.FromToRotation(Vector3.up, d / len);
            M = save * Matrix4x4.TRS(a, rot, Vector3.one);
            Revolve(new[] { new Vector2(r0, 0f), new Vector2(r1, len) }, sides, Vector3.zero, m, smooth);
            if (caps)
            {
                if (r0 > 1e-4f) Poly(Ring(r0, 0f, sides), Vector3.down, m);
                if (r1 > 1e-4f) Poly(Ring(r1, len, sides), Vector3.up, m);
            }
            M = save;
        }

        static Vector3[] Ring(float r, float y, int sides)
        {
            var ring = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float an = s * 2f * Mathf.PI / sides;
                ring[s] = new Vector3(Mathf.Cos(an) * r, y, Mathf.Sin(an) * r);
            }
            return ring;
        }

        /// <summary>Polygone convexe à coordonnées UV explicites (panneaux, textes) ; même ordre de sommets que Poly.</summary>
        public void PolyUV(IList<Vector3> pts, IList<Vector2> uvs, Vector3 n, BMat m)
        {
            int c = pts.Count;
            if (c < 3) return;
            var w = new Vector3[c];
            for (int i = 0; i < c; i++) w[i] = P(pts[i]);
            var nn = D(n).normalized;
            bool flip = Vector3.Dot(Vector3.Cross(w[1] - w[0], w[2] - w[0]), nn) < 0f;
            int start = _v.Count;
            for (int i = 0; i < c; i++)
            {
                _v.Add(w[i]);
                _n.Add(nn);
                _uv.Add(uvs[i]);
            }
            var t = _t[(int)m];
            for (int i = 1; i < c - 1; i++)
            {
                if (flip) { t.Add(start); t.Add(start + i + 1); t.Add(start + i); }
                else { t.Add(start); t.Add(start + i); t.Add(start + i + 1); }
            }
        }

        /// <summary>Tube le long d'une polyligne (câbles), section à `sides` facettes, UV le long du tube.</summary>
        public void Tube(IList<Vector3> pts, float r, int sides, BMat m)
        {
            int n = pts.Count;
            if (n < 2) return;
            int start = _v.Count;
            float along = 0f;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) along += Vector3.Distance(pts[i], pts[i - 1]);
                var f = (i < n - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                var side = Vector3.Cross(Vector3.up, f);
                if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
                side.Normalize();
                var up = Vector3.Cross(f, side);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * 2f * Mathf.PI / sides;
                    var dir = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    _v.Add(P(pts[i] + dir * r));
                    _n.Add(D(dir));
                    _uv.Add(new Vector2(s / (float)sides * 0.2f, along));
                }
            }
            var t = _t[(int)m];
            int row = sides + 1;
            for (int i = 0; i < n - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * row + s, b = a + 1, c = a + row, d = c + 1;
                    // Orientation choisie pour que les faces regardent vers l'extérieur.
                    t.Add(a); t.Add(b); t.Add(c);
                    t.Add(b); t.Add(d); t.Add(c);
                }
        }

        // ------------------------------------------------------------------ sortie

        /// <summary>Maillage final + liste des matériaux utilisés (dans l'ordre des sous-maillages).</summary>
        public Mesh ToMesh(string name, out BMat[] mats)
        {
            var mesh = new Mesh { name = name };
            if (_v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            var used = new List<BMat>();
            for (int i = 0; i < _t.Length; i++)
                if (_t[i].Count > 0) used.Add((BMat)i);
            mesh.subMeshCount = used.Count;
            for (int k = 0; k < used.Count; k++) mesh.SetTriangles(_t[(int)used[k]], k, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mats = used.ToArray();
            return mesh;
        }
    }
}
