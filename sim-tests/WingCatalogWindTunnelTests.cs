using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// Soufflerie de la gamme complète (WingRange.Models) : chaque modèle, taille M, à son PTV
// médian, doit atteindre sa fiche constructeur (vitesse au trim, accéléré, finesse, chute
// mini) et se comporter comme sa classe. Mesures au banc (FlightBench, IncidentBench) :
// 1 000 m ISA, air calme, TAS. Sert d'étalonnage rapide des nouveaux modèles : on règle
// la fiche (WingSpec), pas les bornes ici.
//
// Les écarts entre styles doivent rester nets : la 2 lignes est la plus fine et la plus
// rapide, le biplace le plus lent et le moins fin, l'ultra-légère vire plus court que la
// Bio à frein égal.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    [Category("Gamme")]
    public class WingCatalogWindTunnelTests
    {
        /// <summary>Mesures de soufflerie d'un modèle, calculées une seule fois.</summary>
        sealed class TunnelRun
        {
            public FlightBench.SteadyResult Trim, Top;
            public FlightBench.SteadyResult MinSink;
            public FlightBench.TurnResult Turn30;
            public IncidentBench.CollapseResult Asym50;
        }

        static readonly Dictionary<string, Lazy<TunnelRun>> Cache = new Dictionary<string, Lazy<TunnelRun>>();

        static TunnelRun Run(WingSpec spec)
        {
            string key = spec.Model;
            lock (Cache)
            {
                if (!Cache.TryGetValue(key, out var lazy))
                {
                    lazy = new Lazy<TunnelRun>(() => Measure(spec));
                    Cache[key] = lazy;
                }
                return lazy.Value;
            }
        }

        static TunnelRun Measure(WingSpec spec)
        {
            float ptv = 0.5f * (spec.PtvMin + spec.PtvMax);
            var m = new TunnelRun
            {
                Trim = FlightBench.Steady(spec, 0f, 0f, 0f, ptv: ptv),
                Top = FlightBench.Steady(spec, 0f, 0f, 1f, ptv: ptv),
                Turn30 = Turn30(spec, ptv),
                Asym50 = IncidentBench.Collapse(spec, 0.5f),
            };
            // Chute mini : balayage des freins symétriques (fraction de course), non décroché.
            var best = new List<FlightBench.SteadyResult>();
            for (float f = 0f; f <= 0.551f; f += 0.05f)
            {
                var r = FlightBench.Steady(spec, f, f, 0f, ptv: ptv);
                if (!r.Stalled) best.Add(r);
            }
            m.MinSink = best.OrderBy(r => r.Sink).First();
            return m;
        }

        /// <summary>Virage 30 % au PTV du modèle (FlightBench.Turn est figé au PTV 85 kg).</summary>
        static FlightBench.TurnResult Turn30(WingSpec spec, float ptv)
        {
            var pg = FlightBench.Make(spec, FlightBench.DefaultAltitude, ptv);
            for (int i = 0; i < 20 * 120; i++)
            {
                pg.CmdBrakeRight = 0.3f * SimMath.Clamp(i / 240f, 0f, 1f);
                pg.Step(FlightBench.Dt);
            }
            return FlightBench.MeasureTurn(pg);
        }

        static IEnumerable<TestCaseData> EveryModel()
        {
            foreach (var model in WingRange.Models)
                yield return new TestCaseData(model).SetName($"Soufflerie_{model.Key}");
        }

        [Test, TestCaseSource(nameof(EveryModel))]
        public void Model_ReachesItsFactorySheet(WingModel model)
        {
            var spec = model.Spec("M");
            var m = Run(spec);
            Assert.That(m.Trim.Kmh, Is.EqualTo(spec.TargetTrimKmh).Within(2.5f),
                $"{spec.DisplayName()} : trim {m.Trim.Kmh:F1} km/h (fiche {spec.TargetTrimKmh:F1})");
            Assert.That(m.Top.Kmh, Is.EqualTo(spec.TargetTopKmh).Within(3.5f),
                $"{spec.DisplayName()} : accéléré {m.Top.Kmh:F1} km/h (fiche {spec.TargetTopKmh:F1})");
            Assert.That(m.Trim.Glide, Is.EqualTo(spec.TargetGlide).Within(0.9f),
                $"{spec.DisplayName()} : finesse {m.Trim.Glide:F2} (fiche {spec.TargetGlide:F1})");
            Assert.That(m.MinSink.Sink, Is.EqualTo(spec.TargetMinSink).Within(0.35f),
                $"{spec.DisplayName()} : chute mini {m.MinSink.Sink:F2} m/s (fiche {spec.TargetMinSink:F2})");
            Assert.That(m.MinSink.Sink, Is.LessThan(m.Trim.Sink),
                $"{spec.DisplayName()} : la chute mini doit être meilleure qu'au trim");
            Assert.That(m.Trim.Stalled, Is.False, $"{spec.DisplayName()} : trim non décroché");
            Assert.That(MathF.Abs(m.Trim.Bank), Is.LessThan(5f), $"{spec.DisplayName()} : vol droit au trim");
        }

        [Test, TestCaseSource(nameof(EveryModel))]
        public void Model_TurnsAndFliesSanely(WingModel model)
        {
            var spec = model.Spec("M");
            var m = Run(spec);
            Assert.That(m.Turn30.Period, Is.LessThan(90f),
                $"{spec.DisplayName()} : 360° à 30 % de frein en {m.Turn30.Period:F1} s");
            Assert.That(m.Turn30.Sink, Is.LessThan(8f),
                $"{spec.DisplayName()} : chute en virage 30 % {m.Turn30.Sink:F1} m/s");
            // Les EN-A/EN-B doivent rouvrir seules une fermeture 50 % ; les classes
            // exigeantes (EN-C, EN-D, voltige, parakites) ne le doivent pas.
            if (spec.Certification == "EN-A" || spec.Certification == "EN-B")
                Assert.That(m.Asym50.StableAfter, Is.True,
                    $"{spec.DisplayName()} : fermeture 50 % rouverte et stable");
            Assert.That(m.Asym50.TotalTurnDeg, Is.LessThan(720f),
                $"{spec.DisplayName()} : rotation en fermeture {m.Asym50.TotalTurnDeg:F0}°");
        }

        // ------------------------------------------------------------------ styles : les écarts doivent être nets

        [Test]
        public void Styles_TwoLinerIsTheFinestAndFastestOfTheShop()
        {
            var strato = Run(WingSpec.Strato());
            var vieja = Run(WingSpec.Vieja());
            var cross = Run(WingSpec.Cross());
            var alto = Run(WingSpec.Alto());
            var bio = Run(WingSpec.BiosS());
            Assert.That(strato.Trim.Glide, Is.GreaterThan(vieja.Trim.Glide), "2 lignes plus fine que l'EN-D");
            Assert.That(strato.Top.Kmh, Is.GreaterThan(vieja.Top.Kmh), "2 lignes plus rapide que l'EN-D");
            Assert.That(strato.Trim.Glide, Is.GreaterThan(cross.Trim.Glide), "2 lignes plus fine que l'EN-C classique");
            Assert.That(alto.Trim.Glide, Is.GreaterThan(bio.Trim.Glide), "EN-B sportive plus fine que la Bio");
            Assert.That(alto.Top.Kmh, Is.GreaterThan(bio.Top.Kmh), "EN-B sportive plus rapide que la Bio");
        }

        [Test]
        public void Styles_TandemIsSlowestAndLeastGliding()
        {
            var duo = Run(WingSpec.Duo());
            var bio = Run(WingSpec.BiosS());
            Assert.That(duo.Top.Kmh, Is.LessThan(bio.Top.Kmh), "biplace moins rapide que la Bio");
            Assert.That(duo.Trim.Glide, Is.LessThan(bio.Trim.Glide), "biplace moins fine que la Bio");
            Assert.That(duo.Turn30.Period, Is.GreaterThan(bio.Turn30.Period), "biplace tourne plus lentement que la Bio");
            Assert.That(duo.MinSink.Sink, Is.GreaterThan(bio.MinSink.Sink), "biplace chute plus que la Bio");
        }

        [Test]
        public void Styles_UltralightIsTheLighestAndTurnsTighterThanTheBio()
        {
            var plume = WingSpec.Plume();
            var bio = WingSpec.BiosS();
            var m = Run(plume);
            var mb = Run(bio);
            Assert.That(plume.CanopyMass, Is.LessThan(bio.CanopyMass * 0.7f), "ultra-légère : moins de 70 % de la masse de la Bio");
            Assert.That(m.Turn30.Period, Is.LessThan(mb.Turn30.Period), "ultra-légère vire plus court que la Bio");
        }

        // ------------------------------------------------------------------ tailles : S / M / L cohérentes

        [Test, TestCaseSource(nameof(EveryModel))]
        public void Sizes_PtvRangesGrowWithSize(WingModel model)
        {
            var s = model.Spec("S");
            var l = model.Spec("L");
            Assert.That(s.FlatArea, Is.LessThan(model.Spec("M").FlatArea));
            Assert.That(l.FlatArea, Is.GreaterThan(model.Spec("M").FlatArea));
            Assert.That(l.PtvMax, Is.GreaterThan(s.PtvMax), $"{model.Key} : plage PTV plus haute en L qu'en S");
            Assert.That(l.FlatAspectRatio(), Is.EqualTo(s.FlatAspectRatio()).Within(0.02f),
                $"{model.Key} : même allongement à toutes les tailles");
        }
    }
}
