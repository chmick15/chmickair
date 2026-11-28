using System;
using System.Collections.Generic;
using ChMickair.Game.Competition;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Onglet « Missions » du menu principal (jalon 6) : à gauche, l'école (9 leçons dans l'ordre ; le moniteur est à l'école,
// v16) puis les 10 missions, chacune
// avec son état (réussie, à faire, verrouillée) ; à droite, la fiche de la ligne choisie (consigne, départ, météo, licence,
// récompense, meilleur score, essais) et le bouton Commencer. On ne commence qu'à pied (au décollage) ; Arrêter stoppe la
// tâche en cours. Mêmes contrôles que les autres onglets : flèches, Entrée, souris, manette.
namespace ChMickair.Game.Missions
{
    public sealed class MissionsMenu
    {
        public event Action<MissionDef> MissionRequested;
        public event Action<LessonDef> LessonRequested;
        public event Action StopRequested;
        /// <summary>« Recommencer la leçon » (v25.5) : la leçon en cours repart de son point de départ.</summary>
        public event Action RestartRequested;
        public event Action<CompetitionDef, AiLevel> CompetitionRequested;

        // v19 : la liste n'affiche qu'une section à la fois (École, Missions ou Compétitions) : sous-onglets en haut de la liste.
        const float ColW = 400f, Col2 = 428f, ViewH = 150f, ViewY = 68f, RowH = 36f, RowStep = 42f;   // ViewH (v20) : la liste laisse la place au prochain objectif et aux idées (4 lignes) sans sortir de la page (362 px)
        const int FactCount = 10;
        enum Section { School = 0, Missions = 1, Competitions = 2 }
        static readonly string[] SectionKeys = { "MS_SECTION_SCHOOL", "MS_SECTION_MISSIONS", "MS_SECTION_COMP" };
        Section _section = Section.School;
        readonly Button[] _secBtns = new Button[3];
        readonly TextMeshProUGUI[] _secLabels = new TextMeshProUGUI[3];
        static readonly Vector2 TL = UiKit.TopLeft;
        static readonly Color Head = new Color(1f, 0.9f, 0.62f, 1f);
        static readonly Color Good = new Color(0.6f, 1f, 0.7f, 1f);
        static readonly Color Warn = new Color(1f, 0.75f, 0.45f, 1f);
        static readonly Color TabActive = new Color(0.3f, 0.42f, 0.37f, 1f);
        static readonly Color TabActiveHigh = new Color(0.36f, 0.5f, 0.44f, 1f);
        static readonly Color PanelBase = new Color(0.055f, 0.075f, 0.1f, 1f);

        readonly ValleyBootstrap _owner;
        readonly Selectable _tab;
        ScrollRect _scroll;
        RectTransform _content;
        readonly List<GameObject> _rows = new List<GameObject>();
        readonly List<Selectable> _rowSel = new List<Selectable>();
        readonly List<object> _rowItems = new List<object>();
        readonly List<float> _rowTop = new List<float>();
        TextMeshProUGUI _name, _brief, _info, _startLabel, _next, _tips;
        RectTransform _fiche;                       // zone de la fiche (défilante, v20)
        const float FicheW = 400f, FicheH = 362f;
        Button _tipsBtn, _tipsClose;
        TextMeshProUGUI _tipsTitle;
        RectTransform _tipsPanel;   // v20 : volet des idées de pièces (ouvert par _tipsBtn)
        readonly TextMeshProUGUI[] _facts = new TextMeshProUGUI[FactCount];
        Button _start, _stop, _levelBtn, _diplomaBtn, _restart;
        TextMeshProUGUI _levelLabel, _diplomaLabel;
        /// <summary>Vrai quand la fiche affiche « Mes diplômes » (le bouton y revient par « Retour »).</summary>
        bool _diplomas;
        /// <summary>Niveau des IA choisi pour la prochaine compétition (se règle dans la fiche).</summary>
        AiLevel _level = AiLevel.Confirmed;
        object _selected;

        /// <summary>Première case de l'onglet (le focus du clavier y va en arrivant).</summary>
        public Selectable FirstSelectable => _rowSel.Count > 0 ? _rowSel[0] : _start;

        public MissionsMenu(RectTransform page, ValleyBootstrap owner, Selectable tab)
        {
            _owner = owner;
            _tab = tab;
            BuildList(page);
            BuildDetails(DetailView(page));
        }

        // ------------------------------------------------------------------ construction

