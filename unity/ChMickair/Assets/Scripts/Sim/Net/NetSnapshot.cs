using System;
using System.Numerics;

// Instantané d'état d'un pilote distant (socle multijoueur, partie PURE).
//
// À ~1 Hz, chaque client diffuse un instantané léger de son pilote. Il sert à :
//  - faire entrer un retardataire (recalage fort) ;
//  - recaler doucement les petits écarts d'arrondi entre plateformes (voir `NetReconciler`).
//
// Capture ne lit que des champs publics de `Paraglider`. Le recalage fort repasse par
// `StartInFlight` (API publique, reconstruit l'arc des suspentes proprement) — jamais par une
// écriture brute de l'état interne, qui laisserait l'arc incohérent.
namespace ChMickair.Sim
{
    public struct NetSnapshot
    {
        public long Tick;
        public Vector3 Position;          // pilote, repère MONDE (v34 ; avant : relatif à l'origine de la voile, faux entre deux clients)
        public Vector3 Velocity;
        public float CanopyHeadingDeg;    // cap de la voile : c'est lui qui définit le virage
        public float HeadingDeg;          // cap du pilote
        public float TurnRateDeg;         // vitesse de rotation du cap de la voile (°/s)
        public float SpeedMs;             // vitesse air (horizontale) au moment de la capture
        public float BrakeLeft, BrakeRight, Speedbar, WeightShift;  // commandes effectives
        public Paraglider.State State;
        public bool FeetOnGround;

        public static NetSnapshot Capture(long tick, Paraglider pg)
        {
            var v = pg.Pilot.Velocity;
            float hs = MathF.Sqrt(v.X * v.X + v.Z * v.Z);
            return new NetSnapshot
            {
                Tick = tick,
                Position = pg.PilotWorldPosition(),   // v34 : repère MONDE (Pilot.Position est relatif à l'origine flottante de chaque voile)
                Velocity = v,
                CanopyHeadingDeg = pg.CanopyHeadingDeg,
                HeadingDeg = pg.HeadingDeg,
                TurnRateDeg = pg.TurnRateDeg,
                SpeedMs = hs,
                BrakeLeft = pg.BrakeLeft,
                BrakeRight = pg.BrakeRight,
                Speedbar = pg.Speedbar,
                WeightShift = pg.WeightShift,
                State = pg.CurrentState,
                FeetOnGround = pg.FeetOnGround,
            };
        }

        /// <summary>Distance pilote à pilote entre l'état local et cet instantané (m).</summary>
        public float ErrorM(Paraglider pg) => Vector3.Distance(pg.PilotWorldPosition(), Position);

        /// <summary>Fin de vol : l'état ne bougera plus (posé, tombé, arbre, secours) —
        // la session doit clore le pilote plutôt que le recaler en vol.</summary>
        public bool Terminal => State == Paraglider.State.Landed || State == Paraglider.State.Crashed
                             || State == Paraglider.State.InTree || State == Paraglider.State.Rescue
                             || State == Paraglider.State.Aborted;

        /// <summary>Recalage fort : (re)place le parapente en vol à cet instantané. Utilisé à
        // l'arrivée d'un retardataire et quand l'écart dépasse le seuil du réconciliateur.</summary>
        public void ApplyHard(Paraglider pg)
        {
            float speed = SimMath.Clamp(SpeedMs, 6f, 30f);
            pg.StartInFlight(Position, CanopyHeadingDeg * SimMath.Deg2Rad, speed);
        }

        /// <summary>Recalage doux : décale pilote ET voile du même delta (l'arc des suspentes
        // est préservé). Appelé par `NetReconciler` à chaque tick pendant le rattrapage.</summary>
        public void Nudge(Paraglider pg, Vector3 deltaPosition, Vector3 deltaVelocity)
        {
            pg.Pilot.Position += deltaPosition;
            pg.Pilot.Velocity += deltaVelocity;
            pg.Canopy.Position += deltaPosition;
            pg.Canopy.Velocity += deltaVelocity;
        }

        // Format filaire : tick (8) + position (12) + vitesse (12) + 8 flottants (32) + état (1)
        // + pieds au sol (1) = 66 octets. Flottants IEEE 754 little-endian explicites.
        public const int EncodedSize = 8 + 12 + 12 + 32 + 2;

        public int Encode(byte[] buffer)
        {
            int o = 0;
            PutU64(buffer, ref o, (ulong)Tick);
            PutF3(buffer, ref o, Position);
            PutF3(buffer, ref o, Velocity);
            PutF(buffer, ref o, CanopyHeadingDeg);
            PutF(buffer, ref o, HeadingDeg);
            PutF(buffer, ref o, TurnRateDeg);
            PutF(buffer, ref o, SpeedMs);
            PutF(buffer, ref o, BrakeLeft);
            PutF(buffer, ref o, BrakeRight);
            PutF(buffer, ref o, Speedbar);
            PutF(buffer, ref o, WeightShift);
            buffer[o++] = (byte)State;
            buffer[o++] = FeetOnGround ? (byte)1 : (byte)0;
            return o;
        }

        public static NetSnapshot Decode(byte[] buffer, int count)
        {
            var s = new NetSnapshot();
            if (count < EncodedSize) return s;
            int o = 0;
            s.Tick = (long)GetU64(buffer, ref o);
            s.Position = GetF3(buffer, ref o);
            s.Velocity = GetF3(buffer, ref o);
            s.CanopyHeadingDeg = GetF(buffer, ref o);
            s.HeadingDeg = GetF(buffer, ref o);
            s.TurnRateDeg = GetF(buffer, ref o);
            s.SpeedMs = GetF(buffer, ref o);
            s.BrakeLeft = GetF(buffer, ref o);
            s.BrakeRight = GetF(buffer, ref o);
            s.Speedbar = GetF(buffer, ref o);
            s.WeightShift = GetF(buffer, ref o);
            s.State = (Paraglider.State)buffer[o++];
            s.FeetOnGround = buffer[o++] != 0;
            return s;
        }

        static void PutU64(byte[] b, ref int o, ulong v)
        {
            for (int i = 0; i < 8; i++) b[o + i] = (byte)(v >> (i * 8));
            o += 8;
        }

        static ulong GetU64(byte[] b, ref int o)
        {
            ulong v = 0;
            for (int i = 0; i < 8; i++) v |= (ulong)b[o + i] << (i * 8);
            o += 8;
            return v;
        }

        static void PutF(byte[] b, ref int o, float v)
        {
            var bits = unchecked((uint)BitConverter.SingleToInt32Bits(v));   // concordance : API disponible dans le .NET Standard 2.1 de Unity
            b[o++] = (byte)bits; b[o++] = (byte)(bits >> 8); b[o++] = (byte)(bits >> 16); b[o++] = (byte)(bits >> 24);
        }

        static float GetF(byte[] b, ref int o)
        {
            uint bits = b[o] | (uint)b[o + 1] << 8 | (uint)b[o + 2] << 16 | (uint)b[o + 3] << 24;
            o += 4;
            return BitConverter.Int32BitsToSingle(unchecked((int)bits));
        }

        static void PutF3(byte[] b, ref int o, Vector3 v)
        {
            PutF(b, ref o, v.X); PutF(b, ref o, v.Y); PutF(b, ref o, v.Z);
        }

        static Vector3 GetF3(byte[] b, ref int o) => new Vector3(GetF(b, ref o), GetF(b, ref o), GetF(b, ref o));
    }
}
