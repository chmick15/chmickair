using SN = System.Numerics;
using UnityEngine;

// Passage du repère de la simulation au repère Unity.
// Simulation (héritée de Godot) : main DROITE, y vers le haut, −z = avant (nord).
// Unity : main GAUCHE, y vers le haut, +z = avant.
// On passe de l'un à l'autre par un miroir sur z : Unity (x, y, z) = sim (x, y, −z).
// Pour une rotation R, R_unity = M·R·M (M = miroir) ⇒ quaternion (−x, −y, z, w).
// Conséquence : le nord de la simulation (−z) est le +z d'Unity — cap 0 = +z.
namespace ChMickair.Game
{
    public static class Conv
    {
        public static Vector3 ToUnity(SN.Vector3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static SN.Vector3 ToSim(Vector3 v) => new SN.Vector3(v.x, v.y, -v.z);
        public static Quaternion ToUnity(SN.Quaternion q) => new Quaternion(-q.X, -q.Y, q.Z, q.W);
        public static SN.Quaternion ToSim(Quaternion q) => new SN.Quaternion(-q.x, -q.y, q.z, q.w);
        /// <summary>Point du plan (x, z) de la simulation → Unity (x, ·, −z).</summary>
        public static Vector3 ToUnityXZ(SN.Vector2 xz, float y) => new Vector3(xz.X, y, -xz.Y);
        /// <summary>Cap de la simulation (rad, 0 = nord, π/2 = est) → rotation Unity autour de y.</summary>
        public static Quaternion Heading(float headingRad) => Quaternion.Euler(0f, headingRad * Mathf.Rad2Deg, 0f);
    }
}
