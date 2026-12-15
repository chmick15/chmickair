using System.Collections.Generic;
using System.Numerics;

// Vêtements et matériel de vol et de marche, par MODÈLE (boutique) : sellettes, vestes de vol, casques, gants, pantalons,
// chaussures, vestes de marche (coupe-vent, softshell, doudoune). Un modèle a une forme propre (ClothingStyle : le pilote
// le porte autrement, longueur, volume, poches, hauteur de tige…), un prix, un poids, un effet de jeu et les coloris de
// sa catégorie (palette). Un ARTICLE = modèle × coloris (ShopCatalog.ArticleId) : on achète un coloris, et l'équipement
// ne montre que les coloris possédés. Les clés de modèle sont les anciens identifiants d'article (sauvegardes).
// Les coloris sont des RVB (0..1) ; le rendu les convertit (GearLook).
namespace ChMickair.Sim
{
    /// <summary>Forme portée d'un modèle : le rendu du pilote (PilotRig) en construit la géométrie.</summary>
    public enum ClothingStyle
    {
        HarnessStd, HarnessLight, HarnessAirbag, HarnessCocoon, HarnessRace,
        JacketStd, JacketAlpine, JacketPro,
        HelmetBowl, HelmetFull,
        GlovesFine, GlovesLeather, GlovesThermal,
        PantsStd, PantsCargo, PantsTech,
        ShoesLow, ShoesHigh, ShoesHike,
        SoftNone, SoftWindbreaker, SoftShell, SoftDown,
        RescuePack, RescueNone,
        // Tenues du corps FBX (2026-12-14) : ajoutées en fin pour ne pas décaler les valeurs enregistrées.
        JacketPull, JacketTee, PantsCapri, PantsShort, ShoesAnkle,
        // Couvre-chefs et tour de cou (agent 3/3, 2026-12-15) : ajoutés en fin pour ne pas décaler les valeurs enregistrées.
        HeadNone, HeadCap, HeadBeanie, HeadPompon, NeckNone, NeckGaiter, NeckFleece,
    }

    /// <summary>Un coloris de la palette d'une catégorie : clé stable (sauvegarde) et couleur principale (RVB 0..1).</summary>
    public sealed class ClothingColour
    {
        public string Key = "";
        public Vector3 Main;
    }

    /// <summary>Un modèle de vêtement ou de matériel : emplacement, prix (pièces, par coloris acheté), poids porté (kg),
    /// effet de jeu, forme portée et palette.</summary>
    public sealed class ClothingModel
    {
        /// <summary>Clé stable du modèle (sauvegarde) ; le premier article d'un modèle s'appelle Key + "_" + coloris.</summary>
        public string Key = "";
        public ShopSlot Slot;
        public int Price;
        public float WeightKg;
        public ArticleEffect Effect;
        public ClothingStyle Style;
        public ClothingColour[] Colours = System.Array.Empty<ClothingColour>();

        /// <summary>Clés de texte : « SHOP_{MODÈLE} » et « SHOP_{MODÈLE}_DESC » (les modèles d'avant gardent leurs textes).</summary>
        public string NameKey => "SHOP_" + Key.ToUpperInvariant();
        public string DescKey => NameKey + "_DESC";
    }

    public static class ClothingRange
    {
        static ClothingColour C(string key, float r, float g, float b) => new ClothingColour { Key = key, Main = new Vector3(r, g, b) };

