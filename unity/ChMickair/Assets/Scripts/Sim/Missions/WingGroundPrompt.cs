// Invite de la voile au sol (lot V33-ECOLE-FLUX, 2026-12-07) : à chaque étape (étalage, voile prête, posé, pliage), une
// invite de touches en bas au centre, adaptée au périphérique (jetons {c:…} de ControlLabels). Avant, après un posé normal
// (sans crash), rien ne disait comment plier : l'aide complète était masquée par défaut (HUD essentiel).
namespace ChMickair.Sim
{
    public static class WingGroundPrompt
    {
        /// <summary>Voile en l'air, pilote au sol (gonflage, course) : « Haut : courir et décoller · S+Maj : tuer la voile ».</summary>
        public const string KillOrRunKey = "V33T_PROMPT_RUN_OR_KILL";
        /// <summary>Après un posé, voile encore en l'air : « S+Maj : tuer la voile (avant de la plier) ».</summary>
        public const string KillKey = "V33T_PROMPT_KILL";

        /// <summary>Ordre des invites d'un posé : la voile se tue d'abord, se plie ensuite (jamais l'inverse).</summary>
        public static readonly string[] AfterLandingSequence = { KillKey, "V33E_PROMPT_LANDED", "V33E_PROMPT_FOLDING" };

        /// <summary>Clé de l'invite (strings.csv), ou "" : en vol, couché, voile à remettre (le guide « Voile à remettre »
        /// parle alors), secours posé (le menu « Au sol » parle), dans un arbre.</summary>
        public static string KeyFor(Paraglider.State state, Paraglider.WingStowage stowage, float inflationAngle,
                                    bool rescueUsed, bool needsRighting)
        {
            if (stowage == Paraglider.WingStowage.Spreading) return "V33E_PROMPT_SPREADING";
            if (stowage == Paraglider.WingStowage.Folding) return "V33E_PROMPT_FOLDING";
            if (stowage != Paraglider.WingStowage.Spread || rescueUsed || needsRighting) return "";
            if (state == Paraglider.State.Inflating && inflationAngle < 0.05f) return "V33E_PROMPT_READY";
            // V33-RETRY-POSE (demande client) : voile en l'air au sol (gonflage, course, voile au-dessus de la tête) : courir pour
            // décoller, ou la tuer (freins à fond : S + Maj, LT + RT à fond) ; après un posé, voile encore en l'air : la tuer
            // d'abord ; le pliage n'est proposé qu'une fois la voile au sol (Landed).
            if (state == Paraglider.State.Inflating || state == Paraglider.State.Ground) return KillOrRunKey;
            if (state == Paraglider.State.Settling) return KillKey;
            if (state == Paraglider.State.Landed) return "V33E_PROMPT_LANDED";
            return "";
        }
    }
}
