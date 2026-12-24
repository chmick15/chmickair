using ChMickair.Game.UI;
using ChMickair.Sim;
using ChMickair.Sim.Audio;
using SN = System.Numerics;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// Sons du jeu. S'installe seul à l'ouverture de la scène « Vallee » (RuntimeInitializeOnLoadMethod),
// garantit un AudioListener sur la caméra du jeu, et lit l'état de la simulation via
// ValleyBootstrap.Instance (jamais de logique de simulation ici).
//
// Logique pure (testée par sim-tests/VarioAudioTests.cs) : ChMickair.Sim.Audio
//   VarioLaw / VarioSound : bips (hauteur, cadence, durée), tonalité de chute, filtre et seuils ;
//   WindLaw : volume, brillance et flottement du vent relatif, souffle ambiant selon la météo.
// Restitution : Synth / SoundBank (échantillons calculés), ProceduralTone (oscillateur en temps réel).
//
// Sources spatialisées (3e personne : au pilote ou à la voile ; 1re personne : vent à l'oreille, plus présent).
// Groupes du mixeur (Resources/Audio/ChMickairMixer.mixer) :
//   Vario      bips et tonalité de chute ; volume = « Volume du vario » (GameSettings.VarioVolume)
//   Ambiance   oiseaux, clochettes, souffle d'altitude ; volume = « Ambiance » (GameSettings.AmbienceVolume)
//   Effets     vent relatif, claquements, gonflage, pas, respiration ; niveau fixe
//   Interface  clics et notifications (GameAudio.Play) ; niveau fixe
// Volume général : AudioListener.volume (GameSettings.MasterVolume), appliqué à tous les groupes.
namespace ChMickair.Game.Audio
{
    public sealed class GameAudio : MonoBehaviour
    {
        const string SceneName = "Vallee";
        const string MixerResource = "Audio/ChMickairMixer";

        // Niveaux fixes des groupes (dB) ; l'ambiance se règle (100 % = −6 dB, niveau d'avant).
        const float EffetsDb = -3f, InterfaceDb = -4f;

        // Niveaux des sources (avant le mixeur, 0..1).
        const float BeepPeak = 0.6f, SinkPeak = 0.5f, WindLevel = 0.5f, WindAmbLevel = 0.3f, InflateLevel = 0.5f;
        const float FlapLevel = 0.6f, StepLevel = 0.7f, BreathLevel = 0.35f, BirdLevel = 0.45f, BellLevel = 0.3f, UiLevel = 0.8f;
        const float LineHumLevel = 0.16f, CreakLevel = 0.30f;   // lot 4 : vue pilote seulement, discrets sous le vent
        const float RustleLevel = 0.5f;         // v23 : froissement du pliage et de l'étalage

        const float StrideM = 0.8f;            // longueur d'un pas (m)
        const float SteepRock = 0.577f;        // tan 30° : au-delà de cette pente, les pas sonnent sur la roche
        const float FirstPersonWindBlend = 0.25f, FirstPersonWindGain = 1.25f;   // vent plus présent en 1re personne
        const float SpatialMinDist = 20f, SpatialMaxDist = 400f;                 // m : pleine force jusqu'à 20 m

        /// <summary>Instance en cours (null hors scène « Vallee »).</summary>
        public static GameAudio Instance { get; private set; }

        AudioMixer _mixer;
        Voices _fx, _canopyFx, _ambient, _ui;
        ProceduralTone _beep, _sink;
        AudioSource _wind, _windAmb, _inflate, _rustle, _lineHum;
        readonly HarnessCreak _creak = new HarnessCreak();
        float _lineVol, _flowDeg;
        AudioLowPassFilter _windLowPass;
        readonly VarioSound _vario = new VarioSound();

        float _windVol, _windAmbVol, _inflateVol, _rustleVol;
        float _flapT, _birdT, _bellT, _breathT, _stride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            // v22 : la Vallée n'est plus la première scène (écran titre) : on installe aussi à chaque chargement de scène.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryInstall(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryInstall(scene);

        static void TryInstall(Scene scene)
        {
            if (Instance != null || scene.name != SceneName) return;
            new GameObject("Sons du jeu").AddComponent<GameAudio>();
        }

        /// <summary>Sons d'interface construits d'avance (v26, écran de chargement d'une épreuve) : aucun à-coup au premier usage.</summary>
        public static void WarmUi()
        {
            foreach (UiSound s in System.Enum.GetValues(typeof(UiSound))) SoundBank.Ui(s);
        }

