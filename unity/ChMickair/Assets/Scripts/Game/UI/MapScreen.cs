using System;
using System.Collections.Generic;
using ChMickair.Game;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using SN = System.Numerics;

// Carte topographique (touche M, game/src/ui/map_screen.gd) : relief ombré, sentiers, lieux (les
// décollages secrets n'apparaissent qu'une fois découverts), position et cap, itinéraire en cours.
// v25 : filtres par catégorie (cases de la légende, à gauche de la carte, mémorisées), liste des éléments
// affichés triée par distance (à droite), surbrillance sur la carte. Clic ou Entrée sur un lieu → fiche (distance,
// dénivelé, itinéraire), puis « Suivre le sentier » ou « S’y rendre ». Entrée sur un personnage, une maison, une gare…
// pose un repère. Clavier : flèches (choisir), Tab (zone : légende, liste, fiche, carte), Entrée. Manette : croix,
// A, LB / RB (zones), B ferme. Un clic ailleurs que sur un élément pose le repère ; un re-clic dessus l'efface.
// En vol, la carte se consulte sans itinéraire ni téléportation.
// v26 : zoom (molette, + / −, gâchettes LT / RT, Origine ou Y : vue entière) et déplacement (glisser à la souris, flèches
// ↑ ↓ ou Maj + ← →, stick droit) ; ← / → (ou croix gauche / droite) choisissent l'élément précédent / suivant et centrent
// la carte dessus. Les étiquettes se masquent selon le zoom (les moins importantes d'abord) et ne se chevauchent jamais.
namespace ChMickair.Game.UI
{
    /// <summary>Déplacements de la carte : flèches ou croix, Tab et LB / RB (zones), Entrée ou A (valider).</summary>
    public enum MapNav { Up, Down, Left, Right, NextZone, PrevZone, Accept }

    public sealed class MapScreen
    {
        const float PoiPickRadius = 22f, TargetPickRadius = 16f, CursorSpeed = 520f;
        // v26 : zoom (1 = région entière, 8 = le plus près) et déplacement (fractions de la vue par seconde).
        const float MinZoom = 1f, MaxZoom = 8f, ZoomStep = 1.25f, DragPx = 6f, PanRate = 0.6f, PadPanRate = 0.9f, ZoomRepeatS = 0.3f;
        // Étiquettes : à zoom 2 et plus, les sommets (les moins prioritaires) s'ajoutent aux lieux et aux personnages.
        const float LabelsAllZoom = 2f;
        // Carré de carte (centre x = -360 : bord gauche à 20 px du bord de l'écran) ; colonnes de droite.
        const float MapSide = 840f, MapCenterX = -360f;
        const float ColLegendX = 880f, ColLegendW = 300f, ColSideX = 1200f, ColSideW = 380f, BottomY = 880f;
        const int ZoneLegend = 0, ZoneList = 1, ZoneFiche = 2, ZoneMap = 3, ZoneCount = 4;
        const int LegendButtons = 14;   // 12 catégories, puis Tout et Rien
        const int ListPool = 14;
        const float ListRowPitch = 34f, ListRowH = 30f, ListHeadH = 30f;
        const string MaskKey = "cm.mapfilter", WpKey = "WP";

        static readonly IList<MapMarker> NoMarkers = new List<MapMarker>();

        /// <summary>Une ligne de la légende : catégorie, couleur, forme (carré ou disque), clé de texte.</summary>
        readonly struct LegendRowDef
        {
            public readonly MapCategory Cat;
            public readonly Color Col;
            public readonly bool Square;
            public readonly string Key;

            public LegendRowDef(MapCategory cat, Color col, bool square, string key)
            {
                Cat = cat; Col = col; Square = square; Key = key;
            }
        }

        /// <summary>Ordre de la légende : le même que MapFilter.Legend (douze lignes).</summary>
        static readonly LegendRowDef[] Rows =
        {
            new LegendRowDef(MapCategory.Player, MapColors.Pilot, false, "LEGEND_PILOT"),   // la flèche (▲) : même forme que sur la carte
            new LegendRowDef(MapCategory.Takeoff, MapColors.Takeoff, false, "LEGEND_TAKEOFF"),
            new LegendRowDef(MapCategory.Landing, MapColors.Landing, true, "LEGEND_LANDING"),
            new LegendRowDef(MapCategory.Summit, MapColors.Summit, false, "LEGEND_SUMMIT"),
            new LegendRowDef(MapCategory.Village, MapColors.Village, false, "LEGEND_VILLAGE"),
            new LegendRowDef(MapCategory.Cable, MapColors.Cable, true, "LEGEND_CABLE"),
            new LegendRowDef(MapCategory.Stop, MapColors.Stop, false, "LEGEND_STOP"),
            new LegendRowDef(MapCategory.Person, MapColors.Person, false, "LEGEND_PERSON"),
            new LegendRowDef(MapCategory.House, MapColors.House, true, "LEGEND_HOUSE"),
            new LegendRowDef(MapCategory.School, MapColors.School, true, "LEGEND_SCHOOL"),
            new LegendRowDef(MapCategory.Waypoint, MapColors.Waypoint, false, "LEGEND_WAYPOINT"),
            new LegendRowDef(MapCategory.SpecialCoin, MapColors.SpecialCoin, false, "LEGEND_SPECIAL_COIN"),
        };

        /// <summary>Élément de la carte pouvant être choisi : lieu (sentier), repère du jeu, personnage, point marqué.</summary>
        sealed class Entry
        {
            public string Key = "", Name = "";
            public MapCategory Cat;
            public float X, Z, Dist;
            public Poi Poi;               // lieu (décollage, sommet, village, atterrissage) ; null pour les autres
            public int MarkerIndex = -1;  // index dans la liste des repères de l'image
            public bool Waypoint;         // le repère posé par le joueur
        }

        readonly ValleyBootstrap _o;
        readonly Func<Poi, bool> _visible;
        readonly Func<Poi, bool> _poiShown;
        readonly Func<MapMarker, bool> _markerShown;
        RectTransform _root, _fichePanel, _listArea;
        RegionMapView _map;
        TextMeshProUGUI _info, _listTitle, _listEmpty;
        Button _follow, _go, _target, _close;
        readonly Button[] _legendBtns = new Button[LegendButtons];
        readonly Image[] _legendBoxes = new Image[12];
        readonly Button[] _rowBtns = new Button[ListPool];
        readonly TextMeshProUGUI[] _rowText = new TextMeshProUGUI[ListPool], _rowDist = new TextMeshProUGUI[ListPool];
        readonly Image[] _rowSwatch = new Image[ListPool], _rowMark = new Image[ListPool];
        Image _cursor;
        Vector2 _cursorPos;
        bool _padUsed, _readOnly;
        // v26 : vue de la carte (zoom, centre en mètres) et saisies souris / gâchettes.
        float _zoom = 1f, _cx, _cz;
        bool _pressing, _dragging, _ltHeld, _rtHeld, _viewReady;
        Vector2 _pressAt, _pressLocal, _lastMouse;
        float _zoomRepeatT;
        Image _scaleBar;
        TextMeshProUGUI _scaleTxt;
        int _mask, _zone = ZoneMap, _fi, _listTop, _rowCount = ListPool;
        string _selKey = "", _ficheKey = "";
        Button _lastFocus;
        IList<MapMarker> _markers = NoMarkers;
        readonly List<Entry> _cand = new List<Entry>();
        readonly List<MapPick> _picks = new List<MapPick>();
        readonly List<Entry> _entries = new List<Entry>();

