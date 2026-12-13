using System.Numerics;

// Hike & fly (v30) : partir à pied d'un lieu bas (village ou atterrissage), monter à pied jusqu'à un décollage désigné,
// décoller et voler jusqu'au but. Le chronomètre court du départ à pied jusqu'à l'arrivée au but : il compte la marche
// ET le vol (plus bas = mieux). La marche est lue par l'appelant (UpdateOnFoot, à pied) ; le vol par Update (parapente).
// Décoller avant d'être arrivé au décollage désigné est un échec : il faut monter à pied. Le vol lui-même est une tâche
// de balises (GatesTask) ou de posé : la règle du but ne change pas.
namespace ChMickair.Sim
{
    public sealed class HikeFlyTask : IFlightTask
    {
        readonly float _launchX, _launchZ, _radiusM;
        readonly IFlightTask _flight;
        float _clockS, _walkS;

        public HikeFlyTask(float launchX, float launchZ, IFlightTask flight, float radiusM = WalkPace.WalkRadiusM)
        {
            _launchX = launchX; _launchZ = launchZ; _flight = flight; _radiusM = radiusM;
        }

        public TaskStatus Status { get; private set; }
        public string FailKey { get; private set; } = "";
        /// <summary>Vrai une fois arrivé à pied au décollage désigné.</summary>
        public bool Walked { get; private set; }
        /// <summary>Chronomètre total (s) depuis le départ à pied : marche, puis vol.</summary>
        public float ClockS => _clockS;
        /// <summary>Temps de marche jusqu'au décollage (s), figé à l'arrivée ; 0 tant que le pilote n'y est pas.</summary>
        public float WalkS => _walkS;
        /// <summary>Tâche de vol (balises ou posé) qui suit le décollage.</summary>
        public IFlightTask Flight => _flight;
        /// <summary>Score : temps total (s) quand la tâche de vol est réussie ; 0 sinon.</summary>
        public float Score => Status == TaskStatus.Succeeded ? _clockS : 0f;
        public string ObjectiveKey => Status != TaskStatus.Running ? "" : Walked ? "MS_OBJ_HIKE_FLY" : "MS_OBJ_HIKE_WALK";
        public float Progress => Status == TaskStatus.Succeeded ? 1f : Walked ? 0.5f + 0.5f * _flight.Progress : 0f;

        /// <summary>Un pas à pied (dt en s, position du marcheur) : le chronomètre court ; le décollage est atteint dans
        /// le rayon du décollage désigné.</summary>
        public void UpdateOnFoot(float x, float z, float dt)
        {
            if (Status != TaskStatus.Running) return;
            _clockS += dt;
            if (!Walked && TaskRules.Horizontal(x, z, _launchX, _launchZ) <= _radiusM)
            {
                Walked = true;
                _walkS = _clockS;
            }
        }

        /// <summary>Un pas en vol (parapente) : le chronomètre court ; la tâche de vol avance.</summary>
        public void Update(Paraglider pg, float dt)
        {
            if (Status != TaskStatus.Running) return;
            _clockS += dt;
            if (!Walked)
            {
                if (TaskRules.Flying(pg)) Fail("MS_FAIL_NOT_AT_LAUNCH");
                return;
            }
            _flight.Update(pg, dt);
            if (_flight.Status == TaskStatus.Succeeded) Status = TaskStatus.Succeeded;
            else if (_flight.Status == TaskStatus.Failed) Fail(_flight.FailKey);
        }

        void Fail(string key) { Status = TaskStatus.Failed; FailKey = key; }
    }
}
