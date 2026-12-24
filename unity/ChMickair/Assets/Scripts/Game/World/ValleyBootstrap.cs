using System.Collections.Generic;
using System.IO;
using ChMickair.Game.Buildings;
using ChMickair.Game.Glider;
using ChMickair.Game.Missions;
using ChMickair.Game.Competition;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using SN = System.Numerics;

// Point d'entrée de la scène « Vallée » : charge la région, crée la simulation (horloge 120 Hz,
// marcheur, météo, parapente) et l'affiche. La simulation reste la seule source de vérité ; ce
// script lit son état, transmet les entrées, choisit la vue et l'interface.
//
// Boucle de jeu (Frame, appelée chaque image) :
//   1. menu Échap, vue (V), regard (bouton droit), molette ;
//   2. commandes : marche (Walker.InputDir), décollage (E près d'un décollage, rayon 80 m) ;
//      pilotage (FlightControls → commandes du parapente), pliage (Espace / I) ;
//   3. horloge SimClock : à chaque pas (120 Hz), météo, marche ou parapente (OnTick) ;
//   4. visuels (randonneur ou voile + pilote), caméras, son du vario, interface.
//
// Modes :  à pied (Hike) → E sur un décollage → voile étalée (Spreading, ~8 s) → gonflage au sol
//          (Inflating / Ground) → vol (Flying) → atterrissage (Landed) → pliage (Folding, ~15 s,
//          accéléré en maintenant Espace) → à pied (Packed).
namespace ChMickair.Game
{
    public sealed partial class ValleyBootstrap : MonoBehaviour
    {
        public enum PlayMode { Hike, Glider }

        public string startPoi = "saint_aile";
        /// <summary>Dossier de la région (StreamingAssets/Regions/&lt;dossier&gt;) : la Vallée du Mickair, seule région du jeu.</summary>
        public const string RegionDirName = "vallee_mickair";
        /// <summary>Décor de collision de la région (WorldLayout), relu par la marche et le vol.</summary>
        public IObstacles Obstacles => _obstacles;
        /// <summary>Forêt procédurale de la région (ForestField), même source que les collisions des arbres.</summary>
        public ForestField Forest { get; private set; }
        IObstacles _obstacles;

        /// <summary>Instance en cours (null tant que la scène n'est pas initialisée).</summary>
        public static ValleyBootstrap Instance { get; private set; }

        public RegionData Region { get; private set; }
        public TrailNetwork Trails { get; private set; }
        public Walker Walker { get; private set; }
        public SimClock Clock { get; private set; }
        public WorldLayout Layout { get; private set; }
        /// <summary>Météo du jour (préréglage « journée de cross », comme le jeu Godot par défaut).</summary>
        public Weather Weather { get; private set; }
        /// <summary>Parapente simulé (voile + pilote). Existe dès le début, voile rangée dans le sac.</summary>
        public Paraglider Parapente { get; private set; }
        /// <summary>Caméra de jeu.</summary>
        public Camera Cam { get; private set; }
        /// <summary>Voile et pilote en vol (null à pied ou quand la voile est rangée).</summary>
        public ParagliderView Wing => _wing;
        public PlayMode CurrentMode { get; private set; } = PlayMode.Hike;
        /// <summary>Position du joueur pour la carte et la mini-carte : le pilote sous la voile en mode parapente (au sol comme en
        /// vol : le marcheur ne suit pas la voile), sinon le marcheur. G1 : la carte ne s'actualisait pas en vol.</summary>
        public SN.Vector3 PlayerPosition => CurrentMode == PlayMode.Glider && Parapente != null ? Parapente.PilotWorldPosition() : Walker.Position;
        /// <summary>Cap du joueur (rad, 0 = nord) : voile en mode parapente, sinon marcheur.</summary>
        public float PlayerHeading => CurrentMode == PlayMode.Glider && Parapente != null ? Parapente.HeadingDeg * Mathf.Deg2Rad : Walker.Heading;
        /// <summary>Interface de jeu (menus, HUD, carte, GPS). Null avant EnsureInit.</summary>
        public PlayHud Hud => _hud;
        /// <summary>Vrai dès que le joueur a choisi un point de départ (« Reprendre » devient possible).</summary>
        public bool Started { get; private set; }
        /// <summary>Hike &amp; Fly (HikeFlyGame) : objets, PNJ, sac, navette, téléphérique. Null tant qu'il n'est pas installé.</summary>
        public IHikeExtension Extension { get; set; }
        /// <summary>Anémomètre possédé (fiche de site : vent au sol lu au capteur, sinon « manche à air »). Fourni par HikeFlyGame.</summary>
        public System.Func<bool> AnemometerOwned { get; set; }
        /// <summary>Chantier 5 (P1) : le joueur porte la carte des thermiques (équipement « thermal_map »).</summary>
        public System.Func<bool> ThermalMapOwned { get; set; }
        /// <summary>Colonnes actives pour la carte, le GPS et la mini-carte : lecture de ThermalField à l'instant courant ; null sans
        /// l'équipement ou sans météo.</summary>
        public System.Collections.Generic.IList<ChMickair.Sim.ThermalMark> ThermalMarksForMap()
            => Weather != null && ThermalMapOwned != null && ThermalMapOwned() ? ChMickair.Sim.ThermalMarks.Strongest(ChMickair.Sim.ThermalMarks.Active(Weather.Thermals), ChMickair.Sim.ThermalMarks.MapMax) : null;
        /// <summary>V34 : pourquoi il y a (ou non) des thermiques autour du joueur maintenant (matin, trop faibles, aucun à moins de 3 km).</summary>
        public ChMickair.Sim.ThermalAvail ThermalAvailabilityNow()
        {
            var p = PlayerPosition;
            return ChMickair.Sim.ThermalAvailability.Of(Weather, new SN.Vector3(p.X, p.Y, p.Z));
        }
        /// <summary>Sauvegarde manuelle (v22, menu Échap et Réglages) : Hike &amp; Fly écrit la progression et la position ; renvoie vrai si écrite.</summary>
        public System.Func<bool> SaveGame { get; set; }
        /// <summary>Code secret saisi dans Réglages (v23) : fourni par HikeFlyGame (« bicicleta » débloque le vélo).</summary>
        public System.Func<string, ChMickair.Sim.SecretCodeResult> EnterSecretCode { get; set; }
        /// <summary>v30 : personnage spécial (carte « Personnages spéciaux ») : fourni par HikeFlyGame. Renvoie la réplique
        /// (clé de texte) pour un moment du vol, ou null si le pilote normal est choisi (aucun message).</summary>
        public System.Func<string, string> SpecialLine { get; set; }
        /// <summary>v30 : choix du personnage spécial (vrai) ou du pilote normal (faux) depuis le menu : fourni par HikeFlyGame.</summary>
        public System.Action<bool> SetSpecialCharacter { get; set; }
        /// <summary>Repères supplémentaires de la carte et du GPS (fournisseur, relu à chaque image).</summary>
        public System.Func<System.Collections.Generic.IList<MapMarker>> MapMarkers { get; set; }
        /// <summary>Personnages, hameaux, téléphérique et navette (simulation, créés par EnsureInit).</summary>
        public Npcs Npcs { get; private set; }
        public Hamlets Hamlets { get; private set; }
        public CableCar Cable { get; private set; }
        /// <summary>Toutes les remontées (v33) : le téléphérique (Cable, ligne 0) et les deux télésièges.</summary>
        public LiftNetwork Lifts { get; private set; }
        /// <summary>Vrai pendant une remontée (cabine ou siège en mouvement, à bord) : le panneau de trajet la traite comme un véhicule.</summary>
        public bool InLift => Lifts != null && Lifts.Riding;
        public Shuttle Shuttle { get; private set; }
        /// <summary>Repère posé sur la carte (v12) : un seul.</summary>
        public ChMickair.Sim.Waypoint Target { get; } = new ChMickair.Sim.Waypoint();
        /// <summary>Récompenses de vol : distance, thermiques, atterrissage de précision.</summary>
        public RegionRewards Rewards { get; private set; }
        /// <summary>Missions et école (jalon 6) : une tâche de vol à la fois, lancée depuis l'onglet « Missions ».</summary>
        public MissionController Missions { get; private set; }
        /// <summary>Commande « Lancer le secours » : R (ou Select + A) tenu 1 s (v19).</summary>
        readonly HoldKey _rescueKey = new HoldKey();
        bool _rescueHoldShown;
        /// <summary>Compétitions contre IA (jalon 6) : section « Compétitions » de l'onglet « Missions ».</summary>
        public CompetitionController Competitions { get; private set; }
        /// <summary>Multijoueur (chantier 3) : lobby, manches en ligne sur le relais factice, pilotes fantômes. Fusion se branche derrière.</summary>
        public ChMickair.Game.Net.OnlineController Online { get; private set; }
        /// <summary>Dernière commande de vol lue au clavier ou à la manette : la manche en ligne l'envoie aux autres pilotes (15 Hz).</summary>
        public FlightInput LastFlightInput { get; private set; }
        bool _weatherAdopted;   // la météo est celle d'une manche en ligne (avancée par la manche, pas par OnTick)

        const float TakeoffRadius = 80f;      // m, comme game.gd (_start_launch)
        /// <summary>Rayon (m) de découverte d'un lieu secret : la carte le révèle et le toast « atteint » s'affiche à ce même rayon (v17).</summary>
        public const float SecretRadiusM = 80f;
        const float BackOffset = 12f;         // m, on se pose derrière le décollage (game.gd, _teleport_to)
        const float HikeCamDist = 4.5f, GliderCamDist = 14f;
        const float LookPitchDefault = -12f;
        const float RecentreDelay = 1f, RecentreTau = 0.6f;   // s sans souris, puis lissage du retour derrière le marcheur
        const float AnchorChestHeight = 0.2f;   // m au-dessus du point d'étalage (cible de la caméra au sol)
        const float AnchorCamDist = 15f, AnchorCamHeight = 7f;   // m : poursuite pendant l'étalage et le pliage (voile autour du pilote, ±5 m)

        /// <summary>Vues possibles (touche V), dans l'ordre du cycle ; valeur mémorisée par mode (GameSettings.ViewMode).</summary>
        public enum ViewMode { First = 0, Chase = 1, Orbit = 2 }

        const float ChaseHikeDist = 4.5f, ChaseHikeHeight = 1.2f, ChaseHikeStiffness = 10f;
        /// <summary>v29 : caméra extérieure qui suit le minibus ou la cabine (distance et hauteur, m).</summary>
        const float VehicleCamDist = 11f, VehicleCamHeight = 4f;
        const float ChaseGliderDist = 17f, ChaseGliderHeight = 5f, ChaseGliderStiffness = 3f;
        /// <summary>Poursuite sous secours : un peu plus proche et plus basse que sous voile (la coupole ne fait que 7 m).</summary>
        const float ChaseRescueDist = 14f, ChaseRescueHeight = 3.5f;
        const float FreeLaunchEvery = 0.25f;   // s entre deux relevés du terrain pour l'invite de décollage libre

        bool _inited;
        bool _chaseReady;
        float _chaseYaw;
        float _camClear = 1f;   // part de la distance de caméra gardée (1 = pleine distance), lissée
        /// <summary>3e personne (v20) : distance minimale de la caméra au regard (m), corps du randonneur masqué sous
        /// BodyHideDistM, lissage symétrique du rapprochement et du retour (plus de pompage).</summary>
        const float OrbitMinDistM = 1.2f, BodyHideDistM = 1f, ClearTauS = 0.35f;
        float _camDistNow = 99f;   // distance réelle de la caméra d'orbite (m), mise à jour par Orbit
        float _mouseIdle;       // s depuis le dernier mouvement de souris (3e personne à pied)
        Vector3 _chaseTarget;
        LaunchVerdict _freeVerdict = LaunchVerdict.TooFlat;
        readonly FoehnGate _foehnGate = new FoehnGate();
        float _freeHeading, _freeTimer;
        SN.Vector3 _windAvg, _windOrigin;
        bool _windReady;
        /// <summary>Ancrage de la voile au sol pendant l'étalage et le pliage (repère Unity) : pilote au sol et cap.</summary>
        Vector3 _anchorPos;
        float _anchorYaw;
        const float PilotHipHeight = 0.95f;   // m : hauteur du repère pilote au-dessus du point d'étalage (PrepareLaunch)
        HikerView _hiker;
        ParagliderView _wing;
        FirstPersonView _fp;
        PlayHud _hud;
        /// <summary>Menu « Au sol » (v14) : remettre, se relever, ranger, repartir après un posé raté ou un crash.</summary>
        GroundActions _ground;
        /// <summary>Haut (W) après le posé ou le crash : délai et tenue avant de relever ou relancer (v27, Sim GetUpGate).</summary>
        readonly ChMickair.Sim.GetUpGate _getUp = new ChMickair.Sim.GetUpGate();

