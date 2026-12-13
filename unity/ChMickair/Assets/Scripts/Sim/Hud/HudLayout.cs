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

    /// <summary>Modes d'interface en vol (lot 1, décision client « essentiel + détails à la demande ») : valeurs de
    /// GameSettings.HudMode. 0 = essentiel (défaut) ; 1 = complet (tout reste affiché) ; 2 = masqué (vario, jauges, GPS et
    /// aide cachés ; seules les alertes restent). La touche H passe dans cet ordre : essentiel, complet, masqué.</summary>
    public static class HudModes
    {
        public const int Essential = 0, Complete = 1, Masked = 2;

        /// <summary>Mode suivant (touche H).</summary>
        public static int Next(int mode) => (mode + 1) % 3;
    }

    /// <summary>Seuils des instruments « à la demande » (lot 1) : un instrument apparaît quand il sert.</summary>
    public static class FlightReveal
    {
        /// <summary>Frein tiré au-delà de cette fraction : les freins apparaissent.</summary>
        public const float BrakeOn = 0.10f;
        /// <summary>Accélérateur enfoncé au-delà de cette fraction : la barre apparaît.</summary>
        public const float SpeedbarOn = 0.02f;
        /// <summary>Sellette décalée au-delà de cette fraction : sa barre apparaît.</summary>
        public const float ShiftOn = 0.10f;
        /// <summary>Facteur de charge au-delà duquel le cadran G apparaît.</summary>
        public const float GLoadOn = 1.5f;
        /// <summary>Distance horizontale d'approche d'une balise (m) : la carte GPS apparaît.</summary>
        public const float WaypointNearM = 1500f;
        /// <summary>Hauteur sol d'approche du posé (m) : la carte GPS apparaît.</summary>
        public const float LandingNearM = 120f;

        public static bool Brakes(float left, float right) => Math.Max(left, right) > BrakeOn;
        public static bool Bars(float speedbar, float shift) => speedbar > SpeedbarOn || Math.Abs(shift) > ShiftOn;
        public static bool GLoad(float g) => g > GLoadOn;

        /// <summary>Carte GPS : approche d'une balise posée (en vol comme à pied), ou approche du posé en vol.</summary>
        public static bool GpsNeeded(bool targetSet, float horizM, bool flying, float heightAglM)
            => (targetSet && horizM < WaypointNearM) || (flying && heightAglM < LandingNearM);
    }

    /// <summary>Apparition et fondu d'un instrument « à la demande » (lot 1) : visible tout de suite quand la condition
    /// est vraie (fondu d'entrée de 0,25 s), puis encore affiché 3 s après la fin de la condition, et éteint en 0,5 s.
    /// Pur (sans UnityEngine) : l'interface règle l'opacité de l'élément avec Alpha et l'éteint quand Shown est faux.</summary>
    public sealed class RevealTimer
    {
        public const float HoldS = 3f;
        public const float FadeInS = 0.25f;
        public const float FadeOutS = 0.5f;

        float _hold, _alpha;

        /// <summary>Opacité courante (0 à 1).</summary>
        public float Alpha => _alpha;
        /// <summary>Vrai tant que l'élément doit être dessiné (opacité non nulle).</summary>
        public bool Shown => _alpha > 0.001f;

        /// <summary>Avance le temps. `want` : la condition d'affichage est vraie à cette image.</summary>
        public void Update(float dt, bool want)
        {
            if (want)
            {
                _hold = HoldS;
                _alpha = Math.Min(1f, _alpha + dt / FadeInS);
                return;
            }
            float rest = dt;
            if (_hold > 0f)
            {
                if (rest <= _hold) { _hold -= rest; return; }
                rest -= _hold;
                _hold = 0f;
            }
            _alpha = Math.Max(0f, _alpha - rest / FadeOutS);
        }

        /// <summary>Éteint tout de suite (mode masqué) : pas de fondu.</summary>
        public void Hide()
        {
            _hold = 0f;
            _alpha = 0f;
        }
    }
}
