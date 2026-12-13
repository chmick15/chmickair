using System;

// Grille de mise en page de l'interface (lot V33, « snap to eight ») : pure, aucun UnityEngine, testée hors Unity
// (sim-tests, UiGridTests). Repère : pixels de référence du canevas (1600 × 896, voir RefWidth/RefHeight).
//   - Tout bord (gauche, droite, haut, bas) et toute taille tombe sur un multiple de 8 ; un élément centré (pivot 0,5)
//     a une taille multiple de 16, pour que ses deux bords restent sur la grille.
//   - Trois espacements seulement entre éléments : Tight 8 (libellé et champ, éléments d'un groupe), Default 16
//     (groupes voisins, marges courantes), Section 32 (entre sections). Toute autre valeur est une erreur.
//   - Le padding suit la taille du texte : Caption et Body 8, Heading 16, Title et Display 32.
namespace ChMickair.Sim.Hud
{
    public static class UiGrid
    {
        /// <summary>Pas de la grille (px de référence).</summary>
        public const float Step = 8f;
        /// <summary>Espacement serré : entre un libellé et son champ, entre éléments d'un même groupe.</summary>
        public const float Tight = 8f;
        /// <summary>Espacement courant : entre éléments et lignes de groupes voisins, marges internes.</summary>
        public const float Default = 16f;
        /// <summary>Espacement de section : entre sections.</summary>
        public const float Section = 32f;
        /// <summary>Canevas de référence : 1600 × 896 (896 = 8 × 112, pour que le centre et le bas tombent sur la grille).</summary>
        public const float RefWidth = 1600f;
        public const float RefHeight = 896f;
        /// <summary>Tolérance d'alignement (px de référence) : en dessous, un bord est réputé sur la grille.</summary>
        public const float Tolerance = 0.5f;

        /// <summary>Arrondit `v` au multiple de 8 le plus proche (demi vers le loin de zéro).</summary>
        public static float Snap(float v) => SnapTo(v, Step);

        /// <summary>Arrondit `v` au multiple de `step` le plus proche.</summary>
        public static float SnapTo(float v, float step)
            => (float)(Math.Round(v / step, MidpointRounding.AwayFromZero) * step);

        /// <summary>Épaisseur au plus égale à laquelle un filet ou une bordure n'est pas arrondie (exception justifiée : 1 à 4 px).</summary>
        public const float ThinMax = 4f;

        /// <summary>Taille d'un élément : multiple de 16 si son pivot est central (ses bords tombent alors sur la grille), sinon de 8.
        /// Les filets et bordures fines (au plus 4 px) gardent leur épaisseur.</summary>
        public static float SnapSize(float size, bool centeredPivot)
        {
            if (size <= ThinMax) return size;
            return SnapTo(size, centeredPivot ? 2f * Step : Step);
        }

        /// <summary>Un segment [start ; start + length] posé sur la grille : début et fin arrondis au pas de 8 (un filet de
        /// 4 px au plus garde son épaisseur). Renvoie le début et la longueur arrondis.</summary>
        public static void SnapSpan(float start, float length, out float snappedStart, out float snappedLength)
        {
            snappedStart = Snap(start);
            if (length <= ThinMax)
            {
                snappedLength = length;
                return;
            }
            snappedLength = Math.Max(0f, Snap(start + length) - snappedStart);
        }

        /// <summary>Vrai si `v` est à moins de la tolérance d'un multiple de 8.</summary>
        public static bool OnGrid(float v) => Math.Abs(v - Snap(v)) <= Tolerance;

        /// <summary>Vrai si `gap` est un des trois espacements de l'échelle (8, 16, 32).</summary>
        public static bool IsScaleGap(float gap)
            => Math.Abs(gap - Tight) <= Tolerance || Math.Abs(gap - Default) <= Tolerance || Math.Abs(gap - Section) <= Tolerance;

        /// <summary>Padding d'un texte selon sa taille de référence : petit texte 8, titre de section 16, titre et affichage 32.</summary>
        public static float PadForTextSize(float sizePx)
        {
            if (sizePx <= 18.5f) return Tight;
            if (sizePx <= 22f) return Default;
            return Section;
        }
    }
}
