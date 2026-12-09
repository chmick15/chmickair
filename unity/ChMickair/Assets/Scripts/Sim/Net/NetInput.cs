using System;

// Commandes brutes d'un pilote distant (socle multijoueur, partie PURE — aucun transport ici).
//
// Principe du « verrouillage souple » (docs/fr/multijoueur-photon.md) : on ne transmet jamais
// de position, seulement les commandes (comme un clavier). Chaque client fait tourner les
// mêmes rampes de `FlightControls` pour tous les pilotes ; la physique reste déterministe.
//
// `NetInput` est la contrepartie filaire de `FlightInput` :
//  - les touches deviennent des bits d'un octet de drapeaux ;
//  - les axes sont quantifiés sur un octet (1/255 pour les axes 0..1, 1/127 pour la sellette
//    signée) — invisible à l'échelle d'une rampe de 0,6 s ;
//  - la sellette est transmise comme un axe signé (droite positif) : `FlightControls.Apply` ne
//    lit que la différence `ShiftRight - ShiftLeft`, donc la transformation est exacte ;
//  - le tick visé voyage dans l'enveloppe du transport (Fusion), pas ici.
//
// Un paquet fait 5 octets ; à 15 Hz, chaque pilote distant coûte ~75 o/s (hors en-têtes).
namespace ChMickair.Sim
{
    public struct NetInput
    {
        public bool BrakeLeftKey, BrakeRightKey, BrakesBothKey, BrakeFullKey, SpeedbarKey, BigEarsKey;
        public float BrakeLeftAxis;    // gâchette gauche 0..1 (max avec la touche dans FlightControls)
        public float BrakeRightAxis;   // gâchette droite 0..1
        public float ShiftAxis;        // sellette −1 gauche … +1 droite
        public float MoveForward;      // course au sol 0..1

        /// <summary>Taille codée : 1 octet de drapeaux + 4 octets d'axes.</summary>
        public const int EncodedSize = 5;

        public static NetInput FromFlightInput(in FlightInput fi)
        {
            return new NetInput
            {
                BrakeLeftKey = fi.BrakeLeftKey,
                BrakeRightKey = fi.BrakeRightKey,
                BrakesBothKey = fi.BrakesBothKey,
                BrakeFullKey = fi.BrakeFullKey,
                SpeedbarKey = fi.SpeedbarKey,
                BigEarsKey = fi.BigEarsKey,
                BrakeLeftAxis = SimMath.Clamp(fi.BrakeLeftAxis, 0f, 1f),
                BrakeRightAxis = SimMath.Clamp(fi.BrakeRightAxis, 0f, 1f),
                ShiftAxis = SimMath.Clamp(fi.ShiftRight - fi.ShiftLeft, -1f, 1f),
                MoveForward = SimMath.Clamp(fi.MoveForward, 0f, 1f),
            };
        }

        public FlightInput ToFlightInput()
        {
            return new FlightInput
            {
                BrakeLeftKey = BrakeLeftKey,
                BrakeRightKey = BrakeRightKey,
                BrakesBothKey = BrakesBothKey,
                BrakeFullKey = BrakeFullKey,
                SpeedbarKey = SpeedbarKey,
                BigEarsKey = BigEarsKey,
                BrakeLeftAxis = BrakeLeftAxis,
                BrakeRightAxis = BrakeRightAxis,
                ShiftLeft = MathF.Max(0f, -ShiftAxis),
                ShiftRight = MathF.Max(0f, ShiftAxis),
                MoveForward = MoveForward,
            };
        }

        // Bits de l'octet de drapeaux (ordre figé : fait partie du format).
        const byte FBrakeLeft = 1 << 0, FBrakeRight = 1 << 1, FBrakesBoth = 1 << 2,
                   FBrakeFull = 1 << 3, FSpeedbar = 1 << 4, FBigEars = 1 << 5;

        /// <summary>Code dans `buffer` (au moins 5 octets). Renvoie le nombre d'octets écrits.</summary>
        public int Encode(byte[] buffer)
        {
            buffer[0] = (byte)((BrakeLeftKey ? FBrakeLeft : 0) | (BrakeRightKey ? FBrakeRight : 0) |
                               (BrakesBothKey ? FBrakesBoth : 0) | (BrakeFullKey ? FBrakeFull : 0) |
                               (SpeedbarKey ? FSpeedbar : 0) | (BigEarsKey ? FBigEars : 0));
            buffer[1] = AxisToByte(BrakeLeftAxis);
            buffer[2] = AxisToByte(BrakeRightAxis);
            buffer[3] = (byte)(sbyte)Math.Round(SimMath.Clamp(ShiftAxis, -1f, 1f) * 127f);
            buffer[4] = AxisToByte(MoveForward);
            return EncodedSize;
        }

        /// <summary>Décode `count` octets (au moins 5). Complément de `Encode`, même ordre.</summary>
        public static NetInput Decode(byte[] buffer, int count)
        {
            var r = new NetInput();
            if (count < EncodedSize) return r;
            r.BrakeLeftKey = (buffer[0] & FBrakeLeft) != 0;
            r.BrakeRightKey = (buffer[0] & FBrakeRight) != 0;
            r.BrakesBothKey = (buffer[0] & FBrakesBoth) != 0;
            r.BrakeFullKey = (buffer[0] & FBrakeFull) != 0;
            r.SpeedbarKey = (buffer[0] & FSpeedbar) != 0;
            r.BigEarsKey = (buffer[0] & FBigEars) != 0;
            r.BrakeLeftAxis = ByteToAxis(buffer[1]);
            r.BrakeRightAxis = ByteToAxis(buffer[2]);
            r.ShiftAxis = (sbyte)buffer[3] / 127f;
            r.MoveForward = ByteToAxis(buffer[4]);
            return r;
        }

        static byte AxisToByte(float v) => (byte)Math.Round(SimMath.Clamp(v, 0f, 1f) * 255f);
        static float ByteToAxis(byte b) => b / 255f;
    }
}
