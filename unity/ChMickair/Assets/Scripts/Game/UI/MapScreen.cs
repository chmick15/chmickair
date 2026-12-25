using System;
using System.Collections.Generic;
using ChMickair.Game;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using SN = System.Numerics;

// Carte topographique (touche M, game/src/ui/map_screen.gd) : relief ombré, sentiers, lieux (les décollages secrets
// n'apparaissent qu'une fois découverts), position et cap, itinéraire en cours.
// v25 : filtres par catégorie, liste des éléments affichés triée par distance, surbrillance sur la carte. Clic ou Entrée
// sur un lieu → fiche, puis « Suivre le sentier » ou « S’y rendre ». Entrée sur un personnage, une maison, une gare…
// pose un repère. Clavier : flèches, Tab (zone), Entrée. Manette : croix, A, LB / RB (zones), B ferme.
// v26 : zoom (molette, + / −, gâchettes LT / RT, Origine ou Y : vue entière) et déplacement (glisser, flèches, stick droit).
// Lot 5 de la refonte UI (docs/fr/ui-guide.md) : carte à 65 % de la largeur ; une seule colonne à droite : la fiche de
// l'élément choisi, les filtres en icônes, la liste « par distance » en cartes compactes ; l'aide repliée (H, Start).
namespace ChMickair.Game.UI
{
    /// <summary>Déplacements de la carte : flèches ou croix, Tab et LB / RB (zones), Entrée ou A (valider).</summary>
    public enum MapNav { Up, Down, Left, Right, NextZone, PrevZone, Accept }

    public sealed class MapScreen
    {
        const float PoiPickRadius = 22f, TargetPickRadius = 16f, CursorSpeed = 520f;
        // v26 : zoom (1 = région entière, 8 = le plus près) et déplacement (fractions de la vue par seconde).
        const float MinZoom = 1f, MaxZoom = 8f, ZoomStep = 1.25f, DragPx = 6f, PanRate = 0.6f, PadPanRate = 0.9f, ZoomRepeatS = 0.3f;
        // Étiquettes (v32) : à zoom 1, seuls les lieux principaux (décollages, villages, atterrissages, personnages, gare) ;
        // à zoom 2 et plus, les maisons et les hameaux ; à zoom 3 et plus, les arrêts de navette et les sommets.
        const float LabelsHamletZoom = 2f, LabelsAllZoom = 3f;

        // Mise en page (px de référence 1600 × 900). Carte : 65 % de la largeur, à gauche ; une colonne de 500 px à droite.
        static readonly Vector2 MapSize = new Vector2(1040f, 860f);
        const float MapCenterX = -260f;                  // bord gauche de la carte à 20 px du bord de l'écran
        const float ColX = 1080f, ColW = 504f, Inner = 472f, Gap = 16f, FicheTop = 24f;
        const float BottomY = 836f, BottomH = 44f;       // rangée du bas : aide (KeyHint) et Fermer
        const float FilterH = 168f;                      // filtres : deux rangées de six puces, le nom de la puce à droite ; dessous Tout, Rien, Voler, Marcher
        const float ChipW = 40f, ChipGap = 8f, ChipIcon = 24f;
        const float ActH = 40f, DetailTop = 104f;        // boutons d'action et haut du détail de la fiche
        const float RowH = 36f, RowPitch = 40f, ListHead = 52f;
        const float HelpW = 560f, HelpH = 390f;
        const int ZoneLegend = 0, ZoneList = 1, ZoneFiche = 2, ZoneMap = 3, ZoneCount = 4;
        const int ChipCount = 12;                        // une puce par catégorie de la légende
        const int LegendButtons = 16;                    // les 12 puces, puis Tout, Rien, Voler, Marcher
        const int ListPool = 14;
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

