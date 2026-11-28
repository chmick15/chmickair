using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChMickair.Game.Audio;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Menu principal (Échap), mêmes onglets et contenus que game/src/ui/main_menu.gd :
//   Aller à…    — lieux où l'on est déposé à pied (villages, décollages, sommets, atterrissages), secrets cachés tant qu'ils ne sont pas découverts ;
//   Missions    — l'école (leçons dans l'ordre) et les missions de la vallée, avec leur état et le départ (MissionsMenu, jalon 6) ;
//   Équipement  — ce qu'on POSSÈDE par catégorie (voile, veste, casque, gants, accessoires de vol), un clic équipe ;
//                 aperçu 3D du pilote équipé à gauche (GearPreview : glisser pour tourner, molette pour zoomer) ;
//   Météo       — préréglage, heure du vol, météo qui évolue, nouveau tirage, et le BULLETIN affiché en direct ;
//   Pilotage    — aides au vol (mode accessible, incidents), volume du vario, commandes à pied et en vol ;
//   Réglages    — vitesse de marche, fatigue, charge du sac, sensibilité, qualité, unité du vent, langue, mode test.
// En-tête : titre à gauche ; à droite Bulletin, Reprendre (action principale, en cours de partie) puis Quitter le jeu,
// séparé, qui demande confirmation (Oui / Non) et devient rouge au survol et au focus clavier.
// Grille commune aux cinq onglets : deux colonnes de 400 px (gauche x = 0, droite x = 428), titres dorés à y = 0.
// Présentation : fond en vignette, panneau arrondi, onglets soulignés, réglages en cartes, fondu de 0,15 s.
// Clavier et manette : les flèches parcourent les éléments (les onglets suivent le focus), Entrée valide, Échap ferme.
namespace ChMickair.Game.UI
{
    public sealed class MainMenu
    {
        public enum Tab { Sites, Missions, Gear, Weather, Flight, Settings }
        const int TabCount = 6;

        const float PanelW = 900f, PanelH = 620f;
        const float Pad = 36f;                       // marge intérieure du panneau
        const float ContentY = 184f, ContentW = 828f, ContentH = 362f;
        const float SitesViewH = 268f;               // hauteur de la liste « Partir » (sous le but du jeu et l'indice, v19)
        const float ColW = 400f, Col2 = 428f;        // deux colonnes (même grille dans tous les onglets)
        const float FullW = ContentW - 16f;          // v20 : une colonne (au-delà de 100 %), barre de défilement à droite
        /// <summary>Au-delà de 100 % (v20) : Réglages et Pilotage passent en une colonne dans une zone défilante.</summary>
        static bool Stacked => GameSettings.TextScale > 1.001f;
        float _cw = ColW;                            // largeur des cartes de commandes (Pilotage)
        static readonly Vector3 StageOrigin = new Vector3(600f, -4000f, 0f);   // aperçu 3D du menu, hors de la vallée
        const int StageW = 512, StageH = 384;        // RenderTexture de l'aperçu (proportion du cadre 400 × 300, v19)
        static readonly Color Good = new Color(0.6f, 1f, 0.7f, 1f);
        static readonly Color Warn = new Color(1f, 0.75f, 0.45f, 1f);
        const float FadeTime = 0.15f;
        static readonly Vector2 TL = UiKit.TopLeft;
        static readonly Color Head = new Color(1f, 0.9f, 0.62f, 1f);
        static readonly Color TabActive = new Color(0.3f, 0.42f, 0.37f, 1f);
        static readonly Color TabActiveHigh = new Color(0.36f, 0.5f, 0.44f, 1f);
        static readonly Color PanelBase = new Color(0.055f, 0.075f, 0.1f, 1f);
        static readonly Color FootText = new Color(1f, 1f, 1f, 0.8f);   // pied de menu : contraste suffisant (lot 7)

        public event Action<Poi> SiteChosen;
        public event Action Resumed;
        public event Action BulletinRequested;
        public event Action QuitRequested;
        /// <summary>« Retour au titre » (v20) : sauvegarde, puis écran titre.</summary>
        public event Action TitleRequested;
        public event Action VarioTestRequested;
        public event Action TestCoinsRequested;
        /// <summary>Reprise (v19) : « Reprendre où tu étais » (première ligne de « Aller à… »).</summary>
        public event Action ResumeRequested;

        /// <summary>Outils de test (mode test : +50 pièces, carte des thermiques) : éditeur Unity ou build de développement seulement.
        /// Un build joueur n'a ni le bouton ni la commande (HikeFlyGame vérifie la même condition).</summary>
        public static bool TestToolsEnabled => Debug.isDebugBuild || Application.isEditor;

        readonly ValleyBootstrap _owner;
        readonly Func<Poi, bool> _discovered;
        RectTransform _root, _panel;
        CanvasGroup _group;
        float _fade = 1f;
        readonly RectTransform[] _pages = new RectTransform[TabCount];
        readonly Button[] _tabButtons = new Button[TabCount];
        readonly TextMeshProUGUI[] _tabLabels = new TextMeshProUGUI[TabCount];
        readonly Image[] _tabBars = new Image[TabCount];
        readonly Selectable[] _firstOf = new Selectable[TabCount];
        // Textes statiques : relus à chaque changement de langue.
        readonly List<(TextMeshProUGUI Text, string Key)> _texts = new List<(TextMeshProUGUI Text, string Key)>();
        TextMeshProUGUI _subtitle, _footer, _sitesHint, _bulletinText, _varioValue, _sensValue, _fovValue, _masterValue, _ambienceValue, _gameMusicValue;
        Button _resume, _bulletin, _quit, _newDay, _testCoins, _varioTest;
        UiKit.Check _accessible, _incidents, _fatigue, _wxDynamic, _ips;
        /// <summary>v22 : mini-carte à pied (on/off, nord en haut) et nom du pilote (Réglages).</summary>
        UiKit.Check _miniMap, _miniNorth, _gameMusic;   // _gameMusic : musique d'accompagnement en vol (v25)
        TMP_InputField _pilotName;
        // Code secret (v23) : carte de Réglages sous le nom du pilote (« bicicleta » débloque le vélo).
        TMP_InputField _secretField;
        Button _secretOk;
        TextMeshProUGUI _secretStatus;
        UiKit.Slider01 _vario, _sens, _fov, _master, _ambience, _gameMusicVol;
        UiKit.Picker _preset, _hour, _speed, _lang, _quality, _bag, _windUnit, _hud, _pilotKg;
        RectTransform _sitesContent, _bulletinContent;
        RectTransform _sitesViewport, _sitesFade;   // v25 : la liste remonte quand la ligne « Reprendre » est masquée
        ScrollRect _sitesScroll;
        Scrollbar _sitesBar, _bulletinBar;
        Selectable _firstSite;
        /// <summary>Lieux de « Aller à… » dans l'ordre de la liste (groupe après groupe) : chaîne ↑/↓ (v25).</summary>
        readonly List<Button> _siteButtons = new List<Button>();
        bool _sitesOnFoot = true;
        Tab _tab = Tab.Weather;
        bool _open, _canResume;
        bool _padNav;                                // manette branchée : le pied affiche A / B
        // Pilotage (lot 7) : tableau des commandes par contexte, dans une zone à défilement.
        RectTransform _controlsContent;
        readonly List<ControlBlock> _controls = new List<ControlBlock>();
        struct ControlBlock { public Image Bg; public TextMeshProUGUI Title, Body; }
        float _bulletinTimer;
        readonly List<UnityEngine.Object> _sitesWidgets = new List<UnityEngine.Object>();
        // En-tête : tailles des boutons (placement dans LayoutHeader).
        // v20 : Bulletin élargi (« Bulletin météo (Select + →) » ne déborde plus du bouton).
        const float QuitW = 150f, ResumeW = 150f, BulletinW = 250f, HeaderY = 26f, HeaderH = 40f;   // v19 : en-tête sans chevauchement du titre
        // Confirmation « Quitter le jeu ? » : dialogue sur le panneau ; le corps du menu est figé pendant qu'il est ouvert.
        const float ConfirmW = 460f, ConfirmH = 230f;
        RectTransform _confirm;
        CanvasGroup _panelGroup;
        Button _confirmNo, _confirmYes;
        TextMeshProUGUI _confirmQuestion, _confirmWarn;
        bool _confirmForTitle;   // v20 : la confirmation en cours concerne « Retour au titre » (et non « Quitter »)
        Image _quitDivider;
        // Premier lancement (v18, lot A) : carte d'accueil sur « Aller à… » ; disparaît au premier clic (session).
        RectTransform _welcome;
        Button _welcomeGo;
        bool _welcomeOpen = true;
        // Glossaire (v18, lot A) : liste des mots du vol, par-dessus le menu (bouton « Glossaire » du pied).
        const float GlossW = 700f, GlossH = 500f;
        Button _glossBtn, _titleBtn;
        const float TitleBtnW = 200f;
        RectTransform _glossary, _glossContent;
        TextMeshProUGUI _glossText;
        ScrollRect _glossScroll;
        Scrollbar _glossBar;
        Button _glossClose;
        // Sauvegarde (v19) : carte dans Réglages, dialogue « Sauvegarde et progression », confirmation (Non par défaut).
        const float SaveW = 700f, SaveH = 500f, AskW = 660f, AskH = 220f;
        const float ResumeRowH = 48f;                // ligne « Reprendre où tu étais » au-dessus de la liste « Partir »
        Button _saveCard, _saveExport, _saveImport, _saveOpenDir, _saveRestart, _saveClose, _askNo, _askYes, _resumeRow;
        // Sauvegarde manuelle (v22) : bouton du pied (menu Échap) et bouton du dialogue « Sauvegarde et progression ».
        Button _saveFooter, _saveNow;
        const float SaveFootW = 160f;
        // Affichage (v20) : dialogue ouvert depuis Réglages (à côté du préréglage) : fenêtre, plein écran, VSync, limite d'IPS.
        const float DisplayW = 760f;
        Button _displayBtn, _displayClose;
        RectTransform _display;
        UiKit.Picker _winSize, _fpsLimit, _textSize;
        UiKit.Check _fullscreenCheck, _vsyncCheck, _reduceFx, _colorBlind;   // accessibilité (v20) : même dialogue
        TextMeshProUGUI _displayCurrent;
        TextMeshProUGUI _saveValue, _saveLastLine, _saveFileLine, _saveStatus, _askText, _askYesText, _resumeText;
        RectTransform _save, _ask;
        Action _askYesAction;
        Button _askReturn;
        bool _askFromSave;               // v21 : la question vient de « Sauvegarde et progression » (il est masqué pendant la question)

        public bool IsOpen => _open;
        public Tab CurrentTab => _tab;
        /// <summary>Onglet « Missions » (école et missions) : le menu de jeu s'y abonne pour lancer ou arrêter une tâche.</summary>
        public MissionsMenu Missions => _missions;

        public MainMenu(Transform canvas, ValleyBootstrap owner, Func<Poi, bool> discovered)
        {
            _owner = owner;
            _discovered = discovered;
            _root = UiKit.Obj(canvas, "Menu", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 900f));
            UiKit.Stretch(_root);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            // Fond : vignette sombre qui laisse voir la vallée sur les bords ; il bloque les clics vers le jeu.
            // Fond assombri plein écran : rien du HUD ni des invites ne traverse le menu.
            var back = UiKit.Box(_root, "Fond", new Color(0.02f, 0.03f, 0.04f, 0.88f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Stretch(back.rectTransform);
            back.raycastTarget = true;
            var mid = new Vector2(0.5f, 0.5f);
            UiKit.Box(_root, "Bordure", UiKit.LineColor, mid, mid, Vector2.zero, new Vector2(PanelW + 2f, PanelH + 2f));
            _panel = UiKit.Panel(_root, "Panneau", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH), 0.95f).rectTransform;
            Build();
            _root.gameObject.SetActive(false);
        }

        static Vector2 V(float x, float y) => new Vector2(x, -y);

