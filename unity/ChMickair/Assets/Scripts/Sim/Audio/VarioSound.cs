using System;

// Vario sonore : état pur (aucun objet Unity). Il lisse la vitesse verticale, décide quand un bip
// commence (cadence et hauteur selon VarioLaw) et quand la tonalité de chute sonne. La restitution
// (Tone) est faite par la couche Game/Audio à partir de ces sorties.
namespace ChMickair.Sim.Audio
{
    public sealed class VarioSound
    {
        float _sinkAlarm = VarioLaw.SinkAlarmDefault;
        float _timer;     // s avant le prochain début de bip
        float _onLeft;    // s de bip restantes

        /// <summary>Vitesse verticale lissée (m/s).</summary>
        public float Filtered { get; private set; }
        /// <summary>Montée assez forte pour bipper (hystérésis VarioLaw.BeepOnMs / BeepOffMs).</summary>
        public bool Climbing { get; private set; }
        /// <summary>Un bip sonne en ce moment.</summary>
        public bool Gate { get; private set; }
        /// <summary>Un bip vient de commencer à cette étape (pour compter la cadence).</summary>
        public bool BeepStarted { get; private set; }
        /// <summary>Hauteur courante du bip (Hz).</summary>
        public float BeepHz { get; private set; } = VarioLaw.BaseHz;
        /// <summary>Tonalité de chute en cours.</summary>
        public bool Sinking { get; private set; }
        /// <summary>Hauteur de la tonalité de chute (Hz).</summary>
        public float SinkHz { get; private set; } = VarioLaw.SinkBaseHz;

        /// <summary>Seuil de la tonalité de chute (m/s, négatif), borné à la plage réglable.</summary>
        public float SinkAlarm
        {
            get => _sinkAlarm;
            set => _sinkAlarm = VarioLaw.ClampSinkAlarm(value);
        }

        /// <summary>Avance d'un pas de dt (s) avec la vitesse verticale brute vz (m/s).</summary>
        public void Step(float vz, float dt)
        {
            BeepStarted = false;
            if (!(dt > 0f)) return;
            if (float.IsNaN(vz) || float.IsInfinity(vz)) vz = 0f;

            // Filtre du premier ordre, exact pour tout dt : moyenne courte de FilterTauS.
            Filtered += (1f - MathF.Exp(-dt / VarioLaw.FilterTauS)) * (vz - Filtered);

            if (Climbing) { if (Filtered < VarioLaw.BeepOffMs) Climbing = false; }
            else if (Filtered >= VarioLaw.BeepOnMs) Climbing = true;

            if (!Climbing)
            {
                Gate = false;
                _timer = 0f;     // à la prochaine montée, le premier bip sonne tout de suite
                _onLeft = 0f;
            }
            else
            {
                _timer -= dt;
                if (_timer <= 0f)
                {
                    Gate = true;
                    BeepStarted = true;
                    _onLeft = VarioLaw.BeepOnTime(Filtered);
                    _timer = VarioLaw.BeepPeriod(Filtered);
                }
                else if (Gate)
                {
                    _onLeft -= dt;
                    if (_onLeft <= 0f) Gate = false;
                }
                if (Gate) BeepHz = VarioLaw.BeepHz(Filtered);
            }

            // Tonalité de chute : seuil avec hystérésis.
            if (Sinking) { if (Filtered > _sinkAlarm + VarioLaw.SinkHystMs) Sinking = false; }
            else if (Filtered <= _sinkAlarm) Sinking = true;
            if (Sinking) SinkHz = VarioLaw.SinkHz(Filtered, _sinkAlarm);
        }

        /// <summary>Remet le vario à zéro (sans son) : après un saut de scène, un test ou une pause longue.</summary>
        public void Reset()
        {
            Filtered = 0f;
            Climbing = false;
            Gate = false;
            BeepStarted = false;
            Sinking = false;
            _timer = 0f;
            _onLeft = 0f;
        }
    }
}
