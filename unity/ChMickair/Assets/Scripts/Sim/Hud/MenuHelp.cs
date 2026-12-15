using System;

// Aide du pied du menu pause, CONTEXTUELLE par onglet (bloc 5 de l'identité visuelle, 15/12/2026). Logique pure, aucun UnityEngine :
// testée hors Unity (sim-tests, MenuBlock5Tests). Chaque onglet (Aller à, Défis, Équipement, Météo, Pilotage, Réglages) a sa ligne
// de touches pertinentes ; la règle reste UNE SEULE ligne : version complète à 100 % si elle tient, version COURTE à 125 / 150 %
// (ou quand la complète dépasse MaxChars). Textes dans strings.csv (MENU_HELP_<ONGLET>, MENU_HELPS_<ONGLET>), avec les mêmes
// jetons que le reste du jeu ({kb:..}{pad:..}, {k:t}, {c:accept|Entrée}).
namespace ChMickair.Sim.Hud
{
    public static class MenuHelp
    {
        /// <summary>Nombre d'onglets du menu pause (ordre de MainMenu.Tab).</summary>
        public const int TabCount = 6;
        /// <summary>Au-delà (caractères affichés), la version complète est remplacée par la courte (français, plus long).</summary>
        public const int MaxChars = 125;
        /// <summary>Taille du texte (index) à partir de laquelle on n'affiche que la version courte.</summary>
        public const int ShortFromScaleIndex = 1;

        static readonly string[] Names = { "SITES", "MISSIONS", "GEAR", "WEATHER", "FLIGHT", "SETTINGS" };

        static string Name(int tab)
        {
            if (tab < 0 || tab >= TabCount) throw new ArgumentOutOfRangeException(nameof(tab));
            return Names[tab];
        }

        /// <summary>Clé i18n de la ligne complète de l'onglet.</summary>
        public static string FullKey(int tab) => "MENU_HELP_" + Name(tab);

        /// <summary>Clé i18n de la ligne courte de l'onglet.</summary>
        public static string ShortKey(int tab) => "MENU_HELPS_" + Name(tab);

        /// <summary>Faux : la version complète n'est jamais montrée à 125 / 150 %.</summary>
        public static bool UseFull(int scaleIndex, int fullLength) => scaleIndex < ShortFromScaleIndex && fullLength <= MaxChars;

        /// <summary>Clé à afficher : la complète à 100 % si elle tient, sinon la courte.</summary>
        public static string KeyFor(int tab, int scaleIndex, int fullLength) => UseFull(scaleIndex, fullLength) ? FullKey(tab) : ShortKey(tab);

        /// <summary>Toutes les clés (complètes puis courtes), pour les tests et l'inventaire des textes.</summary>
        public static string[] AllKeys()
        {
            var l = new string[TabCount * 2];
            for (int i = 0; i < TabCount; i++) { l[i] = FullKey(i); l[TabCount + i] = ShortKey(i); }
            return l;
        }
    }
}
