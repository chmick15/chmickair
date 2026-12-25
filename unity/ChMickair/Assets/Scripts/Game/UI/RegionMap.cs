using System;
using System.Collections.Generic;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SN = System.Numerics;

// Carte de la région : relief ombré (calculé à partir de la simulation, aucun fichier image),
// sentiers, itinéraire, trace, lieux, position et cap. Une même vue sert à la carte plein écran
// (nord en haut, tout le massif) et au GPS (vue orientée cap, centrée sur le joueur).
namespace ChMickair.Game.UI
{
    /// <summary>Primitives vectorielles dessinées dans l'UI (lignes épaisses, disques, triangles).</summary>
    public sealed class OverlayGraphic : MaskableGraphic
    {
        struct Prim
        {
            public byte Kind;          // 0 polyligne, 1 disque, 2 triangle
            public Vector2[] Pts;
            public Vector2 A, B, C;
            public float W;
            public Color Col;
        }

        readonly List<Prim> _prims = new List<Prim>(256);

        public void Begin() => _prims.Clear();

        public void Polyline(Vector2[] pts, int count, Color c, float width)
        {
            if (count < 2) return;
            var copy = new Vector2[count];
            Array.Copy(pts, copy, count);
            _prims.Add(new Prim { Kind = 0, Pts = copy, W = width, Col = c });
        }

        public void Disk(Vector2 center, float r, Color c) => _prims.Add(new Prim { Kind = 1, A = center, W = r, Col = c });

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color col) => _prims.Add(new Prim { Kind = 2, A = a, B = b, C = c, Col = col });

