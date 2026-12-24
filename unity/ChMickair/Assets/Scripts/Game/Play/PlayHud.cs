using ChMickair.Game.UI.Kit;
using System;
using System.Collections.Generic;
using ChMickair.Game.Competition;
using ChMickair.Game.UI;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using SN = System.Numerics;

// Interface de jeu (textes en TextMesh Pro, chiffres à chasse fixe, positions fixes) :
//  - à pied : panneau de stats (altitude, vitesse, distance, dénivelé, temps, sentier), énergie,
//    guidage vers la destination, invite d'action, sac et pièces ;
//  - en vol : vario « e-ink », compas en perspective, G, freins, accélérateur, sellette, état de la voile ;
//  - GPS-vario (N), carte (M), bulletin (T), menu (Échap : Partir / Météo / Pilotage / Réglages).
// Le canevas est en superposition d'écran (pas de caméra, donc pas de tremblement) ; les captures d'éditeur le
// rendent à part, en « Screen Space – Camera » sur la caméra de jeu (voir UiCaptures.Shot).
namespace ChMickair.Game.Play
{
    /// <summary>Genre d'un toast de ramassage (v26) : pièces gagnées (disque doré), objet (losange cyan), pièce spéciale (anneau vert citron).</summary>
    public enum PickupKind { Coin = 0, Item = 1, Special = 2 }

    public sealed partial class PlayHud
    {
        readonly ValleyBootstrap _owner;
        readonly Camera _cam;
        readonly HashSet<string> _discovered = new HashSet<string>();

        GameObject _canvasGo;
        RectTransform _root;
        RectTransform _hikeGroup, _flightGroup;
        TextMeshProUGUI _ptvHud;
        float _ptvT;
        TextMeshProUGUI _hikeTitle, _help, _prompt, _guide, _coinsTxt, _tech, _message;
        // Anémomètre (à pied, si on possède l'accessoire) : vent, rafales, direction, verdict de décollage.
        RectTransform _windPanel;
        /// <summary>Ligne « Trajet » du bloc d'infos à pied (v25) : vide sans trajet valide.</summary>
        TextMeshProUGUI _tripTxt;
        TextMeshProUGUI _windHead, _windWind, _windDir, _windVerdict;
        TextMeshProUGUI _altV, _speedV, _distV, _elevV, _timeV, _trailTxt, _energyLabel;
        RectTransform _progress;          // étalage / pliage : texte et barre fine (centre, bas de l'écran)
        TextMeshProUGUI _progressTxt;
        Image _progressFill;
        // Étapes de remise et de relevé de la voile (v12) : panneau persistant, étape courante en surbrillance.
        readonly RecoveryGuide _recovery = new RecoveryGuide();
        RectTransform _recPanel;
        readonly RectTransform[] _recRow = new RectTransform[3];
        readonly Image[] _recBg = new Image[3], _recMark = new Image[3];
        readonly TextMeshProUGUI[] _recMain = new TextMeshProUGUI[3], _recPad = new TextMeshProUGUI[3];
        Image _recBar, _recBarFill;
        RectTransform _energyRow;
        Image _energyFill;
        TextMeshProUGUI _energyTrend;     // tendance de l'énergie : baisse, remonte, stable (v29)
        bool _energyLow;                  // énergie sous le seuil au pas précédent (conseil de fatigue, v29)
        float _tiredCd, _runCd;           // délais entre deux conseils de fatigue (s)
        VarioInstrument _vario;
        /// <summary>Moyenne 20 s du vario (vario de poignet, v19) : alimentée en l'air.</summary>
        readonly ChMickair.Sim.Audio.VarioAverage _varioAvg = new ChMickair.Sim.Audio.VarioAverage();
        FlightGauges _gauges;
        // Vent sur la boussole (v22) : à pied avant le décollage et en vol, dans les trois interfaces (immersion : flèche seule).
        readonly WindDialView _windDial = new WindDialView();
        GpsDevice _gps;
        RadioBanner _radio;              // bandeau « Radio : … » en vol (accessoire radio)
        MapScreen _map;
        MainMenu _menu;
        RectTransform _bulletin;
        TextMeshProUGUI _bulletinText;
        RectTransform _bulletinContent;
        // File unique des messages (accueil, toasts, crash) : une seule ligne, position fixe selon le mode (v18, lot A).
        readonly MessageQueue _queue = new MessageQueue();
        float _textAcc;
        bool _textTick;   // vrai 4 fois par seconde : les valeurs numériques ne se réécrivent pas à chaque image
        float _fpsAcc, _fpsTime;
        int _fpsFrames, _fps;
        float _bulletinTimer;
        float _testT = -1f;
        MainMenu.Tab _menuTab = MainMenu.Tab.Sites;
        // Indicateur d'approche (v17, Lot 2), « Fermeture gauche / droite » en 1re personne, temps de vol (batterie du vario).
        readonly ApproachPanel _approach = new ApproachPanel();
        MiniMap _miniMap;
        TextMeshProUGUI _fpCollapse, _sinkBanner;
        // v26 : quatre styles de message. Info (texte doré, haut, sans cadre) = la file _queue ; toast de ramassage (carte
        // sobre, icône, centre-bas) = _pickups ; conseil du moniteur (bandeau cyan, bas, étiquette « CONSEIL ») = _advice ;
        // objectif = panneau de mission ou de leçon (MissionHud). Chaque file n'affiche qu'un message à la fois.
        readonly MessageQueue _pickups = new MessageQueue();
        readonly MessageQueue _advice = new MessageQueue();
        RectTransform _pickupBox, _adviceBox;
        Image _pickupBar, _pickupIcon, _pickupRing, _adviceBar;
        TextMeshProUGUI _pickupTxt, _adviceTag, _adviceTxt;
        PickupKind _pickupShown = (PickupKind)(-1);
        // v27 : style de la ligne du haut. Info : texte doré, sans cadre. Alerte : texte rouge-orange, cadre rouge-orange,
        // pastille « ! ». Objectif : texte cyan, cadre cyan, anneau. Le cadre est l'Outline du fond du texte (UiKit.BackingOf).
        static readonly Color AlertTint = UiTheme.ToneAlert;
        static readonly Color AlertFill = UiTheme.AlertFill;
        static readonly Color ObjectiveFill = UiTheme.ObjectiveFill;
        Image _msgBg, _msgIcon;
        Outline _msgOutline;
        TextMeshProUGUI _msgBang;
        Color _msgTint = UiTheme.Accent;
        MessageStyle _msgStyleShown = MessageStyle.Info;
        /// <summary>Boussole à pied (v26) : cap, avec le GPS de poignet (position et cap).</summary>
        readonly WalkCompass _walkCompass = new WalkCompass();
        // v25 : éléments visibles du HUD, comptés par le contrôle des chevauchements (HudOverlapCheck), et cadre du bloc d'infos.
        readonly List<(string Name, RectTransform Rt)> _hudBlocks = new List<(string, RectTransform)>();
        RectTransform _statsRt;
        float _overlapT;
        float _flightSec;
        Paraglider.State _prevState = Paraglider.State.Ground;

