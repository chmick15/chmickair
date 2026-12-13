using System.Collections.Generic;
using System.Numerics;

// Tous les objets du jeu. Trois familles (cahier des charges B.3) :
//   Utility    — utilitaires, ils RÉAPPARAISSENT (gourde, barre, cordelette, batterie)
//   Collection — souvenirs UNIQUES, trouvés une seule fois
//   Coin       — pièces, pour débloquer du contenu (boutique, téléphérique…)
// + Gear : matériel de marche (bâtons, crampons, passe du téléphérique, carte du berger). Le matériel de vol et
// de marche vendu à la boutique (sellettes, vêtements, accessoires) est un ARTICLE (ShopCatalog), pas un objet.
// Valeur de revente : Sell (pièces) ; 0 = on ne le rachète pas (objet de quête, insigne gagné).
namespace ChMickair.Sim
{
    public enum ItemKind { Utility, Collection, Coin, Gear }

    /// <summary>Fiche d'un objet : famille, poids (kg), couleur (RVBA 0..1) + effet.</summary>
    public sealed class ItemDef
    {
        public string Id;
        public ItemKind Kind;
        public float Weight;
        public Vector4 Color;
        /// <summary>Énergie rendue à l'usage (consommables), null sinon.</summary>
        public float? Energy;
        /// <summary>Prix en pièces (boutique), null si non vendu.</summary>
        public int? Price;
        /// <summary>Prix de revente au magasin (pièces) ; 0 = non rachetable.</summary>
        public int Sell;

        public ItemDef(string id, ItemKind kind, float weight, float r, float g, float b, float? energy = null, int? price = null, int sell = 0)
        {
            Id = id; Kind = kind; Weight = weight; Color = new Vector4(r, g, b, 1f); Energy = energy; Price = price; Sell = sell;
        }
    }

    public static class ItemCatalog
    {
        /// <summary>Poids porté au départ (voile 4,2 + sellette 3,5 + veste 0,4 + casque 0,6 + gants 0,1 + pantalon 0,7 +
        /// chaussures 1,0 kg = 10,5 kg). Égal à la somme des articles de départ (ShopCatalog) : le sac part de là.</summary>
        public const float BasePackKg = 10.5f;

