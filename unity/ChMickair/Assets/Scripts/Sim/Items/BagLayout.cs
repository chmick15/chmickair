using System.Collections.Generic;

// Sac « par cases » (v29, fenêtre Sac et carnet) : logique pure, sans Unity. Quels objets sont dans le sac (utilitaires
// et matériel de marche possédés, dans l'ordre du catalogue), leur icône, leur quantité et leur poids total ; la vitrine
// des souvenirs (trouvés, ou « ? ? ? ») ; la jauge de charge. L'affichage (Game/HikeFly/HikeFlyBag) ne fait que dessiner.
namespace ChMickair.Sim
{
    /// <summary>Icône d'une case du sac ou d'une vignette d'équipement (dessinée en code côté Unity, BagIcons).</summary>
    public enum BagIcon
    {
        Generic,
        Water, Food, Cord, Battery, Poles, Crampons, Pass, Map, Parcel, Keepsake,
        Compass, Lamp, Whistle, Pack, Glasses, Anemometer, Vario, Radio, Gps,
    }

    /// <summary>Une case du sac : objet, quantité, poids unitaire, icône, usage et revente.</summary>
    public sealed class BagEntry
    {
        public string Id;
        public int Count;
        public BagIcon Icon;
        public float UnitKg;
        /// <summary>Poids de toutes les unités de la case (kg).</summary>
        public float TotalKg => UnitKg * Count;
        /// <summary>Rend de l'énergie à l'usage (eau, barre).</summary>
        public bool Consumable;
        /// <summary>Prix de revente (pièces) ; 0 = non rachetable.</summary>
        public int Sell;
    }

    /// <summary>Une vignette de la vitrine « Collection » : l'objet, trouvé ou non (grisé sinon).</summary>
    public sealed class CollectionTile
    {
        public string Id;
        public bool Found;
        public BagIcon Icon;
    }

    public static class BagLayout
    {
        /// <summary>Cases par rangée dans la grille du sac.</summary>
        public const int Columns = 4;
        /// <summary>Vignettes par rangée dans la vitrine des souvenirs.</summary>
        public const int CollectionColumns = 7;

        /// <summary>Objets portés dans le sac : utilitaires en quantité, matériel de marche possédé (une case chacun), dans
        /// l'ordre du catalogue (utilitaires d'abord). Les souvenirs ne sont pas ici (vitrine, CollectionTiles).</summary>
        public static List<BagEntry> Carried(Inventory inv)
        {
            var list = new List<BagEntry>();
            if (inv == null) return list;
            foreach (var id in ItemCatalog.IdsOf(ItemKind.Utility))
            {
                int n = inv.Count(id);
                if (n > 0) list.Add(Entry(id, n));
            }
            foreach (var id in ItemCatalog.IdsOf(ItemKind.Gear))
                if (inv.HasGear(id)) list.Add(Entry(id, 1));
            return list;
        }

        /// <summary>Vitrine des souvenirs (ordre du catalogue) : trouvé = possédé ; un objet non trouvé s'affiche « ? ? ? ».</summary>
        public static List<CollectionTile> Collection(Inventory inv)
        {
            var list = new List<CollectionTile>();
            foreach (var id in ItemCatalog.IdsOf(ItemKind.Collection))
                list.Add(new CollectionTile { Id = id, Found = inv != null && inv.Count(id) > 0, Icon = IconOf(id) });
            return list;
        }

        /// <summary>Icône d'un objet du sac ou d'un accessoire (Generic si inconnu ; un souvenir : Keepsake).</summary>
        public static BagIcon IconOf(string id)
        {
            switch (id)
            {
                case "water": return BagIcon.Water;
                case "bar": return BagIcon.Food;
                case "cord": return BagIcon.Cord;
                case "battery": return BagIcon.Battery;
                case "poles": return BagIcon.Poles;
                case "crampons": return BagIcon.Crampons;
                case "cable_pass": return BagIcon.Pass;
                case "thermal_map": return BagIcon.Map;
                case "letter": return BagIcon.Map;
                case "parcel": return BagIcon.Parcel;
                case "basket": return BagIcon.Parcel;
                case "acc_boussole": return BagIcon.Compass;
                case "acc_lampe": return BagIcon.Lamp;
                case "acc_sifflet": return BagIcon.Whistle;
                case "acc_sac": return BagIcon.Pack;
                case "acc_glasses": return BagIcon.Glasses;
                case "acc_flask": return BagIcon.Water;
                case "acc_anemo": return BagIcon.Anemometer;
                case "acc_vario": return BagIcon.Vario;
                case "acc_radio": return BagIcon.Radio;
                case "acc_gps": return BagIcon.Gps;
            }
            if (ItemCatalog.Exists(id) && ItemCatalog.Kind(id) == ItemKind.Collection) return BagIcon.Keepsake;
            return BagIcon.Generic;
        }

        /// <summary>Taux de remplissage de la jauge (0 à 1) : charge portée sur la charge maximale. Sans limite (capKg ≤ 0) : 0.</summary>
        public static float Fill(float packKg, float capKg)
        {
            if (capKg <= 0f) return 0f;
            float f = packKg / capKg;
            return f < 0f ? 0f : f > 1f ? 1f : f;
        }

        /// <summary>Charge au-dessus de la limite (mode sac limité) : la jauge passe en alerte.</summary>
        public static bool Over(float packKg, float capKg) => capKg > 0f && packKg > capKg + 0.001f;

        static BagEntry Entry(string id, int n)
        {
            var d = ItemCatalog.Get(id);
            return new BagEntry
            {
                Id = id,
                Count = n,
                Icon = IconOf(id),
                UnitKg = d.Weight,
                Consumable = d.Energy.HasValue,
                Sell = d.Sell,
            };
        }
    }
}
