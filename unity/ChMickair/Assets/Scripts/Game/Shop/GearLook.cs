using ChMickair.Game.Glider;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;

// Ce que l'équipement choisi change à l'écran : la FORME et la couleur de chaque vêtement sur le pilote en vol et le
// randonneur à pied (PilotRig : sellette, veste, casque, gants, pantalon, chaussures, veste de marche), et le dessin de la
// voile équipée (WingDesign : modèle, taille et coloris de l'exemplaire). Les formes et couleurs viennent de la tenue
// réelle (Outfit.Worn), jamais de la sélection.
// L'aperçu 3D (boutique, menu Équipement, vignettes) passe par PreviewLook : il montre un ESSAI (Outfit.Trial) et ne
// change jamais l'équipement réel. La géométrie de la voile vient de la simulation : ValleyBootstrap.MakeGlider.
namespace ChMickair.Game.Shop
{
    public static class GearLook
    {
        /// <summary>RVB de la simulation → couleur Unity.</summary>
        public static Color ToColor(System.Numerics.Vector3 c) => new Color(c.X, c.Y, c.Z, 1f);

        // v30 : tenue du personnage spécial (Jimena Julez) : haut noir moulant à col montant, gants noirs, pantalon cargo kaki/beige, baskets,
        // cheveux roux. v32, passe 2 : la ceinture brune a son propre matériau (PilotRig) ; la sellette garde la couleur de
        // l'équipement du joueur (elle n'est plus teinte en brun).
        // v32 : gants sans doigts, cheveux auburn, yeux verts (couleurs originales, hommage).
        // Agent 3/3 (2026-12-15) : couleurs et formes dans la simulation (SpecialPilot.TopColour…, SpecialPilot.StylesFor) ; testées hors du moteur.
        static readonly Color JimenaTop = ToColor(SpecialPilot.TopColour);
        static readonly Color JimenaGloves = ToColor(SpecialPilot.GlovesColour);
        static readonly Color JimenaPants = ToColor(SpecialPilot.PantsColour);
        static readonly Color JimenaShoes = ToColor(SpecialPilot.ShoesColour);
        static readonly Color JimenaHair = ToColor(SpecialPilot.HairColour);
        static readonly Color JimenaEyes = new Color(0.20f, 0.50f, 0.30f);
        static readonly Color DefaultEyes = new Color(0.30f, 0.20f, 0.11f);

        /// <summary>Couleur d'un article (vêtement : son coloris ; voile : la couleur de l'exemplaire).</summary>
        public static Color ColorOf(string article) => ToColor(ShopCatalog.Get(article).Colors[0]);

        /// <summary>Dessin de la voile équipée (son exemplaire).</summary>
        public static WingDesign WingDesignOf(Inventory inv) => DesignOf(inv.Worn(ShopSlot.Wing));

        /// <summary>Dessin d'un exemplaire de voile : le coloris d'origine garde le dessin d'origine ; les autres coloris
        /// donnent leur couleur, et leur motif (chevrons, bandes, damier, dégradé, diagonales) en couleur d'accent.</summary>
        public static WingDesign DesignOf(string article)
        {
            var a = ShopCatalog.Get(article);
            if (a.Colour == null) return WingDesign.Default;
            if (a.Colour.Key == "origine")
            {
                // Le dessin d'origine est celui de la Niko Bio ; chaque autre modèle a son motif sur le même rouge (v18).
                if (a.Model == null || a.Model.Key == WingRange.DefaultModel) return WingDesign.Default;
                var o = DesignFromMain(ToColor(a.Colour.Main));
                o.Pattern = (int)a.Model.OriginPattern;
                o.Accent = ToColor(a.Model.OriginAccent);
                o.Rep = a.Model.OriginRep;
                return o;
            }
            var d = DesignFromMain(ToColor(a.Colour.Main));
            d.Pattern = (int)a.Colour.Pattern;
            d.Accent = ToColor(a.Colour.Accent);
            d.Rep = a.Colour.Rep;
            return d;
        }

