using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using ChMickair.Sim;
using UnityEngine;

// Transport RÉEL du multijoueur : Photon Fusion 2 en Shared Mode derrière `INetTransport` (chantier 3, étape 2, ADR-040).
//
// Choix de conception :
//   - CANAUX = « données fiables » de Fusion (`SendReliableDataToPlayer`, relayées par le serveur entre deux clients en Shared
//     Mode), PAS des RPC : un RPC exige un `NetworkObject` apparu dans la scène (prefab, tissage du code), alors que le jeu n'a
//     aucun objet réseau (la physique des parapentes est la nôtre, jamais répliquée par Fusion). Les données fiables n'en
//     demandent aucun. Contrepartie : tous les canaux deviennent fiables et ordonnés (même Command et Snapshot, normalement non
//     fiables) ; sur perte de paquet la commande arrive tard, `NetInputBuffer` la refuse comme périmée : rien d'autre ne change.
//     Chaque envoi a une clé unique (canal, numéro d'envoi, ÉMETTEUR : `NetChannelKey` ; Fusion n'indique pas l'émetteur d'une donnée
//     relayée). Les données fiables servent mal 15 envois par seconde (mesuré : file qui gonfle, aller-retour jusqu'à 3,6 s) : les paquets
//     du jeu vers un même pair sont GROUPÉS en un lot (`NetBundle`) envoyé tous les 0,1 s au plus.
//   - SALLE = `SessionName` = code à 6 caractères ; privée (`IsVisible` faux), 6 joueurs au plus (`PlayerCount`). « Rejoindre »
//     interdit la création (`EnableClientSessionCreation` faux) : un code inconnu donne `GameNotFound` → `UnknownCode`.
//   - HÔTE = maître de la salle Shared (`GetMasterClient`) ; le maître change quand il part (`HostChanged`), `NetPeerTracker` ordonne
//     les événements.
//   - HORLOGE COMMUNE : l'horloge de simulation de Fusion (`SimulationTime`) est LOCALE à chaque pair en Shared Mode ; on aligne donc
//     des horloges locales sur celle du maître par ping/pong NTP sur un canal interne (`NetTimeSync`), recalage lissé.
//   - PAS de scène, PAS de NetworkObject, PAS d'entrée Fusion (`ProvideInput` faux).
//
// L'AppId est lu au démarrage de la session (`OnlineAvailability.ReadAppId`) et injecté dans une COPIE des réglages Photon : il n'est
// jamais écrit dans un fichier du projet ni journalisé.
namespace ChMickair.Game.Net
{
    public sealed class FusionNetTransport : INetTransport, INetworkRunnerCallbacks
    {
        public const string Region = "eu";
        /// <summary>Version réseau : deux versions du jeu aux protocoles incompatibles ne se retrouvent jamais dans la même salle.</summary>
        public const string NetVersion = "chm-net-1";

        NetworkRunner _runner;
        GameObject _go;
        readonly NetPeerTracker _tr = new NetPeerTracker();
        readonly NetTimeSync _sync = new NetTimeSync();
        readonly Queue<NetEvent> _inbox = new Queue<NetEvent>();
        string _code = "";
        bool _leaving, _closedSent;
        int _lastHost = -1, _seq;
        double _nextPing;

        // Mesures (octets de CHARGE UTILE du jeu, hors en-têtes Fusion).
        public long BytesSent, BytesReceived, PacketsSent, PacketsReceived, SyncPackets, WireBytesSent;
        long _rawRx, _rawTx, _cbJoined, _txErrors;
        public NetTimeSync Sync => _sync;

        public bool Available => OnlineAvailability.HasAppId;
        public string UnavailableKey => Available ? "" : "NET_UNAVAILABLE_APPID";
        public bool InRoom => _tr.Joined && !_closedSent;
        public int LocalPeer => _tr.Local;
        public int HostPeer => _tr.Host;
        public bool IsHost => InRoom && _tr.Host == _tr.Local;
        public string RoomCode => _code;
        public IReadOnlyList<int> Peers => _tr.Peers;
        static double LocalNow => Time.realtimeSinceStartupAsDouble;
        public double SharedTimeS => _sync.Shared(LocalNow);

        // Un pair du jeu = identifiant Fusion + 1 (positif, comme le relais factice).
        static int ToPeer(PlayerRef p) => p.PlayerId + 1;
        static PlayerRef ToRef(int peer) => PlayerRef.FromIndex(peer - 1);

        // ------------------------------------------------------------------ salle

        public string CreateRoom(int maxPeers)
        {
            string code = NewCode();
            Begin(code, true, maxPeers);
            return code;
        }

        public void JoinRoom(string code) => Begin(NetRoomCode.Normalize(code), false, NetSessionConfig.MaxPlayers);

