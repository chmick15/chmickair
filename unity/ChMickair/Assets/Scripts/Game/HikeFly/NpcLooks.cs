using UnityEngine;

// Tenue et traits des personnages de la vallée. Tous portent le corps 3D du joueur (PilotBodyFbx) : même style, mais une autre tête (visage remodelé,
// coiffure, barbe, couvre-chef) et d'autres vêtements (couleurs, motifs, accessoires). Aucun ne doit ressembler au joueur de départ ni à un autre :
// le changer ici suffit, puis contrôler la galerie : tools/unity_batch.sh -executeMethod ChMickair.EditorTools.NpcCaptures.Run -captureDir <dossier>
namespace ChMickair.Game.HikeFly
{
    /// <summary>Coiffure : celle du modèle, rase, dégarnie, volumineuse (boucles), en arrière sur la nuque ; femme : queue de cheval, chignon, carré, longue.</summary>
    public enum NpcHair { Model, Buzz, Bald, Volume, Swept, Tail, Bun, Bob, Long }
    public enum NpcBeard { None, Stubble, Goatee, Moustache, Full, Long }
    public enum NpcHat { None, Cap, Beanie, Straw, Felt }
    /// <summary>Motif du haut : uni, carreaux, rayures, pois, bandes claires de gilet.</summary>
    public enum NpcPattern { Plain, Plaid, Stripes, Dots, Band }
    public enum NpcArm { Relaxed, Hip, Staff }

    /// <summary>Tenue et traits de chaque personnage.</summary>
    public sealed class NpcLook
    {
        public string Id;
        public Color Skin, Hair, Top, Sleeve, Trousers, Shoes, Accent, Eyes = new Color(0.3f, 0.4f, 0.25f);
        public bool Woman, Apron, Vest, Fleece, Glasses, Shades, Scarf, Camera, Bare;
        public NpcHair HairStyle;
        public NpcBeard BeardStyle;
        public NpcHat HatStyle;
        public NpcPattern Pattern;
        public NpcArm Arm;
        /// <summary>Visage : largeur et mâchoire (fraction), menton et nez (m, + = plus long) ; taille du corps.</summary>
        public float Width, Jaw, Chin, Nose, Scale = 1f;
    }

