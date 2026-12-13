using System;
using System.Collections.Generic;
using ChMickair.Game.Competition;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using SN = System.Numerics;

namespace ChMickair.Game.Play
{
    // Partie « PlayHud.Marche.cs » de PlayHud : HUD à pied (lot UI-2 : bloc randonnée en bas à gauche, cadran de vent et cap
    // fusionnés, verdict de décollage sous le cadran, invites de touches en bas au centre), bulletin météo (T) en cartes.
    // Les éléments du bloc randonnée sont dans son cadre : _hikeTitle et _prompt restent vides (un texte vide n'est pas
    // compté par HudOverlapCheck) et _energyRow est un fond transparent ; seuls le bloc, le verdict et le cadran sont comptés.
    public sealed partial class PlayHud
    {
        const float HikeX = 24f, HikeY = 256f, HikeW = 328f, HikeH = 304f;   // lot V33 : échelle 8 (bloc à 304 px)   // bloc randonnée, au-dessus du cadran de vent (bord bas 70)
        const float StripX = 24f, StripY = 22f, StripW = 330f, StripH = 30f;  // verdict de décollage, sous le cadran
        const float InviteY = 150f;                                            // invites du sol, en bas au centre
        const float BulW = 784f, BulH = 640f, BulCardsW = 744f, BulGap = 16f;

        TextMeshProUGUI _hikeHead;      // nom du lieu, en tête du bloc randonnée
        GroundInvite _invite;           // invites de touches du sol (une ou deux)
        GroundInvite _wingInvite;       // V33-ECOLE-FLUX : invites de la voile au sol (mode parapente), au-dessus des freins
        TextMeshProUGUI _bulletinTitle, _bulletinHead;
        float _energyW;                 // largeur de la barre d'énergie

        /// <summary>Boussole à pied (v26) : le cap, quand le GPS de poignet ou la boussole (v28) est emporté ; à pied seulement.
        /// Lot UI-2 : le cap est une ligne du cadran de vent (WalkCompass). Appelée à chaque image : les invites du sol
        /// se retirent en vol.</summary>
        void RefreshWalkCompass(bool hike, bool modal)
        {
            bool on = hike && !modal && (GearLoadout.HasGps(PlayerInventory.Shared) || GearLoadout.HasCompass(PlayerInventory.Shared));
            float deg = Mathf.Repeat(_owner.Walker.Heading * Mathf.Rad2Deg, 360f);
            _walkCompass.Set(on, deg);
            // V33-ECOLE-FLUX : voile au sol (étalage, prête, posé, pliage) : l'invite de touches reste en bas au centre ; elle se
            // tait sous un menu ou une fenêtre et quand le guide « Voile à remettre » est affiché.
            if (!hike && _invite != null) _invite.Set("");
            if (_wingInvite == null && _flightGroup != null)
            {
                _wingInvite = new GroundInvite();
                _wingInvite.Build(_flightGroup, MessageZones.KeysBottom);
            }
            // Charte des messages : une alerte de sécurité remplace l'aide contextuelle de la rangée des touches (jamais l'inverse).
            bool keysAllowed = MessageArbiter.Allowed(MessageRole.KeyHint, ActiveMessageRoles());
            _wingInvite?.Set(hike || modal || !keysAllowed || _recPanel.gameObject.activeSelf ? "" : _owner.WingGroundPromptText());
        }

        void BuildHike(Transform g)
        {
            // Bloc « randonnée » : bas à gauche, au-dessus du cadran de vent. Fond du kit, en-tête (icône et nom du lieu),
            // quatre cases (altitude, dénivelé, temps, distance, vitesse, sentier), puis énergie et trajet.
            _statsRt = Widgets.Panel(g, "Stats", Vector2.zero, Vector2.zero, new Vector2(HikeX, HikeY), new Vector2(HikeW, HikeH)).rectTransform;
            var b = _statsRt;
            _hikeTitle = UiKit.Label(g, "Titre", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.MidlineLeft,
                                     UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(10f, 10f), false);
            Widgets.Icon(b, IconKind.Mountain, UiTheme.Accent, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -16f), new Vector2(24f, 24f));
            _hikeHead = Widgets.Text(b, "Lieu", "", TextSize.Heading, UiKit.TopLeft, UiKit.TopLeft, new Vector2(48f, -16f), new Vector2(HikeW - 64f, 32f));
            UiKit.Shrinkable(_hikeHead, 0.7f);
            UiKit.Box(b, "Filet", UiTheme.Rule, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -56f), new Vector2(HikeW - 32f, 1f), UiKit.Pixel);

