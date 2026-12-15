using System;
using System.Collections.Generic;
using System.Numerics;

// Faisabilité des missions (v17) : estimation avant de jouer, à partir du relief réel de la région et de la finesse de
// la voile de départ. Sans ascendance, la finesse requise est la distance à parcourir divisée par la perte d'altitude
// utile (du décollage à l'arrivée, sol + marge) ; une mission de balises doit aussi ne pas exiger de passer au-dessus
// d'un sommet plus haut que le décollage. Le vent n'est pas pris en compte (estimation). Une mission sans ascendance
// doit tenir avec la finesse de la voile ; une mission dont le préréglage a des thermiques tient avec une marge de
// finesse et une montée limitée (les thermiques font le reste). v27 : une mission de gain (Altitude) n'est plus faisable sur la
// seule foi du préréglage : il faut une ascendance mesurée (vent vertical > chute de la voile) dans LiftReachM du décollage.
namespace ChMickair.Sim
{
    /// <summary>Résultat de l'estimation d'une mission.</summary>
    public readonly struct FeasibilityReport
    {
        /// <summary>Finesse requise, sans ascendance (distance / perte d'altitude utile). ∞ si la mission monte.</summary>
        public readonly float RequiredGlide;
        /// <summary>Gain d'altitude à faire avant les balises (m) : ≤ 0 quand le relief reste sous le décollage.</summary>
        public readonly float ClimbNeededM;
        /// <summary>Hauteur au-dessus du sol à l'arrivée, en planant à la finesse de la voile (m).</summary>
        public readonly float ArrivalAglM;
        public readonly bool FeasibleWithoutLift, FeasibleWithThermals;

        public FeasibilityReport(float required, float climb, float arrival, bool noLift, bool thermals)
        {
            RequiredGlide = required; ClimbNeededM = climb; ArrivalAglM = arrival;
            FeasibleWithoutLift = noLift; FeasibleWithThermals = thermals;
        }

        /// <summary>Faisable : sans ascendance, ou avec les thermiques du préréglage.</summary>
        public bool Feasible => FeasibleWithoutLift || FeasibleWithThermals;
    }

    public static class MissionFeasibility
    {
        /// <summary>Marge au-dessus du sol exigée à l'arrivée (balise ou point d'arrivée, m).</summary>
        public const float ClearanceM = 50f;
        /// <summary>Avec thermiques : finesse requise jusqu'à ce facteur de celle de la voile.</summary>
        public const float ThermalGlideFactor = 1.3f;
        /// <summary>Avec thermiques : montée maximale avant les balises (m).</summary>
        public const float ThermalClimbM = 300f;
        /// <summary>Préréglage « thermique » : force des thermiques au moins égale à (m/s).</summary>
        public const float ThermalMinMs = 1.5f;
        /// <summary>Chute de la voile de départ (m/s) : une ascendance doit la dépasser pour faire monter le pilote.</summary>
        public const float LiftSinkMs = 1.15f;
        /// <summary>Mission de gain (Lift) : rayon atteignable depuis le décollage (m), et part minimale des instants de la
        /// journée (0 à 1 800 s) où l'ascendance doit exister.</summary>
        public const float LiftReachM = 2500f, LiftMinShare = 1f / 3f;