        /// <summary>Tous les objets, dans l'ordre de l'original.</summary>
        public static readonly ItemDef[] All =
        {
            // --- Utilitaires (réapparaissent ~15 min après avoir été pris) ---
            new ItemDef("water", ItemKind.Utility, 0.8f, 0.3f, 0.6f, 1.0f, energy: 0.4f, sell: 1),
            new ItemDef("bar", ItemKind.Utility, 0.1f, 0.85f, 0.6f, 0.25f, energy: 0.2f, sell: 1),
            new ItemDef("cord", ItemKind.Utility, 0.1f, 0.9f, 0.85f, 0.2f, sell: 1),
            new ItemDef("battery", ItemKind.Utility, 0.2f, 0.3f, 0.9f, 0.4f, sell: 2),
            // Colis (v26, Mathilde, dite Matylde depuis v29 → Ramón) : objet de quête, rendu au destinataire ; pas rachetable.
            new ItemDef("parcel", ItemKind.Utility, 0.4f, 0.72f, 0.5f, 0.28f, sell: 0),
            // v28 : panier de Nieves (livraison à pied), lettre d'Odile (chaîne), non rachetables.
            new ItemDef("basket", ItemKind.Utility, 0.5f, 0.8f, 0.55f, 0.3f, sell: 0),
            new ItemDef("letter", ItemKind.Utility, 0.02f, 0.95f, 0.95f, 0.9f, sell: 0),
            // --- Collection (uniques) : prix de revente propre ; 0 pour les objets de quête et l'insigne.
            // Poids nul : les souvenirs sont rangés à la maison, ils ne pèsent rien dans le sac (vitrine « Collection ») ---
            new ItemDef("edelweiss", ItemKind.Collection, 0.0f, 1f, 1f, 1f, sell: 6),
            new ItemDef("eagle_feather", ItemKind.Collection, 0.0f, 0.5f, 0.35f, 0.2f, sell: 5),
            new ItemDef("quartz", ItemKind.Collection, 0.0f, 0.85f, 0.9f, 1.0f, sell: 6),
            new ItemDef("old_carabiner", ItemKind.Collection, 0.0f, 0.6f, 0.6f, 0.65f, sell: 4),
            new ItemDef("postcard", ItemKind.Collection, 0.0f, 0.95f, 0.85f, 0.7f, sell: 3),
            new ItemDef("heart_stone", ItemKind.Collection, 0.0f, 0.7f, 0.65f, 0.6f, sell: 5),
            new ItemDef("summit_badge", ItemKind.Collection, 0.0f, 1.0f, 0.8f, 0.2f, sell: 0),
            new ItemDef("old_vario", ItemKind.Collection, 0.0f, 0.2f, 0.2f, 0.25f, sell: 8),
            new ItemDef("ammonite", ItemKind.Collection, 0.0f, 0.75f, 0.7f, 0.55f, sell: 6),
            new ItemDef("wind_ribbon", ItemKind.Collection, 0.0f, 1.0f, 0.4f, 0.3f, sell: 3),
            new ItemDef("photo_1950", ItemKind.Collection, 0.0f, 0.8f, 0.8f, 0.75f, sell: 7),
            new ItemDef("bell", ItemKind.Collection, 0.0f, 0.85f, 0.7f, 0.3f, sell: 0),
            // Gant jaune perdu au couloir du Speedfly (v26, Gaspard) : objet de quête, rendu au propriétaire.
            new ItemDef("lost_glove", ItemKind.Collection, 0.0f, 1.0f, 0.85f, 0.1f, sell: 0),
            new ItemDef("lost_ring", ItemKind.Collection, 0.0f, 0.9f, 0.8f, 0.35f, sell: 0),   // v28 : la bague d'Odile
            // --- Pièces ---
            new ItemDef("coin", ItemKind.Coin, 0.0f, 1.0f, 0.82f, 0.15f),
            // Pièce spéciale (v25) : limitée dans le temps, 10 à 25 pièces ; vert citron (rendu et carte).
            new ItemDef("coin_special", ItemKind.Coin, 0.0f, 0.65f, 1.0f, 0.2f),
            // --- Matériel de marche (Lucie, quêtes) ---
            new ItemDef("poles", ItemKind.Gear, 0.3f, 0.3f, 0.3f, 0.3f, price: 8, sell: 4),
            new ItemDef("crampons", ItemKind.Gear, 0.5f, 0.7f, 0.7f, 0.75f, price: 12, sell: 6),
            new ItemDef("cable_pass", ItemKind.Gear, 0.0f, 0.9f, 0.2f, 0.2f, price: 10, sell: 5),
            new ItemDef("thermal_map", ItemKind.Gear, 0.0f, 0.9f, 0.5f, 0.1f),
        };

        static readonly Dictionary<string, ItemDef> Index = BuildIndex();

        static Dictionary<string, ItemDef> BuildIndex()
        {
            var d = new Dictionary<string, ItemDef>();
            foreach (var it in All) d[it.Id] = it;
            return d;
        }

        /// <summary>Fiche d'un objet (KeyNotFoundException si inconnu, comme l'original).</summary>
        public static ItemDef Get(string id) => Index[id];
        public static bool Exists(string id) => Index.ContainsKey(id);
        public static ItemKind Kind(string id) => Index[id].Kind;
        public static float Weight(string id) => Index[id].Weight;
        public static Vector4 Color(string id) => Index[id].Color;
        public static string NameKey(string id) => "ITEM_" + id.ToUpperInvariant();
        public static string DescKey(string id) => "ITEM_" + id.ToUpperInvariant() + "_DESC";

        public static List<string> IdsOf(ItemKind k)
        {
            var o = new List<string>();
            foreach (var it in All) if (it.Kind == k) o.Add(it.Id);
            return o;
        }

        /// <summary>Objet consommable (il rend de l'énergie à l'usage : eau, barre).</summary>
        public static bool IsConsumable(string id) => Index.TryGetValue(id, out var d) && d.Energy.HasValue;
    }
}