        public static WingDesign DesignFromMain(Color main) => new WingDesign
        {
            LeadingEdge = Color.Lerp(main, Color.white, 0.22f),
            Middle = main,
            TrailingEdge = Color.Lerp(main, Color.black, 0.55f),
            Tips = Color.Lerp(main, Color.black, 0.68f),
            Swoosh = new Color(0.96f, 0.96f, 0.94f),
            UndersideDarken = 0.12f,
            Pattern = 0,
            Accent = Color.white,
            Rep = 1,
        };

        /// <summary>Applique la tenue réelle : formes et couleurs de tous les vêtements (pilote et randonneur).</summary>
        public static void Apply(Inventory inv)
        {
            var o = Outfit.Worn(inv);
            // v30 : le personnage spécial (Jimena Julez) porte sa tenue propre (couleurs fixes, cheveux roux), sauf le casque et
            // les accessoires, qui restent ceux de la sauvegarde. Le pilote normal garde sa tenue.
            bool jimena = SpecialPilot.Active(inv);
            PilotRig.SetGearColors(jimena ? JimenaTop : ColorOf(o.Of(ShopSlot.Jacket)),
                                   jimena ? JimenaGloves : ColorOf(o.Of(ShopSlot.Gloves)), ColorOf(o.Of(ShopSlot.Helmet)));
            PilotRig.SetHarnessColor(ColorOf(o.Of(ShopSlot.Harness)));
            PilotRig.SetWearColors(jimena ? JimenaPants : ColorOf(o.Of(ShopSlot.Pants)),
                                   jimena ? JimenaShoes : ColorOf(o.Of(ShopSlot.Shoes)), ColorOf(o.Of(ShopSlot.Softshell)));
            PilotRig.SetHeadwearColors(ColorOf(o.Of(ShopSlot.Headwear)), ColorOf(o.Of(ShopSlot.Neck)));
            PilotRig.SetHeadwearInstead(false);   // en jeu : casque en sellette, couvre-chef à pied (PilotRig)
            PilotRig.SetGearStyles(SpecialPilot.StylesFor(inv, o.Styles));   // Jimena : haut à col roulé, pantalon cargo, baskets (sinon : la tenue réelle)
            PilotRig.SetAccessories(AccessoriesOf(inv));
            PilotRig.SetHairOverride(jimena ? JimenaHair : new Color(0f, 0f, 0f, 0f));
            PilotRig.SetEyeColour(jimena ? JimenaEyes : DefaultEyes);   // v32 : yeux verts pour Jimena
            PilotRig.SetCharacterLook(jimena);   // v30 : haut court, ventre en peau, ceinture modelée
            PilotRig.SetSex(jimena ? PilotSex.Woman : inv.PilotSex);   // v22 : apparence Homme ou Femme (v30 : femme pour le personnage)
        }

        /// <summary>Accessoires emportés, visibles sur le pilote (lunettes, vario de poignet, GPS, radio, anémomètre, gourde).</summary>
        public static PilotAccessories AccessoriesOf(Inventory inv) => new PilotAccessories
        {
            Glasses = GearLoadout.Carries(inv, "acc_glasses"),
            WristVario = GearLoadout.HasWristVario(inv),
            Gps = GearLoadout.HasGps(inv),
            Radio = GearLoadout.HasRadio(inv),
            Anemometer = GearLoadout.Carries(inv, "acc_anemo"),
            Flask = GearLoadout.Carries(inv, "acc_flask"),
            Rescue = inv != null && inv.Worn(ShopSlot.Rescue) != ShopCatalog.DefaultRescue,
        };

