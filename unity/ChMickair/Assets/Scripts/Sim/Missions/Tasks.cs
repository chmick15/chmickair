using System;
using System.Collections.Generic;
using System.Numerics;

// Tâches de mission (jalon 6), une par type : distance (atteindre X m du décollage), balises (cylindres à passer dans
// l'ordre), posé de précision (cible au sol) et gain d'altitude (en ascendance). Toutes lisent le parapente et
// répondent Succeeded / Failed. Le score a un sens propre : distance (m, plus haut = mieux), temps des balises (s,
// plus bas = mieux), points du posé (0..100), gain (m, plus haut = mieux).
namespace ChMickair.Sim
{
    /// <summary>Balise : cylindre vertical de rayon `RadiusM` centré sur (X, Z) de la région (comme en compétition :
    /// franchir le cylindre compte, dans l'ordre seulement).</summary>
    public readonly struct Gate
    {
        public readonly float X, Z, RadiusM;
        public Gate(float x, float z, float radiusM) { X = x; Z = z; RadiusM = radiusM; }
    }

    /// <summary>Parcours de balises : seule la balise suivante compte. Une balise franchie dans le désordre ne compte pas.</summary>
    public sealed class GateCourse
    {
        readonly List<Gate> _gates;

        public GateCourse(IList<Gate> gates) { _gates = new List<Gate>(gates); }

        public IReadOnlyList<Gate> Gates => _gates;
        /// <summary>Nombre de balises franchies dans l'ordre.</summary>
        public int Passed { get; private set; }
        public bool Completed => Passed >= _gates.Count;
        /// <summary>Balise à passer (null une fois le parcours terminé).</summary>
        public Gate? Next => Completed ? (Gate?)null : _gates[Passed];

        /// <summary>Position (x, z) : franchit la balise suivante si l'on est dans son cylindre. Renvoie vrai si une balise
        /// vient d'être validée (au plus une par appel : deux balises se touchant se valident à deux pas de simulation).</summary>
        public bool Update(float x, float z)
        {
            if (Completed) return false;
            var g = _gates[Passed];
            if (TaskRules.Horizontal(x, z, g.X, g.Z) > g.RadiusM) return false;
            Passed++;
            return true;
        }
    }

    /// <summary>Balises (mission) : franchir les cylindres dans l'ordre. Score = temps depuis le premier vol (s). Avec `landToFinish`, la
    /// dernière balise est un atterrissage : il faut s'y poser, la survoler ne compte pas ; posé ailleurs, c'est trop loin.</summary>
    public sealed class GatesTask : IFlightTask
    {
        readonly GateCourse _course;
        bool _airborne;
        float _time;

        readonly bool _landToFinish;

        public GatesTask(IList<Gate> gates, bool landToFinish = false) { _course = new GateCourse(gates); _landToFinish = landToFinish; }

        public GateCourse Course => _course;
        public TaskStatus Status { get; private set; }
        public string FailKey { get; private set; } = "";
        /// <summary>Temps de vol depuis le décollage (s) : le score final quand le parcours est terminé.</summary>
        public float TimeS => _time;
        public float Score => Status == TaskStatus.Succeeded ? _time : 0f;
        public string ObjectiveKey => Status == TaskStatus.Running ? "MS_OBJ_GATE" : "";
        public float Progress => _course.Gates.Count == 0 ? 0f : _course.Passed / (float)_course.Gates.Count;

        public void Update(Paraglider pg, float dt)
        {
            if (Status != TaskStatus.Running) return;
            if (TaskRules.Flying(pg)) _airborne = true;
            if (_airborne) _time += dt;
            if (pg.CurrentState == Paraglider.State.Crashed || pg.CurrentState == Paraglider.State.InTree)
            {
                Fail("MS_FAIL_CRASH");
                return;
            }
            if (!_airborne) return;
            var p = TaskRules.PilotXZ(pg);
            bool goal = _landToFinish && _course.Passed == _course.Gates.Count - 1;
            if (!goal || TaskRules.TouchedDown(pg)) _course.Update(p.X, p.Y);
            if (_course.Completed) { Status = TaskStatus.Succeeded; return; }
            if (TaskRules.Ended(pg)) Fail(goal ? "MS_FAIL_PRECISION_FAR" : "MS_FAIL_LANDED");
        }

        void Fail(string key) { Status = TaskStatus.Failed; FailKey = key; }
    }

    /// <summary>Distance (mission) : atteindre `TargetM` à vol d'oiseau du point de décollage, en vol. Score = distance
    /// maximale atteinte (m).</summary>
    public sealed class DistanceTask : IFlightTask
    {
        readonly float _ox, _oz, _targetM;
        float _maxM;

        public DistanceTask(float originX, float originZ, float targetM)
        {
            _ox = originX; _oz = originZ; _targetM = targetM;
        }

        public TaskStatus Status { get; private set; }
        public string FailKey { get; private set; } = "";
        public float TargetM => _targetM;
        /// <summary>Plus grande distance du décollage atteinte (m).</summary>
        public float MaxM => _maxM;
        public float Score => _maxM;
        public string ObjectiveKey => Status == TaskStatus.Running ? "MS_OBJ_DISTANCE" : "";
        public float Progress => Status == TaskStatus.Succeeded ? 1f : Math.Min(1f, _maxM / _targetM);

        public void Update(Paraglider pg, float dt)
        {
            if (Status != TaskStatus.Running) return;
            if (TaskRules.Flying(pg))
            {
                var p = TaskRules.PilotXZ(pg);
                _maxM = Math.Max(_maxM, TaskRules.Horizontal(p.X, p.Y, _ox, _oz));
                if (_maxM >= _targetM) { Status = TaskStatus.Succeeded; return; }
            }
            if (pg.CurrentState == Paraglider.State.Crashed || pg.CurrentState == Paraglider.State.InTree) Fail("MS_FAIL_CRASH");
            else if (_maxM > 0f && TaskRules.Ended(pg)) Fail("MS_FAIL_LANDED");
        }

