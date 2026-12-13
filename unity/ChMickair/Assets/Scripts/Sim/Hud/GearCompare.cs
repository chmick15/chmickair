using System;
using System.Collections.Generic;

// Sac (lot V33-LISIBILITE, demande du client : « voir ce que j'ai, visualiser la voile et le matériel pour choisir ») :
// catégories du sac, état d'un objet (équipé, dans le sac, à la maison) et comparaison d'un article avec celui qui est
// porté (flèches ↑ ↓ sur finesse, vitesses, poids, protection, niveau). Logique pure, testée hors Unity (GearCompareTests).
namespace ChMickair.Sim.Hud
{
    /// <summary>Catégories du sac, dans l'ordre des onglets.</summary>
    public enum BagCategory { Wing, Harness, Rescue, Helmet, Clothing, Accessory, Consumable, Collection }

    /// <summary>Sens d'un écart : pareil, mieux, moins bien, ou différent sans jugement (niveau, classe EN).</summary>
    public enum CompareTrend { Same, Better, Worse, Neutral }

    /// <summary>Une ligne de comparaison : caractéristique, valeur portée, valeur de l'article, sens.</summary>
    public sealed class CompareRow
    {
        public string LabelKey;
        public float Current, Candidate;
        public int Digits;
        /// <summary>Unité ajoutée au nombre (« kg », « % ») ; vide : aucune. Les vitesses sont en km/h (converties à l'affichage).</summary>
        public string Unit = "";
        public bool IsSpeed;
        /// <summary>Texte à la place du nombre (classe EN, niveau) ; null : le nombre.</summary>
        public string CurrentText, CandidateText;
        public CompareTrend Trend;
        /// <summary>Flèche : +1 la valeur monte, −1 elle baisse, 0 égale.</summary>
        public int Direction;
    }

    public static class GearCompare
    {
        /// <summary>Ordre des onglets du sac.</summary>
        public static readonly BagCategory[] Order =
        {
            BagCategory.Wing, BagCategory.Harness, BagCategory.Rescue, BagCategory.Helmet, BagCategory.Clothing,
            BagCategory.Accessory, BagCategory.Consumable, BagCategory.Collection,
        };

        /// <summary>Clé strings.csv du nom d'une catégorie (V33L_BAG_CAT_*).</summary>
        public static string CategoryKey(BagCategory c) => "V33L_BAG_CAT_" + c.ToString().ToUpperInvariant();

        /// <summary>Catégorie d'un article de la boutique (voile, sellette, secours, casque, vêtements, accessoire).</summary>
        public static BagCategory CategoryOf(ShopSlot slot)
        {
            switch (slot)
            {
                case ShopSlot.Wing: return BagCategory.Wing;
                case ShopSlot.Harness: return BagCategory.Harness;
                case ShopSlot.Rescue: return BagCategory.Rescue;
                case ShopSlot.Helmet: return BagCategory.Helmet;
                case ShopSlot.Accessory: return BagCategory.Accessory;
                default: return BagCategory.Clothing;   // veste, gants, pantalon, chaussures, veste de marche
            }
        }

        /// <summary>Catégorie d'un objet du sac (catalogue d'objets) : collection ou consommable.</summary>
        public static BagCategory CategoryOf(ItemKind kind) => kind == ItemKind.Collection ? BagCategory.Collection : BagCategory.Consumable;

        /// <summary>État d'un article possédé : porté (« équipé ») ou dans le sac (« possédé »).</summary>
        public static ItemStatus StatusOfArticle(Inventory inv, string article)
        {
            if (!ShopCatalog.Exists(article)) return ItemStatus.Owned;
            var slot = ShopCatalog.SlotOf(article);
            if (slot == ShopSlot.Accessory) return inv.Owns(article) ? ItemStatus.Equipped : ItemStatus.Locked;   // actif dès qu'on le possède
            return inv.Worn(slot) == article ? ItemStatus.Equipped : ItemStatus.Owned;
        }

        /// <summary>Articles possédés d'une catégorie (porté d'abord, puis l'ordre du catalogue).</summary>
        public static List<string> OwnedArticles(Inventory inv, BagCategory cat)
        {
            var worn = new List<string>();
            var rest = new List<string>();
            foreach (var id in inv.Articles)
            {
                if (!ShopCatalog.Exists(id) || CategoryOf(ShopCatalog.SlotOf(id)) != cat) continue;
                if (StatusOfArticle(inv, id) == ItemStatus.Equipped) worn.Add(id); else rest.Add(id);
            }
            // Équipement de départ porté sans être « acheté » (voile, sellette, vêtements de départ).
            foreach (var slot in ShopCatalog.WornSlots)
            {
                string w = inv.Worn(slot);
                if (w == null || !ShopCatalog.Exists(w) || CategoryOf(slot) != cat || worn.Contains(w) || rest.Contains(w)) continue;
                if (ShopCatalog.Get(w).ColourKey == "aucun") continue;   // « pas de veste de marche » n'est pas un objet
                worn.Add(w);
            }
            worn.AddRange(rest);
            return worn;
        }

