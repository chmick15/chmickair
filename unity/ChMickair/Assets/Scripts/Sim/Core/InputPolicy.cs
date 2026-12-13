using System.Numerics;

// Règles d'entrée pures (v33, lot V33-COMMANDES), sans UnityEngine : dosage clavier, regard au clavier, choix des touches.
// L'adaptateur Unity (Game/Play/PlayInput.cs, Game/World/ValleyBootstrap.cs) lit les périphériques et applique ces règles.
namespace ChMickair.Sim
{
    public static class KeyDosage
    {
        /// <summary>Plafonds réglables par paliers de 10 % (molette ou Réglages), de 20 % à 100 %.</summary>
        public const int MinPct = 20, MaxPct = 100, StepPct = 10;
        /// <summary>Plafond du frein symétrique (S) par défaut : 60 %, comme avant v33 (virage stabilisé).</summary>
        public const int DefaultBrakePct = 60;
        /// <summary>Plafond de l'accélérateur au clavier par défaut : 100 %, comme avant v33.</summary>
        public const int DefaultSpeedbarPct = 100;

        /// <summary>Ramène un pourcentage sur un palier valide (multiple de 10, entre 20 et 100).</summary>
        public static int Snap(int pct)
        {
            int s = (int)System.Math.Round(pct / (double)StepPct) * StepPct;
            return s < MinPct ? MinPct : s > MaxPct ? MaxPct : s;
        }

        /// <summary>Avance d'un ou plusieurs paliers (molette : positif = plus de dosage). Borné.</summary>
        public static int Step(int pct, int notches) => Snap(Snap(pct) + notches * StepPct);

        /// <summary>Plafond en fraction (0,2 à 1) pour le moteur de vol.</summary>
        public static float ToCap(int pct) => Snap(pct) / 100f;
    }

    public static class LookKeys
    {
        /// <summary>Regard au clavier : x = droite, y = haut (−1..1). Pavé numérique 4 6 8 2, ou Alt + flèches (ordinateurs
        /// portables sans pavé). Deux directions opposées s'annulent. La norme reste ≤ 1 (diagonale ramenée).</summary>
        public static Vector2 Axis(bool up, bool down, bool left, bool right)
        {
            float x = (right ? 1f : 0f) - (left ? 1f : 0f);
            float y = (up ? 1f : 0f) - (down ? 1f : 0f);
            var v = new Vector2(x, y);
            if (v.LengthSquared() > 1f) v = Vector2.Normalize(v);
            return v;
        }
    }
}