        /// <summary>Ordre de la légende et des puces de filtre : le même que MapFilter.Legend (douze catégories).</summary>
        static readonly LegendRowDef[] Rows =
        {
            new LegendRowDef(MapCategory.Player, MapColors.Pilot, false, "LEGEND_PILOT"),
            new LegendRowDef(MapCategory.Takeoff, MapColors.Takeoff, false, "LEGEND_TAKEOFF"),
            new LegendRowDef(MapCategory.Landing, MapColors.Landing, true, "LEGEND_LANDING"),
            new LegendRowDef(MapCategory.Summit, MapColors.Summit, false, "LEGEND_SUMMIT"),
            new LegendRowDef(MapCategory.Village, MapColors.Village, false, "LEGEND_VILLAGE"),
            new LegendRowDef(MapCategory.Cable, MapColors.Cable, true, "LEGEND_CABLE"),
            new LegendRowDef(MapCategory.Stop, MapColors.Stop, false, "LEGEND_STOP"),
            new LegendRowDef(MapCategory.Person, MapColors.Person, false, "V33P_LEGEND_PERSON"),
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
        RectTransform _root, _frame, _listArea;
        RegionMapView _map;
        Image _fichePanel, _filterPanel, _listPanel, _helpPanel, _ficheIcon;
        TextMeshProUGUI _helpText;
        TextMeshProUGUI _ficheName, _ficheType, _ficheDist, _info, _listTitle, _listEmpty, _filterCaption, _closeText;
        Button _follow, _go, _target, _close, _helpBtn;
        readonly Button[] _legendBtns = new Button[LegendButtons];   // 12 puces, Tout, Rien
        readonly Button[] _rowBtns = new Button[ListPool];
        readonly TextMeshProUGUI[] _rowText = new TextMeshProUGUI[ListPool], _rowDist = new TextMeshProUGUI[ListPool];
        readonly Image[] _rowIcon = new Image[ListPool];
        readonly string[] _rowSig = new string[ListPool];
        Image _cursor;
        Vector2 _cursorPos;
        bool _padUsed, _readOnly;
        // v26 : vue de la carte (zoom, centre en mètres) et saisies souris / gâchettes.
        float _zoom = 1f, _cx, _cz;
        bool _pressing, _dragging, _ltHeld, _rtHeld, _viewReady;
        Vector2 _pressAt, _pressLocal, _lastMouse;
        float _zoomRepeatT;
        Image _scaleBar;
        TextMeshProUGUI _scaleTxt, _thermLegend;   // chantier 5 (P1) : légende des colonnes de thermique (bas droite de la carte)
        int _mask, _zone = ZoneMap, _fi, _listTop, _rowCount = ListPool;
        string _selKey = "", _ficheKey = "";
        Button _lastFocus;
        IList<MapMarker> _markers = NoMarkers;
        readonly List<Entry> _cand = new List<Entry>();
        readonly List<MapPick> _picks = new List<MapPick>();
        readonly List<Entry> _entries = new List<Entry>();
        /// <summary>Lieux de la carte : ceux de la région, puis les hameaux (v28). Construits à la première utilisation.</summary>
        List<Poi> _sitePois;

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
            _root = UiKit.Obj(canvas, "Carte plein écran", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, UiTheme.RefSize);
            UiKit.Stretch(_root);
            var bg = UiKit.Box(_root, "Fond", InstrumentTheme.MapBack, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, null);
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            // Contenu dessiné pour 1600 × 900, réduit d'un bloc si l'écran est moins large (Mac 16:10 : la colonne de droite était coupée).
            _frame = UiKit.Obj(_root, "Cadre", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, UiTheme.RefSize);
            _root.gameObject.AddComponent<FitWidth>().Target = _frame;

            // Carte à gauche, nord en haut (même cadrage que la version Godot). Non carrée : 1040 × 860 px.
            _map = new RegionMapView(_frame, owner.Region, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(MapCenterX, 0f), MapSize, true);
            // v26 : clic, glisser et molette sont lus dans Tick (un glisser ne valide pas l'élément sous le pointeur).
            // Curseur de manette : anneau au centre de la carte, caché tant que la manette n'a pas servi.
            _cursor = UiKit.Box(_map.Viewport, "Curseur", InstrumentTheme.MapWaypoint, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                Vector2.zero, new Vector2(26f, 26f), UiKit.RingOf(0.14f));
            _cursor.raycastTarget = false;
            _cursor.gameObject.SetActive(false);
            // Échelle (v26) : barre et longueur, en bas à gauche de la carte (suit le zoom).
            _scaleBar = UiKit.Box(_map.Viewport, "Echelle", UiTheme.TextPrimary, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 40f), new Vector2(100f, 4f));
            _scaleBar.raycastTarget = false;
            _scaleTxt = UiKit.Label(_map.Viewport, "EchelleTexte", "", UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft,
                                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 12f), new Vector2(300f, 22f));
            _scaleTxt.raycastTarget = false;
            // Légende des thermiques (P1) : jetons du thème (avertissement = en montée, atténué = coupée du sol), visible seulement
            // quand la carte les montre (équipement « carte des thermiques »).
            _thermLegend = UiKit.Backed(_map.Viewport, "LegendeThermiques", "", UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.MidlineRight,
                                       new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(460f, 22f));
            _thermLegend.raycastTarget = false;

