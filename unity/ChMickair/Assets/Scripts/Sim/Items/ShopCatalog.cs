using System;
using System.Collections.Generic;
using System.Numerics;

// La boutique de vol libre (Saint-Aile et les Falaises) : voiles, sellettes, vêtements (vol et marche), accessoires.
//
// Achat et possession : on achète un ARTICLE, une fois. Un article est un EXEMPLAIRE :
//   - voile : modèle × taille × coloris (WingRange) ; sa couleur est celle de l'achat, elle ne change plus ;
//   - vêtement : modèle × coloris (ClothingRange) ;
//   - accessoire : un seul exemplaire (anémomètre, vario, radio, GPS, lunettes, gourde, boussole, sac léger, lampe, sifflet).
// PRIX PAR MODÈLE (v17) : le premier exemplaire d'un modèle coûte le prix du modèle, tailles et coloris compris. Ensuite
// (PriceWith) : une 2ᵉ taille coûte SizeExchangeShare du prix, un coloris de plus ColourExtraShare (au moins
// ColourFloorPrice). Le prix de la liste (ShopArticle.Price) est celui du premier exemplaire ; le prix réel dépend de ce
// qu'on possède (Inventory.PriceOf).
// Équiper = un article par emplacement (voile, sellette, veste, casque, gants, pantalon, chaussures, veste de marche).
// Les ACCESSOIRES ne s'équipent pas : ils sont actifs dès qu'on les possède. Le matériel de départ est possédé et équipé.
//
// Poids (kg) = poids porté, article par article (une voile : sa masse de fiche). Prix de revente : moitié du prix
// d'achat (Inventory.Sell). Les voiles renvoient à WingRange.SpecOf (la simulation utilise la WingSpec de la voile
// équipée). Les couleurs sont des RVB (0..1) ; le rendu les convertit (GearLook).
namespace ChMickair.Sim
{
    /// <summary>Emplacements. Accessory : pas d'emplacement unique (plusieurs accessoires à la fois).</summary>
    public enum ShopSlot { Wing, Harness, Jacket, Helmet, Gloves, Pants, Shoes, Softshell, Rescue, Headwear, Neck, Accessory }

    /// <summary>Effet de jeu d'un article (en plus de son poids).</summary>
    public enum ArticleEffect { None, Cocoon, Hiking, Flask, Anemometer, Vario, Sunglasses, Radio, Gps, Rescue, Compass, LightPack }

    /// <summary>Fiche d'un article : emplacement, prix (pièces), poids (kg), effet et, pour une voile, son modèle, sa taille
    /// et son coloris (WingRange) ; pour un vêtement, son modèle et son coloris (ClothingRange).</summary>
    public sealed class ShopArticle
    {
        public string Id;
        public ShopSlot Slot;
        /// <summary>Prix de la liste (pièces) : celui d'un exemplaire seul, premier du modèle (PriceWith : le prix réel
        /// dépend de ce qu'on possède).</summary>
        public int Price;
        public float WeightKg;
        /// <summary>Modèle de voile (WingRange) ; null pour le reste.</summary>
        public WingModel Model;
        /// <summary>Taille de la voile (« S », « M », « L ») ; vide pour le reste.</summary>
        public string WingSize = "";
        /// <summary>Coloris de la voile (WingRange) ; null pour le reste.</summary>
        public WingColour Colour;
        /// <summary>Modèle de vêtement (ClothingRange) ; null pour une voile ou un accessoire.</summary>
        public ClothingModel Garment;
        /// <summary>Clé du coloris d'un vêtement (« bleu », « noir »…) ; vide pour le reste.</summary>
        public string ColourKey = "";
        /// <summary>Clé du modèle de voile (WingRange.Find) ; vide pour le reste.</summary>
        public string WingKey => Model != null ? Model.Key : "";
        /// <summary>Clé du modèle, voile ou vêtement (vide pour un accessoire).</summary>
        public string ModelKey => Model != null ? Model.Key : Garment != null ? Garment.Key : "";
        /// <summary>Facilité affichée sur la fiche (1 très exigeante … 5 très facile) ; voiles seulement.</summary>
        public int Ease;
        /// <summary>Plage de vent de la voile (km/h, vent moyen) : au-dessous, « trop faible » ; au-dessus, « trop fort ».</summary>
        public float WindMinKmh, WindMaxKmh;
        public ArticleEffect Effect;
        /// <summary>Coloris (RVB 0..1), un seul : la couleur de l'exemplaire (ou de l'accessoire).</summary>
        public Vector3[] Colors;

