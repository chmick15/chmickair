using System;
using System.Collections.Generic;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SN = System.Numerics;

// Visualisation des colonnes de thermique en vol (chantier 5, P7). LECTURE PURE de ThermalField (ThermalVizPolicy.Select) :
// jamais d'écriture dans la simulation, aucun calcul de vol modifié. Le mode vient du réglage LOCAL GameSettings.ThermalViz
// (Aucune / Marqueurs / Colonnes / Complet), appliqué en direct, jamais transmis en multijoueur ; le vol accessible active
// « Complet » (ThermalVizPolicy.Effective).
//   Marqueurs : anneau et étiquette à l'écran (force, distance) sur les colonnes proches (jeton du thème : avertissement).
//   Colonnes  : ruban vertical continu et anneaux horizontaux qui montent le long de CenterAt (la colonne penche avec la dérive), particules lentes montantes,
//               lueur au sommet d'une colonne qui a atteint le plafond ; en dessous de 2 km seulement (au-delà : marqueur).
//   Complet   : + anneau au sol au pied, bord de colonne en surbrillance, bulles coupées du sol.
// Coût borné : au plus 8 colonnes (ThermalVizPolicy.MaxColumns), un seul maillage dynamique (une seule commande de dessin),
// au plus ~5 000 sommets (8 colonnes × ~650), aucune allocation par image une fois les listes chauffées.
namespace ChMickair.Game.World
{
    public sealed class ThermalViz
    {
        const int Sides = 10, Rings = 7, Particles = 10;
        const float ParticleM = 2.2f;

        Vector3 _camPos;
        readonly Func<float, float, float> _ground;   // relief Unity (x, z)
        readonly Mesh _mesh;
        readonly GameObject _meshGo;
        readonly List<Vector3> _v = new List<Vector3>(2048);
        readonly List<Color32> _c = new List<Color32>(2048);
        readonly List<int> _t = new List<int>(4096);
        // Marqueurs écran.
        GameObject _canvasGo;
        Canvas _canvas;
        readonly List<Marker> _markers = new List<Marker>();
        List<ThermalColumn> _sel = new List<ThermalColumn>();
        ThermalVizMode _lastMode = ThermalVizMode.Off;

        sealed class Marker { public RectTransform Root; public Image Ring; public TextMeshProUGUI Label; }

        /// <summary>Nombre de sommets du dernier maillage (essais : coût borné).</summary>
        public int VertexCount { get; private set; }
        /// <summary>Colonnes affichées à la dernière image (essais).</summary>
        public int ColumnCount => _sel.Count;
        /// <summary>Mode appliqué à la dernière image (essais).</summary>
        public ThermalVizMode Applied => _lastMode;

        public ThermalViz(Func<float, float, float> ground)
        {
            _ground = ground;
            _mesh = new Mesh { name = "ThermalViz" };
            _mesh.MarkDynamic();
            _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
            _meshGo = new GameObject("ThermalViz", typeof(MeshFilter), typeof(MeshRenderer));
            _meshGo.GetComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = _meshGo.GetComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Sprites/Default")) { renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5 };
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _meshGo.SetActive(false);
        }

        /// <summary>Une image. `active` : en vol, sans menu. Le mode est relu à chaque image (réglage appliqué en direct).</summary>
        public void Tick(float dt, ChMickair.Sim.Weather weather, SN.Vector3 pilotSim, Camera cam, bool active, bool accessible)
        {
            var mode = ThermalVizPolicy.Effective(GameSettings.ThermalViz, accessible);
            _lastMode = mode;
            if (!active || weather == null || cam == null || mode == ThermalVizMode.Off)
            {
                Hide();
                return;
            }
            _sel = ThermalVizPolicy.Select(weather.Thermals, pilotSim, ThermalVizPolicy.ShowsCut(mode));
            if (ThermalVizPolicy.ShowsColumns(mode)) BuildMesh(mode, cam, Time.timeAsDouble); else _meshGo.SetActive(false);
            UpdateMarkers(mode, cam);
        }

        void Hide()
        {
            _sel.Clear();
            if (_meshGo.activeSelf) _meshGo.SetActive(false);
            if (_canvasGo != null && _canvasGo.activeSelf) _canvasGo.SetActive(false);
            VertexCount = 0;
        }

        // ------------------------------------------------------------------ colonnes (maillage)

