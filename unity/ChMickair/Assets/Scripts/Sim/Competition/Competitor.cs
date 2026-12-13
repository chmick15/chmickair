using System;
using System.Numerics;

// Concurrent virtuel (jalon 6, compétitions) : un pilote (AiPilot) sur un parapente. Deux modèles de vol selon la distance
// au joueur : la physique COMPLÈTE (Paraglider, mêmes voiles que le joueur) à moins de FullRadiusM, la polaire simplifiée
// (PolarFlight) au-delà. Le passage de l'un à l'autre garde la position, le cap, la vitesse air et le vario. Les IA n'ont
// pas d'incidents (fermetures, vrilles) : elles pilotent proprement, leurs erreurs viennent de leur niveau.
namespace ChMickair.Sim
{
    /// <summary>Monde de vol partagé : air, relief (maille et fonction de hauteur), obstacles du monde (arbres).</summary>
    public sealed class FlightWorld
    {
        public Atmosphere Air;
        public Heightfield Hf;
        public Func<float, float, float> Ground;
        public IObstacles Obstacles;
    }

    /// <summary>Un pilote virtuel du plateau : nom, voile (modèle et taille du catalogue), niveau, graine.</summary>
    public sealed class AiEntry
    {
        public string Name = "";
        public string WingModel = "";
        public string Size = "M";
        public AiLevel Level;
        public ulong Seed;
    }

    public sealed class Competitor
    {
        /// <summary>Distance au joueur en dessous de laquelle la physique complète est utilisée (m).</summary>
        public const float FullRadiusM = 500f;
        /// <summary>Pas de physique entre deux décisions de pilotage (v26) : la physique reste à 120 Hz, le pilote (vent local,
        /// relief du trajet, décision) ne décide que toutes les 4 fois (30 Hz). La commande tenue sert aux pas intermédiaires.</summary>
        public const int DecideEvery = 4;
        /// <summary>Physique complète (v28) : un pas de Paraglider sur FullEvery pas de 120 Hz (60 Hz), la commande tenue entre
        /// deux pas. Le pas porte le temps écoulé : la trajectoire reste celle de la physique, à la tolérance près.</summary>
        public const int FullEvery = 2;
        float _fullDt;
        int _fullTicks;

        public readonly AiEntry Entry;
        public readonly AiPilot Pilot;
        public readonly PolarFlight Polar = new PolarFlight();
        Paraglider _full;
        bool _useFull;
        // Décision tenue (v26) : pas accumulés depuis la dernière décision et commande en cours.
        int _stepsSinceDecision = DecideEvery;
        float _decideDt;
        AiCommand _held;

        /// <summary>Fin de vol : posé, tombé, arbre ou abandon (la manche ne le fait plus avancer).</summary>
        public bool Ended { get; private set; }
        /// <summary>Posé (debout ou voile posée) ; faux si tombé (ou arbre).</summary>
        public bool Landed { get; private set; }

        public Competitor(AiEntry entry)
        {
            Entry = entry ?? throw new ArgumentNullException(nameof(entry));
            Pilot = new AiPilot(entry.Level, entry.Seed);
        }

        /// <summary>Vrai quand l'IA vole en physique complète.</summary>
        public bool IsFull => _useFull;
        /// <summary>Parapente physique (null tant que l'IA n'a pas volé en physique complète, ou hors de cette zone).</summary>
        public Paraglider Full => _useFull ? _full : null;

        /// <summary>Position du pilote (repère de la simulation).</summary>
        public Vector3 Position => _useFull ? _full.PilotWorldPosition() : new Vector3(Polar.X, Polar.Y, Polar.Z);
        public float HeadingDeg => _useFull ? _full.HeadingDeg : Polar.HeadingDeg;
        public float VarioMs => _useFull ? _full.Vario : Polar.VarioMs;

        /// <summary>Place l'IA en vol au départ (position, cap) : vitesse de trim, vario nul, polaire.</summary>
        public void Place(Vector3 pos, float headingDeg)
        {
            Polar.Set(pos, headingDeg, PolarFlight.TrimMs, 0f);
            _useFull = false;
            Ended = false;
            Landed = false;
            Pilot.Reset();
            _stepsSinceDecision = DecideEvery;
            _decideDt = 0f;
            _held = default;
        }

