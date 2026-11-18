// Générateur pseudo-aléatoire à graine (PCG32) : la simulation est
// déterministe — même graine, mêmes résultats, sur toutes les plateformes.
namespace ChMickair.Sim
{
    public sealed class Rng
    {
        ulong _state;
        const ulong Mult = 6364136223846793005UL;
        const ulong Inc = 1442695040888963407UL;

        public Rng(ulong seed) { Seed(seed); }

        public void Seed(ulong seed)
        {
            _state = 0;
            NextU32();
            _state += seed;
            NextU32();
        }

        public uint NextU32()
        {
            ulong old = _state;
            _state = old * Mult + Inc;
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        /// <summary>Flottant uniforme dans [0, 1).</summary>
        public float Randf() => (NextU32() >> 8) * (1.0f / 16777216.0f);

        public float RandfRange(float a, float b) => a + (b - a) * Randf();

        /// <summary>Entier uniforme dans [0, n).</summary>
        public int Randi(int n) => (int)(NextU32() % (uint)n);

        /// <summary>Gaussienne (Box-Muller), moyenne 0, écart-type 1.</summary>
        public float Randn()
        {
            float u1 = System.MathF.Max(Randf(), 1e-7f);
            float u2 = Randf();
            return System.MathF.Sqrt(-2f * System.MathF.Log(u1)) * System.MathF.Cos(2f * System.MathF.PI * u2);
        }
    }
}
