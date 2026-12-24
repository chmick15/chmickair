using System;
using System.Collections.Generic;

// Mode « local factice » : le joueur crée une salle sur un relais en mémoire et des PILOTES FANTÔMES (clients complets,
// pilotés par `AiPilotSource`) la rejoignent d'eux-mêmes, se déclarent prêts et suivent les manches. Rien ne sort du processus :
// c'est la façon de jouer et de tester tout le multijoueur sans Photon. Fusion remplacera seulement `FakeNetHub`/`FakeNetTransport`.
namespace ChMickair.Sim
{
    public sealed class FakeLocalSession
    {
        public readonly FakeNetHub Hub;
        /// <summary>Le client du joueur (l'hôte de la salle).</summary>
        public readonly NetRoomClient Player;
        public readonly List<NetRoomClient> Ghosts = new List<NetRoomClient>();
        readonly string[] _ghostNames;
        readonly string[] _ghostWings;
        bool _joined;
        int _ghostCount;

        public FakeLocalSession(RegionData region, ulong seed, int ghosts, bool lossyNetwork = true)
        {
            Hub = new FakeNetHub(seed);
            if (!lossyNetwork) { Hub.LossRate = 0f; Hub.JitterS = 0f; }
            Player = new NetRoomClient(Hub.NewPeer(), region);
            _ghostCount = Math.Max(0, Math.Min(NetSessionConfig.MaxPlayers - 1, ghosts));
            _ghostNames = new[] { "Fantome 1", "Fantome 2", "Fantome 3", "Fantome 4", "Fantome 5" };
            _ghostWings = new[] { "niko_ecole", "niko_bio", "piej_cross", "nanard_soar", "niko_tranquila" };
            ulong s = seed;
            for (int i = 0; i < _ghostCount; i++)
            {
                ulong gs = s * 31UL + (ulong)i + 1UL;
                Ghosts.Add(new NetRoomClient(Hub.NewPeer(), region,
                    (round, pilot) => new AiPilotSource(round, pilot, AiLevel.Confirmed, gs)) { FollowRemotes = true });
            }
        }

        /// <summary>Avance le relais de `dt` secondes puis chaque client (réseau, manche). Les fantômes entrent dans la salle dès qu'elle existe.</summary>
        public void Update(double dt)
        {
            Hub.Advance(dt);
            Player.Update();
            if (!_joined && Player.Phase == NetPhase.Lobby && Player.RoomCode != "")
            {
                _joined = true;
                for (int i = 0; i < Ghosts.Count; i++)
                    Ghosts[i].JoinRoom(Player.RoomCode, _ghostNames[i], _ghostWings[i], "M");
            }
            for (int i = 0; i < Ghosts.Count; i++)
            {
                var g = Ghosts[i];
                g.Update();
                if (g.Phase == NetPhase.Lobby && g.LocalPlayer != null && !g.LocalPlayer.Ready) g.SetReady(true);
            }
            if (Player.Phase == NetPhase.Offline)
            {
                _joined = false;
                foreach (var g in Ghosts) if (g.Phase != NetPhase.Offline) g.Leave();
            }
        }
    }
}