            BuildFiche(_frame);
            BuildFilter(_frame);
            BuildList(_frame);
            BuildBottom(_frame);
            BuildHelp(_frame);
            RefreshFilterRows();
            _root.gameObject.SetActive(false);
        }

        static Vector2 P(float x, float y) => new Vector2(x, -y);

        /// <summary>Pas de navigation automatique de l'EventSystem : les touches passent par cet écran.</summary>
        static void NoNav(Selectable s) => s.navigation = new Navigation { mode = Navigation.Mode.None };

        // ------------------------------------------------------------------ mise en page de la colonne de droite

        /// <summary>Fiche de l'élément choisi (haut de colonne) : icône, nom, type, distance, détail, actions.</summary>
        void BuildFiche(RectTransform root)
        {
            _fichePanel = Widgets.Panel(root, "Fiche", UiKit.TopLeft, UiKit.TopLeft, P(ColX, FicheTop), new Vector2(ColW, 200f));
            var fr = (RectTransform)_fichePanel.transform;
            _ficheIcon = UiKit.Box(fr, "Icone", UiTheme.TextPrimary, UiKit.TopLeft, UiKit.TopLeft, P(16f, 16f), new Vector2(36f, 36f), UiKit.Pixel);
            _ficheIcon.raycastTarget = false;
            _ficheName = Widgets.Text(fr, "Nom", "", TextSize.Heading, UiKit.TopLeft, UiKit.TopLeft, P(64f, 14f), new Vector2(Inner - 48f, 30f),
                                      TextAlignmentOptions.MidlineLeft, UiTheme.TextPrimary);
            _ficheType = Widgets.Text(fr, "Type", "", TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, P(64f, 44f), new Vector2(Inner - 48f, 22f));
            _ficheDist = Widgets.Text(fr, "Distance", "", TextSize.Body, UiKit.TopLeft, UiKit.TopLeft, P(64f, 66f), new Vector2(Inner - 48f, 26f),
                                      TextAlignmentOptions.MidlineLeft, UiTheme.TextSecondary);
            _info = Widgets.Paragraph(fr, "Detail", TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, P(16f, DetailTop), Inner, UiTheme.TextSecondary);
            _go = Widgets.Button(fr, "", Role.Primary, UiKit.TopLeft, UiKit.TopLeft, P(16f, 0f), new Vector2(Inner, ActH), Teleport);
            _follow = Widgets.Button(fr, "", Role.Normal, UiKit.TopLeft, UiKit.TopLeft, P(16f, 0f), new Vector2(Inner, ActH), FollowRoute);
            _target = Widgets.Button(fr, "", Role.Normal, UiKit.TopLeft, UiKit.TopLeft, P(16f, 0f), new Vector2(Inner, ActH), ToggleTarget);
            NoNav(_follow);
            NoNav(_go);
            NoNav(_target);
        }

        static readonly string[] PresetKeys = { "MAP_FILTER_ALL", "MAP_FILTER_NONE", "MAP_FILTER_FLY", "MAP_FILTER_WALK" };
        static readonly int[] Presets = { MapFilter.AllMask, 0, MapFilter.FlyMask, MapFilter.WalkMask };

        /// <summary>Filtres par catégorie : une puce à icône par catégorie (dorée = affichée), Tout et Rien, et le nom de la puce choisie.</summary>
        void BuildFilter(RectTransform root)
        {
            _filterPanel = Widgets.Panel(root, "Filtres", UiKit.TopLeft, UiKit.TopLeft, P(ColX, 0f), new Vector2(ColW, FilterH));
            var fr = (RectTransform)_filterPanel.transform;
            for (int i = 0; i < ChipCount; i++)
            {
                int idx = i;
                var cat = Rows[i].Cat;
                var b = UiKit.Button(fr, "", UiTheme.Size(TextSize.Body), UiKit.TopLeft, UiKit.TopLeft,
                                    P(16f + (i % 6) * (ChipW + ChipGap), 16f + (i / 6) * (ChipW + ChipGap)), new Vector2(ChipW, ChipW), () => ToggleCat(cat));
                NoNav(b);
                var icon = UiKit.Box(b.transform, "Icone", UiTheme.TextPrimary, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                                     new Vector2(ChipIcon, ChipIcon), UiKit.Pixel);
                icon.raycastTarget = false;
                SetCatIcon(icon, cat, UiTheme.TextPrimary);
                Widgets.FollowFocus(b, icon);
                // V33-LISIBILITE : une catégorie affichée porte une coche (la couleur dorée n'est plus seule à le dire).
                var tick = Widgets.Icon(b.transform, IconKind.Check, UiTheme.Ink, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-2f, -2f), new Vector2(14f, 14f));
                tick.name = "Coche";
                tick.raycastTarget = false;
                _legendBtns[i] = b;
            }
            for (int i = 0; i < PresetKeys.Length; i++)
            {
                int mask = Presets[i];
                float w = (Inner - 3f * ChipGap) / 4f;
                _legendBtns[ChipCount + i] = Widgets.Button(fr, Loc.Get(PresetKeys[i]), Role.Normal, UiKit.TopLeft, UiKit.TopLeft,
                                                            P(16f + i * (w + ChipGap), 112f), new Vector2(w, 40f), () => SetMask(mask), TextSize.Caption);
                NoNav(_legendBtns[ChipCount + i]);
            }
            _filterCaption = Widgets.Text(fr, "Aide des filtres", "", TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, P(16f + 6f * (ChipW + ChipGap), 40f),
                                          new Vector2(Inner - 6f * (ChipW + ChipGap), 40f));
        }

        /// <summary>Position x (px de la fiche) d'un élément de `w` px aligné à droite du panneau des filtres et de la liste.</summary>
        static float ColInnerRight(float w) => 16f + Inner - w;

        /// <summary>Liste « Éléments par distance » : cartes compactes (icône par type, nom, distance), défilement à la molette.</summary>
        void BuildList(RectTransform root)
        {
            _listPanel = Widgets.Panel(root, "Éléments", UiKit.TopLeft, UiKit.TopLeft, P(ColX, 0f), new Vector2(ColW, 200f), null,
                                       Loc.F("MAP_LIST_TITLE", 0));
            var lr = (RectTransform)_listPanel.transform;
            _listTitle = _listPanel.transform.Find("Titre").GetComponent<TextMeshProUGUI>();
            _listArea = lr;
            _listEmpty = Widgets.Paragraph(lr, "Liste vide", TextSize.Body, UiKit.TopLeft, UiKit.TopLeft, P(16f, ListHead + 8f), Inner,
                                           UiTheme.TextMuted);
            UiKit.SetText(_listEmpty, Loc.Get("MAP_LIST_EMPTY"));
            for (int i = 0; i < ListPool; i++) BuildRow(lr, i);
        }

        /// <summary>Une ligne de la liste : icône du type, nom, distance. Réutilisée au défilement.</summary>
        void BuildRow(RectTransform parent, int i)
        {
            int idx = i;
            var b = UiKit.Button(parent, "", UiTheme.Size(TextSize.Body), UiKit.TopLeft, UiKit.TopLeft, P(16f, 0f), new Vector2(Inner, RowH),
                                 () => OnRowClick(idx), TextAlignmentOptions.MidlineLeft);
            Widgets.Style(b, Role.Normal);
            NoNav(b);
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            t.margin = new Vector4(42f, 0f, 92f, 0f);
            _rowText[i] = t;
            var icon = UiKit.Box(b.transform, "Icone", UiTheme.TextPrimary, UiKit.TopLeft, UiKit.TopLeft, P(10f, 7f), new Vector2(22f, 22f), UiKit.Pixel);
            icon.raycastTarget = false;
            _rowIcon[i] = icon;
            Widgets.FollowFocus(b, icon);
            _rowDist[i] = UiKit.Label(b.transform, "Distance", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineRight,
                                      new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(84f, 26f));
            _rowDist[i].raycastTarget = false;
            _rowBtns[i] = b;
            b.gameObject.SetActive(false);
        }

        /// <summary>Rangée du bas : aide (KeyHint, H) à gauche, Fermer à droite.</summary>
        void BuildBottom(RectTransform root)
        {
            float helpW = ColW - 150f - Gap;   // à gauche de Fermer
            _helpBtn = Widgets.Button(root, "", Role.Ghost, UiKit.TopLeft, UiKit.TopLeft, P(ColX, BottomY), new Vector2(helpW, BottomH), ToggleHelp);
            NoNav(_helpBtn);
            KeyHint.Create(_helpBtn.transform, "Touche aide", 'h', "UI5_MAP_HELP", UiKit.TopLeft, UiKit.TopLeft, new Vector2(12f, -4f),
                           helpW - 24f);
            _close = Widgets.Button(root, "", Role.Normal, UiKit.TopLeft, UiKit.TopLeft, P(ColX + ColW - 150f, BottomY), new Vector2(150f, BottomH), Close);
            _closeText = _close.GetComponentInChildren<TextMeshProUGUI>();
            NoNav(_close);
        }

        /// <summary>Aide des commandes (repliée par défaut) : posée sur la carte, en haut à gauche. H ou Start la déplie.</summary>
        void BuildHelp(RectTransform root)
        {
            _helpPanel = Widgets.Panel(root, "Aide des commandes", UiKit.TopLeft, UiKit.TopLeft, P(36f, 36f), new Vector2(HelpW, HelpH), null,
                                       Loc.Get("UI5_MAP_HELP"));
            var t = Widgets.Paragraph(_helpPanel.transform, "Texte", TextSize.Body, UiKit.TopLeft, UiKit.TopLeft, P(16f, 52f), HelpW - 32f,
                                      UiTheme.TextSecondary);
            _helpText = t;
            RefreshHelpText();
            SetPanelActive(_helpPanel, false);
        }

        /// <summary>v33-2 : l'aide ne montre que les commandes du dernier périphérique : la manette, ou le clavier et la souris.</summary>
        void RefreshHelpText()
        {
            if (_helpText == null) return;
            UiKit.SetText(_helpText, Loc.PadMode
                ? Loc.Get("MAP_KEYS_PAD")
                : Loc.Get("MAP_KEYS_KB") + "\n\n" + Loc.Get("MAP_KEYS_MOUSE"));
        }

        /// <summary>Un panneau du kit et son filet (frère, dans la racine) : affiché ou non ensemble.</summary>
        static void SetPanelActive(Image panel, bool on)
        {
            panel.gameObject.SetActive(on);
            var f = panel.transform.parent.Find(panel.name + " filet");
            if (f != null) f.gameObject.SetActive(on);
        }

        /// <summary>Place un panneau du kit (et son filet) : coin haut gauche (px de référence) et taille.</summary>
        static void MoveTo(Image panel, Vector2 pos, Vector2 size)
        {
            var rt = panel.rectTransform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var f = panel.transform.parent.Find(panel.name + " filet") as RectTransform;
            if (f != null)
            {
                f.anchoredPosition = pos;
                f.sizeDelta = size + new Vector2(2f, 2f);
            }
        }

        /// <summary>Place un bouton de la colonne (coin haut gauche et taille, px de référence).</summary>
        static void PlaceBtn(Button b, Vector2 topLeft, Vector2 size)
        {
            var rt = (RectTransform)b.transform;
            rt.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
            rt.sizeDelta = size;
        }

        /// <summary>Icône d'une catégorie : pictogramme du kit quand il existe, sinon la forme du repère (disque ou carré) en sa couleur.</summary>
        static void SetCatIcon(Image img, MapCategory cat, Color kitColor)
        {
            var kind = IconOf(cat);
            if (kind.HasValue)
            {
                img.sprite = Icons.Get(kind.Value);
                img.color = kitColor;
                return;
            }
            var row = RowOf(cat);
            img.sprite = row.Square ? UiKit.Pixel : UiKit.Circle;
            img.color = row.Col;
        }

        /// <summary>Pictogramme du kit pour une catégorie ; null pour les catégories sans pictogramme (autres).</summary>
        static IconKind? IconOf(MapCategory c)
        {
            switch (c)
            {
                case MapCategory.Player: return IconKind.Arrow;
                case MapCategory.Takeoff: return IconKind.Takeoff;
                case MapCategory.Landing: return IconKind.Landing;
                case MapCategory.Summit: return IconKind.Mountain;
                case MapCategory.Village: return IconKind.Village;
                case MapCategory.Person: return IconKind.Npc;
                case MapCategory.House: return IconKind.Shop;
                case MapCategory.School: return IconKind.School;
                case MapCategory.SpecialCoin: return IconKind.Coin;
                case MapCategory.Cable: return IconKind.CableCar;
                case MapCategory.Stop: return IconKind.ShuttleStop;
                case MapCategory.Waypoint: return IconKind.Marker;
            }
            return null;
        }

        // ------------------------------------------------------------------ lecture des entrées

        static LegendRowDef RowOf(MapCategory c)
        {
            foreach (var r in Rows) if (r.Cat == c) return r;
            return new LegendRowDef(c, UiTheme.TextPrimary, false, "");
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
            SetPanelActive(_helpPanel, false);
            ResetView();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            RefreshFilterRows();
            Refresh();
            UiKit.SnapTree(_root);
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

        /// <summary>Mètres par pixel de la vue : la région entière tient dans la plus petite dimension de la carte, le zoom divise.</summary>
        float ViewMpp() => _o.Region.Hf.SizeM / Mathf.Min(MapSize.x, MapSize.y) / _zoom;

        /// <summary>Centre la vue sur un point (sélection au clavier, à la manette, dans la liste) ; sans changer le zoom.</summary>
        void CenterOn(float x, float z)
        {
            _cx = x;
            _cz = z;
        }

        /// <summary>Garde la vue dans la région, axe par axe (quand elle tient dans la région ; sinon, centrée).</summary>
        void ClampView(float mpp)
        {
            var r = _o.Region.Hf;
            float halfX = MapSize.x * mpp * 0.5f, halfZ = MapSize.y * mpp * 0.5f;
            float x0 = r.OriginX, z0 = r.OriginZ, size = r.SizeM;
            if (2f * halfX >= size) _cx = x0 + size * 0.5f;
            else _cx = Mathf.Clamp(_cx, x0 + halfX, x0 + size - halfX);
            if (2f * halfZ >= size) _cz = z0 + size * 0.5f;
            else _cz = Mathf.Clamp(_cz, z0 + halfZ, z0 + size - halfZ);
        }

        /// <summary>Zoom par `factor` autour du point `p` (coordonnées de la vue, centre à 0) : le point reste sous le pointeur.</summary>
        void ZoomAt(float factor, Vector2 p)
        {
            float oldMpp = ViewMpp();
            float z = Mathf.Clamp(_zoom * factor, MinZoom, MaxZoom);
            if (Mathf.Approximately(z, _zoom)) return;
            float wx = _cx + p.x * oldMpp, wz = _cz - p.y * oldMpp;
            _zoom = z;
            float mpp = ViewMpp();
            _cx = wx - p.x * mpp;
            _cz = wz + p.y * mpp;
        }

        /// <summary>Déplace la vue : (dx, dy) dans le sens de l'écran (dy > 0 : vers le nord), en fractions de la vue × `k`.</summary>
        void Pan(float dx, float dy, float k)
        {
            float mpp = ViewMpp();
            _cx += dx * k * MapSize.x * mpp;
            _cz -= dy * k * MapSize.y * mpp;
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

        /// <summary>Puces : choisie (dorée) si la catégorie est affichée, discrète sinon.</summary>
        void RefreshFilterRows()
        {
            for (int i = 0; i < ChipCount; i++)
            {
                bool on = MapFilter.Has(_mask, Rows[i].Cat);
                Widgets.ToggleStyle(_legendBtns[i], on);
                var tick = _legendBtns[i].transform.Find("Coche");
                if (tick != null) tick.gameObject.SetActive(on);
            }
        }

        /// <summary>Garde le cadre de 1600 px entier dans un écran plus étroit, à chaque changement de taille.</summary>
        [ExecuteAlways]
        sealed class FitWidth : UnityEngine.EventSystems.UIBehaviour
        {
            public RectTransform Target;

            protected override void OnEnable() { base.OnEnable(); Fit(); }
            protected override void OnRectTransformDimensionsChange() { base.OnRectTransformDimensionsChange(); Fit(); }

            void Fit()
            {
                if (Target == null) return;
                float w = ((RectTransform)transform).rect.width;
                float k = w > 1f ? Mathf.Min(1f, w / UiTheme.RefSize.x) : 1f;
                Target.localScale = new Vector3(k, k, 1f);
            }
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
            if (!_viewReady) ResetView();
            float mpp = ViewMpp();
            ClampView(mpp);
            _map.Frame(_cx, _cz, mpp, false, 0f, Vector2.zero);
            _map.LabelLevel = _zoom >= LabelsAllZoom ? RegionMapView.PrioSummit
                            : _zoom >= LabelsHamletZoom ? RegionMapView.PrioHamlet : RegionMapView.PrioPerson;
            _map.FullLandingNames = _zoom >= LabelsHamletZoom;   // v32 : « manche à air » seulement à partir du zoom ×2
            // Étiquettes : un peu plus grandes à mesure qu'on zoome (à faible zoom, elles sont serrées et l'on en masque).
            _map.LabelScale = 1f + 0.2f * Mathf.Clamp01((_zoom - MinZoom) / (MaxZoom - MinZoom));
            UpdateScale(mpp);
            Vector2? wp = _o.Target.IsSet ? new Vector2(_o.Target.X, _o.Target.Z) : (Vector2?)null;
            var sel = Find(_selKey);
            string selPoi = sel != null && sel.Poi != null ? sel.Key : "";
            int selMarker = sel != null ? sel.MarkerIndex : -1;
            bool selWp = sel != null && sel.Waypoint;
            var pp = _o.PlayerPosition;
            _map.Thermals = _o.ThermalMarksForMap();   // chantier 5 (P1)
            UpdateThermalLegend();
            _map.Draw(pp.X, pp.Z, _o.PlayerHeading, _o.Region.Trails, w.IsFollowing ? w.Route : null, w.IsFollowing ? w.RouteIndex : 0,
                      null, SitePois(), _poiShown, selPoi, true, false, true, MapSize, _markers, wp,
                      _markerShown, MapFilter.Has(_mask, MapCategory.Player), MapFilter.Has(_mask, MapCategory.Waypoint), selMarker, selWp);
            RefreshList();
            UpdateFilterCaption();
            UpdateFocus();
        }

        /// <summary>Légende des colonnes de thermique : montrée seulement quand elles sont dessinées ; recomposée au changement de langue.</summary>
        void UpdateThermalLegend()
        {
            if (_map.Thermals == null) { UiKit.SetText(_thermLegend, ""); return; }   // texte vide : le fond du texte disparaît avec lui
            string txt = Loc.F("THERMMAP_LEGEND", ColorUtility.ToHtmlStringRGB(RegionMapView.ThermalRising), ColorUtility.ToHtmlStringRGB(RegionMapView.ThermalCut));
            // V34 : liste vide (matin, thermiques trop faibles) : la légende dit pourquoi la carte ne montre rien.
            if (_map.Thermals.Count == 0)
            {
                string why = ChMickair.Sim.ThermalAvailability.KeyOf(_o.ThermalAvailabilityNow());
                if (why.Length > 0) txt = Loc.Get(why);
            }
            if (_thermLegend.text != txt) UiKit.SetText(_thermLegend, txt);
        }

        /// <summary>Clavier, souris et manette, lus à chaque image : le dernier périphérique utilisé affiche le cadre de focus.
        /// v26 : ↑ ↓ (et Maj + ← →) déplacent la carte, ← → choisissent ; + / − et la molette zooment ; le glisser déplace.
        /// Lot 5 : H (clavier) ou Start (manette) déplie l'aide des commandes.</summary>
        void ReadDevices(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            float mpp = ViewMpp();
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
                if (kb.hKey.wasPressedThisFrame) ToggleHelp();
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
                            Vector2 d = (mp - _lastMouse) / Mathf.Max(0.0001f, _frame.lossyScale.x);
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
                    _cursorPos.x = Mathf.Clamp(_cursorPos.x, -MapSize.x * 0.5f, MapSize.x * 0.5f);
                    _cursorPos.y = Mathf.Clamp(_cursorPos.y, -MapSize.y * 0.5f, MapSize.y * 0.5f);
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
                if (pad.startButton.wasPressedThisFrame) ToggleHelp();  // Start : aide des commandes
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

        /// <summary>Déplie ou replie l'aide des commandes (H, Start, ou un clic sur la rangée du bas).</summary>
        void ToggleHelp()
        {
            RefreshHelpText();
            SetPanelActive(_helpPanel, !_helpPanel.gameObject.activeSelf);
        }

        /// <summary>Échelle : longueur ronde (100 m à 10 km) qui tient dans 60 à 150 px, en bas à gauche de la carte.</summary>
        void UpdateScale(float mpp)
        {
            float[] steps = { 100f, 200f, 500f, 1000f, 2000f, 5000f, 10000f };
            float len = steps[0];
            foreach (float st in steps) if (st / mpp <= 150f) len = st;
            float px = Mathf.Max(20f, len / mpp);
            _scaleBar.rectTransform.sizeDelta = new Vector2(px, 4f);
            string zoomTxt = Loc.F("MAP_ZOOM", UiKit.Dec(_zoom, 1));
            UiKit.SetText(_scaleTxt, zoomTxt + "   " + UiKit.Km(len));
        }

        /// <summary>Une commande de navigation. Tab et LB / RB changent de zone ; dans la légende, ← → ↑ ↓ passent d'une puce à
        /// l'autre ; dans la liste, ↑ ↓ (et ← →) choisissent ; sur la carte, les flèches déplacent la vue. Entrée ou A valide.</summary>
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
                if (up || down || n == MapNav.Left || n == MapNav.Right)
                    _fi = Wrap(_fi + (down || n == MapNav.Right ? 1 : -1), LegendButtons);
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

        /// <summary>Entrée (ou A) : sur la légende, bascule la puce ; dans la fiche, lance le bouton ; sur un lieu, ouvre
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
            var pos = _o.PlayerPosition;
            foreach (var p in SitePois())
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

        /// <summary>Lieux de la carte (v28) : ceux de la région, puis un lieu par hameau (même catégorie que les villages).</summary>
        List<Poi> SitePois()
        {
            if (_sitePois != null) return _sitePois;
            _sitePois = new List<Poi>(_o.Region.Pois);
            if (_o.Hamlets != null)
                foreach (var h in _o.Hamlets.List)
                {
                    var hp = HamletSheet.PoiOf(h);
                    _sitePois.Add(hp);
                    if (_map != null) _map.HamletIds.Add(hp.Id);   // v32 : nom de hameau, affiché à partir du zoom 2
                }
            return _sitePois;
        }

        /// <summary>Hameau (v28) : personnes présentes (Npcs à moins de 100 m) et services (fontaine, arrêt de navette).</summary>
        string HamletLines(Hamlet h)
        {
            var names = new List<string>();
            foreach (var id in HamletSheet.Residents(h, _o.Npcs)) names.Add(ChMickair.Game.HikeFly.HikeFlyGame.NpcName(id));
            string people = names.Count > 0 ? Loc.F("HAMLET_PEOPLE", string.Join(", ", names)) : Loc.Get("HAMLET_NOBODY");
            var svc = new List<string>();
            foreach (var s in HamletSheet.Services(h, _o.Shuttle))
                svc.Add(Loc.Get(s == HamletSheet.ServiceFountain ? "HAMLET_SVC_FOUNTAIN" : "HAMLET_SVC_SHUTTLE"));
            return people + "\n" + Loc.F("HAMLET_SERVICES", string.Join(", ", svc));
        }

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

        /// <summary>Lignes visibles de la liste (titre, nombre, nom, distance, icône du type, élément choisi).</summary>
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
                bool chosen = e.Key == _selKey;
                // Icône et couleur de la ligne : seulement quand l'élément ou son choix change (le reste se relit à chaque image).
                string sig = e.Key + "|" + e.Cat + "|" + chosen;
                if (_rowSig[i] != sig)
                {
                    _rowSig[i] = sig;
                    SetCatIcon(_rowIcon[i], e.Cat, UiTheme.TextPrimary);
                    var fo = _rowBtns[i].GetComponent<Widgets.IconFocus>();
                    if (fo != null) fo.Idle = _rowIcon[i].color;
                    if (chosen) Widgets.ToggleStyle(_rowBtns[i], true);
                    else Widgets.Style(_rowBtns[i], Role.Normal);
                }
                SetFitText(_rowText[i], e.Name, Inner - 42f - 92f, UiTheme.Size(TextSize.Body));
                UiKit.SetText(_rowDist[i], UiKit.Km(e.Dist));
            }
        }

        /// <summary>Légende de la liste de filtres : nom de la puce choisie au clavier, sinon l'aide des filtres.</summary>
        void UpdateFilterCaption()
        {
            string txt = Loc.Get("V33L_MAP_FILTER_HINT");
            int at = _zone == ZoneLegend ? _fi : -1;
            // Souris sur une puce : son nom (les icônes seules ne disaient pas ce qu'elles filtrent).
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
                for (int i = 0; i < ChipCount; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_legendBtns[i].transform, mouse.position.ReadValue())) { at = i; break; }
            if (at >= 0) txt = Loc.Get(at < ChipCount ? Rows[at].Key : PresetKeys[at - ChipCount]);
            SetFitText(_filterCaption, txt, Inner - 6f * (ChipW + ChipGap), UiTheme.Size(TextSize.Caption));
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

        /// <summary>Fiche (haut de la colonne de droite) : entête (icône, nom, type, distance), détail, actions.</summary>
        void Refresh()
        {
            UiKit.SetText(_closeText, Loc.Get("MAP_CLOSE"));
            var e = FicheEntry();
            string wpLine = WaypointLine();
            if (e == null)
            {
                SetHeader(null, Loc.Get("UI5_MAP_HEAD"), "", "");
                string hint = Loc.Get("MAP_HINT") + "\n" + Loc.Get("MAP_WP_HINT") + "\n" + Loc.Get("V33L_MAP_QUEST_LEGEND");
                UiKit.SetText(_info, string.IsNullOrEmpty(wpLine) ? hint : wpLine + "\n" + Loc.Get("MAP_WP_HINT"));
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
                SetHeader(e.Cat, e.Name, KeyOfText(e.Cat), Loc.F("MAP_DIST_LINE", UiKit.Km(e.Dist)));
                UiKit.SetText(_info, wpLine);
                _follow.gameObject.SetActive(false);
                _go.gameObject.SetActive(false);
                bool onThis = _o.Target.IsSet && IsWaypointAt(e.X, e.Z);
                _target.gameObject.SetActive(true);
                UiKit.SetText(_target.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get(onThis ? "MAP_WP_CLEAR" : "MAP_WP_SET"));
                LayoutSide();
                return;
            }
            var p = e.Poi;
            // Entête : type et altitude ; distance à vol d'oiseau depuis toi, et dénivelé (D+ à monter, D− à descendre).
            float dh = p.Y - _o.PlayerPosition.Y;
            string dist = Loc.F("MAP_DIST_LINE", UiKit.Km(e.Dist)) + "  ·  " + Loc.Get(dh >= 0f ? "ELEV_UP" : "ELEV_DOWN") + " " +
                          Math.Round(Math.Abs(dh)).ToString("0") + " m";
            SetHeader(e.Cat, Loc.PlaceName(p.Id, p.Name), Loc.Get("POI_" + p.Type.ToUpperInvariant()) + " · " + Math.Round(p.Y).ToString("0") + " m", dist);
            // Détail : décollage (orientation, vent, caractère), hameau, sentiers, repère.
            var parts = new List<string>();
            if (p.Type == "takeoff")
            {
                // v28 : pente mesurée sur le terrain (la ligne de plus grande pente), non celle du fichier.
                float slopeMeasured = _o.Weather.Site(p.Id)?.SlopeMeasuredDeg ?? p.SlopeDeg;
                parts.Add(Loc.Get("MAP_ORIENTATION") + " " + Math.Round(p.HeadingDeg).ToString("000") + "° · " + Loc.Get("MAP_SLOPE") + " " +
                          Math.Round(slopeMeasured).ToString("0") + "°");
                // Vent idéal : celui qui vient de face (d'où le pilote regarde). Vent au site : au capteur, ou la manche à air.
                parts.Add(Loc.F("MAP_IDEAL_WIND", Loc.Get("COMPASS_" + Anemometer.Point(p.HeadingDeg)), Math.Round(p.HeadingDeg).ToString("0")));
                parts.Add(SiteWindLine(p));
                parts.Add(SiteCharacterLines(p));
            }
            // v28 : fiche d'un hameau (personnes, services) ; le reste de la fiche est celui d'un village.
            var hamlet = HamletSheet.Find(_o.Hamlets, p.Id);
            if (hamlet != null) parts.Add(HamletLines(hamlet));
            bool hasRoute = _o.Trails.HasRoute(p.Id);
            if (hasRoute)
            {
                var path = _o.Trails.RouteToPoi(_o.Walker.Position, p.Id);
                path.Insert(0, _o.Walker.Position);
                var st = TrailNetwork.GetPathStats(path);
                float hours = _o.Trails.RouteHours(path);   // hors sentier : ×0,75 (v20)
                parts.Add(Loc.Get("MAP_BY_TRAIL") + " : " + UiKit.Km(st.LengthM) + "  ·  D+ " + Math.Round(st.AscentM) + " m   D− " +
                          Math.Round(st.DescentM) + " m  ·  " + Loc.Get("MAP_SIGN_TIME") + " : " + TrailNetwork.FormatDuration(hours));
            }
            else parts.Add(Loc.Get("MAP_NO_TRAIL"));
            if (!string.IsNullOrEmpty(wpLine)) parts.Add(wpLine);
            UiKit.SetText(_info, string.Join("\n", parts));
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

        /// <summary>Entête de la fiche : pictogramme (ou icône « carte » sans élément), nom, type et distance.</summary>
        void SetHeader(MapCategory? cat, string name, string type, string dist)
        {
            if (cat.HasValue) SetCatIcon(_ficheIcon, cat.Value, UiTheme.TextPrimary);
            else
            {
                _ficheIcon.sprite = Icons.Get(IconKind.Map);
                _ficheIcon.color = UiTheme.TextPrimary;
            }
            SetFitText(_ficheName, name ?? "", Inner - 48f, UiTheme.Size(TextSize.Heading));
            UiKit.SetText(_ficheType, type ?? "");
            UiKit.SetText(_ficheDist, dist ?? "");
        }

        /// <summary>Mise en page de la colonne de droite : la fiche prend la hauteur de son contenu, puis les filtres,
        /// puis la liste qui occupe le reste (ses lignes sont recalculées selon la hauteur disponible).</summary>
        void LayoutSide()
        {
            float textH = Mathf.Ceil(Mathf.Max(_info.preferredHeight, 20f));
            _info.rectTransform.sizeDelta = new Vector2(Inner, textH);
            float y = DetailTop + textH + Gap;
            var acts = new List<Button>(2);
            if (_go.gameObject.activeSelf) acts.Add(_go);
            if (_follow.gameObject.activeSelf) acts.Add(_follow);
            if (acts.Count > 0)
            {
                float w = acts.Count == 2 ? (Inner - Gap) / 2f : Inner;
                for (int i = 0; i < acts.Count; i++) PlaceBtn(acts[i], new Vector2(16f + i * (w + Gap), y), new Vector2(w, ActH));
                y += ActH + Gap;
            }
            if (_target.gameObject.activeSelf)
            {
                PlaceBtn(_target, new Vector2(16f, y), new Vector2(Inner, ActH));
                y += ActH + Gap;
            }
            float ficheH = y + 4f;
            MoveTo(_fichePanel, P(ColX, FicheTop), new Vector2(ColW, ficheH));
            float filterTop = FicheTop + ficheH + Gap;
            MoveTo(_filterPanel, P(ColX, filterTop), new Vector2(ColW, FilterH));
            float listTop = filterTop + FilterH + Gap;
            float listH = Mathf.Max(160f, BottomY - Gap - listTop);
            MoveTo(_listPanel, P(ColX, listTop), new Vector2(ColW, listH));
            _rowCount = Mathf.Clamp(Mathf.FloorToInt((listH - ListHead - 8f) / RowPitch), 1, ListPool);
            for (int i = 0; i < ListPool; i++)
                PlaceBtn(_rowBtns[i], new Vector2(16f, ListHead + i * RowPitch), new Vector2(Inner, RowH));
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

        /// <summary>Caractère du décollage (v28) : traits du microclimat, vent typique de l'après-midi (préréglage du jour),
        /// meilleure heure et niveau, sur deux lignes. Lu dans la simulation (SiteClimate, Weather.SiteMeanWind).</summary>
        string SiteCharacterLines(Poi p)
        {
            var site = _o.Weather.Site(p.Id);
            if (site == null) return "";
            var traits = new List<string>();
            foreach (var key in site.TraitKeys()) traits.Add(Loc.Get(key));
            var typical = _o.Weather.SiteMeanWind(site.X, site.Z, 14f);
            int dir = WeatherBulletin.DirIndex(typical);
            string typLine = dir < 0
                ? Loc.Get("MAP_SITE_TYPICAL_CALM")
                : Loc.F("MAP_SITE_TYPICAL", WeatherBulletin.DirAbbrev(dir, Loc.Code), Math.Round(typical.Length() * 3.6f).ToString("0"));
            return Loc.F("MAP_SITE_CHARACTER", string.Join(" · ", traits)) + "\n" + typLine + "\n" +
                   Loc.F("MAP_SITE_BEST", Loc.Get(site.BestHourKey())) + "  ·  " + Loc.F("MAP_SITE_LEVEL", Loc.Get(site.LevelKey()));
        }

        /// <summary>Distance du repère à un point de la carte (m) : sert à savoir si le repère est déjà sur le lieu.</summary>
        bool IsWaypointAt(float x, float z) => ChMickair.Sim.Waypoint.Horizontal(x, z, _o.Target.X, _o.Target.Z) < 1f;

        /// <summary>Ligne du repère dans la fiche : distance à vol d'oiseau et dénivelé (vide sans repère).</summary>
        string WaypointLine()
        {
            if (!_o.Target.IsSet) return "";
            var w = _o.PlayerPosition;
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
