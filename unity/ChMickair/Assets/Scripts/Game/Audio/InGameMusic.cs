using System.Collections.Generic;
using ChMickair.Game.UI;
using ChMickair.Sim.Audio;
using UnityEngine;

// Musique d'ambiance en jeu (v27) : les quatre pistes proc\u00e9durales d'AmbienceMusic, rendues au premier besoin et
// gard\u00e9es en cache, jou\u00e9es en boucle par deux AudioSources qui se fondent l'une dans l'autre (fondu crois\u00e9 de 2 s)
// \u00e0 chaque changement de piste via SetTrack. Volume propre (\u00ab Musique en vol \u00bb des R\u00e9glages), multipli\u00e9 par le
// volume g\u00e9n\u00e9ral ; coup\u00e9 quand le r\u00e9glage est \u00e9teint. Discr\u00e9tion constante : aucune variation r\u00e9active au gameplay,
// la piste ne change que sur demande explicite d'un \u00e9tat de jeu.
namespace ChMickair.Game.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class InGameMusic : MonoBehaviour
    {
        public const string DefaultTrack = "vallee";
        float _level = MusicRouter.NormalLevel;              // sous l'ambiance et le vario : discr\u00e8te ; 0,40 en manche (SetLevel)
        float _levelTarget = MusicRouter.NormalLevel;
        const float FadeSeconds = 2f;

        readonly Dictionary<AmbienceTrack, AudioClip> _clips = new Dictionary<AmbienceTrack, AudioClip>();
        AudioSource _a, _b;
        AudioSource _current;
        AmbienceTrack _track;
        string _stream;                                      // « dale » ou « volt » (flux par blocs, clip stéréo à part), sinon null
        readonly Dictionary<string, BlockStreamer> _streamers = new Dictionary<string, BlockStreamer>();
        readonly Dictionary<string, AudioClip> _streamClips = new Dictionary<string, AudioClip>();
        float _fade = 1f;                                    // 0 = ancienne piste, 1 = piste courante
        bool _fading;
        bool _suspended;
        bool _lastOn;                                        // état vu à la dernière application : une option sans rapport ne touche à rien
        float _lastVolume = -1f;

        void Awake()
        {
            _a = GetComponent<AudioSource>();
            _b = gameObject.AddComponent<AudioSource>();
            foreach (var s in new[] { _a, _b })
            {
                s.playOnAwake = false;
                s.loop = true;
                s.spatialBlend = 0f;
                s.volume = 0f;
            }
            _current = _a;
            GameSettings.Changed += Apply;
            SetTrack(DefaultTrack);
            Apply();
        }

        void OnDestroy()
        {
            GameSettings.Changed -= Apply;
            foreach (var clip in _clips.Values)
                if (clip != null) Destroy(clip);
            foreach (var clip in _streamClips.Values)
                if (clip != null) Destroy(clip);
        }

        /// <summary>Niveau voulu de la musique (MusicRouter.Level : 0,30, ou 0,40 en manche) ; rejoint en douceur (≈ 2 s).</summary>
        public void SetLevel(float level) { _levelTarget = level; }

        /// <summary>Encha\u00eene une autre ambiance en fondu crois\u00e9 (\u00ab ciel-bemol \u00bb, \u00ab ciel-bemol-montee \u00bb, \u00ab vallee \u00bb, \u00ab vallee-montee \u00bb).</summary>
        public void SetTrack(string name)
        {
            // Chantier 6 : « dale » (manches multijoueur), « veridis » (lobby) et « volt » (speedfly, compétitions) sont rendues par blocs ;
            // les autres noms passent par AmbienceMusic.TryParse.
            string stream = MusicTracks.IsDale(name) ? MusicTracks.Dale : MusicTracks.IsVolt(name) ? MusicTracks.Volt
                : MusicTracks.IsVeridis(name) ? MusicTracks.Veridis : null;
            AmbienceTrack track = _track;
            if (stream == null && !AmbienceMusic.TryParse(name, out track)) return;
            if (stream != null ? _stream == stream : (_stream == null && track == _track)) return;
            if (_a == null || _b == null)
            {
                // v34 : appelé avant Awake (éditeur hors lecture, captures) : on retient la piste, Awake/Apply la jouera.
                _stream = stream;
                if (stream == null) _track = track;
                return;
            }
            var from = _current;
            _current = from == _a ? _b : _a;
            _stream = stream;
            if (stream == null) _track = track;
            if (GameSettings.GameMusic)
            {
                _current.clip = ClipOfCurrent();
                _current.Play();
            }
            _fade = 0f;
            _fading = true;
            ApplyVolumes();
        }

        void Apply()
        {
            if (_a == null) return;
            // Retour client du 14/12/2026 : le moindre réglage (langue, qualité, vitesse…) repassait ici et réarmait les pistes.
            // Seuls l'interrupteur et le volume de la musique comptent (MusicPolicy) ; le volume ne change que le volume.
            var change = ChMickair.Sim.Audio.MusicPolicy.Diff(_lastOn, _lastVolume, GameSettings.GameMusic, GameSettings.GameMusicVolume);
            _lastOn = GameSettings.GameMusic;
            _lastVolume = GameSettings.GameMusicVolume;
            bool playing = _a.isPlaying || _b.isPlaying;
            switch (ChMickair.Sim.Audio.MusicPolicy.Reaction(change, playing))
            {
                case ChMickair.Sim.Audio.MusicAction.None: return;
                case ChMickair.Sim.Audio.MusicAction.SetVolume: ApplyVolumes(); return;
            }
            if (!GameSettings.GameMusic)
            {
                _fading = false;
                _a.volume = 0f;
                _b.volume = 0f;
                if (_a.isPlaying) _a.Stop();
                if (_b.isPlaying) _b.Stop();
                return;
            }
            // G2 : la piste choisie quand la musique était éteinte n'avait pas de clip : la musique allumée ensuite restait muette.
            var wanted = ClipOfCurrent();
            if (_current.clip != wanted) _current.clip = wanted;
            if (!_current.isPlaying) _current.Play();
            ApplyVolumes();
        }

        void Update()
        {
            // G3 : pendant la musique de l'onglet Réglages (TitleMusic), l'ambiance de la vallée se tait : jamais deux musiques.
            if (_suspended != TitleMusic.OptionsActive) { _suspended = TitleMusic.OptionsActive; ApplyVolumes(); }
            if (!Mathf.Approximately(_level, _levelTarget))
            {
                _level = Mathf.MoveTowards(_level, _levelTarget, Time.deltaTime * 0.05f);   // 0,10 en 2 s
                ApplyVolumes();
            }
            if (!_fading) return;
            _fade = Mathf.Min(1f, _fade + Time.deltaTime / FadeSeconds);
            ApplyVolumes();
            if (_fade >= 1f)
            {
                _fading = false;
                var idle = _current == _a ? _b : _a;
                if (idle.isPlaying) idle.Stop();
                ReleaseStreamsIfIdle(idle);
            }
        }

        void ApplyVolumes()
        {
            if (_a == null || _b == null || _current == null) return;
            float target = GameSettings.GameMusic && !_suspended ? _level * GameSettings.GameMusicVolume : 0f;
            var idle = _current == _a ? _b : _a;
            _current.volume = target * _fade;
            idle.volume = target * (1f - _fade);
        }

        AudioClip ClipOfCurrent()
        {
            if (_stream != null) return EnsureStream(_stream);
            EnsureClip(_track);
            return _clips[_track];
        }

        // « dale » / « volt » / « veridis » : flux de deux blocs en mémoire, libéré dès que la piste n'est plus entendue.
        AudioClip EnsureStream(string name)
        {
            if (_streamClips.TryGetValue(name, out var clip) && clip != null) return clip;
            bool threaded = Application.platform != RuntimePlatform.WebGLPlayer;
            BlockStreamer s = name == MusicTracks.Volt ? (BlockStreamer)new VoltStreamer(threaded)
                : name == MusicTracks.Veridis ? new VeridisStreamer(threaded) : new DaleStreamer(threaded);
            _streamers[name] = s;
            clip = s.CreateClip();
            _streamClips[name] = clip;
            return clip;
        }

        void ReleaseStreamsIfIdle(AudioSource idle)
        {
            var gone = new List<string>();
            foreach (var kv in _streamClips)
                if (kv.Value != null && kv.Key != _stream) gone.Add(kv.Key);
            foreach (var name in gone)
            {
                var clip = _streamClips[name];
                if (idle.clip == clip) idle.clip = null;
                Destroy(clip);
                _streamClips.Remove(name);
                _streamers.Remove(name);
            }
        }

        void EnsureClip(AmbienceTrack track)
        {
            if (_clips.TryGetValue(track, out var clip) && clip != null) return;
            // Calcul unique (environ 3 s) ; la boucle est \u00e9crite une fois, puis jou\u00e9e sans fin.
            var samples = AmbienceMusic.Render(track);
            clip = AudioClip.Create("Ambiance " + track, samples.Length, 1, AmbienceMusic.Rate, false);
            clip.SetData(samples, 0);
            _clips[track] = clip;
        }
    }
}
