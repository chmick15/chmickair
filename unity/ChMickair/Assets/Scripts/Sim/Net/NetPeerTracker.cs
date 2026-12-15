using System;
using System.Collections.Generic;

// Suivi des pairs d'une salle, PUR (aucune référence Fusion) : transforme les rappels bruts d'un transport réel (« un joueur
// est arrivé », « un joueur est parti », « le maître de la salle est X ») en la suite d'événements `NetEvent` que promet
// `INetTransport` : `Joined` une seule fois, quand le pair local ET l'hôte sont connus ; `PeerJoined` / `PeerLeft` ensuite, sans
// doublon ; `HostChanged` quand le maître change. Fusion Shared Mode appelle `OnPlayerJoined` dans un ordre qu'il ne garantit
// pas (le pair local avant ou après les autres) : ce suiveur absorbe ces cas, et reste testé hors Unity.
namespace ChMickair.Sim
{
    public sealed class NetPeerTracker
    {
        readonly List<int> _peers = new List<int>();
        readonly Queue<NetEvent> _out = new Queue<NetEvent>();
        bool _localSeen, _joined;

        public int Local { get; private set; } = -1;
        public int Host { get; private set; } = -1;
        public bool Joined => _joined;
        /// <summary>Pairs présents (soi compris), dans l'ordre d'arrivée.</summary>
        public IReadOnlyList<int> Peers => _peers;

        public void Reset()
        {
            _peers.Clear();
            _out.Clear();
            _localSeen = _joined = false;
            Local = Host = -1;
        }

        /// <summary>Le pair local est dans la salle (`id` ≥ 0).</summary>
        public void LocalJoined(int id)
        {
            if (id < 0) return;
            Local = id;
            _localSeen = true;
            if (!_peers.Contains(id)) _peers.Add(id);
            TryJoin();
        }

        /// <summary>Un pair (le local ou un autre) est entré dans la salle.</summary>
        public void PlayerJoined(int id)
        {
            if (id < 0) return;
            if (id == Local) { LocalJoined(id); return; }
            if (_peers.Contains(id)) return;
            _peers.Add(id);
            if (_joined) _out.Enqueue(new NetEvent { Kind = NetEventKind.PeerJoined, Peer = id });
        }

        public void PlayerLeft(int id)
        {
            if (id == Local || !_peers.Remove(id)) return;
            if (_joined) _out.Enqueue(new NetEvent { Kind = NetEventKind.PeerLeft, Peer = id });
        }

        /// <summary>Le maître de la salle (l'hôte) vaut `id` ; −1 = inconnu (ignoré). Appelable à chaque image : sans effet si rien ne change.</summary>
        public void SetMaster(int id)
        {
            if (id < 0 || id == Host) return;
            Host = id;
            if (!_joined) { TryJoin(); return; }
            if (!_peers.Contains(id)) _peers.Add(id);
            _out.Enqueue(new NetEvent { Kind = NetEventKind.HostChanged, Peer = id });
        }

        void TryJoin()
        {
            if (_joined || !_localSeen || Host < 0) return;
            _joined = true;
            if (!_peers.Contains(Host)) _peers.Add(Host);
            _out.Enqueue(new NetEvent { Kind = NetEventKind.Joined, Peer = Local });
        }

        public bool Dequeue(out NetEvent e)
        {
            if (_out.Count == 0) { e = null; return false; }
            e = _out.Dequeue();
            return true;
        }
    }

    /// <summary>Clé de flux fiable d'un paquet : quatre entiers (la clé `ReliableKey` de Fusion) = canal, numéro d'envoi, ÉMETTEUR.
    /// Le numéro évite que deux paquets en vol partagent la même clé (Fusion réassemble par clé) ; l'émetteur voyage dans la clé parce
    /// que Fusion n'indique pas l'émetteur d'une donnée fiable RELAYÉE entre deux clients (mesuré : le rappel donne le pair local).</summary>
    public static class NetChannelKey
    {
        public const int Magic = 0x434D4100;   // « CMA »
        /// <summary>Canal interne (synchronisation d'horloge) : jamais livré au jeu.</summary>
        public const int SyncChannel = 3;
        /// <summary>Canal d'un lot de paquets du jeu (voir `NetBundle`) : c'est le seul canal que le transport envoie pour les données du jeu.</summary>
        public const int BundleChannel = 4;

        public static void Pack(int channel, int seq, int sender, out int a, out int b, out int c, out int d)
        {
            a = Magic | (channel & 0xFF);
            b = seq;
            c = sender;
            d = 0;
        }

        public static bool Unpack(int a, int b, int c, out int channel, out int seq, out int sender)
        {
            channel = a & 0xFF;
            seq = b;
            sender = c;
            return (a & ~0xFF) == Magic && channel <= BundleChannel;
        }
    }

    /// <summary>Lot de paquets du jeu pour un même destinataire : `[canal:1][longueur:2][données]` répétés. Le transport Fusion groupe ainsi
    /// tout ce qui part vers un pair en un seul envoi fiable tous les 0,1 s au plus (les données fiables de Fusion servent mal 15 envois par
    /// seconde : mesuré, file qui gonfle à ce rythme, voir ADR-041).</summary>
    public sealed class NetBundle
    {
        public const int MaxBytes = 1000;
        readonly byte[] _buf = new byte[MaxBytes];
        int _len;
        public int Count { get; private set; }
        public int Length => _len;
        public byte[] Buffer => _buf;