        static string NewCode()
        {
            var rng = new System.Random(Guid.NewGuid().GetHashCode());
            var c = new char[NetRoomCode.Length];
            for (int i = 0; i < c.Length; i++) c[i] = NetRoomCode.Alphabet[rng.Next(NetRoomCode.Alphabet.Length)];
            return new string(c);
        }

        void Begin(string code, bool create, int max)
        {
            Teardown(false);
            _code = code;
            _leaving = _closedSent = _refused = false;
            _tr.Reset();
            _sync.Reset();
            _out.Clear();
            _lastHost = -1; _nextPing = 0;
            if (code == "") { Refuse(NetRefusal.UnknownCode); return; }
            string appId = OnlineAvailability.ReadAppId();
            if (string.IsNullOrEmpty(appId)) { Refuse(NetRefusal.Unreachable); return; }

            _go = new GameObject("FusionNetRunner");
            UnityEngine.Object.DontDestroyOnLoad(_go);
            var runner = _go.AddComponent<NetworkRunner>();
            runner.ProvideInput = false;
            runner.AddCallbacks(this);
            _runner = runner;

            // Copie des réglages globaux (le fichier du SDK reste sans AppId) + AppId lu au runtime.
            FusionAppSettings settings = PhotonAppSettings.Global.AppSettings.GetCopy();
            settings.AppIdFusion = appId;
            settings.FixedRegion = Region;
            settings.AppVersion = NetVersion;

            var args = new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = code,
                PlayerCount = Math.Max(1, Math.Min(NetSessionConfig.MaxPlayers, max)),
                IsOpen = true,
                IsVisible = false,
                EnableClientSessionCreation = create,
                CustomPhotonAppSettings = settings,
            };
            StartAsync(runner, args);
        }

        async void StartAsync(NetworkRunner runner, StartGameArgs args)
        {
            StartGameResult res;
            try { res = await runner.StartGame(args); }
            catch (Exception ex)
            {
                Debug.LogWarning("[Ch'Mickair] Fusion : démarrage impossible : " + ex.GetType().Name);
                if (runner == _runner) { Refuse(NetRefusal.Unreachable); Teardown(true); }
                return;
            }
            if (runner != _runner) return;   // quitté entre-temps
            if (!res.Ok)
            {
                Debug.Log("[Ch'Mickair] Fusion : salle refusée (" + res.ShutdownReason + ")");
                Refuse(Map(res.ShutdownReason));
                Teardown(true);
                return;
            }
            Debug.Log("[Ch'Mickair] Fusion : connecté, région " + Region + ".");
            SyncFromRunner();
        }

        static NetRefusal Map(ShutdownReason r)
        {
            switch (r)
            {
                case ShutdownReason.GameIsFull: return NetRefusal.RoomFull;
                case ShutdownReason.GameClosed: return NetRefusal.RoomClosed;
                case ShutdownReason.GameNotFound: return NetRefusal.UnknownCode;
                default: return NetRefusal.Unreachable;
            }
        }

        bool _refused;

        /// <summary>Refus d'entrée, une seule fois par tentative (Fusion annonce l'échec par `OnShutdown` ET par le résultat de `StartGame`).</summary>
        void Refuse(NetRefusal why)
        {
            if (_refused) return;
            _refused = true;
            _inbox.Enqueue(new NetEvent { Kind = NetEventKind.JoinRefused, Refusal = why });
        }

        public void SetRoomOpen(bool open)
        {
            if (!IsHost || _runner == null || !_runner.IsRunning) return;
            try { _runner.SessionInfo.IsOpen = open; }
            catch (Exception ex) { Debug.LogWarning("[Ch'Mickair] Fusion : SetRoomOpen : " + ex.GetType().Name); }
        }

        public void Leave()
        {
            if (_runner == null && !_tr.Joined) return;
            if (_runner != null && _runner.IsRunning) { foreach (var kv in _out) Flush(kv.Key, kv.Value); }   // derniers paquets (abandon, adieux)
            _leaving = true;
            bool wasIn = _tr.Joined && !_closedSent;
            Teardown(true);
            if (wasIn) { _closedSent = true; _inbox.Enqueue(new NetEvent { Kind = NetEventKind.Closed }); }
        }

        void Teardown(bool clearTracker)
        {
            var r = _runner;
            var go = _go;
            _runner = null; _go = null;
            if (r != null)
            {
                try { r.RemoveCallbacks(this); } catch (Exception) { }
                ShutdownRunner(r, go);
            }
            if (clearTracker) { _tr.Reset(); _code = ""; }
        }

        static async void ShutdownRunner(NetworkRunner r, GameObject go)
        {
            try { await r.Shutdown(true); }
            catch (Exception) { /* déjà arrêté */ }
            if (go != null) UnityEngine.Object.Destroy(go);
        }

