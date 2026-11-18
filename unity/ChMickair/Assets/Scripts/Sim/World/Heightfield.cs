using System;
using System.Numerics;

// Grille d'altitudes régulière (MNT) : la « vérité terrain » partagée par la
// simulation (marche, vol, brises) et le rendu.
// Format disque : heights.f32 = n × n float32 little-endian, ligne par ligne
// (index = j * n + i, i selon x, j selon z).
// Interpolation « exacte au triangle » : chaque cellule est coupée en deux
// triangles (a,b,c) et (b,d,c), EXACTEMENT comme le maillage affiché.
//   a(i,j) ─── b(i+1,j)
//     │      ╱   │
//   c(i,j+1) ─ d(i+1,j+1)
namespace ChMickair.Sim
{
    public sealed class Heightfield
    {
        public float OriginX, OriginZ;
        public float Spacing = 25f;
        public int N;
        public float[] Data = Array.Empty<float>();

        public static Heightfield FromArrays(float ox, float oz, float spacing, int n, float[] data)
        {
            if (data.Length != n * n) throw new ArgumentException("Heightfield : taille incohérente");
            return new Heightfield { OriginX = ox, OriginZ = oz, Spacing = spacing, N = n, Data = data };
        }

        public static float[] FloatsFromBytes(byte[] bytes)
        {
            var f = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, f, 0, f.Length * 4);
            if (!BitConverter.IsLittleEndian)
                for (int k = 0; k < f.Length; k++)
                {
                    var b = BitConverter.GetBytes(f[k]); Array.Reverse(b); f[k] = BitConverter.ToSingle(b, 0);
                }
            return f;
        }

        public float SizeM => (N - 1) * Spacing;

        public float HIndex(int i, int j) => Data[SimMath.Clamp(j, 0, N - 1) * N + SimMath.Clamp(i, 0, N - 1)];

        public bool Contains(float x, float z, float margin = 0f)
        {
            float s = SizeM;
            return x >= OriginX + margin && z >= OriginZ + margin && x <= OriginX + s - margin && z <= OriginZ + s - margin;
        }

        public float HeightAt(float x, float z)
        {
            Cell(x, z, out int i, out int j, out float u, out float v);
            float a = Data[j * N + i], b = Data[j * N + i + 1], c = Data[(j + 1) * N + i];
            if (u + v <= 1f) return a + (b - a) * u + (c - a) * v;
            float d = Data[(j + 1) * N + i + 1];
            return d + (c - d) * (1f - u) + (b - d) * (1f - v);
        }

        /// <summary>Pente du triangle sous (x, z) : (dh/dx, dh/dz), 1.0 = 45°.</summary>
        public Vector2 Gradient(float x, float z)
        {
            Cell(x, z, out int i, out int j, out float u, out float v);
            float a = Data[j * N + i], b = Data[j * N + i + 1], c = Data[(j + 1) * N + i];
            if (u + v <= 1f) return new Vector2(b - a, c - a) / Spacing;
            float d = Data[(j + 1) * N + i + 1];
            return new Vector2(d - c, d - b) / Spacing;
        }

        /// <summary>Normale du sol (unitaire, vers le haut) sous (x, z).</summary>
        public Vector3 Normal(float x, float z)
        {
            var g = Gradient(x, z);
            return Vector3.Normalize(new Vector3(-g.X, 1f, -g.Y));
        }

        /// <summary>Normale lissée au point de grille (différences centrées).</summary>
        public Vector3 NormalIndex(int i, int j)
        {
            float hl = HIndex(i - 1, j), hr = HIndex(i + 1, j), hu = HIndex(i, j - 1), hd = HIndex(i, j + 1);
            return Vector3.Normalize(new Vector3(hl - hr, 2f * Spacing, hu - hd));
        }

        void Cell(float x, float z, out int i, out int j, out float u, out float v)
        {
            // Indice borné à N − 2 (et non la fraction bornée) : exact même au bord, et sans débordement en float32.
            float fx = SimMath.Clamp((x - OriginX) / Spacing, 0f, N - 1f);
            float fz = SimMath.Clamp((z - OriginZ) / Spacing, 0f, N - 1f);
            i = Math.Min((int)fx, N - 2); j = Math.Min((int)fz, N - 2);
            u = fx - i; v = fz - j;
        }
    }
}