        /// <summary>Nom : celui du modèle (voile ou vêtement) ; la taille et le coloris s'ajoutent à l'affichage (GearLook.ArticleName).</summary>
        public string NameKey => Model != null ? Model.NameKey : Garment != null ? Garment.NameKey : "SHOP_" + Id.ToUpperInvariant();
        public string DescKey => Model != null ? Model.DescKey : Garment != null ? Garment.DescKey : "SHOP_" + Id.ToUpperInvariant() + "_DESC";
        /// <summary>Clé de texte du coloris d'une voile (« SHOP_WCOL_… ») ou d'un vêtement (« SHOP_CCOL_… ») ; vide sinon.</summary>
        public string ColourNameKey => Colour != null ? "SHOP_WCOL_" + Colour.Key.ToUpperInvariant()
            : Garment != null ? "SHOP_CCOL_" + ColourKey.ToUpperInvariant() : "";
        public bool IsWing => Slot == ShopSlot.Wing;
        /// <summary>Coloris de code secret (v26) : pas à vendre, débloqué par un code (SecretCodes).</summary>
        public bool Secret => Colour != null && Colour.Secret;
        public bool IsAccessory => Slot == ShopSlot.Accessory;
        /// <summary>Forme portée par le pilote (vêtements) : la forme du modèle.</summary>
        public ClothingStyle Style => Garment != null ? Garment.Style : ClothingRange.DefaultStyle(Slot);
        /// <summary>Prix de revente (moitié du prix d'achat).</summary>
        public int SellPrice => Price / 2;
    }

    public static class ShopCatalog
    {
        /// <summary>Voile de départ : Niko Bio, taille S, dessin d'origine (gratuite, possédée et portée au premier lancement).</summary>
        public const string DefaultWing = "wing_niko_bio_s_origine";
        /// <summary>Matériel de départ : modèle standard, au premier coloris (article = modèle + « _ » + coloris).</summary>
        public const string DefaultHarness = "harness_std_gris";
        public const string DefaultJacket = "jacket_std_bleu";
        public const string DefaultHelmet = "helmet_std_blanc";
        public const string DefaultGloves = "gloves_std_noir";
        public const string DefaultPants = "pants_std_kaki";
        public const string DefaultShoes = "shoes_std_brun";
        public const string DefaultSoftshell = "softshell_none_aucun";
        /// <summary>Pas de parachute de secours (départ) : rien dans la sellette, zéro gramme.</summary>
        public const string DefaultRescue = "rescue_none_aucun";
        /// <summary>Rien sur la tête, rien au cou (départ) : casquettes, bonnets et tours de cou s'achètent ensuite (agent 3/3).</summary>
        public const string DefaultHeadwear = "headwear_none_aucun";
        public const string DefaultNeck = "neck_none_aucun";

        /// <summary>Prix minimum d'un coloris de plus (un modèle gratuit garde des coloris payants).</summary>
        public const int ColourFloorPrice = 6;

        /// <summary>Part du prix du modèle pour une 2ᵉ taille d'un modèle déjà possédé (échange modeste).</summary>
        public const float SizeExchangeShare = 0.20f;

        /// <summary>Part du prix du modèle pour un coloris de plus d'un modèle déjà possédé (au moins ColourFloorPrice).</summary>
        public const float ColourExtraShare = 0.10f;

        /// <summary>Poids de la tenue de marche de départ (pantalon et chaussures) : avec le matériel de vol le plus lourd, le
        /// sac doit rester sous MaxPackKg − 3 kg (il faut de la place pour le reste). Voir Inventory.MaxPackKg.</summary>
        public static float StarterWalkKg => WeightOf(DefaultOf(ShopSlot.Pants)) + WeightOf(DefaultOf(ShopSlot.Shoes));

