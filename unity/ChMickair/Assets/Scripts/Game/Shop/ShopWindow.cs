using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChMickair.Game.HikeFly;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// La boutique de vol libre (fenêtre modale), refonte du 14/12/2026 (retour client : « pas facile de naviguer et trouver ce que je
// veux »). Fenêtre dessinée en 1200 × 640 puis agrandie de 1,25 (1500 × 800 à l'écran, 89 % de la hauteur ; texte de 22,5 px).
// Quatre zones : en haut, les onglets (voiles, sellettes, vêtements, marche, accessoires, vente) ; à gauche, la LISTE (une
// colonne, nom entier, niveau et état sur la ligne du dessous) avec ses FILTRES (marque ou catégorie, niveau) et son TRI (prix,
// niveau, nom) ; au milieu, l'aperçu 3D (GearPreview : glisser, molette) de l'article choisi ; à droite, la fiche : nom, prix et
// boutons « Acheter », « Équiper », « Vendre » TOUJOURS visibles en haut, détails (taille, coloris, mesures, avertissements)
// dessous. Palette 60 / 30 / 10 : fond sombre, cartes ardoise, un seul accent or (sélection, prix, bouton principal).
// Clavier et manette : ↑ ↓ parcourent la liste, → va à la fiche, Tab change de zone (filtres, liste, aperçu, fiche), Entrée sur un
// article déjà choisi l'achète ou l'équipe, Échap ferme. Souris : clic, molette. Changer de voile se fait à pied, voile rangée
// (ValleyBootstrap.CanChangeWing) ; le reste est immédiat.
namespace ChMickair.Game.Shop
{
    public sealed class ShopWindow
    {
        static TextMeshProUGUI Fit(TextMeshProUGUI t) { t.textWrappingMode = TextWrappingModes.NoWrap; UiKit.Shrinkable(t, 0.8f); return t; }

        /// <summary>Groupes d'onglets : une catégorie de la boutique, ou la vente (objets et articles possédés).</summary>
        public enum Group { Wing, Harness, Clothes, Walk, Accessory, Sell }

        static readonly Group[] Groups = { Group.Wing, Group.Harness, Group.Clothes, Group.Walk, Group.Accessory, Group.Sell };
        static readonly string[] GroupKeys = { "SHOP_GROUP_WING", "SHOP_GROUP_HARNESS", "SHOP_GROUP_CLOTHES", "SHOP_GROUP_WALK", "SHOP_GROUP_ACC", "SHOP_GROUP_SELL" };
        static readonly IconKind[] GroupIcons = { IconKind.Takeoff, IconKind.Harness, IconKind.Clothing, IconKind.Mountain, IconKind.Settings, IconKind.Coin };
        static readonly GearShot[] ViewShots = { GearShot.Pilot, GearShot.Outfit, GearShot.Wing, GearShot.Accessories };
        static readonly string[] ViewKeys = { "GEAR_VIEW_WHOLE", "GEAR_VIEW_OUTFIT", "GEAR_VIEW_WING", "GEAR_VIEW_ACC" };

        // Repère logique 1200 × 640 (agrandi de UiTheme.MenuScale) : grille de 8 px. Pad 16 + liste 520 + 16 + aperçu 240 + 16 + fiche 376 + 16.
        const float PanelW = MenuMetrics.ShopW, PanelH = MenuMetrics.ShopH, Pad = 16f, Gap = 16f;
        const float TitleY = -8f, GreetY = -48f, TabsY = -80f, TabsH = 48f, BodyTop = 136f, BodyH = 432f;
        const float ListW = 520f, PreviewW = 240f, FicheW = 376f;
        const float FilterY = -40f, FilterH = 40f, ListY = -88f;
        const float RowW = ListW - 2f * Pad - 10f, ThumbSize = 56f, RowTextX = 76f;
        const float PreviewH = 168f;
        /// <summary>Fond d'une ligne de la liste (30 % : ardoise, carte) ; choisie : TabOn (accent sourd) ; focus : doré.</summary>
        static readonly Color CardIdle = UiTheme.CardIdle;
        static readonly Color Good = UiTheme.StateSuccess;
        static readonly Color Warn = UiTheme.StateWarning;
        static readonly Color Muted = UiTheme.TextMuted;
        static readonly Vector2 TL = new Vector2(0f, 1f);
        static readonly Vector2 TR = new Vector2(1f, 1f);

        readonly Inventory _inv;
        readonly Func<bool> _canChangeWing;
        readonly Action _changed;
        readonly Camera _cam;
        readonly RectTransform _dim, _panel, _tabs, _grid, _fiche, _ficheC, _listC, _previewC;
        readonly TextMeshProUGUI _title, _greet, _msg, _gridHead, _name, _spec, _hint, _keys, _priceTxt, _empty;
        readonly Image _priceIcon;
        TextMeshProUGUI _colourLine;
        readonly Button _close, _try, _buy, _equip, _sell, _under;
        readonly Button[] _views = new Button[4];
        readonly UiKit.Picker _pCat, _pLevel, _pSort;
        readonly GearPreview _stage;
        readonly List<Button> _cards = new List<Button>();
        readonly List<string> _cardArticles = new List<string>();
        Group _group = Group.Wing;
        string _article = ShopCatalog.DefaultWing;
        // Filtres et tri de la liste (retour client du 14/12/2026) : catégorie (marque pour les voiles, emplacement sinon), niveau, tri.
        string _fCat;
        int _fLevel = ShopListing.AllLevels;
        ShopSort _fSort = ShopSort.Default;
        List<string> _catKeys = new List<string>();
        List<int> _levelKeys = new List<int>();
        /// <summary>Marque filtrée dans la liste des voiles (null : toutes) : la fiche de la gamme s'affiche en tête de la fiche.</summary>
        string _gamme => _group == Group.Wing ? _fCat : null;
        string _greetKey = "SHOP_HELLO_0";
        bool _visible;
        // Essai : l'aperçu reste sur l'article essayé, même si on parcourt la liste.
        bool _trialOn;
        string _trialArticle;
        readonly Dictionary<string, string> _wingPick = new Dictionary<string, string>();
        readonly Dictionary<string, string> _garmentPick = new Dictionary<string, string>();
        /// <summary>Vue choisie à la main (Pilote entier, Tenue, Voile) ; null : celle de la catégorie.</summary>
        GearShot? _viewPick;
        /// <summary>Voile hors PTV dont l'achat a été signalé : un second « Acheter » sur le même article l'achète.</summary>
        string _buyConfirm;

        /// <param name="changed">Appelé après un achat, un équipement ou une vente : appliquer et sauvegarder.</param>
        /// <param name="cam">Caméra principale (la couche de l'aperçu lui est retirée).</param>
        public ShopWindow(HikeFlyUi ui, Camera cam, Inventory inv, Func<bool> canChangeWing, Action changed, Action close)
        {
            _inv = inv;
            _cam = cam;
            _canChangeWing = canChangeWing;
            _changed = changed;
            _stage = GearPreview.Get("boutique", new Vector3(0f, -4000f, 0f), 512, 512, cam);
            _dim = HikeFlyUi.Dim(ui.Root, "Fond boutique");
            _panel = UiKit.Obj(ui.Root, "Boutique", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelW, PanelH));
            _panel.localScale = new Vector3(UiTheme.MenuScale, UiTheme.MenuScale, 1f);   // 1500 × 800 à l'écran
            Frame(_panel, "Fond boutique fenetre", new Vector2(PanelW, PanelH), Vector2.zero);
            _panel.gameObject.AddComponent<ShopKeys>().Owner = this;

            _title = Widgets.Text(_panel, "Titre", "", TextSize.Heading, TL, TL, new Vector2(Pad, TitleY - 8f), new Vector2(PanelW - 2f * Pad, 32f),
                                  TextAlignmentOptions.MidlineLeft, UiTheme.TextPrimary);
            _greet = Fit(Widgets.Text(_panel, "Accueil du vendeur", "", TextSize.Caption, TL, TL, new Vector2(Pad, GreetY), new Vector2(PanelW - 2f * Pad, 26f),
                                      TextAlignmentOptions.MidlineLeft, UiTheme.TextSecondary));
            OneLine(_greet);   // à 150 %, deux lignes recouvraient le titre et les onglets

            _tabs = HikeFlyUi.Row(_panel, "Onglets", 8f);
            _tabs.anchorMin = _tabs.anchorMax = _tabs.pivot = TL;
            UiKit.Move(_tabs, new Vector2(Pad, TabsY));
            UiKit.Resize(_tabs, new Vector2(PanelW - 2f * Pad, TabsH));
            _tabs.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;

            // Zone 1 : filtres, tri et liste (gauche).
            _listC = Frame(_panel, "Liste", new Vector2(ListW, BodyH), new Vector2(Pad, -BodyTop));
            _gridHead = Fit(Widgets.Text(_listC, "Compteur", "", TextSize.Caption, TL, TL, new Vector2(Pad, -8f), new Vector2(ListW - 2f * Pad, 28f),
                                         TextAlignmentOptions.MidlineLeft, UiTheme.TextSecondary));
            float pw = (ListW - 2f * Pad - 2f * 8f) / 3f;
            _pCat = new UiKit.Picker(_listC, TL, TL, new Vector2(Pad, FilterY), pw, new[] { "" }, 0, i => PickCat(i));
            _pLevel = new UiKit.Picker(_listC, TL, TL, new Vector2(Pad + pw + 8f, FilterY), pw, new[] { "" }, 0, i => PickLevel(i));
            _pSort = new UiKit.Picker(_listC, TL, TL, new Vector2(Pad + 2f * (pw + 8f), FilterY), pw, new[] { "" }, 0, i => PickSort(i));
            _grid = HikeFlyUi.ScrollArea(_listC, "Articles", ListW - 2f * Pad, BodyH - 96f - 8f, 8f);
            ((RectTransform)_grid.GetComponentInParent<ScrollRect>().transform).anchoredPosition = new Vector2(Pad, ListY);
            _empty = Widgets.Paragraph(_listC, "Aucun resultat", TextSize.Body, TL, TL, new Vector2(Pad, ListY - 8f), ListW - 2f * Pad - 12f, UiTheme.TextSecondary);

            // Zone 2 : l'aperçu 3D et ses vues (au milieu).
            _previewC = Frame(_panel, "Apercu", new Vector2(PreviewW, BodyH), new Vector2(Pad + ListW + Gap, -BodyTop));
            var raw = GearPreviewInput.Create(_previewC, _stage);
            UiKit.Place(raw.rectTransform, TL, TL, new Vector2(0f, -4f), new Vector2(PreviewW, PreviewH));
            float vy = PreviewH + 12f;
            for (int i = 0; i < ViewKeys.Length; i++)
            {
                int idx = i;
                _views[i] = Widgets.Button(_previewC, "", Role.Normal, TL, TL, new Vector2(8f + (i % 2) * (PreviewW / 2f - 4f), -(vy + (i / 2) * 36f)),
                                           new Vector2(PreviewW / 2f - 12f, 32f), () => PickView(ViewShots[idx]), TextSize.Caption);
                OneLine(_views[i].GetComponentInChildren<TMP_Text>());   // « Piloto entero » débordait de son bouton à 150 %
            }
            _under = Widgets.Button(_previewC, "", Role.Normal, TL, TL, new Vector2(8f, -(vy + 72f)), new Vector2(PreviewW - 16f, 32f), ToggleUnder, TextSize.Caption);
            _try = Widgets.Button(_previewC, "", Role.Normal, TL, TL, new Vector2(8f, -(vy + 112f)), new Vector2(PreviewW - 16f, 40f), ToggleTry, TextSize.Body);
            _hint = Widgets.Paragraph(_previewC, "Commandes de l'aperçu", TextSize.Caption, TL, TL, new Vector2(8f, -(vy + 160f)), PreviewW - 16f, Muted);