        /// <summary>État brut du runner pour le journal de diagnostic (aucune donnée secrète).</summary>
        public string Diagnostics()
        {
            var r = _runner;
            if (r == null) return "runner absent";
            try
            {
                int active = 0; foreach (var _ in r.ActivePlayers) active++;
                return $"runner {r.State}, running {r.IsRunning}, tick {r.Tick}, joueurs actifs {active}, salle {(r.SessionInfo.IsValid ? r.SessionInfo.PlayerCount + "/" + r.SessionInfo.MaxPlayers + " ouverte=" + r.SessionInfo.IsOpen : "?")}, " +
                       $"local {r.LocalPlayer}, maître {(r.IsRunning ? r.GetMasterClient().ToString() : "?")}, suiveur : pairs {_tr.Peers.Count} hôte {_tr.Host}, rappels arrivée {_cbJoined}, envois {_rawTx} (erreurs {_txErrors}), réceptions brutes {_rawRx}";
            }
            catch (Exception ex) { return "diagnostic impossible : " + ex.GetType().Name; }
        }

        // ------------------------------------------------------------------ paquets

        public void Send(int peer, NetChannel channel, byte[] data, int count)
        {
            if (!InRoom || _runner == null || !_runner.IsRunning) return;
            if (peer >= 0) { Queue(peer, (int)channel, data, count); return; }
            var ps = _tr.Peers;
            for (int i = 0; i < ps.Count; i++) if (ps[i] != _tr.Local) Queue(ps[i], (int)channel, data, count);
        }

        /// <summary>Intervalle minimal entre deux envois fiables vers un même pair : les données fiables de Fusion servent mal 15 envois par
        /// seconde (mesuré : file qui gonfle, aller-retour de 1 à 3 s), on groupe donc les paquets du jeu en lots.</summary>
        public const double FlushIntervalS = 0.1;

        sealed class Outbox { public readonly NetBundle Bundle = new NetBundle(); public double LastFlush = -1e9; public int Packets; }
        readonly Dictionary<int, Outbox> _out = new Dictionary<int, Outbox>();
        public long BundlesSent;

        void Queue(int peer, int channel, byte[] data, int count)
        {
            if (peer == _tr.Local) return;
            if (!_out.TryGetValue(peer, out var ob)) _out[peer] = ob = new Outbox();
            if (!ob.Bundle.Add(channel, data, count))
            {
                Flush(peer, ob);
                ob.Bundle.Add(channel, data, count);
            }
            PacketsSent++;
            BytesSent += count;
            ob.Packets++;
            if (LocalNow - ob.LastFlush >= FlushIntervalS) Flush(peer, ob);   // pair resté silencieux : part tout de suite
        }

        void Flush(int peer, Outbox ob)
        {
            if (ob.Bundle.Count == 0) return;
            ob.LastFlush = LocalNow;
            var frame = new byte[ob.Bundle.Length];
            Array.Copy(ob.Bundle.Buffer, frame, frame.Length);
            ob.Bundle.Clear();
            ob.Packets = 0;
            BundlesSent++;
            SendRaw(peer, NetChannelKey.BundleChannel, frame, frame.Length);
        }

        void FlushDue()
        {
            double now = LocalNow;
            foreach (var kv in _out)
                if (kv.Value.Bundle.Count > 0 && now - kv.Value.LastFlush >= FlushIntervalS) Flush(kv.Key, kv.Value);
        }