        /// <summary>Joue un son d'interface (sans effet hors de la scène de jeu).</summary>
        public static void Play(UiSound s)
        {
            if (Instance == null || Instance._ui == null) return;
            Instance._ui.Play(SoundBank.Ui(s), UiLevel, 1f);
        }

        static readonly ChMickair.Sim.Audio.FocusTick TickLimiter = new ChMickair.Sim.Audio.FocusTick();

        /// <summary>Tic du focus des menus (bloc 5) : très doux, niveau lié au volume des effets (volume général), muet avec
        /// « Réduire les effets », limité (écart minimal, plafond par seconde : jamais en rafale). Faux si rien n'a été joué.</summary>
        public static bool PlayFocusTick()
        {
            if (Instance == null || Instance._ui == null) return false;
            float vol = GameSettings.MasterVolume;
            if (!ChMickair.Sim.Audio.FocusTick.Enabled(GameSettings.ReduceEffects, vol)) return false;
            if (!TickLimiter.TryFire(Time.unscaledTimeAsDouble)) return false;
            Instance._ui.Play(SoundBank.Ui(UiSound.FocusTick), ChMickair.Sim.Audio.FocusTick.Level(1f), 1f);   // le volume général agit déjà (AudioListener)
            return true;
        }

        void Awake()
        {
            Instance = this;
            SoundBank.Build();
            _mixer = Resources.Load<AudioMixer>(MixerResource);
            if (_mixer == null) Debug.LogWarning("[Ch'Mickair] Mixeur de sons introuvable (Resources/" + MixerResource + ") : sons sans groupes.");

            AudioMixerGroup vario = Group("Vario"), ambiance = Group("Ambiance"), effets = Group("Effets"), ui = Group("Interface");
            _beep = ProceduralTone.Create(transform, "Vario bip", vario, VarioLaw.BaseHz, BeepPeak, 0.008f, 0.015f, 0.03f);
            _sink = ProceduralTone.Create(transform, "Vario chute", vario, VarioLaw.SinkBaseHz, SinkPeak, 0.3f, 0.3f, 0.2f);
            _wind = Loop(transform, "Vent relatif", SoundBank.Wind, effets, spatial: true);
            _windLowPass = _wind.gameObject.AddComponent<AudioLowPassFilter>();
            _windAmb = Loop(transform, "Vent d'altitude", SoundBank.Wind, ambiance, spatial: false);
            _inflate = Loop(transform, "Gonflage", SoundBank.Inflate, effets, spatial: true);
            _rustle = Loop(transform, "Froissement", SoundBank.Rustle, effets, spatial: true);
            _lineHum = Loop(transform, "Suspentes", SoundBank.LineHum, effets, spatial: false);
            _fx = new Voices(transform, "Effets", effets, 6, spatial: false);
            _canopyFx = new Voices(transform, "Claquements de voile", effets, 4, spatial: true);
            _ambient = new Voices(transform, "Ambiance", ambiance, 4, spatial: false);
            _ui = new Voices(transform, "Interface", ui, 4, spatial: false);

            ApplyMix();
            GameSettings.Changed += ApplyMix;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= ApplyMix;
            AudioListener.volume = 1f;
            if (Instance == this) Instance = null;
        }

        AudioMixerGroup Group(string name)
        {
            if (_mixer == null) return null;
            var groups = _mixer.FindMatchingGroups(name);
            return groups.Length > 0 ? groups[0] : null;
        }

        /// <summary>Réglages → son : volume général (listener), vario et ambiance (mixeur). Effets et interface fixes.</summary>
        void ApplyMix()
        {
            AudioListener.volume = Mathf.Clamp01(GameSettings.MasterVolume);
            if (_mixer == null) return;
            SetVolume("VolVario", ToDb(GameSettings.VarioVolume));
            SetVolume("VolAmbiance", ToDb(0.5f * GameSettings.AmbienceVolume));
            SetVolume("VolEffets", EffetsDb);
            SetVolume("VolInterface", InterfaceDb);
        }

        void SetVolume(string param, float db)
        {
            if (!_mixer.SetFloat(param, db)) Debug.LogWarning("[Ch'Mickair] Volume du mixeur non réglable : " + param);
        }

        static float ToDb(float v) => v <= 0.001f ? -80f : 20f * Mathf.Log10(v);

        static AudioSource Loop(Transform parent, string name, AudioClip clip, AudioMixerGroup group, bool spatial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.outputAudioMixerGroup = group;
            s.volume = 0f;
            Spatialize(s, spatial);
            s.Play();
            return s;
        }

        static void Spatialize(AudioSource s, bool spatial)
        {
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = SpatialMinDist;
            s.maxDistance = SpatialMaxDist;
        }