        /// <summary>Matériel de vol le plus lourd (voile, sellette, veste, casque, gants : le plus lourd de chaque emplacement).
        /// Accessoires, tenue de marche et secours exclus (le secours pèse 1,6 kg, compté à part : RescueChute.MassKg).</summary>
        public static float HeaviestFlightKitKg()
        {
            float kg = 0f;
            foreach (var a in All) if (a.IsWing) kg = Math.Max(kg, a.WeightKg);
            foreach (var slot in new[] { ShopSlot.Harness, ShopSlot.Jacket, ShopSlot.Helmet, ShopSlot.Gloves })
            {
                float best = 0f;
                foreach (var a in Of(slot)) best = Math.Max(best, a.WeightKg);
                kg += best;
            }
            return kg;
        }

        /// <summary>Prix d'un exemplaire, selon ce qu'on possède (predicat owns sur les identifiants d'article) :
        /// modèle pas encore possédé : prix du modèle ; modèle possédé et taille nouvelle (voile) : SizeExchangeShare ;
        /// sinon coloris de plus : ColourExtraShare, au moins ColourFloorPrice. Le départ gratuit et les accessoires gardent
        /// leur prix. L'exemplaire lui-même n'est jamais compté comme possédé.</summary>
        public static int PriceWith(ShopArticle a, Func<string, bool> owns)
        {
            if (a.Price <= 0 || a.IsAccessory || string.IsNullOrEmpty(a.ModelKey)) return a.Price;
            bool modelOwned = false, sizeOwned = false;
            foreach (var o in All)
            {
                if (o.Id == a.Id || o.ModelKey != a.ModelKey || !owns(o.Id)) continue;
                modelOwned = true;
                if (o.WingSize == a.WingSize) sizeOwned = true;
            }
            if (!modelOwned) return a.Price;
            if (a.IsWing && !sizeOwned) return Share(a.Price, SizeExchangeShare, 1);
            return Share(a.Price, ColourExtraShare, ColourFloorPrice);
        }

        static int Share(int price, float share, int floor) => Math.Max(floor, (int)Math.Round(price * share, MidpointRounding.AwayFromZero));

        /// <summary>Facteur de traînée de profil de la sellette cocon (finesse légèrement meilleure).</summary>
        public const float CocoonDragFactor = 0.93f;

        static readonly Vector3[] AnemoColors = { new Vector3(0.95f, 0.85f, 0.25f) };
        static readonly Vector3[] VarioColors = { new Vector3(0.20f, 0.20f, 0.22f) };
        static readonly Vector3[] RadioColors = { new Vector3(0.15f, 0.30f, 0.15f) };
        static readonly Vector3[] GpsColors = { new Vector3(0.10f, 0.10f, 0.12f) };
        static readonly Vector3[] GlassesColors = { new Vector3(0.95f, 0.45f, 0.10f) };
        static readonly Vector3[] FlaskColors = { new Vector3(0.20f, 0.55f, 0.75f) };
        static readonly Vector3[] CompassColors = { new Vector3(0.80f, 0.62f, 0.20f) };   // v28 : laiton
        static readonly Vector3[] PackColors = { new Vector3(0.30f, 0.42f, 0.22f) };      // v28 : vert sac
        static readonly Vector3[] LampColors = { new Vector3(0.95f, 0.95f, 0.85f) };      // v28 : crème
        static readonly Vector3[] WhistleColors = { new Vector3(0.95f, 0.30f, 0.10f) };   // v28 : orange de secours

        /// <summary>Identifiant d'un exemplaire de voile : wing_{modèle}_{taille}_{coloris}, par exemple wing_piej_cross_m_neon.</summary>
        public static string WingId(string model, string size, string colour)
            => "wing_" + model + "_" + size.ToLowerInvariant() + "_" + colour;

        /// <summary>Identifiant d'un article de vêtement : modèle + « _ » + coloris, par exemple jacket_alpin_bleu.</summary>
        public static string ArticleId(string model, string colour) => model + "_" + colour;