        void BuildList(RectTransform page)
        {
            UiKit.Label(page, "Indice", Loc.Get("MS_MENU_HINT"), 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(0f, 2f), new Vector2(ColW, 20f));
            // Sous-onglets (v19) : École · Missions · Compétitions, chacun avec sa liste.
            float secW = (ColW - 2f * 8f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var b = UiKit.Button(page, "", 15f, TL, TL, V(i * (secW + 8f), 30f), new Vector2(secW, 30f), () => SetSection((Section)idx));
                b.gameObject.AddComponent<UiKit.SelectNotifier>().Selected = () => SetSection((Section)idx);
                _secBtns[i] = b;
                _secLabels[i] = b.GetComponentInChildren<TextMeshProUGUI>();
                UiKit.Shrinkable(_secLabels[i], 0.75f);   // v24 : « Compétitions » à 150 % touchait le bord du bouton
            }
            var viewport = UiKit.Obj(page, "Zone", TL, TL, V(0f, ViewY), new Vector2(ColW - 10f, ViewH));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            _content = UiKit.Obj(viewport, "Contenu", TL, TL, Vector2.zero, new Vector2(ColW - 10f, ViewH));
            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.content = _content;
            _scroll.viewport = viewport;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 36f;
            UiKit.Box(page, "Fondu liste", PanelBase, TL, TL, V(0f, ViewY + ViewH - 44f), new Vector2(ColW - 10f, 44f), UiKit.Fade);
            var bar = UiKit.VScrollbar(page, "Defilement", TL, TL, V(ColW - 6f, ViewY), new Vector2(6f, ViewH));
            _scroll.verticalScrollbar = bar;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            UiKit.Box(page, "Separation", UiKit.LineColor, TL, TL, V(ColW + 12f, 0f), new Vector2(1f, ViewH + ViewY), UiKit.Pixel);
            // Sous la liste (v18) : le prochain objectif, puis trois idées pour gagner des pièces.
            // v20 : le prochain objectif sous la liste ; les idées de pièces (huit lignes) s'ouvrent dans un volet de la page
            // (bouton « Comment gagner des pièces »), au lieu de déborder sur le pied de page.
            _next = UiKit.Paragraph(page, "Prochain", 15f, Good, TL, TL, V(0f, ViewY + ViewH + 6f), ColW);
            _next.rectTransform.sizeDelta = new Vector2(ColW, 46f);   // v24 : deux lignes à 150 % (l'objectif passait sous le bouton)
            _tipsBtn = UiKit.Button(page, "", 15f, TL, TL, V(0f, ViewY + ViewH + 58f), new Vector2(ColW - 10f, 30f), ToggleTips, TextAlignmentOptions.MidlineLeft);
            // v23 : le volet occupe la colonne de la liste (opaque, à sa place) et passe au-dessus ; « Fermer » est dans
            // son pied, sur sa propre ligne. Il ne recouvre ni la fiche (colonne de droite) ni les prix.
            _tipsPanel = UiKit.Panel(page, "Volet pieces", TL, TL, V(0f, 0f), new Vector2(ColW, FicheH), 1f).rectTransform;
            _tipsTitle = UiKit.Label(_tipsPanel, "Titre", "", 18f, UiKit.Gold, TextAlignmentOptions.MidlineLeft, TL, TL, V(14f, 12f), new Vector2(ColW - 28f, 26f));
            _tips = UiKit.Paragraph(_tipsPanel, "Pieces", 15f, UiKit.Soft, TL, TL, V(14f, 46f), ColW - 28f);
            _tips.rectTransform.sizeDelta = new Vector2(ColW - 28f, FicheH - 46f - 64f);   // v24 : la hauteur du texte (sinon 40 px : réduit à 150 %)
            _tipsClose = UiKit.Button(_tipsPanel, "", 16f, TL, TL, V(14f, FicheH - 54f), new Vector2(ColW - 28f, 40f), ToggleTips, TextAlignmentOptions.Center);
            UiKit.Link(_tipsClose, null, null, null, null);   // le focus reste dans le volet (la liste est dessous)
            _tipsPanel.gameObject.SetActive(false);
        }

        /// <summary>Ouvre ou ferme le volet des idées de pièces (v20).</summary>
        void ToggleTips()
        {
            bool on = !_tipsPanel.gameObject.activeSelf;
            _tipsPanel.gameObject.SetActive(on);
            if (on) _tipsPanel.SetAsLastSibling();
            if (UiKit.Events != null) UiKit.Events.SetSelectedGameObject((on ? _tipsClose : _tipsBtn).gameObject);
        }

        /// <summary>Échap / retour : ferme le volet des idées de pièces s'il est ouvert (v23). Faux sinon.</summary>
        public bool CloseTips()
        {
            if (_tipsPanel == null || !_tipsPanel.gameObject.activeSelf) return false;
            ToggleTips();
            return true;
        }