        void Build()
        {
            var p = _panel;
            _panelGroup = p.gameObject.AddComponent<CanvasGroup>();
            // En-tête : titre et sous-titre à gauche ; à droite Bulletin, Reprendre, puis Quitter (séparé, rouge au survol).
            UiKit.Label(p, "Titre", "Ch'Mickair", 34f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, TL, TL, V(Pad, 20f), new Vector2(240f, 44f));
            _subtitle = UiKit.Label(p, "Sous-titre", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(Pad + 2f, 62f), new Vector2(230f, 22f));
            _quit = Btn(p, "MENU_QUIT", V(0f, HeaderY), new Vector2(QuitW, HeaderH), 16f, false, () => ShowQuitConfirm());
            UiKit.Tint(_quit, UiKit.DangerIdle, UiKit.DangerHigh, UiKit.DangerPress);
            _quitDivider = UiKit.Box(p, "Separateur quitter", UiKit.LineColor, TL, TL, V(0f, 24f), new Vector2(1f, 36f), UiKit.Pixel);
            _resume = Btn(p, "MENU_RESUME", V(0f, HeaderY), new Vector2(ResumeW, HeaderH), 17f, true, () => { Close(); Resumed?.Invoke(); });
            _bulletin = Btn(p, "MENU_WX_BULLETIN", V(0f, HeaderY), new Vector2(BulletinW, HeaderH), 16f, false, () => BulletinRequested?.Invoke());
            LayoutHeader();
            UiKit.Box(p, "Trait", UiKit.LineColor, TL, TL, V(Pad, 112f), new Vector2(ContentW, 1f), UiKit.Pixel);

            // Onglets : le focus suit l'onglet (la page change dès qu'il est sélectionné).
            string[] tabKeys = { "MENU_TAB_SITES", "MENU_TAB_MISSIONS", "MENU_TAB_GEAR", "MENU_TAB_WEATHER", "MENU_TAB_FLIGHT", "MENU_TAB_SETTINGS" };
            float tabW = (ContentW - 4f * 10f) / TabCount;
            for (int i = 0; i < TabCount; i++)
            {
                int idx = i;
                var b = Btn(p, tabKeys[i], V(Pad + i * (tabW + 10f), 126f), new Vector2(tabW, 42f), 17f, false, () => SetTab((Tab)idx));
                b.gameObject.AddComponent<UiKit.SelectNotifier>().Selected = () => SetTab((Tab)idx);
                _tabButtons[i] = b;
                _tabLabels[i] = b.GetComponentInChildren<TextMeshProUGUI>();
                _tabBars[i] = UiKit.Box(b.transform, "Soulignement", UiKit.Gold, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(tabW, 3f), UiKit.Pixel);
            }

            // Pages : même repère (coin haut gauche de la zone de contenu).
            for (int i = 0; i < TabCount; i++)
                _pages[i] = UiKit.Obj(p, "Page" + (Tab)i, TL, TL, V(Pad, ContentY), new Vector2(ContentW, ContentH));
            BuildSites(_pages[(int)Tab.Sites]);
            _missions = new MissionsMenu(_pages[(int)Tab.Missions], _owner, _tabButtons[(int)Tab.Missions]);
            _firstOf[(int)Tab.Missions] = _missions.FirstSelectable;
            BuildGear(_pages[(int)Tab.Gear]);
            BuildWeather(_pages[(int)Tab.Weather]);
            BuildFlight(PageArea(_pages[(int)Tab.Flight], 730f));
            // v25.3 : la liste va jusqu'à la carte du code secret (1598 px une colonne, 838 px deux colonnes) + une marge.
            // La zone s'arrête 10 px au-dessus de la ligne de l'ancien pied : la barre reste dans la liste.
            BuildSettings(PageArea(_pages[(int)Tab.Settings], Stacked ? 1612f : 852f, scrollAtFullSize: true, viewH: ContentH - 10f));
            BuildConfirm();
            BuildWelcome(_pages[(int)Tab.Sites]);
            BuildGlossary();
            BuildSave();
            BuildDisplay();
            BuildAsk();

            // Pied (v25.3) : une ligne d'aide pleine largeur (touches de jeu puis navigation), et les boutons alignés à droite
            // sur la ligne du dessous, avec un même écart de 12 px ; rien ne se chevauche, même à 150 %.
            UiKit.Box(p, "Separateur", UiKit.LineColor, TL, TL, V(Pad, FootSepY), new Vector2(ContentW, 1f), UiKit.Pixel);
            _footer = UiKit.Label(p, "Pied", "", 15f, FootText, TextAlignmentOptions.MidlineLeft, TL, TL, V(Pad, FootHelpY), new Vector2(ContentW, FootHelpH));
            UiKit.Shrinkable(_footer, 0.6f);   // la ligne d'aide se réduit pour rester sur une ligne (150 % : environ 15 pt)
            _glossBtn = Btn(p, "MENU_GLOSSARY_SHORT", V(Pad, FootBtnY), new Vector2(GlossBtnW, FootBtnH), 15f, false, () => ShowGlossary(true));
            _titleBtn = Btn(p, "MENU_TITLE_BTN", V(Pad, FootBtnY), new Vector2(TitleBtnW, FootBtnH), 15f, false, () => AskTitle());
            _saveFooter = Btn(p, "MENU_SAVE", V(Pad, FootBtnY), new Vector2(SaveFootW, FootBtnH), 15f, false, SaveNow);
            // v24 : à 150 % les libellés du pied (« Sauvegarder », « Retour au titre ») débordaient leur bouton : ils se réduisent.
            foreach (var fb in new[] { _glossBtn, _titleBtn, _saveFooter })
                UiKit.Shrinkable(fb.GetComponentInChildren<TMP_Text>(), 0.7f);
            _padNav = Gamepad.current != null;
            LayoutFooter();
            RefreshFooterHelp();
            UpdateNav();
        }

        /// <summary>En-tête, de droite à gauche : Quitter (séparé par un filet), Reprendre (seulement en cours de partie), Bulletin.</summary>
        void LayoutHeader()
        {
            float quitX = Pad + ContentW - QuitW;
            MoveTo(_quit, V(quitX, HeaderY));
            MoveTo(_quitDivider, V(quitX - 16f, 24f));
            float x = quitX - 32f;
            if (_canResume)
            {
                MoveTo(_resume, V(x - ResumeW, HeaderY));
                x -= ResumeW + 12f;
            }
            MoveTo(_bulletin, V(x - BulletinW, HeaderY));
            x -= BulletinW + 12f;
            LayoutFooter();   // pied : à droite, ne chevauche plus le titre (v19)
        }

        // Pied (v25.3) : séparateur, aide, puis boutons ; marge de 8 px sous les boutons.
        const float FootSepY = 552f, FootHelpY = 558f, FootHelpH = 18f, FootBtnY = 582f, FootBtnH = 30f, FootGap = 12f;

        /// <summary>Boutons du pied, de droite à gauche : Glossaire, Retour au titre, Sauvegarder (écart identique).</summary>
        void LayoutFooter()
        {
            float right = Pad + ContentW;
            if (_glossBtn != null) { MoveTo(_glossBtn, V(right - GlossBtnW, FootBtnY)); right -= GlossBtnW + FootGap; }
            if (_titleBtn != null) { MoveTo(_titleBtn, V(right - TitleBtnW, FootBtnY)); right -= TitleBtnW + FootGap; }
            if (_saveFooter != null) MoveTo(_saveFooter, V(right - SaveFootW, FootBtnY));
        }

        /// <summary>Aide du pied : touches de jeu, puis navigation (touches manette si une manette est branchée), sur une ligne.</summary>
        void RefreshFooterHelp()
        {
            UiKit.SetText(_footer, Loc.Get("MENU_FOOTER") + "   ·   " + Loc.Get(_padNav ? "MENU_NAV_PAD" : "MENU_NAV"));
        }

        const float GlossBtnW = 128f;

        /// <summary>Interrupteur à libellé long (v20) : le texte passe à la ligne au lieu de chevaucher l'interrupteur.</summary>
        static UiKit.Check Wrap(UiKit.Check c)
        {
            if (c != null && c.Text != null)
            {
                c.Text.textWrappingMode = TextWrappingModes.Normal;
                UiKit.Rebase(c.Text);
                c.Text.lineSpacing = -4f;
            }
            return c;
        }

        static void MoveTo(Component c, Vector2 pos) => ((RectTransform)c.transform).anchoredPosition = pos;

        /// <summary>Dialogue « Quitter le jeu ? » : fond assombri sur le panneau, Non (par défaut) et Oui.</summary>
        void BuildConfirm()
        {
            _confirm = UiKit.Obj(_root, "Confirmation", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelW, PanelH));
            var scrim = UiKit.Box(_confirm, "Voile", new Color(0.01f, 0.02f, 0.03f, 0.9f), TL, TL, Vector2.zero, new Vector2(PanelW, PanelH), UiKit.Pixel);
            UiKit.Stretch(scrim.rectTransform);
            scrim.raycastTarget = true;
            float dx = (PanelW - ConfirmW) / 2f, dy = (PanelH - ConfirmH) / 2f;
            UiKit.Box(_confirm, "Bordure dialogue", UiKit.LineColor, TL, TL, V(dx - 1f, dy - 1f), new Vector2(ConfirmW + 2f, ConfirmH + 2f));
            UiKit.Box(_confirm, "Dialogue", new Color(0.07f, 0.09f, 0.11f, 1f), TL, TL, V(dx, dy), new Vector2(ConfirmW, ConfirmH));
            var title = UiKit.Label(_confirm, "Question", "", 24f, Head, TextAlignmentOptions.Center, TL, TL, V(dx, dy + 34f), new Vector2(ConfirmW, 34f));
            _confirmQuestion = title;
            // v20 : en vol, le dialogue prévient que le vol (et la manche) en cours seront perdus.
            _confirmWarn = UiKit.Paragraph(_confirm, "Avertissement", 15f, new Color(1f, 0.82f, 0.45f), TL, TL,
                                           V(dx + 24f, dy + 70f), ConfirmW - 48f);
            _confirmWarn.alignment = TextAlignmentOptions.Center;
            const float bw = 180f, bh = 46f, by = 160f;
            _confirmNo = UiKit.Button(_confirm, "", 17f, TL, TL, V(dx + 40f, dy + by), new Vector2(bw, bh), () => HideQuitConfirm(true), TextAlignmentOptions.Center);
            _texts.Add((_confirmNo.GetComponentInChildren<TextMeshProUGUI>(), "MENU_NO"));
            _confirmYes = UiKit.Button(_confirm, "", 17f, TL, TL, V(dx + ConfirmW - 40f - bw, dy + by), new Vector2(bw, bh), () => ConfirmYes(), TextAlignmentOptions.Center);
            UiKit.Tint(_confirmYes, UiKit.DangerIdle, UiKit.DangerHigh, UiKit.DangerPress);
            _texts.Add((_confirmYes.GetComponentInChildren<TextMeshProUGUI>(), "MENU_YES"));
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

        /// <summary>Premier lancement (v18, lot A) : carte d'accueil sur « Aller à… » (gros bouton vers l'école). Le bouton
        /// n'agit qu'à pied ; la liste des destinations reste accessible par le lien en bas de la carte.</summary>
        void BuildWelcome(RectTransform page)
        {
            _welcome = UiKit.Obj(page, "Accueil", TL, TL, V(0f, 0f), new Vector2(ContentW, ContentH));
            var bg = UiKit.Box(_welcome, "Fond", PanelBase, TL, TL, V(0f, 0f), new Vector2(ContentW, ContentH), UiKit.Pixel);
            bg.raycastTarget = true;
            var title = UiKit.Label(_welcome, "Titre", "", 26f, Head, TextAlignmentOptions.Center, TL, TL, V(0f, 2f), new Vector2(ContentW, 36f));
            _texts.Add((title, "WELCOME_TITLE"));
            // But du jeu en trois lignes (v19), avant le texte d'accueil.
            var pitch = UiKit.Paragraph(_welcome, "But du jeu", 15f, UiKit.Soft, TL, TL, V(60f, 40f), ContentW - 120f);
            _texts.Add((pitch, "MENU_PITCH"));
            var body = UiKit.Paragraph(_welcome, "Texte", 16f, UiKit.Soft, TL, TL, V(60f, 120f), ContentW - 120f);
            _texts.Add((body, "WELCOME_BODY"));
            _welcomeGo = UiKit.PrimaryButton(_welcome, "", 22f, TL, TL, V((ContentW - 520f) / 2f, 230f), new Vector2(520f, 66f), () => GoToSchool());
            _texts.Add((_welcomeGo.GetComponentInChildren<TextMeshProUGUI>(), "WELCOME_GO"));
            var list = UiKit.Button(_welcome, "", 17f, TL, TL, V((ContentW - 340f) / 2f, 316f), new Vector2(340f, 40f), () => { _welcomeOpen = false; RefreshWelcome(); });
            _texts.Add((list.GetComponentInChildren<TextMeshProUGUI>(), "WELCOME_LIST"));
            _welcome.gameObject.SetActive(false);
        }

        /// <summary>Carte d'accueil visible au premier lancement tant qu'on ne l'a pas fermée ; son bouton n'est actif qu'à pied.</summary>
        void RefreshWelcome()
        {
            if (_welcome == null) return;
            bool on = PlayerInventory.FirstLaunch && _welcomeOpen;
            _welcome.gameObject.SetActive(on);
            if (_welcomeGo != null) _welcomeGo.interactable = _owner.CurrentMode == ValleyBootstrap.PlayMode.Hike;
        }