            // Zone 3 : la fiche de l'article (droite) : en-tête (nom, prix, boutons) fixe, détails défilants dessous.
            _ficheC = Frame(_panel, "Fiche", new Vector2(FicheW, BodyH), new Vector2(Pad + ListW + Gap + PreviewW + Gap, -BodyTop));
            _name = Widgets.Paragraph(_ficheC, "Nom de l'article", TextSize.Heading, TL, TL, new Vector2(16f, -12f), FicheW - 32f, UiTheme.TextPrimary);
            _spec = Widgets.Paragraph(_ficheC, "Norme", TextSize.Caption, TL, TL, new Vector2(16f, -48f), FicheW - 32f, UiTheme.TextSecondary);
            _priceIcon = Widgets.Icon(_ficheC, IconKind.Coin, UiTheme.Accent, TL, TL, new Vector2(16f, -80f), new Vector2(24f, 24f));
            _priceTxt = Widgets.Text(_ficheC, "Prix", "", TextSize.Heading, TL, TL, new Vector2(48f, -76f), new Vector2(FicheW - 64f, 32f),
                                     TextAlignmentOptions.MidlineLeft, UiTheme.Accent);
            _fiche = HikeFlyUi.ScrollArea(_ficheC, "Fiche contenu", FicheW - 22f, BodyH - 176f, 8f);
            ((RectTransform)_fiche.GetComponentInParent<ScrollRect>().transform).anchoredPosition = new Vector2(16f, -168f);
            _buy = Widgets.Button(_ficheC, "", Role.Primary, TL, TL, new Vector2(16f, -112f), new Vector2(FicheW - 32f, 48f), Buy, TextSize.Body);
            _equip = Widgets.Button(_ficheC, "", Role.Primary, TL, TL, new Vector2(16f, -112f), new Vector2(FicheW - 32f, 48f), Equip, TextSize.Body);
            _sell = Widgets.Button(_ficheC, "", Role.Normal, TL, TL, new Vector2(16f, -112f), new Vector2(FicheW - 32f, 48f), Sell, TextSize.Body);

            // Pied : message à gauche, aide des touches dessous, « Fermer » à droite.
            _msg = Widgets.Text(_panel, "Message", "", TextSize.Body, TL, TL, new Vector2(Pad, -(BodyTop + BodyH + 8f)), new Vector2(PanelW - 2f * Pad - 232f, 32f),
                                TextAlignmentOptions.MidlineLeft, Warn);
            Fit(_msg);
            _keys = Fit(Widgets.Text(_panel, "Aide touches", "", TextSize.Caption, TL, TL, new Vector2(Pad, -(BodyTop + BodyH + 40f)), new Vector2(PanelW - 2f * Pad - 232f, 26f),
                                     TextAlignmentOptions.MidlineLeft, UiTheme.TextMuted));
            OneLine(_keys);
            _close = Widgets.Button(_panel, "", Role.Normal, TR, TR, new Vector2(-Pad, -(BodyTop + BodyH + 12f)), new Vector2(216f, 48f), close, TextSize.Body);

            SetVisible(false);
        }

        /// <summary>Une seule ligne, réduite à la largeur de sa place.</summary>
        static void OneLine(TMP_Text t)
        {
            UiKit.Shrinkable(t, 0.5f, true);
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        public bool Visible => _visible;
        public Group CurrentGroup => _group;
        public string CurrentArticle => _article;

        /// <summary>Événements de la leçon « Choisir sa voile » (L5) : le jeu les passe à la leçon en cours (noms de `ShopLesson`). Posés
        /// seulement par un geste du joueur dans la boutique, jamais par l'ouverture elle-même.</summary>
        public Action<string> LessonEvent;

        void Notify(string name) => LessonEvent?.Invoke(name);

        /// <summary>Vrai si la voile `article`, portée avec le poids réglé, est dans la plage de PTV de sa taille (pas seulement au bord).</summary>
        bool WingInRange(string article)
        {
            if (!ShopCatalog.Exists(article) || !ShopCatalog.Get(article).IsWing) return false;
            float total = GearLoadout.FlightMass(_inv, GameSettings.PilotKg, article);
            return ChMickair.Sim.ShopLesson.IsFit(WingAdvice.Fit(total, ShopCatalog.WingSpecOf(article)));
        }

        /// <summary>Ouvre la boutique avec la phrase d'accueil du vendeur (clé de texte).</summary>
        public void Open(string greetingKey)
        {
            _greetKey = greetingKey;
            _msg.text = "";
            if (!ShopCatalog.Exists(_article)) _article = ShopCatalog.DefaultWing;
            Select(_article);
            SetVisible(true);
            UiKit.SnapTree(_panel);
            Notify(ChMickair.Sim.ShopLesson.Opened);   // L5 : la boutique est ouverte (le joueur a parlé au vendeur)
        }

        /// <summary>Panneau de la fenêtre (v23 : garde du focus clavier dans HikeFlyGame).</summary>
        public RectTransform Panel => _panel;

        public void SetVisible(bool on)
        {
            _visible = on;
            _dim.gameObject.SetActive(on);
            _panel.gameObject.SetActive(on);
            // Fermée : l'aperçu s'arrête, l'essai finit, la tenue réelle revient sur le pilote.
            if (on)
            {
                _stage.SetVisible(true);
                UpdatePreview();
                Refresh();
                if (!HikeFlyUi.FocusFirst(_grid)) HikeFlyUi.FocusFirst(_tabs);
            }
            else
            {
                _trialOn = false;
                _stage.SetVisible(false);
                GearLook.Apply(_inv);
            }
        }

        /// <summary>Reconstruit la fenêtre (ouverture, achat, équipement, vente, langue).</summary>
        public void Refresh()
        {
            if (!_visible) return;
            string coins = ColorUtility.ToHtmlStringRGB(UiTheme.Accent);
            _title.text = Loc.Get("SHOP_TITLE") + "   ·   <color=#" + coins + ">" + HikeFlyGame.CoinsText(_inv.Coins) + "</color>";
            _greet.text = Loc.Get(_greetKey);
            _keys.text = Loc.Get("SHOP_KEYS");
            HikeFlyUi.SetLabel(_close, Loc.Get("SHOP_CLOSE"));
            HikeFlyUi.SetLabel(_try, Loc.Get(_trialOn ? "SHOP_TRY_STOP" : "SHOP_TRY"));
            _hint.text = Loc.Get("PREVIEW_HINT") + (_stage.WingSpan > 0f ? "\n" + Loc.F("GEAR_SPAN", N(_stage.WingSpan, 1)) : "");

            BuildTabs();
            var rows = ListRows();
            RefreshFilters(rows);
            var shown = ShopListing.Apply(rows.Select(r => r.Row), _fCat, _fLevel, _fSort);
            _gridHead.text = Loc.F("SHOP_RESULTS", shown.Count, rows.Count) + "   ·   " + CollectionLine();
            float oldScroll = _resetScroll ? 0f : _grid.anchoredPosition.y;
            _resetScroll = false;
            HikeFlyUi.Clear(_grid);
            _cards.Clear();
            _cardArticles.Clear();
            var byKey = rows.ToDictionary(r => r.Row.Key);
            foreach (var s in shown) AddRow(byKey[s.Key]);
            _empty.gameObject.SetActive(shown.Count == 0);
            _empty.text = Loc.Get("SHOP_NO_RESULTS");
            LinkGrid();
            KeepScroll(oldScroll);

            HikeFlyUi.Clear(_fiche);
            BuildCard();
            RebuildViews();
            UpdateActions();
            UpdateNavigation();
            // Les vignettes rendent aussi le pilote : l'aperçu reprend ses formes et couleurs en dernier.
            UpdatePreview();
            ScrollBarFit.SyncAll(_panel);
            UiKit.SnapTree(_fiche);   // lot V33 : la fiche est reconstruite à chaque changement : recalage sur la grille
        }

        // ------------------------------------------------------------------ onglets

        /// <summary>Onglets : icône et libellé, choisi = accent doré ; largeurs d'après le texte (rien ne se coupe).</summary>
        void BuildTabs()
        {
            HikeFlyUi.Clear(_tabs);
            var tabButtons = new List<Button>();
            for (int i = 0; i < Groups.Length; i++)
            {
                var g = Groups[i];
                var b = Widgets.Button(_tabs, Loc.Get(GroupKeys[i]), Role.Normal, TL, TL, Vector2.zero, new Vector2(170f, TabsH), () => SelectGroup(g), TextSize.Body);
                Widgets.ToggleStyle(b, g == _group);
                var t = b.GetComponentInChildren<TextMeshProUGUI>();
                t.margin = new Vector4(40f, 0f, 8f, 0f);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                var icon = Widgets.Icon(b.transform, GroupIcons[i], g == _group ? UiTheme.Ink : UiTheme.TextPrimary, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(24f, 24f));
                Widgets.FollowFocus(b, icon);
                t.color = g == _group ? UiTheme.Ink : UiTheme.TextPrimary;   // choisi : encre sur or sourd
                tabButtons.Add(b);
            }
            // Largeur par texte (mesurée), puis mise à l'échelle pour tenir dans la rangée.
            var widths = new float[tabButtons.Count];
            float total = 0f;
            for (int i = 0; i < tabButtons.Count; i++)
            {
                var t = tabButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                widths[i] = Mathf.Ceil(t.GetPreferredValues(t.text).x) + 40f + 16f;
                total += widths[i];
            }
            float room = PanelW - 2f * Pad - 8f * (tabButtons.Count - 1);
            float k = total > room ? room / total : 1f;
            for (int i = 0; i < tabButtons.Count; i++)
                Size(tabButtons[i].gameObject, widths[i] * k, TabsH);
        }

        // ------------------------------------------------------------------ liste : lignes, filtres, tri

        /// <summary>Une ligne de la liste : les données de tri et de filtre (ShopRow), l'article affiché, l'état.</summary>
        sealed class RowData
        {
            public ShopRow Row;
            public string ArticleId;
            public ShopArticle Article;
            public ItemStatus? Status;
            public string State;       // texte de la pastille (prix, « Équipé 2/6 », « Manque 30 »)
            public bool Selected;
        }

        /// <summary>Toutes les lignes du groupe ouvert, dans l'ordre du catalogue (avant filtres et tri).</summary>
        List<RowData> ListRows()
        {
            var list = new List<RowData>();
            if (_group == Group.Sell)
            {
                foreach (var a in ShopCatalog.All)
                {
                    if (!_inv.Owns(a.Id) || _inv.SellValue(a.Id) <= 0) continue;
                    list.Add(new RowData
                    {
                        Row = new ShopRow { Key = a.Id, Name = GearLook.ArticleName(a.Id), Gamme = "", Level = (int)GearLevels.LevelOf(a), Price = _inv.SellPriceOf(a.Id), Owned = true },
                        ArticleId = a.Id, Article = a, State = Loc.F("SHOP_SELL_VALUE", ChMickair.Sim.TextFormat.Coins(_inv.SellPriceOf(a.Id), Loc.Get)),
                        Selected = a.Id == _article,
                    });
                }
                return list;
            }
            foreach (var slot in SlotsOf(_group))
            {
                string cat = _group == Group.Wing ? null : SlotLabel(slot);
                if (slot == ShopSlot.Accessory)
                {
                    foreach (var a in ShopCatalog.Of(slot))
                    {
                        // Accessoire possédé = actif (porté) ; trop cher = verrouillé, avec ce qui manque.
                        var ast = _inv.Owns(a.Id) ? ItemStatus.Equipped : a.Price > _inv.Coins ? ItemStatus.Locked : (ItemStatus?)null;
                        string astate = ast == ItemStatus.Equipped ? Loc.Get("V33L_SHOP_ACTIVE") : ast == ItemStatus.Locked ? Loc.F("V33L_SHOP_MISSING", a.Price - _inv.Coins) : ListPrice(a.Price);
                        list.Add(new RowData
                        {
                            Row = new ShopRow { Key = a.Id, Name = GearLook.ArticleName(a.Id), Gamme = "", Level = (int)GearLevels.LevelOf(a), Price = a.Price, Owned = _inv.Owns(a.Id), Equipped = _inv.Owns(a.Id) },
                            ArticleId = a.Id, Article = a, Status = ast, State = astate, Selected = a.Id == _article,
                        });
                    }
                    continue;
                }
                if (slot == ShopSlot.Wing)
                {
                    foreach (var m in WingRange.Models)
                    {
                        string id = PickOfWing(m);
                        var a = ShopCatalog.Get(id);
                        bool ownsWing = _inv.OwnsModel(m.Key), worn = IsWornWingModel(m.Key);
                        var wst = worn ? ItemStatus.Equipped : ownsWing ? ItemStatus.Owned : m.Price > _inv.Coins ? ItemStatus.Locked : (ItemStatus?)null;
                        string state = wst == ItemStatus.Locked ? Loc.F("V33L_SHOP_MISSING", m.Price - _inv.Coins) : wst.HasValue ? UiTheme.StatusLabel(wst.Value) : ListPrice(m.Price);
                        list.Add(new RowData
                        {
                            Row = new ShopRow { Key = m.Key, Name = Loc.Get(m.NameKey), Gamme = m.Gamme, Level = (int)GearLevels.LevelOf(a), Price = m.Price, Owned = ownsWing, Equipped = worn },
                            ArticleId = id, Article = a, Status = wst, State = state, Selected = IsWing(_article) && ModelKeyOf(_article) == m.Key,
                        });
                    }
                    continue;
                }
                foreach (var m in ClothingRange.Models)
                {
                    if (m.Slot != slot) continue;
                    string id = PickOfGarment(m);
                    var a = ShopCatalog.Get(id);
                    int owned = ShopCatalog.ArticlesOfModel(m.Key).Count(x => _inv.Owns(x));
                    bool wornModel = _inv.Worn(slot) != null && _inv.Worn(slot).StartsWith(m.Key + "_", StringComparison.Ordinal);
                    var gst = wornModel ? ItemStatus.Equipped : owned > 0 ? ItemStatus.Owned : m.Price > _inv.Coins ? ItemStatus.Locked : (ItemStatus?)null;
                    string state = gst == ItemStatus.Equipped || gst == ItemStatus.Owned
                        ? UiTheme.StatusLabel(gst.Value) + " " + owned + "/" + m.Colours.Length
                        : gst == ItemStatus.Locked ? Loc.F("V33L_SHOP_MISSING", m.Price - _inv.Coins) : ListPrice(m.Price);
                    list.Add(new RowData
                    {
                        Row = new ShopRow { Key = m.Key, Name = Loc.Get(m.NameKey), Gamme = cat, Level = (int)GearLevels.LevelOf(a), Price = m.Price, Owned = owned > 0, Equipped = wornModel },
                        ArticleId = id, Article = a, Status = gst, State = state, Selected = ModelKeyOf(_article) == m.Key,
                    });
                }
            }
            return list;
        }

        /// <summary>Nom de la catégorie d'un emplacement (filtre des sellettes, vêtements, marche).</summary>
        static string SlotLabel(ShopSlot slot)
        {
            switch (slot)
            {
                case ShopSlot.Harness: return Loc.Get("GEAR_CAT_HARNESS");
                case ShopSlot.Rescue: return Loc.Get("V33L_BAG_CAT_RESCUE");
                case ShopSlot.Jacket: return Loc.Get("GEAR_CAT_JACKET");
                case ShopSlot.Helmet: return Loc.Get("GEAR_CAT_HELMET");
                case ShopSlot.Gloves: return Loc.Get("GEAR_CAT_GLOVES");
                case ShopSlot.Headwear: return Loc.Get("SHOP_SLOT_HEADWEAR");
                case ShopSlot.Neck: return Loc.Get("SHOP_SLOT_NECK");
                case ShopSlot.Pants: return Loc.Get("EQUIP_SLOT_PANTS");
                case ShopSlot.Shoes: return Loc.Get("EQUIP_SLOT_SHOES");
                case ShopSlot.Softshell: return Loc.Get("SHOP_SLOT_SOFTSHELL");
                case ShopSlot.Accessory: return Loc.Get("GEAR_CAT_ACCESSORY");
                default: return Loc.Get("GEAR_CAT_WING");
            }
        }

        /// <summary>Met les trois sélecteurs à jour (marque ou catégorie, niveau, tri) d'après les lignes du groupe.</summary>
        void RefreshFilters(List<RowData> rows)
        {
            var shopRows = rows.Select(r => r.Row).ToList();
            _catKeys = ShopListing.Gammes(shopRows);
            if (_fCat != null && !_catKeys.Contains(_fCat)) _fCat = null;
            _levelKeys = ShopListing.Levels(shopRows);
            if (_fLevel != ShopListing.AllLevels && !_levelKeys.Contains(_fLevel)) _fLevel = ShopListing.AllLevels;

            bool hasCats = _catKeys.Count > 1;
            var cat = new List<string> { Loc.Get(_group == Group.Wing ? "SHOP_F_ALL_BRANDS" : "SHOP_F_ALL_CATS") };
            cat.AddRange(_catKeys);
            _pCat.SetOptions(cat.ToArray(), _fCat == null ? 0 : _catKeys.IndexOf(_fCat) + 1);
            UiKit.SetInteractable(_pCat.Button, hasCats);
            var lv = new List<string> { Loc.Get("SHOP_F_ALL_LEVELS") };
            lv.AddRange(_levelKeys.Select(l => Loc.Get(GearLevels.LevelKey((GearLevel)l))));
            _pLevel.SetOptions(lv.ToArray(), _fLevel == ShopListing.AllLevels ? 0 : _levelKeys.IndexOf(_fLevel) + 1);
            UiKit.SetInteractable(_pLevel.Button, _levelKeys.Count > 1);
            var sorts = new[] { "SHOP_SORT_DEFAULT", "SHOP_SORT_PRICE_ASC", "SHOP_SORT_PRICE_DESC", "SHOP_SORT_LEVEL_ASC", "SHOP_SORT_LEVEL_DESC", "SHOP_SORT_NAME" };
            _pSort.SetOptions(sorts.Select(Loc.Get).ToArray(), (int)_fSort);
            foreach (var p in new[] { _pCat, _pLevel, _pSort })
            {
                p.Caption.color = p.Button.interactable ? UiKit.Soft : UiTheme.TextMuted;
            }
        }

        Selectable _refocus;

        /// <summary>Vrai : la liste repart du haut à la prochaine reconstruction (nouveau filtre, tri, onglet).</summary>
        bool _resetScroll;

        /// <summary>Garde la position de la liste d'une reconstruction à l'autre, puis montre la ligne de l'article choisi en entier
        /// (sans cela, la liste repartait du haut et la ligne choisie restait hors de la vue).</summary>
        void KeepScroll(float oldY)
        {
            var sr = _grid.GetComponentInParent<ScrollRect>();
            if (sr == null) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_grid);
            float viewH = ((RectTransform)sr.viewport).rect.height;
            float maxY = Mathf.Max(0f, _grid.rect.height - viewH);
            float y = Mathf.Clamp(oldY, 0f, maxY);
            string shown = "art:" + _article;
            var row = _cards.Find(c => c != null && c.name == shown);
            if (row != null)
            {
                var rt = (RectTransform)row.transform;
                float top = -rt.anchoredPosition.y, bottom = top + rt.rect.height;
                if (top < y) y = Mathf.Max(0f, top - 4f);
                else if (bottom > y + viewH) y = Mathf.Min(maxY, bottom - viewH + 4f);
            }
            _grid.anchoredPosition = new Vector2(_grid.anchoredPosition.x, y);
        }

