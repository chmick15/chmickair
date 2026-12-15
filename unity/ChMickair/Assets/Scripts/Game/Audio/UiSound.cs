namespace ChMickair.Game.Audio
{
    /// <summary>Sons d'interface (API : GameAudio.Play). Mêmes sons que l'ancien jeu (game/src/core/ui_sounds.gd).</summary>
    public enum UiSound
    {
        /// <summary>Clic bref (bouton, menu).</summary>
        Click,
        /// <summary>« Ka-ching » : achat.</summary>
        Purchase,
        /// <summary>Tintement court : pièce ramassée.</summary>
        Coin,
        /// <summary>Blip montant : objet ramassé.</summary>
        Pickup,
        /// <summary>Note grave : refus (pas assez de pièces…).</summary>
        Deny,
        /// <summary>Arpège brillant : pièce spéciale apparue ou ramassée (v25).</summary>
        Special,
        /// <summary>Tic très discret au déplacement du focus dans les menus (bloc 5 ; jamais joué directement : GameAudio.PlayFocusTick).</summary>
        FocusTick,
    }
}