    public static class NpcLooks
    {
        public static NpcLook For(string id)
        {
            switch (id)
            {
                case "marcel":
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.78f, 0.6f, 0.46f), Hair = new Color(0.8f, 0.79f, 0.75f),
                        Top = new Color(0.7f, 0.18f, 0.14f), Sleeve = new Color(0.66f, 0.16f, 0.12f),
                        Trousers = new Color(0.66f, 0.58f, 0.42f), Shoes = new Color(0.2f, 0.15f, 0.1f),
                        Accent = new Color(0.42f, 0.3f, 0.17f),
                        Vest = true,
                        HairStyle = NpcHair.Buzz, BeardStyle = NpcBeard.Long, HatStyle = NpcHat.Felt, Width = 0.05f, Nose = 0.010f, Arm = NpcArm.Staff, Scale = 0.98f, Pattern = NpcPattern.Plaid, Bare = false,
                    };
                case "vendeur":
                    // Théo, boutique de vol libre : polo orange, gilet bleu nuit, cheveux courts.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.8f, 0.6f, 0.47f), Hair = new Color(0.18f, 0.13f, 0.09f),
                        Top = new Color(0.93f, 0.45f, 0.12f), Sleeve = new Color(0.93f, 0.45f, 0.12f),
                        Trousers = new Color(0.22f, 0.24f, 0.27f), Shoes = new Color(0.1f, 0.1f, 0.12f),
                        Accent = new Color(0.1f, 0.16f, 0.36f),
                        Vest = true,
                        HairStyle = NpcHair.Volume, BeardStyle = NpcBeard.None, Width = -0.06f, Jaw = -0.10f, Chin = -0.006f, Nose = -0.010f, Glasses = true, Bare = true, Scale = 0.99f, Arm = NpcArm.Hip,
                    };
                case "moniteur":
                    // Julien, moniteur de l'école (v16) : polo rouge, gilet bleu marine, casquette, pantalon sombre.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.84f, 0.66f, 0.52f), Hair = new Color(0.22f, 0.16f, 0.1f),
                        Top = new Color(0.86f, 0.17f, 0.12f), Sleeve = new Color(0.86f, 0.17f, 0.12f),
                        Trousers = new Color(0.18f, 0.2f, 0.26f), Shoes = new Color(0.12f, 0.1f, 0.09f),
                        Accent = new Color(0.1f, 0.16f, 0.36f),
                        Vest = true,
                        HairStyle = NpcHair.Buzz, BeardStyle = NpcBeard.Stubble, HatStyle = NpcHat.Cap, Width = 0.02f, Jaw = 0.12f, Chin = 0.006f, Bare = true, Scale = 1.03f, Arm = NpcArm.Hip,
                    };
                case "organisateur":
                    // Hélène, organisatrice des compétitions : polo bleu roi, gilet jaune de course, cheveux attachés.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.9f, 0.72f, 0.6f), Hair = new Color(0.55f, 0.32f, 0.16f),
                        Top = new Color(0.12f, 0.27f, 0.65f), Sleeve = new Color(0.12f, 0.27f, 0.65f),
                        Trousers = new Color(0.2f, 0.22f, 0.26f), Shoes = new Color(0.9f, 0.9f, 0.9f),
                        Accent = new Color(1f, 0.82f, 0.15f),
                        Vest = true,
                        Woman = true, HairStyle = NpcHair.Bun, Width = -0.03f, Nose = -0.006f, Chin = 0.004f, Eyes = new Color(0.25f,0.42f,0.62f), Pattern = NpcPattern.Band, Scale = 1.02f, Arm = NpcArm.Hip,
                    };
                case "mathilde":
                    // Matylde (ex-Mathilde, v29), livreuse du hameau du Crêt (v26) : veste vert sapin, chignon, gilet jaune de livraison.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.86f, 0.7f, 0.58f), Hair = new Color(0.52f, 0.3f, 0.14f),
                        Top = new Color(0.2f, 0.45f, 0.36f), Sleeve = new Color(0.2f, 0.45f, 0.36f),
                        Trousers = new Color(0.3f, 0.3f, 0.36f), Shoes = new Color(0.2f, 0.15f, 0.1f),
                        Accent = new Color(0.95f, 0.8f, 0.2f),
                        Vest = true,
                        Woman = true, HairStyle = NpcHair.Bob, HatStyle = NpcHat.Cap, Width = 0.06f, Jaw = 0.10f, Chin = -0.008f, Eyes = new Color(0.35f,0.22f,0.12f), Pattern = NpcPattern.Band, Scale = 0.97f,
                    };
                case "ramon":
                    // Ramón, conseiller de la Crête (v26) : chemise blanche, barbe grise, chapeau de toile, gilet bleu.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.6f, 0.42f, 0.3f), Hair = new Color(0.62f, 0.62f, 0.6f),
                        Top = new Color(0.88f, 0.88f, 0.84f), Sleeve = new Color(0.88f, 0.88f, 0.84f),
                        Trousers = new Color(0.25f, 0.22f, 0.2f), Shoes = new Color(0.2f, 0.2f, 0.2f),
                        Accent = new Color(0.2f, 0.35f, 0.7f),
                        Vest = true,
                        HairStyle = NpcHair.Buzz, BeardStyle = NpcBeard.Full, HatStyle = NpcHat.Straw, Nose = 0.012f, Chin = 0.004f, Pattern = NpcPattern.Plain, Scale = 0.97f, Arm = NpcArm.Hip,
                    };
                case "gaspard":
                    // Gaspard, fermier des Prés (v26) : chemise à carreaux verte, pantalon de toile, chapeau de paille.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.8f, 0.6f, 0.45f), Hair = new Color(0.5f, 0.4f, 0.3f),
                        Top = new Color(0.35f, 0.5f, 0.25f), Sleeve = new Color(0.35f, 0.5f, 0.25f),
                        Trousers = new Color(0.35f, 0.25f, 0.15f), Shoes = new Color(0.25f, 0.15f, 0.1f),
                        Accent = new Color(0.8f, 0.3f, 0.2f),
                        HairStyle = NpcHair.Bald, BeardStyle = NpcBeard.Moustache, HatStyle = NpcHat.Straw, Width = 0.10f, Jaw = 0.18f, Chin = -0.006f, Nose = 0.008f, Pattern = NpcPattern.Plaid, Bare = true, Scale = 1.0f,
                    };
                case "elena":
                    // Elena, photographe du Cumulus (v26) : veste violette, bonnet orange, appareil au cou.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.9f, 0.74f, 0.62f), Hair = new Color(0.2f, 0.12f, 0.08f),
                        Top = new Color(0.36f, 0.22f, 0.45f), Sleeve = new Color(0.36f, 0.22f, 0.45f),
                        Trousers = new Color(0.15f, 0.15f, 0.18f), Shoes = new Color(0.4f, 0.25f, 0.1f),
                        Accent = new Color(0.9f, 0.6f, 0.1f),
                        Woman = true, HairStyle = NpcHair.Long, HatStyle = NpcHat.Beanie, Width = -0.05f, Eyes = new Color(0.32f,0.2f,0.1f), Camera = true, Scale = 1.0f,
                    };
                case "bruno":
                    // Bruno, loueur de matériel (v26) : polo blanc, gilet noir, barbe de trois jours, pantalon gris.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.7f, 0.5f, 0.36f), Hair = new Color(0.15f, 0.1f, 0.07f),
                        Top = new Color(0.95f, 0.95f, 0.92f), Sleeve = new Color(0.95f, 0.95f, 0.92f),
                        Trousers = new Color(0.3f, 0.32f, 0.36f), Shoes = new Color(0.1f, 0.1f, 0.1f),
                        Accent = new Color(0.9f, 0.25f, 0.15f),
                        Vest = true,
                        HairStyle = NpcHair.Bald, BeardStyle = NpcBeard.Full, Width = 0.06f, Jaw = 0.14f, Bare = true, Scale = 1.05f, Arm = NpcArm.Hip,
                    };
                case "chus":
                    // Chus, pilote-moniteur du Speedfly (v28) : casquette, gilet orange, polo bleu clair.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.78f, 0.58f, 0.44f), Hair = new Color(0.1f, 0.08f, 0.07f),
                        Top = new Color(0.2f, 0.6f, 0.85f), Sleeve = new Color(0.2f, 0.6f, 0.85f),
                        Trousers = new Color(0.2f, 0.2f, 0.22f), Shoes = new Color(0.9f, 0.9f, 0.92f),
                        Accent = new Color(0.95f, 0.5f, 0.1f),
                        Vest = true,
                        HairStyle = NpcHair.Buzz, BeardStyle = NpcBeard.None, HatStyle = NpcHat.Cap, Width = -0.02f, Jaw = 0.05f, Chin = 0.008f, Nose = 0.006f, Glasses = true, Shades = true, Bare = true, Scale = 1.0f,
                    };
                case "nieves":
                    // Nieves, hameau des Tuiles (v28) : chignon, tablier de cuisine rose, pantalon vert sombre.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.86f, 0.68f, 0.55f), Hair = new Color(0.3f, 0.18f, 0.1f),
                        Top = new Color(0.85f, 0.7f, 0.8f), Sleeve = new Color(0.85f, 0.7f, 0.8f),
                        Trousers = new Color(0.25f, 0.3f, 0.25f), Shoes = new Color(0.35f, 0.2f, 0.1f),
                        Accent = new Color(0.9f, 0.2f, 0.4f),
                        Apron = true,
                        Woman = true, HairStyle = NpcHair.Bun, Width = 0.08f, Jaw = 0.14f, Chin = -0.010f, Nose = 0.004f, Eyes = new Color(0.3f,0.18f,0.1f), Bare = true, Pattern = NpcPattern.Dots, Scale = 0.94f,
                    };
                case "odile":
                    // Odile, pente-école des Prés (v28) : polaire brique, bonnet, pantalon bleu-gris.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.9f, 0.75f, 0.65f), Hair = new Color(0.85f, 0.8f, 0.7f),
                        Top = new Color(0.6f, 0.3f, 0.2f), Sleeve = new Color(0.6f, 0.3f, 0.2f),
                        Trousers = new Color(0.3f, 0.3f, 0.4f), Shoes = new Color(0.2f, 0.2f, 0.2f),
                        Accent = new Color(0.2f, 0.5f, 0.3f),
                        Fleece = true,
                        Woman = true, HairStyle = NpcHair.Bob, HatStyle = NpcHat.Beanie, Width = 0.03f, Jaw = 0.06f, Eyes = new Color(0.3f,0.45f,0.6f), Glasses = true, Scarf = true, Scale = 0.95f,
                    };
                case "chusin":
                    // Chusín, Décollage de la Brise (v30) : casquette bleu pétrole, polo blanc, pantalon beige, barbe courte.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.7f, 0.5f, 0.36f), Hair = new Color(0.12f, 0.09f, 0.07f),
                        Top = new Color(0.94f, 0.94f, 0.92f), Sleeve = new Color(0.94f, 0.94f, 0.92f),
                        Trousers = new Color(0.7f, 0.62f, 0.45f), Shoes = new Color(0.25f, 0.2f, 0.15f),
                        Accent = new Color(0.1f, 0.35f, 0.42f),
                        HairStyle = NpcHair.Volume, BeardStyle = NpcBeard.Stubble, HatStyle = NpcHat.Cap, Width = 0.04f, Jaw = 0.06f, Nose = -0.004f, Bare = true, Pattern = NpcPattern.Stripes, Scale = 0.97f,
                    };
                case "elias":
                    // Elias, moniteur des Alpages (v30) : gilet vert forêt, bonnet, pantalon gris.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.86f, 0.68f, 0.55f), Hair = new Color(0.5f, 0.36f, 0.2f),
                        Top = new Color(0.3f, 0.45f, 0.3f), Sleeve = new Color(0.3f, 0.45f, 0.3f),
                        Trousers = new Color(0.4f, 0.4f, 0.42f), Shoes = new Color(0.2f, 0.14f, 0.1f),
                        Accent = new Color(0.9f, 0.6f, 0.15f),
                        Vest = true,
                        HairStyle = NpcHair.Swept, BeardStyle = NpcBeard.Moustache, HatStyle = NpcHat.Beanie, Width = -0.05f, Chin = 0.010f, Nose = 0.004f, Scale = 1.04f, Arm = NpcArm.Hip,
                    };
                case "adan":
                    // Adan, défis du Cumulus (v30) : polaire grise, cheveux bouclés, tablier de service absent.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.6f, 0.42f, 0.3f), Hair = new Color(0.08f, 0.06f, 0.05f),
                        Top = new Color(0.55f, 0.58f, 0.62f), Sleeve = new Color(0.55f, 0.58f, 0.62f),
                        Trousers = new Color(0.2f, 0.22f, 0.26f), Shoes = new Color(0.8f, 0.8f, 0.8f),
                        Accent = new Color(0.8f, 0.25f, 0.2f),
                        Fleece = true,
                        HairStyle = NpcHair.Volume, BeardStyle = NpcBeard.None, Width = 0f, Jaw = -0.04f, Nose = -0.006f, Scale = 1.02f,
                    };
                case "julia":
                    // Julia, conteuse de la vallée (v30) : châle bordeaux, cheveux longs, chapeau de paille.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.92f, 0.78f, 0.68f), Hair = new Color(0.75f, 0.6f, 0.4f),
                        Top = new Color(0.5f, 0.15f, 0.22f), Sleeve = new Color(0.5f, 0.15f, 0.22f),
                        Trousers = new Color(0.3f, 0.26f, 0.22f), Shoes = new Color(0.3f, 0.2f, 0.12f),
                        Accent = new Color(0.9f, 0.8f, 0.5f),
                        Woman = true, HairStyle = NpcHair.Long, HatStyle = NpcHat.Straw, Width = -0.02f, Chin = 0.006f, Nose = 0.004f, Eyes = new Color(0.28f,0.44f,0.4f), Scarf = true, Pattern = NpcPattern.Stripes, Scale = 1.0f,
                    };
                case "flavie":
                    // Flavie, conseillère de Port-Thermique (v30) : anorak jaune, cheveux attachés, pantalon noir.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.88f, 0.7f, 0.58f), Hair = new Color(0.4f, 0.25f, 0.14f),
                        Top = new Color(0.95f, 0.8f, 0.15f), Sleeve = new Color(0.95f, 0.8f, 0.15f),
                        Trousers = new Color(0.12f, 0.12f, 0.14f), Shoes = new Color(0.15f, 0.15f, 0.15f),
                        Accent = new Color(0.2f, 0.3f, 0.5f),
                        Vest = true,
                        Woman = true, HairStyle = NpcHair.Tail, Width = 0.02f, Jaw = -0.04f, Nose = -0.008f, Eyes = new Color(0.35f,0.24f,0.12f), Glasses = true, Pattern = NpcPattern.Band, Scale = 0.99f,
                    };
                case "gardien":
                    // v33 : gardien du refuge du Cumulus : barbe grise, gilet rouge, pantalon vert sombre.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.72f, 0.52f, 0.4f), Hair = new Color(0.7f, 0.7f, 0.68f),
                        Trousers = new Color(0.22f, 0.3f, 0.22f), Shoes = new Color(0.2f, 0.16f, 0.12f),
                        Accent = new Color(0.8f, 0.15f, 0.12f),
                        Vest = true,
                        HairStyle = NpcHair.Swept, BeardStyle = NpcBeard.Full, Width = 0.07f, Jaw = 0.08f, Nose = 0.010f, Pattern = NpcPattern.Plaid, Scale = 1.03f, Arm = NpcArm.Hip, Top = new Color(0.75f,0.72f,0.64f), Sleeve = new Color(0.75f,0.72f,0.64f),
                    };
                case "lima":
                    // Lima, troc à l'atterrissage du Lac (v30) : tablier de toile vert olive, bonnet, cheveux courts.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.8f, 0.6f, 0.46f), Hair = new Color(0.2f, 0.14f, 0.1f),
                        Top = new Color(0.85f, 0.85f, 0.8f), Sleeve = new Color(0.85f, 0.85f, 0.8f),
                        Trousers = new Color(0.25f, 0.3f, 0.2f), Shoes = new Color(0.35f, 0.25f, 0.15f),
                        Accent = new Color(0.4f, 0.5f, 0.25f),
                        Apron = true,
                        HairStyle = NpcHair.Buzz, BeardStyle = NpcBeard.Goatee, HatStyle = NpcHat.Beanie, Width = 0.03f, Chin = -0.004f, Bare = true, Pattern = NpcPattern.Stripes, Scale = 0.96f,
                    };
                case "aubin":
                    // v33 (V33-ENIGMES) : Aubin, ermite conteur : barbe blanche, cape vert sombre, bâton de marche.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.8f, 0.6f, 0.46f), Hair = new Color(0.9f, 0.9f, 0.88f),
                        Top = new Color(0.26f, 0.36f, 0.24f), Sleeve = new Color(0.22f, 0.31f, 0.2f),
                        Trousers = new Color(0.3f, 0.24f, 0.18f), Shoes = new Color(0.2f, 0.15f, 0.1f),
                        Accent = new Color(0.55f, 0.4f, 0.22f),
                        HairStyle = NpcHair.Swept, BeardStyle = NpcBeard.Long, HatStyle = NpcHat.Felt, Width = -0.06f, Nose = 0.014f, Chin = 0.012f, Arm = NpcArm.Staff, Scarf = true, Scale = 0.99f,
                    };
                case "anna":
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.88f, 0.72f, 0.6f), Hair = new Color(0.86f, 0.72f, 0.42f),
                        Top = new Color(0.1f, 0.38f, 0.58f), Sleeve = new Color(0.1f, 0.38f, 0.58f),
                        Trousers = new Color(0.28f, 0.3f, 0.33f), Shoes = new Color(0.7f, 0.15f, 0.1f),
                        Accent = new Color(0.92f, 0.45f, 0.1f),
                        Fleece = true,
                        Woman = true, HairStyle = NpcHair.Tail, HatStyle = NpcHat.Beanie, Width = 0.04f, Jaw = 0.04f, Eyes = new Color(0.25f,0.42f,0.62f), Scale = 1.03f, Arm = NpcArm.Hip,
                    };
                default:
                    return new NpcLook
                    {
                        Id = "lucie", Skin = new Color(0.93f, 0.8f, 0.68f), Hair = new Color(0.36f, 0.22f, 0.12f),
                        Top = new Color(0.94f, 0.93f, 0.9f), Sleeve = new Color(0.94f, 0.93f, 0.9f),
                        Trousers = new Color(0.14f, 0.18f, 0.3f), Shoes = new Color(0.35f, 0.2f, 0.1f),
                        Accent = new Color(0.12f, 0.42f, 0.3f),
                        Apron = true,
                        Woman = true, HairStyle = NpcHair.Bob, Width = -0.02f, Nose = -0.006f, Eyes = new Color(0.35f,0.24f,0.12f), Bare = true, Scale = 0.98f,
                    };
            }
        }
    }
}
