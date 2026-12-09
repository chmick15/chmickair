using System;
using System.Collections.Generic;
using System.Numerics;

// Mesures de vol en air calme, au-dessus d'un sol plat très bas.
// Utilisé par l'outil d'étalonnage et par les tests automatiques
// (critères § 12 du dossier docs/recherche/physique-reference.md).
// Conditions par défaut du dossier : 1 000 m ISA, PTV 85 kg, vitesses VRAIES (TAS).
namespace ChMickair.Sim
{
    public static class FlightBench
    {
        public const float Dt = 1f / 120f;
        public const float DefaultAltitude = 1000f;
        public const float DefaultPtv = 85f;

        /// <summary>Résultat d'un vol stabilisé.</summary>
        public struct SteadyResult
        {
            public float Kmh, Sink, Glide, Alpha, Bank, G;
            public float BrakeCm;
            public bool Stalled;
            public Paraglider.State State;
            public float MaxCollapsedFraction;   // fermeture la plus forte vue pendant la mesure (0 : aucune)
            public override string ToString()
                => $"{BrakeCm,4:F0} cm : {Kmh:F1} km/h, chute {Sink:F2} m/s, finesse {Glide:F2}, α {Alpha:F1}°, roulis {Bank:F1}°, G {G:F2}{(Stalled ? " DÉCROCHÉ" : "")}";
        }

        /// <summary>Résultat d'un virage stabilisé (un tour complet).</summary>
        public struct TurnResult
        {
            public float Period, Bank, Sink, Speed, G, Omega;
            public override string ToString() => $"360° en {Period:F1} s, inclinaison {Bank:F1}°, chute {Sink:F2} m/s, V {Speed:F1} m/s, G {G:F2}";
        }

        public static Heightfield FlatWorld()
            => Heightfield.FromArrays(-1.0e6f, -1.0e6f, 2.0e6f, 2, new float[] { 0f, 0f, 0f, 0f });

        public static Paraglider Make(WingSpec spec, float altitude = DefaultAltitude, float ptv = DefaultPtv, Atmosphere atmosphere = null, Vector3? start = null)
        {
            var pg = new Paraglider(spec, FlatWorld(), atmosphere ?? new Atmosphere());
            pg.PilotMass = ptv - spec.CanopyMass;
            var p = start ?? Vector3.Zero;
            pg.StartInFlight(new Vector3(p.X, altitude, p.Z), 0f);
            return pg;
        }

        /// <summary>Vol stabilisé : commandes en fractions (freins : de BrakeHandTravelCm ;
        /// accélérateur : de la course), 40 s de mise en régime, moyenne sur 15 s.</summary>
        public static SteadyResult Steady(WingSpec spec, float brakeL, float brakeR, float bar, float settleS = 40f,
                                          float altitude = DefaultAltitude, float ptv = DefaultPtv, float dt = Dt, Atmosphere atmosphere = null, Vector3? start = null)
        {
            var pg = Make(spec, altitude, ptv, atmosphere, start);
            int settle = (int)(settleS / dt);
            int ramp = (int)(2f / dt);
            for (int i = 0; i < settle; i++)
            {
                float k = SimMath.Clamp(i / (float)ramp, 0f, 1f);
                pg.CmdBrakeLeft = brakeL * k;
                pg.CmdBrakeRight = brakeR * k;
                pg.CmdSpeedbar = bar * k;
                pg.Step(dt);
            }
            return Measure(pg, 15f, dt);
        }

