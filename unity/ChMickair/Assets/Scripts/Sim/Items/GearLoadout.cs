using System;
using System.Collections.Generic;

// L'équipement du pilote choisi dans le menu et dans le sac (I) : ce qu'il POSSÈDE, ce qu'il porte.
//
// Catégories : Voile, Sellette, Veste, Casque, Gants (vol), Marche (pantalon, chaussures, veste de marche) et
// Accessoires (actifs dès qu'on les possède). Le matériel de marche des bâtons et crampons (Gear) n'est pas ici.
//
// Règles : on ne porte que ce qu'on possède (un coloris possédé, pas tous ceux du catalogue) ; changer de voile se fait
// à pied, voile rangée (sinon refusé). Sélectionner un article ne change rien : c'est Equip (« S'équiper ») qui le porte.
// Essayer (Outfit.Trial) calcule la tenue sans rien modifier : c'est ce que montre l'aperçu 3D.
namespace ChMickair.Sim
{
    /// <summary>Résultat d'un choix d'équipement.</summary>
    public enum EquipResult { Ok, NotOwned, WingNotPacked }

    /// <summary>Position de la masse en vol par rapport à la plage de PTV de la voile (poids total volant).</summary>
    public enum PtvState { InRange, Under, Over }

    /// <summary>Formes portées par le pilote : une par emplacement de vêtement (le rendu en construit la géométrie).</summary>
    public readonly struct OutfitStyles : IEquatable<OutfitStyles>
    {
        public readonly ClothingStyle Harness, Jacket, Helmet, Gloves, Pants, Shoes, Softshell;
        /// <summary>Couvre-chef (casquette, bonnet : à pied et au sol) et tour de cou (sous le casque). HeadNone / NeckNone : rien.</summary>
        public readonly ClothingStyle Headwear, Neck;

        public OutfitStyles(ClothingStyle harness, ClothingStyle jacket, ClothingStyle helmet, ClothingStyle gloves,
                            ClothingStyle pants, ClothingStyle shoes, ClothingStyle softshell,
                            ClothingStyle headwear = ClothingStyle.HeadNone, ClothingStyle neck = ClothingStyle.NeckNone)
        {
            Harness = harness; Jacket = jacket; Helmet = helmet; Gloves = gloves; Pants = pants; Shoes = shoes; Softshell = softshell;
            Headwear = headwear; Neck = neck;
        }

        /// <summary>Tenue de départ (le matériel de départ de la boutique).</summary>
        public static OutfitStyles Starter => new OutfitStyles(ClothingStyle.HarnessStd, ClothingStyle.JacketStd, ClothingStyle.HelmetBowl,
                                                              ClothingStyle.GlovesFine, ClothingStyle.PantsStd, ClothingStyle.ShoesHigh,
                                                              ClothingStyle.SoftNone);

        public bool Equals(OutfitStyles o) =>
            Harness == o.Harness && Jacket == o.Jacket && Helmet == o.Helmet && Gloves == o.Gloves
            && Pants == o.Pants && Shoes == o.Shoes && Softshell == o.Softshell && Headwear == o.Headwear && Neck == o.Neck;

        public override bool Equals(object obj) => obj is OutfitStyles o && Equals(o);

        public override int GetHashCode() => HashCode3(Harness, Jacket, Helmet, Gloves, Pants, Shoes, Softshell, Headwear, Neck);

        static int HashCode3(params ClothingStyle[] s)
        {
            int h = 17;
            foreach (var v in s) h = h * 31 + (int)v;
            return h;
        }

        public static bool operator ==(OutfitStyles a, OutfitStyles b) => a.Equals(b);
        public static bool operator !=(OutfitStyles a, OutfitStyles b) => !a.Equals(b);
    }

    /// <summary>Une tenue : l'article porté à chaque emplacement de vêtement (ou de voile). Calculée à partir de
    /// l'inventaire ; un essai (Trial) remplace un emplacement sans toucher à l'inventaire.</summary>
    public sealed class Outfit
    {
        /// <summary>Article par emplacement, indexé par (int)ShopSlot (Wing à Neck).</summary>
        readonly string[] _articles = new string[(int)ShopSlot.Accessory];

        /// <summary>Article porté à cet emplacement.</summary>
        public string Of(ShopSlot slot) => _articles[(int)slot];

        /// <summary>Formes à donner au pilote pour cette tenue.</summary>
        public OutfitStyles Styles => new OutfitStyles(
            ShopCatalog.StyleOf(Of(ShopSlot.Harness)), ShopCatalog.StyleOf(Of(ShopSlot.Jacket)), ShopCatalog.StyleOf(Of(ShopSlot.Helmet)),
            ShopCatalog.StyleOf(Of(ShopSlot.Gloves)), ShopCatalog.StyleOf(Of(ShopSlot.Pants)), ShopCatalog.StyleOf(Of(ShopSlot.Shoes)),
            ShopCatalog.StyleOf(Of(ShopSlot.Softshell)), ShopCatalog.StyleOf(Of(ShopSlot.Headwear)), ShopCatalog.StyleOf(Of(ShopSlot.Neck)));

