using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChMickair.Game.Audio;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using SN = System.Numerics;

// Le Hike & Fly de la vallée (Jalon 4, portée du jeu Godot) : pièces et objets à ramasser, sac (I),
// personnages (E : parler), navette des pilotes (arrêts « Navette », trajet en minibus), téléphérique
// (forfait, cabines), repères de la carte (M) et du GPS (N), lieux secrets et sommets.
//
// La logique est dans la simulation (ChMickair.Sim : Items, Npcs, Shuttle, CableCar…) ; ce composant ne
// fait que la relier à la marche (ValleyBootstrap via IHikeExtension), aux fenêtres et aux visuels.
// Installation : automatique à l'ouverture de la scène « Vallee » (AutoInstall), ou Install(boot, …)
// pour les captures d'éditeur (sans sauvegarde : savePath = null).
// Sauvegarde : Application.persistentDataPath/progress.json (pièces, sac, matériel, collection, drapeaux).
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeFlyGame : MonoBehaviour, IHikeExtension
    {
        public const string SceneName = "Vallee";

        static readonly float[] TravelSteps = { 1f, 4f, 16f };
        const float DiscoveryRadius = ValleyBootstrap.SecretRadiusM;   // m : même rayon que la carte et le toast (v17)
        const float SummitRadius = 25f;        // m : sommet ou décollage « atteint »
        const float OverflyRadius = FlyoverChallenge.RadiusM;   // m : survol du Pic du Cumulus (Elena) : distance horizontale…
        const float OverflyHeight = FlyoverChallenge.HeightM;   // …et hauteur minimale au-dessus du sommet (v33 : 30 m)
        const float CoinMarkerRange = 400f, UtilityMarkerRange = 500f, CollectionMarkerRange = 1500f;
        const float SaveEvery = 20f;

        static readonly Dictionary<string, string> NpcNames = new Dictionary<string, string>
        {
            { "lucie", "Lucie" }, { "marcel", "Marcel" }, { "anna", "Anna" }, { "gardien", "Aurèle" },
            { "vendeur", "Théo" }, { "organisateur", "Hélène" },
            { ChMickair.Sim.School.MonitorId, "Julien" },
            { "mathilde", "Matylde" }, { "ramon", "Ramón" }, { "gaspard", "Gaspard" }, { "elena", "Elena" }, { "bruno", "Bruno" },
            { "chus", "Chus" }, { "nieves", "Nieves" }, { "odile", "Odile" },
            { "chusin", "Chusín" }, { "elias", "Elias" }, { "adan", "Adan" }, { "julia", "Julia" }, { "flavie", "Flavie" }, { "lima", "Lima" },
            { ChMickair.Sim.RiddleRules.SageId, "Aubin" },   // v33 (V33-ENIGMES) : ermite conteur
        };

        enum Window { None, Dialog, Shuttle, Bag, Shop, School }

        ValleyBootstrap _boot;
        string _savePath;
        WorldItems _objects;
        HikeFlyUi _ui;
        HikeFlyDialog _dialog;
        HikeFlySchool _school;
        HikeFlyShuttleMenu _shuttleMenu;
        HikeFlyBag _bag;
        ShopWindow _shop;
        HikeFlyItemViews _itemViews;
        HikeFlyLiftViews _cabins;
        /// <summary>Défis libres (v32) : sommets validés en marche ou en vol, photos cadrées (touche O).</summary>
        HikeChallenges _challenges;
        /// <summary>Vélo (v22, easter egg « bicicleta ») : créé dès l'installation, allumé une fois débloqué et à pied.</summary>
        BikeView _bike;
        /// <summary>Le vélo dans le monde (v24) : un seul vélo, posé ou sous le randonneur ; absent tant qu'il n'a pas été fait venir.</summary>
        readonly BikeParking _bikePark = new BikeParking();
        List<NpcFigure> _figures = new List<NpcFigure>();
        bool _onCable;
        HikeFlyMinibus _minibus;
        /// <summary>Navette à la demande (v29) : le minibus, garé ou en route vers le joueur ; l'attente au quai (arrêt, destination).</summary>
        ShuttleBus _bus;
        /// <summary>Bus magique (v30, code « bus_magique ») : un seul ; au volant, le joueur le conduit. Sauvegardé (MagicBusRecord).</summary>
        readonly MagicBus _magic = new MagicBus();
        HikeFlyMinibus _magicVisual;
        /// <summary>Commande du volant (v30) : y = avant (+) / arrière (−), x = droite (+) / gauche (−). Relevée à chaque image de marche.</summary>
        UnityEngine.Vector2 _busMove;
        bool _busTurbo;                              // v33 (V33-BUS) : turbo du bus (Maj clavier, A manette) pendant la conduite
        /// <summary>Téléportations du joueur au dernier embarquement ou dépose : un saut pendant la conduite le fait descendre.</summary>
        int _busTeleports;
        bool _shuttleWait;
        /// <summary>v33 : temps réel passé au quai, minibus garé : la porte s'ouvre, puis le joueur monte.</summary>
        float _doorT;
        /// <summary>v33 : s réels entre l'arrivée du minibus au quai et la montée (porte ouverte).</summary>
        const float BoardDwellS = 2.5f, DoorOpenS = 1.2f;
        string _waitFrom = "", _waitTo = "", _rideTo = "";
        readonly Anemometer _anemo = new Anemometer();
        float _anemoT;
        double _fullToastAt = double.NegativeInfinity;
        string _fullToastId = "";

        Window _window = Window.None;
        int _travelIndex;
        bool _run;
        bool _shuttling;
        readonly HoldKey _skipHold = new HoldKey();
        SN.Vector3 _prevWalk;
        double _timeOffset;
        float _saveTimer;
        /// <summary>Personnages avec une mission ou un défi à faire (v33) : repère doré dans la vallée et sur la carte.</summary>
        readonly HashSet<string> _questNpcs = new HashSet<string>();
        float _questTimer;
        const float QuestRefreshS = 0.5f;
        bool _wasPoles, _wasCrampons;
        Func<float, float, float> _groundY;   // relief pour le randonneur (pente, neige), repère Unity
        double _polesToastAt = double.NegativeInfinity;
        double _climbRef;
        readonly HashSet<string> _reached = new HashSet<string>();
        readonly Dictionary<string, double> _tipAt = new Dictionary<string, double>();
        readonly List<MapMarker> _markers = new List<MapMarker>();
        /// <summary>Trajets à pied et à vélo (v25) : récompense à l'arrivée à un lieu, indicateur du trajet.</summary>
        TripLog _trip;
        int _lastTeleports;
        double _lastWalkDistM, _lastWalkAscM;
        float _simStepT;

        /// <summary>Inventaire du joueur (sac, pièces, matériel, collection, drapeaux de progression).</summary>
        public Inventory Inv { get; private set; }
        /// <summary>Scène de jeu (simulation et interface) à laquelle ce composant est rattaché.</summary>
        public ValleyBootstrap Boot => _boot;

        // ------------------------------------------------------------------
        // Interface IHikeExtension
        // ------------------------------------------------------------------

        /// <summary>Une fenêtre (dialogue, navette, sac) occupe l'écran : le jeu est en pause.</summary>
        public bool Modal => _window != Window.None;
        // v33 : sur un télésiège, le pilote reste visible, assis (pas la vue de cabine).
        public bool HidesHiker => _shuttling || (_boot.Lifts.Riding && !_boot.Lifts.Active.Spec.Chair) || _magic.Driven;   // à bord : le randonneur est dans la cabine (caméra qui suit) ; v30 : au volant
        public float MinCameraDistance => (_shuttling || (_boot.Lifts.Riding && !_boot.Lifts.Active.Spec.Chair) || _magic.Driven) ? 9f : 0f;
        /// <summary>Au volant du bus magique (v30) : pas de décollage, la caméra suit le bus.</summary>
        public bool InMagicBus => _magic.Driven;

        /// <summary>Trajet en cours (navette, cabine, attente à quai) : « Aller à… », la carte et la reprise sont refusés (v20).</summary>
        public bool Travelling => ChMickair.Sim.TravelRules.Travelling(_shuttling || _shuttleWait, _boot.Lifts.Busy, _boot.Lifts.Waiting);

        /// <summary>Remet à zéro l'état de trajet (v20, défensif) : navette arrêtée, véhicule à l'arrêt, attente à quai annulée.
        /// Une cabine déjà embarquée n'est pas touchée (la téléportation est refusée pendant un trajet).</summary>
        public void CancelTravel()
        {
            _shuttling = false;
            _shuttleWait = false;
            _boot.Walker.VehicleSpeed = 0f;
            _boot.Walker.Speed = 0f;
            if (_boot.Lifts.Waiting) _boot.Lifts.CancelBoard();
        }

        // ------------------------------------------------------------------
        // Installation
        // ------------------------------------------------------------------

        /// <summary>Installe le Hike &amp; Fly à l'ouverture de la scène « Vallee » (automatique).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoInstall()
        {
            // v22 : depuis l'écran titre (v20), la Vallée n'est plus la PREMIÈRE scène chargée ; AfterSceneLoad ne se
            // déclenche qu'une fois au démarrage. On s'abonne donc aussi au chargement de scène pour installer le Hike & Fly
            // (PNJ, navette, télécabines, boutiques) chaque fois que la Vallée est chargée.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryInstall(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryInstall(scene);

        static void TryInstall(Scene scene)
        {
            if (scene.name != SceneName) return;
            var boot = FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) return;
            var g = Install(boot, Path.Combine(Application.persistentDataPath, Inventory.SaveFileName));
            Debug.Log("[Ch'Mickair] Hike & Fly installé dans la vallée : " + (g != null ? "oui" : "non"));
        }

        /// <summary>Crée le composant et le relie à la scène (idempotent). savePath null : pas de sauvegarde.</summary>
        public static HikeFlyGame Install(ValleyBootstrap boot, string savePath)
        {
            if (boot.Extension is HikeFlyGame existing) return existing;
            boot.EnsureInit();
            var host = new GameObject("HikeFly");
            var game = host.AddComponent<HikeFlyGame>();
            game.Setup(boot, savePath);
            boot.Extension = game;
            return game;
        }

        void Setup(ValleyBootstrap boot, string savePath)
        {
            _boot = boot;
            _savePath = savePath;
            boot.AnemometerOwned = () => Inv != null && Inv.HasAccessory("acc_anemo");
            boot.ThermalMapOwned = () => Inv != null && Inv.HasGear("thermal_map");   // chantier 5 (P1)
            boot.SaveGame = Save;   // v22 : sauvegarde manuelle (menu Échap, Réglages)
            boot.EnterSecretCode = EnterSecretCode;   // v23 : code secret saisi dans Réglages
            boot.SpecialLine = SpecialLine;   // v30 : répliques du personnage spécial (vol)
            boot.SetSpecialCharacter = SetSpecialCharacter;   // v30 : carte « Personnages spéciaux » (menu)
            // Inventaire du joueur (PlayerInventory) : chargé depuis progress.json une seule fois, le même sac et les mêmes pièces
            // que la boutique et les récompenses de vol.
            Inv = PlayerInventory.Shared;
            Inv.Mode = GameSettings.BagMode == 1 ? InventoryMode.Backpack : InventoryMode.Simple;
            _challenges = new HikeChallenges(boot.Region, Inv, Toast, (t, s) => boot.Hud.Pickup(t, PickupKind.Coin, s), () => Save(), () => Cue(UiSound.Coin));
            TakeoffMarkers.Build(boot.Region);   // v32 : repère 3D de chaque décollage visible (anneau au sol)

            _objects = new WorldItems(boot.Region, 7, boot.Obstacles);
            _objects.SyncSpecial(Inv);   // v25 : une pièce spéciale en place reprend son endroit
            // Objets abandonnés sur place dans cette région : toujours au sol, ramassables plus tard.
            foreach (var d in Inv.Dropped)
                if (d.Region == boot.Region.Id) _objects.AddDroppedSpawn(d);
            // v25 : trajets (récompense à l'arrivée) et temps de jeu : un pas de l'horloge de simulation par pas.
            _trip = new TripLog(boot.Region.Pois);
            _trip.Reset(SimMath.XZ(boot.Walker.Position));
            _lastTeleports = boot.Walker.Teleports;
            _lastWalkDistM = boot.Walker.DistanceM;
            _lastWalkAscM = boot.Walker.AscentM;
            boot.Clock.Ticked += OnClockTick;
            foreach (var h in boot.Hamlets.List)
                if (boot.Layout.FountainItems.TryGetValue(h.Id, out var fountain)) _objects.AddFountain(h.Id, fountain);
            if (Inv.Flags.TryGetValue("discovered", out var disc) && disc is Dictionary<string, object> found)
                foreach (var id in found.Keys) boot.Hud.Discovered.Add(id);

            _ui = new HikeFlyUi(boot.Cam);
            _dialog = new HikeFlyDialog(this, _ui);
            _school = new HikeFlySchool(this, _ui);
            _shuttleMenu = new HikeFlyShuttleMenu(this, _ui);
            _bag = new HikeFlyBag(this, _ui);
            _shop = new ShopWindow(_ui, boot.Cam, Inv, () => boot.CanChangeWing, OnShopChanged, CloseWindow);
            _shop.LessonEvent = name => boot.Missions?.LessonEvent(name);   // L5 : « Choisir sa voile » lit les gestes faits à la boutique
            _itemViews = new HikeFlyItemViews(_objects, Inv);
            _cabins = new HikeFlyLiftViews(boot.Lifts.Lines);
            _bike = BikeView.Create();
            BikeRecord.Read(Inv.Flags, boot.Region.Id, _bikePark);   // v24 : le vélo posé est retrouvé à sa place
            _figures = NpcFigures.Build();
            RefreshQuests();
            _minibus = new HikeFlyMinibus((x, z) => boot.Region.GroundAt(x, -z));
            _bus = NewBus(boot);
            _magicVisual = new HikeFlyMinibus((x, z) => boot.Region.GroundAt(x, -z), true);
            MagicBusRecord.Read(Inv.Flags, boot.Region.Id, _magic);   // v30 : le bus magique posé est retrouvé à sa place
            _prevWalk = boot.Walker.Position;

            Inv.ApplyToWalker(boot.Walker);
            // Premier lancement (aucune sauvegarde) : le repère GPS/carte est posé sur l'école, chez le moniteur.
            if (PlayerInventory.FirstLaunch && boot.Npcs.Positions.TryGetValue(ChMickair.Sim.School.MonitorId, out var monitor))
                boot.Target.Set(monitor.X, monitor.Z);
            boot.Walker.Arrived += OnWalkerArrived;
            boot.Missions.SchoolResultReady += ShowSchoolResult;   // v24 : le moniteur s'ouvre seul après une leçon au sol
            boot.Missions.FailureReady += ShowAttemptFailure;      // V33-ECOLE-FLUX : stage ou défi raté : Recommencer / Quitter
            boot.Missions.AttemptReset += CloseStaleResult;
            boot.Hud.StatusLine = StatusLine;
            boot.Hud.WindowOpen = () => _window != Window.None;
            boot.Hud.TestCoinsRequested += TestCoins;
            boot.MapMarkers = Markers;
            Inv.Changed += OnInventoryChanged;
            GameSettings.Changed += OnSettingsChanged;
            Loc.LanguageChanged += RefreshTexts;
            Loc.DeviceChanged += RefreshDeviceTexts;   // v33-2 : libellés de touches selon le dernier périphérique
            // Sauvegarde (v19) : indicateur « Sauvegardé », avertissement si la sauvegarde était illisible, échec signalé.
            SaveFlash.Create();
            PlayerInventory.SaveFailed += OnSaveFailed;
            NoticeOfLoad();
        }

        void OnSaveFailed(string message) => Toast(Loc.F("SAVE_WRITE_FAILED", message), 6f);

        /// <summary>Sauvegarde illisible au lancement (v19) : le joueur est prévenu, et le fichier mis de côté est nommé.</summary>
        void NoticeOfLoad()
        {
            var r = PlayerInventory.LoadResult;
            string text = null;
            switch (r.Status)
            {
                case LoadStatus.RecoveredFromBackup:
                    text = Loc.F("SAVE_NOTICE_BACKUP", r.BackupDate.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture), r.SetAside);
                    break;
                case LoadStatus.UnreadableFresh:
                    text = Loc.F("SAVE_NOTICE_FRESH", r.SetAside);
                    break;
                case LoadStatus.Blocked:
                    text = Loc.Get("SAVE_NOTICE_BLOCKED");
                    break;
            }
            if (text != null) Toast(text, 14f);
        }

        void OnDestroy()
        {
            // Abonnements statiques d'abord : au changement de scène, _boot est déjà détruit et la sortie anticipée laissait l'ancienne
            // scène abonnée ; ses textes détruits interrompaient ensuite tout changement de langue (recette du 23/12/2026).
            GameSettings.Changed -= OnSettingsChanged;
            Loc.LanguageChanged -= RefreshTexts;
            Loc.DeviceChanged -= RefreshDeviceTexts;
            PlayerInventory.SaveFailed -= OnSaveFailed;
            _dialog?.Dispose();
            if (Inv != null) Inv.Changed -= OnInventoryChanged;
            if (_boot == null) return;
            _boot.Walker.Arrived -= OnWalkerArrived;
            if (_boot.Missions != null) _boot.Missions.SchoolResultReady -= ShowSchoolResult;
            if (_boot.Missions != null) _boot.Missions.FailureReady -= ShowAttemptFailure;
            if (_boot.Missions != null) _boot.Missions.AttemptReset -= CloseStaleResult;
            if (_boot.Clock != null) _boot.Clock.Ticked -= OnClockTick;
        }

        void OnApplicationQuit()
        {
            // v20 : fermer le jeu avant le signal d'une compétition rend l'essai ; après le signal, il reste consommé.
            if (_boot != null && _boot.Competitions != null) _boot.Competitions.OnQuit();
            Save();
        }

        /// <summary>Captures d'éditeur : ouvre la fenêtre de navette à l'arrêt `stopId`.</summary>
        public void OpenShuttleAt(string stopId)
        {
            _shuttleMenu.Open(stopId);
            OpenWindow(Window.Shuttle);
        }

        // ------------------------------------------------------------------
        // Boucle (une image en marche, puis pas de simulation)
        // ------------------------------------------------------------------

        public void HikeFrame(float dt, ref PlayInput input)
        {
            _busMove = UnityEngine.Vector2.zero;   // v30 : la commande du volant n'est reprise que par MagicBusFrame (fenêtres, menus : arrêt)
            _busTurbo = false;
            // Randonneur : bâtons et crampons possédés (inventaire) et relief, lus à chaque image.
            var hiker = HikerView.Current;
            if (hiker != null)
            {
                hiker.HasPoles = Inv.HasGear("poles");
                hiker.HasCrampons = Inv.HasGear("crampons");
                hiker.Bike = Inv.BikeUnlocked && _boot.Walker.Riding ? _bike : null; // v22 : le vélo, débloqué seulement ; v24 : attaché
                                                                                     // au randonneur seulement quand on le roule ou le pousse
                hiker.Riding = _boot.Walker.Riding && !_boot.Walker.Pushing;      // roulant (poussé : à pied, à côté)
                hiker.GroundY = _groundY ??= (x, z) => _boot.Region.GroundAt(x, -z);
            }
            _saveTimer += dt;
            if (_saveTimer >= SaveEvery) { _saveTimer = 0f; Save(); }
            if (_boot.Hud.MenuOpen) return;   // le menu Échap, la carte et le bulletin reçoivent les touches
            UpdateWind(dt);
            if (_window == Window.Bag) _bag.Tick(dt);
            if (_window != Window.None)
            {
                // Une fenêtre est ouverte : le joueur ne marche pas. Échap la ferme ; I ferme le sac.
                Still(ref input);
                KeepWindowFocus();
                if (ResultKeys(ref input)) { }
                else if (input.MenuPressed || (input.MenuCancelPressed && _window == Window.School))
                {
                    // V33-ECOLE-FLUX : B (manette) ferme aussi la fenêtre du moniteur, comme Échap.
                    CloseWindow();
                    input.MenuPressed = false;
                    input.MenuCancelPressed = false;
                }
                else if (input.InventoryPressed && _window == Window.Bag)
                {
                    CloseWindow();
                }
                input.InventoryPressed = false;
                return;
            }

            _run = input.Run;
            var cable = _boot.Lifts;
            // v20 : une navette qui s'arrête sans atteindre son arrêt (itinéraire coupé) ne verrouille plus la marche.
            if (_shuttling && !_boot.Walker.IsFollowing)
            {
                _shuttling = false;
                _boot.Walker.VehicleSpeed = 0f;
                _boot.Walker.Speed = 0f;
                _bus.Park(StopIndexOf(_rideTo));   // v29 : le minibus reste à la destination, il ne réapparaît pas au départ
                Toast(Loc.Get("TOAST_TRAVEL_STOPPED"), 4f);
            }
            bool travelling = cable.Busy || cable.Waiting || _shuttling || _shuttleWait || _boot.Walker.IsFollowing;
            // Arriver tout de suite : Entrée, ou Y maintenu 1 s pendant un trajet (v20 : A ne sert plus qu'à courir et valider).
            bool skipHeld = _skipHold.Update(dt, travelling && input.SkipHeld);
            if (travelling)
            {
                if (input.TravelPressed)
                {
                    _travelIndex = (_travelIndex + 1) % TravelSteps.Length;
                    Toast(Loc.F("TOAST_TRAVEL_SPEED", (int)TravelSteps[_travelIndex]), 2f);
                }
                if (input.SkipPressed || skipHeld) SkipTravel();
            }
            _boot.Walker.TravelMult = TravelSteps[_travelIndex];
            // Navette (v23) : vitesse réelle de croisière (≈ 50 km/h) ; le temps accéléré est à part (TravelMult, R).
            _boot.Walker.VehicleSpeed = _shuttling ? ChMickair.Sim.Shuttle.Speed : 0f;
            // Maj : la boucle entière du téléphérique va plus vite (toutes les cabines ensemble).
            cable.SpeedMult = (cable.Riding || cable.Waiting) ? TravelSteps[_travelIndex] * (_run ? 6f : 1f) : 1f;
            // Quitter le quai annule l'attente de la cabine.
            if (cable.Waiting && !cable.NearStation(_boot.Walker.Position)) cable.CancelBoard();

            if (_shuttleWait)
            {
                // v29 : on attend le minibus au quai. Le marcheur ne bouge pas ; s'il s'éloigne, l'attente est annulée.
                // v33 : arrivé au quai, le minibus ouvre sa porte pendant BoardDwellS, puis le joueur monte.
                // Entrée (plus haut) le fait venir tout de suite.
                if (input.Move.sqrMagnitude > 0.04f) CancelShuttleWait();
                else if (_bus.IsAt(StopIndexOf(_waitFrom)))
                {
                    _doorT += dt;
                    if (_doorT >= BoardDwellS) BoardShuttle();
                }
                else _doorT = 0f;
                Still(ref input);
                return;
            }
            if (cable.Busy || _shuttling)
            {
                Still(ref input);   // embarquement, cabine ou minibus : on suit le passage
                return;
            }
            if (MonitorComesToSuggest())
            {
                OpenSchool(true);
                Still(ref input);
                return;
            }
            if (input.InventoryPressed)
            {
                OpenWindow(Window.Bag);
                Still(ref input);
                input.InventoryPressed = false;
                return;
            }

            MagicBusFrame(ref input);
            BikeFrame(ref input);
            Pickups();
            CheckPlaces();
            GearFeedback();
            if (input.InteractPressed && Interact()) input.InteractPressed = false;
            if (Modal) Still(ref input);
        }

        /// <summary>Vélo (v22, easter egg « bicicleta ») : le déblocage se fait par le code saisi dans Réglages (v23) ;
        /// une fois débloqué, K (Select + B) monte, descend ou fait venir le vélo (v24).</summary>
        void BikeFrame(ref PlayInput input)
        {
            var w = _boot.Walker;
            if (!Inv.BikeUnlocked) return;
            // Roulant, le vélo suit le randonneur : s'il descend (ou qu'un trajet lui retire la selle), il reste à ce point.
            if (w.Riding) _bikePark.Park(SimMath.XZ(w.Position), w.Heading);
            if (input.BikePressed) ToggleBike();
            if (w.Pushing) Tip("BIKE_PUSH", 120.0);
        }

        /// <summary>Code secret saisi dans Réglages (v23). « bicicleta » (sans tenir compte de la casse ni des accents) débloque
        /// le vélo, ou (v25) en fait apparaître un neuf à côté du pilote : l'ancien disparaît, il n'y en a qu'un. Message, son,
        /// sauvegarde. Renvoie le résultat pour le message de la carte (AlreadyUsed : le vélo était déjà là).</summary>
        public SecretCodeResult EnterSecretCode(string text)
        {
            // v26 : « parapente » (+100 pièces) et « arcoiris » (coloris arc-en-ciel), une seule fois chacun ; « bicicleta » renvoie
            // Bicycle sans rien changer (le vélo est traité ci-dessous).
            var r = SecretCodes.Redeem(Inv, text);
            if (r == SecretCodeResult.Character)
            {
                // v30 : « kim_possible » : le personnage spécial est débloqué (carte « Personnages spéciaux » dans Réglages).
                Save();
                Cue(UiSound.Pickup);
                _boot.Hud.Message(Loc.Get("CODE_CHARACTER_DONE"), 7f, MessageKind.Event);
                return r;
            }
            if (r == SecretCodeResult.Coins)
            {
                Save();
                Cue(UiSound.Coin);
                _boot.Hud.Message(Loc.F("CODE_COINS_DONE", ChMickair.Sim.TextFormat.Coins(SecretCodes.CoinsReward, Loc.Get)), 6f, MessageKind.Event);
                return r;
            }
            if (r == SecretCodeResult.Rainbow)
            {
                Save();
                Cue(UiSound.Pickup);
                _boot.Hud.Message(Loc.Get("CODE_RAINBOW_DONE"), 7f, MessageKind.Event);
                return r;
            }
            if (r == SecretCodeResult.Bus)
            {
                // v30 : « bus_magique » : un bus neuf près du joueur (il remplace l'ancien). Répétable.
                SummonMagicBus();
                Save();
                Cue(UiSound.Pickup);
                _boot.Hud.Message(Loc.Get("BUS_SECRET"), 9f, MessageKind.Event);
                return r;
            }
            if (r != SecretCodeResult.Bicycle) return r;
            bool had = Inv.BikeUnlocked;
            Inv.UnlockBike();
            SummonBike();   // le vélo apparaît à côté du pilote (K ensuite pour monter, à moins de 3 m)
            Save();
            Cue(UiSound.Pickup);
            _boot.Hud.Message(Loc.Get("BIKE_SECRET"), 9f, MessageKind.Event);
            return had ? SecretCodeResult.AlreadyUsed : SecretCodeResult.Bicycle;
        }

        /// <summary>v30 : choisit le personnage spécial (Jimena Julez, voile Rufus) ou le pilote normal, depuis la carte
        /// « Personnages spéciaux » du menu. Sans effet tant que le code n'est pas saisi. L'équipement et la voile sont
        /// remis à jour tout de suite (la voile change au prochain passage à pied).</summary>
        public void SetSpecialCharacter(bool special)
        {
            if (Inv == null || !SpecialPilot.Choose(Inv, special)) return;
            _boot.ApplyEquipment(Inv);
            Save();
        }

        /// <summary>v30 : réplique du personnage spécial pour un moment du vol (clé de texte, voir SpecialPilot.Line*), ou
        /// null si le pilote normal est choisi.</summary>
        public string SpecialLine(string key)
            => Inv != null && SpecialPilot.Active(Inv) ? Loc.Get(key) : null;

        /// <summary>K (v24, v25) : roulant, on descend et le vélo reste posé là. À pied, un vélo posé à moins de 3 m se monte.
        /// Loin du vélo, K ne fait rien (v25) : un message dit où il est resté. Le vélo ne vient qu'avec le code secret.
        /// Refusé dans la navette, sur le quai du téléphérique ou en vol (message de la raison, Bicycle.MountBlockKey).</summary>
        void ToggleBike()
        {
            var w = _boot.Walker;
            var here = SimMath.XZ(w.Position);
            var cable = _boot.Lifts;
            bool onDeck = w.DeckLevel != null && float.IsFinite(w.DeckLevel(here));
            bool travelling = _shuttling || cable.Busy || cable.Waiting;
            var block = Bicycle.CheckMount(Inv.BikeUnlocked, travelling, onDeck, false);
            switch (BikeParking.Decide(w.Riding, block, _bikePark.Exists, _bikePark.InReach(here)))
            {
                case BikeAction.Dismount:
                    w.Riding = false;
                    _bikePark.Park(here, w.Heading);
                    Toast(Loc.Get("BIKE_DISMOUNTED"), 2.5f);
                    break;
                case BikeAction.Mount:
                    w.Riding = true;
                    Toast(Loc.Get("BIKE_MOUNTED"), 3.5f);
                    break;
                case BikeAction.Far:
                    Toast(Loc.F("BIKE_FAR", BikePlace()), 4.5f);
                    break;
                case BikeAction.Refused:
                    string key = Bicycle.MountBlockKey(block);
                    if (key != "") Toast(Loc.Get(key), 3f);
                    break;
            }
        }

        /// <summary>Pose le vélo à côté du randonneur (code secret, v24) : l'ancien vélo disparaît.</summary>
        void SummonBike()
        {
            var w = _boot.Walker;
            _bikePark.Park(BikeParking.SummonSpot(SimMath.XZ(w.Position), w.Heading, p => w.CanStandAt(p)), w.Heading);
        }

        /// <summary>Nom court du lieu le plus proche du vélo posé (message « Ton vélo est resté à … »).</summary>
        string BikePlace()
        {
            var near = ResumePoint.Nearest(_boot.Region.Pois, _bikePark.Pos.X, _bikePark.Pos.Y);
            return near != null ? Loc.PlaceName(near.Id, near.Name) : Loc.PlaceName(_boot.Region.Id, _boot.Region.Name);
        }

        /// <summary>Invite de K (v24, v25) : « K : descendre du vélo » en roulant, « K : monter sur le vélo » à moins de 3 m du
        /// vélo posé. "" ailleurs (pas d'invite loin du vélo), si le vélo n'est pas débloqué ou en navette, au téléphérique.</summary>
        public string BikePrompt()
        {
            var w = _boot.Walker;
            // v30 : au volant, l'invite du bus ; à portée du bus, il a la priorité sur K (MagicBusFrame).
            if (_magic.Driven) return MagicBusPrompt();
            if (Travelling) return "";
            string bus = MagicBusPrompt();
            if (bus != "") return bus;
            if (!Inv.BikeUnlocked) return "";
            string key = BikeParking.PromptKey(w.Riding, _bikePark.Exists, _bikePark.InReach(SimMath.XZ(w.Position)));
            return key == "" ? "" : Loc.Get(key);
        }

        /// <summary>Vrai à pied, sans mission ni compétition en cours, quand une proposition du moniteur n'a pas encore été faite.</summary>
        bool MonitorComesToSuggest()
        {
            if (_boot.Missions.Active || _boot.Competitions.Active) return false;
            // v17 : le moniteur ne vient proposer qu'à l'école, à portée de sa voix (comme les autres PNJ).
            bool nearMonitor = _boot.Npcs.Nearest(_boot.Walker.Position) == ChMickair.Sim.School.MonitorId;
            return ChMickair.Sim.School.ComesToSuggest(Progress.Offer, _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike, nearMonitor);
        }

        /// <summary>Un pas de simulation. Dans le téléphérique, la cabine porte le randonneur ; sinon la marche
        /// (ou le minibus, qui roule par la marche avec VehicleSpeed) suit son cours.</summary>
        public bool HikeTick(float dt)
        {
            _prevWalk = _boot.Walker.Position;
            var cable = _boot.Lifts;
            // La boucle tourne à chaque pas (même sans passager) ; l'approche, l'embarquement et le trajet y sont inclus.
            bool arrived = cable.Step(dt);
            // v33 (V33-SIEGE) : au télésiège, le randonneur s'assoit sur la place de son siège. Les sièges sont replacés ici
            // (après le pas de la boucle) pour que la place soit à jour quand le randonneur et la caméra sont dessinés.
            var seated = HikerView.Current;
            if (seated != null && _cabins != null)
            {
                if (cable.Busy) _cabins.Render();
                seated.Seat = _cabins.PlayerSeat();
                seated.SeatK = cable.SeatedFraction;
            }
            if (arrived) Toast(Loc.Get("TOAST_CABLE_ARRIVED"), 4f);   // la cabine est à quai : débarquement
            if (cable.Riding && !_onCable) Toast(Loc.Get("TOAST_CABLE_START"), 5f);   // la cabine emporte le randonneur
            _onCable = cable.Riding;
            // v30 : au volant du bus magique, le bus (et non la marche) porte le joueur.
            if (_magic.Driven && !cable.Busy && DriveMagicBus(dt)) return true;
            if (!cable.Busy) return false;
            // Sur le quai, à l'embarquement, à bord ou au débarquement : le randonneur suit la cabine (ou le quai).
            _boot.Walker.Position = cable.PilotPosition();
            _boot.Walker.Speed = 0f;
            return true;
        }

        /// <summary>Visuels propres : objets qui tournent, cabines, minibus.</summary>
        public void Render(float dt)
        {
            if (_itemViews == null || _trip == null) return;
            UpdateTripHud();
            // Le vélo n'est là qu'à pied, débloqué, hors navette et téléphérique (v22). Posé, il reste à son point (v24) ;
            // roulant ou poussé, le randonneur le place (HikerView).
            if (_bike != null)
            {
                bool shown = Inv.BikeUnlocked && _bikePark.Exists && _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike && !HidesHiker;
                if (_bike.gameObject.activeSelf != shown) _bike.gameObject.SetActive(shown);
                if (shown && !_boot.Walker.Riding)
                {
                    var p = _bikePark.Pos;
                    _bike.PlaceParked(Conv.ToUnityXZ(p, _boot.Walker.Ground(p)), _bikePark.Heading);
                }
            }
            _itemViews.Render(Now, dt);
            _cabins.Render();
            // Personnages : respiration, regard vers le joueur quand il approche.
            var player = Conv.ToUnity(_boot.Walker.Position);
            float t = (float)_boot.Clock.SimTime;
            _questTimer += dt;
            if (_questTimer >= QuestRefreshS) { _questTimer = 0f; RefreshQuests(); }
            foreach (var f in _figures) f.Animate(player, t, dt);
            // Roues : tournent à la vitesse vue à l'écran (vitesse réelle × temps accéléré du trajet).
            // Navette (v29) : pendant le trajet, le minibus roule avec le randonneur ; sinon il est garé à un arrêt ou en route.
            if (_shuttling)
            {
                _minibus.DoorOpen = 0f;
                _minibus.Render(true, _prevWalk, _boot.Walker.Position, _boot.Walker.Heading, _boot.Clock.Alpha,
                                _boot.Walker.Speed * _boot.Walker.VehicleTimeScale, dt);
            }
            else
            {
                var bus = _bus.State();
                // v33 : porte ouverte pendant que le joueur monte (garé au quai, en attente) ; fermée en route.
                _minibus.DoorOpen = _shuttleWait && bus.Stop >= 0 ? Mathf.Clamp01(_doorT / DoorOpenS) : 0f;
                _minibus.Render(true, bus.Pos, bus.Pos, (float)Math.Atan2(bus.Dir.X, -bus.Dir.Y), 1f, bus.Speed, dt);
            }
            RenderMagicBus(dt);
            if (_window == Window.Shuttle) _shuttleMenu.SetStatus(ShuttleStatusText(_shuttleMenu.From));
        }

        /// <summary>Invite affichée à pied (ou pendant le trajet).</summary>
        public string Prompt()
        {
            if (_window != Window.None) return "";   // une fenêtre ouverte (dialogue, navette, sac) : pas d'invite par-dessus
            if (_magic.Driven) return "";           // v30 : au volant, l'invite du bus est dans BikePrompt
            var cable = _boot.Lifts;
            if (cable.Riding || _shuttling) return TravelHint();
            if (_shuttleWait) return Loc.F("PROMPT_SHUTTLE_WAIT", TextFormat.Duration(_bus.EtaS(StopIndexOf(_waitFrom))));
            if (cable.Phase == CablePhase.Docking || cable.Phase == CablePhase.Boarding) return Loc.Get("PROMPT_CABLE_DOCKING");
            if (cable.Phase == CablePhase.Alighting) return Loc.Get("PROMPT_CABLE_ALIGHT");
            if (cable.Waiting) return Loc.Get("PROMPT_CABLE_WAIT");
            var pos = _boot.Walker.Position;
            string who = _boot.Npcs.Nearest(pos);
            if (who != "") return Loc.F("PROMPT_TALK", NpcNames[who]);
            string full = _objects.FullAt(pos, Now, Inv);
            if (full != "") return Loc.F("PROMPT_BAG_FULL", ItemName(full));
            if (_boot.Walker.IsFollowing) return TravelHint();
            if (cable.NearStation(pos)) return LiftPrompt(pos);
            if (_boot.Shuttle.NearestStop(pos) != "") return Loc.F("PROMPT_SHUTTLE", ShuttleFareText());
            return "";
        }

        // ------------------------------------------------------------------
        // Touches
        // ------------------------------------------------------------------

        /// <summary>E : parler, prendre le téléphérique ou la navette. Renvoie false pour un décollage (géré par ValleyBootstrap).</summary>
        bool Interact()
        {
            var pos = _boot.Walker.Position;
            string who = _boot.Npcs.Nearest(pos);
            if (who == ChMickair.Sim.School.MonitorId)
            {
                _boot.Walker.StopRoute();
                OpenSchool(false);
                return true;
            }
            if (who != "")
            {
                _boot.Walker.StopRoute();
                _dialog.Open(who);
                OpenWindow(Window.Dialog);
                return true;
            }
            var cable = _boot.Lifts;
            if (cable.NearStation(pos))
            {
                string dir = cable.CanBoard(pos, Inv, Hour, out var line);
                if (dir == "" || line == null) Toast(LiftRefusalText(pos), 3f);
                else StartRide(line, dir == "up");
                return true;
            }
            string stop = _boot.Shuttle.NearestStop(pos);
            if (stop != "")
            {
                _boot.Walker.StopRoute();
                _shuttleMenu.Open(stop);
                OpenWindow(Window.Shuttle);
                return true;
            }
            return false;
        }

        static void Still(ref PlayInput input)
        {
            input.Move = Vector2.zero;
            input.Run = false;
            input.InteractPressed = false;
        }

        // ------------------------------------------------------------------
        // Fenêtres
        // ------------------------------------------------------------------

        /// <summary>Fenêtre ouverte en vol au sol (v24 : le moniteur, après une leçon) : le focus reste dedans, Échap la ferme.
        /// En marche, c'est HikeFrame qui s'en charge.</summary>
        public void WindowFrame(ref PlayInput input)
        {
            if (_window == Window.None) return;
            KeepWindowFocus();
            if (ResultKeys(ref input)) return;
            if (input.MenuPressed || (input.MenuCancelPressed && _window == Window.School))
            {
                CloseWindow();
                input.MenuPressed = false;
                input.MenuCancelPressed = false;
            }
        }

        /// <summary>V33-ECOLE-FLUX : touches de la fenêtre d'échec (leçon, stage, défi) : L (clic du stick gauche) = Recommencer,
        /// Échap / B = Quitter. Entrée / A valident le bouton qui a le focus (Recommencer d'abord). Vrai si une touche a servi.</summary>
        bool ResultKeys(ref PlayInput input)
        {
            if (_window != Window.School || !_school.ShowingFailure) return false;
            var choice = ChMickair.Sim.AttemptFlow.ChoiceForKeys(input.MenuPressed || input.MenuCancelPressed, input.RestartLessonPressed);
            input.RestartLessonPressed = false;
            if (choice == null) return false;
            input.MenuPressed = false;
            input.MenuCancelPressed = false;
            if (choice == ChMickair.Sim.AttemptChoice.Retry) RetryAttempt();
            else QuitAttempt();
            return true;
        }

        /// <summary>« Recommencer » : la fenêtre se ferme sans quitter l'essai, qui repart de son départ (état propre).</summary>
        public void RetryAttempt()
        {
            _school.ClearResult();
            CloseWindow();
            _boot.Missions.Retry();
        }

        /// <summary>« Quitter » : la fenêtre se ferme, l'essai terminé aussi (bandeau, repères, météo de l'essai) ; jeu libre.</summary>
        public void QuitAttempt()
        {
            _school.ClearResult();
            CloseWindow();
            _boot.Missions.QuitAttempt();
        }

        /// <summary>V33-ECOLE-FLUX : un nouvel essai commence ou le pilote part ailleurs : la fenêtre de résultat de l'essai
        /// précédent ne reste pas ouverte (elle ne vaut pas « Quitter » : le nouvel essai est déjà en place).</summary>
        void CloseStaleResult()
        {
            if (_window != Window.School || !_school.ShowingResult) return;
            _school.ClearResult();
            CloseWindow();
        }

        /// <summary>V33-ECOLE-FLUX : niveau de stage ou défi raté : la fenêtre de résultat (Recommencer / Quitter). Faux si une
        /// autre fenêtre est ouverte (le résultat attend).</summary>
        public bool ShowAttemptFailure(ChMickair.Sim.AttemptOutcome o)
        {
            if (_window != Window.None || o == null) return false;
            _school.OpenFailure(o);
            OpenWindow(Window.School);
            return true;
        }

        /// <summary>v23 : le focus clavier ne se perd pas dans une fenêtre ouverte. Une liste reconstruite (achat, vente,
        /// équipement) détruit le bouton choisi : sans élément actif dans la fenêtre, le premier bouton le reprend.</summary>
        void KeepWindowFocus()
        {
            var es = UiKit.Events;
            if (es == null) return;
            RectTransform panel = null;
            if (_window == Window.Dialog) panel = _dialog.Panel;
            else if (_window == Window.School) panel = _school.Panel;
            else if (_window == Window.Shuttle) panel = _shuttleMenu.Panel;
            else if (_window == Window.Bag) panel = _bag.Panel;
            else if (_window == Window.Shop) panel = _shop.Panel;
            if (panel == null) return;
            var cur = es.currentSelectedGameObject;
            if (cur != null && cur.activeInHierarchy && cur.transform.IsChildOf(panel)) return;
            HikeFlyUi.FocusFirst(panel);
        }

        void OpenWindow(Window w)
        {
            // V33-ECOLE-FLUX : fermer la fenêtre d'échec autrement que par un choix (Échap, B, autre fenêtre) vaut « Quitter ».
            if (_window == Window.School && w != Window.School && _school.ShowingFailure)
            {
                _school.ClearResult();
                _boot.Missions.QuitAttempt();
            }
            _dialog.SetVisible(w == Window.Dialog);
            _school.SetVisible(w == Window.School);
            _shuttleMenu.SetVisible(w == Window.Shuttle);
            _bag.SetVisible(w == Window.Bag);
            _shop.SetVisible(w == Window.Shop);
            _window = w;
            // Clavier et manette : la première ligne de la fenêtre a le focus (la fenêtre est visible maintenant).
            if (w == Window.Dialog) _dialog.FocusFirst();
            else if (w == Window.School) _school.FocusFirst();
            else if (w == Window.Shuttle) _shuttleMenu.FocusFirst();
        }

        /// <summary>Ouvre la boutique de vol libre (dialogue avec Théo) : accueil selon le niveau du pilote.</summary>
        public void OpenShop()
        {
            _shop.Open(ShopGreetingKey());
            OpenWindow(Window.Shop);
        }

        string ShopGreetingKey() => "SHOP_HELLO_" + ShopCatalog.Level(Inv);

        /// <summary>Texte traduit avec le nom du pilote (v22) : « {pilote} » remplacé par le nom saisi (Inv.PilotName).
        /// Les phrases de Julien, de Lucie, d'Anna et de Marcel s'adressent au pilote par son nom.</summary>
        public string Text(string key) => PilotProfile.Fill(Loc.Get(key), Inv != null ? Inv.PilotName : PilotProfile.DefaultName);

        /// <summary>Achat, équipement ou coloris : la voile, la veste, le casque et les gants sont appliqués, puis sauvegardés.</summary>
        void OnShopChanged()
        {
            _boot.ApplyEquipment(Inv);
            Save();
        }

        /// <summary>Ferme la fenêtre ouverte (bouton « Au revoir », Échap, I).</summary>
        public void CloseWindow() => OpenWindow(Window.None);

        /// <summary>Objets posés dans la vallée (pièces, utilitaires, collection) et leur état.</summary>
        public WorldItems Objects => _objects;

        /// <summary>Fenêtre de conversation (captures, tests).</summary>
        public HikeFlyDialog DialogWindow => _dialog;

        /// <summary>Progression des leçons, diplômes et proposition du moniteur (lue dans l'inventaire).</summary>
        public ChMickair.Sim.MissionProgress Progress => _boot.Missions.Progress;

        /// <summary>Ouvre le moniteur. `auto` : il vient proposer la suite au sol (une seule fois par proposition).</summary>
        public void OpenSchool(bool auto)
        {
            if (auto)
            {
                Progress.MarkOfferAnnounced();
                Save();
            }
            _school.Open();
            OpenWindow(Window.School);
        }

        /// <summary>Lance une leçon depuis le moniteur : fenêtre fermée, on est déposé au point de départ de la leçon. v25.5 : quel
        /// que soit l'état du pilote (voile étalée, posée, en tas, en vol), la remise en place est directe : pas de rangement ni
        /// de marche d'abord ; la voile est prête dans son état de départ (LessonCatalog.StartWingOf).</summary>
        public void StartSchoolLesson(ChMickair.Sim.LessonDef d)
        {
            CloseWindow();
            LaunchLesson(d);
        }

        void LaunchLesson(ChMickair.Sim.LessonDef d)
        {
            _boot.Missions.StartLesson(d);
            Save();
            // Le moniteur dit où il t'envoie : le nom du lieu (pente-école ou décollage adapté) remplace le message de départ.
            var site = ChMickair.Sim.LessonCatalog.SiteOf(d, _boot.Region);
            if (d.AtShop) _boot.Hud.Message(Loc.Get("V34L5_STARTED"), 6f);   // L5 : le moniteur envoie chez le vendeur, il ne dépose personne
            else if (site != null) _boot.Hud.Message(MissionText.F("SCH_STARTED", Loc.PlaceName(site.Id, site.Name)), 5f);
        }

        /// <summary>Le moniteur s'ouvre seul après une leçon au sol (v24) : le résultat, la suite ou le conseil. Une seule
        /// fois : la proposition est marquée « annoncée » (il ne revient pas seul à l'approche de l'école).</summary>
        public void ShowSchoolResult(ChMickair.Sim.SchoolResult r)
        {
            if (_window != Window.None) return;   // une autre fenêtre est ouverte : le résultat reste la proposition du moniteur
            Progress.MarkOfferAnnounced();
            Save();
            _school.OpenResult(r);
            OpenWindow(Window.School);
        }

        /// <summary>Boutique de vol libre (captures, tests).</summary>
        public ShopWindow ShopWindow => _shop;

        /// <summary>V33-ECOLE-FLUX : changement de périphérique : l'école ne recalcule que son texte (pas de bouton reconstruit
        /// sous le pointeur) ; les autres fenêtres gardent leur rafraîchissement complet.</summary>
        void RefreshDeviceTexts()
        {
            if (_dialog == null) return;
            _dialog.Refresh();
            _school.RefreshKeys();
            _shuttleMenu.Refresh();
            _bag.Refresh();
            _shop.Refresh();
        }

        void RefreshTexts()
        {
            if (_dialog == null) return;
            _dialog.Refresh();
            _school.Refresh();
            _shuttleMenu.Refresh();
            _bag.Refresh();
            _shop.Refresh();
        }

        // ------------------------------------------------------------------
        // Personnages (ce que les menus demandent à la simulation)
        // ------------------------------------------------------------------

        public string GreetingKey(string npc)
        {
            // L'organisatrice est rencontrée à son abri : son renouvellement d'inscription est ouvert depuis l'onglet Missions (v18).
            if (npc == Npcs.Organiser)
            {
                var cp = new CompetitionProgress(Inv.Flags);
                if (!cp.Met)
                {
                    cp.MarkMet();
                    PlayerInventory.Save();
                }
            }
            // v33 (V33-ENIGMES) : Aubin est rencontré à la première conversation : il apparaît alors sur la carte.
            if (npc == ChMickair.Sim.RiddleRules.SageId && !ChMickair.Sim.RiddleRules.Met(Inv))
            {
                Inv.Flags[ChMickair.Sim.RiddleRules.MetFlag] = true;
                PlayerInventory.Save();
            }
            return _boot.Npcs.Greeting(npc, Inv);
        }
        public List<NpcOption> Options(string npc) => _boot.Npcs.Options(npc, Inv, Hour);
        public NpcResult Apply(string action)
        {
            if (action.StartsWith("refuge_", StringComparison.Ordinal)) return ApplyRefuge(action);
            var r = _boot.Npcs.Apply(action, Inv, _boot.Hud.Discovered);
            // Conseil de vent (v26, Ramón) : le texte dépend de la météo du moment, composé ici.
            if (r.Ok && action == "advice_wind") r = new NpcResult(true, r.MessageKey, WindAdvice());
            Save();
            return r;
        }

        /// <summary>Services du refuge (v33) : nuit ou petit déjeuner, payés en pièces au gardien. RefugeRules calcule le résultat ;
        /// le jeu applique l'énergie du randonneur, l'heure de la journée (horloge sauvegardée) et sauvegarde.</summary>
        NpcResult ApplyRefuge(string action)
        {
            bool night = action == "refuge_night";
            var r = night
                ? RefugeRules.Night(Inv, _boot.Walker.Energy, Hour)
                : RefugeRules.Breakfast(Inv, _boot.Walker.Energy, Hour, _boot.Weather.DayIndex());
            if (!r.Ok)
            {
                if (r.Outcome == RefugeOutcome.NoMoney) return new NpcResult(false, "V33R_NO_MONEY", r.Price.ToString());
                if (r.Outcome == RefugeOutcome.AlreadyServed) return new NpcResult(false, "V33R_BREAKFAST_ALREADY", "");
                return new NpcResult(false, night ? "V33R_NIGHT_LATE" : "V33R_BREAKFAST_LATE", "");
            }
            _boot.Walker.Energy = r.Energy;
            if (r.Hour >= 0f)
            {
                _boot.Weather.SetClockHour(r.Hour);
                WorldClock.Record(Inv.Flags, r.Hour);
            }
            Save();
            return night ? new NpcResult(true, "V33R_NIGHT_DONE", "7") : new NpcResult(true, "V33R_BREAKFAST_DONE", r.Price.ToString());
        }

        /// <summary>Nom (clé de texte) d'une remontée de v33 : Venturi ou Cumulus.</summary>
        static string ChairName(string id) => id == ChMickair.Sim.ChairliftCatalog.VenturiId ? "V33R_CHAIR_VENTURI" : "V33R_CHAIR_CUMULUS";

        /// <summary>Conseil de Ramón (v26, v28) : la météo réelle du jour, lue dans la simulation (RamonForecast) : vent au
        /// décollage de la Crête du Lac, force et plafond des thermiques, meilleur décollage libre du moment et sa raison.</summary>
        string WindAdvice()
        {
            var f = RamonForecast.Compose(_boot.Weather, _boot.Region);
            var lines = new List<string>();
            if (f.Calm) lines.Add(Loc.Get("NPC_RAMON_WIND_CALM"));
            else lines.Add(Loc.F("NPC_RAMON_FC_WIND", WeatherBulletin.DirAbbrev(WeatherBulletin.DirIndex(f.Wind), Loc.Code), Kmh(f.Wind.Length() * 3.6f)));
            if (f.NoThermals) lines.Add(Loc.Get("NPC_RAMON_FC_NOTHERMAL"));
            else lines.Add(Loc.F("NPC_RAMON_FC_THERMAL", TextFormat.Decimal(f.ThermalMaxMs, 1, Loc.Code), Math.Round(f.CeilingM).ToString("0", CultureInfo.InvariantCulture)));
            if (f.BestSiteId == "") lines.Add(Loc.Get("NPC_RAMON_FC_NOSITE"));
            else
            {
                var best = _boot.Region.Poi(f.BestSiteId);
                lines.Add(Loc.F("NPC_RAMON_FC_SITE", Loc.PlaceName(best.Id, best.Name), Loc.Get(f.ReasonKey)));
            }
            return string.Join("\n", lines);
        }

        /// <summary>Survol du Pic du Cumulus (v26, Elena) : en vol à moins de OverflyRadius du sommet et au moins
        /// OverflyHeight au-dessus. Un seul drapeau : une seule photo. Appelé à chaque pas de vol (ValleyBootstrap).</summary>
        public void FlightStep(ChMickair.Sim.Paraglider pg)
        {
            if (pg.CurrentState != ChMickair.Sim.Paraglider.State.Flying) return;
            var p = pg.PilotWorldPosition();
            _challenges?.SummitStep(p);   // v32 : défis sommet, en vol à basse altitude
            // v28 : même règle pour le Mont Venturi (Sylvain) ; chaque sommet donne sa photo une seule fois.
            foreach (var (poi, flag) in Npcs.Overflights)
            {
                if (Inv.HasFlag(flag)) continue;
                var summit = _boot.Region.Poi(poi);
                if (summit == null) continue;
                if (Dist(summit.X, summit.Z, p.X, p.Z) > OverflyRadius || p.Y - summit.Y < OverflyHeight) continue;
                Inv.Flags[flag] = true;
                Toast(Loc.Get(flag == Npcs.OverflyFlag ? "TOAST_OVERFLY" : "TOAST_OVERFLY_VENTURI"), 6f);
                Save();
            }
        }
        public static string NpcName(string npc) => NpcNames.TryGetValue(npc, out var n) ? n : npc;

        /// <summary>Repère « quête à faire » (v33) : recalcule qui a une mission ou un défi à faire (Sim Npcs.HasOpenQuest),
        /// puis le reporte sur les figures (vallée) ; la carte le lit à son ouverture (Markers).</summary>
        void RefreshQuests()
        {
            _questNpcs.Clear();
            foreach (var id in _boot.Npcs.Ids)
                if (_boot.Npcs.HasOpenQuest(id, Inv)) _questNpcs.Add(id);
            foreach (var f in _figures) f.Quest = _questNpcs.Contains(f.Id);
        }

        /// <summary>Touche O (v32) : appareil photo. Le cadrage vient de la caméra (position et direction de visée, en simulation).
        /// La gare basse du téléphérique sert de point de visée à la cible « téléphérique ».</summary>
        public void PhotoPressed(Vector3 camPos, Vector3 camForward)
        {
            if (_challenges == null || Inv == null) return;
            var bottom = ChMickair.Sim.CableCar.StationSites(_boot.Region).Bottom;
            _challenges.Photo(Conv.ToSim(camPos), Conv.ToSim(camForward), bottom);
        }

        // ------------------------------------------------------------------
        // Bus magique (v30, code « bus_magique »)
        // ------------------------------------------------------------------

        /// <summary>Code « bus_magique » (Réglages) : un bus neuf apparaît à côté du joueur, l'ancien disparaît (il n'y en a qu'un).
        /// Au volant, le bus est posé à sa place, le joueur reste à côté (on ne le téléporte pas à l'apparition).</summary>
        void SummonMagicBus()
        {
            var w = _boot.Walker;
            var here = SimMath.XZ(w.Position);
            _magic.Remove();
            _magic.Summon(MagicBus.SummonSpot(here, w.Heading, p => BusFootprint.Fits(w, p, w.Heading)), w.Heading);
            _busTeleports = w.Teleports;
        }

        /// <summary>K au bus magique et commande du volant (v30). Au volant, la commande (avant, arrière, droite, gauche) est
        /// lue ici ; E ne décolle pas (message). K monte ou descend à portée ; ailleurs, K revient au vélo (ou ne fait rien).</summary>
        void MagicBusFrame(ref PlayInput input)
        {
            bool driving = _magic.Driven;
            if (driving)
            {
                _busMove = input.Move;
                _busTurbo = input.Run;             // v33 : Maj (clavier) ou A (manette), tenu : turbo
                if (input.InteractPressed)
                {
                    Toast(Loc.Get("BUS_NO_TAKEOFF"), 3f);   // décoller est interdit dans le bus : on descend d'abord
                    input.InteractPressed = false;
                }
            }
            if (!input.BikePressed) return;
            var w = _boot.Walker;
            var action = MagicBusRules.Decide(_magic.Exists, driving, _magic.InReach(SimMath.XZ(w.Position)),
                                              _magic.Speed <= MagicBus.StopSpeedMs, w.Riding);
            switch (action)
            {
                case MagicBusAction.Board: BoardMagicBus(); break;
                case MagicBusAction.Leave: LeaveMagicBus(); break;
                case MagicBusAction.Stopping: Toast(Loc.Get("BUS_STOP_FIRST"), 2.5f); break;
                case MagicBusAction.Far:
                    if (Inv.BikeUnlocked) return;   // le vélo reçoit K
                    Toast(Loc.Get("BUS_FAR"), 3f);
                    break;
                default: return;                    // rien ici : le vélo reçoit K
            }
            input.BikePressed = false;
        }

        /// <summary>Monte au volant : le joueur est dans le bus, le bus roule à sa commande.</summary>
        void BoardMagicBus()
        {
            var w = _boot.Walker;
            _magic.Board();
            _busTeleports = w.Teleports;
            w.Riding = false;
            w.Speed = 0f;
            Cue(UiSound.Pickup);
            Toast(Loc.Get("V33B_BUS_HELP"), 9f);   // v33 (V33-BUS) : aide de conduite, avec le turbo (clavier et manette)
        }

        /// <summary>Descend à l'arrêt : le bus reste ici, le joueur est posé à côté (sur un point praticable).</summary>
        void LeaveMagicBus()
        {
            var w = _boot.Walker;
            _magic.Leave();
            var spot = MagicBus.SummonSpot(_magic.Pos, _magic.Heading, p => BusFootprint.Fits(w, p, _magic.Heading));
            w.Position = new SN.Vector3(spot.X, w.Ground(spot), spot.Y);
            w.Heading = _magic.Heading;
            w.Speed = 0f;
            _busTeleports = w.Teleports;
            Toast(Loc.Get("BUS_LEFT"), 3f);
            Save();
        }

        /// <summary>Au volant : le bus avance selon la commande et le relief, et le joueur suit le bus. Renvoie faux si le
        /// joueur a été téléporté pendant la conduite : il descend alors, le bus reste à sa place, et la marche reprend.</summary>
        bool DriveMagicBus(float dt)
        {
            var w = _boot.Walker;
            if (w.Teleports != _busTeleports)
            {
                _magic.Stop();
                Toast(Loc.Get("BUS_LEFT"), 3f);
                return false;
            }
            var pos = _magic.Pos;
            bool onRoad = w.Trails.IsOnTrail(pos.X, pos.Y);
            var fwd = _magic.Dir;
            var before = _magic.Pos;
            float headingBefore = _magic.Heading;
            bool freeBefore = !BusFootprint.Overlaps(w, before, fwd);
            _magic.Drive(dt, _busMove.y, _busMove.x, onRoad, (x, z) => w.Ground(new SN.Vector2(x, z)),
                         (a, b) => BusFootprint.Move(w, a, b, fwd), _busTurbo);
            // v33 : en tournant, la caisse peut toucher un obstacle que la translation ne voit pas : ce pas est annulé.
            if (freeBefore && BusFootprint.Overlaps(w, _magic.Pos, _magic.Dir)) _magic.Revert(before, headingBefore);
            pos = _magic.Pos;
            w.Position = new SN.Vector3(pos.X, w.Ground(pos), pos.Y);
            w.Heading = _magic.Heading;
            w.Speed = _magic.Speed;
            w.Riding = false;
            w.OnTrail = onRoad;
            return true;
        }

        /// <summary>Le bus magique à l'image (v30) : au volant, il suit le joueur (interpolé entre deux pas) ; garé, il reste à sa
        /// place. Caché hors marche.</summary>
        void RenderMagicBus(float dt)
        {
            if (_magicVisual == null) return;
            var w = _boot.Walker;
            bool shown = _magic.Exists && _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike;
            if (!shown)
            {
                _magicVisual.Render(false, SN.Vector3.Zero, SN.Vector3.Zero, 0f, 1f, 0f, dt);
                return;
            }
            if (_magic.Driven)
            {
                _magicVisual.Render(true, _prevWalk, w.Position, w.Heading, _boot.Clock.Alpha, _magic.Speed, dt);
                return;
            }
            var p = _magic.Pos;
            var at = new SN.Vector3(p.X, w.Ground(p), p.Y);
            _magicVisual.Render(true, at, at, _magic.Heading, 1f, 0f, dt);
        }

        /// <summary>Invite du bus (v30) : « K : monter dans le bus » à portée (à pied, hors vélo) ; au volant, « K : descendre »
        /// (ou « arrête le bus » en mouvement). "" sinon.</summary>
        string MagicBusPrompt()
        {
            if (!_magic.Exists) return "";
            var w = _boot.Walker;
            if (_magic.Driven) return Loc.Get(_magic.Speed > MagicBus.StopSpeedMs ? "BUS_PROMPT_STOP" : "BUS_PROMPT_LEAVE");
            return !w.Riding && _magic.InReach(SimMath.XZ(w.Position)) ? Loc.Get("BUS_PROMPT_BOARD") : "";
        }

        // ------------------------------------------------------------------
        // Navette et téléphérique
        // ------------------------------------------------------------------

        /// <summary>Destination choisie à l'arrêt `from` (v29) : si le minibus est à quai, on monte tout de suite ; sinon il vient
        /// (il roule par les chemins jusqu'à l'arrêt) et le joueur attend au quai. Le trajet est payé à la montée.</summary>
        public bool DepartShuttle(string from, string to)
        {
            if (StopIndexOf(from) < 0 || StopIndexOf(to) < 0 || from == to) return false;
            if (!ShuttleRideOffered && Inv.Coins < ChMickair.Sim.Shuttle.FareFor(false))
            {
                Cue(UiSound.Deny);
                return false;
            }
            _waitFrom = from;
            _waitTo = to;
            CloseWindow();
            // v33 : l'approche se voit (chaque image suit le minibus) : au moins ×4 ; R règle la vitesse comme en trajet.
            _travelIndex = Math.Max(_travelIndex, 1);
            _bus.Request(StopIndexOf(from));
            _shuttleWait = true;
            _doorT = 0f;
            Toast(Loc.F("TOAST_SHUTTLE_WAIT", TextFormat.Duration(_bus.EtaS(StopIndexOf(from)))), 5f);
            return true;
        }

        /// <summary>Le minibus est à quai : le joueur monte, le trajet est payé (le premier est offert), le minibus roule avec lui.
        /// Trajet accéléré ×4 par défaut (visible, pas trop long) ; R alterne ×1, ×4, ×16.</summary>
        void BoardShuttle()
        {
            bool offered = ShuttleRideOffered;
            if (!offered && !Inv.Spend(ChMickair.Sim.Shuttle.FareFor(false)))
            {
                _shuttleWait = false;
                Cue(UiSound.Deny);
                Toast(Loc.Get("TOAST_SHUTTLE_NO_MONEY"), 4f);
                return;
            }
            if (offered) Inv.Flags[ShuttleOfferedFlag] = true;
            Cue(UiSound.Purchase);
            _shuttleWait = false;
            _doorT = 0f;
            // v33 : le trajet part du stationnement du minibus (porte franchie), il finit à son stationnement d'arrivée.
            var path = _bus.Ride(StopIndexOf(_waitFrom), StopIndexOf(_waitTo));
            var start = path[0];
            path.RemoveAt(0);
            _boot.Walker.Position = new SN.Vector3(start.X, _boot.Walker.Ground(new SN.Vector2(start.X, start.Z)), start.Z);
            _travelIndex = Math.Max(_travelIndex, 1);   // ×4 par défaut (R : ×1 / ×4 / ×16)
            _boot.Walker.FollowRoute(path, "shuttle:" + _waitTo);
            _shuttling = true;
            _rideTo = _waitTo;
            Toast(Loc.F("TOAST_SHUTTLE_START", StopName(_waitTo)), 5f);
        }

        /// <summary>Le joueur s'éloigne du quai : il ne prend pas le minibus (sans frais).</summary>
        void CancelShuttleWait()
        {
            _shuttleWait = false;
            Toast(Loc.Get("TOAST_SHUTTLE_CANCEL"), 3f);
        }

        /// <summary>Le minibus de service (v29) : garé à Saint-Aile au lancement ; ses arrêts sont ceux de la navette.</summary>
        static ShuttleBus NewBus(ValleyBootstrap boot)
        {
            var stops = boot.Shuttle.StopList;
            var pos = new SN.Vector3[stops.Count];
            var ids = new string[stops.Count];
            for (int i = 0; i < stops.Count; i++)
            {
                pos[i] = stops[i].Pos;
                ids[i] = stops[i].Id;
            }
            int home = Math.Max(0, stops.FindIndex(st => st.Id == "saint_aile"));
            return new ShuttleBus(pos, home, (a, b) => boot.Shuttle.Route(ids[a], ids[b]), (x, z) => boot.Region.Hf.HeightAt(x, z));
        }

        /// <summary>Index d'un arrêt de navette (ordre de la navette), −1 si inconnu.</summary>
        int StopIndexOf(string id) => _boot.Shuttle.StopList.FindIndex(st => st.Id == id);

        /// <summary>Ce que l'arrêt dit du minibus (v29, horaires simples) : à quai, ou son arrivée prévue.</summary>
        public string ShuttleStatusText(string from)
        {
            int k = StopIndexOf(from);
            if (k < 0) return "";
            if (_bus.IsAt(k)) return Loc.Get("SHUTTLE_AT_STOP");
            return Loc.F("SHUTTLE_ETA", TextFormat.Duration(_bus.EtaS(k)));
        }

        /// <summary>Caméra des véhicules (v29) : pendant un trajet en navette ou en cabine, cible au centre du véhicule et cap de sa
        /// marche (`aloft` : en l'air, sur le câble). ValleyBootstrap la suit de l'extérieur (le randonneur n'est pas dessiné dans le véhicule).</summary>
        public bool VehicleView(out Vector3 target, out float headingDeg, out bool aloft)
        {
            aloft = false;
            if (_shuttling)
            {
                target = Conv.ToUnity(_boot.Walker.Position) + Vector3.up * BusCentreM;
                headingDeg = _boot.Walker.Heading * Mathf.Rad2Deg;
                return true;
            }
            if (_shuttleWait)
            {
                // v33 : en attente, la caméra suit le minibus qui vient (il roule, puis se gare devant le joueur) ; le
                // joueur reste dans le cadre, devant la porte.
                var bus = _bus.State();
                target = Conv.ToUnity(bus.Pos) + Vector3.up * BusCentreM;
                headingDeg = Mathf.Atan2(bus.Dir.X, -bus.Dir.Y) * Mathf.Rad2Deg;
                return true;
            }
            if (_magic.Driven)
            {
                // v30 : au volant du bus magique, la caméra suit le bus de l'extérieur.
                target = Conv.ToUnity(_boot.Walker.Position) + Vector3.up * BusCentreM;
                headingDeg = _boot.Walker.Heading * Mathf.Rad2Deg;
                return true;
            }
            if (_boot.Lifts.Riding)
            {
                var floor = _boot.Lifts.Active.PoseAt(_boot.Lifts.Active.PlayerRing, out var dir);
                target = Conv.ToUnity(floor) + Vector3.up * CabinCentreM;
                headingDeg = Mathf.Atan2(dir.X, -dir.Z) * Mathf.Rad2Deg;
                aloft = true;   // la cabine est au-dessus du sol : seul le relief borne la caméra (pas les pylônes)
                return true;
            }
            target = Vector3.zero;
            headingDeg = 0f;
            return false;
        }

        /// <summary>Hauteur du centre du minibus et de la cabine au-dessus du point de référence (m), pour la caméra des véhicules.</summary>
        const float BusCentreM = 1.2f, CabinCentreM = 0.7f;

        /// <summary>Ligne du trajet en véhicule (v29) : où l'on va et le temps restant ; "" hors trajet ou sous une fenêtre.</summary>
        string TravelLine()
        {
            if (Modal || _boot.Hud.MenuOpen) return "";
            if (_shuttling) return Loc.F("TRIP_HUD_SHUTTLE", StopName(_rideTo), TextFormat.Duration(_boot.Walker.VehicleRemainingS));
            if (_boot.Lifts.Riding && _boot.Lifts.Active.Spec.Chair)
                return Loc.F("V33R_TRIP_HUD_CHAIR", Loc.Get(ChairName(_boot.Lifts.Active.Spec.Id)), TextFormat.Duration(_boot.Lifts.RideRemainingS));
            if (_boot.Lifts.Riding)
            {
                string to = _boot.Lifts.Active.GoingUp ? "deco_cumulus" : "saint_aile";
                var poi = _boot.Region.Poi(to);
                return Loc.F("TRIP_HUD_CABLE", Loc.PlaceName(poi.Id, poi.Name), TextFormat.Duration(_boot.Lifts.RideRemainingS));
            }
            return "";
        }

        /// <summary>Drapeau de sauvegarde : le premier trajet de navette a été offert.</summary>
        const string ShuttleOfferedFlag = "shuttle_offered";

        /// <summary>Vrai tant que le premier trajet de navette n'a pas été pris (il est offert, v18 lot A).</summary>
        public bool ShuttleRideOffered => !Inv.HasFlag(ShuttleOfferedFlag);

        /// <summary>Tarif affiché d'un trajet : « Offert » pour le premier, sinon le prix en pièces.</summary>
        public string ShuttleFareText() => ShuttleRideOffered ? Loc.Get("SHUTTLE_FREE") : CoinsText(ChMickair.Sim.Shuttle.Price);

        void EndShuttle(string to)
        {
            _shuttling = false;
            _boot.Walker.VehicleSpeed = 0f;
            _boot.Walker.Speed = 0f;
            // v29 : le minibus est garé à l'arrêt d'arrivée ; il y attend le prochain passager.
            int j = StopIndexOf(to);
            if (j >= 0)
            {
                _bus.Park(j);
                // v33 : le joueur descend par la porte avant du minibus garé (et non du centre de la caisse).
                var door = _bus.DoorPos(j);
                _boot.Walker.Position = new SN.Vector3(door.X, _boot.Walker.Ground(new SN.Vector2(door.X, door.Z)), door.Z);
            }
            Toast(Loc.F("TOAST_SHUTTLE_ARRIVED", StopName(to)), 5f);
        }

        void StartRide(CableCar line, bool up)
        {
            _travelIndex = 0;
            _boot.Walker.StopRoute();
            if (!line.Charge(Inv)) { Toast(LiftRefusalText(_boot.Walker.Position), 3f); return; }
            _boot.Lifts.Board(line, up);
            Toast(Loc.Get(line.Spec.Chair ? "V33R_TOAST_CHAIR_WAIT" : "TOAST_CABLE_WAIT"), 5f);
            if (line.Spec.Chair) Save();   // le prix est pris : sauvegarde tout de suite
        }

        /// <summary>Heure du jour (h) de l'horloge (v29) : les télésièges ouvrent de jour, le refuge sert la nuit.</summary>
        float Hour => _boot.Weather != null ? _boot.Weather.Hour() : 12f;

        /// <summary>Invite à une gare de remontée (v33) : téléphérique (forfait) ou télésiège (prix, horaires).</summary>
        string LiftPrompt(SN.Vector3 pos)
        {
            var line = _boot.Lifts.LineAt(pos);
            var why = _boot.Lifts.RefusalAt(pos, Inv, Hour);
            if (line != null && line.Spec.Chair && why == LiftRefusal.None) return Loc.F("V33R_PROMPT_CHAIR", line.Spec.Fare.ToString());
            return LiftRefusalText(pos);
        }

        /// <summary>Texte d'une gare : pourquoi on ne peut pas monter (forfait, horaires, pièces). Pour le téléphérique sans
        /// forfait, l'ancien texte ; pour un télésiège ouvert et payé, l'invite (LiftPrompt).</summary>
        string LiftRefusalText(SN.Vector3 pos)
        {
            var line = _boot.Lifts.LineAt(pos);
            var why = _boot.Lifts.RefusalAt(pos, Inv, Hour);
            if (line != null && line.Spec.Chair)
            {
                if (why == LiftRefusal.Closed) return Loc.Get("V33R_LIFT_CLOSED");
                if (why == LiftRefusal.Money) return Loc.F("V33R_LIFT_MONEY", line.Spec.Fare.ToString());
                return Loc.F("V33R_PROMPT_CHAIR", line.Spec.Fare.ToString());
            }
            return Loc.Get(why == LiftRefusal.None ? "PROMPT_CABLE" : "PROMPT_CABLE_LOCKED");
        }

        void OnWalkerArrived(string id)
        {
            if (id.StartsWith("shuttle:", StringComparison.Ordinal))
            {
                EndShuttle(id.Substring(8));
                return;
            }
            // v28 : un hameau n'est pas un POI de la région ; son lieu vient de la liste des hameaux.
            var hamlet = HamletSheet.Find(_boot.Hamlets, id);
            var p = _boot.Region.Poi(id) ?? (hamlet != null ? HamletSheet.PoiOf(hamlet) : null);
            if (p != null) ToastOnFoot(PlaceText(p), 6f);
        }

        /// <summary>Entrée : arrivée immédiate. Le temps passe quand même (objets qui réapparaissent).</summary>
        void SkipTravel()
        {
            if (_shuttleWait)
            {
                // v29 : Entrée au quai : le minibus est là, on monte tout de suite.
                _bus.Park(StopIndexOf(_waitFrom));
                BoardShuttle();
                return;
            }
            double t;
            var cable = _boot.Lifts;
            if (cable.Waiting || cable.Phase == CablePhase.Docking || cable.Riding)
            {
                // La cabine suivante est là, on monte, puis on arrive tout de suite (la boucle avance avec nous).
                t = cable.SkipWait() + cable.SkipRide();
                _boot.Walker.Position = cable.ArrivalPoint();   // v20 : on arrive au quai d'arrivée, pas au départ
            }
            else
            {
                if (!_boot.Walker.IsFollowing) return;
                t = _boot.Walker.SkipRoute();
                if (_boot.Walker.Blocked == WalkBlock.Snow)
                {
                    Toast(Loc.Get("TOAST_SNOW"), 4f);
                    return;
                }
            }
            _timeOffset += t;
            Inv.AddPlayTime(t);   // v25 : le temps sauté compte comme temps de jeu (pièces qui reviennent, pièce spéciale)
            Toast(Loc.F("TOAST_SKIPPED", TextFormat.Duration(t)), 4f);
        }

        // ------------------------------------------------------------------
        // Objets, lieux, matériel
        // ------------------------------------------------------------------

        // ------------------------------------------------------------------
        // Temps de jeu, trajets, pièces qui reviennent et pièce spéciale (v25)
        // ------------------------------------------------------------------

        /// <summary>Un pas de l'horloge de simulation (jamais en pause : menus, fenêtres). Le temps de jeu avance à chaque pas ;
        /// le trajet, les réapparitions et la pièce spéciale se mettent à jour à la dixième de seconde.</summary>
        void OnClockTick(long tick, float dt)
        {
            if (Inv == null || _boot == null || _trip == null) return;
            // v29 : le minibus de service roule au temps du jeu ; pendant un trajet ou une attente, au temps accéléré du joueur.
            if (_bus != null) _bus.Tick(dt * ((_shuttling || _shuttleWait) ? TravelSteps[_travelIndex] : 1f));
            Inv.AddPlayTime(dt);
            _simStepT += dt;
            if (_simStepT < 0.1f) return;
            _simStepT = 0f;
            var w = _boot.Walker;
            var here = SimMath.XZ(w.Position);
            _objects.UpdateRespawns(w.Position, Inv);
            if (w.Teleports != _lastTeleports)
            {
                _lastTeleports = w.Teleports;   // « Aller à… », reprise, carte : le trajet repart du point d'arrivée
                _trip.Reset(here);
            }
            double dDist = w.DistanceM - _lastWalkDistM, dAsc = w.AscentM - _lastWalkAscM;
            _lastWalkDistM = w.DistanceM;
            _lastWalkAscM = w.AscentM;
            var arrival = _trip.Step(TripModeNow(), here, dDist, dAsc, Inv);
            if (arrival.Coins > 0) AnnounceArrival(arrival);
            if (_objects.TickSpecial(Inv, out var near) == WorldItems.SpecialEvent.Appeared)
            {
                Cue(UiSound.Special);
                string place = near != null ? Loc.ShortName(Loc.PlaceName(near.Id, near.Name)) : "";
                _boot.Hud.Message(Loc.F("SPECIAL_APPEARED", place), 7f, MessageKind.Event);
            }
        }

        /// <summary>Mode du trajet à cet instant : transport (navette, minibus, cabine, vol) ou à pied / à vélo.</summary>
        TripMode TripModeNow()
        {
            if (_boot.CurrentMode != ValleyBootstrap.PlayMode.Hike) return TripMode.Transport;
            var w = _boot.Walker;
            var cable = _boot.Lifts;
            if (_shuttling || w.VehicleSpeed > 0f || cable.Busy || cable.Waiting || cable.Riding || _onCable || _magic.Driven) return TripMode.Transport;
            return w.Riding && !w.Pushing ? TripMode.Bike : TripMode.Foot;
        }

        /// <summary>Arrivée à un lieu à pied ou à vélo : pièces, son, message « Arrivé à … : +N pièces (3,2 km, +640 m) ».</summary>
        void AnnounceArrival(TripArrival a)
        {
            Inv.Add("coin", a.Coins);   // les pièces du trajet sont versées tout de suite (sauvegardées par OnInventoryChanged)
            var poi = _boot.Region.Poi(a.PlaceId);
            string place = Loc.ShortName(poi != null ? Loc.PlaceName(poi.Id, poi.Name) : a.PlaceId);
            string km = TextFormat.Km((float)a.DistM, Loc.Code);
            Cue(UiSound.Coin);
            Toast(Loc.F(a.Bike ? "TRIP_ARRIVED_BIKE" : "TRIP_ARRIVED_FOOT", place, CoinsText(a.Coins), km, (int)Math.Round(a.AscM)), 6f);
        }

        /// <summary>Indicateur discret du trajet (chaque image, à pied ou à vélo) : « Trajet à pied : 1,4 km · +210 m ».
        /// Masqué en vol, en navette, au téléphérique, dans un menu, ou quand le trajet n'a pas encore commencé.</summary>
        void UpdateTripHud()
        {
            // v29 : pendant un trajet en véhicule, la ligne dit où l'on va et le temps restant (pas d'indicateur à pied).
            string travel = TravelLine();
            if (travel != "")
            {
                _boot.Hud.SetTripPanel(true, travel);
                return;
            }
            var mode = TripModeNow();
            bool show = !Modal && !_boot.Hud.MenuOpen && _trip.Valid && mode != TripMode.Transport;
            if (!show) { _boot.Hud.SetTripPanel(false, ""); return; }
            string km = TextFormat.Km((float)_trip.DistM, Loc.Code);
            _boot.Hud.SetTripPanel(true, Loc.F(mode == TripMode.Bike ? "TRIP_HUD_BIKE" : "TRIP_HUD_FOOT", km, (int)Math.Round(_trip.AscM)));
        }

        void Pickups()
        {
            int coins = 0;   // une bourse donne plusieurs pièces : elles sont annoncées d'un coup
            foreach (var got in _objects.Pickup(_boot.Walker.Position, Now, Inv))
            {
                if (got == "coin")
                {
                    coins++;
                }
                else if (got.StartsWith("full:", StringComparison.Ordinal))
                {
                    // Sac plein : on le dit une fois pour cet objet (pas à chaque image).
                    string fid = got.Substring(5);
                    if (fid != _fullToastId || Now - _fullToastAt > 3.0)
                    {
                        _fullToastId = fid;
                        _fullToastAt = Now;
                        Toast(Loc.F("TOAST_BAG_FULL", ItemName(fid)), 4f);
                    }
                }
                else if (got.StartsWith("special:", StringComparison.Ordinal))
                {
                    // Pièce spéciale (v25) : son distinct, valeur annoncée (la pièce a déjà été versée).
                    int value = int.Parse(got.Substring(8), CultureInfo.InvariantCulture);
                    Cue(UiSound.Special);
                    _boot.Hud.Pickup(Loc.F("SPECIAL_FOUND", CoinsText(value)), PickupKind.Special, 4f);   // v26 : toast à l'icône d'anneau
                }
                else
                {
                    Cue(UiSound.Pickup);
                    bool collection = ItemCatalog.Kind(got) == ItemKind.Collection;
                    string found = ItemName(got);
                    if (found.Length == 0) found = got;   // v27 : jamais « Trouvé : » sans nom (repli : l'identifiant)
                    _boot.Hud.Pickup(Loc.F(collection ? "TOAST_FOUND_COLLECTION" : "TOAST_FOUND", found), PickupKind.Item, 3.2f);   // v26 : toast d'objet
                }
            }
            if (coins > 0)
            {
                Cue(UiSound.Coin);
                _boot.Hud.Pickup("+" + CoinsText(coins), PickupKind.Coin, 1.8f);   // v26 : pièces ramassées au sol
            }
        }

        /// <summary>Lieux proches : découverte des décollages secrets (+2 pièces), sommets visités (+3 pièces,
        /// insigne après les trois), annonce des décollages atteints à pied.</summary>
        void CheckPlaces()
        {
            var pos = _boot.Walker.Position;
            _challenges?.SummitStep(pos);   // v32 : défis sommet, à pied (la hauteur compte : marcher sur le sommet)
            foreach (var p in _boot.Region.Pois)
            {
                float d = Dist(p.X, p.Z, pos.X, pos.Z);
                if (d > DiscoveryRadius)
                {
                    if (d > 3f * DiscoveryRadius) _reached.Remove(p.Id);
                    continue;
                }
                string found = "found:" + p.Id;
                if (p.Secret && !Inv.HasFlag(found))
                {
                    Inv.Flags[found] = true;
                    _reached.Add(p.Id);
                    Inv.Add("coin", 2);
                    // v33 : le refuge est un lieu secret, pas un décollage (texte propre).
                    string head = p.Type == "refuge"
                        ? Loc.F("V33R_SECRET_REFUGE", Loc.PlaceName(p.Id, p.Name))
                        : Loc.F("TOAST_SECRET_FOUND", Loc.PlaceName(p.Id, p.Name)) + "\n" + Loc.Get("TOAST_TAKEOFF_REACHED");
                    ToastOnFoot(head + "  +" + CoinsText(2), 7f);
                }
                else if (!_reached.Contains(p.Id) && (p.Type == "takeoff" || p.Type == "summit") && d < SummitRadius)
                {
                    _reached.Add(p.Id);
                    string extra = "";
                    string key = "summit_" + p.Id;
                    if (p.Type == "summit" && !Inv.HasFlag(key))
                    {
                        Inv.Flags[key] = true;
                        Inv.Add("coin", 3);
                        extra = "  +" + CoinsText(3);
                        bool all = true;
                        foreach (var q in _boot.Region.PoisOfType("summit"))
                            if (!Inv.HasFlag("summit_" + q.Id)) { all = false; break; }
                        if (all && Inv.Add("summit_badge")) extra += "\n" + Loc.Get("TOAST_SUMMIT_BADGE");
                    }
                    ToastOnFoot(PlaceText(p) + extra, 6f);
                }
            }
        }

        /// <summary>Matériel : il se met en place tout seul (et on le dit) ; un conseil apparaît au bon moment.</summary>
        void GearFeedback()
        {
            var w = _boot.Walker;
            if (w.UsingCrampons != _wasCrampons)
            {
                _wasCrampons = w.UsingCrampons;
                Toast(Loc.Get(_wasCrampons ? "TOAST_CRAMPONS_ON" : "TOAST_CRAMPONS_OFF"), 3f);
            }
            if (w.UsingPoles && !_wasPoles && Now - _polesToastAt > 120.0)
            {
                _polesToastAt = Now;
                Toast(Loc.Get("TOAST_POLES_OUT"), 3f);
            }
            _wasPoles = w.UsingPoles;
            if (!w.HasPoles && w.AscentM - _climbRef > 200.0)
            {
                _climbRef = w.AscentM;
                Tip("TIP_POLES", 600.0);
            }
            if (!w.AllowSnow && w.Position.Y > Walker.SnowLine - 120f) Tip("TIP_CRAMPONS", 300.0);
        }

        void Tip(string key, double every)
        {
            if (_tipAt.TryGetValue(key, out var last) && Now - last < every) return;
            _tipAt[key] = Now;
            _boot.Hud.Advice(Loc.Get(key), 7f);   // v26 : conseil du moniteur, bandeau du bas (sa propre file)
        }

        /// <summary>Utilise un consommable du sac (gourde, barre) : rend de l'énergie.</summary>
        public void UseItem(string id) => Inv.Use(id, _boot.Walker);

        void TestCoins()
        {
            if (!MainMenu.TestToolsEnabled) return;   // mode test : éditeur ou build de développement seulement (v17)
            Inv.Add("coin", 50);
            Inv.Add("thermal_map");
            Cue(UiSound.Purchase);
            Toast(Loc.Get("TOAST_TEST_COINS"), 3f);
        }

        // ------------------------------------------------------------------
        // Carte et GPS : repères (fournisseur de marqueurs)
        // ------------------------------------------------------------------

        /// <summary>Repères : personnages, téléphérique, hameaux, arrêts de navette, objets et pièces proches
        /// (non ramassés), et les meilleurs déclencheurs de thermiques si l'on possède la carte du berger.</summary>
        IList<MapMarker> Markers()
        {
            _markers.Clear();
            var pos = _boot.Walker.Position;
            var npcs = _boot.Npcs;
            foreach (var id in npcs.Ids)
            {
                // v33 (V33-ENIGMES) : Aubin n'est pas sur la carte tant qu'on ne l'a pas rencontré.
                if (id == ChMickair.Sim.RiddleRules.SageId && !ChMickair.Sim.RiddleRules.Met(Inv)) continue;
                var p = npcs.Positions[id];
                _markers.Add(new MapMarker(p.X, p.Z, MapColors.Person, NpcName(id), MapIcon.Person, false, null, _questNpcs.Contains(id)));
            }
            // Maisons et boutiques des personnages (abris posés à côté d'eux) : nom du lieu, pas seulement celui de la personne.
            foreach (var b in _boot.Layout.Buildings)
            {
                if (b.Kind != BuildingKind.Hut) continue;
                // v33 (V33-ENIGMES) : la cabane d'Aubin n'apparaît sur la carte qu'une fois Aubin rencontré.
                if (b.Group == ChMickair.Sim.RiddleRules.SageId && !ChMickair.Sim.RiddleRules.Met(Inv)) continue;
                if (b.Group == ChMickair.Sim.School.MonitorId)
                {
                    // L'école est mise en avant tant qu'aucun brevet n'est obtenu (v18, lot A).
                    _markers.Add(new MapMarker(b.Pos.X, b.Pos.Z, MapColors.School, Loc.Get("SCHOOL_NAME"), MapIcon.School, !Progress.HasAnyLicence));
                    continue;
                }
                string label = b.Group == Npcs.Organiser ? Loc.Get("CP_HALL_NAME")
                             : b.Group == "lucie" ? Loc.Get("MAP_LUCIE_SHOP")
                             : b.Group == "vendeur" ? Loc.F("MAP_SHOP", NpcName(b.Group))
                             : b.Group == "anna" ? Loc.F("MAP_REFUGE", NpcName(b.Group))
                             : Loc.F("MAP_HOUSE", NpcName(b.Group));
                _markers.Add(new MapMarker(b.Pos.X, b.Pos.Z, MapColors.House, label, MapIcon.House));
            }
            _markers.Add(new MapMarker(_boot.Cable.Bottom.X, _boot.Cable.Bottom.Z, MapColors.Cable, Loc.Get("MAP_CABLE"), MapIcon.Station));
            _markers.Add(new MapMarker(_boot.Cable.Top.X, _boot.Cable.Top.Z, MapColors.Cable, Loc.Get("MAP_CABLE"), MapIcon.Station));
            // v33 : gares des télésièges (même pastille que le téléphérique, nom propre).
            foreach (var chair in _boot.Lifts.Lines)
            {
                if (!chair.Spec.Chair) continue;
                _markers.Add(new MapMarker(chair.Bottom.X, chair.Bottom.Z, MapColors.Cable, Loc.Get(ChairName(chair.Spec.Id)), MapIcon.Station));
                _markers.Add(new MapMarker(chair.Top.X, chair.Top.Z, MapColors.Cable, Loc.Get(ChairName(chair.Spec.Id)), MapIcon.Station));
            }
            // Un seul repère par arrêt de navette : un hameau avec son arrêt (« Les Granges ») n'a pas deux étiquettes (v17).
            foreach (var s in _boot.Shuttle.StopList)
            {
                bool hamlet = _boot.Hamlets.List.Exists(h => h.Id == s.Id);
                string label = hamlet ? Loc.PlaceName(s.Id, s.Name) : Loc.F("MAP_STOP", Loc.PlaceName(s.Id, s.Name));
                _markers.Add(new MapMarker(s.Pos.X, s.Pos.Z, hamlet ? MapColors.Hamlet : MapColors.Stop, label, MapIcon.Stop));
            }
            // Pièce spéciale (v25) : catégorie à part, visible de partout tant qu'elle est là (carte et mini-carte).
            var special = _objects.SpecialXZ(Inv);
            if (special.HasValue) _markers.Add(new MapMarker(special.Value.X, special.Value.Y, MapColors.SpecialCoin, ""));
            foreach (var s in _objects.Spawns)
            {
                if (s.Id == SpecialCoins.Id || !_objects.IsAvailable(s, Now, Inv)) continue;
                var kind = ItemCatalog.Kind(s.Id);
                float range = kind == ItemKind.Coin ? CoinMarkerRange : kind == ItemKind.Utility ? UtilityMarkerRange : CollectionMarkerRange;
                if (Dist(s.Pos.X, s.Pos.Z, pos.X, pos.Z) > range) continue;
                var c = ItemCatalog.Color(s.Id);
                _markers.Add(new MapMarker(s.Pos.X, s.Pos.Z, new Color(c.X, c.Y, c.Z), ""));
            }
            if (Inv.HasGear("thermal_map"))
            {
                var triggers = new List<ThermalTrigger>(_boot.Weather.Thermals.Triggers);
                triggers.Sort((a, b) => b.Soil.CompareTo(a.Soil));
                for (int i = 0; i < triggers.Count && i < 40; i++)
                    _markers.Add(new MapMarker(triggers[i].X, triggers[i].Z, new Color(ChMickair.Game.UI.Kit.UiTheme.StateWarning.r, ChMickair.Game.UI.Kit.UiTheme.StateWarning.g, ChMickair.Game.UI.Kit.UiTheme.StateWarning.b, 0.4f), ""));   // chantier 5 (P1) : déclencheurs discrets, en fond des colonnes actives
            }
            return _markers;
        }

        // ------------------------------------------------------------------
        // Texte d'état, sauvegarde, réglages
        // ------------------------------------------------------------------

        string StatusLine()
        {
            string bag = Inv.Mode == InventoryMode.Simple
                ? Loc.Get("MENU_BAG_SIMPLE")
                : Loc.F("INV_WEIGHT", ValleyBootstrap.Kg(Inv.PackKg()), (int)Inventory.MaxPackKg);
            string line = CoinsText(Inv.Coins) + "   " + bag;
            // v30 : au volant du bus magique, sa vitesse (km/h).
            if (_magic.Driven) line += "   " + Loc.F("BUS_HUD_SPEED", (int)Math.Round(_magic.Speed * 3.6f))
                                     + (_magic.Boost > 0.5f ? "   " + Loc.Get("V33B_BUS_TURBO") : "");   // v33 : turbo engagé
            return line;
        }

        void OnInventoryChanged()
        {
            Inv.ApplyToWalker(_boot.Walker);
            Save();
            if (_bag != null) _bag.Refresh();
        }

        void OnSettingsChanged()
        {
            Inv.Mode = GameSettings.BagMode == 1 ? InventoryMode.Backpack : InventoryMode.Simple;
            Inv.ApplyToWalker(_boot.Walker);
        }

        bool Save()
        {
            if (_savePath == null || Inv == null || _boot == null) return false;
            var seen = new Dictionary<string, object>();
            foreach (var id in _boot.Hud.Discovered) seen[id] = true;
            Inv.Flags["discovered"] = seen;
            BikeRecord.Write(Inv.Flags, _bikePark, _boot.Region.Id);   // v24 : le vélo posé (position, cap, région)
            MagicBusRecord.Write(Inv.Flags, _magic, _boot.Region.Id);   // v30 : le bus magique posé (position, cap, région)
            RecordResume();
            return PlayerInventory.Save();   // écriture atomique avec copie de secours (v19)
        }

        /// <summary>Reprise (v19) : la position à pied et le lieu le plus proche. Enregistrée à pied seulement : en vol, on
        /// garde le dernier lieu posé à pied (« dernier lieu sûr »).</summary>
        void RecordResume()
        {
            if (_boot.CurrentMode != ValleyBootstrap.PlayMode.Hike || _boot.Lifts.Riding || _onCable || _shuttling || _magic.Driven) return;
            var cable = _boot.Lifts;
            if (cable.Busy || cable.Waiting || _boot.Walker.IsFollowing) return;
            var p = _boot.Walker.Position;
            var near = ResumePoint.Nearest(_boot.Region.Pois, p.X, p.Z);
            ResumePoint.Record(Inv, p.X, p.Z, _boot.Region.Id, near != null ? near.Id : "");
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        /// <summary>Vent au point du joueur : anémomètre (4 fois par seconde), pour le panneau de l'accessoire.</summary>
        void UpdateWind(float dt)
        {
            // v29 : en véhicule, pas de vent ni de verdict de décollage (le trajet n'en a pas besoin).
            if (Travelling)
            {
                _boot.Hud.SetWindPanel(false, "", "", "", "", Color.white);
                return;
            }
            _anemoT -= dt;
            if (_anemoT > 0f) return;
            _anemoT = 0.25f;
            var pos = _boot.Walker.Position;
            _anemo.Add(Now, WindHere(pos));
            if (!Inv.HasAccessory("acc_anemo"))
            {
                _boot.Hud.SetWindPanel(false, "", "", "", "", Color.white);
                return;
            }
            var r = Report();
            _boot.Hud.SetWindPanel(true, Loc.Get("ANEMO_TITLE"), Loc.F("ANEMO_WIND", Kmh(r.MeanKmh), Kmh(r.GustKmh)),
                                   Loc.F("ANEMO_DIR", Loc.Get("COMPASS_" + Anemometer.Point(r.BearingDeg))),
                                   Loc.Get(LaunchAdvice.Key(r.Verdict)), r.Verdict == LaunchAdviceVerdict.Ok ? new Color(0.6f, 1f, 0.7f) : new Color(1f, 0.75f, 0.45f));
        }

        /// <summary>Vent horizontal (m/s, x et z) au point, à 1,8 m au-dessus du sol (hauteur de l'anémomètre).</summary>
        SN.Vector2 WindHere(SN.Vector3 pos)
        {
            float ground = _boot.Region.GroundAt(pos.X, pos.Z);
            var w = _boot.Weather.WindAt(new SN.Vector3(pos.X, ground + 1.8f, pos.Z), (float)_boot.Weather.TimeS);
            return new SN.Vector2(w.X, w.Z);
        }

        static string Kmh(float v) => Math.Round(v).ToString("0", CultureInfo.InvariantCulture);

        /// <summary>Lecture du vent ici : anémomètre (sans lui, le vent instantané sert au conseil), verdict de décollage
        /// avec la voile équipée (sa plage de vent), recommandation d'équipement.</summary>
        public GameReport Report()
        {
            var pos = _boot.Walker.Position;
            float ground = _boot.Region.GroundAt(pos.X, pos.Z);
            var wind = WindHere(pos);
            var wing = ShopCatalog.Get(Inv.Worn(ShopSlot.Wing));
            var verdict = LaunchAdvice.Evaluate(_boot.Region.Hf, _boot.Obstacles, _boot.Region.LakeLevel,
                                                new SN.Vector3(pos.X, ground, pos.Z), wind, wing.WindMinKmh, wing.WindMaxKmh, out _);
            // Mesure « récente » seulement : sans mesure des 5 dernières secondes, la moyenne vaut 0 et le conseil disait
            // « aucune voile ne convient » alors que la voile de départ convient (v18) ; le vent instantané sert alors.
            bool measured = _anemo.HasRecent(Now);
            float instant = wind.Length() * 3.6f;
            float mean = measured ? _anemo.MeanKmh(Now) : instant;
            float bearing = measured ? _anemo.BearingDeg(Now) : (float)(Math.Atan2(-wind.X, wind.Y) * 180.0 / Math.PI);
            if (bearing < 0f) bearing += 360f;
            return new GameReport
            {
                HasAnemometer = Inv.HasAccessory("acc_anemo"),
                MeanKmh = mean,
                GustKmh = measured ? _anemo.GustKmh(Now) : instant,
                BearingDeg = bearing,
                AltitudeM = ground,
                Verdict = verdict,
                Advice = GearAdvice.For(Inv, mean, ground),
            };
        }

        /// <summary>Abandonne un objet du sac sur place : il reste au sol (ramassable plus tard, pas tout de suite).</summary>
        public string DropItem(string id)
        {
            var s = _objects.Drop(id, _boot.Walker.Position, Inv);
            if (s == null) return Loc.Get("INV_DROP_NO");
            _itemViews.Add(s);
            Save();
            return Loc.F("INV_DROPPED", ItemName(id));
        }

        /// <summary>Équipe un article possédé depuis le sac (voile : à pied, voile rangée).</summary>
        public string EquipArticle(string id)
        {
            var r = GearLoadout.Equip(Inv, id, _boot.CanChangeWing);
            if (r == EquipResult.WingNotPacked) return Loc.Get("GEAR_PACK_FIRST");
            if (r != EquipResult.Ok) return "";
            OnShopChanged();
            return Loc.F("SHOP_EQUIPPED", ArticleName(id));
        }

        /// <summary>Équipe la recommandation (articles possédés ; la voile à pied, voile rangée).</summary>
        public string ApplyAdvice()
        {
            var adv = Report().Advice;
            int n = adv.Apply(Inv, _boot.CanChangeWing);
            if (n > 0) OnShopChanged();
            string msg = Loc.Get(n > 0 ? "INV_ADVICE_DONE" : "INV_ADVICE_NOTHING");
            // Aucune voile ne convient au vent : le conseil ne change pas la voile, et le dit.
            return adv.WingFits ? msg : msg + " " + Loc.Get("WING_NONE_FITS");
        }

        /// <summary>Nom d'un article de la boutique, ou d'un objet.</summary>
        public static string ArticleName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            return ShopCatalog.Exists(id) ? ChMickair.Game.Shop.GearLook.ArticleName(id) : ItemName(id);
        }

        double Now => _boot.Clock.SimTime + _timeOffset;

        void Toast(string text, float seconds) => _boot.Hud.Message(text, seconds);

        /// <summary>V34 : toast de marche (lieu atteint, découverte) : valable à pied seulement, retiré dès le décollage.</summary>
        void ToastOnFoot(string text, float seconds) => _boot.Hud.Message(text, seconds, MessageKind.Toast, MessageScope.OnFoot);

        /// <summary>Nom affiché d'un arrêt de navette (lieu ou hameau), dans la langue courante.</summary>
        string StopName(string id) => Loc.PlaceName(id, _boot.Shuttle.Stops[id].Name);

        /// <summary>Son d'interface (GameAudio) : achat, pièce, objet, refus.</summary>
        public void Cue(UiSound sound) => GameAudio.Play(sound);

        /// <summary>« 1 pièce » / « 2 pièces » (accord dans la langue courante).</summary>
        public static string CoinsText(int n) => TextFormat.Coins(n, Loc.Get);

        public static string ItemName(string id) => Loc.Get(ItemCatalog.NameKey(id));

        static string PlaceText(Poi p)
        {
            string t = Loc.PlaceName(p.Id, p.Name) + " — " + Math.Round(p.Y).ToString("0", CultureInfo.InvariantCulture) + " m";
            // V34 : nom et altitude, puis le constat (« Décollage atteint ! ») ; jamais l'invite d'action : « E : étaler la voile »
            // vit dans l'invite de marche, recalculée chaque image (charte des messages).
            if (p.Type == "takeoff") t += "\n" + Loc.Get("TOAST_TAKEOFF_REACHED");
            else if (p.Type == "summit") t += "\n" + Loc.Get("TOAST_SUMMIT_REACHED");
            return t;
        }

        string TravelHint() => Loc.F("PROMPT_TRAVEL", (int)TravelSteps[_travelIndex]);

        static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