        // Palettes par catégorie. Le premier coloris de chaque palette est celui du matériel de départ (sauf l'absence de
        // veste de marche). Les anciennes sauvegardes gardent leur coloris : l'indice reste celui de l'ancienne palette.
        static readonly ClothingColour[] HarnessPalette =
        {
            C("gris", 0.25f, 0.27f, 0.30f), C("bleu", 0.16f, 0.30f, 0.62f), C("orange", 0.90f, 0.42f, 0.10f), C("noir", 0.07f, 0.07f, 0.08f),
        };
        static readonly ClothingColour[] JacketPalette =
        {
            C("bleu", 0.16f, 0.36f, 0.78f), C("rouge", 0.80f, 0.14f, 0.12f), C("vert", 0.14f, 0.42f, 0.24f),
            C("jaune", 0.95f, 0.78f, 0.14f), C("noir", 0.08f, 0.08f, 0.09f), C("lilas", 0.62f, 0.50f, 0.80f),
        };
        static readonly ClothingColour[] HelmetPalette =
        {
            C("blanc", 0.92f, 0.92f, 0.89f), C("noir", 0.07f, 0.07f, 0.08f), C("rouge", 0.80f, 0.12f, 0.10f),
            C("bleu", 0.30f, 0.62f, 0.92f), C("jaune", 0.96f, 0.80f, 0.12f),
        };
        // Casque intégral NPB Pass Pro (v29) : mêmes coloris et MÊME ORDRE que l'ancienne palette (les sauvegardes gardent
        // l'indice du coloris) ; « menthe » (vert menthe mat, coloris de référence) s'ajoute en fin de palette.
        static readonly ClothingColour[] FullHelmetPalette =
        {
            C("blanc", 0.92f, 0.92f, 0.89f), C("noir", 0.07f, 0.07f, 0.08f), C("rouge", 0.80f, 0.12f, 0.10f),
            C("bleu", 0.30f, 0.62f, 0.92f), C("jaune", 0.96f, 0.80f, 0.12f), C("menthe", 0.52f, 0.82f, 0.68f),
        };
        static readonly ClothingColour[] GlovesPalette =
        {
            C("noir", 0.05f, 0.045f, 0.055f), C("marron", 0.40f, 0.25f, 0.14f), C("gris", 0.42f, 0.44f, 0.46f), C("orange", 0.95f, 0.45f, 0.10f),
        };
        static readonly ClothingColour[] PantsPalette =
        {
            C("kaki", 0.36f, 0.31f, 0.22f), C("vert", 0.20f, 0.30f, 0.20f), C("ardoise", 0.25f, 0.27f, 0.32f), C("sable", 0.66f, 0.58f, 0.42f), C("noir", 0.09f, 0.09f, 0.10f),
        };
        static readonly ClothingColour[] ShoesPalette =
        {
            C("brun", 0.30f, 0.22f, 0.15f), C("noir", 0.10f, 0.10f, 0.11f), C("orange", 0.85f, 0.45f, 0.12f), C("gris", 0.42f, 0.44f, 0.46f), C("sable", 0.66f, 0.58f, 0.42f),
        };
        static readonly ClothingColour[] SoftPalette =
        {
            C("gris", 0.50f, 0.52f, 0.55f), C("nuit", 0.16f, 0.22f, 0.36f), C("orange", 0.82f, 0.36f, 0.14f), C("bordeaux", 0.42f, 0.10f, 0.16f), C("olive", 0.34f, 0.38f, 0.18f),
        };
        static readonly ClothingColour[] NoSoftPalette = { C("aucun", 0.60f, 0.60f, 0.60f) };
        static readonly ClothingColour[] RescuePalette =
        {
            C("rouge", 0.85f, 0.14f, 0.12f), C("jaune", 0.96f, 0.80f, 0.14f), C("bleu", 0.14f, 0.36f, 0.82f),
        };
        static readonly ClothingColour[] NoRescuePalette = { C("aucun", 0.60f, 0.60f, 0.60f) };
        // Couvre-chefs et tour de cou (2026-12-15) : « aucun » au départ (rien sur la tête, rien au cou), puis six coloris par modèle.
        static readonly ClothingColour[] NoHeadPalette = { C("aucun", 0.60f, 0.60f, 0.60f) };
        static readonly ClothingColour[] CapPalette =
        {
            C("noir", 0.08f, 0.08f, 0.09f), C("bleu", 0.16f, 0.30f, 0.62f), C("rouge", 0.80f, 0.14f, 0.12f),
            C("blanc", 0.90f, 0.90f, 0.87f), C("kaki", 0.36f, 0.31f, 0.22f), C("sable", 0.66f, 0.58f, 0.42f),
        };
        static readonly ClothingColour[] BeaniePalette =
        {
            C("noir", 0.08f, 0.08f, 0.09f), C("gris", 0.42f, 0.44f, 0.46f), C("bordeaux", 0.42f, 0.10f, 0.16f),
            C("nuit", 0.16f, 0.22f, 0.36f), C("orange", 0.90f, 0.42f, 0.10f), C("olive", 0.34f, 0.38f, 0.18f),
        };
        static readonly ClothingColour[] GaiterPalette =
        {
            C("noir", 0.08f, 0.08f, 0.09f), C("gris", 0.42f, 0.44f, 0.46f), C("bleu", 0.16f, 0.36f, 0.78f),
            C("rouge", 0.80f, 0.14f, 0.12f), C("orange", 0.90f, 0.42f, 0.10f), C("olive", 0.34f, 0.38f, 0.18f),
        };

        static ClothingModel M(string key, ShopSlot slot, int price, float kg, ArticleEffect effect, ClothingStyle style, ClothingColour[] palette)
            => new ClothingModel { Key = key, Slot = slot, Price = price, WeightKg = kg, Effect = effect, Style = style, Colours = palette };

