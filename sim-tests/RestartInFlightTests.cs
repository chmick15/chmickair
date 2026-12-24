using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

namespace SimTests
{
    /// <summary>Un nouveau départ en l'air ne garde rien du vol précédent (« Recommencer » une figure d'acro, enchaîner deux épreuves).</summary>
    public class RestartInFlightTests
    {
        const float Dt = 1f / 120f;

        [Test]
        public void SpiralThenRestart_FliesLikeAFreshStart()
        {
            var fresh = Make();
            var used = Make();
            used.CmdBrakeRight = 0.6f; used.WeightShift = 1f;
            for (int i = 0; i < 6 * 120; i++) used.Step(Dt);
            used.CmdBrakeRight = 0f; used.WeightShift = 0f;
            used.StartInFlight(Start, 0f);
            Assert.That(used.BrakeRight, Is.EqualTo(0f), "frein réel");
            Assert.That(used.WeightShiftActual, Is.EqualTo(0f), "sellette réelle");
            float bank = 0f;
            for (int i = 0; i < 4 * 120; i++) { fresh.Step(Dt); used.Step(Dt); bank = System.Math.Max(bank, System.Math.Abs(used.HeadingDeg - fresh.HeadingDeg)); }
            Assert.That(bank, Is.LessThan(5f), "écart de cap avec un départ neuf (degrés)");
            Assert.That(used.CollapsedFraction, Is.LessThan(0.05f));
        }

        static readonly Vector3 Start = new Vector3(0f, 1500f, 0f);

        static Paraglider Make()
        {
            var pg = new Paraglider(WingSpec.BiosS(), FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(Start, 0f);
            return pg;
        }
    }
}
