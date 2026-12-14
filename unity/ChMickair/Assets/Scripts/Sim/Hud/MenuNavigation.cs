namespace ChMickair.Sim.Hud
{
    /// <summary>Règles de navigation communes des menus (docs/fr/ui-navigation.md), pures et testées.</summary>
    public static class MenuNavigation
    {
        /// <summary>Onglet suivant (+1) ou précédent (-1), en boucle.</summary>
        public static int NextTab(int current, int dir, int count)
        {
            if (count <= 0) return 0;
            return ((current + dir) % count + count) % count;
        }

        /// <summary>Déplacement dans une liste sans boucle : reste entre 0 et count - 1 ; -1 si la liste est vide.</summary>
        public static int Move(int index, int dir, int count)
        {
            if (count <= 0) return -1;
            int i = index + dir;
            return i < 0 ? 0 : i >= count ? count - 1 : i;
        }

        /// <summary>Premier élément utile à l'ouverture : le premier actif ; -1 si aucun.</summary>
        public static int FirstUseful(bool[] enabled)
        {
            for (int i = 0; i < enabled.Length; i++) if (enabled[i]) return i;
            return -1;
        }

        /// <summary>Une option indisponible est grisée et donne UNE ligne d'explication ; une option disponible n'en donne aucune.</summary>
        /// <summary>Le défilement suit-il une sélection ? Oui seulement au clavier ou à la manette, jamais pendant une action de souris
        /// (clic ou glissement d'un curseur : la page reste où elle est). Retour client du 2026-12-14.</summary>
        public static bool ShouldRevealOnSelect(bool keyboardNav, bool pointerActive) => keyboardNav && !pointerActive;

        public static string ReasonOrNull(bool available, string reason) => available ? null : reason;
    }
}
