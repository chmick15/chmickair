using System;
using System.Collections.Generic;

// Faisabilité des missions (v17) : estimation avant de jouer, à partir du relief réel de la région et de la finesse de
// la voile de départ. Sans ascendance, la finesse requise est la distance à parcourir divisée par la perte d'altitude
// utile (du décollage à l'arrivée, sol + marge) ; une mission de balises doit aussi ne pas exiger de passer au-dessus
// d'un sommet plus haut que le décollage. Le vent n'est pas pris en compte (estimation). Une mission sans ascendance
// doit tenir avec la finesse de la voile ; une mission dont le préréglage a des thermiques tient avec une marge de
// finesse et une montée limitée (les thermiques font le reste).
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

        public static FeasibilityReport Evaluate(MissionDef m, RegionData region, float wingGlide)
        {
            var preset = WeatherPreset.ById(m.Preset);
            bool thermal = preset != null && preset.ThermalMs >= ThermalMinMs;
            var launch = region.Poi(m.Launch);
            if (launch == null) return new FeasibilityReport(float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity, false, false);
            float h0 = launch.Y;
            if (m.Kind == MissionKind.Lift)
            {
                // Une mission de gain se fait dans l'ascendance par définition : faisable si le préréglage a des thermiques.
                return new FeasibilityReport(0f, float.NegativeInfinity, h0 - region.GroundAt(launch.X, launch.Z), false, thermal);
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

        static float Horizontal(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return MathF.Sqrt(dx * dx + dz * dz);
        }
    }
}