        void BuildDetails(RectTransform page)   // page : contenu de la fiche (zone à défilement, DetailView)
        {
            _name = UiKit.Paragraph(page, "Nom", 21f, Head, TL, TL, V(0f, 0f), ColW);
            _brief = UiKit.Paragraph(page, "Consigne", 15f, UiKit.Soft, TL, TL, V(0f, 66f), ColW);
            _brief.lineSpacing = -2f;
            for (int i = 0; i < FactCount; i++)
                _facts[i] = UiKit.Paragraph(page, "Fiche" + i, 15f, UiKit.Soft, TL, TL, V(0f, 124f), ColW);   // retours à la ligne : rien ne sort de la colonne (v17, lot 7)
            _start = UiKit.PrimaryButton(page, "", 17f, TL, TL, V(0f, 316f), new Vector2(262f, 40f), OnStart);
            _startLabel = _start.GetComponentInChildren<TextMeshProUGUI>();
            _stop = UiKit.Button(page, "", 16f, TL, TL, V(274f, 316f), new Vector2(126f, 40f), () => StopRequested?.Invoke());
            _stop.GetComponentInChildren<TextMeshProUGUI>().text = Loc.Get("MS_STOP");
            _info = UiKit.Paragraph(page, "Information", 15f, Warn, TL, TL, V(0f, 300f), ColW);
            _levelBtn = UiKit.Button(page, "", 15f, TL, TL, V(0f, 364f), new Vector2(262f, 32f), CycleLevel);
            _levelLabel = _levelBtn.GetComponentInChildren<TextMeshProUGUI>();
            // v22 : « Niveau des IA : Confirmé (pièces ×1,5) » tient dans le bouton (réduit au besoin, jamais coupé).
            // v25 : taille fixe lisible (16 px) : la largeur de 400 px suffit à la phrase (à 150 % elle descendait à ~13 px).
            _levelLabel.enableAutoSizing = false;
            _levelLabel.fontSize = 16f;
            _levelLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _diplomaBtn = UiKit.Button(page, "", 15f, TL, TL, V(274f, 364f), new Vector2(126f, 34f), ToggleDiplomas);
            _diplomaLabel = _diplomaBtn.GetComponentInChildren<TextMeshProUGUI>();
            UiKit.Shrinkable(_diplomaLabel, 0.75f);   // v24 : « My certificates » touchait le bord à 150 %
            // v25.5 : « Recommencer la leçon », sous l'information, pleine largeur ; visible seulement pendant une leçon (ShowDetails).
            _restart = UiKit.Button(page, "", 16f, TL, TL, V(0f, 400f), new Vector2(ColW, 34f), () => RestartRequested?.Invoke());
            _restart.gameObject.SetActive(false);
            UiKit.Link(_start, _tab, _levelBtn, null, _stop);
            UiKit.Link(_stop, _tab, _diplomaBtn, _start, null);
            UiKit.Link(_levelBtn, _start, null, null, _diplomaBtn);
            UiKit.Link(_diplomaBtn, _stop, null, _levelBtn, null);
            UiKit.Link(_restart, _start, _levelBtn, null, _diplomaBtn);
        }

        // ------------------------------------------------------------------ liste

        /// <summary>Reconstruit la liste (états à jour) et la fiche de la ligne choisie. Appelé à l'ouverture de l'onglet.</summary>
        public void Refresh()
        {
            if (_content == null) return;
            var progress = _owner.Missions.Progress;
            var lessons = LessonCatalog.All();
            if (_selected == null || !IsListed(_selected) || !InSection(_selected)) _selected = FirstOfSection(progress, lessons);
            // Masquées tout de suite : la destruction (en fin d'image) ne laisse pas l'ancienne liste à l'écran (v19).
            foreach (var go in _rows) if (go != null) { go.SetActive(false); UnityEngine.Object.Destroy(go); }
            _rows.Clear();
            _rowSel.Clear();
            _rowItems.Clear();
            _rowTop.Clear();
            float y = 0f;
            if (_section == Section.School)
            {
                y = Group(Loc.Get("MS_MENU_SCHOOL"), 0f);
                foreach (var d in lessons)
                    y = Row(Loc.Get(d.NameKey), progress.LessonPassed(d.Id), progress.LessonUnlocked(d, lessons), d, y);
            }
            else if (_section == Section.Missions)
            {
                y = Group(Loc.Get("MS_MENU_MISSIONS"), 0f);
                foreach (var m in MissionCatalog.All())
                    y = Row(Loc.Get(m.NameKey), progress.MissionDone(m.Id), progress.MissionUnlocked(m), m, y);
            }
            else
            {
                var cprogress = _owner.Competitions.Progress;
                y = Group(Loc.Get("CP_MENU_GROUP"), 0f);
                foreach (var c in CompetitionCatalog.All())
                    y = Row(Loc.Get(c.NameKey), cprogress.BestRank(c.Id, _level) > 0, progress.HasLicence(c.Licence), c, y);
            }
            for (int i = 0; i < 3; i++)
            {
                bool on = i == (int)_section;
                UiKit.SetText(_secLabels[i], Loc.Get(SectionKeys[i]));
                UiKit.Tint(_secBtns[i], on ? TabActive : UiKit.ButtonIdle, on ? TabActiveHigh : UiKit.ButtonHigh, UiKit.ButtonPress);
                UiKit.Link(_secBtns[i], _tab, _rowSel.Count > 0 ? _rowSel[0] : null, i > 0 ? _secBtns[i - 1] : null, i < 2 ? _secBtns[i + 1] : null);
            }
            UiKit.SetText(_next, MissionText.NextObjective(progress, lessons, MissionCatalog.All()));
            UiKit.SetText(_tipsTitle, Loc.Get("MS_TIPS_TITLE"));
            UiKit.SetText(_tips, Loc.Get("MS_TIPS"));
            UiKit.SetText(_tipsBtn.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("MS_TIPS_BTN"));
            UiKit.SetText(_tipsClose.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("GLOSS_CLOSE"));
            float contentH = Math.Max(y, ViewH) + 8f;
            _content.sizeDelta = new Vector2(ColW - 10f, contentH);
            _content.anchoredPosition = Vector2.zero;
            // La ligne choisie reste visible (la liste défile jusqu'à elle).
            int sel = _rowItems.IndexOf(_selected);
            if (sel >= 0 && contentH > ViewH) _scroll.verticalNormalizedPosition = Mathf.Clamp01(1f - (_rowTop[sel] - 40f) / (contentH - ViewH));
            UiKit.Column(_rowSel, _secBtns[(int)_section]);
            ShowDetails();
        }

