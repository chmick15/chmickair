using System;
using System.Numerics;

// Petits outils mathématiques (équivalents de clampf, lerpf… de Godot).
namespace ChMickair.Sim
{
    public static class SimMath
    {
        public const float Deg2Rad = MathF.PI / 180f;
        public const float Rad2Deg = 180f / MathF.PI;
        public const float G = 9.80665f;   // gravité standard (m/s²)

        public static float Clamp(float v, float a, float b) => v < a ? a : (v > b ? b : v);
        public static int Clamp(int v, int a, int b) => v < a ? a : (v > b ? b : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float Smoothstep(float a, float b, float x)
        {
            float t = Clamp((x - a) / (b - a), 0f, 1f);
            return t * t * (3f - 2f * t);
        }
        public static float MoveToward(float from, float to, float delta)
            => MathF.Abs(to - from) <= delta ? to : from + MathF.Sign(to - from) * delta;
        public static float WrapAngle(float a)
        {
            a = (a + MathF.PI) % (2f * MathF.PI);
            if (a < 0) a += 2f * MathF.PI;
            return a - MathF.PI;
        }
        public static Vector2 XZ(Vector3 v) => new Vector2(v.X, v.Z);
        public static Vector3 SafeNormalize(Vector3 v)
        {
            float l = v.Length();
            return l > 1e-9f ? v / l : Vector3.Zero;
        }
        public static Vector2 SafeNormalize(Vector2 v)
        {
            float l = v.Length();
            return l > 1e-9f ? v / l : Vector2.Zero;
        }
    }
}