        /// <summary>La tenue réellement portée (inventaire).</summary>
        public static Outfit Worn(Inventory inv)
        {
            var o = new Outfit();
            foreach (var slot in ShopCatalog.WornSlots)
                o._articles[(int)slot] = inv != null ? inv.Worn(slot) : ShopCatalog.DefaultOf(slot);
            return o;
        }

        /// <summary>La tenue si l'article était porté (essai). Un article inconnu ou sans emplacement : la tenue portée.
        /// N'altère ni l'inventaire ni l'équipement.</summary>
        public static Outfit Trial(Inventory inv, string article)
        {
            var o = Worn(inv);
            if (ShopCatalog.Exists(article))
            {
                var slot = ShopCatalog.SlotOf(article);
                if (slot != ShopSlot.Accessory) o._articles[(int)slot] = article;
            }
            return o;
        }
    }

    /// <summary>Taille de voile conseillée au pilote : la taille dont la plage de PTV contient sa masse équipée (ou la plus
    /// proche de la plage quand aucune ne convient). Inside : la masse tombe dans la plage de cette taille.</summary>
    public readonly struct SizeFit
    {
        /// <summary>Taille (« S », « M », « L »).</summary>
        public readonly string Size;
        /// <summary>Masse en vol (kg) avec cette taille : pilote, matériel, accessoires et la voile de cette taille.</summary>
        public readonly float TotalKg;
        /// <summary>Vrai si la masse est dans la plage de PTV de cette taille.</summary>
        public readonly bool Inside;

        public SizeFit(string size, float totalKg, bool inside) { Size = size; TotalKg = totalKg; Inside = inside; }
    }

    /// <summary>Choix de la taille d'un modèle pour le pilote (PTV) : fonctions pures, testées dans sim-tests.</summary>
    public static class WingFit
    {
        /// <summary>Taille conseillée d'un modèle de voile pour un pilote de pilotKg (matériel porté compris). Une taille dont la
        /// plage contient la masse l'emporte, et parmi elles celle dont le milieu de plage est le plus proche ; sinon la taille
        /// la plus proche de sa plage.</summary>
        public static SizeFit Advise(Inventory inv, string modelKey, float pilotKg = GearLoadout.DefaultPilotKg)
        {
            var model = WingRange.Find(modelKey) ?? WingRange.Models[0];
            SizeFit best = default;
            float bestScore = float.MaxValue;
            foreach (var size in WingRange.Sizes)
            {
                var spec = model.Spec(size);
                string article = ShopCatalog.WingId(model.Key, size, "origine");
                float total = GearLoadout.FlightMass(inv, pilotKg, article);
                var state = GearLoadout.PtvCheck(total, spec);
                bool inside = state == PtvState.InRange;
                float score = inside ? Math.Abs(total - spec.PtvMid())
                    : 1000f + (state == PtvState.Under ? spec.PtvMin - total : total - spec.PtvMax);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = new SizeFit(size, total, inside);
                }
            }
            return best;
        }