        void Fail(string key) { Status = TaskStatus.Failed; FailKey = key; }
    }

    /// <summary>Gain d'altitude en ascendance (mission) : cumuler `TargetM` de montée pendant que le vario est positif.
    /// Score = gain réalisé (m).</summary>
    public sealed class GainTask : IFlightTask
    {
        readonly float _targetM;
        float _gainM, _prevAlt;
        bool _hasPrev;

        public GainTask(float targetM) { _targetM = targetM; }

        public TaskStatus Status { get; private set; }
        public string FailKey { get; private set; } = "";
        public float TargetM => _targetM;
        public float GainM => _gainM;
        public float Score => _gainM;
        public string ObjectiveKey => Status == TaskStatus.Running ? "MS_OBJ_GAIN" : "";
        public float Progress => Status == TaskStatus.Succeeded ? 1f : Math.Min(1f, _gainM / _targetM);

        public void Update(Paraglider pg, float dt)
        {
            if (Status != TaskStatus.Running) return;
            if (TaskRules.Flying(pg))
            {
                float alt = (float)pg.Altitude();
                if (_hasPrev)
                {
                    float dAlt = alt - _prevAlt;
                    if (dAlt > 0f && pg.Vario > 0f) _gainM += dAlt;
                }
                _prevAlt = alt;
                _hasPrev = true;
                if (_gainM >= _targetM) { Status = TaskStatus.Succeeded; return; }
            }
            else _hasPrev = false;
            if (pg.CurrentState == Paraglider.State.Crashed || pg.CurrentState == Paraglider.State.InTree) Fail("MS_FAIL_CRASH");
            // Posé (même « un peu dur », réussi depuis v26) sans gain : la mission échoue aussi, sinon elle resterait ouverte.
            else if (TaskRules.Ended(pg)) Fail("MS_FAIL_LANDED");
        }

        void Fail(string key) { Status = TaskStatus.Failed; FailKey = key; }
    }

    /// <summary>Durée de vol (mission, v30) : rester en vol `TargetS` secondes (temps cumulé de vol, voile gonflée). Score =
    /// durée tenue (s, plus haut = mieux). Un posé, une chute ou un arbre avant le temps demandé est un échec.</summary>
    public sealed class DurationTask : IFlightTask
    {
        readonly float _targetS;
        float _flownS;

        public DurationTask(float targetS) { _targetS = targetS; }

        public TaskStatus Status { get; private set; }
        public string FailKey { get; private set; } = "";
        public float TargetS => _targetS;
        /// <summary>Temps de vol cumulé (s).</summary>
        public float FlownS => _flownS;
        public float Score => _flownS;
        public string ObjectiveKey => Status == TaskStatus.Running ? "MS_OBJ_DURATION" : "";
        public float Progress => Status == TaskStatus.Succeeded ? 1f : Math.Min(1f, _flownS / _targetS);

        public void Update(Paraglider pg, float dt)
        {
            if (Status != TaskStatus.Running) return;
            if (TaskRules.Flying(pg))
            {
                _flownS += dt;
                if (_flownS >= _targetS) { Status = TaskStatus.Succeeded; return; }
            }
            if (pg.CurrentState == Paraglider.State.Crashed || pg.CurrentState == Paraglider.State.InTree) Fail("MS_FAIL_CRASH");
            else if (_flownS > 0f && TaskRules.Ended(pg)) Fail("MS_FAIL_LANDED");
        }

        void Fail(string key) { Status = TaskStatus.Failed; FailKey = key; }
    }

    /// <summary>Posé de précision (mission) : la voile posée (état Landed) à `SuccessRadiusM` ou moins de la cible.
    /// Points : 100 au centre, 0 à `ZeroM` et au-delà. Un posé plus loin, ou une chute, est un échec.</summary>
    public sealed class PrecisionTask : IFlightTask
    {
        /// <summary>Rayon du posé réussi (m).</summary>
        public const float SuccessRadiusM = 35f;
        /// <summary>Distance à partir de laquelle il ne reste plus de points (m).</summary>
        public const float ZeroM = 50f;

        readonly float _tx, _tz;
        float _distM = float.NaN;

        public PrecisionTask(float targetX, float targetZ) { _tx = targetX; _tz = targetZ; }

        public TaskStatus Status { get; private set; }
        public string FailKey { get; private set; } = "";
        /// <summary>Distance du pilote au centre de la cible (m) ; NaN avant le posé.</summary>
        public float DistanceM => _distM;
        public float Score { get; private set; }
        public static float Points(float distM) => Math.Max(0f, Math.Min(100f, 100f * (1f - distM / ZeroM)));
        public string ObjectiveKey => Status == TaskStatus.Running ? "MS_OBJ_PRECISION" : "";
        public float Progress => Status == TaskStatus.Running ? 0f : 1f;

        public void Update(Paraglider pg, float dt)
        {
            if (Status != TaskStatus.Running) return;
            if (pg.CurrentState == Paraglider.State.Landed)
            {
                var p = TaskRules.PilotXZ(pg);
                _distM = TaskRules.Horizontal(p.X, p.Y, _tx, _tz);
                Score = Points(_distM);
                if (_distM <= SuccessRadiusM) Status = TaskStatus.Succeeded;
                else { Status = TaskStatus.Failed; FailKey = "MS_FAIL_PRECISION_FAR"; }
            }
            else if (TaskRules.Ended(pg))
            {
                Status = TaskStatus.Failed;
                FailKey = "MS_FAIL_CRASH";
            }
        }
    }
}