            _altV = HikeCell(b, 16f, -64f, Loc.Get("HUD_ALT"), IconKind.Mountain, 152f);
            _elevV = HikeCell(b, 184f, -64f, Loc.Get("HUD_ELEV"), IconKind.Arrow, 128f);
            _timeV = HikeCell(b, 16f, -120f, Loc.Get("HUD_TIME"), IconKind.Clock, 152f);
            _distV = HikeCell(b, 184f, -120f, Loc.Get("HUD_DIST"), IconKind.Map, 128f);
            _speedV = HikeCell(b, 16f, -176f, Loc.Get("HUD_SPEED"), IconKind.Speed, 152f);
            _speedV.textWrappingMode = TextWrappingModes.NoWrap;
            _trailTxt = HikeCell(b, 184f, -176f, Loc.Get("UI2_HIKE_TRAIL"), IconKind.Trail, 128f);

            // Énergie : fond transparent (le bloc entier est compté une fois), libellé et tendance au-dessus de la barre.
            _energyRow = UiKit.Box(b, "Energie", new Color(0f, 0f, 0f, 0f), UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -232f),
                                   new Vector2(HikeW - 32f, 40f)).rectTransform;
            _energyW = HikeW - 32f;
            Widgets.Icon(_energyRow, IconKind.Energy, UiTheme.ToneSuccess, UiKit.TopLeft, UiKit.TopLeft, new Vector2(0f, -1f), new Vector2(18f, 18f));
            _energyLabel = Widgets.Text(_energyRow, "Libelle", "", TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, new Vector2(24f, 0f), new Vector2(136f, 24f));
            _energyTrend = Widgets.Text(_energyRow, "Tendance", "", TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, new Vector2(_energyW - 168f, 0f),
                                        new Vector2(168f, 24f), TextAlignmentOptions.MidlineRight);
            var bar = UiKit.Box(_energyRow, "Fond", UiTheme.Inset, UiKit.TopLeft, UiKit.TopLeft, new Vector2(0f, -24f), new Vector2(_energyW, 8f));
            _energyFill = UiKit.Box(bar.transform, "Niveau", UiTheme.ToneSuccess, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero,
                                    new Vector2(_energyW, 8f));
            _energyFill.rectTransform.pivot = new Vector2(0f, 0.5f);

            // Trajet à pied ou à vélo (v25) : ligne du bas du bloc ; vide hors trajet valide.
            _tripTxt = Widgets.Text(b, "Trajet", "", TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -280f), new Vector2(HikeW - 32f, 24f),
                                    TextAlignmentOptions.MidlineLeft, UiTheme.ToneObjective);
            UiKit.Shrinkable(_tripTxt, 0.8f);

            // Destination (haut au centre), pièces et réglages (haut à droite) : inchangés.
            _guide = UiKit.Backed(g, "Guidage", "", 18f, new Color(1f, 0.95f, 0.7f), TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(-420f, -78f), new Vector2(840f, 28f));
            _coinsTxt = UiKit.Backed(g, "Pieces", "", 16f, new Color(1f, 0.85f, 0.3f), TextAlignmentOptions.MidlineRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -16f), new Vector2(520f, 24f), true);

            // Invites du sol : en bas au centre, une ou deux à la fois (jamais sur le pilote).
            _prompt = UiKit.Label(g, "Invite", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.Center, new Vector2(0.5f, 0f),
                                  new Vector2(0.5f, 0f), Vector2.zero, new Vector2(10f, 10f), false);
            _invite = new GroundInvite();
            _invite.Build(g);

            // Verdict de décollage : une ligne colorée sous le cadran de vent (anémomètre emporté).
            _windPanel = UiKit.Box(g, "Anemometre", UiTheme.Panel, Vector2.zero, Vector2.zero, new Vector2(StripX, StripY), new Vector2(StripW, StripH)).rectTransform;
            _windVerdict = Widgets.Text(_windPanel, "Verdict", "", TextSize.Body, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f),
                                        new Vector2(StripW - 24f, 26f));
            _windVerdict.textWrappingMode = TextWrappingModes.NoWrap;
            _windVerdict.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Shrinkable(_windVerdict, 0.7f);
            _windPanel.gameObject.SetActive(false);
        }

        /// <summary>Une case du bloc randonnée : légende (icône facultative) au-dessus de la valeur. Renvoie la valeur.</summary>
        static TextMeshProUGUI HikeCell(Transform b, float x, float top, string caption, IconKind? icon, float width)
        {
            float cx = x;
            if (icon.HasValue)
            {
                Widgets.Icon(b, icon.Value, UiTheme.TextMuted, UiKit.TopLeft, UiKit.TopLeft, new Vector2(x, top - 2f), new Vector2(14f, 14f));
                cx += 19f;
            }
            Widgets.Text(b, "Libelle", caption, TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, new Vector2(cx, top), new Vector2(width - (cx - x), 18f));
            var value = Widgets.Text(b, "Valeur", "", TextSize.Body, UiKit.TopLeft, UiKit.TopLeft, new Vector2(x, top - 18f), new Vector2(width, 24f));
            UiKit.Shrinkable(value, 0.75f);
            return value;
        }

        /// <summary>Ligne du trajet (v25) dans le bloc randonnée : « Trajet à pied : 1,4 km · +210 m ». Le texte vient de HikeFlyGame.</summary>
        public void SetTripPanel(bool on, string text)
        {
            if (_tripTxt == null) return;
            string want = on ? text : "";
            if (_tripTxt.text != want) UiKit.SetText(_tripTxt, want);   // chaque image : n'écrit que si le texte change
        }

        /// <summary>Verdict de décollage à pied (lot UI-2) : une ligne colorée sous le cadran de vent, si l'anémomètre est emporté.
        /// Moyenne du vent et cadran : sur le cadran ; rafales : dans l'inventaire (anémomètre). Les textes viennent de HikeFlyGame.</summary>
        public void SetWindPanel(bool on, string head, string wind, string dir, string verdict, Color verdictColor)
        {
            if (_windPanel == null) return;
            on = on && !string.IsNullOrEmpty(verdict);
            if (_windPanel.gameObject.activeSelf != on) _windPanel.gameObject.SetActive(on);
            if (!on) return;
            UiKit.SetText(_windVerdict, verdict);
            _windVerdict.color = verdictColor;
        }

        // ------------------------------------------------------------------ bulletin météo (T), en cartes

        void BuildBulletin(Transform r)
        {
            _bulletin = UiKit.Box(r, "Bulletin", UiTheme.Panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                                  new Vector2(BulW, BulH)).rectTransform;
            _bulletinTitle = Widgets.Text(_bulletin, "Titre", "", TextSize.Title, UiKit.TopLeft, UiKit.TopLeft, new Vector2(24f, -16f),
                                          new Vector2(BulW - 48f, 34f), TextAlignmentOptions.MidlineLeft, UiTheme.TextPrimary);
            UiKit.Shrinkable(_bulletinTitle, 0.7f);
            _bulletinHead = Widgets.Text(_bulletin, "Heure", "", TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, new Vector2(24f, -52f),
                                         new Vector2(BulW - 48f, 20f));
            UiKit.Box(_bulletin, "Filet d'accent", UiTheme.Accent, UiKit.TopLeft, UiKit.TopLeft, new Vector2(24f, -78f),
                      new Vector2(BulW - 48f, 2f), UiKit.Pixel);
            var viewport = UiKit.Obj(_bulletin, "Zone", UiKit.TopLeft, UiKit.TopLeft, new Vector2(20f, -90f), new Vector2(BulW - 40f, BulH - 90f - 72f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0.001f);
            _bulletinContent = UiKit.Obj(viewport, "Contenu", UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(BulCardsW, 100f));
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.content = _bulletinContent;
            sr.viewport = viewport;
            sr.horizontal = false;
            sr.scrollSensitivity = 26f;
            Widgets.Button(_bulletin, Loc.Get("BULLETIN_CLOSE"), Role.Normal, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f),
                           new Vector2(BulW - 48f, 40f), () => CloseBulletin());
            _bulletin.gameObject.SetActive(false);
        }

        /// <summary>Ouvre le bulletin par-dessus le reste (touche T).</summary>
        public void ShowBulletin()
        {
            if (!_bulletinOpen) OpenBulletin();
        }

        void OpenBulletin()
        {
            if (_bulletinOpen) return;
            _bulletinOpen = true;
            _bulletin.gameObject.SetActive(true);
            _bulletin.SetAsLastSibling();
            RefreshBulletin();
        }

        void CloseBulletin()
        {
            _bulletinOpen = false;
            _bulletin.gameObject.SetActive(false);
        }

        /// <summary>Bulletin en cartes : résumé, vent (3000, 2000, 1000 m et au sol), convection, turbulence et risques, puis
        /// le verdict de chaque décollage (icône, badge). Reconstruit à chaque rafraîchissement (toutes les 2 s, bulletin ouvert).</summary>
        void RefreshBulletin()
        {
            if (_bulletinContent == null || _owner.Weather == null || _owner.Region == null) return;
            _bulletinTimer = 0f;
            ClearChildren(_bulletinContent);
            var region = _owner.Region;
            var rep = WeatherBulletin.Compose(_owner.Weather, region);
            UiKit.SetText(_bulletinTitle, Loc.Get("BULLETIN_TITLE") + " — " + Loc.PlaceName(region.Id, rep.RegionName));
            UiKit.SetText(_bulletinHead, Loc.Get("BULLETIN_TIME") + " " + rep.HourH.ToString("00") + ":" + rep.Minute.ToString("00"));

            float y = 0f;
            // Résumé du temps.
            var sum = Card(y, 40f, null);
            var sumText = Widgets.Paragraph(sum, "Resume", TextSize.Body, UiKit.TopLeft, UiKit.TopLeft, new Vector2(18f, -12f), BulCardsW - 36f,
                                            UiTheme.TextPrimary);
            UiKit.SetText(sumText, Loc.Get(rep.SummaryKey));
            _bulletinText = sumText;
            y += FitCard(sum, sumText) + BulGap;

            // Foehn : vol déconseillé, en tête d'alerte.
            if (rep.NoFlightKey.Length > 0) y = TextCard(y, Loc.Get(rep.NoFlightKey), Tone.Alert, UiTheme.ToneAlert);

            // Vent : une case par altitude, la dernière au sol.
            float tileW = (BulCardsW - 3f * BulGap) / 4f;
            const float TileH = 100f;   // v32 : une ligne de plus (rafales)
            for (int i = 0; i < 4; i++)
            {
                bool ground = i == 3;
                if (!ground && i >= rep.Winds.Count) break;
                var wv = ground ? rep.Ground : rep.Winds[i];
                var tile = Widgets.Panel(_bulletinContent, "Vent " + i, UiKit.TopLeft, UiKit.TopLeft, new Vector2(i * (tileW + BulGap), -y),
                                         new Vector2(tileW, TileH)).rectTransform;
                Widgets.Text(tile, "Altitude", ground ? Loc.Get("BULLETIN_GROUND") : ((int)wv.AltitudeM).ToString() + " m", TextSize.Caption,
                             UiKit.TopLeft, UiKit.TopLeft, new Vector2(12f, -10f), new Vector2(tileW - 44f, 18f));
                Widgets.Icon(tile, IconKind.Wind, UiTheme.Accent, UiKit.TopLeft, UiKit.TopLeft, new Vector2(tileW - 30f, -10f), new Vector2(18f, 18f));
                var speed = Widgets.Text(tile, "Vitesse", BulletinText.Dir(wv) + "  ·  " + BulletinText.Speed(wv.Kmh), TextSize.Body, UiKit.TopLeft,
                                         UiKit.TopLeft, new Vector2(12f, -40f), new Vector2(tileW - 24f, 24f));
                UiKit.Shrinkable(speed, 0.7f);
                // v32 : rafales sous le vent moyen (BulletinWind.GustKmh), même unité.
                var gust = Widgets.Text(tile, "Rafales", Loc.Format(Loc.Get("V32U_GUSTS"), BulletinText.Speed(wv.GustKmh)), TextSize.Caption,
                                        UiKit.TopLeft, UiKit.TopLeft, new Vector2(12f, -68f), new Vector2(tileW - 24f, 20f), TextAlignmentOptions.MidlineLeft,
                                        UiTheme.TextSecondary);
                UiKit.Shrinkable(gust, 0.7f);
            }
            y += TileH + BulGap;
            if (rep.BreezeKmh.HasValue)
            {
                var breeze = Widgets.Paragraph(_bulletinContent, "Brise", TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, new Vector2(4f, -y),
                                               BulCardsW - 8f, UiTheme.TextSecondary);
                UiKit.SetText(breeze, Loc.Format(Loc.Get("BULLETIN_BREEZE"), rep.BreezeKmh.Value));
                breeze.ForceMeshUpdate();
                y += breeze.preferredHeight + BulGap;
            }

            // Convection.
            string conv;
            if (rep.NoThermals) conv = Loc.Get("BULLETIN_NO_THERMALS");
            else
            {
                conv = Loc.Format(Loc.Get("BULLETIN_THERMALS"), rep.ThermalMs, rep.ConvectionTopM) + "\n"
                     + (rep.Humid ? Loc.Format(Loc.Get("BULLETIN_CLOUDS"), rep.CloudBaseM) : Loc.Get("BULLETIN_BLUE")) + "\n"
                     + Loc.Get("BULLETIN_BEST_HOURS");
            }
            y = SectionCard(y, Loc.Get("BULLETIN_CONVECTION"), conv, null, UiTheme.TextSecondary);

            // Turbulence, puis risques (en alerte s'il y en a).
            y = SectionCard(y, Loc.Get("BULLETIN_TURBULENCE") + " " + Loc.Get(rep.TurbulenceKey), "", null, UiTheme.TextSecondary);
            if (rep.RiskKeys.Count > 0)
            {
                var risks = new List<string>();
                foreach (var k in rep.RiskKeys) risks.Add("•  " + Loc.Get(k));
                y = SectionCard(y, Loc.Get("BULLETIN_RISKS"), string.Join("\n", risks), Tone.Alert, UiTheme.ToneAlert);
            }

            // Décollages : un verdict par site, avec icône et badge.
            var head = Widgets.Heading(_bulletinContent, Loc.Get("BULLETIN_TAKEOFFS"), UiKit.TopLeft, UiKit.TopLeft, new Vector2(4f, -y), BulCardsW - 8f);
            y += 40f;
            var sites = BulletinText.SiteLines(_owner.Weather, region, rep.Takeoffs);
            if (sites.Count == 0) y = TextCard(y, Loc.Get("BULLETIN_NONE"), null, UiTheme.TextSecondary);
            foreach (var s in sites)
            {
                bool reason = s.State == 2 && !string.IsNullOrEmpty(s.ReasonKey);
                float h = reason ? 66f : 46f;
                var row = Card(y, h, s.State == 2 ? Tone.Alert : (s.State == 0 ? (Tone?)Tone.Success : null));
                Color tint = s.State == 2 ? UiTheme.ToneAlert : (s.State == 0 ? UiTheme.ToneSuccess : UiTheme.TextSecondary);
                Widgets.Icon(row, IconKind.Takeoff, tint, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -12f), new Vector2(22f, 22f));
                var name = Widgets.Text(row, "Nom", s.Name, TextSize.Body, UiKit.TopLeft, UiKit.TopLeft, new Vector2(48f, -10f), new Vector2(BulCardsW - 220f, 26f));
                UiKit.Shrinkable(name, 0.7f);
                if (reason)
                    Widgets.Text(row, "Raison", Loc.Get(s.ReasonKey), TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, new Vector2(48f, -36f),
                                 new Vector2(BulCardsW - 70f, 20f));
                string state = Loc.Get(s.State == 0 ? "UI2_SITE_BEST" : s.State == 1 ? "UI2_SITE_OK" : "UI2_SITE_NO");
                Tone tone = s.State == 0 ? Tone.Success : s.State == 1 ? Tone.Neutral : Tone.Alert;
                Widgets.Badge(row, "Etat", state, tone, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -11f), 150f);
                y += h + BulGap;
            }
            _bulletinContent.sizeDelta = new Vector2(BulCardsW, Mathf.Max(y, 40f));
        }

        /// <summary>Carte de bulletin à la position `y` (haut du contenu), de hauteur `h`.</summary>
        RectTransform Card(float y, float h, Tone? accent)
        {
            // Pas de filet ici : une carte change de hauteur (texte mesuré), le filet d'un Widgets.Panel resterait à l'ancienne taille.
            var card = UiKit.Box(_bulletinContent, "Carte", UiTheme.Panel, UiKit.TopLeft, UiKit.TopLeft, new Vector2(0f, -y),
                                 new Vector2(BulCardsW, h)).rectTransform;
            if (accent.HasValue) UiKit.Box(card, "Accent", UiTheme.ToneColor(accent.Value), UiKit.TopLeft, UiKit.TopLeft, Vector2.zero,
                                           new Vector2(UiTheme.AccentBar, h));
            return card;
        }

        /// <summary>Hauteur d'une carte, barre d'accent comprise.</summary>
        static void SetCardHeight(RectTransform card, float h)
        {
            card.sizeDelta = new Vector2(BulCardsW, h);
            if (card.Find("Accent") is RectTransform acc) acc.sizeDelta = new Vector2(UiTheme.AccentBar, h);
        }

        /// <summary>Hauteur d'une carte qui contient un paragraphe : le texte mesuré, plus les marges.</summary>
        static float FitCard(RectTransform card, TextMeshProUGUI text)
        {
            text.ForceMeshUpdate();
            float h = Mathf.Max(40f, text.preferredHeight + 24f);
            SetCardHeight(card, h);
            return h;
        }

        /// <summary>Carte de texte simple (une phrase ou plus) ; renvoie la position suivante.</summary>
        float TextCard(float y, string text, Tone? accent, Color color)
        {
            var card = Card(y, 40f, accent);
            var t = Widgets.Paragraph(card, "Texte", TextSize.Body, UiKit.TopLeft, UiKit.TopLeft, new Vector2(18f, -12f), BulCardsW - 36f, color);
            UiKit.SetText(t, text);
            return y + FitCard(card, t) + BulGap;
        }

        /// <summary>Carte à titre (section) et texte ; renvoie la position suivante.</summary>
        float SectionCard(float y, string title, string body, Tone? accent, Color bodyColor)
        {
            var card = Card(y, 60f, accent);
            Widgets.Heading(card, title, UiKit.TopLeft, UiKit.TopLeft, new Vector2(18f, -10f), BulCardsW - 36f);
            if (string.IsNullOrEmpty(body))
            {
                SetCardHeight(card, 46f);
                return y + 46f + BulGap;
            }
            var t = Widgets.Paragraph(card, "Texte", TextSize.Body, UiKit.TopLeft, UiKit.TopLeft, new Vector2(18f, -42f), BulCardsW - 36f, bodyColor);
            UiKit.SetText(t, body);
            t.ForceMeshUpdate();
            float h = Mathf.Max(46f, t.preferredHeight + 60f);
            SetCardHeight(card, h);
            return y + h + BulGap;
        }

        static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(t.GetChild(i).gameObject);
        }

        // ------------------------------------------------------------------ rafraîchissement du bloc randonnée

        void RefreshHike(float dt)
        {
            var w = _owner.Walker;
            _energyRow.gameObject.SetActive(GameSettings.Fatigue);
            UiKit.SetText(_hikeHead, Loc.PlaceName(_owner.Region.Id, _owner.Region.Name));
            // v33 : en remontée, pas de « sentier » : « en véhicule », comme en navette.
            if (_owner.InLift)
            {
                UiKit.SetText(_trailTxt, Loc.Get("HUD_IN_VEHICLE"));
                _trailTxt.color = UiTheme.TextSecondary;
            }
            else
            {
                UiKit.SetText(_trailTxt, w.OnTrail ? Loc.Get("HUD_ON_TRAIL") : Loc.Get("HUD_OFF_TRAIL"));
                _trailTxt.color = w.OnTrail ? UiTheme.ToneSuccess : UiTheme.TextSecondary;
            }
            UiKit.SetText(_energyLabel, Loc.Get("HUD_ENERGY"));
            float e = Mathf.Clamp01((float)w.Energy);
            _energyFill.rectTransform.sizeDelta = new Vector2(_energyW * e, 10f);
            _energyFill.color = e > EnergyRules.LowLevel ? UiTheme.ToneSuccess : UiTheme.ToneAlert;
            UiKit.SetText(_energyTrend, TrendText(w.Trend));
            _invite.Set(Modal ? "" : _owner.PromptText());   // pas d'invite sous un menu ou une fenêtre
            UiKit.SetText(_coinsTxt, StatusLine != null ? StatusLine() : "");
            _guide.gameObject.SetActive(w.IsFollowing);
            if (w.IsFollowing) RefreshGuide(w);
            HelpLayout(true);
            // v33 : en remontée ou dans le minibus, les invites du véhicule (regard, vitesse du trajet, arriver), pas celles de la marche.
            bool vehicle = _owner.InLift || w.VehicleSpeed > 0f;
            string walkHelp = Loc.Get(vehicle ? "HELP_VEHICLE" : w.Riding ? "HELP_RIDE" : "HELP_HIKE");   // v24 : à vélo, Maj pédale fort
            if (!w.Riding && !vehicle) walkHelp += "   ·   " + Loc.Get("V32U_KEY_PHOTO");   // v32 : touche O (défis photo), à pied
            UiKit.SetText(_help, WithLessonRestart(walkHelp));
            _help.gameObject.SetActive(!Modal && (WindowOpen == null || !WindowOpen()));   // l'aide des touches se retire sous le menu (lot 7)
            KnownSites(w);
            if (!_textTick) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            UiKit.SetText(_altV, UiKit.Num(Math.Round(w.Position.Y).ToString("0", inv), 4) + " m");
            // Navette (v20, v23) : la vitesse affichée est la vitesse réelle du minibus (km/h) ; si le joueur accélère le
            // temps du trajet, le facteur est écrit à côté (« temps accéléré ×N ») ; les compteurs de distance, dénivelé et
            // temps ne tournent pas pendant le trajet : « en véhicule ».
            // v33 : en remontée (téléphérique ou télésiège), le panneau agit comme en navette : « en véhicule », vitesse de la ligne.
            bool inLift = _owner.InLift;
            bool inVehicle = w.VehicleSpeed > 0f || inLift;
            float shownSpeed = inLift ? _owner.Lifts.Active.SpeedMs : w.Speed;
            string speed = UiKit.Num(GameSettings.SpeedNumber(shownSpeed, 1), 3) + " " + GameSettings.SpeedUnit;
            int timeScale = (int)Math.Round(w.VehicleTimeScale);
            // v33 : « ×4 » seulement (le libellé complet débordait sur la ligne Énergie) ; une seule ligne.
            UiKit.SetText(_speedV, inVehicle && timeScale > 1 ? speed + "  ·  " + Loc.F("V33N_TIME_X", timeScale) : speed);
            if (inVehicle)
            {
                string away = Loc.Get("HUD_IN_VEHICLE");
                UiKit.SetText(_distV, away);
                UiKit.SetText(_elevV, away);
                UiKit.SetText(_timeV, away);
                return;
            }
            UiKit.SetText(_distV, UiKit.Km((float)w.DistanceM));
            UiKit.SetText(_elevV, "+" + Math.Round(w.AscentM).ToString("0", inv) + " / −" + Math.Round(w.DescentM).ToString("0", inv) + " m");
            // Temps de marche, puis l'heure du jour (v29 : elle avance selon le réglage du temps).
            UiKit.SetText(_timeV, UiKit.Duration((float)w.MovingTimeS) + (_owner.Weather != null ? "  ·  " + ClockText(_owner.Weather.Hour()) : ""));
        }

        /// <summary>Tendance de l'énergie : flèche et mot (remonte, baisse, stable).</summary>
        static string TrendText(EnergyTrend t)
        {
            if (t == EnergyTrend.Rising) return "▲ " + Loc.Get("HUD_ENERGY_UP");
            if (t == EnergyTrend.Falling) return "▼ " + Loc.Get("HUD_ENERGY_DOWN");
            return Loc.Get("HUD_ENERGY_STEADY");
        }

        void KnownSites(Walker w)
        {
            foreach (var p in _owner.Region.Pois)
            {
                if (!p.Secret || _discovered.Contains(p.Id)) continue;
                float d = new System.Numerics.Vector2(p.X - w.Position.X, p.Z - w.Position.Z).Length();
                if (d < ValleyBootstrap.SecretRadiusM) _discovered.Add(p.Id);
            }
        }

        void RefreshGuide(Walker w)
        {
            var remaining = new List<SN.Vector3> { w.Position };
            for (int i = w.RouteIndex; i < w.Route.Count; i++) remaining.Add(w.Route[i]);
            var st = TrailNetwork.GetPathStats(remaining);
            var end = w.Route[w.Route.Count - 1];
            float dx = end.X - w.Position.X, dz = end.Z - w.Position.Z;
            float bearing = Mathf.Repeat(Mathf.Atan2(dx, -dz) * Mathf.Rad2Deg, 360f);
            var dest = _owner.Region.Poi(w.RouteTargetId);
            string name = dest != null ? Loc.PlaceName(dest.Id, dest.Name) : "";
            UiKit.SetText(_guide, "» " + name + "   ·   " + UiKit.Km(st.LengthM) + "   ·   " + Loc.Get("HUD_BEARING") + " " +
                                  Mathf.RoundToInt(bearing).ToString("000") + "°   ·   D+ " + UiKit.Num(Mathf.RoundToInt(st.AscentM).ToString(), 4) +
                                  " m   D− " + UiKit.Num(Mathf.RoundToInt(st.DescentM).ToString(), 4) + " m");
        }
    }

    /// <summary>Invites de touches du sol (lot UI-2) : une ou deux pastilles en bas au centre, « touche : action ». Composant
    /// local : le KeyHint du kit affiche une action à clé de texte fixe, alors que l'invite vient de la phrase du jeu
    /// (PromptText). Même apparence que KeyHint : touche claire (or en manette), action à côté. Une invite sans touche
    /// (« Rejoins un point… ») s'affiche seule, sans pastille de touche.</summary>
    internal sealed class GroundInvite
    {
        const int Max = 2;
        const float InviteY = 150f;   // même place que le bloc d'invites de PlayHud (bas au centre)
        const string Sep = "   ·   ";
        RectTransform _root;
        readonly RectTransform[] _pill = new RectTransform[Max];
        readonly Image[] _cap = new Image[Max];
        readonly TextMeshProUGUI[] _capTxt = new TextMeshProUGUI[Max];
        readonly TextMeshProUGUI[] _actTxt = new TextMeshProUGUI[Max];
        string _last;
        bool _pad;

        /// <summary>`y` : hauteur au-dessus du bas (repère) ; V33-ECOLE-FLUX : 232 pour la voile au sol (au-dessus des freins).</summary>
        public void Build(Transform parent, float y = InviteY)
        {
            _root = UiKit.Obj(parent, "Invites", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(900f, UiTheme.TargetMin));
            var hl = _root.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = UiTheme.Space.Default;
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            for (int i = 0; i < Max; i++) _pill[i] = BuildPill(i);
            _last = null;
            Set("");
        }

        RectTransform BuildPill(int i)
        {
            var pill = UiKit.Box(_root, "Pilule " + i, UiTheme.Panel, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero,
                                 new Vector2(10f, UiTheme.TargetMin)).rectTransform;
            var pl = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            pl.padding = new RectOffset(8, 14, 4, 4);
            pl.spacing = UiTheme.Space.Tight;
            pl.childAlignment = TextAnchor.MiddleLeft;
            pl.childControlWidth = true;
            pl.childControlHeight = true;
            pl.childForceExpandWidth = false;
            pl.childForceExpandHeight = false;
            pill.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            pill.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Touche : case claire, texte sombre (comme KeyCap du kit), à la largeur du libellé.
            _cap[i] = UiKit.Box(pill, "Touche", UiTheme.KeyCap, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(36f, 30f));
            var cl = _cap[i].gameObject.AddComponent<HorizontalLayoutGroup>();
            cl.padding = new RectOffset(10, 10, 2, 2);
            cl.childAlignment = TextAnchor.MiddleCenter;
            cl.childControlWidth = true;
            cl.childControlHeight = true;
            cl.childForceExpandWidth = false;
            cl.childForceExpandHeight = false;
            _cap[i].gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            _capTxt[i] = UiKit.Label(_cap[i].rectTransform, "Libelle", "", UiTheme.Size(TextSize.Body), UiTheme.Ink, TextAlignmentOptions.Center,
                                     UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(20f, 26f), false);
            _capTxt[i].textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.OneLine(_capTxt[i], UiTheme.Size(TextSize.Body));   // V33-RETRY-POSE : une ligne à toutes les tailles de texte

            _actTxt[i] = UiKit.Label(pill, "Action", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.MidlineLeft,
                                     UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(20f, 26f), true);
            _actTxt[i].textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.OneLine(_actTxt[i], UiTheme.Size(TextSize.Body));
            pill.gameObject.SetActive(false);
            return pill;
        }

        /// <summary>Affiche le texte d'invite (phrase du jeu, « touche : action » séparées par des points) : une ou deux
        /// pastilles au plus. Ne réécrit que si le texte ou le périphérique change.</summary>
        public void Set(string text)
        {
            if (_root == null) return;
            text = text ?? "";
            bool pad = Loc.PadMode;
            if (text == _last && pad == _pad) return;
            _last = text;
            _pad = pad;
            for (int i = 0; i < Max; i++) _pill[i].gameObject.SetActive(false);
            if (text.Length == 0) return;
            var parts = text.Split(new[] { Sep }, StringSplitOptions.RemoveEmptyEntries);
            int n = Math.Min(Max, parts.Length);
            for (int i = 0; i < n; i++)
            {
                string p = parts[i].Trim();
                int sep = p.IndexOf(" : ", StringComparison.Ordinal);
                // Une touche tient en un mot court (« E », « Entrée », « Échap », « Maj ») ; sinon la phrase s'affiche seule.
                bool keyed = sep > 0 && sep <= 10 && p.Substring(0, sep).IndexOf(' ') < 0;
                _pill[i].gameObject.SetActive(true);
                _cap[i].gameObject.SetActive(keyed);
                if (keyed)
                {
                    UiKit.SetText(_capTxt[i], p.Substring(0, sep));
                    _cap[i].color = pad ? UiTheme.Focus : UiTheme.KeyCap;
                    UiKit.SetText(_actTxt[i], p.Substring(sep + 3));
                }
                else UiKit.SetText(_actTxt[i], p);
            }
        }
    }
}
