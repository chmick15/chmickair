using System;

// Ce qu'entend le pilote en vue 1re personne (lot 4, 24/12/2026), PUR (testé par sim-tests/PilotEarLawTests.cs) :
//   - le vent relatif arrive du côté de la marche : tourner la tête expose une oreille, puis la nuque ;
//   - la sellette grince quand la charge ou l'appui change, jamais en vol stable ;
//   - les suspentes sifflent avec la vitesse et la charge.
namespace ChMickair.Sim.Audio
{
    public static class PilotEarLaw
    {
        /// <summary>Balance (−1 gauche … +1 droite) : angle (°) entre le regard et la direction de vol, + = le vent vient de la droite du regard.</summary>
        public static float Pan(float flowDeg) => 0.6f * MathF.Sin(flowDeg * MathF.PI / 180f);
        /// <summary>Volume : une oreille en plein vent siffle plus (+25 % de côté) ; la nuque au vent, c'est plus calme (−20 %).</summary>
        public static float Gain(float flowDeg)
        {
            float r = flowDeg * MathF.PI / 180f, side = MathF.Abs(MathF.Sin(r)), back = Math.Max(0f, -MathF.Cos(r));
            return 1f + 0.25f * side - 0.20f * back;
        }
        /// <summary>Brillance (facteur de la coupure) : plus claire de côté, plus sourde dans le dos.</summary>
        public static float Brightness(float flowDeg)
        {
            float r = flowDeg * MathF.PI / 180f, side = MathF.Abs(MathF.Sin(r)), back = Math.Max(0f, -MathF.Cos(r));
            return 1f + 0.35f * side - 0.40f * back;
        }

        /// <summary>Sifflement des suspentes : volume (0..1), nul sous 9 m/s, plus fort chargé.</summary>
        public static float LineLoudness(float airMs, float gLoad)
            => Clamp01((airMs - 9f) / 14f) * (0.55f + 0.45f * Clamp01((gLoad - 1f) / 2f));
        /// <summary>Hauteur du sifflement (1 = référence, à 15 m/s et 1 G).</summary>
        public static float LinePitch(float airMs, float gLoad)
            => Math.Clamp(1f + (airMs - 15f) / 60f + (Math.Clamp(gLoad, 0f, 5f) - 1f) * 0.05f, 0.7f, 1.5f);

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>Grincements de la sellette : la charge qui varie s'accumule ; passé un seuil, un grincement part, avec un écart minimal.</summary>
    public sealed class HarnessCreak
    {
        public const float MinGapS = 0.7f, Threshold = 1f, FadeS = 1.1f;
        float _energy, _gap, _g = 1f, _shift;
        bool _known;

        public void Reset() { _energy = 0f; _gap = 0f; _known = false; }

        /// <summary>Renvoie le niveau (0..1) du grincement à jouer à cette image, 0 sinon.</summary>
        public float Step(float dt, float gLoad, float weightShift)
        {
            if (!(dt > 0f)) return 0f;
            if (!_known) { _known = true; _g = gLoad; _shift = weightShift; return 0f; }
            _energy += MathF.Abs(gLoad - _g) * 1.6f + MathF.Abs(weightShift - _shift) * 1.1f;
            _g = gLoad; _shift = weightShift;
            _energy *= MathF.Exp(-dt / FadeS);
            _gap -= dt;
            if (_energy < Threshold || _gap > 0f) return 0f;
            float level = Math.Clamp(0.35f + 0.25f * _energy, 0f, 1f);
            _energy = 0f; _gap = MinGapS;
            return level;
        }
    }
}