        public static FeasibilityReport Evaluate(MissionDef m, RegionData region, float wingGlide)
        {
            if (m.Kind == MissionKind.HikeFly)
            {
                // v30 : le vol part du décollage désigné (comme une mission de balises) ; la marche depuis le lieu bas doit
                // rester sous WalkPace.MaxWalkS (estimation de Naismith sur le relief, sentier compris).
                var flight = new MissionDef { Id = m.Id, Kind = MissionKind.Gates, Launch = m.Launch, GatePois = m.GatePois, Preset = m.Preset };
                var rf = Evaluate(flight, region, wingGlide);
                bool walkOk = WalkPace.EstimateS(region, m.WalkFrom, m.Launch) <= WalkPace.MaxWalkS;
                return new FeasibilityReport(rf.RequiredGlide, rf.ClimbNeededM, rf.ArrivalAglM, rf.FeasibleWithoutLift && walkOk, rf.FeasibleWithThermals && walkOk);
            }
            var preset = WeatherPreset.ById(m.Preset);
            bool thermal = preset != null && preset.ThermalMs >= ThermalMinMs;
            var launch = region.Poi(m.Launch);
            if (launch == null) return new FeasibilityReport(float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity, false, false);
            float h0 = launch.Y;
            if (m.Kind == MissionKind.Altitude)
            {
                // Une mission de gain se fait dans l'ascendance : faisable si le vent mesuré (relief, préréglage, heure) dépasse
                // la chute de la voile dans LiftReachM, à au moins LiftMinShare des instants (v27 : mesure, plus le seul préréglage).
                float share = LiftShare(region, preset, launch.X, launch.Z, LiftReachM, LiftSinkMs);
                return new FeasibilityReport(0f, float.NegativeInfinity, h0 - region.GroundAt(launch.X, launch.Z), false, share >= LiftMinShare);
            }
            if (m.Kind == MissionKind.Duration)
            {
                // v30 : tenir l'air `TargetM` s. Sans ascendance, la hauteur utile du décollage ne suffit pas (le planeur descend
                // à ~1,15 m/s) ; avec les thermiques du préréglage, la durée se tient en tournant dans la colonne.
                float aboveGround = h0 - region.GroundAt(launch.X, launch.Z);
                bool noLiftOk = aboveGround / LiftSinkMs >= m.TargetM;
                return new FeasibilityReport(0f, float.NegativeInfinity, aboveGround, noLiftOk, thermal);
            }

            float length, groundEnd, climb = float.NegativeInfinity;
            switch (m.Kind)
            {
                case MissionKind.Precision:
                {
                    var t = region.Poi(m.Target);
                    if (t == null) return new FeasibilityReport(float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity, false, false);
                    length = Horizontal(launch.X, launch.Z, t.X, t.Z);
                    groundEnd = region.GroundAt(t.X, t.Z);   // on se pose : pas de marge
                    break;
                }
                case MissionKind.Distance:
                {
                    // Le pilote choisit la direction la plus favorable (sol le plus bas à la distance demandée).
                    length = m.TargetM;
                    groundEnd = float.PositiveInfinity;
                    for (int k = 0; k < 16; k++)
                    {
                        double a = k * Math.PI / 8.0;
                        float g = region.GroundAt(launch.X + (float)Math.Sin(a) * m.TargetM, launch.Z - (float)Math.Cos(a) * m.TargetM);
                        if (g < groundEnd) groundEnd = g;
                    }
                    groundEnd += ClearanceM;
                    break;
                }
                default:   // balises : parcours dans l'ordre, sommets à franchir, arrivée à la dernière balise
                {
                    float x = launch.X, z = launch.Z, highest = float.NegativeInfinity;
                    length = 0f;
                    foreach (var id in m.GatePois)
                    {
                        var p = region.Poi(id);
                        if (p == null) return new FeasibilityReport(float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity, false, false);
                        length += Horizontal(x, z, p.X, p.Z);
                        x = p.X; z = p.Z;
                        highest = Math.Max(highest, region.GroundAt(p.X, p.Z) + ClearanceM);
                    }
                    climb = m.GatePois.Length == 0 ? float.NegativeInfinity : highest - h0;
                    groundEnd = region.GroundAt(x, z) + ClearanceM;
                    break;
                }
            }

            float loss = h0 - groundEnd;
            float required = loss > 0f && length > 0f ? length / loss : (length > 0f ? float.PositiveInfinity : 0f);
            float arrival = h0 - length / wingGlide - (groundEnd - (m.Kind == MissionKind.Precision ? 0f : ClearanceM));
            bool noLift = required <= wingGlide && climb <= 0f;
            bool withThermals = thermal && required <= wingGlide * ThermalGlideFactor && climb <= ThermalClimbM;
            return new FeasibilityReport(required, climb, arrival, noLift, withThermals);
        }

        /// <summary>Part des instants (0 à 1 800 s, pas de 150 s, préréglage fixé au départ) où le vent vertical dépasse `sinkMs`
        /// quelque part dans `radiusM` autour de (x, z), à 100, 200 ou 300 m au-dessus du sol (maille de 150 m). 0 si le
        /// préréglage est inconnu. Mesure sur le modèle Weather, comme le vol réel ; coût : quelques dizaines de milliers de
        /// vitesses du vent par appel.</summary>
        public static float LiftShare(RegionData region, WeatherPreset preset, float x, float z, float radiusM, float sinkMs)
        {
            if (preset == null) return 0f;
            var w = new Weather(region, preset, 1) { Dynamic = false };
            int ok = 0, total = 0;
            for (double t = 0; t <= 1800; t += 150)
            {
                w.TimeS = t;
                w.Update(t);
                total++;
                if (AnyLiftAt(region, w, x, z, radiusM, sinkMs, (float)t)) ok++;
            }
            return ok / (float)total;
        }

        static bool AnyLiftAt(RegionData region, Weather w, float x, float z, float radiusM, float sinkMs, float t)
        {
            const float grid = 150f;
            for (float px = x - radiusM; px <= x + radiusM; px += grid)
                for (float pz = z - radiusM; pz <= z + radiusM; pz += grid)
                {
                    float dx = px - x, dz = pz - z;
                    if (dx * dx + dz * dz > radiusM * radiusM) continue;
                    float ground = region.GroundAt(px, pz);
                    for (float agl = 100f; agl <= 300f; agl += 100f)
                        if (w.WindAt(new Vector3(px, ground + agl, pz), t).Y > sinkMs) return true;
                }
            return false;
        }

        static float Horizontal(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return MathF.Sqrt(dx * dx + dz * dz);
        }
    }
}
