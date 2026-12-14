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
    // Partie « MainMenu.Flight.cs » de MainMenu. Phase 2, lot 3 : à gauche, deux groupes titrés (aides au vol, son du
    // vario) en lignes claires ; à droite, le tableau des commandes dans un panneau du kit, défilant.
    public sealed partial class MainMenu
    {
        /// <summary>Hauteur de la zone des commandes (sous le titre de son panneau), à 100 % ; réglée à la mise en page.</summary>
        float _ctrlH = 294f;

        // ------------------------------------------------------------------
        // Pilotage
        // ------------------------------------------------------------------

        void BuildFlight(RectTransform page)
        {
            // Au-delà de 100 % (v20) : une colonne ; les commandes passent sous les aides et le son.
            bool s = Stacked;
            var a = new KitFlow(0f, s ? FullW : ColW);
            var b = s ? a : new KitFlow(Col2, ColW);

            // Aides au vol : accessibilité et incidents (interrupteurs, libellé à gauche).
            float top = a.Y;
            var g = KitOpen(page, a, "MENU_SEC_FLIGHT", "Groupe aides au vol");
            _accessible = KitToggle(page, a, GameSettings.AccessibleFlight, on => GameSettings.SetAccessible(on));
            _incidents = KitToggle(page, a, GameSettings.Incidents, on => GameSettings.SetIncidents(on));
            KitClose(g, a, top);

            // Son : volume du vario (valeur sur la ligne du libellé), essai du son et modo prueba.
            top = a.Y;
            g = KitOpen(page, a, "MENU_SEC_SOUND", "Groupe son du vario");
            _vario = KitSlider(page, a, "MENU_VARIO", out _varioValue, GameSettings.VarioVolume, v => GameSettings.SetVarioVolume(v));
            float half = (a.W - 40f) / 2f, by = a.Y + 6f;
            _varioTest = Btn(page, "MENU_VARIO_TEST", V(a.X + 16f, by), new Vector2(half, 40f), UiTheme.Size(TextSize.Body), false,
                             () => VarioTestRequested?.Invoke());
            _testCoins = Btn(page, "MENU_TEST_COINS", V(a.X + 24f + half, by), new Vector2(half, 40f), UiTheme.Size(TextSize.Caption) + 2f, false,
                             () => TestCoinsRequested?.Invoke());
            UiKit.Shrinkable(_testCoins.GetComponentInChildren<TextMeshProUGUI>(), 0.7f);   // v24 : « Modo prueba: +50 monedas » tient dans son bouton
            _testCoins.gameObject.SetActive(TestToolsEnabled);
            a.Y += 52f;
            KitClose(g, a, top);
            UiKit.LinkSide(_varioTest, _testCoins);
            UiKit.Column(new Selectable[] { _accessible.Button, _incidents.Button, _vario, _varioTest }, _tabButtons[(int)Tab.Flight]);
            _firstOf[(int)Tab.Flight] = _accessible.Button;

            // Commandes (manette et clavier) : tableau complet par contexte (à pied, au sol, en vol, menus, compétition),
            // dans une zone à défilement ; la hauteur de chaque carte suit son texte (LayoutControls).
            top = b.Y;
            float cgH = s ? 420f : ContentH - 10f;
            _ctrlH = cgH - KitTitleH - 12f;
            var cg = KitOpen(page, b, "MENU_SEC_CONTROLS", "Groupe commandes");
            _cw = b.W - 24f;
            _controlsContent = ControlsView(page, b.X + 12f, top + KitTitleH + 4f, b.W - 24f, _ctrlH);
            ControlCard("MENU_CTRL_WALK", "MENU_CONTROLS");
            ControlCard("MENU_CTRL_GROUND", "MENU_CONTROLS_GROUND");
            ControlCard("MENU_CTRL_AIR", "MENU_CONTROLS_FLIGHT");
            ControlCard("V32U_CTRL_PHOTO_T", "V32U_CTRL_PHOTO");   // v32 : touche O (appareil photo), à pied comme en vol
            ControlCard("MENU_CTRL_MENUS", "MENU_CONTROLS_MENUS");
            ControlCard("MENU_CTRL_COMP", "MENU_CONTROLS_COMP");
            LayoutControls();
            KitSize(cg, b.W, cgH);
            b.Y = top + cgH + KitGroupGap;
            if (s) page.sizeDelta = new Vector2(page.sizeDelta.x, Math.Max(a.Y, b.Y) + 16f);
            else page.sizeDelta = new Vector2(page.sizeDelta.x, Math.Max(a.Y, b.Y) + 8f);
            var pageScroll = page.parent != null ? page.parent.GetComponent<ScrollRect>() : null;
            if (pageScroll != null)
                foreach (var item in new Selectable[] { _accessible.Button, _incidents.Button, _vario, _varioTest, _testCoins })
                    if (item != null) UiKit.AddScrollFollow(item, pageScroll);
        }


        /// <summary>Zone à défilement des commandes (même principe que « Partir » et « Missions ») ; renvoie son contenu.</summary>
        RectTransform ControlsView(RectTransform page, float x, float y, float w, float h)
        {
            var viewport = UiKit.Obj(page, "Zone commandes", TL, TL, V(x, y), new Vector2(w - 10f, h));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            var content = UiKit.Obj(viewport, "Contenu commandes", TL, TL, Vector2.zero, new Vector2(w - 10f, h));
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.viewport = viewport;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 30f;
            sr.verticalScrollbar = UiKit.VScrollbar(page, "Defilement commandes", TL, TL, V(x + w - 6f, y), new Vector2(6f, h));
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }


        /// <summary>Carte de commandes : titre (À pied, En vol…) et texte des touches dessous ; placée par LayoutControls.</summary>
        void ControlCard(string titleKey, string textKey)
        {
            var bg = UiKit.Box(_controlsContent, "Carte commandes", UiTheme.Inset, TL, TL, Vector2.zero, new Vector2(_cw - 10f, 40f));
            var title = UiKit.Label(_controlsContent, "Titre commandes", "", UiTheme.Size(TextSize.Body), UiTheme.Accent, TextAlignmentOptions.MidlineLeft,
                                    TL, TL, Vector2.zero, new Vector2(_cw - 38f, 24f));
            _texts.Add((title, titleKey));
            var body = UiKit.Paragraph(_controlsContent, "Texte commandes", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TL, TL, Vector2.zero, _cw - 38f);
            _texts.Add((body, textKey));
            _controls.Add(new ControlBlock { Bg = bg, Title = title, Body = body });
        }


        /// <summary>Empile les cartes de commandes selon la hauteur réelle de leur texte (après chaque changement de langue).</summary>
        void LayoutControls()
        {
            if (_controlsContent == null) return;
            float y = 4f;
            foreach (var c in _controls)
            {
                c.Body.ForceMeshUpdate();
                float bodyH = c.Body.preferredHeight;
                float h = 34f + bodyH + 10f;
                Place(c.Bg, 0f, y, _cw - 10f, h);
                Place(c.Title, 12f, y + 8f, _cw - 34f, 24f);
                Place(c.Body, 12f, y + 32f, _cw - 38f, bodyH + 4f);
                y += h + 8f;
            }
            UiKit.Resize(_controlsContent, new Vector2(_cw - 10f, Mathf.Max(y, _ctrlH)));
        }
    }
}
