using System;
using System.Linq;
using NUnit.Framework;

// Soufflerie (v27) : banc d'essai rapide des voiles (Soufflerie.Run). Les huit nouveaux modèles y sont mesurés :
// la fiche (cibles de WingSpec) est respectée au banc, la polaire est cohérente (accéléré, chute mini au frein,
// marge au décrochage, pas de fermeture), les physiques se classent comme prévu, et la gamme entière se compare
// en un tableau. Conditions : taille M, PTV 85 kg, 1 000 m ISA, air calme (comme WingModelBenchTests).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    [Category("Soufflerie")]
    public class SoufflerieTests
    {
        /// <summary>Les huit nouveaux modèles v27, chaque physique est un style différent.</summary>
        static readonly string[] NewKeys =
        {
            "niko_zenith", "niko_duo", "piej_alize", "piej_boree", "nanard_sprint", "chmick_epure",
            "nanard_volta", "chmick_javelot",
        };

        static string[] Keys() => NewKeys;

        [Test]
        [TestCaseSource(nameof(Keys))]
        public void Fiche_RespecteeEnSoufflerie(string key)
        {
            var spec = WingRange.SpecOf(key, "M");
            var r = Soufflerie.Run(spec);
            TestContext.WriteLine(r);
            Assert.That(r.TrimKmh, Is.InRange(spec.TargetTrimKmh - 2.5f, spec.TargetTrimKmh + 2.5f), key + " : vitesse bras hauts");
            Assert.That(r.TopKmh, Is.InRange(spec.TargetTopKmh - 3f, spec.TargetTopKmh + 3f), key + " : accéléré");
            Assert.That(r.BestGlide, Is.InRange(spec.TargetGlide - 1f, spec.TargetGlide + 1f), key + " : finesse");
        }

        [Test]
        [TestCaseSource(nameof(Keys))]
        public void Polaire_Coherente(string key)
        {
            var spec = WingRange.SpecOf(key, "M");
            var r = Soufflerie.Run(spec);
            TestContext.WriteLine(r);
            Assert.That(r.TopKmh, Is.GreaterThan(r.TrimKmh + 3f), key + " : l'accélérateur fait gagner au moins 3 km/h");
            Assert.That(r.MinSink, Is.GreaterThan(0f), key + " : chute mini mesurée");
            Assert.That(r.MinSinkBrakeCm, Is.InRange(0f, 50f), key + " : chute mini proche des bras hauts, pas au décrochage");
            Assert.That(r.BestGlide, Is.GreaterThan(3f), key + " : finesse mesurée");
            if (r.StallBrakeCm >= 0f)
                Assert.That(r.StallBrakeCm, Is.GreaterThanOrEqualTo(30f), key + " : marge au décrochage (pas avant 30 cm de frein)");
            Assert.That(r.MaxCollapsedFraction, Is.LessThanOrEqualTo(0.3f), key + " : pas de fermeture grave en vol stabilisé");
            Assert.That(r.WingLoading, Is.InRange(1.5f, 8.5f), key + " : charge alaire plausible");
        }

        [Test]
        public void Classement_LesPhysiquesSeDistinguent()
        {
            float boree = Soufflerie.Run(WingRange.SpecOf("piej_boree", "M")).BestGlide;
            float epure = Soufflerie.Run(WingRange.SpecOf("chmick_epure", "M")).BestGlide;
            float cross = Soufflerie.Run(WingRange.SpecOf("piej_cross", "M")).BestGlide;
            float ecole = Soufflerie.Run(WingRange.SpecOf("niko_ecole", "M")).BestGlide;
            TestContext.WriteLine($"finesses : borée {boree:F2} > épure {epure:F2} > cross {cross:F2} > école {ecole:F2}");
            Assert.That(boree, Is.GreaterThan(cross), "la bi-lignes de compétition est la plus fine des EN");
            Assert.That(cross, Is.GreaterThan(epure), "la Cross garde la finesse devant l'Épure (plus légère, pas plus fine)");
            Assert.That(epure, Is.GreaterThan(ecole), "l'Épure dépasse l'École");

            float javelot = Soufflerie.Run(WingRange.SpecOf("chmick_javelot", "M")).BestGlide;
            TestContext.WriteLine($"finesse : javelot {javelot:F2} > borée {boree:F2}");
            Assert.That(javelot, Is.GreaterThan(boree), "le Javelot (relief aéroélastique) dépasse la Borée");

            var all = Soufflerie.RunAll(WingRange.Models).ToDictionary(r => r.Name, r => r);
            var sprint = all["Nanard Sprint 11 M"];
            var duo = all["Niko Duo 40 M"];
            var volta = all["Nanard Volta 13 M"];
            // Concordance v33 : la Cometa 1 locale est une voile de speedfly (54 km/h bras hauts) : hors du classement des parapentes.
            var paras = all.Where(kv => !kv.Key.StartsWith("Ch'Mick Cometa")).Select(kv => kv.Value).ToList();
            Assert.That(sprint.TrimKmh, Is.EqualTo(paras.Max(r => r.TrimKmh)), "le Sprint est le plus rapide de la gamme (hors voile de speedfly)");
            Assert.That(duo.TrimKmh, Is.EqualTo(all.Values.Min(r => r.TrimKmh)), "le Duo est le plus lent de toute la gamme");
            Assert.That(duo.WingLoading, Is.EqualTo(all.Values.Min(r => r.WingLoading)), "le Duo a la charge alaire la plus faible");
            Assert.That(volta.BestGlide, Is.GreaterThan(sprint.BestGlide), "le Volta, moins chargé, plane mieux que le Sprint");
            Assert.That(volta.MinSink, Is.LessThan(sprint.MinSink), "le Volta descend moins vite que le Sprint");
            float epureMass = WingRange.SpecOf("chmick_epure", "M").CanopyMass;
            Assert.That(epureMass, Is.EqualTo(WingRange.Models.Min(m => m.Spec("M").CanopyMass)), "l'Épure est la voile la plus légère");
        }

        [Test]
        public void Compare_TableauAligneSurTouteLaGamme()
        {
            var table = Soufflerie.Compare(Soufflerie.RunAll(WingRange.Models));
            TestContext.WriteLine(table);
            var lines = table.Split('\n');
            Assert.That(lines.Length, Is.EqualTo(WingRange.Models.Count + 1), "en-tête + une ligne par modèle");
            foreach (var m in WingRange.Models)
                Assert.That(table.Contains(m.Spec("M").DisplayName()), Is.True, m.Key + " présent dans le tableau");
        }
    }
}
