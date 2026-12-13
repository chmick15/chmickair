using System.Collections.Generic;

// Fin d'un essai (lot V33-ECOLE-FLUX, 2026-12-07) : leçon, niveau de stage ou défi. Règles pures, sans interface :
//  - le bandeau de résultat (MissionHud) s'affiche à la fin de l'essai, puis disparaît : choix fait, Échap / B, délai, ou
//    fenêtre de résultat ouverte (il ne se superpose jamais à elle) ;
//  - un échec ouvre une fenêtre qui propose « Recommencer » (même départ, état propre) et « Quitter » ; une réussite de
//    leçon ouvre la fenêtre du moniteur (la suite) ; une réussite de stage ou de défi n'a que le bandeau ;
//  - « Recommencer » rend l'énergie du premier départ de l'essai (pas de recharge gratuite, pas de fatigue cumulée).
namespace ChMickair.Sim
{
    /// <summary>Nature de l'essai en cours ou terminé.</summary>
    public enum AttemptKind { None, Lesson, Stage, Mission }

    /// <summary>Choix offerts après un essai.</summary>
    public enum AttemptChoice { Retry, Quit }

    /// <summary>Bandeau de résultat : visible de la fin de l'essai jusqu'au premier de ces évènements : renvoi (Échap / B, choix,
    /// fenêtre de résultat ouverte), délai AutoHideS, nouvel essai ou arrêt (Clear).</summary>
    public sealed class ResultBanner
    {
        /// <summary>Durée maximale d'affichage (s) : le bandeau ne reste jamais à l'écran.</summary>
        public const float AutoHideS = 8f;

        bool _on, _dismissed;
        float _ageS;

        /// <summary>L'essai vient de se terminer : le bandeau apparaît (une seule fois par essai).</summary>
        public void Begin()
        {
            if (_on) return;
            _on = true;
            _dismissed = false;
            _ageS = 0f;
        }

        /// <summary>Nouvel essai ou arrêt : plus de bandeau.</summary>
        public void Clear()
        {
            _on = false;
            _dismissed = false;
            _ageS = 0f;
        }

        /// <summary>Renvoyé (Échap, B, choix, fenêtre de résultat ouverte) : il disparaît tout de suite.</summary>
        public void Dismiss()
        {
            if (_on) _dismissed = true;
        }

        public void Tick(float dt)
        {
            if (_on) _ageS += dt;
        }

        /// <summary>Un résultat est en cours (affiché ou renvoyé).</summary>
        public bool Active => _on;
        public bool Dismissed => _on && _dismissed;
        public float AgeS => _ageS;
        public bool Visible => _on && !_dismissed && _ageS < AutoHideS;
    }

    /// <summary>Mémoire de l'essai, pour « Recommencer » après la fin de la tâche : sa nature, son identifiant et l'énergie du
    /// premier départ. Oubliée par « Quitter ».</summary>
    public sealed class AttemptMemory
    {
        public AttemptKind Kind { get; private set; } = AttemptKind.None;
        public string Id { get; private set; } = "";
        public double StartEnergy { get; private set; } = 1.0;

        public bool CanRetry => Kind != AttemptKind.None && Id != "";

        /// <summary>Départ d'un essai. `retry` : départ par « Recommencer » du même essai ; l'énergie du premier départ est rendue.
        /// Renvoie l'énergie de départ à appliquer au pilote.</summary>
        public double Begin(AttemptKind kind, string id, double energyNow, bool retry)
        {
            id ??= "";
            if (retry && kind == Kind && id == Id) return StartEnergy;
            Kind = kind;
            Id = id;
            StartEnergy = energyNow;
            return energyNow;
        }

        /// <summary>« Quitter » : rien à recommencer.</summary>
        public void Forget()
        {
            Kind = AttemptKind.None;
            Id = "";
        }
    }

    /// <summary>Résultat d'un niveau de stage ou d'un défi raté, remis à la fenêtre de résultat (la leçon a SchoolResult).</summary>
    public sealed class AttemptOutcome
    {
        public AttemptKind Kind;
        public bool Passed;
        public string FailKey = "";
        /// <summary>Clé du nom de l'essai (niveau, défi).</summary>
        public string NameKey = "";
    }

    public static class AttemptFlow
    {
        /// <summary>Délai de lecture du bandeau (s) avant la fenêtre de résultat ; Échap / B le raccourcit.</summary>
        public const float WindowDelayS = 3f;

        static readonly AttemptChoice[] FailChoices = { AttemptChoice.Retry, AttemptChoice.Quit };
        static readonly AttemptChoice[] None = new AttemptChoice[0];

        /// <summary>Choix d'une fenêtre de résultat : un échec propose toujours « Recommencer » puis « Quitter ».</summary>
        public static IReadOnlyList<AttemptChoice> Choices(bool passed) => passed ? None : FailChoices;

        /// <summary>Une fenêtre de résultat s'ouvre-t-elle ? Toujours pour une leçon (le moniteur), pour un échec sinon.</summary>
        public static bool OpensWindow(AttemptKind kind, bool passed)
            => kind == AttemptKind.Lesson || (kind != AttemptKind.None && !passed);

        /// <summary>La fenêtre de résultat peut-elle s'ouvrir maintenant ? Tâche terminée, ni compétition, ni menu, ni autre
        /// fenêtre ; délai de lecture écoulé (ou bandeau renvoyé par Échap / B).</summary>
        public static bool WindowReady(bool taskRunning, bool competitionActive, bool menuOpen, bool otherWindowOpen, float ageS, bool dismissed)
            => !taskRunning && !competitionActive && !menuOpen && !otherWindowOpen && (dismissed || ageS >= WindowDelayS);

        /// <summary>Touche dans la fenêtre de résultat : Échap / B (annuler) = Quitter ; L (ou clic du stick gauche) = Recommencer.
        /// Entrée / A valident le bouton qui a le focus (Recommencer par défaut) : c'est l'interface qui s'en charge.</summary>
        public static AttemptChoice? ChoiceForKeys(bool cancel, bool retryKey)
        {
            if (retryKey) return AttemptChoice.Retry;
            if (cancel) return AttemptChoice.Quit;
            return null;
        }

        /// <summary>Clé du titre de la fenêtre d'échec.</summary>
        public static string FailTitleKey(AttemptKind kind)
        {
            switch (kind)
            {
                case AttemptKind.Stage: return "V33E_FAIL_TITLE_STAGE";
                case AttemptKind.Mission: return "V33E_FAIL_TITLE_MISSION";
                default: return "LS_FAILED_TITLE";
            }
        }

        /// <summary>Après un abandon (voile pliée pendant l'essai) : l'essai reste à recommencer (touche L) ; après une
        /// téléportation, un arrêt par le menu ou « Quitter », non.</summary>
        public static bool KeepsRetryAfterAbandon(bool byPacking) => byPacking;
    }
}
