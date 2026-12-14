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
        const float Level = 0.30f;                           // sous l'ambiance et le vario : discr\u00e8te
        const float FadeSeconds = 2f;

        readonly Dictionary<AmbienceTrack, AudioClip> _clips = new Dictionary<AmbienceTrack, AudioClip>();
        AudioSource _a, _b;
        AudioSource _current;
        AmbienceTrack _track;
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
        }

        /// <summary>Encha\u00eene une autre ambiance en fondu crois\u00e9 (\u00ab ciel-bemol \u00bb, \u00ab ciel-bemol-montee \u00bb, \u00ab vallee \u00bb, \u00ab vallee-montee \u00bb).</summary>
        public void SetTrack(string name)
        {
            if (!AmbienceMusic.TryParse(name, out var track) || track == _track) return;
            var from = _current;
            _current = from == _a ? _b : _a;
            _track = track;
            if (GameSettings.GameMusic)
            {
                EnsureClip(_track);
                _current.clip = _clips[_track];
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
            EnsureClip(_track);
            if (_current.clip != _clips[_track]) _current.clip = _clips[_track];
            if (!_current.isPlaying) _current.Play();
            ApplyVolumes();
        }

        void Update()
        {
            // G3 : pendant la musique de l'onglet Réglages (TitleMusic), l'ambiance de la vallée se tait : jamais deux musiques.
            if (_suspended != TitleMusic.OptionsActive) { _suspended = TitleMusic.OptionsActive; ApplyVolumes(); }
            if (!_fading) return;
            _fade = Mathf.Min(1f, _fade + Time.deltaTime / FadeSeconds);
            ApplyVolumes();
            if (_fade >= 1f)
            {
                _fading = false;
                var idle = _current == _a ? _b : _a;
                if (idle.isPlaying) idle.Stop();
            }
        }

        void ApplyVolumes()
        {
            float target = GameSettings.GameMusic && !_suspended ? Level * GameSettings.GameMusicVolume : 0f;
            var idle = _current == _a ? _b : _a;
            _current.volume = target * _fade;
            idle.volume = target * (1f - _fade);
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
