using System;
using System.Collections.Generic;

// Transport FACTICE (chantier 3) : relais en mémoire derrière `INetTransport`, pour tester sans Photon et pour le mode « local
// factice » du menu. Le relais (`FakeNetHub`) simule un réseau : latence fixe + gigue, pertes (canaux non fiables seulement),
// livraison dans l'ordre de l'échéance ; le canal Control est fiable et ordonné par lien. Tout vient d'une graine : un scénario
// rejoue à l'identique. L'horloge du relais (`Now`) est l'horloge commune des pairs (`SharedTimeS`) ; l'appelant l'avance avec
// `Advance(dt)` (une fois par pas de simulation, ou par image).
namespace ChMickair.Sim
{
    public sealed class FakeNetHub
    {
        enum Kind : byte { Data, Join, Leave }

        sealed class Packet
        {
            public double Due;
            public long Seq;
            public Kind K;
            public int From, To;
            public NetChannel Channel;
            public byte[] Data;
            public string Code;
        }

        sealed class Room
        {
            public string Code;
            public int Max = NetSessionConfig.MaxPlayers;
            public bool Open = true;
            public int Host;
            public readonly List<int> Peers = new List<int>();
        }

        readonly Rng _rng;
        readonly List<Packet> _flight = new List<Packet>();
        readonly Dictionary<string, Room> _rooms = new Dictionary<string, Room>();
        readonly Dictionary<int, FakeNetTransport> _peers = new Dictionary<int, FakeNetTransport>();
        readonly Dictionary<long, double> _linkDue = new Dictionary<long, double>();
        long _seq;
        int _nextPeer = 1;

        /// <summary>Horloge commune (s).</summary>
        public double Now { get; private set; }
        /// <summary>Latence d'un sens (s) et gigue ajoutée (0 à JitterS, s).</summary>
        public float LatencyS = 0.04f, JitterS = 0.02f;
        /// <summary>Probabilité de perdre un paquet des canaux non fiables (0 à 1).</summary>
        public float LossRate = 0.05f;
        public int PacketsSent, PacketsLost, BytesSent;

        public FakeNetHub(ulong seed) { _rng = new Rng(seed); }

        public FakeNetTransport NewPeer()
        {
            var t = new FakeNetTransport(this, _nextPeer++);
            _peers[t.LocalPeerId] = t;
            return t;
        }

        /// <summary>Nombre de salles ouvertes (tests : une salle vide disparaît).</summary>
        public int RoomCount => _rooms.Count;

        internal string NewCode()
        {
            for (;;)
            {
                var c = new char[NetRoomCode.Length];
                for (int i = 0; i < c.Length; i++) c[i] = NetRoomCode.Alphabet[_rng.Randi(NetRoomCode.Alphabet.Length)];
                var s = new string(c);
                if (!_rooms.ContainsKey(s)) return s;
            }
        }

        internal string Create(int peer, int max)
        {
            var r = new Room { Code = NewCode(), Max = Math.Max(1, Math.Min(NetSessionConfig.MaxPlayers, max)), Host = peer };
            r.Peers.Add(peer);
            _rooms[r.Code] = r;
            Enqueue(peer, peer, Kind.Join, NetChannel.Control, null, r.Code, 0.0, joinConfirm: true);
            return r.Code;
        }

        internal void RequestJoin(int peer, string code) =>
            Enqueue(peer, -1, Kind.Join, NetChannel.Control, null, code, LatencyS);

        internal void SetOpen(int peer, bool open)
        {
            foreach (var r in _rooms.Values) if (r.Host == peer) r.Open = open;
        }

        internal void Disconnect(int peer)
        {
            foreach (var r in _rooms.Values)
                if (r.Peers.Contains(peer)) { Enqueue(peer, -1, Kind.Leave, NetChannel.Control, null, r.Code, 0.0); break; }
        }

        internal void Send(int from, int to, NetChannel ch, byte[] data, int count)
        {
            Room room = RoomOf(from);
            if (room == null) return;
            var copy = new byte[count];
            Buffer.BlockCopy(data, 0, copy, 0, count);
            foreach (int p in room.Peers)
            {
                if (p == from || (to >= 0 && p != to)) continue;
                PacketsSent++;
                BytesSent += count;
                if (ch != NetChannel.Control && _rng.Randf() < LossRate) { PacketsLost++; continue; }
                Enqueue(from, p, Kind.Data, ch, copy, null, LatencyS + (ch == NetChannel.Control ? 0f : _rng.Randf() * JitterS));
            }
        }

        Room RoomOf(int peer)
        {
            foreach (var r in _rooms.Values) if (r.Peers.Contains(peer)) return r;
            return null;
        }

        void Enqueue(int from, int to, Kind k, NetChannel ch, byte[] data, string code, double delay, bool joinConfirm = false)
        {
            double due = Now + delay;
            if (ch == NetChannel.Control && to >= 0)
            {
                // Fiable et ordonné par lien : jamais plus tôt que le paquet précédent du même lien.
                long link = ((long)from << 32) | (uint)to;
                if (_linkDue.TryGetValue(link, out var prev) && prev > due) due = prev;
                _linkDue[link] = due;
            }
            _flight.Add(new Packet { Due = due, Seq = _seq++, K = k, From = from, To = to, Channel = ch, Data = data, Code = code });
        }

