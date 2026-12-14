// Réactions de la musique aux changements de réglages (retour client du 14/12/2026 : « si je change une option la musique
// recharge »). Logique pure, testée hors Unity (sim-tests, MenuRedesignTests). Règle : seul un changement qui concerne la
// musique la touche ; une option sans rapport (langue, qualité, vitesse de marche…) ne la redémarre jamais ; le curseur de
// volume ne change que le volume, en continu, sans relancer la piste.
namespace ChMickair.Sim.Audio
{
    /// <summary>Ce qui a changé.</summary>
    public enum MusicChange { Unrelated, Volume, Enabled, Disabled, Track }

    /// <summary>Ce que la musique doit faire.</summary>
    public enum MusicAction { None, SetVolume, Start, Stop, Crossfade }

    public static class MusicPolicy
    {
        /// <summary>Réaction à un changement, selon que la musique joue déjà ou non.</summary>
        public static MusicAction Reaction(MusicChange change, bool playing)
        {
            switch (change)
            {
                case MusicChange.Volume: return MusicAction.SetVolume;
                case MusicChange.Enabled: return playing ? MusicAction.None : MusicAction.Start;
                case MusicChange.Disabled: return playing ? MusicAction.Stop : MusicAction.None;
                case MusicChange.Track: return playing ? MusicAction.Crossfade : MusicAction.None;
                default: return MusicAction.None;
            }
        }

        /// <summary>Faut-il redémarrer la piste ? Jamais pour un volume ou une option sans rapport ; seule une nouvelle piste
        /// s'enchaîne (fondu croisé), et un nouvel allumage démarre.</summary>
        public static bool ShouldRestart(MusicChange change, bool playing)
        {
            var a = Reaction(change, playing);
            return a == MusicAction.Start || a == MusicAction.Crossfade;
        }

        /// <summary>Musique des Réglages : démarre à l'ouverture de l'onglet, s'arrête à sa fermeture ; reconstruire le menu
        /// (langue, taille du texte) alors qu'elle joue ne la relance pas.</summary>
        public static MusicAction ForOptionsMusic(bool playing, bool wanted)
            => wanted == playing ? MusicAction.None : (wanted ? MusicAction.Start : MusicAction.Stop);

        /// <summary>Décision client du 2026-12-14 : dans l'onglet Réglages, musique allumée ⇒ l'ambiance du jeu (InGameMusic) joue la piste
        /// choisie (aperçu) ; le générique (TitleMusic) ne joue que musique éteinte. Même règle : jamais de relance si elle joue déjà.</summary>
        public static MusicAction ForOptionsMusic(bool titlePlaying, bool inSettings, bool gameMusicOn)
            => ForOptionsMusic(titlePlaying, inSettings && !gameMusicOn);

        /// <summary>Déduit le changement d'un réglage de musique : activation, volume ou rien.</summary>
        public static MusicChange Diff(bool wasOn, float wasVolume, bool isOn, float isVolume)
        {
            if (wasOn != isOn) return isOn ? MusicChange.Enabled : MusicChange.Disabled;
            if (System.Math.Abs(wasVolume - isVolume) > 1e-4f) return MusicChange.Volume;
            return MusicChange.Unrelated;
        }
    }
}