        /// <summary>Menu « Au sol » ouvert : le guide des étapes (PlayHud) se masque, un seul panneau à l'écran.</summary>
        public bool GroundMenuOpen => _ground != null && _ground.IsOpen;
        /// <summary>Une modale du sol est à l'écran (bilan de vol ou menu « Au sol ») : la liste d'étapes « Voile à remettre » se masque.</summary>
        public bool GroundModalUp => GroundMenuOpen || (Rewards != null && Rewards.BilanShown);
        FlightControls _flight = new FlightControls();
        SN.Vector3 _prevPos;
        float _yaw, _pitch = LookPitchDefault, _dist = HikeCamDist;
        float _gYaw, _gPitch = LookPitchDefault, _gDist = GliderCamDist;
        // v30 : répliques du personnage spécial (durée de montée pour « en thermique », une fois par vol).
        float _specialClimbT;
        bool _specialThermalSaid;

        /// <summary>v30 : affiche une réplique du personnage spécial (rien si le pilote normal est choisi).</summary>
        void SpecialMessage(string key)
        {
            string text = SpecialLine != null ? SpecialLine(key) : null;
            if (!string.IsNullOrEmpty(text) && _hud != null) _hud.Message(text, 6f);
        }
        // v26 : décalages de la caméra de poursuite (à pied, à vélo, en vol), réglés par le joueur : souris (clic droit ou
        // curseur libre), molette (zoom), stick droit à la manette ; F (manette : Select + stick droit) recentre.
        float _camYawOff, _camPitchOff, _camZoom = 1f;
        const float CamPitchOffMin = -40f, CamPitchOffMax = 50f, CamZoomMin = 0.4f, CamZoomMax = 2.5f;
        /// <summary>v33-3 : zoom de la vue orbitale par cran de molette (facteur exp(−0,1) ≈ −10 %).</summary>
        const float OrbitZoomPerNotch = 0.1f;
        float _treeTimer;
        float _blockToastCooldown;
        WalkBlock _lastBlock = WalkBlock.None;
        Paraglider.State _lastState = Paraglider.State.Inflating;
        /// <summary>Un vol est en cours (il a volé depuis le dernier posé compté) : son posé le compte une fois (v18).</summary>
        bool _flightOpen;
        string _wxKey;
        bool _weatherForced;   // météo imposée par une mission ou une leçon (relâchée à la fin)
        WaypointBeacon _beacon;

        void Awake()
        {
            EnsureInit();
            // Écran titre (v20) : la Vallée s'ouvre sans menu. « Continuer » reprend la position enregistrée ; le premier
            // lancement ouvre l'accueil (onglet « Aller à… », v18 lot A) ; un lancement direct n'ouvre rien.
            if (Application.isPlaying)
            {
                var intent = StartIntent.Take();
                if (intent == StartIntent.Kind.Continue) ResumeSaved();
                else if (PlayerInventory.FirstLaunch) _hud.OpenStartMenu();
            }
            // Vallée prête : l'écran de chargement (scène « Chargement ») se dissipe en fondu (v19).
            LoadingVeil.Hide();
        }

        void OnDestroy()
        {
            // Retour au titre depuis une salle en ligne : on la quitte, sinon l'inventaire partagé restait gelé (plus aucune sauvegarde).
            Online?.Leave();
            // Abonnements statiques : une scène déchargée ne doit plus recevoir de réglages ni de langue.
            GameSettings.Changed -= ApplySettings;
            _hud?.Dispose();
            _beacon?.Destroy();
            _thermViz?.Dispose();
            _thermBirds?.Dispose();
            if (Instance == this) Instance = null;
        }

        /// <summary>Banc d'essai (build, JeuBench) : Update ne fait pas avancer le jeu ; le banc appelle Frame lui-même.</summary>
        public bool Scripted;

        void Update()
        {
            // Qualité auto (v19), file des vignettes de la boutique (une par image).
            GameSettings.TickAutoQuality(Time.unscaledDeltaTime);
            UpdateTerrainShadows();
            if (!Scripted) Frame(Time.unscaledDeltaTime, PlayInputReader.Read());
        }

        /// <summary>Crée la simulation et les objets (idempotent). Appelé par Awake et par les captures.</summary>
        public void EnsureInit()
        {
            if (_inited) return;
            _inited = true;
            Instance = this;
            GameSettings.ApplyWindowIfChosen();   // fenêtre ou plein écran, seulement si le joueur les a choisis (v20)
            // Musique d'accompagnement (v25) : désactivée par défaut, réglée dans Réglages.
            if (GetComponent<ChMickair.Game.Audio.InGameMusic>() == null) gameObject.AddComponent<ChMickair.Game.Audio.InGameMusic>();

            Region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions", RegionDirName));
            Trails = new TrailNetwork(Region);
            var npcs = new Npcs(Region);
            var hamlets = new Hamlets(Region, npcs);
            ChMickair.Game.Glider.GliderMaterials.PrewarmFirstPerson();   // matières de la vue pilote, calculées à côté pendant le chargement
            var cable = new CableCar(Region);
            // v33 : deux télésièges (Venturi, Cumulus), pilotés avec le téléphérique par LiftNetwork.
            var chairs = new List<CableCar>();
            foreach (var spec in ChairliftCatalog.All()) chairs.Add(new CableCar(Region, spec));
            var shuttle = new Shuttle(Region, Trails, hamlets);
            Layout = new WorldLayout(Region, Trails, npcs, hamlets, cable, shuttle, chairs);
            Npcs = npcs;
            Hamlets = hamlets;
            Trails.AddHamlets(hamlets, Layout.FountainItems);   // v28 : les hameaux sont routables (« Suivre le sentier », carte)
            Cable = cable;
            var lines = new List<CableCar> { cable };
            lines.AddRange(chairs);
            Lifts = new LiftNetwork(lines);
            Shuttle = shuttle;
            _obstacles = Layout.Obstacles;
            Forest = Layout.Forest;

            // On ne traverse rien ; les quais des gares (ou les rampes et plateformes) se montent par leur rampe.
            Walker = new Walker(Region, Trails) { Obstacles = _obstacles, DeckLevel = Lifts.DeckLevel };
            var start = Region.Poi(startPoi) ?? Region.Pois[0];
            Walker.Teleport(new SN.Vector2(start.X, start.Z));
            _prevPos = Walker.Position;

            GameSettings.Load();
            Weather = ChMickair.Sim.Weather.FromSettings(Region, GameSettings.WeatherIndex, GameSettings.WeatherHour,
                                                         GameSettings.WeatherDynamic, GameSettings.WeatherSeed, GameSettings.AccessibleFlight);
            ApplyClock(Weather);
            RestoreClock(Weather);
            _wxKey = WxKey();
            Clock = new SimClock();
            Clock.Ticked += OnTick;

            // Voile équipée (boutique, PlayerInventory.Shared) ; à défaut, la Bios de départ.
            var gear = PlayerInventory.Shared;
            Parapente = MakeGlider(ShopCatalog.SimulatedWing(gear), gear);
            // Les suspentes ne sont construites que par PrepareLaunch (sinon Step lit des lignes nulles) :
            // on l'appelle une fois, puis la voile est remise dans le sac.
            WingBackInBag();   // la voile est dans le sac au départ

            _hiker = HikerView.Create();
            GearLook.Apply(gear);   // veste, gants, casque (pilote et randonneur)
            SetupCamera();
            Missions = new MissionController(this);   // avant le menu : son onglet « Missions » en a besoin
            Competitions = new CompetitionController(this);
            Online = new ChMickair.Game.Net.OnlineController(this);
            _hud = new PlayHud(this, Cam);
            RecetteOverlay.Create(this);   // recette en jeu : invisible tant qu'on ne presse pas Ctrl+Maj+R
            _ground = new GroundActions(DoGroundAction);
            // Pièces et récompenses de vol (distance, thermiques, atterrissage de précision) ; les pièces à pied sont au Hike & Fly.
            Rewards = new RegionRewards(this);
            // Premier lancement (aucune sauvegarde) : accueil qui invite à voir le moniteur, à l'école (repère posé).
            // Accueil : 20 s (v18, lot A) ; au premier lancement, il invite à voir Julien à l'école.
            if (PlayerInventory.FirstLaunch) _hud.Message(PlayTexts.Get("SCH_WELCOME"), 20f, MessageKind.Welcome);
            else _hud.Message(PlayTexts.Get("TOAST_WELCOME"), 6f, MessageKind.Welcome);
            GameSettings.Changed += ApplySettings;
            ApplySettings();
        }

        static string WxKey() => GameSettings.WeatherIndex + "|" + GameSettings.WeatherHour +
                                 "|" + GameSettings.WeatherSeed + "|" + GameSettings.AccessibleFlight;

        /// <summary>Vitesse du temps (réglage, v29) appliquée à la météo libre : figée (0), réelle (×1), ×10, ×30, ×60.
        /// Une météo imposée (mission, leçon, compétition) garde son heure figée : elle n'est pas touchée.</summary>
        void ApplyClock(ChMickair.Sim.Weather w)
        {
            if (w == null || _weatherForced) return;
            w.DaySpeed = GameSettings.ClockMult;
            w.Dynamic = GameSettings.WeatherDynamic;
        }

        /// <summary>Reprise de l'heure sauvegardée (v29) : l'heure du jour continue d'où elle était, sauf si le joueur a choisi
        /// une heure de départ dans les réglages (alors elle s'applique).</summary>
        void RestoreClock(ChMickair.Sim.Weather w)
        {
            if (w == null || _weatherForced || GameSettings.WeatherHour > 0f) return;
            if (ChMickair.Sim.WorldClock.TryRead(PlayerInventory.Shared.Flags, out float hour)) w.SetClockHour(hour);
        }

        /// <summary>Applique les réglages joueur à la simulation et au rendu (vitesse de marche, fatigue,
        /// incidents, volume du vario, préréglage graphique) ; la météo est reconstruite quand son réglage change.</summary>
        void ApplySettings()
        {
            if (Walker != null)
            {
                Walker.SpeedMult = GameSettings.WalkSpeedMult;
                Walker.FatigueEnabled = GameSettings.Fatigue;
            }
            if (Parapente != null) Parapente.IncidentsEnabled = GameSettings.Incidents;
            ApplyGraphics();
            string key = WxKey();
            if (Region != null && !_weatherForced && key != _wxKey)
            {
                _wxKey = key;
                Weather = ChMickair.Sim.Weather.FromSettings(Region, GameSettings.WeatherIndex, GameSettings.WeatherHour,
                                                             GameSettings.WeatherDynamic, GameSettings.WeatherSeed, GameSettings.AccessibleFlight);
                ApplyClock(Weather);
                RestoreClock(Weather);
                if (Parapente != null) Parapente.Atmosphere = Weather;
            }
            ApplyClock(Weather);   // vitesse du temps : change tout de suite, sans reconstruire la météo
        }

        /// <summary>Préréglage graphique (v20) : pipeline URP (échelle, ombres, MSAA), un seul anticrénelage (SMAA de la caméra
        /// en Bas à Haut, MSAA en Ultra), forêt (distances, ombres des arbres proches), ombres des terrains lointains, VSync et
        /// limite d'images. Le ciel (nuages, bloom) se règle lui-même (SkySystem). Appelée au lancement et à chaque changement.</summary>
        void ApplyGraphics()
        {
            GameSettings.ApplyPipeline();
            GameSettings.ApplyDisplay();
            var g = GameSettings.Gfx;
            if (Cam != null)
            {
                var data = Cam.GetComponent<UniversalAdditionalCameraData>();
                if (data != null)
                    data.antialiasing = g.Smaa ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            }
            // Ombres des terrains : recalculées tout de suite (la forêt se règle elle-même : ForestStreamer).
            _terrainTimer = 0f;
            UpdateTerrainShadows();
        }

        Terrain[] _terrains;
        float _terrainTimer;

        /// <summary>Ombres des terrains (v20) : seuls les terrains à portée des ombres (distance du préréglage + 200 m) en projettent ;
        /// les tuiles lointaines ne sont plus redessinées dans les cascades. Recalculé toutes les 0,5 s.</summary>
        /// <summary>Banc (v19 approché, JeuBench) : tous les terrains projettent des ombres, sans limite de distance.</summary>
        public static bool BenchAllTerrainShadows;

        void UpdateTerrainShadows()
        {
            if (Cam == null) return;
            _terrainTimer -= Time.unscaledDeltaTime;
            if (_terrainTimer > 0f) return;
            _terrainTimer = 0.5f;
            if (_terrains == null) _terrains = FindObjectsByType<Terrain>(FindObjectsInactive.Exclude);
            float range = BenchAllTerrainShadows ? float.MaxValue : GameSettings.Gfx.ShadowDistance + 200f;
            Vector3 p = Cam.transform.position;
            foreach (var t in _terrains)
            {
                if (t == null) continue;
                Vector3 o = t.transform.position;
                Vector3 size = t.terrainData.size;
                float dx = p.x < o.x ? o.x - p.x : p.x > o.x + size.x ? p.x - (o.x + size.x) : 0f;
                float dz = p.z < o.z ? o.z - p.z : p.z > o.z + size.z ? p.z - (o.z + size.z) : 0f;
                var mode = dx * dx + dz * dz <= range * range ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (t.shadowCastingMode != mode) t.shadowCastingMode = mode;
            }
        }

