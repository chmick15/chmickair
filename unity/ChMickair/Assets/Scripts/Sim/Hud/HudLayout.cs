using System;
using System.Collections.Generic;

// Disposition du HUD par zones réservées (v25), pure (aucun UnityEngine) : testée hors Unity (sim-tests, V25HudLayoutTests).
// Repère : pixels de la référence 1600 × 900, origine en haut à gauche (comme le canevas à l'échelle 100 %).
// Le runtime (Game/Play/HudOverlapCheck) convertit les rectangles écran des éléments en HudBox et appelle FindOverlaps :
// le même calcul sert au test et au journal « [HUD] chevauchement ».
namespace ChMickair.Sim.Hud
{
    /// <summary>Rectangle d'un élément du HUD (haut à gauche, en pixels de référence).</summary>
    public struct HudBox
    {
        public float X, Y, W, H;

        public HudBox(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }

        public float Right => X + W;
        public float Bottom => Y + H;
        public bool Empty => W <= 0f || H <= 0f;
    }

    public static class HudLayout
    {
        /// <summary>Recouvrement minimal retenu (px) : en dessous, c'est un contact de bord, pas un chevauchement.</summary>
        public const float Tolerance = 2f;

        /// <summary>Vrai si les deux rectangles se recouvrent de plus de `tol` px dans les deux directions.</summary>
        public static bool Overlaps(HudBox a, HudBox b, float tol = Tolerance)
        {
            if (a.Empty || b.Empty) return false;
            float ox = Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X);
            float oy = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y);
            return ox > tol && oy > tol;
        }

        /// <summary>Toutes les paires (nom A, nom B) qui se recouvrent, dans l'ordre de la liste.</summary>
        public static List<(string A, string B)> FindOverlaps(IList<(string Name, HudBox Box)> items, float tol = Tolerance)
        {
            var pairs = new List<(string, string)>();
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                    if (Overlaps(items[i].Box, items[j].Box, tol)) pairs.Add((items[i].Name, items[j].Name));
            return pairs;
        }

        /// <summary>Largeur libre pour le message du haut : entre le bord droit du bloc de gauche et le bord gauche du bloc
        /// de droite (avec une marge de chaque côté). Jamais plus étroite que `minWidth`.</summary>
        public static float MessageWidth(float leftEdge, float rightEdge, float margin, float minWidth = 300f)
        {
            float w = rightEdge - leftEdge - 2f * margin;
            return Math.Max(minWidth, w);
        }

        /// <summary>Position haute d'un élément posé sous un autre : le bord bas du précédent plus une marge.</summary>
        public static float Below(float previousTop, float previousHeight, float gap) => previousTop + previousHeight + gap;

        /// <summary>Hauteur réelle d'un texte qui se renvoie à la ligne : sa hauteur mesurée, bornée entre `min` et `max`.</summary>
        public static float TextHeight(float measured, float min, float max) => Math.Min(max, Math.Max(min, measured));

        /// <summary>Position du bord bas du bloc du vent (haut à gauche d'un bas d'écran) : jamais sous `helpTop`, pour
        /// qu'une aide qui passe sur deux lignes ne le recouvre pas. `bottomMin` est la marge minimale depuis le bas.</summary>
        public static float WindDialBottom(float bottomMin, float helpTopFromBottom, float gap)
            => Math.Max(bottomMin, helpTopFromBottom + gap);
    }
}
