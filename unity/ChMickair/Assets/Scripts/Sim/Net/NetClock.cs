// Alignement des ticks entre deux clients (socle multijoueur, partie PURE).
//
// Chaque paquet de commandes est estampillé du tick de simulation VISÉ chez son émetteur.
// Pour le jouer au bon moment chez nous, il faut estimer l'écart entre les deux horloges de
// simulation — d'autant plus fiable que le paquet a voyagé vite. C'est l'idée de NTP : on
// garde l'estimation du plus petit écart jamais observé (le paquet le plus rapide est celui
// qui a subi le moins de latence).
//
// Le transport (Fusion) donne aussi son délai aller-retour ; quand il est disponible, la
// session peut ne faire confiance qu'aux observations à faible RTT (voir le kit de branchage).
namespace ChMickair.Sim
{
    public sealed class NetClock
    {
        long _offset;
        bool _has;

        public bool Ready => _has;
        /// <summary>Écart estimé : tick distant = tick local + `OffsetTicks`.</summary>
        public long OffsetTicks => _offset;

        /// <summary>Observe une paire (tick distant, tick local au moment de la réception).
        // Renvoie vrai si l'estimation a été améliorée (paquet plus rapide que les précédents).</summary>
        public bool Observe(long remoteTick, long localTick)
        {
            long off = remoteTick - localTick;
            if (!_has)
            {
                _offset = off;
                _has = true;
                return true;
            }
            if (off < _offset)
            {
                _offset = off;   // le plus petit écart = le paquet le moins retardé
                return true;
            }
            return false;
        }

        /// <summary>Traduit un tick distant en tick local (au plus tôt : l'observation affine
        // l'estimation vers le bas, jamais vers le haut).</summary>
        public long ToLocal(long remoteTick) => remoteTick - _offset;

        public void Reset() { _has = false; _offset = 0; }
    }
}
