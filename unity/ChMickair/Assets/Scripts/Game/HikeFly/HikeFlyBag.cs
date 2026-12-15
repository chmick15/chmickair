using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Sac et carnet (touche I, à tout moment à pied). Refait au lot V33-LISIBILITE (demande du client : « le style quand je
// regarde dans le sac ce que j'ai ; visualiser la voile et le matériel pour choisir »), au style du kit, échelle 8/16/32.
//  - en haut : titre et pièces, la CHARGE portée (jauge, total / maximum) ; dessous, le vent ici, le verdict et la
//    recommandation (« Équiper la recommandation ») ;
//  - à gauche, les CATÉGORIES (voile, sellette, secours, casque, vêtements, accessoires, consommables, collection) avec
//    leur nombre ;
//  - au centre, les objets de la catégorie en cartes : vignette, nom, ÉTAT (équipé, rangé, dans le sac, à la maison, à
//    trouver : couleur + icône + libellé, ItemStatuses) et poids ;
//  - puis l'APERÇU 3D (GearPreview, comme la boutique) : l'objet choisi est montré sur le pilote (voile en vol, sellette,
//    tenue) ; tourner à la souris, au pavé 4 6 8 2 ou au stick droit ; zoom à la molette, + / − ou aux gâchettes.
//    « Essayer » garde l'article sur le pilote de l'aperçu pendant qu'on parcourt le sac ; rien ne change avant « Équiper » ;
//  - à droite, la FICHE : nom, état, poids et niveau, COMPARAISON avec l'objet porté (flèches ↑ ↓ et « mieux » / « moins
//    bien » écrits : finesse, vitesses, chute, poids, classe EN ; sellette : poids, traînée, protection), puis Équiper ou
//    Utiliser / Abandonner.
// Logique pure : ChMickair.Sim.Hud.GearCompare (catégories, état, comparaison) et BagLayout (objets, collection).
// Navigation : flèches et manette entre catégories, cartes, aperçu et fiche ; Entrée / A valide ; I, Échap ou B ferme.
namespace ChMickair.Game.HikeFly
{
    /// <summary>Lecture du vent au point du joueur : anémomètre (moyenne, rafales, direction), verdict de décollage avec la
    /// voile équipée, recommandation d'équipement.</summary>
    public sealed class GameReport
    {
        public bool HasAnemometer;
        public float MeanKmh, GustKmh, BearingDeg, AltitudeM;
        public ChMickair.Sim.LaunchAdviceVerdict Verdict;
        public ChMickair.Sim.GearAdvice Advice;
    }

    public sealed class HikeFlyBag
    {
        // Repère : pixels de référence (1600 × 896). Le sac fait 1264 × 640 : tient en 1280 × 720 à 0,8.
        const float PanelW = 1264f, PanelH = 640f, Pad = 16f, Gap = 16f;
        const float AdviceY = 56f, AdviceH = 112f, BodyTop = 184f, BodyH = 384f, FootY = 584f;
        const float CatX = Pad, CatW = 176f, CatH = 40f;
        const float GridX = CatX + CatW + Gap, GridW = 432f;
        const float CardW = 192f, CardH = 96f;
        const float PrevX = GridX + GridW + Gap, PrevW = 288f, PrevH = 248f;
        const float FicheX = PrevX + PrevW + Gap, FicheW = PanelW - Pad - FicheX;

        static readonly Color Warn = UiTheme.ToneAlert;
        static readonly Vector2 TL = new Vector2(0f, 1f);
        static readonly Vector2 TR = new Vector2(1f, 1f);

        readonly HikeFlyGame _game;
        readonly RectTransform _dim, _panel, _cats, _gridView, _grid, _fiche, _ficheView;
        readonly TextMeshProUGUI _title, _load, _wind, _verdict, _advice, _msg, _gridHead, _hint, _prevHint;
        readonly Image _gauge;
        readonly RectTransform _gaugeTrack;
        readonly ScrollRect _gridScroll, _ficheScroll;
        readonly Button _close, _applyAdvice, _try;
        readonly GearPreview _stage;
        readonly RawImage _preview;

        BagCategory _cat = BagCategory.Wing;
        /// <summary>Objet choisi : « art:&lt;article&gt; » (boutique) ou « item:&lt;objet&gt; » (sac, collection).</summary>
        string _sel;
        /// <summary>Article essayé : l'aperçu le garde sur le pilote pendant qu'on parcourt le sac (null : pas d'essai).</summary>
        string _trial;
        float _liveT;
        bool _padShown;

        readonly List<Button> _catBtns = new List<Button>();
        readonly List<Button> _cards = new List<Button>();
        readonly List<Button> _actions = new List<Button>();

        public HikeFlyBag(HikeFlyGame game, HikeFlyUi ui)
        {
            _game = game;
            _dim = HikeFlyUi.Dim(ui.Root, "Fond du sac");
            _panel = UiKit.Obj(ui.Root, "Sac", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelW, PanelH));
            Frame(_panel, "Fond du sac fenetre", new Vector2(PanelW, PanelH), Vector2.zero, UiTheme.Panel);

            // En-tête : titre (pièces) à gauche, charge portée à droite (texte et jauge).
            _title = Widgets.Text(_panel, "Titre", "", TextSize.Heading, TL, TL, new Vector2(Pad, -Pad), new Vector2(560f, 32f));
            _load = Widgets.Text(_panel, "Charge", "", TextSize.Body, TR, TR, new Vector2(-(Pad + 208f + UiTheme.Space.Default), -Pad), new Vector2(320f, 32f),
                                 TextAlignmentOptions.MidlineRight, UiTheme.TextSecondary);
            _gaugeTrack = UiKit.Box(_panel, "Jauge", UiTheme.Inset, TR, TR, new Vector2(-Pad, -(Pad + 12f)), new Vector2(208f, 8f)).rectTransform;
            _gauge = UiKit.Box(_gaugeTrack, "Remplissage", UiTheme.Accent, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            _gauge.rectTransform.anchorMin = Vector2.zero;
            _gauge.rectTransform.anchorMax = new Vector2(0f, 1f);
            _gauge.rectTransform.offsetMin = Vector2.zero;
            _gauge.rectTransform.offsetMax = Vector2.zero;

            // Conseil : vent, verdict et recommandation ; « Équiper la recommandation » à droite.
            var advice = Frame(_panel, "Conseil", new Vector2(PanelW - 2f * Pad, AdviceH), new Vector2(Pad, -AdviceY), UiTheme.Panel);
            float textW = PanelW - 2f * Pad - 2f * Pad - 288f - Gap;
            // Une ligne : le vent ici puis le verdict ; dessous, la recommandation (trois lignes lisibles, en légende).
            _wind = Widgets.Text(advice, "Vent", "", TextSize.Caption, TL, TL, new Vector2(Pad, -UiTheme.Space.Tight), new Vector2(432f, 24f),
                                 TextAlignmentOptions.MidlineLeft, UiTheme.TextSecondary);
            UiKit.Shrinkable(_wind, 0.85f);
            _verdict = Widgets.Text(advice, "Verdict", "", TextSize.Body, TL, TL, new Vector2(Pad + 432f + UiTheme.Space.Default, -UiTheme.Space.Tight),
                                    new Vector2(textW - 432f - UiTheme.Space.Default, 24f), TextAlignmentOptions.MidlineLeft, UiTheme.Accent);
            UiKit.Shrinkable(_verdict, 0.85f);
            _advice = Widgets.Paragraph(advice, "Recommandation", TextSize.Caption, TL, TL, new Vector2(Pad, -40f), textW, UiTheme.TextSecondary);
            _advice.rectTransform.sizeDelta = new Vector2(textW, 64f);
            _advice.lineSpacing = -6f;
            UiKit.Shrinkable(_advice, 0.85f);
            _applyAdvice = Widgets.Button(advice, "", Role.Primary, TR, TR, new Vector2(-Pad, -36f), new Vector2(288f, 40f), ApplyAdvice, TextSize.Body);

            // Catégories (colonne de gauche).
            _cats = UiKit.Obj(_panel, "Categories", TL, TL, new Vector2(CatX, -BodyTop), new Vector2(CatW, BodyH));

            // Objets de la catégorie (cartes, défilantes).
            var gridC = Frame(_panel, "Objets", new Vector2(GridW, BodyH), new Vector2(GridX, -BodyTop), UiTheme.Panel);
            _gridHead = Widgets.Text(gridC, "Resume", "", TextSize.Caption, TL, TL, new Vector2(Pad, -UiTheme.Space.Tight), new Vector2(GridW - 2f * Pad, 24f),
                                     TextAlignmentOptions.MidlineLeft, UiTheme.TextSecondary);
            _gridView = Scroll(gridC, "Zone objets", new Vector2(UiTheme.Space.Tight, -40f), new Vector2(GridW - 16f, BodyH - 48f), out _grid, out _gridScroll, false);

            // Aperçu 3D (comme la boutique) : l'objet choisi, sur le pilote.
            var prevC = Frame(_panel, "Apercu", new Vector2(PrevW, BodyH), new Vector2(PrevX, -BodyTop), UiTheme.Panel);
            _stage = GearPreview.Get("sac", new Vector3(0f, -4400f, 0f), 512, 440, game.Boot != null ? game.Boot.Cam : Camera.main);
            _preview = GearPreviewInput.Create(prevC, _stage, "Apercu 3D du sac");
            UiKit.Place(_preview.rectTransform, TL, TL, Vector2.zero, new Vector2(PrevW, PrevH));
            _prevHint = Widgets.Paragraph(prevC, "Commandes de l'apercu", TextSize.Caption, TL, TL, new Vector2(UiTheme.Space.Tight, -(PrevH + UiTheme.Space.Tight)),
                                          PrevW - 16f, UiTheme.TextSecondary);
            _prevHint.rectTransform.sizeDelta = new Vector2(PrevW - 16f, 64f);
            UiKit.Shrinkable(_prevHint, 0.8f);
            _try = Widgets.Button(prevC, "", Role.Normal, TL, TL, new Vector2(UiTheme.Space.Tight, -(BodyH - 48f)), new Vector2(PrevW - 16f, 40f), ToggleTry, TextSize.Body);

            // Fiche de l'objet choisi (défilante) ; ses boutons d'action restent en bas.
            var ficheC = Frame(_panel, "Fiche", new Vector2(FicheW, BodyH), new Vector2(FicheX, -BodyTop), UiTheme.Panel);
            _ficheView = Scroll(ficheC, "Zone fiche", new Vector2(Pad, -Pad), new Vector2(FicheW - Pad - 8f, BodyH - Pad - 64f), out _fiche, out _ficheScroll, false);   // sans barre : elle débordait du cadre ; molette et focus font défiler

            // Pied : aide des commandes (selon le périphérique), message, « Fermer ».
            _hint = Widgets.Text(_panel, "Aide", "", TextSize.Caption, TL, TL, new Vector2(Pad, -FootY), new Vector2(PanelW - 2f * Pad - 240f, 24f),
                                 TextAlignmentOptions.MidlineLeft, UiTheme.TextSecondary);
            UiKit.Shrinkable(_hint, 0.8f);
            _msg = Widgets.Text(_panel, "Message", "", TextSize.Body, TL, TL, new Vector2(Pad, -(FootY + 24f)), new Vector2(PanelW - 2f * Pad - 240f, 24f),
                                TextAlignmentOptions.MidlineLeft, UiTheme.Status(ItemStatus.Done));
            UiKit.Shrinkable(_msg, 0.8f);
            _close = Widgets.Button(_panel, "", Role.Normal, TR, TR, new Vector2(-Pad, -FootY), new Vector2(224f, 40f), () => _game.CloseWindow(), TextSize.Body);

            SetVisible(false);
        }

        public bool Visible => _panel != null && _panel.gameObject.activeSelf;   // v32 : panneau détruit (retour au titre) → invisible

        /// <summary>Panneau de la fenêtre (v23 : garde du focus clavier dans HikeFlyGame).</summary>
        public RectTransform Panel => _panel;

        public void SetVisible(bool on)
        {
            _dim.gameObject.SetActive(on);
            _panel.gameObject.SetActive(on);
            if (on)
            {
                _trial = null;
                _stage.SetVisible(true);
                Refresh();
                FocusFirstCard();
            }
            else
            {
                // Fermé : l'aperçu s'arrête et la tenue réelle revient sur le pilote (les matières sont partagées).
                _trial = null;
                if (_stage != null && _stage.Alive) _stage.SetVisible(false);
                if (_game.Inv != null) GearLook.Apply(_game.Inv);
            }
        }

        /// <summary>Vent et verdict en direct (toutes les demi-secondes) ; aperçu : zoom au clavier (+ −) et aux gâchettes ;
        /// aide des commandes selon le périphérique.</summary>
        public void Tick(float dt)
        {
            if (!Visible) return;
            ZoomInput(dt);
            if (_padShown != Loc.PadMode) RefreshHint();
            _liveT -= dt;
            if (_liveT > 0f) return;
            _liveT = 0.5f;
            LiveWind();
        }

        void ZoomInput(float dt)
        {
            if (!Application.isPlaying || _stage == null || !_stage.Visible) return;
            float z = 0f;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.numpadPlusKey.isPressed || kb.equalsKey.isPressed) z -= 1f;
                if (kb.numpadMinusKey.isPressed || kb.minusKey.isPressed) z += 1f;
            }
            var pad = Gamepad.current;
            if (pad != null) z += pad.leftTrigger.ReadValue() - pad.rightTrigger.ReadValue();
            if (Mathf.Abs(z) > 0.05f) _stage.Zoom(Mathf.Pow(1.8f, z * dt));
        }

        void RefreshHint()
        {
            _padShown = Loc.PadMode;
            UiKit.SetText(_hint, Loc.Get(_padShown ? "V33L_BAG_HINT_PAD" : "V33L_BAG_HINT_KEYS"));
            UiKit.SetText(_prevHint, Loc.Get(_padShown ? "V33L_BAG_PREVIEW_PAD" : "V33L_BAG_PREVIEW_KEYS")
                                     + (_stage.WingSpan > 0f ? "\n" + Loc.F("GEAR_SPAN", N(_stage.WingSpan, 1)) : ""));
        }

        void LiveWind()
        {
            var r = _game.Report();
            UiKit.SetText(_wind, WindLine(r));
            // Verdict de décollage : seulement avec l'anémomètre (sans lui, la manche à air suffit à se renseigner).
            UiKit.SetText(_verdict, r.HasAnemometer ? Loc.F("INV_VERDICT", Loc.Get(LaunchAdvice.Key(r.Verdict))) : "");
            _verdict.color = r.Verdict == LaunchAdviceVerdict.Ok ? UiTheme.Status(ItemStatus.Done) : Warn;
        }

        /// <summary>Reconstruit le contenu (ouverture, achat, équipement, abandon, utilisation, vente, langue).</summary>
        public void Refresh()
        {
            if (!Visible) return;
            var inv = _game.Inv;
            var r = _game.Report();
            bool limited = inv.Mode == InventoryMode.Backpack;
            float pack = inv.PackKg();
            UiKit.SetText(_title, Loc.Get("INV_TITLE") + "   ·   " + HikeFlyGame.CoinsText(inv.Coins));
            UiKit.SetText(_load, limited ? Loc.F("V33L_BAG_LOAD", N(pack, 1), N(Inventory.MaxPackKg, 0)) : Loc.F("V33L_BAG_LOAD_FREE", N(pack, 1)));
            _gauge.rectTransform.anchorMax = new Vector2(limited ? BagLayout.Fill(pack, Inventory.MaxPackKg) : 0f, 1f);
            _gauge.color = limited && BagLayout.Over(pack, Inventory.MaxPackKg) ? Warn : UiTheme.Accent;
            _gaugeTrack.gameObject.SetActive(limited);
            HikeFlyUi.SetLabel(_close, Loc.Get("INV_CLOSE"));

            LiveWind();
            var adv = r.Advice;
            // Aucune voile possédée ne convient à ce vent : la ligne dit quelle voile essayer à la boutique (action proposée).
            // V33-LISIBILITE : vent sous le minimum de la voile portée : aucune voile ne vole, la voile portée reste la bonne
            // (« aucune ne convient — essaie … » faisait croire que la voile portée était en cause).
            string wornWing = inv.Worn(ShopSlot.Wing);
            bool tooLight = !adv.WingFits && ShopCatalog.Exists(wornWing) && r.MeanKmh < ShopCatalog.Get(wornWing).WindMinKmh;
            string wingAdvice = adv.WingFits ? HikeFlyGame.ArticleName(adv.Wing)
                : tooLight ? Loc.F("V33L_WING_TOO_LIGHT", Loc.Get(ShopCatalog.Get(wornWing).NameKey))
                : adv.ShopWing == null ? Loc.Get("WING_NONE_FITS_SHORT")
                : Loc.F("WING_TRY_SHOP", Loc.Get(ShopCatalog.Get(adv.ShopWing).NameKey));
            UiKit.SetText(_advice, Loc.F("INV_ADVICE", wingAdvice, HikeFlyGame.ArticleName(adv.Harness),
                                         AdviceLine(adv.Jacket, adv.Helmet, adv.Gloves), AdviceLine(adv.Pants, adv.Shoes, adv.Softshell)));
            HikeFlyUi.SetLabel(_applyAdvice, Loc.Get("INV_ADVICE_APPLY"));

            string keep = FocusKey();
            var entries = Entries(inv, _cat);
            if (_sel == null || !entries.Any(e => e.Key == _sel)) _sel = entries.Count > 0 ? entries[0].Key : null;
            BuildCategories(inv);
            BuildGrid(entries);
            BuildFiche(inv, entries.FirstOrDefault(e => e.Key == _sel));
            UpdatePreview();
            HikeFlyUi.SetLabel(_try, Loc.Get(_trial != null ? "V33L_BAG_TRY_STOP" : "V33L_BAG_TRY"));
            Widgets.ToggleStyle(_try, _trial != null);
            UiKit.SetInteractable(_try, Article(_sel) != null && _trial == null ? !IsWorn(inv, Article(_sel)) : _trial != null);
            RefreshHint();
            LinkAll();
            Refocus(keep);
        }

        // ------------------------------------------------------------------ contenu d'une catégorie

        /// <summary>Un objet de la liste : clé, nom, état et son libellé, poids, couleur et icône de vignette.</summary>
        sealed class Entry
        {
            public string Key, Name, StateText, Detail, LongState;
            public ItemStatus Status;
            public float Kg;
            public int Count = 1;
            public Color Swatch;
            public IconKind? Kit;
            public BagIcon Bag;
        }

        static string Article(string key) => key != null && key.StartsWith("art:", StringComparison.Ordinal) ? key.Substring(4) : null;
        static string ItemId(string key) => key != null && key.StartsWith("item:", StringComparison.Ordinal) ? key.Substring(5) : null;

        static bool IsWorn(Inventory inv, string article) => article != null && GearCompare.StatusOfArticle(inv, article) == ItemStatus.Equipped;

        /// <summary>Objets d'une catégorie : articles possédés (porté d'abord), objets du sac, ou collection.</summary>
        List<Entry> Entries(Inventory inv, BagCategory cat)
        {
            var list = new List<Entry>();
            if (cat == BagCategory.Consumable)
            {
                foreach (var e in BagLayout.Carried(inv))
                    list.Add(new Entry
                    {
                        Key = "item:" + e.Id, Name = HikeFlyGame.ItemName(e.Id), Status = ItemStatus.Owned, StateText = Loc.Get("V33L_BAG_IN_BAG"),
                        Kg = ItemCatalog.Weight(e.Id) * e.Count, Count = e.Count, Swatch = ColorOf(e.Id), Bag = e.Icon,
                    });
                return list;
            }
            if (cat == BagCategory.Collection)
            {
                foreach (var t in BagLayout.Collection(inv))
                    list.Add(new Entry
                    {
                        Key = "item:" + t.Id, Name = t.Found ? HikeFlyGame.ItemName(t.Id) : "???",
                        Status = t.Found ? ItemStatus.Owned : ItemStatus.Locked, StateText = Loc.Get(t.Found ? "V33L_BAG_AT_HOME" : "V33L_BAG_TO_FIND"),
                        Kg = 0f, Swatch = t.Found ? ColorOf(t.Id) : new Color(0.3f, 0.32f, 0.35f, 1f), Bag = t.Icon,
                    });
                return list;
            }
            foreach (var id in GearCompare.OwnedArticles(inv, cat))
            {
                var a = ShopCatalog.Get(id);
                var st = GearCompare.StatusOfArticle(inv, id);
                list.Add(new Entry
                {
                    Key = "art:" + id, Name = Loc.Get(a.NameKey), Status = st,
                    StateText = st == ItemStatus.Equipped ? UiTheme.StatusLabel(ItemStatus.Equipped) : Loc.Get("V33L_BAG_STORED"),
                    LongState = st == ItemStatus.Equipped ? Loc.Get("V33L_BAG_WORN_LONG") : Loc.Get("V33L_BAG_STORED_LONG"),
                    Detail = VariantText(a), Kg = a.WeightKg, Swatch = ArticleColor(id), Kit = CategoryIcon(cat),
                });
            }
            return list;
        }

        /// <summary>Précision d'un article sous son nom : taille et coloris (voile), coloris (vêtement).</summary>
        static string VariantText(ShopArticle a)
        {
            if (a.Colour != null) return a.WingSize + " · " + Loc.Get(a.ColourNameKey);
            if (a.Garment != null && a.ColourKey != "aucun") return Loc.Get(a.ColourNameKey);
            return "";
        }

        static IconKind CategoryIcon(BagCategory c)
        {
            switch (c)
            {
                case BagCategory.Wing: return IconKind.Takeoff;
                case BagCategory.Harness: return IconKind.Harness;
                case BagCategory.Rescue: return IconKind.Landing;
                case BagCategory.Helmet: return IconKind.Npc;
                case BagCategory.Clothing: return IconKind.Clothing;
                case BagCategory.Accessory: return IconKind.Settings;
                case BagCategory.Consumable: return IconKind.Energy;
                default: return IconKind.Star;
            }
        }

        // ------------------------------------------------------------------ catégories

        void BuildCategories(Inventory inv)
        {
            Clear(_cats);
            _catBtns.Clear();
            float y = 0f;
            foreach (var c in GearCompare.Order)
            {
                var cat = c;
                int n = Entries(inv, c).Count(e => e.Status != ItemStatus.Locked);
                var b = UiKit.Button(_cats, "", UiTheme.Size(TextSize.Body), TL, TL, new Vector2(0f, -y), new Vector2(CatW, CatH), () => SelectCategory(cat),
                                     TextAlignmentOptions.MidlineLeft);
                b.name = "cat:" + c;
                if (c == _cat) Widgets.CardTint(b, true);   // choisie : or réel, encre lisible
                else Widgets.ToggleStyle(b, false);
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                label.margin = new Vector4(40f, 0f, 40f, 0f);
                label.color = c == _cat ? UiTheme.Ink : UiTheme.TextPrimary;
                UiKit.SetText(label, Loc.Get(GearCompare.CategoryKey(c)));
                UiKit.Shrinkable(label, 0.75f);
                var icon = Widgets.Icon(b.transform, CategoryIcon(c), c == _cat ? UiTheme.Ink : UiTheme.TextPrimary, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                                        new Vector2(UiTheme.Space.Tight + 4f, 0f), new Vector2(20f, 20f));
                Widgets.FollowFocus(b, icon);
                UiKit.Label(b.transform, "Nombre", n.ToString(), UiTheme.Size(TextSize.Caption), c == _cat ? UiTheme.Ink : UiTheme.TextSecondary,
                            TextAlignmentOptions.MidlineRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-UiTheme.Space.Tight - 4f, 0f), new Vector2(32f, 24f));
                _catBtns.Add(b);
                y += CatH + UiTheme.Space.Tight;
            }
        }

        void SelectCategory(BagCategory c)
        {
            if (_cat == c) return;
            _cat = c;
            _sel = null;
            UiKit.SetText(_msg, "");
            Refresh();
            if (UiKit.KeyboardNav) Focus("cat:" + c);
        }

        /// <summary>Captures et outils : choisit une catégorie par son nom (« Wing », « Harness »…).</summary>
        void SelectCategoryNamed(string name)
        {
            if (Enum.TryParse(name, out BagCategory c)) { _cat = c; _sel = null; Refresh(); }
        }

        // ------------------------------------------------------------------ cartes des objets

        void BuildGrid(List<Entry> entries)
        {
            Clear(_grid);
            _cards.Clear();
            float kg = 0f;
            foreach (var e in entries) if (e.Status == ItemStatus.Equipped || e.Status == ItemStatus.Owned && _cat == BagCategory.Consumable) kg += e.Kg;
            int have = entries.Count(e => e.Status != ItemStatus.Locked);
            UiKit.SetText(_gridHead, _cat == BagCategory.Collection
                ? Loc.F("INV_COLLECTION", have, entries.Count) + "   ·   " + Loc.Get("INV_SHOWCASE_NOTE")
                : Loc.F("V33L_BAG_CAT_SUMMARY", Loc.Get(GearCompare.CategoryKey(_cat)), have, N(kg, 1)));
            if (entries.Count == 0)
            {
                var empty = Widgets.Paragraph(_grid, "Vide", TextSize.Body, TL, TL, new Vector2(UiTheme.Space.Tight, -UiTheme.Space.Tight), GridW - 48f, UiTheme.TextSecondary);
                UiKit.SetText(empty, Loc.Get(_cat == BagCategory.Consumable ? "INV_EMPTY" : "V33L_BAG_EMPTY_CAT"));
            }
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                float x = UiTheme.Space.Tight + (i % 2) * (CardW + UiTheme.Space.Default);
                float y = UiTheme.Space.Tight + (i / 2) * (CardH + UiTheme.Space.Default);
                _cards.Add(Card(e, new Vector2(x, -y)));
            }
            int rows = (entries.Count + 1) / 2;
            _grid.sizeDelta = new Vector2(_grid.sizeDelta.x, Mathf.Max(BodyH - 48f, UiTheme.Space.Tight + rows * (CardH + UiTheme.Space.Default)));
        }

        /// <summary>Carte d'objet : vignette (coloris et icône), nom (deux lignes), pastille d'état, poids à droite.</summary>
        Button Card(Entry e, Vector2 pos)
        {
            string key = e.Key;
            bool selected = key == _sel;
            var b = UiKit.Button(_grid, "", UiTheme.Size(TextSize.Body), TL, TL, pos, new Vector2(CardW, CardH), () => Select(key));
            b.name = key;
            Widgets.CardTint(b, selected);
            var rt = (RectTransform)b.transform;
            // Vignette : pastille du coloris, icône claire ou sombre selon la couleur (contraste).
            var sw = UiKit.Box(rt, "Coloris", e.Status == ItemStatus.Locked ? UiTheme.Inset : e.Swatch, TL, TL,
                               new Vector2(UiTheme.Space.Tight, -UiTheme.Space.Tight), new Vector2(40f, 40f));
            sw.raycastTarget = false;
            float lum = 0.3f * e.Swatch.r + 0.59f * e.Swatch.g + 0.11f * e.Swatch.b;
            Color ink = e.Status == ItemStatus.Locked ? UiTheme.TextMuted : lum > 0.55f ? UiTheme.Ink : Color.white;
            if (e.Kit.HasValue) Widgets.Icon(sw.transform, e.Kit.Value, ink, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f)).raycastTarget = false;
            else AddIcon(sw.transform, e.Bag, e.Status == ItemStatus.Locked ? UiTheme.TextMuted : Lighten(e.Swatch), 32f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            var name = UiKit.Label(rt, "Titre", e.Name, UiTheme.Size(TextSize.Body), selected ? UiTheme.Ink : UiTheme.TextPrimary, TextAlignmentOptions.TopLeft,
                                   TL, TL, new Vector2(56f, -UiTheme.Space.Tight), new Vector2(CardW - 64f, 48f), false);
            name.textWrappingMode = TextWrappingModes.Normal;
            name.overflowMode = TextOverflowModes.Ellipsis;
            name.lineSpacing = -8f;
            UiKit.Shrinkable(name, 0.8f);
            Widgets.StatusChip(rt, e.Status, e.StateText, TL, TL, new Vector2(UiTheme.Space.Tight, -64f), 128f);
            string kg = e.Count > 1 ? "×" + e.Count : e.Kg > 0f ? N(e.Kg, 1) + " kg" : "";
            if (kg != "")
                UiKit.Label(rt, "Poids", kg, UiTheme.Size(TextSize.Caption), selected ? UiTheme.Ink : UiTheme.TextSecondary, TextAlignmentOptions.MidlineRight,
                            TL, TL, new Vector2(CardW - 64f - UiTheme.Space.Tight, -64f), new Vector2(64f, 24f), false);
            UiKit.AddScrollFollow(b, _gridScroll);
            return b;
        }

        void Select(string key)
        {
            _sel = key;
            UiKit.SetText(_msg, "");
            Refresh();
        }

        /// <summary>Choisit un objet du sac (consommable ou collection) : sa catégorie s'ouvre.</summary>
        void SelectItem(string id)
        {
            var kind = ItemCatalog.Get(id).Kind;
            _cat = GearCompare.CategoryOf(kind);
            Select("item:" + id);
        }

        /// <summary>Choisit un article possédé : sa catégorie s'ouvre et l'aperçu le montre sur le pilote.</summary>
        void SelectArticle(string id)
        {
            if (!ShopCatalog.Exists(id)) return;
            _cat = GearCompare.CategoryOf(ShopCatalog.SlotOf(id));
            Select("art:" + id);
        }

        // ------------------------------------------------------------------ fiche

        void BuildFiche(Inventory inv, Entry e)
        {
            Clear(_fiche);
            _actions.Clear();
            var actionsRoot = _fiche.parent.parent.Find("Actions");
            if (actionsRoot != null)
            {
                actionsRoot.name = "Actions (ancienne)";
                actionsRoot.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(actionsRoot.gameObject);
                else UnityEngine.Object.DestroyImmediate(actionsRoot.gameObject);
            }
            if (e == null) { _fiche.sizeDelta = new Vector2(_fiche.sizeDelta.x, 8f); return; }
            float w = FicheW - Pad - 24f;
            float y = 0f;
            y = Para(e.Name, TextSize.Heading, UiTheme.Accent, y, w);
            Widgets.StatusChip(_fiche, e.Status, e.LongState ?? e.StateText, TL, TL, new Vector2(0f, -y), w);
            y += 24f + UiTheme.Space.Tight;
            string art = Article(e.Key), item = ItemId(e.Key);
            if (art != null)
            {
                var a = ShopCatalog.Get(art);
                string line = (string.IsNullOrEmpty(e.Detail) ? "" : e.Detail + "\n") + Loc.F("V33L_BAG_WEIGHT_LINE", N(a.WeightKg, 1))
                              + "\n" + Loc.F("V33L_BAG_LEVEL", Loc.Get(GearLevels.LevelKey(GearLevels.LevelOf(a))));
                y = Para(line, TextSize.Caption, UiTheme.TextSecondary, y, w);
                if (a.IsWing) y = Para(Loc.F("V33L_BAG_WING_LINE", ShopCatalog.WingSpecOf(art).Certification, N(ShopCatalog.WingSpecOf(art).TargetGlide, 1),
                                             GameSettings.SpeedText(ShopCatalog.WingSpecOf(art).TargetTrimKmh / 3.6f)), TextSize.Caption, UiTheme.TextSecondary, y, w);
                // Comparaison avec l'article porté au même emplacement : d'abord (c'est ce qui aide à choisir), puis l'effet.
                string worn = a.IsAccessory ? null : inv.Worn(a.Slot);
                var rows = GearCompare.Rows(worn, art);
                if (worn != null && worn != art)
                {
                    y = Para(Loc.F("V33L_BAG_COMPARE", HikeFlyGame.ArticleName(worn)), TextSize.Caption, UiTheme.Accent, y + UiTheme.Space.Tight, w);
                    foreach (var row in rows) y = CompareLine(row, y, w);
                    y += UiTheme.Space.Tight;
                }
                else if (!a.IsAccessory) y = Para(Loc.Get("V33L_BAG_WORN_NOTE"), TextSize.Caption, UiTheme.TextSecondary, y, w);
                if (a.Slot == ShopSlot.Harness || a.IsAccessory) y = Para(ShopWindow.EffectText(a), TextSize.Caption, UiTheme.TextSecondary, y, w);
                if (a.IsWing) y = Para(ValleyBootstrap.MassLine(inv), TextSize.Caption, UiTheme.TextSecondary, y + UiTheme.Space.Tight, w);
                // Équiper : seulement un article rangé (pas un accessoire, toujours actif).
                if (!a.IsAccessory && !IsWorn(inv, art))
                {
                    string chosen = art;
                    AddAction(Loc.Get("SHOP_EQUIP"), Role.Primary, () => EquipArticle(chosen), 0, 1);
                }
            }
            else if (item != null)
            {
                var d = ItemCatalog.Get(item);
                bool found = e.Status != ItemStatus.Locked;
                var box = UiKit.Box(_fiche, "Dessin", UiTheme.Inset, TL, TL, new Vector2(0f, -y), new Vector2(w, 64f));
                AddIcon(box.transform, BagLayout.IconOf(item), found ? Lighten(ColorOf(item)) : UiTheme.TextMuted, 48f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
                y += 64f + UiTheme.Space.Tight;
                if (!found) y = Para(Loc.Get("V33L_BAG_TO_FIND_NOTE"), TextSize.Caption, UiTheme.TextSecondary, y, w);
                else if (d.Kind == ItemKind.Collection) y = Para(Loc.Get("INV_SHOWCASE_NOTE"), TextSize.Caption, UiTheme.TextSecondary, y, w);
                else
                {
                    int n = Math.Max(1, inv.Count(item));
                    y = Para(Loc.F("INV_QTY", n), TextSize.Body, UiTheme.TextPrimary, y, w);
                    y = Para(Loc.Get(ItemCatalog.DescKey(item)), TextSize.Caption, UiTheme.TextSecondary, y, w);
                    y = Para(Loc.F("INV_KG_UNIT", N(d.Weight, 2)) + "   ·   " + Loc.F("INV_KG_TOTAL", N(d.Weight * n, 2)), TextSize.Caption, UiTheme.TextSecondary, y, w);
                    y = Para(d.Sell > 0 ? Loc.F("INV_SELL_UNIT", d.Sell) : Loc.Get("INV_NOT_SOLD"), TextSize.Caption, UiTheme.TextSecondary, y, w);
                    string id = item;
                    if (d.Energy.HasValue) AddAction(Loc.Get("INV_USE"), Role.Primary, () => UseItem(id), 0, 2);
                    AddAction(Loc.Get("INV_DROP"), Role.Normal, () => DropItem(id), d.Energy.HasValue ? 1 : 0, d.Energy.HasValue ? 2 : 1);
                }
            }
            _fiche.sizeDelta = new Vector2(_fiche.sizeDelta.x, Mathf.Max(y, 8f));
            // Zone de la fiche : jusqu'à 16 px du bas du cadre, ou 16 px au-dessus des boutons d'action (V33-LISIBILITE : la
            // fin du texte était cachée sous une zone vide).
            float viewH = BodyH - 2f * Pad - (_actions.Count > 0 ? 40f + Pad : 0f);
            _ficheView.sizeDelta = new Vector2(_ficheView.sizeDelta.x, viewH);
            _ficheScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>Une ligne de comparaison : « Finesse  9,2 → 10,2  ↑ mieux » ; couleur ET mot (mieux, moins bien, pareil).</summary>
        float CompareLine(CompareRow r, float y, float w)
        {
            string cur = r.CurrentText ?? Value(r, r.Current), cand = r.CandidateText ?? Value(r, r.Candidate);
            if (r.LabelKey == "V33L_CMP_LEVEL")
            {
                cur = Loc.Get(GearLevels.LevelKey((GearLevel)(int)r.Current));
                cand = Loc.Get(GearLevels.LevelKey((GearLevel)(int)r.Candidate));
            }
            string arrow = r.Direction > 0 ? "↑" : r.Direction < 0 ? "↓" : "=";
            string word = r.Trend == CompareTrend.Better ? Loc.Get("V33L_CMP_BETTER") : r.Trend == CompareTrend.Worse ? Loc.Get("V33L_CMP_WORSE")
                        : r.Trend == CompareTrend.Neutral ? Loc.Get(r.Direction > 0 ? "V33L_CMP_HARDER" : "V33L_CMP_EASIER") : Loc.Get("V33L_CMP_SAME");
            Color c = r.Trend == CompareTrend.Better ? UiTheme.Status(ItemStatus.Recommended) : r.Trend == CompareTrend.Worse ? UiTheme.Status(ItemStatus.Failed)
                    : UiTheme.TextSecondary;
            // Deux lignes : la caractéristique et les valeurs (avant → après), puis le sens écrit (flèche et mot), en couleur.
            var l = UiKit.Label(_fiche, "Comparaison", Loc.Get(r.LabelKey), UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft,
                                TL, TL, new Vector2(0f, -y), new Vector2(w * 0.4f, 24f), false);
            UiKit.Shrinkable(l, 0.8f);
            var v = UiKit.Label(_fiche, "Valeurs", cur + " → " + cand, UiTheme.Size(TextSize.Caption), UiTheme.TextPrimary, TextAlignmentOptions.MidlineRight,
                                TL, TL, new Vector2(w * 0.4f, -y), new Vector2(w * 0.6f, 24f), false);
            UiKit.Shrinkable(v, 0.8f);
            var t = UiKit.Label(_fiche, "Sens", arrow + " " + word, UiTheme.Size(TextSize.Caption), c, TextAlignmentOptions.MidlineRight,
                                TL, TL, new Vector2(0f, -(y + 24f)), new Vector2(w, 24f), false);
            UiKit.Shrinkable(t, 0.8f);
            return y + 48f + UiTheme.Space.Tight;
        }

        static string Value(CompareRow r, float v)
            => r.IsSpeed ? GameSettings.SpeedText(v / 3.6f) : N(v, r.Digits) + r.Unit;

        /// <summary>Paragraphe de la fiche à la hauteur de son texte ; renvoie la position sous lui (8 px).</summary>
        float Para(string text, TextSize size, Color color, float y, float w)
        {
            if (string.IsNullOrEmpty(text)) return y;
            var p = Widgets.Paragraph(_fiche, "Texte", size, TL, TL, new Vector2(0f, -y), w, color);
            UiKit.SetText(p, text);
            p.ForceMeshUpdate();
            float h = Mathf.Ceil(Mathf.Max(24f, p.preferredHeight) / 8f) * 8f;
            p.rectTransform.sizeDelta = new Vector2(w, h);
            return y + h + UiTheme.Space.Tight;
        }

        /// <summary>Bouton d'action fixé en bas de la fiche (hors défilement) : `index` sur `count` colonnes.</summary>
        void AddAction(string label, Role role, Action click, int index, int count)
        {
            var ficheC = _ficheView.parent;
            var root = ficheC.Find("Actions") as RectTransform;
            if (root == null) root = UiKit.Obj(ficheC, "Actions", TL, TL, new Vector2(Pad, -(BodyH - Pad - 40f)), new Vector2(FicheW - 2f * Pad, 40f));
            float w = (FicheW - 2f * Pad - (count - 1) * UiTheme.Space.Tight) / count;
            var b = Widgets.Button(root, label, role, TL, TL, new Vector2(index * (w + UiTheme.Space.Tight), 0f), new Vector2(w, 40f), click, TextSize.Body);
            b.name = "action:" + label;
            _actions.Add(b);
        }

        // ------------------------------------------------------------------ aperçu 3D et essai

        /// <summary>L'aperçu montre l'article essayé, sinon l'article choisi, sur le pilote (tenue portée pour le reste) ; un
        /// objet du sac : la tenue portée, pilote entier.</summary>
        void UpdatePreview()
        {
            if (_stage == null || !_stage.Alive) return;
            var inv = _game.Inv;
            string art = _trial ?? Article(_sel);
            var shot = art != null ? GearPreview.ZoneShotOf(ShopCatalog.SlotOf(art)) : GearShot.Pilot;
            _stage.SetVisible(true);
            _stage.Show(GearLook.PreviewLook(inv, art), shot);
            _stage.Tick(0f);
        }

        /// <summary>« Essayer » : l'aperçu garde cet article sur le pilote ; « Arrêter l'essai » revient à l'objet choisi.</summary>
        void ToggleTry()
        {
            _trial = _trial == null ? Article(_sel) : null;
            UiKit.SetText(_msg, _trial != null ? Loc.Get("V33L_BAG_TRY_NOTE") : "");
            _msg.color = UiTheme.TextSecondary;
            Refresh();
        }

        // ------------------------------------------------------------------ actions

        void UseItem(string id)
        {
            _game.UseItem(id);
            UiKit.SetText(_msg, "");
            Refresh();
        }

        void DropItem(string id)
        {
            UiKit.SetText(_msg, _game.DropItem(id));
            _msg.color = UiTheme.TextSecondary;
            Refresh();
        }

        void ApplyAdvice()
        {
            UiKit.SetText(_msg, _game.ApplyAdvice());
            _msg.color = UiTheme.Status(ItemStatus.Done);
            Refresh();
        }

        void EquipArticle(string id)
        {
            var msg = _game.EquipArticle(id);
            _trial = null;
            UiKit.SetText(_msg, msg);
            _msg.color = IsWorn(_game.Inv, id) ? UiTheme.Status(ItemStatus.Done) : Warn;
            Refresh();
        }

        // ------------------------------------------------------------------ navigation

        void FocusFirstCard()
        {
            var b = _cards.FirstOrDefault(c => c.name == _sel) ?? _cards.FirstOrDefault();
            if (b != null) HikeFlyUi.Focus(b.gameObject);
            else if (_catBtns.Count > 0) HikeFlyUi.Focus(_catBtns[(int)Array.IndexOf(GearCompare.Order, _cat)].gameObject);
        }

        /// <summary>Catégories en colonne ; cartes en deux colonnes ; la carte de gauche revient à la catégorie, celle de
        /// droite va à l'essai puis aux actions de la fiche ; « Fermer » et la recommandation au bout.</summary>
        void LinkAll()
        {
            int ci = Array.IndexOf(GearCompare.Order, _cat);
            Selectable firstCard = _cards.Count > 0 ? _cards[0] : null;
            Selectable right = _try.interactable ? _try : _actions.Count > 0 ? _actions[0] : (Selectable)_close;
            for (int i = 0; i < _catBtns.Count; i++)
                UiKit.Link(_catBtns[i], i > 0 ? _catBtns[i - 1] : _applyAdvice, i + 1 < _catBtns.Count ? _catBtns[i + 1] : _close, null, firstCard ?? right);
            for (int i = 0; i < _cards.Count; i++)
            {
                bool leftCol = i % 2 == 0;
                UiKit.Link(_cards[i],
                           i >= 2 ? _cards[i - 2] : (Selectable)_applyAdvice,
                           i + 2 < _cards.Count ? _cards[i + 2] : (Selectable)_close,
                           leftCol ? _catBtns[ci] : _cards[i - 1],
                           leftCol && i + 1 < _cards.Count ? _cards[i + 1] : right);
            }
            var selCard = _cards.FirstOrDefault(c => c.name == _sel) ?? firstCard;
            UiKit.Link(_try, _applyAdvice, _actions.Count > 0 ? _actions[0] : (Selectable)_close, selCard ?? _catBtns[ci], _actions.Count > 0 ? _actions[0] : null);
            for (int i = 0; i < _actions.Count; i++)
                UiKit.Link(_actions[i], _try, _close, i > 0 ? _actions[i - 1] : (_try.interactable ? (Selectable)_try : selCard), i + 1 < _actions.Count ? _actions[i + 1] : null);
            UiKit.Link(_close, _actions.Count > 0 ? _actions[0] : (Selectable)_try, null, selCard ?? _catBtns[ci], null);
            UiKit.Link(_applyAdvice, null, firstCard ?? _catBtns[0], null, null);
        }

        static string FocusKey()
        {
            var sel = UiKit.Events != null ? UiKit.Events.currentSelectedGameObject : null;
            return sel != null && sel.name.Contains(":") ? sel.name : null;
        }

        void Refocus(string key)
        {
            if (key == null) return;
            Focus(key);
        }

        void Focus(string key)
        {
            foreach (var b in _catBtns.Concat(_cards).Concat(_actions))
                if (b != null && b.name == key && b.interactable && b.gameObject.activeInHierarchy) { HikeFlyUi.Focus(b.gameObject); return; }
        }

        // ------------------------------------------------------------------ outils de mise en page

        /// <summary>Cadre du kit : filet fin et fond ; renvoie son conteneur (taille fixe).</summary>
        static RectTransform Frame(Transform parent, string name, Vector2 size, Vector2 pos, Color fill)
        {
            var container = UiKit.Obj(parent, name, TL, TL, pos, size);
            UiKit.Box(container, name + " filet", UiTheme.PanelEdge, TL, TL, new Vector2(-1f, 1f), size + new Vector2(2f, 2f)).raycastTarget = false;
            var fond = UiKit.Box(container, name + " fond", fill, TL, TL, Vector2.zero, size);
            UiKit.Stretch(fond.rectTransform);
            fond.raycastTarget = false;
            return container;
        }

        /// <summary>Zone défilante à taille fixe : masque, contenu en haut, barre fine à droite.</summary>
        static RectTransform Scroll(Transform parent, string name, Vector2 pos, Vector2 size, out RectTransform content, out ScrollRect sr, bool bar = true)
        {
            var view = UiKit.Obj(parent, name, TL, TL, pos, size);
            view.gameObject.AddComponent<RectMask2D>();
            var img = view.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.001f);
            content = UiKit.Obj(view, "Contenu", TL, TL, Vector2.zero, new Vector2(size.x - 8f, size.y));
            sr = view.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.viewport = view;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;
            if (!bar) return view;   // grille : défile à la molette et en suivant le focus (la barre sortait du cadre)
            sr.verticalScrollbar = UiKit.VScrollbar(parent, name + " barre", TL, TL, new Vector2(pos.x + size.x - 6f, pos.y), new Vector2(6f, size.y));
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return view;
        }

        static void Clear(Transform t)
        {
            var list = new List<GameObject>();
            foreach (Transform c in t) list.Add(c.gameObject);
            foreach (var go in list)
            {
                go.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(go);
                else UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>Icône dessinée du sac (BagIcons), au-dessus de son parent : taille fixe, teinte, ancre et position données.</summary>
        static void AddIcon(Transform parent, BagIcon icon, Color tint, float size, Vector2 anchor, Vector2 pivot, Vector2 pos)
        {
            var rt = UiKit.Obj(parent, "Icone", anchor, pivot, pos, new Vector2(size, size));
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = BagIcons.Get(icon);
            raw.color = tint;
            raw.raycastTarget = false;
        }

        string WindLine(GameReport r)
        {
            if (!r.HasAnemometer) return Loc.Get("INV_WIND_WINDSOCK");
            return Loc.F("INV_WIND", GameSettings.SpeedText(r.MeanKmh / 3.6f), GameSettings.SpeedText(r.GustKmh / 3.6f), Loc.Get("COMPASS_" + Anemometer.Point(r.BearingDeg)));
        }

        /// <summary>Coloris d'un objet du sac ou d'une vitrine (catalogue d'objets).</summary>
        static Color ColorOf(string id)
        {
            var c = ItemCatalog.Color(id);
            return new Color(c.X, c.Y, c.Z, 1f);
        }

        /// <summary>Coloris d'un article (premier de ses coloris) ; gris si l'article n'en a pas.</summary>
        static Color ArticleColor(string id)
        {
            if (!ShopCatalog.Exists(id)) return new Color(0.5f, 0.5f, 0.5f, 1f);
            var a = ShopCatalog.Get(id);
            if (a.Colors == null || a.Colors.Length == 0) return new Color(0.5f, 0.5f, 0.5f, 1f);
            var c = a.Colors[0];
            return new Color(c.X, c.Y, c.Z, 1f);
        }

        static Color Lighten(Color c) => Color.Lerp(c, Color.white, 0.45f);

        /// <summary>Noms des articles présents d'une ligne de conseil, séparés par « · ».</summary>
        static string AdviceLine(params string[] ids)
        {
            var parts = new List<string>();
            foreach (var id in ids)
            {
                string name = HikeFlyGame.ArticleName(id);
                if (!string.IsNullOrEmpty(name)) parts.Add(name);
            }
            return string.Join(" · ", parts);
        }

        static string N(float v, int digits)
        {
            string s = v.ToString("F" + digits, CultureInfo.InvariantCulture);
            return Loc.Code == "en" ? s : s.Replace('.', ',');
        }
    }
}
