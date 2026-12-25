using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChMickair.Game.Audio;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Shop;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChMickair.Game.UI
{
    // Partie « MainMenu.Gear.cs » de MainMenu (découpage du lot 0 : aucun changement de comportement).
    public sealed partial class MainMenu
    {
        static readonly string[] GearCatKeys = { "GEAR_CAT_WING", "GEAR_CAT_HARNESS", "GEAR_CAT_JACKET", "GEAR_CAT_HELMET", "GEAR_CAT_GLOVES", "GEAR_CAT_WALK", "GEAR_CAT_ACCESSORY" };

        static readonly float GearCatW = (ColW - 6f * 6f) / 7f;   // (non utilisé depuis la mise en rangées, v20)

        // Liste défilante (v17) : tout ce qui est possédé, sous le titre des catégories, au-dessus du bouton « S'équiper ».
        const float GearItemY = 104f, GearListH = 316f, GearListW = ColW - 12f;   // v20 : catégories sur deux rangées

        // Bloc 5 : vignettes de la liste plus grandes (rendu 3D de l'article, GearThumbs) : ligne de 48 px à 100 % (vignette 40),
        // 36 px au-delà (vignette 28 : la fiche doit tenir sous « S'équiper » à 125 / 150 %).
        static float GearItemH => 48f;
        static float GearItemStep => GearItemH + 4f;
        static float GearThumb => GearItemH - 8f;

        const float GearSwatchY = 432f, GearSwatchW = 40f, GearSwatchStep = 48f;


        static readonly GearShot[] GearViewShots = { GearShot.Pilot, GearShot.Outfit, GearShot.Wing, GearShot.Accessories };


        void BuildGear(RectTransform page)
        {
            _gearPage = page;
            _stage = GearPreview.Get("menu", StageOrigin, StageW, StageH, _owner.Cam);
            // Gauche : grand aperçu du pilote équipé (la voile quand la catégorie est la voile).
            // Gauche (v19) : boutons de vue et nom de l'article AU-DESSUS de l'image ; légendes sur des pastilles sombres dedans.
            var image = GearPreviewInput.Create(page, _stage);
            UiKit.Place(image.rectTransform, TL, TL, V(0f, 70f), new Vector2(ColW, 506f));
            // v20 : quatre vues dans la largeur de la colonne (pilote, tenue, voile, accessoires) ; « Dessous » à droite du nom.
            // Au-delà de 100 % (v20) : largeurs qui tiennent le libellé à 16 px (lisible), sans débordement.
            bool s = Stacked;
            string[] viewKeys = { s ? "GEAR_VIEW_WHOLE_SHORT" : "GEAR_VIEW_WHOLE", "GEAR_VIEW_OUTFIT", "GEAR_VIEW_WING", "GEAR_VIEW_ACC" };   // v25 : « Pilote » seul au-delà de 100 %
            // v25 : à 150 % les quatre onglets ont la même largeur à peu près (« Voile » était deux fois plus étroit).
            float[] viewW = s ? new[] { 88f, 96f, 88f, 156f } : new[] { 120f, 96f, 96f, 116f };   // v24 : « Accessoires » tient sur une ligne à 150 %
            float vx = 0f, vgap = 4f;
            for (int i = 0; i < viewKeys.Length; i++)
            {
                int idx = i;
                _gearViewBtns[i] = Btn(page, viewKeys[i], V(vx, 4f), new Vector2(viewW[i], 28f), 16f, false, () => PickGearView(GearViewShots[idx]));
                UiKit.Shrinkable(_gearViewBtns[i].GetComponentInChildren<TextMeshProUGUI>(), 0.6f, oneLine: true);   // v25 : une ligne ; bloc 5 : jamais de seconde ligne (150 %)
                vx += viewW[i] + vgap;
            }
            _gearName = UiKit.Label(page, "Nom de l'article", "", UiTheme.Size(TextSize.Body), UiTheme.Accent, TextAlignmentOptions.MidlineLeft, TL, TL, V(14f, 36f), new Vector2(262f, 26f), true);
            UiKit.Shrinkable(_gearName, 0.5f, oneLine: true);   // v25 : le nom tient sur une ligne (bloc 5 : même à 150 %, plancher 50 %)
            _gearUnder = UiKit.Button(page, "", 16f, TL, TL, V(280f, 36f), new Vector2(160f, 28f), ToggleGearUnder);
            // Légendes sur des pastilles sombres (lisibles sur la voile comme sur le fond) : poids du sac en haut, commandes en bas.
            UiKit.Box(page, "Pastille poids", UiKit.InsetFill, TL, TL, V(8f, 78f), new Vector2(ColW - 16f, 26f), UiKit.Rounded);
            _gearWeight = UiKit.Label(page, "Poids du sac", "", UiTheme.Size(TextSize.Caption), UiKit.Soft, TextAlignmentOptions.MidlineLeft, TL, TL, V(16f, 81f), new Vector2(ColW - 32f, 20f));
            UiKit.Shrinkable(_gearWeight, 0.6f, oneLine: true);   // bloc 5 : une ligne dans sa pastille, à 150 % aussi
            UiKit.Box(page, "Pastille commandes", UiKit.InsetFill, TL, TL, V(8f, 542f), new Vector2(ColW - 16f, 26f), UiKit.Rounded);
            _gearHint = UiKit.Label(page, "Indice apercu", "", UiTheme.Size(TextSize.Caption), UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(16f, 545f), new Vector2(ColW - 32f, 20f));
            UiKit.Shrinkable(_gearHint, 0.5f, oneLine: true);   // v24 : à 150 % la légende reste sur une ligne dans sa pastille
            _texts.Add((_gearHint, "PREVIEW_HINT"));

            // Droite : titre, catégories, liste (possédé seulement), coloris, fiche, message.
            Heading(page, "GEAR_TITLE", Col2, 0f, ColW);
            // Compteur de collection (v20) : articles achetables possédés sur le total, tous rayons confondus.
            _gearCollection = UiKit.Label(page, "Collection", "", UiTheme.Size(TextSize.Caption), UiKit.Soft, TextAlignmentOptions.MidlineRight, TL, TL, V(Col2 + ColW - 200f, 2f), new Vector2(200f, 22f));
            for (int i = 0; i < GearCatKeys.Length; i++)
            {
                int idx = i;
                var b = Btn(page, GearCatKeys[i], V(Col2, 38f), new Vector2(GearCatW, 32f), 16f, false, () => SetGearCat((GearCat)idx));
                _gearCatBtns[i] = b;
                _gearCatBars[i] = UiKit.Box(b.transform, "Soulignement", UiTheme.Accent, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(GearCatW, 3f), UiKit.Pixel);
            }
            LayoutGearCats();
            // Fiche (norme, performances, message) : à 100 % sous « S'équiper » ; au-delà, dans une zone défilante.
            RectTransform detail = page;
            Vector2 pN = V(Col2, 478f), pP = V(Col2, s ? 524f : 502f), pM = V(Col2, s ? 568f : 528f);
            _gearNorm = UiKit.Paragraph(detail, "Fiche", 16f, UiKit.Soft, TL, TL, pN, ColW);
            _gearNorm.lineSpacing = -2f;
            _gearPerf = UiKit.Paragraph(detail, "Fiche 2", 16f, UiKit.Soft, TL, TL, pP, ColW);
            _gearPerf.lineSpacing = -2f;
            _gearMsg = UiKit.Label(detail, "Message", "", 16f, Warn, TextAlignmentOptions.TopLeft, TL, TL, pM, new Vector2(ColW, ContentH - (s ? 568f : 528f)));
            _gearMsg.textWrappingMode = TextWrappingModes.Normal;   // la description de la radio sortait de l'écran : elle passe à la ligne
            UiKit.Shrinkable(_gearMsg, 0.55f);
            if (s)
            {
                UiKit.Resize(_gearNorm.rectTransform, new Vector2(ColW, 46f));   // bloc 5 : sous la barre de la zone défilante (rien de rogné à droite)
                UiKit.Resize(_gearPerf.rectTransform, new Vector2(ColW, 46f));
            }

            // Liste des articles possédés : zone défilante (molette, glisser, suivi du focus clavier).
            float listH = GearListH;   // au-delà de 100 % : liste de deux rangées (v25 : la fiche tient sous « S'équiper »)
            var viewport = UiKit.Obj(page, "Liste possedes", TL, TL, V(Col2, GearItemY), new Vector2(GearListW, listH));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            _gearContent = UiKit.Obj(viewport, "Contenu", TL, TL, Vector2.zero, new Vector2(GearListW, listH));
            _gearScroll = viewport.gameObject.AddComponent<ScrollRect>();
            ConfigureScroll(_gearScroll, _gearContent, viewport, GearItemStep);
            _gearBar = UiKit.VScrollbar(page, "Defilement possedes", TL, TL, V(Col2 + GearListW + 4f, GearItemY), new Vector2(6f, listH));
            _gearScroll.verticalScrollbar = _gearBar;
            _gearScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }


        /// <summary>Retire un objet d'interface : tout de suite hors jeu (captures), à la fin de l'image en jeu.</summary>
        static void Discard(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }


        void SetGearCat(GearCat cat)
        {
            _gearCat = cat;
            _gearSel = null;
            _gearViewPick = null;
            UiKit.SetText(_gearMsg, "");
            if (_gearContent != null) _gearContent.anchoredPosition = Vector2.zero;   // la liste repart du haut
            RefreshGear();
        }


        /// <summary>Reconstruit la liste (possédé seulement), les coloris, la fiche et l'aperçu de la catégorie.</summary>
        /// <summary>Onglets de catégorie (v20) : deux rangées (quatre, puis trois), largeur égale par rangée ; « Accessoires » et
        /// « Marche » ne se touchent plus, quelle que soit la langue.</summary>
        void LayoutGearCats()
        {
            int n = _gearCatBtns.Length;
            const float gap = 5f;
            for (int i = 0; i < n; i++)
            {
                int row = i < 4 ? 0 : 1;
                int col = row == 0 ? i : i - 4;
                int perRow = row == 0 ? 4 : n - 4;
                float w = (ColW - gap * (perRow - 1)) / perRow;
                float x = col * (w + gap);
                float y = 38f + row * 32f;
                if (_gearCatBtns[i] != null)
                {
                    var rt = (RectTransform)_gearCatBtns[i].transform;
                    UiKit.Move(rt, V(Col2 + x, y));
                    UiKit.Resize(rt, new Vector2(w, 28f));
                }
                if (_gearCatBars[i] != null) UiKit.Resize(_gearCatBars[i].rectTransform, new Vector2(w, 3f));
            }
        }


        void ToggleGearUnder()
        {
            if (GearShotNow() == GearShot.Wing) _stage.SetUnder(!_stage.Under);
            else SetPilotSex(PlayerInventory.Shared.PilotSex == PilotSex.Woman ? 0 : 1);
            RefreshGear();
        }


        void RefreshGear()
        {
            if (_stage == null || _gearCatBtns[0] == null) return;
            var inv = PlayerInventory.Shared;
            LayoutGearCats();
            // Compteur de collection (v21) : même compte que la boutique (voiles et vêtements, gratuits compris).
            GearLoadout.CollectionCount(inv, out int ownedArticles, out int totalArticles);
            UiKit.SetText(_gearCollection, Loc.F("GEAR_COLLECTION", ownedArticles, totalArticles));
            // Le focus clavier reste sur la même ligne après une action (équiper, changer de coloris).
            int focused = -1;
            var es = UiKit.Events;
            if (es != null && es.currentSelectedGameObject != null)
                for (int i = 0; i < _gearItems.Count; i++)
                    if (_gearItems[i] != null && _gearItems[i].gameObject == es.currentSelectedGameObject) focused = i;
            foreach (var o in _gearWidgets) Discard(o);
            _gearWidgets.Clear();
            _gearItems.Clear();
            _gearSwatches.Clear();

            for (int i = 0; i < _gearCatBtns.Length; i++)
            {
                bool on = i == (int)_gearCat;
                Widgets.ToggleStyle(_gearCatBtns[i], on);   // palette 60 / 30 / 10 : choisi = accent or sourd, les autres = ardoise
                _gearCatBars[i].color = on ? UiTheme.Accent : Color.clear;
            }

            string worn = null;
            // Ligne sélectionnée (essayée) ou article porté de la catégorie : fiche, description et aperçu la suivent (v18).
            string sel = GearSelection(inv);
            if (_gearCat == GearCat.Accessory)
            {
                // Accessoires : actifs dès qu'on les possède (anémomètre, vario, radio, GPS, lunettes, gourde).
                UiKit.SetText(_gearNorm, "");
                UiKit.SetText(_gearPerf, "");
                var owned = GearLoadout.OwnedAccessories(inv);
                for (int i = 0; i < owned.Count; i++)
                {
                    string id = owned[i];
                    AddItem(i, "●  " + Loc.Get(ShopCatalog.Get(id).NameKey) + "  ·  " + Loc.Get("SHOP_ACTIVE"), id, () => Note(Loc.Get(ShopCatalog.Get(id).DescKey), Good));
                }
                UiKit.SetText(_gearNorm, owned.Count == 0 ? Loc.Get("GEAR_EMPTY") : Loc.Get("GEAR_ACC_NOTE"));
            }
            else if (_gearCat == GearCat.Walk)
            {
                // Marche : pantalon, chaussures, veste softshell (un clic sélectionne ; le porté est marqué « Équipé »).
                UiKit.SetText(_gearNorm, Loc.Get("GEAR_WALK_NOTE"));
                UiKit.SetText(_gearPerf, "");
                int i = 0;
                foreach (var slot in new[] { ShopSlot.Pants, ShopSlot.Shoes, ShopSlot.Softshell })
                    foreach (var id in GearLoadout.OwnedOf(inv, slot))
                    {
                        string article = id;
                        AddItem(i++, GearLook.ArticleName(id), article, () => SelectGear(article), id == sel, inv.Worn(slot) == id);
                    }
                if (sel != null) UiKit.SetText(_gearNorm, Loc.Get(ShopCatalog.Get(sel).DescKey));
            }
            else
            {
                var slot = SlotOf(_gearCat);
                worn = inv.Worn(slot);
                var owned = new List<string>();
                foreach (var sl in SlotsOfCat(_gearCat)) owned.AddRange(GearLoadout.OwnedOf(inv, sl));
                for (int i = 0; i < owned.Count; i++)
                {
                    string id = owned[i];
                    // Une voile possédée se nomme avec son exemplaire (taille et coloris) : chacune se porte dans sa couleur.
                    AddItem(i, GearLook.ArticleName(id), id, () => SelectGear(id), id == sel, inv.Worn(ShopCatalog.SlotOf(id)) == id);
                }
                var a = ShopCatalog.Get(sel ?? worn);
                if (a.IsWing)
                {
                    var spec = ShopCatalog.WingSpecOf(a.Id);
                    UiKit.SetText(_gearNorm, Loc.F("GEAR_WING_NORM", spec.Certification, Dec(spec.FlatArea, 1), Dec(spec.FlatSpan, 1)));
                    UiKit.SetText(_gearPerf, Loc.F("GEAR_WING_PERF", Dec(spec.TargetTrimKmh, 0), Dec(spec.TargetTopKmh, 0), Dec(spec.TargetGlide, 1),
                                                  new string('●', a.Ease) + new string('○', 5 - a.Ease)));
                }
                else
                {
                    UiKit.SetText(_gearNorm, Loc.Get(a.DescKey));
                    UiKit.SetText(_gearPerf, "");
                }
            }
            // Pas de pastilles pour la voile : son coloris est celui de l'achat (on en achète un autre à la boutique).
            BuildEquipButton(inv);

            // Aperçu : la ligne sélectionnée (un essai), dans la vue choisie (la voile par défaut pour la catégorie voile).
            var shot = GearShotNow();
            _stage.Show(GearLook.PreviewLook(inv, sel), shot);
            UiKit.SetText(_gearName, sel != null && _gearCat != GearCat.Accessory ? GearLook.ArticleName(sel) : "");
            UiKit.Refit(_gearName);
            for (int i = 0; i < _gearViewBtns.Length; i++)
            {
                bool on = GearViewShots[i] == shot;
                if (_gearViewBtns[i] != null) Widgets.ToggleStyle(_gearViewBtns[i], on);
            }
            // Légende : commandes, et l'envergure réelle de la voile (la règle au sol la montre à l'échelle).
            UiKit.SetText(_gearHint, Loc.Get("PREVIEW_HINT") + (_stage.WingSpan > 0f && !Stacked ? "  ·  " + Loc.F("GEAR_SPAN", Dec(_stage.WingSpan, 1)) : ""));   // bloc 5 : à 125 / 150 % l'envergure (déjà dans la fiche) ne tient plus sur la ligne
            UiKit.Refit(_gearHint);
            // « Dessous » : seulement avec la voile (v20), libellé selon le côté montré.
            if (_gearUnder != null)
            {
                // Voile : dessus / dessous. Pilote et vêtements : homme / femme (recette du 23/12/2026 : choix introuvable en jeu).
                _gearUnder.gameObject.SetActive(shot != GearShot.Accessories);
                UiKit.SetText(_gearUnder.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get(
                    shot == GearShot.Wing ? (_stage.Under ? "GEAR_VIEW_TOP" : "GEAR_VIEW_UNDER")
                    : PlayerInventory.Shared.PilotSex == PilotSex.Woman ? "GEAR_TO_MAN" : "GEAR_TO_WOMAN"));
            }
            UiKit.SetText(_gearWeight, inv.Mode == InventoryMode.Backpack
                ? Loc.F("GEAR_WEIGHT", Dec(inv.PackKg(), 1), (int)Inventory.MaxPackKg)
                : Loc.Get("GEAR_WEIGHT_FREE"));
            UiKit.Refit(_gearWeight);

            // Navigation : catégories (gauche-droite ; haut : onglet ; bas : liste), liste en colonne, puis coloris en rangée.
            var catBtn = _gearCatBtns[(int)_gearCat];
            UiKit.Column(_gearItems, catBtn);
            UiKit.Resize(_gearContent, new Vector2(GearListW, Mathf.Max(1, _gearItems.Count) * GearItemStep));
            if (_gearItems.Count > 0 && _gearSwatches.Count > 0)
                UiKit.Link(_gearItems[_gearItems.Count - 1], _gearItems.Count > 1 ? _gearItems[_gearItems.Count - 2] : catBtn, _gearSwatches[0], null, null);
            for (int i = 0; i < _gearSwatches.Count; i++)
                UiKit.Link(_gearSwatches[i], _gearItems.Count > 0 ? _gearItems[_gearItems.Count - 1] : catBtn, null,
                           i > 0 ? _gearSwatches[i - 1] : null, i < _gearSwatches.Count - 1 ? _gearSwatches[i + 1] : null);
            for (int i = 0; i < _gearCatBtns.Length; i++)
                UiKit.Link(_gearCatBtns[i], _tabButtons[(int)Tab.Gear], _gearItems.Count > 0 ? _gearItems[0] : null,
                           i > 0 ? _gearCatBtns[i - 1] : null, i < _gearCatBtns.Length - 1 ? _gearCatBtns[i + 1] : null);
            _firstOf[(int)Tab.Gear] = catBtn;
            for (int i = 0; i < _gearViewBtns.Length; i++)
                if (_gearViewBtns[i] != null)
                    UiKit.Link(_gearViewBtns[i], null, _gearItems.Count > 0 ? _gearItems[0] : null,
                               i > 0 ? _gearViewBtns[i - 1] : null, i < _gearViewBtns.Length - 1 ? _gearViewBtns[i + 1] : null);
            UpdateNav();
            if (focused >= 0 && focused < _gearItems.Count && UiKit.Events != null && UiKit.KeyboardNav)
                UiKit.Events.SetSelectedGameObject(_gearItems[focused].gameObject);
        }


        static string Dec(float v, int digits)
        {
            string s = v.ToString("F" + digits, CultureInfo.InvariantCulture);
            return Loc.Code == "en" ? s : s.Replace('.', ',');
        }


        /// <summary>Emplacements d'une catégorie (v19) : la sellette regroupe la sellette et le secours.</summary>
        static ShopSlot[] SlotsOfCat(GearCat cat)
            => cat == GearCat.Harness ? new[] { ShopSlot.Harness, ShopSlot.Rescue }
             : cat == GearCat.Helmet ? new[] { ShopSlot.Helmet, ShopSlot.Headwear, ShopSlot.Neck }   // casque, casquette / bonnet, tour de cou (agent 3/3)
             : new[] { SlotOf(cat) };


        static bool InCat(GearCat cat, ShopSlot slot) => System.Array.IndexOf(SlotsOfCat(cat), slot) >= 0;


        static ShopSlot SlotOf(GearCat cat)
        {
            switch (cat)
            {
                case GearCat.Harness: return ShopSlot.Harness;
                case GearCat.Jacket: return ShopSlot.Jacket;
                case GearCat.Helmet: return ShopSlot.Helmet;
                case GearCat.Gloves: return ShopSlot.Gloves;
                default: return ShopSlot.Wing;
            }
        }


        /// <summary>Carte d'article de la liste (v31) : vignette du coloris à gauche, nom, « Équipé » à droite si porté.
        /// Choisie : accent doré (ToggleStyle du kit) ; sinon fond ardoise très discret.</summary>
        void AddItem(int index, string label, string article, Action onClick, bool selected = false, bool equipped = false)
        {
            float y = index * GearItemStep;   // dans la liste défilante
            var b = UiKit.Button(_gearContent, label, 16f, TL, TL, V(0f, y), new Vector2(GearListW, GearItemH), onClick, TextAlignmentOptions.MidlineLeft);
            UiKit.AddScrollFollow(b, _gearScroll);
            var text = b.GetComponentInChildren<TextMeshProUGUI>();
            text.margin = new Vector4(GearThumb + 18f, 0f, equipped ? (Stacked ? 128f : 96f) : 8f, 0f);   // bloc 5 : réserve du badge « Équipé » (plus large à 125 / 150 %)
            UiKit.Shrinkable(text, 0.55f, oneLine: true);   // v25 : une ligne par article ; bloc 5 : plancher 55 % (badge « Équipé » à droite)
            text.textWrappingMode = TextWrappingModes.NoWrap;      // v25 : jamais de seconde ligne coupée sous la rangée
            text.overflowMode = TextOverflowModes.Overflow;        // retour client du 14/12/2026 : plus de « … » (le nom se réduit jusqu'à 70 %)
            // Vignette (bloc 5) : rendu 3D de l'article dans son coloris (voile, sellette, vêtement…), dans un carré arrondi ; en attendant
            // son rendu (une par image), la couleur réelle de l'article tient la place (v31), jamais une case grise.
            var swatch = UiKit.Box(b.transform, "Vignette coloris", GearLook.ColorOf(article), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                                   new Vector2(8f, 0f), new Vector2(GearThumb, GearThumb), UiKit.Rounded);
            swatch.raycastTarget = false;
            var thumb = UiKit.Obj(swatch.transform, "Vignette 3D", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(GearThumb, GearThumb));
            var raw = thumb.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = Color.clear;
            var ready = GearThumbs.Request(PlayerInventory.Shared, article, _owner.Cam, t =>
            {
                if (raw == null) return;   // la ligne a été reconstruite entre-temps
                raw.texture = t;
                raw.color = Color.white;
                if (swatch != null) swatch.color = Color.clear;
            });
            if (ready != null) { raw.texture = ready; raw.color = Color.white; swatch.color = Color.clear; }
            // Carte : fond discret ; choisie : accent doré. Porté : badge « Équipé », à droite.
            if (selected) Widgets.ToggleStyle(b, true);
            else UiKit.Tint(b, UiTheme.Inset, UiTheme.GhostHigh, UiTheme.GhostPress);
            if (equipped)
                _gearWidgets.Add(UiKit.Label(b.transform, "Badge équipé", Loc.Get("SHOP_WORN_NOW"), UiTheme.Size(TextSize.Caption), selected ? UiTheme.Ink : Good, TextAlignmentOptions.MidlineRight,
                                             new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(Stacked ? 116f : 110f, 22f), true).gameObject);
            _gearWidgets.Add(b.gameObject);
            _gearItems.Add(b);
        }


        /// <summary>Cadrage de l'aperçu : la vue choisie à la main, sinon la voile (catégorie voile) ou le pilote entier.</summary>
        GearShot GearShotNow() => _gearViewPick ?? (_gearCat == GearCat.Wing ? GearShot.Wing
                                                    : _gearCat == GearCat.Accessory ? GearShot.Accessories
                                                    : _gearCat == GearCat.Harness ? GearShot.Harness   // v23 : sellette
                                                    : GearPreview.ZoneShotOf(SlotShown()));   // recette du 23/12/2026 : zoom sur le vêtement choisi

        /// <summary>Emplacement montré par l'aperçu : celui de l'article choisi, sinon celui de la catégorie.</summary>
        ShopSlot SlotShown()
        {
            string sel = GearSelection(PlayerInventory.Shared);
            return sel != null ? ShopCatalog.SlotOf(sel) : SlotOf(_gearCat);
        }


        void PickGearView(GearShot shot)
        {
            _gearViewPick = shot;
            RefreshGear();
        }


        /// <summary>Article sélectionné de la catégorie, essayé dans l'aperçu ; sans sélection, le porté. Null : rien à équiper
        /// (accessoires, ou catégorie Marche sans sélection).</summary>
        string GearSelection(Inventory inv)
        {
            if (_gearCat == GearCat.Accessory) return null;
            if (_gearCat == GearCat.Walk)
                return _gearSel != null && inv.Owns(_gearSel) && IsWalkSlot(ShopCatalog.SlotOf(_gearSel)) ? _gearSel : null;
            var slot = SlotOf(_gearCat);
            return _gearSel != null && InCat(_gearCat, ShopCatalog.SlotOf(_gearSel)) ? _gearSel : inv.Worn(slot);
        }


        static bool IsWalkSlot(ShopSlot slot) => slot == ShopSlot.Pants || slot == ShopSlot.Shoes || slot == ShopSlot.Softshell;


        /// <summary>Sélectionne un article : l'aperçu le montre, l'équipement ne change pas.</summary>
        void SelectGear(string id)
        {
            _gearSel = id;
            Note("", Good);
            RefreshGear();
        }


        /// <summary>Bouton « S'équiper » de l'article sélectionné ; « Porté » (inactif) si on le porte déjà.</summary>
        void BuildEquipButton(Inventory inv)
        {
            string sel = GearSelection(inv);
            if (sel == null) return;
            bool worn = inv.Worn(ShopCatalog.SlotOf(sel)) == sel;
            string article = sel;
            // Actif seulement si la sélection n'est pas déjà portée (le badge « Équipé » le dit dans la liste).
            var b = UiKit.Button(_gearPage, Loc.Get("SHOP_EQUIP"), UiTheme.Size(TextSize.Body), TL, TL, V(Col2, GearSwatchY), new Vector2(ColW, 34f),
                                 () => EquipItem(article), TextAlignmentOptions.Center);
            Widgets.Style(b, Role.Primary);   // v31 : bouton d'action du kit (rôle Primary)
            UiKit.SetInteractable(b, !worn);
            _gearWidgets.Add(b.gameObject);
            _gearSwatches.Add(b);
        }


        /// <summary>Équipe un article possédé (voile : à pied, voile rangée) ; applique et sauvegarde aussitôt.</summary>
        void EquipItem(string id)
        {
            var inv = PlayerInventory.Shared;
            var r = GearLoadout.Equip(inv, id, _owner.CanChangeWing);
            if (r == EquipResult.WingNotPacked) Note(Loc.Get("GEAR_PACK_FIRST"), Warn);
            else if (r == EquipResult.Ok)
            {
                Persist();
                GearThumbs.Clear();   // la tenue change : les vignettes se refont avec l'équipement porté (comme la boutique)
                Note(Loc.F("SHOP_EQUIPPED", GearLook.ArticleName(id)), Good);
            }
            RefreshGear();
        }


        /// <summary>Applique l'équipement au pilote et au randonneur, puis sauvegarde (même effet que la boutique).</summary>
        void Persist()
        {
            _owner.ApplyEquipment(PlayerInventory.Shared);
            PlayerInventory.Save();
        }


        void Note(string text, Color color)
        {
            UiKit.SetText(_gearMsg, text);
            _gearMsg.color = color;
        }
    }
}
