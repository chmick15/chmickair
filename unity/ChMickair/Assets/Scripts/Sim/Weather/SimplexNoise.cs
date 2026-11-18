using System;

// Bruit de simplexe (Gustavson) à graine, avec somme fractale (fBm) :
// remplace FastNoiseLite de Godot (TYPE_SIMPLEX_SMOOTH, fractale FBM).
// Le bruit est « figé » : c'est la turbulence emportée par le vent (Taylor)
// qui le fait défiler. Valeurs dans [-1, 1] environ.
// Calcul interne en double : les coordonnées décalées par la dérive peuvent
// devenir grandes au fil de la journée.
namespace ChMickair.Sim
{
    public sealed class SimplexNoise
    {
        public float Frequency = 0.01f;
        public int Octaves = 5;            // valeur par défaut de FastNoiseLite
        public float Lacunarity = 2f;
        public float Gain = 0.5f;

        // Une table de permutation par octave (FastNoiseLite change de graine à chaque octave).
        readonly int[][] _perm;
        const int MaxOctaves = 8;

        static readonly int[,] Grad3 =
        {
            {1,1,0},{-1,1,0},{1,-1,0},{-1,-1,0},
            {1,0,1},{-1,0,1},{1,0,-1},{-1,0,-1},
            {0,1,1},{0,-1,1},{0,1,-1},{0,-1,-1},
        };

        public SimplexNoise(int seed)
        {
            _perm = new int[MaxOctaves][];
            for (int o = 0; o < MaxOctaves; o++)
            {
                var rng = new Rng((ulong)(long)seed * 1000003UL + (ulong)o * 7919UL + 17UL);
                var p = new int[256];
                for (int i = 0; i < 256; i++) p[i] = i;
                for (int i = 255; i > 0; i--)
                {
                    int j = rng.Randi(i + 1);
                    (p[i], p[j]) = (p[j], p[i]);
                }
                var pp = new int[512];
                for (int i = 0; i < 512; i++) pp[i] = p[i & 255];
                _perm[o] = pp;
            }
        }

        /// <summary>Bruit fractal 3D.</summary>
        public float GetNoise3D(float x, float y, float z)
        {
            double f = Frequency, amp = 1.0, sum = 0.0, bound = 0.0;
            int n = Math.Clamp(Octaves, 1, MaxOctaves);
            for (int o = 0; o < n; o++)
            {
                sum += amp * Simplex3(_perm[o], x * f, y * f, z * f);
                bound += amp;
                amp *= Gain;
                f *= Lacunarity;
            }
            return (float)(sum / bound);
        }

        /// <summary>Bruit fractal 2D.</summary>
        public float GetNoise2D(float x, float y)
        {
            double f = Frequency, amp = 1.0, sum = 0.0, bound = 0.0;
            int n = Math.Clamp(Octaves, 1, MaxOctaves);
            for (int o = 0; o < n; o++)
            {
                sum += amp * Simplex2(_perm[o], x * f, y * f);
                bound += amp;
                amp *= Gain;
                f *= Lacunarity;
            }
            return (float)(sum / bound);
        }

        static int FastFloor(double v) { int i = (int)v; return v < i ? i - 1 : i; }

        static double Dot(int g, double x, double y, double z) => Grad3[g, 0] * x + Grad3[g, 1] * y + Grad3[g, 2] * z;
        static double Dot(int g, double x, double y) => Grad3[g, 0] * x + Grad3[g, 1] * y;

