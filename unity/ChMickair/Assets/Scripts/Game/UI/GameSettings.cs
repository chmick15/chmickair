using System;
using ChMickair.Game;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Réglages joueur (comme game/src/core/settings.gd) : vitesse de marche, fatigue, langue, qualité,
// sac, pilotage accessible, incidents, volume du vario, météo. Enregistrés dans PlayerPrefs.
namespace ChMickair.Game.UI
{
    public static class GameSettings
    {
        /// <summary>Multiplicateurs de vitesse de marche : réaliste, rapide, express (Godot : WALK_SPEEDS).</summary>
        public static readonly float[] WalkSpeeds = { 1f, 3f, 8f };
        /// <summary>Préréglages graphiques (v20), dans l'ordre du sélecteur : Auto, Bas, Moyen, Haut, Ultra.</summary>
        public static readonly string[] QualityKeys = { "QUALITY_AUTO", "QUALITY_LOW", "QUALITY_MEDIUM", "QUALITY_HIGH", "QUALITY_ULTRA" };
        public const int PresetAuto = 0, PresetLow = 1, PresetMedium = 2, PresetHigh = 3, PresetUltra = 4;
        /// <summary>Limites d'images par seconde proposées (v20) : illimitée, 30, 60, 120. Sans effet avec le VSync.</summary>
        public static readonly int[] FpsLimits = { -1, 30, 60, 120 };
        /// <summary>Résolutions de fenêtre proposées (v20) ; la première est celle par défaut.</summary>
        public static readonly Vector2Int[] WindowSizes = { new Vector2Int(1600, 900), new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) };

        /// <summary>Ce que règle un préréglage graphique (v20). Sky : index de SkyQuality (0 bas … 3 ultra).</summary>
        public struct GfxPreset
        {
            public float RenderScale, ShadowDistance, NearRadius, MidRadius, FarRadius;
            public int Cascades, ShadowRes, Msaa, Sky;
            public bool ForestShadows, Smaa, Bloom;
        }

        /// <summary>Préréglages, index = preset (0 non utilisé : Auto prend celui du GPU). Haut = valeurs par défaut du projet.</summary>
        static readonly GfxPreset[] Presets =
        {
            default,
            new GfxPreset { RenderScale = 0.5f,  ShadowDistance = 250f,  Cascades = 2, ShadowRes = 1024, ForestShadows = false, Msaa = 1, Smaa = false, Sky = 0, Bloom = false, NearRadius = 90f,  MidRadius = 220f, FarRadius = 600f },
            new GfxPreset { RenderScale = 0.75f, ShadowDistance = 450f,  Cascades = 2, ShadowRes = 2048, ForestShadows = true,  Msaa = 1, Smaa = true,  Sky = 1, Bloom = true,  NearRadius = 130f, MidRadius = 320f, FarRadius = 850f },
            new GfxPreset { RenderScale = 1f,    ShadowDistance = 700f,  Cascades = 3, ShadowRes = 2048, ForestShadows = true,  Msaa = 1, Smaa = true,  Sky = 2, Bloom = true,  NearRadius = 170f, MidRadius = 420f, FarRadius = 1100f },
            new GfxPreset { RenderScale = 1f,    ShadowDistance = 1000f, Cascades = 4, ShadowRes = 4096, ForestShadows = true,  Msaa = 4, Smaa = false, Sky = 3, Bloom = true,  NearRadius = 220f, MidRadius = 520f, FarRadius = 1400f },
        };
        /// <summary>Heures de départ proposées ; −1 = heure du préréglage.</summary>
        public static readonly float[] Hours = { -1f, 10f, 12f, 14f, 16f };
        /// <summary>Vitesse du temps (v29) : figée, réelle (×1), ×10, ×30, ×60. L'index 1 (réel) est le défaut.</summary>
        public static readonly float[] ClockMults = { 0f, 1f, 10f, 30f, 60f };

        /// <summary>Tout changement de réglage (sauf la langue, qui a son propre événement dans Loc).</summary>
        public static event Action Changed;

