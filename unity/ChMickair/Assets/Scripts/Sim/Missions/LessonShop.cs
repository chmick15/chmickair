using System;
using System.Collections.Generic;

// Chantier 1b, L5 : leçon « Choisir sa voile » (parcours « Ta voile », index 55), qui se fait À LA BOUTIQUE, à pied. Ouverte après
// le premier vol (`premier_vol`, qui donne le brevet de décollage), pour que le joueur sache choisir la taille d'une voile selon
// son poids total volant (PTV) avant de passer au thermique et à la distance. Quatre actions explicites du joueur, chacune
// vérifiée sur un événement du jeu (LessonFlags, posé par la boutique) : ouvrir la boutique, choisir une taille « dans la
// plage », l'essayer, puis l'acheter ou l'équiper. Aucune validation passive : sans ces gestes, rien ne se coche. La leçon ne vole
// pas : pas de météo, pas de décollage, pas d'échec possible (elle se quitte par le menu « Arrêter »). Le moniteur valide à la
// fin (fenêtre de résultat habituelle). L'achat hors PTV n'est jamais bloqué ailleurs (WingAdvice) : seule cette leçon exige une
// taille dans la plage.
namespace ChMickair.Sim
{
    /// <summary>Identifiant et événements de la leçon « Choisir sa voile » (noms posés par la boutique).</summary>
    public static class ShopLesson
    {
        public const string Id = "choix_voile";
        /// <summary>Boutique ouverte (dialogue avec le vendeur) ; taille « dans la plage » sélectionnée dans la fiche d'une voile ;
        /// essai lancé sur une voile ; voile dans la plage achetée ou équipée.</summary>
        public const string Opened = "shop_open", SizeFit = "shop_size_fit", TriedOn = "shop_try", Chosen = "shop_choice";
        /// <summary>Vendeur de la boutique de vol libre (PNJ) : le GPS de la leçon le désigne.</summary>
        public const string VendorId = "vendeur";

        /// <summary>Vrai si une voile dans cet état de PTV valide « taille dans la plage » : dans la plage seulement (pas le bord).</summary>
        public static bool IsFit(FitStatus s) => s == FitStatus.Inside;
    }

    public static partial class LessonCatalog
    {
        /// <summary>Parcours à une leçon : « Ta voile ».</summary>
        public const string TierWing = "voile";

        /// <summary>Index de la leçon « Choisir sa voile » (après les cinq figures à régime, 50 à 54).</summary>
        public const int ShopLessonIndex = 55;

        static LessonDef ShopLessonDef() => new LessonDef
        {
            Id = ShopLesson.Id, Index = ShopLessonIndex, Tier = TierWing, Start = LessonStart.Ground, Site = SoftSiteId, Preset = GroundPreset,
            NameKey = "V34L5_NAME", BriefKey = "V34L5_BRIEF", Requires = new[] { "premier_vol" }, AtShop = true, RewardCoins = 3,
        };

        static void BuildShopLesson(List<LessonStep> steps, LessonFlags f)
        {
            steps.Add(new LessonStep { TextKey = "V34L5_OPEN", OnFoot = true, Done = (pg, dt) => f.Has(ShopLesson.Opened) });
            steps.Add(new LessonStep { TextKey = "V34L5_SIZE", OnFoot = true, Done = (pg, dt) => f.Has(ShopLesson.SizeFit) });
            steps.Add(new LessonStep { TextKey = "V34L5_TRY", OnFoot = true, Done = (pg, dt) => f.Has(ShopLesson.TriedOn) });
            steps.Add(new LessonStep { TextKey = "V34L5_CHOOSE", OnFoot = true, Done = (pg, dt) => f.Has(ShopLesson.Chosen) });
        }
    }
}
