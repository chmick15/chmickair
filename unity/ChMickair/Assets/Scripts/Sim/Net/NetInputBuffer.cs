using System.Collections.Generic;

// Tampon de commandes d'un pilote distant (socle multijoueur, partie PURE).
//
// Le réseau livre les paquets en désordre, en double, en retard, et parfois pas du tout.
// Ce tampon :
//  - refuse les retards (tick déjà servi) et les trous trop grands (au-delà de `MaxLagTicks`,
//    la session doit resynchroniser au lieu de rejouer un passé périmé) ;
//  - sert `Sample(tick)` : la commande la plus récente reçue pour ce tick ou avant. Un trou
//    (paquet perdu) tient la dernière commande reçue — les rampes de `FlightControls`
//    lissent déjà la commande, un trou de quelques ticks est invisible ;
//  - signale la pénurie (`Starved`) : le pilote distant ne nous a rien envoyé depuis
//    `StarveAfterTicks`. La session peut alors afficher « X ne répond plus » et, au délai
//    de déconnexion, lâcher les commandes (remplacer par des mains en l'air).
namespace ChMickair.Sim
{
    public sealed class NetInputBuffer
    {
        struct Entry { public long Tick; public NetInput Input; }

        readonly List<Entry> _entries = new List<Entry>();
        long _sampledTick = -1;
        NetInput _last;

        /// <summary>Écart maximal accepté entre deux paquets (240 ticks = 2 s à 120 Hz) :
        // au-delà, le paquet est refusé et la session doit resynchroniser.</summary>
        public const int MaxLagTicks = 240;
        /// <summary>Silence au-delà duquel `Sample` passe `Starved` à vrai (30 ticks = 0,25 s).</summary>
        public const int StarveAfterTicks = 30;
        /// <summary>Passe gardés en mémoire derrière le tick servi (600 ticks = 5 s).</summary>
        const int KeepPastTicks = 600;

        public int Count => _entries.Count;
        /// <summary>Dernier tick accepté (−1 : rien reçu).</summary>
        public long LastTick { get; private set; } = -1;
        /// <summary>Vrai si le dernier `Sample` est au-delà du dernier paquet de plus de `StarveAfterTicks`.</summary>
        public bool Starved { get; private set; }

        /// <summary>Ajoute un paquet. Renvoie faux si le tick est déjà dépassé (doublon, retard)
        // ou si le trou depuis le dernier paquet dépasse `MaxLagTicks`.</summary>
        public bool Push(long tick, in NetInput input)
        {
            if (tick < 0) return false;
            if (tick <= LastTick) return false;
            if (LastTick >= 0 && tick - LastTick > MaxLagTicks) return false;
            _entries.Add(new Entry { Tick = tick, Input = input });
            LastTick = tick;
            return true;
        }

        /// <summary>Commande à appliquer au `tick` donné : la plus récente reçue à ce tick ou
        // avant (tenir la dernière dans un trou ou en pénurie ; mains en l'air avant le premier
        // paquet). Avance aussi le nettoyage des passes consommés.</summary>
        public NetInput Sample(long tick)
        {
            if (_entries.Count == 0)
            {
                Starved = _sampledTick >= 0 && tick > LastTick + StarveAfterTicks;
                return _last;
            }
            if (tick < _entries[0].Tick)
            {
                Starved = _sampledTick >= 0;
                return _last;
            }
            int idx = 0;
            for (int i = _entries.Count - 1; i >= 0; i--)
                if (_entries[i].Tick <= tick) { idx = i; break; }
            _last = _entries[idx].Input;
            _sampledTick = tick;
            // Pénurie : aucun paquet servi récent ET aucun paquet plus récent en réserve.
            // Un flux lent mais vivant (paquets espacés) n'est pas une pénurie.
            bool recent = tick <= _entries[idx].Tick + StarveAfterTicks;
            bool upcoming = idx + 1 < _entries.Count && _entries[idx + 1].Tick <= tick + StarveAfterTicks;
            Starved = !recent && !upcoming;
            // Passe strictement antérieurs au tick servi : consommés, on peut les retirer.
            int keep = 0;
            while (keep < idx && tick - _entries[keep].Tick > KeepPastTicks) keep++;
            if (keep > 0) _entries.RemoveRange(0, keep);
            return _last;
        }

        /// <summary>Lâche tout (déconnexion, fin de manche) ; les `Sample` suivants rendent
        // `zero` jusqu'au prochain paquet.</summary>
        public void Reset()
        {
            _entries.Clear();
            LastTick = -1;
            _sampledTick = -1;
            _last = default;
            Starved = false;
        }

    }
}