        static bool _loaded;
        static int _walk, _bag, _wxIndex = 1, _wxSeed = 1;
        static bool _fatigue = true, _accessible, _incidents = true;
        static int _clock = 1;                                        // vitesse du temps : index de ClockMults (v29)
        static float _vario = 0.8f, _wxHour = -1f, _sens = 1f;
        static int _textScale;                                        // taille du texte : 0 100 %, 1 125 %, 2 150 % (v20)
        static bool _reduceFx;                           // réduire les effets, palette daltonienne (v20)
        static float _master = 1f, _ambience = 1f, _sinkAlarm = ChMickair.Sim.Audio.VarioLaw.SinkAlarmDefault;
        static bool _gameMusic = true;                                // musique d'accompagnement : ALLUMÉE par défaut (décision client du 2026-12-14)
        static int _gameMusicTrack;                                   // 0 = Automatique, sinon index dans MusicChoice.Tracks
        static float _gameMusicVol = 0.5f;                            // son de la musique d'accompagnement (v25)
        static bool _windKmh = true;                                  // vitesse du vent : km/h (défaut) ou m/s
        static int _hud;                                              // interface en vol : 0 complète, 1 réduite, 2 immersion (v17)
        static int _thermViz;                                         // chantier 5 (P7) : visualisation des colonnes en vol (ThermalVizMode), local
        static bool _miniMap = true, _miniNorth;                     // v22 : mini-carte à pied (J) ; nord en haut (sinon : selon le regard)
        static bool _ips;                                             // ligne IPS / qualité en bas à gauche (masquée par défaut)
        static float _headMotion = 0.7f;
        static bool _visorEdge = true;
        static float _fpFov = ChMickair.Sim.PilotPosture.DefaultFovDeg;                                   // champ de vision horizontal de la 1re personne (75 à 120°)
        static int _brakeCap = KeyDosage.DefaultBrakePct, _speedbarCap = KeyDosage.DefaultSpeedbarPct;   // v33 : plafonds clavier (%)
        static float _stickSens = 1f;                                 // v33 : sensibilité du regard au stick droit (0,5 à 2)
        static int _gfx, _autoPreset = -1;                            // préréglage graphique (0 auto … 4 ultra) ; auto résolu au premier besoin (v20)
        static int _res, _fps;                                        // taille de fenêtre (index WindowSizes), limite d'IPS (index FpsLimits)
        static bool _fullscreen, _vsync = true;                       // plein écran (fenêtre plein écran native), synchronisation verticale
        static int _viewHike = 2, _viewGlider = 0;   // vue choisie par mode : 0 1re personne, 1 poursuite, 2 3e personne
        static float _pilotKg = ChMickair.Sim.GearLoadout.DefaultPilotKg;   // poids du pilote nu (kg), pour la PTV (v18)
        /// <summary>Poids du pilote nu proposé dans Réglages (kg) : 55 à 110, par pas de 5.</summary>
        public const int PilotKgMin = 55, PilotKgStep = 5, PilotKgCount = 12;

        /// <summary>Sensibilité du regard à la souris (multiplicateur, 0,5 à 2).</summary>
        public static float LookSensitivity { get { Load(); return _sens; } }
        /// <summary>v33 : sensibilité du regard au stick droit (et au clavier de regard), 0,5 à 2 ; à côté de la souris.</summary>
        public static float StickLookSensitivity { get { Load(); return _stickSens; } }
        /// <summary>v33 : plafond du frein symétrique (S) au clavier, en % (20 à 100 par paliers de 10 ; 60 par défaut).</summary>
        public static int BrakeCapPct { get { Load(); return _brakeCap; } }
        /// <summary>v33 : plafond de l'accélérateur au clavier, en % (20 à 100 ; 100 par défaut, Alt + molette).</summary>
        public static int SpeedbarCapPct { get { Load(); return _speedbarCap; } }
        /// <summary>Taille du texte de l'interface (index 0 à 2 : 100, 125, 150 %), v20.</summary>
        public static int TextScaleIndex { get { Load(); return _textScale; } }
        /// <summary>Facteur de taille du texte (1, 1,25 ou 1,5).</summary>
        public static float TextScale => AccessRules.TextScale(TextScaleIndex);
        /// <summary>Réduire les effets (v20) : bloom et éblouissement du soleil atténués.</summary>
        public static bool ReduceEffects { get { Load(); return _reduceFx; } }
        /// <summary>Vue mémorisée pour la marche (glider = false) ou le vol (glider = true).</summary>
        public static int ViewMode(bool glider) { Load(); return glider ? _viewGlider : _viewHike; }

        public static int WalkSpeedIndex { get { Load(); return _walk; } }
        public static bool Fatigue { get { Load(); return _fatigue; } }
        /// <summary>Préréglage choisi : 0 Auto, 1 Bas, 2 Moyen, 3 Haut, 4 Ultra (v20 ; 0 à 3 avant : anciennes valeurs non reprises).</summary>
        public static int QualityMode { get { Load(); return _gfx; } }
        /// <summary>Préréglage effectif (1 à 4) : celui du choix, ou celui du GPU pour Auto.</summary>
        public static int EffectivePreset
        {
            get
            {
                Load();
                if (_gfx != PresetAuto) return _gfx;
                if (_autoPreset < 0) _autoPreset = ChooseAutoPreset();
                return _autoPreset;
            }
        }
        /// <summary>Réglages du préréglage effectif (ombres, anticrénelage, forêt, nuages, bloom, échelle de rendu).</summary>
        public static GfxPreset Gfx => Presets[EffectivePreset];
        public static bool VSync { get { Load(); return _vsync; } }
        public static int FpsIndex { get { Load(); return _fps; } }
        public static int WindowIndex { get { Load(); return _res; } }
        public static bool Fullscreen { get { Load(); return _fullscreen; } }

