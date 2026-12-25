using System;
using System.Collections.Generic;
using ChMickair.Game.Competition;
using ChMickair.Game.HikeFly;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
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
        /// <summary>Niveau de stage (v30) : se lance sur place, à pied (comme un défi).</summary>
        public event Action<StageExercise> ExerciseRequested;
        public event Action StopRequested;
        /// <summary>« Recommencer la leçon » (v25.5) : la leçon en cours repart de son point de départ.</summary>
        public event Action RestartRequested;
        public event Action<CompetitionDef, AiLevel> CompetitionRequested;

        // v19 : la liste n'affiche qu'une section à la fois (École, Missions ou Compétitions) : sous-onglets en haut de la liste.
        // Kit (lot 8, phase 2) : sous-onglets sur toute la page (828 px), liste à gauche, fiche à droite, sous la ligne des onglets.
        // La liste (ViewH) laisse la place à l'objectif et aux idées de pièces sous elle ; page de 596 px.
        // Retour client du 14/12/2026 : liste plus large (noms de leçons entiers, retour à la ligne), état sur sa propre ligne.
        const float ColW = 480f, Col2 = 512f, PageW = 908f, SubH = 40f, ViewH = 444f, ViewY = 104f, RowH = 64f, RowStep = 72f;
        const int FactCount = 16;   // chantier 1b : objectifs, voile conseillée et déblocages s'ajoutent aux faits d'une leçon
        enum Section { School = 0, Missions = 1, Competitions = 2, Stages = 3 }   // v30 : Stages, quatrième sous-onglet
        static readonly string[] SectionKeys = { "MS_SECTION_SCHOOL", "MS_SECTION_MISSIONS", "MS_SECTION_COMP", "MS_SECTION_STAGES" };
        static readonly IconKind[] SectionIcons = { IconKind.School, IconKind.Map, IconKind.Trophy, IconKind.Mountain };
        Section _section = Section.School;
        readonly Button[] _secBtns = new Button[4];
        readonly TextMeshProUGUI[] _secLabels = new TextMeshProUGUI[4];
        static readonly Vector2 TL = UiKit.TopLeft;
        static readonly Color Head = UiTheme.Accent;          // palette 60 / 30 / 10 : titres = l'accent
        static readonly Color Good = UiTheme.StateSuccess;    // états seulement
        static readonly Color Warn = UiTheme.StateWarning;
        static readonly Color TabActive = UiTheme.TabOn;
        static readonly Color TabActiveHigh = UiTheme.TabOnHigh;
        static readonly Color PanelBase = UiTheme.PanelSolid;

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
        // Fiche : sous les sous-onglets (FicheTop), 390 px de large pour que la barre de défilement reste dans le panneau.
        const float FicheTop = 56f, FicheW = 388f, FicheH = 540f, RestH = 540f, FW = FicheW - 16f;   // FW : largeur des textes de la fiche (la barre de défilement reste à côté, V33-LISIBILITE)   // fiche jusqu'au bas de la page (56 + 296 = 352, lot V33)
        Button _tipsBtn, _tipsClose;
        TextMeshProUGUI _tipsTitle;
        RectTransform _tipsPanel;   // v20 : volet des idées de pièces (ouvert par _tipsBtn)
        readonly TextMeshProUGUI[] _facts = new TextMeshProUGUI[FactCount];
        Button _start, _stop, _levelBtn, _diplomaBtn, _restart;
        /// <summary>v30 : « Équiper la recommandation » (stage speedfly, à pied) ; visible seulement sur ce stage.</summary>
        Button _gear;
        TextMeshProUGUI _gearLabel;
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
            // Sous-onglets (v19, kit lot 8) : École · Missions · Stages · Compétitions, en onglets pleine largeur, icône à gauche.
            _page = page;
            float secW = (PageW - 3f * 8f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var b = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(i * (secW + 8f), 0f), new Vector2(secW, SubH),
                                     () => SetSection((Section)idx), TextAlignmentOptions.MidlineLeft);
                Widgets.Style(b, Role.Normal);
                b.gameObject.AddComponent<UiKit.SelectNotifier>().Selected = () => SetSection((Section)idx);
                _secBtns[i] = b;
                _secLabels[i] = b.GetComponentInChildren<TextMeshProUGUI>();
                _secLabels[i].margin = new Vector4(40f, 0f, 8f, 0f);
                UiKit.Shrinkable(_secLabels[i], 0.6f);   // « Compétitions 0/11 » sur UNE ligne à 150 % (2026-12-14)
                _secLabels[i].textWrappingMode = TextWrappingModes.NoWrap;
                var icon = Widgets.Icon(b.transform, SectionIcons[i], UiTheme.TextPrimary, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                                        new Vector2(12f, 0f), new Vector2(20f, 20f));
                Widgets.FollowFocus(b, icon);
            }
            var viewport = UiKit.Obj(page, "Zone", TL, TL, V(0f, ViewY), new Vector2(ColW - 10f, ViewH));
            _viewport = viewport;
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
            // V33-LISIBILITE : 232 px = un titre de groupe (40) et trois cartes entières ; fondu fin, qui ne masque plus une carte.
            _listFade = UiKit.Box(page, "Fondu liste", PanelBase, TL, TL, V(0f, ViewY + ViewH - 24f), new Vector2(ColW - 10f, 24f), UiKit.Fade).rectTransform;
            var bar = UiKit.VScrollbar(page, "Defilement", TL, TL, V(ColW - 6f, ViewY), new Vector2(6f, ViewH));
            _listBar = (RectTransform)bar.transform;
            _scroll.verticalScrollbar = bar;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            UiKit.Box(page, "Separation", UiTheme.Rule, TL, TL, V(ColW + 16f, FicheTop), new Vector2(1f, RestH), UiKit.Pixel);
            // Sous la liste (v18) : le prochain objectif, puis trois idées pour gagner des pièces.
            // v20 : le prochain objectif sous la liste ; les idées de pièces (huit lignes) s'ouvrent dans un volet de la page
            // (bouton « Comment gagner des pièces »), au lieu de déborder sur le pied de page.
            // V33-LISIBILITE : l'objectif suivant est « conseillé » (fanion et couleur de l'état), jamais en vert seul.
            // V33-LISIBILITE : l'objectif suivant passe en tête de liste (une ligne), « Comment gagner des pièces » sous la liste :
            // la liste prend toute la hauteur restante.
            _nextIcon = Widgets.Icon(page, IconKind.Flag, UiTheme.Status(ItemStatus.Recommended), TL, TL, V(0f, SubH + 12f), new Vector2(16f, 16f));   // fanion de l'objectif
            _next = UiKit.Label(page, "Prochain", "", UiTheme.Size(TextSize.Body), UiTheme.Status(ItemStatus.Recommended), TextAlignmentOptions.MidlineLeft,
                                TL, TL, V(24f, SubH + UiTheme.Space.Tight), new Vector2(ColW - 34f, 48f));
            _next.alignment = TextAlignmentOptions.TopLeft;
            _next.lineSpacing = -4f;
            UiKit.Fixed(_next, UiTheme.Size(TextSize.Body));   // deux lignes à la taille du corps : « Prochain objectif : leçon 25. Virages doux… » entier (plus de « … »)
            _next.overflowMode = TextOverflowModes.Overflow;
            _next.rectTransform.sizeDelta = new Vector2(ColW - 34f, 48f);
            _tipsBtn = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(0f, ViewY + ViewH + UiTheme.Space.Tight), new Vector2(ColW - 10f, 40f), ToggleTips, TextAlignmentOptions.MidlineLeft);
            Widgets.Style(_tipsBtn, Role.Normal);
            // v23 : le volet occupe la colonne de la liste (opaque, à sa place) et passe au-dessus ; « Fermer » est dans
            // son pied, sur sa propre ligne. Il ne recouvre ni la fiche (colonne de droite) ni les prix.
            _tipsPanel = Widgets.Panel(page, "Volet pieces", TL, TL, V(0f, SubH + 6f), new Vector2(ColW, RestH), null).rectTransform;
            _tipsTitle = Widgets.Text(_tipsPanel, "Titre", "", TextSize.Heading, TL, TL, V(14f, 12f), new Vector2(ColW - 28f, 28f));
            _tips = Widgets.Paragraph(_tipsPanel, "Pieces", TextSize.Body, TL, TL, V(14f, 50f), ColW - 28f);
            _tips.rectTransform.sizeDelta = new Vector2(ColW - 28f, RestH - 50f - 64f);   // v24 : la hauteur du texte (sinon 40 px : réduit à 150 %)
            _tipsClose = Widgets.Button(_tipsPanel, "", Role.Normal, TL, TL, V(14f, RestH - 54f), new Vector2(ColW - 28f, 40f), ToggleTips, TextSize.Body);
            UiKit.Link(_tipsClose, null, null, null, null);   // le focus reste dans le volet (la liste est dessous)
            // V33-LISIBILITE : le filet du volet est un frère du panneau (Widgets.Panel) : il restait affiché volet fermé et
            // couvrait la liste d'un voile gris (« Défis » illisible). Il suit désormais le volet.
            _tipsEdge = page.Find("Volet pieces filet");
            _tipsPanel.gameObject.SetActive(false);
            if (_tipsEdge != null) _tipsEdge.gameObject.SetActive(false);
        }

        Transform _tipsEdge;
        RectTransform _viewport, _listFade, _listBar;
        float _viewH = ViewH;

        /// <summary>Place la liste sous l'objectif suivant : une ligne (la liste monte de 24 px) ou deux (le texte passe à la ligne,
        /// jamais de « … »). Le bas de la liste reste à 312 (au-dessus de « Comment gagner des pièces »).</summary>
        void LayoutList()
        {
            if (_viewport == null || _next == null) return;
            // Hauteur MESURÉE du texte (2 lignes à 100 %, jusqu'à 3 à 150 % / en espagnol) : la liste commence dessous, jamais de chevauchement
            // avec le titre de groupe (retour 2026-12-14).
            _next.rectTransform.sizeDelta = new Vector2(ColW - 34f, 200f);
            _next.ForceMeshUpdate();
            float nextH = Mathf.Max(24f, Mathf.Ceil(_next.preferredHeight / 4f) * 4f);
            UiKit.Resize(_next.rectTransform, new Vector2(ColW - 34f, nextH));
            float y = SubH + UiTheme.Space.Tight + nextH + UiTheme.Space.Tight;
            _viewH = ViewY + ViewH - y;
            UiKit.Move(_viewport, V(0f, y));
            UiKit.Resize(_viewport, new Vector2(ColW - 10f, _viewH));
            UiKit.Move(_listFade, V(0f, y + _viewH - 24f));
            UiKit.Move(_listBar, V(ColW - 6f, y));
            UiKit.Resize(_listBar, new Vector2(6f, _viewH));
        }

        /// <summary>Ouvre ou ferme le volet des idées de pièces (v20).</summary>
        void ToggleTips()
        {
            bool on = !_tipsPanel.gameObject.activeSelf;
            _tipsPanel.gameObject.SetActive(on);
            if (_tipsEdge != null)
            {
                _tipsEdge.gameObject.SetActive(on);
                if (on) _tipsEdge.SetAsLastSibling();
            }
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
            _name = UiKit.Paragraph(page, "Nom", UiTheme.Size(TextSize.Heading), UiTheme.Accent, TL, TL, V(0f, 0f), ColW);
            _brief = UiKit.Paragraph(page, "Consigne", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TL, TL, V(0f, 66f), ColW);
            _brief.lineSpacing = -2f;
            for (int i = 0; i < FactCount; i++)
                _facts[i] = UiKit.Paragraph(page, "Fiche" + i, UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TL, TL, V(0f, 124f), ColW);   // retours à la ligne : rien ne sort de la colonne (v17, lot 7)
            _start = UiKit.PrimaryButton(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(0f, 316f), new Vector2(176f, 40f), OnStart);
            _startLabel = _start.GetComponentInChildren<TextMeshProUGUI>();
            _stop = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(184f, 316f), new Vector2(FW - 184f, 40f), () => StopRequested?.Invoke());
            _stop.GetComponentInChildren<TextMeshProUGUI>().text = Loc.Get("MS_STOP");
            Widgets.Style(_stop, Role.Danger);
            UiKit.Shrinkable(_stop.GetComponentInChildren<TextMeshProUGUI>(), 0.75f);   // V33-LISIBILITE : « Arrêter la mission » était coupé
            _info = UiKit.Paragraph(page, "Information", UiTheme.Size(TextSize.Body), Warn, TL, TL, V(0f, 300f), ColW);
            _levelBtn = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(0f, 364f), new Vector2(FW, 36f), CycleLevel);
            _levelLabel = _levelBtn.GetComponentInChildren<TextMeshProUGUI>();
            // v22 : « Niveau des IA : Confirmé (pièces ×1,5) » tient dans le bouton (réduit au besoin, jamais coupé).
            // v25 : taille fixe lisible (16 px) : la largeur de 400 px suffit à la phrase (à 150 % elle descendait à ~13 px).
            _levelLabel.enableAutoSizing = false;
            _levelLabel.fontSize = UiTheme.Size(TextSize.Body);
            _levelLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _diplomaBtn = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(0f, 364f), new Vector2(FW, 36f), ToggleDiplomas);
            Widgets.Style(_diplomaBtn, Role.Ghost);   // kit : « Mes brevets » discret, pleine largeur, sous les commandes
            _diplomaLabel = _diplomaBtn.GetComponentInChildren<TextMeshProUGUI>();
            UiKit.Shrinkable(_diplomaLabel, 0.75f);   // v24 : « My certificates » touchait le bord à 150 %
            _diplomaLabel.alignment = TextAlignmentOptions.MidlineLeft;   // V33-LISIBILITE : aligné à gauche comme le reste de la fiche
            _diplomaLabel.margin = new Vector4(UiTheme.Space.Default, 0f, UiTheme.Space.Tight, 0f);
            // v25.5 : « Recommencer la leçon », sous l'information, pleine largeur ; visible seulement pendant une leçon (ShowDetails).
            _restart = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(0f, 400f), new Vector2(FW, 36f), () => RestartRequested?.Invoke());
            _restart.gameObject.SetActive(false);
            // v30 : « Équiper la recommandation », sous « Recommencer » (stage speedfly seulement).
            _gear = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(0f, 436f), new Vector2(FW, 36f), EquipAdvice);
            _gearLabel = _gear.GetComponentInChildren<TextMeshProUGUI>();
            _gear.gameObject.SetActive(false);
            UiKit.Link(_start, _tab, _levelBtn, null, _stop);
            UiKit.Link(_stop, _tab, _diplomaBtn, _start, null);
            UiKit.Link(_levelBtn, _start, null, null, _diplomaBtn);
            UiKit.Link(_diplomaBtn, _stop, null, _levelBtn, null);
            UiKit.Link(_restart, _start, _levelBtn, null, _diplomaBtn);
        }

        // ------------------------------------------------------------------ liste

        // Lot V33-LISIBILITE : chaque ligne a un état commun (ItemStatuses : couleur + icône + libellé). Dans chaque groupe,
        // l'ordre de lecture est : à faire (conseillé, à retenter, à faire), en cours, verrouillé, puis les faits, repliés
        // derrière « Voir les réussis (n) ». Le titre de groupe porte le compteur « 3 / 7 faits » ; les sous-onglets aussi.
        // Les quêtes des personnages (QuestLog) et les défis sommets et photos (ChallengeRows) sont dans la section Missions.

        /// <summary>Une ligne de la liste : titre, ligne d'état (libellé et condition), état, récompense (-1 : aucune),
        /// objet (fiche) ; Brief : texte d'une carte d'information (défis sommets et photos, sans fiche).</summary>
        sealed class Entry
        {
            public string Label, Line, Brief;
            public ItemStatus Status;
            public int Coins = -1;
            public object Item;
        }

        /// <summary>Un groupe : titre, clé (repli des faits), lignes. Info : cartes d'information, sans sélection.</summary>
        sealed class GroupSpec
        {
            public string Title, Key;
            public bool Info;
            /// <summary>Jamais replié derrière « Voir les réussis » (défi du jour : toujours visible, réussi ou non).</summary>
            public bool NoFold;
            public readonly List<Entry> Entries = new List<Entry>();
        }

        /// <summary>Groupes dont les faits sont dépliés (clé de groupe).</summary>
        readonly HashSet<string> _expanded = new HashSet<string>();
        RectTransform _page;
        Image _nextIcon;

        /// <summary>Reconstruit la liste (états à jour) et la fiche de la ligne choisie. Appelé à l'ouverture de l'onglet.</summary>
        public void Refresh()
        {
            if (_content == null) return;
            var progress = _owner.Missions.Progress;
            var lessons = LessonCatalog.All();
            var groups = Groups(_section, progress, lessons);
            if (_selected == null || !IsListed(_selected) || !InSection(_selected)) _selected = FirstOfSection(groups, progress, lessons);
            // Masquées tout de suite : la destruction (en fin d'image) ne laisse pas l'ancienne liste à l'écran (v19).
            foreach (var go in _rows) if (go != null) { go.SetActive(false); UnityEngine.Object.Destroy(go); }
            _rows.Clear();
            _rowSel.Clear();
            _rowItems.Clear();
            _rowTop.Clear();
            float y = 0f;
            foreach (var g in groups) y = EmitGroup(g, y);
            for (int i = 0; i < 4; i++)
            {
                bool on = i == (int)_section;
                // Sous-onglet avec son compteur : « École 5/12 » (faits / total de la section).
                var (d, n) = SectionCount((Section)i, progress, lessons);
                UiKit.SetText(_secLabels[i], Loc.Get(SectionKeys[i]) + "  " + d + "/" + n);
                Widgets.ToggleStyle(_secBtns[i], on);
                UiKit.Link(_secBtns[i], _tab, _rowSel.Count > 0 ? _rowSel[0] : null, i > 0 ? _secBtns[i - 1] : null, i < 3 ? _secBtns[i + 1] : null);
            }
            UiKit.SetText(_next, MissionText.NextObjective(progress, lessons, MissionCatalog.All()));
            LayoutList();
            UiKit.SetText(_tipsTitle, Loc.Get("MS_TIPS_TITLE"));
            UiKit.SetText(_tips, Loc.Get("MS_TIPS"));
            UiKit.SetText(_tipsBtn.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("MS_TIPS_BTN"));
            UiKit.SetText(_tipsClose.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get("GLOSS_CLOSE"));
            float contentH = Math.Max(y, _viewH) + 8f;
            UiKit.Resize(_content, new Vector2(ColW - 10f, contentH));
            UiKit.Move(_content, Vector2.zero);
            // La ligne choisie reste visible (la liste défile jusqu'à elle).
            int sel = _rowItems.IndexOf(_selected);
            // Défile juste assez pour que la ligne choisie soit entière (en haut de liste : pas de défilement, le titre reste visible).
            if (sel >= 0 && contentH > _viewH)
            {
                float rowH = ((RectTransform)_rowSel[sel].transform).sizeDelta.y;
                float offset = Mathf.Max(0f, _rowTop[sel] + rowH + UiTheme.Space.Tight - _viewH);
                _scroll.verticalNormalizedPosition = Mathf.Clamp01(1f - offset / (contentH - _viewH));
            }
            UiKit.Column(_rowSel, _secBtns[(int)_section]);
            ShowDetails();
        }

        /// <summary>Faits / total d'une section (sous-onglet).</summary>
        (int, int) SectionCount(Section s, MissionProgress progress, List<LessonDef> lessons)
        {
            var all = new List<ItemStatus>();
            foreach (var g in Groups(s, progress, lessons)) foreach (var e in g.Entries) all.Add(e.Status);
            return ItemStatuses.Count(all);
        }

        /// <summary>Groupes et lignes d'une section, avec l'état de chaque ligne.</summary>
        List<GroupSpec> Groups(Section section, MissionProgress progress, List<LessonDef> lessons)
        {
            var groups = new List<GroupSpec>();
            if (section == Section.School)
            {
                // Les leçons par niveau du parcours (basique, normal, avancé) ; la prochaine leçon est « conseillée ».
                var next = FirstUnlocked(progress, lessons);
                GroupSpec g = null;
                foreach (var d in lessons)
                {
                    if (g == null || g.Key != "tier:" + d.Tier)
                    {
                        g = new GroupSpec { Key = "tier:" + d.Tier, Title = d.Tier == "" ? Loc.Get("MS_SECTION_SCHOOL") : Loc.Get(TierKey(d.Tier)) };
                        groups.Add(g);
                    }
                    bool passed = progress.LessonPassed(d.Id), open = progress.LessonUnlocked(d, lessons);
                    bool active = _owner.Missions.Lesson != null && _owner.Missions.Lesson.Id == d.Id;
                    var st = ItemStatuses.Of(passed, open, active, 0, next == (object)d);
                    g.Entries.Add(new Entry { Label = Loc.Get(d.NameKey), Status = st, Coins = d.RewardCoins, Item = d,
                                              Line = LineOf(st, st == ItemStatus.Locked ? PrevLessonCond(d, lessons, progress) : null) });
                }
            }
            else if (section == Section.Missions)
            {
                // Défi du jour : une famille à part, en tête de l'onglet (même défi pour tous ce jour-là, récompense une fois par jour).
                var dc = new GroupSpec { Key = "daily", Title = Loc.Get("DAILY_GROUP"), NoFold = true };
                groups.Add(dc);
                var di = Daily();
                bool dDone = progress.Daily.DoneOn(di.Date);
                bool dActive = _owner.Missions.Mission != null && _owner.Missions.Mission.Id == di.Def.Id && _owner.Missions.Active;
                var dSt = ItemStatuses.Of(dDone, true, dActive, 0);
                int streak = progress.Daily.StreakAt(di.Date);
                string dCond = MissionText.DateText(di.Date).Substring(0, 5) + (streak > 0 ? " · " + Loc.F("DAILY_STREAK_SHORT", streak) : "");
                dc.Entries.Add(new Entry { Label = MissionText.F("DAILY_NAME", Loc.Get(di.Def.NameKey)), Status = dSt, Coins = di.Def.RewardCoins, Item = di, Line = LineOf(dSt, dCond) });
                var g = new GroupSpec { Key = "missions", Title = Loc.Get("MS_MENU_MISSIONS") };
                groups.Add(g);
                foreach (var m in MissionCatalog.All())
                {
                    bool done = progress.MissionDone(m.Id), open = progress.MissionUnlocked(m);
                    bool active = _owner.Missions.Mission != null && _owner.Missions.Mission.Id == m.Id && _owner.Missions.Active;
                    var st = ItemStatuses.Of(done, open, active, done ? 0 : progress.Tries(m.Id));
                    string cond = st == ItemStatus.Locked ? Loc.Get(MissionText.LicenceKey(m.Licence))
                                : st == ItemStatus.Failed ? Loc.F("V33L_COND_TRIES", progress.Tries(m.Id))
                                : st == ItemStatus.Done && !double.IsNaN(progress.Best(m.Id)) ? Loc.F("V33L_COND_BEST", BestText(m, progress.Best(m.Id))) : null;
                    g.Entries.Add(new Entry { Label = Loc.Get(m.NameKey), Status = st, Coins = m.RewardCoins, Item = m, Line = LineOf(st, cond) });
                }
                // Quêtes des personnages : se prennent et se rendent en leur parlant (la fiche dit à qui).
                var q = new GroupSpec { Key = "quests", Title = Loc.Get("V33L_GROUP_NPC") };
                groups.Add(q);
                var inv = PlayerInventory.Shared;
                foreach (var e in QuestLog.All())
                {
                    var st = QuestLog.StatusOf(e, inv);
                    string who = HikeFlyGame.NpcName(e.Npc);
                    string cond = st == ItemStatus.Locked ? Loc.F("V33L_COND_AFTER", Loc.Get("V33L_Q_" + e.Requires.Replace("_quest", "").ToUpperInvariant())) : who;
                    q.Entries.Add(new Entry { Label = Loc.Get(e.NameKey), Status = st, Coins = e.Coins > 0 ? e.Coins : -1, Item = e, Line = LineOf(st, cond) });
                }
                // Défis sommets et photos (v32) : cartes d'information (validés dans la vallée, sans fiche).
                var c = new GroupSpec { Key = "challenges", Title = Loc.Get("V32D_GROUP"), Info = true };
                groups.Add(c);
                foreach (var e in ChallengeRows.Entries(_owner.Region, new ChallengeProgress(PlayerInventory.Shared.Flags)))
                    c.Entries.Add(new Entry { Label = e.Name, Brief = e.Brief, Status = e.Done ? ItemStatus.Done : ItemStatus.Todo,
                                              Coins = e.Coins, Line = UiTheme.StatusLabel(e.Done ? ItemStatus.Done : ItemStatus.Todo) });
            }
            else if (section == Section.Stages)
            {
                // Les stages, un groupe par stage ; chaque niveau s'ouvre quand le précédent est réussi.
                var sp = _owner.Missions.StageProgress;
                var levels = StageCatalog.All();
                foreach (var sid in StageCatalog.StageOrder)
                {
                    var g = new GroupSpec { Key = "stage:" + sid, Title = Loc.Get(StageCatalog.StageNameKey(sid)) };
                    groups.Add(g);
                    foreach (var lv in levels)
                    {
                        if (lv.StageId != sid) continue;
                        bool active = _owner.Missions.Exercise != null && _owner.Missions.Exercise.Id == lv.Id;
                        var st = ItemStatuses.Of(sp.Passed(lv.Id), sp.Unlocked(lv), active);
                        g.Entries.Add(new Entry { Label = Loc.Get(lv.NameKey), Status = st, Coins = lv.RewardCoins, Item = lv,
                                                  Line = LineOf(st, st == ItemStatus.Locked ? Loc.Get("V33L_COND_PREV_LEVEL") : null) });
                    }
                }
            }
            else
            {
                var cp = _owner.Competitions.Progress;
                var g = new GroupSpec { Key = "competitions", Title = Loc.Get("CP_MENU_GROUP") };
                groups.Add(g);
                foreach (var c in CompetitionCatalog.All())
                {
                    int best = BestRankAnyLevel(cp, c.Id);
                    bool active = _owner.Competitions.Active && _owner.Competitions.Def != null && _owner.Competitions.Def.Id == c.Id;
                    var st = ItemStatuses.Of(best > 0, progress.HasLicence(c.Licence), active);
                    string cond = st == ItemStatus.Locked ? Loc.Get(MissionText.LicenceKey(c.Licence))
                                : st == ItemStatus.Done ? Loc.F("V33L_COND_RANK", best)
                                : !cp.Registered(c.Id) ? Loc.Get("V33L_COND_REGISTER") : null;
                    g.Entries.Add(new Entry { Label = Loc.Get(c.NameKey), Status = st, Coins = CompetitionCatalog.PrizeFor(c, 1, _level), Item = c,
                                              Line = LineOf(st, cond) });
                }
            }
            return groups;
        }

        /// <summary>Condition courte d'une leçon verrouillée : « après la leçon 6 » (numéro en tête du nom de la précédente).</summary>
        static string PrevLessonCond(LessonDef d, List<LessonDef> lessons, MissionProgress progress)
        {
            // V33-LECONS : la leçon qui bloque vraiment (dans un parcours, la précédente du parcours ou son prérequis).
            var block = School.BlockOf(d, progress, lessons);
            int i = lessons.IndexOf(d);
            var prev = block.Kind == BlockKind.Lesson && block.Lesson != null ? block.Lesson : i > 0 ? lessons[i - 1] : null;
            if (prev != null)
            {
                string name = Loc.Get(prev.NameKey);
                int n = 0;
                while (n < name.Length && char.IsDigit(name[n])) n++;
                if (n > 0) return Loc.F("V33L_COND_AFTER_LESSON", name.Substring(0, n));
            }
            return Loc.Get("V33L_COND_PREV_LESSON");
        }

        /// <summary>Meilleur rang obtenu à un niveau d'IA quelconque (0 : jamais classé).</summary>
        static int BestRankAnyLevel(CompetitionProgress cp, string id)
        {
            int best = 0;
            foreach (AiLevel l in Enum.GetValues(typeof(AiLevel)))
            {
                int r = cp.BestRank(id, l);
                if (r > 0 && (best == 0 || r < best)) best = r;
            }
            return best;
        }

        /// <summary>Ligne d'état d'une carte : « À faire », « Verrouillé · brevet de cross », « À retenter · 2 essais »…</summary>
        static string LineOf(ItemStatus s, string condition)
            => string.IsNullOrEmpty(condition) ? UiTheme.StatusLabel(s) : UiTheme.StatusLabel(s) + " · " + condition;

        /// <summary>Un groupe : titre et compteur, lignes dans l'ordre de lecture, faits repliés derrière un bouton.</summary>
        float EmitGroup(GroupSpec g, float y)
        {
            if (g.Entries.Count == 0) return y;
            var statuses = new List<ItemStatus>();
            foreach (var e in g.Entries) statuses.Add(e.Status);
            var (done, total) = ItemStatuses.Count(statuses);
            y += Widgets.GroupHeader(_content, g.Title, Loc.F("V33L_COUNT_DONE", done, total), V(0f, y), ColW - 10f, _rows.Add);
            bool open = _expanded.Contains(g.Key);
            bool foldShown = false;
            foreach (int i in ItemStatuses.ReadingOrder(statuses))
            {
                var e = g.Entries[i];
                bool isDone = ItemStatuses.Bucket(e.Status) == StatusBucket.Done && !g.NoFold;
                if (isDone && !foldShown)
                {
                    // Les faits : un bouton les déplie (ou les replie) ; la ligne choisie reste visible même repliée.
                    y = FoldRow(g.Key, done, open, y);
                    foldShown = true;
                }
                if (isDone && !open && e.Item != _selected) continue;
                y = g.Info ? InfoRow(e, y) : Row(e, y);
            }
            return y + UiTheme.Space.Default;
        }

        /// <summary>Bouton « Voir les réussis (n) » / « Masquer les réussis » : fantôme, pleine largeur, coche de l'état « fait ».</summary>
        float FoldRow(string key, int count, bool open, float y)
        {
            var b = Widgets.Button(_content, "", Role.Ghost, TL, TL, V(0f, y), new Vector2(ColW - 10f, UiTheme.TargetMin), () => ToggleFold(key), TextSize.Body);
            var label = b.GetComponentInChildren<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.margin = new Vector4(48f, 0f, 8f, 0f);
            label.color = UiTheme.TextSecondary;
            UiKit.SetText(label, Loc.F(open ? "V33L_HIDE_DONE" : "V33L_SHOW_DONE", count));
            var icon = Widgets.Icon(b.transform, IconKind.Check, UiTheme.Status(ItemStatus.Done), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                                    new Vector2(UiTheme.Space.Default, 0f), new Vector2(24f, 24f));
            Widgets.FollowFocus(b, icon);
            UiKit.AddScrollFollow(b, _scroll);
            _rows.Add(b.gameObject);
            _rowSel.Add(b);
            _rowItems.Add("fold:" + key);
            _rowTop.Add(y);
            return y + UiTheme.TargetMin + UiTheme.Space.Tight;
        }

        void ToggleFold(string key)
        {
            if (!_expanded.Remove(key)) _expanded.Add(key);
            Refresh();
            if (UiKit.KeyboardNav && UiKit.Events != null)
            {
                int i = _rowItems.IndexOf("fold:" + key);
                if (i >= 0) UiKit.Events.SetSelectedGameObject(_rowSel[i].gameObject);
            }
        }

        /// <summary>Captures : déplie les faits de tous les groupes de la section.</summary>
        void ExpandAllForCaptures()
        {
            foreach (var g in Groups(_section, _owner.Missions.Progress, LessonCatalog.All())) _expanded.Add(g.Key);
            Refresh();
        }

        /// <summary>Ligne de liste en carte d'état (kit) : barre et icône de l'état, titre, ligne d'état ; à droite, la
        /// récompense de ce qui reste à faire (pièce et nombre ; atténuée si verrouillé).</summary>
        float Row(Entry e, float y)
        {
            object item = e.Item;
            bool selected = item == _selected;
            var b = Widgets.StatusCard(_content, e.Label, e.Line, e.Status, null, selected, TL, TL, V(0f, y),
                                       new Vector2(ColW - 10f, RowH), () => Select(item), e.Coins > 0 && ItemStatuses.Bucket(e.Status) != StatusBucket.Done ? 80f : 0f);
            var rt = (RectTransform)b.transform;
            if (e.Coins > 0 && ItemStatuses.Bucket(e.Status) != StatusBucket.Done) Reward(rt, e.Coins, e.Status == ItemStatus.Locked, selected);
            UiKit.AddScrollFollow(b, _scroll);
            _rows.Add(b.gameObject);
            _rowSel.Add(b);
            _rowItems.Add(item);
            _rowTop.Add(y);
            return y + rt.sizeDelta.y + UiTheme.Space.Tight;   // carte haute si le titre passe sur deux lignes
        }

        /// <summary>Récompense à droite d'une carte : pièce puis nombre ; le titre s'arrête avant.</summary>
        static void Reward(RectTransform rt, int coins, bool locked, bool selected)
        {
            Widgets.Icon(rt, IconKind.Coin, selected ? UiTheme.Ink : locked ? UiTheme.TextMuted : UiTheme.Accent, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                         new Vector2(-UiTheme.Space.Default, 0f), new Vector2(16f, 16f));
            UiKit.Label(rt, "Recompense", coins.ToString(), UiTheme.Size(TextSize.Body), selected ? UiTheme.Ink : locked ? UiTheme.TextMuted : UiTheme.TextPrimary,
                        TextAlignmentOptions.MidlineRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(40f, 24f));
        }

        /// <summary>Carte d'information (défi sommet ou photo) : sans sélection. À faire : titre, état, récompense et consigne ;
        /// fait : une ligne compacte.</summary>
        float InfoRow(Entry e, float y)
        {
            float w = ColW - 10f;
            bool done = ItemStatuses.Bucket(e.Status) == StatusBucket.Done;
            var c = UiTheme.Status(e.Status);
            var card = UiKit.Obj(_content, "Defi", TL, TL, V(0f, y), new Vector2(w, RowH));
            var bg = UiKit.Box(card, "Fond", UiTheme.CardIdle, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            UiKit.Box(card, "Barre d'etat", c, TL, TL, Vector2.zero, new Vector2(UiTheme.AccentBar, RowH)).raycastTarget = false;
            Widgets.Icon(card, UiTheme.StatusIcon(e.Status), c, TL, TL, new Vector2(UiTheme.Space.Default, -UiTheme.Space.Default), new Vector2(24f, 24f));
            float textX = 56f, textW = w - textX - (done ? UiTheme.Space.Default : 72f);
            var t = Widgets.Text(card, "Titre", e.Label, TextSize.Body, TL, TL, new Vector2(textX, -UiTheme.Space.Tight), new Vector2(textW, 24f),
                                 TextAlignmentOptions.MidlineLeft, done ? UiTheme.TextSecondary : UiTheme.TextPrimary);
            UiKit.Shrinkable(t, 0.8f);
            var s = Widgets.Text(card, "Etat", e.Line, TextSize.Caption, TL, TL, new Vector2(textX, -32f), new Vector2(textW, 24f),
                                 TextAlignmentOptions.MidlineLeft, c);
            UiKit.Shrinkable(s, 0.8f);
            float h = RowH;
            if (!done)
            {
                // Récompense en haut à droite (la carte est haute : la consigne est dessous).
                Widgets.Icon(card, IconKind.Coin, UiTheme.Accent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-UiTheme.Space.Default, -UiTheme.Space.Default),
                             new Vector2(16f, 16f));
                UiKit.Label(card, "Recompense", e.Coins.ToString(), UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.MidlineRight,
                            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -UiTheme.Space.Tight), new Vector2(40f, 32f));
                var brief = Widgets.Paragraph(card, "Consigne", TextSize.Caption, TL, TL, new Vector2(textX, -(RowH + UiTheme.Space.Tight)),
                                              w - textX - UiTheme.Space.Default, UiTheme.TextSecondary);
                UiKit.SetText(brief, e.Brief);
                brief.ForceMeshUpdate();
                float bh = Mathf.Ceil(brief.preferredHeight / 8f) * 8f;
                brief.rectTransform.sizeDelta = new Vector2(w - textX - UiTheme.Space.Default, bh);
                h = RowH + UiTheme.Space.Tight + bh + UiTheme.Space.Default;
            }
            card.sizeDelta = new Vector2(w, h);
            ((RectTransform)card.Find("Barre d'etat")).sizeDelta = new Vector2(UiTheme.AccentBar, h);
            _rows.Add(card.gameObject);
            return y + h + UiTheme.Space.Tight;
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
                                                       : s == Section.Missions ? item is MissionDef || item is QuestEntry || item is DailyItem
                                                       : s == Section.Stages ? item is StageExercise : item is CompetitionDef;

        bool InSection(object item) => InSection(item, _section);

        /// <summary>Ligne choisie en arrivant dans une section : la première dans l'ordre de lecture (à faire d'abord).</summary>
        object FirstOfSection(List<GroupSpec> groups, MissionProgress progress, List<LessonDef> lessons)
        {
            if (_section == Section.School) return FirstUnlocked(progress, lessons);
            foreach (var g in groups)
            {
                if (g.Info) continue;
                var st = new List<ItemStatus>();
                foreach (var e in g.Entries) st.Add(e.Status);
                foreach (int i in ItemStatuses.ReadingOrder(st)) if (g.Entries[i].Item != null) return g.Entries[i].Item;
            }
            return FirstOfSection(progress, lessons);
        }

        object FirstOfSection(MissionProgress progress, List<LessonDef> lessons)
        {
            if (_section == Section.School) return FirstUnlocked(progress, lessons);
            if (_section == Section.Missions) { var all = MissionCatalog.All(); return all.Count > 0 ? (object)all[0] : null; }
            if (_section == Section.Stages)
            {
                // Premier niveau ouvert et à faire, sinon le premier niveau.
                var sp = _owner.Missions.StageProgress;
                var levels = StageCatalog.All();
                foreach (var lv in levels) if (sp.Unlocked(lv) && !sp.Passed(lv.Id)) return lv;
                return levels.Count > 0 ? (object)levels[0] : null;
            }
            var comps = CompetitionCatalog.All();
            return comps.Count > 0 ? (object)comps[0] : null;
        }

        /// <summary>Défi du jour affiché : l'objet est gardé tant que la date ne change pas (la ligne choisie se retrouve d'une
        /// reconstruction à l'autre).</summary>
        sealed class DailyItem
        {
            public string Date = "";
            public MissionDef Def;
        }

        DailyItem _dailyItem;

        DailyItem Daily()
        {
            string today = DailyChallenges.DateKey(DateTime.Today);
            if (_dailyItem == null || _dailyItem.Date != today) _dailyItem = new DailyItem { Date = today, Def = DailyChallenges.DefFor(today) };
            return _dailyItem;
        }

        bool IsListed(object item)
        {
            if (item is DailyItem di) return di == Daily();
            if (item is MissionDef m) return MissionCatalog.Find(m.Id) != null;
            if (item is CompetitionDef c) return CompetitionCatalog.Find(c.Id) != null;
            if (item is LessonDef d) return LessonCatalog.All().Exists(l => l.Id == d.Id);
            if (item is StageExercise s) return StageCatalog.Find(s.Id) != null;
            if (item is QuestEntry) return true;
            return false;
        }

        static object FirstUnlocked(MissionProgress progress, List<LessonDef> lessons)
        {
            foreach (var d in lessons) if (progress.LessonUnlocked(d, lessons) && !progress.LessonPassed(d.Id)) return d;
            return lessons.Count > 0 ? (object)lessons[0] : null;
        }

        /// <summary>Titre d'un niveau du parcours de pilotage (v30), clé du kit d'école.</summary>
        static string TierKey(string tier) => LessonCatalog.TierTitleKey(tier);   // V33-LECONS : parcours acro, speedfly, compléments

        /// <summary>Réserve `reserve` px à droite d'une carte : le titre et le sous-titre s'arrêtent avant l'élément de droite.</summary>
        static void NarrowCard(RectTransform rt, float reserve)
        {
            foreach (var n in new[] { "Titre", "Sous-titre" })
            {
                var c = rt.Find(n);
                if (c == null) continue;
                var r = (RectTransform)c;
                r.sizeDelta = new Vector2(r.sizeDelta.x - reserve, r.sizeDelta.y);
            }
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
            // V33-LISIBILITE : la consigne suit le titre (8 px dessous) au lieu d'une position fixe (trou sous un titre d'une ligne).
            float nh = Mathf.Max(Measure(_name), 24f);
            Put(_name, 0f, 0f, FW, nh);
            float briefY = Mathf.Ceil((nh + UiTheme.Space.Tight) / 8f) * 8f;
            float bh = Mathf.Max(Measure(_brief), 18f);
            Put(_brief, 0f, briefY, FW, bh);
            float y = briefY + bh + UiTheme.Space.Default;
            // v22 : en compétition, Départ, niveau des IA et l'information passent juste sous la consigne (visibles sans
            // défiler) ; les faits suivent. Ailleurs, l'ordre reste : faits, départ, information, niveau.
            // v25 : missions comme compétitions : « Commencer » juste sous la consigne (plus caché sous les faits à 150 %).
            // v25.5 : pendant une leçon, « Recommencer la leçon » passe lui aussi sous la consigne (sinon il tombait sous les faits).
            bool top = (_selected is CompetitionDef || _selected is MissionDef || _selected is DailyItem || _restart.gameObject.activeSelf) && !_diplomas;
            if (top) y = PlaceCommands(y);
            y = PlaceFacts(y);
            if (!top) y = PlaceCommands(y);
            // Fiche défilante (v20, zéro défaut à 125-150 %) : la zone suit la hauteur réelle.
            if (_fiche != null) UiKit.Resize(_fiche, new Vector2(FicheW, Mathf.Max(y + 6f, FicheH)));
        }

        /// <summary>Faits de la fiche, un par ligne, sans trou ; renvoie la position après le dernier.</summary>
        float PlaceFacts(float y)
        {
            foreach (var f in _facts)
            {
                float h = Measure(f);
                Put(f, 0f, y, FW, h);
                if (h > 0f) y += h + 4f;
            }
            return y + 8f;
        }

        /// <summary>Départ et arrêt, puis l'information, puis le niveau des IA et « Mes brevets » ; renvoie le bas de la ligne.</summary>
        float PlaceCommands(float y)
        {
            // V33-LISIBILITE : Commencer et Arrêter tiennent dans la fiche (le libellé d'Arrêter était coupé).
            bool stopOn = _stop.gameObject.activeSelf;
            Put(_start, 0f, y, stopOn ? 176f : FW, 40f);
            Put(_stop, 184f, y, FW - 184f, 40f);
            y += 48f;
            float ih = Measure(_info);
            Put(_info, 0f, y, FW, ih);
            if (ih > 0f) y += ih + 8f;
            if (_restart.gameObject.activeSelf)
            {
                Put(_restart, 0f, y, FW, 34f);
                y += 42f;
            }
            if (_gear.gameObject.activeSelf)
            {
                Put(_gear, 0f, y, FW, 34f);   // v30 : équipement conseillé (stage speedfly)
                y += 42f;
            }
            // v25 : en compétition, « Niveau des IA » a toute la largeur de la colonne (à 150 % il tombait à 11 px) ;
            // « Mes brevets » passe dessous. Ailleurs, « Mes brevets » reste à droite, sur la ligne.
            if (_selected is CompetitionDef)
            {
                Put(_levelBtn, 0f, y, FW, 34f);
                y += 42f;
            }
            // Kit (lot 8) : « Mes brevets » a sa propre ligne pleine largeur (il ne flottait plus à droite des commandes).
            Put(_diplomaBtn, 0f, y, FW, 34f);
            return y + 34f;
        }

        /// <summary>Hauteur réelle d'un texte de la fiche (0 s'il est vide). v24 : le cadre est d'abord agrandi, sinon
        /// l'ajustement automatique réduit le texte à la hauteur d'origine (40 px) : à 150 % il devenait minuscule.</summary>
        static float Measure(TMP_Text t)
        {
            if (t.text.Length == 0) return 0f;
            var rt = (RectTransform)t.transform;
            rt.sizeDelta = new Vector2(FW, 400f);   // mesuré à la largeur de la fiche
            t.ForceMeshUpdate();
            return Mathf.Max(t.preferredHeight, 18f);
        }

        /// <summary>Zone à défilement de la fiche (colonne de droite) : à 100 % elle tient sans défilement ; à 125-150 % le
        /// texte s'allonge et la fiche défile au lieu de sortir de la page (v20).</summary>
        RectTransform DetailView(RectTransform page)
        {
            var viewport = UiKit.Obj(page, "Zone fiche", TL, TL, V(Col2, FicheTop), new Vector2(FicheW, FicheH));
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
            sr.verticalScrollbar = UiKit.VScrollbar(page, "Defilement fiche", TL, TL, V(Col2 + FicheW + 8f, FicheTop), new Vector2(6f, FicheH));
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return _fiche;
        }

        /// <summary>Position d'un élément de la fiche, en coordonnées de la colonne de droite (x relatif à Col2).</summary>
        static void Put(Component c, float x, float y, float w, float h)
        {
            var rt = (RectTransform)c.transform;
            UiKit.Move(rt, V(x, y));
            UiKit.Resize(rt, new Vector2(w, h));
        }

        /// <summary>« Mes diplômes » : les trois diplômes, obtenus (avec la date) ou à obtenir (la leçon qui les délivre).
        /// Même écran que chez le moniteur (MissionText.DiplomaLines). Pas de départ dans cette vue.</summary>
        void ShowDiplomas(MissionProgress progress)
        {
            UiKit.SetText(_name, Loc.Get("SCH_BTN_DIPLOMAS"));
            UiKit.SetText(_brief, Loc.Get("SCH_DIPLOMAS_HINT"));
            var lines = MissionText.DiplomaLines(progress);
            lines.Add(MissionText.DailyBadgeLine(progress));   // MS5 : le badge cosmétique « Défi du jour » (profil du pilote)
            for (int i = 0; i < FactCount; i++) UiKit.SetText(_facts[i], i < lines.Count ? lines[i] : "");
            _restart.gameObject.SetActive(false);
            LayoutFiche();
            _start.gameObject.SetActive(false);   // v24 : « Mes brevets » n'a rien à commencer (plus de « Commencer » grisé)
            UiKit.SetInteractable(_start, false);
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
            else if (_selected is StageExercise se) lines = StageFacts(se, _owner.Missions.StageProgress);   // v30
            else if (_selected is CompetitionDef cd) lines = CompetitionFacts(cd);
            else if (_selected is QuestEntry qe) lines = QuestFacts(qe);   // V33-LISIBILITE : quêtes des personnages
            else if (_selected is DailyItem dq) lines = DailyFacts(dq, progress);
            else { UiKit.SetText(_name, ""); UiKit.SetText(_brief, ""); }
            for (int i = 0; i < FactCount; i++) UiKit.SetText(_facts[i], i < lines.Count ? lines[i] : "");

            bool onFoot = _owner.CurrentMode == ValleyBootstrap.PlayMode.Hike;
            bool open = _selected != null && Unlocked(_selected, progress, lessons);
            // Compétition : sans inscription, « Commencer » reste grisé (v17) ; v18 : une organisatrice déjà rencontrée
            // permet de s'inscrire ici même (le bouton devient « S'inscrire »).
            bool needsReg = _selected is CompetitionDef cq && !_owner.Competitions.Progress.Registered(cq.Id);
            bool renew = Renewable(_selected);
            bool canStart = open && onFoot && !needsReg;
            _start.gameObject.SetActive(!(_selected is QuestEntry));   // une quête se prend auprès du personnage
            UiKit.SetInteractable(_start, canStart || renew);
            UiKit.SetText(_startLabel, renew ? Loc.F("CP_RENEW_BTN", CompetitionProgress.MaxTries) : Loc.Get("MS_START"));
            _startLabel.color = canStart || renew ? UiTheme.Ink : UiKit.Muted;   // bouton principal : or, texte encre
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
            else if (!open) info = _selected is StageExercise sl ? StageLockText(sl)   // v30 : le niveau précédent
                                 : _selected is LessonDef ld ? LockText(ld, progress, lessons)
                                 : _selected is CompetitionDef cl ? CompetitionLicence(cl.Licence)   // v22 : le brevet de cette compétition
                                 : Loc.F("MS_LOCKED_LICENCE", Loc.Get(MissionText.LicenceKey(LicenceOf(_selected))));
            else if (renew) info = Loc.F("CP_RENEW_HINT", CompetitionProgress.MaxTries);
            else if (needsReg) info = Loc.Get("CP_NEED_REG");
            else info = _owner.Competitions.Active ? Loc.F("MS_CURRENT", _owner.Competitions.Title)
                      : _owner.Missions.Active ? Loc.F("MS_CURRENT", _owner.Missions.Title) : TriesLeft(_selected);
            if (_selected is QuestEntry qi) info = Loc.F("V33L_Q_HOWTO", HikeFlyGame.NpcName(qi.Npc));
            UiKit.SetText(_info, info);
            ShowGear(_selected as StageExercise, onFoot);   // v30 : équipement conseillé (avant la mise en page)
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
            var advice = LessonAdvice.Of(d, lessons);
            var lines = new List<string>
            {
                Loc.F("MS_FACT_LAUNCH", LessonInfo.PlaceOf(d, site)),   // L5 : la boutique pour « Choisir sa voile »
                d.AtShop ? Loc.Get("V34L5_FACT_ONFOOT") : Loc.F("MS_FACT_WEATHER", WeatherName(d.Preset)),
                // Chantier 1b (prévisualisation, décision client) : TOUS les objectifs avant de commencer, cochés si la leçon est réussie.
                LessonInfo.ObjectivesBlock(d, _owner.Region, progress.LessonPassed(d.Id)),
                Loc.Get("MS_FACT_MONITOR"),
            };
            string wing = LessonInfo.WingLine(advice.WingKey, advice.WingLent);   // L1 : voile conseillée (ou prêtée), taille selon le poids
            if (wing != "") lines.Add(wing);
            if (advice.LicenceRequired != "") lines.Add(Loc.F("MS_LOCKED_LICENCE", Loc.Get(MissionText.LicenceKey(advice.LicenceRequired))));
            if (d.Licence != "") lines.Add(Loc.F("MS_FACT_LICENCE", Loc.Get(MissionText.LicenceKey(d.Licence))));
            lines.AddRange(LessonInfo.UnlockLines(advice));   // L1 : missions et compétitions ouvertes par le brevet
            float minAgl = LessonHeights.RequiredFor(LessonCatalog.BuildFor(d, _owner.Region));          // retours de vol 10/12, § 5 : hauteur requise
            if (minAgl > 0f) lines.Add(Loc.F("MS_FACT_MIN_HEIGHT", Mathf.RoundToInt(minAgl)));
            if (LessonCatalog.LendsRescue(d)) lines.Add(Loc.Get("V33N2_FACT_RESCUE"));          // V33-LECONS
            lines.AddRange(LessonInfo.FigureLines(d));   // chantier 9 : physique mesurée et erreurs classiques de la figure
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
            lines.Add(StepsBlock(m, region, progress.MissionDone(m.Id)));   // MS5 : jalons guidés, visibles avant de partir
            lines.Add(Loc.F("MS_FACT_REWARD", ChMickair.Sim.TextFormat.Coins(m.RewardCoins, Loc.Get)));
            lines.Add(Loc.Get("MS_FACT_ONCE"));   // v19 : une seule fois
            lines.Add(Loc.Get("V33N3_FACT_NOFREE"));   // MS3 : pas de double paiement (le vol libre ne paie rien pendant la mission)
            string wing = LessonInfo.WingLine(LessonAdvice.WingOfMission(m.Id), false);   // MS1 : voile conseillée
            if (wing != "") lines.Add(wing);
            double best = progress.Best(m.Id);
            lines.Add(double.IsNaN(best) ? Loc.Get("MS_NO_BEST") : Loc.F("MS_FACT_BEST", BestText(m, best)));
            if (progress.Tries(m.Id) > 0) lines.Add(Loc.F("MS_FACT_TRIES", progress.Tries(m.Id)));
            return lines;
        }

        /// <summary>« Jalons guidés (3, facultatifs) : » puis une ligne par jalon (cochée si `done`) : les mêmes textes que ceux du vol
        /// (MissionSteps, LessonPreview.ObjectiveText). Vide si la mission n'a pas de jalon.</summary>
        static string StepsBlock(MissionDef m, RegionData region, bool done)
        {
            var steps = MissionSteps.For(m, MissionCatalog.Build(m, region), region);
            if (steps.Count == 0) return "";
            var sb = new System.Text.StringBuilder(Loc.F("MS_FACT_MSTEPS", steps.Count));
            foreach (var line in MissionSteps.Objectives(steps, Loc.Get)) sb.Append('\n').Append(done ? "[x] " : "[ ] ").Append(line);
            return sb.ToString();
        }

        /// <summary>Fiche du défi du jour : date, parcours, météo, récompense (pièces et badge), série, badge, jalons, règle d'une
        /// récompense par jour.</summary>
        List<string> DailyFacts(DailyItem di, MissionProgress progress)
        {
            var m = di.Def;
            var region = _owner.Region;
            var daily = progress.Daily;
            UiKit.SetText(_name, MissionText.F("DAILY_NAME", Loc.Get(m.NameKey)));
            UiKit.SetText(_brief, Loc.Get(m.BriefKey));
            var launch = region.Poi(m.Launch);
            bool done = daily.DoneOn(di.Date);
            int streak = daily.StreakAt(di.Date);
            var lines = new List<string>
            {
                Loc.F("DAILY_DATE_LINE", MissionMenuDate(di.Date)),
                Loc.F("MS_FACT_LAUNCH", launch != null ? Loc.PlaceName(launch.Id, launch.Name) : m.Launch),
                Loc.F("MS_FACT_TARGET", Target(m, region)),
                Loc.F("MS_FACT_WEATHER", WeatherName(m.Preset)),
                StepsBlock(m, region, done),
                Loc.F("DAILY_FACT_REWARD", ChMickair.Sim.TextFormat.Coins(m.RewardCoins, Loc.Get)),
                Loc.Get(done ? "DAILY_FACT_DONE_TODAY" : "DAILY_FACT_ONCE"),
                Loc.F("DAILY_FACT_STREAK", streak, daily.BestStreak),
                Loc.F("DAILY_FACT_BADGE", daily.BadgeTier == DailyBadge.None ? Loc.Get(DailyBadge.NameKey(DailyBadge.None)) : Loc.Get(DailyBadge.NameKey(daily.BadgeTier))),
                Loc.Get("DAILY_FACT_NOLICENCE"),
                Loc.Get("V33N3_FACT_NOFREE"),   // pas de double paiement : le vol libre ne paie rien pendant le défi
            };
            if (m.BaseId != "")
            {
                string wing = LessonInfo.WingLine(LessonAdvice.WingOfMission(m.BaseId), false);
                if (wing != "") lines.Add(wing);
            }
            return lines;
        }

        static string MissionMenuDate(string iso) => MissionText.DateText(iso);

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
                case MissionKind.Duration:
                    return MissionText.F("MS_SCORE_DURATION", m.TargetM / 60f);
                case MissionKind.HikeFly:
                {
                    var goal = new List<string>();
                    foreach (var id in m.GatePois) { var p = region.Poi(id); goal.Add(p != null ? Loc.PlaceName(p.Id, p.Name) : id); }
                    var walk = region.Poi(m.WalkFrom);
                    return (walk != null ? Loc.PlaceName(walk.Id, walk.Name) : m.WalkFrom) + " → " + (region.Poi(m.Launch) is var lp && lp != null ? Loc.PlaceName(lp.Id, lp.Name) : m.Launch) + " → " + string.Join(" → ", goal);
                }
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
                case MissionKind.Duration: return MissionText.F("MS_UNIT_S", (float)best);
                case MissionKind.HikeFly: return MissionText.F("MS_UNIT_S", (float)best);
                default: return MissionText.F("MS_UNIT_M", Mathf.RoundToInt((float)best));
            }
        }

        static string WeatherName(string presetId)
        {
            var p = WeatherPreset.ById(presetId);
            return p != null ? Loc.Get(p.NameKey) : presetId;
        }

        /// <summary>Fiche d'une quête de personnage (V33-LISIBILITE) : nom, à qui parler, état, récompense.</summary>
        List<string> QuestFacts(QuestEntry q)
        {
            UiKit.SetText(_name, Loc.Get(q.NameKey));
            UiKit.SetText(_brief, Loc.Get(q.NameKey + "_BRIEF"));
            var st = QuestLog.StatusOf(q, PlayerInventory.Shared);
            var lines = new List<string>
            {
                Loc.F("V33L_Q_WHO", HikeFlyGame.NpcName(q.Npc)),
                Loc.F("V33L_STATE_LINE", UiTheme.StatusLabel(st)),
            };
            if (q.Coins > 0) lines.Add(Loc.F("MS_FACT_REWARD", ChMickair.Sim.TextFormat.Coins(q.Coins, Loc.Get)));
            return lines;
        }

        static bool Unlocked(object item, MissionProgress progress, List<LessonDef> lessons)
        {
            if (item is QuestEntry q) return QuestLog.StatusOf(q, PlayerInventory.Shared) != ItemStatus.Locked;
            if (item is LessonDef d) return progress.LessonUnlocked(d, lessons);
            if (item is StageExercise se) return new StageProgress(PlayerInventory.Shared.Flags).Unlocked(se);   // v30
            if (item is MissionDef m) return progress.MissionUnlocked(m);
            if (item is DailyItem) return true;   // aucun brevet exigé : météo et départ imposés, faisabilité prouvée par modèle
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
            else if (_selected is DailyItem dq) MissionRequested?.Invoke(dq.Def);
            else if (_selected is LessonDef d) LessonRequested?.Invoke(d);
            else if (_selected is StageExercise st) ExerciseRequested?.Invoke(st);   // v30 : un niveau se lance à pied, sur place
            else if (_selected is CompetitionDef c && Renewable(c)) { _owner.Competitions.Enlist(c); Refresh(); }
            else if (_selected is CompetitionDef c2) CompetitionRequested?.Invoke(c2, _level);
        }

        // ------------------------------------------------------------------ stages (v30)

        /// <summary>Fiche d'un niveau de stage : nom et consigne (dans _name et _brief), lieu, météo, niveaux réussis, pièces ;
        /// puis le secours prêté (SIV) ou l'équipement conseillé (speedfly) ; réussi ou verrouillé.</summary>
        List<string> StageFacts(StageExercise se, StageProgress sp)
        {
            UiKit.SetText(_name, Loc.Get(se.NameKey));
            UiKit.SetText(_brief, Loc.Get(se.BriefKey));
            var site = StageCatalog.SiteOf(se, _owner.Region);
            var lines = new List<string>
            {
                Loc.F("MS_FACT_LAUNCH", site != null ? Loc.PlaceName(site.Id, site.Name) : se.StageId),
                Loc.F("MS_FACT_WEATHER", WeatherName(se.Preset)),
                Loc.F("ST_FACT_LEVELS", sp.PassedIn(se.StageId, StageCatalog.All()), LevelCount(se.StageId)),
                Loc.F("MS_FACT_LESSON_COINS", se.RewardCoins),
            };
            float stageAgl = LessonHeights.RequiredFor(StageCatalog.Build(se, StageCatalog.LandingOf(se, _owner.Region), StageCatalog.PointsOf(se, _owner.Region), site));
            if (stageAgl > 0f) lines.Add(Loc.F("MS_FACT_MIN_HEIGHT", Mathf.RoundToInt(stageAgl)));
            if (se.NeedsRescue) lines.Add(Loc.Get("ST_FACT_RESCUE"));
            if (se.StageId == StageIds.Speedfly) lines.Add(Loc.F("ST_FACT_GEAR", GearSummary()));
            if (sp.Passed(se.Id)) lines.Add(Loc.Get("MS_STATUS_DONE"));
            else if (!sp.Unlocked(se)) lines.Add(StageLockText(se));
            return lines;
        }

        /// <summary>Niveau verrouillé : le niveau précédent du même stage, à réussir d'abord.</summary>
        static string StageLockText(StageExercise se)
        {
            var prev = StageCatalog.Previous(se);
            return prev == null ? "" : Loc.F("ST_LOCKED", Loc.Get(prev.NameKey));
        }

        static int LevelCount(string stageId)
        {
            int n = 0;
            foreach (var e in StageCatalog.All()) if (e.StageId == stageId) n++;
            return n;
        }

        /// <summary>Article possédé pour un conseil (le modèle conseillé d'abord, puis son repli) ; « » si aucun.</summary>
        static string OwnedArticle(Inventory inv, StageGearAdvice g)
        {
            foreach (var model in new[] { g.Model, g.AltModel })
            {
                if (string.IsNullOrEmpty(model)) continue;
                foreach (var a in ShopCatalog.All) if (a.ModelKey == model && inv.Owns(a.Id)) return a.Id;
            }
            return "";
        }

        /// <summary>Un article du modèle (pour le nommer quand on ne le possède pas) ; « » si le modèle n'existe pas.</summary>
        static string ArticleOf(string model)
        {
            foreach (var a in ShopCatalog.All) if (a.ModelKey == model) return a.Id;
            return "";
        }

        /// <summary>Équipement conseillé, en clair : chaque article, « en ta possession » ou « à acquérir ».</summary>
        static string GearSummary()
        {
            var inv = PlayerInventory.Shared;
            var parts = new List<string>();
            foreach (var g in StageGear.Speedfly)
            {
                string owned = OwnedArticle(inv, g);
                string pick = owned != "" ? owned : ArticleOf(g.Model);
                string name = pick != "" ? Loc.Get(ShopCatalog.Get(pick).NameKey) : g.Model;
                parts.Add(Loc.F("ST_GEAR_ITEM", name, Loc.Get(owned != "" ? "ST_GEAR_HAVE" : "ST_GEAR_NEED")));
            }
            return string.Join(", ", parts);
        }

        /// <summary>Vrai s'il reste un article conseillé possédé à porter.</summary>
        static bool GearToWear(Inventory inv)
        {
            foreach (var g in StageGear.Speedfly)
            {
                string a = OwnedArticle(inv, g);
                if (a != "" && inv.Worn(ShopCatalog.SlotOf(a)) != a) return true;
            }
            return false;
        }

        /// <summary>Bouton « Équiper la recommandation » : seulement sur le stage speedfly, quand un article possédé reste à porter.
        /// À pied seulement (on n'équipe qu'à pied).</summary>
        void ShowGear(StageExercise se, bool onFoot)
        {
            bool show = se != null && se.StageId == StageIds.Speedfly && GearToWear(PlayerInventory.Shared);
            _gear.gameObject.SetActive(show);
            if (!show) return;
            UiKit.SetInteractable(_gear, onFoot);
            UiKit.SetText(_gearLabel, Loc.Get("ST_GEAR_EQUIP"));
            UiKit.Link(_gear, _start, _levelBtn, null, _diplomaBtn);
        }

        /// <summary>« Équiper la recommandation » : porte chaque article conseillé possédé. La voile ne change qu'à pied, voile rangée.</summary>
        void EquipAdvice()
        {
            var inv = PlayerInventory.Shared;
            string msg;
            if (_owner.CurrentMode != ValleyBootstrap.PlayMode.Hike) msg = Loc.Get("MS_NEED_FOOT");
            else
            {
                int done = 0;
                bool packFirst = false;
                foreach (var g in StageGear.Speedfly)
                {
                    string a = OwnedArticle(inv, g);
                    if (a == "" || inv.Worn(ShopCatalog.SlotOf(a)) == a) continue;
                    var r = GearLoadout.Equip(inv, a, _owner.CanChangeWing);
                    if (r == EquipResult.Ok) done++;
                    else if (r == EquipResult.WingNotPacked) packFirst = true;
                }
                if (done > 0) { _owner.ApplyEquipment(inv); PlayerInventory.Save(); }
                msg = packFirst ? Loc.Get("GEAR_PACK_FIRST") : done > 0 ? Loc.Get("ST_GEAR_DONE") : Loc.Get("ST_GEAR_ALREADY");
            }
            ShowDetails();
            UiKit.SetText(_info, msg);
        }

        static Vector2 V(float x, float y) => new Vector2(x, -y);
    }
}
