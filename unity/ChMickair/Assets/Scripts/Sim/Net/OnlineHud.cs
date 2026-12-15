using System;

// Données du HUD de manche (docs/fr/regles-disciplines-en-ligne.md § 2.4), calculées côté pur pour que le HUD du jeu n'ait
// qu'à les formater (clés NET_HUD_*). Une seule structure ; les champs utiles dépendent de la discipline (`Kind`).
namespace ChMickair.Sim
{
    public struct OnlineHudData
    {
        public bool Valid;
        public CompetitionKind Kind;
        public bool Countdown;
        public int CountdownS;
        /// <summary>Chrono de la manche (s) et temps restant (s, au moins 0).</summary>
        public double ChronoS;
        public int TimeLeftS;
        /// <summary>Course et slalom : porte courante (1 à N), nombre de portes, tour courant et nombre de tours.</summary>
        public int Gate, Gates, Lap, Laps;
        public float SpeedKmh, VarioMs, AltitudeM;
        /// <summary>Gain d'altitude courant (m).</summary>
        public float GainM;
        /// <summary>Soaring : temps en l'air (s). Précision : distance à la cible (m), NaN une fois posé.</summary>
        public int AirTimeS;
        public float TargetM;
        public int Rank;
        public bool Ended;
    }

    public static class OnlineHud
    {
        /// <summary>HUD du pilote `pilot` (le local par défaut) dans la manche en cours.</summary>
        public static OnlineHudData Compute(OnlineRound round, NetPilot pilot = null)
        {
            var d = new OnlineHudData();
            pilot = pilot ?? round?.Local;
            if (round == null || round.Run == null || pilot == null || pilot.Entrant == null) return d;
            var run = round.Run;
            var e = pilot.Entrant;
            d.Valid = true;
            d.Kind = run.Kind;
            d.Countdown = run.Phase == RunPhase.Countdown;
            d.CountdownS = (int)Math.Ceiling(run.CountdownLeftS);
            d.ChronoS = run.RaceS;
            d.TimeLeftS = Math.Max(0, (int)Math.Ceiling(run.TimeLimitS - run.RaceS));
            d.Ended = e.Ended;
            d.AltitudeM = e.Position.Y;
            var g = pilot.Glider;
            if (g != null)
            {
                d.SpeedKmh = g.Airspeed * 3.6f;   // vitesse air, comme le HUD de vol (au sol, elle dépend du vent)
                d.VarioMs = g.Vario;
            }
            d.Gates = run.Course.Gates.Count;
            d.Gate = Math.Min(d.Gates, e.GatesPassed + 1);
            d.Laps = Math.Max(1, run.Course.Laps);
            d.Lap = Math.Min(d.Laps, e.LapsDone + 1);
            d.GainM = run.AltitudeGain(e);
            d.AirTimeS = (int)e.AirTimeS;
            d.TargetM = float.IsNaN(e.LiveDistanceM) ? e.DistanceM : e.LiveDistanceM;
            d.Rank = run.Ranking().FindIndex(s => s.Entrant == e) + 1;
            return d;
        }
    }
}