        /// <summary>Moyenne des grandeurs de vol sur `seconds`.</summary>
        public static SteadyResult Measure(Paraglider pg, float seconds, float dt = Dt)
        {
            double sumV = 0, sumSink = 0, sumGs = 0, sumAlpha = 0, sumBank = 0, sumG = 0;
            int n = (int)(seconds / dt);
            bool stalled = false;
            float maxCollapsed = 0f;
            for (int i = 0; i < n; i++)
            {
                pg.Step(dt);
                sumV += pg.Airspeed;
                sumSink += -pg.Vario;
                sumGs += pg.GroundSpeed;
                sumAlpha += pg.AngleOfAttackDeg;
                sumBank += pg.BankDeg;
                sumG += pg.GLoad;
                stalled = stalled || pg.Stalled;
                maxCollapsed = MathF.Max(maxCollapsed, pg.CollapsedFraction);
            }
            float sink = (float)(sumSink / n);
            return new SteadyResult
            {
                Kmh = (float)(sumV / n * 3.6),
                Sink = sink,
                Glide = (float)(sumGs / n) / MathF.Max(sink, 0.01f),
                Alpha = (float)(sumAlpha / n),
                Bank = (float)(sumBank / n),
                G = (float)(sumG / n),
                BrakeCm = 0.5f * (pg.BrakeLeftCm + pg.BrakeRightCm),
                Stalled = stalled,
                MaxCollapsedFraction = maxCollapsed,
                State = pg.CurrentState,
            };
        }

        /// <summary>Vol stabilisé, freins symétriques en cm de course de main.</summary>
        public static SteadyResult SteadyBrakeCm(WingSpec spec, float brakeCm, float settleS = 40f)
        {
            float f = brakeCm / spec.BrakeHandTravelCm;
            var r = Steady(spec, f, f, 0f, settleS);
            r.BrakeCm = brakeCm;
            return r;
        }

        /// <summary>Polaire aux freins : de 0 à maxCm par pas de stepCm.</summary>
        public static List<SteadyResult> BrakePolar(WingSpec spec, float maxCm = 80f, float stepCm = 2.5f)
        {
            var list = new List<SteadyResult>();
            for (float cm = 0f; cm <= maxCm + 1e-3f; cm += stepCm)
                list.Add(SteadyBrakeCm(spec, cm));
            return list;
        }

        /// <summary>Virage stabilisé avec un seul frein (droit) et la sellette : 20 s de mise
        /// en régime, puis un tour complet.</summary>
        public static TurnResult Turn(WingSpec spec, float brake, float shift = 0f, float settleS = 20f)
        {
            var pg = Make(spec);
            for (int i = 0; i < (int)(settleS * 120); i++)
            {
                pg.CmdBrakeRight = brake * SimMath.Clamp(i / 240f, 0f, 1f);
                pg.WeightShift = shift * SimMath.Clamp(i / 240f, 0f, 1f);
                pg.Step(Dt);
            }
            return MeasureTurn(pg);
        }

        public static TurnResult MeasureTurn(Paraglider pg, float maxS = 120f)
        {
            float prev = pg.CanopyHeadingDeg;
            double turned = 0, t = 0, bank = 0, sink = 0, speed = 0, g = 0;
            int n = 0;
            while (turned < 360.0 && t < maxS)
            {
                pg.Step(Dt);
                t += Dt;
                float d = WrapF(pg.CanopyHeadingDeg - prev, -180f, 180f);
                turned += MathF.Abs(d);
                prev = pg.CanopyHeadingDeg;
                bank += MathF.Abs(pg.BankDeg);
                sink += -pg.Vario;
                speed += new Vector2(pg.Pilot.Velocity.X, pg.Pilot.Velocity.Z).Length();
                g += pg.GLoad;
                n++;
            }
            return new TurnResult
            {
                Period = (float)t, Bank = (float)(bank / n), Sink = (float)(sink / n),
                Speed = (float)(speed / n), G = (float)(g / n), Omega = (float)(turned * SimMath.Deg2Rad / t),
            };
        }

        /// <summary>Équivalent de wrapf() : ramène v dans [min, max[.</summary>
        public static float WrapF(float v, float min, float max)
        {
            float range = max - min;
            if (range == 0f) return min;
            return v - range * MathF.Floor((v - min) / range);
        }
    }
}