        /// <summary>Carte d'accueil : le moniteur est à l'école ; le menu se ferme et le joueur y est déposé à pied.</summary>
        void GoToSchool()
        {
            _welcomeOpen = false;
            var school = SchoolSite();
            if (school != null) SiteChosen?.Invoke(school);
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
            var scrim = UiKit.Box(_save, "Voile", new Color(0.01f, 0.02f, 0.03f, 0.9f), TL, TL, Vector2.zero, new Vector2(PanelW, PanelH), UiKit.Pixel);
            UiKit.Stretch(scrim.rectTransform);
            scrim.raycastTarget = true;
            float dx = (PanelW - SaveW) / 2f, dy = (PanelH - SaveH) / 2f;
            UiKit.Box(_save, "Bordure", UiKit.LineColor, TL, TL, V(dx - 1f, dy - 1f), new Vector2(SaveW + 2f, SaveH + 2f));
            UiKit.Box(_save, "Dialogue", new Color(0.07f, 0.09f, 0.11f, 1f), TL, TL, V(dx, dy), new Vector2(SaveW, SaveH));
            var title = UiKit.Label(_save, "Titre", "", 24f, Head, TextAlignmentOptions.Center, TL, TL, V(dx, dy + 18f), new Vector2(SaveW, 34f));
            _texts.Add((title, "SAVE_TITLE"));
            var body = UiKit.Paragraph(_save, "Texte", 15f, UiKit.Soft, TL, TL, V(dx + 50f, dy + 64f), SaveW - 100f);
            _texts.Add((body, "SAVE_BODY"));
            _saveLastLine = UiKit.Label(_save, "Derniere", "", 16f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, TL, TL, V(dx + 50f, dy + 150f), new Vector2(SaveW - 100f, 24f));
            _saveFileLine = UiKit.Paragraph(_save, "Fichier", 13f, UiKit.Muted, TL, TL, V(dx + 50f, dy + 176f), SaveW - 100f);

            float bx1 = dx + 50f, bx2 = dx + 360f, by = dy + 220f;   // deux colonnes de 290 px, 20 px entre elles (v20)
            _saveExport = UiKit.Button(_save, "", 17f, TL, TL, V(bx1, by), new Vector2(290f, 42f), ExportSave);
            _texts.Add((_saveExport.GetComponentInChildren<TextMeshProUGUI>(), "SAVE_EXPORT"));
            _saveImport = UiKit.Button(_save, "", 17f, TL, TL, V(bx2, by), new Vector2(290f, 42f), AskImport);
            _texts.Add((_saveImport.GetComponentInChildren<TextMeshProUGUI>(), "SAVE_IMPORT"));
            _saveOpenDir = UiKit.Button(_save, "", 17f, TL, TL, V(bx1, by + 52f), new Vector2(290f, 42f), OpenSaveFolder);
            _texts.Add((_saveOpenDir.GetComponentInChildren<TextMeshProUGUI>(), "SAVE_OPEN_DIR"));
            // v21 : « Recommencer » a sa propre ligne, en alerte, loin d'« Importer » ; « Fermer » est à côté.
            _saveRestart = UiKit.Button(_save, "", 17f, TL, TL, V(bx1, by + 120f), new Vector2(290f, 42f), () => AskRestart());
            UiKit.Tint(_saveRestart, UiKit.DangerIdle, UiKit.DangerHigh, UiKit.DangerPress);
            _texts.Add((_saveRestart.GetComponentInChildren<TextMeshProUGUI>(), "SAVE_RESTART"));
            _saveNow = UiKit.Button(_save, "", 17f, TL, TL, V(bx2, by + 52f), new Vector2(290f, 42f), SaveNow);   // v22 : sauvegarde maintenant
            _texts.Add((_saveNow.GetComponentInChildren<TextMeshProUGUI>(), "SAVE_NOW"));
            _saveClose = UiKit.Button(_save, "", 17f, TL, TL, V(bx2, by + 120f), new Vector2(290f, 42f), () => HideSave());
            _texts.Add((_saveClose.GetComponentInChildren<TextMeshProUGUI>(), "SAVE_CLOSE"));
            _saveStatus = UiKit.Paragraph(_save, "Message", 15f, UiKit.Soft, TL, TL, V(dx + 50f, dy + 390f), SaveW - 100f);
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
            var scrim = UiKit.Box(_display, "Voile", new Color(0.01f, 0.02f, 0.03f, 0.9f), TL, TL, Vector2.zero, new Vector2(PanelW, PanelH), UiKit.Pixel);
            UiKit.Stretch(scrim.rectTransform);
            scrim.raycastTarget = true;
            // v21 : une seule colonne dans une zone défilante, à toutes les tailles de texte (comme Réglages) : plus de
            // chevauchement à 125 et 150 %. Le dialogue garde sa hauteur ; le contenu défile dans la zone.
            float H = PanelH - 24f, dx = (PanelW - DisplayW) / 2f, dy = (PanelH - H) / 2f;
            UiKit.Box(_display, "Bordure", UiKit.LineColor, TL, TL, V(dx - 1f, dy - 1f), new Vector2(DisplayW + 2f, H + 2f));
            UiKit.Box(_display, "Dialogue", new Color(0.07f, 0.09f, 0.11f, 1f), TL, TL, V(dx, dy), new Vector2(DisplayW, H));
            var title = UiKit.Label(_display, "Titre", "", 24f, Head, TextAlignmentOptions.Center, TL, TL, V(dx, dy + 14f), new Vector2(DisplayW, 34f));
            _texts.Add((title, "GFX_TITLE"));
            const float zoneY = 56f, colX = 40f, colW = DisplayW - 110f, contentH = 660f;
            float zoneH = H - zoneY - 76f;
            var content = ScrollZone(_display, dx, dy + zoneY, DisplayW, zoneH, contentH);
            var sr = content.parent.GetComponent<ScrollRect>();

            var note = UiKit.Paragraph(content, "Note", 15f, UiKit.Soft, TL, TL, V(colX, 0f), colW);
            _texts.Add((note, "GFX_NOTE"));
            _displayCurrent = UiKit.Paragraph(content, "Actuel", 15f, UiKit.Muted, TL, TL, V(colX, 54f), colW);

            var lblRes = UiKit.Label(content, "LibelleFenetre", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(colX, 110f), new Vector2(colW, 20f));
            _texts.Add((lblRes, "GFX_RES"));
            _winSize = new UiKit.Picker(content, TL, TL, V(colX, 136f), colW, new[] { "" }, 0, i => GameSettings.SetWindowIndex(i));
            var lblFps = UiKit.Label(content, "LibelleIps", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(colX, 186f), new Vector2(colW, 20f));
            _texts.Add((lblFps, "GFX_FPS"));
            _fpsLimit = new UiKit.Picker(content, TL, TL, V(colX, 212f), colW, new[] { "" }, 0, i => GameSettings.SetFpsIndex(i));
            _fullscreenCheck = UiKit.ToggleRow(content, "", 16f, V(colX, 266f), colW, GameSettings.Fullscreen, on => GameSettings.SetFullscreen(on), 56f);
            _vsyncCheck = UiKit.ToggleRow(content, "", 16f, V(colX, 330f), colW, GameSettings.VSync, on => GameSettings.SetVSync(on), 56f);
            var fpsNote = UiKit.Paragraph(content, "NoteIps", 14f, UiKit.Muted, TL, TL, V(colX, 396f), colW);
            _texts.Add((fpsNote, "GFX_FPS_NOTE"));
            // Accessibilité (v20) : taille du texte (tout l'écran suit), réduire les effets, palette daltonienne.
            var lblText = UiKit.Label(content, "LibelleTaille", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(colX, 448f), new Vector2(colW, 20f));
            _texts.Add((lblText, "MENU_TEXT_SIZE"));
            _textSize = new UiKit.Picker(content, TL, TL, V(colX, 474f), colW, new[] { "" }, 0, i => GameSettings.SetTextScaleIndex(i));
            _reduceFx = UiKit.ToggleRow(content, "", 16f, V(colX, 528f), colW, GameSettings.ReduceEffects, on => GameSettings.SetReduceEffects(on), 56f);
            _colorBlind = UiKit.ToggleRow(content, "", 16f, V(colX, 592f), colW, GameSettings.ColorBlind, on => GameSettings.SetColorBlind(on), 56f);

            _displayClose = UiKit.Button(_display, "", 17f, TL, TL, V(dx + (DisplayW - 200f) / 2f, dy + H - 62f), new Vector2(200f, 42f), () => HideDisplay(), TextAlignmentOptions.Center);
            _texts.Add((_displayClose.GetComponentInChildren<TextMeshProUGUI>(), "GFX_CLOSE"));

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

        /// <summary>Question de confirmation (import, recommencer) : Non par défaut, Oui à droite.</summary>
        void BuildAsk()
        {
            var mid = new Vector2(0.5f, 0.5f);
            _ask = UiKit.Obj(_root, "Question sauvegarde", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH));
            var scrim = UiKit.Box(_ask, "Voile", new Color(0.01f, 0.02f, 0.03f, 0.9f), TL, TL, Vector2.zero, new Vector2(PanelW, PanelH), UiKit.Pixel);
            UiKit.Stretch(scrim.rectTransform);
            scrim.raycastTarget = true;
            float dx = (PanelW - AskW) / 2f, dy = (PanelH - AskH) / 2f;
            UiKit.Box(_ask, "Bordure dialogue", UiKit.LineColor, TL, TL, V(dx - 1f, dy - 1f), new Vector2(AskW + 2f, AskH + 2f));
            UiKit.Box(_ask, "Dialogue", new Color(0.07f, 0.09f, 0.11f, 1f), TL, TL, V(dx, dy), new Vector2(AskW, AskH));
            _askText = UiKit.Paragraph(_ask, "Question", 17f, UiKit.Soft, TL, TL, V(dx + 30f, dy + 24f), AskW - 60f);
            const float bw = 260f, bh = 46f, by = 150f;   // v21 : « Oui, archiver et recommencer » tient sur une ligne
            _askNo = UiKit.Button(_ask, "", 17f, TL, TL, V(dx + 40f, dy + by), new Vector2(bw, bh), () => HideAsk(true), TextAlignmentOptions.Center);
            _texts.Add((_askNo.GetComponentInChildren<TextMeshProUGUI>(), "MENU_NO"));
            _askYes = UiKit.Button(_ask, "", 17f, TL, TL, V(dx + AskW - 40f - bw, dy + by), new Vector2(bw, bh), () => ConfirmAsk(), TextAlignmentOptions.Center);
            UiKit.Tint(_askYes, UiKit.DangerIdle, UiKit.DangerHigh, UiKit.DangerPress);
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

        /// <summary>Ligne « Reprendre où tu étais (<lieu>) » : active à pied, s'il existe une position enregistrée.
        /// v25 : sans position, la ligne n'est plus affichée (plus de « pas encore de position ») et la liste remonte.</summary>
        void RefreshResumeRow()
        {
            if (_resumeRow == null) return;
            string place = _owner.ResumePlaceName();
            bool hasPlace = place != null;
            _resumeRow.gameObject.SetActive(hasPlace);
            if (hasPlace) UiKit.SetText(_resumeText, Loc.F("RESUME_BUTTON", place));
            _resumeRow.interactable = _sitesOnFoot && hasPlace;
            if (_firstSite != null) UiKit.Link(_resumeRow, null, _firstSite, null, null);
            if (_sitesViewport == null || _sitesFade == null || _sitesBar == null) return;
            // Zone de la liste : sous la ligne (vy) ou, sans ligne, à sa place, un ResumeRowH plus haute.
            const float vw = 814f, vh = SitesViewH - ResumeRowH, vy = 94f + ResumeRowH;
            float top = hasPlace ? vy : 94f, h = hasPlace ? vh : vh + ResumeRowH;
            _sitesViewport.anchoredPosition = V(0f, top);
            _sitesViewport.sizeDelta = new Vector2(vw, h);
            _sitesFade.anchoredPosition = V(0f, top + h - 44f);
            var bar = _sitesBar.transform as RectTransform;
            if (bar != null) { bar.anchoredPosition = V(822f, top); bar.sizeDelta = new Vector2(6f, h); }
        }

        /// <summary>Glossaire (v18, lot A) : une liste défilante de tous les mots du vol, centrée sur le panneau.</summary>
        void BuildGlossary()
        {
            var mid = new Vector2(0.5f, 0.5f);
            _glossary = UiKit.Obj(_root, "Glossaire", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH));
            var scrim = UiKit.Box(_glossary, "Voile", new Color(0.01f, 0.02f, 0.03f, 0.9f), TL, TL, Vector2.zero, new Vector2(PanelW, PanelH), UiKit.Pixel);
            UiKit.Stretch(scrim.rectTransform);
            scrim.raycastTarget = true;
            float dx = (PanelW - GlossW) / 2f, dy = (PanelH - GlossH) / 2f;
            UiKit.Box(_glossary, "Bordure", UiKit.LineColor, TL, TL, V(dx - 1f, dy - 1f), new Vector2(GlossW + 2f, GlossH + 2f));
            UiKit.Box(_glossary, "Dialogue", new Color(0.07f, 0.09f, 0.11f, 1f), TL, TL, V(dx, dy), new Vector2(GlossW, GlossH));
            var title = UiKit.Label(_glossary, "Titre", "", 24f, Head, TextAlignmentOptions.Center, TL, TL, V(dx, dy + 18f), new Vector2(GlossW, 34f));
            _texts.Add((title, "GLOSS_TITLE"));
            const float zoneH = GlossH - 64f - 70f;
            var viewport = UiKit.Obj(_glossary, "Zone", TL, TL, V(dx + 24f, dy + 64f), new Vector2(GlossW - 48f, zoneH));
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            _glossContent = UiKit.Obj(viewport, "Contenu", TL, TL, Vector2.zero, new Vector2(GlossW - 48f, zoneH));
            _glossText = UiKit.Paragraph(_glossContent, "Texte", 16f, UiKit.Soft, TL, TL, Vector2.zero, GlossW - 48f);
            _glossScroll = viewport.gameObject.AddComponent<ScrollRect>();
            ConfigureScroll(_glossScroll, _glossContent, viewport, 26f);
            _glossBar = UiKit.VScrollbar(_glossary, "Defilement", TL, TL, V(dx + GlossW - 14f, dy + 64f), new Vector2(6f, zoneH));
            _glossScroll.verticalScrollbar = _glossBar;
            _glossScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            _glossClose = UiKit.Button(_glossary, "", 17f, TL, TL, V(dx + (GlossW - 200f) / 2f, dy + GlossH - 56f), new Vector2(200f, 40f), () => HideGlossary(), TextAlignmentOptions.Center);
            _texts.Add((_glossClose.GetComponentInChildren<TextMeshProUGUI>(), "GLOSS_CLOSE"));
            _glossary.gameObject.SetActive(false);
        }

