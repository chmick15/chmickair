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
    // Partie « MainMenu.Settings.cs » de MainMenu. Phase 2, lots 3 et 4 : Réglages en groupes titrés (panneaux du kit),
    // une ligne par réglage (libellé à gauche, commande à droite ; un curseur a sa valeur sur la ligne du libellé).
    // Les helpers de mise en page (KitFlow, KitOpen, KitClose, KitLabel, KitPicker, KitToggle, KitSlider) servent aussi
    // à Météo et Pilotage. Deux colonnes de 400 px à 100 % ; une colonne au-delà (texte 125-150 %), dans une zone défilante.
    public sealed partial class MainMenu
    {
        /// <summary>Curseur de mise en page : colonne (x, largeur) et position verticale courante, en px de référence.</summary>
        sealed class KitFlow
        {
            public float X, W, Y;
            public KitFlow(float x, float w, float y = 0f) { X = x; W = w; Y = y; }
        }

        /// <summary>Sélecteur « Interface en vol » (lot 1) : 0 essentiel (défaut), 1 complet, 2 masqué. Les libellés UI1_HUD_*.
        /// Appelé à la construction et à chaque rafraîchissement du menu (MainMenu.Refresh, qui doit l'appeler à la place
        /// de l'ancienne liste MENU_HUD_*).</summary>
        void RefreshHudPicker()
        {
            if (_hud == null) return;
            _hud.SetOptions(new[] { Loc.Get("UI1_HUD_ESSENTIAL"), Loc.Get("UI1_HUD_COMPLETE"), Loc.Get("UI1_HUD_MASKED") }, GameSettings.HudSetting);
        }

        /// <summary>Chantier 5 (P7) : libellés des quatre modes de visualisation des colonnes de thermique (aucune, marqueurs, colonnes,
        /// complet). Changer ce réglage ne touche ni la musique ni le vol : c'est un affichage local.</summary>
        void RefreshThermVizPicker()
        {
            if (_thermViz == null) return;
            _thermViz.SetOptions(new[] { Loc.Get("THERMIVIZ_OFF"), Loc.Get("THERMIVIZ_MARKERS"), Loc.Get("THERMIVIZ_COLUMNS"), Loc.Get("THERMIVIZ_FULL") },
                                 (int)GameSettings.ThermalViz);
        }

        /// <summary>Hauteur d'une ligne de réglage (libellé à gauche, commande à droite).</summary>
        const float KitRowH = 56f;   // retour client du 14/12/2026 : lignes plus hautes (zones cliquables ≥ 40 px, ici 56)
        /// <summary>Hauteur d'un curseur : valeur sur la ligne du libellé, piste dessous.</summary>
        const float KitSliderH = 80f;
        /// <summary>Hauteur de la barre de titre d'un groupe (titre doré du panneau du kit).</summary>
        const float KitTitleH = 52f;
        const float KitGroupGap = 16f;

        /// <summary>Ouvre un groupe titré à la position du curseur : le panneau du kit ; sa hauteur est réglée par KitClose.</summary>
        Image KitOpen(RectTransform page, KitFlow f, string key, string name)
        {
            var img = Widgets.Panel(page, name, TL, TL, V(f.X, f.Y), new Vector2(f.W, KitTitleH), null, Loc.Get(key));
            KitTitle(img, key);
            f.Y += KitTitleH;
            return img;
        }

        /// <summary>Repère le titre d'un panneau du kit pour le relire au changement de langue.</summary>
        void KitTitle(Image panel, string key)
        {
            var t = panel.transform.Find("Titre");
            var tmp = t != null ? t.GetComponent<TextMeshProUGUI>() : null;
            if (tmp != null) _texts.Add((tmp, key));
        }

        /// <summary>Règle la hauteur d'un panneau du kit (et de son filet, frère du panneau).</summary>
        static void KitSize(Image panel, float w, float h)
        {
            UiKit.Resize(panel.rectTransform, new Vector2(w, h));
            var filet = panel.transform.parent.Find(panel.name + " filet");
            if (filet != null) Widgets.FitEdge((RectTransform)filet, panel.rectTransform);
        }

        /// <summary>Ferme un groupe : sa hauteur suit ses lignes ; le curseur passe au groupe suivant. Renvoie sa hauteur.</summary>
        static float KitClose(Image panel, KitFlow f, float top)
        {
            float h = f.Y - top + 10f;
            KitSize(panel, f.W, h);
            f.Y = top + h + KitGroupGap;
            return h;
        }

        /// <summary>Libellé d'une ligne (corps du thème), à la position (x, y) du haut de la ligne ; une seule ligne.</summary>
        TextMeshProUGUI KitLabel(RectTransform page, float x, float y, float w, string key)
        {
            var t = UiKit.Label(page, "Libelle", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft,
                                TL, TL, V(x, y), new Vector2(w, 28f));
            UiKit.Shrinkable(t, 0.8f);
            _texts.Add((t, key));
            return t;
        }

        /// <summary>Valeur courante à droite de la ligne du libellé (pourcentage, réglage).</summary>
        static TextMeshProUGUI KitValue(RectTransform page, float x, float y, float w) =>
            UiKit.Label(page, "Valeur", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.MidlineRight, TL, TL,
                        V(x, y), new Vector2(w, 26f));

        /// <summary>Ligne à sélecteur : libellé à gauche, liste déroulante à droite. Avance le curseur d'une ligne.</summary>
        UiKit.Picker KitPicker(RectTransform page, KitFlow f, string key, string[] options, int selected, Action<int> onPick, float pickW = 224f)
        {
            KitLabel(page, f.X + 16f, f.Y + (KitRowH - 28f) / 2f, f.W - pickW - 40f, key);
            var p = new UiKit.Picker(page, TL, TL, V(f.X + f.W - 16f - pickW, f.Y + (KitRowH - 40f) / 2f), pickW, options, selected, onPick);
            f.Y += KitRowH;
            return p;
        }

        /// <summary>Ligne à interrupteur (libellé à gauche, interrupteur à droite : fond du kit). Avance le curseur.</summary>
        UiKit.Check KitToggle(RectTransform page, KitFlow f, bool on, Action<bool> onChange)
        {
            var c = Wrap(UiKit.ToggleRow(page, "", UiTheme.Size(TextSize.Body), V(f.X, f.Y + 3f), f.W, on, onChange, KitRowH - 6f));
            f.Y += KitRowH;
            return c;
        }

        /// <summary>Ligne à curseur : libellé et valeur sur la première ligne, piste dessous. Avance le curseur.</summary>
        UiKit.Slider01 KitSlider(RectTransform page, KitFlow f, string key, out TextMeshProUGUI value, float v, Action<float> onChange)
        {
            KitLabel(page, f.X + 16f, f.Y + 6f, f.W - 130f, key);
            value = KitValue(page, f.X + f.W - 16f - 100f, f.Y + 6f, 100f);
            var s = UiKit.Slider(page, TL, new Vector2(0f, 0.5f), V(f.X + 16f, f.Y + 58f), new Vector2(f.W - 32f, 32f), v, onChange);   // zone cliquable 32 px
            f.Y += KitSliderH;
            return s;
        }

        /// <summary>Carte d'un réglage à part (sans panneau) : une ligne cliquable du kit, pleine largeur. Avance le curseur.</summary>
        Button KitButtonRow(RectTransform page, KitFlow f, string key, Action onClick)
        {
            var b = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(f.X + 8f, f.Y + 6f), new Vector2(f.W - 16f, 44f), onClick,
                                 TextAlignmentOptions.MidlineLeft);
            Widgets.Style(b, Role.Normal);
            _texts.Add((b.GetComponentInChildren<TextMeshProUGUI>(), key));
            f.Y += KitRowH;
            return b;
        }

        // ------------------------------------------------------------------
        // Réglages : jeu et son à gauche, affichage, carte, pilote et codes à droite
        // ------------------------------------------------------------------

        /// <summary>v33 : curseurs ajoutés au groupe jeu (stick droit, plafonds clavier) et leurs valeurs.</summary>
        UiKit.Slider01 _stickSens, _brakeCap, _speedbarCap;
        TextMeshProUGUI _stickSensValue, _brakeCapValue, _speedbarCapValue;

        void BuildSettings(RectTransform page)
        {
            bool s = Stacked;
            // Une colonne au-delà de 100 % : l'ordre de lecture (haut en bas) donne aussi l'ordre du focus.
            var a = new KitFlow(0f, s ? FullW : ColW);
            var b = s ? a : new KitFlow(Col2, ColW);

            // Colonne gauche : jeu (vitesse, fatigue, charge, sensibilité, poids, interface, sauvegarde) et son.
            float top = a.Y;
            float yGame = a.Y;
            var g = KitOpen(page, a, "UI3_SET_GAME", "Groupe jeu");
            _speed = KitPicker(page, a, "MENU_WALK_SPEED", new[] { "" }, 0, i => GameSettings.SetWalkSpeed(i));
            _fatigue = KitToggle(page, a, GameSettings.Fatigue, on => GameSettings.SetFatigue(on));
            _bag = KitPicker(page, a, "MENU_BAG", new[] { "" }, 0, i => GameSettings.SetBag(i));
            _sens = KitSlider(page, a, "MENU_SENSITIVITY", out _sensValue, (GameSettings.LookSensitivity - 0.5f) / 1.5f,
                              v => GameSettings.SetLookSensitivity(0.5f + v * 1.5f));
            // v33 : sensibilité du stick droit (à côté de la souris), et plafonds du clavier : frein S (molette), accélérateur (Alt + molette).
            _stickSens = KitSlider(page, a, "V33K_MENU_STICK_SENS", out _stickSensValue, (GameSettings.StickLookSensitivity - 0.5f) / 1.5f,
                                   v => GameSettings.SetStickLookSensitivity(0.5f + v * 1.5f));
            _brakeCap = KitSlider(page, a, "V33K_MENU_BRAKE_CAP", out _brakeCapValue, (GameSettings.BrakeCapPct - KeyDosage.MinPct) / 80f,
                                  v => GameSettings.SetBrakeCapPct(KeyDosage.MinPct + Mathf.RoundToInt(v * 8f) * KeyDosage.StepPct));
            _speedbarCap = KitSlider(page, a, "V33K_MENU_SPEEDBAR_CAP", out _speedbarCapValue, (GameSettings.SpeedbarCapPct - KeyDosage.MinPct) / 80f,
                                     v => GameSettings.SetSpeedbarCapPct(KeyDosage.MinPct + Mathf.RoundToInt(v * 8f) * KeyDosage.StepPct));
            // Poids du pilote nu (v18) : entre dans la masse en vol et la plage de PTV (le matériel s'y ajoute).
            _pilotKg = KitPicker(page, a, "MENU_PILOT_KG", new[] { "" }, 0, i => GameSettings.SetPilotKgIndex(i));
            _hud = KitPicker(page, a, "MENU_HUD", new[] { "" }, 0, i => GameSettings.SetHudMode(i));
            RefreshHudPicker();
            // Aide sous le sélecteur (lot 1) : la touche H règle le mode en vol.
            var hudHint = UiKit.Label(page, "Aide interface", "", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TextAlignmentOptions.MidlineLeft,
                                      TL, TL, V(a.X + 16f, a.Y - 6f), new Vector2(a.W - 32f, 22f));
            _texts.Add((hudHint, "UI3_HUD_HINT"));
            a.Y += 22f;
            _thermViz = KitPicker(page, a, "THERMIVIZ_LABEL", new[] { "" }, 0, i => GameSettings.SetThermalViz(i), 272f);
            RefreshThermVizPicker();
            // V34 : aide sous le sélecteur : les thermiques n'existent qu'à partir d'environ 10 h (le matin, rien ne s'affiche).
            var thermHint = UiKit.Label(page, "Aide thermiques", "", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TextAlignmentOptions.MidlineLeft,
                                        TL, TL, V(a.X + 16f, a.Y - 6f), new Vector2(a.W - 32f, 22f));
            _texts.Add((thermHint, "THERMIVIZ_HINT"));
            a.Y += 22f;
            // Sauvegarde (v19) : « Dernière sauvegarde » et sa date ; un clic ouvre « Sauvegarde et progression ».
            _saveCard = KitButtonRow(page, a, "SAVE_CARD", OpenSave);
            _saveCard.GetComponentInChildren<TextMeshProUGUI>().margin = new Vector4(12f, 0f, 170f, 0f);
            _saveValue = UiKit.Label(_saveCard.transform, "Valeur", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary,
                                     TextAlignmentOptions.MidlineRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f),
                                     new Vector2(160f, 26f), false);
            KitClose(g, a, top);

            top = a.Y;
            float ySound = a.Y;
            g = KitOpen(page, a, "MENU_SEC_SOUND", "Groupe son");
            _master = KitSlider(page, a, "MENU_VOL_MASTER", out _masterValue, GameSettings.MasterVolume, v => GameSettings.SetMasterVolume(v));
            _ambience = KitSlider(page, a, "MENU_VOL_AMBIENCE", out _ambienceValue, GameSettings.AmbienceVolume, v => GameSettings.SetAmbienceVolume(v));
            // v25 : musique d'accompagnement en vol (désactivée par défaut) et son volume propre.
            _gameMusic = KitToggle(page, a, GameSettings.GameMusic, on => GameSettings.SetGameMusic(on));
            _gameMusicVol = KitSlider(page, a, "MENU_GAME_MUSIC_VOL", out _gameMusicValue, GameSettings.GameMusicVolume, v => GameSettings.SetGameMusicVolume(v));
            // 2026-12-14 : « Musique : Automatique / piste » : Automatique suit le jeu (menu : rotation, vol : vallée, vitesse : Volt…) ;
            // une piste choisie est jouée tout de suite (aperçu dans Réglages) et partout.
            _musicTrack = KitPicker(page, a, "V34_MUSIC_TRACK", MusicTrackNames(), GameSettings.GameMusicTrackIndex, i => GameSettings.SetGameMusicTrackIndex(i), 224f);
            KitClose(g, a, top);
            float ySoundEnd = a.Y;

            // Colonne droite : affichage (qualité, fenêtre, unité, langue, images par seconde, champ de vision).
            top = b.Y;
            float yDisplay = b.Y;
            g = KitOpen(page, b, "UI3_SET_DISPLAY", "Groupe affichage");
            _quality = KitPicker(page, b, "GFX_PRESET", new[] { "" }, 0, i => GameSettings.SetQuality(i));
            _displayBtn = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(b.X + 8f, b.Y + 6f), new Vector2(b.W - 16f, 40f), OpenDisplay,
                                       TextAlignmentOptions.Center);
            Widgets.Style(_displayBtn, Role.Normal);
            _texts.Add((_displayBtn.GetComponentInChildren<TextMeshProUGUI>(), "GFX_OPEN"));
            b.Y += KitRowH;
            _windUnit = KitPicker(page, b, "MENU_WIND_UNIT", new[] { "" }, 0, i => GameSettings.SetWindKmh(i == 0));
            _lang = KitPicker(page, b, "MENU_LANGUAGE", Loc.Names, Loc.LangIndex, i => GameSettings.SetLanguage(i));
            _ips = KitToggle(page, b, GameSettings.ShowIps, on => GameSettings.SetShowIps(on));
            _fov = KitSlider(page, b, "MENU_FOV", out _fovValue, (GameSettings.FirstPersonFov - 75f) / 45f,
                             v => GameSettings.SetFirstPersonFov(75f + v * 45f));
            KitClose(g, b, top);

            // Carte (mini-carte à pied, nord en haut) et nom du pilote (v22).
            top = b.Y;
            g = KitOpen(page, b, "UI3_SET_MAP", "Groupe carte");
            _miniMap = KitToggle(page, b, GameSettings.MiniMapOn, on => GameSettings.SetMiniMapOn(on));
            _miniNorth = KitToggle(page, b, GameSettings.MiniMapNorth, on => GameSettings.SetMiniMapNorth(on));
            KitClose(g, b, top);

            top = b.Y;
            float yPilot = b.Y;
            g = KitOpen(page, b, "UI3_SET_PILOT", "Groupe pilote");
            KitLabel(page, b.X + 16f, b.Y + 6f, b.W - 32f, "PILOT_NAME");
            _pilotName = PilotCreation.MakeNameField(page, V(b.X + 16f, b.Y + 30f), new Vector2(b.W - 32f, 36f), Loc.Get("PILOT_NAME_PLACEHOLDER"));
            _pilotName.text = PlayerInventory.Shared.PilotName;
            _pilotName.onEndEdit.AddListener(CommitPilotName);
            b.Y += 74f;
            KitClose(g, b, top);

            // Code secret (v23) et personnages spéciaux (v30, visibles après le code « kim_possible »).
            BuildSecretCard(page, b);
            BuildSpecialCard(page, b);

            // Chaque groupe est une zone de la page : la page défile (une colonne à 100 % et au-delà).
            page.sizeDelta = new Vector2(page.sizeDelta.x, Math.Max(a.Y, b.Y) + 16f);
            var pageScroll = page.parent != null ? page.parent.GetComponent<ScrollRect>() : null;
            if (pageScroll != null)
                foreach (var item in new Selectable[] { _speed.Button, _fatigue.Button, _bag.Button, _sens, _stickSens, _brakeCap, _speedbarCap, _pilotKg.Button, _hud.Button, _thermViz.Button, _saveCard,
                                                        _master, _ambience, _gameMusic.Button, _gameMusicVol, _musicTrack.Button, _quality.Button, _displayBtn,
                                                        _windUnit.Button, _lang.Button, _ips.Button, _fov, _miniMap.Button, _miniNorth.Button,
                                                        _pilotName, _secretField, _secretOk, _specialNormal, _specialJimena })
                    UiKit.AddScrollFollow(item, pageScroll);

            float yEnd = Math.Max(a.Y, b.Y);
            BuildSectionBar(page, pageScroll, new[] { ("V34_SET_SEC_GAME", yGame, ySound), ("V34_SET_SEC_SOUND", ySound, ySoundEnd),
                                                      ("V34_SET_SEC_DISPLAY", yDisplay, yPilot), ("V34_SET_SEC_PILOT", yPilot, yEnd) });

            var colA = new Selectable[] { _speed.Button, _fatigue.Button, _bag.Button, _sens, _stickSens, _brakeCap, _speedbarCap, _pilotKg.Button, _hud.Button, _thermViz.Button, _saveCard,
                                          _master, _ambience, _gameMusic.Button, _gameMusicVol, _musicTrack.Button };
            var colB = new Selectable[] { _quality.Button, _displayBtn, _windUnit.Button, _lang.Button, _ips.Button, _fov,
                                          _miniMap.Button, _miniNorth.Button, _pilotName, _secretField, _secretOk, _specialNormal, _specialJimena };
            if (s)
            {
                // Une colonne : la navigation suit l'ordre de lecture (haut en bas).
                var all = new List<Selectable>(colA);
                all.AddRange(colB);
                UiKit.Column(all, _sectionChips[0]);
                LinkSectionBar(_speed.Button);
                return;
            }
            UiKit.Column(colA, _sectionChips[0]);
            UiKit.Column(colB, _sectionChips[Mathf.Min(2, _sectionChips.Length - 1)]);
            UiKit.LinkSide(_master, _ambience);
            LinkSectionBar(_speed.Button);
        }

        // ------------------------------------------------------------------
        // Sections des Réglages (2026-12-14) : une barre de boutons au-dessus de la page défilante (Jeu, Son, Affichage, Pilote & code).
        // Un clic fait défiler la page jusqu'à la section, en place (le focus reste sur la section) ; clavier : ← → puis Entrée.
        // ------------------------------------------------------------------
        Button[] _sectionChips = new Button[0];

        (float Y0, float Y1)[] _sectionSpans = new (float, float)[0];
        bool[] _chipOn = new bool[0];
        ScrollRect _sectionScroll;

        /// <summary>La section visible est en évidence (même style que l'onglet choisi) ; mise à jour au défilement et à la navigation.
        /// Une section est « visible » si sa zone touche la moitié haute de la zone défilante (deux colonnes : Jeu et Affichage ensemble).</summary>
        void UpdateSectionHighlight()
        {
            if (_tab != Tab.Settings || _sectionScroll == null || _sectionScroll.content == null || _sectionChips.Length == 0) return;
            float off = _sectionScroll.content.anchoredPosition.y;
            float viewH = _sectionScroll.viewport != null ? _sectionScroll.viewport.rect.height : 300f;
            for (int i = 0; i < _sectionChips.Length && i < _sectionSpans.Length; i++)
            {
                bool on = _sectionSpans[i].Y1 > off + 4f && _sectionSpans[i].Y0 < off + viewH * 0.5f;
                if (on == _chipOn[i]) continue;
                _chipOn[i] = on;
                Widgets.ToggleStyle(_sectionChips[i], on);
            }
        }

        void BuildSectionBar(RectTransform content, ScrollRect scroll, (string Key, float Y0, float Y1)[] sections)
        {
            _sectionScroll = scroll;
            _sectionSpans = new (float, float)[sections.Length];
            _chipOn = new bool[sections.Length];
            for (int i = 0; i < sections.Length; i++) _sectionSpans[i] = (sections[i].Y0, sections[i].Y1);
            var outer = content.parent != null ? content.parent.parent as RectTransform : null;   // la page (le contenu défile dans sa zone)
            _sectionChips = new Button[sections.Length];
            if (outer == null || scroll == null) return;
            float gap = 8f, w = (ContentW - gap * (sections.Length - 1)) / sections.Length;
            for (int i = 0; i < sections.Length; i++)
            {
                float target = sections[i].Y0;
                var b = UiKit.Button(outer, "", UiTheme.Size(TextSize.Caption), TL, TL, V(i * (w + gap), 2f), new Vector2(w, 38f), () => ScrollSettingsTo(scroll, target), TextAlignmentOptions.Center);
                Widgets.Style(b, Role.Normal);
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                UiKit.Shrinkable(label, 0.75f);
                _texts.Add((label, sections[i].Key));
                _sectionChips[i] = b;
            }
        }

        static void ScrollSettingsTo(ScrollRect scroll, float y)
        {
            if (scroll == null || scroll.content == null) return;
            float viewH = scroll.viewport != null ? scroll.viewport.rect.height : ((RectTransform)scroll.transform).rect.height;
            scroll.StopMovement();
            scroll.content.anchoredPosition = new Vector2(scroll.content.anchoredPosition.x,
                ChMickair.Sim.Hud.MenuViewMemory.KeepOffset(y, scroll.content.rect.height, viewH));
        }

        /// <summary>Navigation de la barre de sections : ← → entre sections, ↑ l'onglet, ↓ le premier réglage ; elle est le point d'entrée de la page.</summary>
        void LinkSectionBar(Selectable firstSetting)
        {
            var tab = _tabButtons[(int)Tab.Settings];
            for (int i = 0; i < _sectionChips.Length; i++)
                UiKit.Link(_sectionChips[i], tab, firstSetting, i > 0 ? _sectionChips[i - 1] : null, i + 1 < _sectionChips.Length ? _sectionChips[i + 1] : null);
            var n = firstSetting.navigation; n.selectOnUp = _sectionChips[0]; firstSetting.navigation = n;
            _firstOf[(int)Tab.Settings] = _sectionChips.Length > 0 ? _sectionChips[0] : firstSetting;
        }

        /// <summary>Groupe « Code secret » (v23) : champ et « Valider ». Le résultat s'écrit sous le champ ; l'invite ne donne
        /// aucun indice (« Il existe des codes secrets… »).</summary>
        void BuildSecretCard(RectTransform page, KitFlow f)
        {
            float top = f.Y;
            var g = KitOpen(page, f, "SECRET_CODE", "Groupe code secret");
            KitLabel(page, f.X + 16f, f.Y + 6f, f.W - 32f, "SECRET_CODE");
            _secretField = PilotCreation.MakeNameField(page, V(f.X + 16f, f.Y + 30f), new Vector2(f.W - 32f - 112f, 36f), Loc.Get("SECRET_CODE_PLACEHOLDER"));
            // v25.3 : Entrée pendant la saisie valide le code, puis le champ reste en saisie (un code faux se corrige sans
            // nouvel appui). Entrée sur un champ seulement sélectionné : il passe en saisie, sans valider.
            _secretField.onSubmit.AddListener(_ =>
            {
                if (!_secretField.isFocused) return;
                CommitSecretCode();
                _secretField.ActivateInputField();
            });
            _secretOk = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(f.X + f.W - 16f - 100f, f.Y + 30f), new Vector2(100f, 36f), CommitSecretCode);
            Widgets.Style(_secretOk, Role.Primary);
            _texts.Add((_secretOk.GetComponentInChildren<TextMeshProUGUI>(), "SECRET_CODE_OK"));
            _secretStatus = UiKit.Label(page, "Message", "", UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft,
                                        TL, TL, V(f.X + 16f, f.Y + 72f), new Vector2(f.W - 32f, 22f));
            UiKit.SetText(_secretStatus, Loc.Get("SECRET_CODE_HINT"));
            _texts.Add((_secretStatus, "SECRET_CODE_HINT"));
            f.Y += 104f;
            KitClose(g, f, top);
        }

        /// <summary>« Valider » du code secret (v23) : « bicicleta » (sans casse ni accents) débloque le vélo, message et son
        /// dans le jeu ; un autre texte affiche « Code inconnu ».</summary>
        void CommitSecretCode()
        {
            var r = _owner.EnterSecretCode != null ? _owner.EnterSecretCode(_secretField.text) : SecretCodeResult.Unknown;
            // v26 : « parapente » (pièces) et « arcoiris » (arc-en-ciel) ; un code déjà saisi ou inconnu garde le texte, pour le corriger.
            string text;
            switch (r)
            {
                case SecretCodeResult.Bicycle: text = Loc.Get("SECRET_CODE_BIKE"); break;
                case SecretCodeResult.AlreadyUsed: text = Loc.Get("SECRET_CODE_USED"); break;
                case SecretCodeResult.Coins: text = Loc.F("SECRET_CODE_COINS", ChMickair.Sim.TextFormat.Coins(SecretCodes.CoinsReward, Loc.Get)); break;
                case SecretCodeResult.Rainbow: text = Loc.Get("SECRET_CODE_RAINBOW"); break;
                case SecretCodeResult.CodeUsed: text = Loc.Get("SECRET_CODE_ALREADY"); break;
                case SecretCodeResult.Character: text = Loc.Get("SECRET_CODE_CHARACTER"); break;   // v30 : « kim_possible »
                case SecretCodeResult.Bus: text = Loc.Get("SECRET_CODE_BUS"); break;               // v30 : « bus_magique »
                default: text = Loc.Get("SECRET_CODE_UNKNOWN"); break;
            }
            UiKit.SetText(_secretStatus, text);
            bool accepted = r == SecretCodeResult.Bicycle || r == SecretCodeResult.AlreadyUsed || r == SecretCodeResult.Coins || r == SecretCodeResult.Rainbow
                            || r == SecretCodeResult.Character || r == SecretCodeResult.Bus;
            _secretStatus.color = accepted ? Good : Warn;
            if (accepted) _secretField.text = "";
            if (r == SecretCodeResult.Character) RefreshSpecialCard();
        }

        /// <summary>Groupe « Personnages spéciaux » (v30) : visible seulement après le code « kim_possible ». Deux choix, le
        /// pilote normal ou Jimena Julez (voile Rufus), une fiche de deux lignes. Le choix est sauvegardé (HikeFlyGame).</summary>
        void BuildSpecialCard(RectTransform page, KitFlow f)
        {
            // Conteneur masquable : le panneau et ses boutons y vivent (SetActive selon le déblocage).
            var box = new GameObject("PersonnagesSpeciaux", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(page, false);
            box.anchorMin = box.anchorMax = box.pivot = UiKit.TopLeft;
            UiKit.Move(box, Vector2.zero);
            UiKit.Resize(box, Vector2.zero);
            _specialBox = box;
            float top = f.Y;
            var g = KitOpen(box, f, "SPECIAL_CHARS", "Groupe personnages spéciaux");
            _specialStatus = UiKit.Label(box, "Etat", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft,
                                         TL, TL, V(f.X + 16f, f.Y + 4f), new Vector2(f.W - 32f, 26f));
            f.Y += 34f;
            float bw = (f.W - 40f) / 2f;
            _specialNormal = UiKit.Button(box, "", UiTheme.Size(TextSize.Body), TL, TL, V(f.X + 16f, f.Y + 4f), new Vector2(bw, 40f), () => ChooseSpecial(false));
            Widgets.Style(_specialNormal, Role.Normal);
            _texts.Add((_specialNormal.GetComponentInChildren<TextMeshProUGUI>(), "SPECIAL_CHARS_NORMAL_BTN"));
            _specialJimena = UiKit.Button(box, "", UiTheme.Size(TextSize.Body), TL, TL, V(f.X + 24f + bw, f.Y + 4f), new Vector2(bw, 40f), () => ChooseSpecial(true));
            Widgets.Style(_specialJimena, Role.Normal);
            _texts.Add((_specialJimena.GetComponentInChildren<TextMeshProUGUI>(), "SPECIAL_CHARS_NELL_BTN"));
            f.Y += 50f;
            var fiche = UiKit.Paragraph(box, "Fiche", UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TL, TL, V(f.X + 16f, f.Y + 4f), f.W - 32f);
            UiKit.SetText(fiche, Loc.Get("SPECIAL_NELL_FICHE"));
            _texts.Add((fiche, "SPECIAL_NELL_FICHE"));
            f.Y += 72f;
            _specialNormal.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = _specialJimena };
            _specialJimena.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = _specialNormal };
            KitClose(g, f, top);
            RefreshSpecialCard();
        }

        /// <summary>Choisit le personnage (vrai : Jimena Julez) ou le pilote normal (faux), puis rafraîchit la carte.</summary>
        void ChooseSpecial(bool special)
        {
            _owner.SetSpecialCharacter?.Invoke(special);
            RefreshSpecialCard();
        }

        /// <summary>Affiche ou masque le groupe « Personnages spéciaux » selon le déblocage, et écrit le choix courant.</summary>
        void RefreshSpecialCard()
        {
            if (_specialBox == null) return;
            var inv = PlayerInventory.Shared;
            bool unlocked = SpecialPilot.Unlocked(inv);
            _specialBox.gameObject.SetActive(unlocked);
            if (!unlocked) return;
            bool jimena = SpecialPilot.Active(inv);
            UiKit.SetText(_specialStatus, Loc.Get(jimena ? "SPECIAL_CHARS_STATUS_NELL" : "SPECIAL_CHARS_STATUS_NORMAL"));
        }

        /// <summary>Nom du pilote saisi dans les Réglages (v22) : nettoyé (16 caractères au plus), écrit dans la progression.</summary>
        void CommitPilotName(string raw)
        {
            var inv = PlayerInventory.Shared;
            string name = PilotProfile.SanitizeName(raw);
            if (_pilotName != null) _pilotName.text = name;
            if (name == inv.PilotName) return;
            inv.PilotName = name;
            PlayerInventory.Save();
        }

        /// <summary>Musique des Réglages (v25) : démarre à l'ouverture de l'onglet, s'arrête (fondu) à sa fermeture. Elle est
        /// unique (TitleMusic.OptionsInstance) et ne se relance jamais si elle joue déjà : reconstruire le menu (langue, taille
        /// du texte) ou changer une option ne la redémarre plus (MusicPolicy.ForOptionsMusic).</summary>
        void OptionsMusic(bool on)
        {
            // Musique allumée : l'ambiance du jeu joue la piste (aperçu) ; le générique seulement musique éteinte (MusicPolicy).
            switch (ChMickair.Sim.Audio.MusicPolicy.ForOptionsMusic(TitleMusic.OptionsActive, on, GameSettings.GameMusic))
            {
                case ChMickair.Sim.Audio.MusicAction.Start: TitleMusic.OptionsInstance().Play(); break;
                case ChMickair.Sim.Audio.MusicAction.Stop: TitleMusic.OptionsExisting?.FadeOut(0.8f); break;
            }
        }
    }
}
