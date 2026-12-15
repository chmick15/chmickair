using System;
using ChMickair.Game.UI;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Contrôleur du multijoueur côté jeu (chantier 3, étapes 3 à 6) : relie le client de salle PUR (Sim/Net : NetRoomClient, OnlineRound)
// au jeu — parapente du joueur, météo de la manche, vues des pilotes, HUD, musique, économie gelée.
//
// Transport : Photon Fusion (`FusionNetTransport`, salle par code) quand le SDK est importé et l'AppId lisible ; sinon, ou pour la salle
// d'essai (pilotes fantômes demandés), le relais en mémoire (FakeNetHub). Le client de salle est le même dans les deux cas.
//
// Une manche à la fois ; le parapente du joueur est celui du jeu (ValleyBootstrap.Parapente, piloté par ses propres rampes) : la manche
// lit sa position, envoie ses commandes (à 15 Hz) et ses instantanés. Pendant le compte à rebours il est figé (PlayerHeld).
namespace ChMickair.Game.Net
{
    public sealed class OnlineController
    {
        readonly ValleyBootstrap _o;
        NetRoomClient _client;
        Action<double> _pump;
        string _lastError = "";
        OnlineHudView _hud;
        OnlineViews _views;
        bool _weatherAdopted;

        public OnlineController(ValleyBootstrap owner) { _o = owner; }

        public NetRoomClient Client => _client;
        public bool Active => Client != null && Client.Phase != NetPhase.Offline;
        /// <summary>Lobby ou salle d'attente : la musique « veridis ».</summary>
        public bool InLobby => Client != null && (Client.Phase == NetPhase.Lobby || Client.Phase == NetPhase.Connecting);
        /// <summary>Manche en cours (départ compris) : la musique « dale », le temps ne s'arrête pas quand le menu s'ouvre.</summary>
        public bool RoundRunning => Client != null && (Client.Phase == NetPhase.Starting || Client.Phase == NetPhase.InRound);
        /// <summary>Tableaux de fin de manche ou de partie : l'écran prend la main (curseur libre).</summary>
        public bool ResultsVisible => Client != null && (Client.Phase == NetPhase.RoundEnd || Client.Phase == NetPhase.MatchEnd);
        /// <summary>Départ au signal : le parapente du joueur est figé tant que le compte à rebours court.</summary>
        public bool PlayerHeld => RoundRunning && (Client.Phase == NetPhase.Starting || (Client.Round?.Run != null && Client.Round.Run.Phase == RunPhase.Countdown));
        /// <summary>Dernière erreur (clé de texte), vide si aucune.</summary>
        public string ErrorKey => Client != null ? Client.ErrorKey : _lastError;
        /// <summary>Crée une salle EN LIGNE (Fusion, code à partager) ; faux (avec ErrorKey) si le pseudo est vide ou le service indisponible.</summary>
        public bool CreateOnlineRoom(string pseudo, NetSessionConfig settings)
        {
            var tx = OnlineAvailability.RealServiceReady ? OnlineAvailability.NewFusionTransport() : null;
            if (tx == null) { _lastError = OnlineAvailability.ExplainKey; return false; }
            var cl = new NetRoomClient(tx, _o.Region);
            return Open(cl, _ => cl.Update(), c => c.CreateRoom(pseudo, WingKey(out var size), size, settings));
        }

        /// <summary>Rejoint la salle `code` d'un autre joueur (Fusion) ; faux (avec ErrorKey) si le pseudo est vide, le code mal formé ou le service indisponible.</summary>
        public bool JoinOnlineRoom(string pseudo, string code)
        {
            var tx = OnlineAvailability.RealServiceReady ? OnlineAvailability.NewFusionTransport() : null;
            if (tx == null) { _lastError = OnlineAvailability.ExplainKey; return false; }
            var cl = new NetRoomClient(tx, _o.Region);
            return Open(cl, _ => cl.Update(), c => c.JoinRoom(code, pseudo, WingKey(out var size), size));
        }

        /// <summary>Crée une salle locale factice avec `ghosts` pilotes fantômes (0 à 5) ; faux (avec ErrorKey) si le pseudo est vide.</summary>
        public bool CreateLocalRoom(string pseudo, NetSessionConfig settings, int ghosts)
        {
            var session = new FakeLocalSession(_o.Region, (ulong)DateTime.UtcNow.Ticks, ghosts);
            return Open(session.Player, dt => session.Update(dt), c => c.CreateRoom(pseudo, WingKey(out var size), size, settings));
        }

