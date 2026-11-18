using UnityEngine;

// Bruit 3D tileable (64³) pour les nuages, calculé au premier besoin (pas d'asset externe) :
// R = fbm grande échelle, G = fbm moyenne, B = Worley (cellules), A = fbm fine.
namespace ChMickair.Game.Sky
{
    public static class CloudNoise
    {
        const int N = 64;
        static Texture3D _cached;

        public static Texture3D Get()
        {
            if (_cached == null) _cached = Build();
            return _cached;
        }

        static Texture3D Build()
        {
            var px = new Color32[N * N * N];
            for (int z = 0; z < N; z++)
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float r = Fbm(x, y, z, 4, 4, 11);
                float g = Fbm(x, y, z, 8, 3, 23);
                float b = Worley(x, y, z, 8, 37);
                float a = Fbm(x, y, z, 16, 2, 41);
                px[x + y * N + z * N * N] = new Color32(ToByte(r), ToByte(g), ToByte(b), ToByte(a));
            }
            var tex = new Texture3D(N, N, N, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                name = "ChMickairCloudNoise",
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static byte ToByte(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        static float Fbm(int x, int y, int z, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int period = basePeriod << o;
                float s = period / (float)N;
                sum += amp * ValueNoise(x * s, y * s, z * s, period, seed + o * 7);
                total += amp;
                amp *= 0.5f;
            }
            return sum / total;
        }

        static float ValueNoise(float x, float y, float z, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fy = y - yi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            int x0 = Mod(xi, period), x1 = Mod(xi + 1, period);
            int y0 = Mod(yi, period), y1 = Mod(yi + 1, period);
            int z0 = Mod(zi, period), z1 = Mod(zi + 1, period);
            float c00 = Lerp(Rand(x0, y0, z0, seed), Rand(x1, y0, z0, seed), fx);
            float c10 = Lerp(Rand(x0, y1, z0, seed), Rand(x1, y1, z0, seed), fx);
            float c01 = Lerp(Rand(x0, y0, z1, seed), Rand(x1, y0, z1, seed), fx);
            float c11 = Lerp(Rand(x0, y1, z1, seed), Rand(x1, y1, z1, seed), fx);
            return Lerp(Lerp(c00, c10, fy), Lerp(c01, c11, fy), fz);
        }

        // Worley F1 périodique : distance au point de cellule le plus proche, inversée.
        static float Worley(int x, int y, int z, int period, int seed)
        {
            float s = period / (float)N;
            float X = (x + 0.5f) * s, Y = (y + 0.5f) * s, Z = (z + 0.5f) * s;
            int cx = Mathf.FloorToInt(X), cy = Mathf.FloorToInt(Y), cz = Mathf.FloorToInt(Z);
            float best = float.MaxValue;
            for (int dz = -1; dz <= 1; dz++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int ix = cx + dx, iy = cy + dy, iz = cz + dz;
                float fx = ix + Rand(Mod(ix, period), Mod(iy, period), Mod(iz, period), seed);
                float fy = iy + Rand(Mod(ix, period), Mod(iy, period), Mod(iz, period), seed + 1);
                float fz = iz + Rand(Mod(ix, period), Mod(iy, period), Mod(iz, period), seed + 2);
                float ex = fx - X, ey = fy - Y, ez = fz - Z;
                float d = ex * ex + ey * ey + ez * ez;
                if (d < best) best = d;
            }
            return Mathf.Clamp01(1f - Mathf.Sqrt(best) * 1.1f);
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        static float Rand(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 0x27d4eb2du + (uint)x * 0x9e3779b1u + (uint)y * 0x85ebca77u + (uint)z * 0xc2b2ae3du;
                h ^= h >> 15;
                h *= 0x2c1b3c6du;
                h ^= h >> 12;
                h *= 0x297a2d39u;
                h ^= h >> 15;
                return (h & 0xFFFFFFu) / 16777215f;
            }
        }
    }
}