        /// <summary>Exemplaire de voile équivalent à une ancienne voile (sauvegarde sans la gamme Niko…) avec son ancien
        /// coloris (index 0 à 5 de l'ancienne Bios, dans l'ordre des coloris communs). null : pas une ancienne voile.
        /// wing_bios → Niko Bio S ; wing_ecole → Niko École 2 M ; wing_cross → Piej Cross 5 M ; wing_mini → Nanard Mini M.</summary>
        public static string LegacyWingId(string legacy, int colour)
        {
            string model, size;
            switch (legacy)
            {
                case "wing_bios": model = "niko_bio"; size = "S"; break;
                case "wing_ecole": model = "niko_ecole"; size = "M"; break;
                case "wing_cross": model = "piej_cross"; size = "M"; break;
                case "wing_mini": model = "nanard_mini"; size = "M"; break;
                default: return null;
            }
            int c = SimMath.Clamp(colour, 0, WingRange.Common.Length - 1);
            return WingId(model, size, WingRange.Common[c].Key);
        }

        /// <summary>Exemplaires de voile : chaque modèle × taille × coloris, dans l'ordre de la gamme.</summary>
        static IEnumerable<ShopArticle> WingArticles()
        {
            foreach (var m in WingRange.Models)
                foreach (var size in WingRange.Sizes)
                    foreach (var c in m.Colours)
                    {
                        string id = WingId(m.Key, size, c.Key);
                        yield return new ShopArticle
                        {
                            Id = id, Slot = ShopSlot.Wing, Price = id == DefaultWing || c.Secret ? 0 : m.Price,   // v26 : coloris secret jamais vendu
                            WeightKg = m.Spec(size).CanopyMass, Model = m, WingSize = size, Colour = c,
                            Ease = m.Ease, WindMinKmh = m.WindMinKmh, WindMaxKmh = m.WindMaxKmh,
                            Colors = new[] { c.Main },
                        };
                    }
        }

        /// <summary>Exemplaires de vêtement : chaque modèle × coloris de sa palette. Le prix du modèle vaut pour chaque coloris ;
        /// le matériel de départ est gratuit, les autres coloris d'un modèle gratuit coûtent ColourFloorPrice.</summary>
        static IEnumerable<ShopArticle> ClothingArticles()
        {
            foreach (var m in ClothingRange.Models)
                foreach (var c in m.Colours)
                {
                    string id = ArticleId(m.Key, c.Key);
                    yield return new ShopArticle
                    {
                        Id = id, Slot = m.Slot, Price = id == DefaultOf(m.Slot) ? 0 : System.Math.Max(m.Price, ColourFloorPrice),
                        WeightKg = m.WeightKg, Garment = m, ColourKey = c.Key, Effect = m.Effect, Colors = new[] { c.Main },
                    };
                }
        }

        // Vitesses de vent : km/h (vent moyen). Les fiches de voile sont FICTIVES (gammes Niko, Piej, Nanard, Ch'Mick) :
        // plages indicatives, voir WingRange. Accessoires : un exemplaire, actifs dès qu'on les possède.
        static readonly ShopArticle[] Accessories =
        {
            new ShopArticle { Id = "acc_anemo", Slot = ShopSlot.Accessory, Price = 25, WeightKg = 0.2f, Effect = ArticleEffect.Anemometer, Colors = AnemoColors },
            new ShopArticle { Id = "acc_vario", Slot = ShopSlot.Accessory, Price = 30, WeightKg = 0.2f, Effect = ArticleEffect.Vario, Colors = VarioColors },
            new ShopArticle { Id = "acc_radio", Slot = ShopSlot.Accessory, Price = 45, WeightKg = 0.35f, Effect = ArticleEffect.Radio, Colors = RadioColors },
            new ShopArticle { Id = "acc_gps", Slot = ShopSlot.Accessory, Price = 40, WeightKg = 0.25f, Effect = ArticleEffect.Gps, Colors = GpsColors },
            new ShopArticle { Id = "acc_glasses", Slot = ShopSlot.Accessory, Price = 12, WeightKg = 0.05f, Effect = ArticleEffect.Sunglasses, Colors = GlassesColors },
            new ShopArticle { Id = "acc_flask", Slot = ShopSlot.Accessory, Price = 6, WeightKg = 0.2f, Effect = ArticleEffect.Flask, Colors = FlaskColors },
            // v28 : boussole à pied (sans GPS), sac léger hike & fly (marche un peu plus rapide), lampe et sifflet (sans effet de jeu).
            new ShopArticle { Id = "acc_boussole", Slot = ShopSlot.Accessory, Price = 8, WeightKg = 0.1f, Effect = ArticleEffect.Compass, Colors = CompassColors },
            new ShopArticle { Id = "acc_sac", Slot = ShopSlot.Accessory, Price = 30, WeightKg = 0.4f, Effect = ArticleEffect.LightPack, Colors = PackColors },
            new ShopArticle { Id = "acc_lampe", Slot = ShopSlot.Accessory, Price = 14, WeightKg = 0.12f, Effect = ArticleEffect.None, Colors = LampColors },
            new ShopArticle { Id = "acc_sifflet", Slot = ShopSlot.Accessory, Price = 4, WeightKg = 0.02f, Effect = ArticleEffect.None, Colors = WhistleColors },
        };

