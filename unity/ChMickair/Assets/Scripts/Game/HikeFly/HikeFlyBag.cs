using System;
using System.Collections.Generic;
using System.Globalization;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Le sac et l'équipement (touche I, à tout moment à pied) :
//  - le vent ici (anémomètre si on l'a, sinon la manche à air) et le verdict « décollable » avec la voile équipée ;
//  - la RECOMMANDATION (voile selon le vent, vêtements selon l'altitude et le froid), avec « Équiper » ;
//  - à gauche, le sac : utilitaires et matériel de marche (nombre, prix de revente, poids unitaire et total), objets de
//    collection trouvés (« ? ? ? » pour les autres), avec Utiliser (gourde, barre) et Abandonner (on le laisse sur place) ;
//  - à droite, l'équipement : pour chaque emplacement, les articles possédés (le porté est marqué ●), un clic équipe.
// Capacité du sac : Sac : X / 16 kg (mode limité). Clavier, manette et souris ; Échap ou I ferme.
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
        static readonly Color Head = new Color(0.7f, 0.85f, 1f);
        static readonly Color Gold = new Color(1f, 0.9f, 0.6f);
        static readonly Color Muted = new Color(1f, 1f, 1f, 0.5f);
        static readonly Color Good = new Color(0.6f, 1f, 0.7f);
        static readonly Color Warn = new Color(1f, 0.75f, 0.45f);
        const float ListW = 520f, ListH = 430f, ThumbW = 118f;

        static readonly ShopSlot[] EquipRows =
        {
            ShopSlot.Wing, ShopSlot.Harness, ShopSlot.Jacket, ShopSlot.Helmet, ShopSlot.Gloves,
            ShopSlot.Pants, ShopSlot.Shoes, ShopSlot.Softshell,
        };

        readonly HikeFlyGame _game;
        readonly RectTransform _dim, _panel, _list, _equip;
        /// <summary>Article du sac sélectionné dans l'équipement (son bouton « S'équiper » le porte).</summary>
        string _selArticle;
        readonly TextMeshProUGUI _title, _wind, _verdict, _advice, _capacity, _msg;
        readonly ScrollRect _scroll, _equipScroll;
        const int EquipPerRow = 1;   // v24 : un article par ligne, pleine largeur (3 par rangée se chevauchaient : noms longs)
        const float EquipW = 470f;
        readonly Button _close, _applyAdvice;
        float _liveT;
        // v24 : navigation du sac. Une colonne ↓↑ dans l'ordre (Utiliser, Jeter, ligne suivante…), Utiliser ↔ Jeter à gauche et
        // à droite ; le focus revient sur le même bouton après une reconstruction (`_built`, noms « use: », « drop: », « pick: », « equip: »).
        readonly List<Selectable> _listButtons = new List<Selectable>();
        readonly List<Selectable[]> _listPairs = new List<Selectable[]>();
        readonly List<Button> _built = new List<Button>();

        public HikeFlyBag(HikeFlyGame game, HikeFlyUi ui)
        {
            _game = game;
            _dim = HikeFlyUi.Dim(ui.Root, "Fond du sac");
            _panel = ui.Panel("Sac", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, 1080f, 8f, 20);
            _title = HikeFlyUi.Text(_panel, "", 22f, Gold);
            // Conseil : vent ici, verdict, recommandation (la mise à jour du vent est en direct, sans reconstruire).
            var advicePanel = HikeFlyUi.Column(_panel, "Conseil", 4f);
            _wind = HikeFlyUi.Paragraph(advicePanel, "", 15f, UiKit.Soft);
            _verdict = HikeFlyUi.Paragraph(advicePanel, "", 17f, Gold);
            _advice = HikeFlyUi.Paragraph(advicePanel, "", 15f, UiKit.Soft);
            var adviceRow = HikeFlyUi.Row(_panel, "Conseil bouton", 10f);
            _applyAdvice = HikeFlyUi.MakeButton(adviceRow, "", ApplyAdvice, 15f, 34f, TextAlignmentOptions.Center, 300f);
            _msg = HikeFlyUi.Text(adviceRow, "", 14f, Warn);
            _msg.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var body = HikeFlyUi.Row(_panel, "Corps", 20f);
            // Gauche : le sac, défilant.
            var left = HikeFlyUi.Column(body, "Sac", 6f);
            left.gameObject.AddComponent<LayoutElement>().preferredWidth = ListW;
            _capacity = HikeFlyUi.Text(left, "", 15f, Head);
            _scroll = Scroll(left, ListW, ListH, out _list);
            // Droite : l'équipement par emplacement.
            var right = HikeFlyUi.Column(body, "Equipement", 6f);
            right.gameObject.AddComponent<LayoutElement>().preferredWidth = 470f;
            HikeFlyUi.Text(right, Loc.Get("INV_EQUIP_TITLE"), 17f, Head);
            _equipScroll = Scroll(right, 470f, ListH, out _equip);   // v17 : défilant, comme le sac (plus de limite à 4 articles)

            _close = HikeFlyUi.MakeButton(_panel, "", () => _game.CloseWindow(), 16f, 36f, TextAlignmentOptions.Center);
            SetVisible(false);
        }

        public bool Visible => _panel.gameObject.activeSelf;

        /// <summary>Panneau de la fenêtre (v23 : garde du focus clavier dans HikeFlyGame).</summary>
        public RectTransform Panel => _panel;

        public void SetVisible(bool on)
        {
            _dim.gameObject.SetActive(on);
            _panel.gameObject.SetActive(on);
            if (on)
            {
                Refresh();
                if (!HikeFlyUi.FocusFirst(_list)) HikeFlyUi.FocusFirst(_panel);
            }
        }

        /// <summary>Mise à jour du vent et du verdict, en direct (toutes les demi-secondes, sans reconstruire la liste).</summary>
        public void Tick(float dt)
        {
            if (!Visible) return;
            _liveT -= dt;
            if (_liveT > 0f) return;
            _liveT = 0.5f;
            LiveWind();
        }

        void LiveWind()
        {
            var r = _game.Report();
            UiKit.SetText(_wind, WindLine(r));
            // Verdict de décollage : seulement avec l'anémomètre (sans lui, la manche à air suffit à se renseigner).
            UiKit.SetText(_verdict, r.HasAnemometer ? Loc.F("INV_VERDICT", Loc.Get(LaunchAdvice.Key(r.Verdict))) : "");
            _verdict.color = r.Verdict == LaunchAdviceVerdict.Ok ? Good : Warn;
        }

        /// <summary>Reconstruit le contenu (ouverture, achat, équipement, abandon, utilisation, vente, langue).</summary>
        public void Refresh()
        {
            if (!Visible) return;
            var inv = _game.Inv;
            var r = _game.Report();
            string weight = inv.Mode == InventoryMode.Backpack
                ? "   ·   " + Loc.F("INV_WEIGHT", N(inv.PackKg(), 1), (int)Inventory.MaxPackKg)
                : "   ·   " + Loc.Get("INV_WEIGHT_FREE");
            _title.text = Loc.Get("INV_TITLE") + "   ·   " + HikeFlyGame.CoinsText(inv.Coins);
            _capacity.text = Loc.Get("INV_BAG") + weight;
            HikeFlyUi.SetLabel(_close, Loc.Get("INV_CLOSE"));

            LiveWind();
            var adv = r.Advice;
            // Aucune voile possédée ne convient à ce vent (v21) : la ligne dit quelle voile essayer à la boutique (action proposée).
            // v25 : jamais une voile déjà possédée ; si aucune voile neuve ne convient non plus, la ligne le dit sans la nommer.
            string wingAdvice = adv.WingFits ? HikeFlyGame.ArticleName(adv.Wing)
                : adv.ShopWing == null ? Loc.Get("WING_NONE_FITS_SHORT")
                : Loc.F("WING_TRY_SHOP", Loc.Get(ShopCatalog.Get(adv.ShopWing).NameKey));
            // Les lignes de tenue ne gardent que les articles présents, séparés par « · » (v21) : jamais de « , , » ni de « · » vide.
            UiKit.SetText(_advice, Loc.F("INV_ADVICE", wingAdvice, HikeFlyGame.ArticleName(adv.Harness),
                                         AdviceLine(adv.Jacket, adv.Helmet, adv.Gloves), AdviceLine(adv.Pants, adv.Shoes, adv.Softshell)));
            HikeFlyUi.SetLabel(_applyAdvice, Loc.Get("INV_ADVICE_APPLY"));
            UiKit.SetText(_msg, "");

            string keep = FocusKey();
            HikeFlyUi.Clear(_list);
            _listButtons.Clear();
            _listPairs.Clear();
            _built.Clear();
            BuildItems(inv);
            LinkList();
            HikeFlyUi.Clear(_equip);
            BuildEquipment(inv);
            Refocus(keep);
        }

        /// <summary>Nom du bouton qui a le focus, s'il en a un du sac (v24).</summary>
        static string FocusKey()
        {
            var sel = UiKit.Events != null ? UiKit.Events.currentSelectedGameObject : null;
            return sel != null && sel.name.Contains(":") ? sel.name : null;
        }

        /// <summary>Rend le focus au bouton de même nom après une reconstruction (sans effet s'il a disparu).</summary>
        void Refocus(string key)
        {
            if (key == null) return;
            foreach (var b in _built)
                if (b != null && b.name == key && b.interactable && b.gameObject.activeInHierarchy) { HikeFlyUi.Focus(b.gameObject); return; }
        }

        /// <summary>Navigation des lignes du sac : ↑↓ suivent l'ordre des boutons, ←→ relient Utiliser et Jeter.</summary>
        void LinkList()
        {
            if (_listButtons.Count == 0) return;
            UiKit.Column(_listButtons, null);
            foreach (var p in _listPairs) UiKit.LinkSide(p[0], p[1]);
        }

        string WindLine(GameReport r)
        {
            if (!r.HasAnemometer)
                return Loc.Get("INV_WIND_WINDSOCK");
            return Loc.F("INV_WIND", GameSettings.SpeedText(r.MeanKmh / 3.6f), GameSettings.SpeedText(r.GustKmh / 3.6f), Loc.Get("COMPASS_" + Anemometer.Point(r.BearingDeg)));
        }

        // ------------------------------------------------------------------ sac

        void BuildItems(Inventory inv)
        {
            // Utilitaires et matériel de marche : nombre, prix de revente, poids unitaire et total ; utiliser / abandonner.
            HikeFlyUi.Text(_list, Loc.Get("INV_BAG_ITEMS"), 16f, Head);
            bool any = false;
            foreach (var id in ItemCatalog.IdsOf(ItemKind.Utility))
            {
                int n = inv.Count(id);
                if (n == 0) continue;
                any = true;
                AddLine(inv, id, n);
            }
            foreach (var id in ItemCatalog.IdsOf(ItemKind.Gear))
            {
                if (!inv.HasGear(id)) continue;
                any = true;
                AddLine(inv, id, 1);
            }
            if (!any) HikeFlyUi.Text(_list, Loc.Get("INV_EMPTY"), 14f, Muted);

            // Vitrine « Collection » : les souvenirs trouvés (vendables), « ? ? ? » pour les autres. Rangés à la maison :
            // ils ne pèsent rien dans le sac.
            var collection = ItemCatalog.IdsOf(ItemKind.Collection);
            HikeFlyUi.Text(_list, Loc.F("INV_COLLECTION", inv.CollectionCount(), collection.Count), 16f, Gold);
            HikeFlyUi.Text(_list, Loc.Get("INV_SHOWCASE_NOTE"), 13f, Muted);
            foreach (var id in collection)
            {
                bool found = inv.Count(id) > 0;
                if (!found)
                {
                    HikeFlyUi.Text(_list, "? ? ?", 14f, new Color(1f, 1f, 1f, 0.3f));
                    continue;
                }
                AddLine(inv, id, 1, showcase: true);
            }
        }

        /// <summary>Une ligne d'objet : « nom ×n · revente · poids unitaire · total », puis Utiliser (si consommable) et Abandonner.
        /// Un objet invendable n'a pas de libellé de revente. Un objet de la vitrine (showcase) : « rangé à la maison », sans poids.</summary>
        void AddLine(Inventory inv, string id, int n, bool showcase = false)
        {
            var d = ItemCatalog.Get(id);
            // v24 : libellé pleine largeur, boutons dessous (le libellé « revente · poids · total » était coupé à côté d'eux).
            var line = HikeFlyUi.Column(_list, "Ligne", 3f);
            string sell = d.Sell > 0 ? "   ·   " + Loc.F("INV_SELL_UNIT", d.Sell) : "";
            string weight = showcase
                ? "   ·   " + Loc.Get("INV_AT_HOME")
                : "   ·   " + Loc.F("INV_KG_UNIT", N(d.Weight, 2)) + "   ·   " + Loc.F("INV_KG_TOTAL", N(d.Weight * n, 2));
            string info = HikeFlyGame.ItemName(id) + (n > 1 ? " ×" + n : "") + sell + weight;
            var label = HikeFlyUi.Text(line, info, 14f, Lighten(ColorOf(id)));
            label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            string item = id;
            Button use = null;
            var actions = HikeFlyUi.Row(line, "Actions", 6f);
            if (d.Energy.HasValue)
            {
                use = HikeFlyUi.MakeButton(actions, Loc.Get("INV_USE"), () => UseItem(item), 13f, 28f, TextAlignmentOptions.Center, 84f);
                use.name = "use:" + id;
                Track(use);
            }
            var drop = HikeFlyUi.MakeButton(actions, Loc.Get("INV_DROP"), () => DropItem(item), 13f, 28f, TextAlignmentOptions.Center, 104f);
            drop.name = "drop:" + id;
            Track(drop);
            if (use != null)
            {
                _listButtons.Add(use);
                _listPairs.Add(new Selectable[] { use, drop });
            }
            _listButtons.Add(drop);
        }

        void Track(Button b)
        {
            UiKit.AddScrollFollow(b, _scroll);
            _built.Add(b);
        }

        void TrackEquip(Button b)
        {
            UiKit.AddScrollFollow(b, _equipScroll);
            _built.Add(b);
        }

        void UseItem(string id)
        {
            _game.UseItem(id);
            UiKit.SetText(_msg, "");
        }

        void DropItem(string id)
        {
            string msg = _game.DropItem(id);
            UiKit.SetText(_msg, msg);
            _msg.color = Good;
            Refresh();
        }

        void ApplyAdvice()
        {
            UiKit.SetText(_msg, _game.ApplyAdvice());
            _msg.color = Good;
            Refresh();
        }

        // ------------------------------------------------------------------ équipement

        void BuildEquipment(Inventory inv)
        {
            foreach (var slot in EquipRows)
            {
                string worn = inv.Worn(slot);
                HikeFlyUi.Text(_equip, Loc.Get(SlotKey(slot)) + " : " + HikeFlyGame.ArticleName(worn), 14f, UiKit.Soft);
                // Tout ce qui est possédé est listé (v17) : une rangée par tranche de EquipPerRow articles, dans la liste défilante.
                RectTransform row = null;
                int shown = 0;
                foreach (var id in GearLoadout.OwnedOf(inv, slot))
                {
                    if (shown % EquipPerRow == 0) row = HikeFlyUi.Row(_equip, "Choix", 6f);
                    shown++;
                    string article = id;
                    bool on = id == worn, picked = id == _selArticle;
                    // Sélectionner ne porte rien : c'est « S'équiper » (ci-dessous) qui équipe l'article choisi.
                    var pick = HikeFlyUi.MakeButton(row, (on ? "● " : picked ? "› " : "") + HikeFlyGame.ArticleName(id), () => SelectArticle(article), 12f, 28f,
                                                    TextAlignmentOptions.Center, EquipW);
                    pick.name = "pick:" + id;
                    TrackEquip(pick);
                }
                if (_selArticle != null && ShopCatalog.Exists(_selArticle) && ShopCatalog.SlotOf(_selArticle) == slot
                    && inv.Owns(_selArticle) && worn != _selArticle)
                {
                    string chosen = _selArticle;
                    var equipRow = HikeFlyUi.Row(_equip, "S'equiper", 6f);
                    var equipBtn = HikeFlyUi.MakeButton(equipRow, Loc.Get("SHOP_EQUIP"), () => EquipArticle(chosen), 12f, 28f, TextAlignmentOptions.Center, EquipW);
                    equipBtn.name = "equip:" + chosen;
                    TrackEquip(equipBtn);
                }
            }
            var acc = GearLoadout.OwnedAccessories(inv);
            var names = new List<string>();
            foreach (var id in acc) names.Add(HikeFlyGame.ArticleName(id));
            HikeFlyUi.Text(_equip, Loc.Get("INV_ACCESSORIES") + " : " + (names.Count > 0 ? string.Join(", ", names.ToArray()) : Loc.Get("INV_NONE")),
                           14f, UiKit.Soft);
            // Masse en vol avec la voile portée, et la plage de PTV : hors plage, on le dit (sous-chargée ou surchargée).
            HikeFlyUi.Text(_equip, ValleyBootstrap.MassLine(inv), 14f, UiKit.Soft);
            string ptv = ValleyBootstrap.PtvWarning(inv);
            if (ptv != null) HikeFlyUi.Text(_equip, ptv, 14f, Warn);
        }

        /// <summary>Noms des articles présents d'une ligne de conseil (v21), séparés par « · ».</summary>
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

        /// <summary>Sélectionne un article du sac (› devant le nom) : il ne change pas l'équipement.</summary>
        void SelectArticle(string id)
        {
            _selArticle = id;
            UiKit.SetText(_msg, "");
            Refresh();
        }

        void EquipArticle(string id)
        {
            var msg = _game.EquipArticle(id);
            UiKit.SetText(_msg, msg);
            _msg.color = Warn;
            Refresh();
        }

        // ------------------------------------------------------------------ outils

        /// <summary>Liste défilante (molette, glisser, suivi du focus clavier).</summary>
        static ScrollRect Scroll(Transform parent, float w, float h, out RectTransform content)
        {
            var go = new GameObject("Liste", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            go.transform.SetParent(parent, false);
            var vp = (RectTransform)go.transform;
            vp.sizeDelta = new Vector2(w, h);
            // v24 : hauteur fixe dans la colonne (sinon le groupe de mise en page réduit la liste à 0 px et rien ne s'affiche).
            var fixedSize = go.AddComponent<LayoutElement>();
            fixedSize.preferredWidth = w; fixedSize.minWidth = w;
            fixedSize.preferredHeight = h; fixedSize.minHeight = h;
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.01f);
            go.GetComponent<Mask>().showMaskGraphic = false;
            content = HikeFlyUi.Column(go.transform, "Contenu", 4f);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, 0f);
            content.anchoredPosition = Vector2.zero;
            var sr = go.GetComponent<ScrollRect>();
            sr.viewport = vp;
            sr.content = content;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 28f;
            return sr;
        }

        static string SlotKey(ShopSlot slot)
        {
            switch (slot)
            {
                case ShopSlot.Wing: return "EQUIP_SLOT_WING";
                case ShopSlot.Harness: return "EQUIP_SLOT_HARNESS";
                case ShopSlot.Jacket: return "EQUIP_SLOT_JACKET";
                case ShopSlot.Helmet: return "EQUIP_SLOT_HELMET";
                case ShopSlot.Gloves: return "EQUIP_SLOT_GLOVES";
                case ShopSlot.Pants: return "EQUIP_SLOT_PANTS";
                case ShopSlot.Shoes: return "EQUIP_SLOT_SHOES";
                default: return "EQUIP_SLOT_SOFTSHELL";
            }
        }

        static Color ColorOf(string id)
        {
            var c = ItemCatalog.Color(id);
            return new Color(c.X, c.Y, c.Z, 1f);
        }

        static Color Lighten(Color c) => Color.Lerp(c, Color.white, 0.3f);

        static string N(float v, int digits)
        {
            string s = v.ToString("F" + digits, CultureInfo.InvariantCulture);
            return Loc.Code == "en" ? s : s.Replace('.', ',');
        }
    }
}