        /// <summary>Préréglage « Auto » : selon la mémoire de la carte graphique (SystemInfo). Moins de 2 Go : Bas ; moins de
        /// 4 Go : Moyen ; sinon Haut. Ultra n'est jamais choisi automatiquement.</summary>
        public static int ChooseAutoPreset()
        {
            int mem = SystemInfo.graphicsMemorySize;
            if (mem < 2048) return PresetLow;
            if (mem < 4096) return PresetMedium;
            return PresetHigh;
        }
        public static int BagMode { get { Load(); return _bag; } }              // 0 simple, 1 limité à 16 kg
        public static bool AccessibleFlight { get { Load(); return _accessible; } }
        public static bool Incidents { get { Load(); return _incidents; } }
        public static float VarioVolume { get { Load(); return _vario; } }

        /// <summary>Poids du pilote nu (kg), sans voile ni équipement : entre dans la masse en vol et la plage de PTV.</summary>
        public static float PilotKg { get { Load(); return _pilotKg; } }

        /// <summary>Index du réglage de poids du pilote (0 = PilotKgMin) pour le sélecteur de Réglages.</summary>
        public static int PilotKgIndex => Mathf.Clamp(Mathf.RoundToInt((PilotKg - PilotKgMin) / PilotKgStep), 0, PilotKgCount - 1);

        public static void SetPilotKgIndex(int i)
        {
            Load();
            int kg = PilotKgMin + PilotKgStep * Mathf.Clamp(i, 0, PilotKgCount - 1);
            if (Mathf.Approximately(_pilotKg, kg)) return;
            _pilotKg = kg;
            PlayerPrefs.SetFloat("cm.pilotkg", kg);
            Changed?.Invoke();
        }
        /// <summary>Volume général (0 à 1, 100 % par défaut, niveau d'avant) : tous les sons du jeu.</summary>
        public static float MasterVolume { get { Load(); return _master; } }
        /// <summary>Volume de l'ambiance (0 à 1 ; 1 = niveau d'origine, souffle d'altitude et oiseaux).</summary>
        public static float AmbienceVolume { get { Load(); return _ambience; } }
        /// <summary>Seuil de la tonalité de chute (m/s, négatif) : −2,5 par défaut, réglable entre −4 et −1,5.</summary>
        public static float SinkAlarm { get { Load(); return _sinkAlarm; } }
        /// <summary>Vitesse du vent affichée en km/h (vrai, défaut) ou en m/s.</summary>
        public static bool WindKmh { get { Load(); return _windKmh; } }
        public static int WeatherIndex { get { Load(); return _wxIndex; } }
        public static float WeatherHour { get { Load(); return _wxHour; } }
        /// <summary>Vitesse du temps (index de ClockMults) et sa valeur (0 = figé).</summary>
        public static int ClockIndex { get { Load(); return _clock; } }
        public static float ClockMult => ClockMults[ClockIndex];
        /// <summary>L'heure avance-t-elle (vitesse non nulle) ? Remplace l'ancien réglage « Météo qui évolue » (v29).</summary>
        public static bool WeatherDynamic => ClockIndex > 0;
        public static int WeatherSeed { get { Load(); return _wxSeed; } }

        /// <summary>Interface en vol (v17) : 0 complète, 1 réduite (vario et aide minimale), 2 immersion (alertes et invites seulement).</summary>
        public const int HudFull = 0, HudReduced = 1, HudImmersion = 2;
        /// <summary>Interface imposée par une leçon de l'école (leçons 1 à 6 : réduite, v18). Null : le réglage du joueur. Non sauvegardée.</summary>
        public static int? HudOverride;
        /// <summary>Interface en vigueur (la leçon l'emporte sur le réglage du joueur).</summary>
        public static int HudMode { get { Load(); return HudOverride ?? _hud; } }
        /// <summary>Réglage du joueur, sans la leçon : le menu Réglages l'affiche.</summary>
        public static int HudSetting { get { Load(); return _hud; } }
        /// <summary>Ligne IPS et qualité (coin bas gauche) : masquée par défaut.</summary>
        public static bool ShowIps { get { Load(); return _ips; } }
        /// <summary>Chantier 5 (P7) : visualisation des colonnes de thermique en vol (Aucune, Marqueurs, Colonnes, Complet). Réglage
        /// local, jamais transmis en multijoueur ; il ne change aucun calcul de vol ni la musique.</summary>
        public static ChMickair.Sim.ThermalVizMode ThermalViz { get { Load(); return ChMickair.Sim.ThermalVizPolicy.Clamp(_thermViz); } }
        /// <summary>Mini-carte à pied (v22) : visible dans le coin du HUD (touche J).</summary>
        public static bool MiniMapOn { get { Load(); return _miniMap; } }
        /// <summary>Mini-carte : nord en haut (faux : la carte tourne selon le regard du joueur).</summary>
        public static bool MiniMapNorth { get { Load(); return _miniNorth; } }
        /// <summary>Champ de vision horizontal de la 1re personne, en degrés (75 à 120, 100 par défaut).</summary>
        public static float FirstPersonFov { get { Load(); return _fpFov; } }

        public static float WalkSpeedMult => WalkSpeeds[WalkSpeedIndex];