        void Update()
        {
            var boot = ValleyBootstrap.Instance;
            if (boot == null || boot.Hud == null || boot.Parapente == null || boot.Walker == null) return;

            // Garantie : la caméra du jeu porte un AudioListener (sinon Unity n'entend rien).
            var cam = boot.Cam;
            if (cam != null && cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            var hud = boot.Hud;
            var p = boot.Parapente;
            var walker = boot.Walker;
            bool glider = boot.CurrentMode == ValleyBootstrap.PlayMode.Glider;
            bool flying = glider && p.CurrentState == Paraglider.State.Flying;
            bool inflating = glider && p.CurrentState == Paraglider.State.Inflating;
            bool onWing = glider && (flying || inflating || p.CurrentState == Paraglider.State.Ground);
            bool testing = hud.VarioTesting;           // test du vario (menu Pilotage)
            // Le monde se tait pendant les menus et les pauses (simulation arrêtée) ; le test du vario reste audible.
            bool world = !hud.MenuOpen && !boot.Clock.Paused;
            float alt = glider ? (float)p.Altitude() : walker.Position.Y;

            var pilot = Conv.ToUnity(p.PilotWorldPosition());
            var canopy = Conv.ToUnity(p.CanopyWorldPosition());
            bool firstPerson = boot.View == ValleyBootstrap.ViewMode.First;
            var listener = cam != null ? cam.transform.position : pilot;

            // Vario de base (v19) : bips et tonalité de chute, sans achat. Le seuil de chute réglable (Réglages) est celui du
            // vario de poignet ; sans lui, le seuil d'origine.
            bool wrist = GearLoadout.HasWristVario(PlayerInventory.Shared);
            _vario.SinkAlarm = wrist ? GameSettings.SinkAlarm : VarioLaw.SinkAlarmDefault;
            if (world || testing)
                Vario(dt, testing || (flying && world), testing ? hud.VarioTestValue : (glider ? p.Vario : 0f));
            else
                Vario(0f, false, 0f);
            Air(dt, world, onWing, p, glider, firstPerson, pilot, canopy, listener);
            Ambience(dt, world, alt, boot.Weather);
            Body(dt, world, glider, inflating, p, walker);
        }

        // ------------------------------------------------------------------
        // Vario (VarioSound) : bips et tonalité de chute, restitués par ProceduralTone
        // ------------------------------------------------------------------

        /// <summary>dt = 0 : le vario ne change pas d'état (pause) ; les sons sont coupés si pas audibles.</summary>
        void Vario(float dt, bool audible, float vz)
        {
            if (dt > 0f) _vario.Step(vz, dt);
            _beep.Set(_vario.BeepHz, audible && _vario.Gate);
            _sink.Set(_vario.SinkHz, audible && _vario.Sinking);
        }

        // ------------------------------------------------------------------
        // Air : vent relatif (volume, brillance, flottement selon la vitesse air), claquements, gonflage
        // ------------------------------------------------------------------

        void Air(float dt, bool world, bool onWing, Paraglider p, bool glider, bool firstPerson,
                 Vector3 pilot, Vector3 canopy, Vector3 listener)
        {
            float air = onWing ? p.Airspeed : 0f;
            float target = (glider && world) ? WindLaw.Loudness(air, p.CollapsedFraction) * WindLevel : 0f;
            _windVol = Mathf.MoveTowards(_windVol, target, dt * 1.5f);

            // Vent relatif : au pilote en 3e personne ; à l'oreille (caméra) en 1re personne, plus présent.
            _wind.transform.position = firstPerson ? listener : pilot;
            _wind.spatialBlend = firstPerson ? FirstPersonWindBlend : 1f;
            float gain = firstPerson ? FirstPersonWindGain : 1f;
            _wind.volume = Mathf.Clamp01(_windVol * gain * WindLaw.Flutter(Time.unscaledTime, WindLaw.FlutterDepth(air)));
            _wind.pitch = WindLaw.Pitch(air);
            _windLowPass.cutoffFrequency = WindLaw.CutoffHz(air);

            // Vue pilote (lot 4) : l'oreille exposée au vent, le sifflement des suspentes, les grincements de la sellette.
            bool ears = firstPerson && glider && p.CurrentState == Paraglider.State.Flying;
            var cam = ValleyBootstrap.Instance.Cam;
            float flow = 0f;
            if (ears && cam != null)
            {
                var v = Conv.ToUnity(p.Pilot.Velocity); v.y = 0f;
                var f = cam.transform.forward; f.y = 0f;
                if (v.sqrMagnitude > 4f && f.sqrMagnitude > 0.02f) flow = Vector3.SignedAngle(f, v, Vector3.up);
            }
            _flowDeg = Mathf.MoveTowardsAngle(_flowDeg, flow, dt * 360f);
            _wind.panStereo = ears ? PilotEarLaw.Pan(_flowDeg) : 0f;
            if (ears)
            {
                _wind.volume = Mathf.Clamp01(_wind.volume * PilotEarLaw.Gain(_flowDeg));
                _windLowPass.cutoffFrequency = Mathf.Clamp(WindLaw.CutoffHz(air) * PilotEarLaw.Brightness(_flowDeg), 250f, 8000f);
            }
            _lineVol = Mathf.MoveTowards(_lineVol, ears && world ? PilotEarLaw.LineLoudness(air, p.GLoad) * LineHumLevel : 0f, dt * 0.5f);
            _lineHum.volume = _lineVol;
            _lineHum.pitch = PilotEarLaw.LinePitch(air, p.GLoad);
            if (ears && world)
            {
                float creak = _creak.Step(dt, p.GLoad, p.WeightShiftActual);
                if (creak > 0f) _fx.Play(SoundBank.Creaks[Random.Range(0, SoundBank.Creaks.Length)], CreakLevel * creak, Random.Range(0.88f, 1.12f));
            }
            else _creak.Reset();

            // Pliage et étalage (v23) : froissement doux de tissu pendant toute l'action (la voile se plie ou se déplie),
            // sans claquements : le pliage n'en produit pas. Le volume monte et descend en douceur.
            bool stowing = glider && world && (p.Stowage == Paraglider.WingStowage.Folding || p.Stowage == Paraglider.WingStowage.Spreading);
            _rustleVol = Mathf.MoveTowards(_rustleVol, stowing ? RustleLevel : 0f, dt * 1.5f);
            _rustle.transform.position = canopy;
            _rustle.volume = _rustleVol;
            _rustle.pitch = p.Stowage == Paraglider.WingStowage.Spreading ? 0.92f : 1f;

            // Claquements : la voile qui ferme donne des coups de tissu, plus forts quand elle se replie.
            // v25 : posée, crashée ou affalée au sol, la voile ne claque plus (c'était le « tac tac » en boucle : la voile
            // reste fermée sur le sol, CollapsedFraction reste haut et le claquement revenait toutes les 0,25 à 0,6 s).
            _canopyFx.MoveTo(canopy);
            _flapT -= dt;
            bool wingActive = p.CurrentState == Paraglider.State.Flying || p.CurrentState == Paraglider.State.Inflating
                              || p.CurrentState == Paraglider.State.Ground || p.CurrentState == Paraglider.State.Settling;
            if (glider && world && wingActive && !p.CanopyRestingOnGround && p.CollapsedFraction > 0.12f
                && p.Stowage == Paraglider.WingStowage.Spread && _flapT <= 0f)
            {
                _canopyFx.Play(SoundBank.Flaps[Random.Range(0, SoundBank.Flaps.Length)],
                               FlapLevel * Mathf.Clamp01(p.CollapsedFraction), Random.Range(0.9f, 1.1f));
                _flapT = Random.Range(0.25f, 0.6f);
            }

            // Gonflage : tissu qui se gonfle au sol, plus fort quand la voile prend de la vitesse.
            float inflTarget = (glider && p.CurrentState == Paraglider.State.Inflating && world)
                ? InflateLevel * Mathf.Clamp01(0.3f + Mathf.Abs(p.InflationRate) * 0.4f) : 0f;
            _inflateVol = Mathf.MoveTowards(_inflateVol, inflTarget, dt * 1.5f);
            _inflate.transform.position = canopy;
            _inflate.volume = _inflateVol;
            _inflate.pitch = 0.85f + 0.1f * Mathf.Clamp01(Mathf.Abs(p.InflationRate) / 3f);
        }

        // ------------------------------------------------------------------
        // Ambiance : souffle d'altitude selon le vent libre de la météo, oiseaux et clochettes en vallée
        // ------------------------------------------------------------------

        void Ambience(float dt, bool world, float alt, Weather wx)
        {
            float free = 0f;
            if (wx != null)
            {
                var w = wx.FreeWind(alt);
                free = Mathf.Sqrt(w.X * w.X + w.Y * w.Y);
            }
            float windTarget = world ? WindLaw.AmbientLoudness(free, alt) * WindAmbLevel : 0f;
            _windAmbVol = Mathf.MoveTowards(_windAmbVol, windTarget, dt * 0.8f);
            _windAmb.volume = _windAmbVol;
            float windAlt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(900f, 2200f, alt));
            _windAmb.pitch = 0.8f + 0.3f * windAlt;

            float valley = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1200f, 1900f, alt));
            if (!world || valley < 0.05f) return;
            _birdT -= dt;
            if (_birdT <= 0f)
            {
                _ambient.Play(SoundBank.Birds[Random.Range(0, SoundBank.Birds.Length)],
                              BirdLevel * valley, Random.Range(0.9f, 1.15f));
                _birdT = Random.Range(2.5f, 7f);
            }
            _bellT -= dt;
            if (_bellT <= 0f)
            {
                _ambient.Play(SoundBank.Bells[Random.Range(0, SoundBank.Bells.Length)],
                              BellLevel * valley, Random.Range(0.95f, 1.05f));
                _bellT = Random.Range(14f, 30f);
            }
        }

        // ------------------------------------------------------------------
        // Corps : pas selon la couche du sol, respiration à l'effort
        // ------------------------------------------------------------------

        void Body(float dt, bool world, bool glider, bool inflating, Paraglider p, Walker walker)
        {
            bool walking = !glider && world;
            float speed = walking ? walker.Speed : 0f;
            if (speed > 0.25f)
            {
                _stride += speed * dt;
                if (_stride >= StrideM)
                {
                    _stride -= StrideM;
                    var clips = SoundBank.Steps[(int)CoverAt(walker)];
                    _fx.Play(clips[Random.Range(0, clips.Length)], StepLevel, Random.Range(0.92f, 1.08f));
                }
            }
            else _stride = 0f;

            // Effort : marche rapide, côte, fatigue (énergie basse) ; course de décollage.
            float effort = 0f;
            if (walking) effort = Mathf.Max(Mathf.Clamp01((speed - 1.2f) / 1.3f), Mathf.Clamp01((1f - (float)walker.Energy) / 0.5f));
            else if (inflating && world) effort = Mathf.Clamp01(p.RunInput);
            if (effort > 0.2f)
            {
                _breathT -= dt;
                if (_breathT <= 0f)
                {
                    _fx.Play(SoundBank.Breaths[Random.Range(0, SoundBank.Breaths.Length)],
                             BreathLevel * (0.4f + 0.6f * effort), 1f);
                    _breathT = Mathf.Lerp(3.2f, 1.6f, effort);
                }
            }
            else _breathT = 0f;
        }

        /// <summary>Couche du sol : sentier = terre et gravier, pente au-delà de 30° = roche, au-dessus de la limite des neiges = neige, sinon herbe.</summary>
        static GroundCover CoverAt(Walker w)
        {
            if (w.OnTrail) return GroundCover.Gravel;
            if (Steepness(w) > SteepRock) return GroundCover.Rock;
            return w.Position.Y > Walker.SnowLine - 300f ? GroundCover.Snow : GroundCover.Grass;
        }

        /// <summary>Pente locale (tangente) sous le marcheur, mesurée sur ±1,5 m par le relief de la simulation.</summary>
        static float Steepness(Walker w)
        {
            const float d = 1.5f;
            float x = w.Position.X, z = w.Position.Z;
            float gx = (w.Ground(new SN.Vector2(x + d, z)) - w.Ground(new SN.Vector2(x - d, z))) / (2f * d);
            float gz = (w.Ground(new SN.Vector2(x, z + d)) - w.Ground(new SN.Vector2(x, z - d))) / (2f * d);
            return Mathf.Sqrt(gx * gx + gz * gz);
        }

        /// <summary>Petit groupe de sources réutilisées en tournant (chaque son garde sa hauteur).
        /// Spatialisé : les sources suivent un point (MoveTo), la distance règle le volume.</summary>
        sealed class Voices
        {
            readonly AudioSource[] _src;
            int _next;

            public Voices(Transform parent, string name, AudioMixerGroup group, int count, bool spatial)
            {
                _src = new AudioSource[count];
                for (int i = 0; i < count; i++)
                {
                    var go = new GameObject(name + " " + (i + 1));
                    go.transform.SetParent(parent, false);
                    var s = go.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.outputAudioMixerGroup = group;
                    Spatialize(s, spatial);
                    _src[i] = s;
                }
            }

            /// <summary>Place toutes les sources du groupe au point donné (monde Unity).</summary>
            public void MoveTo(Vector3 p)
            {
                foreach (var s in _src) s.transform.position = p;
            }

            public void Play(AudioClip clip, float volume, float pitch)
            {
                if (clip == null) return;
                var s = _src[_next];
                _next = (_next + 1) % _src.Length;
                s.Stop();
                s.clip = clip;
                s.volume = volume;
                s.pitch = pitch;
                s.Play();
            }
        }
    }
}
