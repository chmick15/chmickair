using ChMickair.Sim.Audio;
using UnityEngine;
using UnityEngine.Audio;

// Restitution en temps réel d'un Tone (oscillateur pur, ChMickair.Sim.Audio). Un AudioSource joue un clip
// silencieux en boucle ; OnAudioFilterRead remplace ses échantillons par la sortie de l'oscillateur.
// La hauteur et la porte sont posées depuis le thread principal (Set, champs volatils) ; l'oscillateur
// n'est lu et écrit que par le thread audio, donc aucune donnée partagée n'est modifiée en parallèle.
namespace ChMickair.Game.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProceduralTone : MonoBehaviour
    {
        Tone _tone;
        volatile float _hz;
        volatile bool _gate;
        static AudioClip _silence;

        /// <summary>Crée une source (enfant de parent) qui sonne dès qu'on la pose avec Set.</summary>
        public static ProceduralTone Create(Transform parent, string name, AudioMixerGroup group, float hz, float peak,
                                            float attackS, float releaseS, float glideS)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            int rate = AudioSettings.outputSampleRate;
            if (_silence == null)
            {
                _silence = AudioClip.Create("Silence procédural", rate, 1, rate, false);
            }
            src.clip = _silence;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 1f;
            src.outputAudioMixerGroup = group;

            var tone = go.AddComponent<ProceduralTone>();
            tone._tone = new Tone(rate, hz) { Peak = peak, AttackS = attackS, ReleaseS = releaseS, GlideS = glideS };
            tone._hz = hz;
            src.Play();
            return tone;
        }

        /// <summary>Pose la hauteur cible (Hz) et la porte (vrai = sonne). Sans effet hors lecture.</summary>
        public void Set(float hz, bool gate)
        {
            _hz = hz;
            _gate = gate;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            var tone = _tone;
            if (tone == null || channels < 1) return;
            tone.Hz = _hz;
            tone.Gate = _gate;
            int frames = data.Length / channels;
            for (int i = 0; i < frames; i++)
            {
                float s = tone.Next();
                for (int c = 0; c < channels; c++) data[i * channels + c] = s;
            }
        }
    }
}
