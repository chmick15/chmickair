using System;
using System.Collections.Generic;
using System.Text;

// Le client de salle (chantier 3, étapes 4 et 6 — partie pure) : lobby (créer, rejoindre par code, pseudo, liste des joueurs,
// discipline, « prêt »), lancement, manches successives, retour au lobby. Il parle UNIQUEMENT à `INetTransport` : le même code
// tourne sur le transport factice (tests, mode local) et sur Fusion. L'hôte (premier à créer, ou le plus ancien si l'hôte part)
// fait autorité sur le lobby ; la manche, elle, est déterministe chez tous (OnlineRound).
//
// Phases : Offline → Connecting → Lobby → Starting (lancé, avant le tick de départ) → InRound → RoundEnd → … → MatchEnd → (Rejouer) Lobby.
namespace ChMickair.Sim
{
    public enum NetPhase { Offline, Connecting, Lobby, Starting, InRound, RoundEnd, MatchEnd }

    public sealed class LobbyPlayer
    {
        public int Peer;
        public string Name = "", Wing = "", Size = "M";
        public bool Ready, IsHost;
    }

    /// <summary>Pseudo saisi à chaque session : jamais enregistré. Au plus 16 caractères, sans caractères de contrôle.</summary>
    public static class NetNames
    {
        public const int MaxLength = 16;

        /// <summary>Pseudo nettoyé (espaces simples, 16 caractères) ; « » si rien d'exploitable.</summary>
        public static string Clean(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            var sb = new StringBuilder();
            bool space = false;
            foreach (char c in raw)
            {
                if (char.IsControl(c) || c == '"' || c == '\\' || c == '<' || c == '>') continue;
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
                if (sb.Length >= MaxLength) break;
            }
            return sb.ToString().Trim();
        }
    }

    public sealed class NetRoomClient
    {
        /// <summary>Marge entre « Lancer » et le tick de départ (ticks) : chargement de fond, tout le monde reçoit le message.</summary>
        public const int LaunchLeadTicks = 2 * OnlineRound.StepHz;
        const int MaxCatchUpTicks = 60;

        readonly INetTransport _tx;
        readonly RegionData _region;
        readonly Func<OnlineRound, NetPilot, IPilotSource> _sourceFactory;
        string _economySnapshot;
        long _roundStartTick;
        int _launches;
        bool _leaving;

        public NetPhase Phase { get; private set; } = NetPhase.Offline;
        public string RoomCode { get; private set; } = "";
        /// <summary>Dernière erreur (clé de texte : NET_ROOM_FULL, NET_CODE_INVALID, NET_PSEUDO…), vide si aucune.</summary>
        public string ErrorKey { get; private set; } = "";
        public readonly List<LobbyPlayer> Players = new List<LobbyPlayer>();
        /// <summary>Réglages de la salle (discipline, épreuve, durée, manches, tours, IA) : modifiés par l'hôte.</summary>
        public NetSessionConfig Settings { get; private set; } = new NetSessionConfig();
        public OnlineRound Round { get; private set; }
        /// <summary>Inventaire du joueur, gelé pendant toute la session (étape 5) ; null = rien à geler (tests purs).</summary>
        public Inventory Economy;
        /// <summary>Source des commandes du joueur local (clavier) ; pour un pilote fantôme, voir `FakeLocalSession`.</summary>
        public IPilotSource LocalSource;
        /// <summary>Intégration au jeu (étape 6) : le parapente du joueur (piloté par le jeu) et l'appel de début de manche (adopter la
        /// météo de la manche, placer le joueur, préparer l'affichage). Absents en test : la manche est autonome.</summary>
        /// <summary>Reçoit le modèle de voile que le pilote local doit voler (imposé en speedfly) et rend son parapente (le jeu le refait
        /// si besoin). Null : la manche simule aussi le pilote local.</summary>
        public Func<string, Paraglider> ExternalGlider;
        public Action<OnlineRound> RoundStarted;
        public event Action Changed;
        /// <summary>Texte à afficher au joueur (clé, argument).</summary>
        public event Action<string, string> Notice;

        string _pseudo = "", _wing = "", _size = "M";