        /// <summary>Tous les modèles d'équipement (hors voiles et accessoires), par emplacement. Le premier de chaque
        /// emplacement, au coloris d'origine, est le matériel de départ (gratuit).</summary>
        public static readonly ClothingModel[] Models =
        {
            // Sellettes (v30, quatre niveaux) : standard (départ, Basique), légère hike & fly (Intermédiaire), airbag confort
            // et cocon cross (Avancé), compétition (Expert, ajoutée en v30). Effets : HarnessSpec.ForModel (clé du modèle).
            M("harness_std", ShopSlot.Harness, 0, 3.5f, ArticleEffect.None, ClothingStyle.HarnessStd, HarnessPalette),
            M("harness_light", ShopSlot.Harness, 45, 2.4f, ArticleEffect.None, ClothingStyle.HarnessLight, HarnessPalette),
            M("harness_airbag", ShopSlot.Harness, 60, 5.6f, ArticleEffect.None, ClothingStyle.HarnessAirbag, HarnessPalette),
            M("harness_cocoon", ShopSlot.Harness, 60, 4.4f, ArticleEffect.Cocoon, ClothingStyle.HarnessCocoon, HarnessPalette),
            M("harness_race", ShopSlot.Harness, 100, 1.9f, ArticleEffect.None, ClothingStyle.HarnessRace, HarnessPalette),
            // Vestes de vol : standard (départ), alpine (longue, col haut), pro (deux poches de poitrine).
            M("jacket_std", ShopSlot.Jacket, 0, 0.4f, ArticleEffect.None, ClothingStyle.JacketStd, JacketPalette),
            M("jacket_alpin", ShopSlot.Jacket, 14, 0.6f, ArticleEffect.None, ClothingStyle.JacketAlpine, JacketPalette),
            M("jacket_pro", ShopSlot.Jacket, 28, 0.7f, ArticleEffect.None, ClothingStyle.JacketPro, JacketPalette),
            // Tenues du corps FBX : pull à col roulé (sans zip), tee-shirt technique (bras nus).
            M("jacket_pull", ShopSlot.Jacket, 16, 0.5f, ArticleEffect.None, ClothingStyle.JacketPull, JacketPalette),
            M("jacket_tee", ShopSlot.Jacket, 8, 0.2f, ArticleEffect.None, ClothingStyle.JacketTee, JacketPalette),
            // Casques : bol (départ), intégral (menton et visière couvrant le visage).
            M("helmet_std", ShopSlot.Helmet, 0, 0.6f, ArticleEffect.None, ClothingStyle.HelmetBowl, HelmetPalette),
            M("helmet_pro", ShopSlot.Helmet, 18, 0.9f, ArticleEffect.None, ClothingStyle.HelmetFull, FullHelmetPalette),
            // Gants : fins (départ), cuir à manchette, thermiques (doigts épais).
            M("gloves_std", ShopSlot.Gloves, 0, 0.1f, ArticleEffect.None, ClothingStyle.GlovesFine, GlovesPalette),
            M("gloves_cuir", ShopSlot.Gloves, 8, 0.2f, ArticleEffect.None, ClothingStyle.GlovesLeather, GlovesPalette),
            M("gloves_thermo", ShopSlot.Gloves, 12, 0.25f, ArticleEffect.None, ClothingStyle.GlovesThermal, GlovesPalette),
            // Pantalons : standard (départ), randonnée (grandes poches cargo), technique (ajusté, panneaux de genou).
            M("pants_std", ShopSlot.Pants, 0, 0.7f, ArticleEffect.None, ClothingStyle.PantsStd, PantsPalette),
            M("pants_rando", ShopSlot.Pants, 18, 0.6f, ArticleEffect.None, ClothingStyle.PantsCargo, PantsPalette),
            M("pants_tech", ShopSlot.Pants, 26, 0.45f, ArticleEffect.None, ClothingStyle.PantsTech, PantsPalette),
            // Pantacourt (sous le genou) et short (mi-cuisse) : mollets et cuisses nus, aux couleurs de peau du pilote.
            M("pants_pantacourt", ShopSlot.Pants, 14, 0.4f, ArticleEffect.None, ClothingStyle.PantsCapri, PantsPalette),
            M("pants_short", ShopSlot.Pants, 10, 0.3f, ArticleEffect.None, ClothingStyle.PantsShort, PantsPalette),
            // Chaussures : montantes (départ), baskets basses, randonnée (tige haute, semelle épaisse, effet de marche).
            M("shoes_std", ShopSlot.Shoes, 0, 1.0f, ArticleEffect.None, ClothingStyle.ShoesHigh, ShoesPalette),
            M("shoes_basses", ShopSlot.Shoes, 18, 0.7f, ArticleEffect.None, ClothingStyle.ShoesLow, ShoesPalette),
            M("shoes_hike", ShopSlot.Shoes, 26, 1.3f, ArticleEffect.Hiking, ClothingStyle.ShoesHike, ShoesPalette),
            M("shoes_bottine", ShopSlot.Shoes, 22, 0.9f, ArticleEffect.None, ClothingStyle.ShoesAnkle, ShoesPalette),
            // Vestes de marche : aucune (départ), coupe-vent (mince, fermeture), softshell (coutures), doudoune (matelassée).
            M("softshell_none", ShopSlot.Softshell, 0, 0f, ArticleEffect.None, ClothingStyle.SoftNone, NoSoftPalette),
            M("softshell_coupevent", ShopSlot.Softshell, 14, 0.25f, ArticleEffect.None, ClothingStyle.SoftWindbreaker, SoftPalette),
            M("softshell_std", ShopSlot.Softshell, 22, 0.45f, ArticleEffect.None, ClothingStyle.SoftShell, SoftPalette),
            M("softshell_doudoune", ShopSlot.Softshell, 34, 0.7f, ArticleEffect.None, ClothingStyle.SoftDown, SoftPalette),
            // Parachute de secours (v19) : rien (départ), ou un secours de 1,6 kg porté dans la sellette, à ouvrir en vol.
            M("rescue_none", ShopSlot.Rescue, 0, 0f, ArticleEffect.None, ClothingStyle.RescueNone, NoRescuePalette),
            M("rescue_std", ShopSlot.Rescue, 90, 1.6f, ArticleEffect.Rescue, ClothingStyle.RescuePack, RescuePalette),
            // Couvre-chefs (agent 3/3) : casquette (visière), bonnet, bonnet à pompon. PORTÉS À PIED ET AU SOL ; en vol (pilote en sellette,
            // voile déployée), le casque les remplace (règle de sécurité : on vole casqué). Départ : rien sur la tête.
            M("headwear_none", ShopSlot.Headwear, 0, 0f, ArticleEffect.None, ClothingStyle.HeadNone, NoHeadPalette),
            M("cap_std", ShopSlot.Headwear, 10, 0.08f, ArticleEffect.None, ClothingStyle.HeadCap, CapPalette),
            M("beanie_std", ShopSlot.Headwear, 8, 0.07f, ArticleEffect.None, ClothingStyle.HeadBeanie, BeaniePalette),
            M("beanie_pompon", ShopSlot.Headwear, 12, 0.09f, ArticleEffect.None, ClothingStyle.HeadPompon, BeaniePalette),
            // Tour de cou : tube fin (départ de gamme) et polaire épaisse et haute. SOUS le casque : toujours visible (au sol comme en vol).
            M("neck_none", ShopSlot.Neck, 0, 0f, ArticleEffect.None, ClothingStyle.NeckNone, NoHeadPalette),
            M("neck_gaiter", ShopSlot.Neck, 6, 0.05f, ArticleEffect.None, ClothingStyle.NeckGaiter, GaiterPalette),
            M("neck_fleece", ShopSlot.Neck, 11, 0.09f, ArticleEffect.None, ClothingStyle.NeckFleece, GaiterPalette),
        };

