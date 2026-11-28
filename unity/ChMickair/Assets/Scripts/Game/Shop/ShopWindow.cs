using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChMickair.Game.HikeFly;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// La boutique de vol libre (fenêtre modale, style du sac et de la navette). Groupes (onglets) : Voiles, Sellettes,
// Vêtements (vol), Marche (pantalon, chaussures, veste de marche), Accessoires, Vendre.
// Voiles : deux niveaux, la GAMME (Niko, Piej, Nanard, Ch'Mick) puis ses MODÈLES ; la taille et le coloris se choisissent
// dans la fiche. Vêtements : une ligne par MODÈLE (forme propre sur le pilote), les coloris dans la fiche ; chaque coloris
// s'achète à part. Chaque article a sa vignette 3D (GearThumbs). L'aperçu 3D (GearPreview : glisser, molette) montre
// l'article SÉLECTIONNÉ, sans rien acheter ni équiper ; « Essayer » le garde à l'écran pendant qu'on parcourt la liste.
// Achat, équipement (« S'équiper », explicite), vente : par la souris, le clavier (flèches, Entrée) ou la manette.
// Changer de voile se fait à pied, voile rangée (ValleyBootstrap.CanChangeWing) ; le reste est immédiat.
namespace ChMickair.Game.Shop
{
    public sealed class ShopWindow
    {
        /// <summary>Groupes d'onglets : une catégorie de la boutique, ou la vente (objets et articles possédés).</summary>
        public enum Group { Wing, Harness, Clothes, Walk, Accessory, Sell }

        static readonly Color Head = new Color(1f, 0.9f, 0.6f);
        static readonly Color Good = new Color(0.6f, 1f, 0.7f);
        static readonly Color Warn = new Color(1f, 0.75f, 0.45f);
        static readonly Color Muted = new Color(1f, 1f, 1f, 0.55f);
        static readonly Group[] Groups = { Group.Wing, Group.Harness, Group.Clothes, Group.Walk, Group.Accessory, Group.Sell };
        static readonly string[] GroupKeys = { "SHOP_GROUP_WING", "SHOP_GROUP_HARNESS", "SHOP_GROUP_CLOTHES", "SHOP_GROUP_WALK", "SHOP_GROUP_ACC", "SHOP_GROUP_SELL" };

        readonly Inventory _inv;
        readonly Func<bool> _canChangeWing;
        readonly Action _changed;
        readonly Camera _cam;
        readonly RectTransform _dim, _panel, _tabs, _list, _card, _views, _viewsMore;
        readonly TextMeshProUGUI _title, _greet, _msg, _hint;
        readonly Button _close, _try;
        readonly GearPreview _stage;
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
        /// <summary>Ligne du coloris affiché (nom, possédé) : le survol d'une pastille la remplace le temps du survol.</summary>
        TextMeshProUGUI _colourLine;

        const float PreviewSize = 300f, RowHeight = 54f, ThumbSize = 46f;
        /// <summary>Hauteur du corps (liste, aperçu, fiche) : la fenêtre tient en 1280×720 ; liste et fiche défilent (v20).</summary>
        const float BodyHeight = 500f;
        /// <summary>Largeurs du corps (v20) : liste, aperçu, puis la fiche prend le reste du panneau (1120 − 2 × 20 − 360 − 300 − 2 × 22).</summary>
        const float PanelWidth = 1120f, PanelPad = 20f, BodySpacing = 22f, ListWidth = 360f, PreviewWidth = 300f;
        const float CardWidth = PanelWidth - 2f * PanelPad - ListWidth - PreviewWidth - 2f * BodySpacing;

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
            _panel = ui.Panel("Boutique", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, PanelWidth, 10f, (int)PanelPad);
            _title = HikeFlyUi.Text(_panel, "", 22f, Head);
            _greet = HikeFlyUi.Paragraph(_panel, "", 15f, UiKit.Soft);
            _tabs = HikeFlyUi.Row(_panel, "Groupes", 6f);
            var body = HikeFlyUi.Row(_panel, "Corps", BodySpacing);
            // v20 : largeurs fixes (la somme fait la largeur du corps) : la fiche n'est plus écrasée (titre tronqué « Piej … »).
            body.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            _list = HikeFlyUi.ScrollArea(body, "Articles", ListWidth, BodyHeight, 4f);
            var preview = HikeFlyUi.Column(body, "Apercu", 6f);
            var pl = preview.gameObject.AddComponent<LayoutElement>();
            pl.preferredWidth = PreviewWidth;
            pl.minWidth = PreviewWidth;
            pl.flexibleWidth = 0f;
            var raw = GearPreviewInput.Create(preview, _stage);
            var le = raw.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = PreviewSize;
            le.preferredHeight = PreviewSize;
            _views = HikeFlyUi.Row(preview, "Vues", 4f);
            _viewsMore = HikeFlyUi.Row(preview, "Vues suite", 4f);   // v20 : « Dessous » (voile seulement)
            _hint = HikeFlyUi.Paragraph(preview, "", 13f, Muted);
            _try = HikeFlyUi.MakeButton(preview, "", ToggleTry, 16f, 36f, TextAlignmentOptions.Center, PreviewSize);
            // Fiche (v20) : zone défilante ; le titre et « Fermer » restent dans le cadre même si le détail est long.
            _card = HikeFlyUi.ScrollArea(body, "Fiche", CardWidth, BodyHeight, 6f);
            _msg = HikeFlyUi.Paragraph(_panel, "", 15f, Warn);
            _close = HikeFlyUi.MakeButton(_panel, "", close, 16f, 38f, TextAlignmentOptions.Center);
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
                if (!HikeFlyUi.FocusFirst(_list)) HikeFlyUi.FocusFirst(_tabs);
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