        public bool IsOpen { get; private set; }

        /// <summary>Déclenché quand le joueur choisit « Y aller directement » (la carte se ferme).</summary>
        public event Action<Poi> Teleported;

        public MapScreen(Transform canvas, ValleyBootstrap owner, Func<Poi, bool> visible)
        {
            _o = owner;
            _visible = visible;
            _poiShown = p => _visible(p) && MapFilter.Shown(_mask, MapFilter.OfPoi(p.Type));
            _markerShown = m => MapFilter.Shown(_mask, m.Category);
            _mask = MapFilter.Clean(PlayerPrefs.GetInt(MaskKey, MapFilter.AllMask));
            _root = UiKit.Obj(canvas, "Carte plein écran", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 900f));
            UiKit.Stretch(_root);
            var bg = UiKit.Box(_root, "Fond", new Color(0.02f, 0.03f, 0.05f, 0.97f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, null);
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = true;

            // Carré de carte à gauche, nord en haut (même cadrage que la version Godot).
            _map = new RegionMapView(_root, owner.Region, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(MapCenterX, 0f), new Vector2(MapSide, MapSide), true);
            // v26 : clic, glisser et molette sont lus dans Tick (un glisser ne valide pas l'élément sous le pointeur).
            // Curseur de manette : anneau au centre de la carte, caché tant que la manette n'a pas servi.
            _cursor = UiKit.Box(_map.Viewport, "Curseur", new Color(0.6f, 1f, 0.97f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                Vector2.zero, new Vector2(26f, 26f), UiKit.RingOf(0.14f));
            _cursor.raycastTarget = false;
            _cursor.gameObject.SetActive(false);
            // Échelle (v26) : barre et longueur, en bas à gauche de la carte (suit le zoom).
            _scaleBar = UiKit.Box(_map.Viewport, "Echelle", new Color(1f, 1f, 1f, 0.9f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 40f), new Vector2(100f, 4f));
            _scaleBar.raycastTarget = false;
            _scaleTxt = UiKit.Label(_map.Viewport, "EchelleTexte", "", 14f, UiKit.Soft, TextAlignmentOptions.MidlineLeft,
                                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 12f), new Vector2(300f, 22f));
            _scaleTxt.raycastTarget = false;

            BuildLegend(_root);
            BuildHelp(_root);
            BuildSide(_root);
            _close = UiKit.Button(_root, "", 16f, UiKit.TopLeft, UiKit.TopLeft, P(ColLegendX, 812f), new Vector2(ColLegendW, 40f), Close);
            NoNav(_close);
            _root.gameObject.SetActive(false);
        }

        static Vector2 P(float x, float y) => new Vector2(x, -y);

        /// <summary>Pas de navigation automatique de l'EventSystem : les touches passent par cet écran.</summary>
        static void NoNav(Selectable s) => s.navigation = new Navigation { mode = Navigation.Mode.None };

        /// <summary>Légende (colonne de gauche) : une case par catégorie, « Tout » et « Rien », mémorisés.</summary>
        void BuildLegend(RectTransform root)
        {
            var panel = UiKit.Panel(root, "Légende", UiKit.TopLeft, UiKit.TopLeft, P(ColLegendX, 20f), new Vector2(ColLegendW, 484f), 0.9f).rectTransform;
            UiKit.Label(panel, "Titre", Loc.Get("LEGEND_TITLE"), 16f, UiKit.Soft, TextAlignmentOptions.MidlineLeft,
                        UiKit.TopLeft, UiKit.TopLeft, P(16f, 12f), new Vector2(268f, 22f));
            var hint = UiKit.Paragraph(panel, "Conseil", 13f, UiKit.Muted, UiKit.TopLeft, UiKit.TopLeft, P(16f, 38f), 268f);
            UiKit.SetText(hint, Loc.Get("MAP_FILTER_HINT"));
            var all = UiKit.Button(panel, "", 15f, UiKit.TopLeft, UiKit.TopLeft, P(16f, 78f), new Vector2(134f, 28f), () => SetMask(MapFilter.AllMask));
            var none = UiKit.Button(panel, "", 15f, UiKit.TopLeft, UiKit.TopLeft, P(158f, 78f), new Vector2(126f, 28f), () => SetMask(0));
            UiKit.SetText(all.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("MAP_FILTER_ALL"));
            UiKit.SetText(none.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("MAP_FILTER_NONE"));
            NoNav(all);
            NoNav(none);
            _legendBtns[12] = all;
            _legendBtns[13] = none;
            for (int i = 0; i < Rows.Length; i++)
                _legendBtns[i] = LegendRow(panel, Rows[i], P(16f, 116f + i * 30f), i);
        }

        /// <summary>Une ligne de filtre : case (pleine = affichée), forme et couleur du repère, nom. Clic ou Entrée la bascule.</summary>
        Button LegendRow(Transform parent, LegendRowDef r, Vector2 pos, int index)
        {
            var b = UiKit.Button(parent, "", 14f, UiKit.TopLeft, UiKit.TopLeft, pos, new Vector2(268f, 27f), null, TextAlignmentOptions.MidlineLeft);
            UiKit.Tint(b, UiKit.CardFill, new Color(1f, 1f, 1f, 0.13f), new Color(1f, 1f, 1f, 0.2f));
            NoNav(b);
            var name = b.GetComponentInChildren<TextMeshProUGUI>();
            name.margin = new Vector4(54f, 0f, 6f, 0f);
            SetFitText(name, Loc.Get(r.Key), ColLegendW - 60f, 14f);
            var box = UiKit.Box(b.transform, "Case", UiKit.SwitchOff, UiKit.TopLeft, UiKit.TopLeft, P(8f, 6.5f), new Vector2(14f, 14f), UiKit.Rounded);
            box.raycastTarget = false;
            _legendBoxes[index] = box;
            if (r.Cat == MapCategory.Player)
            {
                var arrow = UiKit.Label(b.transform, "Forme", UiKit.Symbol("▲"), 18f, r.Col, TextAlignmentOptions.Center,
                                        UiKit.TopLeft, UiKit.TopLeft, P(28f, 4f), new Vector2(20f, 20f), false);
                arrow.raycastTarget = false;
            }
            else
            {
                var shape = UiKit.Box(b.transform, "Forme", r.Col, UiKit.TopLeft, UiKit.TopLeft, P(28f, 6.5f), new Vector2(14f, 14f), r.Square ? null : UiKit.Circle);
                shape.raycastTarget = false;
            }
            var cat = r.Cat;
            b.onClick.AddListener(() => ToggleCat(cat));
            return b;
        }

