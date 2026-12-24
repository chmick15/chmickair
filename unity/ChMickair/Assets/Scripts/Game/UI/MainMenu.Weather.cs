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
    // Partie « MainMenu.Weather.cs » de MainMenu. Phase 2, lot 3 : à gauche, un groupe titré « Réglages du ciel » (une ligne
    // par réglage : libellé à gauche, choix à droite) ; à droite, le bulletin en direct dans un panneau du kit, défilant.
    public sealed partial class MainMenu
    {
        // ------------------------------------------------------------------
        // Météo : réglages à gauche, bulletin en direct à droite
        // ------------------------------------------------------------------

        /// <summary>Largeur du groupe des réglages (gauche) et du panneau du bulletin (droite), px de référence.</summary>
        const float WxSettingsW = 420f, WxBulletinX = 436f, WxBulletinW = ContentW - 436f;

        void BuildWeather(RectTransform page)
        {
            var f = new KitFlow(0f, WxSettingsW);
            float top = f.Y;
            var g = KitOpen(page, f, "UI3_WX_SETTINGS", "Groupe réglages du ciel");
            _preset = KitPicker(page, f, "MENU_WEATHER", new[] { "" }, 0, i => ApplyWeather(i, GameSettings.WeatherHour, GameSettings.WeatherSeed));
            _hour = KitPicker(page, f, "MENU_WX_HOUR", new[] { "" }, 0,
                              i => ApplyWeather(GameSettings.WeatherIndex, GameSettings.Hours[i], GameSettings.WeatherSeed));
            // Vitesse du temps (v29) : figé, réel, ×10, ×30, ×60.
            _clock = KitPicker(page, f, "MENU_CLOCK", new[] { "" }, 0, i => GameSettings.SetClock(i));
            f.Y += 8f;
            _newDay = Btn(page, "MENU_WX_NEW_DAY", V(f.X + 16f, f.Y), new Vector2(f.W - 32f, 40f), UiTheme.Size(TextSize.Body), false,
                          () => ApplyWeather(GameSettings.WeatherIndex, GameSettings.WeatherHour, GameSettings.WeatherSeed + 1));
            Widgets.Style(_newDay, Role.Normal);
            f.Y += 52f;
            _bulletin = Btn(page, "MENU_WX_BULLETIN", V(f.X + 16f, f.Y), new Vector2(f.W - 32f, 40f), UiTheme.Size(TextSize.Body), false, () => BulletinRequested?.Invoke());
            f.Y += 52f;
            KitClose(g, f, top);

            // Bulletin : panneau du kit (titre doré), zone défilante et barre de défilement à droite.
            var panel = Widgets.Panel(page, "Bulletin météo", TL, TL, V(WxBulletinX, 0f), new Vector2(WxBulletinW, ContentH), null, Loc.Get("UI3_WX_BULLETIN"));
            KitTitle(panel, "UI3_WX_BULLETIN");
            const float viewW = WxBulletinW - 36f, viewH = ContentH - 72f;
            var viewport = UiKit.Obj(page, "Bulletin", TL, TL, V(WxBulletinX + 12f, 56f), new Vector2(viewW, viewH));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            _bulletinContent = UiKit.Obj(viewport, "Contenu", TL, TL, Vector2.zero, new Vector2(viewW, viewH));
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            ConfigureScroll(sr, _bulletinContent, viewport, 26f);
            UiKit.Box(page, "Fondu bulletin", UiTheme.Panel, TL, TL, V(WxBulletinX + 12f, 56f + viewH - 40f), new Vector2(viewW, 40f), UiKit.Fade);
            _bulletinBar = UiKit.VScrollbar(page, "Defilement bulletin", TL, TL, V(WxBulletinX + WxBulletinW - 14f, 56f), new Vector2(6f, viewH));
            sr.verticalScrollbar = _bulletinBar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            _bulletinText = UiKit.Paragraph(_bulletinContent, "Texte", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TL, TL,
                                            new Vector2(6f, -6f), viewW - 24f);
            _bulletinText.lineSpacing = -2f;

            UiKit.Column(new Selectable[] { _preset.Button, _hour.Button, _clock.Button, _newDay, _bulletin }, _tabButtons[(int)Tab.Weather]);
            UiKit.LinkSide(_newDay, _bulletinBar);
            _firstOf[(int)Tab.Weather] = _preset.Button;
        }


        static void ApplyWeather(int index, float hour, int seed) => GameSettings.SetWeather(index, hour, seed);


        static string Percent(float v) => Mathf.RoundToInt(v * 100f).ToString() + " %";


        /// <summary>Recalcule le bulletin (heure qui avance, réglages).</summary>
        public void RefreshBulletin()
        {
            if (_bulletinText == null || _owner.Weather == null) return;
            _bulletinText.text = BulletinText.Build(_owner.Weather, _owner.Region);
            _bulletinText.ForceMeshUpdate();
            UiKit.Resize(_bulletinContent, new Vector2(WxBulletinW - 36f, Mathf.Max(_bulletinText.preferredHeight + 18f, ContentH - 72f) + 44f));
            _bulletinTimer = 0f;
        }
    }
}