        /// <summary>Avance l'horloge et livre ce qui est dû, dans l'ordre (échéance, puis ordre d'envoi).</summary>
        public void Advance(double dt)
        {
            Now += dt;
            for (;;)
            {
                int best = -1;
                for (int i = 0; i < _flight.Count; i++)
                {
                    var p = _flight[i];
                    if (p.Due > Now) continue;
                    if (best < 0 || p.Due < _flight[best].Due || (p.Due == _flight[best].Due && p.Seq < _flight[best].Seq)) best = i;
                }
                if (best < 0) break;
                var pk = _flight[best];
                _flight.RemoveAt(best);
                Deliver(pk);
            }
        }

        void Deliver(Packet p)
        {
            switch (p.K)
            {
                case Kind.Data:
                    if (_peers.TryGetValue(p.To, out var dst) && dst.InRoom)
                        dst.Inbox.Enqueue(new NetEvent { Kind = NetEventKind.Data, Peer = p.From, Channel = p.Channel, Data = p.Data });
                    break;
                case Kind.Join:
                    DeliverJoin(p);
                    break;
                case Kind.Leave:
                    DeliverLeave(p.From);
                    break;
            }
        }

        void DeliverJoin(Packet p)
        {
            if (!_peers.TryGetValue(p.From, out var joiner)) return;
            if (p.To == p.From)   // création : confirmation locale
            {
                _rooms.TryGetValue(p.Code, out var created);
                if (created != null) joiner.Enter(created.Code, created.Host, created.Peers);
                return;
            }
            if (!_rooms.TryGetValue(p.Code ?? "", out var room))
            { joiner.Inbox.Enqueue(new NetEvent { Kind = NetEventKind.JoinRefused, Refusal = NetRefusal.UnknownCode }); return; }
            if (room.Peers.Count >= room.Max)
            { joiner.Inbox.Enqueue(new NetEvent { Kind = NetEventKind.JoinRefused, Refusal = NetRefusal.RoomFull }); return; }
            if (!room.Open)
            { joiner.Inbox.Enqueue(new NetEvent { Kind = NetEventKind.JoinRefused, Refusal = NetRefusal.RoomClosed }); return; }
            room.Peers.Add(p.From);
            joiner.Enter(room.Code, room.Host, room.Peers);
            foreach (int q in room.Peers)
                if (q != p.From && _peers.TryGetValue(q, out var other))
                { other.AddPeer(p.From); other.Inbox.Enqueue(new NetEvent { Kind = NetEventKind.PeerJoined, Peer = p.From }); }
        }

        void DeliverLeave(int peer)
        {
            var room = RoomOf(peer);
            if (room == null) return;
            room.Peers.Remove(peer);
            if (_peers.TryGetValue(peer, out var gone)) gone.Exit();
            if (room.Peers.Count == 0) { _rooms.Remove(room.Code); return; }
            bool hostLeft = room.Host == peer;
            if (hostLeft) room.Host = room.Peers[0];
            foreach (int q in room.Peers)
            {
                if (!_peers.TryGetValue(q, out var other)) continue;
                other.RemovePeer(peer);
                other.Inbox.Enqueue(new NetEvent { Kind = NetEventKind.PeerLeft, Peer = peer });
                if (hostLeft) other.Inbox.Enqueue(new NetEvent { Kind = NetEventKind.HostChanged, Peer = room.Host });
                other.Host = room.Host;
            }
        }
    }

    public sealed class FakeNetTransport : INetTransport
    {
        readonly FakeNetHub _hub;
        readonly List<int> _peers = new List<int>();
        internal readonly Queue<NetEvent> Inbox = new Queue<NetEvent>();
        internal int LocalPeerId;
        internal int Host;
        string _code = "";
        bool _in;

        internal FakeNetTransport(FakeNetHub hub, int id) { _hub = hub; LocalPeerId = id; }

        public bool Available => true;
        public string UnavailableKey => "";
        public bool InRoom => _in;
        public int LocalPeer => LocalPeerId;
        public int HostPeer => Host;
        public bool IsHost => _in && Host == LocalPeerId;
        public string RoomCode => _code;
        public IReadOnlyList<int> Peers => _peers;
        public double SharedTimeS => _hub.Now;

        public string CreateRoom(int maxPeers)
        {
            if (_in) Leave();
            return _hub.Create(LocalPeerId, maxPeers);
        }

        public void JoinRoom(string code)
        {
            if (_in) Leave();
            _hub.RequestJoin(LocalPeerId, NetRoomCode.Normalize(code));
        }

        public void SetRoomOpen(bool open) { if (IsHost) _hub.SetOpen(LocalPeerId, open); }

        public void Leave() { if (_in) _hub.Disconnect(LocalPeerId); }

        public void Send(int peer, NetChannel channel, byte[] data, int count)
        {
            if (_in) _hub.Send(LocalPeerId, peer, channel, data, count);
        }

        public bool Poll(out NetEvent e)
        {
            if (Inbox.Count == 0) { e = null; return false; }
            e = Inbox.Dequeue();
            return true;
        }

        internal void AddPeer(int peer) { if (!_peers.Contains(peer)) _peers.Add(peer); }
        internal void RemovePeer(int peer) { _peers.Remove(peer); }

        internal void Enter(string code, int host, List<int> peers)
        {
            _in = true;
            _code = code;
            Host = host;
            _peers.Clear();
            _peers.AddRange(peers);
            Inbox.Enqueue(new NetEvent { Kind = NetEventKind.Joined, Peer = LocalPeerId });
        }

        internal void Exit()
        {
            _in = false;
            _code = "";
            _peers.Clear();
            Inbox.Enqueue(new NetEvent { Kind = NetEventKind.Closed });
        }
    }
}
