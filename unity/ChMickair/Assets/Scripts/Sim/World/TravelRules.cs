namespace ChMickair.Sim
{
    /// <summary>Verrou de déplacement (v20, bloquant 1 des tests v19) : pendant un trajet (navette, téléphérique, attente à
    /// quai) on ne se téléporte pas. « Aller à… », la carte et « Reprendre où tu étais » sont alors refusés avec « Termine
    /// ton trajet » ; si une téléportation parvenait malgré tout, l'état de trajet est remis à zéro (Walker.Teleport).
    /// Une marche suivant un itinéraire (carte, GPS) n'est pas un trajet : elle s'arrête proprement à la téléportation.
    /// Pure (sans Unity).</summary>
    public static class TravelRules
    {
        /// <summary>Vrai pendant un trajet : navette en route, cabine embarquée ou en approche, attente à quai.</summary>
        public static bool Travelling(bool shuttling, bool cableBusy, bool cableWaiting)
            => shuttling || cableBusy || cableWaiting;

        /// <summary>Une téléportation est refusée pendant un trajet.</summary>
        public static bool TeleportAllowed(bool shuttling, bool cableBusy, bool cableWaiting)
            => !Travelling(shuttling, cableBusy, cableWaiting);
    }
}
