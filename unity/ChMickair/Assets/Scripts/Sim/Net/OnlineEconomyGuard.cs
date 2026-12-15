using System;

// Économie GELÉE en ligne (chantier 3, étape 5 ; décision client § 2.2 du kit) : pendant une session multijoueur, la progression
// du joueur ne bouge pas — ni pièces, ni objets, ni missions, ni licences, ni temps de jeu — et `progress.json` n'est jamais
// réécrit. Trois verrous :
//   1. `Inventory.SessionReadOnly` bloque les gains, dépenses, achats et ventes ;
//   2. `Inventory.CanPersist` : le jeu (PlayerInventory.Save) n'écrit rien tant que la session dure ;
//   3. à l'entrée, une photo de l'inventaire est prise ; à la sortie, tout ce qui aurait pu changer en mémoire (drapeaux de
//      missions, licences, progression des compétitions…) est RESTAURÉ : la prochaine sauvegarde repart de l'état d'avant.
namespace ChMickair.Sim
{
    public static class OnlineEconomyGuard
    {
        /// <summary>Gèle l'inventaire et renvoie la photo à rendre à `End`.</summary>
        public static string Begin(Inventory inv)
        {
            if (inv == null) return "";
            string snapshot = inv.ToJson();
            inv.SessionReadOnly = true;
            return snapshot;
        }

        /// <summary>Dégèle et restaure l'état photographié (en place : l'instance partagée reste la même).</summary>
        public static void End(Inventory inv, string snapshot)
        {
            if (inv == null) return;
            inv.SessionReadOnly = false;
            if (string.IsNullOrEmpty(snapshot) || !SaveFile.TryParse(snapshot, out var back)) return;
            inv.Mode = back.Mode;
            inv.Items = back.Items;
            inv.Gear = back.Gear;
            inv.Coins = back.Coins;
            inv.Articles = back.Articles;
            inv.WornItems = back.WornItems;
            inv.Dropped = back.Dropped;
            inv.Flags = back.Flags;
            inv.PilotName = back.PilotName;
            inv.PilotSex = back.PilotSex;
        }
    }
}