        /// <summary>Change de section (sous-onglet) : la fiche montre la première ligne de la section.</summary>
        void SetSection(Section s)
        {
            if (_section == s && _selected != null && InSection(_selected)) return;
            _section = s;
            _diplomas = false;
            _selected = null;
            Refresh();
        }

        static bool InSection(object item, Section s) => s == Section.School ? item is LessonDef
                                                       : s == Section.Missions ? item is MissionDef : item is CompetitionDef;

        bool InSection(object item) => InSection(item, _section);

        object FirstOfSection(MissionProgress progress, List<LessonDef> lessons)
        {
            if (_section == Section.School) return FirstUnlocked(progress, lessons);
            if (_section == Section.Missions) { var all = MissionCatalog.All(); return all.Count > 0 ? (object)all[0] : null; }
            var comps = CompetitionCatalog.All();
            return comps.Count > 0 ? (object)comps[0] : null;
        }

        static bool IsListed(object item)
        {
            if (item is MissionDef m) return MissionCatalog.Find(m.Id) != null;
            if (item is CompetitionDef c) return CompetitionCatalog.Find(c.Id) != null;
            if (item is LessonDef d) return LessonCatalog.All().Exists(l => l.Id == d.Id);
            return false;
        }

        static object FirstUnlocked(MissionProgress progress, List<LessonDef> lessons)
        {
            foreach (var d in lessons) if (progress.LessonUnlocked(d, lessons) && !progress.LessonPassed(d.Id)) return d;
            return lessons.Count > 0 ? (object)lessons[0] : null;
        }

        float Group(string head, float y)
        {
            var t = UiKit.Label(_content, "Groupe", head, 16f, Head, TextAlignmentOptions.MidlineLeft, TL, TL, V(2f, y), new Vector2(ColW, 22f));
            _rows.Add(t.gameObject);
            var rule = UiKit.Box(_content, "Filet", UiKit.LineColor, TL, TL, V(0f, y + 27f), new Vector2(ColW - 10f, 1f), UiKit.Pixel);
            _rows.Add(rule.gameObject);
            return y + 38f;
        }

        float Row(string label, bool done, bool open, object item, float y)
        {
            string status = done ? Loc.Get("MS_STATUS_DONE") : open ? Loc.Get("MS_STATUS_TODO") : Loc.Get("MS_STATUS_LOCKED");
            var color = done ? Good : open ? UiKit.Muted : Warn;
            var b = UiKit.Button(_content, label, 16f, TL, TL, V(0f, y), new Vector2(ColW - 10f, RowH), () => Select(item), TextAlignmentOptions.MidlineLeft);
            var text = b.GetComponentInChildren<TextMeshProUGUI>();
            text.margin = new Vector4(14f, 0f, 120f, 0f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            if (!open) text.color = UiKit.Muted;
            UiKit.Label(b.transform, "Statut", status, 15f, color, TextAlignmentOptions.MidlineRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                        new Vector2(-12f, 0f), new Vector2(110f, 20f), false);
            if (item == _selected) UiKit.Tint(b, TabActive, TabActiveHigh, UiKit.ButtonPress);
            UiKit.AddScrollFollow(b, _scroll);
            _rows.Add(b.gameObject);
            _rowSel.Add(b);
            _rowItems.Add(item);
            _rowTop.Add(y);
            return y + RowStep;
        }

        void Select(object item)
        {
            _selected = item;
            _diplomas = false;
            Refresh();
            if (UiKit.KeyboardNav && UiKit.Events != null)
            {
                int i = _rowItems.IndexOf(item);
                if (i >= 0) UiKit.Events.SetSelectedGameObject(_rowSel[i].gameObject);
            }
        }

        // ------------------------------------------------------------------ fiche

        void ToggleDiplomas()
        {
            _diplomas = !_diplomas;
            ShowDetails();
        }

        /// <summary>Vrai quand la fiche affiche « Mes brevets ».</summary>
        public bool ShowingDiplomas => _diplomas;

        /// <summary>B (manette) : quitte « Mes brevets » et revient à la fiche. Faux si ce n'était pas ouvert.</summary>
        public bool BackFromDiplomas()
        {
            if (!_diplomas) return false;
            _diplomas = false;
            ShowDetails();
            return true;
        }

        /// <summary>Place la fiche de haut en bas selon la hauteur réelle des textes (retours à la ligne) : consigne, faits,
        /// départ, information, niveau des IA et « Mes brevets » : rien ne chevauche le pied de page (v17, lot 7).</summary>
        void LayoutFiche()
        {
            float bh = Mathf.Max(Measure(_brief), 18f);
            Put(_brief, 0f, 66f, ColW, bh);
            float y = 66f + bh + 12f;
            // v22 : en compétition, Départ, niveau des IA et l'information passent juste sous la consigne (visibles sans
            // défiler) ; les faits suivent. Ailleurs, l'ordre reste : faits, départ, information, niveau.
            // v25 : missions comme compétitions : « Commencer » juste sous la consigne (plus caché sous les faits à 150 %).
            // v25.5 : pendant une leçon, « Recommencer la leçon » passe lui aussi sous la consigne (sinon il tombait sous les faits).
            bool top = (_selected is CompetitionDef || _selected is MissionDef || _restart.gameObject.activeSelf) && !_diplomas;
            if (top) y = PlaceCommands(y);
            y = PlaceFacts(y);
            if (!top) y = PlaceCommands(y);
            // Fiche défilante (v20, zéro défaut à 125-150 %) : la zone suit la hauteur réelle.
            if (_fiche != null) _fiche.sizeDelta = new Vector2(FicheW, Mathf.Max(y + 6f, FicheH));
        }

        /// <summary>Faits de la fiche, un par ligne, sans trou ; renvoie la position après le dernier.</summary>
        float PlaceFacts(float y)
        {
            foreach (var f in _facts)
            {
                float h = Measure(f);
                Put(f, 0f, y, ColW, h);
                if (h > 0f) y += h + 4f;
            }
            return y + 8f;
        }

        /// <summary>Départ et arrêt, puis l'information, puis le niveau des IA et « Mes brevets » ; renvoie le bas de la ligne.</summary>
        float PlaceCommands(float y)
        {
            Put(_start, 0f, y, 262f, 40f);
            Put(_stop, 274f, y, 126f, 40f);
            y += 48f;
            float ih = Measure(_info);
            Put(_info, 0f, y, ColW, ih);
            if (ih > 0f) y += ih + 8f;
            if (_restart.gameObject.activeSelf)
            {
                Put(_restart, 0f, y, ColW, 34f);
                y += 42f;
            }
            // v25 : en compétition, « Niveau des IA » a toute la largeur de la colonne (à 150 % il tombait à 11 px) ;
            // « Mes brevets » passe dessous. Ailleurs, « Mes brevets » reste à droite, sur la ligne.
            if (_selected is CompetitionDef)
            {
                Put(_levelBtn, 0f, y, ColW, 34f);
                y += 42f;
                Put(_diplomaBtn, 0f, y, 262f, 34f);
            }
            else Put(_diplomaBtn, 274f, y, 126f, 34f);
            return y + 34f;
        }

        /// <summary>Hauteur réelle d'un texte de la fiche (0 s'il est vide). v24 : le cadre est d'abord agrandi, sinon
        /// l'ajustement automatique réduit le texte à la hauteur d'origine (40 px) : à 150 % il devenait minuscule.</summary>
        static float Measure(TMP_Text t)
        {
            if (t.text.Length == 0) return 0f;
            var rt = (RectTransform)t.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, 400f);
            t.ForceMeshUpdate();
            return Mathf.Max(t.preferredHeight, 18f);
        }