        void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60000f;
            cam.fieldOfView = FirstPersonView.WalkFovDeg;
            // Sans AudioListener, Unity n'émet aucun son : la caméra créée ici doit en porter un (GameAudio).
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            // Les nuages se bornent à la profondeur de la scène : il faut la texture de profondeur.
            data.requiresDepthTexture = true;
            // L'anticrénelage (SMAA ou aucun, selon le préréglage) est réglé par ApplyGraphics.
            _fp = cam.gameObject.AddComponent<FirstPersonView>();
            VisorEdge.Attach(_fp);   // bord du casque ou des lunettes (lot 4)
            // Éblouissement du soleil (lunettes de soleil) : règle le volume du ciel selon le regard.
            var glare = cam.gameObject.AddComponent<ChMickair.Game.Sky.SunGlareEffect>();
            glare.WeatherSource = () => Weather;
            _fp.enabled = false;
            Cam = cam;
        }

        // ------------------------------------------------------------------
        // Boucle (une image)
        // ------------------------------------------------------------------

        /// <summary>Avance le jeu d'une image : entrées, horloge de simulation, visuels, interface.
        /// Appelée par Update en jeu ; les captures d'éditeur l'appellent avec des entrées scriptées.</summary>
        /// <summary>Récompenses de temps (v26) : le temps de marche (en mouvement), de vélo (monté, en mouvement) et de vol
        /// (voile en vol) est compté pendant le jeu actif ; pas dans les menus, les fenêtres, ni pendant un trajet (navette,
        /// téléphérique). Chaque bloc de 5 min complété verse ses pièces (TimeRewards, plafonné par heure) et un toast discret.</summary>
        void CountRewards(float dt, bool menu)
        {
            if (menu || Walker == null) return;
            if (Extension != null && (Extension.Modal || Extension.Travelling || Extension.InMagicBus)) return;   // v30 : au volant, pas de marche
            RewardActivity activity;
            if (CurrentMode == PlayMode.Glider)
            {
                if (Parapente == null || !TaskRules.Flying(Parapente)) return;
                activity = RewardActivity.Fly;
            }
            else if (CurrentMode == PlayMode.Hike)
            {
                // v27 : « Aller à… » suivi par le jeu (sans entrée du joueur) n'est pas de la marche ni du vélo.
                if (Walker.IsFollowing) return;
                if (Walker.Speed < 0.3f) return;   // immobile : pas de temps compté
                // v27 : vélo poussé à pied : ni marche ni vélo (le vélo ne compte que roulé).
                if (Walker.Riding && Walker.Pushing) return;
                activity = Walker.Riding ? RewardActivity.Bike : RewardActivity.Walk;
            }
            else return;
            var inv = PlayerInventory.Shared;
            if (_rewards == null || !ReferenceEquals(_rewardFlags, inv.Flags))
            {
                _rewards = new TimeRewards(inv.Flags);
                _rewardFlags = inv.Flags;
            }
            // v27 : borné comme le pas de simulation : une image figée ne rapporte pas des minutes d'un coup.
            var pay = _rewards.Tick(activity, TimeRewardRules.ClampTickS(dt));
            _rewardSaveS += dt;
            if (pay.Coins > 0)
            {
                inv.Add("coin", pay.Coins);
                PlayerInventory.Save();
                _rewardSaveS = 0f;
                string key = activity == RewardActivity.Walk ? "REWARD_WALK" : activity == RewardActivity.Bike ? "REWARD_BIKE" : "REWARD_FLY";
                _hud.Message(Loc.F(key, ChMickair.Sim.TextFormat.Coins(pay.Coins, Loc.Get), TimeRewardRules.Minutes(pay.Blocks)), 3.5f, MessageKind.Toast);
            }
            else if (activity != RewardActivity.Walk && _rewardSaveS >= RewardSaveEveryS)
            {
                // v27 : en vol et à vélo, le temps compté est enregistré toutes les 25 s (la marche l'est déjà, HikeFlyGame).
                _rewardSaveS = 0f;
                PlayerInventory.Save();
            }
            if (pay.CapReached) _hud.Message(Loc.Get("REWARD_TIME_CAP"), 4f, MessageKind.Toast);
        }

        TimeRewards _rewards;
        /// <summary>Temps écoulé depuis la dernière sauvegarde des récompenses de temps (s) ; intervalle de sauvegarde (v27).</summary>
        float _rewardSaveS;
        const float RewardSaveEveryS = 25f;
        Dictionary<string, object> _rewardFlags;

        /// <summary>Écran de chargement avant une épreuve (v26, défi ou compétition) : l'écran (nom de l'épreuve, barre, astuce)
        /// s'affiche, le préchargement se fait par étapes (une par image : sons, pilotes IA et voiles, balises), puis l'épreuve
        /// démarre et l'écran se dissipe. Au moins 1,5 s, pour lire l'astuce. Une seule à la fois.</summary>
        public void LoadEpreuve(string caption, System.Action preload, System.Action start)
        {
            LoadEpreuve(caption, null, null, new List<KeyValuePair<string, System.Action>>
            {
                new KeyValuePair<string, System.Action>("", preload ?? (() => { })),
            }, start);
        }

        /// <summary>Écran de chargement d'une compétition (v29) : nom de l'épreuve (`title`), ligne du site, conseil (`tip`, ou
        /// celui de la vallée si null), et étapes de préchargement avec leur libellé : la barre suit le travail réel.</summary>
        public void LoadEpreuve(string title, string site, string tip, IList<KeyValuePair<string, System.Action>> steps, System.Action start)
        {
            if (_epreuveLoading || start == null) return;
            _epreuveLoading = true;
            StartCoroutine(EpreuveRoutine(title, site, tip, steps, start));
        }

        bool _epreuveLoading;
        const float EpreuveMinShowS = 1.5f;

