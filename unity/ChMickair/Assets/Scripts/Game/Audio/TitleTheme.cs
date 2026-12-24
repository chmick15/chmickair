using System.Threading.Tasks;
using ChMickair.Game.UI;
using ChMickair.Sim.Audio;
using UnityEngine;

// Musique de l'écran titre (recette du 23/12/2026 : « ce n'est pas la bonne musique ») : la vraie piste « Ciel Bémol », la même que le menu
// en jeu. Rendue hors du fil principal (≈ 3 s de calcul), puis jouée en boucle avec un fondu. Suit les réglages Musique et Volume.
namespace ChMickair.Game.Audio
{
    public sealed class TitleTheme : MonoBehaviour
    {
        const float FadeInS = 2f, Level = 0.45f;
        AudioSource _src;
        AudioClip _clip;
        Task<float[]> _render;
        float _fade, _outS = -1f;

        void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.loop = true;
            _src.spatialBlend = 0f;
            _src.volume = 0f;
            _render = Task.Run(() => AmbienceMusic.Render(AmbienceTrack.CielBemol));
        }

        /// <summary>Coupe la musique en fondu sur `seconds` s (départ vers la vallée).</summary>
        public void FadeOut(float seconds) => _outS = Mathf.Max(0.05f, seconds);

        void Update()
        {
            if (_clip == null)
            {
                if (_render == null || !_render.IsCompleted) return;
                if (_render.IsFaulted) { Debug.LogWarning("[Ch'Mickair] musique du titre : " + _render.Exception?.GetBaseException().Message); _render = null; return; }
                var samples = _render.Result;
                _render = null;
                _clip = AudioClip.Create("Titre Ciel Bemol", samples.Length, 1, AmbienceMusic.Rate, false);
                _clip.SetData(samples, 0);
                _src.clip = _clip;
                _src.Play();
            }
            float dt = Time.unscaledDeltaTime;
            _fade = _outS > 0f ? Mathf.Max(0f, _fade - dt / _outS) : Mathf.Min(1f, _fade + dt / FadeInS);
            _src.volume = GameSettings.GameMusic ? _fade * Level * GameSettings.GameMusicVolume : 0f;
        }

        void OnDestroy()
        {
            if (_clip != null) Destroy(_clip);
        }
    }
}
