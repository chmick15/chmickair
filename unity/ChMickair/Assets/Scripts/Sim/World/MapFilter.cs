using System.Collections.Generic;

// Filtres et sélection de la carte (v25) : pur (sans Unity), testé dans sim-tests/V25MapFilterTests.cs.
// Une catégorie par ligne de la légende ; « Other » (objets proches, déclencheurs de thermiques, concurrents…)
// n'est pas dans la légende : toujours affiché, jamais sélectionnable. « Player » (Toi) s'affiche ou se masque
// mais n'est pas un élément de la liste.
namespace ChMickair.Sim
{
    public enum MapCategory
    {
        Other = 0,
        Player,
        Takeoff,
        Landing,
        Summit,
        Village,
        Cable,
        Stop,
        Person,
        House,
        School,
        Waypoint,
        SpecialCoin,
    }

    /// <summary>Candidat à la sélection sur la carte : clé stable, catégorie, position (x, z) du monde simulé.</summary>
    public readonly struct MapPick
    {
        public readonly string Key;
        public readonly MapCategory Category;
        public readonly float X, Z;

        public MapPick(string key, MapCategory category, float x, float z)
        {
            Key = key ?? "";
            Category = category;
            X = x;
            Z = z;
        }
    }

    public static class MapFilter
    {
        /// <summary>Catégories de la légende, dans l'ordre d'affichage.</summary>
        public static readonly MapCategory[] Legend =
        {
            MapCategory.Player, MapCategory.Takeoff, MapCategory.Landing, MapCategory.Summit, MapCategory.Village,
            MapCategory.Cable, MapCategory.Stop, MapCategory.Person, MapCategory.House, MapCategory.School,
            MapCategory.Waypoint, MapCategory.SpecialCoin,
        };

        /// <summary>Filtre « tout affiché » : un bit par catégorie de la légende.</summary>
        public static readonly int AllMask = ComputeAll();

        /// <summary>Vues toutes prêtes (recette du 23/12/2026) : « Voler » (décoller, viser, poser) et « Marcher » (lieux, transports, gens).</summary>
        public static readonly int FlyMask = MaskOf(MapCategory.Player, MapCategory.Takeoff, MapCategory.Landing, MapCategory.Summit, MapCategory.Waypoint);
        public static readonly int WalkMask = MaskOf(MapCategory.Player, MapCategory.Takeoff, MapCategory.Village, MapCategory.Cable, MapCategory.Stop,
                                                     MapCategory.Person, MapCategory.School, MapCategory.Waypoint, MapCategory.SpecialCoin);

        static int MaskOf(params MapCategory[] cats)
        {
            int m = 0;
            foreach (var c in cats) m |= Bit(c);
            return m;
        }

        static int ComputeAll()
        {
            int m = 0;
            foreach (var c in Legend) m |= Bit(c);
            return m;
        }

        public static int Bit(MapCategory c) => 1 << (int)c;

        /// <summary>Ramène un filtre lu (sauvegarde) aux seuls bits de la légende.</summary>
        public static int Clean(int mask) => mask & AllMask;

        public static bool Has(int mask, MapCategory c) => (mask & Bit(c)) != 0;

        /// <summary>Vrai si la catégorie s'affiche : « Other » s'affiche toujours.</summary>
        public static bool Shown(int mask, MapCategory c) => c == MapCategory.Other || Has(mask, c);

        public static int Toggle(int mask, MapCategory c) => mask ^ Bit(c);

        public static int Set(int mask, MapCategory c, bool on) => on ? mask | Bit(c) : mask & ~Bit(c);

        /// <summary>Peut être choisi dans la liste et mis en surbrillance (la flèche « Toi » et les objets hors légende non).</summary>
        public static bool Selectable(MapCategory c) => c != MapCategory.Other && c != MapCategory.Player;

        /// <summary>Catégorie d'un lieu (type du sentier, POI) ; un type inconnu n'est pas dans la légende.</summary>
        public static MapCategory OfPoi(string type)
        {
            switch (type)
            {
                case "takeoff": return MapCategory.Takeoff;
                case "landing": return MapCategory.Landing;
                case "summit": return MapCategory.Summit;
                case "village": return MapCategory.Village;
                default: return MapCategory.Other;
            }
        }

        /// <summary>Indices des candidats sélectionnables et affichés par le filtre, du plus proche au plus lointain
        /// (distance horizontale depuis (fromX, fromZ)) ; à distance égale, l'ordre de la liste est gardé.</summary>
        public static List<int> Order(IList<MapPick> picks, int mask, float fromX, float fromZ)
        {
            var idx = new List<int>();
            var d2 = new List<float>();
            for (int i = 0; i < picks.Count; i++)
            {
                var p = picks[i];
                if (!Selectable(p.Category) || !Shown(mask, p.Category)) continue;
                float dx = p.X - fromX, dz = p.Z - fromZ;
                // Tri par insertion (stable, peu d'éléments) : même ordre que la liste à distance égale.
                float d = dx * dx + dz * dz;
                int at = idx.Count;
                while (at > 0 && d2[at - 1] > d) at--;
                idx.Insert(at, i);
                d2.Insert(at, d);
            }
            return idx;
        }

        /// <summary>Élément suivant ou précédent, avec retour en boucle. `current` = -1 : aucun choisi (avant le premier
        /// en avançant, après le dernier en reculant). Liste vide : -1.</summary>
        public static int Step(int current, int count, int delta)
        {
            if (count <= 0) return -1;
            if (current < 0 || current >= count) return delta >= 0 ? 0 : count - 1;
            return ((current + delta) % count + count) % count;
        }
    }
}
