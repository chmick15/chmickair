namespace ChMickair.Sim.Hud
{
    /// <summary>Aides contextuelles (V34) : table « état → clé d'aide », pure, partagée par l'interface et testée hors Unity.
    /// Règle : une aide n'est affichée que si son état est vrai maintenant. Les aides sont recalculées chaque image à partir de
    /// l'état réel ; aucun message à durée ne porte une invite d'action (voir ui-messages-charte.md).</summary>
    public static class AidRules
    {
        /// <summary>Clé de l'aide de la voile en mode parapente ; "" si aucune (étalage et pliage ont leur progression).
        /// Le vol (Flying) renvoie HELP_FLIGHT : l'interface y ajoute les rappels (incidents, secours, photo).</summary>
        public static string GliderKey(Paraglider.State state, Paraglider.WingStowage stowage, bool cobraOn, bool canRelaunchFromLanded, bool canopyLower)
        {
            if (stowage == Paraglider.WingStowage.Spreading || stowage == Paraglider.WingStowage.Folding) return "";
            if (cobraOn && state == Paraglider.State.Inflating) return "HELP_COBRA";
            switch (state)
            {
                case Paraglider.State.Inflating:
                case Paraglider.State.Ground: return "HELP_FLIGHT_INFLATE";
                case Paraglider.State.Flying: return "HELP_FLIGHT";
                case Paraglider.State.Rescue: return "HELP_RESCUE";
                case Paraglider.State.Landed: return canRelaunchFromLanded ? "HELP_LANDED" : "HELP_LANDED_NO";
                case Paraglider.State.Settling: return "HELP_SETTLING";
                case Paraglider.State.Aborted: return "HELP_ABORTED";
                case Paraglider.State.InTree: return "HELP_TREE";
                case Paraglider.State.Crashed: return canopyLower ? "HELP_CRASH_LOWER" : "HELP_CRASH";
            }
            return "";
        }

        /// <summary>Clé de l'aide à pied : véhicule, vélo ou marche.</summary>
        public static string WalkKey(bool vehicle, bool riding) => vehicle ? "HELP_VEHICLE" : riding ? "HELP_RIDE" : "HELP_HIKE";

        /// <summary>Vrai pour une clé d'aide qui n'a de sens qu'à pied (marche, vélo, véhicule, invite de décollage).</summary>
        public static bool IsOnFootKey(string key) => key == "HELP_HIKE" || key == "HELP_RIDE" || key == "HELP_VEHICLE" || (key != null && key.StartsWith("PROMPT_LAUNCH"));
    }
}
