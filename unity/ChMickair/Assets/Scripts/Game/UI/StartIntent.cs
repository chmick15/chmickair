namespace ChMickair.Game.UI
{
    /// <summary>Choix fait sur l'écran titre (v20), lu par la Vallée à son réveil (ValleyBootstrap.Awake) :
    /// « Continuer » reprend la position enregistrée ; « Nouvelle partie » (après « Recommencer » si besoin) ouvre
    /// l'accueil du premier lancement. Sans choix (lancement direct de la Vallée), le menu ne s'ouvre pas.</summary>
    public static class StartIntent
    {
        public enum Kind { Free, Continue, NewGame }

        /// <summary>Choix en attente pour la prochaine scène « Vallee ».</summary>
        public static Kind Next = Kind.Free;

        /// <summary>Lit le choix en attente et le remet à « libre ».</summary>
        public static Kind Take()
        {
            var k = Next;
            Next = Kind.Free;
            return k;
        }
    }
}
