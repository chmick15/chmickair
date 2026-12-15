using System;
using System.Collections.Generic;

// Tick sonore du déplacement du focus dans les menus (bloc 5, 15/12/2026) : un « tic » très bref, très doux, procédural (Tone),
// jamais en rafale (limiteur : écart minimal ET plafond par seconde glissante), niveau lié au volume des effets (volume général
// du jeu), muet avec « Réduire les effets » (accessibilité). Logique pure, aucun UnityEngine : testée hors Unity (MenuBlock5Tests).
namespace ChMickair.Sim.Audio
{
    public sealed class FocusTick
    {
        /// <summary>Écart minimal entre deux ticks (s) : maintenir une flèche ne fait pas une mitraillette.</summary>
        public const double MinGapS = 0.07;
        /// <summary>Plafond de ticks sur une seconde glissante.</summary>
        public const int MaxPerSecond = 8;
        /// <summary>Niveau relatif du tick (très discret : le clic d'interface vaut 0,8).</summary>
        public const float BaseLevel = 0.16f;
        /// <summary>Hauteur du tick (Hz) et durée (s) : un « tic » sec, sans résonance.</summary>
        public const float Hz = 2100f, DurationS = 0.014f;

        readonly Queue<double> _fired = new Queue<double>();
        double _last = double.NegativeInfinity;

        /// <summary>Faux (muet) : « Réduire les effets » ou volume nul. Vrai : le tick joue au niveau Level.</summary>
        public static bool Enabled(bool reduceEffects, float effectsVolume) => !reduceEffects && effectsVolume > 0.001f;

        /// <summary>Niveau de lecture (0..1) : BaseLevel × volume des effets (borné).</summary>
        public static float Level(float effectsVolume) => BaseLevel * Math.Max(0f, Math.Min(1f, effectsVolume));

        /// <summary>Demande un tick à l'instant `nowS` (s) : vrai s'il peut jouer (et il est alors compté), faux sinon.</summary>
        public bool TryFire(double nowS)
        {
            if (nowS < _last) { _fired.Clear(); _last = double.NegativeInfinity; }   // horloge remise à zéro : on repart propre
            if (nowS - _last < MinGapS) return false;
            while (_fired.Count > 0 && nowS - _fired.Peek() >= 1.0) _fired.Dequeue();
            if (_fired.Count >= MaxPerSecond) return false;
            _fired.Enqueue(nowS);
            _last = nowS;
            return true;
        }

        /// <summary>Échantillons du tick (mono, −1..1) rendus par Tone : porte courte, enveloppe douce (aucun clic).</summary>
        public static float[] Render(int sampleRate)
        {
            var tone = new Tone(sampleRate, Hz) { Gate = true, Peak = 1f, AttackS = 0.002f, ReleaseS = 0.008f, GlideS = 0.0005f };
            int gateN = (int)(DurationS * sampleRate), tailN = (int)(tone.ReleaseS * sampleRate) + 4;
            var s = new float[gateN + tailN];
            for (int i = 0; i < s.Length; i++)
            {
                if (i == gateN) tone.Gate = false;
                s[i] = tone.Next();
            }
            return s;
        }
    }
}