        void ShowGlossary(bool on)
        {
            if (_glossary == null) return;
            if (on)
            {
                _glossText.text = Glossary.FullText();
                _glossText.ForceMeshUpdate();
                _glossContent.sizeDelta = new Vector2(GlossW - 48f, _glossText.preferredHeight + 12f);
                _glossContent.anchoredPosition = Vector2.zero;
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

        /// <summary>Annule « Quitter le jeu ? » sans fermer le menu ; faux si le dialogue n'était pas ouvert.</summary>
        public bool CancelQuitConfirm() => HideAsk() || HideQuitConfirm(true) || HideSave() || HideDisplay() || HideGlossary();

        /// <summary>B (manette) : revient d'une sous-fenêtre (confirmation « Quitter », brevets de l'onglet Missions).
        /// Faux si rien n'était ouvert au-dessus du menu : c'est alors le premier niveau, qui se ferme (PlayHud.BackPressed).</summary>
        public bool Back() => CancelQuitConfirm() || (_missions != null && (_missions.CloseTips() || _missions.BackFromDiplomas()));

        Button Btn(RectTransform parent, string key, Vector2 pos, Vector2 size, float fontSize, bool primary, Action onClick)
        {
            var b = primary
                ? UiKit.PrimaryButton(parent, "", fontSize, TL, TL, pos, size, onClick)
                : UiKit.Button(parent, "", fontSize, TL, TL, pos, size, onClick);
            var label = b.GetComponentInChildren<TextMeshProUGUI>();
            label.margin = new Vector4(10f, 0f, 10f, 0f);   // v24 : marge à 150 % (le texte ne touche plus le bord du bouton)
            _texts.Add((label, key));
            return b;
        }

        /// <summary>Carte : fond sombre arrondi sous un réglage (libellé et commande dedans).</summary>
        static void Card(RectTransform page, float x, float y, float w, float h)
        {
            UiKit.Box(page, "Carte", UiKit.CardFill, TL, TL, V(x, y), new Vector2(w, h));
        }

        /// <summary>Libellé en haut à gauche d'une carte.</summary>
        TextMeshProUGUI CardLabel(RectTransform page, float x, float y, float w, string key)
        {
            var t = UiKit.Label(page, "Libelle", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(x + 14f, y + 7f), new Vector2(w - 28f, 20f));
            UiKit.Shrinkable(t, 0.8f);   // v24 : titre de carte qui tient dans la carte (« Sensibilité du regard », en espagnol)
            _texts.Add((t, key));
            return t;
        }

        /// <summary>Valeur en haut à droite d'une carte (pourcentage, réglage courant).</summary>
        static TextMeshProUGUI CardValue(RectTransform page, float x, float y, float w)
        {
            return UiKit.Label(page, "Valeur", "", 15f, UiKit.Soft, TextAlignmentOptions.MidlineRight, TL, TL, V(x + w - 134f, y + 7f), new Vector2(120f, 20f));
        }

        void Heading(RectTransform page, string key, float x, float y, float w)
        {
            var t = UiKit.Heading(page, "", V(x, y), w, Head);
            _texts.Add((t, key));
        }

        // ------------------------------------------------------------------
        // Partir : sites par groupe, grille de deux colonnes, défilement
        // ------------------------------------------------------------------

        // Une ligne de la liste « Partir » : un site (POI).
        struct SiteRow
        {
            public Poi Target;
            public string Label, Type;
            public bool Secret;
        }

        void BuildSites(RectTransform page)
        {
            // Une seule région (la Vallée) : pas de sélecteur. Le but du jeu en trois lignes (v19), l'indice, puis la liste des sites.
            var pitch = UiKit.Paragraph(page, "But du jeu", 15f, UiKit.Soft, TL, TL, V(0f, 0f), ContentW);
            pitch.rectTransform.sizeDelta = new Vector2(ContentW, 66f);   // v24 : trois lignes (sinon 40 px : réduit à 150 %)
            _texts.Add((pitch, "MENU_PITCH"));
            _sitesHint = UiKit.Label(page, "Indice", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(0f, 68f), new Vector2(ContentW, 22f));
            _texts.Add((_sitesHint, "MENU_SITES_HINT"));
            const float vw = 814f, vh = SitesViewH - ResumeRowH, vy = 94f + ResumeRowH;
            // Reprise (v19) : « Reprendre où tu étais (<lieu>) » en tête de « Aller à… » ; grisée hors de la marche.
            _resumeRow = UiKit.Button(page, "", 16f, TL, TL, V(0f, 94f), new Vector2(vw, 40f), () => ResumeRequested?.Invoke());
            _resumeText = _resumeRow.GetComponentInChildren<TextMeshProUGUI>();
            var viewport = UiKit.Obj(page, "Zone", TL, TL, V(0f, vy), new Vector2(vw, vh));
            _sitesViewport = viewport;
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            var content = UiKit.Obj(viewport, "Contenu", TL, TL, Vector2.zero, new Vector2(vw, vh));
            _sitesContent = content;
            _sitesScroll = viewport.gameObject.AddComponent<ScrollRect>();
            ConfigureScroll(_sitesScroll, content, viewport, 36f);
            _sitesFade = UiKit.Box(page, "Fondu liste", PanelBase, TL, TL, V(0f, vy + vh - 44f), new Vector2(vw, 44f), UiKit.Fade).rectTransform;
            _sitesBar = UiKit.VScrollbar(page, "Defilement", TL, TL, V(822f, vy), new Vector2(6f, vh));
            _sitesScroll.verticalScrollbar = _sitesBar;
            _sitesScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        static void ConfigureScroll(ScrollRect sr, RectTransform content, RectTransform viewport, float sensitivity)
        {
            sr.content = content;
            sr.viewport = viewport;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = sensitivity;
        }

        void RebuildSites()
        {
            foreach (var o in _sitesWidgets) if (o != null) UnityEngine.Object.Destroy(o);
            _sitesWidgets.Clear();
            _siteButtons.Clear();
            _firstSite = null;
            // « Aller à… » ne marche qu'à pied (v17) : en vol ou voile étalée, la liste est grisée et l'indice dit pourquoi.
            _sitesOnFoot = _owner.CurrentMode == ValleyBootstrap.PlayMode.Hike;
            UiKit.SetText(_sitesHint, Loc.Get(_sitesOnFoot ? "MENU_SITES_HINT" : "TELEPORT_LAND_FIRST"));
            _sitesHint.color = _sitesOnFoot ? UiKit.Muted : Warn;
            var region = _owner.Region;
            // Groupes non vides : villages, décollages, sommets, atterrissages.
            var groups = new System.Collections.Generic.List<(string Head, System.Collections.Generic.List<SiteRow> Rows)>
            {
                ("MENU_GROUP_VILLAGES", VillageRows(region)),
                ("MENU_GROUP_TAKEOFFS", PoiRows(region, "takeoff")),
                ("MENU_GROUP_SUMMITS", PoiRows(region, "summit")),
                ("MENU_GROUP_LANDINGS", PoiRows(region, "landing")),
                ("MENU_GROUP_COMP", HallRows()),
            };
            const float colW = 399f, gap = 16f;
            float y = 0f;
            for (int row = 0; row * 2 < groups.Count; row++)
            {
                float rowH = 0f;
                for (int col = 0; col < 2 && row * 2 + col < groups.Count; col++)
                {
                    var g = groups[row * 2 + col];
                    rowH = Mathf.Max(rowH, BuildGroup(g.Head, g.Rows, col * (colW + gap), y, colW));
                }
                y += rowH + 16f;
            }
            // v25 : ↑/↓ (et manette) parcourent tous les lieux dans l'ordre de la liste ; le premier remonte à l'onglet.
            for (int i = 0; i < _siteButtons.Count; i++)
                UiKit.Link(_siteButtons[i], i == 0 ? _tabButtons[(int)Tab.Sites] : _siteButtons[i - 1], i + 1 < _siteButtons.Count ? _siteButtons[i + 1] : null);
            _sitesContent.sizeDelta = new Vector2(814f, Mathf.Max(y, SitesViewH) + 44f);
            _sitesContent.anchoredPosition = Vector2.zero;
            if (_firstSite != null) _firstOf[(int)Tab.Sites] = _firstSite;   // liens ↑/↓ : chaîne ci-dessus (v25)
            RefreshResumeRow();
        }

        /// <summary>Villages, plus l'école de vol libre (v16) : même destination que le moniteur Julien (E devant l'école).</summary>
        System.Collections.Generic.List<SiteRow> VillageRows(RegionData region)
        {
            var rows = PoiRows(region, "village");
            var school = SchoolSite();
            if (school != null)
            {
                var row = new SiteRow { Target = school, Label = Loc.PlaceName(school.Id, school.Name) + " — " + Loc.F("ALT_M", Math.Round(school.Y)), Type = "village" };
                // Tant qu'aucun brevet n'est obtenu, l'école est la première destination (v18, lot A).
                if (!_owner.Missions.Progress.HasAnyLicence) rows.Insert(0, row);
                else rows.Add(row);
            }
            return rows;
        }

        /// <summary>Point d'arrivée devant l'école : à pied, à côté du moniteur, face à sa maison (School.EntrancePoint).</summary>
        Poi SchoolSite()
        {
            var hut = _owner.Layout.Buildings.Find(b => b.Group == School.MonitorId);
            if (hut == null || !_owner.Npcs.Positions.TryGetValue(School.MonitorId, out var npc)) return null;
            var (x, z, heading) = School.EntrancePoint(npc, hut.Pos);
            return new Poi { Id = "ecole_vol_libre", Name = Loc.Get("SCHOOL_NAME"), Type = "village", X = x, Y = npc.Y, Z = z, HeadingDeg = heading };
        }

        /// <summary>Bâtiment des compétitions (« Ir a… ») : l'abri de l'organisateur, à Saint-Aile. Le lieu n'est pas un POI de la
        /// région : il est créé ici à la position de l'organisateur (même téléportation que les autres sites).</summary>
        System.Collections.Generic.List<SiteRow> HallRows()
        {
            var rows = new System.Collections.Generic.List<SiteRow>();
            if (_owner.Npcs == null || !_owner.Npcs.Positions.TryGetValue(Npcs.Organiser, out var p)) return rows;
            var hall = new Poi { Id = "comp_hall", Name = Loc.Get("CP_HALL_NAME"), Type = "village", X = p.X, Y = p.Y, Z = p.Z };
            rows.Add(new SiteRow { Target = hall, Label = Loc.PlaceName(hall.Id, hall.Name) + " — " + Loc.F("ALT_M", Math.Round(p.Y)), Type = "village", Secret = false });
            return rows;
        }

        static System.Collections.Generic.List<SiteRow> PoiRows(RegionData region, string type)
        {
            var rows = new System.Collections.Generic.List<SiteRow>();
            foreach (var p in region.PoisOfType(type))
                // v24 : nom court (sans « · manche à air ») : la ligne tient dans la liste à 100 %.
                rows.Add(new SiteRow { Target = p, Label = Loc.ShortName(Loc.PlaceName(p.Id, p.Name)) + " — " + Loc.F("ALT_M", Math.Round(p.Y)), Type = type, Secret = p.Secret });
            return rows;
        }

        float BuildGroup(string headKey, System.Collections.Generic.List<SiteRow> rows, float x, float y, float w)
        {
            var head = UiKit.Label(_sitesContent, "Groupe", Loc.Get(headKey), 16f, Head, TextAlignmentOptions.MidlineLeft, TL, TL, V(x + 2f, y), new Vector2(w, 22f));
            _sitesWidgets.Add(head.gameObject);
            var rule = UiKit.Box(_sitesContent, "Filet", UiKit.LineColor, TL, TL, V(x, y + 27f), new Vector2(w, 1f), UiKit.Pixel);
            _sitesWidgets.Add(rule.gameObject);
            float cy = y + 38f;
            foreach (var row in rows)
            {
                var poi = row.Target;
                if (row.Secret && !_discovered(poi))
                {
                    var box = UiKit.Box(_sitesContent, "Secret", new Color(1f, 1f, 1f, 0.04f), TL, TL, V(x, cy), new Vector2(w, 36f));
                    UiKit.Label(box.transform, "Texte", "? ? ?   (" + Loc.Get("MENU_SECRET") + ")", 15f, new Color(1f, 1f, 1f, 0.5f),
                                TextAlignmentOptions.MidlineLeft, TL, TL, new Vector2(16f, -8f), new Vector2(w - 32f, 20f));
                    _sitesWidgets.Add(box.gameObject);
                    cy += 42f;
                    continue;
                }
                var b = UiKit.Button(_sitesContent, row.Label, 16f, TL, TL, V(x, cy), new Vector2(w, 36f),
                                     () => SiteChosen?.Invoke(poi), TextAlignmentOptions.MidlineLeft);
                b.GetComponentInChildren<TextMeshProUGUI>().margin = new Vector4(30f, 0f, 12f, 0f);
                // Hors marche (en vol, voile étalée) : lieux grisés, la raison est écrite en tête de la liste.
                b.interactable = _sitesOnFoot;
                UiKit.Box(b.transform, "Repere", TypeColor(row.Type), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(9f, 9f), UiKit.Circle);
                UiKit.AddScrollFollow(b, _sitesScroll);
                _sitesWidgets.Add(b.gameObject);
                if (_firstSite == null) _firstSite = b;
                _siteButtons.Add(b);
                cy += 42f;
            }
            return cy - y;
        }

        /// <summary>Repère de couleur par type de lieu (décollage bleu, atterrissage vert, sommet ambre, village clair).</summary>
        static Color TypeColor(string type)
        {
            switch (type)
            {
                case "takeoff": return UiKit.Cyan;
                case "landing": return new Color(0.6f, 0.92f, 0.55f, 1f);
                case "summit": return new Color(1f, 0.72f, 0.45f, 1f);
                default: return new Color(0.92f, 0.92f, 0.9f, 1f);
            }
        }

        // ------------------------------------------------------------------
        // Équipement : ce qu'on possède (catégories à droite), pilote équipé en 3D à gauche
        // ------------------------------------------------------------------

        enum GearCat { Wing, Harness, Jacket, Helmet, Gloves, Walk, Accessory }
        static readonly string[] GearCatKeys = { "GEAR_CAT_WING", "GEAR_CAT_HARNESS", "GEAR_CAT_JACKET", "GEAR_CAT_HELMET", "GEAR_CAT_GLOVES", "GEAR_CAT_WALK", "GEAR_CAT_ACCESSORY" };
        static readonly float GearCatW = (ColW - 6f * 6f) / 7f;   // (non utilisé depuis la mise en rangées, v20)
        // Liste défilante (v17) : tout ce qui est possédé, sous le titre des catégories, au-dessus du bouton « S'équiper ».
        const float GearItemY = 104f, GearItemStep = 38f, GearItemH = 34f, GearListH = 160f, GearListW = 388f;   // v20 : catégories sur deux rangées
        const float GearSwatchY = 268f, GearSwatchW = 40f, GearSwatchStep = 46f;
        const float GearSwatchYStacked = 180f;   // au-delà de 100 % : « S'équiper » remonte, la fiche tient sans défiler (v25)

        GearCat _gearCat = GearCat.Wing;
        RectTransform _gearPage;
        readonly Button[] _gearCatBtns = new Button[7];
        readonly Image[] _gearCatBars = new Image[7];
        readonly List<GameObject> _gearWidgets = new List<GameObject>();   // lignes, coloris, légendes : reconstruits à chaque action
        readonly List<Selectable> _gearItems = new List<Selectable>();     // lignes (colonne)
        readonly List<Selectable> _gearSwatches = new List<Selectable>();  // bouton « S'équiper » (rangée, après la liste)
        readonly Button[] _gearViewBtns = new Button[4];                   // bascule de vue : pilote entier, tenue, voile (v18), accessoires (v20)
        static readonly GearShot[] GearViewShots = { GearShot.Pilot, GearShot.Outfit, GearShot.Wing, GearShot.Accessories };
        /// <summary>Vue choisie à la main (null : celle de la catégorie) ; remise à zéro en changeant de catégorie.</summary>
        GearShot? _gearViewPick;
        TextMeshProUGUI _gearName;
        /// <summary>Article sélectionné (essayé dans l'aperçu) ; la sélection ne l'équipe pas : c'est « S'équiper ».</summary>
        string _gearSel;
        GearPreview _stage;
        RectTransform _gearContent;
        ScrollRect _gearScroll;
        Scrollbar _gearBar;
        MissionsMenu _missions;
        TextMeshProUGUI _gearWeight, _gearNorm, _gearPerf, _gearMsg, _gearHint, _gearCollection;
        Button _gearUnder;   // v20 : voile vue de dessous / de dessus

        void BuildGear(RectTransform page)
        {
            _gearPage = page;
            _stage = GearPreview.Get("menu", StageOrigin, StageW, StageH, _owner.Cam);
            // Gauche : grand aperçu du pilote équipé (la voile quand la catégorie est la voile).
            // Gauche (v19) : boutons de vue et nom de l'article AU-DESSUS de l'image ; légendes sur des pastilles sombres dedans.
            var image = GearPreviewInput.Create(page, _stage);
            UiKit.Place(image.rectTransform, TL, TL, V(0f, 66f), new Vector2(ColW, 300f));
            // v20 : quatre vues dans la largeur de la colonne (pilote, tenue, voile, accessoires) ; « Dessous » à droite du nom.
            // Au-delà de 100 % (v20) : largeurs qui tiennent le libellé à 16 px (lisible), sans débordement.
            bool s = Stacked;
            string[] viewKeys = { s ? "GEAR_VIEW_WHOLE_SHORT" : "GEAR_VIEW_WHOLE", "GEAR_VIEW_OUTFIT", "GEAR_VIEW_WING", "GEAR_VIEW_ACC" };   // v25 : « Pilote » seul au-delà de 100 %
            // v25 : à 150 % les quatre onglets ont la même largeur à peu près (« Voile » était deux fois plus étroit).
            float[] viewW = s ? new[] { 72f, 88f, 72f, 152f } : new[] { 104f, 84f, 84f, 100f };   // v24 : « Accessoires » tient sur une ligne à 150 %
            float vx = s ? 0f : 8f, vgap = 4f;
            for (int i = 0; i < viewKeys.Length; i++)
            {
                int idx = i;
                _gearViewBtns[i] = Btn(page, viewKeys[i], V(vx, 4f), new Vector2(viewW[i], 28f), s ? 15f : 13f, false, () => PickGearView(GearViewShots[idx]));
                UiKit.Shrinkable(_gearViewBtns[i].GetComponentInChildren<TextMeshProUGUI>(), 0.85f);   // v25 : une ligne ; taille lisible
                vx += viewW[i] + vgap;
            }
            _gearName = UiKit.Label(page, "Nom de l'article", "", 17f, UiKit.Gold, TextAlignmentOptions.MidlineLeft, TL, TL, V(14f, 36f), new Vector2(236f, 26f), true);
            UiKit.Shrinkable(_gearName, 0.6f);   // v25 : le nom tient sur une ligne (« Coloris d'origine » passait sur deux)
            _gearUnder = UiKit.Button(page, "", 13f, TL, TL, V(262f, 36f), new Vector2(138f, 26f), ToggleGearUnder);
            // Légendes sur des pastilles sombres (lisibles sur la voile comme sur le fond) : poids du sac en haut, commandes en bas.
            UiKit.Box(page, "Pastille poids", UiKit.InsetFill, TL, TL, V(8f, 74f), new Vector2(250f, 26f), UiKit.Rounded);
            _gearWeight = UiKit.Label(page, "Poids du sac", "", 13f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, TL, TL, V(16f, 77f), new Vector2(240f, 20f));
            UiKit.Box(page, "Pastille commandes", UiKit.InsetFill, TL, TL, V(8f, 334f), new Vector2(380f, 26f), UiKit.Rounded);
            _gearHint = UiKit.Label(page, "Indice apercu", "", 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(16f, 337f), new Vector2(372f, 20f));
            UiKit.Shrinkable(_gearHint, 0.6f);   // v24 : à 150 % la légende reste sur une ligne dans sa pastille
            _texts.Add((_gearHint, "PREVIEW_HINT"));

            // Droite : titre, catégories, liste (possédé seulement), coloris, fiche, message.
            Heading(page, "GEAR_TITLE", Col2, 0f, ColW);
            // Compteur de collection (v20) : articles achetables possédés sur le total, tous rayons confondus.
            _gearCollection = UiKit.Label(page, "Collection", "", 14f, UiKit.Soft, TextAlignmentOptions.MidlineRight, TL, TL, V(Col2 + ColW - 200f, 2f), new Vector2(200f, 22f));
            for (int i = 0; i < GearCatKeys.Length; i++)
            {
                int idx = i;
                var b = Btn(page, GearCatKeys[i], V(Col2, 38f), new Vector2(GearCatW, 28f), 12f, false, () => SetGearCat((GearCat)idx));
                _gearCatBtns[i] = b;
                _gearCatBars[i] = UiKit.Box(b.transform, "Soulignement", UiKit.Gold, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(GearCatW, 3f), UiKit.Pixel);
            }
            LayoutGearCats();
            // Fiche (norme, performances, message) : à 100 % sous « S'équiper » ; au-delà, dans une zone défilante.
            RectTransform detail = page;
            Vector2 pN = V(Col2, 300f), pP = V(Col2, 318f), pM = V(Col2, 338f);
            if (s)
            {
                detail = ScrollZone(page, Col2, GearSwatchYStacked + 40f, ColW, 362f - (GearSwatchYStacked + 40f), 138f);   // v25 : tient sans défiler
                pN = V(0f, 0f); pP = V(0f, 58f); pM = V(0f, 116f);
            }
            _gearNorm = UiKit.Paragraph(detail, "Fiche", 14f, UiKit.Soft, TL, TL, pN, ColW);
            _gearNorm.lineSpacing = -2f;
            _gearPerf = UiKit.Paragraph(detail, "Fiche 2", 14f, UiKit.Soft, TL, TL, pP, ColW);
            _gearPerf.lineSpacing = -2f;
            _gearMsg = UiKit.Label(detail, "Message", "", 14f, Warn, TextAlignmentOptions.MidlineLeft, TL, TL, pM, new Vector2(ColW, 22f));
            if (s)
            {
                _gearNorm.rectTransform.sizeDelta = new Vector2(ColW, 54f);
                _gearPerf.rectTransform.sizeDelta = new Vector2(ColW, 54f);
            }

            // Liste des articles possédés : zone défilante (molette, glisser, suivi du focus clavier).
            float listH = s ? 68f : GearListH;   // au-delà de 100 % : liste de deux rangées (v25 : la fiche tient sous « S'équiper »)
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
                    rt.anchoredPosition = V(Col2 + x, y);
                    rt.sizeDelta = new Vector2(w, 28f);
                }
                if (_gearCatBars[i] != null) _gearCatBars[i].rectTransform.sizeDelta = new Vector2(w, 3f);
            }
        }

        void ToggleGearUnder()
        {
            _stage.SetUnder(!_stage.Under);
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
                UiKit.Tint(_gearCatBtns[i], on ? TabActive : UiKit.ButtonIdle, on ? TabActiveHigh : UiKit.ButtonHigh, UiKit.ButtonPress);
                _gearCatBars[i].color = on ? UiKit.Gold : Color.clear;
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
                    AddItem(i, "●  " + Loc.Get(ShopCatalog.Get(id).NameKey) + "  ·  " + Loc.Get("SHOP_ACTIVE"), () => Note(Loc.Get(ShopCatalog.Get(id).DescKey), Good));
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
                        AddItem(i++, GearLook.ArticleName(id), () => SelectGear(article), id == sel, inv.Worn(slot) == id);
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
                    AddItem(i, GearLook.ArticleName(id), () => SelectGear(id), id == sel, inv.Worn(ShopCatalog.SlotOf(id)) == id);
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
            for (int i = 0; i < _gearViewBtns.Length; i++)
            {
                bool on = GearViewShots[i] == shot;
                if (_gearViewBtns[i] != null) UiKit.Tint(_gearViewBtns[i], on ? TabActive : UiKit.ButtonIdle, on ? TabActiveHigh : UiKit.ButtonHigh, UiKit.ButtonPress);
            }
            // Légende : commandes, et l'envergure réelle de la voile (la règle au sol la montre à l'échelle).
            UiKit.SetText(_gearHint, Loc.Get("PREVIEW_HINT") + (_stage.WingSpan > 0f ? "  ·  " + Loc.F("GEAR_SPAN", Dec(_stage.WingSpan, 1)) : ""));
            // « Dessous » : seulement avec la voile (v20), libellé selon le côté montré.
            if (_gearUnder != null)
            {
                _gearUnder.gameObject.SetActive(GearShotNow() == GearShot.Wing);
                UiKit.SetText(_gearUnder.GetComponentInChildren<TextMeshProUGUI>(), Loc.Get(_stage.Under ? "GEAR_VIEW_TOP" : "GEAR_VIEW_UNDER"));
            }
            UiKit.SetText(_gearWeight, inv.Mode == InventoryMode.Backpack
                ? Loc.F("GEAR_WEIGHT", Dec(inv.PackKg(), 1), (int)Inventory.MaxPackKg)
                : Loc.Get("GEAR_WEIGHT_FREE"));

            // Navigation : catégories (gauche-droite ; haut : onglet ; bas : liste), liste en colonne, puis coloris en rangée.
            var catBtn = _gearCatBtns[(int)_gearCat];
            UiKit.Column(_gearItems, catBtn);
            _gearContent.sizeDelta = new Vector2(GearListW, Mathf.Max(1, _gearItems.Count) * GearItemStep);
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
            => cat == GearCat.Harness ? new[] { ShopSlot.Harness, ShopSlot.Rescue } : new[] { SlotOf(cat) };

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

        void AddItem(int index, string label, Action onClick, bool selected = false, bool equipped = false)
        {
            float y = index * GearItemStep;   // dans la liste défilante
            var b = UiKit.Button(_gearContent, label, 15f, TL, TL, V(0f, y), new Vector2(GearListW, GearItemH), onClick, TextAlignmentOptions.MidlineLeft);
            UiKit.AddScrollFollow(b, _gearScroll);
            var text = b.GetComponentInChildren<TextMeshProUGUI>();
            text.margin = new Vector4(14f, 0f, equipped ? 96f : 8f, 0f);
            UiKit.Shrinkable(text, 0.8f);   // v25 : une ligne par article à 150 %, taille lisible (plancher 80 %)
            text.textWrappingMode = TextWrappingModes.NoWrap;      // v25 : jamais de seconde ligne coupée sous la rangée
            text.overflowMode = TextOverflowModes.Ellipsis;        // ... le reste du nom devient « … »
            // Ligne sélectionnée : surlignée (l'aperçu et la fiche la montrent). Porté : badge « Équipé », à droite.
            if (selected) UiKit.Tint(b, TabActive, TabActiveHigh, UiKit.ButtonPress);
            if (equipped)
                _gearWidgets.Add(UiKit.Label(b.transform, "Badge équipé", Loc.Get("SHOP_WORN_NOW"), 13f, Good, TextAlignmentOptions.MidlineRight,
                                             new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(110f, 22f), true).gameObject);
            _gearWidgets.Add(b.gameObject);
            _gearItems.Add(b);
        }

        /// <summary>Cadrage de l'aperçu : la vue choisie à la main, sinon la voile (catégorie voile) ou le pilote entier.</summary>
        GearShot GearShotNow() => _gearViewPick ?? (_gearCat == GearCat.Wing ? GearShot.Wing
                                                    : _gearCat == GearCat.Accessory ? GearShot.Accessories
                                                    : _gearCat == GearCat.Harness ? GearShot.Harness : GearShot.Pilot);   // v23 : sellette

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
            var b = UiKit.Button(_gearPage, Loc.Get("SHOP_EQUIP"), 15f, TL, TL, V(Col2, Stacked ? GearSwatchYStacked : GearSwatchY), new Vector2(ColW, 34f),
                                 () => EquipItem(article), TextAlignmentOptions.Center);
            b.interactable = !worn;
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

        // ------------------------------------------------------------------
        // Météo : réglages à gauche, bulletin en direct à droite
        // ------------------------------------------------------------------

        void BuildWeather(RectTransform page)
        {
            Card(page, 0f, 0f, 280f, 64f);
            CardLabel(page, 0f, 0f, 280f, "MENU_WEATHER");
            _preset = new UiKit.Picker(page, TL, TL, V(14f, 26f), 252f, new[] { "" }, 0, i => ApplyWeather(i, GameSettings.WeatherHour, GameSettings.WeatherDynamic, GameSettings.WeatherSeed));
            Card(page, 0f, 72f, 280f, 64f);
            CardLabel(page, 0f, 72f, 280f, "MENU_WX_HOUR");
            _hour = new UiKit.Picker(page, TL, TL, V(14f, 98f), 252f, new[] { "" }, 0, i => ApplyWeather(GameSettings.WeatherIndex, GameSettings.Hours[i], GameSettings.WeatherDynamic, GameSettings.WeatherSeed));
            _wxDynamic = Wrap(UiKit.ToggleRow(page, "", 16f, V(0f, 144f), 280f, GameSettings.WeatherDynamic, on => ApplyWeather(GameSettings.WeatherIndex, GameSettings.WeatherHour, on, GameSettings.WeatherSeed), 64f));
            _newDay = Btn(page, "MENU_WX_NEW_DAY", V(0f, 220f), new Vector2(280f, 40f), 15f, false,
                          () => ApplyWeather(GameSettings.WeatherIndex, GameSettings.WeatherHour, GameSettings.WeatherDynamic, GameSettings.WeatherSeed + 1));

            // Bulletin : encart sombre, zone défilante et barre de défilement.
            UiKit.Box(page, "Encart bulletin", UiKit.InsetFill, TL, TL, V(304f, 0f), new Vector2(524f, ContentH));
            var viewport = UiKit.Obj(page, "Bulletin", TL, TL, V(318f, 14f), new Vector2(480f, 334f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            _bulletinContent = UiKit.Obj(viewport, "Contenu", TL, TL, Vector2.zero, new Vector2(480f, 334f));
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            ConfigureScroll(sr, _bulletinContent, viewport, 26f);
            UiKit.Box(page, "Fondu bulletin", PanelBase, TL, TL, V(318f, 14f + 334f - 44f), new Vector2(480f, 44f), UiKit.Fade);
            _bulletinBar = UiKit.VScrollbar(page, "Defilement bulletin", TL, TL, V(808f, 14f), new Vector2(6f, 334f));
            sr.verticalScrollbar = _bulletinBar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            _bulletinText = UiKit.Paragraph(_bulletinContent, "Texte", 15f, UiKit.Soft, TL, TL, new Vector2(10f, -8f), 458f);
            _bulletinText.lineSpacing = -2f;

            UiKit.Column(new Selectable[] { _preset.Button, _hour.Button, _wxDynamic.Button, _newDay }, _tabButtons[(int)Tab.Weather]);
            UiKit.LinkSide(_newDay, _bulletinBar);
            _firstOf[(int)Tab.Weather] = _preset.Button;
        }

        // ------------------------------------------------------------------
        // Pilotage
        // ------------------------------------------------------------------

        void BuildFlight(RectTransform page)
        {
            // Au-delà de 100 % (v20) : une colonne pleine largeur ; les commandes passent sous les aides et le son.
            bool s = Stacked;
            float fw = s ? FullW : ColW, x2 = s ? 0f : Col2, y2 = s ? 352f : 0f;
            _cw = fw;
            Heading(page, "MENU_SEC_FLIGHT", 0f, 0f, fw);
            _accessible = Wrap(UiKit.ToggleRow(page, "", 16f, V(0f, 34f), fw, GameSettings.AccessibleFlight, on => GameSettings.SetAccessible(on), 64f));
            _incidents = Wrap(UiKit.ToggleRow(page, "", 16f, V(0f, 106f), fw, GameSettings.Incidents, on => GameSettings.SetIncidents(on), 64f));
            Heading(page, "MENU_SEC_SOUND", 0f, 184f, fw);
            Card(page, 0f, 218f, fw, 64f);
            CardLabel(page, 0f, 218f, fw, "MENU_VARIO");
            _varioValue = CardValue(page, 0f, 218f, fw);
            _vario = UiKit.Slider(page, TL, new Vector2(0f, 0.5f), V(14f, 218f + 46f), new Vector2(fw - 28f, 22f), GameSettings.VarioVolume,
                                  v => GameSettings.SetVarioVolume(v));
            _varioTest = Btn(page, "MENU_VARIO_TEST", V(0f, 294f), new Vector2(200f, 38f), 15f, false, () => VarioTestRequested?.Invoke());
            _testCoins = Btn(page, "MENU_TEST_COINS", V(212f, 294f), new Vector2(188f, 38f), 12f, false, () => TestCoinsRequested?.Invoke());
            UiKit.Shrinkable(_testCoins.GetComponentInChildren<TextMeshProUGUI>(), 0.7f);   // v24 : « Modo prueba: +50 monedas » tient dans son bouton
            _testCoins.gameObject.SetActive(TestToolsEnabled);
            UiKit.LinkSide(_varioTest, _testCoins);
            UiKit.Column(new Selectable[] { _accessible.Button, _incidents.Button, _vario, _varioTest }, _tabButtons[(int)Tab.Flight]);
            _firstOf[(int)Tab.Flight] = _accessible.Button;

            // Commandes (manette et clavier) : tableau complet par contexte (à pied, au sol, en vol, menus, compétition),
            // dans une zone à défilement ; la hauteur de chaque carte suit son texte (LayoutControls).
            Heading(page, "MENU_SEC_CONTROLS", x2, y2, fw);
            _controlsContent = ControlsView(page, x2, y2 + 34f, fw, 328f);
            ControlCard("MENU_CTRL_WALK", "MENU_CONTROLS");
            ControlCard("MENU_CTRL_GROUND", "MENU_CONTROLS_GROUND");
            ControlCard("MENU_CTRL_AIR", "MENU_CONTROLS_FLIGHT");
            ControlCard("MENU_CTRL_MENUS", "MENU_CONTROLS_MENUS");
            ControlCard("MENU_CTRL_COMP", "MENU_CONTROLS_COMP");
            LayoutControls();
        }

        /// <summary>Zone défilante d'une partie de page (barre à droite) ; renvoie son contenu, de hauteur `contentH`.</summary>
        RectTransform ScrollZone(RectTransform page, float x, float y, float w, float h, float contentH)
        {
            var viewport = UiKit.Obj(page, "Zone défilante", TL, TL, V(x, y), new Vector2(w - 8f, h));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            var content = UiKit.Obj(viewport, "Contenu défilant", TL, TL, Vector2.zero, new Vector2(w - 8f, contentH));
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.viewport = viewport;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 24f;
            sr.verticalScrollbar = UiKit.VScrollbar(page, "Defilement zone", TL, TL, V(x + w - 6f, y), new Vector2(6f, h));
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        /// <summary>Au-delà de 100 % (v20) : la page défile dans sa zone (barre à droite) ; sinon, la page elle-même.
        /// Renvoie le contenu à remplir (sa hauteur `contentH` règle la plage de défilement).</summary>
        RectTransform PageArea(RectTransform page, float contentH, bool scrollAtFullSize = false, float viewH = ContentH)
        {
            // v23 : les Réglages défilent aussi à 100 % (deux colonnes, pleine largeur de la carte) : les cartes du bas
            // (mini-carte, nom du pilote, code secret) sortaient du cadre. Barre dans la marge du panneau.
            bool narrow = !Stacked && scrollAtFullSize;
            if (!Stacked && !narrow) return page;
            float viewW = narrow ? ContentW : ContentW - 12f;
            var viewport = UiKit.Obj(page, "Zone défilante", TL, TL, Vector2.zero, new Vector2(viewW, viewH));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            var content = UiKit.Obj(viewport, "Contenu défilant", TL, TL, Vector2.zero, new Vector2(narrow ? ContentW : FullW, contentH));
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.viewport = viewport;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 30f;
            sr.verticalScrollbar = UiKit.VScrollbar(page, "Défilement page", TL, TL, narrow ? V(ContentW + 4f, 0f) : V(ContentW - 6f, 0f), new Vector2(6f, viewH));
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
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
            var bg = UiKit.Box(_controlsContent, "Carte commandes", UiKit.CardFill, TL, TL, Vector2.zero, new Vector2(_cw - 10f, 40f));
            var title = UiKit.Label(_controlsContent, "Titre commandes", "", 16f, Head, TextAlignmentOptions.MidlineLeft, TL, TL, Vector2.zero, new Vector2(_cw - 38f, 22f));
            _texts.Add((title, titleKey));
            var body = UiKit.Paragraph(_controlsContent, "Texte commandes", 15f, new Color(1f, 1f, 1f, 0.92f), TL, TL, Vector2.zero, _cw - 38f);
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
                Place(c.Title, 12f, y + 8f, _cw - 34f, 22f);
                Place(c.Body, 12f, y + 30f, _cw - 38f, bodyH + 4f);
                y += h + 8f;
            }
            _controlsContent.sizeDelta = new Vector2(_cw - 10f, Mathf.Max(y, 328f));
        }

        static void Place(Component c, float x, float y, float w, float h)
        {
            var rt = (RectTransform)c.transform;
            rt.anchoredPosition = V(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------------------------
        // Réglages : jeu à gauche, affichage et commandes à droite
        // ------------------------------------------------------------------

        /// <summary>Position d'une carte des Réglages : deux colonnes à 100 % (grille d'origine) ; une colonne au-delà (v20).</summary>
        static (float X, float Y, float W, float H) SettingsSlot(string key, bool s)
        {
            float F = s ? FullW : ColW, Hf = s ? FullW : 196f, Sx = s ? 0f : ColW - 196f, C2 = s ? 0f : Col2;
            switch (key)
            {
                case "speed":   return (0f, 0f, F, 64f);
                case "fatigue": return (0f, 72f, F, 64f);
                case "bag":     return (0f, 144f, F, 64f);
                case "sens":    return s ? (0f, 216f, F, 64f) : (0f, 216f, Hf, 64f);
                case "pilot":   return s ? (0f, 288f, F, 64f) : (Sx, 216f, Hf, 64f);
                case "hud":     return s ? (0f, 360f, F, 64f) : (0f, 288f, Hf, 64f);
                case "save":    return s ? (0f, 432f, F, 64f) : (Sx, 288f, Hf, 64f);
                case "quality": return s ? (0f, 504f, F, 64f) : (C2, 0f, F, 64f);
                case "wind":    return s ? (0f, 576f, F, 64f) : (C2, 72f, Hf, 64f);
                case "lang":    return s ? (0f, 648f, F, 64f) : (C2 + Sx, 72f, Hf, 64f);
                case "ips":     return s ? (0f, 720f, F, 64f) : (C2, 144f, Hf, 64f);
                case "gamemusic":   return s ? (0f, 1038f, F, 64f) : (C2, 370f, ColW, 64f);     // v25 : musique en vol (désactivée par défaut)
                case "gamemusicvol": return s ? (0f, 1110f, F, 74f) : (C2, 442f, ColW, 74f);
                case "minimap":     return s ? (0f, 1192f, F, 64f) : (0f, 504f, ColW, 64f);     // v22
                case "minimapnorth": return s ? (0f, 1264f, F, 64f) : (0f, 576f, ColW, 64f);
                case "pilotname":   return s ? (0f, 1336f, F, 74f) : (0f, 648f, ColW, 74f);
                case "secretcode":  return s ? (0f, 1422f, F, 104f) : (0f, 734f, ColW, 104f);   // v23
                case "fov":     return s ? (0f, 792f, F, 64f) : (C2, 216f, F, 64f);
                case "master":  return s ? (0f, 864f, F, 74f) : (C2, 288f, Hf, 74f);
                default:        return s ? (0f, 946f, F, 74f) : (C2 + Sx, 288f, Hf, 74f);   // ambience
            }
        }

        void BuildSettings(RectTransform page)
        {
            bool s = Stacked;
            // Colonne gauche (100 %) : jeu, interface en vol, sensibilité, poids, sauvegarde. Au-delà : une colonne.
            var c = SettingsSlot("speed", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_WALK_SPEED");
            _speed = new UiKit.Picker(page, TL, TL, V(c.X + 14f, c.Y + 26f), c.W - 28f, new[] { "" }, 0, i => GameSettings.SetWalkSpeed(i));
            c = SettingsSlot("fatigue", s);
            _fatigue = Wrap(UiKit.ToggleRow(page, "", 16f, V(c.X, c.Y), c.W, GameSettings.Fatigue, on => GameSettings.SetFatigue(on), 64f));
            c = SettingsSlot("bag", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_BAG");
            _bag = new UiKit.Picker(page, TL, TL, V(c.X + 14f, c.Y + 26f), c.W - 28f, new[] { "" }, 0, i => GameSettings.SetBag(i));
            c = SettingsSlot("sens", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_SENSITIVITY");
            _sensValue = UiKit.Label(page, "Valeur", "", 15f, UiKit.Soft, TextAlignmentOptions.MidlineRight, TL, TL, V(c.X + c.W - 14f - 52f, c.Y + 42f), new Vector2(52f, 26f), false);
            _sens = UiKit.Slider(page, TL, new Vector2(0f, 0.5f), V(c.X + 14f, c.Y + 46f), new Vector2(c.W - 28f - 60f, 22f), (GameSettings.LookSensitivity - 0.5f) / 1.5f,
                                 v => GameSettings.SetLookSensitivity(0.5f + v * 1.5f));
            // Poids du pilote nu (v18) : entre dans la masse en vol et la plage de PTV (le matériel s'y ajoute).
            c = SettingsSlot("pilot", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_PILOT_KG");
            _pilotKg = new UiKit.Picker(page, TL, TL, V(c.X + 14f, c.Y + 26f), c.W - 28f, new[] { "" }, 0, i => GameSettings.SetPilotKgIndex(i));
            c = SettingsSlot("hud", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_HUD");
            _hud = new UiKit.Picker(page, TL, TL, V(c.X + 14f, c.Y + 26f), c.W - 28f, new[] { "" }, 0, i => GameSettings.SetHudMode(i));
            // Sauvegarde (v19) : carte « Dernière sauvegarde » ; un clic ouvre « Sauvegarde et progression ».
            c = SettingsSlot("save", s);
            _saveCard = UiKit.Button(page, "", 15f, TL, TL, V(c.X, c.Y), new Vector2(c.W, c.H), OpenSave, TextAlignmentOptions.TopLeft);
            _texts.Add((_saveCard.GetComponentInChildren<TextMeshProUGUI>(), "SAVE_CARD"));
            _saveValue = UiKit.Label(_saveCard.transform, "Valeur", "", 16f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, TL, TL, V(12f, 34f), new Vector2(c.W - 24f, 26f));

            // Colonne droite (100 %) : affichage et son. Au-delà : la suite de la colonne unique.
            c = SettingsSlot("quality", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "GFX_PRESET");
            _quality = new UiKit.Picker(page, TL, TL, V(c.X + 14f, c.Y + 26f), s ? c.W - 150f : 236f, new[] { "" }, 0, i => GameSettings.SetQuality(i));
            _displayBtn = UiKit.Button(page, "", 16f, TL, TL, V(c.X + (s ? c.W - 136f : 260f), c.Y + 26f), new Vector2(126f, 36f), OpenDisplay, TextAlignmentOptions.Center);
            _texts.Add((_displayBtn.GetComponentInChildren<TextMeshProUGUI>(), "GFX_OPEN"));
            c = SettingsSlot("wind", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_WIND_UNIT");
            _windUnit = new UiKit.Picker(page, TL, TL, V(c.X + 14f, c.Y + 26f), c.W - 28f, new[] { "" }, 0, i => GameSettings.SetWindKmh(i == 0));
            c = SettingsSlot("lang", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_LANGUAGE");
            _lang = new UiKit.Picker(page, TL, TL, V(c.X + 14f, c.Y + 26f), c.W - 28f, Loc.Names, Loc.LangIndex, i => GameSettings.SetLanguage(i));
            c = SettingsSlot("ips", s);
            _ips = Wrap(UiKit.ToggleRow(page, "", 15f, V(c.X, c.Y), c.W, GameSettings.ShowIps, on => GameSettings.SetShowIps(on), 64f));
            c = SettingsSlot("fov", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_FOV");
            _fovValue = CardValue(page, c.X, c.Y, c.W);
            _fov = UiKit.Slider(page, TL, new Vector2(0f, 0.5f), V(c.X + 14f, c.Y + 46f), new Vector2(c.W - 28f, 22f), (GameSettings.FirstPersonFov - 75f) / 45f,
                                v => GameSettings.SetFirstPersonFov(75f + v * 45f));
            // Son, en bas : volume général et ambiance (côte à côte à 100 %).
            c = SettingsSlot("master", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_VOL_MASTER");
            // v20 : valeur sur la ligne du curseur (à droite), libellé en haut : rien ne se chevauche dans une langue longue.
            _masterValue = UiKit.Label(page, "Valeur", "", 15f, UiKit.Soft, TextAlignmentOptions.MidlineRight, TL, TL, V(c.X + c.W - 14f - 52f, c.Y + 42f), new Vector2(52f, 26f), false);
            _master = UiKit.Slider(page, TL, new Vector2(0f, 0.5f), V(c.X + 14f, c.Y + 46f), new Vector2(c.W - 28f - 60f, 22f), GameSettings.MasterVolume,
                                   v => GameSettings.SetMasterVolume(v));
            c = SettingsSlot("ambience", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_VOL_AMBIENCE");
            _ambienceValue = UiKit.Label(page, "Valeur", "", 15f, UiKit.Soft, TextAlignmentOptions.MidlineRight, TL, TL, V(c.X + c.W - 14f - 52f, c.Y + 42f), new Vector2(52f, 26f), false);
            _ambience = UiKit.Slider(page, TL, new Vector2(0f, 0.5f), V(c.X + 14f, c.Y + 46f), new Vector2(c.W - 28f - 60f, 22f), GameSettings.AmbienceVolume,
                                     v => GameSettings.SetAmbienceVolume(v));
            // v25 : musique d'accompagnement en vol (désactivée par défaut) et son volume propre.
            c = SettingsSlot("gamemusic", s);
            _gameMusic = UiKit.ToggleRow(page, "", 15f, V(c.X, c.Y), c.W, GameSettings.GameMusic, on => GameSettings.SetGameMusic(on), 64f);
            c = SettingsSlot("gamemusicvol", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "MENU_GAME_MUSIC_VOL");
            _gameMusicValue = CardValue(page, c.X, c.Y, c.W);
            _gameMusicVol = UiKit.Slider(page, TL, new Vector2(0f, 0.5f), V(c.X + 14f, c.Y + 46f), new Vector2(c.W - 28f - 60f, 22f), GameSettings.GameMusicVolume,
                                         v => GameSettings.SetGameMusicVolume(v));

            // v22 : mini-carte (J) et nom du pilote, sous le son (une colonne) ou sous la colonne gauche.
            c = SettingsSlot("minimap", s);
            _miniMap = UiKit.ToggleRow(page, "", 15f, V(c.X, c.Y), c.W, GameSettings.MiniMapOn, on => GameSettings.SetMiniMapOn(on), 64f);
            c = SettingsSlot("minimapnorth", s);
            _miniNorth = UiKit.ToggleRow(page, "", 15f, V(c.X, c.Y), c.W, GameSettings.MiniMapNorth, on => GameSettings.SetMiniMapNorth(on), 64f);
            c = SettingsSlot("pilotname", s);
            Card(page, c.X, c.Y, c.W, c.H);
            CardLabel(page, c.X, c.Y, c.W, "PILOT_NAME");
            _pilotName = PilotCreation.MakeNameField(page, V(c.X + 14f, c.Y + 28f), new Vector2(c.W - 28f, 36f), Loc.Get("PILOT_NAME_PLACEHOLDER"));
            _pilotName.text = PlayerInventory.Shared.PilotName;
            _pilotName.onEndEdit.AddListener(CommitPilotName);
            c = SettingsSlot("secretcode", s);
            BuildSecretCard(page, c.X, c.Y, c.W, c.H);

            // v24 : la page défile (une colonne à 100 % et au-delà) : le focus clavier et manette fait défiler jusqu'à l'élément.
            var pageScroll = page.parent != null ? page.parent.GetComponent<ScrollRect>() : null;
            if (pageScroll != null)
                foreach (var item in new Selectable[] { _speed.Button, _fatigue.Button, _bag.Button, _sens, _pilotKg.Button, _hud.Button, _saveCard,
                                                        _quality.Button, _displayBtn, _windUnit.Button, _lang.Button, _ips.Button, _fov,
                                                        _master, _ambience, _gameMusic.Button, _gameMusicVol, _miniMap.Button, _miniNorth.Button, _pilotName, _secretField, _secretOk })
                    UiKit.AddScrollFollow(item, pageScroll);
            if (s)
            {
                // Une colonne : la navigation suit l'ordre de lecture (haut en bas).
                UiKit.Column(new Selectable[] { _speed.Button, _fatigue.Button, _bag.Button, _sens, _pilotKg.Button, _hud.Button, _saveCard,
                                                _quality.Button, _windUnit.Button, _lang.Button, _ips.Button, _fov, _master, _ambience,
                                                _gameMusic.Button, _gameMusicVol, _miniMap.Button, _miniNorth.Button, _pilotName, _secretField, _secretOk },
                             _tabButtons[(int)Tab.Settings]);
                _firstOf[(int)Tab.Settings] = _speed.Button;
                return;
            }
            UiKit.Column(new Selectable[] { _speed.Button, _fatigue.Button, _bag.Button, _sens, _hud.Button }, _tabButtons[(int)Tab.Settings]);
            UiKit.LinkSide(_sens, _pilotKg.Button);
            UiKit.Column(new Selectable[] { _quality.Button, _windUnit.Button, _fov, _master }, _tabButtons[(int)Tab.Settings]);
            UiKit.Column(new Selectable[] { _miniMap.Button, _miniNorth.Button, _pilotName, _secretField }, _saveCard);
            UiKit.LinkSide(_secretField, _secretOk);
            UiKit.LinkSide(_master, _ambience);
            UiKit.Column(new Selectable[] { _gameMusic.Button, _gameMusicVol }, _ambience);   // v25
            var navAmb = _ambience.navigation;
            navAmb.mode = Navigation.Mode.Explicit;
            navAmb.selectOnUp = _fov;
            _ambience.navigation = navAmb;
            // Liens horizontaux : les cartes d'une même ligne se suivent.
            UiKit.LinkSide(_speed.Button, _quality.Button);
            UiKit.LinkSide(_quality.Button, _displayBtn);
            UiKit.LinkSide(_fatigue.Button, _windUnit.Button);
            UiKit.LinkSide(_windUnit.Button, _lang.Button);
            UiKit.LinkSide(_bag.Button, _ips.Button);
            UiKit.LinkSide(_pilotKg.Button, _fov);
            UiKit.LinkSide(_hud.Button, _saveCard);
            UiKit.Link(_saveCard, _pilotKg.Button, null, _hud.Button, _master);
            _firstOf[(int)Tab.Settings] = _speed.Button;
        }

        static void ApplyWeather(int index, float hour, bool dynamic, int seed) => GameSettings.SetWeather(index, hour, dynamic, seed);

        /// <summary>Carte « Code secret » (v23) : champ et « Valider ». Le résultat s'écrit sous le champ ; l'invite ne donne
        /// aucun indice (« Il existe des codes secrets… »).</summary>
        void BuildSecretCard(RectTransform page, float x, float y, float w, float h)
        {
            Card(page, x, y, w, h);
            CardLabel(page, x, y, w, "SECRET_CODE");
            _secretField = PilotCreation.MakeNameField(page, V(x + 14f, y + 30f), new Vector2(w - 28f - 112f, 36f), Loc.Get("SECRET_CODE_PLACEHOLDER"));
            // v25.3 : Entrée pendant la saisie valide le code, puis le champ reste en saisie (un code faux se corrige sans
            // nouvel appui). Entrée sur un champ seulement sélectionné : il passe en saisie, sans valider.
            _secretField.onSubmit.AddListener(_ =>
            {
                if (!_secretField.isFocused) return;
                CommitSecretCode();
                _secretField.ActivateInputField();
            });
            _secretOk = UiKit.Button(page, "", 16f, TL, TL, V(x + w - 14f - 100f, y + 30f), new Vector2(100f, 36f), CommitSecretCode);
            _texts.Add((_secretOk.GetComponentInChildren<TextMeshProUGUI>(), "SECRET_CODE_OK"));
            _secretStatus = UiKit.Label(page, "Message", "", 15f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, TL, TL, V(x + 14f, y + 76f), new Vector2(w - 28f, 20f));
            UiKit.SetText(_secretStatus, Loc.Get("SECRET_CODE_HINT"));
            _texts.Add((_secretStatus, "SECRET_CODE_HINT"));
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
                default: text = Loc.Get("SECRET_CODE_UNKNOWN"); break;
            }
            UiKit.SetText(_secretStatus, text);
            bool accepted = r == SecretCodeResult.Bicycle || r == SecretCodeResult.AlreadyUsed || r == SecretCodeResult.Coins || r == SecretCodeResult.Rainbow;
            _secretStatus.color = accepted ? Good : Warn;
            if (accepted) _secretField.text = "";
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

        // ------------------------------------------------------------------
        // Navigation clavier et manette : onglets, en-tête, colonnes
        // ------------------------------------------------------------------

        void UpdateNav()
        {
            var current = _tabButtons[(int)_tab];
            var first = _firstOf[(int)_tab];
            var resumeOrBulletin = _canResume ? (Selectable)_resume : _bulletin;
            for (int i = 0; i < TabCount; i++)
                UiKit.Link(_tabButtons[i], resumeOrBulletin, first, i > 0 ? _tabButtons[i - 1] : null, i < TabCount - 1 ? _tabButtons[i + 1] : null);
            UiKit.Link(_bulletin, null, current, null, _canResume ? (Selectable)_resume : _quit);
            if (_canResume) UiKit.Link(_resume, null, current, _bulletin, _quit);
            UiKit.Link(_quit, null, current, _canResume ? (Selectable)_resume : _bulletin, null);
            UiKit.Link(_titleBtn, null, current, _saveFooter, _glossBtn);
            UiKit.Link(_glossBtn, null, current, _titleBtn, null);
            UiKit.Link(_saveFooter, null, current, null, _titleBtn);
        }

        // ------------------------------------------------------------------
        // Ouverture, fermeture, onglets, textes
        // ------------------------------------------------------------------

        public void Open(bool canResume, Tab tab)
        {
            _canResume = canResume;
            if (!_open) _fade = 0f;
            _open = true;
            _stage = GearPreview.Get("menu", StageOrigin, StageW, StageH, _owner.Cam);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            HideQuitConfirm(false);
            Refresh();
            SetTab(tab);
            ApplyFade();
            // Clavier et manette : l'onglet courant reçoit le focus ; flèches pour naviguer, Entrée pour valider.
            var es = UiKit.Events;
            if (es != null) es.SetSelectedGameObject(_tabButtons[(int)tab].gameObject);
        }

        /// <summary>Musique du générique dans l'onglet Réglages (v25) : en boucle, en fondu à l'ouverture et à la fermeture
        /// du menu ou au changement d'onglet ; l'ambiance de la vallée reprend ensuite.</summary>
        TitleMusic _optionsMusic;

        void OptionsMusic(bool on)
        {
            if (on)
            {
                if (_optionsMusic == null) _optionsMusic = new GameObject("Musique des options").AddComponent<TitleMusic>();
                _optionsMusic.Play();
            }
            else _optionsMusic?.FadeOut(0.8f);
        }

        public void Close()
        {
            HideQuitConfirm(false);
            OptionsMusic(false);
            _open = false;
            _stage?.SetVisible(false);
            // L'aperçu peut avoir partagé les couleurs du pilote : l'équipement réel revient sur le pilote de la vallée.
            GearLook.Apply(PlayerInventory.Shared);
            var es = UiKit.Events;
            if (es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.transform.IsChildOf(_root))
                es.SetSelectedGameObject(null);
            _root.gameObject.SetActive(false);
        }

        public void SetTab(Tab tab)
        {
            _tab = tab;
            OptionsMusic(_open && tab == Tab.Settings);
            for (int i = 0; i < TabCount; i++)
            {
                bool on = i == (int)tab;
                _pages[i].gameObject.SetActive(on);
                UiKit.Tint(_tabButtons[i], on ? TabActive : UiKit.ButtonIdle, on ? TabActiveHigh : UiKit.ButtonHigh, UiKit.ButtonPress);
                _tabBars[i].color = on ? UiKit.Gold : Color.clear;
                _tabLabels[i].color = on ? UiKit.Soft : UiKit.Muted;
            }
            if (tab == Tab.Sites) RebuildSites();
            if (tab == Tab.Missions)
            {
                _missions.Refresh();
                _firstOf[(int)Tab.Missions] = _missions.FirstSelectable;
            }
            if (tab == Tab.Gear) RefreshGear();
            if (tab == Tab.Weather) RefreshBulletin();
            _stage?.SetVisible(_open && tab == Tab.Gear);
            UpdateNav();
        }

        /// <summary>Met à jour tous les textes et valeurs (langue, réglages).</summary>
        public void Refresh()
        {
            foreach (var (text, key) in _texts) UiKit.SetText(text, Loc.Get(key));
            UiKit.SetText(_subtitle, Loc.F("MENU_SUBTITLE", Loc.PlaceName(_owner.Region.Id, _owner.Region.Name)));
            RefreshFooterHelp();
            LayoutControls();
            RefreshWelcome();
            RefreshSaveCard();
            RefreshDisplay();
            _resume.gameObject.SetActive(_canResume);
            LayoutHeader();

            // Météo
            var presets = WeatherPreset.All();
            var names = new string[presets.Count];
            for (int i = 0; i < names.Length; i++) names[i] = Loc.Get(presets[i].NameKey);
            _preset.SetOptions(names, GameSettings.WeatherIndex);
            var hours = new string[GameSettings.Hours.Length];
            int hi = 0;
            for (int i = 0; i < hours.Length; i++)
            {
                float h = GameSettings.Hours[i];
                hours[i] = h < 0f ? Loc.Get("MENU_HOUR_PRESET") : ((int)h).ToString() + ":00";
                if (Mathf.Approximately(h, GameSettings.WeatherHour)) hi = i;
            }
            _hour.SetOptions(hours, hi);
            UiKit.Refresh(_wxDynamic);
            UiKit.SetText(_wxDynamic.Text, Loc.Get("MENU_WX_DYNAMIC"));

            // Pilotage
            UiKit.Refresh(_accessible);
            UiKit.SetText(_accessible.Text, Loc.Get("MENU_ACCESSIBLE"));
            UiKit.Refresh(_incidents);
            UiKit.SetText(_incidents.Text, Loc.Get("MENU_INCIDENTS"));
            _vario.Set(GameSettings.VarioVolume);
            UiKit.SetText(_varioValue, Percent(GameSettings.VarioVolume));

            // Réglages
            _speed.SetOptions(new[] { Loc.Get("SPEED_REAL"), Loc.Get("SPEED_FAST"), Loc.Get("SPEED_EXPRESS") }, GameSettings.WalkSpeedIndex);
            UiKit.Refresh(_fatigue);
            UiKit.SetText(_fatigue.Text, Loc.Get("MENU_FATIGUE"));
            _lang.SetOptions(Loc.Names, Loc.LangIndex);
            var qualities = new string[GameSettings.QualityKeys.Length];
            for (int i = 0; i < qualities.Length; i++) qualities[i] = Capitalize(Loc.Get(GameSettings.QualityKeys[i]));
            _quality.SetOptions(qualities, GameSettings.QualityMode);
            _bag.SetOptions(new[] { Loc.Get("MENU_BAG_SIMPLE"), Loc.F("MENU_BAG_LIMITED", (int)ChMickair.Sim.Inventory.MaxPackKg) }, GameSettings.BagMode);
            var pilotKgs = new string[GameSettings.PilotKgCount];
            for (int i = 0; i < pilotKgs.Length; i++) pilotKgs[i] = (GameSettings.PilotKgMin + i * GameSettings.PilotKgStep) + " kg";
            _pilotKg.SetOptions(pilotKgs, GameSettings.PilotKgIndex);
            _windUnit.SetOptions(new[] { Loc.Get("WIND_KMH"), Loc.Get("WIND_MS") }, GameSettings.WindKmh ? 0 : 1);
            _hud.SetOptions(new[] { Loc.Get("MENU_HUD_FULL"), Loc.Get("MENU_HUD_REDUCED"), Loc.Get("MENU_HUD_IMMERSION") }, GameSettings.HudSetting);
            UiKit.Refresh(_ips);
            UiKit.SetText(_ips.Text, Loc.Get("MENU_IPS"));
            if (_miniMap != null)
            {
                UiKit.Refresh(_miniMap);
                UiKit.SetText(_miniMap.Text, Loc.Get("MINIMAP_ON"));
                UiKit.Refresh(_miniNorth);
                UiKit.SetText(_miniNorth.Text, Loc.Get("MINIMAP_NORTH"));
            }
            _fov.Set((GameSettings.FirstPersonFov - 75f) / 45f);
            UiKit.SetText(_fovValue, Mathf.RoundToInt(GameSettings.FirstPersonFov).ToString() + " °");
            _sens.Set((GameSettings.LookSensitivity - 0.5f) / 1.5f);
            UiKit.SetText(_sensValue, Percent(GameSettings.LookSensitivity));
            _master.Set(GameSettings.MasterVolume);
            UiKit.SetText(_masterValue, Percent(GameSettings.MasterVolume));
            _ambience.Set(GameSettings.AmbienceVolume);
            UiKit.SetText(_ambienceValue, Percent(GameSettings.AmbienceVolume));
            UiKit.SetText(_gameMusicValue, Percent(GameSettings.GameMusicVolume));
            UiKit.SetText(_gameMusic.Text, Loc.Get("MENU_GAME_MUSIC"));
            if (_tab == Tab.Sites) RebuildSites();
            if (_tab == Tab.Missions) _missions.Refresh();
            if (_tab == Tab.Gear) RefreshGear();
            RefreshBulletin();
        }

        static string Percent(float v) => Mathf.RoundToInt(v * 100f).ToString() + " %";

        /// <summary>Recalcule le bulletin (heure qui avance, réglages).</summary>
        public void RefreshBulletin()
        {
            if (_bulletinText == null || _owner.Weather == null) return;
            _bulletinText.text = BulletinText.Build(_owner.Weather, _owner.Region);
            _bulletinText.ForceMeshUpdate();
            _bulletinContent.sizeDelta = new Vector2(480f, Mathf.Max(_bulletinText.preferredHeight + 18f, 334f) + 44f);
            _bulletinTimer = 0f;
        }

        /// <summary>Fondu d'ouverture (0,15 s) et rafraîchissement du bulletin toutes les 2 s (onglet Météo).</summary>
        public void Tick(float dt)
        {
            if (!_open) return;
            bool pad = Gamepad.current != null;
            if (pad != _padNav)
            {
                _padNav = pad;
                RefreshFooterHelp();
            }
            if (_fade < 1f)
            {
                _fade = Mathf.Min(1f, _fade + dt / FadeTime);
                ApplyFade();
            }
            UpdateInputMode();
            // v23 : le focus clavier ne se perd jamais : si rien d'actif n'a le focus, l'onglet courant le reprend.
            var es = UiKit.Events;
            if (UiKit.KeyboardNav && es != null && (es.currentSelectedGameObject == null || !es.currentSelectedGameObject.activeInHierarchy))
                es.SetSelectedGameObject(_tabButtons[(int)_tab].gameObject);
            UiKit.FocusFrame.SyncAll();
            _bulletinTimer += dt;
            if (_tab == Tab.Weather && _bulletinTimer > 2f) RefreshBulletin();
        }

        void ApplyFade()
        {
            _group.alpha = _fade;
            float s = 0.97f + 0.03f * _fade;
            _panel.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>Souris, clavier ou manette : le cadre de focus n'apparaît qu'avec le clavier ou la manette.</summary>
        static void UpdateInputMode()
        {
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude > 0.5f))
                UiKit.KeyboardNav = false;
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) UiKit.KeyboardNav = true;
            var pad = Gamepad.current;
            if (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame
                                || pad.dpad.right.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame))
                UiKit.KeyboardNav = true;
        }

        static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
    }
}
