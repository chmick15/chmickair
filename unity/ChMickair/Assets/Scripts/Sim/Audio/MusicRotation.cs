using System;

// Décision client du 2026-12-14 : le menu pause joue une piste différente à chaque ouverture, parmi ciel-bemol, veridis, dale, volt
// (en mode « Automatique » seulement ; une piste choisie par le joueur dans Réglages > Son prime : MusicRouter.Forced).
// Logique pure : la suite est déterministe (rang d'ouverture), jamais deux fois de suite la même piste.
namespace ChMickair.Sim.Audio
{
    public static class MusicRotation
    {
        /// <summary>Pistes du menu, dans l'ordre de la rotation (la première est la piste de repos « ciel-bemol »).</summary>
        public static readonly string[] MenuTracks =
            { MusicTracks.CielBemol, MusicTracks.Veridis, MusicTracks.Dale, MusicTracks.Volt };

        /// <summary>Piste de la prochaine ouverture du menu : `index` est le nombre d'ouvertures déjà faites (le premier menu joue la
        /// piste `start`). Toujours une piste de MenuTracks ; deux ouvertures consécutives donnent deux pistes différentes.</summary>
        public static string Next(int index, int start = 0)
        {
            int n = MenuTracks.Length;
            int i = ((index + start) % n + n) % n;
            return MenuTracks[i];
        }

        /// <summary>Piste de départ d'une session (varie d'une session à l'autre) : dérivée d'une graine (ex. numéro de session).</summary>
        public static int StartFor(int seed) => ((seed % MenuTracks.Length) + MenuTracks.Length) % MenuTracks.Length;
    }

    /// <summary>Choix de la musique dans Réglages > Son : Automatique (routage par état) ou une piste imposée.</summary>
    public static class MusicChoice
    {
        /// <summary>Entrées du sélecteur : 0 = Automatique, puis les pistes jouables.</summary>
        public static readonly string[] Tracks =
            { "", MusicTracks.CielBemol, MusicTracks.Vallee, MusicTracks.ValleeMontee, MusicTracks.Volt, MusicTracks.Veridis, MusicTracks.Dale };

        public static int Count => Tracks.Length;

        /// <summary>Piste imposée de l'index (null = Automatique, index inconnu compris).</summary>
        public static string TrackOf(int index) => index <= 0 || index >= Tracks.Length ? null : Tracks[index];

        /// <summary>Index d'une piste (0 si vide ou inconnue).</summary>
        public static int IndexOf(string track)
        {
            string n = MusicTracks.Normalize(track);
            for (int i = 1; i < Tracks.Length; i++) if (Tracks[i] == n) return i;
            return 0;
        }

        /// <summary>Migration du réglage « Musique en vol » : allumée par défaut à 0,50 (décision client du 2026-12-14) ; un joueur qui
        /// l'avait explicitement éteinte (clé présente à 0 dans une version qui n'écrivait que les choix explicites) la garde éteinte.
        /// `hasMigrated` : la nouvelle clé de version existe déjà ; `hasOld` / `oldOn` : l'ancienne clé et sa valeur.</summary>
        public static bool MusicOn(bool hasMigrated, bool storedOn, bool hasOld, bool oldOn)
        {
            if (hasMigrated) return storedOn;
            return hasOld ? oldOn : true;
        }
    }
}
