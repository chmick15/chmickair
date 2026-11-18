using NUnit.Framework;
using ChMickair.Sim.Audio;

// Vario de poignet (v19) : moyenne glissante de 20 s, face au vario de base (filtre de 0,4 s).
namespace ChMickair.Sim.Tests
{
    [Category("V19")]
    public class VarioAverageTests
    {
        [Test]
        public void EmptyAverageIsZero() => Assert.AreEqual(0f, new VarioAverage().Value);

        [Test]
        public void ConstantClimbIsItsOwnAverage()
        {
            var v = new VarioAverage();
            for (int i = 0; i < 60; i++) v.Add(2f, 0.1f);
            Assert.AreEqual(2f, v.Value, 1e-3f);
        }

        [Test]
        public void StepIsAveragedOverTheWindow()   // 10 s à 0, puis 10 s à 2 m/s : moyenne des 20 s = 1 m/s
        {
            var v = new VarioAverage();
            for (int i = 0; i < 200; i++) v.Add(0f, 0.05f);
            for (int i = 0; i < 200; i++) v.Add(2f, 0.05f);
            Assert.AreEqual(1f, v.Value, 0.02f);
        }

        [Test]
        public void OldClimbIsForgottenAfterTheWindow()   // 20 s à 2 m/s, puis 20 s à 0 : la moyenne revient à 0
        {
            var v = new VarioAverage();
            for (int i = 0; i < 200; i++) v.Add(2f, 0.1f);
            for (int i = 0; i < 200; i++) v.Add(0f, 0.1f);
            Assert.AreEqual(0f, v.Value, 0.01f);
        }

        [Test]
        public void UnevenStepsGiveTheSameAverage()
        {
            var a = new VarioAverage();
            var b = new VarioAverage();
            for (int i = 0; i < 300; i++) a.Add(1.5f, 0.1f);
            float t = 0f;
            while (t < 30f) { float dt = (t < 10f ? 0.07f : 0.13f); b.Add(1.5f, dt); t += dt; }
            Assert.AreEqual(a.Value, b.Value, 0.01f);
        }

        [Test]
        public void WristAverageLagsWhereTheBaseVarioReactsFast()   // 2 s à 4 m/s : base presque plein, poignet quasi nul
        {
            var sound = new VarioSound();
            var wrist = new VarioAverage();
            for (int i = 0; i < 200; i++)   // 20 s de vol plat avant la poussée (la moyenne a déjà un historique)
            {
                sound.Step(0f, 0.1f);
                wrist.Add(0f, 0.1f);
            }
            for (int i = 0; i < 20; i++)    // 2 s à 4 m/s
            {
                sound.Step(4f, 0.1f);
                wrist.Add(4f, 0.1f);
            }
            Assert.Greater(sound.Filtered, 3.5f, "vario de base : réponse en moins d'une demi-seconde");
            Assert.Less(wrist.Value, 0.5f, "vario de poignet : le chiffre se stabilise sur 20 s");
        }

        [Test]
        public void ResetClearsTheWindow()
        {
            var v = new VarioAverage();
            v.Add(3f, 5f);
            v.Reset();
            Assert.AreEqual(0f, v.Value);
        }
    }
}