        /// <summary>Un pas (dt en s). `focus` = position du joueur (LOD) ; (tx, tz) = point visé, tAlt = sol à ce point ;
        /// `fullRadiusM` = seuil de la physique complète (les tests le forcent à l'infini).</summary>
        public void Step(float dt, float t, FlightWorld w, Vector3 focus, float tx, float tz, float tAlt, bool landing, float fullRadiusM,
                         float ceilingM = float.MaxValue)
        {
            if (Ended) return;
            bool near = Vector3.Distance(Position, focus) < fullRadiusM;
            if (near && !_useFull) EnterFull(w);
            else if (!near && _useFull) LeaveFull();

            // Décision (v26) : seulement toutes les DecideEvery pas ; le temps compté est celui écoulé depuis la dernière.
            _decideDt += dt;
            _stepsSinceDecision++;
            if (_stepsSinceDecision >= DecideEvery)
            {
                var p = Position;
                var wind = w.Air.WindAt(p, t);   // le pilote sent le vent local (compensation à l'approche)
                var sense = new AiSense
                {
                    X = p.X, Y = p.Y, Z = p.Z, HeadingDeg = HeadingDeg, Vario = VarioMs,
                    AglM = p.Y - w.Ground(p.X, p.Z),
                    TargetX = tx, TargetZ = tz, TargetAltM = tAlt, Landing = landing,
                    PathGroundM = MaxGroundAlong(w, p.X, p.Z, tx, tz),
                    CeilingM = ceilingM, WindX = wind.X, WindZ = wind.Z, Air = w.Air, TimeS = t,
                };
                _held = Pilot.Decide(sense, _decideDt);
                _decideDt = 0f;
                _stepsSinceDecision = 0;
            }
            var cmd = _held;
            if (_useFull)
            {
                Actuate(_full, cmd);
                _fullDt += dt;
                if (++_fullTicks < FullEvery) return;
                _full.Step(_fullDt);
                _fullDt = 0f;
                _fullTicks = 0;
                if (TaskRules.Ended(_full))
                {
                    Ended = true;
                    Landed = _full.CurrentState == Paraglider.State.Landed;
                }
            }
            else
            {
                Polar.Step(dt, w.Air, w.Ground, t, cmd);
                if (Polar.Landed) { Ended = true; Landed = true; }
            }
        }

        /// <summary>Plus haut sol sur 8 points du trajet (x, z) → (tx, tz), extrémités exclues.</summary>
        static float MaxGroundAlong(FlightWorld w, float x, float z, float tx, float tz)
        {
            float m = float.NegativeInfinity;
            for (int k = 1; k <= 8; k++)
            {
                float f = k / 9f;
                m = MathF.Max(m, w.Ground(x + (tx - x) * f, z + (tz - z) * f));
            }
            return m;
        }

        /// <summary>Commandes de l'IA sur le parapente physique : mêmes entrées que le clavier (freins, accélérateur).</summary>
        public static void Actuate(Paraglider pg, AiCommand c)
        {
            pg.CmdBrakeLeft = SimMath.Clamp(c.Flare + MathF.Max(0f, -c.Turn), 0f, 1f);
            pg.CmdBrakeRight = SimMath.Clamp(c.Flare + MathF.Max(0f, c.Turn), 0f, 1f);
            pg.CmdSpeedbar = SimMath.Clamp(c.Speedbar, 0f, 1f);
            pg.WeightShift = SimMath.Clamp(c.Shift, -1f, 1f);
            pg.RunInput = 0f;
            pg.RaiseInput = 0f;
            pg.BigEars = false;
        }

        void EnterFull(FlightWorld w)
        {
            if (_full == null)
            {
                _full = new Paraglider(WingRange.SpecOf(Entry.WingModel, Entry.Size), w.Hf, w.Air) { IncidentsEnabled = false };
            }
            _full.Atmosphere = w.Air;
            _full.Hf = w.Hf;
            _full.Obstacles = w.Obstacles ?? NoObstacles.Instance;
            _fullDt = 0f;
            _fullTicks = 0;
            _full.StartInFlight(new Vector3(Polar.X, Polar.Y, Polar.Z), Polar.HeadingDeg * SimMath.Deg2Rad, MathF.Max(Polar.AirspeedMs, 6f));
            _useFull = true;
        }

        void LeaveFull()
        {
            var p = _full.PilotWorldPosition();
            Polar.Set(p, _full.HeadingDeg, _full.Airspeed, _full.Vario);
            _useFull = false;
        }
    }
}
