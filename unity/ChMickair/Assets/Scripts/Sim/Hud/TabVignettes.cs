using System;
using System.Collections.Generic;

// Vignettes des six onglets du menu pause (bloc 5, 15/12/2026) : pictogrammes vectoriels simples, DESSINÉS PAR LE CODE dans la
// palette de la charte (aucun fichier image), dans la famille du symbole du logo (branding/symbole.svg : voile basse à caissons,
// pilote, un seul détail or). Chaque vignette est une liste de formes dans le carré unité (y vers le haut), posées dans l'ordre
// (une forme « Clear » efface ce qui est dessous). Logique pure, aucun UnityEngine : le jeu les rastérise (Game/UI/Kit/TabVignetteArt),
// les tests (MenuBlock5Tests) vérifient qu'il y en a une par onglet, qu'elle n'est pas vide et que l'or reste un DÉTAIL (≤ 15 %).
//   Aller à : montagne · Défis : trophée · Équipement : voile · Météo : nuage et soleil · Pilotage : cadran (instrument) · Réglages : curseurs.
namespace ChMickair.Sim.Hud
{
    /// <summary>Couleur d'une forme : un rôle de la charte (jamais un hex libre) ; Clear efface.</summary>
    public enum VignetteTone { Clear, Mist, Slate, Gold }

    /// <summary>Forme élémentaire : D disque (cx, cy, r) · R anneau (cx, cy, r, épaisseur) · B boîte (x0, y0, x1, y1) · S segment
    /// (x0, y0, x1, y1, épaisseur) · T triangle (ax, ay, bx, by, cx, cy) · E ellipse (cx, cy, rx, ry).</summary>
    public readonly struct VShape
    {
        public readonly char K;
        public readonly float A, B, C, D, E, F;
        public readonly VignetteTone Tone;
        public VShape(char k, VignetteTone tone, float a, float b, float c, float d, float e = 0f, float f = 0f)
        {
            K = k; Tone = tone; A = a; B = b; C = c; D = d; E = e; F = f;
        }

        /// <summary>Le point (u, v) du carré unité est-il dans la forme ?</summary>
        public bool Contains(float u, float v)
        {
            switch (K)
            {
                case 'D': return Sq(u - A) + Sq(v - B) <= C * C;
                case 'R': return Math.Abs(Math.Sqrt(Sq(u - A) + Sq(v - B)) - C) <= D * 0.5;
                case 'B': return u >= A && u <= C && v >= B && v <= D;
                case 'S': return DistToSegment(u, v, A, B, C, D) <= E * 0.5;
                case 'T': return InTriangle(u, v);
                case 'E': return Sq((u - A) / C) + Sq((v - B) / D) <= 1f;
                default: return false;
            }
        }

        static float Sq(float x) => x * x;

        static double DistToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, len2 = dx * dx + dy * dy;
            float t = len2 > 0f ? Math.Max(0f, Math.Min(1f, ((px - ax) * dx + (py - ay) * dy) / len2)) : 0f;
            return Math.Sqrt(Sq(px - (ax + t * dx)) + Sq(py - (ay + t * dy)));
        }

        bool InTriangle(float px, float py)
        {
            float d1 = Cross(px, py, A, B, C, D), d2 = Cross(px, py, C, D, E, F), d3 = Cross(px, py, E, F, A, B);
            bool neg = d1 < 0f || d2 < 0f || d3 < 0f, pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }

        static float Cross(float px, float py, float ax, float ay, float bx, float by) => (bx - ax) * (py - ay) - (by - ay) * (px - ax);
    }

    public static class TabVignettes
    {
        /// <summary>Une vignette par onglet, dans l'ordre de MainMenu.Tab (Sites, Missions, Gear, Weather, Flight, Settings).</summary>
        public const int Count = 6;

        /// <summary>Part maximale de la surface (carré unité) que peut couvrir l'or : un détail, pas un aplat.</summary>
        public const double MaxGoldShare = 0.15;

        static VShape D(VignetteTone t, float cx, float cy, float r) => new VShape('D', t, cx, cy, r, 0f);
        static VShape R(VignetteTone t, float cx, float cy, float r, float th) => new VShape('R', t, cx, cy, r, th);
        static VShape B(VignetteTone t, float x0, float y0, float x1, float y1) => new VShape('B', t, x0, y0, x1, y1);
        static VShape S(VignetteTone t, float x0, float y0, float x1, float y1, float th) => new VShape('S', t, x0, y0, x1, y1, th);
        static VShape T(VignetteTone t, float ax, float ay, float bx, float by, float cx, float cy) => new VShape('T', t, ax, ay, bx, by, cx, cy);
        static VShape E(VignetteTone t, float cx, float cy, float rx, float ry) => new VShape('E', t, cx, cy, rx, ry);

        const VignetteTone Clr = VignetteTone.Clear, Mist = VignetteTone.Mist, Slate = VignetteTone.Slate, Gold = VignetteTone.Gold;

        static readonly VShape[][] All =
        {
            // 0 Aller à : deux crêtes (l'arrière en ardoise, l'avant en brume, calotte neigeuse), le sol, un seul détail or : le soleil.
            new[]
            {
                D(Gold, 0.80f, 0.80f, 0.09f),
                T(Slate, 0.40f, 0.16f, 0.72f, 0.62f, 1.00f, 0.16f),
                T(Mist, 0.00f, 0.16f, 0.36f, 0.82f, 0.72f, 0.16f),
                T(Slate, 0.36f, 0.82f, 0.27f, 0.62f, 0.45f, 0.62f),
                B(Slate, 0.00f, 0.08f, 1.00f, 0.16f),
            },
            // 1 Défis : trophée (coupe, anses, pied, socle) ; l'or est l'étoile de la coupe (réussite).
            new[]
            {
                R(Mist, 0.19f, 0.68f, 0.12f, 0.07f), R(Mist, 0.81f, 0.68f, 0.12f, 0.07f),
                B(Mist, 0.27f, 0.44f, 0.73f, 0.88f),
                T(Mist, 0.27f, 0.44f, 0.73f, 0.44f, 0.50f, 0.30f),
                B(Slate, 0.43f, 0.20f, 0.57f, 0.34f),
                B(Mist, 0.22f, 0.08f, 0.78f, 0.22f),
                D(Gold, 0.50f, 0.66f, 0.10f),
            },
            // 2 Équipement : la voile, comme le symbole du logo : arc bas à caissons, suspentes en V, pilote ; liseré de bord d'attaque or.
            new[]
            {
                E(Mist, 0.50f, 0.58f, 0.47f, 0.30f),
                B(Clr, 0.00f, 0.00f, 1.00f, 0.56f),
                S(Slate, 0.26f, 0.58f, 0.30f, 0.80f, 0.03f), S(Slate, 0.42f, 0.58f, 0.44f, 0.86f, 0.03f),
                S(Slate, 0.58f, 0.58f, 0.56f, 0.86f, 0.03f), S(Slate, 0.74f, 0.58f, 0.70f, 0.80f, 0.03f),
                S(Gold, 0.10f, 0.60f, 0.90f, 0.60f, 0.045f),
                S(Slate, 0.12f, 0.54f, 0.50f, 0.20f, 0.025f), S(Slate, 0.88f, 0.54f, 0.50f, 0.20f, 0.025f),
                D(Mist, 0.50f, 0.13f, 0.09f), B(Mist, 0.44f, 0.02f, 0.56f, 0.09f),
            },
            // 3 Météo : nuage (trois bosses et un fond plat) devant un soleil or.
            new[]
            {
                D(Gold, 0.70f, 0.70f, 0.20f),
                D(Mist, 0.28f, 0.40f, 0.17f), D(Mist, 0.50f, 0.50f, 0.22f), D(Mist, 0.73f, 0.40f, 0.15f),
                B(Mist, 0.28f, 0.22f, 0.73f, 0.40f),
                S(Slate, 0.20f, 0.20f, 0.82f, 0.20f, 0.04f),
            },
            // 4 Pilotage : cadran d'instrument (vario) : anneau, graduations, aiguille or, moyeu.
            new[]
            {
                R(Mist, 0.50f, 0.50f, 0.40f, 0.10f),
                S(Slate, 0.50f, 0.84f, 0.50f, 0.74f, 0.05f), S(Slate, 0.16f, 0.50f, 0.26f, 0.50f, 0.05f), S(Slate, 0.84f, 0.50f, 0.74f, 0.50f, 0.05f),
                S(Gold, 0.50f, 0.50f, 0.70f, 0.72f, 0.075f),
                D(Mist, 0.50f, 0.50f, 0.09f),
                B(Slate, 0.34f, 0.18f, 0.66f, 0.24f),
            },
            // 5 Réglages : trois curseurs (piste ardoise, poignée brume) ; une poignée or (le réglage en cours).
            new[]
            {
                S(Slate, 0.08f, 0.80f, 0.92f, 0.80f, 0.07f), D(Mist, 0.30f, 0.80f, 0.12f),
                S(Slate, 0.08f, 0.50f, 0.92f, 0.50f, 0.07f), D(Gold, 0.68f, 0.50f, 0.12f),
                S(Slate, 0.08f, 0.20f, 0.92f, 0.20f, 0.07f), D(Mist, 0.44f, 0.20f, 0.12f),
            },
        };

        /// <summary>Formes de la vignette de l'onglet (dans l'ordre de pose).</summary>
        public static IReadOnlyList<VShape> For(int tab)
        {
            if (tab < 0 || tab >= Count) throw new ArgumentOutOfRangeException(nameof(tab));
            return All[tab];
        }

        /// <summary>Ton du pixel (u, v) : la dernière forme qui le couvre ; Clear si aucune (transparent).</summary>
        public static VignetteTone ToneAt(int tab, float u, float v)
        {
            var tone = VignetteTone.Clear;
            foreach (var s in All[tab])
                if (s.Contains(u, v)) tone = s.Tone;
            return tone;
        }

        /// <summary>Couleur de la charte d'un ton (Clear : sans objet, transparent).</summary>
        public static Rgb ColorOf(VignetteTone t)
        {
            switch (t)
            {
                case VignetteTone.Mist: return BrandPalette.Mist;
                case VignetteTone.Slate: return BrandPalette.Slate;
                case VignetteTone.Gold: return BrandPalette.Gold;
                default: return BrandPalette.Night;
            }
        }

        /// <summary>Parts de surface (carré unité, échantillonnage n × n) : couvert, or.</summary>
        public static void Coverage(int tab, int n, out double covered, out double gold)
        {
            int c = 0, g = 0;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var t = ToneAt(tab, (x + 0.5f) / n, (y + 0.5f) / n);
                    if (t != VignetteTone.Clear) c++;
                    if (t == VignetteTone.Gold) g++;
                }
            covered = c / (double)(n * n);
            gold = g / (double)(n * n);
        }
    }
}