        void BuildMesh(ThermalVizMode mode, Camera cam, double now)
        {
            _camPos = cam.transform.position;
            _v.Clear(); _c.Clear(); _t.Clear();
            bool full = ThermalVizPolicy.ShowsRingAndEdge(mode);
            Vector3 camRight = cam.transform.right, camUp = cam.transform.up;
            foreach (var col in _sel)
            {
                if (!ThermalVizPolicy.ColumnAt(mode, col.DistM)) continue;   // au-delà de 2 km : marqueur seul
                var m = col.Mark;
                float span = m.Top - m.Bottom;
                if (span < 30f) continue;
                Color tint = m.Cut ? RegionMapView.ThermalCut : RegionMapView.ThermalRising;
                float strengthK = Mathf.Clamp01(m.Strength / 4f);
                float baseA = (full ? 0.18f : 0.24f) + 0.10f * strengthK;
                Tube(m, tint, baseA, full, now);
                if (full) GroundRing(m, tint);
                Particles_(m, tint, now, camRight, camUp);
                if (m.AtCeiling) Glow(m, camRight, camUp);
            }
            VertexCount = _v.Count;
            if (_v.Count == 0) { _meshGo.SetActive(false); return; }
            _meshGo.SetActive(true);
            _mesh.Clear();
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetTriangles(_t, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(1e5f, 1e5f, 1e5f));
        }

        static Color32 A(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        static float RadiusAt(ThermalMark m, float y) => m.Radius0 + 0.1f * (y - m.Base);

        static Vector3 CenterU(ThermalMark m, float y)
        {
            // Centre de la colonne à l'altitude y (ThermalField.CenterAt) ; repère Unity : z inversé.
            var c = m.CenterAt(y);
            return new Vector3(c.X, y, -c.Y);
        }

        /// <summary>Colonne continue (recette du 23/12/2026 : les disques superposés se lisaient comme des bulles) : un ruban vertical doux
        /// tourné vers la caméra, du pied au sommet le long de CenterAt (transparent aux bords), et des anneaux horizontaux au vrai
        /// rayon qui MONTENT lentement : on voit l'axe, la largeur et le sens de l'air. Pilote dans la colonne : le ruban s'efface
        /// (il boucherait la vue), les anneaux restent autour de lui.</summary>
        void Tube(ThermalMark m, Color tint, float baseA, bool edge, double now)
        {
            const int Levels = 14;
            float span = m.Top - m.Bottom;
            var here = CenterU(m, Mathf.Clamp(_camPos.y, m.Bottom, m.Top));
            float away = new Vector2(_camPos.x - here.x, _camPos.z - here.z).magnitude;
            float outside = Mathf.InverseLerp(1.0f, 2.2f, away / Mathf.Max(1f, RadiusAt(m, here.y)));   // 0 dedans, 1 dehors
            int start = _v.Count;
            if (outside > 0.01f)
            {
                for (int i = 0; i <= Levels; i++)
                {
                    float f = i / (float)Levels;
                    float y = m.Bottom + span * f;
                    float fade = Mathf.Clamp01(f / 0.08f) * Mathf.Clamp01((1f - f) / 0.18f) * outside;
                    Vector3 c = CenterU(m, y);
                    Vector3 to = c - _camPos; to.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, to.sqrMagnitude > 1e-3f ? to.normalized : Vector3.forward) * RadiusAt(m, y);
                    for (int k = 0; k < 5; k++)
                    {
                        float x = (k - 2) * 0.5f;                                   // -1 … 1
                        _v.Add(c + side * x);
                        _c.Add(A(tint, baseA * 1.5f * fade * (k == 2 ? 1f : k == 1 || k == 3 ? 0.72f : 0f)));
                    }
                }
                for (int i = 0; i < Levels; i++)
                    for (int k = 0; k < 4; k++)
                    {
                        int p = start + i * 5 + k;
                        _t.Add(p); _t.Add(p + 5); _t.Add(p + 1);
                        _t.Add(p + 1); _t.Add(p + 5); _t.Add(p + 6);
                    }
            }
            float rise = Mathf.Repeat((float)(now * RingRiseMs / span * Rings), 1f);
            for (int i = 0; i < Rings; i++)
            {
                float f = (i + rise) / Rings;
                float y = m.Bottom + span * f;
                float r = RadiusAt(m, y);
                float fade = Mathf.Clamp01(f / 0.1f) * Mathf.Clamp01((1f - f) / 0.15f);
                RimRing(CenterU(m, y), Vector3.right * r, Vector3.forward * r, A(Color.Lerp(tint, Color.white, 0.25f), (edge ? 0.55f : 0.38f) * fade));
            }
        }

