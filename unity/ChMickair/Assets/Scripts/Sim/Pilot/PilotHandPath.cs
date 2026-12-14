using System;

// Course des mains du pilote en vol (repère de la sellette : x = côté de la main (+ = vers l'extérieur), y = haut, z = avant),
// pure et testable. Fusion de la proposition (v7/v8 : mains aux épaules à 0 %, descente ample le long de la hanche à 100 %, mains
// devant) et de la trajectoire FPV du chantier 10 (arc « poing devant » au milieu de la course pour rester visible en 1re personne).
namespace ChMickair.Sim
{
    public static class PilotHandPath
    {
        // 0 % : poings devant le buste, à hauteur du menton, un peu à l'extérieur des élévateurs (repère des mousquetons).
        public const float TopX = 0.24f, TopY = 0.38f, TopZ = 0.05f;
        // 100 % : main le long de la hanche (repère du bassin) ; BumpX/Z : arc au milieu de la course (coudes écartés, poing devant).
        public const float HipX = 0.31f, HipY = 0.02f, HipZ = 0.10f, BumpX = 0.10f, BumpZ = 0.18f;
        /// <summary>Micro-corrections de pilotage (proposition v9) : amplitude (m) ; main vivante, fréquences distinctes par main.
        /// ≤ 0,5 cm : le banc BodyCaptures exige 2 cm de dégagement.</summary>
        public const float MicroY = 0.004f, MicroX = 0.003f;
        /// <summary>Articulation du poignet à la traction (proposition v14) : degrés à 100 % de frein (poing qui s'enroule).</summary>
        public const float WristFlexDegAtFullBrake = 10f;

        /// <summary>Position relative de la main : (x, y, z) dans le repère de la sellette, partie « haut » ancrée aux mousquetons
        /// (repère mid) et partie « bas » ancrée au bassin. Retourne les deux ancrages relatifs mélangés par la fraction de frein ;
        /// l'appelant ajoute mid / hip. Sert aux tests (monotonie, symétrie).</summary>
        public static void Offsets(int side, float brake01, out float topX, out float topY, out float topZ,
                                   out float hipX, out float hipY, out float hipZ, out float bumpX, out float bumpZ)
        {
            float b = Math.Min(1f, Math.Max(0f, brake01));
            topX = side * TopX; topY = TopY; topZ = TopZ;
            hipX = side * HipX; hipY = HipY; hipZ = HipZ;
            float arc = (float)Math.Sin(Math.PI * b);
            bumpX = side * BumpX * arc; bumpZ = BumpZ * arc;
        }

        /// <summary>Main (repère sellette) pour un frein 0..1 : mélange linéaire haut → hanche + arc ; mid et hip = positions des
        /// mousquetons et du bassin dans ce repère.</summary>
        public static void Grip(int side, float brake01, float midY, float hipY, float midZ, float hipZ,
                                out float x, out float y, out float z)
        {
            float b = Math.Min(1f, Math.Max(0f, brake01));
            float arc = (float)Math.Sin(Math.PI * b);
            float y0 = midY + TopY, y1 = hipY + HipY;
            float z0 = midZ + TopZ, z1 = hipZ + HipZ;
            x = side * (TopX + (HipX - TopX) * b + BumpX * arc);
            y = y0 + (y1 - y0) * b;
            z = z0 + (z1 - z0) * b + BumpZ * arc;
        }

        /// <summary>Micro-correction de la main (m), fonction du temps de pose ; nulle si amp = 0.</summary>
        public static void Micro(int handIndex, float poseTime, float amp, out float dx, out float dy)
        {
            dy = amp * MicroY * (float)Math.Sin(poseTime * 2.1f + handIndex * 2.4f) / 1f;
            dx = amp * MicroX * (float)Math.Sin(poseTime * 1.55f + handIndex * 1.1f);
        }
    }

    /// <summary>Géométrie de la main fermée sur la poignée (repère poignet, +Z vers la poignée) : constantes partagées par le
    /// constructeur du gant et les tests (la poignée doit tenir DANS les doigts, sans les traverser).</summary>
    public static class PilotHandGeometry
    {
        public const float HandleRadius = 0.011f;          // poignée de frein (cylindre)
        public const float HandleHalfLength = 0.060f;      // le cylindre déborde de la paume de chaque côté
        public const float FingerLoopRadius = 0.025f;      // boucle des doigts autour de la poignée
        public const float FingerRadiusMin = 0.0078f, FingerRadiusMax = 0.0086f;
        public const float PalmHalfWidth = 0.037f;
        public const int Fingers = 4;
        /// <summary>Jeu (m) entre la poignée et l'intérieur d'un doigt : ≥ 0 = les doigts enveloppent sans traverser.</summary>
        public static float FingerWrapClearance() => FingerLoopRadius - HandleRadius - FingerRadiusMax;
        /// <summary>Largeur de la prise (4 doigts) ≤ largeur de la poignée : les doigts tiennent sur la poignée.</summary>
        public static float FingersSpan() => 2f * 0.027f + 2f * FingerRadiusMax;
    }
}