        void PickCat(int i) { _resetScroll = true; _refocus = _pCat.Button; _fCat = i <= 0 || i - 1 >= _catKeys.Count ? null : _catKeys[i - 1]; Refresh(); }
        void PickLevel(int i) { _resetScroll = true; _refocus = _pLevel.Button; _fLevel = i <= 0 || i - 1 >= _levelKeys.Count ? ShopListing.AllLevels : _levelKeys[i - 1]; Refresh(); }
        void PickSort(int i) { _resetScroll = true; _refocus = _pSort.Button; _fSort = (ShopSort)Mathf.Clamp(i, 0, 5); Refresh(); }

        /// <summary>Réinitialise les filtres et le tri (changement d'onglet).</summary>
        void ResetFilters()
        {
            _fCat = null;
            _fLevel = ShopListing.AllLevels;
            _fSort = ShopSort.Default;
        }

        /// <summary>Une ligne de la liste : vignette, nom ENTIER (retour à la ligne, jamais « … »), niveau à gauche et état à droite
        /// sur la ligne du dessous. Choisie : fond accent sourd, textes encre ; focus : doré. Un seul état, sans chevauchement.</summary>
        void AddRow(RowData d)
        {
            string name = d.Row.Name;
            var b = UiKit.Button(_grid, "", UiTheme.Size(TextSize.Caption), TL, TL, Vector2.zero, new Vector2(RowW, 72f), () => RowClicked(d.ArticleId),
                                 TextAlignmentOptions.MidlineLeft);
            b.name = "art:" + d.ArticleId;   // le focus revient sur cet article après un achat ou un équipement
            var ownLabel = b.GetComponentInChildren<TMP_Text>();
            if (ownLabel != null) ownLabel.text = "";
            Color idle = d.Selected ? UiTheme.TabOn : CardIdle;
            var bg = UiKit.Box(b.transform, "Fond carte", idle, TL, TL, Vector2.zero, new Vector2(RowW, 72f));
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            bg.transform.SetAsFirstSibling();
            var focus = b.gameObject.AddComponent<CardFocus>();
            focus.Bg = bg;
            focus.Idle = idle;

            float textW = RowW - RowTextX - 8f;
            Color nameCol = d.Selected ? UiTheme.Ink : UiTheme.TextPrimary;
            var nameT = UiKit.Paragraph(b.transform, "Nom", UiTheme.Size(TextSize.Body), nameCol, TL, TL, new Vector2(RowTextX, -8f), textW);
            UiKit.SetText(nameT, name);
            UiKit.Fixed(nameT, UiTheme.Size(TextSize.Body));
            nameT.lineSpacing = -4f;
            nameT.rectTransform.sizeDelta = new Vector2(textW, 96f);
            nameT.ForceMeshUpdate();
            int lines = Mathf.Clamp(nameT.textInfo != null ? nameT.textInfo.lineCount : 1, 1, 3);
            nameT.rectTransform.sizeDelta = new Vector2(textW, 24f * lines);
            float h = Mathf.Ceil((8f + 24f * lines + 4f + 24f + 8f) / 8f) * 8f;
            var rt = (RectTransform)b.transform;
            rt.sizeDelta = new Vector2(RowW, h);
            Size(b.gameObject, RowW, h);
            // La vignette est centrée sur la hauteur de la ligne.
            AddThumb(b.transform, d.ArticleId, -(h - ThumbSize) / 2f);

            float subY = -(8f + 24f * lines + 4f);
            int lv = Mathf.Clamp(d.Row.Level, 0, 3);
            string pips = new string('●', lv + 1) + new string('○', 3 - lv);
            var levelT = UiKit.Label(b.transform, "Niveau", pips + "  " + Loc.Get(GearLevels.LevelKey((GearLevel)lv)), UiTheme.Size(TextSize.Caption),
                                     d.Selected ? UiTheme.Ink : UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, TL, TL,
                                     new Vector2(RowTextX, subY), new Vector2(textW - 176f, 24f), false);
            Fit(levelT);
            // État à droite : pastille sombre (lisible sur ardoise comme sur l'accent sourd), dans la couleur de l'état.
            StatePill(b.transform, d, new Vector2(-8f, subY), 176f);
            _cards.Add(b);
            _cardArticles.Add(d.ArticleId);
            UiKit.AddScrollFollow(b, _grid.GetComponentInParent<ScrollRect>());
        }

