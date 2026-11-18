namespace ChMickair.Sim
{
    /// <summary>Décollage par fœhn (v17) : le bulletin déconseille le vol, mais le décollage n'est pas interdit. Un premier
    /// appel (touche E) ne décolle pas : il demande confirmation (« Décoller quand même ? »). Un second appel dans les
    /// ConfirmWindowS secondes suivantes décolle. Hors fœhn, le décollage est toujours permis, sans question.
    /// Fonction pure : le temps (s) vient de l'appelant (horloge réelle de l'interface).</summary>
    public sealed class FoehnGate
    {
        /// <summary>Durée (s) pendant laquelle la confirmation reste valable.</summary>
        public const double ConfirmWindowS = 8.0;

        double _askedAt = double.NegativeInfinity;

        /// <summary>Vrai si le décollage peut avoir lieu maintenant. `foehn` : le préréglage en cours est le fœhn.</summary>
        public bool TryLaunch(bool foehn, double nowS)
        {
            if (!foehn) { _askedAt = double.NegativeInfinity; return true; }
            if (nowS - _askedAt <= ConfirmWindowS)
            {
                _askedAt = double.NegativeInfinity;
                return true;
            }
            _askedAt = nowS;
            return false;
        }

        /// <summary>Vrai tant que la question « Décoller quand même ? » attend une seconde pression.</summary>
        public bool Pending(double nowS) => nowS - _askedAt <= ConfirmWindowS;

        /// <summary>Oublie la question en attente (changement de lieu, de mode ou de préréglage).</summary>
        public void Reset() => _askedAt = double.NegativeInfinity;
    }
}