        /// <summary>Pile des menus (Sim/Hud/MenuStack) : mise d'accord avec l'état réel à chaque image ; refuse un second menu.</summary>
        public readonly MenuStack Stack = new MenuStack();

        public bool MenuOpen => (_menu != null && _menu.IsOpen) || (_map != null && _map.IsOpen) || _bulletinOpen;
        /// <summary>Une fenêtre (menu, carte, bulletin, boutique, dialogue…) occupe l'écran : le HUD et les invites se taisent.</summary>
        public bool Modal => MenuOpen || (WindowOpen != null && WindowOpen());

        /// <summary>Carte (M) ouverte : à pied, le randonneur s'arrête et la tient devant lui.</summary>
        public bool MapOpen => _map != null && _map.IsOpen;
        bool _bulletinOpen;
        int _builtScale;                 // taille du texte à la dernière construction (v20)
        bool _rebuildPending;            // reconstruction différée, jamais au milieu d'un clic du menu (v20)

        /// <summary>Menu Réglages : « Mode test » (+50 pièces, Hike &amp; Fly).</summary>
        public event Action TestCoinsRequested;
        /// <summary>Texte d'état à droite (pièces, sac) ; fourni par Hike &amp; Fly.</summary>
        public Func<string> StatusLine;
        /// <summary>Vrai quand une fenêtre de jeu est ouverte (dialogue, navette, sac) : l'aide des touches se retire.</summary>
        public Func<bool> WindowOpen;
        /// <summary>Sites secrets découverts (partagé avec Hike &amp; Fly, qui les sauvegarde).</summary>
        public HashSet<string> Discovered => _discovered;

        /// <summary>Test du vario en cours (menu Pilotage) : l'appelant fait sonner le vario avec VarioTestValue.</summary>
        public bool VarioTesting => _testT >= 0f;
        public float VarioTestValue
        {
            get
            {
                float t = Mathf.Max(_testT, 0f);
                return 2.2f * Mathf.Sin(t * 1.1f) + 0.6f;
            }
        }

        public PlayHud(ValleyBootstrap owner, Camera cam)
        {
            _owner = owner;
            _cam = cam;
            EnsureEventSystem();
            Build();
            Loc.LanguageChanged += Rebuild;
            Loc.DeviceChanged += OnDeviceChanged;
            _settingsChanged = () =>
            {
                if (ChMickair.Sim.Hud.TextScaleRebuild.Needed(_builtScale, GameSettings.TextScaleIndex)) _rebuildPending = true;
                // Un réglage change : mise à jour en place des valeurs de la page active (ni reconstruction, ni défilement, ni focus déplacés).
                if (_menu != null && _menu.IsOpen) _menu.RefreshValues();
            };
            GameSettings.Changed += _settingsChanged;
        }

        Action _settingsChanged;

        /// <summary>v33-2 : un changement de périphérique relit les textes du menu ouvert (libellés de touches), sans le
        /// reconstruire : un champ de saisie en cours garde son focus et son texte.</summary>
        void OnDeviceChanged()
        {
            if (_menu != null && _menu.IsOpen) _menu.Refresh();
        }

