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
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChMickair.Game.UI
{
    // Partie « MainMenu.Dialogs.cs » de MainMenu. Phase 2, lot 4 : les dialogues (quitter, sauvegarde, affichage, question,
    // glossaire) sont des panneaux du kit centrés sur le menu : titre doré, filet, boutons par rôle (Normal, Primary,
    // Danger, Ghost). Mêmes actions, mêmes focus et même retour (Échap, B) qu'avant.
    public sealed partial class MainMenu
    {
        /// <summary>Panneau de dialogue du kit (titre doré, clé relue au changement de langue), en coordonnées du dialogue.
        /// Bloc 3, lot 2 : « carte éclairée » (fond Crête, plus clair que le menu) et petite vignette discrète à droite de
        /// l'en-tête (mêmes pictogrammes que les onglets : TabVignetteArt), sans toucher au titre.</summary>
        RectTransform DialogPanel(RectTransform parent, string name, string titleKey, float x, float y, float w, float h, int vignette = -1)
        {
            var img = Widgets.Panel(parent, name, TL, TL, V(x, y), new Vector2(w, h), null, Loc.Get(titleKey));
            KitTitle(img, titleKey);
            img.color = new Color(UiTheme.CardIdle.r, UiTheme.CardIdle.g, UiTheme.CardIdle.b, 1f);   // carte éclairée : le texte y garde l'AA (paires « Dialogue : … / carte »)
            if (vignette >= 0 && vignette < TabVignettes.Count)
            {
                float pad = UiTheme.Pad(TextSize.Heading), box = 32f;
                var vig = UiKit.Box(img.rectTransform, "Vignette", new Color(1f, 1f, 1f, 0.9f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                                    new Vector2(-pad, -pad), new Vector2(box, box), TabVignetteArt.Get(vignette));
                vig.raycastTarget = false;
                vig.preserveAspect = true;
                var t = img.transform.Find("Titre") as RectTransform;   // le titre ne passe jamais sous la vignette
                if (t != null) t.sizeDelta = new Vector2(t.sizeDelta.x - box - UiTheme.Space.Tight, t.sizeDelta.y);
            }
            return (RectTransform)img.transform;
        }

        /// <summary>Voile sombre plein écran sous un dialogue : bloque les clics vers le menu.</summary>
        static void DialogScrim(RectTransform dialog)
        {
            var scrim = UiKit.Box(dialog, "Voile", UiTheme.Scrim, TL, TL, Vector2.zero, new Vector2(PanelW, PanelH), UiKit.Pixel);
            UiKit.Stretch(scrim.rectTransform);
            scrim.raycastTarget = true;
        }

        /// <summary>Bouton d'un dialogue (kit) ; son libellé est relu au changement de langue (clé `key`).</summary>
        Button DialogButton(RectTransform parent, string key, Role role, Vector2 pos, Vector2 size, Action onClick)
        {
            var b = Widgets.Button(parent, "", role, TL, TL, pos, size, onClick, TextSize.Body);
            _texts.Add((b.GetComponentInChildren<TextMeshProUGUI>(), key));
            return b;
        }

        /// <summary>Dialogue « Quitter le jeu ? » : voile, panneau du kit, Non (par défaut) et Oui.</summary>
        void BuildConfirm()
        {
            var mid = new Vector2(0.5f, 0.5f);
            _confirm = UiKit.Obj(_root, "Confirmation", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH));
            DialogScrim(_confirm);
            float dx = (PanelW - ConfirmW) / 2f, dy = (PanelH - ConfirmH) / 2f;
            DialogPanel(_confirm, "Dialogue", "UI3_CONFIRM", dx, dy, ConfirmW, ConfirmH, 0);
            _confirmQuestion = UiKit.Label(_confirm, "Question", "", UiTheme.Size(TextSize.Heading), UiTheme.TextPrimary, TextAlignmentOptions.Center,
                                           TL, TL, V(dx, dy + 58f), new Vector2(ConfirmW, 30f));
            // v20 : en vol, le dialogue prévient que le vol (et la manche) en cours seront perdus.
            _confirmWarn = UiKit.Paragraph(_confirm, "Avertissement", UiTheme.Size(TextSize.Body), UiTheme.StateWarning, TL, TL,
                                           V(dx + 28f, dy + 104f), ConfirmW - 56f);
            _confirmWarn.alignment = TextAlignmentOptions.Center;
            const float bw = 170f, bh = 44f, by = 172f;
            _confirmNo = DialogButton(_confirm, "MENU_NO", Role.Normal, V(dx + 40f, dy + by), new Vector2(bw, bh), () => HideQuitConfirm(true));
            _confirmYes = DialogButton(_confirm, "MENU_YES", Role.Danger, V(dx + ConfirmW - 40f - bw, dy + by), new Vector2(bw, bh), () => ConfirmYes());
            UiKit.Link(_confirmNo, null, null, null, _confirmYes);
            UiKit.Link(_confirmYes, null, null, _confirmNo, null);
            _confirm.gameObject.SetActive(false);
        }


        /// <summary>En vol (ou leçon, mission, compétition en cours) : le vol et la manche seront perdus.</summary>
        bool FlightAtStake => _owner.CurrentMode == ValleyBootstrap.PlayMode.Glider
                              || (_owner.Missions != null && _owner.Missions.Active) || (_owner.Competitions != null && _owner.Competitions.Active);


        /// <summary>« Retour au titre » : en vol, un dialogue prévient avant de perdre le vol ; à pied, retour direct.</summary>
        void AskTitle()
        {
            if (!FlightAtStake) { TitleRequested?.Invoke(); return; }
            _confirmForTitle = true;
            ShowConfirm();
        }


        /// <summary>Oui du dialogue : « Retour au titre » ou « Quitter » selon la demande.</summary>
        void ConfirmYes()
        {
            bool title = _confirmForTitle;
            HideQuitConfirm(false);
            if (title) TitleRequested?.Invoke();
            else QuitRequested?.Invoke();
        }


        void ShowQuitConfirm()
        {
            _confirmForTitle = false;
            ShowConfirm();
        }


        void ShowConfirm()
        {
            if (_confirm == null || _confirm.gameObject.activeSelf) return;
            if (_confirmQuestion != null) _confirmQuestion.text = Loc.Get(_confirmForTitle ? "MENU_TITLE_ASK" : "MENU_QUIT_ASK");
            if (_confirmWarn != null) _confirmWarn.text = FlightAtStake ? Loc.Get(_confirmForTitle ? "MENU_TITLE_FLIGHT_WARN" : "MENU_QUIT_FLIGHT_WARN") : "";
            _confirm.SetAsLastSibling();
            _confirm.gameObject.SetActive(true);
            _panelGroup.interactable = false;
            _panelGroup.blocksRaycasts = false;
            var es = UiKit.Events;
            if (es != null) es.SetSelectedGameObject(_confirmNo.gameObject);
        }


        /// <summary>Ferme le dialogue (Non, Échap du menu ou Oui) ; le focus revient sur Quitter si demandé.</summary>
        bool HideQuitConfirm(bool refocus)
        {
            if (_confirm == null || !_confirm.gameObject.activeSelf) return false;
            _confirm.gameObject.SetActive(false);
            _panelGroup.interactable = true;
            _panelGroup.blocksRaycasts = true;
            if (refocus)
            {
                var es = UiKit.Events;
                if (es != null) es.SetSelectedGameObject(_quit.gameObject);
            }
            return true;
        }


        // ------------------------------------------------------------------
        // Sauvegarde (v19) : carte dans Réglages, dialogue « Sauvegarde et progression », confirmation (Non par défaut)
        // ------------------------------------------------------------------

        /// <summary>Carte de Réglages : « Dernière sauvegarde » et l'heure de la dernière écriture réussie.</summary>
        void RefreshSaveCard()
        {
            if (_saveCard == null) return;
            _ = PlayerInventory.Shared;
            // v24 : la carte est étroite (196 px) : « Aucune » suffit ; le dialogue garde la phrase complète.
            UiKit.SetText(_saveValue, PlayerInventory.LastSaved.HasValue ? SavedText(PlayerInventory.LastSaved) : Loc.Get("SAVE_NEVER_SHORT"));
        }


        /// <summary>Dialogue « Sauvegarde et progression » : exporter, importer la dernière copie, ouvrir le dossier,
        /// recommencer depuis le début (avec confirmation). Au-dessus du panneau, comme le glossaire.</summary>
        void BuildSave()
        {
            var mid = new Vector2(0.5f, 0.5f);
            _save = UiKit.Obj(_root, "Sauvegarde", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH));
            DialogScrim(_save);
            float dx = (PanelW - SaveW) / 2f, dy = (PanelH - SaveH) / 2f;
            DialogPanel(_save, "Dialogue", "SAVE_TITLE", dx, dy, SaveW, SaveH, 5);
            var body = UiKit.Paragraph(_save, "Texte", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TL, TL, V(dx + 40f, dy + 62f), SaveW - 80f);
            _texts.Add((body, "SAVE_BODY"));
            _saveLastLine = UiKit.Label(_save, "Derniere", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.MidlineLeft,
                                        TL, TL, V(dx + 40f, dy + 150f), new Vector2(SaveW - 80f, 26f));
            _saveFileLine = UiKit.Paragraph(_save, "Fichier", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TL, TL, V(dx + 40f, dy + 178f), SaveW - 80f);

            float bx1 = dx + 40f, bx2 = dx + 370f, by = dy + 218f;   // deux colonnes de 290 px, 40 px entre elles
            const float bw = 290f, bh = 42f;
            _saveExport = DialogButton(_save, "SAVE_EXPORT", Role.Normal, V(bx1, by), new Vector2(bw, bh), ExportSave);
            _saveImport = DialogButton(_save, "SAVE_IMPORT", Role.Normal, V(bx2, by), new Vector2(bw, bh), AskImport);
            _saveOpenDir = DialogButton(_save, "SAVE_OPEN_DIR", Role.Normal, V(bx1, by + 52f), new Vector2(bw, bh), OpenSaveFolder);
            _saveNow = DialogButton(_save, "SAVE_NOW", Role.Primary, V(bx2, by + 52f), new Vector2(bw, bh), SaveNow);   // v22 : sauvegarde maintenant
            // v21 : « Recommencer » a sa propre ligne, en alerte, loin d'« Importer » ; « Fermer » est à côté.
            _saveRestart = DialogButton(_save, "SAVE_RESTART", Role.Danger, V(bx1, by + 120f), new Vector2(bw, bh), () => AskRestart());
            _saveClose = DialogButton(_save, "SAVE_CLOSE", Role.Ghost, V(bx2, by + 120f), new Vector2(bw, bh), () => HideSave());
            _saveStatus = UiKit.Paragraph(_save, "Message", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TL, TL, V(dx + 40f, dy + 392f), SaveW - 80f);
            UiKit.Link(_saveExport, null, _saveOpenDir, null, _saveImport);
            UiKit.Link(_saveImport, null, _saveNow, _saveExport, null);
            UiKit.Link(_saveOpenDir, _saveExport, _saveRestart, null, _saveNow);
            UiKit.Link(_saveNow, _saveImport, _saveClose, _saveOpenDir, null);
            UiKit.Link(_saveRestart, _saveOpenDir, null, null, _saveClose);
            UiKit.Link(_saveClose, _saveNow, null, _saveRestart, null);
            _save.gameObject.SetActive(false);
        }


        // ------------------------------------------------------------------
        // Affichage (v20) : dialogue ouvert depuis Réglages. Fenêtre et plein écran, VSync et limite d'images : réglages
        // séparés du préréglage graphique (qui règle le rendu lui-même).
        // ------------------------------------------------------------------

        void BuildDisplay()
        {
            var mid = new Vector2(0.5f, 0.5f);
            _display = UiKit.Obj(_root, "Affichage", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH));
            DialogScrim(_display);
            // Une seule colonne dans une zone défilante, à toutes les tailles de texte (comme Réglages) : le titre du panneau
            // reste en haut, le contenu défile dans la zone.
            float H = PanelH - 24f, dx = (PanelW - DisplayW) / 2f, dy = (PanelH - H) / 2f;
            DialogPanel(_display, "Dialogue", "GFX_TITLE", dx, dy, DisplayW, H, 5);
            const float zoneY = 56f, colX = 40f, colW = DisplayW - 110f, contentH = 700f;
            float zoneH = H - zoneY - 76f;
            var content = ScrollZone(_display, dx, dy + zoneY, DisplayW, zoneH, contentH);
            var sr = content.parent.GetComponent<ScrollRect>();

            var note = UiKit.Paragraph(content, "Note", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TL, TL, V(colX, 0f), colW);
            _texts.Add((note, "GFX_NOTE"));
            _displayCurrent = UiKit.Paragraph(content, "Actuel", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TL, TL, V(colX, 50f), colW);

            var lblRes = UiKit.Label(content, "LibelleFenetre", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, TL, TL, V(colX, 110f), new Vector2(colW, 24f));
            _texts.Add((lblRes, "GFX_RES"));
            _winSize = new UiKit.Picker(content, TL, TL, V(colX, 138f), colW, new[] { "" }, 0, i => GameSettings.SetWindowIndex(i));
            var lblFps = UiKit.Label(content, "LibelleIps", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, TL, TL, V(colX, 190f), new Vector2(colW, 24f));
            _texts.Add((lblFps, "GFX_FPS"));
            _fpsLimit = new UiKit.Picker(content, TL, TL, V(colX, 218f), colW, new[] { "" }, 0, i => GameSettings.SetFpsIndex(i));
            _fullscreenCheck = UiKit.ToggleRow(content, "", UiTheme.Size(TextSize.Body), V(colX, 272f), colW, GameSettings.Fullscreen, on => GameSettings.SetFullscreen(on), 52f);
            _vsyncCheck = UiKit.ToggleRow(content, "", UiTheme.Size(TextSize.Body), V(colX, 334f), colW, GameSettings.VSync, on => GameSettings.SetVSync(on), 52f);
            var fpsNote = UiKit.Paragraph(content, "NoteIps", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TL, TL, V(colX, 396f), colW);
            _texts.Add((fpsNote, "GFX_FPS_NOTE"));
            // Accessibilité (v20) : taille du texte (tout l'écran suit), réduire les effets, palette daltonienne.
            var lblText = UiKit.Label(content, "LibelleTaille", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, TL, TL, V(colX, 448f), new Vector2(colW, 24f));
            _texts.Add((lblText, "MENU_TEXT_SIZE"));
            _textSize = new UiKit.Picker(content, TL, TL, V(colX, 476f), colW, new[] { "" }, 0, i => GameSettings.SetTextScaleIndex(i));
            _reduceFx = UiKit.ToggleRow(content, "", UiTheme.Size(TextSize.Body), V(colX, 538f), colW, GameSettings.ReduceEffects, on => GameSettings.SetReduceEffects(on), 52f);
            _colorBlind = UiKit.ToggleRow(content, "", UiTheme.Size(TextSize.Body), V(colX, 600f), colW, GameSettings.ColorBlind, on => GameSettings.SetColorBlind(on), 52f);

            _displayClose = DialogButton(_display, "GFX_CLOSE", Role.Normal, V(dx + (DisplayW - 200f) / 2f, dy + H - 60f), new Vector2(200f, 42f), () => HideDisplay());

            foreach (var item in new Selectable[] { _winSize.Button, _fpsLimit.Button, _fullscreenCheck.Button, _vsyncCheck.Button, _textSize.Button,
                                                    _reduceFx.Button, _colorBlind.Button })
                UiKit.AddScrollFollow(item, sr);
            // Une colonne : haut et bas (flèches, manette) suivent l'ordre des lignes.
            var chain = new Selectable[] { _winSize.Button, _fpsLimit.Button, _fullscreenCheck.Button, _vsyncCheck.Button, _textSize.Button,
                                           _reduceFx.Button, _colorBlind.Button, _displayClose };
            for (int i = 0; i < chain.Length; i++)
                UiKit.Link(chain[i], i > 0 ? chain[i - 1] : null, i < chain.Length - 1 ? chain[i + 1] : null, null, null);
            _display.gameObject.SetActive(false);
        }


        void OpenDisplay()
        {
            if (_display == null) return;
            RefreshDisplay();
            _display.SetAsLastSibling();
            _display.gameObject.SetActive(true);
            _panelGroup.interactable = false;
            _panelGroup.blocksRaycasts = false;
            var es = UiKit.Events;
            if (es != null) es.SetSelectedGameObject(_winSize.Button.gameObject);
        }


        /// <summary>Ferme « Affichage » (Fermer, Échap, B) ; faux s'il n'était pas ouvert.</summary>
        bool HideDisplay()
        {
            if (_display == null || !_display.gameObject.activeSelf) return false;
            _display.gameObject.SetActive(false);
            _panelGroup.interactable = true;
            _panelGroup.blocksRaycasts = true;
            var es = UiKit.Events;
            if (es != null && _displayBtn != null) es.SetSelectedGameObject(_displayBtn.gameObject);
            return true;
        }


        /// <summary>Remplit le dialogue Affichage : options, cases, préréglage en vigueur (Auto le résout selon le GPU).</summary>
        void RefreshDisplay()
        {
            if (_display == null) return;
            var sizes = new string[GameSettings.WindowSizes.Length];
            for (int i = 0; i < sizes.Length; i++) sizes[i] = GameSettings.WindowSizes[i].x + " × " + GameSettings.WindowSizes[i].y;
            _winSize.SetOptions(sizes, GameSettings.WindowIndex);
            _fpsLimit.SetOptions(new[] { Loc.Get("GFX_FPS_UNLIMITED"), "30", "60", "120" }, GameSettings.FpsIndex);
            _fullscreenCheck.On = GameSettings.Fullscreen;
            UiKit.Refresh(_fullscreenCheck);
            UiKit.SetText(_fullscreenCheck.Text, Loc.Get("GFX_FULLSCREEN"));
            _vsyncCheck.On = GameSettings.VSync;
            UiKit.Refresh(_vsyncCheck);
            UiKit.SetText(_vsyncCheck.Text, Loc.Get("GFX_VSYNC"));
            _textSize.SetOptions(new[] { "100 %", "125 %", "150 %" }, GameSettings.TextScaleIndex);
            _reduceFx.On = GameSettings.ReduceEffects;
            UiKit.Refresh(_reduceFx);
            UiKit.SetText(_reduceFx.Text, Loc.Get("MENU_REDUCE_FX"));
            _colorBlind.On = GameSettings.ColorBlind;
            UiKit.Refresh(_colorBlind);
            UiKit.SetText(_colorBlind.Text, Loc.Get("MENU_COLORBLIND"));
            string preset = Capitalize(Loc.Get(GameSettings.QualityKeys[GameSettings.EffectivePreset]));
            UiKit.SetText(_displayCurrent, Loc.F("GFX_CURRENT", preset));
        }


        /// <summary>Question de confirmation (import, recommencer) : Non par défaut, Oui à droite (rouge : action irréversible).</summary>
        void BuildAsk()
        {
            var mid = new Vector2(0.5f, 0.5f);
            _ask = UiKit.Obj(_root, "Question sauvegarde", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH));
            DialogScrim(_ask);
            float dx = (PanelW - AskW) / 2f, dy = (PanelH - AskH) / 2f;
            DialogPanel(_ask, "Dialogue", "UI3_CONFIRM", dx, dy, AskW, AskH, 5);
            _askText = UiKit.Paragraph(_ask, "Question", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TL, TL, V(dx + 30f, dy + 50f), AskW - 60f);
            const float bw = 270f, bh = 44f, by = 150f;   // v21 : « Oui, archiver et recommencer » tient sur une ligne
            _askNo = DialogButton(_ask, "MENU_NO", Role.Normal, V(dx + 40f, dy + by), new Vector2(bw, bh), () => HideAsk(true));
            _askYes = Widgets.Button(_ask, "", Role.Danger, TL, TL, V(dx + AskW - 40f - bw, dy + by), new Vector2(bw, bh), () => ConfirmAsk(), TextSize.Body);
            _askYesText = _askYes.GetComponentInChildren<TextMeshProUGUI>();
            _askYesText.margin = new Vector4(10f, 0f, 10f, 0f);
            UiKit.Shrinkable(_askYesText, 0.7f);   // v24 : « Oui, archiver et recommencer » tient dans le bouton
            UiKit.Shrinkable(_askNo.GetComponentInChildren<TextMeshProUGUI>(), 0.7f);
            UiKit.Link(_askNo, null, null, null, _askYes);
            UiKit.Link(_askYes, null, null, _askNo, null);
            _ask.gameObject.SetActive(false);
        }


        void ShowAsk(string question, string yesKey, Action onYes, Button returnTo, bool fromSave = false)
        {
            _askYesAction = onYes;
            UiKit.SetText(_askText, question);
            UiKit.SetText(_askYesText, Loc.Get(yesKey));
            _askReturn = returnTo;
            // Un seul dialogue à la fois (v21) : « Sauvegarde et progression » se masque ; « Non » le rouvre.
            _askFromSave = fromSave;
            if (fromSave) HideSave(false);
            _ask.SetAsLastSibling();
            _ask.gameObject.SetActive(true);
            var es = UiKit.Events;
            if (es != null) es.SetSelectedGameObject(_askNo.gameObject);
        }


        void ConfirmAsk()
        {
            var act = _askYesAction;
            HideAsk(false);
            act?.Invoke();
        }


        /// <summary>Ferme la question (Non, Échap, B) ; le focus revient sur le bouton d'origine si demandé.</summary>
        bool HideAsk(bool refocus = true)
        {
            if (_ask == null || !_ask.gameObject.activeSelf) return false;
            _ask.gameObject.SetActive(false);
            _askYesAction = null;
            bool fromSave = _askFromSave;
            _askFromSave = false;
            if (refocus && fromSave)
            {
                OpenSaveAt(_askReturn);
                return true;
            }
            if (refocus)
            {
                var es = UiKit.Events;
                if (es != null && _askReturn != null) es.SetSelectedGameObject(_askReturn.gameObject);
            }
            return true;
        }


        void OpenSave() => OpenSaveAt(_saveExport);


        /// <summary>Ouvre « Sauvegarde et progression » avec le focus sur `focus` (v21 : retour d'une question).</summary>
        void OpenSaveAt(Button focus)
        {
            if (_save == null) return;
            RefreshSaveDialog();
            UiKit.SetText(_saveStatus, "");
            _save.SetAsLastSibling();
            _save.gameObject.SetActive(true);
            _panelGroup.interactable = false;
            _panelGroup.blocksRaycasts = false;
            var es = UiKit.Events;
            if (es != null) es.SetSelectedGameObject((focus != null ? focus : _saveExport).gameObject);
        }


        /// <summary>Ferme « Sauvegarde et progression » (Fermer, Échap, B) ; faux s'il n'était pas ouvert.</summary>
        bool HideSave(bool refocus = true)
        {
            if (_save == null || !_save.gameObject.activeSelf) return false;
            _save.gameObject.SetActive(false);
            _panelGroup.interactable = true;
            _panelGroup.blocksRaycasts = true;
            var es = UiKit.Events;
            if (refocus && es != null && _saveCard != null) es.SetSelectedGameObject(_saveCard.gameObject);
            return true;
        }


        /// <summary>Date de la dernière sauvegarde (v21) : « 17/11/2026 14:05 », ou « aucune » s'il n'y a pas de fichier.</summary>
        static string SavedText(DateTime? at) =>
            at.HasValue ? at.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : Loc.Get("SAVE_NEVER");


        void RefreshSaveDialog()
        {
            if (_save == null) return;
            _ = PlayerInventory.Shared;
            UiKit.SetText(_saveLastLine, Loc.F("SAVE_LAST", SavedText(PlayerInventory.LastSaved)));
            // v21 : chemin raccourci (« …/progress.json ») ; le bouton « Ouvrir le dossier » ouvre le dossier entier.
            UiKit.SetText(_saveFileLine, Loc.F("SAVE_FILE_LINE", "…/" + Path.GetFileName(PlayerInventory.SavePath)));
        }


        /// <summary>Sauvegarde manuelle (v22, pied du menu et dialogue) : même écriture sûre que l'automatique, avec la
        /// position à pied. Confirmée par « Partie sauvegardée à HH:MM » (dialogue et indicateur). En vol, la reprise se fera
        /// au sol, au dernier lieu sûr : le dire.</summary>
        void SaveNow()
        {
            bool ok = _owner.SaveGame != null && _owner.SaveGame();
            string text;
            if (ok)
            {
                text = Loc.F("SAVE_MANUAL_DONE", DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture));
                if (_owner.CurrentMode != ValleyBootstrap.PlayMode.Hike) text += "  ·  " + Loc.Get("SAVE_MANUAL_FLIGHT");
            }
            else text = PlayerInventory.LastError != "" ? Loc.F("SAVE_WRITE_FAILED", PlayerInventory.LastError) : Loc.Get("SAVE_NOTICE_BLOCKED");
            SaveStatus(text, ok ? Good : Warn);
            SaveFlash.ShowMessage(text, ok ? 4f : 6f);
            RefreshSaveDialog();   // « Dernière sauvegarde » suit aussitôt la sauvegarde manuelle (retour testeur v22)
        }


        void SaveStatus(string text, Color color)
        {
            UiKit.SetText(_saveStatus, text);
            _saveStatus.color = color;
        }


        void ExportSave()
        {
            try
            {
                string path = PlayerInventory.Export();
                SaveStatus(Loc.F("SAVE_EXPORTED", path), Good);
            }
            catch (Exception e)
            {
                SaveStatus(Loc.F("SAVE_EXPORT_FAILED", e.Message), Warn);
            }
        }


        /// <summary>Importer : la dernière copie exportée, après une question qui en donne la date et le contenu.</summary>
        void AskImport()
        {
            string path = PlayerInventory.LatestExport();
            if (path == null)
            {
                SaveStatus(Loc.F("SAVE_NO_COPY", PlayerInventory.ExportDir), Warn);
                return;
            }
            if (!PlayerInventory.PeekExport(path, out var s, out var date))
            {
                SaveStatus(Loc.Get("SAVE_IMPORT_FAILED"), Warn);
                return;
            }
            string question = Loc.F("SAVE_ASK_IMPORT", date.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture), ChMickair.Sim.TextFormat.Coins(s.Coins, Loc.Get), ChMickair.Sim.TextFormat.Plural(s.Articles, Loc.Get, "ITEM_ONE", "ITEM_MANY"), ChMickair.Sim.TextFormat.Plural(s.Licences, Loc.Get, "CERT_ONE", "CERT_MANY"));
            ShowAsk(question, "SAVE_YES_IMPORT", () => ImportNow(path), _saveImport, fromSave: true);
        }


        void ImportNow(string path)
        {
            try
            {
                PlayerInventory.Import(path);
            }
            catch (Exception)
            {
                OpenSaveAt(_saveImport);
                SaveStatus(Loc.Get("SAVE_IMPORT_FAILED"), Warn);
                return;
            }
            ReloadGame();
        }


        /// <summary>Recommencer : confirmation avec le contenu qui sera archivé (pièces, articles, brevets).</summary>
        void AskRestart()
        {
            var s = SaveFile.Summarize(PlayerInventory.Shared);
            string question = Loc.F("SAVE_ASK_RESTART", ChMickair.Sim.TextFormat.Coins(s.Coins, Loc.Get), ChMickair.Sim.TextFormat.Plural(s.Articles, Loc.Get, "ITEM_ONE", "ITEM_MANY"), ChMickair.Sim.TextFormat.Plural(s.Licences, Loc.Get, "CERT_ONE", "CERT_MANY"));
            ShowAsk(question, "SAVE_YES_RESTART", RestartNow, _saveRestart, fromSave: true);
        }


        void RestartNow()
        {
            try
            {
                PlayerInventory.Restart();
            }
            catch (Exception e)
            {
                OpenSaveAt(_saveRestart);
                SaveStatus(Loc.F("SAVE_WRITE_FAILED", e.Message), Warn);
                return;
            }
            ReloadGame();
        }


        /// <summary>Recharge la vallée : après un import ou un recommencement, le jeu repart de la sauvegarde (ou d'un premier lancement).</summary>
        static void ReloadGame() => SceneManager.LoadScene(HikeFlyGame.SceneName);


        void OpenSaveFolder()
        {
            try
            {
                Directory.CreateDirectory(PlayerInventory.ExportDir);
                Application.OpenURL(new Uri(PlayerInventory.ExportDir).AbsoluteUri);
            }
            catch (Exception e)
            {
                SaveStatus(Loc.F("SAVE_EXPORT_FAILED", e.Message), Warn);
            }
        }


        /// <summary>Glossaire (v18, lot A) : une liste défilante de tous les mots du vol, dans un panneau du kit centré.</summary>
        void BuildGlossary()
        {
            var mid = new Vector2(0.5f, 0.5f);
            _glossary = UiKit.Obj(_root, "Glossaire", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH));
            DialogScrim(_glossary);
            float dx = (PanelW - GlossW) / 2f, dy = (PanelH - GlossH) / 2f;
            DialogPanel(_glossary, "Dialogue", "GLOSS_TITLE", dx, dy, GlossW, GlossH, 4);
            const float zoneH = GlossH - 64f - 72f;
            var viewport = UiKit.Obj(_glossary, "Zone", TL, TL, V(dx + 24f, dy + 62f), new Vector2(GlossW - 48f, zoneH));
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            _glossContent = UiKit.Obj(viewport, "Contenu", TL, TL, Vector2.zero, new Vector2(GlossW - 48f, zoneH));
            _glossText = UiKit.Paragraph(_glossContent, "Texte", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TL, TL, Vector2.zero, GlossW - 48f);
            _glossScroll = viewport.gameObject.AddComponent<ScrollRect>();
            ConfigureScroll(_glossScroll, _glossContent, viewport, 26f);
            _glossBar = UiKit.VScrollbar(_glossary, "Defilement", TL, TL, V(dx + GlossW - 16f, dy + 62f), new Vector2(6f, zoneH));
            _glossScroll.verticalScrollbar = _glossBar;
            _glossScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            _glossClose = DialogButton(_glossary, "GLOSS_CLOSE", Role.Normal, V(dx + (GlossW - 200f) / 2f, dy + GlossH - 58f), new Vector2(200f, 42f), () => HideGlossary());
            _glossary.gameObject.SetActive(false);
        }


        void ShowGlossary(bool on)
        {
            if (_glossary == null) return;
            if (on)
            {
                _glossText.text = Glossary.FullText();
                _glossText.ForceMeshUpdate();
                UiKit.Resize(_glossContent, new Vector2(GlossW - 48f, _glossText.preferredHeight + 12f));
                UiKit.Move(_glossContent, Vector2.zero);
                _glossary.SetAsLastSibling();
            }
            _glossary.gameObject.SetActive(on);
            _panelGroup.interactable = !on;
            _panelGroup.blocksRaycasts = !on;
            var es = UiKit.Events;
            if (es != null) es.SetSelectedGameObject(on ? _glossClose.gameObject : _glossBtn.gameObject);
        }


        /// <summary>Ferme le glossaire (Fermer, Échap, B) ; faux s'il n'était pas ouvert.</summary>
        bool HideGlossary()
        {
            if (_glossary == null || !_glossary.gameObject.activeSelf) return false;
            ShowGlossary(false);
            return true;
        }
    }
}
