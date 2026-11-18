using System;

// Oscillateur procédural (aucun objet Unity) : sinus + harmonique 2, hauteur qui glisse vers la cible,
// enveloppe de porte (attaque et relâchement en quelques ms : pas de clic). Utilisé en temps réel
// par ProceduralTone (thread audio) et par le banc sim-tests qui écrit des .wav d'exemple.
namespace ChMickair.Sim.Audio
{
    public sealed class Tone
    {
        readonly double _rate;
        double _phase;
        float _curHz;
        float _level;

        /// <summary>Hauteur cible (Hz) ; la hauteur réelle glisse vers elle (GlideS).</summary>
        public float Hz;
        /// <summary>Porte : vrai = le son monte, faux = il s'éteint en ReleaseS.</summary>
        public bool Gate;
        /// <summary>Crête de sortie (0..1).</summary>
        public float Peak = 0.5f;
        /// <summary>Temps de montée de l'enveloppe (s).</summary>
        public float AttackS = 0.008f;
        /// <summary>Temps d'extinction de l'enveloppe (s).</summary>
        public float ReleaseS = 0.015f;
        /// <summary>Temps de glissement de la hauteur vers la cible (s).</summary>
        public float GlideS = 0.03f;

        public Tone(double sampleRate, float hz)
        {
            _rate = sampleRate;
            Hz = hz;
            _curHz = hz;
        }

        /// <summary>Hauteur effective (Hz) après glissement.</summary>
        public float CurrentHz => _curHz;

        /// <summary>Niveau d'enveloppe (0..1).</summary>
        public float Level => _level;

        /// <summary>Échantillon suivant (−Peak..Peak).</summary>
        public float Next()
        {
            float k = 1f - MathF.Exp(-1f / (GlideS * (float)_rate));
            _curHz += (Hz - _curHz) * k;

            float target = Gate ? 1f : 0f;
            if (_level < target) _level = MathF.Min(target, _level + 1f / (AttackS * (float)_rate));
            else if (_level > target) _level = MathF.Max(target, _level - 1f / (ReleaseS * (float)_rate));

            _phase += 2.0 * Math.PI * _curHz / _rate;
            if (_phase > 2.0 * Math.PI) _phase -= 2.0 * Math.PI;
            double s = Math.Sin(_phase) + 0.25 * Math.Sin(2.0 * _phase);
            return (float)(Peak * _level * s / 1.3);
        }
    }
}