        static readonly Dictionary<string, ClothingModel> Index = BuildIndex();

        static Dictionary<string, ClothingModel> BuildIndex()
        {
            var d = new Dictionary<string, ClothingModel>();
            foreach (var m in Models) d[m.Key] = m;
            return d;
        }

        /// <summary>Modèle d'équipement par clé ; null si ce n'est pas un modèle de vêtement (voile, accessoire, inconnu).</summary>
        public static ClothingModel Find(string key) => key != null && Index.TryGetValue(key, out var m) ? m : null;

        /// <summary>Forme portée par défaut d'un emplacement (utile si rien n'est équipé à cet emplacement).</summary>
        public static ClothingStyle DefaultStyle(ShopSlot slot)
        {
            switch (slot)
            {
                case ShopSlot.Harness: return ClothingStyle.HarnessStd;
                case ShopSlot.Jacket: return ClothingStyle.JacketStd;
                case ShopSlot.Helmet: return ClothingStyle.HelmetBowl;
                case ShopSlot.Gloves: return ClothingStyle.GlovesFine;
                case ShopSlot.Pants: return ClothingStyle.PantsStd;
                case ShopSlot.Shoes: return ClothingStyle.ShoesHigh;
                case ShopSlot.Softshell: return ClothingStyle.SoftNone;
                case ShopSlot.Rescue: return ClothingStyle.RescueNone;
                case ShopSlot.Headwear: return ClothingStyle.HeadNone;
                case ShopSlot.Neck: return ClothingStyle.NeckNone;
                default: return ClothingStyle.HarnessStd;
            }
        }
    }
}