        /// <summary>Retire les abonnements statiques (langue, réglages) : la scène est déchargée (changement de région).</summary>
        public void Dispose()
        {
            Loc.LanguageChanged -= Rebuild;
            Loc.DeviceChanged -= OnDeviceChanged;
            if (_settingsChanged != null) GameSettings.Changed -= _settingsChanged;
            _settingsChanged = null;
        }

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        void Build()
        {
            _builtScale = GameSettings.TextScaleIndex;   // sans cette ligne, toute modification de réglage reconstruisait l'interface à 125/150 % (retour client 2026-12-14)
            _hudBlocks.Clear();
            _canvasGo = new GameObject("PlayCanvas");
            var canvas = _canvasGo.AddComponent<Canvas>();
            // Superposition d'écran : l'interface est placée en pixels d'écran, sans caméra. Un canevas « Screen Space –
            // Camera » se règle sur la caméra, à 0,1 m devant elle ; loin de l'origine (6 à 8 km ici), l'arrondi des
            // flottants faisait trembler le texte de 1 à 15 px à chaque image. En superposition, il reste immobile.
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            _canvasGo.AddComponent<GraphicRaycaster>();
            _root = (RectTransform)_canvasGo.transform;
            Transform r = _root;

            _hikeGroup = UiKit.Obj(r, "Randonnee", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, UiTheme.RefSize);
            UiKit.Stretch(_hikeGroup);
            BuildHike(_hikeGroup);

            _flightGroup = UiKit.Obj(r, "Vol", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, UiTheme.RefSize);
            UiKit.Stretch(_flightGroup);
            _vario = new VarioInstrument();
            _vario.Build(_flightGroup);
            _vario.SetBattery(1f);
            _gauges = new FlightGauges();
            _gauges.Build(_flightGroup);
            _approach.Build(_flightGroup);
            _fpCollapse = UiKit.Backed(_flightGroup, "FermetureFP", "", 24f, UiKit.Warm, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                      new Vector2(0f, 150f), new Vector2(600f, 32f), true);
            _fpCollapse.gameObject.SetActive(false);
            // Rappel de PTV (v18) : discret, en haut à droite sous les pièces, tant que la voile équipée est hors de sa plage.
            // v25 : en haut à gauche (sous le GPS au sol), hors de la colonne du vario.
            _ptvHud = UiKit.Backed(_flightGroup, "RappelPTV", "", 15f, UiTheme.StateWarning, TextAlignmentOptions.MidlineLeft,
                                  new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -240f), new Vector2(520f, 22f), true);
            _ptvHud.gameObject.SetActive(false);
            // Alerte de chute (v20) : bandeau au-dessus du centre, avec le mot (et non le seul son du vario).
            _sinkBanner = UiKit.Backed(_flightGroup, "ChuteRapide", "", 28f, UiKit.Soft, TextAlignmentOptions.Center,
                                       new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(700f, 44f), true);
            _sinkBanner.gameObject.SetActive(false);
            BuildProgress(_flightGroup);
            BuildProbe(_flightGroup);   // chantier 5 (P3) : sonde d'air
            BuildRecovery(_flightGroup);
            _windDial.Build(r);
            _walkCompass.Build(r);

