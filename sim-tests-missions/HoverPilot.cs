using System;
using System.Numerics;

// Pilote scripté « tenir sur place » (v32), partagé par les tests de leçons et de stages : vitesse sol voulue vers le
// posé (rappel proportionnel, borné par `maxGround`), vitesse air et cap calculés pour l'obtenir dans le vent mesuré ;
// accélérateur ou freins pour la vitesse, freins seuls pour le cap ; arrondi sous 3 m. Mêmes commandes que le clavier.
// Finale facultative (`finalAglM`) : sous cette hauteur, ni accélérateur ni plus de 15 % de frein pour la vitesse.
namespace ChMickair.Sim.Tests
{
    public static class HoverPilot
    {
        public static void Over(Paraglider p, Vector2 target, Vector3 wind, float maxGround = 1f, float maxAir = 10.5f, float finalAglM = 0f)
        {
            p.RunInput = 0f; p.RaiseInput = 0f;
            p.CmdBrakeLeft = p.CmdBrakeRight = 0f;
            p.CmdSpeedbar = 0f; p.BigEars = false; p.WeightShift = 0f;
            var pos = TaskRules.PilotXZ(p);
            float vgx = SimMath.Clamp(-0.3f * (pos.X - target.X), -maxGround, maxGround);
            float vgz = SimMath.Clamp(-0.3f * (pos.Y - target.Y), -maxGround, maxGround);
            float ax = vgx - wind.X, az = vgz - wind.Z;
            float want = MathF.Atan2(ax, -az) * 180f / MathF.PI;
            float wantSpeed = SimMath.Clamp(MathF.Sqrt(ax * ax + az * az), 6.5f, maxAir);
            // Finale (sous `finalAglM`) : un pilote garde sa vitesse près du sol (15 % de frein au plus, sans accélérateur) et
            // accepte la vitesse sol qui en résulte ; tenir sur place à 50-60 % de frein, près du décrochage, finit en chute de
            // 4 m/s quand le vent faiblit près du sol (gradient) ou dans une rafale descendante.
            bool final = finalAglM > 0f && p.HeightAboveGround() < finalAglM;
            float brakeCap = final ? 0.15f : 0.6f;
            float headErr = TaskRules.WrapDeg(want - p.HeadingDeg);
            float steer = SimMath.Clamp(MathF.Abs(headErr) / 60f, 0f, 0.15f);
            float err = wantSpeed - p.Airspeed;
            float bSpeed = 0f;
            if (err < -0.5f) bSpeed = SimMath.Clamp((10.6f - wantSpeed) / 8f - 0.15f * err, 0f, brakeCap);
            else if (err > 0.5f) p.CmdSpeedbar = final ? 0f : SimMath.Clamp(err / 2f, 0f, 1f);
            else bSpeed = SimMath.Clamp((10.6f - wantSpeed) / 8f, 0f, brakeCap);
            if (p.HeightAboveGround() < 3f)
            {
                p.CmdSpeedbar = 0f;
                float flare = SimMath.Clamp((3f - p.HeightAboveGround()) / 2.6f, 0f, 1f);
                p.CmdBrakeLeft = p.CmdBrakeRight = flare;
                return;
            }
            p.CmdBrakeLeft = headErr < -4f ? SimMath.Clamp(bSpeed + steer, 0f, 0.5f) : bSpeed;
            p.CmdBrakeRight = headErr > 4f ? SimMath.Clamp(bSpeed + steer, 0f, 0.5f) : bSpeed;
        }
    }
}