        string WingKey(out string size)
        {
            var inv = PlayerInventory.Shared;
            string wing = "niko_ecole";
            size = "M";
            var worn = inv.Worn(ShopSlot.Wing);
            if (ShopCatalog.Exists(worn))
            {
                var a = ShopCatalog.Get(worn);
                if (!string.IsNullOrEmpty(a.WingKey)) { wing = a.WingKey; size = string.IsNullOrEmpty(a.WingSize) ? "M" : a.WingSize; }
            }
            return wing;
        }

        /// <summary>Branche un client de salle au jeu (économie gelée, pilotage, parapente, manche) puis lance `start` (création ou entrée).</summary>
        bool Open(NetRoomClient c, Action<double> pump, Func<NetRoomClient, bool> start)
        {
            Shutdown(false);
            _lastError = "";
            c.Economy = PlayerInventory.Shared;   // récompenses gelées dès l'entrée en salle
            c.LocalSource = new LocalPilotSource(t => _o.LastFlightInput);
            c.ExternalGlider = ProvideGlider;
            c.RoundStarted = OnRoundStarted;
            c.Notice += OnNotice;
            if (!start(c))
            {
                _lastError = c.ErrorKey;
                c.Notice -= OnNotice;
                return false;
            }
            _client = c;
            _pump = pump;
            _hud ??= MakeHud();
            _views ??= new OnlineViews(_o.Cam);
            return true;
        }

        OnlineHudView MakeHud()
        {
            var h = new OnlineHudView();
            h.NextRound = () => Client?.NextRound();
            h.Replay = () => Client?.Replay();
            h.Leave = () => Leave();
            return h;
        }

        /// <summary>Le jeu fournit son parapente ; en speedfly (mini-voile imposée) la voile est prêtée pour la manche.</summary>
        Paraglider ProvideGlider(string wingModel)
        {
            string own = EquippedWingKey();
            _o.SetOnlineWing(wingModel == own ? "" : wingModel);
            return _o.Parapente;
        }

        static string EquippedWingKey()
        {
            var worn = PlayerInventory.Shared.Worn(ShopSlot.Wing);
            return ShopCatalog.Exists(worn) ? ShopCatalog.Get(worn).WingKey : "";
        }

        void OnRoundStarted(OnlineRound r)
        {
            // Même air pour tous : le parapente du joueur vole dans la météo de la manche (avancée par la manche, pas par le jeu).
            _o.AdoptWeather(r.Weather);
            _weatherAdopted = true;
            if (r.Local != null)
                _o.StartFlightAt(new SN.Vector3(r.Run.StartPosition(r.Local.Index).X, r.Run.StartPosition(r.Local.Index).Y, r.Run.StartPosition(r.Local.Index).Z), r.Run.StartHeadingDeg);
            _views?.Clear();
        }

        void OnNotice(string key, string arg)
        {
            string text = Loc.F(key, arg);
            _hud?.Notice(text);
            _o.Hud?.Message(text, 4f, MessageKind.Event);
        }

        /// <summary>Une image : avance le relais et les clients, met à jour l'affichage et la musique.</summary>
        public void Frame(float dt)
        {
            if (_client == null) { _o.MusicMultiLobby = false; _o.MusicMultiRound = false; return; }
            _pump(dt);   // relais + clients (salle d'essai) ou client seul (Fusion)
            _o.MusicMultiLobby = InLobby;
            _o.MusicMultiRound = RoundRunning;
            if (Client.Phase == NetPhase.Offline) { _lastError = Client.ErrorKey; Shutdown(true); return; }
            _hud?.Refresh(Client, dt);
            if (Client.Round != null && (RoundRunning || ResultsVisible)) _views?.Update(Client.Round);
        }

        /// <summary>Quitter la salle : en manche c'est un abandon (hors course, 0 point).</summary>
        public void Leave()
        {
            if (_client == null) return;
            _client.Leave(abandon: RoundRunning);
            _pump(0.0);
            Shutdown(true);
        }

        /// <summary>Voile rangée ou téléportation en pleine manche : abandon.</summary>
        public void OnPacked()
        {
            if (Active && RoundRunning) Leave();
        }

        void Shutdown(bool clearFlags)
        {
            if (_client != null)
            {
                if (_client.Phase != NetPhase.Offline) _client.Leave();
                _client = null;
                _pump = null;
            }
            _views?.Clear();
            _hud?.Hide();
            if (_weatherAdopted) { _o.ReleaseWeather(); _weatherAdopted = false; }
            if (clearFlags) { _o.MusicMultiLobby = false; _o.MusicMultiRound = false; }
        }
    }
}