            _help = UiKit.Backed(r, "Aide", "", 16f, new Color(1f, 1f, 1f, 0.92f), TextAlignmentOptions.Top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(960f, 48f));
            // v25.4 : le retour à la ligne passe par UiKit.Rebase, sinon un réglage de taille du texte (Fit) le remet sans
            // retour : la barre d'aide débordait à droite, sous le vario (« B : » coupé).
            _help.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Rebase(_help);
            _message = UiKit.Backed(r, "Message", "", 30f, UiKit.Gold, TextAlignmentOptions.Top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(940f, 72f));
            _message.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Rebase(_message);
            // v27 : style de la ligne du haut (cadre, pastille « ! » ou anneau) ; info dorée par défaut, sans cadre ni pastille.
            _msgBg = UiKit.BackingOf(_message);
            if (_msgBg != null)
            {
                _msgOutline = _msgBg.gameObject.AddComponent<Outline>();
                _msgOutline.effectDistance = new Vector2(UiTheme.OutlineWidth, -UiTheme.OutlineWidth);
                _msgOutline.enabled = false;
            }
            _msgIcon = UiKit.Box(_message.transform, "Icone", UiKit.Gold, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f), UiKit.Circle);
            _msgIcon.raycastTarget = false;
            _msgIcon.gameObject.SetActive(false);
            _msgBang = UiKit.Label(_msgIcon.transform, "Exclamation", "!", 17f, UiKit.Ink, TextAlignmentOptions.Center,
                                   new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f), false);
            _msgBang.raycastTarget = false;
            _msgBang.gameObject.SetActive(false);
            PlaceMessage(true);
            BuildPickups(r);
            BuildAdvice(r);
            // Technique (IPS, qualité, échelle 3D) : coin bas gauche, hors des instruments et de l'aide.
            _tech = UiKit.Backed(r, "Technique", "", 16f, new Color(0.8f, 1f, 0.8f, 0.85f), TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(240f, 14f), new Vector2(340f, 22f), true);   // à droite de « F1 : touches » et du cadran du vent

            _gps = new GpsDevice(r, _owner, IsKnown);
            _miniMap = new MiniMap(r, _owner, IsKnown);   // v22 : mini-carte à pied, coin haut droit
            _radio = new RadioBanner(r);
            _map = new MapScreen(r, _owner, IsKnown);
            _map.Teleported += p => NoteArrival(p);
            _menu = new MainMenu(r, _owner, IsKnown);
            _menu.SiteChosen += p =>
            {
                _menu.Close();
                if (_owner.TeleportTo(p)) NoteArrival(p);   // refusé en vol : le message « Pose-toi d'abord » reste affiché
            };
            _menu.Resumed += () => _menu.Close();
            _menu.ResumeRequested += () => { _menu.Close(); _owner.ResumeSaved(); };   // reprise à pied (v19)
            _menu.BulletinRequested += () => OpenBulletin();
            _menu.QuitRequested += () => _owner.QuitGame();
            _menu.TitleRequested += () => _owner.ReturnToTitle();   // « Retour au titre » (v20) : sauvegarde, puis écran titre
            _menu.VarioTestRequested += () => _testT = 0f;
            _menu.TestCoinsRequested += () => TestCoinsRequested?.Invoke();
            // Onglet « Missions » : le menu se ferme, la mission ou la leçon commence au décollage (à pied).
            // v26 : un défi ou une compétition prêts à partir passent par l'écran de chargement (préchargement, puis départ).
            _menu.Missions.MissionRequested += m =>
            {
                _menu.Close();
                // v29 : un défi prêt à partir passe par l'écran de chargement plein (nom, lieu, étapes réelles).
                if (_owner.Missions.CanStart(m))
                    _owner.LoadEpreuve(Loc.Get(m.NameKey), _owner.Missions.SiteLine(m), null, _owner.Missions.PrewarmSteps(m), () => _owner.Missions.StartMission(m));
                else _owner.Missions.StartMission(m);
            };
            _menu.Missions.LessonRequested += l => { _menu.Close(); _owner.Missions.SendToSchool(); };   // v17 : les leçons se lancent chez le moniteur
            _menu.Missions.ExerciseRequested += e => { _menu.Close(); _owner.Missions.StartExercise(e); };   // v30 : un niveau de stage se lance sur place
            _menu.Missions.StopRequested += () => { _owner.Missions.Stop("MS_STOPPED"); _owner.Competitions.Stop("CP_STOPPED"); };
            _menu.Missions.RestartRequested += () => { _menu.Close(); _owner.Missions.RestartLesson(); };   // v25.5 : recommencer la leçon
            _menu.Missions.CompetitionRequested += (c, level) =>
            {
                _menu.Close();
                // v29 : écran de chargement plein (nom, lieu, conseil) ; le préchargement avance par étapes réelles (IA, balises).
                if (_owner.Competitions.CanStart(c, level))
                    _owner.LoadEpreuve(Loc.Get(c.NameKey), _owner.Competitions.SiteLine(c), Loc.Get(CompetitionController.TipKey(c)),
                                       _owner.Competitions.PrewarmSteps(c, level), () => _owner.Competitions.Start(c, level));
                else _owner.Competitions.Start(c, level);
            };
            BuildBulletin(r);
            RegisterBlocks();
            UiKit.SnapTree(_hikeGroup);
            UiKit.SnapTree(_flightGroup);
        }

        /// <summary>v25 : enregistre les éléments du HUD (haut, bas, colonnes) pour le contrôle des chevauchements. Les fonds
        /// et les éléments contenus dans un cadre ne sont pas comptés à part (ils se recouvrent par conception).</summary>
        void RegisterBlocks()
        {
            void Reg(string n, RectTransform rt) { if (rt != null) _hudBlocks.Add((n, rt)); }
            Reg("Titre", _hikeTitle.rectTransform);
            Reg("Stats", _statsRt);
            Reg("Energie", _energyRow);
            Reg("Anemometre", _windPanel);
            Reg("Guidage", _guide.rectTransform);
            Reg("Invite", _prompt.rectTransform);
            Reg("Pieces", _coinsTxt.rectTransform);
            Reg("Aide", _help.rectTransform);
            Reg("Message", _message.rectTransform);
            Reg("Technique", _tech.rectTransform);
            Reg("Progression", _progress);
            Reg("Sonde", _probeBox);
            Reg("VentBoussole", _windDial.Block);
            Reg("Cap", _walkCompass.Block);
            Reg("Toast", _pickupBox);
            Reg("Conseil", _adviceBox);
            Reg("Remise", _recPanel);
            Reg("FermetureFP", _fpCollapse.rectTransform);
            Reg("RappelPTV", _ptvHud.rectTransform);
            Reg("ChuteRapide", _sinkBanner.rectTransform);
            Reg("VarioEInk", _vario.Root);
            Reg("Compas", _gauges.CompassBlock);
            Reg("GValeur", _gauges.GValue.rectTransform);
            Reg("GMax", _gauges.GMax.rectTransform);
            Reg("FreinG", _gauges.BrakeBox(true));
            Reg("FreinD", _gauges.BrakeBox(false));
            Reg("Barres", _gauges.Bars);
            Reg("Etat", _gauges.Status.rectTransform);
            Reg("Approche", _approach.Root);
            Reg("GPS", _gps.Frame);
            Reg("MiniCarte", _miniMap.Frame);
            Reg("Radio", _radio.Panel);
            if (SaveFlash.Current != null) Reg("Sauvegarde", SaveFlash.Current.Row);
        }

        /// <summary>Nombre de chevauchements entre éléments visibles du HUD (0 attendu). Journalise chaque paire.</summary>
        public int HudOverlapCount(string tag)
        {
            // Guidage et panneau de mission : dans d'autres canevas, ils échappaient au contrôle (texte sur texte au décrochage, 24/12/2026).
            var all = new List<(string Name, RectTransform Rt)>(_hudBlocks);
            if (GuidePanel != null) all.Add(("guidage", GuidePanel));
            if (_owner.Missions != null && _owner.Missions.TaskPanel != null) all.Add(("mission", _owner.Missions.TaskPanel));
            return HudOverlapCheck.Check(all, _root, tag, false);
        }

        RectTransform GuidePanel => (_owner.Missions != null ? _owner.Missions.GuidePanel : null) ?? (_owner.Competitions != null ? _owner.Competitions.GuidePanel : null);

        // ------------------------------------------------------------------
        // Reconstruction (changement de langue) : l'état des menus est conservé
        // ------------------------------------------------------------------

        void Rebuild()
        {
            bool menuOpen = _menu != null && _menu.IsOpen;
            var tab = _menu != null ? _menu.CurrentTab : MainMenu.Tab.Weather;
            var view = menuOpen ? _menu.CaptureView() : null;   // onglet, défilement et focus : conservés à la reconstruction
            bool mapOpen = _map != null && _map.IsOpen;
            bool bulletinOpen = _bulletinOpen;
            if (_canvasGo != null) { _canvasGo.SetActive(false); UnityEngine.Object.Destroy(_canvasGo); }   // éteint tout de suite : l'ancienne mise en page ne reste pas affichée
            Build();
            if (menuOpen) { _menu.Open(_owner.Started, tab); _menu.RestoreView(view); }
            if (bulletinOpen) { _bulletinOpen = false; OpenBulletin(); }
            if (mapOpen) _map.Open(_owner.CurrentMode == ValleyBootstrap.PlayMode.Glider);
        }

        // ------------------------------------------------------------------
        // Menus
        // ------------------------------------------------------------------

        /// <summary>Menu d'accueil au lancement : onglet « Aller à… » (v18, lot A) ; au premier lancement, il propose d'aller voir Julien.</summary>
        public void OpenStartMenu() => OpenMenu(MainMenu.Tab.Sites);

        public void OpenMenu(MainMenu.Tab tab)
        {
            _menu.Open(_owner.Started, tab);
            _menuTab = tab;
        }

        /// <summary>Échap : ferme la carte ou le bulletin d'abord, sinon ouvre/ferme le menu.</summary>
        public void ToggleMenu()
        {
            if (!Stack.TryConsumeEscape(Time.frameCount)) return;   // un seul Échap par image : jamais « ferme un panneau puis rouvre le menu »
            if (_map.IsOpen) { _map.Close(); return; }
            if (_bulletinOpen) { CloseBulletin(); return; }
            if (_menu.IsOpen)
            {
                if (_menu.Back()) return;   // Échap revient d'un cran : confirmation « Quitter », volet des pièces, brevets, fenêtres (v23)
                _menuTab = _menu.CurrentTab;
                _menu.Close();
            }
            else _menu.Open(_owner.Started, _menuTab);
        }

        /// <summary>Met la pile d'accord avec les menus réellement ouverts ; un menu refusé (carte ou bulletin par-dessus une fenêtre
        /// du jeu) est refermé tout de suite : jamais deux menus à l'écran.</summary>
        void SyncMenuStack()
        {
            bool window = WindowOpen != null && WindowOpen();
            var refused = Stack.Sync(new List<(MenuKind, bool)>
            {
                (MenuKind.Window, window), (MenuKind.Pause, _menu != null && _menu.IsOpen),
                (MenuKind.Map, _map != null && _map.IsOpen), (MenuKind.Bulletin, _bulletinOpen),
            });
            foreach (var k in refused)
            {
                if (k == MenuKind.Map && _map.IsOpen) _map.Close();
                else if (k == MenuKind.Bulletin && _bulletinOpen) CloseBulletin();
                else if (k == MenuKind.Pause && _menu.IsOpen) _menu.Close();
            }
        }

        /// <summary>B (manette) : revient d'un cran (confirmation, brevets, carte, bulletin) ; au premier niveau, ferme le menu.
        /// Sans menu ouvert, sans effet (B ne l'ouvre pas).</summary>
        public void BackPressed()
        {
            if (!MenuOpen) return;
            if (_menu.IsOpen && _menu.Back()) return;
            ToggleMenu();
        }

        /// <summary>Carte (M) : en vol, consultation seulement.</summary>
        public void ShowMap() => OpenMap();

        void OpenMap()
        {
            _map.Open(_owner.CurrentMode == ValleyBootstrap.PlayMode.Glider);
        }

        /// <summary>Ferme carte, bulletin et menu (captures, changement de mode).</summary>
        public void CloseOverlays()
        {
            if (_map.IsOpen) _map.Close();
            if (_bulletinOpen) CloseBulletin();
            if (_menu.IsOpen) _menu.Close();
        }

        /// <summary>N : taille du GPS (grand, compact, masqué).</summary>
        public void CycleGps() => _gps.CycleSize();

        /// <summary>Découverte : un site secret atteint (à pied ou par la carte) apparaît dans « Partir de… ».</summary>
        void NoteArrival(Poi p)
        {
            if (p != null && p.Secret) _discovered.Add(p.Id);
        }

        bool IsKnown(Poi p) => !p.Secret || _discovered.Contains(p.Id);

        /// <summary>v25 : zones réservées du HUD, calculées chaque image à partir de la taille réelle des textes (HudLayout).
        /// À pied : message dans la bande entre le bloc de gauche et la mini-carte, puis l'aide du bas (hors de la technique
        /// et du GPS) et le guide du vent au-dessus. En vol : pile en haut au centre (message, aide, bandeau radio, état,
        /// remise), toujours sous le message et entre le vario et la boussole, sans recouvrir la colonne de droite.</summary>
        /// <summary>Largeur du canevas en unités de référence.</summary>
        float CanvasW => ((RectTransform)_help.canvas.rootCanvas.transform).rect.width;

        /// <summary>Bande libre de l'aide du haut en vol : à droite du bloc de gauche (ou du panneau de la manche en ligne), à gauche du vario.</summary>
        void HelpBand(out float left, out float right)
        {
            left = _owner.Online != null && _owner.Online.RoundRunning ? 494f : MessageZones.StackLeft;
            right = CanvasW - (MessageZones.RefW - MessageZones.StackRight) - 36f;   // marge du fond de texte comprise
            // 24/12/2026 : le panneau de mission ou de leçon descend jusque-là : l'aide se met à sa droite.
            if (_owner.Missions != null) left = Mathf.Max(left, _owner.Missions.FlightPanelRightPx + 24f);
        }

        /// <summary>Haut souhaité de l'alerte de chute (px depuis le haut) ; la pile du haut la pousse plus bas s'il le faut.</summary>
        float _sinkTop;

        void LayoutZones(bool hike)
        {
            bool mini = _miniMap.Shown;
            bool miniLeft = !hike && mini;
            float msgTop = hike ? 116f : MessageZones.FlightEventTop;
            float cw = CanvasW, half = cw * 0.5f;   // largeur réelle du canevas : 1600 en 16:9, moins sur un écran de Mac (16:10)
            float msgL = hike ? 372f + 18f : (miniLeft ? 228f + 18f : 24f);
            float msgR = hike ? (mini ? cw - 228f : cw) - 18f : cw - 320f - 24f;   // à pied : jusqu'à la mini-carte ; en vol : jusqu'au vario
            // v27 : avec une pastille (alerte, objectif), 40 px de plus à gauche : la pastille reste hors des blocs de gauche.
            if (_msgIcon.gameObject.activeSelf) msgL += 40f;
            float msgW = HudLayout.MessageWidth(msgL, msgR, 0f, 300f);
            float msgH = HudLayout.TextHeight(_message.preferredHeight + 8f, 40f, 220f);
            UiKit.Place((RectTransform)_message.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2((msgL + msgR) * 0.5f - half, -msgTop), new Vector2(msgW, msgH));
            if (_msgIcon.gameObject.activeSelf)
            {
                // La pastille se place à gauche du texte centré (sa largeur réelle), à la hauteur de la première ligne.
                float tw = Mathf.Min(_message.GetPreferredValues(_message.text).x, msgW);
                _msgIcon.rectTransform.anchoredPosition = new Vector2(-tw * 0.5f - 26f, -_message.fontSize * 0.6f);
            }
            float y = msgTop + msgH + MessageZones.StackGap;
            float helpH;
            var helpRt = (RectTransform)_help.transform;
            if (hike)
            {
                helpH = HudLayout.TextHeight(_help.preferredHeight + 4f, 46f, 120f);
                UiKit.Place(helpRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(590f, 12f), new Vector2(430f, helpH));   // x 590 à 1020 : le flash de sauvegarde est à droite
                _windDial.SetBottom(HudLayout.WindDialBottom(70f, 12f + helpH, 8f));
                return;
            }
            // v25.4 : la barre d'aide reste dans la zone libre, entre le bloc de gauche (350) et le vario (dès 1280 : marge de 18).
            // Le texte se renvoie à la ligne dans cette largeur.
            HelpBand(out float helpLeft, out float helpRight);
            helpH = HudLayout.TextHeight(_help.preferredHeight + 4f, 48f, 160f);
            UiKit.Place(helpRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((helpLeft + helpRight) * 0.5f - half, -y), new Vector2(helpRight - helpLeft, helpH));
            y = HudLayout.Below(y, helpH, MessageZones.StackGap);
            _windDial.SetBottom(70f);
            if (_radio.Panel.gameObject.activeSelf)
            {
                var rr = _radio.Panel;
                UiKit.Place(rr, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((helpLeft + helpRight) * 0.5f - half, -y), new Vector2(helpRight - helpLeft, _radio.FitTo(helpRight - helpLeft)));
                y = HudLayout.Below(y, rr.sizeDelta.y, MessageZones.StackGap);
            }
            // 24/12/2026 : guidage (balise, cible) puis état de la voile, l'un sous l'autre : « DÉCROCHAGE » s'écrivait sur le guidage.
            // Sous le panneau de mission, la bande reprend toute sa largeur (le guidage, 600 px, touchait le vario).
            float bandX = (MessageZones.StackLeft + helpRight) * 0.5f - half;
            var task = _owner.Missions != null ? _owner.Missions.TaskPanel : null;
            if (task != null && task.gameObject.activeInHierarchy) y = Mathf.Max(y, HudLayout.Below(-task.anchoredPosition.y, task.sizeDelta.y, MessageZones.StackGap));
            var guide = GuidePanel;
            if (guide != null)
            {
                guide.anchoredPosition = new Vector2(bandX, -y);
                y = HudLayout.Below(y, guide.sizeDelta.y, MessageZones.StackGap);
            }
            if (_gauges.Status.gameObject.activeInHierarchy)
            {
                _gauges.Status.rectTransform.anchoredPosition = new Vector2(bandX, -y);
                y = HudLayout.Below(y, MessageZones.StatusHeight, MessageZones.StackGap);
            }
            if (_recPanel.gameObject.activeInHierarchy) _recPanel.anchoredPosition = new Vector2(0f, -y);
            // Alerte de chute : ancrée en haut comme le reste de la pile, donc jamais sur le guidage ni sur l'état de la voile.
            if (_sinkBanner.gameObject.activeSelf)
                UiKit.Place(_sinkBanner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(bandX, -Mathf.Max(y, _sinkTop)), _sinkBanner.rectTransform.sizeDelta);
        }

        /// <summary>Téléportation hors menus (captures, outils) : la découverte est notée.</summary>
        public void Teleported(Poi p) => NoteArrival(p);

        // ------------------------------------------------------------------
        // Mise à jour (chaque image)
        // ------------------------------------------------------------------

        public void Refresh(float dt)
        {
            // Disposition du clavier changée (AZERTY / QWERTY) : les textes portant des touches sont reconstruits.
            Loc.PollKeyLayout();
            if (_rebuildPending) { _rebuildPending = false; Rebuild(); }   // taille du texte changée : la mise en page suit (v20)
            _fpsAcc += Time.unscaledDeltaTime;
            _fpsFrames++;
            if (_fpsAcc >= 0.5f)
            {
                _fps = Mathf.RoundToInt(_fpsFrames / _fpsAcc);
                _fpsAcc = 0f;
                _fpsFrames = 0;
            }
            HandleKeys();

            // v27 : un menu ou une fenêtre cache le HUD : le message ne s'écoule pas pendant qu'on ne le voit pas.
            // V34 : portée des messages (à pied / mode parapente) : un message d'une autre portée est retiré avant d'être affiché, même
            // si une fenêtre figeait son minuteur.
            _queue.SetContext(_owner.CurrentMode == ValleyBootstrap.PlayMode.Hike ? MessageScope.OnFoot : MessageScope.InFlight);
            _advice.SetContext(_owner.CurrentMode == ValleyBootstrap.PlayMode.Hike ? MessageScope.OnFoot : MessageScope.InFlight);
            if (!Modal) _queue.Tick(dt);
            // Message : fondu en 0,25 s à l'apparition, en 0,8 s à la disparition (le texte ne bouge pas).
            var cur = _queue.Current;
            float left = cur != null ? cur.Left : 0f, total = cur != null ? cur.Total : 0f;
            float fade = Mathf.Clamp01(left / 0.8f) * Mathf.Clamp01((total - left) / 0.25f);
            ApplyMessageStyle(cur != null ? MessageStyles.Of(cur.Kind) : MessageStyle.Info);
            _message.text = _queue.Text;
            _message.color = new Color(_msgTint.r, _msgTint.g, _msgTint.b, fade);
            if (_msgIcon.gameObject.activeSelf) _msgIcon.color = new Color(_msgTint.r, _msgTint.g, _msgTint.b, fade);
            if (_msgBang.gameObject.activeSelf) _msgBang.color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, fade);
            _textAcc += dt;
            _textTick = _textAcc >= 0.25f;
            if (_textTick) _textAcc = 0f;
            if (VarioTesting)
            {
                _testT += dt;
                if (_testT > 7f) _testT = -1f;
            }

            bool hike = _owner.CurrentMode == ValleyBootstrap.PlayMode.Hike;
            bool menu = MenuOpen;
            bool modal = Modal;
            RefreshPickupsAndAdvice(dt, hike, modal);   // v26 : toast de ramassage et conseil du moniteur
            _hikeGroup.gameObject.SetActive(hike && !modal);
            _flightGroup.gameObject.SetActive(!hike && !modal);
            _message.gameObject.SetActive(!modal);
            _gps.Suspend(modal || (!hike && GameSettings.HudMode != GameSettings.HudFull));
            _gps.Tick(dt, !hike);
            // v22 : mini-carte à pied, et au sol avant le décollage (voile étalée, gonflage) ; le regard oriente la carte.
            var pg = _owner.Parapente;
            bool onGround = pg != null && (pg.CurrentState == Paraglider.State.Inflating || pg.CurrentState == Paraglider.State.Ground);
            _miniMap.Place(!hike);   // v25 : à pied à droite ; au sol (vol non commencé) à gauche, où le vario ne va pas
            _miniMap.Tick(dt, (hike || onGround) && !modal && !menu, _owner.Cam != null ? _owner.Cam.transform.forward : Vector3.forward);
            // La bannière radio se tait pendant le panneau de remise (même place à l'écran, v18 lot A).
            _radio.Tick(dt, _owner, !hike && !modal && !_recPanel.gameObject.activeSelf);
            SyncMenuStack();
            if (_map.IsOpen) _map.Tick();
            if (_menu.IsOpen) _menu.Tick(dt);
            if (_bulletinOpen)
            {
                _bulletinTimer += dt;
                if (_bulletinTimer > 2f) RefreshBulletin();
            }
            if (hike) RefreshHike(dt); else RefreshFlight(dt);
            RefreshProbe(hike);
            TrackEnergyAdvice(dt, !hike);
            RefreshWindDial(!hike, modal);
            RefreshWalkCompass(hike, modal);            // v26 : boussole à pied (GPS de poignet)
            RefreshTech();
            LayoutZones(hike);      // v25 : zones réservées (message, aide, bandeau, état, remise, vent)
            UiKit.SyncBackings();   // fonds des textes : suivent leur texte (v20)
            // v25 : contrôle des chevauchements en éditeur et en capture (une fois par seconde, chaque paire journalisée une fois).
            if (Application.isEditor)
            {
                _overlapT -= dt;
                if (_overlapT <= 0f) { _overlapT = 1f; HudOverlapCheck.Check(_hudBlocks, _root, "auto", true); }
            }
        }

        void HandleKeys()
        {
            // v25.3 : pendant la saisie d'un texte (code secret, nom), les lettres n'ouvrent ni carte, ni bulletin, ni interface.
            if (UiKit.TextEntry) return;
            var kb = Keyboard.current;
            if (kb != null && kb.uKey.wasPressedThisFrame && !MenuOpen && !Modal) ProbeAir();   // chantier 5 (P3) : U = sonde d'air
            // Raccourcis manette (v18) : Select seul = carte ; Select + croix = GPS, bulletin, interface (PlayInput).
            var pin = PlayInputReader.Read();
            bool k = kb != null;
            if (((k && (kb.FindKeyOnCurrentKeyboardLayout("m") ?? kb.mKey).wasPressedThisFrame) || pin.MapPressed))   // carte : la lettre M, quelle que soit la disposition
            {
                if (_map.IsOpen) _map.Close();
                else if (!_menu.IsOpen && !_bulletinOpen && !(WindowOpen != null && WindowOpen())) OpenMap();
            }
            if (((k && kb.nKey.wasPressedThisFrame) || pin.GpsPressed) && !MenuOpen) _gps.CycleSize();
            // T : bulletin. Jamais par-dessus le menu (v17, lot 7) : la garde !MenuOpen laisse le menu au premier plan.
            if ((k && kb.tKey.wasPressedThisFrame) || pin.BulletinPressed)
            {
                if (_bulletinOpen) CloseBulletin(); else if (!Modal) OpenBulletin();
            }
            // v22 : J affiche ou masque la mini-carte (réglage gardé) ; PageUp / PageDown la zooment. Jamais par-dessus un menu.
            if (k && kb.jKey.wasPressedThisFrame && !MenuOpen && !_bulletinOpen && !_map.IsOpen)
            {
                GameSettings.SetMiniMapOn(!GameSettings.MiniMapOn);
                Message(Loc.Get(GameSettings.MiniMapOn ? "MINIMAP_SHOWN" : "MINIMAP_HIDDEN"), 2f);
            }
            if (k && kb.pageUpKey.wasPressedThisFrame && !MenuOpen) _miniMap.ZoomBy(-1);
            if (k && kb.pageDownKey.wasPressedThisFrame && !MenuOpen) _miniMap.ZoomBy(1);
            if (k && (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) && !MenuOpen) _gps.ZoomBy(-1);
            if (k && (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) && !MenuOpen) _gps.ZoomBy(1);
            // G n'a pas de réglage ici : la qualité se règle dans Réglages (v17) ; G sert à l'avance rapide en compétition.
            // H : interface en vol (complète, réduite, immersion) ; la touche H n'a pas d'autre usage.
            if (((k && kb.hKey.wasPressedThisFrame) || pin.HudPressed) && !MenuOpen)
            {
                int m = (GameSettings.HudMode + 1) % 3;
                GameSettings.SetHudMode(m);
                Message(Loc.F("TOAST_HUD", Loc.Get(HudModeKey(m))), 2.5f);
            }
        }

        /// <summary>Vent sur la boussole (v22) : direction d'où il vient (flèche) et vitesse dans l'unité choisie. Sans
        /// anémomètre : direction indicative et « vitesse : manche à air ». Hors des menus et des fenêtres.</summary>
        void RefreshWindDial(bool flying, bool modal)
        {
            if (modal || _owner.Region == null || _owner.Weather == null)
            {
                _windDial.Set(false, false, 0f, 0f, "", false, "");
                return;
            }
            if (flying)   // UI lot 1 : en vol, le vent est sur le compas (FlightGauges) : pas de second cadran
            {
                _windDial.Set(false, false, 0f, 0f, "", false, "");
                return;
            }
            SN.Vector3 pos;
            float heading = 0f;
            if (flying)
            {
                var pg = _owner.Parapente;
                pos = pg.PilotWorldPosition();
                heading = pg.HeadingDeg;
            }
            else pos = _owner.Walker.Position;
            // Même hauteur que l'anémomètre : 1,8 m au-dessus du sol à pied ; le point du pilote en vol.
            float y = flying ? pos.Y : _owner.Region.GroundAt(pos.X, pos.Z) + 1.8f;
            var wind = _owner.Weather.WindAt(new SN.Vector3(pos.X, y, pos.Z), (float)_owner.Weather.TimeS);
            bool anemometer = _owner.AnemometerOwned != null && _owner.AnemometerOwned();
            string speed = anemometer ? GameSettings.SpeedNumber(Mathf.Sqrt(wind.X * wind.X + wind.Z * wind.Z)) + " " + GameSettings.SpeedUnit : "";
            bool compact = flying && GameSettings.HudMode == GameSettings.HudImmersion;
            _windDial.Set(true, compact, WindDial.FromBearingDeg(wind.X, wind.Z), heading, speed, !anemometer, Loc.Get("GPS_WIND"));
        }

        /// <summary>Heure du jour « hh:mm » (v29).</summary>
        static string ClockText(float h) => ((int)h).ToString("00") + ":" + ((int)((h % 1f) * 60f)).ToString("00");

        /// <summary>Conseil de fatigue (v29) : un message quand l'énergie passe sous le seuil (à pied : se reposer ou manger ;
        /// en vol : la voile répond moins vite), et quand on veut courir sans en avoir la force. Espacés, jamais en rafale.</summary>
        void TrackEnergyAdvice(float dt, bool flying)
        {
            _tiredCd -= dt;
            _runCd -= dt;
            var w = _owner.Walker;
            if (w == null || !GameSettings.Fatigue) return;
            bool low = w.Energy < EnergyRules.LowLevel;
            if (low && !_energyLow && _tiredCd <= 0f)
            {
                Message(PlayTexts.Get(flying ? "TOAST_TIRED_FLY" : "TOAST_TIRED_HIKE"), 5f);
                _tiredCd = 30f;
            }
            _energyLow = low;
            if (!flying && w.InputRun && !EnergyRules.CanRun(w.Energy) && _runCd <= 0f)
            {
                Message(PlayTexts.Get("TOAST_CANT_RUN"), 3f);
                _runCd = 10f;
            }
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }
    }
}
