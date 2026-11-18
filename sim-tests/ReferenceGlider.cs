using System;
using System.Numerics;

// Modèle de RÉFÉRENCE (bancs et tests seulement, pas dans le jeu) : parapente rigide à 6 degrés de liberté, aérodynamique
// par dérivées globales (forme des modèles parafoil-charge de la littérature : Slegers & Costello 2003, Iacomini &
// Cerimele). Sert à comparer, à entrées égales, le virage et la spirale du modèle à panneaux (§ 15.21).
// Repère corps : x vers l'avant, y vers la droite, z vers le bas (convention aéronautique). Monde : z vers le bas.
namespace ChMickair.Sim.Tests
{
    public sealed class ReferenceGlider
    {
        // Géométrie et masse (Bios S, 85 kg).
        public float Mass = 85f, Area = 22.02f, Span = 9.32f, Chord = 2.72f, Rho = 1.112f;
        public float LineLength = 6.9f;              // voile → pilote
        public float CgBelowCanopy = 6.2f;           // CG du système sous la voile (le pilote domine la masse)
        public float PilotCdA = 0.44f;
        // Inerties du système (kg·m²) : pendule pilote + voile.
        public float Ixx = 400f, Iyy = 420f, Izz = 70f, Ixz = 0f;

        // Aérodynamique [E] (ordres de grandeur publiés, calés ensuite sur la polaire de la Bios S).
        public float CL0 = 0.33f, CLa = 2.6f, CLds = 0.30f;
        public float CD0 = 0.040f, CDa2 = 0.45f, CDds = 0.12f;
        public float Cm0 = 0.03f, Cma = -0.35f, Cmq = -1.9f;
        public float CYb = -0.23f;
        public float Clb = -0.08f, Clp = -0.13f, Clr = -0.02f, Clda = -0.004f;
        public float Cnb = 0.03f, Cnp = -0.01f, Cnr = -0.035f, Cnda = 0.020f;
        public float Rigging = 6f * MathF.PI / 180f;  // calage : incidence = tangage − pente + calage

        // État.
        public Vector3 Pos;            // monde (z bas)
        public Vector3 Vel;            // monde
        public Quaternion Att = Quaternion.Identity;   // corps → monde
        public Vector3 Omega;          // corps (p, q, r)

        // Commandes : freins 0..1, sellette −1..1 (+ = droite).
        public float BrakeL, BrakeR, Shift;
        public float ShiftOffsetM = 0.12f;

        public float Airspeed => Vel.Length();
        public float Sink => Vel.Z;
        public float BankDeg { get { var e = Euler(); return e.X * 57.2958f; } }
        public float G;
        public float AlphaDeg;

        public ReferenceGlider() { Vel = new Vector3(10.5f, 0f, 1.2f); }

        Vector3 Euler()
        {
            var q = Att;
            float sinr = 2f * (q.W * q.X + q.Y * q.Z), cosr = 1f - 2f * (q.X * q.X + q.Y * q.Y);
            float sinp = 2f * (q.W * q.Y - q.Z * q.X);
            float siny = 2f * (q.W * q.Z + q.X * q.Y), cosy = 1f - 2f * (q.Y * q.Y + q.Z * q.Z);
            return new Vector3(MathF.Atan2(sinr, cosr), MathF.Asin(Math.Clamp(sinp, -1f, 1f)), MathF.Atan2(siny, cosy));
        }

        public void Step(float dt)
        {
            var inv = Quaternion.Conjugate(Att);
            var vb = Vector3.Transform(Vel, inv);                  // vitesse dans le repère corps (air calme)
            // Vitesse de l'air à la voile (au-dessus du CG) et au pilote (sous le CG).
            var rC = new Vector3(0f, 0f, -CgBelowCanopy);
            var rP = new Vector3(0f, 0f, LineLength - CgBelowCanopy);
            var vC = vb + Vector3.Cross(Omega, rC);
            float V = MathF.Max(vC.Length(), 1f);
            float alpha = MathF.Atan2(vC.Z, vC.X) + Rigging;
            float beta = MathF.Asin(Math.Clamp(vC.Y / V, -1f, 1f));
            AlphaDeg = alpha * 57.2958f;
            float ds = 0.5f * (BrakeL + BrakeR), da = BrakeR - BrakeL;
            float q = 0.5f * Rho * V * V, qs = q * Area;
            float p = Omega.X, qq = Omega.Y, r = Omega.Z;
            float bh = Span / (2f * V), ch = Chord / (2f * V);
            float CL = CL0 + CLa * (alpha - Rigging) + CLds * ds;
            float CD = CD0 + CDa2 * (alpha - Rigging) * (alpha - Rigging) + CDds * ds;
            float CY = CYb * beta;
            // Forces aérodynamiques (axes vent → corps).
            float ca = MathF.Cos(alpha - Rigging), sa = MathF.Sin(alpha - Rigging);
            var F = new Vector3(-CD * ca + CL * sa, CY, -CD * sa - CL * ca) * qs;
            var Ma = new Vector3(
                (Clb * beta + Clp * p * bh + Clr * r * bh + Clda * da) * qs * Span,
                (Cm0 + Cma * (alpha - Rigging) + Cmq * qq * ch) * qs * Chord,
                (Cnb * beta + Cnp * p * bh + Cnr * r * bh + Cnda * da) * qs * Span);
            Ma += Vector3.Cross(rC, F);                              // force à la voile → couple autour du CG
            // Traînée du pilote.
            var vP = vb + Vector3.Cross(Omega, rP);
            float vp = vP.Length();
            var Fp = -vP * (0.5f * Rho * vp * PilotCdA);
            F += Fp;
            Ma += Vector3.Cross(rP, Fp);
            // Sellette : poids déplacé latéralement → couple de roulis.
            Ma += new Vector3(-Mass * 9.81f * ShiftOffsetM * Shift * (rP.Z / LineLength), 0f, 0f);
            // Pesanteur.
            var gW = new Vector3(0f, 0f, 9.81f);
            var acc = Vector3.Transform(F / Mass, Att) + gW;
            G = (F / Mass).Length() / 9.81f;
            // Euler (corps).
            var I = new Vector3(Ixx, Iyy, Izz);
            var Iw = Omega * I;
            var dOmega = (Ma - Vector3.Cross(Omega, Iw)) / I;
            Vel += acc * dt;
            Pos += Vel * dt;
            Omega += dOmega * dt;
            var dq = new Quaternion(Omega * (0.5f * dt), 0f);
            Att = Quaternion.Normalize(Att + Att * dq);
        }
    }
}
