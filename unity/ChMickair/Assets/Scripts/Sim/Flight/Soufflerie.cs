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

        /// <summary>Course de frein symétrique (cm de main, entière) la plus petite qui décroche, MESURÉE au banc par dichotomie
        /// (1 cm de résolution, vol stabilisé au PTV du banc). Renvoie la course totale + 1 si la voile ne décroche jamais.
        /// Base du plafond de frein clavier (WingStall, chantier voiles M1).</summary>
        public static float MeasureStallBrakeCm(WingSpec spec, float ptv = FlightBench.DefaultPtv)
        {
            int lo = 0, hi = (int)spec.BrakeHandTravelCm;   // lo : ne décroche pas ; hi : décroche
            if (!StallsAt(spec, hi, ptv)) return hi + 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (StallsAt(spec, mid, ptv)) hi = mid; else lo = mid;
            }
            return hi;
        }

        /// <summary>Course de frein (cm de main, entière) d'UN SEUL côté (frein droit, l'autre en haut) qui finit par faire décrocher la
        /// voile (décrochage en rotation, vrille) en la tenant SideHoldS (30 s : un tour complet de 360° en dure 10 à 25) : base du plafond d'une touche de frein seule (WingStall).
        /// Plus bas que la course symétrique sur beaucoup de voiles. Renvoie la course totale + 1 si elle ne décroche jamais.</summary>
        public const float SideHoldS = 30f;

        public static float MeasureSideStallBrakeCm(WingSpec spec, float ptv = FlightBench.DefaultPtv)
        {
            // Le décrochage en rotation n'est pas monotone en frein (chaos du virage) : on balaie de 3 en 3 cm depuis le bas et on
            // garde le PREMIER frein qui décroche, puis on affine au centimètre sous lui.
            int travel = (int)spec.BrakeHandTravelCm, hi = -1;
            for (int cm = 6; cm <= travel; cm += 3)
                if (SideStallsAt(spec, cm, ptv)) { hi = cm; break; }
            if (hi < 0) return travel + 1;
            int lo = hi - 3;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (SideStallsAt(spec, mid, ptv)) hi = mid; else lo = mid;
            }
            return hi;
        }

        static bool SideStallsAt(WingSpec spec, int cm, float ptv)
        {
            var pg = FlightBench.Make(spec, FlightBench.DefaultAltitude, ptv);
            float f = cm / spec.BrakeHandTravelCm;
            int ramp = (int)(2f / FlightBench.Dt), n = (int)(SideHoldS / FlightBench.Dt);
            for (int i = 0; i < n; i++)
            {
                pg.CmdBrakeRight = f * SimMath.Clamp(i / (float)ramp, 0f, 1f);
                pg.Step(FlightBench.Dt);
                if (pg.Stalled) return true;
            }
            return false;
        }

        static bool StallsAt(WingSpec spec, int cm, float ptv)
        {
            float f = cm / spec.BrakeHandTravelCm;
            return FlightBench.Steady(spec, f, f, 0f, 40f, FlightBench.DefaultAltitude, ptv).Stalled;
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
