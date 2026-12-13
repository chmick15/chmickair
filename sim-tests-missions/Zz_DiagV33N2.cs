using System;
using System.Numerics;
using NUnit.Framework;
namespace ChMickair.Sim.Tests
{
    public class Zz_DiagV33N2
    {
        const float Dt = 1f / 120f;
        [Test]
        public void Diag()
        {
            var w = new Vector3(0, 0, 3);
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new ScenarioAir(w));
            pg.StartInFlight(new Vector3(0, 45, 0), 0);
            float next = 0;
            for (float t = 0; t < 120; t += Dt)
            {
                HoverPilot.Over(pg, Vector2.Zero, w, finalAglM: 8f);
                pg.Step(Dt);
                if (t >= next || pg.CurrentState != Paraglider.State.Flying) { var q = TaskRules.PilotXZ(pg); TestContext.WriteLine($"hover t{t:F1} x{q.X:F0} z{q.Y:F0} h{pg.HeightAboveGround():F1} cap{pg.HeadingDeg:F0} {pg.CurrentState} vz{pg.TouchdownVz:F1}"); next = t + 2; }
                if (pg.CurrentState != Paraglider.State.Flying) break;
            }
        }
    }
}
