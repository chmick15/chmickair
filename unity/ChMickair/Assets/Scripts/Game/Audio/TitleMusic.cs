using UnityEngine;

// Musique de l'écran titre (v20) : nappe douce et arpège de piano, synthétisés en temps réel (aucun fichier audio).
// Quatre accords (La mineur, Fa, Do, Sol) en boucle lente ; l'arpège est pincé sur l'accord courant. Fondu d'entrée
// (2 s) à Play ; FadeOut coupe en fondu avant le chargement de la scène suivante. Le volume général est appliqué par
// AudioListener.volume (GameSettings.MasterVolume), comme dans la Vallée.
// Le thread audio est le seul à lire et écrire l'état de synthèse ; le thread principal ne pose que des cibles volatiles.
namespace ChMickair.Game.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class TitleMusic : MonoBehaviour
    {
        const float ChordS = 8f;          // durée d'un accord (s)
        const float PluckS = 0.5f;        // pas de l'arpège (s)
        const float FadeInS = 2f;
        const float PadPeak = 0.10f, PluckPeak = 0.08f;
        const float TwoPi = 2f * Mathf.PI;
        const float GlideS = 0.6f;        // glissement des hauteurs d'un accord à l'autre (s)

        // Nappe : trois notes par accord (octave grave) ; l'arpège joue ces notes une octave au-dessus.
        static readonly float[][] Pad =
        {
            new[] { 110.00f, 130.81f, 164.81f },   // La m : La2 Do3 Mi3
            new[] { 87.31f, 110.00f, 130.81f },    // Fa : Fa2 La2 Do3
            new[] { 130.81f, 164.81f, 196.00f },   // Do : Do3 Mi3 Sol3
            new[] { 98.00f, 123.47f, 146.83f },    // Sol : Sol2 Si2 Re3
        };
        static readonly int[] Pattern = { 0, 1, 2, 1 };

        /// <summary>Vrai tant que la musique des Réglages joue (MainMenu) : l'ambiance en vol se tait (InGameMusic), jamais deux musiques.</summary>
        public static bool OptionsActive { get; private set; }

        static TitleMusic _options;

        /// <summary>Instance UNIQUE de la musique des Réglages (null si elle n'existe pas). Elle survit à la reconstruction du menu
        /// (changement de langue ou de taille du texte) : un nouveau menu la retrouve et ne la relance pas (retour client du
        /// 14/12/2026 : « si je change une option la musique recharge » : un second TitleMusic démarrait à zéro par-dessus le premier).</summary>
        public static TitleMusic OptionsExisting => _options;

        /// <summary>Instance de la musique des Réglages, créée au besoin.</summary>
        public static TitleMusic OptionsInstance()
        {
            if (_options == null)
            {
                _options = new GameObject("Musique des options").AddComponent<TitleMusic>();
                _options.FollowMusicVolume = true;
            }
            return _options;
        }

        /// <summary>Musique des Réglages : son niveau suit le curseur « Volume de la musique » (G2). Sur l'écran titre : niveau fixe.</summary>
        public bool FollowMusicVolume;
        volatile float _gain = 1f;

        float _sampleRate = 48000f;
        volatile float _target;           // 0 ou 1 : niveau visé
        volatile float _fallS = 1f;       // durée de la descente vers 0 (s)
        float _level;
        double _t;                        // temps écoulé (s), audio
        double _nextPluck;
        int _step;
        readonly float[] _cur = new float[3];
        readonly float[] _ph = new float[6];
        float _pluckPh, _pluckHz, _pluckEnv;

        void Awake()
        {
            _sampleRate = AudioSettings.outputSampleRate;
            for (int k = 0; k < 3; k++) _cur[k] = Pad[0][k];
            var src = GetComponent<AudioSource>();
            int rate = AudioSettings.outputSampleRate;
            src.clip = AudioClip.Create("Silence titre", rate, 1, rate, false);   // la source doit « jouer » pour que OnAudioFilterRead soit appelé
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 1f;
            src.Play();
        }

        /// <summary>Lance la musique (fondu d'entrée).</summary>
        public void Play()
        {
            _fallS = 1f;
            _target = 1f;
            if (FollowMusicVolume) OptionsActive = true;
        }

        void Update()
        {
            if (FollowMusicVolume) _gain = Mathf.Clamp01(ChMickair.Game.UI.GameSettings.GameMusicVolume * 2f);   // 50 % (défaut) = niveau d'origine
        }

        void OnDestroy()
        {
            if (FollowMusicVolume) OptionsActive = false;
            if (_options == this) _options = null;
        }

        /// <summary>Coupe la musique en fondu sur `seconds` s.</summary>
        public void FadeOut(float seconds)
        {
            _fallS = Mathf.Max(0.05f, seconds);
            _target = 0f;
            if (FollowMusicVolume) OptionsActive = false;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (channels < 1) return;
            float dt = 1f / _sampleRate;
            float riseStep = dt / FadeInS;
            float glide = 1f - Mathf.Exp(-dt / GlideS);
            float pluckDecay = Mathf.Exp(-dt / 0.9f);
            int frames = data.Length / channels;
            for (int i = 0; i < frames; i++)
            {
                float target = _target;
                if (target > _level) _level = Mathf.Min(target, _level + riseStep);
                else _level = Mathf.Max(target, _level - dt / _fallS);

                int chord = (int)(_t / ChordS) % Pad.Length;
                if (_t >= _nextPluck)
                {
                    _nextPluck += PluckS;
                    _pluckHz = Pad[chord][Pattern[_step & 3]] * 2f;
                    _step++;
                    _pluckPh = 0f;
                    _pluckEnv = 1f;
                }

                // Nappe : chaque note en deux voix légèrement désaccordées, plus un second harmonique doux.
                float pad = 0f;
                for (int k = 0; k < 3; k++)
                {
                    _cur[k] += (Pad[chord][k] - _cur[k]) * glide;
                    float f1 = _cur[k] * 1.0015f, f2 = _cur[k] * 0.9985f;
                    _ph[2 * k] = Wrap(_ph[2 * k] + TwoPi * f1 * dt);
                    _ph[2 * k + 1] = Wrap(_ph[2 * k + 1] + TwoPi * f2 * dt);
                    pad += Mathf.Sin(_ph[2 * k]) + Mathf.Sin(_ph[2 * k + 1]) + 0.25f * Mathf.Sin(2f * _ph[2 * k]);
                }
                pad *= PadPeak / 9f;

                // Arpège : une note pincée (sinus et harmonique) qui s'éteint en 1 s environ.
                _pluckEnv *= pluckDecay;
                _pluckPh = Wrap(_pluckPh + TwoPi * _pluckHz * dt);
                float pluck = (Mathf.Sin(_pluckPh) + 0.2f * Mathf.Sin(2f * _pluckPh)) * _pluckEnv * PluckPeak;

                float s = (pad + pluck) * _level * _gain;
                for (int c = 0; c < channels; c++) data[i * channels + c] = s;
                _t += dt;
            }
        }

        static float Wrap(float ph) => ph >= TwoPi ? ph - TwoPi : ph;
    }
}