        void SendRaw(int peer, int channel, byte[] data, int count)
        {
            if (peer == _tr.Local) return;
            NetChannelKey.Pack(channel, _seq++, _tr.Local, out int a, out int b, out int c, out int d);
            try { _rawTx++; _runner.SendReliableDataToPlayer(ToRef(peer), ReliableKey.FromInts(a, b, c, d), new ReadOnlySpan<byte>(data, 0, count)); }
            catch (Exception ex) { _txErrors++; Debug.LogWarning("[Ch'Mickair] Fusion : envoi impossible : " + ex.GetType().Name + " " + ex.Message); return; }
            WireBytesSent += count;
            if (channel == NetChannelKey.SyncChannel) SyncPackets++;
        }

        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data)
        {
            _rawRx++;
            key.GetInts(out int a, out int b, out int c, out _);
            if (!NetChannelKey.Unpack(a, b, c, out int channel, out _, out int from) || from == _tr.Local) return;
            var copy = data.ToArray();
            if (channel == NetChannelKey.SyncChannel) { OnSyncFrame(from, copy); return; }
            if (channel != NetChannelKey.BundleChannel) return;
            int pos = 0;
            while (NetBundle.Next(copy, copy.Length, ref pos, out int ch, out var payload))
            {
                if (ch > (int)NetChannel.Snapshot) continue;
                PacketsReceived++;
                BytesReceived += payload.Length;
                _inbox.Enqueue(new NetEvent { Kind = NetEventKind.Data, Peer = from, Channel = (NetChannel)ch, Data = payload });
            }
        }

        void OnSyncFrame(int from, byte[] f)
        {
            if (!NetTimeSync.Decode(f, f.Length, out int type, out double a, out double b)) return;
            SyncPackets++;
            if (type == 0 && IsHost)
            {
                var pong = NetTimeSync.EncodePong(a, SharedTimeS);
                SendRaw(from, NetChannelKey.SyncChannel, pong, pong.Length);
            }
            else if (type == 1 && !IsHost && from == _tr.Host) _sync.Observe(a, b, LocalNow);
        }

        // ------------------------------------------------------------------ boucle

        public bool Poll(out NetEvent e)
        {
            Pump();
            if (_inbox.Count > 0) { e = _inbox.Dequeue(); return true; }
            e = null;
            return false;
        }

        /// <summary>Lit l'état de la salle (maître, joueurs), cadence la synchronisation d'horloge, vide le suiveur.</summary>
        void Pump()
        {
            if (_runner != null && _runner.IsRunning) SyncFromRunner();
            if (_tr.Joined && !IsHost && _runner != null && _runner.IsRunning)
            {
                double now = LocalNow;
                if (now >= _nextPing)
                {
                    var ping = NetTimeSync.EncodePing(now);
                    SendRaw(_tr.Host, NetChannelKey.SyncChannel, ping, ping.Length);
                    _nextPing = now + (_sync.Samples < 12 ? 0.25 : 2.0);
                }
            }
            FlushDue();
            while (_tr.Dequeue(out var ev)) _inbox.Enqueue(ev);
        }

        void SyncFromRunner()
        {
            var r = _runner;
            if (r == null || !r.IsRunning) return;
            if (r.LocalPlayer.IsRealPlayer) _tr.LocalJoined(ToPeer(r.LocalPlayer));
            foreach (var p in r.ActivePlayers) _tr.PlayerJoined(ToPeer(p));
            var m = r.GetMasterClient();
            if (m.IsRealPlayer) _tr.SetMaster(ToPeer(m));
            if (_tr.Host != _lastHost)
            {
                bool host = _tr.Host == _tr.Local;
                if (host) _sync.BecomeReference(); else _sync.ReferenceChanged();
                if (_lastHost >= 0 || host) Debug.Log("[Ch'Mickair] Fusion : hôte = pair " + _tr.Host + (host ? " (moi)" : ""));
                _lastHost = _tr.Host;
                _nextPing = 0;
            }
        }

        // ------------------------------------------------------------------ rappels Fusion

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _runner) return;
            _cbJoined++;
            if (player == runner.LocalPlayer) _tr.LocalJoined(ToPeer(player)); else _tr.PlayerJoined(ToPeer(player));
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _runner) return;
            _tr.PlayerLeft(ToPeer(player));
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason reason)
        {
            if (runner != _runner || _leaving) return;
            Debug.Log("[Ch'Mickair] Fusion : arrêt (" + reason + ")");
            ConnectionLost(Map(reason));
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            if (runner != _runner || _leaving) return;
            Debug.Log("[Ch'Mickair] Fusion : déconnecté (" + reason + ")");
            ConnectionLost(NetRefusal.Unreachable);
        }

        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
        {
            if (runner != _runner || _leaving || _tr.Joined) return;
            Debug.Log("[Ch'Mickair] Fusion : connexion impossible (" + reason + ")");
        }

        void ConnectionLost(NetRefusal whyIfNotJoined)
        {
            if (_closedSent) return;
            if (!_tr.Joined) { Refuse(whyIfNotJoined); }
            else { _closedSent = true; _inbox.Enqueue(new NetEvent { Kind = NetEventKind.Closed }); }
        }

        // Rappels non utilisés (pas d'objet réseau, pas d'entrée, pas de scène).
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        #pragma warning disable CS0618   // SimulationMessagePtr : obsolète mais exigé par l'interface
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
#pragma warning restore CS0618
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
    }

    /// <summary>Enregistre le transport Fusion auprès du jeu : `OnlineAvailability.FusionInstalled` devient vrai quand cet assemblage existe
    /// (donc seulement si le SDK est importé).</summary>
    public static class FusionRegistration
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => OnlineAvailability.FusionFactory = () => new FusionNetTransport();

        /// <summary>Pour les appels hors lecture (méthodes d'éditeur en ligne de commande).</summary>
        public static void Ensure() => Register();
    }
}