        /// <summary>Vitesse de montée des anneaux à l'écran (m/s) : lente et régulière.</summary>
        const float RingRiseMs = 6f;

        /// <summary>Anneau de bord : trois boucles (intérieure et extérieure transparentes, centrale à `col`).</summary>
        void RimRing(Vector3 c, Vector3 hx, Vector3 hy, Color32 col)
        {
            const int N = 16;
            int a = _v.Count;
            Color32 clear = col; clear.a = 0;
            float[] k = { 0.86f, 1f, 1.1f };
            for (int l = 0; l < 3; l++)
                for (int s = 0; s < N; s++)
                {
                    float t = s / (float)N * Mathf.PI * 2f;
                    _v.Add(c + (hx * Mathf.Cos(t) + hy * Mathf.Sin(t)) * k[l]);
                    _c.Add(l == 1 ? col : clear);
                }
            for (int l = 0; l < 2; l++)
                for (int s = 0; s < N; s++)
                {
                    int s2 = (s + 1) % N;
                    int p0 = a + l * N + s, p1 = a + l * N + s2, q0 = a + (l + 1) * N + s, q1 = a + (l + 1) * N + s2;
                    _t.Add(p0); _t.Add(q0); _t.Add(p1);
                    _t.Add(p1); _t.Add(q0); _t.Add(q1);
                }
        }

        /// <summary>Anneau au sol au pied de la colonne (mode Complet).</summary>
        void GroundRing(ThermalMark m, Color tint)
        {
            float r = m.Radius0, r2 = r * 1.18f;
            Vector3 foot = new Vector3(m.X, 0f, -m.Z);
            int start = _v.Count;
            for (int s = 0; s <= Sides * 2; s++)
            {
                float a = s / (float)(Sides * 2) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                Vector3 p0 = foot + new Vector3(ca * r, 0f, sa * r), p1 = foot + new Vector3(ca * r2, 0f, sa * r2);
                p0.y = _ground(p0.x, p0.z) + 0.6f; p1.y = _ground(p1.x, p1.z) + 0.6f;
                _v.Add(p0); _c.Add(A(tint, 0.75f));
                _v.Add(p1); _c.Add(A(tint, 0.0f));
            }
            for (int s = 0; s < Sides * 2; s++)
            {
                int a = start + s * 2;
                _t.Add(a); _t.Add(a + 1); _t.Add(a + 2);
                _t.Add(a + 1); _t.Add(a + 3); _t.Add(a + 2);
            }
        }

        /// <summary>Particules lentes qui montent dans le volume de la colonne : déterministes (graine de la colonne, horloge).</summary>
        void Particles_(ThermalMark m, Color tint, double now, Vector3 right, Vector3 up)
        {
            float span = m.Top - m.Bottom;
            for (int k = 0; k < Particles; k++)
            {
                ulong h = ThermalField.CycleSeed(1, m.Id, 910 + k);
                float u0 = (h & 0xFFFF) / 65536f, u1 = ((h >> 16) & 0xFFFF) / 65536f, u2 = ((h >> 32) & 0xFFFF) / 65536f;
                float speed = 3f + 2f * u2;                                   // montée lente (m/s)
                float f = Mathf.Repeat((float)(now * speed / span) + u0, 1f);
                float y = Mathf.Lerp(m.Bottom, m.Top, f);
                float r = RadiusAt(m, y) * 0.8f * Mathf.Sqrt(u1);
                float a = u2 * 6.2832f + (float)now * 0.2f;
                Vector3 p = CenterU(m, y) + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float alpha = 0.55f * Mathf.Sin(f * Mathf.PI);
                Quad(p, right * ParticleM * 2f, up * ParticleM * 2f, A(Color.Lerp(tint, Color.white, 0.4f), alpha));
            }
        }

        /// <summary>Lueur au sommet d'une colonne qui a atteint le plafond (CloudAge &gt; 0).</summary>
        void Glow(ThermalMark m, Vector3 right, Vector3 up)
        {
            Vector3 p = CenterU(m, m.Top);
            float r = RadiusAt(m, m.Top) * 1.6f;
            Quad(p, right * r, up * r * 0.6f, A(Color.white, 0.22f));
        }

