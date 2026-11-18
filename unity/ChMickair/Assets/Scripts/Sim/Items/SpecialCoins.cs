using System;
using System.Collections.Generic;

// Pièces spéciales (v25) : de temps en temps, une pièce spéciale apparaît à un endroit accessible (sentier, sommet, lieu
// peu visité), vaut 10 à 25 pièces et ne reste que quelques minutes. Un seul exemplaire à la fois.
// Calendrier en TEMPS DE JEU (Inventory.PlayS, pauses et menus exclus) et à graine : la n-ième apparition ne dépend que de
// la graine et de n (même graine → mêmes intervalles, mêmes valeurs, mêmes endroits). L'état est persisté dans les
// drapeaux de progression (« special ») : une sauvegarde rechargée reprend le même calendrier.
//   Premier : 15 min de jeu après le début ; intervalle suivant : 30 à 50 min (tiré à la fin de la précédente) ;
//   durée : 20 min de jeu ; valeur : 10 à 25 pièces.
namespace ChMickair.Sim
{
    public static class SpecialCoins
    {
        /// <summary>Identifiant de l'objet (ItemCatalog : famille Coin, rendu particulier).</summary>
        public const string Id = "coin_special";
        /// <summary>Première apparition (temps de jeu, s).</summary>
        public const double FirstAtS = 900.0;
        /// <summary>Intervalle entre deux apparitions (temps de jeu, s) : 30 à 50 min.</summary>
        public const double GapMinS = 1800.0, GapMaxS = 3000.0;
        /// <summary>Durée d'une apparition (temps de jeu, s) : 20 min.</summary>
        public const double LifetimeS = 1200.0;
        /// <summary>Valeur d'une pièce spéciale : 10 à 25 pièces.</summary>
        public const int ValueMin = 10, ValueMax = 25;

        /// <summary>Délai (temps de jeu, s) avant l'apparition suivante, après l'apparition n° idx.</summary>
        public static double Gap(ulong seed, int idx) => GapMinS + (GapMaxS - GapMinS) * new Rng(Mix(seed, idx, 1)).Randf();

        /// <summary>Valeur (pièces) de la n-ième apparition.</summary>
        public static int Value(ulong seed, int idx) => ValueMin + new Rng(Mix(seed, idx, 2)).Randi(ValueMax - ValueMin + 1);

        /// <summary>Endroit (indice dans la liste des endroits accessibles, `count` > 0) de la n-ième apparition.</summary>
        public static int SpotIndex(ulong seed, int idx, int count) => new Rng(Mix(seed, idx, 3)).Randi(count);

        static ulong Mix(ulong seed, int idx, ulong salt) => seed * 1000003UL + (ulong)idx * 7919UL + salt * 104729UL;
    }

    /// <summary>État du calendrier, lu et écrit dans les drapeaux « special » de l'inventaire.
    /// Idx : nombre d'apparitions passées ; Next : temps de jeu de la prochaine ; Active/End/Spot/Value : la pièce en place.</summary>
    public sealed class SpecialState
    {
        public int Idx;
        public double Next = SpecialCoins.FirstAtS;
        public bool Active;
        public double End;
        public int Spot = -1;
        public int Value;

        public static SpecialState Read(Inventory inv)
        {
            var s = new SpecialState();
            if (!(inv.Flags.TryGetValue("special", out var v) && v is Dictionary<string, object> d)) return s;
            s.Idx = (int)Num(d, "idx", 0.0);
            s.Next = Num(d, "next", SpecialCoins.FirstAtS);
            s.Active = d.TryGetValue("active", out var a) && a is bool b && b;
            s.End = Num(d, "end", 0.0);
            s.Spot = (int)Num(d, "spot", -1.0);
            s.Value = (int)Num(d, "value", 0.0);
            return s;
        }

        public void Write(Inventory inv)
        {
            inv.Flags["special"] = new Dictionary<string, object>
            {
                { "idx", (double)Idx }, { "next", Next }, { "active", Active },
                { "end", End }, { "spot", (double)Spot }, { "value", (double)Value },
            };
        }

        static double Num(Dictionary<string, object> d, string key, double fallback)
            => d.TryGetValue(key, out var v) && v is double x ? x : fallback;
    }
}