        /// <summary>Pastille d'état ou de prix, ancrée à droite : fond sombre, icône et texte dans la couleur de l'état (équipé :
        /// accent ; possédé : blanc ; manque : gris ; prix : accent avec pièce). Largeur selon le texte, au plus `maxW`.</summary>
        static void StatePill(Transform parent, RowData d, Vector2 pos, float maxW)
        {
            IconKind icon; Color col;
            if (d.Status.HasValue)
            {
                icon = UiTheme.StatusIcon(d.Status.Value);
                col = d.Status.Value == ItemStatus.Equipped ? UiTheme.Accent : UiTheme.Status(d.Status.Value);
            }
            else { icon = IconKind.Coin; col = UiTheme.Accent; }
            var root = UiKit.Obj(parent, "Etat", TR, TR, pos, new Vector2(maxW, 24f));
            var bg = UiKit.Box(root, "Fond", UiTheme.StatusChipFill, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            var ic = Widgets.Icon(root, icon, col, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(16f, 16f));
            ic.raycastTarget = false;
            var label = UiKit.Label(root, "Libelle", d.State, UiTheme.Size(TextSize.Caption), col, TextAlignmentOptions.MidlineLeft,
                                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(32f, 0f), new Vector2(maxW - 40f, 24f), false);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.gameObject.AddComponent<UiKit.KeepColor>();
            label.ForceMeshUpdate();
            float w = Mathf.Min(maxW, Mathf.Ceil((32f + label.preferredWidth + 8f) / 8f) * 8f);
            root.sizeDelta = new Vector2(w, 24f);
            label.rectTransform.sizeDelta = new Vector2(w - 40f, 24f);
            UiKit.Shrinkable(label, 0.7f);   // jamais de « … » : le texte se réduit pour tenir (au plus à 70 %)
        }

        /// <summary>Clic ou Entrée sur une ligne : la sélectionne ; Entrée (clavier ou manette) sur l'article DÉJÀ affiché l'achète ou
        /// l'équipe (retour client : « Entrée acheter / équiper »). Un clic de souris ne fait jamais d'achat.</summary>
        void RowClicked(string article)
        {
            bool key = false;
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) key = true;
            var pad = Gamepad.current;
            if (pad != null && pad.buttonSouth.wasPressedThisFrame) key = true;
            if (key && article == _article && MainAction()) return;
            Select(article);
        }

        /// <summary>Action principale de la fiche (acheter, sinon équiper) ; faux s'il n'y en a pas.</summary>
        public bool MainAction()
        {
            if (_buy != null && _buy.gameObject.activeInHierarchy) { Buy(); return true; }
            if (_equip != null && _equip.gameObject.activeInHierarchy) { Equip(); return true; }
            return false;
        }

        /// <summary>Relie les lignes (↑ ↓), la première aux filtres, → à l'action principale de la fiche.</summary>
        void LinkGrid()
        {
            var cats = new Selectable[] { _pCat.Button, _pLevel.Button, _pSort.Button };
            Selectable firstFilter = null;
            foreach (var c in cats) if (c.interactable) { firstFilter = c; break; }
            var tab = (Selectable)_tabs.GetChild(Mathf.Clamp(IndexOfGroup(), 0, _tabs.childCount - 1)).GetComponent<Button>();
            Selectable first = _cards.Count > 0 ? _cards[0] : null;
            for (int i = 0; i < cats.Length; i++)
                Nav(cats[i], up: tab, down: first, left: PrevInteractable(cats, i), right: NextInteractable(cats, i));
            // → : depuis la liste, l'action principale de la fiche (acheter, sinon équiper, sinon vendre).
            ActionState(out bool buy, out bool equip, out bool sell, out _);
            Selectable target = buy ? (Selectable)_buy : equip ? (Selectable)_equip : sell ? (Selectable)_sell : null;
            for (int i = 0; i < _cards.Count; i++)
                Nav(_cards[i], up: i > 0 ? _cards[i - 1] : (firstFilter != null ? firstFilter : tab), down: i + 1 < _cards.Count ? _cards[i + 1] : null, right: target);
        }

        static Selectable PrevInteractable(Selectable[] a, int i) { for (int k = i - 1; k >= 0; k--) if (a[k].interactable) return a[k]; return null; }
        static Selectable NextInteractable(Selectable[] a, int i) { for (int k = i + 1; k < a.Length; k++) if (a[k].interactable) return a[k]; return null; }

        int IndexOfGroup() => Array.IndexOf(Groups, _group);

        // ------------------------------------------------------------------ navigation

        /// <summary>Focus clavier : l'article affiché (ou le premier de la liste) reste sélectionné après une reconstruction.</summary>
        void UpdateNavigation()
        {
            // Après un choix dans un filtre ou un tri, le focus reste sur ce sélecteur (on enchaîne les réglages au clavier).
            if (_refocus != null && _refocus.interactable && _refocus.gameObject.activeInHierarchy)
            {
                HikeFlyUi.Focus(_refocus.gameObject);
                _refocus = null;
                return;
            }
            _refocus = null;
            string shown = "art:" + _article;
            foreach (var b in _cards)
                if (b != null && b.name == shown && b.gameObject.activeInHierarchy) { HikeFlyUi.Focus(b.gameObject); return; }
            if (_cards.Count > 0) HikeFlyUi.Focus(_cards[0].gameObject);
        }

        /// <summary>Navigation explicite : seules les directions données sont reliées (les autres ne vont nulle part).</summary>
        static void Nav(Selectable s, Selectable up = null, Selectable down = null, Selectable left = null, Selectable right = null)
        {
            if (s == null) return;
            s.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
        }

        // ------------------------------------------------------------------ Tab : changer de zone, Début / Fin / pages

        /// <summary>Zones du clavier : 0 filtres, 1 liste, 2 aperçu, 3 fiche. Tab passe à la suivante, Maj + Tab à la précédente.</summary>
        internal void CycleZone(int dir)
        {
            var es = UiKit.Events;
            if (es == null) return;
            var cur = es.currentSelectedGameObject;
            int zone = ZoneOf(cur);
            for (int k = 1; k <= 4; k++)
            {
                int z = ((zone < 0 ? (dir > 0 ? -1 : 0) : zone) + dir * k + 8) % 4;
                var target = ZoneTarget(z);
                if (target != null) { HikeFlyUi.Focus(target.gameObject); return; }
            }
        }

        int ZoneOf(GameObject go)
        {
            if (go == null) return -1;
            var t = go.transform;
            if (t.IsChildOf(_grid)) return 1;
            if (t.IsChildOf(_previewC)) return 2;
            if (t.IsChildOf(_ficheC)) return 3;
            if (t.IsChildOf(_listC)) return 0;
            return -1;
        }

        Selectable ZoneTarget(int zone)
        {
            switch (zone)
            {
                case 0:
                    foreach (var p in new[] { _pCat, _pLevel, _pSort }) if (p.Button.interactable) return p.Button;
                    return null;
                case 1:
                    string shown = "art:" + _article;
                    foreach (var b in _cards) if (b != null && b.name == shown) return b;
                    return _cards.Count > 0 ? _cards[0] : null;
                case 2: return _try;
                default:
                    if (_buy.gameObject.activeInHierarchy) return _buy;
                    if (_equip.gameObject.activeInHierarchy) return _equip;
                    if (_sell.gameObject.activeInHierarchy) return _sell;
                    return _fiche.GetComponentInChildren<Selectable>();
            }
        }

        /// <summary>Début, Fin, Page précédente et suivante dans la liste (la ligne focalisée change de `delta`).</summary>
        internal void JumpInList(int delta, bool absolute)
        {
            var es = UiKit.Events;
            if (es == null || _cards.Count == 0 || ZoneOf(es.currentSelectedGameObject) != 1) return;
            int cur = _cards.FindIndex(c => c != null && c.gameObject == es.currentSelectedGameObject);
            int next = absolute ? (delta < 0 ? 0 : _cards.Count - 1) : ShopListing.Step(Mathf.Max(cur, 0), delta, _cards.Count);
            HikeFlyUi.Focus(_cards[next].gameObject);
        }

        // ------------------------------------------------------------------ voiles : gamme, modèle, taille, coloris

        static bool IsWing(string article) => ShopCatalog.Exists(article) && ShopCatalog.Get(article).IsWing;

        /// <summary>Gamme d'une voile (ou null).</summary>
        static string GammeOf(string article)
            => IsWing(article) && ShopCatalog.Get(article).Model != null ? ShopCatalog.Get(article).Model.Gamme : null;

        /// <summary>Exemplaire affiché pour un modèle : celui qu'on a choisi en dernier, sinon la taille M au dessin
        /// d'origine (la Niko Bio : la voile de départ, taille S).</summary>
        string PickOfWing(WingModel m)
        {
            if (_wingPick.TryGetValue(m.Key, out var id)) return id;
            return m.Key == WingRange.DefaultModel ? ShopCatalog.DefaultWing : ShopCatalog.WingId(m.Key, "M", "origine");
        }

        bool IsWornWingModel(string modelKey)
        {
            var w = _inv.Worn(ShopSlot.Wing);
            return ShopCatalog.Exists(w) && ShopCatalog.Get(w).WingKey == modelKey;
        }

        /// <summary>Exemplaire d'un modèle dans une autre taille ou un autre coloris (même modèle).</summary>
        static string Variant(WingModel m, string size, string colour) => ShopCatalog.WingId(m.Key, size, colour);

        /// <summary>Taille de la voile affichée (S, M, L).</summary>
        string CurrentSize => IsWing(_article) ? ShopCatalog.Get(_article).WingSize : "M";

        /// <summary>Coloris de la voile affichée (clé).</summary>
        string CurrentColour => IsWing(_article) ? ShopCatalog.Get(_article).Colour.Key : "origine";

        /// <summary>Taille choisie : même modèle et même coloris dans cette taille.</summary>
        void SelectSize(WingModel m, string size)
        {
            Select(Variant(m, size, CurrentColour));
            if (WingInRange(_article)) Notify(ChMickair.Sim.ShopLesson.SizeFit);   // L5 : taille « dans la plage » choisie par le joueur
        }

        /// <summary>Coloris choisi : même modèle et même taille dans ce coloris (un autre exemplaire).</summary>
        void SelectWingColour(WingModel m, string colour) => Select(Variant(m, CurrentSize, colour));

        void SelectWingModel(WingModel m) => Select(PickOfWing(m));

        /// <summary>Filtre la liste des voiles sur une marque (équivalent du sélecteur « Marque »).</summary>
        public void OpenGamme(string gamme)
        {
            _group = Group.Wing;
            _resetScroll = true;
            _fCat = gamme;
            Refresh();
        }

        /// <summary>Retire le filtre de marque (toutes les voiles).</summary>
        public void ShowGammes()
        {
            _fCat = null;
            Refresh();
        }

        // ------------------------------------------------------------------ vêtements : modèle, coloris

        /// <summary>Article affiché pour un modèle de vêtement : le coloris choisi en dernier, sinon celui qu'on porte si c'est
        /// ce modèle, sinon le premier coloris de la palette (le coloris de départ).</summary>
        string PickOfGarment(ClothingModel m)
        {
            if (_garmentPick.TryGetValue(m.Key, out var id)) return id;
            string worn = _inv.Worn(m.Slot);
            if (worn != null && worn.StartsWith(m.Key + "_", StringComparison.Ordinal)) return worn;
            return ShopCatalog.ArticlesOfModel(m.Key)[0];
        }

        /// <summary>Clé du modèle de l'article (voile, vêtement) ; vide pour un accessoire.</summary>
        static string ModelKeyOf(string article) => ShopCatalog.Exists(article) ? ShopCatalog.Get(article).ModelKey : "";

        static ShopSlot[] SlotsOf(Group g)
        {
            switch (g)
            {
                case Group.Wing: return new[] { ShopSlot.Wing };
                case Group.Harness: return new[] { ShopSlot.Harness, ShopSlot.Rescue };
                case Group.Clothes: return new[] { ShopSlot.Jacket, ShopSlot.Helmet, ShopSlot.Gloves, ShopSlot.Headwear, ShopSlot.Neck };
                case Group.Walk: return new[] { ShopSlot.Pants, ShopSlot.Shoes, ShopSlot.Softshell };
                case Group.Accessory: return new[] { ShopSlot.Accessory };
                default: return new ShopSlot[0];
            }
        }

