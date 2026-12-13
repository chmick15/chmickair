using System;
using System.Linq;
using NUnit.Framework;

// Banc de vol des dix modèles de la gamme (taille M, PTV 85 kg, 1 000 m ISA, air calme) : vitesse bras hauts,
// accéléré, finesse, et virage stabilisé à 30 % de frein (pas de spirale). Les bornes viennent des fiches de la
// classe (WingSpec), pas des mesures : une fiche hors de sa plage est un défaut de calibrage, à corriger dans WingSpec.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    [Category("GammeBanc")]
    public class WingModelBenchTests
    {
        static readonly string[] AllKeys = WingRange.Models.Select(m => m.Key).ToArray();
        public static string[] Keys() => AllKeys;

        [Test]
        [TestCaseSource(nameof(Keys))]
        public void Fiche_MedieeParLeBanc(string key)
        {
            var spec = WingRange.SpecOf(key, "M");
            var trim = FlightBench.Steady(spec, 0, 0, 0);
            var top = FlightBench.Steady(spec, 0, 0, 1);
            TestContext.WriteLine($"{key} ({spec.Brand} {spec.Model} {spec.Certification}) : trim {trim.Kmh:F1} (fiche {spec.TargetTrimKmh}), " +
                                  $"accéléré {top.Kmh:F1} (fiche {spec.TargetTopKmh}), finesse {trim.Glide:F2} (fiche {spec.TargetGlide}), chute {trim.Sink:F2}");
            Assert.That(trim.Kmh, Is.InRange(spec.TargetTrimKmh - 2.5f, spec.TargetTrimKmh + 2.5f), key + " : vitesse bras hauts");
            Assert.That(top.Kmh, Is.InRange(spec.TargetTopKmh - 3f, spec.TargetTopKmh + 3f), key + " : accéléré");
            Assert.That(trim.Glide, Is.InRange(spec.TargetGlide - 1f, spec.TargetGlide + 1f), key + " : finesse");
        }

        [Test]
        [TestCaseSource(nameof(Keys))]
        public void Virage_StabiliseSansSpirale(string key)     // frein 30 % d'un côté : virage tenu, chute normale
        {
            var spec = WingRange.SpecOf(key, "M");
            var t = FlightBench.Turn(spec, 0.3f);
            TestContext.WriteLine($"{key} virage 30 % : {t}");
            Assert.That(t.Period, Is.LessThan(60f), key + " : le virage se referme");
            // Chute de spirale : 3 m/s pour un parapente ; une voile de speed (Cometa 1, chute mini 2,7) vire déjà à 3,8 m/s :
            // borne à 1,6 × sa chute mini (une spirale décrochée chute à plus de 15 m/s).
            float maxSink = MathF.Max(3.0f, 1.6f * spec.TargetMinSink);
            Assert.That(t.Sink, Is.LessThan(maxSink), key + " : chute de spirale (virage décroché ou fermé)");
        }

        [Test]
        public void Virage_PivotTournePlusCourtQueLAcro()     // voltige compacte : plus vive que la voltige de référence
        {
            float pivot = FlightBench.Turn(WingRange.SpecOf("chmick_pivot", "M"), 0.3f).Period;
            float acro = FlightBench.Turn(WingRange.SpecOf("chmick_acro", "M"), 0.3f).Period;
            TestContext.WriteLine($"360° à 30 % : pivot {pivot:F1} s, acro {acro:F1} s");
            Assert.That(pivot, Is.LessThan(acro));
        }

        [Test]
        public void Taille_PlusPetite_VaPlusVite()    // charge alaire : même modèle, S plus vite que L
        {
            foreach (var key in new[] { "niko_ecole", "piej_cross" })
            {
                float s = FlightBench.Steady(WingRange.SpecOf(key, "S"), 0, 0, 0).Kmh;
                float l = FlightBench.Steady(WingRange.SpecOf(key, "L"), 0, 0, 0).Kmh;
                TestContext.WriteLine($"{key} trim S {s:F1} km/h, L {l:F1} km/h");
                Assert.That(s, Is.GreaterThan(l), key + " : la petite taille va plus vite (charge alaire plus forte)");
            }
        }
    }
}