        static double Simplex2(int[] perm, double xin, double yin)
        {
            const double F2 = 0.36602540378443865, G2 = 0.21132486540518713;
            double s = (xin + yin) * F2;
            int i = FastFloor(xin + s), j = FastFloor(yin + s);
            double t = (i + j) * G2;
            double x0 = xin - (i - t), y0 = yin - (j - t);
            int i1 = x0 > y0 ? 1 : 0, j1 = x0 > y0 ? 0 : 1;
            double x1 = x0 - i1 + G2, y1 = y0 - j1 + G2;
            double x2 = x0 - 1.0 + 2.0 * G2, y2 = y0 - 1.0 + 2.0 * G2;
            int ii = i & 255, jj = j & 255;
            double n = 0.0;
            double t0 = 0.5 - x0 * x0 - y0 * y0;
            if (t0 > 0) { t0 *= t0; n += t0 * t0 * Dot(perm[ii + perm[jj]] % 12, x0, y0); }
            double t1 = 0.5 - x1 * x1 - y1 * y1;
            if (t1 > 0) { t1 *= t1; n += t1 * t1 * Dot(perm[ii + i1 + perm[jj + j1]] % 12, x1, y1); }
            double t2 = 0.5 - x2 * x2 - y2 * y2;
            if (t2 > 0) { t2 *= t2; n += t2 * t2 * Dot(perm[ii + 1 + perm[jj + 1]] % 12, x2, y2); }
            return 70.0 * n;
        }

        static double Simplex3(int[] perm, double xin, double yin, double zin)
        {
            const double F3 = 1.0 / 3.0, G3 = 1.0 / 6.0;
            double s = (xin + yin + zin) * F3;
            int i = FastFloor(xin + s), j = FastFloor(yin + s), k = FastFloor(zin + s);
            double t = (i + j + k) * G3;
            double x0 = xin - (i - t), y0 = yin - (j - t), z0 = zin - (k - t);
            int i1, j1, k1, i2, j2, k2;
            if (x0 >= y0)
            {
                if (y0 >= z0) { i1 = 1; j1 = 0; k1 = 0; i2 = 1; j2 = 1; k2 = 0; }
                else if (x0 >= z0) { i1 = 1; j1 = 0; k1 = 0; i2 = 1; j2 = 0; k2 = 1; }
                else { i1 = 0; j1 = 0; k1 = 1; i2 = 1; j2 = 0; k2 = 1; }
            }
            else
            {
                if (y0 < z0) { i1 = 0; j1 = 0; k1 = 1; i2 = 0; j2 = 1; k2 = 1; }
                else if (x0 < z0) { i1 = 0; j1 = 1; k1 = 0; i2 = 0; j2 = 1; k2 = 1; }
                else { i1 = 0; j1 = 1; k1 = 0; i2 = 1; j2 = 1; k2 = 0; }
            }
            double x1 = x0 - i1 + G3, y1 = y0 - j1 + G3, z1 = z0 - k1 + G3;
            double x2 = x0 - i2 + 2.0 * G3, y2 = y0 - j2 + 2.0 * G3, z2 = z0 - k2 + 2.0 * G3;
            double x3 = x0 - 1.0 + 3.0 * G3, y3 = y0 - 1.0 + 3.0 * G3, z3 = z0 - 1.0 + 3.0 * G3;
            int ii = i & 255, jj = j & 255, kk = k & 255;
            double n = 0.0;
            double t0 = 0.6 - x0 * x0 - y0 * y0 - z0 * z0;
            if (t0 > 0) { t0 *= t0; n += t0 * t0 * Dot(perm[ii + perm[jj + perm[kk]]] % 12, x0, y0, z0); }
            double t1 = 0.6 - x1 * x1 - y1 * y1 - z1 * z1;
            if (t1 > 0) { t1 *= t1; n += t1 * t1 * Dot(perm[ii + i1 + perm[jj + j1 + perm[kk + k1]]] % 12, x1, y1, z1); }
            double t2 = 0.6 - x2 * x2 - y2 * y2 - z2 * z2;
            if (t2 > 0) { t2 *= t2; n += t2 * t2 * Dot(perm[ii + i2 + perm[jj + j2 + perm[kk + k2]]] % 12, x2, y2, z2); }
            double t3 = 0.6 - x3 * x3 - y3 * y3 - z3 * z3;
            if (t3 > 0) { t3 *= t3; n += t3 * t3 * Dot(perm[ii + 1 + perm[jj + 1 + perm[kk + 1]]] % 12, x3, y3, z3); }
            return 32.0 * n;
        }
    }
}