        /// <summary>Tous les articles : les exemplaires de voile, les vêtements (par modèle et coloris), puis les accessoires.</summary>
        public static readonly ShopArticle[] All = BuildAll();

        static ShopArticle[] BuildAll()
        {
            var list = new List<ShopArticle>(WingArticles());
            list.AddRange(ClothingArticles());
            list.AddRange(Accessories);
            return list.ToArray();
        }

        static readonly Dictionary<string, ShopArticle> Index = BuildIndex();

        static Dictionary<string, ShopArticle> BuildIndex()
        {
            var d = new Dictionary<string, ShopArticle>();
            foreach (var a in All) d[a.Id] = a;
            // v30 : la voile Rufus (personnage spécial) est indexée pour l'équipement et la simulation, mais n'est PAS dans All :
            // ni boutique, ni comptes de la gamme.
            d[SpecialPilot.Article.Id] = SpecialPilot.Article;
            return d;
        }

        /// <summary>Emplacements portés (un article chacun) : tout sauf les accessoires.</summary>
        public static readonly ShopSlot[] WornSlots =
        {
            ShopSlot.Wing, ShopSlot.Harness, ShopSlot.Jacket, ShopSlot.Helmet, ShopSlot.Gloves,
            ShopSlot.Pants, ShopSlot.Shoes, ShopSlot.Softshell, ShopSlot.Rescue, ShopSlot.Headwear, ShopSlot.Neck,
        };

        /// <summary>Exemplaires de voile du catalogue (modèles × tailles × coloris) : 270.</summary>
        public static int WingTotal { get { int n = 0; foreach (var a in All) if (a.IsWing) n++; return n; } }

        /// <summary>Exemplaires de vêtement du catalogue (sans les « aucun » : pas de veste de marche, pas de secours).</summary>
        public static int ClothingTotal { get { int n = 0; foreach (var a in All) if (IsClothing(a)) n++; return n; } }

        /// <summary>Vrai pour un vêtement ou un matériel de vol ou de marche (ni voile, ni accessoire, ni « aucun »).</summary>
        public static bool IsClothing(ShopArticle a) => a.Garment != null && a.ColourKey != "aucun";

        public static bool Exists(string id) => id != null && Index.ContainsKey(id);

        /// <summary>Fiche d'un article (KeyNotFoundException si inconnu).</summary>
        public static ShopArticle Get(string id) => Index[id];

        public static List<ShopArticle> Of(ShopSlot slot)
        {
            var list = new List<ShopArticle>();
            foreach (var a in All) if (a.Slot == slot) list.Add(a);
            return list;
        }

        /// <summary>Articles d'un modèle de vêtement (un par coloris de sa palette), dans l'ordre de la palette.</summary>
        public static List<string> ArticlesOfModel(string modelKey)
        {
            var list = new List<string>();
            foreach (var a in All) if (a.Garment != null && a.Garment.Key == modelKey) list.Add(a.Id);
            return list;
        }