        /// <summary>Aide des commandes (bas de la colonne de gauche) : clavier, manette, souris.</summary>
        void BuildHelp(RectTransform root)
        {
            var panel = UiKit.Panel(root, "Aide de la carte", UiKit.TopLeft, UiKit.TopLeft, P(ColLegendX, 520f), new Vector2(ColLegendW, 276f), 0.9f).rectTransform;
            var t = UiKit.Paragraph(panel, "Texte", 13f, UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, P(14f, 14f), ColLegendW - 28f);
            UiKit.SetText(t, Loc.Get("MAP_KEYS_KB") + "\n\n" + Loc.Get("MAP_KEYS_PAD") + "\n\n" + Loc.Get("MAP_KEYS_MOUSE"));
        }

        /// <summary>Colonne de droite : fiche de l'élément ouvert (en haut), puis la liste des éléments affichés, par distance.</summary>
        void BuildSide(RectTransform root)
        {
            _fichePanel = UiKit.Panel(root, "Fiche", UiKit.TopLeft, UiKit.TopLeft, P(ColSideX, 20f), new Vector2(ColSideW, 300f), 0.9f).rectTransform;
            _info = UiKit.Paragraph(_fichePanel, "Texte", 15f, UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, P(16f, 14f), ColSideW - 32f);
            _follow = UiKit.Button(_fichePanel, "", 16f, UiKit.TopLeft, UiKit.TopLeft, P(16f, 0f), new Vector2(ColSideW - 32f, 36f), FollowRoute);
            _go = UiKit.PrimaryButton(_fichePanel, "", 16f, UiKit.TopLeft, UiKit.TopLeft, P(16f, 0f), new Vector2(ColSideW - 32f, 36f), Teleport);
            _target = UiKit.Button(_fichePanel, "", 16f, UiKit.TopLeft, UiKit.TopLeft, P(16f, 0f), new Vector2(ColSideW - 32f, 36f), ToggleTarget);
            NoNav(_follow);
            NoNav(_go);
            NoNav(_target);
            _listTitle = UiKit.Label(root, "Titre de la liste", "", 15f, UiKit.Cyan, TextAlignmentOptions.MidlineLeft,
                                     UiKit.TopLeft, UiKit.TopLeft, P(ColSideX, 300f), new Vector2(ColSideW, 24f));
            _listEmpty = UiKit.Paragraph(root, "Liste vide", 15f, UiKit.Muted, UiKit.TopLeft, UiKit.TopLeft, P(ColSideX, 340f), ColSideW);
            UiKit.SetText(_listEmpty, Loc.Get("MAP_LIST_EMPTY"));
            _listArea = UiKit.Obj(root, "Zone de la liste", UiKit.TopLeft, UiKit.TopLeft, P(ColSideX, 400f), new Vector2(ColSideW, 100f));
            for (int i = 0; i < ListPool; i++) BuildRow(root, i);
        }

        /// <summary>Une ligne de la liste : repère choisi (barre dorée), forme, nom, distance. Réutilisée au défilement.</summary>
        void BuildRow(RectTransform root, int i)
        {
            int idx = i;
            var b = UiKit.Button(root, "", 14f, UiKit.TopLeft, UiKit.TopLeft, P(ColSideX, 0f), new Vector2(ColSideW, ListRowH), () => OnRowClick(idx), TextAlignmentOptions.MidlineLeft);
            UiKit.Tint(b, UiKit.CardFill, new Color(1f, 1f, 1f, 0.13f), new Color(1f, 1f, 1f, 0.2f));
            NoNav(b);
            _rowText[i] = b.GetComponentInChildren<TextMeshProUGUI>();
            _rowText[i].margin = new Vector4(34f, 0f, 96f, 0f);
            _rowMark[i] = UiKit.Box(b.transform, "Choisi", UiKit.Gold, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(4f, ListRowH), null);
            _rowMark[i].raycastTarget = false;
            _rowMark[i].gameObject.SetActive(false);
            _rowSwatch[i] = UiKit.Box(b.transform, "Forme", Color.white, UiKit.TopLeft, UiKit.TopLeft, P(12f, 9f), new Vector2(12f, 12f), null);
            _rowSwatch[i].raycastTarget = false;
            _rowDist[i] = UiKit.Label(b.transform, "Distance", "", 13f, UiKit.Muted, TextAlignmentOptions.MidlineRight,
                                      new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(86f, 26f));
            _rowDist[i].raycastTarget = false;
            _rowBtns[i] = b;
            b.gameObject.SetActive(false);
        }

        /// <summary>Texte sur une seule ligne, police réduite pour tenir dans `width` (jamais sous 60 %). Retiré du suivi
        /// automatique de UiKit (qui renvoie à la ligne), pour que le réglage du texte ne le casse pas.</summary>
        static void SetFitText(TextMeshProUGUI t, string text, float width, float baseSize)
        {
            if (t == null || t.text == text) return;   // inchangé : rien à refaire (la liste se relit à chaque image)
            UiKit.Fixed(t, baseSize);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = false;
            UiKit.SetText(t, text);
            float full = UiKit.Fs(baseSize);
            t.fontSize = full;
            float pw = t.GetPreferredValues(text).x;
            if (pw > width && pw > 0f) t.fontSize = Mathf.Max(full * 0.6f, full * width / pw);
        }

        static LegendRowDef RowOf(MapCategory c)
        {
            foreach (var r in Rows) if (r.Cat == c) return r;
            return new LegendRowDef(c, Color.white, false, "");
        }

        static string KeyOf(MapCategory c) => RowOf(c).Key;

        /// <summary>Sélectionne un lieu (fiche ouverte) ; sans effet si la carte n'est pas ouverte ou si le lieu est caché.</summary>
        public void Select(string id)
        {
            var poi = _o.Region.Poi(id);
            BuildEntries();
            _selKey = poi != null && _poiShown(poi) ? id : "";
            _ficheKey = _selKey;
            if (poi != null) CenterOn(poi.X, poi.Z);
            Refresh();
        }

        public void Open(bool readOnly)
        {
            _readOnly = readOnly;
            _selKey = "";
            _ficheKey = "";
            _zone = ZoneMap;
            _fi = 0;
            _listTop = 0;
            IsOpen = true;
            _padUsed = false;
            _cursorPos = Vector2.zero;
            _cursor.gameObject.SetActive(false);
            ResetView();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            RefreshFilterRows();
            Refresh();
        }

