using System;
using System.Collections.Generic;

// Polaire mesurée par voile et par taille (chantier voiles, M1 et M3) : vitesse bras hauts, accélérée, finesse max, chute mini
// et frein de décrochage, relevés en soufflerie (Soufflerie.Run, 1 000 m ISA, PTV 85 kg, air calme).
// Le frein de décrochage (cm de main, entier, mesuré par dichotomie : Soufflerie.MeasureStallBrakeCm) fixe le plafond du frein
// clavier SANS Maj : 0,9 × cette course (décision client 2026-12-10) : virage stabilisé possible, décrochage impossible sans
// Maj, sur toute la gamme. C'est une propriété de la voile (ni multijoueur, ni météo).
// Ne pas confondre avec GameSettings.BrakeCapPct (dosage du frein S, réglage du joueur) : celui-ci reste, mais ne dépasse
// jamais le plafond physique de la voile.
// Table cuite (24 modèles × 3 tailles) pour ne pas mesurer en jeu ; les tests (WingHandlingTests) la comparent à la mesure.
// Une fiche inconnue (tests, voile modifiée) est mesurée à la demande et mise en cache.
namespace ChMickair.Sim
{
    /// <summary>Polaire condensée d'une taille : mesures de banc.</summary>
    public readonly struct WingPolar
    {
        public readonly float TrimKmh, TopKmh, BestGlide, MinSink, StallCm, SideStallCm;
        public WingPolar(float trimKmh, float topKmh, float bestGlide, float minSink, float stallCm, float sideStallCm)
        { TrimKmh = trimKmh; TopKmh = topKmh; BestGlide = bestGlide; MinSink = minSink; StallCm = stallCm; SideStallCm = sideStallCm; }
    }

    public static class WingStall
    {
        /// <summary>Part du frein de décrochage accessible sans Maj (décision client).</summary>
        public const float KeyCapFraction = 0.9f;

