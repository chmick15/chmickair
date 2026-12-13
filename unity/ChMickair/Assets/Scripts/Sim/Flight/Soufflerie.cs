using System;
using System.Collections.Generic;
using System.Text;

// Soufflerie (v27) : banc d'essai rapide des voiles. Fait voler une fiche (WingSpec) en air calme sur sol plat
// (mêmes conditions que FlightBench : 1 000 m ISA, PTV 85 kg) et résume la polaire complète en un rapport :
// vitesse bras hauts, accéléré, chute mini (recherche sur la course de frein), finesse max, finesse bras hauts,
// première course de frein qui décroche, charge alaire et allongement.
// Un point de vol stabilisé coûte environ 0,7 s : chaque voile passe en soufflerie en quelques secondes.
// Utilisée par les tests (catégorie « Soufflerie »), par le calibrage des nouvelles fiches et pour comparer
// les modèles entre eux (Compare).
namespace ChMickair.Sim
{
    public static class Soufflerie
    {
        /// <summary>Rapport d'essai : toutes les grandeurs sont MESURÉES au banc, jamais lues dans la fiche.</summary>
        public struct Report
        {
            public string Name;
            public float TrimKmh;          // vitesse bras hauts
            public float TopKmh;           // vitesse accélérée (accélérateur à fond)
            public float TopGainKmh;       // gain de l'accélérateur
            public float MinSink;          // chute mini (m/s) et frein où elle se produit
            public float MinSinkBrakeCm;
            public float BestGlide;        // finesse max et frein où elle se produit
            public float BestGlideBrakeCm;
            public float GlideAtTrim;      // finesse bras hauts
            public float StallBrakeCm;     // première course de frein symétrique qui décroche (−1 : aucune balayée)
            public float WingLoading;      // PTV / surface à plat (kg/m²)
            public float FlatAspectRatio;  // allongement à plat
            public float MaxCollapsedFraction;   // fermeture la plus forte vue pendant le balayage (0 : aucune)

            public override string ToString()
                => $"{Name,-22} trim {TrimKmh,5:F1} km/h, accéléré {TopKmh,5:F1} (+{TopGainKmh,4:F1}), " +
                   $"chute mini {MinSink,5:F2} m/s à {MinSinkBrakeCm,3:F0} cm, finesse {BestGlide,5:F2} à {BestGlideBrakeCm,3:F0} cm " +
                   $"(bras hauts {GlideAtTrim:F2}), décrochage {StallBrakeCm,3:F0} cm, charge {WingLoading,5:F2} kg/m², AR {FlatAspectRatio,5:F2}" +
                   (MaxCollapsedFraction > 0.01f ? $", fermeture {MaxCollapsedFraction:F0}" : "");
        }

        /// <summary>Courses de frein balayées (cm de main, symétriques) : de bras hauts au frein franc.</summary>
        static readonly float[] BrakeSweepCm = { 0f, 10f, 20f, 30f, 40f, 50f, 60f };

        /// <summary>Essai complet d'une voile au PTV du banc (85 kg) : deux points accélérés et un balayage de frein.</summary>
        public static Report Run(WingSpec spec)
        {
            var r = new Report
            {
                Name = spec.DisplayName(),
                WingLoading = FlightBench.DefaultPtv / spec.FlatArea,
                FlatAspectRatio = spec.FlatAspectRatio(),
                StallBrakeCm = -1f,
            };

            var trim = FlightBench.Steady(spec, 0, 0, 0);
            r.TrimKmh = trim.Kmh;
            r.GlideAtTrim = trim.Glide;

            var top = FlightBench.Steady(spec, 0, 0, 1);
            r.TopKmh = top.Kmh;
            r.TopGainKmh = top.Kmh - trim.Kmh;

            float minSink = float.MaxValue, bestGlide = 0f;
            foreach (float cm in BrakeSweepCm)
            {
                var s = FlightBench.SteadyBrakeCm(spec, cm);
                r.MaxCollapsedFraction = MathF.Max(r.MaxCollapsedFraction, s.MaxCollapsedFraction);
                if (s.Stalled) { if (r.StallBrakeCm < 0f) r.StallBrakeCm = cm; continue; }
                if (s.Sink < minSink) { minSink = s.Sink; r.MinSinkBrakeCm = cm; }
                if (s.Glide > bestGlide) { bestGlide = s.Glide; r.BestGlideBrakeCm = cm; }
            }
            r.MinSink = minSink < float.MaxValue ? minSink : 0f;
            r.BestGlide = bestGlide;
            return r;
        }

        /// <summary>Essai de toute la gamme (une fiche par modèle, taille M) dans l'ordre du catalogue.</summary>
        public static List<Report> RunAll(IReadOnlyList<WingModel> models)
        {
            var list = new List<Report>();
            foreach (var m in models) list.Add(Run(m.Spec("M")));
            return list;
        }

        /// <summary>Tableau aligné des rapports, prêt à afficher (une ligne par voile, en-tête en première ligne).</summary>
        public static string Compare(IReadOnlyList<Report> reports)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{"voile",-22} {"trim",6} {"accél",6} {"gain",6} {"chute",6} {"à",4} {"finesse",7} {"à",4} {"décroch",7} {"kg/m²",6} {"AR",6}");
            foreach (var r in reports)
                sb.AppendLine($"{r.Name,-22} {r.TrimKmh,6:F1} {r.TopKmh,6:F1} {r.TopGainKmh,6:F1} {r.MinSink,6:F2} {r.MinSinkBrakeCm,4:F0} " +
                              $"{r.BestGlide,7:F2} {r.BestGlideBrakeCm,4:F0} {r.StallBrakeCm,7:F0} {r.WingLoading,6:F2} {r.FlatAspectRatio,6:F2}");
            return sb.ToString().TrimEnd();
        }
    }
}