        /// <summary>Règle la vue (zoom 1 à 8, centre en mètres) : captures et tests. Le zoom est borné comme à la souris.</summary>
        public void FocusView(float zoom, float x, float z)
        {
            _zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            CenterOn(x, z);
        }

        /// <summary>Vue entière (zoom 1, centre de la région) : à l'ouverture, et sur Origine ou Y.</summary>
        void ResetView()
        {
            var r = _o.Region.Hf;
            _zoom = 1f;
            _cx = r.OriginX + r.SizeM * 0.5f;
            _cz = r.OriginZ + r.SizeM * 0.5f;
            _viewReady = true;
            _pressing = _dragging = false;
        }

        /// <summary>Mètres par pixel de la vue : la région entière tient dans le carré, le zoom divise.</summary>
        float ViewMpp(float side) => _o.Region.Hf.SizeM / side / _zoom;

        /// <summary>Centre la vue sur un point (sélection au clavier, à la manette, dans la liste) ; sans changer le zoom.</summary>
        void CenterOn(float x, float z)
        {
            _cx = x;
            _cz = z;
        }

        /// <summary>Garde la vue dans la région (quand elle tient dans la région ; sinon, centrée).</summary>
        void ClampView(float side, float mpp)
        {
            var r = _o.Region.Hf;
            float half = side * mpp * 0.5f;
            float x0 = r.OriginX, z0 = r.OriginZ, size = r.SizeM;
            if (2f * half >= size) { _cx = x0 + size * 0.5f; _cz = z0 + size * 0.5f; return; }
            _cx = Mathf.Clamp(_cx, x0 + half, x0 + size - half);
            _cz = Mathf.Clamp(_cz, z0 + half, z0 + size - half);
        }

        /// <summary>Zoom par `factor` autour du point `p` (coordonnées de la vue, centre à 0) : le point reste sous le pointeur.</summary>
        void ZoomAt(float factor, Vector2 p)
        {
            float side = _map.Viewport.rect.width;
            float oldMpp = ViewMpp(side);
            float z = Mathf.Clamp(_zoom * factor, MinZoom, MaxZoom);
            if (Mathf.Approximately(z, _zoom)) return;
            float wx = _cx + p.x * oldMpp, wz = _cz - p.y * oldMpp;
            _zoom = z;
            float mpp = ViewMpp(side);
            _cx = wx - p.x * mpp;
            _cz = wz + p.y * mpp;
        }

        /// <summary>Déplace la vue : (dx, dy) dans le sens de l'écran (dy > 0 : vers le nord), en fractions de la vue × `k`.</summary>
        void Pan(float dx, float dy, float k)
        {
            float side = _map.Viewport.rect.width;
            float mpp = ViewMpp(side);
            _cx += dx * k * side * mpp;
            _cz -= dy * k * side * mpp;
        }

        public void Close()
        {
            IsOpen = false;
            if (_lastFocus != null) UiKit.SetFocus(_lastFocus, false);
            _lastFocus = null;
            _root.gameObject.SetActive(false);
        }

        /// <summary>Filtre de la carte (bits de MapFilter) : mémorisé d'une session à l'autre.</summary>
        public void SetFilter(int mask) => SetMask(mask);

        void SetMask(int mask)
        {
            _mask = MapFilter.Clean(mask);
            try
            {
                PlayerPrefs.SetInt(MaskKey, _mask);
                PlayerPrefs.Save();
            }
            catch (Exception) { }   // pas de sauvegarde possible : le filtre vaut pour la session
            RefreshFilterRows();
        }

        void ToggleCat(MapCategory c) => SetMask(MapFilter.Toggle(_mask, c));

        void RefreshFilterRows()
        {
            for (int i = 0; i < _legendBoxes.Length; i++)
                _legendBoxes[i].color = MapFilter.Has(_mask, Rows[i].Cat) ? UiKit.SwitchOn : UiKit.SwitchOff;
        }

        /// <summary>Redessine la carte (à chaque image tant qu'elle est ouverte) et lit clavier, souris et manette.</summary>
        public void Tick()
        {
            if (!IsOpen) return;
            ReadDevices(Time.unscaledDeltaTime);
            // L'EventSystem ne garde aucune sélection : Entrée et les flèches ne rejouent pas un bouton cliqué à la souris.
            var es = UiKit.Events;
            if (es != null && es.currentSelectedGameObject != null) es.SetSelectedGameObject(null);
            _markers = _o.AllMapMarkers() ?? NoMarkers;
            BuildEntries();
            if (!string.IsNullOrEmpty(_ficheKey) && Find(_ficheKey) == null) { _ficheKey = ""; Refresh(); }
            if (!string.IsNullOrEmpty(_selKey) && Find(_selKey) == null) _selKey = "";
            var fe = Find(_ficheKey);
            // La fiche d'un décollage suit le vent du site (ligne « Vent au site ») : relue à chaque image.
            if (fe != null && fe.Poi != null && fe.Poi.Type == "takeoff") Refresh();
            var w = _o.Walker;
            var r = _o.Region.Hf;
            float viewSide = _map.Viewport.rect.width;
            float mpp = ViewMpp(viewSide);
            if (!_viewReady) ResetView();
            ClampView(viewSide, mpp);
            _map.Frame(_cx, _cz, mpp, false, 0f, Vector2.zero);
            _map.LabelLevel = _zoom >= LabelsAllZoom ? 3 : 2;   // v26 : sommets seulement en zoom (les étiquettes restent sans chevauchement)
            UpdateScale(viewSide, mpp);
            Vector2? wp = _o.Target.IsSet ? new Vector2(_o.Target.X, _o.Target.Z) : (Vector2?)null;
            var sel = Find(_selKey);
            string selPoi = sel != null && sel.Poi != null ? sel.Key : "";
            int selMarker = sel != null ? sel.MarkerIndex : -1;
            bool selWp = sel != null && sel.Waypoint;
            _map.Draw(w.Position.X, w.Position.Z, w.Heading, _o.Region.Trails, w.IsFollowing ? w.Route : null, w.IsFollowing ? w.RouteIndex : 0,
                      null, _o.Region.Pois, _poiShown, selPoi, true, false, true, new Vector2(viewSide, viewSide), _markers, wp,
                      _markerShown, MapFilter.Has(_mask, MapCategory.Player), MapFilter.Has(_mask, MapCategory.Waypoint), selMarker, selWp);
            RefreshList();
            UpdateFocus();
        }