        static readonly Dictionary<string, WingPolar> Baked = new Dictionary<string, WingPolar>
        {
            ["Ch'Mick Acro L"] = new WingPolar(41.5f, 53.4f, 7.85f, 1.37f, 57f, 31f),
            ["Ch'Mick Acro M"] = new WingPolar(43.2f, 56.3f, 7.68f, 1.46f, 55f, 27f),
            ["Ch'Mick Acro S"] = new WingPolar(45.1f, 59.6f, 7.48f, 1.55f, 54f, 24f),
            ["Ch'Mick Cometa 1 L"] = new WingPolar(52.2f, 69.6f, 4.69f, 2.56f, 69f, 27f),
            ["Ch'Mick Cometa 1 M"] = new WingPolar(54.2f, 73.1f, 4.61f, 2.69f, 68f, 25f),
            ["Ch'Mick Cometa 1 S"] = new WingPolar(56.5f, 77.1f, 4.52f, 2.84f, 67f, 26f),
            ["Ch'Mick Javelot 2 L"] = new WingPolar(41.0f, 54.8f, 10.64f, 0.94f, 63f, 63f),
            ["Ch'Mick Javelot 2 M"] = new WingPolar(42.7f, 58.0f, 10.38f, 0.99f, 63f, 35f),
            ["Ch'Mick Javelot 2 S"] = new WingPolar(44.6f, 61.7f, 10.09f, 1.05f, 62f, 28f),
            ["Ch'Mick Pivot L"] = new WingPolar(42.3f, 54.8f, 7.44f, 1.44f, 52f, 29f),
            ["Ch'Mick Pivot M"] = new WingPolar(43.9f, 57.7f, 7.32f, 1.51f, 51f, 25f),
            ["Ch'Mick Pivot S"] = new WingPolar(45.8f, 61.2f, 7.14f, 1.61f, 50f, 22f),
            ["Ch'Mick Vortex 3 L"] = new WingPolar(38.8f, 50.0f, 8.20f, 1.23f, 56f, 58f),
            ["Ch'Mick Vortex 3 M"] = new WingPolar(39.5f, 51.3f, 8.10f, 1.27f, 55f, 44f),
            ["Ch'Mick Vortex 3 S"] = new WingPolar(41.4f, 54.3f, 7.93f, 1.33f, 54f, 34f),
            ["Ch'Mick Épure 2 L"] = new WingPolar(39.9f, 52.2f, 9.36f, 1.08f, 64f, 36f),
            ["Ch'Mick Épure 2 M"] = new WingPolar(41.4f, 55.1f, 9.20f, 1.14f, 63f, 30f),
            ["Ch'Mick Épure 2 S"] = new WingPolar(43.3f, 58.4f, 8.96f, 1.21f, 63f, 26f),
            ["Nanard Brisa 16 L"] = new WingPolar(37.9f, 46.1f, 6.31f, 1.59f, 49f, 45f),
            ["Nanard Brisa 16 M"] = new WingPolar(39.4f, 48.4f, 6.23f, 1.67f, 48f, 44f),
            ["Nanard Brisa 16 S"] = new WingPolar(41.1f, 51.0f, 6.14f, 1.76f, 47f, 32f),
            ["Nanard Mini L"] = new WingPolar(41.9f, 51.7f, 5.76f, 1.85f, 48f, 41f),
            ["Nanard Mini M"] = new WingPolar(43.6f, 54.2f, 5.67f, 1.94f, 46f, 40f),
            ["Nanard Mini S"] = new WingPolar(45.5f, 57.2f, 5.55f, 2.05f, 45f, 29f),
            ["Nanard Soar L"] = new WingPolar(38.3f, 46.7f, 6.12f, 1.61f, 46f, 44f),
            ["Nanard Soar M"] = new WingPolar(39.7f, 49.0f, 6.06f, 1.68f, 45f, 43f),
            ["Nanard Soar S"] = new WingPolar(41.4f, 51.7f, 5.96f, 1.77f, 44f, 36f),
            ["Nanard Sprint 11 L"] = new WingPolar(46.4f, 58.1f, 5.11f, 2.28f, 55f, 32f),
            ["Nanard Sprint 11 M"] = new WingPolar(48.2f, 60.9f, 5.03f, 2.40f, 54f, 28f),
            ["Nanard Sprint 11 S"] = new WingPolar(50.3f, 64.2f, 4.91f, 2.54f, 52f, 27f),
            ["Nanard Volta 13 L"] = new WingPolar(42.1f, 51.0f, 5.69f, 1.92f, 41f, 37f),
            ["Nanard Volta 13 M"] = new WingPolar(43.7f, 53.4f, 5.60f, 2.02f, 40f, 29f),
            ["Nanard Volta 13 S"] = new WingPolar(45.6f, 56.3f, 5.50f, 2.14f, 39f, 25f),
            ["Nanard Zéphyr 22 L"] = new WingPolar(33.9f, 40.6f, 6.51f, 1.36f, 50f, 49f),
            ["Nanard Zéphyr 22 M"] = new WingPolar(35.2f, 42.5f, 6.44f, 1.43f, 49f, 47f),
            ["Nanard Zéphyr 22 S"] = new WingPolar(36.8f, 44.8f, 6.36f, 1.51f, 48f, 46f),
            ["Niko Bio L"] = new WingPolar(35.7f, 46.2f, 9.34f, 1.00f, 66f, 67f),
            ["Niko Bio M"] = new WingPolar(37.5f, 48.8f, 9.11f, 1.06f, 65f, 66f),
            ["Niko Bio S"] = new WingPolar(38.9f, 51.1f, 8.86f, 1.11f, 64f, 65f),
            ["Niko Duo 40 L"] = new WingPolar(27.5f, 32.1f, 8.77f, 0.83f, 73f, 75f),
            ["Niko Duo 40 M"] = new WingPolar(28.9f, 33.7f, 8.72f, 0.87f, 72f, 75f),
            ["Niko Duo 40 S"] = new WingPolar(29.9f, 35.5f, 8.64f, 0.92f, 71f, 74f),
            ["Niko Prado 2 L"] = new WingPolar(35.8f, 45.8f, 9.22f, 0.99f, 67f, 69f),
            ["Niko Prado 2 M"] = new WingPolar(37.5f, 48.3f, 9.06f, 1.05f, 66f, 68f),
            ["Niko Prado 2 S"] = new WingPolar(39.3f, 51.1f, 8.89f, 1.11f, 65f, 67f),
            ["Niko Tranquila 2 L"] = new WingPolar(33.5f, 40.9f, 8.32f, 1.04f, 70f, 73f),
            ["Niko Tranquila 2 M"] = new WingPolar(35.0f, 43.0f, 8.20f, 1.09f, 69f, 72f),
            ["Niko Tranquila 2 S"] = new WingPolar(36.4f, 45.4f, 8.08f, 1.17f, 68f, 71f),
            ["Niko Zenith 2 L"] = new WingPolar(37.6f, 49.0f, 9.31f, 1.03f, 67f, 68f),
            ["Niko Zenith 2 M"] = new WingPolar(39.0f, 51.7f, 9.09f, 1.08f, 66f, 41f),
            ["Niko Zenith 2 S"] = new WingPolar(40.8f, 54.9f, 8.91f, 1.14f, 66f, 30f),
            ["Niko École 2 L"] = new WingPolar(35.4f, 43.9f, 8.35f, 1.08f, 68f, 71f),
            ["Niko École 2 M"] = new WingPolar(36.9f, 46.2f, 8.25f, 1.15f, 68f, 70f),
            ["Niko École 2 S"] = new WingPolar(38.5f, 48.8f, 8.12f, 1.21f, 67f, 69f),
            ["Piej Alizé 4 L"] = new WingPolar(38.7f, 50.5f, 9.17f, 1.06f, 66f, 40f),
            ["Piej Alizé 4 M"] = new WingPolar(40.3f, 53.3f, 9.01f, 1.11f, 65f, 29f),
            ["Piej Alizé 4 S"] = new WingPolar(42.0f, 56.6f, 8.83f, 1.18f, 65f, 24f),
            ["Piej Borée 2 L"] = new WingPolar(41.0f, 56.3f, 10.23f, 0.96f, 63f, 61f),
            ["Piej Borée 2 M"] = new WingPolar(42.6f, 59.6f, 9.99f, 1.01f, 63f, 31f),
            ["Piej Borée 2 S"] = new WingPolar(44.4f, 63.5f, 9.75f, 1.08f, 62f, 23f),
            ["Piej Cross 5 L"] = new WingPolar(39.7f, 51.3f, 9.54f, 1.03f, 66f, 67f),
            ["Piej Cross 5 M"] = new WingPolar(41.3f, 54.0f, 9.36f, 1.09f, 65f, 30f),
            ["Piej Cross 5 S"] = new WingPolar(43.1f, 57.4f, 9.16f, 1.16f, 64f, 23f),
            ["Piej Randa 2 L"] = new WingPolar(38.8f, 48.9f, 8.15f, 1.20f, 64f, 65f),
            ["Piej Randa 2 M"] = new WingPolar(40.4f, 51.5f, 8.01f, 1.25f, 63f, 64f),
            ["Piej Randa 2 S"] = new WingPolar(42.1f, 54.5f, 7.85f, 1.32f, 62f, 29f),
            ["Piej Ruta 3 L"] = new WingPolar(38.1f, 49.1f, 9.56f, 1.01f, 65f, 66f),
            ["Piej Ruta 3 M"] = new WingPolar(39.7f, 51.8f, 9.37f, 1.06f, 64f, 33f),
            ["Piej Ruta 3 S"] = new WingPolar(41.3f, 54.9f, 9.21f, 1.13f, 64f, 25f),
            ["Piej Vieja 4 L"] = new WingPolar(39.4f, 52.8f, 9.86f, 0.97f, 62f, 59f),
            ["Piej Vieja 4 M"] = new WingPolar(41.1f, 55.8f, 9.62f, 1.03f, 61f, 31f),
            ["Piej Vieja 4 S"] = new WingPolar(42.9f, 59.4f, 9.42f, 1.09f, 61f, 23f),
        };