        /// <summary>Accessoire essayé ou sélectionné dans la boutique : il se montre sur le pilote de l'aperçu, possédé ou non
        /// (comme un vêtement essayé). Un autre article n'y change rien.</summary>
        static PilotAccessories WithAccessory(PilotAccessories acc, string article)
        {
            if (!ShopCatalog.Exists(article)) return acc;
            switch (ShopCatalog.Get(article).Effect)
            {
                case ArticleEffect.Sunglasses: acc.Glasses = true; break;
                case ArticleEffect.Vario: acc.WristVario = true; break;
                case ArticleEffect.Gps: acc.Gps = true; break;
                case ArticleEffect.Radio: acc.Radio = true; break;
                case ArticleEffect.Anemometer: acc.Anemometer = true; break;
                case ArticleEffect.Flask: acc.Flask = true; break;
            }
            return acc;
        }

        static PilotAccessories WithRescue(PilotAccessories acc, bool rescue)
        {
            acc.Rescue = rescue;
            return acc;
        }

        /// <summary>Nom affiché d'un article. Voile : « Niko Bio · M · Vert sapin » ; vêtement : « Veste alpine · Rouge » ;
        /// le modèle seul sur les listes de la boutique (voir la liste de chaque écran).</summary>
        public static string ArticleName(string article)
        {
            var a = ShopCatalog.Get(article);
            if (a.Colour != null) return Loc.F("SHOP_WING_VARIANT", Loc.Get(a.NameKey), a.WingSize, Loc.Get(a.ColourNameKey));
            // Une veste de marche « aucune » ne se nomme pas deux fois (« Pas de veste de marche » seul).
            if (a.Garment != null && a.ColourKey == "aucun") return Loc.Get(a.NameKey);
            if (a.Garment != null) return Loc.F("SHOP_CLOTH_VARIANT", Loc.Get(a.NameKey), Loc.Get(a.ColourNameKey));
            return Loc.Get(a.NameKey);
        }

        /// <summary>Ce que l'aperçu 3D montre pour un article sélectionné (un essai) : la tenue portée, avec cet article à sa
        /// place. article nul : la tenue réelle (menu Équipement sans sélection). Ne change jamais l'équipement.</summary>
        public static GearPreviewLook PreviewLook(Inventory inv, string article)
        {
            var o = Outfit.Trial(inv, article);
            return new GearPreviewLook
            {
                Harness = ColorOf(o.Of(ShopSlot.Harness)),
                Jacket = ColorOf(o.Of(ShopSlot.Jacket)),
                Glove = ColorOf(o.Of(ShopSlot.Gloves)),
                Helmet = ColorOf(o.Of(ShopSlot.Helmet)),
                Pants = ColorOf(o.Of(ShopSlot.Pants)),
                Boot = ColorOf(o.Of(ShopSlot.Shoes)),
                Softshell = ColorOf(o.Of(ShopSlot.Softshell)),
                Headwear = ColorOf(o.Of(ShopSlot.Headwear)),
                Neck = ColorOf(o.Of(ShopSlot.Neck)),
                // Un couvre-chef essayé (casquette, bonnet) remplace le casque sur le pilote de l'aperçu ; la tenue seule (sans essai) montre le casque (vol).
                // Tour de cou essayé : casque retiré aussi, il le cachait (on ne voyait pas ce qu'on achète).
                HeadwearInstead = article != null && ShopCatalog.Exists(article) && ShopCatalog.SlotOf(article) is ShopSlot.Headwear or ShopSlot.Neck
                                  && ShopCatalog.Get(article).ColourKey != "aucun",
                Styles = o.Styles,
                // Secours d'essai (v20) : le sac se montre sous la sellette tant qu'on l'essaie.
                Acc = WithAccessory(WithRescue(AccessoriesOf(inv), o.Of(ShopSlot.Rescue) != ShopCatalog.DefaultRescue), article),
                Wing = ShopCatalog.WingSpecOf(o.Of(ShopSlot.Wing)),
                Design = DesignOf(o.Of(ShopSlot.Wing)),
                WingSig = o.Of(ShopSlot.Wing),
            };
        }
    }
}