        /// <summary>Zone à défilement de la fiche (colonne de droite) : à 100 % elle tient sans défilement ; à 125-150 % le
        /// texte s'allonge et la fiche défile au lieu de sortir de la page (v20).</summary>
        RectTransform DetailView(RectTransform page)
        {
            var viewport = UiKit.Obj(page, "Zone fiche", TL, TL, V(Col2, 0f), new Vector2(FicheW, FicheH));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            _fiche = UiKit.Obj(viewport, "Contenu fiche", TL, TL, Vector2.zero, new Vector2(FicheW, FicheH));
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.content = _fiche;
            sr.viewport = viewport;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 30f;
            sr.verticalScrollbar = UiKit.VScrollbar(page, "Defilement fiche", TL, TL, V(Col2 + ColW + 2f, 0f), new Vector2(6f, FicheH));
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return _fiche;
        }

        /// <summary>Position d'un élément de la fiche, en coordonnées de la colonne de droite (x relatif à Col2).</summary>
        static void Put(Component c, float x, float y, float w, float h)
        {
            var rt = (RectTransform)c.transform;
            rt.anchoredPosition = V(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>« Mes diplômes » : les trois diplômes, obtenus (avec la date) ou à obtenir (la leçon qui les délivre).
        /// Même écran que chez le moniteur (MissionText.DiplomaLines). Pas de départ dans cette vue.</summary>
        void ShowDiplomas(MissionProgress progress)
        {
            UiKit.SetText(_name, Loc.Get("SCH_BTN_DIPLOMAS"));
            UiKit.SetText(_brief, Loc.Get("SCH_DIPLOMAS_HINT"));
            var lines = MissionText.DiplomaLines(progress);
            for (int i = 0; i < FactCount; i++) UiKit.SetText(_facts[i], i < lines.Count ? lines[i] : "");
            _restart.gameObject.SetActive(false);
            LayoutFiche();
            _start.gameObject.SetActive(false);   // v24 : « Mes brevets » n'a rien à commencer (plus de « Commencer » grisé)
            _start.interactable = false;
            UiKit.SetText(_startLabel, Loc.Get("MS_START"));
            _startLabel.color = UiKit.Muted;
            _stop.gameObject.SetActive(_owner.Missions.Active || _owner.Competitions.Active);
            _levelBtn.gameObject.SetActive(false);
            UiKit.SetText(_info, "");
            UiKit.SetText(_diplomaLabel, Loc.Get("SCH_BTN_BACK"));
        }

        void ShowDetails()
        {
            var progress = _owner.Missions.Progress;
            var lessons = LessonCatalog.All();
            if (_diplomas)
            {
                ShowDiplomas(progress);
                return;
            }
            UiKit.SetText(_diplomaLabel, Loc.Get("SCH_BTN_DIPLOMAS"));
            var lines = new List<string>();
            if (_selected is LessonDef d) lines = LessonFacts(d, progress);
            else if (_selected is MissionDef m) lines = MissionFacts(m, progress);
            else if (_selected is CompetitionDef cd) lines = CompetitionFacts(cd);
            else { UiKit.SetText(_name, ""); UiKit.SetText(_brief, ""); }
            for (int i = 0; i < FactCount; i++) UiKit.SetText(_facts[i], i < lines.Count ? lines[i] : "");

            bool onFoot = _owner.CurrentMode == ValleyBootstrap.PlayMode.Hike;
            bool open = _selected != null && Unlocked(_selected, progress, lessons);
            // Compétition : sans inscription, « Commencer » reste grisé (v17) ; v18 : une organisatrice déjà rencontrée
            // permet de s'inscrire ici même (le bouton devient « S'inscrire »).
            bool needsReg = _selected is CompetitionDef cq && !_owner.Competitions.Progress.Registered(cq.Id);
            bool renew = Renewable(_selected);
            bool canStart = open && onFoot && !needsReg;
            _start.gameObject.SetActive(true);
            _start.interactable = canStart || renew;
            UiKit.SetText(_startLabel, renew ? Loc.F("CP_RENEW_BTN", CompetitionProgress.MaxTries) : Loc.Get("MS_START"));
            _startLabel.color = canStart || renew ? UiKit.Soft : UiKit.Muted;
            _stop.gameObject.SetActive(_owner.Missions.Active || _owner.Competitions.Active);
            // « Stop » en compétition, « Arrêter la mission » sinon (v19).
            UiKit.SetText(_stop.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get(_owner.Competitions.Active ? "CP_STOP" : "MS_STOP"));
            // v25.5 : « Recommencer la leçon » apparaît pendant une leçon, quelle que soit la ligne choisie ; le focus descend dessus.
            bool restart = _owner.Missions.Lesson != null;
            _restart.gameObject.SetActive(restart);
            UiKit.SetText(_restart.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("MS_RESTART_LESSON"));
            UiKit.Link(_start, _tab, restart ? _restart : _levelBtn, null, _stop);
            UiKit.Link(_levelBtn, restart ? _restart : _start, null, null, _diplomaBtn);
            _levelBtn.gameObject.SetActive(_selected is CompetitionDef);
            UiKit.SetText(_levelLabel, Loc.F("CP_MENU_LEVEL", Loc.Get(AiLevels.KeyOf(_level)), CompetitionCatalog.LevelMultText(_level, Loc.Code)));

            string info;
            if (!onFoot) info = Loc.Get("MS_NEED_FOOT");
            else if (!open) info = _selected is LessonDef ld ? LockText(ld, progress, lessons)
                                 : _selected is CompetitionDef cl ? CompetitionLicence(cl.Licence)   // v22 : le brevet de cette compétition
                                 : Loc.F("MS_LOCKED_LICENCE", Loc.Get(MissionText.LicenceKey(LicenceOf(_selected))));
            else if (renew) info = Loc.F("CP_RENEW_HINT", CompetitionProgress.MaxTries);
            else if (needsReg) info = Loc.Get("CP_NEED_REG");
            else info = _owner.Competitions.Active ? Loc.F("MS_CURRENT", _owner.Competitions.Title)
                      : _owner.Missions.Active ? Loc.F("MS_CURRENT", _owner.Missions.Title) : TriesLeft(_selected);
            UiKit.SetText(_info, info);
            LayoutFiche();   // (le bouton « Recommencer la leçon » est placé sous l'information, s'il est visible)
            _info.color = canStart || info == "" ? UiKit.Muted : Warn;
        }

        /// <summary>Ce qui manque à une leçon verrouillée, avec sa progression (v18) ; repli : la leçon précédente.</summary>
        static string LockText(LessonDef d, MissionProgress progress, List<LessonDef> lessons)
        {
            string why = MissionText.LessonBlockText(School.BlockOf(d, progress, lessons));
            return why != "" ? why : Loc.Get("MS_LOCKED_LESSON");
        }

        /// <summary>Essais restants d'une inscription à la compétition choisie (v18) ; « » sinon.</summary>
        string TriesLeft(object item)
        {
            if (!(item is CompetitionDef c)) return "";
            var cp = _owner.Competitions.Progress;
            return cp.Registered(c.Id) ? Loc.F("CP_FACT_TRIES_LEFT", cp.Remaining(c.Id)) : "";
        }

        /// <summary>Compétition sans inscription, dont l'organisatrice a déjà été rencontrée : renouvelable ici (v18).</summary>
        bool Renewable(object item) => item is CompetitionDef c && !_owner.Competitions.Progress.Registered(c.Id)
                                       && _owner.Competitions.Progress.Met && _owner.Missions.Progress.HasLicence(c.Licence);

        List<string> LessonFacts(LessonDef d, MissionProgress progress)
        {
            UiKit.SetText(_name, Loc.Get(d.NameKey));
            UiKit.SetText(_brief, Loc.Get(d.BriefKey));
            var lessons = LessonCatalog.All();
            var site = LessonCatalog.SiteOf(d, _owner.Region);
            var lines = new List<string>
            {
                Loc.F("MS_FACT_LAUNCH", site != null ? Loc.PlaceName(site.Id, site.Name) : d.Site),
                Loc.F("MS_FACT_WEATHER", WeatherName(d.Preset)),
                Loc.F("MS_FACT_STEPS", LessonCatalog.Build(d).Count),
                Loc.Get("MS_FACT_MONITOR"),
            };
            if (d.Licence != "") lines.Add(Loc.F("MS_FACT_LICENCE", Loc.Get(MissionText.LicenceKey(d.Licence))));
            if (d.RewardCoins > 0)
                lines.Add(d.LicenceBonus > 0 ? Loc.F("MS_FACT_LESSON_REWARD", d.RewardCoins, d.LicenceBonus) : Loc.F("MS_FACT_LESSON_COINS", d.RewardCoins));
            if (progress.LessonPassed(d.Id)) lines.Add(Loc.Get("MS_STATUS_DONE"));
            else if (!progress.LessonUnlocked(d, lessons)) lines.Add(LockText(d, progress, lessons));
            return lines;
        }

        List<string> MissionFacts(MissionDef m, MissionProgress progress)
        {
            UiKit.SetText(_name, Loc.Get(m.NameKey));
            UiKit.SetText(_brief, Loc.Get(m.BriefKey));
            var region = _owner.Region;
            var launch = region.Poi(m.Launch);
            var lines = new List<string>
            {
                Loc.F("MS_FACT_LAUNCH", launch != null ? Loc.PlaceName(launch.Id, launch.Name) : m.Launch),
                Loc.F("MS_FACT_TARGET", Target(m, region)),
                Loc.F("MS_FACT_WEATHER", WeatherName(m.Preset)),
            };
            if (m.Licence != "") lines.Add(Loc.F("MS_LOCKED_LICENCE", Loc.Get(MissionText.LicenceKey(m.Licence))));
            lines.Add(Loc.F("MS_FACT_REWARD", ChMickair.Sim.TextFormat.Coins(m.RewardCoins, Loc.Get)));
            lines.Add(Loc.Get("MS_FACT_ONCE"));   // v19 : une seule fois
            double best = progress.Best(m.Id);
            lines.Add(double.IsNaN(best) ? Loc.Get("MS_NO_BEST") : Loc.F("MS_FACT_BEST", BestText(m, best)));
            if (progress.Tries(m.Id) > 0) lines.Add(Loc.F("MS_FACT_TRIES", progress.Tries(m.Id)));
            return lines;
        }

        static string Target(MissionDef m, RegionData region)
        {
            switch (m.Kind)
            {
                case MissionKind.Precision:
                    var t = region.Poi(m.Target);
                    return t != null ? Loc.PlaceName(t.Id, t.Name) : m.Target;
                case MissionKind.Gates:
                    var names = new List<string>();
                    foreach (var id in m.GatePois) { var p = region.Poi(id); names.Add(p != null ? Loc.PlaceName(p.Id, p.Name) : id); }
                    return string.Join(" → ", names);
                case MissionKind.Distance:
                    return MissionText.F("MS_SCORE_DISTANCE", m.TargetM / 1000f);
                default:
                    return MissionText.F("MS_SCORE_GAIN", Mathf.RoundToInt(m.TargetM));
            }
        }

        static string BestText(MissionDef m, double best)
        {
            switch (m.Kind)
            {
                case MissionKind.Distance: return MissionText.F("MS_UNIT_KM", (float)best / 1000f);
                case MissionKind.Gates: return MissionText.F("MS_UNIT_S", (float)best);
                case MissionKind.Precision: return MissionText.F("MS_UNIT_PTS", Mathf.RoundToInt((float)best));
                default: return MissionText.F("MS_UNIT_M", Mathf.RoundToInt((float)best));
            }
        }

        static string WeatherName(string presetId)
        {
            var p = WeatherPreset.ById(presetId);
            return p != null ? Loc.Get(p.NameKey) : presetId;
        }

        static bool Unlocked(object item, MissionProgress progress, List<LessonDef> lessons)
        {
            if (item is LessonDef d) return progress.LessonUnlocked(d, lessons);
            if (item is MissionDef m) return progress.MissionUnlocked(m);
            if (item is CompetitionDef c) return progress.HasLicence(c.Licence);
            return false;
        }

        /// <summary>Licence exigée par une mission ou une compétition (« » si aucune).</summary>
        static string LicenceOf(object item)
        {
            if (item is MissionDef m) return m.Licence;
            if (item is CompetitionDef c) return c.Licence;
            return "";
        }

        /// <summary>Brevet exigé par une compétition, avec la leçon qui le délivre (v22 : propre à chaque compétition, leçon 8,
        /// 10 ou 12). Le numéro vient de LessonCatalog ; sans leçon connue, le nom du brevet seul.</summary>
        static string CompetitionLicence(string licence)
        {
            int n = LessonCatalog.LessonNumberForLicence(licence);
            return n > 0 ? Loc.F("CP_LICENCE_REQ", Loc.Get(MissionText.LicenceKey(licence)), n) : Loc.Get(MissionText.LicenceKey(licence));
        }

        /// <summary>Fiche d'une compétition : départ, parcours ou cible, météo, licence, pièces par rang, meilleur rang.</summary>
        List<string> CompetitionFacts(CompetitionDef d)
        {
            UiKit.SetText(_name, Loc.Get(d.NameKey));
            UiKit.SetText(_brief, Loc.Get(d.BriefKey));
            var region = _owner.Region;
            var launch = region.Poi(d.Launch);
            string goal;
            if (d.Kind == CompetitionKind.Race)
            {
                var names = new List<string>();
                foreach (var id in d.GatePois) { var p = region.Poi(id); names.Add(p != null ? Loc.PlaceName(p.Id, p.Name) : id); }
                goal = string.Join(" → ", names);
            }
            else if (d.Kind == CompetitionKind.Distance)
            {
                var t = region.Poi(d.Target);
                goal = Loc.F("CP_GOAL_DISTANCE", t != null ? Loc.PlaceName(t.Id, t.Name) : d.Target);
            }
            else if (d.Kind == CompetitionKind.Endurance) goal = Loc.Get("CP_GOAL_ENDURANCE");
            else
            {
                var t = region.Poi(d.Target);
                goal = t != null ? Loc.PlaceName(t.Id, t.Name) : d.Target;
            }
            // Records et pièces du niveau choisi (v18) : Débutant, Confirmé ou Expert.
            var cp = _owner.Competitions.Progress;
            int best = cp.BestRank(d.Id, _level);
            if (d.Rounds > 1) goal += "  ·  " + Loc.F("CP_FACT_ROUNDS", d.Rounds);
            var lines = new List<string>
            {
                Loc.F("MS_FACT_LAUNCH", launch != null ? Loc.PlaceName(launch.Id, launch.Name) : d.Launch),
                Loc.F("MS_FACT_TARGET", goal),
                Loc.F("MS_FACT_WEATHER", WeatherName(d.Preset)),
            };
            // requis, pas « obtenu » (v17) ; v22 : le brevet propre, avec sa leçon. Sans le brevet, la ligne d'information
            // (sous Commencer) le dit déjà : elle n'est pas répétée ici.
            if (d.Licence != "" && _owner.Missions.Progress.HasLicence(d.Licence)) lines.Add(CompetitionLicence(d.Licence));
            // v22 : les pièces nomment le niveau choisi (et son multiplicateur).
            lines.Add(Loc.F("CP_FACT_PRIZE", Loc.Get(AiLevels.KeyOf(_level)), CompetitionCatalog.LevelMultText(_level, Loc.Code),
                            CompetitionCatalog.PrizeFor(d, 1, _level), CompetitionCatalog.PrizeFor(d, 2, _level),
                            CompetitionCatalog.PrizeFor(d, 3, _level), CompetitionCatalog.PrizeFor(d, 4, _level)));
            lines.Add(Loc.Get("CP_LEVEL_HINT"));   // v21 : les IA plus fortes rapportent plus
            lines.Add(best > 0 ? Loc.F("CP_FACT_BEST", best) : Loc.Get("CP_NO_BEST"));
            // v21 : premier rang atteint à ce niveau : on propose le niveau suivant (ses pièces ×).
            if (best == 1 && _level != AiLevel.Expert)
            {
                var next = (AiLevel)((int)_level + 1);
                lines.Add(Loc.F("CP_NEXT_LEVEL", Loc.Get(AiLevels.KeyOf(next)), CompetitionCatalog.LevelMultText(next, Loc.Code)));
            }
            // v19 : seule l'amélioration du meilleur rang paie ; ce qui reste à gagner (premier rang moins le meilleur payé).
            lines.Add(Loc.Get("CP_PAID_BEST"));
            lines.Add(Loc.Get("CP_ATTEMPT_RULE"));   // v20 : la règle des essais, écrite (départ, signal, abandon)
            int restToEarn = CompetitionCatalog.PrizeFor(d, 1, _level) - (best > 0 ? CompetitionCatalog.PrizeFor(d, best, _level) : 0);
            if (restToEarn > 0) lines.Add(Loc.F("CP_REST_TO_EARN", ChMickair.Sim.TextFormat.Coins(restToEarn, Loc.Get)));
            // Dispersion des posés des IA par niveau, pour les formats de précision (v18). Les essais restants sont sur la ligne d'information.
            if (d.Kind == CompetitionKind.Precision)
                lines.Add(Loc.F("CP_SPREAD", Mathf.RoundToInt(AiLevels.SpreadM(AiLevel.Beginner)),
                                Mathf.RoundToInt(AiLevels.SpreadM(AiLevel.Confirmed)), Mathf.RoundToInt(AiLevels.SpreadM(AiLevel.Expert))));
            return lines;
        }

        void CycleLevel()
        {
            _level = (AiLevel)(((int)_level + 1) % 3);
            ShowDetails();
        }

        // ------------------------------------------------------------------ actions

        void OnStart()
        {
            if (_selected is MissionDef m) MissionRequested?.Invoke(m);
            else if (_selected is LessonDef d) LessonRequested?.Invoke(d);
            else if (_selected is CompetitionDef c && Renewable(c)) { _owner.Competitions.Enlist(c); Refresh(); }
            else if (_selected is CompetitionDef c2) CompetitionRequested?.Invoke(c2, _level);
        }

        static Vector2 V(float x, float y) => new Vector2(x, -y);
    }
}