        static readonly Dictionary<string, WingPolar> Measured = new Dictionary<string, WingPolar>();

        /// <summary>Nombre de fiches cuites (une par modèle et taille).</summary>
        public static int BakedCount => Baked.Count;

        /// <summary>Polaire de la fiche : table cuite, sinon mesure au banc (mise en cache).</summary>
        public static WingPolar Polar(WingSpec spec)
        {
            string key = spec.DisplayName();
            if (Baked.TryGetValue(key, out var p)) return p;
            lock (Measured)
            {
                if (!Measured.TryGetValue(key, out p))
                {
                    var r = Soufflerie.Run(spec);
                    p = new WingPolar(r.TrimKmh, r.TopKmh, r.BestGlide, r.MinSink, Soufflerie.MeasureStallBrakeCm(spec), Soufflerie.MeasureSideStallBrakeCm(spec));
                    Measured[key] = p;
                }
                return p;
            }
        }

        /// <summary>Course de frein de décrochage (cm de main) de la fiche.</summary>
        public static float StallCm(WingSpec spec) => Polar(spec).StallCm;

        /// <summary>Frein de décrochage en part de la course totale (0..1) ; affichage boutique.</summary>
        public static float StallFraction(WingSpec spec) => Math.Min(1f, StallCm(spec) / spec.BrakeHandTravelCm);

        /// <summary>Plafond du frein clavier sans Maj : 0,9 × frein de décrochage, en cm de main.</summary>
        public static float KeyCapCm(WingSpec spec) => KeyCapFraction * StallCm(spec);

        /// <summary>Plafond du frein clavier sans Maj (les deux freins ensemble), en part de la course totale (0..1).</summary>
        public static float KeyCap(WingSpec spec) => Math.Min(1f, KeyCapCm(spec) / spec.BrakeHandTravelCm);

        /// <summary>Plafond d'UNE touche de frein seule (un seul côté freiné), en cm de main : 0,9 × la plus petite des deux courses
        /// (symétrique, un côté tenu 30 s). Un seul frein tenu fait décrocher en rotation bien avant le décrochage symétrique sur
        /// beaucoup de voiles (mesuré : Cross 5 S à 24 cm contre 64 cm) ; c'est donc lui qui borne la touche seule (adaptation de
        /// M1, voir cahier voiles).</summary>
        public static float SideKeyCapCm(WingSpec spec) => KeyCapFraction * Math.Min(Polar(spec).StallCm, Polar(spec).SideStallCm);

        /// <summary>Plafond d'une touche de frein seule, en part de la course totale (0..1).</summary>
        public static float SideKeyCap(WingSpec spec) => Math.Min(1f, SideKeyCapCm(spec) / spec.BrakeHandTravelCm);
    }
}