        System.Collections.IEnumerator EpreuveRoutine(string title, string site, string tip, IList<KeyValuePair<string, System.Action>> preload,
                                                      System.Action start)
        {
            LoadingVeil.Show(title, site, tip);
            // v27 : try/finally : même si une étape lève une exception, le chargement se libère et l'écran se retire.
            try
            {
                yield return null;   // l'écran est à l'image avant le travail
                // v29 : le son d'abord, puis chaque étape (libellé affiché, travail, barre). Le travail reste par étapes (une par image).
                var steps = new List<KeyValuePair<string, System.Action>>(preload.Count + 1)
                {
                    new KeyValuePair<string, System.Action>(Loc.Get("LOAD_STEP_SOUND"), ChMickair.Game.Audio.GameAudio.WarmUi),
                };
                steps.AddRange(preload);
                for (int i = 0; i < steps.Count; i++)
                {
                    LoadingVeil.SetStatus(steps[i].Key);
                    yield return null;   // le libellé de l'étape est à l'écran avant son travail
                    steps[i].Value?.Invoke();
                    LoadingVeil.SetProgress(0.9f * (i + 1) / steps.Count);
                    yield return null;
                }
                float t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < EpreuveMinShowS)
                {
                    LoadingVeil.SetProgress(0.9f + 0.1f * (Time.unscaledTime - t0) / EpreuveMinShowS);
                    yield return null;
                }
                start();
                // v27 : une image après le départ (téléportation) pour que la forêt et les vues se mettent en place sous l'écran.
                yield return null;
            }
            finally
            {
                _epreuveLoading = false;
                LoadingVeil.Hide();
            }
        }

        /// <summary>Vitesse du regard au stick droit et au clavier (px/s, avant le 0,15 °/px), v33 : la sensibilité du stick
        /// (Réglages) s'applique à eux, la souris garde la sienne.</summary>
        public const float StickLookPxPerS = 720f;

        /// <summary>Regard de l'image, en pixels de souris : souris × sensibilité souris, plus stick droit et clavier × sensibilité
        /// du stick (v33). Le pas de temps est borné comme avant (images trop longues ignorées).</summary>
        public static Vector2 ComputeLook(PlayInput input, float dt, float mouseSens)
        {
            float padPx = StickLookPxPerS * Mathf.Min(dt, 0.1f) * GameSettings.StickLookSensitivity;
            return input.MouseDelta * mouseSens + input.LookRate * padPx;
        }

        public void Frame(float dt, PlayInput input)
        {
            EnsureInit();
            // Vignettes de la boutique en file (v20) : rendues ici, donc aussi pendant les captures (sans Update).
            GearThumbs.Pump();
            // Hike & Fly : fenêtres (dialogue, sac, navette) et touches de la marche. L'extension peut
            // consommer une touche (ex. Échap ferme la fenêtre ouverte, E parle à un personnage).
            if (CurrentMode == PlayMode.Hike && Extension != null) Extension.HikeFrame(dt, ref input);
            // En vol au sol (v24) : la fenêtre du moniteur, ouverte après une leçon, reçoit Échap et garde le focus.
            else if (Extension != null && Extension.Modal) Extension.WindowFrame(ref input);
            // V33-ECOLE-FLUX : Échap / B pendant que le bandeau de résultat est à l'écran (sans menu ni fenêtre) le renvoient ;
            // la fenêtre Recommencer / Quitter d'un échec s'ouvre alors tout de suite. Le menu s'ouvre à l'appui suivant.
            if ((input.MenuPressed || input.MenuCancelPressed) && !_hud.MenuOpen && !_ground.IsOpen && !(Extension != null && Extension.Modal)
                && ((Missions != null && Missions.DismissBanner()) || Rewards.DismissBilan() || _hud.DismissAdvice()))   // V33-RETRY-POSE : puis le conseil
            {
                input.MenuPressed = false;
                input.MenuCancelPressed = false;
            }
            // Échap ferme d'abord le menu « Au sol » ouvert, sinon ouvre ou ferme le menu.
            if (input.MenuPressed && _ground.IsOpen) _ground.Close();
            else if (input.MenuPressed) _hud.ToggleMenu();
            else if (input.MenuCancelPressed && _hud.MenuOpen) _hud.BackPressed();   // B (manette) : revient d'un cran, ferme au premier niveau
            bool menu = _hud.MenuOpen || _ground.IsOpen || (Extension != null && Extension.Modal) || (Online != null && Online.ResultsVisible) || RecetteOverlay.IsOpen;
            Rewards.Frame(menu);   // chantier 11 : Entrée ferme le bilan de vol
            // En ligne, le temps ne s'arrête pas quand un menu s'ouvre pendant la manche (les autres pilotes volent).
            Clock.Paused = menu && !(Online != null && Online.RoundRunning);
            UpdateMusicTrack(dt, menu);   // chantier 6 (d) : piste d'ambiance selon l'état (menu, vol, vitesse, compétition)
            // Curseur verrouillé et masqué en jeu (le regard suit la souris sans clic) ; libre dans les menus et fenêtres.
            SetCursorLock(!menu);
            if (!menu)
            {
                if (input.ViewPressed) CycleView();
                // v32 : appareil photo (O) : la caméra donne le cadrage des défis photo (à pied comme en vol).
                if (input.PhotoPressed && Extension != null && Cam != null) Extension.PhotoPressed(Cam.transform.position, Cam.transform.forward);
                bool fpBusy = CurrentMode == PlayMode.Glider && _fp.enabled;   // la 1re personne lit la souris elle-même
                float sens = GameSettings.LookSensitivity;
                if (input.RecentrePressed) RecentreCamera();
                bool chaseView = View == ViewMode.Chase || InVehicle();   // poursuite : les mouvements tournent autour du pilote (décalages) ; v29 : et autour du véhicule
                // v33 : regard en pixels = souris (sensibilité souris) + stick droit et clavier (sensibilité du stick, Réglages).
                Vector2 look = ComputeLook(input, dt, sens);
                if (input.Look && !fpBusy && chaseView)
                {
                    _camYawOff += look.x * 0.15f;
                    _camPitchOff = Mathf.Clamp(_camPitchOff - look.y * 0.15f, CamPitchOffMin, CamPitchOffMax);
                }
                else if (input.Look && !fpBusy)
                {
                    if (CurrentMode == PlayMode.Hike)
                    {
                        _yaw += look.x * 0.15f;
                        _pitch = Mathf.Clamp(_pitch - look.y * 0.15f, -80f, 70f);
                    }
                    else
                    {
                        _gYaw += look.x * 0.15f;
                        _gPitch = Mathf.Clamp(_gPitch - look.y * 0.15f, -80f, 70f);
                    }
                }
                _mouseIdle = look.sqrMagnitude > 0.25f ? 0f : _mouseIdle + dt;
                // v33 : la molette, en vol, règle le dosage clavier (frein S par paliers ; Alt : accélérateur) ; Ctrl + molette
                // ou la marche zooment comme avant.
                if (input.Scroll != 0f && CurrentMode == PlayMode.Glider && !input.CtrlHeld)
                {
                    int notches = input.Scroll > 0f ? 1 : -1;
                    if (input.AltHeld)
                    {
                        int pct = KeyDosage.Step(GameSettings.SpeedbarCapPct, notches);
                        GameSettings.SetSpeedbarCapPct(pct);
                        _hud.Message(Loc.F("V33K_SPEEDBAR_CAP", pct), 1.6f);
                    }
                    else
                    {
                        int pct = KeyDosage.Step(GameSettings.BrakeCapPct, notches);
                        GameSettings.SetBrakeCapPct(pct);
                        _hud.Message(Loc.F("V33K_BRAKE_CAP", pct), 1.6f);
                    }
                }
                else if (input.Scroll != 0f)
                {
                    if (chaseView) _camZoom = Mathf.Clamp(_camZoom * Mathf.Exp(-input.Scroll * 0.05f), CamZoomMin, CamZoomMax);
                    // v33-3 : l'Input System donne ±1 par cran de molette (et non ±120) : −0,01 m par cran ne se voyait pas.
                    // Zoom proportionnel, ~10 % par cran, comme la poursuite (qui fait 5 % sur une distance plus courte).
                    else if (CurrentMode == PlayMode.Hike) _dist = Mathf.Clamp(_dist * Mathf.Exp(-input.Scroll * OrbitZoomPerNotch), 2f, 60f);
                    else _gDist = Mathf.Clamp(_gDist * Mathf.Exp(-input.Scroll * OrbitZoomPerNotch), 4f, 80f);
                }
            }

            // École (v25.5) : L (manette : clic du stick gauche) recommence la leçon en cours, au point de départ de la leçon. Refusé
            // pendant un menu ou une fenêtre ; sans leçon en cours, rien.
            // V33-ECOLE-FLUX : aussi un défi raté, ou un essai fini dont la voile a été pliée (Missions.CanRetryNow).
            // V33-RETRY-3 : le menu « Au sol » (ouvert seul après un crash dont la voile est à redresser) ne retient plus L : il
            // mettait l'horloge en pause (relevé figé) et avalait la touche ; la remise en place (PutAt) le ferme.
            bool retryBlocked = _hud.MenuOpen || (Extension != null && Extension.Modal);
            if (input.RestartLessonPressed && !retryBlocked && Missions != null && Missions.CanRetryNow) Missions.RestartLesson();
            Walker.InputDir = SN.Vector2.Zero;
            Walker.InputRun = false;
            if (!menu && CurrentMode == PlayMode.Hike)
            {
                RecentreBehindWalker(dt);
                // Entrées relatives à la caméra : avant = direction du regard (plan horizontal).
                var rot = Quaternion.Euler(0f, _yaw, 0f);
                var dir = rot * Vector3.forward * input.Move.y + rot * Vector3.right * input.Move.x;
                if (dir.sqrMagnitude > 1f) dir.Normalize();
                Walker.InputDir = new SN.Vector2(dir.x, -dir.z);   // Unity → sim (miroir z)
                Walker.InputRun = input.Run;
                if (input.InteractPressed) TryLaunch();   // E à pied : étaler la voile au décollage (ou hors site, si le terrain le permet)
                if (input.CobraPressed) ToggleCobra();    // P (v29) : décollage en cobra, à choisir avant l'étalage
            }
            else if (CurrentMode == PlayMode.Glider)
            {
                var fi = menu ? new FlightInput() : input.Flight;
                LastFlightInput = fi;
                fi.SymBrakeCap = KeyDosage.ToCap(GameSettings.BrakeCapPct);      // v33 : plafond du frein S (molette)
                fi.SpeedbarCap = KeyDosage.ToCap(GameSettings.SpeedbarCapPct);   // v33 : plafond de l'accélérateur (Alt + molette)
                _flight.Apply(Parapente, dt, false, fi);
                // Résultat de compétition affiché, ou fin de manche du joueur (v29) : il passe avant le menu « Au sol » (un seul
                // panneau à la fois).
                bool resultUp = Competitions != null && (Competitions.ResultVisible || Competitions.PlayerOut);
                // v25.4 : la fenêtre du moniteur (fin de leçon, au sol ou en vol) passe avant le menu « Au sol », qui se ferme et ne
                // s'ouvre pas dessous : la proposition ne dépend plus de la voile rangée.
                bool schoolUp = Extension != null && Extension.Modal;
                // Règle des modales (ModalOrder) : fenêtre extérieure, puis bilan de vol, puis menu « Au sol » : jamais deux ensemble.
                bool bilanUp = Rewards.BilanShown;
                if (input.GroundMenuPressed && bilanUp && !resultUp && !schoolUp) { Rewards.DismissBilan(); bilanUp = false; }   // Tab : ferme le bilan, le menu s'ouvre
                bool groundMayOpen = ModalOrder.GroundMenuMayOpen(resultUp || schoolUp, bilanUp);
                if (!groundMayOpen && _ground.IsOpen) _ground.Suspend();
                _ground.Handle(input);   // menu « Au sol » ouvert : flèches, Entrée, Échap
                if (groundMayOpen) _ground.Update(Parapente);   // s'ouvre seul après un posé raté ou un crash ; se ferme quand il n'y a plus rien à faire
                if (!menu)
                {
                    if (input.GroundMenuPressed && !resultUp && groundMayOpen) _ground.Toggle(Parapente);   // Tab : menu « Au sol » au sol
                    // Lancer le secours (v19) : R (ou Select + A) tenu 1 s, une fois. Refusé avec la raison à l'écran.
                    if (_rescueKey.Update(dt, input.TravelHeld)) TryDeployRescue();
                    // Retour au maintien (retours de vol 10/12, § 3b) : un message dès que R est tenu, tant qu'il peut s'ouvrir.
                    bool rescueHolding = _rescueKey.Progress > 0f && Parapente.Rescue.CanDeploy(Parapente.CurrentState == Paraglider.State.Flying, Parapente.HeightAboveGround());
                    if (rescueHolding && !_rescueHoldShown) _hud.Message(PlayTexts.Get("RESCUE_HOLD"), 1.5f);
                    _rescueHoldShown = rescueHolding;
                    // Check-list pré-vol (leçon 1, v19) : Entrée (ou A) coche la case en cours.
                    if ((input.SkipPressed || input.MenuAcceptPressed) && !_ground.IsOpen && Missions?.Task is LessonTask lesson)
                        lesson.Confirm();
                    // v25 : K en vol est refusé avec le motif (le vélo ne se monte qu'à pied).
                    if (input.BikePressed && Parapente.CurrentState == Paraglider.State.Flying && PlayerInventory.Shared.BikeUnlocked)
                        _hud.Message(PlayTexts.Get("BIKE_NOT_FLYING"), 3f);
                    // v29 : le cobra se choisit avant l'étalage (voile rangée) ; une fois étalée, P le dit.
                    if (input.CobraPressed && Parapente.Stowage != Paraglider.WingStowage.Packed) _hud.Message(PlayTexts.Get("COBRA_TOO_LATE"), 3f);
                    Parapente.FoldFast = input.PackHeld;
                    // v27 : E (sellette) ne plie plus la voile ; Espace / I au clavier, X à la manette (au sol).
                    if (input.PackPressed || (input.PadInteractPressed && GroundedForPack())) TryFold();
                    // Haut (W) : relever le pilote couché ou repartir du posé, une fois l'intention claire (1,5 s après le posé, puis 0,5 s tenu).
                    if (_getUp.Update(dt, GroundedForPack(), fi.MoveForward > 0.5f)) TryGetUp();
                    // X / C : fermetures volontaires. Incidents coupés (Réglages) : rien ne se passe, le dit (v17).
                    if ((input.CollapseLeft || input.CollapseRight) && !GameSettings.Incidents) _hud.Message(PlayTexts.Get("TOAST_INCIDENTS_OFF"), 3f);
                    else
                    {
                        if (input.CollapseLeft) Parapente.ProvokeCollapse(-1);
                        if (input.CollapseRight) Parapente.ProvokeCollapse(1);
                    }
                }
                if (_treeTimer > 0f)
                {
                    // Dans un arbre, la simulation ne bouge plus : on se dégage au bout de 3 s.
                    _treeTimer -= dt;
                    if (_treeTimer <= 0f)
                    {
                        Parapente.CurrentState = Paraglider.State.Landed;
                        _hud.Message(PlayTexts.Get("EVENT_TREE_FREE"), 4f);
                    }
                }
            }

            Clock.Advance(dt);
            CountRewards(dt, menu);   // v26 : pièces au temps (marche, vélo, vol)
            // Heure du jour (v29) : notée chaque seconde dans la progression, pour la reprise.
            _clockNoteT += dt;
            if (_clockNoteT >= 1f)
            {
                _clockNoteT = 0f;
                if (!_weatherForced && Weather != null) ChMickair.Sim.WorldClock.Record(PlayerInventory.Shared.Flags, Weather.Hour());
            }
            if (CurrentMode == PlayMode.Hike && !menu) RefreshFreeLaunch(dt);

            UpdateVisuals(dt);
            UpdateThermalAids(dt, menu);   // chantier 5 : oiseaux en thermique (P2) et visualisation des colonnes (P7)
            UpdateCamera(dt);
            UpdateTarget();
            if (Extension != null) Extension.Render(dt);
            _hud.Refresh(dt);
            Missions?.Frame(dt);
            Competitions?.Frame(dt);
            Online?.Frame(dt);
        }

        ThermalViz _thermViz;
        ChMickair.Sim.ThermalNotice _thermNotice;
        ThermalBirdsView _thermBirds;
        /// <summary>Visualisation des colonnes (essais, captures).</summary>
        public ThermalViz ThermalVizView => _thermViz;
        /// <summary>Oiseaux en thermique (essais, captures).</summary>
        public ThermalBirdsView ThermalBirds => _thermBirds;

        /// <summary>Chantier 5 : lecture de l'air, rendu seulement. Oiseaux (P2) : visibles à pied comme en vol ; colonnes (P7) : en vol,
        /// sans menu, selon le réglage local. Rien n'est écrit dans la simulation.</summary>
        void UpdateThermalAids(float dt, bool menu)
        {
            if (Weather == null || Cam == null) return;
            _thermBirds ??= new ThermalBirdsView();
            _thermViz ??= new ThermalViz(GroundHeightAt);
            var viewer = PlayerPosition;
            _thermBirds.Tick(Weather, viewer, true);
            bool flying = CurrentMode == PlayMode.Glider && Parapente != null && Parapente.CurrentState == Paraglider.State.Flying;
            _thermViz.Tick(dt, Weather, viewer, Cam, flying && !menu && !_hud.Modal, GameSettings.AccessibleFlight);
            // V34 : visualisation activée mais aucun thermique : un message par vol (puis pas avant 60 s) dit pourquoi, au lieu du silence.
            _thermNotice ??= new ChMickair.Sim.ThermalNotice();
            bool vizOn = ChMickair.Sim.ThermalVizPolicy.Effective(GameSettings.ThermalViz, GameSettings.AccessibleFlight) != ChMickair.Sim.ThermalVizMode.Off;
            var avail = flying && vizOn ? ChMickair.Sim.ThermalAvailability.Of(Weather, viewer) : ChMickair.Sim.ThermalAvail.Active;
            if (_thermNotice.ShouldTell(Time.unscaledTimeAsDouble, flying, vizOn, avail))
                _hud.Message(Loc.Get(ChMickair.Sim.ThermalAvailability.KeyOf(avail)), 7f, MessageKind.Toast, MessageScope.InFlight);
        }

        /// <summary>Repère (v12) : la balise 3D le suit (à pied comme en vol) ; à pied, il est atteint à moins de 30 m : message,
        /// et il est effacé.</summary>
        void UpdateTarget()
        {
            if (CurrentMode == PlayMode.Hike && Target.IsSet)
            {
                float d = ChMickair.Sim.Waypoint.Horizontal(Walker.Position.X, Walker.Position.Z, Target.X, Target.Z);
                if (Target.Reached(d))
                {
                    Target.Clear();
                    _hud.Message(PlayTexts.Get("TOAST_WP_REACHED"), 5f, MessageKind.Toast, MessageScope.OnFoot);
                }
            }
            _beacon ??= new WaypointBeacon();
            _beacon.Sync(Target, GroundHeightAt, Cam);
        }

        /// <summary>v26 (F, Select + stick droit) : la caméra revient derrière le pilote ou le randonneur, à sa distance et son
        /// angle d'origine ; les décalages de poursuite sont remis à zéro.</summary>
        void RecentreCamera()
        {
            _camYawOff = 0f;
            _camPitchOff = 0f;
            _camZoom = 1f;
            _yaw = Walker.Heading * Mathf.Rad2Deg;
            _pitch = LookPitchDefault;
            _dist = HikeCamDist;
            _gYaw = Parapente != null ? Parapente.HeadingDeg : _gYaw;
            _gPitch = LookPitchDefault;
            _gDist = GliderCamDist;
            _chaseReady = false;
        }

        /// <summary>3e personne à pied : après ~1 s sans mouvement de souris, la caméra revient doucement derrière le
        /// randonneur, dans sa direction de marche (rien quand il est arrêté). Dès que la souris bouge, elle reprend la main.</summary>
        void RecentreBehindWalker(float dt)
        {
            if (View != ViewMode.Orbit || _mouseIdle < RecentreDelay || Walker.Speed < 0.2f) return;
            float k = 1f - Mathf.Exp(-Mathf.Max(dt, 0f) / RecentreTau);
            _yaw = Mathf.LerpAngle(_yaw, Walker.Heading * Mathf.Rad2Deg, k);
        }

        /// <summary>Curseur : verrouillé et masqué quand `locked` ; sinon libre et visible. Réappliqué à chaque image
        /// (Unity libère le curseur quand la fenêtre perd le focus).</summary>
        static void SetCursorLock(bool locked)
        {
            var want = locked ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState == want) return;
            Cursor.lockState = want;
            Cursor.visible = !locked;
        }

        void OnTick(long tick, float dt)
        {
            if (!_weatherAdopted) Weather.Step(dt);   // en manche en ligne, c'est la manche qui avance l'air (même air chez tous)
            // Nouveau jour (v29) : à 21 h, la journée reprend à 5 h ; on le dit une fois, à la météo libre.
            if (!_weatherForced)
            {
                if (_dayWeather != Weather) { _dayWeather = Weather; _dayIndex = Weather.DayIndex(); }
                else if (Weather.DayIndex() != _dayIndex)
                {
                    _dayIndex = Weather.DayIndex();
                    _hud.Message(PlayTexts.Get("TOAST_NEW_DAY"), 5f, MessageKind.Event);
                }
            }
            if (CurrentMode == PlayMode.Hike)
            {
                _prevPos = Walker.Position;
                // Hike & Fly : le téléphérique prend la main sur la marche (la cabine porte le randonneur).
                if (Extension != null && Extension.HikeTick(dt)) return;
                Walker.Step(dt);
                // v30 : marche du hike & fly (mission : chronomètre et arrivée au décollage ; compétition : manche, marche du joueur).
                Missions?.OnFootStep(Walker.Position, dt);
                Competitions?.OnFootTick(Walker.Position, dt);
                TrackBlocks(dt);
                return;
            }
            // Compétition : au compte à rebours, le joueur est figé (départ au signal, comme les IA) : sa voile ne bouge pas.
            // Énergie du pilote (v29) : la voile lit l'énergie de la marche ; le vol la fait varier (commandes, vol calme).
            Parapente.PilotEnergy = Walker.Energy;
            if ((Competitions == null || !Competitions.PlayerHeld) && (Online == null || !Online.PlayerHeld)) Parapente.Step(dt);
            Walker.FlightEnergyStep(dt, Parapente.CommandActivity(), Parapente.RunInput > 0.05f);
            Rewards.FlightStep(Parapente, dt);
            Missions?.OnFlightStep(Parapente, dt);
            Extension?.FlightStep(Parapente);
            Competitions?.OnTick(Parapente, CurrentMode == PlayMode.Glider, dt);
            if (!string.IsNullOrEmpty(Parapente.EventText)) OnGliderEvent(Parapente.EventText);
            if (Parapente.CurrentState == Paraglider.State.Flying && _lastState != Paraglider.State.Flying)
            {
                // La vue reste celle mémorisée pour le vol (1re personne par défaut) ; le regard repart vers l'avant.
                _fp.Yaw = 0f;
                _fp.Pitch = -15f;      // regard vers l'avant et un peu vers le bas (pas dans la voile)
            }
            // Voile retombée après le posé (Settling → Landed) : le rangement est permis. Message seulement
            // si la clé est traduite (strings.csv), pour ne jamais afficher la clé brute.
            if (Parapente.CurrentState == Paraglider.State.Landed && _lastState == Paraglider.State.Settling)
            {
                string canopyDown = PlayTexts.Get("EVENT_CANOPY_DOWN");
                if (canopyDown != "EVENT_CANOPY_DOWN") _hud.Message(canopyDown, 5f, MessageKind.Event);
            }
            // Pilote relevé après un crash (voile remise) : prêt à gonfler.
            if (Parapente.CurrentState == Paraglider.State.Landed && _lastState == Paraglider.State.Crashed)
                if (Competitions == null || !Competitions.PlayerOut)   // v29 : hors course, l'écran de fin remplace ces conseils
                    _hud.Message(PlayTexts.Get(Parapente.CanopyNeedsRighting ? "EVENT_STOOD_UP" : "EVENT_LAUNCH_READY"), 5f, MessageKind.Crash);
            // Vol compté au posé (v18) : libre, leçon, mission ou compétition. Chute, arbre ou abandon ne comptent pas.
            if (Parapente.CurrentState == Paraglider.State.Flying) _flightOpen = true;
            else if (Parapente.CurrentState == Paraglider.State.Crashed || Parapente.CurrentState == Paraglider.State.InTree
                     || Parapente.CurrentState == Paraglider.State.Aborted) _flightOpen = false;
            else if (Parapente.CurrentState == Paraglider.State.Landed && _flightOpen)
            {
                _flightOpen = false;
                Missions?.OnFlightLanded();
            }
            // v30 : répliques du personnage spécial (décollage, thermique, crash ; le posé est dans OnGliderEvent).
            if (Parapente.CurrentState == Paraglider.State.Flying && _lastState != Paraglider.State.Flying)
            {
                _specialClimbT = 0f;
                _specialThermalSaid = false;
                SpecialMessage(ChMickair.Sim.SpecialPilot.LineTakeOff);
            }
            if (Parapente.CurrentState == Paraglider.State.Flying && Parapente.Vario > 1.2f) _specialClimbT += dt;
            else _specialClimbT = 0f;
            if (!_specialThermalSaid && _specialClimbT > 4f)
            {
                _specialThermalSaid = true;
                SpecialMessage(ChMickair.Sim.SpecialPilot.LineThermal);
            }
            if (Parapente.CurrentState == Paraglider.State.Crashed && _lastState != Paraglider.State.Crashed)
                SpecialMessage(ChMickair.Sim.SpecialPilot.LineCrash);
            _lastState = Parapente.CurrentState;
            if (Parapente.Stowage == Paraglider.WingStowage.Packed) ReturnToWalking();
        }

        /// <summary>Jour courant de la météo libre (v29) : repère du message « nouveau jour ».</summary>
        ChMickair.Sim.Weather _dayWeather;
        int _dayIndex;
        /// <summary>Temps (s) avant la prochaine note de l'heure dans la progression (v29).</summary>
        float _clockNoteT;

        void TrackBlocks(float dt)
        {
            _blockToastCooldown -= dt;
            var b = Walker.Blocked;
            if (b != WalkBlock.None && b != _lastBlock && _blockToastCooldown <= 0f)
            {
                string key = ChMickair.Sim.Walker.BlockToastKey(b);
                if (!string.IsNullOrEmpty(key))
                {
                    _hud.Message(PlayTexts.Get(key), 3f);
                    _blockToastCooldown = 2.5f;
                }
            }
            _lastBlock = b;
        }

        void OnGliderEvent(string key)
        {
            switch (key)
            {
                case "EVENT_LANDED":
                case "EVENT_HARD_LANDING":
                    // Pendant une épreuve (mission, leçon, stage, compétition), le posé est décrit sans être jugé : c'est l'épreuve qui dit
                    // si c'est réussi (« Atterrissage réussi ! » s'affichait avec « Mission échouée »).
                    bool attempt = Missions?.Task != null || (Competitions != null && Competitions.Active);
                    // Posé (v21) : la vitesse sol suit le réglage km/h ou m/s ; la ligne reste la même dans les trois langues.
                    _hud.Message(ChMickair.Sim.TextFormat.Touchdown(PlayTexts.Get(attempt ? key + "_PLAIN" : key), Parapente.TouchdownVz, Parapente.TouchdownSpeed,
                                                                    GameSettings.WindKmh, Loc.Code), 6f,
                                 MessageKind.Event);   // v26 : posé dur = réussi (message neutre, pas un échec)
                    if (key == "EVENT_LANDED") Rewards.Landed(Parapente);   // atterrissage de précision (< 10 m du centre)
                    SpecialMessage(ChMickair.Sim.SpecialPilot.LineLanding);   // v30 : réplique du personnage spécial au posé
                    break;
                case "EVENT_RESCUE_OPEN":
                    _hud.Message(PlayTexts.Get("EVENT_RESCUE_OPEN"), 6f, MessageKind.Crash);
                    break;
                case "EVENT_RESCUE_LANDED":
                case "EVENT_RESCUE_HARD":
                    _hud.Message(PlayTexts.F(key, Mathf.Abs(Parapente.TouchdownVz)), 7f,
                                 key == "EVENT_RESCUE_HARD" ? MessageKind.Crash : MessageKind.Event);
                    break;
                case "EVENT_WING_SPREAD":
                    if (Competitions == null || !Competitions.PlayerOut) _hud.Message(PlayTexts.Get(Parapente.CobraOn ? "COBRA_READY" : "EVENT_LAUNCH_READY"), 6f);   // v29
                    break;
                case "EVENT_TREE":
                    _treeTimer = 3f;
                    _hud.Message(PlayTexts.Get(key), 4f, MessageKind.Crash);
                    break;
                case "EVENT_WING_PACKED":
                    break;   // traité par ReturnToWalking
                default:
                    // Chutes et crash : messages de la catégorie « Crash » (retirés quand on revole, v18 lot A).
                    bool crash = key == "EVENT_CRASH" || key == "EVENT_CRASH_STALL" || key.StartsWith("EVENT_FALL_", System.StringComparison.Ordinal) || key == "EVENT_OBSTACLE_HIT";
                    _hud.Message(PlayTexts.Get(key), 4f, crash ? MessageKind.Crash : MessageKind.Event);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Passages d'un mode à l'autre
        // ------------------------------------------------------------------

        /// <summary>Décollage officiel le plus proche, à moins de 80 m du point.</summary>
        bool NearestTakeoff(SN.Vector3 pos, out ChMickair.Sim.Poi best)
        {
            best = null;
            float bestD = float.MaxValue;
            foreach (var p in Region.PoisOfType("takeoff"))
            {
                float d = SN.Vector2.Distance(new SN.Vector2(p.X, p.Z), new SN.Vector2(pos.X, pos.Z));
                if (d < bestD)
                {
                    bestD = d;
                    best = p;
                }
            }
            return best != null && bestD <= TakeoffRadius;
        }

        /// <summary>Vent moyen sur environ 2 s au point du marcheur (remis à zéro dès qu'il s'éloigne de 25 m :
        /// téléportation, marche). Mis à jour à chaque image pour que la moyenne reste juste.</summary>
        SN.Vector3 SmoothedWind(float dt)
        {
            var pos = Walker.Position;
            var w = Weather.WindAt(pos, (float)Weather.TimeS);
            if (!_windReady || SN.Vector2.Distance(new SN.Vector2(pos.X, pos.Z), new SN.Vector2(_windOrigin.X, _windOrigin.Z)) > 25f)
            {
                _windReady = true;
                _windOrigin = pos;
                _windAvg = w;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Mathf.Max(dt, 0f) / 2f);
                _windAvg = SN.Vector3.Lerp(_windAvg, w, k);
            }
            return _windAvg;
        }

        /// <summary>Vrai si l'on peut étaler la voile sur ce terrain (le pilote s'y tient debout).</summary>
        static bool SpreadAllowed(LaunchVerdict v) => v != LaunchVerdict.OutOfMap && v != LaunchVerdict.Water && v != LaunchVerdict.Building;

        /// <summary>Cap face au vent au point donné (décollage hors site, terrain jugé trop pentu ou encombré).</summary>
        float WindHeading(SN.Vector3 pos)
        {
            var w = Weather.WindAt(pos, (float)Weather.TimeS);
            return Mathf.Atan2(-w.X, w.Z);
        }

        /// <summary>Verdict du décollage libre, relevé 4 fois par seconde au plus. L'invite « E : étaler la voile » et E
        /// lisent CE relevé (même calcul, même vent moyen) ; hystérésis : accepté à seuil + marge, refusé à seuil − marge.</summary>
        void RefreshFreeLaunch(float dt)
        {
            var wind = SmoothedWind(dt);
            _freeTimer -= dt;
            if (_freeTimer > 0f) return;
            _freeTimer = FreeLaunchEvery;
            _freeVerdict = LaunchSite.Evaluate(Region.Hf, _obstacles, Region.LakeLevel, Walker.Position, wind,
                                               out _freeHeading, _freeVerdict == LaunchVerdict.Ok);
        }

        static string LaunchMessageKey(LaunchVerdict v)
        {
            switch (v)
            {
                case LaunchVerdict.OutOfMap: return "LAUNCH_OUT_OF_MAP";
                case LaunchVerdict.Water: return "LAUNCH_WATER";
                case LaunchVerdict.Building: return "LAUNCH_BUILDING";
                case LaunchVerdict.Encumbered: return "LAUNCH_ENCUMBERED";
                case LaunchVerdict.TooSteep: return "LAUNCH_STEEP";
                case LaunchVerdict.Downwind: return "LAUNCH_DOWNWIND";
                default: return "LAUNCH_FLAT";
            }
        }

        /// <summary>E : étaler la voile au décollage officiel le plus proche (rayon 80 m), ou partout où le terrain le
        /// permet (pente face au vent, terrain dégagé) ; sinon le message dit pourquoi.</summary>
        /// <summary>Cap de l'étalage en cobra (v29) : le pilote regarde la voile, le vent vient de son dos (cap opposé au vent,
        /// ou opposé au cap du site de décollage s'il y en a un).</summary>
        float CobraSpreadHeading(SN.Vector3 pos)
        {
            float facing = NearestTakeoff(pos, out var site) ? site.HeadingDeg * Mathf.Deg2Rad : WindHeading(pos);
            return facing + Mathf.PI;
        }

        /// <summary>Vrai si le cobra est possible à ce point et à ce cap ; sinon le motif est affiché (v29).</summary>
        bool CobraAllowed(SN.Vector3 pos, float heading)
        {
            var v = Parapente.CobraVerdictAt(pos, heading, out _);
            switch (v)
            {
                case CobraVerdict.Ok: return true;
                case CobraVerdict.WindWeak: _hud.Message(PlayTexts.Get("COBRA_WIND_WEAK"), 4f); break;
                case CobraVerdict.WindStrong: _hud.Message(PlayTexts.Get("COBRA_WIND_STRONG"), 4f); break;
                default: _hud.Message(PlayTexts.Get("COBRA_NOT_BACK"), 4f); break;
            }
            return false;
        }

        /// <summary>P (ou Select + clic du stick gauche), à pied : choisit ou annule le décollage en cobra (v29), avant l'étalage.
        /// Le cobra ne se choisit que si le vent convient ; le motif est affiché sinon.</summary>
        void ToggleCobra()
        {
            if (Parapente.CobraChosen)
            {
                Parapente.SetCobraChosen(false);
                _hud.Message(PlayTexts.Get("COBRA_OFF"), 3f);
                return;
            }
            if (Parapente.Stowage != Paraglider.WingStowage.Packed)
            {
                _hud.Message(PlayTexts.Get("COBRA_TOO_LATE"), 3f);
                return;
            }
            var pos = Walker.Position;
            if (!CobraAllowed(pos, CobraSpreadHeading(pos))) return;
            if (Parapente.SetCobraChosen(true)) _hud.Message(PlayTexts.Get("COBRA_ON"), 5f);
        }

        void TryLaunch()
        {
            var pos = Walker.Position;
            float heading;
            if (NearestTakeoff(pos, out var site))
            {
                heading = site.HeadingDeg * Mathf.Deg2Rad;
            }
            else
            {
                // Même relevé que l'invite « E : étaler la voile » : si l'invite n'est pas affichée, E refuse et dit pourquoi.
                // Étalage (et pliage) possible sur tout terrain praticable : pente, forêt, obstacle proche ou vent faible
                // ne bloquent que le décollage (§ 15.16). Refus : hors carte, eau, dans un bâtiment, dans un véhicule.
                if (Extension != null && Extension.HidesHiker)
                {
                    _hud.Message(PlayTexts.Get("TOAST_CANNOT_SPREAD"), 3f, MessageKind.Toast, MessageScope.OnFoot);
                    return;
                }
                if (!SpreadAllowed(_freeVerdict))
                {
                    // Refus loin d'un décollage (v21) : un seul message, le motif. Où aller (« Échap : Aller à… ») est dit une
                    // seule fois, par l'invite du bas (PromptText, PROMPT_NO_TAKEOFF).
                    _hud.Message(PlayTexts.Get(LaunchMessageKey(_freeVerdict)), 5f, MessageKind.Toast, MessageScope.OnFoot);
                    return;
                }
                heading = _freeVerdict == LaunchVerdict.Ok ? _freeHeading : WindHeading(pos);
            }
            // Cobra (v29) : l'étalage prend le cap du cobra (voile devant le pilote, vent de dos) ; refusé avec le motif si le vent ne convient plus.
            if (Parapente.CobraChosen)
            {
                heading = CobraSpreadHeading(pos);
                if (!CobraAllowed(pos, heading)) return;
            }
            // Fœhn (v17) : le bulletin déconseille le vol, sans l'interdire. La première pression demande confirmation
            // (« Décoller quand même ? »), une seconde dans les 8 s décolle.
            if (!_foehnGate.TryLaunch(Weather != null && Weather.Preset.Foehn, Time.unscaledTimeAsDouble))
            {
                _hud.Message(PlayTexts.Get("LAUNCH_FOEHN_CONFIRM"), 6f, MessageKind.Toast, MessageScope.OnFoot);
                return;
            }
            SpreadAt(pos, heading, false);
        }

        /// <summary>Étalage au point `pos`, cap `heading` (rad) : E à pied (`instant` faux, animation d'étalage), ou état de
        /// départ d'une leçon (v25.5 ; `instant` vrai, v26 : voile prête tout de suite). La voile est d'abord remise au sac
        /// (état propre, quel que soit l'état précédent), puis étalée ; le pilote passe en vol au sol.
        /// Renvoie faux si l'étalage est refusé (le message le dit).</summary>
        bool SpreadAt(SN.Vector3 pos, float heading, bool instant)
        {
            // Ancrage au sol : le pilote reste au point d'étalage, face au cap, pendant l'étalage.
            _anchorPos = Conv.ToUnity(pos + new SN.Vector3(0f, PilotHipHeight, 0f));
            _anchorYaw = heading * Mathf.Rad2Deg;
            // La masse réelle du pilote (équipement et accessoires) est confiée avant l'étalage (ApplyMasses la lit).
            SyncPilotMass(PlayerInventory.Shared);
            // À pied, la voile est forcément dans le sac : on repart toujours d'un état propre (voile laissée étalée,
            // état « au sol » ou « en vol » resté d'une téléportation…), sinon BeginSpreading refusait.
            WingBackInBag();
            bool ok = instant ? Parapente.SpreadNow(pos, heading) : Parapente.BeginSpreading(pos, heading);
            if (!ok)
            {
                _hud.Message(PlayTexts.Get("TOAST_CANNOT_SPREAD"), 3f, MessageKind.Toast, MessageScope.OnFoot);
                return false;
            }
            Started = true;
            // Voile hors de sa plage de PTV : on le dit au décollage (le vol reste possible, mais il est mal chargé).
            string ptv = PtvWarning(PlayerInventory.Shared);
            // v30 : voile au-dessus du niveau du pilote (brevets) : le même message, après celui de la plage de PTV.
            string level = WingLevelWarning(PlayerInventory.Shared);
            string warn = ptv != null && level != null ? ptv + " " + level : ptv ?? level;
            if (warn != null) _hud.Message(warn, 5f);
            _gYaw = heading * Mathf.Rad2Deg;
            _gPitch = LookPitchDefault;
            _gDist = GliderCamDist;
            _lastState = Parapente.CurrentState;
            _chaseReady = false;
            CurrentMode = PlayMode.Glider;
            return true;
        }

        /// <summary>Espace / I : plier la voile seulement une fois posé. La simulation ne fait plus avancer le pilote
        /// après l'atterrissage (état Landed, corps figé) : « posé » vaut donc « arrêté ». En vol, dans un arbre ou
        /// voile encore gonflée, un message dit pourquoi.</summary>
        void TryFold()
        {
            var pg = Parapente;
            if (pg.Stowage != Paraglider.WingStowage.Spread) return;   // déjà en étalage ou pliage
            if (pg.CanFold)
            {
                // Pilote posé : son repère au sol ancre la voile pendant le pliage (la simulation ne le déplace plus).
                GliderSimAdapter.PilotWorld(pg, out var ap, out var ar);
                _anchorPos = ap;
                _anchorYaw = ar.eulerAngles.y;
                _chaseReady = false;
                pg.StartFolding();
                return;
            }
            string key;
            if (pg.CurrentState == Paraglider.State.Flying) key = "FOLD_IN_FLIGHT";
            else if (pg.CurrentState == Paraglider.State.InTree) key = "FOLD_IN_TREE";
            else if (pg.CurrentState == Paraglider.State.Crashed) key = "FOLD_LYING";
            else if (pg.Rescue.Used) key = "GA_WHY_RESCUE_FIRST";   // v20 : le secours posé se remballe avant la voile
            else key = "FOLD_INFLATED";
            _hud.Message(PlayTexts.Get(key), 3f);
        }

        /// <summary>Action choisie dans le menu « Au sol » (GroundActions) : remettre la voile (sans frein tenu), se
        /// relever, ranger, repartir. Les lignes impossibles sont grisées dans le menu, donc ne parviennent pas ici.</summary>
        void DoGroundAction(ChMickair.Sim.GroundAction action)
        {
            var pg = Parapente;
            switch (action)
            {
                case ChMickair.Sim.GroundAction.Righting:
                    pg.RequestRighting();
                    break;
                case ChMickair.Sim.GroundAction.StandUp:
                    pg.StandUp();
                    break;
                case ChMickair.Sim.GroundAction.Pack:
                    TryFold();
                    break;
                case ChMickair.Sim.GroundAction.Rescue:
                    if (pg.RepackRescue()) _hud.Message(PlayTexts.Get("RESCUE_PACKED"), 4f);
                    else _hud.Message(PlayTexts.Get(pg.RepackRescueRefusal() is string why && why.Length > 0 ? why : "RESCUE_REPACK_GROUND"), 4f);
                    break;
                case ChMickair.Sim.GroundAction.Relaunch:
                    if (pg.CanRelaunchFromLanded)
                        pg.RelaunchFromLanded(pg.PilotWorldPosition() - new SN.Vector3(0f, PilotHipHeight, 0f), pg.LaunchHeadingRad());   // v25 : face au vent, ou la pente sans vent
                    break;
            }
        }

        /// <summary>Lancer le secours (v19) : refusé avec un message qui dit pourquoi (pas de secours porté, hors vol, trop bas,
        /// déjà ouvert, ou secours posé à remballer).</summary>
        void TryDeployRescue()
        {
            var pg = Parapente;
            if (pg.DeployRescue()) return;   // le message « secours ouvert » vient de l'événement EVENT_RESCUE_OPEN
            string key = !GearLoadout.HasRescue(PlayerInventory.Shared) ? "RESCUE_NONE"
                : pg.Rescue.Used ? "RESCUE_PACK_FIRST"
                : pg.Rescue.Open ? "RESCUE_BUSY"
                : pg.CurrentState != Paraglider.State.Flying ? "RESCUE_NOT_FLYING"
                : "RESCUE_TOO_LOW";
            _hud.Message(PlayTexts.Get(key), 4f);
        }

        /// <summary>Pilote posé ou crashé, voile au sol : le pliage et le relevé sont possibles (E ou Espace).</summary>
        bool GroundedForPack()
        {
            var st = Parapente.CurrentState;
            return st == Paraglider.State.Landed || st == Paraglider.State.Crashed || st == Paraglider.State.Aborted;
        }

        /// <summary>Haut après le posé ou le crash : pilote couché → relevé (voile remise) ; posé → relance (départ).
        /// Voile encore à l'envers ou en travers : le message dit de la remettre (frein tenu).</summary>
        void TryGetUp()
        {
            var pg = Parapente;
            // Crash : se relever d'abord (étape 1), la voile se remet ensuite (étape 2). Refus : la raison s'affiche (v17).
            if (pg.CurrentState == Paraglider.State.Crashed)
            {
                if (pg.CanStandUp) pg.StandUp();
                else _hud.Message(PlayTexts.Get(pg.CollapsedFraction < Paraglider.CanopyDownFraction ? "HELP_CRASH_LOWER" : "GA_WHY_STAND"), 4f, MessageKind.Crash);
                return;
            }
            if (pg.CanopyNeedsRighting)
            {
                _hud.Message(PlayTexts.Get("EVENT_CANOPY_WRONG_WAY"), 4f);
                return;
            }
            if (pg.CanRelaunchFromLanded)
                pg.RelaunchFromLanded(pg.PilotWorldPosition() - new SN.Vector3(0f, PilotHipHeight, 0f), pg.LaunchHeadingRad());   // v25 : face au vent, ou la pente sans vent
            else if (pg.CurrentState == Paraglider.State.Landed)
                _hud.Message(PlayTexts.Get(ChMickair.Sim.GroundMenu.WhyKey(pg, ChMickair.Sim.GroundAction.Relaunch)), 4f);   // Haut refusé : la raison (v17)
        }

        /// <summary>Voile rangée : on reprend la marche là où le pilote a posé la voile.</summary>
        void ReturnToWalking()
        {
            Missions?.OnPacked();
            Competitions?.OnPacked();
            Online?.OnPacked();
            var p = Parapente.PilotWorldPosition();
            float heading = Parapente.HeadingDeg * Mathf.Deg2Rad;
            Walker.Teleport(new SN.Vector2(p.X, p.Z), heading);
            Walker.StopRoute();
            _prevPos = Walker.Position;
            _yaw = heading * Mathf.Rad2Deg;
            _pitch = LookPitchDefault;
            _chaseReady = false;
            CurrentMode = PlayMode.Hike;
            DestroyWing();
            _hud.Message(PlayTexts.Get("EVENT_WING_PACKED"), 4f);
        }

        /// <summary>Banc d'essai (build) : parapente en vol à `aglM` mètres au-dessus du marcheur, cap `headingDeg`
        /// (en vol directement, comme un site en l'air ; pas d'étalage).</summary>
        public void StartFlightForBench(float aglM, float headingDeg)
        {
            EnsureInit();
            var pos = Walker.Position + new SN.Vector3(0f, aglM, 0f);
            SyncPilotMass(PlayerInventory.Shared);
            Parapente.StartInFlight(pos, headingDeg * Mathf.Deg2Rad);
            _flight = new FlightControls();   // touches tenues au vol précédent oubliées
            Started = true;
            _gYaw = headingDeg;
            _gPitch = LookPitchDefault;
            _gDist = GliderCamDist;
            _fp.Yaw = 0f;
            _fp.Pitch = -15f;
            _lastState = Parapente.CurrentState;
            _chaseReady = false;
            CurrentMode = PlayMode.Glider;
        }

        /// <summary>Compétition (jalon 6) : parapente en vol au point `pos` (repère de la simulation), cap `headingDeg` :
        /// départ commun en l'air, comme StartFlightForBench mais à une position absolue (sans étalage).</summary>
        public void StartFlightAt(SN.Vector3 pos, float headingDeg)
        {
            EnsureInit();
            SyncPilotMass(PlayerInventory.Shared);
            Parapente.StartInFlight(pos, headingDeg * Mathf.Deg2Rad);
            _flight = new FlightControls();   // touches tenues au vol précédent oubliées
            Started = true;
            _gYaw = headingDeg;
            _gPitch = LookPitchDefault;
            _gDist = GliderCamDist;
            _fp.Yaw = 0f;
            _fp.Pitch = -15f;
            _lastState = Parapente.CurrentState;
            _chaseReady = false;
            CurrentMode = PlayMode.Glider;
        }

        /// <summary>Reprise (v19) : lieu de la dernière position à pied enregistrée (nom dans la langue courante), ou null.</summary>
        public string ResumePlaceName()
        {
            if (!ResumePoint.TryRead(PlayerInventory.Shared, out var spot)) return null;
            var near = Region.Poi(spot.Poi);
            return near != null ? Loc.PlaceName(near.Id, near.Name) : Loc.PlaceName(Region.Id, Region.Name);
        }

        /// <summary>Reprise (v19) : « Reprendre où tu étais » : remet le pilote à sa dernière position à pied. Comme « Aller
        /// à… », à pied seulement (refusé en vol). Renvoie faux si aucune position n'est enregistrée.</summary>
        public bool ResumeSaved()
        {
            if (!ResumePoint.TryRead(PlayerInventory.Shared, out var spot)) return false;
            if (CurrentMode != PlayMode.Hike)
            {
                _hud.Message(PlayTexts.Get("TELEPORT_LAND_FIRST"), 3f);
                return false;
            }
            if (!TeleportAllowedNow()) return false;
            Missions?.OnTeleport();
            Competitions?.OnTeleport();
            Walker.Teleport(new SN.Vector2(spot.X, spot.Z));
            Walker.StopRoute();
            _prevPos = Walker.Position;
            _pitch = LookPitchDefault;
            CurrentMode = PlayMode.Hike;
            DestroyWing();
            WingBackInBag();
            Started = true;
            _hud.Message(PlayTexts.F("TOAST_ARRIVED", ResumePlaceName() ?? ""), 5f);
            return true;
        }

        /// <summary>Menu « Aller à… » : téléportation sur un site, à pied uniquement (v17 : refusée en vol, voile étalée
        /// ou posée non rangée). Renvoie faux, sans rien changer, si le pilote n'est pas à pied.</summary>
        public bool TeleportTo(ChMickair.Sim.Poi p)
        {
            if (CurrentMode != PlayMode.Hike)
            {
                _hud.Message(PlayTexts.Get("TELEPORT_LAND_FIRST"), 3f);
                return false;
            }
            if (!TeleportAllowedNow()) return false;
            PutAt(p);
            _hud.Message(PlayTexts.F("TOAST_ARRIVED", Loc.PlaceName(p.Id, p.Name)), 5f, MessageKind.Toast, MessageScope.OnFoot);
            _hud.Teleported(p);
            return true;
        }

        /// <summary>École (v25.5) : pose le pilote à pied au point de la leçon, quel que soit l'état de la voile ou du vol (étalée,
        /// posée, en tas, en vol, déjà à pied), puis étale la voile si la leçon part de là (`start` = Spread). Pas de sortie
        /// par le menu « Au sol » ni de marche : la remise en place est directe. Refusée seulement pendant un trajet.</summary>
        public bool PlaceForLesson(ChMickair.Sim.Poi p, WingStart start)
        {
            if (!TeleportAllowedNow()) return false;
            PutAt(p);
            SwapLentWing("", "");   // V33-LECONS : la voile prêtée par l'école ne sert qu'à ses leçons
            _hud.Teleported(p);
            if (start == WingStart.Spread) SpreadAt(Walker.Position, p.HeadingDeg * Mathf.Deg2Rad, true);
            return true;
        }

        /// <summary>Pose le pilote à pied au point `p` (décollage : un peu en retrait, face au cap), voile remise au sac, vol
        /// quitté. Une mission ou une compétition en cours s'arrête : son point de départ n'est plus le bon.</summary>
        void PutAt(ChMickair.Sim.Poi p)
        {
            Missions?.OnTeleport();   // une mission en cours part de son propre décollage : elle s'arrête ici
            Competitions?.OnTeleport();
            Online?.OnPacked();
            _hud.Relocated();   // V34 : les messages du lieu quitté ne suivent pas (alertes et objectifs restent)
            float face = p.HeadingDeg * Mathf.Deg2Rad;
            float back = p.Type == "takeoff" ? BackOffset : 0f;
            var xz = new SN.Vector2(p.X, p.Z) + new SN.Vector2(-Mathf.Sin(face), Mathf.Cos(face)) * back;
            Walker.Teleport(xz, face);
            Walker.StopRoute();
            _prevPos = Walker.Position;
            _yaw = face * Mathf.Rad2Deg;
            _pitch = LookPitchDefault;
            CurrentMode = PlayMode.Hike;
            DestroyWing();
            WingBackInBag();
            _ground.Close();   // le menu « Au sol » (voile posée, crash) ne reste pas ouvert sur le nouveau départ (v25.5)
            _treeTimer = 0f;   // un arbre quitté n'impose plus son délai au départ suivant (v25.5)
            _flightOpen = false;   // le vol abandonné ne compte pas au posé du départ suivant
            Started = true;
        }

        /// <summary>Verrou de navette (v20) : pendant un trajet (navette, téléphérique, attente à quai), la téléportation est
        /// refusée avec « Termine ton trajet ». Sinon, l'état de trajet est remis à zéro (défensif) et la téléportation passe.</summary>
        bool TeleportAllowedNow()
        {
            if (Extension != null && Extension.Travelling)
            {
                _hud.Message(PlayTexts.Get("TELEPORT_TRIP_FIRST"), 3f);
                return false;
            }
            Extension?.CancelTravel();
            return true;
        }

        /// <summary>V33-ECOLE-FLUX : invite de la voile au sol en mode parapente (étalage, prête, posé, pliage), adaptée au
        /// périphérique ; "" en vol ou quand un autre panneau parle (WingGroundPrompt).</summary>
        public string WingGroundPromptText()
        {
            var pg = Parapente;
            if (CurrentMode != PlayMode.Glider || pg == null || _ground.IsOpen) return "";
            string key = ChMickair.Sim.WingGroundPrompt.KeyFor(pg.CurrentState, pg.Stowage, pg.InflationAngle, pg.Rescue.Used, pg.CanopyNeedsRighting);
            return key == "" ? "" : Loc.Get(key);
        }

        /// <summary>Invite affichée à pied : « E : étaler la voile et décoller » près d'un décollage.</summary>
        public string PromptText()
        {
            if (CurrentMode != PlayMode.Hike) return "";
            string ext = Extension != null ? Extension.Prompt() : "";
            // v24 : l'invite du vélo (K) s'ajoute à l'invite de décollage, sans la remplacer.
            string bike = Extension != null ? Extension.BikePrompt() : "";
            // v25 : l'invite du vélo s'ajoute aussi à l'invite de marche ou de trajet à pied (itinéraire suivi).
            if (!string.IsNullOrEmpty(ext)) return JoinPrompts(ext, bike);
            // v22 : à vélo, on ne décolle pas : pas d'invite « E : étaler la voile » (ni l'invite de décollage libre).
            // v30 : au volant du bus magique, pas non plus (l'invite du bus est dans `bike`).
            if (Walker.Riding || (Extension != null && Extension.InMagicBus)) return bike;
            if (NearestTakeoff(Walker.Position, out _)) return JoinPrompts(PlayTexts.Get("PROMPT_LAUNCH"), bike);
            if (Extension != null && Extension.HidesHiker) return "";
            // Loin d'un décollage, sur l'eau, un bâtiment ou hors carte : l'invite dit où aller (v20), E refusera.
            string launch = SpreadAllowed(_freeVerdict) ? PlayTexts.Get("PROMPT_LAUNCH_FREE") : PlayTexts.Get("PROMPT_NO_TAKEOFF");
            return JoinPrompts(launch, bike);
        }

        /// <summary>Deux invites sur une ligne (v24) : « E : … · K : … » ; une seule si l'autre est vide.</summary>
        static string JoinPrompts(string a, string b) => string.IsNullOrEmpty(b) ? a : a + "   ·   " + b;

        /// <summary>Verdict du décollage libre au point du marcheur (le même que l'invite et que E).</summary>
        public LaunchVerdict FreeLaunchVerdict => _freeVerdict;
        /// <summary>Cap de décollage libre (rad, face au vent) du verdict courant.</summary>
        public float FreeLaunchHeading => _freeHeading;

        /// <summary>Vue courante du mode en cours (à pied ou en vol).</summary>
        /// <summary>Temps écoulé depuis le dernier pas de simulation (s) : l'aile et sa caméra s'affichent à cet instant, sans à-coup (en vol seulement).</summary>
        float FlightLeadS => Parapente != null && Parapente.CurrentState == Paraglider.State.Flying ? Clock.Alpha * SimClock.DT * (float)Clock.StepScale : 0f;
        Vector3 FlightLead => FlightLeadS > 0f ? Conv.ToUnity(Parapente.Pilot.Velocity) * FlightLeadS : Vector3.zero;

        public ViewMode View => (ViewMode)GameSettings.ViewMode(CurrentMode == PlayMode.Glider);

        /// <summary>V : 1re personne (centrée) → poursuite → 3e personne libre → … ; la vue est mémorisée pour le mode (à pied ou en vol).</summary>
        void CycleView()
        {
            bool glider = CurrentMode == PlayMode.Glider;
            int next = ((int)View + 1) % 3;
            GameSettings.SetViewMode(glider, next);
            _fp.Side = CameraSide.Centre;
            _chaseReady = false;
            string key = next == 0 ? "FH_VIEW_FIRST" : next == 1 ? "FH_VIEW_CHASE" : "FH_VIEW_THIRD";
            _hud.Message(PlayTexts.Get(key), 1.5f);
        }

        public void QuitGame() => Application.Quit();

        /// <summary>« Retour au titre » (menu Échap, v20) : la progression est sauvegardée, puis l'écran titre se charge.
        /// Le titre propose ensuite « Continuer » (la position à pied est dans la sauvegarde).</summary>
        public void ReturnToTitle()
        {
            PlayerInventory.Save();
            PlayerInventory.ForgetFirstLaunch();
            StartIntent.Next = StartIntent.Kind.Free;
            UnityEngine.SceneManagement.SceneManager.LoadScene(TitleScreen.SceneName);
        }

        /// <summary>Météo imposée (mission, leçon) : le préréglage existant, heure figée, graine fixe (même journée à chaque essai).</summary>
        public void SetWeatherOverride(string presetId, float hour, int seed = 1)
        {
            var preset = ChMickair.Sim.WeatherPreset.ById(presetId);
            if (preset == null || Region == null) return;
            if (hour > 0f) preset.StartHour = hour;
            // La graine fixe les thermiques et le vent : une compétition la prend par essai (v18), les missions gardent 1.
            Weather = new ChMickair.Sim.Weather(Region, preset, seed)
            {
                Dynamic = false,
                TurbulenceScale = GameSettings.AccessibleFlight ? 0.4f : 1f,
            };
            _weatherForced = true;
            if (Parapente != null) Parapente.Atmosphere = Weather;
        }

        /// <summary>Fin de la météo imposée : retour à la météo des réglages.</summary>
        /// <summary>Manche en ligne : le jeu vole dans l'air de la manche (même instance que celle des autres pilotes), que la manche avance.</summary>
        public void AdoptWeather(ChMickair.Sim.Weather w)
        {
            if (w == null) return;
            Weather = w;
            _weatherForced = true;
            _weatherAdopted = true;
            if (Parapente != null) Parapente.Atmosphere = w;
        }

        /// <summary>Fin de la manche en ligne : retour à la météo des réglages.</summary>
        public void ReleaseWeather()
        {
            if (!_weatherAdopted) return;
            _weatherAdopted = false;
            ClearWeatherOverride();
        }

        public void ClearWeatherOverride()
        {
            if (!_weatherForced) return;
            _weatherForced = false;
            _wxKey = "";
            ApplySettings();
        }

        /// <summary>Repères de la carte et du GPS : ceux de l'extension (Hike &amp; Fly) et ceux de la mission en cours.</summary>
        public System.Collections.Generic.IList<MapMarker> AllMapMarkers()
        {
            var own = MapMarkers?.Invoke();
            var mission = Missions?.MapMarkers();
            var comp = Competitions?.MapMarkers();
            if ((mission == null || mission.Count == 0) && (comp == null || comp.Count == 0)) return own;
            var list = new System.Collections.Generic.List<MapMarker>();
            if (own != null) list.AddRange(own);
            if (mission != null) list.AddRange(mission);
            if (comp != null) list.AddRange(comp);
            return list;
        }

        // ------------------------------------------------------------------
        // Visuels et caméras
        // ------------------------------------------------------------------

        void UpdateVisuals(float dt)
        {
            WindsockView.RefreshAll(Weather, dt);   // manches à air : vent local de la simulation
            if (CurrentMode == PlayMode.Hike)
            {
                var p = SN.Vector3.Lerp(_prevPos, Walker.Position, Clock.Alpha);
                // Dans la navette ou la cabine, le randonneur n'est pas dessiné (il reste synchronisé : caméra).
                // Caméra d'orbite collée à la tête (moins de 1 m) : le corps se masque pour ne pas boucher le cadre (v20).
                bool closeUp = View == ViewMode.Orbit && _camDistNow < BodyHideDistM;
                _hiker.gameObject.SetActive(!(Extension != null && Extension.HidesHiker) && !closeUp);
                _hiker.HasPoles = Walker.HasPoles;
                _hiker.MapOpen = _hud.MapOpen;
                _hiker.Sync(Conv.ToUnity(p), Walker.Heading, Walker.Speed, dt);
                _hiker.SetFirstPerson(View == ViewMode.First);
                return;
            }
            var st = Parapente.Stowage;
            if (st == Paraglider.WingStowage.Packed)
            {
                // Rangée : plus de voile (le retour à pied la retire) ; le randonneur reste au point de pliage.
                DestroyWing();
                _hiker.gameObject.SetActive(true);
                _hiker.HasPoles = Walker.HasPoles;
                _hiker.MapOpen = false;
                _hiker.Sync(Conv.ToUnity(Parapente.PilotWorldPosition()), Parapente.HeadingDeg * Mathf.Deg2Rad, 0f, dt);
                _hiker.SetFirstPerson(false);
                return;
            }
            // Voile sortie : étalage (animé par FoldProgress), étalée, pliage. La vue reste pendant tout l'étalage et le
            // pliage ; pendant ces phases elle est ancrée au sol (le pilote ne bouge pas dans la simulation).
            if (_wing == null)
            {
                _wing = ParagliderView.Create(null, Parapente, GearLook.WingDesignOf(PlayerInventory.Shared));
                _wing.ShowsInstruments = true;   // v26 : vario de sellette et de poignet, en direct
                // Coloris de la coupole de secours : celui du secours porté (v19).
                _wing.RescueColourA = GearLook.ColorOf(PlayerInventory.Shared.Worn(ShopSlot.Rescue));
                _wing.RescueColourB = new Color(0.96f, 0.80f, 0.14f);
                _wing.GroundHeight = GroundHeightAt;   // voile étalée posée sur le relief réel
                _fp.Target = _wing;
            }
            _wing.LeadS = FlightLeadS;   // l'aile s'affiche à l'instant de l'image, comme sa caméra
            _wing.GroundAnchored = st == Paraglider.WingStowage.Spreading || st == Paraglider.WingStowage.Folding;
            _wing.GroundPosition = _anchorPos;
            _wing.GroundYawDeg = _anchorYaw;
            _hiker.gameObject.SetActive(false);
            // Hors jeu (captures), le LateUpdate de la voile ne tourne pas : on le fait ici.
            // Le tissu avance du pas de l'image (comme en jeu) ; sans cela il ne se rappelle jamais vers sa forme.
            if (!Application.isPlaying)
            {
                _wing.StepTime = dt;
                _wing.SyncFromSim();
                _wing.Refresh();
            }
        }

        /// <summary>Vrai dans le minibus ou la cabine (v29) : la caméra est alors extérieure et suit le véhicule.</summary>
        bool InVehicle() => CurrentMode == PlayMode.Hike && Extension != null && Extension.VehicleView(out _, out _, out _);

        /// <summary>v29 : vrai pendant que la caméra suit un véhicule en l'air (cabine) : le test d'obstacles (pylônes) ne la rapproche pas.</summary>
        bool _camAloft;

        void UpdateCamera(float dt)
        {
            var view = View;
            bool chase = view == ViewMode.Chase && (CurrentMode == PlayMode.Hike || _wing != null);
            if (!chase && !InVehicle()) _chaseReady = false;   // la poursuite repart du cap actuel à sa prochaine activation

            if (CurrentMode == PlayMode.Hike)
            {
                _fp.enabled = false;
                Cam.fieldOfView = FirstPersonView.WalkFovDeg;   // marche : champ de vision fixe, même après la 1re personne en vol (v20)
                // v29 : dans le minibus ou la cabine, la caméra est à l'extérieur et suit le véhicule (jamais dans sa caisse).
                if (Extension != null && Extension.VehicleView(out var vehicle, out var vehicleHeading, out bool aloft))
                {
                    _camAloft = aloft;
                    ChaseCamera(vehicle, vehicleHeading, VehicleCamDist, VehicleCamHeight, ChaseHikeStiffness, dt);
                    _camAloft = false;
                    return;
                }
                if (view == ViewMode.First)
                {
                    _hiker.Eye(out var eye, out _);
                    Cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(-_pitch, _yaw, 0f));
                }
                else if (chase)
                {
                    ChaseCamera(HikerHead(), Walker.Heading * Mathf.Rad2Deg, ChaseHikeDist, ChaseHikeHeight, ChaseHikeStiffness, dt);
                }
                else
                {
                    float dist = Mathf.Max(_dist, Extension != null ? Extension.MinCameraDistance : 0f);
                    Orbit(HikerHead(), _yaw, _pitch, dist, dt);
                }
                return;
            }
            if (_wing != null && view == ViewMode.First)
            {
                _fp.enabled = true;
                // Le regard de la 1re personne est lu par la voile à chaque image (FirstPersonView.Update
                // ne tourne pas hors jeu : on le reproduit ici, sans effet en jeu).
                _wing.Pose.LookYaw = _fp.Yaw;
                _wing.Pose.LookPitch = _fp.Pitch;
                _fp.Apply();
                return;
            }
            _fp.enabled = false;
            // Étalage et pliage : la simulation ne déplace pas encore le pilote (il est au sol, au point d'étalage) ;
            // la caméra vise donc le pilote et la voile à leur place visible, pas la position de la simulation.
            bool anchored = _wing != null && _wing.GroundAnchored;
            if (chase)
            {
                if (anchored)
                {
                    // Pilote au centre du cadre, voile étalée devant lui (cap d'étalage), vue de derrière et au-dessus.
                    ChaseCamera(_anchorPos + Vector3.up * AnchorChestHeight, _anchorYaw, AnchorCamDist, AnchorCamHeight,
                                ChaseGliderStiffness, dt);
                    return;
                }
                // Poursuite : entre le pilote et la voile, derrière et au-dessus, voile entière dans le cadre.
                var pilot = Conv.ToUnity(Parapente.PilotWorldPosition()) + FlightLead;
                // Sous secours : on cadre le pilote ET la coupole (centre à mi-hauteur des suspentes, un peu plus loin) ; la voile
                // principale, dégonflée puis masquée, ne compte plus. Posé : retour à la poursuite habituelle.
                bool underRescue = Parapente.CurrentState == Paraglider.State.Rescue;
                var canopy = Conv.ToUnity(underRescue ? Parapente.RescueDomeWorldPosition() : Parapente.CanopyWorldPosition()) + FlightLead;
                var mid = Vector3.Lerp(pilot, canopy, underRescue ? 0.55f : 0.35f) + Vector3.up * 0.5f;
                ChaseCamera(mid, Parapente.HeadingDeg, underRescue ? ChaseRescueDist : ChaseGliderDist,
                            underRescue ? ChaseRescueHeight : ChaseGliderHeight, ChaseGliderStiffness, dt);
                return;
            }
            Vector3 orbitTarget = anchored ? _anchorPos + Vector3.up * AnchorChestHeight
                                 : _wing != null ? Conv.ToUnity(Parapente.PilotWorldPosition()) + FlightLead + Vector3.up * 0.6f
                                 : HikerHead();
            Orbit(orbitTarget, _gYaw, _gPitch, _gDist, dt);
        }

        /// <summary>Caméra de poursuite : derrière la cible (cap lissé = inertie), à `height` au-dessus, regard vers la cible.
        /// Pas de roulis : l'horizon reste droit. `stiffness` (1/s) : plus il est grand, plus la caméra colle.</summary>
        void ChaseCamera(Vector3 target, float headingDeg, float dist, float height, float stiffness, float dt)
        {
            float k = 1f - Mathf.Exp(-stiffness * Mathf.Max(dt, 0f));
            if (!_chaseReady)
            {
                _chaseReady = true;
                _chaseYaw = headingDeg;
                _chaseTarget = target;
            }
            _chaseYaw = Mathf.LerpAngle(_chaseYaw, headingDeg, k);
            _chaseTarget = Vector3.Lerp(_chaseTarget, target, k);
            // Position : derrière la cible à l'angle de base (atan(hauteur / distance)) plus le décalage de la souris (v26),
            // à la distance de base × zoom. Sans décalage ni zoom : exactement la poursuite d'origine.
            float elev = Mathf.Clamp(Mathf.Atan2(height, dist) * Mathf.Rad2Deg + _camPitchOff, -10f, 85f) * Mathf.Deg2Rad;
            float radius = Mathf.Sqrt(dist * dist + height * height) * _camZoom;
            var back = Quaternion.Euler(0f, _chaseYaw + _camYawOff, 0f) * Vector3.back;
            var camPos = Clearance(_chaseTarget, _chaseTarget + (back * Mathf.Cos(elev) + Vector3.up * Mathf.Sin(elev)) * radius, dt);
            float ground = Region.GroundAt(camPos.x, -camPos.z) + 1f;
            if (camPos.y < ground) camPos.y = ground;
            var look = _chaseTarget + Vector3.up * 0.5f;
            if ((look - camPos).sqrMagnitude < 1e-6f) look = camPos + Quaternion.Euler(0f, _chaseYaw, 0f) * Vector3.forward;
            Cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(look - camPos, Vector3.up));
        }

        Vector3 HikerHead()
        {
            _hiker.Eye(out var eye, out _);
            return eye;
        }

        /// <summary>Rapproche la caméra de la cible quand le relief, un arbre ou un bâtiment s'interpose : la distance
        /// est réduite vite (0,15 s) et rétablie lentement (1,2 s) ; jamais moins de 15 % de la distance voulue.</summary>
        Vector3 Clearance(Vector3 target, Vector3 camPos, float dt)
        {
            float f = ClearFraction(target, camPos);
            _camClear = Mathf.Lerp(_camClear, f, 1f - Mathf.Exp(-Mathf.Max(dt, 0f) / ClearTauS));
            // Jamais plus près que OrbitMinDistM (la tête reste dans le champ) : la fraction minimale suit la distance voulue.
            float full = Vector3.Distance(target, camPos);
            float minFrac = Mathf.Max(0.15f, full > 1e-3f ? Mathf.Min(1f, OrbitMinDistM / full) : 1f);
            return target + (camPos - target) * Mathf.Clamp(_camClear, minFrac, 1f);
        }

        /// <summary>Fraction (0..1) du segment cible → caméra avant le premier relief ou obstacle (arbres, bâtiments,
        /// rochers, personnages). Relief : échantillonné ; obstacles : balayage de la simulation (sphère de 0,3 m).</summary>
        float ClearFraction(Vector3 target, Vector3 camPos)
        {
            float frac = 1f;
            const int samples = 16;
            for (int i = 1; i <= samples; i++)
            {
                float f = i / (float)samples;
                var p = Vector3.Lerp(target, camPos, f);
                if (p.y < Region.GroundAt(p.x, -p.z) + 0.6f)
                {
                    frac = (i - 1) / (float)samples;
                    break;
                }
            }
            if (!_camAloft && _obstacles.SweepSphere(Conv.ToSim(target), Conv.ToSim(camPos), 0.3f, out float t, out _))
                frac = Mathf.Min(frac, Mathf.Max(0f, t - 0.03f));
            return frac;
        }

        /// <summary>Caméra en orbite : regarde `target` depuis `dist` m dans la direction `yaw`/`pitch`,
        /// sans passer sous le relief.</summary>
        void Orbit(Vector3 target, float yawDeg, float pitchDeg, float dist, float dt)
        {
            var look = Quaternion.Euler(-pitchDeg, yawDeg, 0f);
            var camPos = Clearance(target, target - look * Vector3.forward * dist, dt);
            float ground = Region.GroundAt(camPos.x, -camPos.z) + 0.5f;
            if (camPos.y < ground) camPos.y = ground;
            _camDistNow = Vector3.Distance(camPos, target);
            Cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(target - camPos));
        }

        /// <summary>Hauteur du sol (monde Unity, en x et z) : le relief de la région, celui de la simulation.</summary>
        float GroundHeightAt(float x, float z) => Region.GroundAt(x, -z);

        /// <summary>Remet la voile dans le sac (état de la simulation) : départ, téléportation, ou retour à pied
        /// alors que la voile était encore étalée. Sans cela, un « Partir de… » voile étalée laissait la simulation en
        /// « étalée / au sol » et tout étalage suivant était refusé.
        /// Les suspentes ne sont construites que par PrepareLaunch (sinon Step lit des lignes nulles).</summary>
        void WingBackInBag()
        {
            Parapente.PackAway(Walker.Position);
        }

        void DestroyWing()
        {
            if (_fp != null)
            {
                _fp.enabled = false;
                _fp.Target = null;
            }
            if (_wing != null)
            {
                Kill(_wing.gameObject);
                _wing = null;
            }
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
