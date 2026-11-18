using ChMickair.Game.UI;
using ChMickair.Sim.Audio;
using UnityEngine;

// Musique d'accompagnement en jeu (v25) : boucle lo-fi générée au premier besoin (LofiMusic, procédural), en boucle,
// jouée en vol, à pied, à vélo et au sol quand le réglage « Musique en vol » est actif. Volume propre (Réglages),
// multiplié par le volume général. Désactivée par défaut ; coupée en fondu quand le réglage est éteint.
namespace ChMickair.Game.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class InGameMusic : MonoBehaviour
    {
        // Niveau relatif : la musique reste sous l'ambiance et le vario (discrète).
        const float Level = 0.30f;

        AudioSource _src;
        AudioClip _clip;

        void Awake()
        {
            _src = GetComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.loop = true;
            _src.spatialBlend = 0f;
            _src.volume = 0f;
            GameSettings.Changed += Apply;
            Apply();
        }

        void OnDestroy()
        {
            GameSettings.Changed -= Apply;
            if (_clip != null) Destroy(_clip);
        }

        void Apply()
        {
            if (_src == null) return;
            if (!GameSettings.GameMusic)
            {
                _src.volume = 0f;
                if (_src.isPlaying) _src.Stop();
                return;
            }
            if (_clip == null) BuildClip();
            _src.volume = Level * GameSettings.GameMusicVolume;
            if (!_src.isPlaying && _clip != null) _src.Play();
        }

        void BuildClip()
        {
            // Calcul unique (environ 0,3 s) ; la boucle est écrite une fois, puis jouée sans fin.
            var samples = LofiMusic.Render();
            _clip = AudioClip.Create("Musique d'accompagnement", samples.Length, 1, LofiMusic.Rate, false);
            _clip.SetData(samples, 0);
            _src.clip = _clip;
        }
    }
}
