using System;
using System.Numerics;

// Modèle simplifié (polaire) d'un parapente, pour les IA de compétition loin du joueur (jalon 6). Même air que le joueur
// (Atmosphere : vent et thermiques), mêmes commandes que le pilote virtuel (AiCommand), mais sans les voiles ni les
// suspentes : vitesse, sinus de la polaire, cap et dérive. Choix documenté dans docs/fr/jalon-06-competitions.md :
//   - vitesse : trim 38 km/h, accélérateur jusqu'à 50 km/h, freins jusqu'à 27 km/h ;
//   - sinus : 1,2 m/s au trim (mesuré sur la Niko Bio simulée : 1,21 m/s), parabole autour du trim ; le virage et les freins
//     l'augmentent (PolarTests vérifie l'écart avec la physique complète) ;
//   - virage : le cap tourne de 48°/s × frein de virage (mesuré : 25°/s au frein de 0,5, soit un enroulement d'environ 20 m
//     de rayon à 10 m/s) et de 7°/s × sellette (mesuré) ; le frein de virage fait perdre 2,6 m/s de vitesse à fond ;
//   - obstacles (arbres, relief fin) ignorés : la trajectoire d'une IA lointaine n'est pas observée.
namespace ChMickair.Sim
{
    public sealed class PolarFlight
    {
        public const float TrimMs = 10.6f;      // 38 km/h
        public const float TopMs = 13.9f;       // 50 km/h (accélérateur à fond)
        public const float MinMs = 7.5f;        // 27 km/h (freins à fond)
        public const float MinSinkMs = 1.2f;    // sinus au trim
        public const float SinkK = 0.092f;      // m/s de sinus par (m/s)² d'écart au trim
        public const float TurnSinkK = 0.6f;    // sinus × (1 + k·|virage|)
        public const float FlareSinkK = 0.5f;   // sinus × (1 + k·freins)
        public const float TurnSlowMs = 2.6f;   // perte de vitesse à fond en virage (m/s)
        public const float TurnRateDegPerS = 48f;
        public const float ShiftRateDegPerS = 7f;
        public const float SpeedInertiaPerS = 2f;

        public float X, Y, Z;
        /// <summary>Cap (degrés, 0 = −z), vitesse air (m/s) et vario (m/s).</summary>
        public float HeadingDeg, AirspeedMs = TrimMs, VarioMs;
        public bool Landed;

        /// <summary>Vitesse air visée pour une commande (m/s).</summary>
        public static float TargetSpeed(float speedbar, float flare, float turn) =>
            TrimMs + (TopMs - TrimMs) * SimMath.Clamp(speedbar, 0f, 1f) - (TrimMs - MinMs) * SimMath.Clamp(flare, 0f, 1f)
            - TurnSlowMs * MathF.Abs(SimMath.Clamp(turn, -1f, 1f));

        /// <summary>Sinus (m/s) à une vitesse air, hors virage et freins.</summary>
        public static float SinkAt(float airspeed)
        {
            float d = airspeed - TrimMs;
            return MinSinkMs + SinkK * d * d;
        }

        /// <summary>Place le parapente (début de manche, ou retour d'une IA physique à la polaire).</summary>
        public void Set(Vector3 pos, float headingDeg, float airspeedMs, float varioMs)
        {
            X = pos.X; Y = pos.Y; Z = pos.Z;
            HeadingDeg = headingDeg;
            AirspeedMs = airspeedMs;
            VarioMs = varioMs;
            Landed = false;
        }

        /// <summary>Un pas (dt en s) ; `ground` = relief (x, z) → hauteur, `t` = temps de l'air.</summary>
        public void Step(float dt, Atmosphere air, Func<float, float, float> ground, float t, in AiCommand c)
        {
            if (Landed) return;
            float turn = SimMath.Clamp(c.Turn, -1f, 1f);
            float shift = SimMath.Clamp(c.Shift, -1f, 1f);
            float flare = SimMath.Clamp(c.Flare, 0f, 1f);
            float target = TargetSpeed(c.Speedbar, flare, turn);
            AirspeedMs += (target - AirspeedMs) * MathF.Min(1f, SpeedInertiaPerS * dt);
            HeadingDeg = PosMod(HeadingDeg + (TurnRateDegPerS * turn + ShiftRateDegPerS * shift) * dt, 360f);

            var w = air.WindAt(new Vector3(X, Y, Z), t);
            float sink = SinkAt(AirspeedMs) * (1f + TurnSinkK * MathF.Abs(turn) + FlareSinkK * flare);
            float vh = MathF.Sqrt(MathF.Max(0f, AirspeedMs * AirspeedMs - sink * sink));
            float h = HeadingDeg * SimMath.Deg2Rad;
            X += (w.X + vh * MathF.Sin(h)) * dt;
            Z += (w.Z - vh * MathF.Cos(h)) * dt;
            Y += (w.Y - sink) * dt;
            VarioMs = w.Y - sink;

            float g = ground(X, Z);
            if (Y <= g)
            {
                Y = g;
                Landed = true;
                VarioMs = 0f;
            }
        }

        static float PosMod(float x, float m)
        {
            float r = x % m;
            return r < 0f ? r + m : r;
        }
    }
}