        /// <summary>Article de départ de l'emplacement (possédé et équipé au premier lancement).
        /// Les accessoires n'ont pas d'emplacement : chaîne vide.</summary>
        public static string DefaultOf(ShopSlot slot)
        {
            switch (slot)
            {
                case ShopSlot.Wing: return DefaultWing;
                case ShopSlot.Harness: return DefaultHarness;
                case ShopSlot.Jacket: return DefaultJacket;
                case ShopSlot.Helmet: return DefaultHelmet;
                case ShopSlot.Gloves: return DefaultGloves;
                case ShopSlot.Pants: return DefaultPants;
                case ShopSlot.Shoes: return DefaultShoes;
                case ShopSlot.Softshell: return DefaultSoftshell;
                case ShopSlot.Rescue: return DefaultRescue;
                case ShopSlot.Headwear: return DefaultHeadwear;
                case ShopSlot.Neck: return DefaultNeck;
                default: return "";
            }
        }

        /// <summary>Clé d'emplacement stable (sauvegarde).</summary>
        public static string SlotKey(ShopSlot slot)
        {
            switch (slot)
            {
                case ShopSlot.Wing: return "wing";
                case ShopSlot.Harness: return "harness";
                case ShopSlot.Jacket: return "jacket";
                case ShopSlot.Helmet: return "helmet";
                case ShopSlot.Gloves: return "gloves";
                case ShopSlot.Pants: return "pants";
                case ShopSlot.Shoes: return "shoes";
                case ShopSlot.Softshell: return "softshell";
                case ShopSlot.Rescue: return "rescue";
                case ShopSlot.Headwear: return "headwear";
                case ShopSlot.Neck: return "neck";
                default: return "accessory";
            }
        }

        public static ShopSlot SlotOf(string id) => Get(id).Slot;

        public static float WeightOf(string id) => Get(id).WeightKg;

        /// <summary>Forme portée par un article (vêtement) ; la forme de départ de l'emplacement pour le reste.</summary>
        public static ClothingStyle StyleOf(string article)
            => Exists(article) ? Get(article).Style : ClothingStyle.HarnessStd;

        /// <summary>Voile d'un article de voile (WingSpec neuve : la simulation la modifie, pas la fiche).</summary>
        public static WingSpec WingSpecOf(string articleId)
        {
            var a = Get(articleId);
            return a.Model != null ? a.Model.Spec(a.WingSize) : WingSpec.BiosS();
        }

        /// <summary>Voile équipée de l'inventaire. Jamais nulle : sans sauvegarde valable, la Bios de départ.</summary>
        public static WingSpec EquippedWing(Inventory inv)
        {
            string id = inv != null ? inv.Worn(ShopSlot.Wing) : DefaultWing;
            return WingSpecOf(Exists(id) ? id : DefaultWing);
        }

        /// <summary>Effets de vol de la sellette portée (v30, HarnessSpec) : référence sans inventaire.</summary>
        public static HarnessSpec HarnessOf(Inventory inv)
        {
            if (inv == null) return HarnessSpec.Reference;
            var a = Get(inv.Worn(ShopSlot.Harness));
            return HarnessSpec.ForModel(a.Garment != null ? a.Garment.Key : null);
        }

        /// <summary>Voile telle que la simulation la vole : la voile équipée. La sellette n'y change rien (v30) : sa traînée,
        /// sa bascule, son amortissement et sa protection sont posés sur le parapente (Paraglider.Harness, ShopCatalog.HarnessOf).
        /// Une nouvelle instance à chaque appel.</summary>
        public static WingSpec SimulatedWing(Inventory inv) => EquippedWing(inv);

        /// <summary>Niveau de conseil du vendeur : le plus haut niveau (WingModel.Tier) d'une voile possédée.
        /// 0 débutant (Niko Bio), 1 école (Niko EN-A), 2 EN-C et EN-D (Piej), 3 expert (Nanard, Ch'Mick).</summary>
        public static int Level(Inventory inv)
        {
            int level = 0;
            foreach (var a in All)
                if (a.IsWing && a.Model != null && inv.Owns(a.Id) && a.Model.Tier > level) level = a.Model.Tier;
            return level;
        }
    }
}