        /// <summary>Vignette 3D de l'article (carré) à gauche de la carte ; en attente, une silhouette de repli.</summary>
        void AddThumb(Transform card, string article, float y)
        {
            var go = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(card, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = TL;
            UiKit.Move(rt, new Vector2(8f, y));
            UiKit.Resize(rt, new Vector2(ThumbSize, ThumbSize));
            var raw = go.GetComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = Color.white;
            // Rendu en file : en attendant, une silhouette de repli (jamais une case grise).
            RectTransform silhouette = null;
            var tex = GearThumbs.Request(_inv, article, _cam, t =>
            {
                if (raw == null) return;   // la carte a été reconstruite entre-temps
                raw.texture = t;
                raw.color = Color.white;
                if (silhouette != null) silhouette.gameObject.SetActive(false);
            });
            if (tex != null)
            {
                raw.texture = tex;
                return;
            }
            raw.texture = null;
            raw.color = Color.clear;
            silhouette = Silhouette(card, y);
        }

        /// <summary>Silhouette de repli d'une vignette en attente : une figure claire sur fond sombre, dans le cadre carré.</summary>
        static RectTransform Silhouette(Transform parent, float y)
        {
            var root = UiKit.Obj(parent, "Silhouette", TL, TL, new Vector2(8f, y), new Vector2(ThumbSize, ThumbSize));
            var fig = new Color(UiTheme.ToneNeutral.r, UiTheme.ToneNeutral.g, UiTheme.ToneNeutral.b, 0.45f);   // Brume, atténuée (charte)
            UiKit.Box(root, "Tete", fig, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(14f, 14f), UiKit.Circle);
            UiKit.Box(root, "Buste", fig, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(28f, 26f), UiKit.Rounded);
            return root;
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Change de groupe (onglet) ; sélectionne l'article porté dans ce groupe (ou le premier de la vente).</summary>
        public void SelectGroup(Group g)
        {
            if (g != _group) { ResetFilters(); _resetScroll = true; }
            _group = g;
            string pick = null;
            if (g == Group.Sell)
            {
                var sellable = ShopCatalog.All.FirstOrDefault(a => _inv.Owns(a.Id) && _inv.SellValue(a.Id) > 0);
                pick = sellable != null ? sellable.Id : null;
            }
            else if (g == Group.Accessory) pick = ShopCatalog.Of(ShopSlot.Accessory)[0].Id;
            else if (g == Group.Wing)
            {
                pick = IsWing(_article) ? _article : _inv.Worn(ShopSlot.Wing);
            }
            else pick = _inv.Worn(SlotsOf(g)[0]);
            if (pick == null) { Refresh(); return; }
            Select(pick);
        }

        /// <summary>Compatibilité : sélectionne la catégorie qui contient l'emplacement.</summary>
        public void SelectSlot(ShopSlot slot)
        {
            foreach (var g in Groups)
                foreach (var s in SlotsOf(g))
                    if (s == slot) { SelectGroup(g); return; }
        }

        /// <summary>Sélectionne un article (fiche, aperçu) : rien n'est acheté ni équipé.</summary>
        public void Select(string id)
        {
            if (!ShopCatalog.Exists(id)) return;
            _article = id;
            _buyConfirm = null;
            var a = ShopCatalog.Get(id);
            if (a.IsWing)
            {
                _wingPick[a.WingKey] = id;
            }
            else if (a.Garment != null) _garmentPick[a.Garment.Key] = id;
            // Chaque choix (article, coloris, modèle, taille) cadre sa zone : la vue choisie à la main ne vaut que pour
            // l'article affiché. Une voile reste sur la voile en changeant de coloris (même cadrage).
            _viewPick = null;
            var newGroup = GroupOf(a.Slot, _group);
            if (newGroup != _group) { ResetFilters(); _resetScroll = true; }
            _group = newGroup;
            _msg.text = "";
            UpdatePreview();
            Refresh();
        }

        static Group GroupOf(ShopSlot slot, Group current)
        {
            switch (slot)
            {
                case ShopSlot.Wing: return Group.Wing;
                case ShopSlot.Harness:
                case ShopSlot.Rescue: return Group.Harness;
                case ShopSlot.Jacket:
                case ShopSlot.Helmet:
                case ShopSlot.Headwear:
                case ShopSlot.Neck:
                case ShopSlot.Gloves: return Group.Clothes;
                case ShopSlot.Pants:
                case ShopSlot.Shoes:
                case ShopSlot.Softshell: return Group.Walk;
                default: return current == Group.Sell ? Group.Sell : Group.Accessory;
            }
        }

        /// <summary>Essayer : l'aperçu garde l'article sur le pilote, sans rien acheter. Arrêter : il suit à nouveau la sélection.</summary>
        public void ToggleTry()
        {
            if (_trialOn)
            {
                _trialOn = false;
                _msg.text = "";
            }
            else
            {
                _trialOn = true;
                _trialArticle = _article;
                _msg.text = Loc.Get("SHOP_TRY_NOTE");
                _msg.color = Good;
                if (ShopCatalog.Exists(_article) && ShopCatalog.Get(_article).IsWing) Notify(ChMickair.Sim.ShopLesson.TriedOn);   // L5
            }
            UpdatePreview();
            Refresh();
        }

        /// <summary>Montre dans l'aperçu l'article affiché (ou l'essai) avec le reste de la tenue portée.</summary>
        void UpdatePreview()
        {
            if (!_visible) return;
            string article = _trialOn ? _trialArticle : _article;
            _stage.Show(GearLook.PreviewLook(_inv, article), ViewOf(article));
        }

        /// <summary>Cadrage de l'aperçu : celui qu'on a choisi à la main, sinon celui de la catégorie (voile : voile avec le
        /// pilote dessous ; le reste : pilote entier).</summary>
        GearShot ViewOf(string article) => _viewPick ?? GearPreview.ZoneShotOf(ShopCatalog.SlotOf(article));

        /// <summary>Vues sous l'aperçu : Pilote entier, Tenue, Voile, Accessoires (la vue courante est en accent).</summary>
        void RebuildViews()
        {
            var cur = ViewOf(_trialOn ? _trialArticle : _article);
            for (int i = 0; i < _views.Length; i++)
            {
                if (_views[i] == null) continue;
                HikeFlyUi.SetLabel(_views[i], Loc.Get(ViewKeys[i]));
                Widgets.ToggleStyle(_views[i], ViewShots[i] == cur);
            }
            // La voile se regarde de dessus (défaut) ou de dessous, seulement pour la voile.
            _under.gameObject.SetActive(cur == GearShot.Wing);
            HikeFlyUi.SetLabel(_under, Loc.Get(_stage.Under ? "GEAR_VIEW_TOP" : "GEAR_VIEW_UNDER"));
            Widgets.ToggleStyle(_under, _stage.Under);
        }

        /// <summary>Bouton « Dessous » / « Dessus » : la voile vue de dessous ou de dessus (défaut).</summary>
        void ToggleUnder()
        {
            _stage.SetUnder(!_stage.Under);
            Refresh();
        }

        void PickView(GearShot shot)
        {
            _viewPick = shot;
            UpdatePreview();
            Refresh();
        }

        /// <summary>Achète l'article affiché (un exemplaire : une voile, un coloris de vêtement, un accessoire). Le prix
        /// dépend de ce qu'on possède déjà (un modèle se paie une fois, tailles et coloris compris).</summary>
        public void Buy()
        {
            // Voile hors PTV avec le poids du pilote : on le dit, et il faut appuyer une seconde fois pour l'acheter.
            if (IsWing(_article) && !_inv.Owns(_article) && _buyConfirm != _article && ValleyBootstrap.PtvWarning(_inv, _article) != null)
            {
                _buyConfirm = _article;
                // Jamais bloqué : avertissement fort + explication du comportement (cahier voiles, M3).
                _msg.text = Loc.F("SHOP_SIZE_BUY_WARN2", ShopCatalog.Get(_article).WingSize,
                                  ValleyBootstrap.Kg(GearLoadout.FlightMass(_inv, GameSettings.PilotKg, _article)), PtvWhy(_article));
                _msg.color = Warn;
                return;
            }
            _buyConfirm = null;
            int price = _inv.PriceOf(_article);
            var r = _inv.Buy(_article);
            if (r == Inventory.BuyResult.NoMoney)
            {
                _msg.text = Loc.F("SHOP_NO_MONEY", ChMickair.Sim.TextFormat.Coins(price - _inv.Coins, Loc.Get));
                _msg.color = Warn;
                return;
            }
            _changed();
            GearThumbs.Clear();   // le coloris ou la tenue ont changé : vignettes refaites (v19)
            _msg.text = Loc.F("SHOP_BOUGHT", GearLook.ArticleName(_article));
            _msg.color = Good;
            if (WingInRange(_article)) Notify(ChMickair.Sim.ShopLesson.Chosen);   // L5 : voile dans la plage achetée
            // Équipé, il ferait dépasser la limite du sac : on le dit tout de suite (l'achat reste fait).
            if (OverBag(_article)) _msg.text += "  " + Loc.F("SHOP_OVER_BAG", N(_inv.PackKgIfEquipped(_article), 1), (int)Inventory.MaxPackKg);
            Refresh();
        }

        /// <summary>Vrai si, équipé, cet article ferait dépasser la charge du sac (mode limité seulement).</summary>
        bool OverBag(string article)
            => _inv.Mode == InventoryMode.Backpack && _inv.PackKgIfEquipped(article) > Inventory.MaxPackKg + 0.001f;

        /// <summary>« Équiper » : porte l'article affiché (voile : à pied, voile rangée). Sélectionner ne l'équipe pas.</summary>
        public void Equip()
        {
            var a = ShopCatalog.Get(_article);
            var r = GearLoadout.Equip(_inv, _article, _canChangeWing());
            if (r == EquipResult.WingNotPacked)
            {
                _msg.text = Loc.Get("GEAR_PACK_FIRST");
                _msg.color = Warn;
                return;
            }
            if (r != EquipResult.Ok) return;
            _changed();
            GearThumbs.Clear();   // v19 : vignettes refaites avec l'équipement porté
            _msg.text = Loc.F("SHOP_EQUIPPED", GearLook.ArticleName(a.Id));
            _msg.color = Good;
            if (WingInRange(a.Id)) Notify(ChMickair.Sim.ShopLesson.Chosen);   // L5 : voile dans la plage équipée
            Refresh();
        }

        /// <summary>Vend l'article affiché (un exemplaire) : prix de revente versé tout de suite.</summary>
        public void Sell()
        {
            var a = ShopCatalog.Get(_article);
            int gain = _inv.SellValue(_article);
            var r = _inv.Sell(_article);
            if (r != Inventory.SellResult.Ok)
            {
                _msg.text = Loc.Get(r == Inventory.SellResult.Worn ? "SHOP_SELL_WORN" : "SHOP_SELL_NO");
                _msg.color = Warn;
                Refresh();
                return;
            }
            _changed();
            GearThumbs.Clear();   // v19 : vignettes refaites
            _msg.text = Loc.F("SHOP_SOLD", GearLook.ArticleName(a.Id), ChMickair.Sim.TextFormat.Coins(gain, Loc.Get));
            _msg.color = Good;
            _article = ListedFallback();
            Select(_article);
        }

        string ListedFallback()
        {
            foreach (var a in ShopCatalog.All)
                if (_inv.Owns(a.Id) && _inv.SellValue(a.Id) > 0) return a.Id;
            return ShopCatalog.DefaultWing;
        }

        /// <summary>Actions possibles sur l'article affiché : acheter (pas possédé, pas secret), équiper (possédé, pas déjà porté, pas
        /// un accessoire), vendre (possédé et rachetable) ; `worn` : porté (ou accessoire actif).</summary>
        void ActionState(out bool buy, out bool equip, out bool sell, out bool worn)
        {
            var a = ShopCatalog.Get(_article);
            bool owned = _inv.Owns(a.Id);
            buy = !owned && !a.Secret;
            equip = owned && !a.IsAccessory && _inv.Worn(a.Slot) != a.Id;
            sell = owned && _inv.SellValue(a.Id) > 0;
            worn = owned && (a.IsAccessory || _inv.Worn(a.Slot) == a.Id);
        }

        /// <summary>En-tête de la fiche (nom, norme, prix ou état) et boutons d'action : « Acheter » ou « Équiper » (pleine largeur, ou
        /// à côté de « Vendre »). Tout cela reste en haut de la fiche, TOUJOURS visible ; les détails défilent dessous.</summary>
        void UpdateActions()
        {
            var a = ShopCatalog.Get(_article);
            bool owned = _inv.Owns(a.Id);
            ActionState(out bool buy, out bool equip, out bool sell, out bool worn);

            float y = 12f, w = FicheW - 32f;
            _name.ForceMeshUpdate();
            float nameH = Mathf.Ceil(Mathf.Max(32f, _name.preferredHeight) / 8f) * 8f;
            UiKit.Place(_name.rectTransform, TL, TL, new Vector2(16f, -y), new Vector2(w, nameH));
            y += nameH + 4f;
            _spec.ForceMeshUpdate();
            float specH = Mathf.Ceil(Mathf.Max(24f, _spec.preferredHeight) / 8f) * 8f;
            UiKit.Place(_spec.rectTransform, TL, TL, new Vector2(16f, -y), new Vector2(w, specH));
            y += specH + 8f;

            // Prix (accent) ou état : une seule ligne, sous le nom.
            bool coin = buy;
            string price = buy ? ListPrice(_inv.PriceOf(a.Id)) : a.Secret && !owned ? Loc.Get("SHOP_SECRET_COLOUR")
                : worn ? (a.IsAccessory ? Loc.Get("V33L_SHOP_ACTIVE") : UiTheme.StatusLabel(ItemStatus.Equipped)) : UiTheme.StatusLabel(ItemStatus.Owned);
            _priceIcon.gameObject.SetActive(coin);
            _priceTxt.text = price;
            _priceTxt.color = buy || worn || a.Secret ? UiTheme.Accent : UiTheme.TextPrimary;
            UiKit.Place((RectTransform)_priceIcon.transform, TL, TL, new Vector2(16f, -(y + 4f)), new Vector2(24f, 24f));
            UiKit.Place(_priceTxt.rectTransform, TL, TL, new Vector2(coin ? 48f : 16f, -y), new Vector2(w - (coin ? 32f : 0f), 32f));
            y += 40f;

            // Boutons : action principale (acheter ou équiper) et vendre, sur une ligne de 48 px.
            bool main = buy || equip;
            float half = (w - 8f) / 2f;
            _buy.gameObject.SetActive(buy);
            _equip.gameObject.SetActive(equip);
            _sell.gameObject.SetActive(sell);
            if (buy) { HikeFlyUi.SetLabel(_buy, Loc.Get("SHOP_BUY_ONLY")); UiKit.Place((RectTransform)_buy.transform, TL, TL, new Vector2(16f, -y), new Vector2(w, 48f)); }
            if (equip)
            {
                HikeFlyUi.SetLabel(_equip, Loc.Get("SHOP_EQUIP"));
                UiKit.Place((RectTransform)_equip.transform, TL, TL, new Vector2(16f, -y), new Vector2(sell ? half : w, 48f));
            }
            if (sell)
            {
                HikeFlyUi.SetLabel(_sell, Loc.F("SHOP_SELL", _inv.SellValue(a.Id)));
                UiKit.Place((RectTransform)_sell.transform, TL, TL, new Vector2(equip ? 16f + half + 8f : 16f, -y), new Vector2(equip ? half : w, 48f));
            }
            if (main || sell) y += 48f + 16f;

            // Détails : le reste de la fiche, défilant ; le bas du cadre s'arrête à 12 px.
            var area = (RectTransform)_fiche.GetComponentInParent<ScrollRect>().transform;
            float h = Mathf.Max(64f, BodyH - y - 12f);
            UiKit.Place(area, TL, TL, new Vector2(16f, -y), new Vector2(FicheW - 22f, h));
            var le = area.GetComponent<LayoutElement>();
            if (le != null) { le.minHeight = h; le.preferredHeight = h; }
            // Navigation de la fiche : retour à la ligne choisie (←), de l'action principale à « Vendre » (→ ou ↓).
            var back = BackRow();
            Nav(_buy, left: back, down: sell ? _sell : null);
            Nav(_equip, left: back, right: sell ? _sell : null, down: sell ? _sell : null);
            Nav(_sell, up: equip ? (Selectable)_equip : buy ? (Selectable)_buy : null, left: equip ? (Selectable)_equip : back);
        }

        /// <summary>Ligne de l'article affiché (ou la première) : où retourne la flèche gauche depuis la fiche.</summary>
        Selectable BackRow()
        {
            string shownRow = "art:" + _article;
            var back = _cards.Find(c => c != null && c.name == shownRow);
            return back != null ? back : (_cards.Count > 0 ? _cards[0] : null);
        }

        // ------------------------------------------------------------------ fiche

        void BuildCard()
        {
            var a = ShopCatalog.Get(_article);
            bool owned = _inv.Owns(a.Id);
            string title = a.IsWing || a.Garment != null ? GearLook.ArticleName(a.Id) : Loc.Get(a.NameKey);
            UiKit.SetText(_name, title);
            UiKit.SetText(_spec, a.IsWing ? WingSpecLine(a) : Loc.Get(GearLevels.LevelKey(GearLevels.LevelOf(a))));
            _colourLine = null;
            // Gamme ouverte → sa fiche (à qui elle s'adresse, pratiques) en tête de la fiche de la voile.
            if (a.IsWing && _gamme != null && GammeOf(a.Id) == _gamme) GammeSheet(_gamme);
            Para(Loc.Get(a.DescKey), TextSize.Caption, UiTheme.TextSecondary);
            // Niveau requis (v31) et niveau du pilote ; avertissement si l'article est au-dessus (les voiles le disent à part).
            var required = GearLevels.LevelOf(a);
            var pilot = GearLevels.PilotLevel(_inv);
            Para(Loc.F("UI6_SHOP_REQUIRED", Loc.Get(GearLevels.LevelKey(required))), TextSize.Body, UiTheme.Accent);
            Para(Loc.F("GEAR_YOUR_LEVEL", Loc.Get(GearLevels.PilotKey(pilot))), TextSize.Caption, UiTheme.TextSecondary);
            if (!a.IsWing && (int)required > (int)pilot)
                Para(Loc.F("UI6_SHOP_ABOVE", Loc.Get(GearLevels.LevelKey(required))), TextSize.Caption, Warn);
            if (a.IsWing) WingChoices(a);
            else if (a.Garment != null) GarmentChoices(a);
            if (a.IsWing) WingStats(ShopCatalog.WingSpecOf(a.Id), a.Ease, a);
            if (a.IsWing) WingCharacter(a);
            if (a.IsWing) WingInfo(a);

            // Effets en clair.
            Stat("SHOP_STAT_WEIGHT", N(a.WeightKg, 2) + " kg", UiTheme.TextPrimary);
            Stat("SHOP_STAT_EFFECT", EffectText(a), UiTheme.TextPrimary);
            // Accessoire : on dit s'il se voit sur le pilote ou non.
            if (a.IsAccessory) Para(Loc.Get(HasVisual(a.Id) ? "SHOP_ACC_VISIBLE" : "SHOP_ACC_HIDDEN"), TextSize.Caption, HasVisual(a.Id) ? Good : Muted);
            if (owned)
            {
                // Revente : la somme ; un article porté ne se vend pas.
                int resale = _inv.SellValue(a.Id);
                bool worn = !a.IsAccessory && _inv.Worn(a.Slot) == a.Id;
                Stat("SHOP_STAT_RESALE", resale > 0 ? HikeFlyGame.CoinsText(resale) : worn ? Loc.Get("SHOP_WORN_UNSELLABLE") : Loc.Get("INV_NOT_SOLD"), UiTheme.TextPrimary);
                if (!a.IsAccessory && worn) Para(Loc.Get("SHOP_WORN_NOW"), TextSize.Caption, Good);
            }

            // Masse en vol avec cette voile et sa plage de PTV ; le niveau requis et l'avertissement d'achat.
            if (a.IsWing)
            {
                Para(ValleyBootstrap.MassLine(_inv, a.Id), TextSize.Caption, Muted);
                string ptv = ValleyBootstrap.PtvWarning(_inv, a.Id);
                if (ptv != null) { Para(ptv, TextSize.Caption, Warn); Para(PtvWhy(a.Id), TextSize.Caption, Warn); }
                string level = ValleyBootstrap.WingLevelWarning(_inv, a.Id);
                if (level != null) Para(level, TextSize.Caption, Warn);
            }
            if (!owned && OverBag(a.Id))
                Para(Loc.F("SHOP_OVER_BAG", N(_inv.PackKgIfEquipped(a.Id), 1), (int)Inventory.MaxPackKg), TextSize.Caption, Warn);

            // Article trop cher : ce qui manque, en pièces ; estimation en vols.
            int missing = _inv.PriceOf(a.Id) - _inv.Coins;
            if (!owned && missing > 0) Para(Loc.F("SHOP_MISSING_COINS", ChMickair.Sim.TextFormat.Coins(missing, Loc.Get)), TextSize.Caption, Warn);
            if (!owned && _inv.PriceOf(a.Id) > 0)
                Para(Loc.F("SHOP_FLIGHTS_COST", FlightCount(FlightRewardMeter.FlightsOnAverage(_inv.PriceOf(a.Id))),
                           FlightCount(FlightRewardMeter.FlightsAtBest(_inv.PriceOf(a.Id)))), TextSize.Caption, Muted);
            if (owned && _inv.SellValue(a.Id) > 0) Para(Loc.Get("SHOP_SELL_RULE"), TextSize.Caption, Muted);
            Para(Loc.F("SHOP_PURSE", HikeFlyGame.CoinsText(_inv.Coins)), TextSize.Caption, Muted);
        }

        /// <summary>Accessoires qui ont un visuel sur le pilote (les autres : anémomètre et gourde, leur effet seul compte).</summary>
        static bool HasVisual(string id) => id == "acc_glasses" || id == "acc_vario" || id == "acc_gps" || id == "acc_radio" || id == "acc_anemo" || id == "acc_flask";

        /// <summary>Prix seul sur les cartes : l'estimation en vols tient sur la fiche.</summary>
        static string ListPrice(int price) => Loc.F("SHOP_PRICE", price);

        /// <summary>Nombre de vols avec son accord (« 1 vol », « 5 vols » ; « 1 vuelo », « 5 vuelos » ; « 1 flight », « 5 flights »).</summary>
        static string FlightCount(int n) => ChMickair.Sim.TextFormat.Plural(n, Loc.Get, "SHOP_FLIGHT_ONE", "SHOP_FLIGHT_MANY");

        /// <summary>Compteur de collection : voiles et vêtements possédés sur le total du catalogue.</summary>
        string CollectionLine()
        {
            GearLoadout.CollectionCount(_inv, out int owned, out int total);   // même compte que l'Équipement
            return Loc.F("GEAR_COLLECTION", owned, total);
        }

        /// <summary>Ligne du coloris : nom, motif et « · possédé » ou « · à acheter ».</summary>
        string ColourLine(string article)
            => Loc.F("SHOP_COLOR_NAME", Loc.Get(ShopCatalog.Get(article).ColourNameKey))
               + (PatternOf(article) is var p && p != WingPattern.Classic ? " · " + Loc.Get(PatternKey(p)) : "")
               + OwnedMark(article);

        /// <summary>Motif d'un exemplaire de voile : celui du coloris, sinon celui d'origine du modèle ; classique sinon.</summary>
        static WingPattern PatternOf(string article)
        {
            var a = ShopCatalog.Get(article);
            if (a.Colour == null) return WingPattern.Classic;
            if (a.Colour.Key == "origine") return a.Model != null && a.Model.Key != WingRange.DefaultModel ? a.Model.OriginPattern : WingPattern.Classic;
            return a.Colour.Pattern;
        }

        /// <summary>Nom du motif : affiché avec le nom du coloris.</summary>
        static string PatternKey(WingPattern p)
        {
            switch (p)
            {
                case WingPattern.Chevron: return "PATTERN_CHEVRON";
                case WingPattern.Bands: return "PATTERN_BANDS";
                case WingPattern.Checker: return "PATTERN_CHECKER";
                case WingPattern.Fade: return "PATTERN_FADE";
                case WingPattern.Rainbow: return "PATTERN_RAINBOW";
                case WingPattern.Diagonal: return "PATTERN_DIAGONAL";
                default: return "PATTERN_CLASSIC";
            }
        }

        string WingSpecLine(ShopArticle a)
        {
            var spec = ShopCatalog.WingSpecOf(a.Id);
            return spec.Certification + "   ·   " + Loc.Get("SHOP_SIZE") + " " + spec.Size;
        }

        /// <summary>Voile : taille (S, M, L) et coloris du modèle. Chaque coloris est un exemplaire à part, qu'on achète.</summary>
        void WingChoices(ShopArticle a)
        {
            var m = a.Model;
            var sizes = FixedRow(_fiche, "Tailles", 8f);
            foreach (var size in WingRange.Sizes)
            {
                string s = size;
                var b = Widgets.Button(sizes, s, Role.Normal, TL, TL, Vector2.zero, new Vector2(70f, 34f), () => SelectSize(m, s), TextSize.Body);
                Widgets.ToggleStyle(b, s == a.WingSize);
                Size(b.gameObject, 70f, 34f);
            }
            // Ce que change la taille et la taille qui convient au pilote (poids réglé).
            Para(Loc.Get("SHOP_SIZE_EXPLAIN"), TextSize.Caption, Muted);
            var fit = WingFit.Advise(_inv, m.Key, GameSettings.PilotKg);
            string fitLine = Loc.F("SHOP_SIZE_FOR_YOU", ValleyBootstrap.Kg(fit.TotalKg), fit.Size);
            if (!fit.Inside) fitLine += " · " + Loc.Get("SHOP_SIZE_NEAREST");
            else if (fit.Size == a.WingSize) fitLine += " · " + Loc.Get("SHOP_SIZE_FIT_OK");
            Para(fitLine, TextSize.Caption, fit.Size == a.WingSize ? Good : UiTheme.Accent);
            // Statut de chaque taille avec le poids du pilote : dans la plage, en bord de plage (± 5 kg), hors plage.
            Para(Loc.F("SHOP_FIT_HEAD", ValleyBootstrap.Kg(fit.TotalKg)), TextSize.Caption, UiTheme.Accent);
            foreach (var size in WingRange.Sizes)
            {
                var sp = m.Spec(size);
                float total = GearLoadout.FlightMass(_inv, GameSettings.PilotKg, ShopCatalog.WingId(m.Key, size, "origine"));
                var st = WingAdvice.Fit(total, sp);
                Para(Loc.F("SHOP_FIT_LINE", size, (int)sp.PtvMin, (int)sp.PtvMax, Loc.Get(WingAdvice.FitKey(st))), TextSize.Caption,
                     st == FitStatus.Inside ? Good : st == FitStatus.Edge ? UiTheme.Accent : Warn);
            }
            Para(Loc.Get("SHOP_COLORS"), TextSize.Body, UiTheme.Accent);
            WingSwatches(m, m.Unique, a.Colour.Key);
            WingSwatches(m, WingRange.Common.Concat(WingRange.SecretColours), a.Colour.Key);   // l'arc-en-ciel secret en dernier
            _colourLine = Para(ColourLine(a.Id), TextSize.Caption, Muted);
            Para(Loc.Get("SHOP_WING_COLOUR_NOTE"), TextSize.Caption, Muted);
            // Coloris de code secret : jamais à vendre, la mention remplace le prix.
            if (a.Secret) Para(Loc.Get("SHOP_SECRET_COLOUR"), TextSize.Caption, UiTheme.Accent);
        }

        /// <summary>Vêtement : les coloris du modèle (un article chacun, à acheter séparément).</summary>
        void GarmentChoices(ShopArticle a)
        {
            var m = a.Garment;
            Para(Loc.Get("SHOP_COLORS"), TextSize.Body, UiTheme.Accent);
            var row = FixedRow(_fiche, "Coloris", 8f);
            foreach (var id in ShopCatalog.ArticlesOfModel(m.Key))
            {
                string article = id;
                var sw = UiKit.Swatch(row, GearLook.ColorOf(id), id == _article, () => Select(article), TL, TL, Vector2.zero, new Vector2(36f, 36f));
                Size(sw.gameObject, 36f, 36f);
                MarkSwatch(sw, article);
            }
            _colourLine = Para(ColourLine(a.Id), TextSize.Caption, Muted);
            int owned = ShopCatalog.ArticlesOfModel(m.Key).Count(x => _inv.Owns(x));
            Para(Loc.F("SHOP_OWNED_COUNT", owned, m.Colours.Length), TextSize.Caption, Muted);
        }

        /// <summary>Motif d'un coloris sur sa pastille : un dessin en petit, dans la couleur d'accent.</summary>
        static void MarkPattern(Button sw, WingPattern pattern, System.Numerics.Vector3 accent, int rep)
        {
            var col = GearLook.ToColor(accent);
            var parent = sw.transform;
            switch (pattern)
            {
                case WingPattern.Bands:
                    for (int i = 0; i < 2; i++)
                        UiKit.Box(parent, "Motif", col, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 9f + i * 12f), new Vector2(24f, 4f));
                    break;
                case WingPattern.Chevron:
                    UiKit.Box(parent, "Motif", col, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-6f, 0f), new Vector2(18f, 4f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 35f);
                    UiKit.Box(parent, "Motif", col, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, 0f), new Vector2(18f, 4f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, -35f);
                    break;
                case WingPattern.Checker:
                    for (int i = 0; i < 2; i++)
                        for (int j = 0; j < 2; j++)
                            if ((i + j) % 2 == 0)
                                UiKit.Box(parent, "Motif", col, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(8f + i * 10f, 8f + j * 10f), new Vector2(10f, 10f));
                    break;
                case WingPattern.Diagonal:
                    UiKit.Box(parent, "Motif", col, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 4f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    break;
                case WingPattern.Fade:
                    UiKit.Box(parent, "Motif", new Color(col.r, col.g, col.b, 0.85f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(36f, 16f));
                    break;
                case WingPattern.Rainbow:   // quatre bandes multicolores (code secret)
                    for (int i = 0; i < 4; i++)
                        UiKit.Box(parent, "Motif", ChMickair.Game.Glider.WingMeshBuilder.RainbowBand(i * 0.22f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 6f + i * 7f), new Vector2(28f, 4f));
                    break;
            }
        }

        /// <summary>« · possédé » ou « · à acheter » après le nom du coloris.</summary>
        string OwnedMark(string article) => " · " + (_inv.Owns(article) ? Loc.Get("SHOP_OWNED") : Loc.Get("SHOP_NOT_OWNED"));

        /// <summary>Une rangée de coloris de voile (le coloris affiché est encadré par son choix).</summary>
        void WingSwatches(WingModel m, IEnumerable<WingColour> colours, string current)
        {
            var row = FixedRow(_fiche, "Coloris", 8f);
            foreach (var c in colours)
            {
                string key = c.Key;
                var sw = UiKit.Swatch(row, GearLook.ToColor(c.Main), key == current, () => SelectWingColour(m, key), TL, TL, Vector2.zero, new Vector2(36f, 36f));
                Size(sw.gameObject, 36f, 36f);
                // Motif de la voile sur sa pastille : le coloris « origine » a le dessin propre de son modèle.
                if (key == "origine" && m.Key != WingRange.DefaultModel)
                    MarkPattern(sw, m.OriginPattern, m.OriginAccent, m.OriginRep);
                else if (c.Pattern != WingPattern.Classic)
                    MarkPattern(sw, c.Pattern, c.Accent, c.Rep);
                MarkSwatch(sw, ShopCatalog.WingId(m.Key, CurrentSize, key));
            }
        }

        /// <summary>Pastille de coloris : une marque en coin si l'exemplaire est possédé ; au survol ou au focus, son nom
        /// (et « possédé » ou « à acheter ») remplace la ligne du coloris affiché.</summary>
        void MarkSwatch(Button sw, string article)
        {
            if (_inv.Owns(article))
                UiKit.Box(sw.transform, "Possede", UiTheme.Accent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-3f, -3f),
                          new Vector2(9f, 9f), UiKit.Pixel);
            var hover = sw.gameObject.AddComponent<SwatchHover>();
            hover.Changed = on =>
            {
                if (_colourLine != null) _colourLine.text = ColourLine(on ? article : _article);
                if (sw == null) return;
                sw.transform.localScale = Vector3.one;
            };
        }

        /// <summary>Effet en clair d'un article : une sellette dit ses effets de vol (traînée, finesse, bascule, roulis,
        /// protection) ; les autres articles gardent l'effet de la liste (EffectKey).</summary>
        public static string EffectText(ShopArticle a)
        {
            if (a.Slot == ShopSlot.Harness && a.Garment != null)
            {
                var fx = GearLevels.HarnessEffects(HarnessSpec.ForModel(a.ModelKey), Loc.Get, SignedNum);
                return fx.Count == 0 ? Loc.Get("SHOP_EFFECT_NONE") : string.Join(" · ", fx.ToArray());
            }
            return Loc.Get(EffectKey(a.Effect));
        }

        /// <summary>Nombre signé, à la langue de l'interface : « +0,3 » ou « −7 ».</summary>
        static string SignedNum(float v, int digits) => (v < 0 ? "−" : "+") + N(Math.Abs(v), digits);

        static string EffectKey(ArticleEffect e)
        {
            switch (e)
            {
                case ArticleEffect.Cocoon: return "SHOP_EFFECT_COCOON";
                case ArticleEffect.Hiking: return "SHOP_EFFECT_HIKING";
                case ArticleEffect.Flask: return "SHOP_EFFECT_FLASK";
                case ArticleEffect.Anemometer: return "SHOP_EFFECT_ANEMO";
                case ArticleEffect.Vario: return "SHOP_EFFECT_VARIO";
                case ArticleEffect.Sunglasses: return "SHOP_EFFECT_GLASSES";
                case ArticleEffect.Radio: return "SHOP_EFFECT_RADIO";
                case ArticleEffect.Gps: return "SHOP_EFFECT_GPS";
                case ArticleEffect.Rescue: return "SHOP_EFFECT_RESCUE";
                case ArticleEffect.Compass: return "SHOP_EFFECT_COMPASS";
                case ArticleEffect.LightPack: return "SHOP_EFFECT_PACK";
                default: return "SHOP_EFFECT_NONE";
            }
        }

        void WingStats(WingSpec s, int ease, ShopArticle a)
        {
            // Polaire MESURÉE au banc pour cette taille (WingStall : 1 000 m ISA, PTV 85 kg), pas la cible de la fiche.
            var polar = WingStall.Polar(s);
            Stat("SHOP_STAT_CERT", s.Certification, UiTheme.TextPrimary);
            Stat("SHOP_STAT_AREA", N(s.FlatArea, 1) + " m²  (" + N(s.ProjectedArea, 1) + " m² projetés)", UiTheme.TextPrimary);
            Stat("SHOP_STAT_LOADING", N(s.PtvMid() / s.FlatArea, 1) + " kg/m²", UiTheme.TextPrimary);
            Stat("SHOP_STAT_SPAN", N(s.FlatSpan, 1) + " m  (" + N(s.ProjectedSpan, 1) + " m projetée)", UiTheme.TextPrimary);
            Stat("SHOP_STAT_AR", N(s.FlatAspectRatio(), 1), UiTheme.TextPrimary);
            Stat("SHOP_STAT_PTV", ((int)s.PtvMin) + " – " + ((int)s.PtvMax) + " kg", UiTheme.TextPrimary);
            Stat("SHOP_STAT_TRIM", ChMickair.Game.UI.GameSettings.SpeedText(polar.TrimKmh / 3.6f), UiTheme.TextPrimary);
            Stat("SHOP_STAT_TOP", ChMickair.Game.UI.GameSettings.SpeedText(polar.TopKmh / 3.6f), UiTheme.TextPrimary);
            Stat("SHOP_STAT_GLIDE", N(polar.BestGlide, 1), UiTheme.TextPrimary);
            Stat("SHOP_STAT_SINK", N(polar.MinSink, 2) + " m/s", UiTheme.TextPrimary);
            Stat("SHOP_STAT_STALL", Loc.F("SHOP_STALL_VALUE", (int)polar.StallCm, (int)Math.Round(WingStall.StallFraction(s) * 100f)), UiTheme.TextPrimary);
            Stat("SHOP_STAT_KEYCAP", Loc.F("SHOP_KEYCAP_VALUE", (int)Math.Round(WingStall.KeyCapCm(s))), UiTheme.TextPrimary);
            Stat("SHOP_STAT_EASE", new string('●', ease) + new string('○', 5 - ease), UiTheme.TextPrimary);
            Stat("SHOP_STAT_WIND", Loc.F("SHOP_WIND_RANGE", ChMickair.Game.UI.GameSettings.SpeedText(a.WindMinKmh / 3.6f), ChMickair.Game.UI.GameSettings.SpeedText(a.WindMaxKmh / 3.6f)), UiTheme.TextPrimary);
        }

        /// <summary>Caractère de la voile (trois lignes selon sa famille), effet de la taille choisie et avertissements durables
        /// (parakites, EN-D, hors EN) : cahier voiles, M3.</summary>
        void WingCharacter(ShopArticle a)
        {
            var m = a.Model;
            if (m == null) return;
            foreach (var key in WingAdvice.DurableWarnings(m)) Para(Loc.Get(key), TextSize.Caption, Warn);
            var fam = WingAdvice.FamilyOf(m);
            Para(Loc.Get("SHOP_CHAR_HEAD"), TextSize.Caption, UiTheme.Accent);
            for (int line = 1; line <= 3; line++)
                Para(Loc.Get(WingAdvice.CharacterKey(fam, line)), TextSize.Caption, UiTheme.TextSecondary);
            Para(Loc.Get("SHOP_SIZE_EFFECT_HEAD"), TextSize.Caption, UiTheme.Accent);
            if (a.WingSize == "M") { Para(Loc.Get("SHOP_SIZE_EFFECT_REF"), TextSize.Caption, UiTheme.TextSecondary); return; }
            var e = WingAdvice.EffectOfSize(m, a.WingSize);
            Para(Loc.F(a.WingSize == "S" ? "SHOP_SIZE_EFFECT_S" : "SHOP_SIZE_EFFECT_L", Signed(e.LoadingPct, 0), SignedSpeed(e.TrimDeltaKmh),
                       Signed(e.StallDeltaCm, 0), (int)e.StallCm), TextSize.Caption, UiTheme.TextSecondary);
        }

        /// <summary>Nombre signé (« +8 », « −2,3 »), à la langue de l'interface.</summary>
        static string Signed(float v, int decimals)
        {
            string s = v.ToString(decimals == 0 ? "F0" : "F1", System.Globalization.CultureInfo.InvariantCulture);
            if (decimals == 0 && s == "-0") s = "0";
            if (v > 0f) s = "+" + s;
            return Loc.Code == "en" ? s : s.Replace('.', ',');
        }

        /// <summary>Écart de vitesse signé dans l'unité des Réglages (« +1,8 km/h » ou « +0,5 m/s »).</summary>
        static string SignedSpeed(float deltaKmh)
            => (deltaKmh < 0f ? "-" : "+") + ChMickair.Game.UI.GameSettings.SpeedText(Math.Abs(deltaKmh) / 3.6f, 1);

        /// <summary>Pourquoi la taille ne convient pas au poids, en clair (sous-chargée : lente et molle ; surchargée : rapide, décroche tôt).</summary>
        string PtvWhy(string article)
        {
            var spec = ShopCatalog.WingSpecOf(article);
            var state = GearLoadout.PtvCheck(GearLoadout.FlightMass(_inv, GameSettings.PilotKg, article), spec);
            return state == PtvState.Under ? Loc.Get("SHOP_PTV_WHY_UNDER") : state == PtvState.Over ? Loc.Get("SHOP_PTV_WHY_OVER") : "";
        }

        /// <summary>Fiche de gamme : à qui elle s'adresse et ses pratiques.</summary>
        void GammeSheet(string gamme)
        {
            string code = GammeCodeOf(gamme);
            Para(Loc.Get("SHOP_GAMME_OPEN") + " " + gamme, TextSize.Body, UiTheme.Accent);
            Para(Loc.Get("SHOP_INFO_GAMME_FOR"), TextSize.Caption, UiTheme.Accent);
            Para(Loc.Get("SHOP_GAMME_" + code + "_FOR"), TextSize.Caption, UiTheme.TextSecondary);
            Para(Loc.Get("SHOP_INFO_GAMME_PRACT"), TextSize.Caption, UiTheme.Accent);
            Para(Loc.Get("SHOP_GAMME_" + code + "_PRACT"), TextSize.Caption, UiTheme.TextSecondary);
            Para(Loc.Get("SHOP_INFO_MODEL"), TextSize.Caption, UiTheme.Accent);
        }

        /// <summary>Fiche du modèle : classe EN expliquée, niveau conseillé, pratiques, points forts et limites.</summary>
        void WingInfo(ShopArticle a)
        {
            string key = a.ModelKey.ToUpperInvariant();
            string cert = ShopCatalog.WingSpecOf(a.Id).Certification;
            Para(Loc.Get("SHOP_INFO_CLASS") + " " + cert, TextSize.Caption, UiTheme.Accent);
            Para(Loc.Get(ClassKey(cert)), TextSize.Caption, UiTheme.TextSecondary);
            Para(Loc.Get("SHOP_INFO_LEVEL"), TextSize.Caption, UiTheme.Accent);
            Para(Loc.Get("SHOP_WI_" + key + "_LEVEL"), TextSize.Caption, UiTheme.TextSecondary);
            Para(Loc.Get("SHOP_INFO_PRACT"), TextSize.Caption, UiTheme.Accent);
            Para(Loc.Get("SHOP_WI_" + key + "_PRACT"), TextSize.Caption, UiTheme.TextSecondary);
            Para(Loc.Get("SHOP_INFO_PLUS"), TextSize.Caption, Good);
            Para(Loc.Get("SHOP_WI_" + key + "_PLUS"), TextSize.Caption, UiTheme.TextSecondary);
            Para(Loc.Get("SHOP_INFO_LIMIT"), TextSize.Caption, Warn);
            Para(Loc.Get("SHOP_WI_" + key + "_LIMIT"), TextSize.Caption, UiTheme.TextSecondary);
        }

        /// <summary>Clé de texte d'une classe EN ; hors norme et non homologuée à part.</summary>
        static string ClassKey(string certification)
        {
            switch (certification)
            {
                case "EN-A": return "SHOP_CLASS_EN_A";
                case "EN-B": return "SHOP_CLASS_EN_B";
                case "EN-C": return "SHOP_CLASS_EN_C";
                case "EN-D": return "SHOP_CLASS_EN_D";
                case "Hors EN": return "SHOP_CLASS_HORS_EN";
                default: return "SHOP_CLASS_NON_HOM";
            }
        }

        /// <summary>Code de gamme dans les textes (« NIKO », « PIEJ », « NANARD », « CHMICK »).</summary>
        static string GammeCodeOf(string gamme) => gamme == "Ch'Mick" ? "CHMICK" : gamme.ToUpperInvariant();

        /// <summary>Paragraphe de la fiche (défilant), à la taille du thème ; renvoie le texte pour une mise à jour.</summary>
        TextMeshProUGUI Para(string text, TextSize size, Color color)
        {
            var t = HikeFlyUi.Paragraph(_fiche, text ?? "", UiTheme.Size(size), color);
            return t;
        }

        /// <summary>Ligne de caractéristique : libellé (gauche, atténué) et valeur (droite), chacun sur la largeur de la fiche.</summary>
        void Stat(string labelKey, string value, Color color)
        {
            var line = FixedRow(_fiche, "Caracteristique", 10f);
            var l = UiKit.Paragraph(line, "Libelle", UiTheme.Size(TextSize.Caption), Muted, TL, TL, Vector2.zero, 150f);
            UiKit.SetText(l, Loc.Get(labelKey));
            var le = l.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 128f;
            le.minWidth = 128f;
            var v = UiKit.Paragraph(line, "Valeur", UiTheme.Size(TextSize.Caption), color, TL, TL, Vector2.zero, 200f);
            UiKit.SetText(v, value);
            v.alignment = TextAlignmentOptions.TopRight;
            v.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        // ------------------------------------------------------------------ outils

        /// <summary>Cadre sombre du kit (fond du panneau et filet fin) ; renvoie son conteneur (taille fixe, position donnée).</summary>
        static RectTransform Frame(Transform parent, string name, Vector2 size, Vector2 pos)
        {
            var container = UiKit.Obj(parent, name, TL, TL, pos, size);
            var edge = UiKit.Box(container, name + " filet", UiTheme.PanelEdge, TL, TL, new Vector2(-1f, 1f), size + new Vector2(2f, 2f));
            edge.rectTransform.sizeDelta = size + new Vector2(2f, 2f);   // exact (sans recalage sur la grille de 8 px)
            edge.rectTransform.anchoredPosition = new Vector2(-1f, 1f);
            var fond = UiKit.Box(container, name + " fond", UiTheme.Panel, TL, TL, Vector2.zero, size);
            UiKit.Stretch(fond.rectTransform);
            return container;
        }

        /// <summary>Rangée horizontale dont les enfants gardent leur largeur (pas d'élargissement égal).</summary>
        static RectTransform FixedRow(Transform parent, string name, float spacing)
        {
            var row = HikeFlyUi.Row(parent, name, spacing);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            return row;
        }

        /// <summary>Taille fixe d'un élément de mise en page (largeur, puis hauteur ; 0 = laisser la mise en page décider).</summary>
        static void Size(GameObject go, float w, float h)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            if (w > 0f) { le.minWidth = w; le.preferredWidth = w; }
            if (h > 0f) { le.minHeight = h; le.preferredHeight = h; }
        }

        /// <summary>Nombre à la langue de l'interface (virgule en français et en espagnol).</summary>
        static string N(float v, int digits)
        {
            string s = v.ToString("F" + digits, CultureInfo.InvariantCulture);
            return Loc.Code == "en" ? s : s.Replace('.', ',');
        }
    }
}

namespace ChMickair.Game.Shop
{
    /// <summary>Touches de la boutique (retour client du 14/12/2026) : Tab et Maj + Tab changent de zone (filtres, liste, aperçu,
    /// fiche), Début, Fin, Page précédente et suivante parcourent la liste. Les flèches, Entrée et Échap restent ceux de l'interface.</summary>
    public sealed class ShopKeys : MonoBehaviour
    {
        [System.NonSerialized] public ShopWindow Owner;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || Owner == null || UiKit.TextEntry) return;
            if (kb.tabKey.wasPressedThisFrame) Owner.CycleZone(kb.shiftKey.isPressed ? -1 : 1);
            if (kb.homeKey.wasPressedThisFrame) Owner.JumpInList(-1, true);
            if (kb.endKey.wasPressedThisFrame) Owner.JumpInList(1, true);
            if (kb.pageUpKey.wasPressedThisFrame) Owner.JumpInList(-6, false);
            if (kb.pageDownKey.wasPressedThisFrame) Owner.JumpInList(6, false);
        }
    }

    /// <summary>Focus d'une carte de la grille : son fond passe en doré (UiTheme.Focus) et revient à sa couleur de repos.</summary>
    public sealed class CardFocus : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        public Image Bg;
        public Color Idle;

        public void OnSelect(BaseEventData e) { if (Bg != null) Bg.color = UiTheme.Focus; }
        public void OnDeselect(BaseEventData e) { if (Bg != null) Bg.color = Idle; }
    }

    /// <summary>Survol ou focus d'une pastille de coloris : prévient la fenêtre (Changed(true) à l'entrée, false à la sortie).</summary>
    public sealed class SwatchHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public Action<bool> Changed;

        public void OnPointerEnter(PointerEventData e) => Changed?.Invoke(true);
        public void OnPointerExit(PointerEventData e) => Changed?.Invoke(false);
        public void OnSelect(BaseEventData e) => Changed?.Invoke(true);
        public void OnDeselect(BaseEventData e) => Changed?.Invoke(false);
    }
}