        /// <summary>Taille à prendre pour corriger l'article de voile (même modèle) quand sa masse sort de la plage : la taille
        /// conseillée si elle est dans la plage et différente de celle de l'article ; sinon null.</summary>
        public static string FixSize(Inventory inv, string article, float pilotKg = GearLoadout.DefaultPilotKg)
        {
            if (!ShopCatalog.Exists(article)) return null;
            var a = ShopCatalog.Get(article);
            if (a.Model == null) return null;
            var fit = Advise(inv, a.Model.Key, pilotKg);
            return fit.Inside && fit.Size != a.WingSize ? fit.Size : null;
        }
    }

    public static class GearLoadout
    {
        /// <summary>Articles possédés d'un emplacement, dans l'ordre du catalogue (le matériel de départ compris).
        /// Pour un vêtement : seulement les coloris possédés.</summary>
        public static List<string> OwnedOf(Inventory inv, ShopSlot slot)
        {
            var list = new List<string>();
            foreach (var a in ShopCatalog.Of(slot))
                if (inv.Owns(a.Id)) list.Add(a.Id);
            return list;
        }

        /// <summary>Équipe un article possédé (« S'équiper ») : seul moyen de changer la tenue. Une voile ne change qu'à pied,
        /// voile rangée (canChangeWing).</summary>
        public static EquipResult Equip(Inventory inv, string article, bool canChangeWing)
        {
            if (!ShopCatalog.Exists(article) || !inv.Owns(article)) return EquipResult.NotOwned;
            if (ShopCatalog.SlotOf(article) == ShopSlot.Wing && !canChangeWing) return EquipResult.WingNotPacked;
            inv.Equip(article);
            return EquipResult.Ok;
        }

        /// <summary>Vrai si l'accessoire est emporté (possédé) : même règle que OwnedAccessories, sans allouer de liste
        /// (appelé à chaque image par l'interface).</summary>
        public static bool Carries(Inventory inv, string accessory) => inv != null && inv.HasAccessory(accessory);

        /// <summary>GPS emporté : sans lui, pas d'écran GPS en vol (carte mobile, repère, finesse requise).</summary>
        public static bool HasGps(Inventory inv) => Carries(inv, "acc_gps");

        /// <summary>Radio emportée : sans elle, pas de messages radio en vol.</summary>
        public static bool HasRadio(Inventory inv) => Carries(inv, "acc_radio");

        /// <summary>Boussole emportée (v28) : le cap s'affiche à pied, même sans GPS (le GPS garde ses fonctions).</summary>
        public static bool HasCompass(Inventory inv) => Carries(inv, "acc_boussole");

        /// <summary>Accélération de la marche avec le sac léger hike &amp; fly (v28) : multiplie la vitesse de marche (pas la course
        /// de vélo). Appliquée par Inventory.ApplyToWalker.</summary>
        public const float LightPackSpeedMult = 1.06f;

        /// <summary>Vario de base (v19) : toujours là, fourni dès le départ (bips et chiffre de vario, réponse courte).
        /// Le vario de poignet acheté le remplace par un meilleur (HasWristVario).</summary>
        public static bool HasVario(Inventory inv) => true;

        /// <summary>Vario de poignet emporté : chiffre moyenné sur 20 s (VarioAverage) et réglages des sons (seuil de chute,
        /// volume) ; sans lui, le vario de base répond vite et ses sons sont ceux d'origine.</summary>
        public static bool HasWristVario(Inventory inv) => Carries(inv, "acc_vario");

        /// <summary>Collection (v21) : voiles et vêtements possédés sur le total du catalogue, articles gratuits compris. Un seul
        /// compte pour la boutique et pour l'Équipement (même nombre partout).</summary>
        public static void CollectionCount(Inventory inv, out int owned, out int total)
        {
            owned = 0;
            total = 0;
            foreach (var a in ShopCatalog.All)
            {
                if (!(a.IsWing || ShopCatalog.IsClothing(a))) continue;
                total++;
                if (inv != null && inv.Owns(a.Id)) owned++;
            }
        }

        /// <summary>Secours emporté (sellette) : vrai si l'article porté à l'emplacement secours est un vrai parachute.</summary>
        public static bool HasRescue(Inventory inv)
            => inv != null && ShopCatalog.Get(inv.Worn(ShopSlot.Rescue)).Effect == ArticleEffect.Rescue;

        /// <summary>Pilote nu par défaut (kg), avant sellette et équipement.</summary>
        public const float DefaultPilotKg = 75f;

        /// <summary>Masse totale en vol (kg), voile comprise : pilote nu + articles portés (voile, sellette, vêtements de vol
        /// et de marche) + accessoires emportés. Ne comptent pas : le matériel du sac, le matériel de marche et les objets de
        /// collection (rangés à la maison). wingArticle : voile comptée à la place de la voile portée (aperçu d'achat) ;
        /// null : la voile portée.</summary>
        public static float FlightMass(Inventory inv, float pilotKg = DefaultPilotKg, string wingArticle = null)
        {
            float kg = pilotKg;
            foreach (var slot in ShopCatalog.WornSlots)
                kg += ShopCatalog.WeightOf(slot == ShopSlot.Wing && wingArticle != null ? wingArticle : inv.Worn(slot));
            foreach (var a in ShopCatalog.All)
                if (a.IsAccessory && inv.Owns(a.Id)) kg += a.WeightKg;
            return kg;
        }

        /// <summary>Masse à confier au simulateur (Paraglider.PilotMass) : la masse en vol SANS la voile, car le simulateur
        /// ajoute le poids de la voile (WingSpec.CanopyMass) lui-même.</summary>
        public static float SimPilotMass(Inventory inv, float pilotKg = DefaultPilotKg)
            => FlightMass(inv, pilotKg) - ShopCatalog.WeightOf(inv.Worn(ShopSlot.Wing));

        /// <summary>Masse totale dans la plage de PTV de la voile ? Sous la plage : voile sous-chargée ; au-dessus : surchargée.</summary>
        public static PtvState PtvCheck(float totalKg, WingSpec spec)
        {
            if (totalKg < spec.PtvMin) return PtvState.Under;
            if (totalKg > spec.PtvMax) return PtvState.Over;
            return PtvState.InRange;
        }

        /// <summary>Lunettes de soleil emportées : sans elles, le soleil éblouit quand on le regarde.</summary>
        public static bool HasSunglasses(Inventory inv) => Carries(inv, "acc_glasses");

        /// <summary>Accessoires possédés (ids), dans l'ordre du catalogue.</summary>
        public static List<string> OwnedAccessories(Inventory inv)
        {
            var list = new List<string>();
            foreach (var a in ShopCatalog.All)
                if (a.IsAccessory && inv.Owns(a.Id)) list.Add(a.Id);
            return list;
        }
    }
}
