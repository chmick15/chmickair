namespace ChMickair.Sim.Hud
{
    /// <summary>Panneau modal visible au sol (retours client essai semaine 1, 2026-12-14 : « chevauchement des menus »).</summary>
    public enum Modal { None = 0, External = 1, FlightBilan = 2, GroundMenu = 3 }

    /// <summary>Règle des modales au sol, pure : jamais deux panneaux visibles ensemble. Ordre : une fenêtre extérieure
    /// (résultat de compétition, moniteur) passe avant tout ; puis le bilan de vol ; puis, à sa fermeture, le menu « Au sol ».
    /// La liste d'étapes « Voile à remettre » n'est pas une modale : elle se masque tant qu'une modale est ouverte.</summary>
    public static class ModalOrder
    {
        /// <summary>L'unique modale visible parmi celles demandées (`None` si aucune).</summary>
        public static Modal Visible(bool external, bool bilan, bool ground)
        {
            if (external) return Modal.External;
            if (bilan) return Modal.FlightBilan;
            if (ground) return Modal.GroundMenu;
            return Modal.None;
        }

        /// <summary>Le menu « Au sol » peut s'ouvrir (ni fenêtre extérieure, ni bilan à l'écran).</summary>
        public static bool GroundMenuMayOpen(bool external, bool bilan) => Visible(external, bilan, true) == Modal.GroundMenu;

        /// <summary>La liste d'étapes (guide de remise) ne s'affiche que sans aucune modale.</summary>
        public static bool StepsListAllowed(bool external, bool bilan, bool ground) => Visible(external, bilan, ground) == Modal.None;
    }
}
