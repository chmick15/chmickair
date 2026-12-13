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
using UnityEngine.UI;

// La boutique de vol libre (fenêtre modale), v31 : style du kit « sombre épuré » (lot 6 de docs/fr/ui-guide.md).
// Trois zones : en haut, des onglets à icône (voiles, sellettes, vêtements, marche, accessoires, vente) ; à gauche, la
// grille de cartes (vignette, nom, niveau en badge, prix avec pièce ou « Possédé ») ; à droite, la fiche de l'article choisi
// (effets en clair, niveau requis et avertissement, défilante) avec, en bas, « Acheter », « Équiper » et « Vendre » toujours
// visibles. Au milieu, l'aperçu 3D (GearPreview : glisser, molette) montre l'article SÉLECTIONNÉ, sans rien acheter ni équiper ;
// « Essayer » le garde à l'écran pendant qu'on parcourt la grille. Voiles : gamme puis modèle ; la taille et le coloris se
// choisissent dans la fiche. Vêtements : une carte par MODÈLE, les coloris dans la fiche (chacun s'achète à part).
// Achat, équipement (« Équiper », explicite), vente : souris, clavier (flèches, Entrée) ou manette. Changer de voile se fait à
// pied, voile rangée (ValleyBootstrap.CanChangeWing) ; le reste est immédiat.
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

        // Repère : pixels de référence (1600 × 900). Fenêtre 1300 × 640 : tient en 1280 × 720 (échelle 0,8).
        const float PanelW = 1304f, PanelH = 640f, Pad = 16f, Gap = 16f;
        const float TabsY = -120f, TabsH = 44f, BodyTop = 180f, BodyH = 384f;   // titre 16 ; phrase 8 sous le titre ; onglets 16 sous la phrase ; corps 16 sous les onglets, 16 au-dessus du pied
        const float GridW = 560f, PreviewW = 280f, FicheW = 392f;
        const float CardW = 240f, CardH = 112f, CardGap = 16f, ThumbSize = 80f;   // V33-LISIBILITE : 240 (la barre de défilement chevauchait la carte de droite)
        const float PreviewH = 210f;

        /// <summary>Fond d'une carte de la grille (opaque, sombre) ; choisie : TabOn ; focus : doré.</summary>
        static readonly Color CardIdle = new Color(0.12f, 0.15f, 0.17f, 1f);
        static readonly Color Good = UiTheme.ToneSuccess;
        static readonly Color Warn = UiTheme.ToneAlert;
        static readonly Color Muted = UiTheme.TextMuted;
        static readonly Vector2 TL = new Vector2(0f, 1f);
        static readonly Vector2 TR = new Vector2(1f, 1f);

        readonly Inventory _inv;
        readonly Func<bool> _canChangeWing;
        readonly Action _changed;
        readonly Camera _cam;
        readonly RectTransform _dim, _panel, _tabs, _grid, _fiche, _ficheC, _gridHeadRt;
        readonly TextMeshProUGUI _title, _greet, _msg, _gridHead, _name, _spec, _hint;
        TextMeshProUGUI _colourLine;
        readonly Button _close, _try, _buy, _equip, _sell, _under;
        readonly Button[] _views = new Button[4];
        readonly GearPreview _stage;
        readonly List<Button> _cards = new List<Button>();
        Group _group = Group.Wing;
        string _article = ShopCatalog.DefaultWing;
        /// <summary>Gamme ouverte dans la liste des voiles (null : la liste des gammes).</summary>
        string _gamme;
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

        /// <summary>Retrait du texte d'une carte, à droite de la vignette.</summary>
        const float CardTextX = 104f;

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
            Frame(_panel, "Fond boutique fenetre", new Vector2(PanelW, PanelH), Vector2.zero);

            _title = Widgets.Text(_panel, "Titre", "", TextSize.Heading, TL, TL, new Vector2(Pad, -16f), new Vector2(PanelW - 2f * Pad, 32f));
            _greet = Widgets.Paragraph(_panel, "Accueil du vendeur", TextSize.Caption, TL, TL, new Vector2(Pad, -56f), PanelW - 2f * Pad, UiTheme.TextSecondary);

            _tabs = HikeFlyUi.Row(_panel, "Onglets", 6f);
            _tabs.anchorMin = _tabs.anchorMax = _tabs.pivot = TL;
            UiKit.Move(_tabs, new Vector2(Pad, TabsY));
            UiKit.Resize(_tabs, new Vector2(PanelW - 2f * Pad, TabsH));
            _tabs.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;

            // Zone 1 : la grille de cartes (gauche).
            var gridC = Frame(_panel, "Grille", new Vector2(GridW, BodyH), new Vector2(Pad, -BodyTop));
            _gridHeadRt = Widgets.Text(gridC, "Compteur", "", TextSize.Caption, TL, TL, new Vector2(12f, -10f), new Vector2(GridW - 24f, 22f),
                                       TextAlignmentOptions.MidlineLeft, UiTheme.TextSecondary).rectTransform;
            _gridHead = _gridHeadRt.GetComponent<TextMeshProUGUI>();
            _grid = HikeFlyUi.ScrollArea(gridC, "Articles", GridW - 2f * Pad, BodyH - 56f, 10f);
            ((RectTransform)_grid.GetComponentInParent<ScrollRect>().transform).anchoredPosition = new Vector2(Pad, -40f);

            // Zone 2 : l'aperçu 3D et ses vues (au milieu).
            var previewC = Frame(_panel, "Apercu", new Vector2(PreviewW, BodyH), new Vector2(Pad + GridW + Gap, -BodyTop));
            var raw = GearPreviewInput.Create(previewC, _stage);
            UiKit.Place(raw.rectTransform, TL, TL, new Vector2(0f, -4f), new Vector2(PreviewW, PreviewH));
            for (int i = 0; i < ViewKeys.Length; i++)
            {
                int idx = i;
                _views[i] = Widgets.Button(previewC, "", Role.Normal, TL, TL, new Vector2((i % 2) * (PreviewW / 2f + 4f), -(PreviewH + 12f + (i / 2) * 36f)),
                                           new Vector2(PreviewW / 2f - 4f, 30f), () => PickView(ViewShots[idx]), TextSize.Caption);
            }
            _under = Widgets.Button(previewC, "", Role.Normal, TL, TL, new Vector2(0f, -(PreviewH + 12f + 72f)), new Vector2(PreviewW, 30f), ToggleUnder, TextSize.Caption);
            _try = Widgets.Button(previewC, "", Role.Normal, TL, TL, new Vector2(0f, -(PreviewH + 12f + 110f)), new Vector2(PreviewW, 40f), ToggleTry, TextSize.Body);
            _hint = Widgets.Paragraph(previewC, "Commandes de l'aperçu", TextSize.Caption, TL, TL, new Vector2(0f, -(PreviewH + 12f + 162f)),
                                      PreviewW, Muted);

            // Zone 3 : la fiche de l'article (droite) ; le texte défile, les actions restent en bas.
            _ficheC = Frame(_panel, "Fiche", new Vector2(FicheW, BodyH), new Vector2(Pad + GridW + Gap + PreviewW + Gap, -BodyTop));
            _name = Widgets.Paragraph(_ficheC, "Nom de l'article", TextSize.Heading, TL, TL, new Vector2(16f, -16f), FicheW - 32f, UiTheme.Accent);
            _spec = Widgets.Paragraph(_ficheC, "Norme", TextSize.Caption, TL, TL, new Vector2(16f, -64f), FicheW - 32f, UiTheme.TextSecondary);
            _fiche = HikeFlyUi.ScrollArea(_ficheC, "Fiche contenu", FicheW - 22f, BodyH - 96f - 112f, 8f);   // zone 360 + barre 10 : sur la grille
            ((RectTransform)_fiche.GetComponentInParent<ScrollRect>().transform).anchoredPosition = new Vector2(16f, -96f);
            _buy = Widgets.Button(_ficheC, "", Role.Primary, TL, TL, new Vector2(16f, -(BodyH - 104f)), new Vector2(176f, 40f), Buy, TextSize.Body);
            _equip = Widgets.Button(_ficheC, "", Role.Primary, TL, TL, new Vector2(200f, -(BodyH - 104f)), new Vector2(176f, 40f), Equip, TextSize.Body);
            _sell = Widgets.Button(_ficheC, "", Role.Normal, TL, TL, new Vector2(16f, -(BodyH - 52f)), new Vector2(FicheW - 32f, 40f), Sell, TextSize.Body);

            // Pied : message à gauche, « Fermer » à droite.
            _msg = Widgets.Text(_panel, "Message", "", TextSize.Body, TL, TL, new Vector2(Pad, -(PanelH - 60f)), new Vector2(PanelW - 2f * Pad - 240f, 52f),
                                TextAlignmentOptions.MidlineLeft, Warn);
            _close = Widgets.Button(_panel, "", Role.Normal, TR, TR, new Vector2(-Pad, -(PanelH - 60f)), new Vector2(220f, 44f), close, TextSize.Body);

            SetVisible(false);
        }

        public bool Visible => _visible;
        public Group CurrentGroup => _group;
        public string CurrentArticle => _article;

        /// <summary>Ouvre la boutique avec la phrase d'accueil du vendeur (clé de texte).</summary>
        public void Open(string greetingKey)
        {
            _greetKey = greetingKey;
            _msg.text = "";
            if (!ShopCatalog.Exists(_article)) _article = ShopCatalog.DefaultWing;
            Select(_article);
            SetVisible(true);
            UiKit.SnapTree(_panel);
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
            _title.text = Loc.Get("SHOP_TITLE") + "   ·   " + HikeFlyGame.CoinsText(_inv.Coins);
            _greet.text = Loc.Get(_greetKey);
            HikeFlyUi.SetLabel(_close, Loc.Get("SHOP_CLOSE"));
            HikeFlyUi.SetLabel(_try, Loc.Get(_trialOn ? "SHOP_TRY_STOP" : "SHOP_TRY"));
            _hint.text = Loc.Get("PREVIEW_HINT") + (_stage.WingSpan > 0f ? "\n" + Loc.F("GEAR_SPAN", N(_stage.WingSpan, 1)) : "");

            BuildTabs();
            _gridHead.text = CollectionLine();
            HikeFlyUi.Clear(_grid);
            _cards.Clear();
            if (_group == Group.Wing) WingCards();
            else ArticleCards();
            LinkGrid();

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
                t.margin = new Vector4(34f, 0f, 6f, 0f);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                var icon = Widgets.Icon(b.transform, GroupIcons[i], UiTheme.TextPrimary, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(22f, 22f));
                Widgets.FollowFocus(b, icon);
                tabButtons.Add(b);
            }
            // Largeur par texte (mesurée), puis mise à l'échelle pour tenir dans la rangée.
            var widths = new float[tabButtons.Count];
            float total = 0f;
            for (int i = 0; i < tabButtons.Count; i++)
            {
                var t = tabButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                widths[i] = Mathf.Ceil(t.GetPreferredValues(t.text).x) + 34f + 26f;
                total += widths[i];
            }
            float room = PanelW - 2f * Pad - 6f * (tabButtons.Count - 1);
            float k = total > room ? room / total : 1f;
            for (int i = 0; i < tabButtons.Count; i++)
                Size(tabButtons[i].gameObject, widths[i] * k, TabsH);
        }

        // ------------------------------------------------------------------ grille de cartes

        /// <summary>Voiles, niveau 1 : les gammes ; niveau 2 : les modèles de la gamme ouverte, avec retour aux gammes.</summary>
        void WingCards()
        {
            if (_gamme == null)
            {
                foreach (var g in Gammes())
                {
                    string gamme = g;
                    int total = 0, owned = 0;
                    foreach (var m in WingRange.Models)
                    {
                        if (m.Gamme != gamme) continue;
                        total++;
                        if (_inv.OwnsModel(m.Key)) owned++;
                    }
                    AddGammeCard(gamme, Loc.F("SHOP_GAMME_COUNT", total, owned), () => OpenGamme(gamme));
                }
                return;
            }
            AddGammeCard(Loc.Get("SHOP_GAMME_BACK") + " · " + _gamme, Loc.Get("SHOP_GAMME_OPEN") + " " + _gamme, () => { _gamme = null; Refresh(); }, true);
            foreach (var m in WingRange.Models)
            {
                if (m.Gamme != _gamme) continue;
                string id = PickOfWing(m);
                var a = ShopCatalog.Get(id);
                bool selected = IsWing(_article) && ModelKeyOf(_article) == m.Key;   // le modèle de l'article affiché (et non un test toujours vrai)
                // V33-LISIBILITE : état de la carte = pastille (équipé, possédé, trop cher) ; sinon le prix.
                bool ownsWing = _inv.OwnsModel(m.Key);
                var wst = IsWornWingModel(m.Key) ? ItemStatus.Equipped : ownsWing ? ItemStatus.Owned : m.Price > _inv.Coins ? ItemStatus.Locked : (ItemStatus?)null;
                string state = wst == ItemStatus.Locked ? Loc.F("V33L_SHOP_MISSING", m.Price - _inv.Coins) : wst.HasValue ? UiTheme.StatusLabel(wst.Value) : ListPrice(m.Price);
                AddCard(id, Loc.Get(m.NameKey), a, state, wst, selected, () => SelectWingModel(m));
            }
        }

        /// <summary>Sellettes, vêtements, marche, accessoires : une carte par modèle (accessoires : par article) ; la vente :
        /// les articles possédés et rachetables.</summary>
        void ArticleCards()
        {
            if (_group == Group.Sell)
            {
                foreach (var a in ShopCatalog.All)
                {
                    if (!_inv.Owns(a.Id) || _inv.SellValue(a.Id) <= 0) continue;
                    string id = a.Id;
                    AddCard(id, GearLook.ArticleName(id), a, Loc.F("SHOP_SELL_VALUE", ChMickair.Sim.TextFormat.Coins(_inv.SellPriceOf(id), Loc.Get)),
                            null, id == _article, () => Select(id), true);
                }
                if (_cards.Count == 0) Widgets.Paragraph(_grid, "Vide", TextSize.Caption, TL, TL, Vector2.zero, GridW - 40f, Muted).text = Loc.Get("SHOP_SELL_NONE");
                return;
            }
            foreach (var slot in SlotsOf(_group))
            {
                if (slot == ShopSlot.Accessory)
                {
                    foreach (var a in ShopCatalog.Of(slot))
                    {
                        // Accessoire possédé = actif (porté) ; trop cher = verrouillé, avec ce qui manque.
                        var ast = _inv.Owns(a.Id) ? ItemStatus.Equipped : a.Price > _inv.Coins ? ItemStatus.Locked : (ItemStatus?)null;
                        string astate = ast == ItemStatus.Equipped ? Loc.Get("V33L_SHOP_ACTIVE") : ast == ItemStatus.Locked ? Loc.F("V33L_SHOP_MISSING", a.Price - _inv.Coins) : ListPrice(a.Price);
                        AddCard(a.Id, GearLook.ArticleName(a.Id), a, astate, ast, a.Id == _article, () => Select(a.Id));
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
                    AddCard(id, Loc.Get(m.NameKey), a, state, gst, ModelKeyOf(_article) == m.Key, () => Select(id));
                }
            }
        }

        static IEnumerable<string> Gammes()
        {
            var seen = new List<string>();
            foreach (var m in WingRange.Models) if (!seen.Contains(m.Gamme)) seen.Add(m.Gamme);
            return seen;
        }

        /// <summary>Carte d'une gamme (ou du retour) : pas de vignette 3D, une icône sur fond sombre.</summary>
        void AddGammeCard(string title, string sub, Action click, bool back = false)
        {
            var b = AddCardFrame(false, click);
            b.name = back ? "back" : "gamme:" + title;
            var box = UiKit.Box(b.transform, "Icone fond", UiTheme.Inset, TL, TL, new Vector2(8f, -14f), new Vector2(ThumbSize, ThumbSize));
            box.raycastTarget = false;
            Widgets.Icon(box.transform, back ? IconKind.Arrow : IconKind.Takeoff, UiTheme.Accent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                         Vector2.zero, new Vector2(44f, 44f));
            CardText(b, title, sub, null, Tone.Neutral, CardPlain);
        }

        /// <summary>Carte d'article : vignette 3D, nom, niveau en badge, prix avec pièce ou « Possédé ».</summary>
        /// <param name="status">V33-LISIBILITE : équipé, possédé ou verrouillé (trop cher) : pastille d'état ; null : le prix.</param>
        void AddCard(string id, string title, ShopArticle a, string state, ItemStatus? status, bool selected, Action click, bool plain = false)
        {
            var b = AddCardFrame(selected, click);
            b.name = "art:" + id;   // le focus revient sur cet article après un achat ou un équipement
            AddThumb(b.transform, id);
            int lv = (int)GearLevels.LevelOf(a);
            string level = Loc.Get(GearLevels.LevelKey(GearLevels.LevelOf(a)));
            if (status.HasValue)
            {
                CardText(b, title, null, level, LevelTone(lv), CardPlain);
                Widgets.StatusChip(b.transform, status.Value, state, TL, TL, new Vector2(CardTextX, -84f), CardW - CardTextX - 8f);
            }
            else CardText(b, title, state, level, LevelTone(lv), plain ? CardPlain : CardPrice);
        }

        /// <summary>Cadre d'une carte : fond sombre, bordure dorée quand elle est choisie, dans la rangée de la grille.</summary>
        Button AddCardFrame(bool selected, Action click)
        {
            if (_grid.childCount == 0 || _grid.GetChild(_grid.childCount - 1).name != "Rangee" || _grid.GetChild(_grid.childCount - 1).childCount >= 2)
                FixedRow(_grid, "Rangee", CardGap);
            var row = (RectTransform)_grid.GetChild(_grid.childCount - 1);
            var b = UiKit.Button(row, "", UiTheme.Size(TextSize.Caption), TL, TL, Vector2.zero, new Vector2(CardW, CardH), click);
            Size(b.gameObject, CardW, CardH);
            // Fond de la carte : une image enfant opaque (l'image du bouton ne s'affichait pas à sa couleur en capture).
            // Choisie : accent sourd ; le focus la rend dorée (CardFocus) ; le texte passe en encre par le kit (FocusLabel).
            Color idle = selected ? UiTheme.TabOn : CardIdle;
            var bg = UiKit.Box(b.transform, "Fond carte", idle, TL, TL, Vector2.zero, new Vector2(CardW, CardH));
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            bg.transform.SetAsFirstSibling();
            var focus = b.gameObject.AddComponent<CardFocus>();
            focus.Bg = bg;
            focus.Idle = idle;
            _cards.Add(b);
            UiKit.AddScrollFollow(b, _grid.GetComponentInParent<ScrollRect>());
            return b;
        }

        /// <summary>Textes d'une carte : titre (deux lignes au plus), badge de niveau, prix ou « Possédé ».</summary>
        const int CardPlain = 0, CardOwned = 1, CardPrice = 2;

        void CardText(Button b, string title, string state, string level, Tone tone, int kind)
        {
            var t = UiKit.Paragraph(b.transform, "Titre", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TL, TL,
                                    new Vector2(CardTextX, -10f), CardW - CardTextX - 8f);
            UiKit.SetText(t, title);
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.maxVisibleLines = 2;
            if (!string.IsNullOrEmpty(level))
                Widgets.Badge(b.transform, "Niveau", level, tone, TL, TL, new Vector2(CardTextX, -62f), Mathf.Min(CardW - CardTextX - 8f, 150f));
            if (string.IsNullOrEmpty(state)) return;
            if (kind == CardOwned)
            {
                Fit(UiKit.Label(b.transform, "Possede", "● " + state, UiTheme.Size(TextSize.Caption), UiTheme.Accent, TextAlignmentOptions.MidlineLeft,
                            TL, TL, new Vector2(CardTextX, -88f), new Vector2(CardW - CardTextX - 8f, 20f), false));
                return;
            }
            if (kind == CardPlain)
            {
                Fit(UiKit.Label(b.transform, "Sous-titre", state, UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft,
                            TL, TL, new Vector2(CardTextX, -88f), new Vector2(CardW - CardTextX - 8f, 20f), false));
                return;
            }
            // Prix : pièce puis montant (« 30 pièces »).
            Fit(UiKit.Label(b.transform, "Prix", state, UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft,
                        TL, TL, new Vector2(CardTextX + 24f, -88f), new Vector2(CardW - CardTextX - 32f, 20f), false));
            Widgets.Icon(b.transform, IconKind.Coin, UiTheme.Accent, TL, TL, new Vector2(CardTextX, -87f), new Vector2(18f, 18f));
        }

        /// <summary>Couleur du badge de niveau : neutre, cyan, doré, orangé (jamais de vert saturé).</summary>
        static Tone LevelTone(int level)
        {
            switch (level)
            {
                case 0: return Tone.Neutral;
                case 1: return Tone.Objective;
                case 2: return Tone.Info;
                default: return Tone.Alert;
            }
        }

        /// <summary>Relie les cartes en grille de deux colonnes (flèches) ; la carte de droite ouvre la fiche (Acheter).</summary>
        void LinkGrid()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                int col = i % 2, row = i / 2;
                Selectable up = row > 0 ? _cards[i - 2] : (Selectable)_tabs.GetChild(Mathf.Clamp(IndexOfGroup(), 0, _tabs.childCount - 1)).GetComponent<Button>();
                Selectable down = i + 2 < _cards.Count ? _cards[i + 2] : null;
                Selectable left = col == 1 ? _cards[i - 1] : null;
                Selectable right = col == 0 && i + 1 < _cards.Count ? _cards[i + 1] : null;
                Nav(_cards[i], up: up, down: down, left: left, right: right);
            }
        }

        int IndexOfGroup() => Array.IndexOf(Groups, _group);

        // ------------------------------------------------------------------ navigation

        /// <summary>Focus clavier : l'article affiché (ou le premier de la grille) reste sélectionné après une reconstruction.</summary>
        void UpdateNavigation()
        {
            string shown = "art:" + _article;
            foreach (var b in _cards)
                if (b != null && b.name == shown && b.gameObject.activeInHierarchy) { HikeFlyUi.Focus(b.gameObject); return; }
            if (_cards.Count > 0) HikeFlyUi.Focus(_cards[0].gameObject);
        }

        static void Nav(Selectable s, Selectable up = null, Selectable down = null, Selectable left = null, Selectable right = null)
        {
            if (s == null) return;
            var n = s.navigation;
            n.mode = Navigation.Mode.Explicit;
            if (up != null) n.selectOnUp = up;
            if (down != null) n.selectOnDown = down;
            if (left != null) n.selectOnLeft = left;
            if (right != null) n.selectOnRight = right;
            s.navigation = n;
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
        void SelectSize(WingModel m, string size) => Select(Variant(m, size, CurrentColour));

        /// <summary>Coloris choisi : même modèle et même taille dans ce coloris (un autre exemplaire).</summary>
        void SelectWingColour(WingModel m, string colour) => Select(Variant(m, CurrentSize, colour));

        void SelectWingModel(WingModel m) => Select(PickOfWing(m));

        /// <summary>Ouvre une gamme de voiles (niveau 2 : ses modèles).</summary>
        public void OpenGamme(string gamme)
        {
            _gamme = gamme;
            Refresh();
        }

        /// <summary>Revient à la liste des gammes (niveau 1).</summary>
        public void ShowGammes()
        {
            _gamme = null;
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
                case Group.Clothes: return new[] { ShopSlot.Jacket, ShopSlot.Helmet, ShopSlot.Gloves };
                case Group.Walk: return new[] { ShopSlot.Pants, ShopSlot.Shoes, ShopSlot.Softshell };
                case Group.Accessory: return new[] { ShopSlot.Accessory };
                default: return new ShopSlot[0];
            }
        }

        /// <summary>Vignette 3D de l'article (carré) à gauche de la carte ; en attente, une silhouette de repli.</summary>
        void AddThumb(Transform card, string article)
        {
            var go = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(card, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = TL;
            UiKit.Move(rt, new Vector2(8f, -14f));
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
            silhouette = Silhouette(card);
        }

        /// <summary>Silhouette de repli d'une vignette en attente : une figure claire sur fond sombre, dans le cadre carré.</summary>
        static RectTransform Silhouette(Transform parent)
        {
            var root = UiKit.Obj(parent, "Silhouette", TL, TL, new Vector2(8f, -14f), new Vector2(ThumbSize, ThumbSize));
            var fig = new Color(0.62f, 0.7f, 0.68f, 0.45f);
            UiKit.Box(root, "Tete", fig, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(14f, 14f), UiKit.Circle);
            UiKit.Box(root, "Buste", fig, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(28f, 26f), UiKit.Rounded);
            return root;
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Change de groupe (onglet) ; sélectionne l'article porté dans ce groupe (ou le premier de la vente).</summary>
        public void SelectGroup(Group g)
        {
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
                _gamme = null;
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
                _gamme = GammeOf(id);
            }
            else if (a.Garment != null) _garmentPick[a.Garment.Key] = id;
            // Chaque choix (article, coloris, modèle, taille) cadre sa zone : la vue choisie à la main ne vaut que pour
            // l'article affiché. Une voile reste sur la voile en changeant de coloris (même cadrage).
            _viewPick = null;
            _group = GroupOf(a.Slot, _group);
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

        /// <summary>Boutons d'action sous la fiche : « Acheter » ou « Équiper » (un seul, pleine largeur, s'il n'y a que lui), « Vendre ».</summary>
        void UpdateActions()
        {
            var a = ShopCatalog.Get(_article);
            bool owned = _inv.Owns(a.Id);
            bool buy = !owned && !a.Secret;
            bool equip = owned && !a.IsAccessory && _inv.Worn(a.Slot) != a.Id;
            bool sell = owned && _inv.SellValue(a.Id) > 0;
            float y = -(BodyH - 104f);
            if (buy)
            {
                HikeFlyUi.SetLabel(_buy, Loc.F("SHOP_BUY", _inv.PriceOf(a.Id)));
                UiKit.Place(_buy.transform as RectTransform, TL, TL, new Vector2(14f, y), new Vector2(equip ? 180f : FicheW - 28f, 40f));
            }
            _buy.gameObject.SetActive(buy);
            _equip.gameObject.SetActive(equip);
            if (equip)
            {
                HikeFlyUi.SetLabel(_equip, Loc.Get("SHOP_EQUIP"));
                UiKit.Place(_equip.transform as RectTransform, TL, TL, new Vector2(buy ? 198f : 14f, y), new Vector2(buy ? 180f : FicheW - 28f, 40f));
            }
            _sell.gameObject.SetActive(sell);
            if (sell) HikeFlyUi.SetLabel(_sell, Loc.F("SHOP_SELL", _inv.SellValue(a.Id)));
            UiKit.Place(_sell.transform as RectTransform, TL, TL, new Vector2(14f, -(BodyH - 52f)), new Vector2(FicheW - 28f, 40f));
            // V33-LISIBILITE : la zone de texte descend jusqu'à 16 px des boutons visibles (ou du bas du cadre) : sans bouton, la
            // fin de la fiche était cachée au-dessus d'une zone vide.
            float bottom = buy || equip ? BodyH - 104f - 16f : sell ? BodyH - 52f - 16f : BodyH - 16f;
            var area = (RectTransform)_fiche.GetComponentInParent<ScrollRect>().transform;
            var le = area.GetComponent<LayoutElement>();
            if (le != null) { le.minHeight = bottom - 96f; le.preferredHeight = bottom - 96f; }
            area.sizeDelta = new Vector2(area.sizeDelta.x, bottom - 96f);
            Nav(_buy, right: _equip, left: _cards.Count > 0 ? _cards[0] : null);
            Nav(_equip, left: _buy, down: _sell);
            Nav(_sell, up: buy ? (Selectable)_buy : equip ? (Selectable)_equip : null);
            // Depuis la grille, la flèche droite va à l'action principale (Acheter, sinon Équiper).
            var main = buy ? (Selectable)_buy : equip ? (Selectable)_equip : null;
            for (int i = 1; i < _cards.Count; i += 2) Nav(_cards[i], right: main);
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
            Stat("SHOP_STAT_WEIGHT", N(a.WeightKg, 2) + " kg", Color.white);
            Stat("SHOP_STAT_EFFECT", EffectText(a), Color.white);
            // Accessoire : on dit s'il se voit sur le pilote ou non.
            if (a.IsAccessory) Para(Loc.Get(HasVisual(a.Id) ? "SHOP_ACC_VISIBLE" : "SHOP_ACC_HIDDEN"), TextSize.Caption, HasVisual(a.Id) ? Good : Muted);
            if (owned)
            {
                // Revente : la somme ; un article porté ne se vend pas.
                int resale = _inv.SellValue(a.Id);
                bool worn = !a.IsAccessory && _inv.Worn(a.Slot) == a.Id;
                Stat("SHOP_STAT_RESALE", resale > 0 ? HikeFlyGame.CoinsText(resale) : worn ? Loc.Get("SHOP_WORN_UNSELLABLE") : Loc.Get("INV_NOT_SOLD"), Color.white);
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
            Stat("SHOP_STAT_CERT", s.Certification, Color.white);
            Stat("SHOP_STAT_AREA", N(s.FlatArea, 1) + " m²  (" + N(s.ProjectedArea, 1) + " m² projetés)", Color.white);
            Stat("SHOP_STAT_LOADING", N(s.PtvMid() / s.FlatArea, 1) + " kg/m²", Color.white);
            Stat("SHOP_STAT_SPAN", N(s.FlatSpan, 1) + " m  (" + N(s.ProjectedSpan, 1) + " m projetée)", Color.white);
            Stat("SHOP_STAT_AR", N(s.FlatAspectRatio(), 1), Color.white);
            Stat("SHOP_STAT_PTV", ((int)s.PtvMin) + " – " + ((int)s.PtvMax) + " kg", Color.white);
            Stat("SHOP_STAT_TRIM", ChMickair.Game.UI.GameSettings.SpeedText(polar.TrimKmh / 3.6f), Color.white);
            Stat("SHOP_STAT_TOP", ChMickair.Game.UI.GameSettings.SpeedText(polar.TopKmh / 3.6f), Color.white);
            Stat("SHOP_STAT_GLIDE", N(polar.BestGlide, 1), Color.white);
            Stat("SHOP_STAT_SINK", N(polar.MinSink, 2) + " m/s", Color.white);
            Stat("SHOP_STAT_STALL", Loc.F("SHOP_STALL_VALUE", (int)polar.StallCm, (int)Math.Round(WingStall.StallFraction(s) * 100f)), Color.white);
            Stat("SHOP_STAT_KEYCAP", Loc.F("SHOP_KEYCAP_VALUE", (int)Math.Round(WingStall.KeyCapCm(s))), Color.white);
            Stat("SHOP_STAT_EASE", new string('●', ease) + new string('○', 5 - ease), Color.white);
            Stat("SHOP_STAT_WIND", Loc.F("SHOP_WIND_RANGE", ChMickair.Game.UI.GameSettings.SpeedText(a.WindMinKmh / 3.6f), ChMickair.Game.UI.GameSettings.SpeedText(a.WindMaxKmh / 3.6f)), Color.white);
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
            UiKit.Box(container, name + " filet", UiTheme.PanelEdge, TL, TL, new Vector2(-1f, 1f), size + new Vector2(2f, 2f));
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