            HikeFlyUi.Clear(_tabs);
            var tabButtons = new List<Button>();
            for (int i = 0; i < Groups.Length; i++)
            {
                var g = Groups[i];
                string label = (g == _group ? "• " : "") + Loc.Get(GroupKeys[i]);
                tabButtons.Add(HikeFlyUi.MakeButton(_tabs, label, () => SelectGroup(g), 14f, 34f, TextAlignmentOptions.Center, 170f));
            }
            FitRow(tabButtons, PanelWidth - 2f * PanelPad, 6f);

            HikeFlyUi.Clear(_list);
            HikeFlyUi.Paragraph(_list, CollectionLine(), 13f, Muted);
            if (_group == Group.Wing) WingList();
            else ArticleList();

            HikeFlyUi.Clear(_card);
            BuildCard();
            RebuildViews();
            UpdateNavigation();
            // Les vignettes rendent aussi le pilote : l'aperçu reprend ses formes et couleurs en dernier.
            UpdatePreview();
            // v22 : barres de défilement recalculées après la mise en page (seulement si le contenu dépasse).
            ScrollBarFit.SyncAll(_panel);
        }

        /// <summary>Focus clavier : l'article affiché (ou le premier de la liste) reste sélectionné après une reconstruction.</summary>
        void UpdateNavigation()
        {
            // v24 : d'abord l'article affiché (acheté, équipé, sélectionné), puis la ligne marquée « • », sinon rien.
            string shown = "art:" + _article;
            for (int i = 0; i < _list.childCount; i++)
            {
                var go = _list.GetChild(i).gameObject;
                if (go.name == shown && go.GetComponent<Button>() != null && go.activeInHierarchy)
                {
                    HikeFlyUi.Focus(go);
                    return;
                }
            }
            for (int i = 0; i < _list.childCount; i++)
            {
                var go = _list.GetChild(i).gameObject;
                var b = go.GetComponent<Button>();
                if (b != null && go.GetComponentInChildren<TextMeshProUGUI>().text.Contains("• "))
                {
                    HikeFlyUi.Focus(go);
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ listes

        /// <summary>Voiles, niveau 1 : les gammes (Niko, Piej, Nanard, Ch'Mick), avec le nombre de modèles possédés ;
        /// niveau 2 : les modèles de la gamme ouverte, avec retour aux gammes.</summary>
        void WingList()
        {
            if (_gamme == null)
            {
                HikeFlyUi.Text(_list, Loc.Get("SHOP_GAMME_TITLE"), 15f, Head);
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
                    var b = HikeFlyUi.MakeButton(_list, gamme + "\n<size=80%>" + Loc.F("SHOP_GAMME_COUNT", total, owned) + "</size>",
                                                 () => OpenGamme(gamme), 15f, RowHeight, TextAlignmentOptions.MidlineLeft, 360f);
                    b.GetComponentInChildren<TextMeshProUGUI>().richText = true;
                }
                return;
            }
            HikeFlyUi.MakeButton(_list, "‹ " + Loc.Get("SHOP_GAMME_BACK") + "\n<size=80%>" + Loc.Get("SHOP_GAMME_OPEN") + " " + _gamme + "</size>",
                                 () => { _gamme = null; Refresh(); }, 15f, RowHeight, TextAlignmentOptions.MidlineLeft, 360f)
                .GetComponentInChildren<TextMeshProUGUI>().richText = true;
            // v25 : ce qu'est la gamme, en tête de liste (à qui elle s'adresse et ses pratiques : sur la fiche).
            HikeFlyUi.Paragraph(_list, Loc.Get("SHOP_INFO_GAMME_WHAT"), 14f, Head);
            HikeFlyUi.Paragraph(_list, Loc.Get("SHOP_GAMME_" + GammeCodeOf(_gamme) + "_WHAT"), 13f, UiKit.Soft);
            foreach (var m in WingRange.Models)
            {
                if (m.Gamme != _gamme) continue;
                string id = PickOfWing(m);
                var a = ShopCatalog.Get(id);
                bool selected = IsWing(_article) && a.WingKey == m.Key;
                string state = _inv.OwnsModel(m.Key) ? Loc.Get("SHOP_OWNED") : ListPrice(m.Price);
                if (IsWornWingModel(m.Key)) state = Loc.Get("SHOP_WORN") + " · " + state;
                var b = HikeFlyUi.MakeButton(_list, (selected ? "• " : "   ") + Loc.Get(m.NameKey) + "\n<size=80%>" + state + "</size>",
                                             () => SelectWingModel(m), 15f, RowHeight, TextAlignmentOptions.MidlineLeft, 360f);
                b.name = "art:" + id;   // v24 : le focus revient sur cet article après un achat ou un équipement
                Highlight(b, selected);
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                label.richText = true;
                label.margin = new Vector4(ThumbSize + 14f, 0f, 4f, 0f);
                AddThumb(b.transform, id);
            }
        }

        /// <summary>Sellettes, vêtements, marche, accessoires : une ligne par modèle (accessoires : par article) ; la vente :
        /// les articles possédés et rachetables.</summary>
        void ArticleList()
        {
            if (_group == Group.Sell)
            {
                foreach (var a in ShopCatalog.All)
                {
                    if (!_inv.Owns(a.Id) || _inv.SellValue(a.Id) <= 0) continue;
                    bool selected = a.Id == _article;
                    var b = HikeFlyUi.MakeButton(_list, (selected ? "• " : "   ") + GearLook.ArticleName(a.Id) + "\n<size=80%>" +
                                                 Loc.F("SHOP_SELL_VALUE", ChMickair.Sim.TextFormat.Coins(_inv.SellPriceOf(a.Id), Loc.Get)) + "</size>", () => Select(a.Id), 15f, RowHeight,
                                                 TextAlignmentOptions.MidlineLeft, 360f);
                    b.name = "art:" + a.Id;
                    Highlight(b, selected);
                    var label = b.GetComponentInChildren<TextMeshProUGUI>();
                    label.richText = true;
                    label.margin = new Vector4(ThumbSize + 14f, 0f, 4f, 0f);
                    AddThumb(b.transform, a.Id);
                }
                if (_list.childCount == 0) HikeFlyUi.Text(_list, Loc.Get("SHOP_SELL_NONE"), 14f, Muted);
                return;
            }
            foreach (var slot in SlotsOf(_group))
            {
                if (slot == ShopSlot.Accessory)
                {
                    foreach (var a in ShopCatalog.Of(slot)) AddArticleRow(a.Id, a.Id == _article, GearLook.ArticleName(a.Id),
                        _inv.Owns(a.Id) ? Loc.Get("SHOP_ACTIVE") : ListPrice(a.Price));
                    continue;
                }
                foreach (var m in ClothingRange.Models)
                {
                    if (m.Slot != slot) continue;
                    string id = PickOfGarment(m);
                    var a = ShopCatalog.Get(id);
                    int owned = ShopCatalog.ArticlesOfModel(m.Key).Count(x => _inv.Owns(x));
                    string state = _inv.Worn(slot) != null && _inv.Worn(slot).StartsWith(m.Key + "_", StringComparison.Ordinal)
                        ? Loc.Get("SHOP_WORN") + " · " + Loc.F("SHOP_OWNED_COUNT", owned, m.Colours.Length)
                        : owned > 0 ? Loc.F("SHOP_OWNED_COUNT", owned, m.Colours.Length) : ListPrice(m.Price);
                    AddArticleRow(id, ModelKeyOf(_article) == m.Key, Loc.Get(m.NameKey), state, id);
                }
            }
        }

        /// <summary>Une ligne de la liste (texte, état, vignette de l'article affiché pour ce modèle).</summary>
        void AddArticleRow(string id, bool selected, string title, string state, string thumbArticle = null)
        {
            string article = id;
            var b = HikeFlyUi.MakeButton(_list, (selected ? "• " : "   ") + title + "\n<size=80%>" + state + "</size>",
                                         () => Select(article), 15f, RowHeight, TextAlignmentOptions.MidlineLeft, 360f);
            b.name = "art:" + article;
            Highlight(b, selected);
            var label = b.GetComponentInChildren<TextMeshProUGUI>();
            label.richText = true;
            label.margin = new Vector4(ThumbSize + 14f, 0f, 4f, 0f);
            AddThumb(b.transform, thumbArticle ?? id);
        }

        static IEnumerable<string> Gammes()
        {
            var seen = new List<string>();
            foreach (var m in WingRange.Models) if (!seen.Contains(m.Gamme)) seen.Add(m.Gamme);
            return seen;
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

        /// <summary>Vignette 3D de l'article (carré, affiché sans déformation) à gauche de la ligne.</summary>
        void AddThumb(Transform row, string article)
        {
            var go = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            go.transform.SetParent(row, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(6f, 0f);
            rt.sizeDelta = new Vector2(ThumbSize, ThumbSize);
            var fit = go.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            var raw = go.GetComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = Color.white;
            // Rendu en file (v19, budget par image en v20) : en attendant, une silhouette de repli (jamais une case grise).
            RectTransform silhouette = null;
            var tex = GearThumbs.Request(_inv, article, _cam, t =>
            {
                if (raw == null) return;   // la ligne a été reconstruite entre-temps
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
            silhouette = Silhouette(go.transform);
        }

        /// <summary>Silhouette de repli d'une vignette en attente (v20) : une figure claire sur fond sombre, dans le cadre carré.</summary>
        static RectTransform Silhouette(Transform parent)
        {
            var root = UiKit.Obj(parent, "Silhouette", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ThumbSize, ThumbSize));
            // v21 : pas de case de fond (la ligne de la liste montre seulement la silhouette, jamais une case grise).
            var fig = new Color(0.62f, 0.7f, 0.68f, 0.55f);
            UiKit.Box(root, "Tete", fig, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 11f), new Vector2(12f, 12f), UiKit.Circle);
            UiKit.Box(root, "Buste", fig, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -7f), new Vector2(24f, 22f), UiKit.Rounded);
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
            // v25 : chaque choix (article, coloris, modèle, taille) cadre sa zone : la vue choisie à la main ne vaut que pour
            // l'article affiché. Une voile reste sur la voile en changeant de coloris (même cadrage).
            _viewPick = null;
            var group = GroupOf(a.Slot, _group);
            _group = group;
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

        /// <summary>Bascule de vue sous l'aperçu : Pilote entier, Tenue (buste, sellette, casque, gants), Voile (pilote suspendu).</summary>
        void RebuildViews()
        {
            HikeFlyUi.Clear(_views);
            HikeFlyUi.Clear(_viewsMore);
            var cur = ViewOf(_trialOn ? _trialArticle : _article);
            // v20 : quatre vues qui tiennent dans les 300 px de l'aperçu (la largeur de chaque bouton est fixée).
            var views = new[] { (GearShot.Pilot, "GEAR_VIEW_WHOLE", 84f), (GearShot.Outfit, "GEAR_VIEW_OUTFIT", 60f),
                                (GearShot.Wing, "GEAR_VIEW_WING", 60f), (GearShot.Accessories, "GEAR_VIEW_ACC", 84f) };
            // Au-delà de 100 % (v20, v22) : deux rangées, Pilote entier et Tenue ; Voile, Accessoires et Dessous. Chaque rangée
            // a son espacement et ses largeurs d'après le texte (FitRow) : deux libellés ne se touchent plus.
            bool big = GameSettings.TextScale > 1.001f;
            var top = new List<Button>();
            var low = new List<Button>();
            for (int i = 0; i < views.Length; i++)
            {
                var (shot, key, width) = views[i];
                var pick = shot;
                string label = (pick == cur ? "• " : "") + Loc.Get(key);
                bool inLow = big && i >= 2;
                var b = HikeFlyUi.MakeButton(inLow ? _viewsMore : _views, label, () => PickView(pick), 11f, 30f, TextAlignmentOptions.Center, width);
                Highlight(b, pick == cur);
                (inLow ? low : top).Add(b);
            }
            // La voile se regarde de dessus (défaut) ou de dessous.
            if (cur == GearShot.Wing)
            {
                var under = HikeFlyUi.MakeButton(_viewsMore, Loc.Get(_stage.Under ? "GEAR_VIEW_TOP" : "GEAR_VIEW_UNDER"), ToggleUnder, 12f, 30f,
                                                 TextAlignmentOptions.Center, 150f);
                Highlight(under, _stage.Under);
                if (big) low.Add(under);
            }
            float gap = big ? 8f : 4f;
            // v22 : à 150 %, la rangée Voile / Accessoires / Dessous s'écarte davantage (14 px) : rien ne se touche.
            float lowGap = big ? 14f : 4f;
            var rowTop = _views.GetComponent<HorizontalLayoutGroup>();
            if (rowTop != null) rowTop.spacing = gap;
            var rowLow = _viewsMore.GetComponent<HorizontalLayoutGroup>();
            if (rowLow != null) rowLow.spacing = lowGap;
            FitRow(top, PreviewWidth, gap);
            if (big) FitRow(low, PreviewWidth, lowGap);
        }

        /// <summary>Bouton « Dessous » / « Dessus » : la voile vue de dessous ou de dessus (défaut).</summary>
        void ToggleUnder()
        {
            _stage.SetUnder(!_stage.Under);
            Refresh();
        }

        /// <summary>Largeurs d'une rangée de boutons d'après leur texte (v20, langues longues) : chacun garde son texte entier ;
        /// si la somme dépasse la rangée, les boutons se resserrent ensemble.</summary>
        static void FitRow(IList<Button> buttons, float available, float gap)
        {
            int n = buttons.Count;
            if (n == 0) return;
            var w = new float[n];
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                var t = buttons[i] != null ? buttons[i].GetComponentInChildren<TextMeshProUGUI>() : null;
                w[i] = (t != null ? Mathf.Ceil(t.GetPreferredValues(t.text).x) : 60f) + 18f;
                total += w[i];
            }
            float room = available - gap * (n - 1);
            float k = total > room ? room / total : 1f;
            for (int i = 0; i < n; i++)
            {
                if (buttons[i] == null) continue;
                var le = buttons[i].GetComponent<LayoutElement>();
                if (le != null) { le.preferredWidth = w[i] * k; le.minWidth = w[i] * k; }
                var rt = (RectTransform)buttons[i].transform;
                rt.sizeDelta = new Vector2(w[i] * k, rt.sizeDelta.y);
            }
        }

        /// <summary>Ligne de liste sélectionnée : fond teinté (v20), en plus du repère « • ».</summary>
        static void Highlight(Button b, bool selected)
        {
            if (selected && b != null) UiKit.Tint(b, UiKit.PrimaryIdle, UiKit.PrimaryHigh, UiKit.PrimaryPress);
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
                _msg.text = Loc.F("SHOP_SIZE_BUY_WARN", ShopCatalog.Get(_article).WingSize,
                                  ValleyBootstrap.Kg(GearLoadout.FlightMass(_inv, GameSettings.PilotKg, _article)));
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

        /// <summary>« S'équiper » : porte l'article affiché (voile : à pied, voile rangée). Sélectionner ne l'équipe pas.</summary>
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

        // ------------------------------------------------------------------ fiche

        void BuildCard()
        {
            var a = ShopCatalog.Get(_article);
            // v25 : gamme ouverte → sa fiche (à qui elle s'adresse, pratiques) en tête de la fiche de la voile.
            if (a.IsWing && _gamme != null && GammeOf(a.Id) == _gamme) GammeSheet(_gamme);
            HikeFlyUi.Paragraph(_card, a.IsWing || a.Garment != null ? GearLook.ArticleName(a.Id) : Loc.Get(a.NameKey), 22f, Color.white);
            if (a.IsWing)
                HikeFlyUi.Paragraph(_card, WingSpecLine(a), 14f, Head);
            HikeFlyUi.Paragraph(_card, Loc.Get(a.DescKey), 15f, UiKit.Soft);
            if (a.IsWing) WingChoices(a);
            else if (a.Garment != null) GarmentChoices(a);

            if (a.IsWing) WingStats(ShopCatalog.WingSpecOf(a.Id), a.Ease, a);
            if (a.IsWing) WingInfo(a);
            Stat("SHOP_STAT_WEIGHT", N(a.WeightKg, 2) + " kg");
            Stat("SHOP_STAT_EFFECT", Loc.Get(EffectKey(a.Effect)));
            // Accessoire : on dit s'il se voit sur le pilote (lunettes, vario de poignet, GPS, radio) ou non.
            if (a.IsAccessory) HikeFlyUi.Paragraph(_card, Loc.Get(HasVisual(a.Id) ? "SHOP_ACC_VISIBLE" : "SHOP_ACC_HIDDEN"), 14f, HasVisual(a.Id) ? Good : Muted);
            if (_inv.Owns(a.Id))
            {
                // Revente : la somme, jamais « revente … » deux fois ; un article porté ne se vend pas.
                int resale = _inv.SellValue(a.Id);
                bool worn = !a.IsAccessory && _inv.Worn(a.Slot) == a.Id;
                Stat("SHOP_STAT_RESALE", resale > 0 ? HikeFlyGame.CoinsText(resale)
                     : worn ? Loc.Get("SHOP_WORN_UNSELLABLE") : Loc.Get("INV_NOT_SOLD"));
            }

            // Masse en vol avec cette voile et sa plage de PTV ; l'avertissement d'achat si le sac ne tiendrait plus.
            if (a.IsWing)
            {
                HikeFlyUi.Paragraph(_card, ValleyBootstrap.MassLine(_inv, a.Id), 14f, Muted);
                string ptv = ValleyBootstrap.PtvWarning(_inv, a.Id);
                if (ptv != null) HikeFlyUi.Paragraph(_card, ptv, 14f, Warn);
            }
            if (!_inv.Owns(a.Id) && OverBag(a.Id))
                HikeFlyUi.Paragraph(_card, Loc.F("SHOP_OVER_BAG", N(_inv.PackKgIfEquipped(a.Id), 1), (int)Inventory.MaxPackKg), 14f, Warn);

            // Article trop cher (v18) : ce qui manque, en pièces, juste au-dessus des actions.
            int missing = _inv.PriceOf(a.Id) - _inv.Coins;
            if (!_inv.Owns(a.Id) && missing > 0) HikeFlyUi.Paragraph(_card, Loc.F("SHOP_MISSING_COINS", ChMickair.Sim.TextFormat.Coins(missing, Loc.Get)), 14f, Warn);
            if (!_inv.Owns(a.Id) && _inv.PriceOf(a.Id) > 0)
                HikeFlyUi.Paragraph(_card, Loc.F("SHOP_FLIGHTS_COST", FlightCount(FlightRewardMeter.FlightsOnAverage(_inv.PriceOf(a.Id))),
                                                 FlightCount(FlightRewardMeter.FlightsAtBest(_inv.PriceOf(a.Id)))), 13f, Muted);

            // Actions : acheter, équiper (ou « porté » / « actif »), vendre.
            var actions = HikeFlyUi.Row(_card, "Actions", 10f);
            if (!_inv.Owns(a.Id))
            {
                if (!a.Secret) HikeFlyUi.MakeButton(actions, Loc.F("SHOP_BUY", _inv.PriceOf(a.Id)), Buy, 16f, 40f, TextAlignmentOptions.Center, 250f);
            }
            else if (a.IsAccessory)
                HikeFlyUi.Text(actions, Loc.Get("SHOP_ACTIVE"), 16f, Good);
            else if (_inv.Worn(a.Slot) == a.Id)
                HikeFlyUi.Text(actions, Loc.Get("SHOP_WORN_NOW"), 16f, Good);
            else
                HikeFlyUi.MakeButton(actions, Loc.Get("SHOP_EQUIP"), Equip, 16f, 40f, TextAlignmentOptions.Center, 200f);
            if (_inv.Owns(a.Id) && _inv.SellValue(a.Id) > 0)
            {
                HikeFlyUi.MakeButton(actions, Loc.F("SHOP_SELL", _inv.SellValue(a.Id)), Sell, 16f, 40f, TextAlignmentOptions.Center, 200f);
                // Règle de revente, dite avant de vendre : la moitié de ce que coûte le même article à racheter.
                HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_SELL_RULE"), 13f, Muted);
            }
            HikeFlyUi.Paragraph(_card, Loc.F("SHOP_PURSE", HikeFlyGame.CoinsText(_inv.Coins)), 14f, Muted);
        }

        /// <summary>Accessoires qui ont un visuel sur le pilote (les autres : anémomètre et gourde, leur effet seul compte).</summary>
        static bool HasVisual(string id) => id == "acc_glasses" || id == "acc_vario" || id == "acc_gps" || id == "acc_radio" || id == "acc_anemo" || id == "acc_flask";

        /// <summary>Prix et estimation en vols (v19) : « 65 pièces · ≈ 4 vols » ; le vol paie 20 pièces au plus (plafond).</summary>
        static string PriceLine(int price) => Loc.F("SHOP_PRICE", price) + "  ·  " + FlightsLine(price);

        /// <summary>Prix seul sur les lignes de liste (v24) : l'estimation en vols tient sur la fiche, pas dans la ligne (coupée à droite).</summary>
        static string ListPrice(int price) => Loc.F("SHOP_PRICE", price);

        /// <summary>Estimation en vols (v22) : « ≈ 18 vols en moyenne (5 si tout va bien) », accord au singulier pour un vol.</summary>
        static string FlightsLine(int price)
            => Loc.F("SHOP_FLIGHTS", FlightCount(FlightRewardMeter.FlightsOnAverage(price)), FlightCount(FlightRewardMeter.FlightsAtBest(price)));

        /// <summary>Nombre de vols avec son accord (« 1 vol », « 5 vols » ; « 1 vuelo », « 5 vuelos » ; « 1 flight », « 5 flights »).</summary>
        static string FlightCount(int n) => ChMickair.Sim.TextFormat.Plural(n, Loc.Get, "SHOP_FLIGHT_ONE", "SHOP_FLIGHT_MANY");

        /// <summary>Compteur de collection (v19) : voiles et vêtements possédés sur le total du catalogue.</summary>
        string CollectionLine()
        {
            GearLoadout.CollectionCount(_inv, out int owned, out int total);   // v21 : même compte que l'Équipement
            return Loc.F("GEAR_COLLECTION", owned, total);
        }

        /// <summary>Ligne du coloris : nom et « · possédé » ou « · à acheter ».</summary>
        string ColourLine(string article)
            => Loc.F("SHOP_COLOR_NAME", Loc.Get(ShopCatalog.Get(article).ColourNameKey))
               + (PatternOf(article) is var p && p != WingPattern.Classic ? " · " + Loc.Get(PatternKey(p)) : "")
               + OwnedMark(article);

        /// <summary>Motif d'un exemplaire de voile (v20) : celui du coloris, sinon celui d'origine du modèle ; classique sinon.</summary>
        static WingPattern PatternOf(string article)
        {
            var a = ShopCatalog.Get(article);
            if (a.Colour == null) return WingPattern.Classic;
            if (a.Colour.Key == "origine") return a.Model != null && a.Model.Key != WingRange.DefaultModel ? a.Model.OriginPattern : WingPattern.Classic;
            return a.Colour.Pattern;
        }

        /// <summary>Nom du motif (v20) : affiché avec le nom du coloris, au survol d'une pastille.</summary>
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
            var sizes = HikeFlyUi.Row(_card, "Tailles", 8f);
            foreach (var size in WingRange.Sizes)
            {
                string s = size;
                string label = s == a.WingSize ? "• " + s : s;
                HikeFlyUi.MakeButton(sizes, label, () => SelectSize(m, s), 15f, 36f, TextAlignmentOptions.Center, 64f);
            }
            // Ce que change la taille (PTV, surface, charge alaire) et la taille qui convient au pilote (poids réglé).
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_SIZE_EXPLAIN"), 13f, Muted);
            var fit = WingFit.Advise(_inv, m.Key, GameSettings.PilotKg);
            string fitLine = Loc.F("SHOP_SIZE_FOR_YOU", ValleyBootstrap.Kg(fit.TotalKg), fit.Size);
            if (!fit.Inside) fitLine += " · " + Loc.Get("SHOP_SIZE_NEAREST");
            else if (fit.Size == a.WingSize) fitLine += " · " + Loc.Get("SHOP_SIZE_FIT_OK");
            HikeFlyUi.Paragraph(_card, fitLine, 14f, fit.Size == a.WingSize ? Good : Head);   // v20 : passe à la ligne, ne sort plus de la fiche
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_COLORS"), 15f, Head);
            WingSwatches(m, m.Unique, a.Colour.Key);
            WingSwatches(m, WingRange.Common.Concat(WingRange.SecretColours), a.Colour.Key);   // v26 : l'arc-en-ciel secret en dernier
            _colourLine = HikeFlyUi.Paragraph(_card, ColourLine(a.Id), 14f, Muted);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_WING_COLOUR_NOTE"), 13f, Muted);
            // v26 : coloris de code secret : jamais à vendre, la mention remplace le prix.
            if (a.Secret) HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_SECRET_COLOUR"), 14f, Head);
        }

        /// <summary>Vêtement : les coloris du modèle (un article chacun, à acheter séparément).</summary>
        void GarmentChoices(ShopArticle a)
        {
            var m = a.Garment;
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_COLORS"), 15f, Head);
            var row = HikeFlyUi.Row(_card, "Coloris", 6f);
            foreach (var id in ShopCatalog.ArticlesOfModel(m.Key))
            {
                string article = id;
                var sw = UiKit.Swatch(row, GearLook.ColorOf(id), id == _article, () => Select(article),
                                      new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(34f, 34f));
                var le = sw.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 34f;
                le.preferredHeight = 34f;
                MarkSwatch(sw, article);
            }
            _colourLine = HikeFlyUi.Paragraph(_card, ColourLine(a.Id), 14f, Muted);
            int owned = ShopCatalog.ArticlesOfModel(m.Key).Count(x => _inv.Owns(x));
            HikeFlyUi.Paragraph(_card, Loc.F("SHOP_OWNED_COUNT", owned, m.Colours.Length), 14f, Muted);
        }

        /// <summary>Motif d'un coloris sur sa pastille (v19) : un dessin en petit, dans la couleur d'accent. Chevrons, bandes,
        /// damier, diagonales, dégradé : chacun a sa forme, lisible à 34 px.</summary>
        static void MarkPattern(Button sw, WingPattern pattern, System.Numerics.Vector3 accent, int rep)
        {
            var col = GearLook.ToColor(accent);
            var parent = sw.transform;
            switch (pattern)
            {
                case WingPattern.Bands:
                    for (int i = 0; i < 2; i++)
                        UiKit.Box(parent, "Motif", col, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(5f, 8f + i * 10f), new Vector2(24f, 4f));
                    break;
                case WingPattern.Chevron:
                    UiKit.Box(parent, "Motif", col, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-6f, 0f), new Vector2(18f, 4f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 35f);
                    UiKit.Box(parent, "Motif", col, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, 0f), new Vector2(18f, 4f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, -35f);
                    break;
                case WingPattern.Checker:
                    for (int i = 0; i < 2; i++)
                        for (int j = 0; j < 2; j++)
                            if ((i + j) % 2 == 0)
                                UiKit.Box(parent, "Motif", col, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(7f + i * 10f, 7f + j * 10f), new Vector2(10f, 10f));
                    break;
                case WingPattern.Diagonal:
                    UiKit.Box(parent, "Motif", col, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 4f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    break;
                case WingPattern.Fade:
                    UiKit.Box(parent, "Motif", new Color(col.r, col.g, col.b, 0.85f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(34f, 14f));
                    break;
                case WingPattern.Rainbow:   // v26 : quatre bandes multicolores (code secret)
                    for (int i = 0; i < 4; i++)
                        UiKit.Box(parent, "Motif", ChMickair.Game.Glider.WingMeshBuilder.RainbowBand(i * 0.22f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 6f + i * 6f), new Vector2(26f, 4f));
                    break;
            }
        }

        /// <summary>« · possédé » ou « · à acheter » après le nom du coloris.</summary>
        string OwnedMark(string article) => " · " + (_inv.Owns(article) ? Loc.Get("SHOP_OWNED") : Loc.Get("SHOP_NOT_OWNED"));

        /// <summary>Une rangée de coloris de voile (le coloris affiché est encadré par son choix).</summary>
        void WingSwatches(WingModel m, IEnumerable<WingColour> colours, string current)
        {
            var row = HikeFlyUi.Row(_card, "Coloris", 6f);
            foreach (var c in colours)
            {
                string key = c.Key;
                var sw = UiKit.Swatch(row, GearLook.ToColor(c.Main), key == current, () => SelectWingColour(m, key),
                                      new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(34f, 34f));
                var le = sw.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 34f;
                le.preferredHeight = 34f;
                // Motif de la voile sur sa pastille (v19) : le coloris « origine » a le dessin propre de son modèle.
                if (key == "origine" && m.Key != WingRange.DefaultModel)
                    MarkPattern(sw, m.OriginPattern, m.OriginAccent, m.OriginRep);
                else if (c.Pattern != WingPattern.Classic)
                    MarkPattern(sw, c.Pattern, c.Accent, c.Rep);
                MarkSwatch(sw, ShopCatalog.WingId(m.Key, CurrentSize, key));
            }
        }

        /// <summary>Pastille de coloris : une marque verte en coin si l'exemplaire est possédé ; au survol ou au focus, son nom
        /// (et « possédé » ou « à acheter ») remplace la ligne du coloris affiché.</summary>
        void MarkSwatch(Button sw, string article)
        {
            if (_inv.Owns(article))
                UiKit.Box(sw.transform, "Possede", new Color(0.6f, 1f, 0.7f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-3f, -3f),
                          new Vector2(9f, 9f), UiKit.Pixel);
            var hover = sw.gameObject.AddComponent<SwatchHover>();
            hover.Changed = on =>
            {
                if (_colourLine != null) _colourLine.text = ColourLine(on ? article : _article);
                if (sw == null) return;
                // v21 : taille égale pour toutes les pastilles (pas d'agrandissement) ; le survol se voit à la couleur et au nom.
                sw.transform.localScale = Vector3.one;
            };
        }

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
                default: return "SHOP_EFFECT_NONE";
            }
        }

        void WingStats(WingSpec s, int ease, ShopArticle a)
        {
            Stat("SHOP_STAT_CERT", s.Certification);
            Stat("SHOP_STAT_AREA", N(s.FlatArea, 1) + " m²  (" + N(s.ProjectedArea, 1) + " m² projetés)");
            Stat("SHOP_STAT_LOADING", N(s.PtvMid() / s.FlatArea, 1) + " kg/m²");
            Stat("SHOP_STAT_SPAN", N(s.FlatSpan, 1) + " m  (" + N(s.ProjectedSpan, 1) + " m projetée)");
            Stat("SHOP_STAT_AR", N(s.FlatAspectRatio(), 1));
            Stat("SHOP_STAT_PTV", ((int)s.PtvMin) + " – " + ((int)s.PtvMax) + " kg");
            Stat("SHOP_STAT_TRIM", ChMickair.Game.UI.GameSettings.SpeedText(s.TargetTrimKmh / 3.6f));
            Stat("SHOP_STAT_TOP", ChMickair.Game.UI.GameSettings.SpeedText(s.TargetTopKmh / 3.6f));
            Stat("SHOP_STAT_GLIDE", N(s.TargetGlide, 1));
            Stat("SHOP_STAT_SINK", N(s.TargetMinSink, 2) + " m/s");
            Stat("SHOP_STAT_EASE", new string('●', ease) + new string('○', 5 - ease));
            Stat("SHOP_STAT_WIND", Loc.F("SHOP_WIND_RANGE", ChMickair.Game.UI.GameSettings.SpeedText(a.WindMinKmh / 3.6f), ChMickair.Game.UI.GameSettings.SpeedText(a.WindMaxKmh / 3.6f)));
        }

        /// <summary>Fiche de gamme (v25) : à qui elle s'adresse et ses pratiques (la gamme elle-même est en tête de liste).</summary>
        void GammeSheet(string gamme)
        {
            string code = GammeCodeOf(gamme);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_GAMME_OPEN") + " " + gamme, 18f, Head);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_INFO_GAMME_FOR"), 15f, Head);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_GAMME_" + code + "_FOR"), 14f, UiKit.Soft);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_INFO_GAMME_PRACT"), 15f, Head);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_GAMME_" + code + "_PRACT"), 14f, UiKit.Soft);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_INFO_MODEL"), 15f, Head);
        }

        /// <summary>Fiche du modèle (v25) : classe EN expliquée, niveau conseillé, pratiques, points forts et limites.
        /// Les textes viennent de strings.csv ; le vent, le poids et les tailles sont ceux de la fiche (plus haut).</summary>
        void WingInfo(ShopArticle a)
        {
            string key = a.ModelKey.ToUpperInvariant();
            string cert = ShopCatalog.WingSpecOf(a.Id).Certification;
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_INFO_CLASS") + " " + cert, 15f, Head);
            HikeFlyUi.Paragraph(_card, Loc.Get(ClassKey(cert)), 14f, UiKit.Soft);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_INFO_LEVEL"), 15f, Head);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_WI_" + key + "_LEVEL"), 14f, UiKit.Soft);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_INFO_PRACT"), 15f, Head);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_WI_" + key + "_PRACT"), 14f, UiKit.Soft);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_INFO_PLUS"), 15f, Good);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_WI_" + key + "_PLUS"), 14f, UiKit.Soft);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_INFO_LIMIT"), 15f, Warn);
            HikeFlyUi.Paragraph(_card, Loc.Get("SHOP_WI_" + key + "_LIMIT"), 14f, UiKit.Soft);
        }

        /// <summary>Clé de texte d'une classe EN (« SHOP_CLASS_EN_A »…) ; hors norme et non homologuée à part.</summary>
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

        void Stat(string labelKey, string value)
        {
            var line = HikeFlyUi.Row(_card, "Caracteristique", 8f);
            var l = HikeFlyUi.Text(line, Loc.Get(labelKey), 15f, Muted);
            l.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var v = HikeFlyUi.Text(line, value, 15f, Color.white, TextAlignmentOptions.MidlineRight);
            // v22 : au-delà de 100 %, libellé et valeur gardent la MÊME taille (pas d'ajustement séparé) ; la valeur passe à la
            // ligne au lieu de rétrécir (la rangée grandit avec le texte).
            if (GameSettings.TextScale > 1.001f)
            {
                UiKit.Fixed(l, 15f);
                UiKit.Fixed(v, 15f);
                // Le libellé garde sa largeur (« Effet » ne se coupe pas) ; la valeur prend le reste et passe à la ligne.
                line.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                var ll = l.GetComponent<LayoutElement>();
                ll.flexibleWidth = 0f;
                ll.preferredWidth = Mathf.Min(Mathf.Ceil(l.GetPreferredValues(l.text).x) + 8f, CardWidth * 0.42f);
                ll.minWidth = ll.preferredWidth;   // la rangée ne le rétrécit pas quand la valeur est longue
                v.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }
        }

        // ------------------------------------------------------------------ outils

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
