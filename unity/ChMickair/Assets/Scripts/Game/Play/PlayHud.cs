using System;
using System.Collections.Generic;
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

    public sealed class PlayHud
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
        /// <summary>Boussole à pied (v26) : cap, avec le GPS de poignet (position et cap).</summary>
        readonly WalkCompass _walkCompass = new WalkCompass();
        // v25 : éléments visibles du HUD, comptés par le contrôle des chevauchements (HudOverlapCheck), et cadre du bloc d'infos.
        readonly List<(string Name, RectTransform Rt)> _hudBlocks = new List<(string, RectTransform)>();
        RectTransform _statsRt;
        float _overlapT;
        float _flightSec;
        Paraglider.State _prevState = Paraglider.State.Ground;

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
            _settingsChanged = () =>
            {
                if (GameSettings.TextScaleIndex != _builtScale) _rebuildPending = true;
                if (_menu != null && _menu.IsOpen) _menu.Refresh();
            };
            GameSettings.Changed += _settingsChanged;
        }

        Action _settingsChanged;

        /// <summary>Retire les abonnements statiques (langue, réglages) : la scène est déchargée (changement de région).</summary>
        public void Dispose()
        {
            Loc.LanguageChanged -= Rebuild;
            if (_settingsChanged != null) GameSettings.Changed -= _settingsChanged;
            _settingsChanged = null;
        }

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        void Build()
        {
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
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasGo.AddComponent<GraphicRaycaster>();
            _root = (RectTransform)_canvasGo.transform;
            Transform r = _root;

            _hikeGroup = UiKit.Obj(r, "Randonnee", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 900f));
            UiKit.Stretch(_hikeGroup);
            BuildHike(_hikeGroup);

            _flightGroup = UiKit.Obj(r, "Vol", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 900f));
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
            _ptvHud = UiKit.Backed(_flightGroup, "RappelPTV", "", 15f, new Color(1f, 0.75f, 0.45f, 0.95f), TextAlignmentOptions.MidlineLeft,
                                  new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -240f), new Vector2(520f, 22f), true);
            _ptvHud.gameObject.SetActive(false);
            // Alerte de chute (v20) : bandeau au-dessus du centre, avec le mot (et non le seul son du vario).
            _sinkBanner = UiKit.Backed(_flightGroup, "ChuteRapide", "", 28f, UiKit.Soft, TextAlignmentOptions.Center,
                                       new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(700f, 44f), true);
            _sinkBanner.gameObject.SetActive(false);
            BuildProgress(_flightGroup);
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
            PlaceMessage(true);
            BuildPickups(r);
            BuildAdvice(r);
            // Technique (IPS, qualité, échelle 3D) : coin bas gauche, hors des instruments et de l'aide.
            _tech = UiKit.Backed(r, "Technique", "", 16f, new Color(0.8f, 1f, 0.8f, 0.85f), TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 14f), new Vector2(560f, 22f), true);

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
                if (_owner.Missions.CanStart(m)) _owner.LoadEpreuve(ChMickair.Game.Missions.MissionText.F("LOAD_EPREUVE", Loc.Get(m.NameKey)), () => _owner.Missions.Prewarm(m), () => _owner.Missions.StartMission(m));
                else _owner.Missions.StartMission(m);
            };
            _menu.Missions.LessonRequested += l => { _menu.Close(); _owner.Missions.SendToSchool(); };   // v17 : les leçons se lancent chez le moniteur
            _menu.Missions.StopRequested += () => { _owner.Missions.Stop("MS_STOPPED"); _owner.Competitions.Stop("CP_STOPPED"); };
            _menu.Missions.RestartRequested += () => { _menu.Close(); _owner.Missions.RestartLesson(); };   // v25.5 : recommencer la leçon
            _menu.Missions.CompetitionRequested += (c, level) =>
            {
                _menu.Close();
                if (_owner.Competitions.CanStart(c, level)) _owner.LoadEpreuve(ChMickair.Game.Missions.MissionText.F("LOAD_EPREUVE", Loc.Get(c.NameKey)), () => _owner.Competitions.Prewarm(c, level), () => _owner.Competitions.Start(c, level));
                else _owner.Competitions.Start(c, level);
            };
            BuildBulletin(r);
            RegisterBlocks();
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

        /// <summary>v26 : toast de ramassage (objet, pièces gagnées) : une file propre, un message à la fois, en bas au centre.</summary>
        void BuildPickups(Transform r)
        {
            _pickupBox = UiKit.Panel(r, "Toast", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(440f, 46f), 0.92f).rectTransform;
            _pickupBar = UiKit.Box(_pickupBox, "Bordure", UiKit.Gold, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(5f, 46f));
            _pickupBar.raycastTarget = false;
            _pickupIcon = UiKit.Box(_pickupBox, "Icone", UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(22f, 22f), UiKit.Circle);
            _pickupIcon.raycastTarget = false;
            _pickupRing = UiKit.Box(_pickupIcon.transform, "Anneau", Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f), UiKit.RingOf(0.2f));
            _pickupRing.raycastTarget = false;
            _pickupRing.gameObject.SetActive(false);
            _pickupTxt = UiKit.Label(_pickupBox, "Texte", "", 18f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                     new Vector2(50f, -11f), new Vector2(376f, 24f), true);
            _pickupTxt.textWrappingMode = TextWrappingModes.NoWrap;
            _pickupTxt.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Shrinkable(_pickupTxt, 0.6f);
            _pickupBox.gameObject.SetActive(false);
        }

        /// <summary>v26 : conseil du moniteur (à pied) : bandeau cyan au bas, étiquette « CONSEIL », texte sur deux lignes au plus.</summary>
        void BuildAdvice(Transform r)
        {
            _adviceBox = UiKit.Panel(r, "Conseil", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(660f, 58f), 0.92f).rectTransform;
            _adviceBar = UiKit.Box(_adviceBox, "Bordure", UiKit.Cyan, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(5f, 58f));
            _adviceBar.raycastTarget = false;
            _adviceTag = UiKit.Label(_adviceBox, "Etiquette", "", 13f, UiKit.Cyan, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                     new Vector2(18f, -7f), new Vector2(620f, 18f), true);
            _adviceTxt = UiKit.Paragraph(_adviceBox, "Texte", 16f, UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(18f, -26f), 628f);
            _adviceBox.gameObject.SetActive(false);
        }

        /// <summary>Toast de ramassage (v26) : pièces gagnées, objet trouvé, pièce spéciale. Sa propre file, à côté du message du haut.</summary>
        public void Pickup(string text, PickupKind kind, float seconds = 3f) => _pickups.Post(text, seconds, MessageKind.Toast, (int)kind);

        /// <summary>Conseil du moniteur (v26) : bandeau du bas, à pied. Sa propre file ; un conseil reste lisible sept secondes.</summary>
        public void Advice(string text, float seconds = 7f) => _advice.Post(text, seconds, MessageKind.Event);

        /// <summary>Toast et conseil (v26) : mise à jour chaque image (fondu, icône, texte, cadre selon le texte).</summary>
        void RefreshPickupsAndAdvice(float dt, bool hike, bool modal)
        {
            _pickups.Tick(dt);
            _advice.Tick(dt);
            var p = _pickups.Current;
            bool show = p != null && !modal;
            if (_pickupBox.gameObject.activeSelf != show) _pickupBox.gameObject.SetActive(show);
            if (show)
            {
                float fade = Mathf.Clamp01(p.Left / 0.5f) * Mathf.Clamp01((p.Total - p.Left) / 0.2f);
                var kind = (PickupKind)p.Tag;
                Color c = PickupColor(kind);
                if (kind != _pickupShown)
                {
                    _pickupShown = kind;
                    _pickupIcon.sprite = kind == PickupKind.Item ? null : UiKit.Circle;
                    _pickupIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, kind == PickupKind.Item ? 45f : 0f);
                    _pickupIcon.rectTransform.sizeDelta = kind == PickupKind.Item ? new Vector2(18f, 18f) : new Vector2(22f, 22f);
                    _pickupRing.gameObject.SetActive(kind == PickupKind.Special);
                }
                _pickupBox.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.07f, 0.92f * fade);
                _pickupBar.color = new Color(c.r, c.g, c.b, fade);
                _pickupIcon.color = new Color(c.r, c.g, c.b, fade);
                _pickupRing.color = new Color(1f, 1f, 1f, fade);
                if (_pickupTxt.text != p.Text) UiKit.SetText(_pickupTxt, p.Text);
                _pickupTxt.color = new Color(UiKit.Soft.r, UiKit.Soft.g, UiKit.Soft.b, fade);
            }
            var a = _advice.Current;
            bool showA = a != null && hike && !modal;
            if (_adviceBox.gameObject.activeSelf != showA) _adviceBox.gameObject.SetActive(showA);
            if (!showA) return;
            float fadeA = Mathf.Clamp01(a.Left / 0.8f) * Mathf.Clamp01((a.Total - a.Left) / 0.25f);
            if (_adviceTxt.text != a.Text)
            {
                UiKit.SetText(_adviceTag, Loc.Get("ADVICE_TAG"));
                UiKit.SetText(_adviceTxt, a.Text);
                _adviceTxt.ForceMeshUpdate();
                float h = Mathf.Max(58f, 30f + Mathf.Ceil(_adviceTxt.preferredHeight));
                _adviceBox.sizeDelta = new Vector2(660f, h);
                _adviceBar.rectTransform.sizeDelta = new Vector2(5f, h);
            }
            _adviceBox.GetComponent<Image>().color = new Color(0.03f, 0.06f, 0.08f, 0.92f * fadeA);
            _adviceBar.color = new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, fadeA);
            _adviceTag.color = new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, fadeA);
            _adviceTxt.color = new Color(UiKit.Soft.r, UiKit.Soft.g, UiKit.Soft.b, fadeA);
        }

        static Color PickupColor(PickupKind k)
        {
            switch (k)
            {
                case PickupKind.Item: return UiKit.Cyan;
                case PickupKind.Special: return MapColors.SpecialCoin;
                default: return UiKit.Gold;
            }
        }

        /// <summary>Boussole à pied (v26) : le cap, quand le GPS de poignet est emporté (position et cap) ; à pied seulement.</summary>
        void RefreshWalkCompass(bool hike, bool modal)
        {
            bool on = hike && !modal && GearLoadout.HasGps(PlayerInventory.Shared);
            float deg = Mathf.Repeat(_owner.Walker.Heading * Mathf.Rad2Deg, 360f);
            _walkCompass.Set(on, deg);
        }

        /// <summary>Nombre de chevauchements entre éléments visibles du HUD (0 attendu). Journalise chaque paire.</summary>
        public int HudOverlapCount(string tag) => HudOverlapCheck.Check(_hudBlocks, _root, tag, false);

        /// <summary>Progression de l'étalage et du pliage : « Étalage de la voile… 45 % » et une barre fine dessous.</summary>
        /// <summary>Panneau des étapes (v12, ordre v14) : 1. se relever (crash), 2. remettre la voile, 3. repartir ou ranger.
        /// Chaque étape a sa ligne clavier et, si une manette est branchée, sa ligne manette ; la première non faite est en
        /// surbrillance, une étape faite est cochée. Il reste affiché jusqu'au départ ou au rangement de la voile, mais se
        /// masque quand le menu « Au sol » est ouvert (un seul panneau à la fois).</summary>
        void BuildRecovery(Transform g)
        {
            _recPanel = UiKit.Panel(g, "Remise", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(640f, 200f), 0.9f).rectTransform;
            UiKit.Label(_recPanel, "Titre", Loc.Get("REC_TITLE"), 20f, UiKit.Gold, TextAlignmentOptions.MidlineLeft,
                        new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(600f, 28f), true);
            for (int i = 0; i < 3; i++)
            {
                var row = UiKit.Obj(_recPanel, "Etape" + (i + 1), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -46f - 58f * i), new Vector2(616f, 54f));
                _recRow[i] = row;
                _recBg[i] = UiKit.Box(row, "Fond", new Color(1f, 0.91f, 0.45f, 0.18f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(616f, 54f));
                _recMark[i] = UiKit.Box(row, "Marque", new Color(0.4f, 0.44f, 0.48f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(16f, 16f));
                _recMain[i] = UiKit.Label(row, "Texte", "", 17f, UiKit.Soft, TextAlignmentOptions.MidlineLeft,
                                          new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -8f), new Vector2(580f, 24f), true);
                _recPad[i] = UiKit.Label(row, "Manette", "", 14f, UiKit.Muted, TextAlignmentOptions.MidlineLeft,
                                         new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(340f, 20f), true);
            }
            // Barre de la remise (étape 2), à droite de la ligne manette de l'étape 2.
            _recBar = UiKit.Box(_recRow[1], "Remise", new Color(0f, 0f, 0f, 0.5f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(452f, 12f), new Vector2(150f, 8f));
            _recBarFill = UiKit.Box(_recBar.transform, "Niveau", UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 8f));
            _recBarFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _recBar.gameObject.SetActive(false);
            _recPanel.gameObject.SetActive(false);
        }

        /// <summary>Étapes utiles selon l'état (RecoveryGuide) : lignes, coches, surbrillance, barre de remise.</summary>
        void RefreshRecovery(Paraglider pg)
        {
            _recovery.Update(new RecoveryGuide.Input
            {
                State = pg.CurrentState,
                Spread = pg.Stowage == Paraglider.WingStowage.Spread,
                CanopyNeedsRighting = pg.CanopyNeedsRighting,
                CanopyDown = pg.CanopyDown,
                RightingProgress = pg.RightingProgress,
            });
            // Un seul panneau à la fois : le menu « Au sol » ouvert (GroundActions) masque ce guide.
            bool resultUp = _owner.Competitions != null && _owner.Competitions.ResultVisible;   // le résultat de compétition passe avant
            bool visible = _recovery.Active && !_owner.GroundMenuOpen && !resultUp;
            _recPanel.gameObject.SetActive(visible);
            if (!visible) return;
            bool pad = Gamepad.current != null;
            bool[] show = { _recovery.Show1, _recovery.Show2, _recovery.Show3 };
            bool[] done = { _recovery.Done1, _recovery.Done2, false };
            string[] keys = { "REC_1", "REC_2", "REC_3" };
            string[] padKeys = { "REC_1_PAD", "REC_2_PAD", "REC_3_PAD" };
            int slot = 0;
            for (int i = 0; i < 3; i++)
            {
                _recRow[i].gameObject.SetActive(show[i]);
                if (!show[i]) continue;
                // Lignes empilées : l'étape suivante remonte quand une étape n'est pas affichée.
                _recRow[i].anchoredPosition = new Vector2(12f, -46f - 58f * slot);
                slot++;
                bool current = _recovery.Current == i + 1;
                _recBg[i].gameObject.SetActive(current);
                bool isDone = done[i];
                _recMark[i].color = isDone ? new Color(0.45f, 1f, 0.55f) : current ? UiKit.Gold : new Color(0.4f, 0.44f, 0.48f);
                UiKit.SetText(_recMain[i], slot + ". " + Loc.Get(keys[i]));   // numéro d'affichage (slot déjà incrémenté), pas l'index
                _recMain[i].color = isDone ? new Color(0.7f, 0.85f, 0.75f, 0.85f) : current ? Color.white : UiKit.Muted;
                UiKit.SetText(_recPad[i], pad ? Loc.Get(padKeys[i]) : "");
                _recPad[i].gameObject.SetActive(pad);
            }
            // Barre de la remise : sous l'étape 1 tant que la voile se retourne (frein tenu).
            bool righting = pg.RightingProgress > 0f && _recovery.Current == 2;
            _recBar.gameObject.SetActive(righting);
            if (righting) _recBarFill.rectTransform.sizeDelta = new Vector2(150f * pg.RightingProgress, 8f);
            // Hauteur du panneau selon le nombre de lignes (pas de vide sous la dernière).
            int rows = slot;
            _recPanel.sizeDelta = new Vector2(640f, 56f + 58f * rows - 4f);
        }

        void BuildProgress(Transform g)
        {
            // v25 : au-dessus des freins (zone réservée : leur bord haut est à 192 px du bas).
            _progress = UiKit.Obj(g, "Progression", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 214f), new Vector2(620f, 52f));
            _progressTxt = UiKit.Backed(_progress, "Texte", "", 24f, UiKit.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                                       new Vector2(0f, -2f), new Vector2(620f, 32f));
            var bar = UiKit.Box(_progress, "Barre", new Color(0f, 0f, 0f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(360f, 8f));
            _progressFill = UiKit.Box(bar.transform, "Niveau", UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(360f, 8f));
            _progress.gameObject.SetActive(false);
        }

        void BuildHike(Transform g)
        {
            UiKit.Panel(g, "FondTitre", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -6f), new Vector2(360f, 40f), 0.6f);
            _hikeTitle = UiKit.Label(g, "Titre", "", 20f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(700f, 30f));

            // Panneau de stats (haut à gauche).
            // v20 : panneau assez haut pour la ligne « hors sentier » (sous les cinq valeurs) ; l'énergie se place dessous.
            // Pas des lignes et hauteur suivent la taille du texte (v20, 100 à 150 %) : rien ne se chevauche.
            float step = 25f * GameSettings.TextScale, statsH = Mathf.Max(204f, 14f + step * 7f + 4f);
            _builtScale = GameSettings.TextScaleIndex;
            var panel = UiKit.Panel(g, "Stats", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -50f), new Vector2(340f, statsH), 0.82f).rectTransform;
            _statsRt = panel;
            string[] labels = { "HUD_ALT", "HUD_SPEED", "HUD_DIST", "HUD_ELEV", "HUD_TIME" };
            var values = new TextMeshProUGUI[5];
            for (int i = 0; i < 5; i++)
            {
                UiKit.Label(panel, "Libelle" + i, Loc.Get(labels[i]), 16f, new Color(1, 1, 1, 0.78f), TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -14f - step * i), new Vector2(140f, 24f), true);
                values[i] = UiKit.Label(panel, "Valeur" + i, "", 16f, UiKit.Soft, TextAlignmentOptions.MidlineRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -14f - step * i), new Vector2(200f, 24f), true);
            }
            _altV = values[0];
            _speedV = values[1];
            _distV = values[2];
            _elevV = values[3];
            _timeV = values[4];
            _trailTxt = UiKit.Label(panel, "Sentier", "", 16f, new Color(0.8f, 1f, 0.8f, 0.9f), TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -14f - step * 5f), new Vector2(300f, 26f), true);
            // Trajet à pied ou à vélo (v25) : sous « sur le sentier » ; vide hors trajet valide.
            _tripTxt = UiKit.Label(panel, "Trajet", "", 15f, new Color(0.85f, 0.97f, 1f), TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -14f - step * 6f), new Vector2(308f, 24f), true);

            // Énergie (si la fatigue est active).
            _energyRow = UiKit.Panel(g, "Energie", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -(58f + statsH)), new Vector2(340f, 34f), 0.82f).rectTransform;
            _energyLabel = UiKit.Label(_energyRow, "Libelle", "", 16f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(110f, 22f), true);
            var bar = UiKit.Box(_energyRow, "Fond", new Color(0f, 0f, 0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120f, 0f), new Vector2(204f, 12f));
            _energyFill = UiKit.Box(bar.transform, "Niveau", new Color(0.55f, 0.85f, 0.45f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(204f, 12f));
            _energyFill.rectTransform.pivot = new Vector2(0f, 0.5f);

            // Destination (haut au centre), invite d'action (bas au centre), pièces et réglages (haut à droite).
            _guide = UiKit.Backed(g, "Guidage", "", 18f, new Color(1f, 0.95f, 0.7f), TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(-420f, -78f), new Vector2(840f, 28f));
            _prompt = UiKit.Backed(g, "Invite", "", 26f, UiKit.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 132f), new Vector2(800f, 40f));   // v25 : x 400 à 1200, hors du GPS
            _coinsTxt = UiKit.Backed(g, "Pieces", "", 16f, new Color(1f, 0.85f, 0.3f), TextAlignmentOptions.MidlineRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -16f), new Vector2(520f, 24f), true);

            // Anémomètre (sous les stats, à gauche ; masqué sans l'accessoire).
            _windPanel = UiKit.Panel(g, "Anemometre", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -(102f + statsH)), new Vector2(340f, 118f), 0.82f).rectTransform;
            _windHead = UiKit.Label(_windPanel, "Titre", "", 15f, UiKit.Gold, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(308f, 22f), true);
            _windWind = UiKit.Label(_windPanel, "Vent", "", 16f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -34f), new Vector2(308f, 24f), true);
            _windDir = UiKit.Label(_windPanel, "Direction", "", 16f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -58f), new Vector2(308f, 24f), true);
            // v26 : le verdict (« Pas de décollage ici : terrain impraticable ») se renvoie à la ligne dans le panneau, qui s'allonge :
            // il ne passe plus sur la ligne « vient du S ».
            _windVerdict = UiKit.Paragraph(_windPanel, "Verdict", 18f, UiKit.Soft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -84f), 308f);
            _windPanel.gameObject.SetActive(false);
        }

        /// <summary>Ligne du trajet (v25) dans le bloc d'infos à pied : « Trajet à pied : 1,4 km · +210 m ». Le texte vient de HikeFlyGame.</summary>
        public void SetTripPanel(bool on, string text)
        {
            if (_tripTxt == null) return;
            string want = on ? text : "";
            if (_tripTxt.text != want) UiKit.SetText(_tripTxt, want);   // chaque image : n'écrit que si le texte change
        }

        /// <summary>Anémomètre à pied : affiché (on possède l'accessoire) avec le vent moyen, les rafales, la direction et le verdict
        /// de décollage (texte et couleur). Masqué : rien. Les textes viennent de HikeFlyGame (qui lit la simulation).</summary>
        public void SetWindPanel(bool on, string head, string wind, string dir, string verdict, Color verdictColor)
        {
            if (_windPanel == null) return;
            if (_windPanel.gameObject.activeSelf != on) _windPanel.gameObject.SetActive(on);
            if (!on) return;
            UiKit.SetText(_windHead, head);
            UiKit.SetText(_windWind, wind);
            UiKit.SetText(_windDir, dir);
            UiKit.SetText(_windVerdict, verdict);
            _windVerdict.color = verdictColor;
            _windVerdict.ForceMeshUpdate();
            float vh = Mathf.Max(26f, Mathf.Ceil(_windVerdict.preferredHeight));
            _windVerdict.rectTransform.sizeDelta = new Vector2(308f, vh);
            _windPanel.sizeDelta = new Vector2(340f, 84f + vh + 12f);
        }

        void BuildBulletin(Transform r)
        {
            _bulletin = UiKit.Panel(r, "Bulletin", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 630f), 1f).rectTransform;
            var viewport = UiKit.Obj(_bulletin, "Zone", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(660f, 560f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0.001f);
            _bulletinContent = UiKit.Obj(viewport, "Contenu", new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(660f, 560f));
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.content = _bulletinContent;
            sr.viewport = viewport;
            sr.horizontal = false;
            sr.scrollSensitivity = 26f;
            _bulletinText = UiKit.Paragraph(_bulletinContent, "Texte", 16f, UiKit.Soft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, 0f), 640f);
            UiKit.Button(_bulletin, Loc.Get("BULLETIN_CLOSE"), 17f, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -588f), new Vector2(660f, 36f), () => CloseBulletin());
            _bulletin.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Reconstruction (changement de langue) : l'état des menus est conservé
        // ------------------------------------------------------------------

        void Rebuild()
        {
            bool menuOpen = _menu != null && _menu.IsOpen;
            var tab = _menu != null ? _menu.CurrentTab : MainMenu.Tab.Weather;
            bool mapOpen = _map != null && _map.IsOpen;
            bool bulletinOpen = _bulletinOpen;
            if (_canvasGo != null) { _canvasGo.SetActive(false); UnityEngine.Object.Destroy(_canvasGo); }   // éteint tout de suite : l'ancienne mise en page ne reste pas affichée
            Build();
            if (menuOpen) _menu.Open(_owner.Started, tab);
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

        /// <summary>Ouvre le bulletin par-dessus le reste (touche T).</summary>
        public void ShowBulletin()
        {
            if (!_bulletinOpen) OpenBulletin();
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

        void RefreshBulletin()
        {
            if (_bulletinText == null || _owner.Weather == null) return;
            _bulletinText.text = BulletinText.Build(_owner.Weather, _owner.Region);
            _bulletinText.ForceMeshUpdate();
            _bulletinContent.sizeDelta = new Vector2(660f, Mathf.Max(_bulletinText.preferredHeight + 12f, 560f));
            _bulletinTimer = 0f;
        }

        /// <summary>Découverte : un site secret atteint (à pied ou par la carte) apparaît dans « Partir de… ».</summary>
        void NoteArrival(Poi p)
        {
            if (p != null && p.Secret) _discovered.Add(p.Id);
        }

        bool IsKnown(Poi p) => !p.Secret || _discovered.Contains(p.Id);

        /// <summary>Message de l'écran (une seule file, v18) : accueil, toast ou événement. `kind` règle la priorité : un message
        /// plus important interrompt l'autre, qui reprend ensuite ; un « Crash » est retiré quand on revole.</summary>
        public void Message(string text, float seconds = 4f, MessageKind kind = MessageKind.Toast)
        {
            _queue.Post(text, seconds, kind);
            _message.text = _queue.Text;
        }

        /// <summary>Efface le message affiché et ceux en attente (v25.4 : au redémarrage d'une leçon ou d'une mission, l'ancien
        /// résultat ne reste pas à l'écran).</summary>
        public void ClearMessages()
        {
            _queue.ClearAll();
            _pickups.ClearAll();
            _advice.ClearAll();
            _message.text = _queue.Text;
        }

        /// <summary>Position fixe de la ligne de messages (v18, lot A). À pied : sous le guide, au centre, hors du titre et des
        /// stats (à gauche). En vol : en haut au centre (le titre est masqué), au-dessus de l'aide des commandes.</summary>
        void PlaceMessage(bool hike)
        {
            UiKit.SetBaseSize(_message, hike ? 22f : 24f);
        }

        /// <summary>v25 : zones réservées du HUD, calculées chaque image à partir de la taille réelle des textes (HudLayout).
        /// À pied : message dans la bande entre le bloc de gauche et la mini-carte, puis l'aide du bas (hors de la technique
        /// et du GPS) et le guide du vent au-dessus. En vol : pile en haut au centre (message, aide, bandeau radio, état,
        /// remise), toujours sous le message et entre le vario et la boussole, sans recouvrir la colonne de droite.</summary>
        void LayoutZones(bool hike)
        {
            bool mini = _miniMap.Shown;
            bool miniLeft = !hike && mini;
            float msgTop = hike ? 116f : 26f;
            float msgL = hike ? 372f + 18f : (miniLeft ? 228f + 18f : 24f);
            float msgR = hike ? (mini ? 1372f : 1600f) - 18f : 1280f - 24f;   // à pied : jusqu'à la mini-carte ; en vol : jusqu'au vario
            float msgW = HudLayout.MessageWidth(msgL, msgR, 0f, 300f);
            float msgH = HudLayout.TextHeight(_message.preferredHeight + 8f, 40f, 220f);
            UiKit.Place((RectTransform)_message.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2((msgL + msgR) * 0.5f - 800f, -msgTop), new Vector2(msgW, msgH));
            float y = msgTop + msgH + 6f;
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
            const float helpLeft = 350f, helpRight = 1262f;
            helpH = HudLayout.TextHeight(_help.preferredHeight + 4f, 48f, 160f);
            UiKit.Place(helpRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((helpLeft + helpRight) * 0.5f - 800f, -y), new Vector2(helpRight - helpLeft, helpH));
            y = HudLayout.Below(y, helpH, 6f);
            _windDial.SetBottom(70f);
            if (_radio.Panel.gameObject.activeSelf)
            {
                var rr = _radio.Panel;
                UiKit.Place(rr, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(960f, rr.sizeDelta.y));
                y = HudLayout.Below(y, rr.sizeDelta.y, 6f);
            }
            if (_gauges.Status.gameObject.activeInHierarchy)
            {
                _gauges.Status.rectTransform.anchoredPosition = new Vector2(0f, -y);
                y = HudLayout.Below(y, 28f, 6f);
            }
            if (_recPanel.gameObject.activeInHierarchy) _recPanel.anchoredPosition = new Vector2(0f, -y);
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

            _queue.Tick(dt);
            // Message : fondu en 0,25 s à l'apparition, en 0,8 s à la disparition (le texte ne bouge pas).
            var cur = _queue.Current;
            float left = cur != null ? cur.Left : 0f, total = cur != null ? cur.Total : 0f;
            float fade = Mathf.Clamp01(left / 0.8f) * Mathf.Clamp01((total - left) / 0.25f);
            _message.text = _queue.Text;
            _message.color = new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, fade);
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
            if (_map.IsOpen) _map.Tick();
            if (_menu.IsOpen) _menu.Tick(dt);
            if (_bulletinOpen)
            {
                _bulletinTimer += dt;
                if (_bulletinTimer > 2f) RefreshBulletin();
            }
            if (hike) RefreshHike(dt); else RefreshFlight(dt);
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
            // Raccourcis manette (v18) : Select seul = carte ; Select + croix = GPS, bulletin, interface (PlayInput).
            var pin = PlayInputReader.Read();
            bool k = kb != null;
            if (((k && (kb.FindKeyOnCurrentKeyboardLayout("m") ?? kb.mKey).wasPressedThisFrame) || pin.MapPressed))   // carte : la lettre M, quelle que soit la disposition
            {
                if (_map.IsOpen) _map.Close();
                else if (!_menu.IsOpen && !_bulletinOpen) OpenMap();
            }
            if (((k && kb.nKey.wasPressedThisFrame) || pin.GpsPressed) && !MenuOpen) _gps.CycleSize();
            // T : bulletin. Jamais par-dessus le menu (v17, lot 7) : la garde !MenuOpen laisse le menu au premier plan.
            if ((k && kb.tKey.wasPressedThisFrame) || pin.BulletinPressed)
            {
                if (_bulletinOpen) CloseBulletin(); else if (!MenuOpen) OpenBulletin();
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

        void RefreshHike(float dt)
        {
            var w = _owner.Walker;
            _energyRow.gameObject.SetActive(GameSettings.Fatigue);
            UiKit.SetText(_hikeTitle, "Ch'Mickair — " + Loc.PlaceName(_owner.Region.Id, _owner.Region.Name));
            UiKit.SetText(_trailTxt, w.OnTrail ? Loc.Get("HUD_ON_TRAIL") : Loc.Get("HUD_OFF_TRAIL"));
            UiKit.SetText(_energyLabel, Loc.Get("HUD_ENERGY"));
            float e = Mathf.Clamp01((float)w.Energy);
            _energyFill.rectTransform.sizeDelta = new Vector2(204f * e, 12f);
            _energyFill.color = e > 0.3f ? new Color(0.55f, 0.85f, 0.45f) : new Color(0.95f, 0.5f, 0.25f);
            UiKit.SetText(_prompt, Modal ? "" : _owner.PromptText());   // pas d'invite sous un menu ou une fenêtre
            UiKit.SetText(_coinsTxt, StatusLine != null ? StatusLine() : "");
            _guide.gameObject.SetActive(w.IsFollowing);
            if (w.IsFollowing) RefreshGuide(w);
            HelpLayout(true);
            UiKit.SetText(_help, WithLessonRestart(Loc.Get(w.Riding ? "HELP_RIDE" : "HELP_HIKE")));   // v24 : à vélo, Maj pédale fort
            _help.gameObject.SetActive(!Modal && (WindowOpen == null || !WindowOpen()));   // l'aide des touches se retire sous le menu (lot 7)
            KnownSites(w);
            if (!_textTick) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            UiKit.SetText(_altV, UiKit.Num(Math.Round(w.Position.Y).ToString("0", inv), 4) + " m");
            // Navette (v20, v23) : la vitesse affichée est la vitesse réelle du minibus (km/h) ; si le joueur accélère le
            // temps du trajet, le facteur est écrit à côté (« temps accéléré ×N ») ; les compteurs de distance, dénivelé et
            // temps ne tournent pas pendant le trajet : « en véhicule ».
            bool inVehicle = w.VehicleSpeed > 0f;
            string speed = UiKit.Num(GameSettings.SpeedNumber(w.Speed, 1), 3) + " " + GameSettings.SpeedUnit;
            int timeScale = (int)Math.Round(w.VehicleTimeScale);
            UiKit.SetText(_speedV, inVehicle && timeScale > 1 ? speed + "  ·  " + Loc.F("HUD_TIME_SCALE", timeScale) : speed);
            if (inVehicle)
            {
                string away = Loc.Get("HUD_IN_VEHICLE");
                UiKit.SetText(_distV, away);
                UiKit.SetText(_elevV, away);
                UiKit.SetText(_timeV, away);
                return;
            }
            UiKit.SetText(_distV, UiKit.Km((float)w.DistanceM));
            UiKit.SetText(_elevV, UiKit.Num("+" + Math.Round(w.AscentM).ToString("0", inv), 4) + " / " +
                                  UiKit.Num("−" + Math.Round(w.DescentM).ToString("0", inv), 4) + " m");
            UiKit.SetText(_timeV, UiKit.Duration((float)w.MovingTimeS));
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

        void RefreshFlight(float dt)
        {
            var pg = _owner.Parapente;
            int hud = GameSettings.HudMode;
            bool immersion = hud == GameSettings.HudImmersion;
            // Batterie du vario-poignet : elle se vide avec le temps de vol (environ 5 h), sans jamais rester figée (v17).
            if (pg.CurrentState == Paraglider.State.Flying) _flightSec += dt;
            _vario.SetBattery(Mathf.Max(0.2f, 1f - _flightSec / 18000f));
            // Max G remis à zéro au décollage (début du gonflage).
            if (pg.CurrentState == Paraglider.State.Inflating && _prevState != Paraglider.State.Inflating) _gauges.ResetMaxG();
            // Un crash ne reste pas affiché quand on revole (v18, lot A) : gonflage ou vol repris.
            bool airborne = pg.CurrentState == Paraglider.State.Inflating || pg.CurrentState == Paraglider.State.Flying;
            bool wasAirborne = _prevState == Paraglider.State.Inflating || _prevState == Paraglider.State.Flying;
            if (airborne && !wasAirborne) _queue.Clear(MessageKind.Crash);
            _prevState = pg.CurrentState;
            _vario.Root.gameObject.SetActive(!immersion);
            _gauges.SetMode(hud);
            // Vario de base (v19) : toujours là. Le vario de poignet affiche la moyenne sur 20 s (VarioAverage) ; l'un et l'autre
            // chiffrent le même vario (pg.Vario), la moyenne n'est alimentée qu'en l'air (vol, secours ouvert).
            bool wrist = GearLoadout.HasWristVario(PlayerInventory.Shared);
            bool inAir = pg.CurrentState == Paraglider.State.Flying || pg.CurrentState == Paraglider.State.Rescue;
            if (inAir) _varioAvg.Add(pg.Vario, dt);
            _vario.Connected = true;
            _vario.Averaged = wrist;
            // Vario e-ink : vario, altitude, hauteur sol et vitesse air (la vitesse sol et la finesse sont au GPS).
            _vario.Set(dt, wrist ? _varioAvg.Value : pg.Vario, (float)pg.Altitude(), pg.HeightAboveGround(), pg.Airspeed * 3.6f,
                       ((int)_owner.Weather.Hour()).ToString("00") + ":" + ((int)((_owner.Weather.Hour() % 1f) * 60f)).ToString("00"));
            string status = "";
            // Fermeture : seulement en vol. Une voile posée (Settling, Landed, Crashed) ou en étalage/pliage/remise n'est pas fermée.
            bool inFlight = pg.CurrentState == Paraglider.State.Flying && pg.Stowage == Paraglider.WingStowage.Spread;
            if (pg.CurrentState == Paraglider.State.Rescue) status = Loc.Get("FH_RESCUE");
            else if (pg.BigEars) status = Loc.Get("FH_BIG_EARS");
            else if (inFlight && pg.CollapsedFraction > 0.1f) status = Loc.F("FH_COLLAPSED", Mathf.Round(pg.CollapsedFraction * 100f));
            else if (inFlight && pg.Stalled) status = Loc.Get("FH_STALLED");
            // Compas : le cap seulement (le vent est au GPS).
            _gauges.Set(dt, pg.HeadingDeg, pg.BrakeLeft, pg.BrakeRight, pg.Speedbar, pg.WeightShiftActual, pg.GLoad, status);
            RefreshProgress(pg);
            RefreshRecovery(pg);
            // Panneau d'approche (v21) : seulement en vol ; à pied ou au sol il est masqué.
            if (pg.CurrentState == Paraglider.State.Flying)
                _approach.Set(ApproachAdvisor.Evaluate(true, pg.HeightAboveGround(), pg.CollapsedFraction,
                                                       pg.PilotDescentMs, pg.PilotLateralMs, pg.PilotAlignedMs), immersion);
            else _approach.Hide();
            RefreshFpCollapse(pg);
            RefreshPtvHud(dt);
            RefreshFlightHelp(pg, hud, immersion);
            RefreshSinkBanner(pg);
            UiKit.SetText(_prompt, "");
            _guide.gameObject.SetActive(false);
            UiKit.SetText(_coinsTxt, "");
        }

        /// <summary>Alerte de chute (v20) : « Chute rapide » en l'air quand le vario passe sous le seuil de la tonalité de chute.
        /// Le son ne suffit pas : le mot s'affiche, dans la couleur d'alerte (palette daltonienne comprise).</summary>
        void RefreshSinkBanner(Paraglider pg)
        {
            bool wrist = GearLoadout.HasWristVario(PlayerInventory.Shared);
            float threshold = wrist ? GameSettings.SinkAlarm : ChMickair.Sim.Audio.VarioLaw.SinkAlarmDefault;
            bool inAir = pg.CurrentState == Paraglider.State.Flying;
            bool show = AccessRules.SinkAlert(inAir, pg.Vario, threshold);
            if (_sinkBanner.gameObject.activeSelf != show) _sinkBanner.gameObject.SetActive(show);
            if (!show) return;
            // v25.4 : le bandeau de résultat de mission ou de leçon est au même endroit (centre, haut) : l'alerte passe
            // sous lui, sans le recouvrir (son bord bas + 8 px, puis la hauteur de l'alerte, 44 px).
            float resultBottom = _owner.Missions != null ? _owner.Missions.ResultBottomPx : float.NaN;
            float sinkY = float.IsNaN(resultBottom) ? 190f : resultBottom - 8f - 22f;
            var sinkRt = _sinkBanner.rectTransform;
            if (!Mathf.Approximately(sinkRt.anchoredPosition.y, sinkY)) sinkRt.anchoredPosition = new Vector2(0f, sinkY);
            UiKit.SetText(_sinkBanner, Loc.Get("ALERT_SINK"));
            _sinkBanner.color = UiKit.StatusColor(AccessRules.Status.Bad);
        }

        /// <summary>Une seule aide par état (v17) : la ligne d'aide se tait quand le panneau d'étapes ou le menu « Au sol » est
        /// ouvert, et en immersion sauf sur le sol (invites essentielles). En vol, l'interface réduite n'affiche qu'une aide minimale.</summary>
        /// <summary>Rappel discret hors PTV, en vol (v18) : le texte se calcule deux fois par seconde (la masse parcourt le catalogue).</summary>
        void RefreshPtvHud(float dt)
        {
            _ptvT -= dt;
            if (_ptvT <= 0f)
            {
                _ptvT = 0.5f;
                string line = ValleyBootstrap.PtvHudLine(PlayerInventory.Shared);
                UiKit.SetText(_ptvHud, line ?? "");
                _ptvHud.gameObject.SetActive(line != null);
            }
        }

        void RefreshFlightHelp(Paraglider pg, int hud, bool immersion)
        {
            HelpLayout(false);
            bool hidden = _recPanel.gameObject.activeSelf || _owner.GroundMenuOpen || (immersion && pg.CurrentState == Paraglider.State.Flying);
            _help.gameObject.SetActive(!hidden && !Modal);   // sous le menu ou une fenêtre, l'aide se retire (lot 7)
            if (!hidden) UiKit.SetText(_help, WithLessonRestart(GliderHelp(pg, hud)));
        }

        /// <summary>v25.5 : pendant une leçon, l'aide rappelle la touche « Recommencer la leçon » (L, ou le stick gauche en manette).</summary>
        string WithLessonRestart(string help)
        {
            if (_owner.Missions == null || _owner.Missions.Lesson == null) return help;
            string restart = Loc.Get("HELP_RESTART_LESSON");
            return string.IsNullOrEmpty(help) ? restart : help + "   ·   " + restart;
        }

        /// <summary>1re personne (v17) : une fermeture dont la voile est hors champ (regard pas tourné vers le haut) est signalée
        /// par « Fermeture gauche » ou « Fermeture droite », du côté qui ferme le plus.</summary>
        void RefreshFpCollapse(Paraglider pg)
        {
            bool fp = _owner.CurrentMode == ValleyBootstrap.PlayMode.Glider && _owner.View == ValleyBootstrap.ViewMode.First;
            bool inFlight = pg.CurrentState == Paraglider.State.Flying && pg.Stowage == Paraglider.WingStowage.Spread;
            float left = 0f, right = 0f;
            int nl = 0, nr = 0;
            for (int i = 0; i < Paraglider.Panels; i++)
            {
                float closed = 1f - pg.PanelInflation[i];
                if (pg.PanelPos[i].X < 0f) { left += closed; nl++; }
                else { right += closed; nr++; }
            }
            left = nl > 0 ? left / nl : 0f;
            right = nr > 0 ? right / nr : 0f;
            bool lookingUp = _cam != null && _cam.transform.forward.y > 0.7f;   // la voile est au-dessus : visible seulement le nez en l'air
            bool show = fp && inFlight && !lookingUp && Mathf.Max(left, right) > 0.1f;
            if (_fpCollapse.gameObject.activeSelf != show) _fpCollapse.gameObject.SetActive(show);
            if (show) UiKit.SetText(_fpCollapse, Loc.Get(left >= right ? "FH_COLLAPSE_LEFT" : "FH_COLLAPSE_RIGHT"));
        }

        static string HudModeKey(int m) => m == GameSettings.HudReduced ? "MENU_HUD_REDUCED" : m == GameSettings.HudImmersion ? "MENU_HUD_IMMERSION" : "MENU_HUD_FULL";

        /// <summary>Avancement de l'étalage (FoldProgress 1 → 0) ou du pliage (0 → 1), en pourcentage, sur le texte et la barre.</summary>
        void RefreshProgress(Paraglider pg)
        {
            bool spreading = pg.Stowage == Paraglider.WingStowage.Spreading;
            bool folding = pg.Stowage == Paraglider.WingStowage.Folding;
            // Remise de la voile posée (frein tenu 3 s) : même barre, pourcentage de la remise.
            if (!spreading && !folding && pg.RightingProgress > 0f)
            {
                _progress.gameObject.SetActive(true);
                UiKit.SetText(_progressTxt, Loc.F("PROGRESS_RIGHT", Mathf.RoundToInt(pg.RightingProgress * 100f)));
                _progressFill.rectTransform.sizeDelta = new Vector2(360f * pg.RightingProgress, 8f);
                return;
            }
            _progress.gameObject.SetActive(spreading || folding);
            if (!spreading && !folding) return;
            float p = Mathf.Clamp01(spreading ? 1f - pg.FoldProgress : pg.FoldProgress);
            UiKit.SetText(_progressTxt, Loc.F(spreading ? "PROGRESS_SPREAD" : "PROGRESS_FOLD", Mathf.RoundToInt(p * 100f)));
            _progressFill.rectTransform.sizeDelta = new Vector2(360f * p, 8f);
        }

        /// <summary>Aide des commandes : en bas et sur une ligne à pied, en haut sur deux lignes en vol (le bas
        /// de l'écran porte les jauges de freins et d'accélérateur).</summary>
        void HelpLayout(bool hike)
        {
            var rt = (RectTransform)_help.transform;
            // À pied : deux lignes possibles (passage à la ligne), centrée entre la technique (gauche) et le GPS (droite).
            // v25 : position et largeur finales dans LayoutZones (zones réservées) ; ici, le sens du texte seulement.
            if (hike) UiKit.Place(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(430f, 46f));
            else
            {
                // v25.4 : même zone libre que LayoutZones (350 à 1262) ; la hauteur et la position verticale viennent de LayoutZones.
                const float helpLeft = 350f, helpRight = 1262f;
                UiKit.Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((helpLeft + helpRight) * 0.5f - 800f, rt.anchoredPosition.y),
                            new Vector2(helpRight - helpLeft, rt.sizeDelta.y));
            }
            _help.alignment = hike ? TextAlignmentOptions.Bottom : TextAlignmentOptions.Top;
        }

        void RefreshTech()
        {
            // Ligne IPS / qualité : masquée par défaut, réglage « Afficher les IPS » (v17).
            if (_tech.gameObject.activeSelf != GameSettings.ShowIps) _tech.gameObject.SetActive(GameSettings.ShowIps);
            if (!_textTick) return;
            string q = Loc.Get(GameSettings.QualityKeys[GameSettings.QualityMode]);
            UiKit.SetText(_tech, Loc.Get("STAT_FPS") + " " + UiKit.Num(_fps.ToString(), 3) + "   ·   " + Loc.Get("STAT_QUALITY") + " " + q + "   ·   3D " +
                                 UiKit.Num(Mathf.RoundToInt(GameSettings.RenderScale * 100f).ToString(), 3) + " %");
        }

        /// <summary>Aide de l'état courant (une seule ligne). Posé : « Haut : repartir » seulement si le verdict de décollage le
        /// permet ; crash : « tiens les freins » tant que la voile n'est pas affalée ; en vol, les fermetures X / C ne sont
        /// annoncées que si les incidents sont activés.</summary>
        static string GliderHelp(Paraglider pg, int hud)
        {
            if (pg.Stowage == Paraglider.WingStowage.Spreading) return Loc.Get("HELP_SPREAD");
            if (pg.Stowage == Paraglider.WingStowage.Folding) return Loc.Get("HELP_FOLDING");
            switch (pg.CurrentState)
            {
                case Paraglider.State.Inflating:
                case Paraglider.State.Ground: return Loc.Get("HELP_FLIGHT_INFLATE");
                case Paraglider.State.Flying:
                    if (hud == GameSettings.HudReduced) return Loc.Get("HELP_MIN");
                    return Loc.Get("HELP_FLIGHT") + (GameSettings.Incidents ? "   ·   " + Loc.Get("HELP_COLLAPSES") : "")
                        + (GearLoadout.HasRescue(PlayerInventory.Shared) && !pg.Rescue.Used ? "   ·   " + Loc.Get("HELP_RESCUE_KEY") : "");
                case Paraglider.State.Rescue: return Loc.Get("HELP_RESCUE");
                case Paraglider.State.Landed: return Loc.Get(pg.CanRelaunchFromLanded ? "HELP_LANDED" : "HELP_LANDED_NO");
                case Paraglider.State.Settling: return Loc.Get("HELP_SETTLING");
                case Paraglider.State.Aborted: return Loc.Get("HELP_ABORTED");
                case Paraglider.State.InTree: return Loc.Get("HELP_TREE");
                case Paraglider.State.Crashed:
                    return Loc.Get(pg.CollapsedFraction < Paraglider.CanopyDownFraction ? "HELP_CRASH_LOWER" : "HELP_CRASH");
            }
            return "";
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
