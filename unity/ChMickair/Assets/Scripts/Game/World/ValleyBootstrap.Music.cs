using ChMickair.Game.Audio;
using ChMickair.Sim.Audio;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;

// Chantier 6 (d) : appels SetTrack selon l'état de jeu (§ 5.0 du cahier de branchage). Le choix vit dans MusicRouter (Sim,
// testé) ; ici on ne fait que lire l'état et transmettre la piste. Les indicateurs multijoueur sont prêts pour plus tard :
// le futur lobby mettra MusicMultiLobby, les manches MusicMultiRound (→ « dale »).
namespace ChMickair.Game
{
    public sealed partial class ValleyBootstrap
    {
        readonly MusicRouter _musicRouter = new MusicRouter();
        InGameMusic _inGameMusic;
        string _musicTrack;

        /// <summary>Lobby / salle d'attente multijoueur (piste « veridis » ; repli « ciel-bemol » si elle est retirée de MusicTracks.Available). Mis par le futur multijoueur.</summary>
        public bool MusicMultiLobby;
        /// <summary>Manche multijoueur en cours (piste « dale »). Mis par le futur multijoueur.</summary>
        public bool MusicMultiRound;

        // Rotation du menu pause (décision client du 2026-12-14) : une piste différente à chaque ouverture (MusicRotation.Next) ; le rang
        // est mémorisé d'une session à l'autre pour que le premier menu change aussi.
        bool _pauseWasOpen;
        int _menuOpens = -1;
        string _menuTrack;

        string MenuRotationTrack(bool pauseOpen)
        {
            if (_menuOpens < 0) _menuOpens = PlayerPrefs.GetInt("cm.menuopens", 0);
            if (pauseOpen && !_pauseWasOpen)
            {
                _menuOpens++;
                PlayerPrefs.SetInt("cm.menuopens", _menuOpens);
                _menuTrack = MusicRotation.Next(_menuOpens);
            }
            _pauseWasOpen = pauseOpen;
            return pauseOpen ? _menuTrack : null;
        }

        void UpdateMusicTrack(float dt, bool menu)
        {
            if (_inGameMusic == null) _inGameMusic = GetComponent<InGameMusic>();
            if (_inGameMusic == null) return;
            var pg = Parapente;
            bool flying = CurrentMode == PlayMode.Glider && pg != null && pg.CurrentState == Paraglider.State.Flying;
            var ctx = new MusicContext
            {
                InMenu = menu,
                InFlight = flying,
                AirspeedMs = flying ? pg.Airspeed : 0f,
                SpeedflyWing = flying && pg.Spec != null && pg.Spec.Model == "Cometa 1",
                CompetitionRound = Competitions != null && Competitions.Active && !Competitions.Finished,
                MultiLobby = MusicMultiLobby,
                MultiRound = MusicMultiRound,
                MenuTrack = MenuRotationTrack(_hud != null && _hud.MenuOpen),
                Forced = GameSettings.GameMusicTrack,   // Réglages > Son : la piste choisie prime ; null = Automatique
            };
            string track = _musicRouter.Update(dt, ctx);
            _inGameMusic.SetLevel(_musicRouter.Level);   // 0,40 pendant une manche de compétition, 0,30 sinon
            if (track == _musicTrack) return;
            _musicTrack = track;
            _inGameMusic.SetTrack(track);
        }
    }
}