        public NetRoomClient(INetTransport tx, RegionData region, Func<OnlineRound, NetPilot, IPilotSource> sourceFactory = null)
        {
            _tx = tx ?? throw new ArgumentNullException(nameof(tx));
            _region = region;
            _sourceFactory = sourceFactory;
        }

        public INetTransport Transport => _tx;
        /// <summary>Client sans écran (fantôme de la salle d'essai) : voir OnlineRound.FollowRemotes.</summary>
        public bool FollowRemotes;
        public bool IsHost => _tx.InRoom && _tx.IsHost;
        public int LocalPeer => _tx.LocalPeer;
        public LobbyPlayer LocalPlayer { get { foreach (var p in Players) if (p.Peer == _tx.LocalPeer) return p; return null; } }

        /// <summary>L'hôte peut lancer : au moins lui, tous les autres prêts, et un lobby (pas déjà lancé).</summary>
        public bool CanLaunch
        {
            get
            {
                if (!IsHost || Phase != NetPhase.Lobby || Players.Count == 0) return false;
                foreach (var p in Players) if (!p.IsHost && !p.Ready) return false;
                return true;
            }
        }

        // ------------------------------------------------------------------ entrée dans la salle

        /// <summary>Crée une salle ; renvoie faux (avec `ErrorKey`) si le pseudo est vide ou le service indisponible.</summary>
        public bool CreateRoom(string pseudo, string wing, string size, NetSessionConfig settings)
        {
            if (!Begin(pseudo, wing, size)) return false;
            Settings = settings ?? new NetSessionConfig();
            Settings.Pilots.Clear();
            Phase = NetPhase.Connecting;
            RoomCode = _tx.CreateRoom(NetSessionConfig.MaxPlayers);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Rejoint la salle `code` ; faux (NET_CODE_INVALID) si le code n'a pas la forme d'un code.</summary>
        public bool JoinRoom(string code, string pseudo, string wing, string size)
        {
            if (!Begin(pseudo, wing, size)) return false;
            string c = NetRoomCode.Normalize(code);
            if (c == "") { Fail("NET_CODE_INVALID"); return false; }
            RoomCode = c;
            Phase = NetPhase.Connecting;
            _tx.JoinRoom(c);
            Changed?.Invoke();
            return true;
        }

        bool Begin(string pseudo, string wing, string size)
        {
            ErrorKey = "";
            if (!_tx.Available) { Fail("NET_UNAVAILABLE"); return false; }
            _pseudo = NetNames.Clean(pseudo);
            if (_pseudo == "") { Fail("NET_PSEUDO_REQUIRED"); return false; }
            _wing = wing ?? "";
            _size = string.IsNullOrEmpty(size) ? "M" : size;
            if (Economy != null && _economySnapshot == null) _economySnapshot = OnlineEconomyGuard.Begin(Economy);
            Players.Clear();
            Round = null;
            _leaving = false;
            return true;
        }

        void Fail(string key)
        {
            ErrorKey = key;
            GoOffline();
            Changed?.Invoke();
        }

        void GoOffline()
        {
            Phase = NetPhase.Offline;
            Round = null;
            Players.Clear();
            RoomCode = "";
            if (Economy != null && _economySnapshot != null)
            {
                OnlineEconomyGuard.End(Economy, _economySnapshot);
                _economySnapshot = null;
            }
        }

        /// <summary>Quitte la salle. `abandon` : en pleine manche, déclarer l'abandon (hors course) avant de partir ; sinon le départ
        /// est une déconnexion (l'IA prend la place).</summary>
        public void Leave(bool abandon = false)
        {
            if (abandon && Round != null && !Round.RoundOver) AbandonSelf();
            _leaving = true;
            _tx.Leave();
            GoOffline();
            Changed?.Invoke();
        }

        public void SetReady(bool ready)
        {
            if (Phase != NetPhase.Lobby) return;
            var me = LocalPlayer;
            if (me != null) me.Ready = ready;
            if (IsHost) { BroadcastLobby(); Changed?.Invoke(); return; }
            var m = NetControl.Msg("ready"); m["v"] = ready;
            SendControl(_tx.HostPeer, m);
            Changed?.Invoke();
        }

        /// <summary>Réglages de la salle (hôte seulement) : rediffusés à tous.</summary>
        public void UpdateSettings(NetSessionConfig settings)
        {
            if (!IsHost || Phase != NetPhase.Lobby || settings == null) return;
            settings.Pilots.Clear();
            Settings = settings;
            BroadcastLobby();
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ lancement et manches

        /// <summary>Lance la manche (hôte) : la config finale (pilotes, graine, tick de départ) est diffusée ; la salle se ferme.</summary>
        public bool Launch()
        {
            if (!CanLaunch) return false;
            var cfg = DecodeSettings();
            var def = OnlineDisciplines.BuildDef(cfg);
            if (def == null || _region == null || CompetitionCatalog.Check(def, _region) != "") { Fail("NET_CODE_INVALID"); return false; }
            _launches++;
            foreach (var p in Players)
                if (!cfg.TryAddPilot(new NetPilotEntry { Id = NetPilot.IdOf(p.Peer), Name = p.Name, WingModel = p.Wing, Size = p.Size }))
                { ErrorKey = "NET_ROOM_FULL"; Changed?.Invoke(); return false; }
            cfg.RegionId = _region.Id;
            cfg.WeatherPreset = def.Preset;
            cfg.WeatherSeed = CompetitionCatalog.AttemptSeed(def.Id, (AiLevel)cfg.AiLevel, _launches);
            cfg.StartSimTime = def.Hour * 3600.0;
            cfg.StartTick = (long)Math.Ceiling(_tx.SharedTimeS * OnlineRound.StepHz) + LaunchLeadTicks;
            _tx.SetRoomOpen(false);
            var m = NetControl.Msg("launch"); m["cfg"] = cfg.Encode();
            SendControl(-1, m);
            OnLaunch(cfg);
            return true;
        }

        NetSessionConfig DecodeSettings() => NetSessionConfig.Decode(Settings.Encode());

        void OnLaunch(NetSessionConfig cfg)
        {
            if (!string.IsNullOrEmpty(cfg.Validate())) { Fail(cfg.Validate()); return; }
            string localId = NetPilot.IdOf(_tx.LocalPeer);
            OnlineRound round;
            try
            {
                if (_region == null) throw new InvalidOperationException("région absente");
                var holder = new RoundHolder();
                Paraglider external = null;
                if (ExternalGlider != null)
                {
                    var def = OnlineDisciplines.BuildDef(cfg);
                    int li = cfg.Pilots.FindIndex(pe => pe.Id == localId);
                    if (def != null && li >= 0) external = ExternalGlider(OnlineDisciplines.WingFor(def, cfg.Pilots[li], li));
                }
                round = new OnlineRound(cfg, localId, _region, _tx, new LocalPilotSource(t => holder.Source != null ? holder.Source.ReadFlightInput(t) : default),
                                        external);
                round.Started += r => RoundStarted?.Invoke(r);
                holder.Round = round;
                holder.Source = LocalSource ?? (_sourceFactory != null && round.Local != null ? _sourceFactory(round, round.Local) : null);
            }
            catch (Exception) { Fail("NET_CODE_INVALID"); return; }
            round.IsHost = IsHost;
            round.FollowRemotes = FollowRemotes;
            round.Notice += (k, a) => Notice?.Invoke(k, a);
            round.ReplaceNeeded += HostReplace;
            _roundStartTick = cfg.StartTick;
            Round = round;
            round.StartRound(1);
            Phase = NetPhase.Starting;
            Changed?.Invoke();
        }

        sealed class RoundHolder { public OnlineRound Round; public IPilotSource Source; }

        /// <summary>Manche suivante (hôte, entre deux manches).</summary>
        public bool NextRound()
        {
            if (!IsHost || Phase != NetPhase.RoundEnd || Round == null) return false;
            var m = NetControl.Msg("next");
            m["start"] = (double)(long)Math.Ceiling(_tx.SharedTimeS * OnlineRound.StepHz) + LaunchLeadTicks;
            SendControl(-1, m);
            OnNext((long)(double)m["start"]);
            return true;
        }

        long _pendingNext;
        bool _pendingReplay;

        void OnNext(long startTick)
        {
            if (Round == null) return;
            if (Phase != NetPhase.RoundEnd) { _pendingNext = startTick; return; }   // cette manche n'est pas encore finie chez nous : on s'en occupe dès qu'elle l'est
            _pendingNext = 0;
            _roundStartTick = startTick;
            Round.StartRound(Round.RoundNumber + 1);
            Phase = NetPhase.Starting;
            Changed?.Invoke();
        }

        /// <summary>« Rejouer » (hôte, fin de partie) : retour au lobby avec les mêmes réglages, la salle se rouvre ; nouvelle graine au lancement.</summary>
        public bool Replay()
        {
            if (!IsHost || Phase != NetPhase.MatchEnd) return false;
            SendControl(-1, NetControl.Msg("replay"));
            OnReplay();
            return true;
        }

        void OnReplay()
        {
            _pendingReplay = false;
            Round = null;
            Phase = NetPhase.Lobby;
            foreach (var p in Players) p.Ready = p.IsHost;
            if (IsHost) { _tx.SetRoomOpen(true); BroadcastLobby(); }
            Changed?.Invoke();
        }

        public void AbandonSelf()
        {
            if (Round == null || Round.Local == null) return;
            var m = NetControl.Msg("abandon"); m["pilot"] = Round.Local.Index;
            SendControl(-1, m);
            Round.Abandon(Round.Local.Index);
        }

        /// <summary>Hôte : un pilote revient (reprise sur son dernier instantané) — annoncé à tous au même tick.</summary>
        public void ReclaimPilot(int pilotIndex)
        {
            if (!IsHost || Round == null) return;
            long tick = Round.Tick + OnlineRound.ReplaceLeadTicks;
            var m = NetControl.Msg("reclaim"); m["pilot"] = pilotIndex; m["tick"] = (double)tick;
            SendControl(-1, m);
            Round.ScheduleReclaim(pilotIndex, tick);
        }

        void HostReplace(int idx)
        {
            if (!IsHost || Round == null) return;
            var p = Round.Pilots[idx];
            long tick = Round.Tick + OnlineRound.ReplaceLeadTicks;
            byte[] snap = null;
            if (p.HasSnapshot) { snap = new byte[NetSnapshot.EncodedSize]; p.LastSnapshot.Encode(snap); }
            var m = NetControl.Msg("replace"); m["pilot"] = idx; m["tick"] = (double)tick;
            m["snap"] = snap == null ? "" : NetWire.ToHex(snap, snap.Length);
            SendControl(-1, m);
            Round.ScheduleReplace(idx, tick, snap);
        }

        // ------------------------------------------------------------------ boucle

        /// <summary>À appeler à chaque image : lit le réseau, puis avance la manche jusqu'au tick partagé (borné).</summary>
        public void Update()
        {
            Pump();
            AdvanceRound(MaxCatchUpTicks);
        }

        /// <summary>Avance la manche d'au plus `maxTicks` pas jusqu'au tick partagé.</summary>
        public void AdvanceRound(int maxTicks)
        {
            if (Round == null) return;
            long shared = (long)Math.Floor(_tx.SharedTimeS * OnlineRound.StepHz) - _roundStartTick;
            int n = 0;
            while (Round.Tick <= shared && n < maxTicks && !Round.RoundOver) { Round.Step(); n++; }
            if (Phase == NetPhase.Starting && shared >= 0) Phase = NetPhase.InRound;
            if (Round.RoundOver && Phase != NetPhase.RoundEnd && Phase != NetPhase.MatchEnd)
            {
                Phase = Round.MatchOver ? NetPhase.MatchEnd : NetPhase.RoundEnd;
                Changed?.Invoke();
                if (Phase == NetPhase.RoundEnd && _pendingNext > 0) OnNext(_pendingNext);
                else if (Phase == NetPhase.MatchEnd && _pendingReplay) OnReplay();
            }
        }

        /// <summary>Secondes avant le départ de la manche (compte à rebours de lancement + celui du moteur).</summary>
        public float StartsInS
        {
            get
            {
                if (Round == null) return 0f;
                long shared = (long)Math.Floor(_tx.SharedTimeS * OnlineRound.StepHz) - _roundStartTick;
                float wait = shared < 0 ? -shared / (float)OnlineRound.StepHz : 0f;
                return wait + (Round.Run != null ? Round.Run.CountdownLeftS : 0f);
            }
        }

        public void Pump()
        {
            while (_tx.Poll(out var e)) Handle(e);
        }

        void Handle(NetEvent e)
        {
            switch (e.Kind)
            {
                case NetEventKind.Joined:
                    OnJoined();
                    break;
                case NetEventKind.JoinRefused:
                    Fail(e.Refusal == NetRefusal.RoomFull ? "NET_ROOM_FULL" : e.Refusal == NetRefusal.RoomClosed ? "NET_ROOM_CLOSED" : e.Refusal == NetRefusal.Unreachable ? "NET_UNREACHABLE" : "NET_CODE_INVALID");
                    break;
                case NetEventKind.PeerLeft:
                    OnPeerLeft(e.Peer);
                    break;
                case NetEventKind.HostChanged:
                    OnHostChanged();
                    break;
                case NetEventKind.Closed:
                    if (!_leaving && Phase != NetPhase.Offline) Fail("NET_CODE_INVALID");
                    break;
                case NetEventKind.Data:
                    OnData(e);
                    break;
            }
        }

        void OnJoined()
        {
            RoomCode = _tx.RoomCode;
            Phase = NetPhase.Lobby;
            if (_tx.IsHost)
            {
                Players.Clear();
                Players.Add(new LobbyPlayer { Peer = _tx.LocalPeer, Name = _pseudo, Wing = _wing, Size = _size, IsHost = true, Ready = true });
                BroadcastLobby();
            }
            else
            {
                var m = NetControl.Msg("hello"); m["name"] = _pseudo; m["wing"] = _wing; m["size"] = _size;
                SendControl(_tx.HostPeer, m);
            }
            Changed?.Invoke();
        }

        void OnPeerLeft(int peer)
        {
            if (Phase == NetPhase.Lobby && IsHost)
            {
                Players.RemoveAll(p => p.Peer == peer);
                BroadcastLobby();
                Changed?.Invoke();
            }
            else if (Round != null && IsHost && !Round.RoundOver)
            {
                int idx = Round.PilotOfPeer(peer);
                if (idx >= 0 && !Round.Pilots[idx].Replaced) HostReplace(idx);
            }
        }

        bool HasPeer(int peer)
        {
            foreach (int q in _tx.Peers) if (q == peer) return true;
            return false;
        }

        void OnHostChanged()
        {
            if (!_tx.IsHost) return;
            // Nouvel hôte : il reprend le lobby tel que reçu, et remplace les pilotes déjà partis.
            foreach (var p in Players) p.IsHost = p.Peer == _tx.LocalPeer;
            if (Round != null) Round.IsHost = true;
            if (Phase == NetPhase.Lobby) { Players.RemoveAll(p => !HasPeer(p.Peer)); BroadcastLobby(); }
            else if (Round != null && !Round.RoundOver)
                for (int i = 0; i < Round.Pilots.Count; i++)
                    if (!Round.Pilots[i].IsLocal && !Round.Pilots[i].Replaced && !HasPeer(Round.Pilots[i].Peer)) HostReplace(i);
            Changed?.Invoke();
        }

        void OnData(NetEvent e)
        {
            switch (e.Channel)
            {
                case NetChannel.Command: Round?.OnCommandPacket(e.Peer, e.Data); return;
                case NetChannel.Snapshot: Round?.OnSnapshotPacket(e.Peer, e.Data); return;
            }
            var d = NetControl.Unpack(e.Data);
            if (d == null) return;
            switch (MiniJson.S(d, "t"))
            {
                case "hello": OnHello(e.Peer, d); break;
                case "full": if (e.Peer == _tx.HostPeer && Phase != NetPhase.Offline) OnFull(); break;
                case "ready": OnReady(e.Peer, d); break;
                case "lobby": OnLobby(d); break;
                case "launch":
                    if (e.Peer == _tx.HostPeer && Phase == NetPhase.Lobby) OnLaunch(NetSessionConfig.Decode(MiniJson.S(d, "cfg")));
                    break;
                case "next":
                    if (e.Peer == _tx.HostPeer) OnNext((long)D(d, "start"));
                    break;
                case "replay":
                    if (e.Peer != _tx.HostPeer) break;
                    if (Phase == NetPhase.MatchEnd) OnReplay(); else _pendingReplay = true;
                    break;
                case "replace":
                    if (e.Peer == _tx.HostPeer && Round != null)
                        Round.ScheduleReplace((int)D(d, "pilot"), (long)D(d, "tick"), NetWire.FromHex(MiniJson.S(d, "snap")));
                    break;
                case "reclaim":
                    if (e.Peer == _tx.HostPeer && Round != null) Round.ScheduleReclaim((int)D(d, "pilot"), (long)D(d, "tick"));
                    break;
                case "abandon":
                    if (Round != null)
                    {
                        int idx = (int)D(d, "pilot");
                        if (idx >= 0 && idx < Round.Pilots.Count && Round.Pilots[idx].Peer == e.Peer) Round.Abandon(idx);
                    }
                    break;
            }
        }

        static double D(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v is double x ? x : 0.0;

        void OnHello(int peer, Dictionary<string, object> d)
        {
            if (!IsHost || Phase != NetPhase.Lobby) return;
            if (Players.Count >= NetSessionConfig.MaxPlayers)
            { SendControl(peer, NetControl.Msg("full")); return; }
            string name = NetNames.Clean(MiniJson.S(d, "name"));
            if (name == "") name = "Pilote";
            string baseName = name;
            for (int n = 2; Players.Exists(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)); n++)
                name = baseName.Substring(0, Math.Min(baseName.Length, NetNames.MaxLength - 3)) + " " + n;
            Players.RemoveAll(p => p.Peer == peer);
            Players.Add(new LobbyPlayer { Peer = peer, Name = name, Wing = MiniJson.S(d, "wing"), Size = MiniJson.S(d, "size", "M") });
            BroadcastLobby();
            Changed?.Invoke();
        }

        void OnReady(int peer, Dictionary<string, object> d)
        {
            if (!IsHost || Phase != NetPhase.Lobby) return;
            foreach (var p in Players) if (p.Peer == peer) p.Ready = MiniJson.B(d, "v");
            BroadcastLobby();
            Changed?.Invoke();
        }

        void BroadcastLobby()
        {
            var list = new List<object>();
            foreach (var p in Players)
                list.Add(new Dictionary<string, object>
                {
                    { "peer", p.Peer }, { "name", p.Name }, { "wing", p.Wing }, { "size", p.Size }, { "ready", p.Ready },
                });
            var m = NetControl.Msg("lobby");
            m["host"] = _tx.HostPeer; m["players"] = list; m["cfg"] = Settings.Encode();
            SendControl(-1, m);
        }

        void OnLobby(Dictionary<string, object> d)
        {
            if (IsHost) return;
            Players.Clear();
            int host = (int)D(d, "host");
            if (d.TryGetValue("players", out var po) && po is List<object> list)
                foreach (var it in list)
                    if (it is Dictionary<string, object> pd)
                        Players.Add(new LobbyPlayer
                        {
                            Peer = (int)D(pd, "peer"), Name = MiniJson.S(pd, "name"), Wing = MiniJson.S(pd, "wing"),
                            Size = MiniJson.S(pd, "size", "M"), Ready = MiniJson.B(pd, "ready"), IsHost = (int)D(pd, "peer") == host,
                        });
            Settings = NetSessionConfig.Decode(MiniJson.S(d, "cfg"));
            if (Phase == NetPhase.Connecting) Phase = NetPhase.Lobby;
            Changed?.Invoke();
        }

        void SendControl(int peer, Dictionary<string, object> msg)
        {
            var b = NetControl.Pack(msg);
            _tx.Send(peer, NetChannel.Control, b, b.Length);
        }

        /// <summary>Message « salle pleine » reçu de l'hôte : géré comme un refus d'entrée.</summary>
        public void OnFull() => Fail("NET_ROOM_FULL");
    }
}