        public void Clear() { _len = 0; Count = 0; }

        /// <summary>Ajoute un paquet ; faux si le lot est plein (l'appelant l'envoie, le vide, puis réessaie).</summary>
        public bool Add(int channel, byte[] data, int count)
        {
            if (count < 0 || count > 0xFFFF || _len + 3 + count > MaxBytes) return false;
            _buf[_len++] = (byte)channel;
            _buf[_len++] = (byte)count;
            _buf[_len++] = (byte)(count >> 8);
            Array.Copy(data, 0, _buf, _len, count);
            _len += count;
            Count++;
            return true;
        }

        /// <summary>Lit le paquet suivant d'un lot reçu : faux à la fin ou si le lot est tronqué. `pos` avance.</summary>
        public static bool Next(byte[] frame, int total, ref int pos, out int channel, out byte[] data)
        {
            channel = 0; data = null;
            if (frame == null || pos + 3 > total) return false;
            channel = frame[pos];
            int n = frame[pos + 1] | (frame[pos + 2] << 8);
            if (pos + 3 + n > total) return false;
            data = new byte[n];
            Array.Copy(frame, pos + 3, data, 0, n);
            pos += 3 + n;
            return true;
        }
    }

    /// <summary>Horloge commune d'une salle, estimée à la manière de NTP : le maître de la salle est la référence ; les autres
    /// pairs lui envoient `Ping(t0)`, il répond `Pong(t0, tMaître)`, et l'écart `tMaître + rtt/2 − maintenant` se lisse (plus petit
    /// rtt retenu, recalage progressif de 5 ms au plus par mesure, sauf premier calage et écart > 0,25 s). Le temps local est
    /// `Time.realtimeSinceStartupAsDouble` côté jeu ; ici tout est en secondes passées en paramètre (testable).</summary>
    public sealed class NetTimeSync
    {
        public const double SnapS = 0.25;
        public const double MaxStepS = 0.005;

        double _offset;
        double _bestRtt = double.MaxValue;
        public bool Synced { get; private set; }
        /// <summary>Écart ajouté à l'horloge locale pour obtenir l'horloge commune.</summary>
        public double Offset => _offset;
        public double LastRttS { get; private set; }
        public int Samples { get; private set; }

        public double Shared(double local) => local + _offset;

        /// <summary>Le pair local devient la référence (maître) : son horloge commune continue telle quelle (pas de saut après une migration).</summary>
        public void BecomeReference()
        {
            Synced = true;
            _bestRtt = double.MaxValue;
        }

        /// <summary>Un autre pair devient la référence : on garde l'écart actuel et on se recale à la prochaine mesure.</summary>
        public void ReferenceChanged() { _bestRtt = double.MaxValue; }

        public void Reset() { _offset = 0; _bestRtt = double.MaxValue; Synced = false; LastRttS = 0; Samples = 0; }

        /// <summary>Un `Pong` revient : `t0` = notre horloge locale à l'envoi du `Ping`, `tRef` = horloge commune du maître à sa réponse, `now` = notre horloge locale à la réception.</summary>
        public void Observe(double t0, double tRef, double now)
        {
            double rtt = now - t0;
            if (rtt < 0) return;
            Samples++;
            LastRttS = rtt;
            double target = tRef + rtt * 0.5 - now;
            if (!Synced) { _offset = target; Synced = true; _bestRtt = rtt; return; }
            if (rtt > _bestRtt * 1.5 + 0.005) { _bestRtt = _bestRtt * 1.05 + 0.0005; return; }   // mesure bruitée : on la laisse passer
            _bestRtt = Math.Min(_bestRtt, rtt);
            double diff = target - _offset;
            if (Math.Abs(diff) > SnapS) _offset = target;
            else _offset += Math.Max(-MaxStepS, Math.Min(MaxStepS, diff));
        }

        // ---- trames de synchronisation (canal interne) : 1 octet de type + 2 flottants 64 bits, little-endian explicite

        public const int FrameSize = 17;

        public static byte[] EncodePing(double t0) => Encode(0, t0, 0);
        public static byte[] EncodePong(double t0, double tRef) => Encode(1, t0, tRef);

        static byte[] Encode(byte type, double a, double b)
        {
            var f = new byte[FrameSize];
            f[0] = type;
            WriteDouble(f, 1, a);
            WriteDouble(f, 9, b);
            return f;
        }

        /// <summary>Lit une trame : type 0 = ping (`a` = t0), 1 = pong (`a` = t0, `b` = tRef). Faux si elle est trop courte ou d'un autre type.</summary>
        public static bool Decode(byte[] f, int count, out int type, out double a, out double b)
        {
            type = -1; a = b = 0;
            if (f == null || count < FrameSize || f[0] > 1) return false;
            type = f[0];
            a = ReadDouble(f, 1);
            b = ReadDouble(f, 9);
            return !(double.IsNaN(a) || double.IsNaN(b));
        }

        static void WriteDouble(byte[] buf, int at, double v)
        {
            long bits = BitConverter.DoubleToInt64Bits(v);
            for (int i = 0; i < 8; i++) buf[at + i] = (byte)(bits >> (8 * i));
        }

        static double ReadDouble(byte[] buf, int at)
        {
            long bits = 0;
            for (int i = 0; i < 8; i++) bits |= (long)buf[at + i] << (8 * i);
            return BitConverter.Int64BitsToDouble(bits);
        }
    }
}
