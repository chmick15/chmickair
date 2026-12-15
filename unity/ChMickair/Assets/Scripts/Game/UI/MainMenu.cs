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
    public sealed partial class MainMenu
    {
        public enum Tab { Sites, Missions, Gear, Weather, Flight, Settings }
        const int TabCount = 6;

        const float PanelW = ChMickair.Sim.Hud.MenuMetrics.MainW, PanelH = ChMickair.Sim.Hud.MenuMetrics.MainH;   // logique ; agrandi de MenuScale (1,25) à l'écran
        const float Pad = 36f;                       // marge intérieure du panneau
        const float ContentY = 184f, ContentW = PanelW - 2f * 36f, ContentH = 352f;   // pages : bas à 536, 16 px au-dessus du pied (séparateur 552)
        const float SectionBarH = 50f;               // 2026-12-14 : barre de sections des Réglages (Jeu / Son / Affichage / Pilote), au-dessus de la page défilante
        const float SitesViewH = 248f;               // hauteur de la liste « Partir » (sous le but du jeu et l'indice, v19)
        const float ColW = 440f, Col2 = 468f;        // deux colonnes (même grille dans tous les onglets)
        const float FullW = ContentW - 16f;          // v20 : une colonne (au-delà de 100 %), barre de défilement à droite
        /// <summary>Au-delà de 100 % (v20) : Réglages et Pilotage passent en une colonne dans une zone défilante.</summary>
        static bool Stacked => GameSettings.TextScale > 1.001f;
        float _cw = ColW;                            // largeur des cartes de commandes (Pilotage)
        static readonly Vector3 StageOrigin = new Vector3(600f, -4000f, 0f);   // aperçu 3D du menu, hors de la vallée
        const int StageW = 512, StageH = 384;        // RenderTexture de l'aperçu (proportion du cadre 400 × 300, v19)
        static readonly Color Good = UiTheme.StateSuccess;   // états seulement (palette 60 / 30 / 10)
        static readonly Color Warn = UiTheme.StateWarning;
        const float FadeTime = 0.15f;
        static readonly Vector2 TL = UiKit.TopLeft;
        static readonly Color Head = UiTheme.Accent;   // titres de section : l'accent (10 %)
        // Vignettes des onglets (bloc 5) : pastille de 28 px à gauche du libellé, dans l'ordre de Tab (TabVignettes, TabVignetteArt).
        const float TabVignetteBox = 28f;
        static readonly Color TabActive = UiTheme.TabOn;          // kit (UiTheme) : onglet choisi
        static readonly Color TabActiveHigh = UiTheme.TabOnHigh;
        static readonly Color PanelBase = UiTheme.PanelSolid;   // fond opaque d'un volet : le dominant (60 %)
        static readonly Color FootText = UiTheme.TextSecondary;   // pied de menu : blanc 80 % (token, contraste AAA prouvé)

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
        UiKit.Check _accessible, _incidents, _fatigue, _ips;
        /// <summary>v22 : mini-carte à pied (on/off, nord en haut) et nom du pilote (Réglages).</summary>
        UiKit.Check _miniMap, _miniNorth, _gameMusic;   // _gameMusic : musique d'accompagnement en vol (v25)
        TMP_InputField _pilotName;
        // Code secret (v23) : carte de Réglages sous le nom du pilote (« bicicleta » débloque le vélo).
        TMP_InputField _secretField;
        Button _secretOk;
        TextMeshProUGUI _secretStatus;
        // v30 : carte « Personnages spéciaux » (visible après le code « kim_possible ») : pilote normal ou Jimena Julez.
        RectTransform _specialBox;
        Button _specialNormal, _specialJimena;
        TextMeshProUGUI _specialStatus;
        UiKit.Slider01 _vario, _sens, _fov, _master, _ambience, _gameMusicVol;
        UiKit.Picker _musicTrack, _preset, _hour, _clock, _speed, _lang, _quality, _bag, _windUnit, _hud, _pilotKg, _thermViz;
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
        const float QuitW = 160f, ResumeW = 160f, BulletinW = 250f, HeaderY = 26f, HeaderH = 40f;   // v19 : en-tête sans chevauchement du titre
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
        Button _glossBtn, _titleBtn;   // _onlineBtn : « En ligne » (MainMenu.Online.cs)
        const float TitleBtnW = 208f;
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
        const float SaveFootW = 176f;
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

        public MainMenu(Transform canvas, ValleyBootstrap owner, Func<Poi, bool> discovered)
        {
            _owner = owner;
            _discovered = discovered;
            _root = UiKit.Obj(canvas, "Menu", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, UiTheme.RefSize);
            UiKit.Stretch(_root);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            // Fond : vignette sombre qui laisse voir la vallée sur les bords ; il bloque les clics vers le jeu.
            // Fond assombri plein écran : rien du HUD ni des invites ne traverse le menu.
            var back = UiKit.Box(_root, "Fond", UiTheme.Scrim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Stretch(back.rectTransform);
            back.raycastTarget = true;
            var mid = new Vector2(0.5f, 0.5f);
            _border = UiKit.Box(_root, "Bordure", UiKit.LineColor, mid, mid, Vector2.zero, new Vector2(PanelW + 2f, PanelH + 2f)).rectTransform;
            _panel = Widgets.Panel(_root, "Panneau", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH)).rectTransform;   // kit
            Build();
            _root.gameObject.SetActive(false);
        }

        static Vector2 V(float x, float y) => new Vector2(x, -y);

        void Build()
        {
            var p = _panel;
            _panelGroup = p.gameObject.AddComponent<CanvasGroup>();
            // En-tête : titre et sous-titre à gauche ; à droite Bulletin, Reprendre, puis Quitter (séparé, rouge au survol).
            // Bloc 4 : petit logo horizontal (72 px de haut, zone de protection comprise ≥ 64 px) à la place du texte « Ch'Mickair ».
            var logoTex = BrandArt.Logo;
            float subY = 62f;
            if (logoTex != null)
            {
                var lr = UiKit.Obj(p, "Logo", TL, TL, V(Pad - 14f, 0f), new Vector2(72f * BrandArt.LogoAspect, 72f));
                var li = lr.gameObject.AddComponent<RawImage>();
                li.texture = logoTex;
                li.raycastTarget = false;
                subY = 72f;
            }
            else UiKit.Label(p, "Titre", "Ch'Mickair", 34f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, TL, TL, V(Pad, 20f), new Vector2(280f, 44f));
            _subtitle = UiKit.Label(p, "Sous-titre", "", UiTheme.Size(TextSize.Caption), UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(Pad + 2f, subY), new Vector2(300f, 26f));
            _quit = Btn(p, "MENU_QUIT", V(0f, HeaderY), new Vector2(QuitW, HeaderH), UiTheme.Size(TextSize.Body), false, () => ShowQuitConfirm());
            UiKit.Tint(_quit, UiKit.DangerIdle, UiKit.DangerHigh, UiKit.DangerPress);
            _quitDivider = UiKit.Box(p, "Separateur quitter", UiKit.LineColor, TL, TL, V(0f, 24f), new Vector2(1f, 36f), UiKit.Pixel);
            _resume = Btn(p, "MENU_RESUME", V(0f, HeaderY), new Vector2(ResumeW, HeaderH), UiTheme.Size(TextSize.Body), true, () => { Close(); Resumed?.Invoke(); });
            _bulletin = Btn(p, "MENU_WX_BULLETIN", V(0f, HeaderY), new Vector2(BulletinW, HeaderH), UiTheme.Size(TextSize.Body), false, () => BulletinRequested?.Invoke());
            LayoutHeader();
            UiKit.Box(p, "Trait", UiKit.LineColor, TL, TL, V(Pad, 112f), new Vector2(ContentW, 1f), UiKit.Pixel);

            // Onglets : le focus suit l'onglet (la page change dès qu'il est sélectionné).
            string[] tabKeys = { "MENU_TAB_SITES", "MENU_TAB_MISSIONS", "MENU_TAB_GEAR", "MENU_TAB_WEATHER", "MENU_TAB_FLIGHT", "MENU_TAB_SETTINGS" };
            float tabW = (ContentW - 4f * 10f) / TabCount;
            for (int i = 0; i < TabCount; i++)
            {
                int idx = i;
                var b = Btn(p, tabKeys[i], V(Pad + i * (tabW + 10f), 126f), new Vector2(tabW, 42f), UiTheme.Size(TextSize.Body), false, () => SetTab((Tab)idx));
                b.gameObject.AddComponent<UiKit.SelectNotifier>().Selected = () => SetTab((Tab)idx);
                _tabButtons[i] = b;
                _tabLabels[i] = b.GetComponentInChildren<TextMeshProUGUI>();
                _tabBars[i] = UiKit.Box(b.transform, "Soulignement", UiTheme.Accent, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(tabW, 3f), UiKit.Pixel);
                // Bloc 5 : vignette illustrée à gauche du libellé (montagne, trophée, voile, nuage, cadran, curseurs), sur une pastille
                // nuit : elle reste lisible onglet choisi (or sourd) ou non (ardoise). Procédurale, dans la palette (Sim/Hud/TabVignettes).
                var plate = UiKit.Box(b.transform, "Pastille vignette", UiTheme.Panel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                                      new Vector2(UiTheme.Space.Tight - 2f, 0f), new Vector2(TabVignetteBox, TabVignetteBox));
                plate.raycastTarget = false;
                var vig = UiKit.Box(plate.transform, "Vignette onglet", Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                    Vector2.zero, new Vector2(TabVignetteBox - 6f, TabVignetteBox - 6f), TabVignetteArt.Get(i));
                vig.raycastTarget = false;
                _tabLabels[i].margin = new Vector4(TabVignetteBox + 14f, 0f, 4f, 0f);
                UiKit.Shrinkable(_tabLabels[i], 0.6f);   // lot V33 : libellé réduit (ES, « Ir a… » tronqué) ; bloc 5 : jusqu'à 60 % (la vignette prend la place de l'icône)
                _tabLabels[i].textWrappingMode = TextWrappingModes.NoWrap;   // « Équipement » tient à côté de son icône (réduit au besoin)
            }

            // Pages : même repère (coin haut gauche de la zone de contenu).
            for (int i = 0; i < TabCount; i++)
                _pages[i] = UiKit.Obj(p, "Page" + (Tab)i, TL, TL, V(Pad, ContentY), new Vector2(ContentW, ContentH));
            BuildSites(_pages[(int)Tab.Sites]);
            _missions = new MissionsMenu(_pages[(int)Tab.Missions], _owner, _tabButtons[(int)Tab.Missions]);
            _firstOf[(int)Tab.Missions] = _missions.FirstSelectable;
            BuildGear(_pages[(int)Tab.Gear]);
            BuildWeather(_pages[(int)Tab.Weather]);
            BuildFlight(PageArea(_pages[(int)Tab.Flight], Stacked ? 730f : 420f, scrollAtFullSize: true, viewH: ContentH - 10f));   // lignes plus hautes : la page défile aussi à 100 %
            // v25.3 : la liste va jusqu'à la carte du code secret (1598 px une colonne, 838 px deux colonnes) + une marge.
            // La zone s'arrête 10 px au-dessus de la ligne de l'ancien pied : la barre reste dans la liste.
            BuildSettings(PageArea(_pages[(int)Tab.Settings], Stacked ? 1612f : 852f, scrollAtFullSize: true, viewH: ContentH - 10f - SectionBarH, topInset: SectionBarH));
            BuildConfirm();
            BuildWelcome(_pages[(int)Tab.Sites]);
            BuildGlossary();
            BuildOnline();
            BuildSave();
            BuildDisplay();
            BuildAsk();

            // Pied (v25.3) : une ligne d'aide pleine largeur (touches de jeu puis navigation), et les boutons alignés à droite
            // sur la ligne du dessous, avec un même écart de 12 px ; rien ne se chevauche, même à 150 %.
            UiKit.Box(p, "Separateur", UiKit.LineColor, TL, TL, V(Pad, FootSepY), new Vector2(ContentW, 1f), UiKit.Pixel);
            _footer = UiKit.Label(p, "Pied", "", UiTheme.Size(TextSize.Caption), FootText, TextAlignmentOptions.MidlineLeft, TL, TL, V(Pad, FootHelpY), new Vector2(ContentW, FootHelpH));
            UiKit.Shrinkable(_footer, 0.8f);   // la ligne d'aide se réduit pour rester sur une ligne (150 % : environ 15 pt)
            _glossBtn = Btn(p, "MENU_GLOSSARY_SHORT", V(Pad, FootBtnY), new Vector2(GlossBtnW, FootBtnH), UiTheme.Size(TextSize.Body), false, () => ShowGlossary(true));
            _titleBtn = Btn(p, "MENU_TITLE_BTN", V(Pad, FootBtnY), new Vector2(TitleBtnW, FootBtnH), UiTheme.Size(TextSize.Body), false, () => AskTitle());
            _saveFooter = Btn(p, "MENU_SAVE", V(Pad, FootBtnY), new Vector2(SaveFootW, FootBtnH), UiTheme.Size(TextSize.Body), false, SaveNow);
            _onlineBtn = Btn(p, "NET_ONLINE_BTN", V(Pad, FootBtnY), new Vector2(OnlineBtnW, FootBtnH), UiTheme.Size(TextSize.Body), false, () => ShowOnline(true));
            // v24 : à 150 % les libellés du pied (« Sauvegarder », « Retour au titre ») débordaient leur bouton : ils se réduisent.
            foreach (var fb in new[] { _glossBtn, _titleBtn, _saveFooter, _onlineBtn })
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
        const float FootSepY = 552f, FootHelpY = 560f, FootHelpH = 26f, FootBtnY = 590f, FootBtnH = 40f, FootGap = 16f;

        /// <summary>Boutons du pied, de droite à gauche : Glossaire, Retour au titre, Sauvegarder (écart identique).</summary>
        void LayoutFooter()
        {
            float right = Pad + ContentW;
            if (_glossBtn != null) { MoveTo(_glossBtn, V(right - GlossBtnW, FootBtnY)); right -= GlossBtnW + FootGap; }
            if (_titleBtn != null) { MoveTo(_titleBtn, V(right - TitleBtnW, FootBtnY)); right -= TitleBtnW + FootGap; }
            if (_saveFooter != null) { MoveTo(_saveFooter, V(right - SaveFootW, FootBtnY)); right -= SaveFootW + FootGap; }
            if (_onlineBtn != null) MoveTo(_onlineBtn, V(right - OnlineBtnW, FootBtnY));
        }

        /// <summary>Aide du pied, CONTEXTUELLE (bloc 5) : les touches utiles à l'onglet actif (MenuHelp), sur UNE seule ligne.
        /// Version complète à 100 % si elle tient, version courte à 125 / 150 % ou quand la complète dépasse MenuHelp.MaxChars.</summary>
        void RefreshFooterHelp()
        {
            int tab = (int)_tab;
            string full = Loc.Get(ChMickair.Sim.Hud.MenuHelp.FullKey(tab));
            string key = ChMickair.Sim.Hud.MenuHelp.KeyFor(tab, GameSettings.TextScaleIndex, full.Length);
            UiKit.SetText(_footer, key == ChMickair.Sim.Hud.MenuHelp.FullKey(tab) ? full : Loc.Get(key));
            _footer.textWrappingMode = TextWrappingModes.NoWrap;
            _footer.overflowMode = TextOverflowModes.Overflow;
        }

        const float GlossBtnW = 144f, OnlineBtnW = 144f;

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

        static void MoveTo(Component c, Vector2 pos) => UiKit.Move((RectTransform)c.transform, pos);

        /// <summary>Annule « Quitter le jeu ? » sans fermer le menu ; faux si le dialogue n'était pas ouvert.</summary>
        public bool CancelQuitConfirm() => HideAsk() || HideQuitConfirm(true) || HideSave() || HideDisplay() || HideOnline() || HideGlossary();

        /// <summary>B (manette) : revient d'une sous-fenêtre (confirmation « Quitter », brevets de l'onglet Missions).
        /// Faux si rien n'était ouvert au-dessus du menu : c'est alors le premier niveau, qui se ferme (PlayHud.BackPressed).</summary>
        public bool Back() => CancelQuitConfirm() || (_missions != null && (_missions.CloseTips() || _missions.BackFromDiplomas()));

        Button Btn(RectTransform parent, string key, Vector2 pos, Vector2 size, float fontSize, bool primary, Action onClick)
        {
            var b = primary
                ? UiKit.PrimaryButton(parent, "", fontSize, TL, TL, pos, size, onClick)
                : UiKit.Button(parent, "", fontSize, TL, TL, pos, size, onClick);
            Widgets.Style(b, primary ? Role.Primary : Role.Normal);   // kit : couleurs du thème (même navigation)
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
            var t = UiKit.Label(page, "Libelle", "", UiTheme.Size(TextSize.Caption), UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(x + 14f, y + 7f), new Vector2(w - 28f, 20f));
            UiKit.Shrinkable(t, 0.8f);   // v24 : titre de carte qui tient dans la carte (« Sensibilité du regard », en espagnol)
            _texts.Add((t, key));
            return t;
        }

        /// <summary>Valeur en haut à droite d'une carte (pourcentage, réglage courant).</summary>
        static TextMeshProUGUI CardValue(RectTransform page, float x, float y, float w)
        {
            return UiKit.Label(page, "Valeur", "", UiTheme.Size(TextSize.Caption), UiKit.Soft, TextAlignmentOptions.MidlineRight, TL, TL, V(x + w - 134f, y + 7f), new Vector2(120f, 20f));
        }

        void Heading(RectTransform page, string key, float x, float y, float w)
        {
            var t = UiKit.Heading(page, "", V(x, y), w, Head);
            _texts.Add((t, key));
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

        // ------------------------------------------------------------------
        // Équipement : ce qu'on possède (catégories à droite), pilote équipé en 3D à gauche
        // ------------------------------------------------------------------

        enum GearCat { Wing, Harness, Jacket, Helmet, Gloves, Walk, Accessory }

        GearCat _gearCat = GearCat.Wing;
        RectTransform _gearPage;
        readonly Button[] _gearCatBtns = new Button[7];
        readonly Image[] _gearCatBars = new Image[7];
        readonly List<GameObject> _gearWidgets = new List<GameObject>();   // lignes, coloris, légendes : reconstruits à chaque action
        readonly List<Selectable> _gearItems = new List<Selectable>();     // lignes (colonne)
        readonly List<Selectable> _gearSwatches = new List<Selectable>();  // bouton « S'équiper » (rangée, après la liste)
        readonly Button[] _gearViewBtns = new Button[4];                   // bascule de vue : pilote entier, tenue, voile (v18), accessoires (v20)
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
        RectTransform PageArea(RectTransform page, float contentH, bool scrollAtFullSize = false, float viewH = ContentH, float topInset = 0f)
        {
            // v23 : les Réglages défilent aussi à 100 % (deux colonnes, pleine largeur de la carte) : les cartes du bas
            // (mini-carte, nom du pilote, code secret) sortaient du cadre. Barre dans la marge du panneau.
            bool narrow = !Stacked && scrollAtFullSize;
            if (!Stacked && !narrow) return page;
            float viewW = narrow ? ContentW : ContentW - 12f;
            var viewport = UiKit.Obj(page, "Zone défilante", TL, TL, V(0f, topInset), new Vector2(viewW, viewH));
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
            sr.verticalScrollbar = UiKit.VScrollbar(page, "Défilement page", TL, TL, narrow ? V(ContentW + 4f, topInset) : V(ContentW - 6f, topInset), new Vector2(6f, viewH));
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        static void Place(Component c, float x, float y, float w, float h)
        {
            var rt = (RectTransform)c.transform;
            UiKit.Move(rt, V(x, y));
            UiKit.Resize(rt, new Vector2(w, h));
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
            UiKit.Link(_saveFooter, null, current, _onlineBtn, _titleBtn);
            UiKit.Link(_onlineBtn, null, current, null, _saveFooter);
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
            // 2026-12-14 : « Reprendre » (action principale) est sélectionné à l'ouverture quand une partie est en cours ; Entrée reprend le jeu.
            var es = UiKit.Events;
            if (es != null) es.SetSelectedGameObject(_canResume ? _resume.gameObject : _tabButtons[(int)tab].gameObject);
            UiKit.SnapTree(_root);
            _lastFocus = es != null ? es.currentSelectedGameObject : null;   // ouverture : pas de tic
        }

        // Musique du générique dans l'onglet Réglages (v25) : voir OptionsMusic (instance unique, TitleMusic.OptionsInstance).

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

        // ------------------------------------------------------------------
        // Vue du menu conservée à la reconstruction (langue, taille du texte, disposition du clavier) : onglet, défilement de
        // chaque zone et contrôle ayant le focus. Retour client du 2026-12-14 : on ne perd jamais sa place.
        // ------------------------------------------------------------------

        string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null && t != _root; t = t.parent) parts.Add(t.name + "#" + t.GetSiblingIndex());
            parts.Reverse();
            return string.Join("/", parts);
        }

        Transform FindPath(string path)
        {
            var t = (Transform)_root;
            foreach (var part in path.Split('/'))
            {
                int hash = part.LastIndexOf('#');
                string name = hash >= 0 ? part.Substring(0, hash) : part;
                int idx = hash >= 0 && int.TryParse(part.Substring(hash + 1), out var i) ? i : -1;
                Transform found = null;
                if (idx >= 0 && idx < t.childCount && t.GetChild(idx).name == name) found = t.GetChild(idx);
                else
                    for (int c = 0; c < t.childCount && found == null; c++)
                        if (t.GetChild(c).name == name) found = t.GetChild(c);
                if (found == null) return null;
                t = found;
            }
            return t;
        }

        /// <summary>Onglet, position de défilement de chaque zone et contrôle sélectionné (à appeler avant la reconstruction).</summary>
        public ChMickair.Sim.Hud.MenuViewMemory CaptureView()
        {
            var v = new ChMickair.Sim.Hud.MenuViewMemory();
            var es = UiKit.Events;
            string focus = null;
            if (es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.transform.IsChildOf(_root))
                focus = PathOf(es.currentSelectedGameObject.transform);
            v.Capture((int)_tab, focus);
            foreach (var sr in _root.GetComponentsInChildren<ScrollRect>(true))
                if (sr.content != null) v.SetScroll(PathOf(sr.transform), sr.content.anchoredPosition.y);
            return v;
        }

        /// <summary>Remet la vue capturée sur ce menu (neuf, déjà ouvert) : défilement de chaque zone (borné) puis focus.</summary>
        public void RestoreView(ChMickair.Sim.Hud.MenuViewMemory v)
        {
            if (v == null || !_open) return;
            foreach (var sr in _root.GetComponentsInChildren<ScrollRect>(true))
            {
                if (sr.content == null || !v.TryGetScroll(PathOf(sr.transform), out var off)) continue;
                float viewH = sr.viewport != null ? sr.viewport.rect.height : ((RectTransform)sr.transform).rect.height;
                sr.StopMovement();
                sr.content.anchoredPosition = new Vector2(sr.content.anchoredPosition.x,
                    ChMickair.Sim.Hud.MenuViewMemory.KeepOffset(off, sr.content.rect.height, viewH));
            }
            var es = UiKit.Events;
            if (es == null || string.IsNullOrEmpty(v.Focus)) return;
            var t = FindPath(v.Focus);
            var sel = t != null ? t.GetComponent<Selectable>() : null;
            if (sel != null && sel.gameObject.activeInHierarchy) es.SetSelectedGameObject(sel.gameObject);
        }

        public void SetTab(Tab tab)
        {
            _tab = tab;
            OptionsMusic(_open && tab == Tab.Settings);
            for (int i = 0; i < TabCount; i++)
            {
                bool on = i == (int)tab;
                _pages[i].gameObject.SetActive(on);
                Widgets.ToggleStyle(_tabButtons[i], on);   // kit : onglet choisi en vert sourd, les autres à peine visibles
                _tabBars[i].color = on ? UiTheme.Accent : Color.clear;
                _tabLabels[i].color = on ? UiTheme.Ink : UiKit.Muted;   // choisi : encre sur or sourd (contraste ≥ 4,5:1)
            }
            if (tab == Tab.Sites) RebuildSites();
            if (tab == Tab.Missions)
            {
                _missions.Refresh();
                _firstOf[(int)Tab.Missions] = _missions.FirstSelectable;
            }
            if (tab == Tab.Gear) RefreshGear();
            if (tab == Tab.Weather) RefreshBulletin();
            if (_open) RefreshValues();   // la page qu'on affiche relit les réglages (changés depuis une autre page)
            _stage?.SetVisible(_open && tab == Tab.Gear);
            RefreshFooterHelp();   // bloc 5 : la ligne d'aide suit l'onglet
            UpdateNav();
        }

        /// <summary>Met à jour tous les textes et valeurs (langue, réglages).</summary>
        public void Refresh()
        {
            foreach (var (text, key) in _texts) UiKit.SetText(text, Loc.Get(key));
            RefreshSpecialCard();   // v30 : état du personnage dans la langue choisie
            UiKit.SetText(_subtitle, Loc.F("MENU_SUBTITLE", Loc.PlaceName(_owner.Region.Id, _owner.Region.Name)));
            RefreshFooterHelp();
            LayoutControls();
            RefreshWelcome();
            RefreshSaveCard();
            RefreshDisplay();
            _resume.gameObject.SetActive(_canResume);
            LayoutHeader();

            RefreshWeatherPage();
            RefreshFlightPage();
            RefreshSettingsPage();
            if (_tab == Tab.Sites) RebuildSites();
            if (_tab == Tab.Missions) _missions.Refresh();
            if (_tab == Tab.Gear) RefreshGear();
            RefreshBulletin();
        }

        /// <summary>Noms du sélecteur « Musique » (Réglages > Son) : Automatique, puis les pistes (index de MusicChoice.Tracks).</summary>
        static string[] MusicTrackNames() => new[]
        {
            Loc.Get("V34_MUSIC_AUTO"), Loc.Get("V34_MUSIC_CIEL"), Loc.Get("V34_MUSIC_VALLEE"), Loc.Get("V34_MUSIC_VALLEE_UP"),
            Loc.Get("V34_MUSIC_VOLT"), Loc.Get("V34_MUSIC_VERIDIS"), Loc.Get("V34_MUSIC_DALE"),
        };

        /// <summary>Un RÉGLAGE change (curseur, bascule, liste) : on ne met à jour QUE les valeurs de la page active, en place. Jamais de
        /// reconstruction, jamais de défilement ni de focus déplacés (retour client du 2026-12-14). Sites, Équipement et Missions
        /// ne dépendent pas des réglages : ils ne sont pas retouchés.</summary>
        public void RefreshValues()
        {
            switch (_tab)
            {
                case Tab.Weather: RefreshWeatherPage(); break;
                case Tab.Flight: RefreshFlightPage(); break;
                case Tab.Settings: RefreshSettingsPage(); break;
            }
            if (_display != null && _display.gameObject.activeSelf) RefreshDisplay();
        }

        void RefreshWeatherPage()
        {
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
            _clock.SetOptions(new[] { Loc.Get("MENU_CLOCK_FROZEN"), Loc.Get("MENU_CLOCK_REAL"), "×10", "×30", "×60" }, GameSettings.ClockIndex);

        }

        void RefreshFlightPage()
        {
            // Pilotage
            UiKit.Refresh(_accessible);
            UiKit.SetText(_accessible.Text, Loc.Get("MENU_ACCESSIBLE"));
            UiKit.Refresh(_incidents);
            UiKit.SetText(_incidents.Text, Loc.Get("MENU_INCIDENTS"));
            _vario.Set(GameSettings.VarioVolume);
            UiKit.SetText(_varioValue, Percent(GameSettings.VarioVolume));

        }

        void RefreshSettingsPage()
        {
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
            RefreshThermVizPicker();   // chantier 5 (P7) : libellés des modes de visualisation des colonnes
            RefreshHudPicker();   // libellés essentiel / complet / masqué (UI lot 1)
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
            _stickSens.Set((GameSettings.StickLookSensitivity - 0.5f) / 1.5f);
            UiKit.SetText(_stickSensValue, Percent(GameSettings.StickLookSensitivity));
            _brakeCap.Set((GameSettings.BrakeCapPct - KeyDosage.MinPct) / 80f);
            UiKit.SetText(_brakeCapValue, Percent(GameSettings.BrakeCapPct / 100f));
            _speedbarCap.Set((GameSettings.SpeedbarCapPct - KeyDosage.MinPct) / 80f);
            UiKit.SetText(_speedbarCapValue, Percent(GameSettings.SpeedbarCapPct / 100f));
            _master.Set(GameSettings.MasterVolume);
            UiKit.SetText(_masterValue, Percent(GameSettings.MasterVolume));
            _ambience.Set(GameSettings.AmbienceVolume);
            UiKit.SetText(_ambienceValue, Percent(GameSettings.AmbienceVolume));
            // Musique éteinte : le volume reste réglable, et la valeur dit pourquoi on n'entend rien (une ligne, pas de bouton grisé).
            UiKit.SetText(_gameMusicValue, GameSettings.GameMusic ? Percent(GameSettings.GameMusicVolume) : Loc.Get("V34_MUSIC_OFF"));
            UiKit.SetText(_gameMusic.Text, Loc.Get("MENU_GAME_MUSIC"));
            _gameMusic.On = GameSettings.GameMusic;
            UiKit.Refresh(_gameMusic);
            _musicTrack.SetOptions(MusicTrackNames(), GameSettings.GameMusicTrackIndex);
        }

        /// <summary>Fondu d'ouverture (0,15 s) et rafraîchissement du bulletin toutes les 2 s (onglet Météo).</summary>
        public void Tick(float dt)
        {
            if (!_open) return;
            bool pad = Loc.PadMode;   // v33-2 : dernier périphérique (et non « une manette branchée »)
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
            TickFocusSound();
            TickOnline(dt);
            CycleTabsFromKeys();
            UpdateSectionHighlight();
            OptionsMusic(_tab == Tab.Settings);   // musique allumée/éteinte pendant qu'on est dans Réglages : l'aperçu suit (MusicPolicy)
            // v23 : le focus clavier ne se perd jamais : si rien d'actif n'a le focus, l'onglet courant le reprend.
            var es = UiKit.Events;
            if (UiKit.KeyboardNav && es != null && (es.currentSelectedGameObject == null || !es.currentSelectedGameObject.activeInHierarchy))
                es.SetSelectedGameObject(_tabButtons[(int)_tab].gameObject);
            UiKit.FocusFrame.SyncAll();
            _bulletinTimer += dt;
            if (_tab == Tab.Weather && _bulletinTimer > 2f) RefreshBulletin();
        }

        // Tic du focus (bloc 5) : un tic très discret quand le focus CHANGE sous l'effet d'une touche de navigation (flèches, Tab, croix,
        // stick, LB / RB) ; jamais pour une sélection programmatique (ouverture, reconstruction) ni à la souris. Limiteur et niveau :
        // GameAudio.PlayFocusTick (écart minimal, plafond par seconde, volume général, muet avec « Réduire les effets »).
        GameObject _lastFocus;
        float _navStamp = -10f;
        const float NavWindowS = 0.2f;

        static bool NavInputNow()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame
                               || kb.rightArrowKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            if (pad == null) return false;
            return pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame
                   || pad.dpad.right.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame
                   || pad.leftStick.ReadValue().sqrMagnitude > 0.36f;
        }

        void TickFocusSound()
        {
            var es = UiKit.Events;
            var cur = es != null ? es.currentSelectedGameObject : null;
            if (NavInputNow()) _navStamp = Time.unscaledTime;
            if (cur == _lastFocus) return;
            bool navDriven = UiKit.KeyboardNav && Time.unscaledTime - _navStamp < NavWindowS;
            if (_lastFocus != null && cur != null && navDriven && cur.transform.IsChildOf(_root)) GameAudio.PlayFocusTick();
            _lastFocus = cur;
        }

        /// <summary>Convention de navigation (docs/fr/ui-navigation.md) : Tab / Maj + Tab (clavier) et LB / RB (manette) changent d'onglet,
        /// sans quitter la zone de focus ; le focus passe sur l'onglet choisi. Muet pendant la saisie d'un texte.</summary>
        void CycleTabsFromKeys()
        {
            if (UiKit.TextEntry) return;
            int dir = 0;
            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame) dir = kb.shiftKey.isPressed ? -1 : 1;
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.rightShoulder.wasPressedThisFrame) dir = 1;
                else if (pad.leftShoulder.wasPressedThisFrame) dir = -1;
            }
            if (dir == 0) return;
            int next = ChMickair.Sim.Hud.MenuNavigation.NextTab((int)_tab, dir, TabCount);
            SetTab((Tab)next);
            UiKit.KeyboardNav = true;
            var es = UiKit.Events;
            if (es != null) es.SetSelectedGameObject(_tabButtons[next].gameObject);
        }

        RectTransform _border;

        void ApplyFade()
        {
            _group.alpha = _fade;
            // Menu agrandi de MenuScale (retour client du 14/12/2026 : 86 % de la hauteur, texte de 22,5 px) ; le fondu garde son léger zoom.
            float s = UiTheme.MenuScale * (0.97f + 0.03f * _fade);
            _panel.localScale = new Vector3(s, s, 1f);
            if (_border != null) _border.localScale = new Vector3(s, s, 1f);
            var edge = _root.Find("Panneau filet");   // filet de Widgets.Panel : frère du panneau
            if (edge != null) edge.localScale = new Vector3(s, s, 1f);
            // Fenêtres posées sur le panneau (confirmation, sauvegarde, affichage, question, glossaire) : même agrandissement.
            foreach (var overlay in new[] { _confirm, _save, _display, _ask, _glossary })
                if (overlay != null) overlay.localScale = new Vector3(s, s, 1f);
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