        /// <summary>Clavier, souris et manette, lus à chaque image : le dernier périphérique utilisé affiche le cadre de focus.
        /// v26 : ↑ ↓ (et Maj + ← →) déplacent la carte, ← → choisissent ; + / − et la molette zooment ; le glisser déplace.</summary>
        void ReadDevices(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            float side = _map.Viewport.rect.width;
            float mpp = ViewMpp(side);
            if (kb != null)
            {
                if (kb.anyKey.wasPressedThisFrame) UiKit.KeyboardNav = true;
                bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                // ↑ ↓ : déplacement sur la carte (zone carte) ; ailleurs, la liste et les zones les suivent.
                if (_zone == ZoneMap)
                {
                    float dy = (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
                    float dx = shift ? (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f) : 0f;
                    if (dx != 0f || dy != 0f) { Pan(dx, dy, PanRate * dt); }
                }
                if (kb.upArrowKey.wasPressedThisFrame && _zone != ZoneMap) Nav(MapNav.Up);
                if (kb.downArrowKey.wasPressedThisFrame && _zone != ZoneMap) Nav(MapNav.Down);
                if (kb.leftArrowKey.wasPressedThisFrame && !(shift && _zone == ZoneMap)) Nav(MapNav.Left);
                if (kb.rightArrowKey.wasPressedThisFrame && !(shift && _zone == ZoneMap)) Nav(MapNav.Right);
                if (kb.tabKey.wasPressedThisFrame) Nav(shift ? MapNav.PrevZone : MapNav.NextZone);
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Nav(MapNav.Accept);
                if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) ZoomAt(ZoomStep, Vector2.zero);
                if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) ZoomAt(1f / ZoomStep, Vector2.zero);
                if (kb.homeKey.wasPressedThisFrame) ResetView();
            }
            if (mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude > 0.5f) UiKit.KeyboardNav = false;
                bool inMap = RectTransformUtility.ScreenPointToLocalPointInRectangle(_map.Viewport, mp, null, out var local)
                             && _map.Viewport.rect.Contains(local);
                // Glisser (bouton gauche sur la carte) : la carte suit le pointeur ; sans glissement, c'est un clic.
                if (mouse.leftButton.wasPressedThisFrame && inMap)
                {
                    _pressing = true;
                    _dragging = false;
                    _pressAt = mp;
                    _lastMouse = mp;
                    _pressLocal = local;
                }
                if (_pressing)
                {
                    if (mouse.leftButton.isPressed)
                    {
                        if (!_dragging && (mp - _pressAt).sqrMagnitude > DragPx * DragPx) _dragging = true;
                        if (_dragging)
                        {
                            Vector2 d = (mp - _lastMouse) / Mathf.Max(0.0001f, _root.lossyScale.x);
                            _cx -= d.x * mpp;
                            _cz += d.y * mpp;
                        }
                    }
                    else
                    {
                        if (!_dragging) OnClick(_pressLocal);
                        _pressing = false;
                        _dragging = false;
                    }
                    _lastMouse = mp;
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f && _listArea != null && _listArea.gameObject.activeInHierarchy
                    && RectTransformUtility.ScreenPointToLocalPointInRectangle(_listArea, mp, null, out var listLocal)
                    && _listArea.rect.Contains(listLocal))
                    ScrollList(wheel > 0f ? -1 : 1);
                else if (wheel != 0f && inMap)
                    ZoomAt(wheel > 0f ? ZoomStep : 1f / ZoomStep, local);   // molette : zoom sous le pointeur
            }
            if (pad != null)
            {
                var s = pad.leftStick.ReadValue();
                if (s.sqrMagnitude > 0.04f || pad.buttonSouth.wasPressedThisFrame) _padUsed = true;
                if (_padUsed)
                {
                    _cursorPos += s * (CursorSpeed * Time.unscaledDeltaTime);
                    _cursorPos.x = Mathf.Clamp(_cursorPos.x, -side * 0.5f, side * 0.5f);
                    _cursorPos.y = Mathf.Clamp(_cursorPos.y, -side * 0.5f, side * 0.5f);
                    _cursor.rectTransform.anchoredPosition = _cursorPos;
                }
                _cursor.gameObject.SetActive(_padUsed && _zone == ZoneMap);
                // Stick droit : déplace la carte. Gâchettes : zoom (appui, puis répétition tant qu'elles restent enfoncées).
                var rs = pad.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.04f) { Pan(rs.x, rs.y, PadPanRate * dt); UiKit.KeyboardNav = true; }
                bool lt = pad.leftTrigger.ReadValue() > 0.5f, rt = pad.rightTrigger.ReadValue() > 0.5f;
                if (rt && !_rtHeld) { ZoomAt(ZoomStep, Vector2.zero); _zoomRepeatT = ZoomRepeatS; }
                if (lt && !_ltHeld) { ZoomAt(1f / ZoomStep, Vector2.zero); _zoomRepeatT = ZoomRepeatS; }
                if ((rt && _rtHeld) || (lt && _ltHeld))
                {
                    _zoomRepeatT -= dt;
                    if (_zoomRepeatT <= 0f)
                    {
                        ZoomAt(rt ? ZoomStep : 1f / ZoomStep, Vector2.zero);
                        _zoomRepeatT = ZoomRepeatS;
                    }
                }
                _rtHeld = rt;
                _ltHeld = lt;
                if (pad.buttonNorth.wasPressedThisFrame) ResetView();   // Y : vue entière
                if (pad.dpad.up.wasPressedThisFrame && _zone != ZoneMap) Nav(MapNav.Up);
                if (pad.dpad.down.wasPressedThisFrame && _zone != ZoneMap) Nav(MapNav.Down);
                if (pad.dpad.up.isPressed && _zone == ZoneMap) Pan(0f, 1f, PanRate * dt);
                if (pad.dpad.down.isPressed && _zone == ZoneMap) Pan(0f, -1f, PanRate * dt);
                if (pad.dpad.left.wasPressedThisFrame) Nav(MapNav.Left);
                if (pad.dpad.right.wasPressedThisFrame) Nav(MapNav.Right);
                if (pad.leftShoulder.wasPressedThisFrame) Nav(MapNav.PrevZone);
                if (pad.rightShoulder.wasPressedThisFrame) Nav(MapNav.NextZone);
                if (pad.buttonSouth.wasPressedThisFrame)
                {
                    // A : clique au curseur sur la carte ; ailleurs, valide l'élément en focus.
                    if (_zone == ZoneMap) OnClick(_cursorPos);
                    else Nav(MapNav.Accept);
                }
                if (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame
                    || pad.dpad.right.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame
                    || pad.rightShoulder.wasPressedThisFrame)
                    UiKit.KeyboardNav = true;
            }
        }

        /// <summary>Échelle : longueur ronde (100 m à 10 km) qui tient dans 60 à 150 px, en bas à gauche de la carte.</summary>
        void UpdateScale(float side, float mpp)
        {
            float[] steps = { 100f, 200f, 500f, 1000f, 2000f, 5000f, 10000f };
            float len = steps[0];
            foreach (float st in steps) if (st / mpp <= 150f) len = st;
            float px = Mathf.Max(20f, len / mpp);
            _scaleBar.rectTransform.sizeDelta = new Vector2(px, 4f);
            string zoomTxt = Loc.F("MAP_ZOOM", UiKit.Dec(_zoom, 1));
            UiKit.SetText(_scaleTxt, zoomTxt + "   " + UiKit.Km(len));
        }

        /// <summary>Une commande de navigation. Tab et LB / RB changent de zone ; les flèches déplacent le focus dans la
        /// zone (légende, fiche) ou le repère en surbrillance (liste, carte) ; Entrée ou A valide.</summary>
        public void Nav(MapNav n)
        {
            switch (n)
            {
                case MapNav.NextZone: SetZone((_zone + 1) % ZoneCount); return;
                case MapNav.PrevZone: SetZone((_zone + ZoneCount - 1) % ZoneCount); return;
                case MapNav.Accept: Accept(); return;
            }
            bool up = n == MapNav.Up, down = n == MapNav.Down;
            if (_zone == ZoneLegend)
            {
                if (up || down) _fi = Wrap(_fi + (down ? 1 : -1), LegendButtons);
            }
            else if (_zone == ZoneFiche)
            {
                if (up || down) _fi = Wrap(_fi + (down ? 1 : -1), FicheButtons().Count);
            }
            else if (n == MapNav.Left) StepSelection(-1);   // v26 : ← → choisissent (carte et liste)
            else if (n == MapNav.Right) StepSelection(1);
            else if (n == MapNav.Up) StepSelection(-1);     // liste : ↑ ↓ choisissent ; sur la carte, Tick les a déjà pris pour la vue
            else if (n == MapNav.Down) StepSelection(1);
        }

        static int Wrap(int i, int n) => n <= 0 ? 0 : ((i % n) + n) % n;

        void SetZone(int z)
        {
            _zone = z;
            _fi = 0;
            if (z == ZoneList)
            {
                if (IndexOfKey(_selKey) < 0 && _entries.Count > 0) _selKey = _entries[0].Key;
                EnsureRowVisible();
            }
        }

        /// <summary>Élément suivant ou précédent de la liste triée par distance (boucle). Met le repère en surbrillance.</summary>
        void StepSelection(int delta)
        {
            int j = MapFilter.Step(IndexOfKey(_selKey), _entries.Count, delta);
            if (j < 0) return;
            _selKey = _entries[j].Key;
            EnsureRowVisible();
            CenterOn(_entries[j].X, _entries[j].Z);   // v26 : la carte se centre sur l'élément choisi
        }

        /// <summary>Entrée (ou A) : sur la légende, bascule la case ; dans la fiche, lance le bouton ; sur un lieu, ouvre
        /// sa fiche et son itinéraire ; sur un personnage, une maison, une gare ou un point marqué, pose un repère.</summary>
        void Accept()
        {
            if (_zone == ZoneLegend)
            {
                if (_fi >= 0 && _fi < LegendButtons) _legendBtns[_fi].onClick.Invoke();
                return;
            }
            if (_zone == ZoneFiche)
            {
                var fb = FicheButtons();
                if (_fi >= 0 && _fi < fb.Count) fb[_fi].onClick.Invoke();
                return;
            }
            var e = Find(_selKey);
            if (e == null) return;
            if (e.Poi == null) PlaceWaypointAt(e);
            OpenFiche(e);
        }

        void OpenFiche(Entry e)
        {
            _ficheKey = e.Key;
            Refresh();
        }

        void OnRowClick(int i)
        {
            int k = _listTop + i;
            if (k < 0 || k >= _entries.Count) return;
            var e = _entries[k];
            _zone = ZoneList;
            _selKey = e.Key;
            CenterOn(e.X, e.Z);
            OpenFiche(e);
        }

        /// <summary>Clic (ou A) dans la carte : le repère s'il est touché (il s'efface), un élément proche (fiche),
        /// sinon le repère est posé à cet endroit.</summary>
        void OnClick(Vector2 p)
        {
            _zone = ZoneMap;
            if (_o.Target.IsSet && MapFilter.Has(_mask, MapCategory.Waypoint))
            {
                var wv = _map.ToView(_o.Target.X, _o.Target.Z);
                if ((wv - p).magnitude < TargetPickRadius)
                {
                    ClearTarget();
                    return;
                }
            }
            Entry best = null;
            float bestD = PoiPickRadius;
            foreach (var e in _entries)
            {
                float d = (_map.ToView(e.X, e.Z) - p).magnitude;
                if (d < bestD) { bestD = d; best = e; }
            }
            if (best != null)
            {
                _selKey = best.Key;
                EnsureRowVisible();
                OpenFiche(best);
                return;
            }
            _map.FromView(p, out float x, out float z);
            _o.Target.Set(x, z);
            _o.Hud.Message(Loc.Get("MAP_WP_PLACED_HERE"), 3f);
            Refresh();
        }

        void PlaceWaypointAt(Entry e)
        {
            _o.Target.Set(e.X, e.Z);
            _o.Hud.Message(Loc.F("MAP_WP_PLACED", e.Name), 3f);
        }

        /// <summary>Élément ouvert dans la fiche (null : aucun, la fiche donne l'aide).</summary>
        Entry FicheEntry() => Find(_ficheKey);

        Entry Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            foreach (var e in _entries) if (e.Key == key) return e;
            return null;
        }

        int IndexOfKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return -1;
            for (int i = 0; i < _entries.Count; i++) if (_entries[i].Key == key) return i;
            return -1;
        }

        /// <summary>Éléments affichés par le filtre, triés par distance depuis le joueur (lieux, repères, personnages, point marqué).</summary>
        void BuildEntries()
        {
            _cand.Clear();
            _picks.Clear();
            _entries.Clear();
            var pos = _o.Walker.Position;
            foreach (var p in _o.Region.Pois)
            {
                if (!_poiShown(p)) continue;
                AddCandidate(new Entry { Key = p.Id, Name = Loc.PlaceName(p.Id, p.Name), Cat = MapFilter.OfPoi(p.Type), X = p.X, Z = p.Z, Poi = p });
            }
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if (!MapFilter.Selectable(m.Category) || !_markerShown(m)) continue;
                // Anneau de points sans nom (distance d'une mission) : affiché sur la carte, pas listé.
                if (m.Label.Length == 0 && m.Category != MapCategory.SpecialCoin) continue;
                AddCandidate(new Entry
                {
                    Key = "M:" + m.Category + "|" + m.Label, Name = m.Label.Length > 0 ? m.Label : KeyOfText(m.Category),
                    Cat = m.Category, X = m.X, Z = m.Z, MarkerIndex = i,
                });
            }
            if (_o.Target.IsSet && MapFilter.Shown(_mask, MapCategory.Waypoint))
                AddCandidate(new Entry { Key = WpKey, Name = Loc.Get("LEGEND_WAYPOINT"), Cat = MapCategory.Waypoint, X = _o.Target.X, Z = _o.Target.Z, Waypoint = true });
            foreach (int k in MapFilter.Order(_picks, _mask, pos.X, pos.Z))
            {
                var e = _cand[k];
                float dx = e.X - pos.X, dz = e.Z - pos.Z;
                e.Dist = Mathf.Sqrt(dx * dx + dz * dz);
                _entries.Add(e);
            }
        }

        static string KeyOfText(MapCategory c) => Loc.Get(KeyOf(c));

        void AddCandidate(Entry e)
        {
            _cand.Add(e);
            _picks.Add(new MapPick(e.Key, e.Cat, e.X, e.Z));
        }

        /// <summary>Défile la liste d'une ligne (molette) ; sans effet si tous les éléments tiennent.</summary>
        void ScrollList(int delta)
        {
            _listTop = Mathf.Clamp(_listTop + delta, 0, Mathf.Max(0, _entries.Count - _rowCount));
        }

        void EnsureRowVisible()
        {
            int i = IndexOfKey(_selKey);
            if (i < 0) return;
            if (i < _listTop) _listTop = i;
            else if (i >= _listTop + _rowCount) _listTop = i - _rowCount + 1;
            _listTop = Mathf.Clamp(_listTop, 0, Mathf.Max(0, _entries.Count - _rowCount));
        }

        /// <summary>Lignes visibles de la liste (titre, nombre, nom, distance, repère choisi).</summary>
        void RefreshList()
        {
            int count = _entries.Count;
            _listTop = Mathf.Clamp(_listTop, 0, Mathf.Max(0, count - _rowCount));
            UiKit.SetText(_listTitle, Loc.F("MAP_LIST_TITLE", count));
            _listEmpty.gameObject.SetActive(count == 0);
            for (int i = 0; i < ListPool; i++)
            {
                int k = _listTop + i;
                bool on = i < _rowCount && k < count;
                if (_rowBtns[i].gameObject.activeSelf != on) _rowBtns[i].gameObject.SetActive(on);
                if (!on) continue;
                var e = _entries[k];
                SetFitText(_rowText[i], e.Name, ColSideW - 130f, 14f);
                UiKit.SetText(_rowDist[i], UiKit.Km(e.Dist));
                var row = RowOf(e.Cat);
                _rowSwatch[i].color = row.Col;
                _rowSwatch[i].sprite = row.Square ? null : UiKit.Circle;
                bool chosen = e.Key == _selKey;
                if (_rowMark[i].gameObject.activeSelf != chosen) _rowMark[i].gameObject.SetActive(chosen);
            }
        }

        /// <summary>Cadre de focus : une seule commande à la fois, dans la zone active (clavier ou manette seulement).</summary>
        void UpdateFocus()
        {
            Button want = null;
            if (UiKit.KeyboardNav)
            {
                if (_zone == ZoneLegend)
                {
                    if (_fi >= 0 && _fi < LegendButtons) want = _legendBtns[_fi];
                }
                else if (_zone == ZoneList)
                {
                    int i = IndexOfKey(_selKey) - _listTop;
                    if (i >= 0 && i < _rowCount) want = _rowBtns[i];
                }
                else if (_zone == ZoneFiche)
                {
                    var fb = FicheButtons();
                    if (_fi >= 0 && _fi < fb.Count) want = fb[_fi];
                }
            }
            if (want == _lastFocus) return;
            if (_lastFocus != null) UiKit.SetFocus(_lastFocus, false);
            if (want != null) UiKit.SetFocus(want, true);
            _lastFocus = want;
        }

        /// <summary>Boutons de la fiche actifs (dans l'ordre de Tab), suivis de « Fermer ».</summary>
        List<Button> FicheButtons()
        {
            var l = new List<Button>(4);
            if (_follow.gameObject.activeSelf) l.Add(_follow);
            if (_go.gameObject.activeSelf) l.Add(_go);
            if (_target.gameObject.activeSelf) l.Add(_target);
            l.Add(_close);
            return l;
        }

        /// <summary>Fiche (haut de la colonne de droite) : aide, lieu (distance, dénivelé, itinéraire) ou repère.</summary>
        void Refresh()
        {
            UiKit.SetText(_close.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("MAP_CLOSE"));
            var e = FicheEntry();
            string wpLine = WaypointLine();
            if (e == null)
            {
                string hint = Loc.Get("MAP_HINT") + "\n\n" + Loc.Get("MAP_WP_HINT");
                UiKit.SetText(_info, string.IsNullOrEmpty(wpLine) ? hint : wpLine + "\n\n" + Loc.Get("MAP_WP_HINT"));
                _follow.gameObject.SetActive(false);
                _go.gameObject.SetActive(false);
                _target.gameObject.SetActive(_o.Target.IsSet);
                UiKit.SetText(_target.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("MAP_WP_CLEAR"));
                LayoutSide();
                return;
            }
            if (e.Poi == null)
            {
                // Personnage, maison, gare, arrêt, pièce spéciale, point marqué : pas de sentier, un repère.
                string txt = e.Name + "\n" + KeyOfText(e.Cat) + "\n" + Loc.F("MAP_DIST_LINE", UiKit.Km(e.Dist));
                if (!string.IsNullOrEmpty(wpLine)) txt += "\n\n" + wpLine;
                UiKit.SetText(_info, txt);
                _follow.gameObject.SetActive(false);
                _go.gameObject.SetActive(false);
                bool onThis = _o.Target.IsSet && IsWaypointAt(e.X, e.Z);
                _target.gameObject.SetActive(true);
                UiKit.SetText(_target.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get(onThis ? "MAP_WP_CLEAR" : "MAP_WP_SET"));
                LayoutSide();
                return;
            }
            var p = e.Poi;
            string txt2 = Loc.PlaceName(p.Id, p.Name) + "\n" + Loc.Get("POI_" + p.Type.ToUpperInvariant()) + " · " + Math.Round(p.Y).ToString("0") + " m";
            // v26 : distance à vol d'oiseau depuis toi, et dénivelé (D+ à monter, D− à descendre).
            float dh = p.Y - _o.Walker.Position.Y;
            txt2 += "\n" + Loc.F("MAP_DIST_LINE", UiKit.Km(e.Dist)) + "  ·  " + Loc.Get(dh >= 0f ? "ELEV_UP" : "ELEV_DOWN") + " " +
                    Math.Round(Math.Abs(dh)).ToString("0") + " m";
            if (p.Type == "takeoff")
            {
                txt2 += "\n" + Loc.F("MAP_ORIENTATION") + " " + Math.Round(p.HeadingDeg).ToString("000") + "° · " + Loc.Get("MAP_SLOPE") + " " + Math.Round(p.SlopeDeg).ToString("0") + "°";
                // Vent idéal : celui qui vient de face (d'où le pilote regarde). Vent au site : au capteur, ou la manche à air.
                txt2 += "\n" + Loc.F("MAP_IDEAL_WIND", Loc.Get("COMPASS_" + Anemometer.Point(p.HeadingDeg)), Math.Round(p.HeadingDeg).ToString("0"));
                txt2 += "\n" + SiteWindLine(p);
            }
            bool hasRoute = _o.Trails.HasRoute(p.Id);
            if (hasRoute)
            {
                var path = _o.Trails.RouteToPoi(_o.Walker.Position, p.Id);
                path.Insert(0, _o.Walker.Position);
                var st = TrailNetwork.GetPathStats(path);
                float hours = _o.Trails.RouteHours(path);   // hors sentier : ×0,75 (v20)
                txt2 += "\n\n" + Loc.Get("MAP_BY_TRAIL") + " : " + UiKit.Km(st.LengthM) + "\nD+ " + Math.Round(st.AscentM) + " m   D− " + Math.Round(st.DescentM) +
                        " m\n" + Loc.Get("MAP_SIGN_TIME") + " : " + TrailNetwork.FormatDuration(hours);
            }
            else txt2 += "\n\n" + Loc.Get("MAP_NO_TRAIL");
            if (!string.IsNullOrEmpty(wpLine)) txt2 += "\n\n" + wpLine;
            UiKit.SetText(_info, txt2);
            _follow.gameObject.SetActive(!_readOnly && hasRoute);
            _go.gameObject.SetActive(!_readOnly);
            UiKit.SetText(_follow.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("MAP_FOLLOW"));
            UiKit.SetText(_go.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("MAP_TELEPORT"));
            // Repère : posé ici (ou effacé si le repère est déjà sur ce lieu).
            bool onPoi = _o.Target.IsSet && IsWaypointAt(p.X, p.Z);
            _target.gameObject.SetActive(true);
            UiKit.SetText(_target.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get(onPoi ? "MAP_WP_CLEAR" : "MAP_WP_SET"));
            LayoutSide();
        }

        /// <summary>Mise en page de la colonne de droite : la fiche s'adapte à son texte, la liste prend la place restante.</summary>
        void LayoutSide()
        {
            float textH = Mathf.Ceil(Mathf.Max(_info.preferredHeight, 20f));
            _info.rectTransform.sizeDelta = new Vector2(ColSideW - 32f, textH);
            float y = 14f + textH + 14f;
            foreach (var b in new[] { _follow, _go, _target })
            {
                ((RectTransform)b.transform).anchoredPosition = new Vector2(16f, -y);
                if (b.gameObject.activeSelf) y += 44f;
            }
            _fichePanel.sizeDelta = new Vector2(ColSideW, y + 4f);
            float listY = 20f + y + 4f + 18f;
            float rowsTop = listY + ListHeadH;
            _listTitle.rectTransform.anchoredPosition = new Vector2(ColSideX, -listY);
            _listEmpty.rectTransform.anchoredPosition = new Vector2(ColSideX, -rowsTop);
            _rowCount = Mathf.Clamp(Mathf.FloorToInt((BottomY - rowsTop) / ListRowPitch), 1, ListPool);
            _listArea.anchoredPosition = new Vector2(ColSideX, -rowsTop);
            _listArea.sizeDelta = new Vector2(ColSideW, Mathf.Max(0f, BottomY - rowsTop));
            for (int i = 0; i < ListPool; i++)
                ((RectTransform)_rowBtns[i].transform).anchoredPosition = new Vector2(ColSideX, -(rowsTop + i * ListRowPitch));
        }

        /// <summary>Vent actuel au sol du décollage (même calcul que le bulletin) : vitesse et secteur si l'anémomètre est
        /// possédé, sinon le renvoi à la manche à air.</summary>
        string SiteWindLine(Poi p)
        {
            bool anemo = _o.AnemometerOwned != null && _o.AnemometerOwned();
            if (!anemo) return Loc.Get("MAP_SITE_WIND_WINDSOCK");
            var w = WeatherBulletin.SiteWind(_o.Weather, _o.Region, p);
            float ms = new SN.Vector2(w.X, w.Z).Length();
            if (ms < 0.5f) return Loc.Get("MAP_SITE_WIND_CALM");
            float bearing = (float)(Math.Atan2(-w.X, w.Z) * 180.0 / Math.PI);
            bearing = (bearing % 360f + 360f) % 360f;
            return Loc.F("MAP_SITE_WIND_NOW", GameSettings.SpeedText(ms), Loc.Get("COMPASS_" + Anemometer.Point(bearing)));
        }

        /// <summary>Distance du repère à un point de la carte (m) : sert à savoir si le repère est déjà sur le lieu.</summary>
        bool IsWaypointAt(float x, float z) => ChMickair.Sim.Waypoint.Horizontal(x, z, _o.Target.X, _o.Target.Z) < 1f;

        /// <summary>Ligne du repère dans la fiche : distance à vol d'oiseau et dénivelé (vide sans repère).</summary>
        string WaypointLine()
        {
            if (!_o.Target.IsSet) return "";
            var w = _o.Walker.Position;
            float d = ChMickair.Sim.Waypoint.Horizontal(w.X, w.Z, _o.Target.X, _o.Target.Z);
            float dh = _o.Region.Hf.HeightAt(_o.Target.X, _o.Target.Z) - w.Y;
            string elev = (dh >= 0f ? Loc.Get("ELEV_UP") : Loc.Get("ELEV_DOWN")) + " " + Math.Round(Math.Abs(dh)).ToString("0") + " m";
            return Loc.F("MAP_WP_INFO", UiKit.Km(d), elev);
        }

        /// <summary>Bouton du repère : pose-le sur l'élément ouvert, ou l'efface.</summary>
        void ToggleTarget()
        {
            var e = FicheEntry();
            if (e != null && !(_o.Target.IsSet && IsWaypointAt(e.X, e.Z)))
            {
                PlaceWaypointAt(e);
                Refresh();
                return;
            }
            ClearTarget();
        }

        void ClearTarget()
        {
            _o.Target.Clear();
            _o.Hud.Message(Loc.Get("MAP_WP_REMOVED"), 3f);
            Refresh();
        }

        void FollowRoute()
        {
            var p = FicheEntry()?.Poi;
            if (p == null || _readOnly) return;
            var path = _o.Trails.RouteToPoi(_o.Walker.Position, p.Id);
            if (path.Count == 0) return;
            _o.Walker.FollowRoute(path, p.Id);
            Close();
        }

        void Teleport()
        {
            var p = FicheEntry()?.Poi;
            if (p == null || _readOnly) return;
            Close();
            if (_o.TeleportTo(p)) Teleported?.Invoke(p);   // hors marche : refusé, rien ne change
        }
    }
}
