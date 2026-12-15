using System.Collections.Generic;

// Transport réseau ABSTRAIT du multijoueur (chantier 3, étapes 2 à 6) : tout ce que le jeu demande à un transport tient dans
// cette interface. Deux implémentations :
//   - `FakeNetTransport` (Sim/Net) : relais en mémoire, latence, gigue et pertes simulées à graine : sert aux tests et au mode
//     « local factice » du menu (deux joueurs simulés dans le même processus) ;
//   - Photon Fusion 2, Shared Mode (`FusionNetTransport`, Game/Net/Fusion, assemblage `ChMickair.NetFusion`, compilé seulement si le
//     SDK est importé) : `INetTransport` est la seule couture, rien d'autre ne change.
//
// Contrat (le même pour toute implémentation) :
//   - trois canaux : Control (fiable, ordonné : lobby, lancement, remplacement), Command (non fiable, 15 Hz : 5 octets de
//     commandes) et Snapshot (non fiable, 1 Hz : 66 octets) ;
//   - les événements se lisent par `Poll` (aucun rappel : tout se passe dans le fil de simulation du jeu) ;
//   - `SharedTimeS` est une horloge COMMUNE à tous les pairs de la salle (Fusion : horloge locale + écart NTP vers le maître de la salle, voir `NetTimeSync` ; factice :
//     l'horloge du relais) : la manche en dérive son tick partagé (StartTick de la config) ;
//   - une salle contient 6 pairs au plus (NetSessionConfig.MaxPlayers) : le 7e est refusé avec `RoomFull` (NET_ROOM_FULL).
namespace ChMickair.Sim
{
    public enum NetChannel : byte { Control = 0, Command = 1, Snapshot = 2 }

    public enum NetRefusal : byte { None = 0, RoomFull = 1, UnknownCode = 2, RoomClosed = 3, Unreachable = 4 }

    public enum NetEventKind : byte
    {
        /// <summary>Entré dans la salle (créée ou rejointe) : `LocalPeer`, `HostPeer` et `Peers` sont valables.</summary>
        Joined,
        /// <summary>Entrée refusée : voir `Refusal`.</summary>
        JoinRefused,
        /// <summary>Un autre pair est arrivé (`Peer`).</summary>
        PeerJoined,
        /// <summary>Un pair est parti (`Peer`) : fermeture volontaire ou connexion perdue.</summary>
        PeerLeft,
        /// <summary>L'hôte a changé (`Peer` = nouvel hôte), après le départ de l'ancien.</summary>
        HostChanged,
        /// <summary>Paquet reçu (`Peer` = émetteur, `Channel`, `Data`).</summary>
        Data,
        /// <summary>La salle n'existe plus (ou connexion coupée).</summary>
        Closed,
    }

    public sealed class NetEvent
    {
        public NetEventKind Kind;
        public int Peer;
        public NetChannel Channel;
        public byte[] Data;
        public NetRefusal Refusal;
    }

    public interface INetTransport
    {
        /// <summary>Faux si le service est indisponible (Fusion non installé, AppId absent) : le menu l'explique et désactive « En ligne ».</summary>
        bool Available { get; }
        /// <summary>Raison de l'indisponibilité (clé de texte), vide si disponible.</summary>
        string UnavailableKey { get; }
        bool InRoom { get; }
        int LocalPeer { get; }
        int HostPeer { get; }
        bool IsHost { get; }
        string RoomCode { get; }
        /// <summary>Pairs présents (soi compris), dans l'ordre d'arrivée.</summary>
        IReadOnlyList<int> Peers { get; }
        /// <summary>Horloge commune (s) : la même pour tous les pairs, à la précision du réseau près.</summary>
        double SharedTimeS { get; }

        /// <summary>Crée une salle ; renvoie son code à 6 caractères (alphabet NetRoomCode). L'entrée se confirme par `Joined`.</summary>
        string CreateRoom(int maxPeers);
        /// <summary>Rejoint la salle `code` : `Joined` ou `JoinRefused`.</summary>
        void JoinRoom(string code);
        /// <summary>Ferme ou rouvre la salle aux nouveaux arrivants (l'hôte la ferme au lancement de la manche).</summary>
        void SetRoomOpen(bool open);
        void Leave();

        /// <summary>Envoie `data` à `peer` (−1 : tous les autres pairs).</summary>
        void Send(int peer, NetChannel channel, byte[] data, int count);
        bool Poll(out NetEvent e);
    }

    /// <summary>Code de salle à 6 caractères, alphabet sans ambiguïté (ni 0, 1, I, L, O).</summary>
    public static class NetRoomCode
    {
        public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
        public const int Length = 6;

        /// <summary>Majuscules, sans espaces ni tirets ; « » si le résultat n'a pas la forme d'un code.</summary>
        public static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char c in raw)
            {
                if (c == ' ' || c == '-' || c == '\t') continue;
                sb.Append(char.ToUpperInvariant(c));
            }
            var s = sb.ToString();
            if (s.Length != Length) return "";
            foreach (char c in s) if (Alphabet.IndexOf(c) < 0) return "";
            return s;
        }
    }
}
