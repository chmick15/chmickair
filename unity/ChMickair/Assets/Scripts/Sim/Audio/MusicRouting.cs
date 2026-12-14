using System;
using System.Collections.Generic;

// Chantier 6 (d) : quelle piste pour quel état de jeu (§ 5.0 du cahier de branchage). Logique pure, testée hors Unity.
//   menu → « ciel-bemol » ; vol tranquille (et marche) → « vallee » ; cross / vitesse → « vallee-montee » ;
//   speedfly et manches de compétition → « volt » ; lobby multijoueur → « veridis » ; manches multijoueur → « dale ».
// « volt » (chantier 6 a), « dale » et « veridis » (chantier 6 b) sont jouables ; si une piste manquait (Available), la piste
// demandée serait remplacée par son repli (veridis → ciel-bemol, volt → vallee-montee).
// Niveau : 0,30 par défaut, 0,40 pendant les manches de compétition (MusicRouter.LevelFor), décision client du 2026-12-09.
// La discrétion reste la règle : aucun changement de piste sans que l'état tienne un moment (MusicRouter, délais ci-dessous).
namespace ChMickair.Sim.Audio
{
    public static class MusicTracks
    {
        public const string CielBemol = "ciel-bemol";
        public const string Vallee = "vallee";
        public const string ValleeMontee = "vallee-montee";
        public const string Volt = "volt";
        public const string Veridis = "veridis";
        public const string Dale = "dale";

        /// <summary>Pistes réellement jouables aujourd'hui. </summary>
        public static readonly HashSet<string> Available = new HashSet<string> { CielBemol, "ciel-bemol-montee", Vallee, ValleeMontee, Volt, Veridis, Dale };

        public static bool IsDale(string name) => Normalize(name) == Dale;
        public static bool IsVeridis(string name) => Normalize(name) == Veridis;
        public static bool IsVolt(string name) => Normalize(name) == Volt;

        public static string Normalize(string name)
            => (name ?? string.Empty).ToLowerInvariant().Replace(" ", "-").Replace("_", "-").Replace("é", "e").Replace("è", "e");

        /// <summary>Repli d'une piste absente (« » = pas de repli : piste par défaut).</summary>
        public static string Fallback(string wanted)
        {
            switch (Normalize(wanted))
            {
                case Volt: return ValleeMontee;
                case Veridis: return CielBemol;
                case Dale: return ValleeMontee;
                default: return Vallee;
            }
        }

        /// <summary>La piste à jouer : la demandée si elle existe, sinon son repli (en chaîne), sinon « vallee ».</summary>
        public static string Resolve(string wanted, ISet<string> available = null)
        {
            available = available ?? Available;
            string n = Normalize(wanted);
            for (int i = 0; i < 4; i++)
            {
                if (available.Contains(n)) return n;
                n = Fallback(n);
            }
            return Vallee;
        }
    }

    /// <summary>État de jeu utile à la musique (rempli par le jeu à chaque image).</summary>
    public struct MusicContext
    {
        public bool InMenu;               // menu de pause, menu « Au sol » ou fenêtre modale
        public bool InFlight;             // en vol (voile gonflée, pilote en l'air)
        public float AirspeedMs;          // vitesse air (m/s)
        public bool SpeedflyWing;         // voile de speedfly (Cometa)
        public bool CompetitionRound;     // manche de compétition en cours
        public bool MultiLobby;           // lobby / salle d'attente multijoueur (pas encore branché)
        public bool MultiRound;           // manche multijoueur (pas encore branché)
        public string MenuTrack;          // piste de la rotation du menu pause (MusicRotation.Next) ; null = « ciel-bemol »
        public string Forced;             // piste imposée par le joueur (Réglages > Son) ; null ou vide = Automatique
    }

    public sealed class MusicRouter
    {
        /// <summary>Vitesse air à partir de laquelle on parle de cross / vitesse : 45 km/h (le trim d'une voile de cross est ≈ 38–42).</summary>
        public const float FastMs = 12.5f;

        readonly ISet<string> _available;
        string _current;
        string _candidate;
        float _candidateS;

        public MusicRouter(ISet<string> available = null) { _available = available ?? MusicTracks.Available; }

        /// <summary>Piste voulue par l'état, avant disponibilité et avant délai.</summary>
        public static string Wanted(in MusicContext c)
        {
            if (!string.IsNullOrEmpty(c.Forced)) return MusicTracks.Normalize(c.Forced);   // le choix du joueur prime sur tout
            if (c.MultiRound) return MusicTracks.Dale;
            if (c.MultiLobby) return MusicTracks.Veridis;
            if (c.CompetitionRound) return MusicTracks.Volt;
            if (c.InMenu) return string.IsNullOrEmpty(c.MenuTrack) ? MusicTracks.CielBemol : MusicTracks.Normalize(c.MenuTrack);   // rotation du menu (2026-12-14)
            if (c.InFlight && c.SpeedflyWing) return MusicTracks.Volt;
            if (c.InFlight && c.AirspeedMs >= FastMs) return MusicTracks.ValleeMontee;
            return MusicTracks.Vallee;
        }

        /// <summary>Délai (s) que l'état doit tenir avant d'enchaîner vers la piste : court pour les modes explicites, long pour
        /// la vitesse (évite de basculer à chaque accélération) et pour le retour au calme.</summary>
        public static float Dwell(string target)
        {
            switch (target)
            {
                case MusicTracks.Dale: case MusicTracks.Veridis: case MusicTracks.Volt: return 0.5f;
                case MusicTracks.CielBemol: return 0.3f;
                case MusicTracks.ValleeMontee: return 4f;
                default: return 8f;
            }
        }

        public string Current => _current;

        /// <summary>Niveau normal de la musique en vol (avant le réglage « Musique en vol »).</summary>
        public const float NormalLevel = 0.30f;
        /// <summary>Un cran au-dessus pendant les manches chronométrées (acté par le client le 2026-12-09).</summary>
        public const float RoundLevel = 0.40f;

        /// <summary>Niveau voulu : 0,40 quand une manche de compétition est en cours ET que « volt » joue (ou « dale » en manche multijoueur),
        /// 0,30 sinon (retour au niveau normal dès que la manche finit ou que la piste change).</summary>
        public static float LevelFor(string track, in MusicContext c)
        {
            bool round = (c.CompetitionRound && MusicTracks.IsVolt(track)) || (c.MultiRound && MusicTracks.IsDale(track));
            return round ? RoundLevel : NormalLevel;
        }

        /// <summary>Niveau pour l'état et la piste courants du routeur (à lire après Update).</summary>
        public float Level => _level;
        float _level = NormalLevel;

        /// <summary>Avance d'`dt` secondes ; renvoie la piste à jouer maintenant (nom résolu).</summary>
        public string Update(float dt, in MusicContext ctx)
        {
            string want = MusicTracks.Resolve(Wanted(ctx), _available);
            // Piste imposée : changement immédiat (le joueur vient de la choisir, il veut l'entendre tout de suite).
            if (_current == null || !string.IsNullOrEmpty(ctx.Forced)) { _current = want; _candidate = want; _candidateS = 0f; }
            else if (want == _current) { _candidate = want; _candidateS = 0f; }
            else
            {
                if (want != _candidate) { _candidate = want; _candidateS = 0f; }
                _candidateS += Math.Max(0f, dt);
                if (_candidateS >= Dwell(want)) { _current = want; _candidateS = 0f; }
            }
            _level = LevelFor(_current, ctx);
            return _current;
        }
    }
}
