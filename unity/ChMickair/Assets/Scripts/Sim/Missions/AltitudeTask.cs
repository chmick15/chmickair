using System;

// Gain d'altitude (MS4, kind Altitude) : prendre de la hauteur au-dessus de l'altitude du départ en vol. Score = gain MAXIMAL atteint
// (m, plus haut = mieux), comme la discipline « Gain d'altitude » des compétitions en ligne (regles-disciplines-en-ligne.md § 1.2) :
// redescendre ne retire rien. La mission est réussie dès que le gain atteint `TargetM`. Un posé, une chute ou un arbre avant la
// cible est un échec (sinon la mission resterait ouverte). Distinct de GainTask (cumul des montées en ascendance, mesure du bilan
// de vol libre) : ici, seule compte la hauteur gagnée sur le départ, pas la somme des montées.
namespace ChMickair.Sim
{
    public sealed class AltitudeTask : IFlightTask
    {
        readonly float _targetM;
        float _startAlt, _maxGainM;
        bool _started;

        public AltitudeTask(float targetM) { _targetM = targetM; }

        public TaskStatus Status { get; private set; }
        public string FailKey { get; private set; } = "";
        public float TargetM => _targetM;
        /// <summary>Gain maximal atteint au-dessus de l'altitude de départ (m), arrondi à 0,1 m.</summary>
        public float GainM => (float)Math.Round(_maxGainM, 1);
        /// <summary>Altitude de départ (m) : celle du premier pas en vol ; NaN avant l'envol.</summary>
        public float StartAltM => _started ? _startAlt : float.NaN;
        public float Score => GainM;
        public string ObjectiveKey => Status == TaskStatus.Running ? "MS_OBJ_GAIN" : "";
        public float Progress => Status == TaskStatus.Succeeded ? 1f : Math.Min(1f, _maxGainM / _targetM);

        public void Update(Paraglider pg, float dt)
        {
            if (Status != TaskStatus.Running) return;
            if (TaskRules.Flying(pg))
            {
                float alt = (float)pg.Altitude();
                if (!_started) { _started = true; _startAlt = alt; }
                _maxGainM = Math.Max(_maxGainM, alt - _startAlt);
                if (_maxGainM >= _targetM) { Status = TaskStatus.Succeeded; return; }
            }
            if (pg.CurrentState == Paraglider.State.Crashed || pg.CurrentState == Paraglider.State.InTree) Fail("MS_FAIL_CRASH");
            else if (TaskRules.Ended(pg)) Fail("MS_FAIL_LANDED");
        }

        void Fail(string key) { Status = TaskStatus.Failed; FailKey = key; }
    }
}
