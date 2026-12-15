using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// Liste de la boutique : filtres (gamme, niveau) et tri (prix, niveau, nom). Logique pure testée hors Unity
// (sim-tests, MenuRedesignTests). Retour client du 14/12/2026 : « pas facile de trouver ce que je veux ».
namespace ChMickair.Sim.Hud
{
    /// <summary>Tri de la liste : défaut (ordre du catalogue), prix croissant ou décroissant, niveau, nom.</summary>
    public enum ShopSort { Default, PriceAsc, PriceDesc, LevelAsc, LevelDesc, Name }

    /// <summary>Une ligne de la liste : un modèle (voile, vêtement) ou un article (accessoire).</summary>
    public sealed class ShopRow
    {
        public string Key = "";
        public string Name = "";
        /// <summary>Marque (gamme) ; vide pour les articles sans gamme.</summary>
        public string Gamme = "";
        /// <summary>Niveau demandé : 0 basique … 3 expert.</summary>
        public int Level;
        public int Price;
        public bool Owned, Equipped;
    }

    public static class ShopListing
    {
        /// <summary>Tous les niveaux.</summary>
        public const int AllLevels = -1;

        /// <summary>Applique les filtres puis le tri. `gamme` : null ou vide = toutes ; `level` : AllLevels = tous. Le tri est
        /// stable (à égalité, l'ordre du catalogue reste). Une voile équipée ne passe jamais devant par le tri « défaut ».</summary>
        public static List<ShopRow> Apply(IEnumerable<ShopRow> rows, string gamme, int level, ShopSort sort)
        {
            IEnumerable<ShopRow> q = rows ?? Enumerable.Empty<ShopRow>();
            if (!string.IsNullOrEmpty(gamme)) q = q.Where(r => string.Equals(r.Gamme, gamme, StringComparison.Ordinal));
            if (level != AllLevels) q = q.Where(r => r.Level == level);
            switch (sort)
            {
                case ShopSort.PriceAsc: q = q.OrderBy(r => r.Price); break;
                case ShopSort.PriceDesc: q = q.OrderByDescending(r => r.Price); break;
                case ShopSort.LevelAsc: q = q.OrderBy(r => r.Level).ThenBy(r => r.Price); break;
                case ShopSort.LevelDesc: q = q.OrderByDescending(r => r.Level).ThenBy(r => r.Price); break;
                case ShopSort.Name: q = q.OrderBy(r => r.Name, StringComparer.Create(CultureInfo.InvariantCulture, true)); break;
            }
            return q.ToList();
        }

        /// <summary>Gammes présentes, dans l'ordre d'apparition (sans doublon ni vide).</summary>
        public static List<string> Gammes(IEnumerable<ShopRow> rows)
        {
            var seen = new List<string>();
            foreach (var r in rows ?? Enumerable.Empty<ShopRow>())
                if (!string.IsNullOrEmpty(r.Gamme) && !seen.Contains(r.Gamme)) seen.Add(r.Gamme);
            return seen;
        }

        /// <summary>Niveaux présents, croissants.</summary>
        public static List<int> Levels(IEnumerable<ShopRow> rows)
            => (rows ?? Enumerable.Empty<ShopRow>()).Select(r => r.Level).Distinct().OrderBy(l => l).ToList();

        /// <summary>Tri suivant (bouton « Trier » : chaque appui passe au suivant, en boucle).</summary>
        public static ShopSort Next(ShopSort s) => (ShopSort)(((int)s + 1) % Enum.GetValues(typeof(ShopSort)).Length);

        /// <summary>Gamme ou niveau suivant dans une boucle « tous, puis chaque valeur » (null / AllLevels = tous).</summary>
        public static string NextGamme(IList<string> gammes, string current)
        {
            if (gammes == null || gammes.Count == 0) return null;
            if (string.IsNullOrEmpty(current)) return gammes[0];
            int i = gammes.IndexOf(current);
            return i < 0 || i + 1 >= gammes.Count ? null : gammes[i + 1];
        }

        public static int NextLevel(IList<int> levels, int current)
        {
            if (levels == null || levels.Count == 0) return AllLevels;
            if (current == AllLevels) return levels[0];
            int i = levels.IndexOf(current);
            return i < 0 || i + 1 >= levels.Count ? AllLevels : levels[i + 1];
        }

        /// <summary>Ligne voisine pour le clavier : `delta` ±1 ; reste dans la liste (pas de bouclage).</summary>
        public static int Step(int index, int delta, int count) => count <= 0 ? -1 : Math.Max(0, Math.Min(count - 1, index + delta));
    }
}
