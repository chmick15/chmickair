using System.Numerics;

namespace ChMickair.Sim.Tests
{
    /// <summary>Air des scénarios de leçon : vent uniforme, et un ascendant (colonne) de `Updraft` m/s dans un rayon de
    /// `UpdraftRadiusM` autour de l'origine (une thermique sans fin, pour les tests de l'école).</summary>
    public sealed class ScenarioAir : Atmosphere
    {
        public Vector3 Wind;
        public float Updraft;
        public float UpdraftRadiusM = 1000f;

        public ScenarioAir(Vector3 wind, float updraft = 0f) { Wind = wind; Updraft = updraft; }

        public override Vector3 WindAt(Vector3 worldPos, float timeS)
        {
            var w = Wind;
            if (Updraft > 0f && worldPos.X * worldPos.X + worldPos.Z * worldPos.Z < UpdraftRadiusM * UpdraftRadiusM) w.Y += Updraft;
            return w;
        }
    }
}