        /// <summary>Sens d'un écart : au-delà de `eps`, mieux ou moins bien selon que la hausse est souhaitée.</summary>
        public static CompareTrend Trend(float current, float candidate, bool higherIsBetter, float eps = 0.001f)
        {
            if (Math.Abs(candidate - current) <= eps) return CompareTrend.Same;
            bool up = candidate > current;
            return up == higherIsBetter ? CompareTrend.Better : CompareTrend.Worse;
        }

        static CompareRow Num(string key, float cur, float cand, bool higherIsBetter, int digits, string unit = "", bool speed = false, float eps = 0.001f)
            => new CompareRow
            {
                LabelKey = key, Current = cur, Candidate = cand, Digits = digits, Unit = unit, IsSpeed = speed,
                Trend = Trend(cur, cand, higherIsBetter, eps), Direction = Math.Abs(cand - cur) <= eps ? 0 : cand > cur ? 1 : -1,
            };

        static CompareRow Level(string key, int cur, int cand, string curText, string candText)
            => new CompareRow
            {
                LabelKey = key, Current = cur, Candidate = cand, CurrentText = curText, CandidateText = candText,
                Trend = cur == cand ? CompareTrend.Same : CompareTrend.Neutral, Direction = Math.Sign(cand - cur),
            };

        /// <summary>Comparaison d'un article avec celui porté au même emplacement : voile (finesse, vitesses, taux de chute,
        /// poids, classe EN), sellette (poids, traînée, protection, niveau), autres (poids, niveau). `current` null ou égal :
        /// liste vide (rien à comparer).</summary>
        public static List<CompareRow> Rows(string current, string candidate)
        {
            var rows = new List<CompareRow>();
            if (current == null || candidate == null || current == candidate || !ShopCatalog.Exists(current) || !ShopCatalog.Exists(candidate))
                return rows;
            var a = ShopCatalog.Get(current);
            var b = ShopCatalog.Get(candidate);
            if (a.IsWing && b.IsWing)
            {
                var sa = ShopCatalog.WingSpecOf(current);
                var sb = ShopCatalog.WingSpecOf(candidate);
                rows.Add(Num("SHOP_STAT_GLIDE", sa.TargetGlide, sb.TargetGlide, true, 1, "", false, 0.05f));
                rows.Add(Num("SHOP_STAT_TRIM", sa.TargetTrimKmh, sb.TargetTrimKmh, true, 0, "", true, 0.5f));
                rows.Add(Num("SHOP_STAT_TOP", sa.TargetTopKmh, sb.TargetTopKmh, true, 0, "", true, 0.5f));
                rows.Add(Num("SHOP_STAT_SINK", sa.TargetMinSink, sb.TargetMinSink, false, 2, " m/s", false, 0.005f));
                rows.Add(Num("V33L_CMP_WEIGHT", sa.CanopyMass, sb.CanopyMass, false, 1, " kg", false, 0.05f));
                rows.Add(Level("SHOP_STAT_CERT", CertRank(sa.Certification), CertRank(sb.Certification), sa.Certification, sb.Certification));
                return rows;
            }
            rows.Add(Num("V33L_CMP_WEIGHT", a.WeightKg, b.WeightKg, false, 1, " kg", false, 0.05f));
            if (a.Slot == ShopSlot.Harness && b.Slot == ShopSlot.Harness)
            {
                var ha = HarnessSpec.ForModel(a.ModelKey);
                var hb = HarnessSpec.ForModel(b.ModelKey);
                rows.Add(Num("V33L_CMP_DRAG", ha.DragPct, hb.DragPct, false, 0, " %", false, 0.5f));
                rows.Add(Num("V33L_CMP_PROTECTION", ha.ProtectionPct, hb.ProtectionPct, true, 0, " %", false, 0.5f));
            }
            int la = (int)GearLevels.LevelOf(a), lb = (int)GearLevels.LevelOf(b);
            rows.Add(Level("V33L_CMP_LEVEL", la, lb, null, null));
            return rows;
        }

        /// <summary>Rang d'une classe EN (A 1 … D 4, CCC 5) : pour le sens de la flèche.</summary>
        public static int CertRank(string cert)
        {
            if (string.IsNullOrEmpty(cert)) return 0;
            if (cert.Contains("CCC")) return 5;
            char c = char.ToUpperInvariant(cert[cert.Length - 1]);
            return c >= 'A' && c <= 'D' ? c - 'A' + 1 : 0;
        }
    }
}