        /// <summary>Échelle de rendu 3D (le HUD reste net) : celle du préréglage (Bas 50 %, Moyen 75 %, Haut et Ultra 100 %).
        /// En Auto, elle est multipliée par le facteur de la qualité auto (TickAutoQuality, 100 % au départ).</summary>
        public static float RenderScale => Gfx.RenderScale * (QualityMode == PresetAuto ? _autoScale : 1f);

        // Qualité auto (v19) : si les images passent sous 45 IPS pendant 3 s, l'échelle de rendu baisse par paliers de 0,15
        // (jusqu'à 0,7) ; elle remonte d'un palier après 6 s au-dessus de 58 IPS. Mesure lissée, images trop longues ignorées.
        public const float AutoScaleMin = 0.7f, AutoScaleStep = 0.15f, AutoSlowIps = 45f, AutoFastIps = 58f;
        const float AutoDownAfter = 3f, AutoUpAfter = 6f, AutoHitchS = 0.25f;
        static float _autoScale = 1f, _ipsAvg = 60f, _slowT, _fastT;

        /// <summary>Échelle de rendu choisie par la qualité auto (1 = pleine résolution).</summary>
        public static float AutoRenderScale => _autoScale;

        /// <summary>Appelée à chaque image (temps réel) : suit la fluidité et règle l'échelle de rendu en qualité « auto ».</summary>
        public static void TickAutoQuality(float dtUnscaled)
        {
            // Une image de plus de 0,25 s (chargement, fenêtre cachée) n'est pas une baisse durable : elle est ignorée.
            if (dtUnscaled <= 0f || dtUnscaled > AutoHitchS) return;
            _ipsAvg = Mathf.Lerp(_ipsAvg, 1f / dtUnscaled, Mathf.Clamp01(dtUnscaled / 1.5f));
            if (QualityMode != 0) { _slowT = 0f; _fastT = 0f; return; }
            if (_ipsAvg < AutoSlowIps)
            {
                _fastT = 0f;
                _slowT += dtUnscaled;
                if (_slowT >= AutoDownAfter && _autoScale > AutoScaleMin + 0.001f)
                {
                    _autoScale = Mathf.Max(AutoScaleMin, _autoScale - AutoScaleStep);
                    _slowT = 0f;
                    ApplyPipeline();
                }
            }
            else if (_ipsAvg > AutoFastIps && _autoScale < 1f)
            {
                _slowT = 0f;
                _fastT += dtUnscaled;
                if (_fastT >= AutoUpAfter)
                {
                    _autoScale = Mathf.Min(1f, _autoScale + AutoScaleStep);
                    _fastT = 0f;
                    ApplyPipeline();
                }
            }
            else { _slowT = 0f; _fastT = 0f; }
        }

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _walk = Clamp(PlayerPrefs.GetInt("cm.walk", 0), 0, 2);
            _fatigue = PlayerPrefs.GetInt("cm.fatigue", 1) == 1;
            _gfx = Clamp(PlayerPrefs.GetInt("cm.gfx", PresetAuto), 0, PresetUltra);
            _res = Clamp(PlayerPrefs.GetInt("cm.res", 0), 0, WindowSizes.Length - 1);
            _fps = Clamp(PlayerPrefs.GetInt("cm.fps", 0), 0, FpsLimits.Length - 1);
            _fullscreen = PlayerPrefs.GetInt("cm.full", 0) == 1;
            _vsync = PlayerPrefs.GetInt("cm.vsync", 1) == 1;
            _bag = Clamp(PlayerPrefs.GetInt("cm.bag", 0), 0, 1);
            _accessible = PlayerPrefs.GetInt("cm.accessible", 0) == 1;
            _incidents = PlayerPrefs.GetInt("cm.incidents", 1) == 1;
            _vario = PlayerPrefs.GetFloat("cm.vario", 0.8f);
            _master = Mathf.Clamp01(PlayerPrefs.GetFloat("cm.master", 1f));
            _ambience = Mathf.Clamp01(PlayerPrefs.GetFloat("cm.ambience", 1f));
            // Allumée par défaut ; un joueur qui l'avait éteinte explicitement (ancienne clé cm.gmusic, écrite seulement à un choix) la garde éteinte.
            _gameMusic = ChMickair.Sim.Audio.MusicChoice.MusicOn(PlayerPrefs.HasKey("cm.gmusic2"), PlayerPrefs.GetInt("cm.gmusic2", 1) == 1,
                                                                PlayerPrefs.HasKey("cm.gmusic"), PlayerPrefs.GetInt("cm.gmusic", 0) == 1);
            _gameMusicTrack = Clamp(PlayerPrefs.GetInt("cm.gmusictrack", 0), 0, ChMickair.Sim.Audio.MusicChoice.Count - 1);
            _gameMusicVol = Mathf.Clamp01(PlayerPrefs.GetFloat("cm.gmusicvol", 0.5f));
            _sinkAlarm = ChMickair.Sim.Audio.VarioLaw.ClampSinkAlarm(PlayerPrefs.GetFloat("cm.sinkalarm", ChMickair.Sim.Audio.VarioLaw.SinkAlarmDefault));
            _wxIndex = Clamp(PlayerPrefs.GetInt("cm.wx", DefaultWeatherIndex()), 0, WeatherPreset.All().Count - 1);
            _wxHour = PlayerPrefs.GetFloat("cm.wxhour", -1f);
            // Vitesse du temps (v29) ; une ancienne option « météo qui évolue » éteinte donne « figé ».
            _clock = Clamp(PlayerPrefs.HasKey("cm.clock") ? PlayerPrefs.GetInt("cm.clock", 1)
                                                          : (PlayerPrefs.GetInt("cm.wxdyn", 1) == 1 ? 1 : 0), 0, ClockMults.Length - 1);
            _wxSeed = PlayerPrefs.GetInt("cm.wxseed", 1);
            _sens = Mathf.Clamp(PlayerPrefs.GetFloat("cm.sens", 1f), 0.5f, 2f);
            _stickSens = Mathf.Clamp(PlayerPrefs.GetFloat("cm.stick_sens", 1f), 0.5f, 2f);
            _brakeCap = KeyDosage.Snap(PlayerPrefs.GetInt("cm.brakecap", KeyDosage.DefaultBrakePct));
            _speedbarCap = KeyDosage.Snap(PlayerPrefs.GetInt("cm.speedcap", KeyDosage.DefaultSpeedbarPct));
            _textScale = Clamp(PlayerPrefs.GetInt("cm.textscale", 0), 0, AccessRules.TextScales.Length - 1);
            _reduceFx = PlayerPrefs.GetInt("cm.reducefx", 0) == 1;
            _windKmh = PlayerPrefs.GetInt("cm.windkmh", 1) == 1;
            _viewHike = Clamp(PlayerPrefs.GetInt("cm.view.hike", 2), 0, 2);
            _viewGlider = Clamp(PlayerPrefs.GetInt("cm.view.glider", 0), 0, 2);
            _hud = Clamp(PlayerPrefs.GetInt("cm.hud", 0), 0, 2);
            _ips = PlayerPrefs.GetInt("cm.ips", 0) == 1;
            _thermViz = (int)ChMickair.Sim.ThermalVizPolicy.Clamp(PlayerPrefs.GetInt(ChMickair.Sim.ThermalVizPolicy.PrefKey, 0));
            _miniMap = PlayerPrefs.GetInt("cm.minimap", 1) == 1;
            _miniNorth = PlayerPrefs.GetInt("cm.minimap_north", 0) == 1;
            _fpFov = Mathf.Clamp(PlayerPrefs.GetFloat("cm.fpfov", ChMickair.Sim.PilotPosture.DefaultFovDeg), 75f, 120f);
            // Vue pilote aux vrais yeux (24/12/2026) : l'ancien défaut enregistré (110°) passe une fois au nouveau ; un choix différent du joueur est gardé.
            if (PlayerPrefs.GetInt("cm.fpfov.v", 1) < 2)
            {
                if (Mathf.Abs(_fpFov - 110f) < 0.01f) { _fpFov = ChMickair.Sim.PilotPosture.DefaultFovDeg; PlayerPrefs.SetFloat("cm.fpfov", _fpFov); }
                PlayerPrefs.SetInt("cm.fpfov.v", 2);
            }
            _visorEdge = PlayerPrefs.GetInt("cm.visoredge", 1) == 1;
            _headMotion = Mathf.Clamp01(PlayerPrefs.GetFloat("cm.headmotion", 0.7f));
            _pilotKg = Mathf.Clamp(PlayerPrefs.GetFloat("cm.pilotkg", ChMickair.Sim.GearLoadout.DefaultPilotKg), PilotKgMin, PilotKgMin + PilotKgStep * (PilotKgCount - 1));
            Loc.LangIndex = Clamp(PlayerPrefs.GetInt("cm.lang", Loc.LangIndex), 0, 2);
        }

        /// <summary>Météo par défaut : « Journée de cross » ; au premier lancement (aucune sauvegarde), le calme (le plus doux),
        /// mémorisé pour les lancements suivants.</summary>
        static int DefaultWeatherIndex()
        {
            if (!PlayerInventory.FirstLaunch) return 1;
            int calm = WeatherPreset.All().FindIndex(p => p.Id == "calm");
            if (calm < 0) return 1;
            PlayerPrefs.SetInt("cm.wx", calm);
            return calm;
        }

        /// <summary>Mémorise la vue choisie pour le mode (sans événement : c'est la caméra qui la lit).</summary>
        public static void SetViewMode(bool glider, int view)
        {
            Load();
            view = Clamp(view, 0, 2);
            if (glider)
            {
                _viewGlider = view;
                PlayerPrefs.SetInt("cm.view.glider", view);
            }
            else
            {
                _viewHike = view;
                PlayerPrefs.SetInt("cm.view.hike", view);
            }
        }

        /// <summary>Taille du texte (index 0 à 2) : l'interface entière suit, tout de suite (UiKit.ApplyTextScale).</summary>
        public static void SetTextScaleIndex(int i)
        {
            Load();
            int v = Clamp(i, 0, AccessRules.TextScales.Length - 1);
            if (_textScale == v && PlayerPrefs.HasKey("cm.textscale")) return;
            _textScale = v;
            PlayerPrefs.SetInt("cm.textscale", v);
            UiKit.ApplyTextScale();
            Changed?.Invoke();
        }

        public static void SetReduceEffects(bool on) { Load(); StoreBool(ref _reduceFx, on, "cm.reducefx"); }

        public static void SetLookSensitivity(float v)
        {
            Load();
            v = Mathf.Clamp(v, 0.5f, 2f);
            if (Mathf.Approximately(_sens, v)) return;
            _sens = v;
            PlayerPrefs.SetFloat("cm.sens", v);
            Changed?.Invoke();
        }

        public static void SetStickLookSensitivity(float v)
        {
            Load();
            v = Mathf.Clamp(v, 0.5f, 2f);
            if (Mathf.Approximately(_stickSens, v)) return;
            _stickSens = v;
            PlayerPrefs.SetFloat("cm.stick_sens", v);
            Changed?.Invoke();
        }

        /// <summary>v33 : règle le plafond du frein S (palier de 10 %, borné).</summary>
        public static void SetBrakeCapPct(int pct)
        {
            Load();
            int v = KeyDosage.Snap(pct);
            if (v == _brakeCap) return;
            _brakeCap = v;
            PlayerPrefs.SetInt("cm.brakecap", v);
            Changed?.Invoke();
        }

        /// <summary>v33 : règle le plafond de l'accélérateur au clavier (palier de 10 %, borné).</summary>
        public static void SetSpeedbarCapPct(int pct)
        {
            Load();
            int v = KeyDosage.Snap(pct);
            if (v == _speedbarCap) return;
            _speedbarCap = v;
            PlayerPrefs.SetInt("cm.speedcap", v);
            Changed?.Invoke();
        }

        public static void SetHudMode(int m) { Load(); Store(ref _hud, Clamp(m, 0, 2), "cm.hud"); }
        public static void SetThermalViz(int m) { Load(); Store(ref _thermViz, (int)ChMickair.Sim.ThermalVizPolicy.Clamp(m), ChMickair.Sim.ThermalVizPolicy.PrefKey); }
        public static void SetShowIps(bool on) { Load(); StoreBool(ref _ips, on, "cm.ips"); }
        public static void SetMiniMapOn(bool on) { Load(); StoreBool(ref _miniMap, on, "cm.minimap"); }
        public static void SetMiniMapNorth(bool on) { Load(); StoreBool(ref _miniNorth, on, "cm.minimap_north"); }
        /// <summary>Bord du casque ou des lunettes à la limite du champ, en vue pilote (lot 4) ; visible par défaut.</summary>
        public static bool VisorEdge { get { Load(); return _visorEdge; } }
        public static void SetVisorEdge(bool on) { Load(); StoreBool(ref _visorEdge, on, "cm.visoredge"); }
        /// <summary>Mouvements de la tête en vue pilote (lot 2), 0 à 1 ; 0,7 par défaut.</summary>
        public static float HeadMotion { get { Load(); return _headMotion; } }
        /// <summary>Intensité appliquée : nulle quand « Réduire les effets » est actif.</summary>
        public static float HeadMotionActive => ReduceEffects ? 0f : HeadMotion;
        public static void SetHeadMotion(float v)
        {
            Load();
            v = Mathf.Clamp01(v);
            if (Mathf.Approximately(_headMotion, v)) return;
            _headMotion = v;
            PlayerPrefs.SetFloat("cm.headmotion", v);
            Changed?.Invoke();
        }

        public static void SetFirstPersonFov(float v)
        {
            Load();
            v = Mathf.Clamp(v, 75f, 120f);
            if (Mathf.Approximately(_fpFov, v)) return;
            _fpFov = v;
            PlayerPrefs.SetFloat("cm.fpfov", v);
            Changed?.Invoke();
        }

        public static void SetWalkSpeed(int i) { Load(); Store(ref _walk, Clamp(i, 0, 2), "cm.walk"); }
        public static void SetFatigue(bool on) { Load(); StoreBool(ref _fatigue, on, "cm.fatigue"); }
        /// <summary>Préréglage graphique : 0 Auto, 1 Bas, 2 Moyen, 3 Haut, 4 Ultra (v20).</summary>
        public static void SetQuality(int i) { Load(); Store(ref _gfx, Clamp(i, PresetAuto, PresetUltra), "cm.gfx"); }

        /// <summary>Taille de la fenêtre (index WindowSizes, v20), appliquée tout de suite.</summary>
        public static void SetWindowIndex(int i)
        {
            Load();
            int v = Clamp(i, 0, WindowSizes.Length - 1);
            if (_res == v && PlayerPrefs.HasKey("cm.res")) return;
            _res = v;
            PlayerPrefs.SetInt("cm.res", v);
            ApplyWindow();
            Changed?.Invoke();
        }

        /// <summary>Plein écran (fenêtre plein écran à la résolution de l'écran) ou fenêtré (v20).</summary>
        public static void SetFullscreen(bool on)
        {
            Load();
            if (_fullscreen == on) return;
            _fullscreen = on;
            PlayerPrefs.SetInt("cm.full", on ? 1 : 0);
            ApplyWindow();
            Changed?.Invoke();
        }

        /// <summary>Synchronisation verticale (v20) : évite la déchirure ; la limite d'images n'agit pas avec elle.</summary>
        public static void SetVSync(bool on)
        {
            Load();
            if (_vsync == on) return;
            _vsync = on;
            PlayerPrefs.SetInt("cm.vsync", on ? 1 : 0);
            ApplyDisplay();
            Changed?.Invoke();
        }

        /// <summary>Limite d'images par seconde (index FpsLimits, v20) ; sans effet tant que le VSync est actif.</summary>
        public static void SetFpsIndex(int i)
        {
            Load();
            int v = Clamp(i, 0, FpsLimits.Length - 1);
            if (_fps == v) return;
            _fps = v;
            PlayerPrefs.SetInt("cm.fps", v);
            ApplyDisplay();
            Changed?.Invoke();
        }
        public static void SetBag(int i) { Load(); Store(ref _bag, Clamp(i, 0, 1), "cm.bag"); }
        public static void SetWindKmh(bool on) { Load(); StoreBool(ref _windKmh, on, "cm.windkmh"); }

        /// <summary>Unité des vitesses (v20) : « Unité des vitesses » des Réglages, appliquée au sol, à l'air et au vent.
        /// Le vario reste en m/s, les altitudes en m.</summary>
        public static string SpeedUnit => ChMickair.Sim.TextFormat.SpeedUnit(WindKmh);

        /// <summary>Valeur numérique d'une vitesse (m/s en entrée) dans l'unité choisie : km/h entiers (kmhDigits = 0), ou m/s à 0,1 près.</summary>
        public static string SpeedNumber(float ms, int kmhDigits = 0) => ChMickair.Sim.TextFormat.SpeedNumber(ms, WindKmh, Loc.Code, kmhDigits);

        /// <summary>Vitesse complète dans l'unité choisie : « 12 km/h » ou « 3,4 m/s ».</summary>
        public static string SpeedText(float ms, int kmhDigits = 0) => ChMickair.Sim.TextFormat.Speed(ms, WindKmh, Loc.Code, kmhDigits);
        public static void SetAccessible(bool on) { Load(); StoreBool(ref _accessible, on, "cm.accessible"); }
        public static void SetIncidents(bool on) { Load(); StoreBool(ref _incidents, on, "cm.incidents"); }
        public static void SetVarioVolume(float v)
        {
            Load();
            v = Mathf.Clamp01(v);
            if (Mathf.Approximately(_vario, v)) return;
            _vario = v;
            PlayerPrefs.SetFloat("cm.vario", v);
            Changed?.Invoke();
        }

        public static void SetMasterVolume(float v)
        {
            Load();
            v = Mathf.Clamp01(v);
            if (Mathf.Approximately(_master, v)) return;
            _master = v;
            PlayerPrefs.SetFloat("cm.master", v);
            Changed?.Invoke();
        }

        public static void SetAmbienceVolume(float v)
        {
            Load();
            v = Mathf.Clamp01(v);
            if (Mathf.Approximately(_ambience, v)) return;
            _ambience = v;
            PlayerPrefs.SetFloat("cm.ambience", v);
            Changed?.Invoke();
        }

        /// <summary>Musique d'accompagnement en vol, à pied, à vélo et au sol (v25) : allumée par défaut depuis le 2026-12-14.</summary>
        public static bool GameMusic { get { Load(); return _gameMusic; } }
        /// <summary>Choix « Musique » (Réglages > Son) : 0 = Automatique, sinon une piste (MusicChoice.Tracks).</summary>
        public static int GameMusicTrackIndex { get { Load(); return _gameMusicTrack; } }
        /// <summary>Piste imposée par le joueur (null = Automatique).</summary>
        public static string GameMusicTrack => ChMickair.Sim.Audio.MusicChoice.TrackOf(GameMusicTrackIndex);

        public static void SetGameMusicTrackIndex(int i)
        {
            Load();
            int v = Clamp(i, 0, ChMickair.Sim.Audio.MusicChoice.Count - 1);
            if (v == _gameMusicTrack) return;
            _gameMusicTrack = v;
            PlayerPrefs.SetInt("cm.gmusictrack", v);
            Changed?.Invoke();
        }
        public static float GameMusicVolume { get { Load(); return _gameMusicVol; } }

        public static void SetGameMusic(bool on)
        {
            Load();
            StoreBool(ref _gameMusic, on, "cm.gmusic2");
        }

        public static void SetGameMusicVolume(float v)
        {
            Load();
            v = Mathf.Clamp01(v);
            if (Mathf.Approximately(_gameMusicVol, v)) return;
            _gameMusicVol = v;
            PlayerPrefs.SetFloat("cm.gmusicvol", v);
            Changed?.Invoke();
        }

        public static void SetSinkAlarm(float ms)
        {
            Load();
            float v = ChMickair.Sim.Audio.VarioLaw.ClampSinkAlarm(ms);
            if (Mathf.Approximately(_sinkAlarm, v)) return;
            _sinkAlarm = v;
            PlayerPrefs.SetFloat("cm.sinkalarm", v);
            Changed?.Invoke();
        }

        /// <summary>Préréglage, heure, tirage (graine) : la météo est reconstruite.</summary>
        public static void SetWeather(int index, float hour, int seed)
        {
            Load();
            _wxIndex = Clamp(index, 0, WeatherPreset.All().Count - 1);
            _wxHour = hour;
            _wxSeed = seed;
            PlayerPrefs.SetInt("cm.wx", _wxIndex);
            PlayerPrefs.SetFloat("cm.wxhour", hour);
            PlayerPrefs.SetInt("cm.wxseed", seed);
            Changed?.Invoke();
        }

        /// <summary>Vitesse du temps (index de ClockMults, v29) : appliquée tout de suite, l'heure reprend où elle est.</summary>
        public static void SetClock(int i) { Load(); Store(ref _clock, Clamp(i, 0, ClockMults.Length - 1), "cm.clock"); }

        public static void SetLanguage(int i)
        {
            Load();
            int v = Clamp(i, 0, 2);
            PlayerPrefs.SetInt("cm.lang", v);
            Loc.LangIndex = v;
        }

        /// <summary>Applique le préréglage au pipeline URP : échelle de rendu, ombres (distance, cascades, résolution) et
        /// MSAA. L'anticrénelage SMAA (caméra), la forêt, le ciel et les terrains sont réglés par ValleyBootstrap.
        /// Sans effet hors URP. N'écrit que les valeurs qui changent (la qualité auto l'appelle souvent).</summary>
        public static void ApplyPipeline()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            var g = Gfx;
            float scale = RenderScale;
            if (!Mathf.Approximately(urp.renderScale, scale)) urp.renderScale = scale;
            if (!Mathf.Approximately(urp.shadowDistance, g.ShadowDistance)) urp.shadowDistance = g.ShadowDistance;
            if (urp.shadowCascadeCount != g.Cascades) urp.shadowCascadeCount = g.Cascades;
            if (urp.mainLightShadowmapResolution != g.ShadowRes) urp.mainLightShadowmapResolution = g.ShadowRes;
            if (urp.msaaSampleCount != g.Msaa) urp.msaaSampleCount = g.Msaa;
        }

        static bool _nearShadows, _splitsKnown;
        static float _split2; static Vector2 _split3; static Vector3 _split4;
        /// <summary>Vue pilote (lot 3) : la première cascade d'ombres est réservée aux 12 premiers mètres, pour des ombres nettes sur les mains, la veste et la sellette
        /// (sinon elle couvre une cinquantaine de mètres : l'ombre d'un élévateur n'y fait pas un pixel). Même nombre de cascades, même définition.</summary>
        public static void SetNearShadows(bool on)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            if (!_splitsKnown) { _split2 = urp.cascade2Split; _split3 = urp.cascade3Split; _split4 = urp.cascade4Split; _splitsKnown = true; }
            float near = 12f / Mathf.Max(20f, urp.shadowDistance);
            if (on == _nearShadows && (!on || Mathf.Approximately(urp.cascade2Split, near))) return;
            _nearShadows = on;
            urp.cascade2Split = on ? near : _split2;
            urp.cascade3Split = on ? new Vector2(near, 0.22f) : _split3;
            urp.cascade4Split = on ? new Vector3(near, 0.11f, 0.38f) : _split4;
        }

        /// <summary>VSync et limite d'images (v20). Sans effet sur la fenêtre.</summary>
        public static void ApplyDisplay()
        {
            Load();
            QualitySettings.vSyncCount = _vsync ? 1 : 0;
            Application.targetFrameRate = _vsync ? -1 : FpsLimits[_fps];
        }

        /// <summary>Au lancement : la fenêtre n'est changée que si le joueur a choisi plein écran ou une taille (v20).</summary>
        public static void ApplyWindowIfChosen()
        {
            Load();
            if (_fullscreen || PlayerPrefs.HasKey("cm.res")) ApplyWindow();
        }

        /// <summary>Taille de fenêtre ou plein écran selon les réglages (v20).</summary>
        static void ApplyWindow()
        {
            if (_fullscreen)
            {
                var r = Screen.currentResolution;
                Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                return;
            }
            var s = WindowSizes[_res];
            Screen.SetResolution(s.x, s.y, FullScreenMode.Windowed);
        }

        static void Store(ref int field, int v, string key)
        {
            if (field == v) return;
            field = v;
            PlayerPrefs.SetInt(key, v);
            Changed?.Invoke();
        }

        static void StoreBool(ref bool field, bool v, string key)
        {
            if (field == v) return;
            field = v;
            PlayerPrefs.SetInt(key, v ? 1 : 0);
            Changed?.Invoke();
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