        /// <summary>Disque doux (polygone de n côtés, centre opaque, bord transparent) tourné vers la caméra : pas de carré dur.</summary>
        void Disc(Vector3 p, Vector3 hx, Vector3 hy, Color32 col, int n)
        {
            int a = _v.Count;
            _v.Add(p); _c.Add(col);
            Color32 edge = col; edge.a = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n * Mathf.PI * 2f;
                _v.Add(p + hx * Mathf.Cos(t) + hy * Mathf.Sin(t));
                _c.Add(edge);
            }
            for (int i = 0; i < n; i++) { _t.Add(a); _t.Add(a + 1 + i); _t.Add(a + 1 + (i + 1) % n); }
        }

        void Quad(Vector3 p, Vector3 hx, Vector3 hy, Color32 col) => Disc(p, hx, hy, col, 8);

        // ------------------------------------------------------------------ marqueurs (écran)

        void EnsureCanvas()
        {
            if (_canvasGo != null) return;
            _canvasGo = new GameObject("ThermalVizCanvas");
            _canvas = _canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 8;
            var scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            for (int i = 0; i < ThermalVizPolicy.MaxColumns; i++)
            {
                var root = UiKit.Obj(_canvasGo.transform, "Marqueur" + i, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
                var ring = UiKit.Box(root, "Anneau", UiTheme.StateWarning, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f), UiKit.RingOf(0.14f));
                ring.raycastTarget = false;
                var label = UiKit.Backed(root, "Texte", "", UiTheme.Size(TextSize.Caption), UiTheme.TextPrimary, TextAlignmentOptions.Midline,
                                         new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(190f, 24f));
                _markers.Add(new Marker { Root = root, Ring = ring, Label = label });
            }
        }

        void UpdateMarkers(ThermalVizMode mode, Camera cam)
        {
            if (!ThermalVizPolicy.ShowsMarkers(mode)) { if (_canvasGo != null && _canvasGo.activeSelf) _canvasGo.SetActive(false); return; }
            EnsureCanvas();
            if (!_canvasGo.activeSelf) _canvasGo.SetActive(true);
            var crt = (RectTransform)_canvasGo.transform;
            float cw = crt.rect.width, ch = crt.rect.height;   // repère du canevas (référence 1600 × 900) : la position vient du viewport
            for (int i = 0; i < _markers.Count; i++)
            {
                var mk = _markers[i];
                bool use = false;
                if (i < _sel.Count)
                {
                    var col = _sel[i];
                    // Les colonnes proches sont dessinées en 3D (Colonnes, Complet) : le marqueur n'est gardé qu'au-delà de 2 km
                    // dans ces modes ; en mode « Marqueurs » il est toujours là.
                    bool drawn3d = ThermalVizPolicy.ColumnAt(mode, col.DistM);
                    // Repère placé à l'altitude du pilote, bornée à la colonne (là où le centre se lit), pas au pied très en dessous.
                    Vector3 wp = CenterU(col.Mark, col.CenterY);
                    Vector3 sp = cam.WorldToViewportPoint(wp);
                    if (!drawn3d && sp.z > 1f && sp.x > 0.02f && sp.x < 0.98f && sp.y > 0.02f && sp.y < 0.98f)
                    {
                        use = true;
                        mk.Root.anchoredPosition = new Vector2(sp.x * cw, sp.y * ch);
                        Color c = col.Mark.Cut ? RegionMapView.ThermalCut : RegionMapView.ThermalRising;
                        mk.Ring.color = c;
                        string d = col.DistM >= 1000f ? Loc.F("THERMIVIZ_MARK_KM", col.Mark.Strength, col.DistM / 1000f) : Loc.F("THERMIVIZ_MARK_M", col.Mark.Strength, col.DistM);
                        UiKit.SetText(mk.Label, d);
                    }
                }
                if (mk.Root.gameObject.activeSelf != use) mk.Root.gameObject.SetActive(use);
            }
        }

        public void Dispose()
        {
            if (_meshGo != null) UnityEngine.Object.Destroy(_meshGo);
            if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo);
            if (_mesh != null) UnityEngine.Object.Destroy(_mesh);
        }
    }
}