        public void End() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int p = 0; p < _prims.Count; p++)
            {
                var pr = _prims[p];
                Color32 col = pr.Col;
                switch (pr.Kind)
                {
                    case 0:
                        for (int i = 0; i + 1 < pr.Pts.Length; i++)
                        {
                            Vector2 a = pr.Pts[i], b = pr.Pts[i + 1];
                            Vector2 d = b - a;
                            float len = d.magnitude;
                            if (len < 0.001f) continue;
                            Vector2 n = new Vector2(-d.y, d.x) * (pr.W * 0.5f / len);
                            int v0 = vh.currentVertCount;
                            vh.AddVert(a + n, col, Vector2.zero);
                            vh.AddVert(b + n, col, Vector2.zero);
                            vh.AddVert(b - n, col, Vector2.zero);
                            vh.AddVert(a - n, col, Vector2.zero);
                            vh.AddTriangle(v0, v0 + 1, v0 + 2);
                            vh.AddTriangle(v0, v0 + 2, v0 + 3);
                        }
                        break;
                    case 1:
                        {
                            const int seg = 14;
                            int v0 = vh.currentVertCount;
                            vh.AddVert(pr.A, col, Vector2.zero);
                            for (int k = 0; k <= seg; k++)
                            {
                                float t = k * Mathf.PI * 2f / seg;
                                vh.AddVert(pr.A + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * pr.W, col, Vector2.zero);
                            }
                            for (int k = 1; k <= seg; k++) vh.AddTriangle(v0, v0 + k, v0 + k + 1);
                        }
                        break;
                    case 2:
                        {
                            int v0 = vh.currentVertCount;
                            vh.AddVert(pr.A, col, Vector2.zero);
                            vh.AddVert(pr.B, col, Vector2.zero);
                            vh.AddVert(pr.C, col, Vector2.zero);
                            vh.AddTriangle(v0, v0 + 1, v0 + 2);
                        }
                        break;
                }
            }
        }
    }

    /// <summary>Forme d'un repère de la carte : disque (par défaut), personnage, maison, gare, arrêt de navette.</summary>
    public enum MapIcon { Disc, Person, House, Station, Stop, School }

    /// <summary>Repère posé sur la carte et le GPS (personnage, maison, gare, navette, pièce…) : API de marqueurs
    /// fournie par ValleyBootstrap.MapMarkers. Label vide = pas de nom affiché.</summary>
    public readonly struct MapMarker
    {
        public readonly float X, Z;
        public readonly Color Color;
        public readonly string Label;
        public readonly MapIcon Icon;
        /// <summary>Repère mis en avant (v18, lot A) : l'école tant qu'aucun brevet n'est obtenu (étiquette en gras, en tête).</summary>
        public readonly bool Emphasis;
        /// <summary>Catégorie de la légende et des filtres (v25) : déduite de la forme et de la couleur, sauf indication.</summary>
        public readonly ChMickair.Sim.MapCategory Category;
        /// <summary>Personnage avec une mission ou un défi à faire (v33) : anneau doré autour de la pastille.</summary>
        public readonly bool Quest;

        public MapMarker(float x, float z, Color color, string label = "", MapIcon icon = MapIcon.Disc, bool emphasis = false,
                         ChMickair.Sim.MapCategory? category = null, bool quest = false)
        {
            X = x; Z = z; Color = color; Label = label ?? ""; Icon = icon; Emphasis = emphasis;
            Category = category ?? CategoryOf(icon, color);
            Quest = quest;
        }

        static ChMickair.Sim.MapCategory CategoryOf(MapIcon icon, Color color)
        {
            switch (icon)
            {
                case MapIcon.Person: return ChMickair.Sim.MapCategory.Person;
                case MapIcon.House: return ChMickair.Sim.MapCategory.House;
                case MapIcon.School: return ChMickair.Sim.MapCategory.School;
                case MapIcon.Station: return ChMickair.Sim.MapCategory.Cable;
                case MapIcon.Stop: return ChMickair.Sim.MapCategory.Stop;
            }
            return color == MapColors.SpecialCoin ? ChMickair.Sim.MapCategory.SpecialCoin : ChMickair.Sim.MapCategory.Other;
        }
    }

    /// <summary>Couleurs des repères de la carte, partagées par la carte, le GPS et la légende.</summary>
    public static class MapColors
    {
        public static readonly Color Pilot = new Color(1f, 0.25f, 0.6f);
        // v21 (daltonien) : « Personnage » est turquoise, « Toi » reste la flèche rose : teinte ET forme différentes.
        public static readonly Color Person = new Color(0.2f, 0.9f, 0.85f);
        public static readonly Color House = new Color(0.93f, 0.7f, 0.3f);
        /// <summary>École de vol libre (v16) : violet, pour la distinguer des maisons et des personnages.</summary>
        public static readonly Color School = new Color(0.62f, 0.36f, 0.95f);
        // Charte (bloc 3, lot 3) : câble, repère et pièce suivent la palette ; les autres teintes sont CATÉGORIELLES (exception
        // cartographique documentée, charte § 11) : elles doivent rester distinctes entre elles ; l'icône et la légende portent aussi le sens.
        public static readonly Color Cable = InstrumentTheme.MapCable;
        public static readonly Color Stop = new Color(1f, 0.8f, 0.1f);
        /// <summary>Arrêt de hameau (v32) : crème, l'arrêt d'un hameau se lit comme un hameau sur la carte.</summary>
        public static readonly Color Hamlet = new Color(0.95f, 0.9f, 0.75f);
        public static readonly Color Village = new Color(0.1f, 0.1f, 0.1f);
        public static readonly Color Landing = new Color(0.1f, 0.65f, 0.2f);
        public static readonly Color Summit = new Color(0.45f, 0.25f, 0.1f);
        public static readonly Color Takeoff = new Color(0.1f, 0.4f, 1.0f);
        public static readonly Color Waypoint = InstrumentTheme.MapWaypoint;
        public static readonly Color Coin = UiTheme.Accent;
        /// <summary>Pièce spéciale (v25) : vert citron, catégorie à part (légende « Pièce spéciale ») ; distinct du repère (cyan pâle).</summary>
        public static readonly Color SpecialCoin = new Color(0.65f, 1f, 0.2f);
        public static readonly Color Thermal = new Color(1f, 0.55f, 0.1f, 0.8f);
    }

    /// <summary>Relief ombré de la région, calculé une fois à partir du champ de hauteurs.</summary>
    public static class TerrainShade
    {
        static Texture2D _tex;
        static string _id;

        public static Texture2D For(RegionData r, int maxSize = 512)
        {
            if (_tex != null && _id == r.Id) return _tex;
            var hf = r.Hf;
            int n = hf.N;
            int step = Mathf.Max(1, Mathf.CeilToInt((n - 1) / (float)maxSize));
            int w = (n - 1) / step + 1;
            var px = new Color32[w * w];
            // Lumière venant du nord-ouest, assez haute : ombres douces sur les versants est.
            var light = SN.Vector3.Normalize(new SN.Vector3(-0.55f, 0.75f, -0.45f));
            for (int j = 0; j < w; j++)
                for (int i = 0; i < w; i++)
                {
                    int hi = Mathf.Min(i * step, n - 1), hj = Mathf.Min(j * step, n - 1);
                    float h = hf.HIndex(hi, hj);
                    SN.Vector3 nrm = hf.NormalIndex(hi, hj);
                    float lit = Mathf.Clamp01(SN.Vector3.Dot(nrm, light));
                    float shade = 0.42f + 0.78f * lit;
                    Color c = Tint(h, r.LakeLevel);
                    // j = 0 : bord nord (haut de la texture, car la texture est lue de bas en haut).
                    px[(w - 1 - j) * w + i] = new Color32(
                        (byte)Mathf.Clamp(c.r * shade * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(c.g * shade * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(c.b * shade * 255f, 0f, 255f), 255);
                }
            if (_tex != null) UnityEngine.Object.Destroy(_tex);
            _tex = new Texture2D(w, w, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _tex.SetPixels32(px);
            _tex.Apply();
            _id = r.Id;
            return _tex;
        }

        static Color Tint(float h, float lake)
        {
            // Exception cartographique (charte § 11) : le relief (eau, prairie, roche, neige) imite un terrain réel, hors palette de l'interface.
            if (h < lake) return new Color(0.13f, 0.3f, 0.46f);
            Color low = new Color(0.36f, 0.5f, 0.27f), mid = new Color(0.5f, 0.45f, 0.3f), high = new Color(0.55f, 0.52f, 0.48f), snow = new Color(0.93f, 0.94f, 0.96f);
            if (h < 1300f) return Color.Lerp(low, mid, Mathf.InverseLerp(900f, 1300f, h));
            if (h < 2300f) return Color.Lerp(mid, high, Mathf.InverseLerp(1300f, 2300f, h));
            return Color.Lerp(high, snow, Mathf.InverseLerp(2500f, 2800f, h));
        }
    }

    /// <summary>Vue de carte : monde en coordonnées pixel (x à droite, y en haut = nord), décalé et
    /// tourné selon le mode (nord en haut ou cap en haut).</summary>
    public sealed class RegionMapView
    {
        public static readonly Dictionary<string, Color> IconColors = new Dictionary<string, Color>
        {
            { "village", MapColors.Village },
            { "landing", MapColors.Landing },
            { "summit", MapColors.Summit },
            { "takeoff", MapColors.Takeoff },
        };

        public readonly RectTransform Viewport;
        readonly RegionData _region;
        readonly RectTransform _world;
        readonly RawImage _terrain;
        readonly RectTransform _terrainRt;
        readonly OverlayGraphic _ov;
        readonly OverlayGraphic _screen;
        readonly RectTransform _labels;
        readonly List<TextMeshProUGUI> _labelPool = new List<TextMeshProUGUI>();
        readonly List<Vector2> _pts = new List<Vector2>(256);
        Vector2[] _buf = new Vector2[512];

        float _cx, _cz, _mpp = 16f, _rot, _sizeM;
        Vector2 _offset;
        bool _rotate;

        /// <summary>Priorités des étiquettes (lot 5, carte ; v32 : niveaux par zoom) : l'élément choisi d'abord, puis les
        /// décollages, les villages, les atterrissages, les personnages et repères majeurs (école, gare, pièces), les maisons
        /// et hameaux, les arrêts de navette, enfin les sommets. Un nombre plus grand = moins prioritaire.
        /// Quand deux étiquettes se touchent, la moins prioritaire n'est pas dessinée.</summary>
        public const int PrioSel = 0, PrioTakeoff = 1, PrioVillage = 2, PrioLanding = 3, PrioPerson = 4, PrioHamlet = 5, PrioStop = 6, PrioSummit = 7;

        /// <summary>Hameaux (v32) : identifiants des lieux qui sont des « villages » pour la carte (icône, filtre) mais dont le nom
        /// suit le niveau des hameaux (zoom 2), et non celui des villages.</summary>
        public readonly HashSet<string> HamletIds = new HashSet<string>();

        /// <summary>Noms complets des atterrissages (v32, retouche) : à zoom ×1 un atterrissage prend son nom court (sans
        /// « · manche à air ») ; la carte le remet en entier à partir du zoom ×2.</summary>
        public bool FullLandingNames = true;

        /// <summary>Priorité la plus basse des étiquettes affichées : les étiquettes de priorité plus grande sont masquées.
        /// Par défaut, toutes ; la carte masque les sommets à faible zoom.</summary>
        public int LabelLevel = PrioSummit;

        /// <summary>Facteur de taille des étiquettes (1 = taille de base) : la carte les agrandit à mesure qu'on zoome.</summary>
        public float LabelScale = 1f;

        /// <summary>Chantier 5 (P1) : colonnes de thermique actives à dessiner (lecture de ThermalField), ou null. Posées par le
        /// propriétaire de la vue avant Draw ; sans l'équipement « carte des thermiques », elles restent à null.</summary>
        public IList<ThermalMark> Thermals;

        /// <summary>Couleur des colonnes en montée (jeton du thème : avertissement) et des bulles coupées du sol (texte atténué).</summary>
        public static Color ThermalRising => UiTheme.StateWarning;
        public static Color ThermalCut => new Color(UiTheme.TextMuted.r, UiTheme.TextMuted.g, UiTheme.TextMuted.b, 0.85f);

        public RegionMapView(Transform parent, RegionData region, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool clip)
        {
            _region = region;
            _sizeM = region.Hf.SizeM;
            Viewport = UiKit.Obj(parent, "Carte", anchor, pivot, pos, size);
            if (clip)
            {
                var mask = Viewport.gameObject.AddComponent<RectMask2D>();
                mask.padding = Vector4.zero;
            }
            var bg = UiKit.Box(Viewport, "Fond", new Color(0.12f, 0.14f, 0.12f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, null);
            bg.type = Image.Type.Simple;
            bg.sprite = null;
            bg.raycastTarget = false;
            _world = UiKit.Obj(Viewport, "Monde", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var terrainGo = new GameObject("Relief", typeof(RectTransform), typeof(RawImage));
            terrainGo.transform.SetParent(_world, false);
            _terrainRt = (RectTransform)terrainGo.transform;
            _terrainRt.pivot = new Vector2(0f, 1f);
            _terrain = terrainGo.GetComponent<RawImage>();
            _terrain.texture = TerrainShade.For(region);
            _terrain.raycastTarget = false;
            _ov = NewOverlay(_world, "Traces");
            _labels = UiKit.Obj(Viewport, "Noms", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _screen = NewOverlay(Viewport, "Repères");
        }

        static OverlayGraphic NewOverlay(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(OverlayGraphic));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(6000f, 6000f);
            var g = go.GetComponent<OverlayGraphic>();
            g.raycastTarget = false;
            return g;
        }

        /// <summary>Position d'un point de la simulation dans le monde de la carte (pixels).</summary>
        public Vector2 ToWorld(float x, float z) => new Vector2((x - _cx) / _mpp, -(z - _cz) / _mpp);

        /// <summary>Point de la vue (coordonnées du rectangle de la carte, origine au centre).</summary>
        public Vector2 ToView(float x, float z) => _offset + Rotate(ToWorld(x, z));

        /// <summary>Inverse de ToView : position sur la carte → coordonnées simulation.</summary>
        public Vector2 FromView(Vector2 p, out float x, out float z)
        {
            Vector2 w = Rotate(p - _offset, -_rot);
            x = _cx + w.x * _mpp;
            z = _cz - w.y * _mpp;
            return new Vector2(x, z);
        }

        Vector2 Rotate(Vector2 v) => Rotate(v, _rot);

        static Vector2 Rotate(Vector2 v, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>Mise en page de la carte.
        /// centerX/Z : point au centre de la vue ; metersPerPx ; headingRad : cap (si headingUp) ; offset : position de ce centre dans la vue.</summary>
        public void Frame(float centerX, float centerZ, float metersPerPx, bool headingUp, float headingRad, Vector2 offset)
        {
            _cx = centerX;
            _cz = centerZ;
            _mpp = metersPerPx;
            _offset = offset;
            _rotate = headingUp;
            _rot = headingUp ? headingRad : 0f;
            _world.anchoredPosition = offset;
            _world.localRotation = Quaternion.Euler(0f, 0f, _rot * Mathf.Rad2Deg);
            var o = _region.Hf;
            Vector2 tl = ToWorld(o.OriginX, o.OriginZ);
            _terrainRt.anchoredPosition = tl;
            float side = _sizeM / _mpp;
            _terrainRt.sizeDelta = new Vector2(side, side);
            _world.anchoredPosition = offset;
        }

        /// <summary>Étiquette demandée : placée par priorité (0 = sélection, 1 = personnages et lieux nommés, 2 = autres, 3 = sommets).</summary>
        struct LabelReq
        {
            public string Text;
            public Vector2 At;
            public Color Col;
            public int Prio, Order;
            public bool Bold;
            public float Px;
        }

        readonly List<LabelReq> _req = new List<LabelReq>();
        // Icônes dessinées (vue) : les étiquettes ne les recouvrent jamais (v18, lot A).
        readonly List<Rect> _icons = new List<Rect>();
        const float LabelPx = 15f, PersonLabelPx = 14f, EmphasisLabelPx = 17f;   // v24 : noms des personnages 12 → 14 px (lisibles)

        /// <summary>Dessine les traces, lieux et repères. `playerX/Z` et `heading` servent à la flèche.</summary>
        public void Draw(float playerX, float playerZ, float headingRad, IList<Trail> trails, IList<SN.Vector3> route, int routeFrom,
                         IList<(float x, float z, float v)> track, IList<Poi> pois, Func<Poi, bool> visible, string selectedId,
                         bool labels, bool showTrack, bool showNorth, Vector2 viewSize, IList<MapMarker> markers = null,
                         Vector2? waypoint = null, Func<MapMarker, bool> markerShown = null, bool showPlayer = true,
                         bool showWaypoint = true, int selMarker = -1, bool selWaypoint = false)
        {
            _ov.Begin();
            _req.Clear();
            _icons.Clear();
            // Traces (rouge, comme la carte IGN du jeu Godot).
            if (trails != null)
                foreach (var t in trails)
                {
                    int n = t.Points.Length;
                    EnsureBuf(n);
                    for (int i = 0; i < n; i++) _buf[i] = ToWorld(t.Points[i].X, t.Points[i].Y);
                    _ov.Polyline(_buf, n, InstrumentTheme.MapCable, 2f);
                }
            // Itinéraire suivi (jaune).
            if (route != null && route.Count > routeFrom + 1)
            {
                int n = route.Count - routeFrom + 1;
                EnsureBuf(n);
                _buf[0] = ToWorld(playerX, playerZ);
                int k = 1;
                for (int i = routeFrom; i < route.Count; i++) _buf[k++] = ToWorld(route[i].X, route[i].Z);
                _ov.Polyline(_buf, n, UiTheme.Accent, 4f);
            }
            // Chantier 5 (P1) : colonnes actives (sous les icônes) : pied, force, dérive, montée ou coupée du sol.
            if (Thermals != null) DrawThermals(viewSize);
            // Trace du vol : points colorés par le vario (repérer les thermiques).
            if (showTrack && track != null)
                foreach (var p in track)
                {
                    Color c = p.v > 0.2f ? InstrumentTheme.MapClimb : p.v < -1.5f ? InstrumentTheme.MapSink : InstrumentTheme.MapGlide;
                    _ov.Disk(ToWorld(p.x, p.z), 2f + Mathf.Clamp(Mathf.Abs(p.v), 0f, 3f), c);
                }
            // Lieux : décollages (bleu, point blanc), atterrissages (vert), sommets (triangle), villages (noir).
            int order = 0;
            if (pois != null)
                foreach (var p in pois)
                {
                    if (visible != null && !visible(p)) continue;
                    Vector2 w = ToWorld(p.X, p.Z);
                    Vector2 v = _offset + Rotate(w);
                    bool inside = Mathf.Abs(v.x) < viewSize.x * 0.5f + 40f && Mathf.Abs(v.y) < viewSize.y * 0.5f + 40f;
                    if (!inside) continue;
                    bool sel = p.Id == selectedId;
                    float r = sel ? 11f : 7f;
                    IconColors.TryGetValue(p.Type, out var col);
                    if (p.Type == "summit")
                        _ov.Triangle(w + new Vector2(0, r), w + new Vector2(r, -r * 0.7f), w + new Vector2(-r, -r * 0.7f), col);
                    else if (p.Type == "landing")
                    {
                        // Atterrissage : carré (v20, forme propre : la couleur ne suffit pas au daltonisme).
                        float q = r * 0.85f, qo = q + 1.5f;
                        _ov.Triangle(w + new Vector2(-qo, -qo), w + new Vector2(qo, -qo), w + new Vector2(qo, qo), InstrumentTheme.MapHalo);
                        _ov.Triangle(w + new Vector2(-qo, -qo), w + new Vector2(qo, qo), w + new Vector2(-qo, qo), InstrumentTheme.MapHalo);
                        _ov.Triangle(w + new Vector2(-q, -q), w + new Vector2(q, -q), w + new Vector2(q, q), col);
                        _ov.Triangle(w + new Vector2(-q, -q), w + new Vector2(q, q), w + new Vector2(-q, q), col);
                    }
                    else
                    {
                        _ov.Disk(w, r + 1.5f, InstrumentTheme.MapHalo);
                        _ov.Disk(w, r, col);
                        if (p.Type == "takeoff") _ov.Disk(w, r * 0.45f, InstrumentTheme.MapMark);
                    }
                    if (sel) _ov.Disk(w, r + 3f, InstrumentTheme.MapSelect);
                    _icons.Add(new Rect(v.x - r - 2f, v.y - r - 2f, 2f * r + 4f, 2f * r + 4f));
                    if (labels)
                        _req.Add(new LabelReq
                        {
                            Text = PoiLabel(p), At = v, Col = sel ? UiTheme.Accent : InstrumentTheme.MapMark,
                            Prio = sel ? PrioSel : p.Type == "summit" ? PrioSummit : p.Type == "takeoff" ? PrioTakeoff
                                 : p.Type == "landing" ? PrioLanding : HamletIds.Contains(p.Id) ? PrioHamlet : PrioVillage,
                            Order = order++, Bold = sel, Px = LabelPx,
                        });
                }
            // Repères du jeu : personnages (icône et nom en gras), maisons et boutiques, gare, arrêt de navette, pièces.
            if (markers != null)
                for (int mi = 0; mi < markers.Count; mi++)
                {
                    var m = markers[mi];
                    if (markerShown != null && !markerShown(m)) continue;   // filtre de la carte (v25)
                    Vector2 w = ToWorld(m.X, m.Z);
                    Vector2 v = _offset + Rotate(w);
                    if (Mathf.Abs(v.x) > viewSize.x * 0.5f + 40f || Mathf.Abs(v.y) > viewSize.y * 0.5f + 40f) continue;
                    bool sel = mi == selMarker;
                    if (sel) _ov.Disk(w, 13f, InstrumentTheme.MapSelect);   // élément choisi au clavier ou à la manette (v25)
                    DrawIcon(m, w);
                    _icons.Add(new Rect(v.x - 9f, v.y - 9f, 18f, 18f));
                    if (labels && m.Label.Length > 0)
                    {
                        // Personnages en petit (v18, lot A) ; l'école mise en avant est en gras, en tête des étiquettes.
                        float px = m.Emphasis ? EmphasisLabelPx : m.Icon == MapIcon.Person ? PersonLabelPx : LabelPx;
                        _req.Add(new LabelReq
                        {
                            Text = m.Label, At = v, Col = sel ? UiTheme.Accent : m.Emphasis ? InstrumentTheme.MapEmphasis : InstrumentTheme.MapMark,
                            Bold = m.Icon == MapIcon.Person || m.Emphasis || sel,
                            Prio = sel || m.Emphasis ? PrioSel : PriorityOf(m), Order = order++, Px = px,
                        });
                    }
                }
            // Repère (v12) : dans la vue, sa pastille et son nom ; hors de la vue, il reste au bord, dans sa direction.
            bool wpShown = waypoint.HasValue && showWaypoint;
            Vector2 wpAt = default;
            bool wpInside = false;
            if (wpShown)
            {
                Vector2 wv = ToView(waypoint.Value.x, waypoint.Value.y);
                Vector2 half = viewSize * 0.5f - new Vector2(16f, 16f);
                wpInside = Mathf.Abs(wv.x) <= half.x && Mathf.Abs(wv.y) <= half.y;
                wpAt = wpInside ? wv : ClampToRect(wv, half);
                if (selWaypoint && wpInside) _ov.Disk(ToWorld(waypoint.Value.x, waypoint.Value.y), 15f, InstrumentTheme.MapSelect);
                if (labels && wpInside)
                    _req.Add(new LabelReq { Text = Loc.Get("GPS_WAYPOINT"), At = wpAt, Col = MapColors.Waypoint, Prio = 0, Order = order++, Px = LabelPx });
            }
            // Le pilote (flèche dessinée après les étiquettes) est réservé ici : aucun nom ne passe sur sa flèche.
            if (showPlayer)
            {
                var pr = ToView(playerX, playerZ);
                _icons.Add(new Rect(pr.x - 22f, pr.y - 22f, 44f, 44f));
            }
            PlaceLabels(viewSize * 0.5f);
            _ov.End();

            // Repères non tournés : le joueur (flèche qui suit le cap, bien visible) et le nord.
            _screen.Begin();
            Vector2 pv = ToView(playerX, playerZ);
            Vector2 fwdWorld = new Vector2(Mathf.Sin(headingRad), Mathf.Cos(headingRad));
            Vector2 fwd = Rotate(fwdWorld).normalized;
            Vector2 side = new Vector2(-fwd.y, fwd.x);
            if (showPlayer)   // « Toi » peut être masqué par le filtre (v25)
            {
                _screen.Disk(pv, 19f, new Color(MapColors.Pilot.r, MapColors.Pilot.g, MapColors.Pilot.b, 0.25f));
                PilotArrow(pv, fwd, side, 1.35f, InstrumentTheme.MapMark);
                PilotArrow(pv, fwd, side, 1f, MapColors.Pilot);
            }
            if (wpShown)
            {
                Color wc = ChMickair.Game.World.WaypointBeacon.Tint;
                _screen.Polyline(new[] { pv, wpAt }, 2, new Color(wc.r, wc.g, wc.b, 0.55f), 2f);
                float r = wpInside ? 1f : 0.8f;
                // Anneau (le lieu du dessous reste lisible) et point au centre.
                var ring = Circle(wpAt, 13f * r, 24);
                _screen.Polyline(ring, ring.Length, InstrumentTheme.MapHalo, 5f * r);
                _screen.Polyline(ring, ring.Length, wc, 2.5f * r);
                _screen.Disk(wpAt, 2.2f * r, InstrumentTheme.MapMark);
            }
            if (showNorth)
            {
                Vector2 nUp = Rotate(new Vector2(0f, 1f));
                Vector2 c = new Vector2(viewSize.x * 0.5f - 24f, viewSize.y * 0.5f - 24f);
                _screen.Disk(c, 14f, InstrumentTheme.MapHalo);
                _screen.Triangle(c + nUp * 11f, c + Rotate(new Vector2(4f, -2f)), c + Rotate(new Vector2(-4f, -2f)), UiTheme.StateDanger);
                _screen.Triangle(c - nUp * 11f, c + Rotate(new Vector2(4f, 2f)), c + Rotate(new Vector2(-4f, 2f)), InstrumentTheme.MapMark);
            }
            _screen.End();
        }

        /// <summary>Colonnes actives (P1) : disque plein (en montée) ou anneau (coupée du sol), au rayon croissant avec la force,
        /// cerclé de noir ; flèche de dérive (chemin de 4 minutes, borné) ; la colonne qui a atteint le plafond a un point clair.</summary>
        void DrawThermals(Vector2 viewSize)
        {
            var dark = InstrumentTheme.MapHalo;
            foreach (var t in Thermals)
            {
                Vector2 w = ToWorld(t.X, t.Z);
                Vector2 v = _offset + Rotate(w);
                if (Mathf.Abs(v.x) > viewSize.x * 0.5f + 60f || Mathf.Abs(v.y) > viewSize.y * 0.5f + 60f) continue;
                Color c = t.Cut ? ThermalCut : ThermalRising;
                float r = ThermalMarks.MarkerRadiusPx(t.Strength);
                float len = ThermalMarks.ArrowLengthM(t.DriftX, t.DriftZ);
                if (len > 0f)
                {
                    float sp = Mathf.Sqrt(t.DriftX * t.DriftX + t.DriftZ * t.DriftZ);
                    Vector2 tip = ToWorld(t.X + t.DriftX / sp * len, t.Z + t.DriftZ / sp * len);
                    Vector2 d = (tip - w).normalized;
                    Vector2 n = new Vector2(-d.y, d.x);
                    EnsureBuf(2);
                    _buf[0] = w; _buf[1] = tip;
                    _ov.Polyline(_buf, 2, dark, 4.5f);
                    _ov.Polyline(_buf, 2, c, 2f);
                    _ov.Triangle(tip + d * 7f, tip + n * 4.5f, tip - n * 4.5f, dark);
                    _ov.Triangle(tip + d * 5.5f, tip + n * 3.2f, tip - n * 3.2f, c);
                }
                _ov.Disk(w, r + 1.5f, dark);
                _ov.Disk(w, r, c);
                if (t.Cut) _ov.Disk(w, r * 0.55f, InstrumentTheme.MapInk);   // anneau : coupée du sol
                else if (t.AtCeiling) _ov.Disk(w, r * 0.35f, InstrumentTheme.MapMark);    // point clair : a atteint le plafond
            }
        }

        /// <summary>Flèche du pilote (pointe devant, cap), de taille `k` fois la taille de base.</summary>
        void PilotArrow(Vector2 pv, Vector2 fwd, Vector2 side, float k, Color c)
        {
            Vector2 tip = pv + fwd * 19f * k, backL = pv - fwd * 11f * k + side * 11f * k, backR = pv - fwd * 11f * k - side * 11f * k;
            Vector2 notch = pv - fwd * 6f * k;
            _screen.Triangle(tip, backL, notch, c);
            _screen.Triangle(tip, notch, backR, c);
        }

        /// <summary>Icône d'un repère : contour noir, puis la forme (disque, personnage, carré pour maison et gare, petit disque).</summary>
        void DrawIcon(MapMarker m, Vector2 w)
        {
            switch (m.Icon)
            {
                case MapIcon.Person:
                    if (m.Quest)   // v33 : anneau doré épais cerclé de noir (quête à faire), plus grand que les pastilles de décollage
                    {
                        _ov.Disk(w, 16f, InstrumentTheme.MapInk);
                        _ov.Disk(w, 14f, UiTheme.Accent);
                        _ov.Disk(w, 10.5f, InstrumentTheme.MapInk);
                    }
                    _ov.Disk(w, 8.5f, InstrumentTheme.MapMark);
                    _ov.Disk(w, 6.5f, m.Color);
                    break;
                case MapIcon.House:
                case MapIcon.School:
                case MapIcon.Station:
                {
                    float s = m.Icon == MapIcon.Station ? 6.5f : 5f, o = s + 1.8f;
                    _ov.Triangle(w + new Vector2(-o, -o), w + new Vector2(o, -o), w + new Vector2(o, o), InstrumentTheme.MapMark);
                    _ov.Triangle(w + new Vector2(-o, -o), w + new Vector2(o, o), w + new Vector2(-o, o), InstrumentTheme.MapMark);
                    _ov.Triangle(w + new Vector2(-s, -s), w + new Vector2(s, -s), w + new Vector2(s, s), m.Color);
                    _ov.Triangle(w + new Vector2(-s, -s), w + new Vector2(s, s), w + new Vector2(-s, s), m.Color);
                    break;
                }
                case MapIcon.Stop:
                    _ov.Disk(w, 5.5f, InstrumentTheme.MapHalo);
                    _ov.Disk(w, 4f, m.Color);
                    break;
                default:
                    _ov.Disk(w, 5f, InstrumentTheme.MapHalo);
                    _ov.Disk(w, 3.6f, m.Color);
                    break;
            }
        }

        /// <summary>Nom d'un lieu sur la carte (v32) : un atterrissage n'écrit « · manche à air » qu'à partir du zoom ×2.</summary>
        string PoiLabel(Poi p)
        {
            string name = Loc.PlaceName(p.Id, p.Name);
            return p.Type == "landing" && !FullLandingNames ? Loc.ShortName(name) : name;
        }

        /// <summary>Priorité d'étiquette d'un repère du jeu (v32) : école, gare et pièces d'abord ; personnages, maisons et
        /// hameaux ensuite (zoom 2, la pastille reste visible à ×1) ; arrêts de navette « Arrêt de … » en dernier (zoom 3).</summary>
        static int PriorityOf(MapMarker m)
        {
            if (m.Icon == MapIcon.Person) return PrioHamlet;
            if (m.Icon == MapIcon.House) return PrioHamlet;
            if (m.Icon == MapIcon.Stop) return m.Color == MapColors.Hamlet ? PrioHamlet : PrioStop;
            return PrioPerson;
        }

        /// <summary>Place les étiquettes demandées, la plus prioritaire d'abord ; celles qui ne trouvent aucune place libre
        /// ne sont pas dessinées (jamais deux noms superposés).</summary>
        void PlaceLabels(Vector2 half)
        {
            _req.Sort((a, b) => a.Prio != b.Prio ? a.Prio.CompareTo(b.Prio) : a.Order.CompareTo(b.Order));
            _placed.Clear();
            _placed.AddRange(_icons);   // une étiquette ne passe pas sur une icône (v18, lot A)
            // v22 : au-delà de 100 %, les noms grandissent avec le texte du réglage, et leur largeur est celle du texte mesuré
            // (et non une estimation) : « Décollage des Alpages » reste dans le cadre, les noms voisins ne se chevauchent pas.
            float k = Mathf.Max(1f, GameSettings.TextScale) * Mathf.Max(0.5f, LabelScale);
            int used = 0;
            _shown.Clear();
            foreach (var r in _req)
            {
                if (r.Prio > LabelLevel) continue;   // v26 : selon le zoom, les étiquettes les moins importantes ne sont pas posées
                if (_shown.Contains(r.Text)) continue;   // v32 : un même nom (téléphérique aux deux gares) n'est écrit qu'une fois
                float px = r.Px * k;
                var t = LabelAt(used);
                t.text = r.Text;
                t.color = r.Col;
                t.fontSize = px;
                t.fontStyle = r.Bold ? FontStyles.Bold : FontStyles.Normal;
                float w = Mathf.Ceil(t.GetPreferredValues(r.Text).x) + 8f;
                if (!TryPlace(w, r.At, px, half, out var pos))
                {
                    t.gameObject.SetActive(false);
                    continue;
                }
                var rt = (RectTransform)t.transform;
                rt.anchoredPosition = pos;
                rt.sizeDelta = new Vector2(w, px * 1.25f);
                _shown.Add(r.Text);
                used++;
            }
            for (int i = used; i < _labelPool.Count; i++) _labelPool[i].gameObject.SetActive(false);
        }

        /// <summary>Cercle (n segments, fermé) autour de c.</summary>
        static Vector2[] Circle(Vector2 c, float r, int n)
        {
            var o = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                o[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            return o;
        }

        /// <summary>Ramène un point de la vue sur le bord du rectangle `half` (centré), dans la même direction.</summary>
        static Vector2 ClampToRect(Vector2 p, Vector2 half)
        {
            float s = Mathf.Min(half.x / Mathf.Max(Mathf.Abs(p.x), 1e-3f), half.y / Mathf.Max(Mathf.Abs(p.y), 1e-3f));
            return s < 1f ? p * s : p;
        }

        // Étiquettes : à droite puis à gauche du repère, à plusieurs hauteurs ; une étiquette sans place libre n'est pas dessinée.
        static readonly float[] LabelSlots = { 0f, -14f, 14f, -26f, 26f };   // au plus 26 px : plus loin, on ne savait plus à quel point le nom se rapporte
        readonly List<Rect> _placed = new List<Rect>();
        readonly HashSet<string> _shown = new HashSet<string>();

        bool TryPlace(float w, Vector2 at, float px, Vector2 half, out Vector2 pos)
        {
            // Hauteur de boîte : interligne et contour (1,35 × corps) ; marge de 3 px entre deux étiquettes (test sur toutes les
            // étiquettes déjà posées, quelle que soit leur priorité, et sur les repères et le pilote).
            float h = px * 1.35f;
            const float edge = 4f;
            const float gap = 3f;
            for (int side = 0; side < 2; side++)
                foreach (float dy in LabelSlots)
                {
                    // v20 : l'étiquette s'écarte de 14 px du repère (pic, broche d'un personnage) : aucun contact avec l'icône.
                    Vector2 p = new Vector2(side == 0 ? at.x + 14f : at.x - 14f - w, at.y + dy);
                    // Jamais tronquée au bord : si l'étiquette déborde, elle est ramenée vers l'intérieur de la carte.
                    p.x = Mathf.Clamp(p.x, -half.x + edge, Mathf.Max(-half.x + edge, half.x - w - edge));
                    p.y = Mathf.Clamp(p.y, -half.y + h * 0.5f + edge, half.y - h * 0.5f - edge);
                    var r = new Rect(p.x, p.y - h * 0.5f, w, h);
                    var room = new Rect(r.x - gap, r.y - gap, r.width + 2f * gap, r.height + 2f * gap);
                    bool clash = false;
                    foreach (var q in _placed)
                        if (q.Overlaps(room)) { clash = true; break; }
                    if (clash) continue;
                    _placed.Add(r);
                    pos = p;
                    return true;
                }
            pos = default;
            return false;
        }

        TextMeshProUGUI LabelAt(int i)
        {
            while (_labelPool.Count <= i)
            {
                var t = UiKit.Label(_labels, "Nom", "", 14f, InstrumentTheme.MapMark, TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(260f, 22f), true);
                // Taille gérée par Draw (réglage × taille de base) : hors ajustement automatique, sur une seule ligne.
                UiKit.Fixed(t, 14f);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                // v24 : contour sombre : les noms restent lisibles sur les crêtes claires (neige, roche).
                t.outlineWidth = 0.2f;
                t.outlineColor = (Color32)InstrumentTheme.MapInk;
                _labelPool.Add(t);
            }
            var lab = _labelPool[i];
            lab.gameObject.SetActive(true);
            return lab;
        }

        void EnsureBuf(int n)
        {
            if (_buf.Length < n) Array.Resize(ref _buf, n * 2);
        }
    }
}
